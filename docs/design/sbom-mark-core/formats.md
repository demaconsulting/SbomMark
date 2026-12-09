## Formats

![Formats Structure](FormatsView.svg)

### Overview

The `Formats` subsystem is the only part of SbomMarkCore that knows the SBOM file formats and the CycloneDX libraries.
It detects the format of a file from its content, reads CycloneDX 1.4 to 1.6 and SPDX 2.2 and 2.3 into the neutral
model, and writes the model as CycloneDX 1.6 and SPDX 2.3 JSON. Both writers produce their format natively from the
same model; no format is converted into the other. CycloneDX 1.7 input is designed [D24] and arrives with PR 4; until
then it is rejected with SBM1004.

Only this subsystem references CycloneDX.Core and CycloneDX.Spdx. This document describes the designed state of the
subsystem for all PRs. The eight units are implemented and have their own unit design documents: *FormatDetector
Design*, *CycloneDxWriter Design*, *CycloneDxReader Design*, *SpdxWriter Design*, *SpdxReader Design*, *JsonOutput
Design*, *CycloneDxJsonModel Design* and *SpdxJsonModel Design*. The parts that later PRs add are marked here: the
CycloneDX 1.7 reader, the extension bag with the restore of foreign data, and the signature handling arrive with PR 4
[D21, D24]; the projection for Conformance arrives with the Conformance subsystem.

### Interfaces

The Formats subsystem is internal. It provides:

- **Detect**: determines the format family and version from the JSON content (the SPDX `spdxVersion` is probed in the
  raw JSON first), never from the file name. Unsupported content gives SBM1002 to SBM1004.
- **Read**: a detected document becomes a neutral model, with load diagnostics (SBM11xx). In PR 3, foreign data with
  no neutral field is counted per category in `SbomModel.UnmappedCounts`; from PR 4 it goes to the extension bag.
- **Write**: a neutral model becomes the JSON text of a CycloneDX 1.6 or SPDX 2.3 document, with diagnostics (SBM20xx)
  for every kind of data the target format cannot carry.
- **Normalize**: the JSON text becomes deterministic bytes.
- **Projection** (designed for the Conformance subsystem): the CycloneDX writer's field placement is made available to
  Conformance, so that the BSI rules check what is written.

It consumes the Model subsystem (the model types, `SbomIdentity`, `ModelOrdering`, and from PR 4 the extension bag),
the CycloneDX.Core and CycloneDX.Spdx libraries (see *CycloneDX.Core Design* and *CycloneDX.Spdx Design*), and the
diagnostic catalog of the Api subsystem (`DiagnosticCatalog`, `DiagnosticList` and `SbomException`, see *Api
Design*). The caller in PR 3 is `SbomDocument` (load and save); Packaging (embedding and verification) and
Conformance (the projection) are designed callers.

### Design

#### Collaboration

A load runs `FormatDetector.Detect` on the raw bytes, then `CycloneDxReader.Read` or `SpdxReader.Read` on the detected
document. A save canonicalizes the model with `ModelOrdering`, derives the identity with `SbomIdentity` (`ForGenerated`
or `ForLoaded`, see *SbomIdentity Design*), calls `CycloneDxWriter.Write` or `SpdxWriter.Write` with that identity,
and writes the text through `JsonOutput.Write`. `SbomDocument` orchestrates both sequences and adds the version upgrade
information diagnostics (SBM1103, SBM1105) (see *Api Design*).

#### Shared helpers

`FormatShared.cs` holds three helpers that the readers and writers share. They are not units of their own;
instead, `FormatShared.cs` is part of the source of the four reader and writer units that use it (CycloneDxWriter,
CycloneDxReader, SpdxWriter and SpdxReader) and is reviewed with them.

The helpers are:

- **PropertyNames**: the property names and values that the readers and writers exchange through CycloneDX properties
  and SPDX comment lines, so that writer and reader agree. The `bsi:component:*` names and values are the literals of
  the BSI CycloneDX property taxonomy: `bsi:component:filename`, `bsi:component:executable` (`executable`,
  `non-executable`), `bsi:component:archive` (`archive`, `no archive`), `bsi:component:structured` (`structured`,
  `unstructured`) and `bsi:component:effectiveLicence`. The `sbommark:*` names carry data that the formats have no
  field for: `sbommark:kind`, `sbommark:supplierSource`, `sbommark:supplierKind`, `sbommark:containedBy`,
  `sbommark:dependencyScope`, `sbommark:versionSource`, `sbommark:licenseProvenance`, `sbommark:noticeText`,
  `sbommark:generationContext` and `sbommark:sourceRepository`. `KnownPrefixes` (`sbommark:` and `bsi:`) restricts
  the SPDX comment-line parsing.
