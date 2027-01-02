### SpdxReader

![Formats Structure](FormatsView.svg)

#### Purpose

`SpdxReader` reads an SPDX 2.2 or 2.3 JSON document into the neutral model. The version is read from the raw JSON by
`FormatDetector`; the document is then deserialized into SbomMark's own SPDX JSON types (`SpdxJsonDocument`, see
*SpdxJsonModel Design*) [D29], which read SPDX 2.2 and 2.3 alike, and mapped onto the model. The described elements are
the union of the three ways SPDX states them, the relationship types map onto *contains* and the three dependency scopes
[D6], `DEPENDS_ON NONE` and `DEPENDS_ON NOASSERTION` read as completeness [D20], and the `name=value` comment lines and
the provenance line that `SpdxWriter` writes are read back into model fields. Data that the model has no field for is
counted per category in `SbomModel.UnmappedCounts` and kept in the extension bags of the document, the package or the
file it belongs to [D21]. A relationship whose type differs from the one that the writer derives keeps it in
`Relationship.SourceType`, and the relationships that the model cannot hold are kept in the document bag.

The unit is in `SpdxReader.cs`. It holds the private nested class `ReadContext`, the state of one read. The unit also
uses the shared helpers of the FormatShared unit (see *FormatShared Design*).

#### Data Model

The reader is a stateless static class and is thread-safe; each read creates its own `ReadContext`:

- `_model`: `SbomModel` — the model under construction, with `Origin = Loaded`, `SourceFormat` from the detection,
  `SourceIdentity` = the source `documentNamespace` and `Name` = the document `name`.
- `_diagnostics`: `DiagnosticList` — the load diagnostics.
- `_keys`: `KeyAllocator` — allocates the element keys with the separator `-`, so that a renamed key stays a valid
  SPDXID (see *Formats Design*).
- `_knownEmpty`: `HashSet<string>` — the components with `DEPENDS_ON NONE`.
- `_noAssertion`: `HashSet<string>` — the components with `DEPENDS_ON NOASSERTION`.
- `_commentScopes`: `Dictionary<string, DependencyScope>` — the scope that the comment line `sbommark:dependencyScope`
  gives the plain `DEPENDS_ON` relationships that reach a component [D70].
- `_hasFiles`: `List<(string Package, List<string> Files)>` — the package file lists, applied once every file is
  known.

The constants `DocumentId` (`SPDXRef-DOCUMENT`), `NoAssertion` and `None` name the SPDX keywords. The returned model
is not yet canonical; the caller canonicalizes it.

#### Key Methods

**Read**: Reads a detected SPDX document.

- *Parameters*: `DetectedFormat detected` — the detected format (SPDX 2.2 or 2.3) and the JSON text;
  `DiagnosticList diagnostics` — the list that receives the load diagnostics.
- *Returns*: `SbomModel` — the loaded model.
- *Preconditions*: Both arguments are not null; the format was detected by `FormatDetector`.
- *Postconditions*: Every reference in the model resolves; unmapped data is counted in `UnmappedCounts` and kept in the
  extension bags.

The read order is: the creation information, the extracted licenses, the files (so that the package file lists
resolve), the packages, `documentDescribes`, the relationships, and last `Finish`, which applies the file lists, the
describes default, the comment scopes and the completeness statements, followed by the document-level unmapped data.

##### Keys

The key of an element is its SPDXID verbatim [D21]. An element without an SPDXID gets `component:{name}@{version}` or
`file:{path}`. A repeated SPDXID is renamed `{SPDXID}-2`, `-3` and so on, reported as SBM1102, and references to it
resolve to the first element [D27]. A reference that names no element is dropped with SBM1101 naming the reference.

##### Creation information and extracted licenses

Each item names the SPDX data and the model field that receives it:

- `creationInfo.created`: `Timestamp` in UTC whole seconds.
- `creators[]` `Tool: {name}-{version}`: `Creation.Tools`; the version starts after the last `-` that a digit follows,
  else the whole text is the name.
