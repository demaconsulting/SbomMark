### SpdxWriter

![Formats Structure](FormatsView.svg)

#### Purpose

`SpdxWriter` writes the neutral model as an SPDX 2.3 JSON document. It builds SbomMark's own SPDX 2.3 JSON types
(`SpdxJsonDocument`, see *SpdxJsonModel Design*) [D29] from the neutral model and serializes them
with `SpdxJsonContext`; it never converts a CycloneDX document. The
output satisfies the semantic rules that the official SPDX validator checks: a SHA-1 on every file, `filesAnalyzed`
true only with files, a verification code only with files, at least one creator, `DESCRIBES` relationships, prefixed
suppliers, whole-second timestamps, and an extracted-licensing entry for every `LicenseRef-`. Dependency scopes map to
relationship types [D6, D70] and completeness to `DEPENDS_ON NONE` (complete) and `DEPENDS_ON NOASSERTION` (incomplete);
unknown dependencies get no statement [D20].

The unit is in `SpdxWriter.cs`. The unit also uses the shared helpers of the FormatShared unit (see *FormatShared
Design*).

#### Data Model

The writer is a stateless static class; it only reads the model and is thread-safe. Its constants are:

- **DocumentId**: `const string` — `SPDXRef-DOCUMENT`, the SPDXID of the document, reserved so that no element gets it.
- **NoAssertion**: `const string` — `NOASSERTION`.
- **None**: `const string` — `NONE`.

The per-write state is held in local collections: the SPDXID of each key, the set of `LicenseRef-` identifiers used,
the files that could not be written, the packages written with `filesAnalyzed: true`, the components that do not ship,
and the `sbommark:dependencyScope` line of each component whose scope no relationship type carries [D70].

#### Key Methods

**Write**: Writes a model as SPDX 2.3 JSON text.

- *Parameters*: `SbomModel model` — the canonical model; `SbomIdentity identity` — the identity whose namespace is
  written; `DiagnosticList diagnostics` — the list that receives one warning per kind of dropped data.
- *Returns*: `string` — the JSON text as the serializer writes it; the caller normalizes it with `JsonOutput`.
- *Preconditions*: All arguments are not null; the model is canonical, so identical models give identical text.
- *Postconditions*: The model is unchanged; the diagnostics hold the drop warnings of this write.

The steps are: assign the SPDXIDs, write the files (dropping those without SHA-1), write the packages with their file
lists, write the document with its creation information and relationships, write the extracted-licensing entries of
the license references used, restore the extension bags (for a loaded SPDX document), report the unmapped source data
with `FormatText.ReportUnmapped`, and serialize.

For a loaded SPDX document the writer restores the bags (decision D21): a package, file or extracted license gets its
bag members (the comment lines join the written comment lines, the license comments follow the provenance comment, the
original attribution texts are written again while the notice text is still their join, `NONE` is written for a download
location or home page that the model lacks, and `licenseInfoFromFiles` is written only for a package whose files are
analyzed), the document gets its members and the creators that are no tool or actor, a relationship keeps its source
type while `SpdxRelationshipTypes.Describes` says that the type still maps onto the kind and scope of the edge, a build
or development dependency keeps it only while its dependent ships (a tool type toward a component that does not ship is
written as `DEPENDS_ON`, decision D70), and, for a runtime dependency, it is not a link type and the target has no
linkage (the `sbommark:linkage` of the target is the single source of the link type, decision D46), and the residual
relationships are written with the SPDXIDs of the model; one whose element is gone is dropped (SBM2016). The SPDX 2.2
members that SPDX 2.3 still has are kept as they are.

##### Document and creation information

Each item names the model data and the SPDX 2.3 field that receives it:

- Always: `spdxVersion: SPDX-2.3`, `dataLicense: CC0-1.0` and `SPDXID: SPDXRef-DOCUMENT`, set by the writer.
- `Name`, else the subject: `name` = the model name, else `{subject name} {subject version}` (trimmed), else `SBOM`.
- `identity.SpdxNamespace`: `documentNamespace` (see *SbomIdentity Design*).
- `Timestamp`: `creationInfo.created` in UTC whole seconds; the Unix epoch (`1970-01-01T00:00:00Z`) when the model has
  no timestamp, so the output stays deterministic.
