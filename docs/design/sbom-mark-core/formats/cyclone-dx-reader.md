### CycloneDxReader

![Formats Structure](FormatsView.svg)

#### Purpose

`CycloneDxReader` reads a CycloneDX 1.4, 1.5 or 1.6 JSON document into the neutral model. The document is
deserialized into SbomMark's own CycloneDX JSON types (`CdxBom`, see *CycloneDxJsonModel Design*) [D29] and mapped onto
the model: the metadata component is the subject, nested `file`
components become files of their parent, other nested components are contained by their parent, bundled top-level
components are recognized by the containment rule of [D14], compositions give completeness [D20], licenses keep their
acknowledgment and provenance [D23], and the BSI properties fill the BSI fields [D22]. Data that the model has no field
for is counted per category in `SbomModel.UnmappedCounts` and kept in the extension bags of the document, the component
or the file it belongs to [D21]. CycloneDX 1.7 documents read through the same types; the data that exists only in 1.7
is counted and not kept [D24].

The unit is in `CycloneDxReader.cs`. It holds the private nested class `ReadContext`, the state of one read. The unit
also uses the shared helpers of the FormatShared unit (see *FormatShared Design*).

#### Data Model

The reader is a stateless static class and is thread-safe; each read creates its own `ReadContext`:

- `_model`: `SbomModel` — the model under construction, with `Origin = Loaded`, `SourceFormat` from the detection and
  `SourceIdentity` = the source `serialNumber` and `version`.
- `_diagnostics`: `DiagnosticList` — the load diagnostics.
- `_keys`: `KeyAllocator` — allocates the element keys with the separator `#` (see *Formats Design*).
- `_containedByHints`: `Dictionary<string, HashSet<string>>` — the container keys that each component names in its
  `sbommark:containedBy` properties.
- `_scopes`: `Dictionary<string, DependencyScope>` — the scope that dependency edges to each component get, from its
  CycloneDX `scope` and its `sbommark:dependencyScope` property.
- `_assemblies`: `HashSet<string>` — the keys listed in any `assemblies` composition.

The returned model is not yet canonical; the caller canonicalizes it.

#### Key Methods

**Read**: Reads a detected CycloneDX document.

- *Parameters*: `DetectedFormat detected` — the detected format (CycloneDX 1.4 to 1.7) and the JSON text;
  `DiagnosticList diagnostics` — the list that receives the load diagnostics.
- *Returns*: `SbomModel` — the loaded model.
- *Preconditions*: Both arguments are not null; the format was detected by `FormatDetector`.
- *Postconditions*: Every reference in the model resolves; unmapped data is counted in `UnmappedCounts` and kept in the
  extension bags.

The read order matters and is fixed: the subject tree (`metadata.component` and its nested components), then the
top-level `components`, then the metadata, then all `compositions` (they decide how dependency edges read), then all
`dependencies`, and last the document-level unmapped data.

##### Elements and keys

- **Keys**: the key of an element is its `bom-ref` verbatim [D21]. An element without a `bom-ref` gets
  `component:{name}@{version}` or `file:{name}@{version}` (without `@{version}` when there is no version). A repeated
  `bom-ref` is renamed `{bom-ref}#2`, `#3` and so on, reported as SBM1102, and references to it resolve to the first
  element [D27].
- **Subject**: `metadata.component` becomes the subject and the only described key.
- **Nesting**: a nested `file` component becomes a `FileEntry` contained by its parent; a nested component of any other
  type becomes a component contained by its parent. A top-level `file` component is contained by the subject.
  Elements nested in a file belong to the file's container.
- **Files**: the path is the `name` without a leading `./` or `/`; the hashes, `copyright`, the first license entry
  (as the concluded license) and the BSI classification properties are read; a file has one license, so each further
  license entry is counted as `additional file licenses` (unrestored, reported by every save) instead of being dropped
  silently. The version, supplier, manufacturer,
  `bsi:component:filename` and `sbommark:versionSource` of a file are derived on write and are not read; other file
  properties are counted as `file properties`.

##### Metadata

Each item names the CycloneDX data and the model field that receives it:

- `metadata.timestamp`: `Timestamp` in UTC whole seconds.
- `metadata.lifecycles`: `Creation.Lifecycle` = the first phase.
- `metadata.tools` (legacy array, CycloneDX 1.4): `Creation.Tools` (name, version, vendor).
- `metadata.tools.components` (1.5 and later): `Creation.Tools`; the vendor is the manufacturer name, else the supplier
  name, else the group.
- `metadata.tools.services`: counted as `tool services`.
- `metadata.manufacturer`: `Creation.Organizations`.
- `metadata.authors`: `Creation.Persons` (name, or the email when the name is missing).
- `metadata.manufacture` (deprecated): the subject's `Manufacturer` when unset.
- `metadata.supplier`: the subject's `Supplier` when unset.
- `metadata.properties` `sbommark:generationContext`: `Creation.Context`; other metadata properties are counted.
- `metadata.licenses`: counted as `metadata licenses`.

The deprecated `manufacture` field and the deprecated component `author` text are read on purpose; the reads are
wrapped in a `CS0618` warning suppression.

##### Components

Each item names the CycloneDX data and the model field that receives it:

- `type`: `Kind` (every 1.6 type; a missing type reads as `Library`).
- `group`, `name`, `version`, `description`, `copyright`, `purl`, `cpe`: the same-named fields.
- `supplier`, `manufacturer`: `Supplier`, `Manufacturer` (organizations; name, first URL, first email).
- `authors`: `Originators` (persons).
- `author` (deprecated text): one organization originator when there are no `authors`.
- `hashes`: `Hashes`; algorithms outside the neutral set count as `hash algorithms`, invalid values as `invalid hashes`.
- `externalReferences` `distribution`, `vcs`, `website`: `Distribution` (URL and hashes), `SourceRepository`, `Homepage`
  (the first of each type); a `source-distribution` reference is the `SourceRepository` when there is no `vcs`
  reference; other references are counted.
- `bsi:component:filename`: `FileName`.
- `bsi:component:executable`, `archive`, `structured`: `Classification` (true for `executable`, `archive` and
  `structured`).
- `bsi:component:effectiveLicense`: not read; it is derived from the concluded license on write. The earlier spelling
  of the name is read and ignored in the same way, so a re-saved document has only the spelling of the guideline.
- `sbommark:kind`: `Kind` = `Archive` for `archive`, else `Other`.
- `sbommark:supplierSource`, `sbommark:supplierKind`: `Supplier.Source` (`inferred`, `embedded-sbom`, `decoration`, else
  `Declared`),
  `Supplier.Kind` (when there is a supplier).
- `sbommark:licenseProvenance`: `ConcludedProvenance`.
- `sbommark:noticeText`: `NoticeText`.
- `sbommark:containedBy`: a containment hint (see below).
- `scope` and `sbommark:dependencyScope`: the scope of edges to the component: `excluded` gives `Development` when the
  property is `development`, else `Build`; any other scope gives `Runtime` (`optional` is not evidence that a component
  does not ship). The model keeps the scope on relationships only, so after the dependencies are read,
  `ApplyComponentScopes` gives every `excluded` component that no relationship reaches one depends-on relationship with
  that scope from the subject [D58]. That is the relationship that the conformance rules, the report and both writers
  already understand: CycloneDX writes `scope: excluded` and a dependency entry again, and SPDX, which has no scope on
  a component, writes `BUILD_TOOL_OF` or `DEV_DEPENDENCY_OF`. A document without a subject, and an excluded component
  that only a contains relationship reaches (a contained component ships with its container), cannot carry the scope:
  it is counted as `component scope` (unrestored). A component that a depends-on relationship reaches is not touched,
  and neither is the subject.
- Other properties: `Properties`; a repeated name keeps the first value and counts as `repeated properties`. The
  properties `sbommark:waiver:*`, which record the conformance waivers of a component (decision D82), are other
  properties: they are read into `Properties`, where `WaiverEngine.Recorded` lists them for a check, which shows them
  and never applies them. A repeated waiver property whose value differs from the first is the load warning SBM1108; an
  identical repeat is silent. The repeated property is kept as unmapped data as for every repeated property.