- `creators[]` `Organization: {name} ({email})`: `Creation.Organizations`.
- `creators[]` `Person: {name} ({email})`: `Creation.Persons`.
- Other creators: counted as `creators`.
- `creationInfo.comment` lines `Lifecycle: {phase}` and `Context: {text}`: `Creation.Lifecycle` and `Creation.Context`.
- The other `creationInfo.comment` lines: `Creation.Comment`.
- `hasExtractedLicensingInfos[]`: `ExtractedLicenses` (`licenseId`, `name` unless `NOASSERTION`, `extractedText`,
  `seeAlsos`); the first entry of an id wins. An entry whose `licenseId` is `LicenseRef-sbommark-text-`, a listed
  license identifier, a hyphen and 12 hex digits that are the digits of the SHA-256 of its text is the text of the
  packages that name it in their `sbommark:licenseText` comment line: it is stored under its own id, without a name
  [D84]. An entry `LicenseRef-sbommark-text-` and only a listed identifier is the text of SbomMark 0.4.0 for a whole
  identifier [D77]: it is stored under the identifier, without a name, given to no component, and counted as
  `license texts without a component`. An entry of the first form whose hash does not match its text is a foreign entry
  and keeps its id.

An actor's email is the text in the final parentheses; an actor with an empty name, `NOASSERTION` or an unknown prefix
reads as no party.

##### Packages and files

Each item names the SPDX package data and the model field that receives it:

- `name`, `versionInfo`, `description`: `Name`, `Version`, `Description`.
- `primaryPackagePurpose`: `Kind` (a missing purpose reads as `Library`; `SOURCE` and `INSTALL` as `Other`).
- `supplier`, `originator`: `Supplier`, one entry of `Originators` (actor parsing as above).
- `checksums`: `Hashes`; SHA224, MD2, MD4, MD6 and ADLER32 count as `hash algorithms`, invalid values as
  `invalid hashes`.
- `homepage`: `Homepage` unless `NONE` or `NOASSERTION`.
- `downloadLocation`: `Distribution.Url` unless `NONE` or `NOASSERTION`.
- `copyrightText`: `Copyright` unless `NOASSERTION`.
- `packageFileName`: `FileName`.
- `licenseDeclared`, `licenseConcluded`: `DeclaredLicense`, `ConcludedLicense`; a missing value is NOASSERTION.
- `licenseComments`: `ConcludedProvenance` (see below).
- `externalRefs` `purl`, `cpe23Type`, `cpe22Type`: `Purl`, `Cpe` (the first of each); other references are counted.
- `attributionTexts`: `NoticeText`, the texts joined with a blank line [D25].
- `comment`: the `name=value` lines (see below).
- `hasFiles`: *contains* to each listed file.

`annotations` (other than the waiver annotations, see *Waiver annotations* below), `licenseInfoFromFiles` (other than
`NONE` and `NOASSERTION`) and the package details `summary`,
`sourceInfo`, `builtDate`, `releaseDate` and `validUntilDate` are counted per category.

| SPDX file | Model |
| --- | --- |
| `fileName` | `Path` without a leading `./` or `/` |
| `checksums` | `Hashes` (as for packages) |
| `fileTypes` | `Kinds` |
| `licenseConcluded` | `ConcludedLicense` |
| `copyrightText` | `Copyright` unless `NOASSERTION` |

The file annotations, contributors, attribution texts, `licenseInfoInFiles` (other than `NONE` and `NOASSERTION`),
comment, notice text and license comments are counted as `file details`.

##### Waiver annotations

The first thing that `ReadPackage` does with a package is to call `WaiverAnnotations.Extract` (decision D82; see
*FormatShared Design*). An annotation of the package is a recorded conformance waiver only in the form that the writer
emits: `annotationType` `REVIEW`, an `annotator` that is a `Tool:`, `Person:` or `Organization:` with a name, an
`annotationDate` of the SPDX form `yyyy-MM-ddTHH:mm:ssZ`, and a `comment` that starts with `sbommark:waiver:`. Its
`name=value` lines whose name starts with `sbommark:waiver:` become
properties of the component (`sbommark:waiver:SBMnnnn` for the reason, with the `:reviewed-by` and `:until` suffixes),
and the annotation is removed from the package. The annotator and the date are validated and not otherwise read, so the
writer and the reader agree exactly whoever the annotator is. The annotations that are left are counted as `annotations`
and kept in the bag of the package exactly as before, so a foreign annotation is neither lost nor taken for a waiver: an
`OTHER` annotation whose comment starts with the waiver prefix, or one with an invalid annotator or date, stays a
foreign annotation. Two annotations that record one rule with different content are the warning SBM1108: the first is
read and the other stays in the package as a foreign annotation. A package `comment` line with a waiver name is not a
waiver: the comment-line rule below leaves it as an unmapped comment line, so a hand-written comment cannot record one.
What a check does with a recorded waiver is in *Conformance Design*: it shows it and never applies it.

