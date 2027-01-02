## Formats

![Formats Structure](FormatsView.svg)

### Overview

The `Formats` subsystem is the only part of SbomMarkCore that knows the SBOM file formats. It detects the format of a
file from its content, reads CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3 into the neutral model, and writes the model as
CycloneDX 1.6 and SPDX 2.3 JSON. Both writers produce their format natively from the same model; no format is converted
into the other. CycloneDX 1.7 input is read and written as 1.6 [D24].

The formats are read and written through SbomMark's own data types of CycloneDX JSON and SPDX JSON, authored from the
official schemas and serialized with System.Text.Json source generation; no third-party SBOM format library is used
[D29]. This document describes the designed state of the subsystem for all PRs. The ten units are implemented and
have their own unit design documents: *FormatDetector Design*, *FormatRegistry Design*, *CycloneDxWriter Design*,
*CycloneDxReader Design*, *SpdxWriter Design*, *SpdxReader Design*, *JsonOutput Design*, *CycloneDxJsonModel Design*,
*SpdxJsonModel Design* and *FormatShared Design*. The CycloneDX 1.7 reader, the restore of the extension
bags by the same-family writers, and the signature handling are part of the subsystem [D21, D24]; the projection for
Conformance arrives with the Conformance subsystem.

### Interfaces

The Formats subsystem is internal. It provides:

- **Detect**: determines the format family and version from the JSON content (the SPDX `spdxVersion` is probed in the
  raw JSON first), never from the file name. Unsupported content gives SBM1002 to SBM1004.
- **Read**: a detected document becomes a neutral model, with load diagnostics (SBM11xx). Foreign data with no neutral
  field is counted per category in `SbomModel.UnmappedCounts` and kept in the extension bags [D21].
- **Write**: a neutral model becomes the JSON text of a CycloneDX 1.6 or SPDX 2.3 document, with diagnostics (SBM20xx)
  for every kind of data the target format cannot carry.
- **Normalize**: the JSON text becomes deterministic bytes.
- **Projection** (designed for the Conformance subsystem): the CycloneDX writer's field placement is made available to
  Conformance, so that the BSI rules check what is written.

It consumes the Model subsystem (the model types, `SbomIdentity`, `ModelOrdering` and the extension bag),
System.Text.Json (part of the framework), and the
diagnostic catalog of the Api subsystem (`DiagnosticCatalog`, `DiagnosticList` and `SbomException`, see *Api
Design*). The caller is `SbomDocument` (load and save); Packaging (embedding and verification) and
Conformance (the projection) are designed callers.

### Design

#### Collaboration

A load runs `FormatDetector.Detect` on the raw bytes, which accepts a family and version only when `FormatRegistry`
has a reader for it, then the registry's reader adapter of the detected format (`CycloneDxReader.Read` or
`SpdxReader.Read`). A save takes the registry's writer adapter of the requested `SbomFormat`, canonicalizes the model
with `ModelOrdering`, derives the identity with `SbomIdentity` (`ForGenerated` or `ForLoaded`, see *SbomIdentity
Design*), calls the adapter (`CycloneDxWriter.Write` or `SpdxWriter.Write`) with that identity, and writes the text
through `JsonOutput.Write`. `SbomDocument` orchestrates both sequences and adds the version upgrade
information diagnostics (SBM1103, SBM1105) (see *Api Design*).

#### Shared helpers

`FormatShared.cs` holds the helpers that the readers, the writers and the format models share: the property names and
values that they exchange (`PropertyNames`), the text conversions and the reporting of unmapped data (`FormatText`), the
mapping of the SPDX relationship types (`SpdxRelationshipTypes`), the allocation of unique element keys
(`KeyAllocator`), the converter bases of the enumerated values (`EnumeratedStringConverter` and
`EnumeratedStringListConverter`) and the JSON helpers of the extension bags (`BagJson`). `WaiverAnnotations` (file
`WaiverAnnotations.cs`, decision D82) is also part of the unit: it moves the conformance waivers of a component to and
from the annotations of an SPDX package; it reads only the annotations of the recorded form and reports conflicting
records (SBM1108). They are the unit
`FormatShared` (see *FormatShared Design*), which the six units that use them (CycloneDxWriter, CycloneDxReader,
SpdxWriter, SpdxReader, CycloneDxJsonModel and SpdxJsonModel) depend on.

#### Format models and adapters