- **FormatText**: the text of a license provenance and its parser (`decoration`, `url-table`, `first-party`,
  `declared-copy`, `source`) [D23]; `ReadLicense`, which parses a loaded license value and turns an invalid expression
  into NOASSERTION with SBM1104; `WholeSeconds`, which converts a loaded time to a UTC timestamp in whole seconds; and
  `ReportUnmapped`, which reports `SbomModel.UnmappedCounts` on save: one diagnostic per non-empty category with its
  count, SBM2001 for the category `relationship types`, SBM2009 for `hash algorithms` and SBM2006 for every other
  category.
- **KeyAllocator**: allocates the element keys of one read. A loaded key is the source reference verbatim [D21]; an
  element without a reference gets a fallback key; a repeated reference is renamed with a deterministic numeric suffix
  after a format-specific separator (`#` for CycloneDX, `-` for SPDX, so that the key stays a valid SPDXID) and
  reported as SBM1102, and references to the repeated value resolve to the first element [D27]. One instance serves
  one read and is not thread-safe.

#### Format libraries

- **CycloneDX.Core** provides `CycloneDX.Json.Serializer` and the `CycloneDX.Models` object model for CycloneDX 1.6.
  The writer never writes below 1.6 (experiment E7). The library also reads 1.7, which the reader accepts from PR 4
  [D24]. Output from the library is normalized by `JsonOutput` (experiment E8).
- **CycloneDX.Spdx** provides the `CycloneDX.Spdx.Models.v2_3` model and `CycloneDX.Spdx.Serialization.JsonSerializer`.
  The library fixes `spdxVersion` and `dataLicense`, so the written version is always 2.3. `CycloneDX.Spdx.Interop`
  is never used. The library's validator checks the schema only; `pyspdxtools` is the real validity gate.
- JSON properties that a library does not deserialize are lost on load (relevant only to schema-invalid input).

#### Format detection

`FormatDetector` reads the JSON and decides the family: a CycloneDX document has `bomFormat` and `specVersion`; an
SPDX 2.x document has `spdxVersion`; an SPDX 3 document is JSON-LD with `@context` or `@graph`. The `spdxVersion` is
probed in the raw JSON before deserializing, because the library model is fixed at 2.3. Invalid JSON, a non-SBOM
document and an unsupported version (CycloneDX before 1.4 and, in PR 3, 1.7; SPDX other than 2.2 and 2.3, including
SPDX 3) produce SBM1002 to SBM1004 (see *FormatDetector Design*).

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
  `sbommark:supplierSource=inferred` [D11], and a person supplier adds `sbommark:supplierKind=person`.
- **Manufacturer** maps to `manufacturer {name, url[], contact[]}` (BSI).
- **Originators** map to `authors[]`.
- **Hashes** map to `hashes[]`.
- **Distribution** maps to `externalReferences[{type: distribution, url, hashes}]` when a URL is known. Without a URL
  the hashes stay in `hashes`, and the BSI check flags it.
- **SourceRepository and Homepage** map to `externalReferences[{type: vcs}]` and `externalReferences[{type: website}]`.
- **FileName and Classification** map to the `properties` `bsi:component:filename`, `bsi:component:executable`
  (`executable` or `non-executable`), `bsi:component:archive` (`archive` or `no archive`) and
  `bsi:component:structured` (`structured` or `unstructured`), the literals of the BSI CycloneDX property taxonomy,
  confirmed in PR 3. Every known value is written [D22].
- **ConcludedLicense** (an expression) also maps to the property `bsi:component:effectiveLicence`, whose value is the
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
- **A single listed id** maps to `license{id}`.
- **A single `LicenseRef-`** maps to `license{name: "LicenseRef-...", text{content, contentType: "text/plain"}}`; the
  text is kept.
- **NONE** maps to a license named `NONE`; NOASSERTION gives no entry.
- **A compound expression** maps to `expression` (one entry only, a schema rule). When the declared and the concluded
  licenses both give an entry and either of them is an expression, the concluded one is kept and the declared one is
  dropped (SBM2003). A compound expression with a `LicenseRef-` loses that text (SBM2004).

#### CycloneDX 1.6 writer: relationships

- **contains (C to a file)**: the file is nested in C's `components[]` (the subject: `metadata.component.components`)
  [D14]. A file with several containers is nested under the first one (SBM2007).
- **contains (C to a component X)**: X is at top level; C's `dependencies[].dependsOn` includes X;
  C is listed in an `assemblies` composition; X carries `sbommark:containedBy=C`, the hint that lets the reader
  recognize the containment [D14].
- **depends-on** maps to `dependencies[{ref, dependsOn}]`, one entry per component, including empty ones.
- **Scope**: the target gets `scope: required` if any Runtime (or contains) edge reaches it; otherwise `scope: excluded`
  plus `sbommark:dependencyScope=build` if a Build edge reaches it, else `development`. The precedence is runtime over
  build over development. Mixed scopes give SBM2008.