`pedigree`, `evidence`, `releaseNotes`, `modelCard`, `cryptoProperties`, `data`, `swid`, `signature` and `publisher`
are counted per category.

##### Licenses

- An entry's acknowledgment is the `acknowledgement` of its license object or expression; an entry without one
  (CycloneDX before 1.6) counts as declared.
- A license `id` and an `expression` are parsed as SPDX license expressions. A named license whose name is `NONE`,
  `NOASSERTION` or a `LicenseRef-` identifier is parsed as such; a single `LicenseRef-` records its text as an
  extracted license.
- Any other named license becomes `LicenseRef-{sanitized name}`, where every character other than a letter, a digit,
  `.` or `-` becomes `-`, with an extracted license that keeps the original name and the text. A text with the
  encoding `base64` is decoded as UTF-8; other texts are kept as written.
- A license `id` with a listed identifier and an attached `text` whose content type is absent or `text/plain` is the
  text of the component that carries it [D77, D84]: `SbomModel.SetLicenseText` records the entry
  `LicenseRef-sbommark-text-{identifier}-{hash}` and the component property `sbommark:licenseText`, so no other
  component with that identifier gets the text, equal texts share one entry and a round trip through SPDX is exact. A
  text of another content type is ignored, the first text of a component wins, and a `sbommark:licenseText` property
  of the document is not read (the link is derived from the text). A CycloneDX document of SbomMark 0.4.0 carries the
  text on the license of every component it was copied to; each is attributed to the component that carries it.
- Several entries of one acknowledgment are joined with AND, because each of them applies; NOASSERTION entries are
  skipped, and a set without an expression is NONE when any entry is NONE, else NOASSERTION.
- The provenance comes from `license.properties[{sbommark:licenseProvenance}]` of a concluded license object, or from
  the component property of the same name. A concluded expression without a provenance gets `Source`, because it was
  concluded by the source document; a concluded license that is not an expression has no provenance.
- An invalid expression becomes NOASSERTION with SBM1104 naming the element.
- CycloneDX 1.6 allows either license objects or exactly one expression, and each entry is an object or an expression,
  never both. A component or file with more than one entry and at least one expression, or with an entry that holds
  both a license object and an expression, is reported as SBM1107 naming the element [D57]. A component still keeps
  every license by the rules above (an entry with both counts as two entries: the expression with the acknowledgement of
  the entry, and the object with its own), so the license information stays whole for `check`; the warning says that the
  source is not valid (dropping or rejecting the licenses instead would give NOASSERTION and false conformance
  findings). A file has one license: it keeps the first entry (the expression of an entry with both), and each further
  entry is counted as `additional file licenses`.
- A file with `scope: excluded` is counted as `component scope` (unrestored), like an excluded component that cannot
  carry the scope: the scope of the model belongs to relationships between components, which a file has none of [D58].

##### Relationships and completeness

- **Compositions** are read before the dependencies. `complete` gives `Complete`, `unknown` and `not_specified` give
  `Unknown`, and every other aggregate gives `Incomplete`. `assemblies` set the content completeness of the listed
  components and add them to `_assemblies`; `dependencies` set their dependency completeness. Unlisted components keep
  `Unknown`. Vulnerability compositions are counted.
- **Containment of top-level components** [D14]: the writer places a bundled component at top level, lists it in its
  container's `dependsOn`, lists the container in an `assemblies` composition and marks the component with
  `sbommark:containedBy={container}`. The reader realizes the D14 rule by reversing exactly this: a dependency edge
  A to B reads as *contains* A to B plus *depends-on* A to B with the `Runtime` scope when A is listed in an assembly
  composition and B carries `sbommark:containedBy=A`. Both conditions are required, so an ordinary dependency of an
  assembly is not mistaken for content.
- **Other dependency edges** read as *depends-on* with the scope recorded for the target (`Runtime` when the target has
  none).
- An edge from or to a file is counted as `file dependencies`; `provides` entries are counted as
  `provides relationships`.
- A reference that names no element is dropped with SBM1101 naming the reference.

##### Document-level unmapped data