- **Format models**: `CycloneDxJsonModel` holds SbomMark's own CycloneDX JSON types, authored from the official
  CycloneDX 1.6 schema, and `SpdxJsonModel` the SPDX JSON types, authored from the official SPDX 2.3 schema; each has a
  System.Text.Json source-generated context (see *CycloneDxJsonModel Design* and *SpdxJsonModel Design*). The types hold
  only what the readers read and the writers write; every other member is kept with its raw JSON in the `Extensions` of
  the type, for the round trip [D21]. Enumerated values are strings in their specification spelling.
- **Writers**: the CycloneDX writer always writes 1.6, and the SPDX writer sets `spdxVersion` to `SPDX-2.3` and
  `dataLicense` to `CC0-1.0`. The declaration order of the model types is the output order, the default JavaScript
  encoder escapes non-ASCII and HTML-sensitive characters, and `JsonOutput` normalizes the line endings (experiment E8).
  The output is byte-identical to the output of the CycloneDX library implementation that the models replaced; golden
  files generated with that implementation pin the bytes and diagnostics on `net10.0` and `net11.0` [D29].
  The schema validity of the output is checked in the tests with the official schemas, and `pyspdxtools` is the SPDX
  validity gate in CI.
- **Adapters and registry**: `FormatRegistry` lists one adapter per serialization: `CycloneDxJsonFormat` (reads
  CycloneDX 1.4 to 1.7, writes 1.6) and `SpdxJsonFormat` (reads SPDX 2.2 and 2.3, writes 2.3). Each adapter implements
  the internal `IFormatReader` and `IFormatWriter` interfaces over the reader and writer units. The registry is the
  extension point for new serializations [D29]: CycloneDX XML or SPDX 3.0.1 JSON-LD is one new adapter over the same
  neutral model plus one registry entry. Reading a new serialization needs no public API change (the detector already
  recognizes SPDX 3 JSON-LD; CycloneDX XML adds a content sniff and an encoding member on the internal `FormatId`);
  writing it needs one additive `SbomFormat` member, which a later PR adds (see *FormatRegistry Design*).
- **Reading parity**: every schema-valid document reads to the same model, with the same diagnostics, as with the
  library implementation. Property names match case-sensitively; enumerated values match in any letter case, and with a
  hyphen or an underscore where the previous implementation accepted both (not for composition aggregates and the SPDX
  relationship types, purposes and file types); the CycloneDX metadata tools are read as the 1.4 array or the 1.5
  object; a CycloneDX timestamp is parsed with the invariant culture and an SPDX creation time as ISO 8601; and members
  that the types do not declare are kept, not reported.
- **Intended deviations** (schema-invalid input only): numeric strings and JSON integers for enumerated values are
  rejected (SBM1003) instead of being mapped; a missing required enumerated value (for example a checksum without an
  algorithm) reads as absent instead of the first value of the library enumeration; the content of sections that
  SbomMark only counts (services, vulnerabilities, annotations, SWID tags and similar) is not validated, so invalid
  content there no longer fails the load; CycloneDX dependency entries must be objects; a null `spdxElementId` or
  `relatedSpdxElement` is reported as a dangling reference instead of failing with SBM9001; and the detail text of
  SBM1003 names the JSON path and SbomMark's own type instead of the library type.

#### Format detection

`FormatDetector` reads the JSON and decides the family: a CycloneDX document has `bomFormat` and `specVersion`; an
SPDX 2.x document has `spdxVersion`; an SPDX 3 document is JSON-LD with `@context` or `@graph`. The version is
read from the raw JSON before deserializing, so that one set of data types per family serves every supported version.
A version is supported when `FormatRegistry` has a reader for it. Invalid JSON, a non-SBOM document and an unsupported
version (CycloneDX before 1.4 and after 1.7; SPDX other than 2.2 and 2.3, including SPDX 3) produce SBM1002 to
SBM1004 (see *FormatDetector Design*).

#### CycloneDX 1.6 writer: document level

- **Format and version** (no model field) maps to `bomFormat` and `specVersion: "1.6"`: always 1.6 [D24].
- **Identity** maps to `serialNumber` and `version`; the identity is derived by `SbomIdentity` on save (see
  *SbomIdentity Design*).
- **Timestamp** maps to `metadata.timestamp`, formatted `yyyy-MM-ddTHH:mm:ssZ`.
- **Lifecycle** maps to `metadata.lifecycles[{phase}]`.
- **Tools** map to `metadata.tools.components[]` (`type: application`, name, version, manufacturer).
- **Organizations[0]** maps to `metadata.manufacturer {name, url[], contact[{email}]}`, the BSI SBOM creator; further
  organizations give SBM2013.