- **Completeness** maps to `compositions`: one per (aggregate, kind) group, `complete`, `incomplete` or `unknown`,
  listing `dependencies` refs (dependency completeness) and `assemblies` refs (content completeness) [D20].
- **Relationship.Comment** has no CycloneDX field and is dropped with SBM2002.
- **Unmapped source data** is reported on every save (see *Extension handling in the writers*).

#### CycloneDX reader (1.4 to 1.6; 1.7 from PR 4)

- **`specVersion` 1.4 to 1.6** maps to SourceFormat; 1.7 is read from PR 4 [D24]; other values give SBM1004.
- **`metadata.component` and nested components**: the subject. Nested `file` components become files contained by the
  subject; other nested components become *contains* relationships.
- **Top-level `components`** map to Component; a top-level `file` is contained by the subject.
- **`dependencies` A to B, where A is listed in an `assemblies` composition and B carries `sbommark:containedBy=A`**,
  maps to contains(A to B) plus depends-on Runtime. This is how the reader realizes the [D14] rule: the composition
  alone cannot tell content from an ordinary dependency of the container, so the reader requires both the assembly
  composition and the containment hint that the writer puts on the bundled component.
- **Other `dependencies`** map to depends-on, with the scope from B's `scope` (`excluded` becomes Build, or Development
  when B's `sbommark:dependencyScope` property says `development`).
- **`compositions`** map to Completeness (unlisted elements are Unknown).
- **`metadata.tools`** (legacy or 1.5 and later) maps to Tools (tool services are counted as unmapped).
- **`metadata.manufacturer` and `metadata.authors`** map to Organizations and Persons.
- **`metadata.manufacture`** (deprecated) maps to the subject's Manufacturer; the deprecated component `author` text
  maps to an originator. Both are read under a `CS0618` warning suppression.
- **`metadata.supplier`** maps to the subject's Supplier if it is unset.
- **`licenses`** (id, name plus text, expression, acknowledgement, properties) map to Declared and Concluded (plus
  provenance); several entries of one acknowledgment are joined with AND; a named license without an id becomes a
  `LicenseRef-` plus an ExtractedLicense with its text.
- **externalReferences `distribution`, `vcs` and `website`** map to Distribution, SourceRepository and Homepage;
  other references are unmapped.
- **`bsi:*` properties** map to FileName and Classification; `bsi:component:effectiveLicence` is derived on write and
  is not read.
- **`services`, `vulnerabilities`, `annotations`, `formulation`, `declarations`, `definitions`, `signature`,
  `pedigree`, `evidence` and similar** are unmapped: counted in PR 3, carried by the extension bag from PR 4
  (signature rules: [D21]). From PR 4, 1.7-only fields join them.
- A dangling reference is dropped (SBM1101); a duplicate `bom-ref` is renamed (SBM1102); a CycloneDX 1.4 or 1.5 source
  that is later written as 1.6 gives SBM1105, and from PR 4 a 1.7 source gives SBM1106.

#### SPDX 2.3 writer: document level

- **Format** (no model field) maps to `spdxVersion: SPDX-2.3`, `dataLicense: CC0-1.0` and
  `SPDXID: SPDXRef-DOCUMENT`; the library fixes the first two.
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
  `sbommark:kind={type}` and SBM2018.
- **Properties, Classification and SourceRepository** map to `comment` as sorted `name=value` lines. **NoticeText**
  maps to `attributionTexts` [D25].
- **contains (C to files)** maps to `hasFiles`, `filesAnalyzed: true` and a `packageVerificationCode` (optional in 2.3;
  emitted). A file without SHA-1 is dropped (SBM2011); its package gets `filesAnalyzed: false` without its file
  relationships, because the validator forbids `CONTAINS` to files when `filesAnalyzed` is false (SBM2012).
- **A component without files** gets `filesAnalyzed: false` and no verification code.
- **contains (C to a component)** maps to `CONTAINS`.
- **FileEntry** maps to `files[]` with `fileName` `./{Path}`, `checksums` (SHA-1, SHA-256 and SHA-512 for generated
  files), `fileTypes`, `licenseConcluded` and `copyrightText`.
- **ExtractedLicenses** map to `hasExtractedLicensingInfos[]` with the actual `extractedText` [D5]; a reference whose
  source provided no text gets a placeholder text that says so, because the validator rejects undefined references.

#### SPDX 2.3 writer: relationships

- **depends-on Runtime** maps to `A DEPENDS_ON B`.
- **depends-on Development** maps to `B DEV_DEPENDENCY_OF A`.
- **depends-on Build** maps to `B BUILD_TOOL_OF A` [D6]. From PR 4, unchanged loaded relationships keep their type.
- **Completeness** [D20]: known-empty dependencies map to `A DEPENDS_ON NONE`; Unknown and Incomplete map to
  `A DEPENDS_ON NOASSERTION`.