##### Comment lines and provenance

The package `comment` is split into lines; a line `name=value` whose name starts with one of the known prefixes
`sbommark:` or `bsi:` (`PropertyNames.KnownPrefixes`) is interpreted, and any other non-empty line makes the package
count once as `package comments`. A line whose name is a waiver property (`sbommark:waiver:*`) counts as such a line
too: a waiver is recorded in a `REVIEW` annotation only. Restricting the parsing to these prefixes keeps foreign
free-text comments from being mistaken for properties.

- `bsi:component:executable`, `bsi:component:archive`, `bsi:component:structured`: `Classification` (true for
  `executable`, `archive` and `structured`).
- `sbommark:supplierSource`: `Supplier.Source` (`inferred`, `embedded-sbom`, `decoration`, else `Declared`; when there
  is a supplier).
- `sbommark:sourceRepository`: `SourceRepository`.
- `sbommark:kind`: `Kind`, matched with `SpdxWriter.KindText`; an unknown value keeps the kind.
- `sbommark:homepage`, `sbommark:distribution`: `Homepage`, `Distribution.Url` (values that are not URLs).
- `sbommark:dependencyScope` with the value `build` or `development`: not a property; the scope of the plain
  `DEPENDS_ON` relationships that reach the component, applied in `Finish` [D70].
- Any other `sbommark:` or `bsi:` name: `Properties`.

In the `licenseComments`, the first line that starts with `sbommark:licenseProvenance=` gives the provenance. A
concluded expression gets the parsed provenance, or `Source` when the line is missing or unknown; a concluded license
that is not an expression has no provenance. License comments without that line are counted as `license comments`.
An invalid license expression becomes NOASSERTION with SBM1104 naming the element.

##### Relationships

Each item names the SPDX relationship and the model data that it gives:

- `documentDescribes`, `SPDXRef-DOCUMENT DESCRIBES X`, `X DESCRIBED_BY SPDXRef-DOCUMENT`: X in `DescribedKeys` (the
  union).
- `A CONTAINS B`, `B CONTAINED_BY A`, `hasFiles` of A: *contains* A to B.
- `A DEPENDS_ON B`: *depends-on* A to B, `Runtime`.
- `A STATIC_LINK B`, `A DYNAMIC_LINK B`: *depends-on* A to B, `Runtime`, and the component B gets the property
  `sbommark:linkage` with the value `static` or `dynamic` unless it has one (decisions D36 and D39); they are no longer
  counted as relationship types.
- `B DEPENDENCY_OF A`, `B RUNTIME_DEPENDENCY_OF A`, `B BUILD_DEPENDENCY_OF A`: *depends-on* A to B, `Runtime` (a Maven
  compile scope ships, SPDX clause 11).
- `B DEV_DEPENDENCY_OF A`, `B TEST_DEPENDENCY_OF A`, `B DEV_TOOL_OF A`, `B TEST_TOOL_OF A`: *depends-on* A to B,
  `Development`.
- `B BUILD_TOOL_OF A`: *depends-on* A to B, `Build` [D6].
- `X DEPENDS_ON NONE`: completeness statement: X known-empty (`Complete`).
- `X DEPENDS_ON NOASSERTION`: completeness statement: X has known unknowns (`Incomplete`).
- Any other type, or another type with the document, `NONE` or `NOASSERTION`: counted as `relationship types` (SBM2001
  on save).
- An endpoint `DocumentRef-...`: counted as `external document relationships`.

Relationship comments are kept. An edge from a file, or a *depends-on* edge to a file, breaks a model invariant and is
counted as `file relationships` instead.

##### Finish: file lists, describes default, comment scopes and completeness

- The package file lists become *contains* relationships.
- A document without any described element that has exactly one package and no files describes that package, as the
  SPDX validator assumes.
- **Scope of the dependencies of a component that does not ship** [D70]: every *depends-on* `Runtime` relationship
  without a source type (a plain `DEPENDS_ON`, not a link or `DEPENDENCY_OF`) to a component with the comment line
  `sbommark:dependencyScope` gets the scope of that line. The writer relates a build tool or a development dependency
  to its own dependencies with `DEPENDS_ON` and writes the line on a dependency that only such components reach, so the
  model reads back with the build or development scope, and what does not ship stays build-only in both formats.