- **Persons** map to `metadata.authors[]`.
- **Context and Comment**: the context maps to `metadata.properties[{sbommark:generationContext}]`; the comment is
  dropped with SBM2014.
- **Subject** maps to `metadata.component` (plus `metadata.supplier`); extra described elements give SBM2005.

#### CycloneDX 1.6 writer: components

- **Component.Key** maps to `bom-ref` (unique; enforced) [D27].
- **Kind** maps to `type`: every 1.6 type; Archive and Other become `library` plus the property `sbommark:kind=archive`
  or `sbommark:kind=other`.
- **Group, Name, Version, Description, Copyright, Purl and Cpe** map to the same-named fields.
- **Supplier** maps to `supplier {name, url[], contact[]}`; `Source=Inferred` adds the property
  `sbommark:supplierSource=inferred` [D11] (`embedded-sbom` for a supplier taken from an embedded SBOM [D63],
  `decoration` for a supplier that a decoration set [D65]), and a person supplier adds `sbommark:supplierKind=person`.
- **Manufacturer** maps to `manufacturer {name, url[], contact[]}` (BSI).
- **Originators** map to `authors[]`.
- **Hashes** map to `hashes[]`.
- **Distribution** maps to `externalReferences[{type: distribution, url, hashes}]` when a URL is known. Without a URL
  the hashes stay in `hashes`, and the BSI check flags it.
- **SourceRepository and Homepage** map to `externalReferences[{type: vcs}]` (also written as `source-distribution`, the
  BSI source code URI) and `externalReferences[{type: website}]`.
- **FileName and Classification** map to the `properties` `bsi:component:filename`, `bsi:component:executable`
  (`executable` or `non-executable`), `bsi:component:archive` (`archive` or `no archive`) and
  `bsi:component:structured` (`structured` or `unstructured`), the literals of the BSI CycloneDX property taxonomy,
  confirmed in PR 3. Every known value is written [D22].
- **ConcludedLicense** (an expression) also maps to the property `bsi:component:effectiveLicense`, whose value is the
  concluded expression: the concluded license is the license under which the component is distributed [D23].
- **Properties** map to `properties[]`. **NoticeText** maps to the property `sbommark:noticeText` [D25].
- **FileEntry** maps to a component with `type: file`, `name` = Path, `version` = the container version plus
  `sbommark:versionSource=container`, supplier and manufacturer = the container's, `hashes`, the concluded license and
  the BSI properties. File kinds are dropped with SBM2015.

#### CycloneDX 1.6 writer: licenses

- **Declared** maps to a `licenses` entry with `acknowledgement: declared`.
- **Concluded** maps to a `licenses` entry with `acknowledgement: concluded` and the provenance
  `sbommark:licenseProvenance` [D23]: on a license object it is a `license.properties` entry; a concluded compound
  expression has no properties in CycloneDX 1.6, so its provenance is a component property instead.
- **A single listed id** maps to `license{id}`; when the component has a text for the identifier (a decoration took it
  from a license file of the package [D77]) the first license object of the component that names it also carries
  `text{content, contentType: "text/plain"}`. The text belongs to that component alone: another component with the same
  identifier gets none, and the link property `sbommark:licenseText` is not written [D84].
- **A single `LicenseRef-`** maps to `license{name: "LicenseRef-...", text{content, contentType: "text/plain"}}`; the
  text is kept.
- **NONE** maps to a license named `NONE`; NOASSERTION gives no entry.
- **A compound expression** maps to `expression` (one entry only, a schema rule). When the declared and the concluded
  licenses both give an entry and either of them is an expression, the concluded one is kept and the declared one is
  dropped (SBM2003), except for conjunctions: when both licenses are a single identifier or an `AND` of identifiers
  (`LicenseRef-` included, no `OR`, `WITH` or `+`) and one is an `AND`, each identifier becomes a license object with
  its acknowledgement, so the declared license is kept and the reader returns the same expressions [D56]. A compound
  expression with a `LicenseRef-` loses that text (SBM2004).

#### CycloneDX 1.6 writer: relationships

- **contains (C to a file)**: the file is nested in C's `components[]` (the subject: `metadata.component.components`)
  [D14]. A file with several containers is nested under the first one (SBM2007).
- **contains (C to a component X)**: X is at top level; C's `dependencies[].dependsOn` includes X;
  C is listed in an `assemblies` composition; X carries `sbommark:containedBy=C`, the hint that lets the reader
  recognize the containment [D14].