#### SPDX reader (2.2 and 2.3)

The `spdxVersion` is probed in the raw JSON first.

- **`documentDescribes`, `DESCRIBES` and `DESCRIBED_BY`** map to DescribedKeys (the union).
- **packages and files** map to Components and FileEntry.
- **`hasFiles`, `CONTAINS` and `CONTAINED_BY`** map to contains.
- **`DEPENDS_ON`, `DEPENDENCY_OF`, `RUNTIME_DEPENDENCY_OF` and `BUILD_DEPENDENCY_OF`** map to depends-on Runtime (a
  Maven compile scope ships, clause 11).
- **`DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF`, `DEV_TOOL_OF` and `TEST_TOOL_OF`** map to depends-on Development.
- **`BUILD_TOOL_OF`** maps to depends-on Build.
- **`X DEPENDS_ON NONE` and `X DEPENDS_ON NOASSERTION`** map to X DependencyCompleteness Complete and Unknown
  (Incomplete when X also has dependencies).
- **Known unknowns**: a document that has at least one `DEPENDS_ON NONE` or `DEPENDS_ON NOASSERTION` statement has
  marked what it does not know (SPDX clause 11.1), so components without a statement read as Complete; in a document
  without any statement they read as Unknown.
- **Other relationship types** are unmapped (counted in PR 3; from PR 4 the document Extensions, raw, with the
  original SPDXIDs).
- **`packageFileName`** maps to FileName.
- **`licenseComments`, `originator`, `supplier`, `downloadLocation` and `creationInfo`** map as in the writer. The
  `comment` lines and the provenance line are parsed only for names with the `sbommark:` or `bsi:` prefix, so that
  foreign free-text comments are not mistaken for properties.
- **Annotations, snippets, `externalDocumentRefs` and reviews** are unmapped (counted in PR 3; from PR 4 the document
  Extensions).
- A duplicate SPDXID is renamed with the suffix `-n` (SBM1102); a dangling reference is dropped (SBM1101); an SPDX 2.2
  source that is later written as 2.3 gives SBM1103.

#### JSON bytes

`JsonOutput` makes the bytes of both writers deterministic:

- `\r\n` (and a lone `\r`) becomes `\n`;
- a single final newline;
- UTF-8 without a BOM;
- the library's default escaping.

The canonical ordering of the model (see *Model Design*) is applied before writing, so identical models give
byte-identical files on all platforms.

#### Extension handling in the writers

In PR 3 nothing of the unmapped source data is restored. The readers count it per category in
`SbomModel.UnmappedCounts`, and every save, whatever the target family, reports it through `FormatText.ReportUnmapped`:
one SBM2006 per non-empty category with its count, SBM2001 for relationship types and SBM2009 for hash algorithms
outside the neutral set.

From PR 4 the writers use the extension bag of the Model subsystem for round trips [D21]:

- A same-family writer starts from the cloned library object of each loaded element, overwrites every mapped field
  from the model, rebuilds the structure, writes unchanged loaded relationships with their original type, and drops
  restored relationships whose endpoints are gone (SBM2016).
- A signature on a loaded CycloneDX document is kept only on a no-op save; otherwise it is removed (SBM2017).
- An other-family writer reports one SBM2006 per non-empty unmapped category, with counts.
- CycloneDX 1.7-only data cannot be written to 1.6 (SBM2006) [D24].
- A hash algorithm that the target format does not support is reported (SBM2009).

#### Units

- **FormatDetector**: detects the family and version from the JSON content (see *FormatDetector Design*).
- **CycloneDxWriter**: writes the model as CycloneDX 1.6, with the placement rules above, and is designed to expose the
  field placement (the projection) to Conformance (see *CycloneDxWriter Design*).
- **CycloneDxReader**: reads CycloneDX 1.4 to 1.6 into the model, and 1.7 from PR 4 (see *CycloneDxReader Design*).
- **SpdxWriter**: writes the model as SPDX 2.3 that passes the official validator (see *SpdxWriter Design*).
- **SpdxReader**: reads SPDX 2.2 and 2.3 into the model (see *SpdxReader Design*).
- **JsonOutput**: normalizes the text of the format libraries to deterministic bytes (see *JsonOutput Design*).
- **CycloneDxJsonModel**: SbomMark's own CycloneDX JSON data types, authored from the official CycloneDX 1.6 schema,
  with their source-generated serialization context [D29] (see *CycloneDxJsonModel Design*).
- **SpdxJsonModel**: SbomMark's own SPDX JSON data types, authored from the official SPDX 2.3 schema, with their
  source-generated serialization context [D29] (see *SpdxJsonModel Design*).