- `Creation.Organizations`, `Creation.Persons`: `creators[]` `Organization: {name} ({email})` and
  `Person: {name} ({email})`, the email part only when known.
- `Creation.Tools`: `creators[]` `Tool: {name}-{version}`, or `Tool: {name}` without a version.
- No creator at all: `creators: ["Tool: SbomMark"]`, because SPDX requires a creator.
- `Creation.Lifecycle`, `Creation.Context`, `Creation.Comment`: `creationInfo.comment` lines `Lifecycle: {phase}`,
  `Context: {context}` and the comment, joined with LF.
- License list: `licenseListVersion` = `major.minor` of the embedded SPDX License List (see *SpdxLicenseList Design*).
- `DescribedKeys`: `DESCRIBES` relationships from `SPDXRef-DOCUMENT`; `documentDescribes` is not written (deprecated in
  the 2.3 schema).

Creator URLs have no SPDX field and are not written.

##### SPDXID derivation

`AssignIds` gives every component and file a unique SPDXID:

```text
package: SPDXRef-Package-{sanitize(name)}-{sanitize(version)}-{hash8(key)}   (no "-{version}" without a version)
file:    SPDXRef-File-{sanitize(leaf of path)}-{hash8(key)}
hash8:   the first 8 lowercase hexadecimal digits of the SHA-256 of the UTF-8 key
sanitize: every character other than A-Z, a-z, 0-9, '.' and '-' becomes '-'
```

Because the id is derived from the key, one component has the same SPDXID in sibling SBOMs [D28]. When the model was
loaded from an SPDX document, a key that is a valid SPDXID (`SPDXRef-` followed by at least one letter, digit, `.` or
`-`) is used verbatim [D21]. `SPDXRef-DOCUMENT` is reserved; an id that is already taken gets the suffix `-2`, `-3`
and so on until it is unique [D27].

##### Packages

Each item names the model data and the SPDX 2.3 package field that receives it:

- `Name`, `Version`, `Description`: `name`, `versionInfo`, `description`.
- `Supplier`: `supplier` actor (`Organization:` or `Person:`), else `NOASSERTION`.
- `Originators[0]`, else `Manufacturer`: `originator` actor; further originators are dropped with SBM2010.
- `Hashes`: `checksums[]` (every neutral algorithm exists in SPDX 2.3).
- `Homepage`: `homepage` when it is an absolute `http` or `https` URL, else the comment line
  `sbommark:homepage={value}`.
- `Distribution.Url`: `downloadLocation` when it is an absolute `http` or `https` URL, else the comment line
  `sbommark:distribution={value}` and `NOASSERTION`; `NOASSERTION` without a distribution.
- `Copyright`: `copyrightText`, else `NOASSERTION`.
- `FileName`: `packageFileName`.
- `DeclaredLicense`, `ConcludedLicense`: `licenseDeclared`, `licenseConcluded` (the expression text, `NONE` or
  `NOASSERTION`).
- `ConcludedProvenance`: `licenseComments` (see below) [D5, D23].
- `Purl`: `externalRefs[{PACKAGE-MANAGER, purl}]`.
- `Cpe`: `externalRefs[{SECURITY, cpe23Type}]` for a `cpe:2.3:` value, else `cpe22Type`.
- `Kind`: `primaryPackagePurpose`: APPLICATION, LIBRARY, FRAMEWORK, CONTAINER, OPERATING_SYSTEM, DEVICE, FIRMWARE,
  ARCHIVE, FILE, OTHER.
- A CycloneDX-only `Kind`: `OTHER`, the comment line `sbommark:kind={type}` (for example `platform` or `device-driver`)
  and SBM2018. The `data` kind is also `OTHER` with the kind line, but the diagnostic is the information SBM2019 [D59].
- `NoticeText`: `attributionTexts[0]` [D25].
- Contained files: `hasFiles`, `filesAnalyzed` and `packageVerificationCode` (see below).