- **depends-on** maps to `dependencies[{ref, dependsOn}]`, one entry per component, including empty ones.
- **derived-from (D to O)**: O is listed in D's `dependencies[].dependsOn` (so CycloneDX tools see the origin, and O is
  `required`), and D carries `sbommark:derivedFrom=O`, the hint that lets the reader tell the edge from a plain
  dependency [D60]. `pedigree.ancestors` is not used: its members are components, not references, and a component
  cannot repeat the `bom-ref` of the top-level origin.
- **Scope**: the target gets `scope: required` if any Runtime (or contains, or derived-from) edge reaches it; otherwise
  `scope: excluded`
  plus `sbommark:dependencyScope=build` if a Build edge reaches it, else `development`. The precedence is runtime over
  build over development. Mixed scopes give SBM2008.
- **Completeness** maps to `compositions`: one per (aggregate, kind) group, `complete`, `incomplete` or `unknown`,
  listing `dependencies` refs (dependency completeness) and `assemblies` refs (content completeness) [D20].
- **Relationship.Comment** has no CycloneDX field on a dependency. The comments of the relationships that start at a
  component are written as its property `sbommark:relationshipComments`, a JSON array of `{kind, to, comment}` objects
  in the order of target key, kind and comment, and the reader applies them to the relationships again [D59]. SBM2002
  is not raised any more.
- **Unmapped source data** is reported on every save (see *Extension handling in the writers*).

#### CycloneDX reader (1.4 to 1.7)

- **`specVersion` 1.4 to 1.7** maps to SourceFormat [D24]; other values give SBM1004.
- **`metadata.component` and nested components**: the subject. Nested `file` components become files contained by the
  subject; other nested components become *contains* relationships.
- **Top-level `components`** map to Component; a top-level `file` is contained by the subject.
- **`dependencies` A to B, where A is listed in an `assemblies` composition and B carries `sbommark:containedBy=A`**,
  maps to contains(A to B) plus depends-on Runtime. This is how the reader realizes the [D14] rule: the composition
  alone cannot tell content from an ordinary dependency of the container, so the reader requires both the assembly
  composition and the containment hint that the writer puts on the bundled component.
- **Other `dependencies`** map to depends-on, with the scope from B's `scope` (`excluded` becomes Build, or Development
  when B's `sbommark:dependencyScope` property says `development`). A dependency from A to B where A carries
  `sbommark:derivedFrom=B` maps to derived-from(A to B) instead [D60]; when the same pair is also contained, the entry
  is explained by both hints and reads as contains and derived-from only, without the runtime depends-on of D14 [D60],
  and `sbommark:relationshipComments` of a
  component is applied to its relationships after the dependencies are read; a malformed value, or a comment for an
  edge that the document does not have, is counted as unmapped [D59].
- **`compositions`** map to Completeness (unlisted elements are Unknown).
- **`metadata.tools`** (legacy or 1.5 and later) maps to Tools (tool services are counted as unmapped). The tool
  components of 1.5 and later are kept whole in the bag and written back for the tools that remain.
- **`metadata.manufacturer` and `metadata.authors`** map to Organizations and Persons.
- **`metadata.manufacture`** (deprecated) maps to the subject's Manufacturer; the deprecated component `author` text
  maps to an originator. Both are read under a `CS0618` warning suppression.
- **`metadata.supplier`** maps to the subject's Supplier if it is unset; the entity is kept in the bag and written
  back while it still describes the subject supplier.
- **`licenses`** (id, name plus text, expression, acknowledgement, properties) map to Declared and Concluded (plus
  provenance); several entries of one acknowledgment are joined with AND; a named license without an id becomes a
  `LicenseRef-` plus an ExtractedLicense with its text; the plain `text` of a license with a listed `id` is the text of
  the component that carries it [D77, D84]: it becomes an entry `LicenseRef-sbommark-text-{identifier}-{hash}` that the
  component names in its property `sbommark:licenseText`, and no other component gets it (the first text of a component
  wins). A foreign `sbommark:licenseText` property is not read.
- **externalReferences `distribution`, `vcs` and `website`** map to Distribution, SourceRepository and Homepage; a
  `source-distribution` reference is the SourceRepository when the component has no `vcs` reference. Other references
  are unmapped.
- **`bsi:*` properties** map to FileName and Classification; `bsi:component:effectiveLicense` is derived on write and
  is not read.
- **`services`, `vulnerabilities`, `annotations`, `formulation`, `declarations`, `definitions`, `signature`,
  `pedigree`, `evidence` and similar** are unmapped: counted, and carried by the extension bags (signature rules:
  [D21]). The members that the types do not declare, the properties and external references that the model did not
  take, the `provides` of a dependency and the compositions about vulnerabilities are carried too.