`services`, `vulnerabilities`, `annotations`, `formulation`, `declarations`, `definitions`, the document `signature`,
the document `externalReferences`, the document `properties` and `citations` are counted per category (reported as
SBM2006 on a save in the other family) and kept as members of the document bag, together with the members that the
types do not declare (such as `$schema`). The metadata that the model has no field for is kept under the names
`metadata/licenses`, `metadata/properties` (the properties other than the generation context), `metadata/lifecycles`
(the lifecycles other than the one read), `metadata/supplier`, `metadata/tools/services`, `metadata/tools/components`
and `metadata/{member}`. The compositions about vulnerabilities or with extra members are kept under `compositions`,
and the dependency entries with `provides` or extra members under `dependencies`, as entries without their targets.

##### Extension bags of components and files

A component or file keeps `pedigree`, `evidence`, `releaseNotes`, `modelCard`, `swid`, `signature`, `data`,
`cryptoProperties`, `publisher` and its unknown members as members of its bag, plus `properties` (the repeated and
unnamed ones that the model did not take) and `externalReferences` (the ones other than `distribution`, `vcs`,
`source-distribution` without a `vcs` reference, and `website`, and repeated ones) as arrays of the unmapped items. The
hashes of algorithms outside the neutral set (Streebog) and invalid hash values are counted and kept nowhere
(`SbomModel.UnrestoredCategories`).

##### CycloneDX 1.7

For a 1.7 document the data that 1.6 cannot hold is counted in the category `CycloneDX 1.7 only data` and left out of
the bags: `citations`, `formulation`, `metadata.distributionConstraints`, the component members `isExternal`,
`versionRange`, `patentAssertions` and `cryptoProperties`, `patentAssertions` of services, `definitions.patents`,
external references of the types `patent`, `patent-family`, `patent-assertion` and `citation` and the `properties` of an
external reference, and `expressionDetails` and `licensing` of license expressions. The category is unrestored, so every
save reports it.

#### Error Handling

- `Read` throws `ArgumentNullException` when an argument is null.
- The deserializer throws `System.Text.Json.JsonException` when the JSON does not match the CycloneDX JSON types (a
  value of the wrong kind, a timestamp that is not a date and time, an enumerated value outside the specification, or a
  null element in an array that the CycloneDX types define); `SbomDocument.Load` turns it into SBM1003. The reader
  deserializes with a read type description from `ModeledArrays.ReadTypeInfo` (see *FormatShared Design*), which refuses
  a null element in every list that the types define, the legacy tools included, while the extension members keep their
  null elements in the bag and are written back (decision D73). The timestamp converter parses with `DateTime.TryParse`
  and throws `JsonException` itself, so a damaged timestamp is a value of the wrong type (decision D73). Any other
  unexpected exception, such as a `FormatException` for an invalid `base64` license text, is wrapped in SBM9001 by
  `SbomDocument.Load` (see *Api Design*); the fuzz campaign treats every SBM9001 as a defect.
- A list of licenses is joined with `LicenseExpression.Join`, a balanced conjunction, so a component with thousands of
  licenses is read and written without deep recursion (decision D73).
- Mapping problems never fail the read: dangling references give SBM1101, duplicate `bom-ref` values SBM1102 and invalid
  license expressions SBM1104, a licenses array of mixed form SBM1107 and conflicting repeated waiver properties
  SBM1108, all warnings; unmapped data is counted.

#### Dependencies

- **Model** — `SbomModel`, `Component`, `FileEntry`, `Party`, `LicenseValue`, `LicenseExpression` and `ContentHashes`
  (see *Model Design*).
- **Formats** — `DetectedFormat` from `FormatDetector`, and the shared helpers `PropertyNames`, `FormatText` and
  `KeyAllocator` (see *Formats Design*).
- **Api** — `DiagnosticList` for the load diagnostics (see *Api Design*).
- **CycloneDxJsonModel** — the CycloneDX JSON types and `CycloneDxJsonContext` (see *CycloneDxJsonModel Design*).

#### Callers

- **FormatRegistry** — the `CycloneDxJsonFormat` adapter calls `Read` for a CycloneDX document, on behalf of
  `SbomDocument.Load` (see *FormatRegistry Design* and *Api Design*).