The package `comment` holds sorted `name=value` lines (ordinal order, joined with LF) for the data that SPDX has no
field for: the BSI classification (`bsi:component:executable`, `bsi:component:archive` and `bsi:component:structured`
with the taxonomy values), `sbommark:supplierSource=inferred`, `embedded-sbom` or `decoration`,
`sbommark:sourceRepository={url}`, the CycloneDX-only kind, the non-URL home page and download location,
`sbommark:dependencyScope` for a component whose scope no relationship type carries [D70] (see *Relationships*), and
every entry of `Properties` except the waiver properties `sbommark:waiver:*`, which become annotations (below). The
`Group`, the hashes of the distribution and a manufacturer next to an originator have no SPDX place and are not written.

The waivers of a component (decision D82) are written as annotations of the package, after the annotations that a
same-family save restored from the extension bag (`WaiverAnnotations.Append`, see *FormatShared Design*): one annotation
for each waived rule, in rule order, with `annotationType` `REVIEW`, the annotator `Person: {reviewed-by}` or
`Tool: SbomMark` when the waiver has no reviewer, the creation time of the document as `annotationDate` (whole seconds
UTC, `1970-01-01T00:00:00Z` when the model has none), and a `comment` of the sorted lines
`sbommark:waiver:SBMnnnn={reason}`, `sbommark:waiver:SBMnnnn:reviewed-by={name}` and
`sbommark:waiver:SBMnnnn:until={yyyy-MM-dd}` (the last two only when stated). SPDX has no component property, and the
annotation is the element that says who reviewed a package and when. The reader takes back only an annotation of exactly
this form as a recorded waiver, and a check shows it and never applies it (see *WaiverEngine Design*).

The `licenseComments` of a component with a concluded provenance are one sentence that explains the basis, followed by
the line `sbommark:licenseProvenance={value}`:

- `decoration`: Concluded license set by a decoration file.
- `url-table`: Concluded license mapped from the license URL by the SbomMark license table.
- `first-party`: Concluded license of a first-party component, licensed by the SBOM author.
- `declared-copy`: Concluded license copied from the declared license in the package metadata by SbomMark; not
  independently reviewed.
- `review`: Concluded license reviewed by the SBOM creator: {reason}. The reason is the one-line value of the
  `sbommark:licenseReason` property (decision D54); without a reason the sentence ends with a full stop. The sentence
  starts with `Concluded license `, like the others, so the reader drops it and regenerates it, and the property
  round-trips as a package comment line `sbommark:licenseReason={reason}`.
- `source`: Concluded license taken from the source document.

##### Files and the files-analyzed rule

| Model | SPDX 2.3 file |
| --- | --- |
| `Path` | `fileName` = `./{Path}` |
| `Hashes` | `checksums[]` (every hash held, at least SHA-1) |
| `Kinds` | `fileTypes[]` (BINARY, SOURCE, TEXT, ARCHIVE, DOCUMENTATION, IMAGE, APPLICATION, OTHER) |
| `ConcludedLicense` | `licenseConcluded` |
| `Copyright` | `copyrightText`, else `NOASSERTION` |

SPDX requires a SHA-1 on every file, so a file without SHA-1 is not written and is reported as SBM2011. For each
component, the files that it contains decide the package fields:

- Contained files, all written: `filesAnalyzed: true`, `hasFiles` with the SPDXIDs of the files in ordinal order, and
  `packageVerificationCode` = the SHA-1 of the sorted, concatenated SHA-1 values of the files (lowercase hexadecimal,
  SPDX 2.3 clause 7.9).
- No contained file: `filesAnalyzed: false` and no verification code.
- Contained files of which at least one was dropped: `filesAnalyzed: false`, no file list and no verification code,
  reported as SBM2012. The *contains* relationships to the files of such a package are not written either, because
  the validator forbids `CONTAINS` to files from a package whose `filesAnalyzed` is false.

##### Relationships

Each item names the model data and the SPDX 2.3 relationship that is written:

- Described key: `SPDXRef-DOCUMENT DESCRIBES {id}` (not for a dropped file).
- Contains, to a component: `{container} CONTAINS {component}`.
- Contains, to a file: `{container} CONTAINS {file}`, only from a package with `filesAnalyzed: true` and for a written
  file.
- Depends-on `Runtime` (or no scope): `{A} DEPENDS_ON {B}`; `{A} STATIC_LINK {B}` or `{A} DYNAMIC_LINK {B}` when the
  component B has the property `sbommark:linkage` with the value `static` or `dynamic` (decisions D36 and D39). The
  property as it is when the document is written decides, so a decoration (applied after a load, the last one wins)
  always outranks a link type that the loaded document carried: `linkage: none` writes `DEPENDS_ON` where `STATIC_LINK`
  was loaded, and `linkage: static` writes `STATIC_LINK` where `DYNAMIC_LINK` or `RUNTIME_DEPENDENCY_OF` was loaded
  (decision D46). A loaded type of another kind is kept while the target has no linkage.
- Depends-on `Development`: `{B} DEV_DEPENDENCY_OF {A}` [D6], when A ships.
- Depends-on `Build`: `{B} BUILD_TOOL_OF {A}` [D6], when A ships.
- Depends-on `Development` or `Build` from a component A that does not ship: `{A} DEPENDS_ON {B}` [D70]. A component
  does not ship when some relationship reaches it and every relationship that reaches it is a build or development
  depends-on (`BuildOnlyComponents`, the rule by which the CycloneDX writer writes `scope: excluded`); the subject and
  every other component that no relationship reaches ship. `BUILD_TOOL_OF` and `DEV_DEPENDENCY_OF` say that B is used
  to build or develop A, which is true only of a component that is built and delivered (the subject, a contained
  project, a published sibling); what a build tool or a test framework itself needs is its dependency. When B does
  not ship either, its package comment gets the line `sbommark:dependencyScope=build` (or `development` when no
  such edge is a build edge), so that the reader gives the scope back to these relationships.
- Derived-from: `{D} DESCENDANT_OF {O}` from the derived component to its origin [D60]. The comment of any relationship
  is its `comment` [D59].
- Dependency completeness `Complete` and no written dependency of A: `{A} DEPENDS_ON NONE` (known-empty) [D20]. A
  written dependency is a relationship whose type maps onto a runtime depends-on from A (`DEPENDS_ON`, a link type, or
  a kept source type such as `DEPENDENCY_OF`); `BUILD_TOOL_OF` and `DEV_DEPENDENCY_OF` toward A are no dependency of A,
  so a complete component that only build tools and development dependencies relate to states `DEPENDS_ON NONE`, as
  CycloneDX lists it in a `complete` composition [D70].
- Dependency completeness `Complete` with a written dependency: no statement.
- Dependency completeness `Incomplete`: `{A} DEPENDS_ON NOASSERTION` [D20], the explicit SPDX statement of known
  unknowns, whether or not A has written dependencies.