- **CycloneDX 1.7 only data** is counted in the category `CycloneDX 1.7 only data` and is not carried, because 1.6
  cannot hold it [D24]: the top-level `citations` and `formulation`, `metadata.distributionConstraints`, the component
  members `isExternal`, `versionRange`, `patentAssertions` and `cryptoProperties`, `patentAssertions` of services,
  `definitions.patents`, external references of the types `patent`, `patent-family`, `patent-assertion` and `citation`
  (and the `properties` of an external reference), and the `expressionDetails` and `licensing` of license
  expressions. The Streebog hashes are counted as `hash algorithms`.
- A dangling reference is dropped (SBM1101); a duplicate `bom-ref` is renamed (SBM1102); a CycloneDX 1.4 or 1.5 source
  that is later written as 1.6 gives SBM1105, and a 1.7 source gives SBM1106.

#### SPDX 2.3 writer: document level

- **Format** (no model field) maps to `spdxVersion: SPDX-2.3`, `dataLicense: CC0-1.0` and
  `SPDXID: SPDXRef-DOCUMENT`; the writer always sets all three.
- **Identity** maps to `documentNamespace`; the identity is derived by `SbomIdentity` on save (see *SbomIdentity
  Design*).
- **Timestamp** maps to `creationInfo.created`, in whole seconds (`pyspdxtools` rejects fractions). A model without a
  timestamp (a loaded CycloneDX document without one) gets the Unix epoch, because SPDX requires the field and the
  output must stay deterministic.
- **Creators** map to `creators[]`: `Organization: X (email)`, `Person: ...` and `Tool: name-version`; a model without
  creators gets `Tool: SbomMark`. Creator URLs have no SPDX field.
- **License list version** maps to `licenseListVersion`, the `major.minor` version of the embedded SPDX License List.
- **Lifecycle, Context and Comment** map to `creationInfo.comment` (the CISA generation context).
- **DescribedKeys** map to `DESCRIBES` relationships only; `documentDescribes` is not written (deprecated in the 2.3
  schema). The reader reads both.
- **Unmapped source data** is reported on every save (see *Extension handling in the writers*).

#### SPDX 2.3 writer: packages and files

- **Component** maps to `packages[]`, with the SPDXID
  `SPDXRef-Package-{sanitize(name)}-{sanitize(version)}-{hash8(key)}`, where `hash8` is the first eight hexadecimal
  digits of the SHA-256 of the key, or the loaded SPDX id verbatim. Files get
  `SPDXRef-File-{sanitize(leaf)}-{hash8(key)}`. `SPDXRef-DOCUMENT` is reserved and collisions get the suffix `-n`
  [D27, D28].
- **Supplier and Originators** map to `supplier` and `originator`. A Manufacturer becomes `originator` when there are
  no originators; an inferred supplier is noted in `comment`. Extra originators are dropped (SBM2010).
- **Version, Hashes, Homepage, Description and Copyright** map to `versionInfo`, `checksums`, `homepage`, `description`
  and `copyrightText`; a home page that is not an `http` or `https` URL goes to `comment`.
- **Distribution.Url** maps to `downloadLocation` (otherwise `NOASSERTION`; a value that is not a URL goes to
  `comment`).
- **FileName** maps to `packageFileName`.
- **Declared and Concluded** map to `licenseDeclared` and `licenseConcluded`; the provenance goes to `licenseComments`
  as an explanatory sentence plus the line `sbommark:licenseProvenance={value}` [D5, D23].
- **Purl and Cpe** map to `externalRefs` (PACKAGE-MANAGER purl, and SECURITY cpe23Type or cpe22Type).
- **Kind** maps to `primaryPackagePurpose`; kinds that exist only in CycloneDX 1.6 become OTHER plus the comment line
  `sbommark:kind={type}` and SBM2018. The data kind is the exception [D59]: it is also OTHER plus the kind line, but
  the report is the information SBM2019, because SPDX 2.3 has no data purpose (`FILE` is a single independently
  distributable file and `ARCHIVE` a bundle of files, and an embedded resource is neither), the kind survives in the
  comment, and the reader restores it, so nothing is lost.
- **Properties, Classification and SourceRepository** map to `comment` as sorted `name=value` lines, except the
  `sbommark:waiver:*` properties, which are not written to the comment (see the next item). **NoticeText**
  maps to `attributionTexts` [D25].