- **Completeness** [D20]: `X DEPENDS_ON NONE` gives X `Complete` dependencies (known-empty); a `BUILD_TOOL_OF` or
  `DEV_DEPENDENCY_OF` toward X is kept as its build or development *depends-on*, because the writer states
  `DEPENDS_ON NONE` for a complete component that only tools relate to [D70]. `X DEPENDS_ON NOASSERTION`
  gives `Incomplete`, the explicit statement of known unknowns, whether or not X has *depends-on* relationships. A
  component without either statement keeps `Unknown`, with or without *depends-on* relationships and in every document:
  omitting `NONE` and `NOASSERTION` asserts neither the presence nor the absence of more relationships (SPDX clause
  11.1), so the reader never overstates completeness. The writer states nothing for an `Unknown` component, so that
  state, and `Incomplete` and a `Complete` component without dependencies, come back as written; the one exception
  is a `Complete` component with dependencies, which SPDX cannot state and which reads back `Unknown` (decision D20).

##### Document-level unmapped data

`annotations`, `snippets`, `externalDocumentRefs`, the deprecated `revieweds` of SPDX 2.2 and the document `comment`
are counted per category and kept as members of the document bag, together with the creators that are no tool or actor
(`creationInfo/creators`), the other members of `creationInfo` (`creationInfo/{member}`), the unknown members, and the
relationships that the model cannot hold under `relationships` (an array of SPDX relationships whose elements are the
keys of the model, `SPDXRef-DOCUMENT`, `NONE`, `NOASSERTION` or references into other documents).

##### Extension bags of packages, files and licenses

A package keeps `annotations` (the ones that are not waivers), `builtDate`, `releaseDate`, `validUntilDate`,
`licenseInfoFromFiles`, `attributionTexts`, `summary`, `sourceInfo`, the comment lines that are no property (`comment`),
the license comment lines other than the provenance (`licenseComments`), `downloadLocation` and `homepage` when they are
`NONE`, the checksums of algorithms outside the neutral set (`checksums`), the external references other than purl and
CPE (`externalRefs`) and its unknown members. A file keeps `annotations`, `comment`, `fileContributors`,
`attributionTexts`, `licenseInfoInFiles`, `noticeText`, `licenseComments`, the unsupported checksums and its unknown
members. An extracted license keeps its unknown members. Invalid hash values are counted and kept nowhere.

#### Error Handling

- `Read` throws `ArgumentNullException` when an argument is null.
- The deserializer throws `System.Text.Json.JsonException` when the JSON does not match the SPDX JSON types (a value
  of the wrong kind, an enumerated value outside the specification, or a null element in an array that the SPDX types
  define); `SbomDocument.Load` turns it into SBM1003, and wraps any other unexpected exception in SBM9001 (see *Api
  Design*). The reader deserializes with a read type description from `ModeledArrays.ReadTypeInfo` (see *FormatShared
  Design*), which refuses a null element in every list that the types define, while the extension members keep their
  null elements in the bag and are written back (decision D73).
- Mapping problems never fail the read: dangling references give SBM1101, duplicate SPDXIDs SBM1102, invalid
  license expressions SBM1104 and conflicting recorded waivers SBM1108, all warnings; unmapped data is counted.

#### Dependencies

- **Model** — `SbomModel`, `Component`, `FileEntry`, `Party`, `ExtractedLicense`, `LicenseValue`, `ContentHashes` and
  `ModelOrdering.Clean` (see *Model Design*).
- **Formats** — `DetectedFormat` from `FormatDetector`; `SpdxWriter.KindText` and `SpdxWriter.PhaseText`; and the
  shared helpers `PropertyNames`, `FormatText`, `KeyAllocator` and `WaiverAnnotations` (see *Formats Design*).
- **Api** — `DiagnosticList` for the load diagnostics (see *Api Design*).
- **SpdxJsonModel** — the SPDX JSON types and `SpdxJsonContext` (see *SpdxJsonModel Design*).

#### Callers

- **FormatRegistry** — the `SpdxJsonFormat` adapter calls `Read` for an SPDX document, on behalf of
  `SbomDocument.Load` (see *FormatRegistry Design* and *Api Design*).