- Dependency completeness `Unknown`: no statement, so that nothing stated does not become a statement (GitHub issue
  #97).

Relationship comments are written to the relationship `comment`.

##### Extracted licenses

Every `LicenseRef-` that a written package or file uses gets a `hasExtractedLicensingInfos` entry, in ordinal order:
`licenseId`, `name` (the extracted license name, else the identifier without `LicenseRef-`), `extractedText` (the
actual text [D5]) and `seeAlsos`. When the source document provided no text, the text is the placeholder
`The source document provides no text for the license '{name}'.`, because the validator rejects a document with an
undefined license reference.

The text of a listed license identifier that a component has (a decoration took it from a license file of the package
[D77, D84]) is written as one more entry, after the entries above and in the same ordinal order of the `licenseId`:
`licenseId` `LicenseRef-sbommark-text-{identifier}-{hash}` (`SbomModel.LicenseTextEntryId`, the first 12 hex digits of
the SHA-256 of the text), `name` the identifier and `extractedText` the text. One entry is written for each distinct
text that a component names through its property `sbommark:licenseText`, so components with an identical text share
the entry; the package of the component records `sbommark:licenseText={entry}` in its comment lines (the writer of the
package comment writes every component property, except the line of a text that does not apply), and the other packages
with the same identifier have no such line. A text applies only while its hash is the hash of its text and the
declared or concluded license of the component is exactly the identifier (`SbomModel.GetLicenseText`, so an override
that replaced the license, or a foreign entry of the same shape, gives no entry and no line). An
entry that no component names is not written. No license expression refers to the entry. SPDX 2.3 requires a
`LicenseRef-` for an extracted license and has no field for the text of a license on the license list, so this is the
carrier; the schema, the semantic rules of the test suite and pyspdxtools accept it. A model without such a text gets
no such entry.

A model that a reader filled from a document of SbomMark 0.4.0 holds the text under the bare identifier (no component
has it). The writer writes that text as the entry `LicenseRef-sbommark-text-{identifier}`, with the same fields, so the
document is saved again as it was read.

##### Drop diagnostics

- **SBM2001**: relationship types of the source that the model cannot represent; the `relationship types` count of
  `UnmappedCounts`.
- **SBM2006**: other source data that the model does not carry; one per `UnmappedCounts` category, with its count (for
  a save in the source family only the `UnrestoredCategories`).
- **SBM2016**: restored relationships whose element is gone; one per relationship.
- **SBM2009**: source hash algorithms outside the neutral set; the `hash algorithms` count of `UnmappedCounts`.
- **SBM2010**: originators after the first; the number of extra originators, naming the component.
- **SBM2011**: files without SHA-1; one per file, naming its path.
- **SBM2012**: file containment of packages with a dropped file; one per package, naming its key.
- **SBM2018**: CycloneDX-only component kinds other than data; one per component, naming its key.
- **SBM2019** (information): data components, written as OTHER with the kind line; one per component, naming its key
  [D59].

**AssignIds** (internal): Assigns the SPDXIDs described above; returns the SPDXID of each component and file key.

**VerificationCode** (internal): Computes the package verification code from the SHA-1 values of the files. SHA-1 is
used because SPDX 2.3 defines the code with it, not for security.

**Actor** (internal): Formats a party as `Organization: {name}` or `Person: {name}`, with ` ({email})` when known.

**KindText** and **PhaseText** (internal): The text of a CycloneDX-only kind (`device-driver`, `platform`,
`machine-learning-model`, `data`, `cryptographic-asset`) and of a lifecycle phase (`pre-build`, `post-build` and the
lowercase phase name); `SpdxReader` uses them to parse the lines back.

**IsSpdxId** (internal): Checks whether text is a valid SPDXID.

#### Error Handling

- `Write` throws `ArgumentNullException` when an argument is null.
- Data that SPDX 2.3 cannot carry never fails the write; it is reported through the drop diagnostics above.
- Exceptions of the serializer propagate; `SbomDocument.Save` wraps any exception that is not an `SbomException` in
  SBM9001 (see *Api Design*).

#### Dependencies

- **Model** — `SbomModel`, `Component`, `FileEntry`, `Party`, `LicenseValue`, `LicenseExpression`, `ContentHashes`
  (including `ToHex`), `SpdxLicenseList` and `SbomIdentity` (see *Model Design*).
- **Formats** — `CycloneDxWriter.WholeSecondsUtc` and `CycloneDxWriter.LeafName`, and the shared helpers
  `PropertyNames`, `FormatText` and `WaiverAnnotations` (see *Formats Design*).
- **Api** — `DiagnosticList` for the drop warnings (see *Api Design*).
- **SpdxJsonModel** — the SPDX JSON types and `SpdxJsonContext` (see *SpdxJsonModel Design*).
- **.NET BCL** — `SHA1` and `SHA256` from `System.Security.Cryptography`.

#### Callers

- **FormatRegistry** — the `SpdxJsonFormat` adapter calls `Write` for the SPDX format, on behalf of
  `SbomDocument.Save`, which canonicalizes the model and derives the identity first and normalizes the text with
  `JsonOutput` afterwards (see *FormatRegistry Design* and *Api Design*).
- **Formats** — `SpdxReader` uses `KindText` and `PhaseText` to parse the comment lines that this unit writes.