- **Waivers** (the `sbommark:waiver:*` properties, decision D82) map to `annotations[]` of the package, one annotation
  for each waived rule: `annotationType` `REVIEW`; `annotator` `Person: {reviewed-by}` when a reviewer is recorded and
  `Tool: SbomMark` otherwise; `annotationDate` the creation time of the document in whole seconds UTC
  (`1970-01-01T00:00:00Z` when the model has none); and `comment` the `name=value` lines of the waiver (the reason, the
  reviewer and the expiry), sorted, joined by a line feed. The annotations are appended after the annotations that a
  same-family save restored from the extension bag, in rule order. SPDX has no component property, and an annotation
  records who reviewed a package and when.
- **contains (C to files)** maps to `hasFiles`, `filesAnalyzed: true` and a `packageVerificationCode` (optional in 2.3;
  emitted). A file without SHA-1 is dropped (SBM2011); its package gets `filesAnalyzed: false` without its file
  relationships, because the validator forbids `CONTAINS` to files when `filesAnalyzed` is false (SBM2012).
- **A component without files** gets `filesAnalyzed: false` and no verification code.
- **contains (C to a component)** maps to `CONTAINS`.
- **FileEntry** maps to `files[]` with `fileName` `./{Path}`, `checksums` (SHA-1, SHA-256 and SHA-512 for generated
  files), `fileTypes`, `licenseConcluded` and `copyrightText`.
- **ExtractedLicenses** map to `hasExtractedLicensingInfos[]` with the actual `extractedText` [D5]; a reference whose
  source provided no text gets a placeholder text that says so, because the validator rejects undefined references. The
  text of a listed license identifier (a decoration took it from a license file of the package [D77]) has no place in
  SPDX 2.3, so it is an entry `LicenseRef-sbommark-text-{identifier}-{hash}` (the first 12 hex digits of the SHA-256 of
  the text) with the identifier as its `name`, which no license expression refers to: the package of each component
  that has the text records the entry in its comment line `sbommark:licenseText={entry}`, identical texts share one
  entry, and an entry that no component names is not written [D84]. The reader takes an entry of that shape, whose hash
  matches its text, as the text of the packages that name it. An entry `LicenseRef-sbommark-text-{identifier}` without a
  hash, the shape of SbomMark 0.4.0, is a text that belongs to no component: it is read under the identifier, written
  again unchanged, counted as `license texts without a component` and so reported as SBM2006 in a CycloneDX save.

#### SPDX 2.3 writer: relationships

- **depends-on Runtime** maps to `A DEPENDS_ON B`, or to `A STATIC_LINK B` or `A DYNAMIC_LINK B` when B has the linkage
  `static` or `dynamic` (D36 and D39).
- **depends-on Development** maps to `B DEV_DEPENDENCY_OF A`.
- **depends-on Build** maps to `B BUILD_TOOL_OF A` [D6]. A loaded relationship keeps its source type
  (`Relationship.SourceType`) while that type still maps onto the kind and scope of the edge [D21] and, for a build or
  development dependency, A ships [D70].
- **depends-on Development or Build from a component A that does not ship** (a build tool, a test framework: every
  relationship that reaches A is a build or development dependency) maps to `A DEPENDS_ON B` [D70]: the tool types
  relate a tool only to a component that is built and delivered, and what a tool needs to run is its dependency. When
  B does not ship either, its package comment carries `sbommark:dependencyScope=build` or `development`, the property
  that CycloneDX writes on the excluded component, so that the reader gives the scope back.
- **derived-from (D to O)** maps to `D DESCENDANT_OF O` [D60]. SPDX 2.3 has no `DERIVED_FROM` (that name is SPDX 3);
  `DESCENDANT_OF` ("A is a descendant of B: same lineage but postdates") states a derivative work in the direction
  of the model edge, while `GENERATED_FROM` is the mechanical output of a generator and `VARIANT_OF` leaves the order
  open. Every relationship, whatever its kind, carries the comment of the model edge as the relationship `comment`
  [D59].
- **Restored relationships**: the relationships that the model cannot hold (other types, relationships with the
  document other than DESCRIBES, `NONE` and `NOASSERTION` targets of other types, relationships to other documents,
  relationships of files) are kept in the document bag with the keys of the model and written back; one whose element
  is gone is dropped (SBM2016).
- **Completeness** [D20]: the three states map one to one with the compositions of CycloneDX. Known-empty
  dependencies (Complete) map to `A DEPENDS_ON NONE`, Incomplete maps to `A DEPENDS_ON NOASSERTION` (the explicit
  statement of known unknowns), and Unknown maps to no statement. Known-empty means that no written relationship states
  a dependency of A: the tool types `BUILD_TOOL_OF` and `DEV_DEPENDENCY_OF` toward A do not count, so a complete
  component without runtime dependencies states `DEPENDS_ON NONE` like the `complete` composition of CycloneDX [D70].
  A complete component with a written dependency has no statement (its relationships are the statement).

#### SPDX reader (2.2 and 2.3)

The `spdxVersion` is probed in the raw JSON first.

- **`documentDescribes`, `DESCRIBES` and `DESCRIBED_BY`** map to DescribedKeys (the union).
- **packages and files** map to Components and FileEntry.
- **`hasFiles`, `CONTAINS` and `CONTAINED_BY`** map to contains.
- **`DEPENDS_ON`, `DEPENDENCY_OF`, `RUNTIME_DEPENDENCY_OF` and `BUILD_DEPENDENCY_OF`** map to depends-on Runtime (a
  Maven compile scope ships, clause 11).
- **`STATIC_LINK` and `DYNAMIC_LINK`** map to depends-on Runtime and record the linkage `static` or `dynamic` on the
  target component (D39).
- **`DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF`, `DEV_TOOL_OF` and `TEST_TOOL_OF`** map to depends-on Development.
- **`BUILD_TOOL_OF`** maps to depends-on Build.
- **`A DEPENDS_ON B` where B has the comment line `sbommark:dependencyScope`** maps to depends-on with the scope of
  that line (`build` or `development`) [D70].
- **`DESCENDANT_OF` and `ANCESTOR_OF`** map to derived-from from the descendant to the ancestor (`ANCESTOR_OF` reads
  from the other side and keeps its type in `SourceType`) [D60]. The package comment line `sbommark:kind=data` maps to
  the data kind [D59].
- **`X DEPENDS_ON NONE` and `X DEPENDS_ON NOASSERTION`** map to X DependencyCompleteness Complete and Incomplete,
  whether or not X has other dependencies. `DEPENDS_ON NONE` next to a `BUILD_TOOL_OF` or `DEV_DEPENDENCY_OF` toward X
  is Complete with those build and development depends-on relationships, which is what the writer states [D70].
- **Known unknowns**: omitting `DEPENDS_ON NONE` and `DEPENDS_ON NOASSERTION` asserts neither the presence nor the
  absence of more relationships (SPDX clause 11.1), so a component without a statement reads as Unknown in every case:
  with or without listed `DEPENDS_ON` dependencies, and in a document with or without statements for other components.
  Completeness is never overstated. One state does not round-trip, in the safe direction: SPDX has no statement for
  complete dependencies that are listed, so a Complete component with dependencies reads back Unknown. CycloneDX and
  SPDX otherwise give every state back as written, and the NTIA known-unknowns rule (SBM7008) reports the same
  components for both formats of one SBOM.
- **Other relationship types** are unmapped: counted, and kept in the document bag with the keys of the model.
- **Source type**: a relationship whose type differs from the one that the writer derives from the kind and scope
  keeps it in `SourceType`.
- **`packageFileName`** maps to FileName.
- **`licenseComments`, `originator`, `supplier`, `downloadLocation` and `creationInfo`** map as in the writer. The
  `comment` lines and the provenance line are parsed only for names with the `sbommark:` or `bsi:` prefix, so that
  foreign free-text comments are not mistaken for properties.
- **Waiver annotations** (decision D82): an annotation of a package is a recorded waiver only in the form that the
  writer emits: `annotationType` `REVIEW`, an `annotator` that is a `Tool:`, `Person:` or `Organization:` with a name,
  an `annotationDate` of the SPDX form `yyyy-MM-ddTHH:mm:ssZ`, and a `comment` that is one complete waiver (only
  waiver lines of one rule, including the reason line `sbommark:waiver:SBMnnnn=` with a reason that is not empty). It
  is read as the waiver properties of the component, one `name=value` line each (the annotator and the date are
  validated but not otherwise read, so the round trip is exact). It is taken out of the annotations before they are
  counted as unmapped data and kept in the bag, so the other annotations are counted, kept and restored as before. Any
  other annotation is foreign, including an `OTHER` annotation whose comment starts with the waiver prefix, one with
  an invalid annotator or date, an incomplete waiver (for example an expiry date without a reason) and one whose
  comment mixes waiver lines with other lines: it is kept exactly as every foreign annotation is, and it is not a
  waiver. The writer puts each waiver property value on one line (line breaks and other white space become one space),
  so a value that was edited by hand cannot split the comment. A second
  annotation for a rule that the component already records is ignored when it says the same, and otherwise is the load
  warning SBM1108 and is kept as a foreign annotation, while the first stays the recorded waiver. A waiver line in a
  package `comment` is not a recorded waiver: the reader leaves it as an unmapped comment line. A recorded waiver is
  only shown by a check and never applied (see *Conformance Design*).
- **Annotations, snippets, `externalDocumentRefs`, reviews and the document comment** are unmapped: counted, and kept in
  the document bag. The package and file members that the model has no field for (annotations that are not waivers,
  dates, summary, source information, attribution texts, `licenseInfoFromFiles`, `licenseInfoInFiles`, comment lines
  that are no property, `downloadLocation` and `homepage` of `NONE`, checksums of other algorithms, external references
  other than purl and CPE, and unknown members) are kept in the bag of the package or file.
- A duplicate SPDXID is renamed with the suffix `-n` (SBM1102); a dangling reference is dropped (SBM1101); an SPDX 2.2
  source that is later written as 2.3 gives SBM1103.

#### JSON bytes

`JsonOutput` makes the bytes of both writers deterministic:

- `\r\n` (and a lone `\r`) becomes `\n`;
- a single final newline;
- UTF-8 without a BOM;
- the default escaping of System.Text.Json (non-ASCII and HTML-sensitive characters as upper-case `\uXXXX`).

The canonical ordering of the model (see *Model Design*) is applied before writing, so identical models give
byte-identical files on all platforms.

#### Extension handling in the writers

The readers count the data that the model cannot represent per category in `SbomModel.UnmappedCounts` and keep it in
the extension bags of the Model subsystem [D21]. The writers report through `FormatText.ReportUnmapped`: one SBM2006 per
non-empty category with its count, SBM2001 for relationship types and SBM2009 for hash algorithms outside the neutral
set.

- A same-family writer builds the output from the model and then restores the bags into the written objects: the
  members of the bags are written as they were read (unknown members through the `Extensions` of the format types),
  the unmapped properties, external references and checksums join the written ones, loaded relationships keep their
  source type while it describes the edge, and the residual relationships are written back with the SPDXIDs of the
  model; one whose element is gone is dropped (SBM2016). It reports only the categories in
  `SbomModel.UnrestoredCategories`: the data of other CycloneDX 1.7 members, unsupported or invalid hashes, file
  dependencies and legacy tool details.
- A signature on a loaded CycloneDX document (document or component) is kept only when the save leaves the document
  unchanged; on a revision it is removed (SBM2017). A restored `$schema` names the 1.6 schema.
- An other-family writer ignores the bags and reports one SBM2006 per non-empty unmapped category, with counts.
- CycloneDX 1.7-only data cannot be written to 1.6 (SBM2006) [D24].
- A hash algorithm that the target format does not support is reported (SBM2009).
- A recorded waiver crosses the formats unchanged (decision D82): CycloneDX carries the `sbommark:waiver:*` properties
  of a component as component properties (`CycloneDxWriter` and `CycloneDxReader` need no special code beyond the report
  of conflicting repeats, SBM1108), and SPDX carries them as the `REVIEW` annotations above, so a waiver that one format
  wrote is read from the other after a conversion. Whichever format it is read from, a check shows it and does not apply
  it.

#### Units

- **FormatDetector**: detects the family and version from the JSON content (see *FormatDetector Design*).
- **FormatRegistry**: the format adapters and their registry, the extension point for new serializations [D29] (see
  *FormatRegistry Design*).
- **CycloneDxWriter**: writes the model as CycloneDX 1.6, with the placement rules above, and is designed to expose the
  field placement (the projection) to Conformance (see *CycloneDxWriter Design*).
- **CycloneDxReader**: reads CycloneDX 1.4 to 1.7 into the model (see *CycloneDxReader Design*).
- **SpdxWriter**: writes the model as SPDX 2.3 that passes the official validator (see *SpdxWriter Design*).
- **SpdxReader**: reads SPDX 2.2 and 2.3 into the model (see *SpdxReader Design*).
- **JsonOutput**: normalizes the text of the writers to deterministic bytes (see *JsonOutput Design*).
- **CycloneDxJsonModel**: SbomMark's own CycloneDX JSON data types, authored from the official CycloneDX 1.6 schema,
  with their source-generated serialization context [D29] (see *CycloneDxJsonModel Design*).
- **SpdxJsonModel**: SbomMark's own SPDX JSON data types, authored from the official SPDX 2.3 schema, with their
  source-generated serialization context [D29] (see *SpdxJsonModel Design*).
