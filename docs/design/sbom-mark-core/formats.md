## Formats

![Formats Structure](FormatsView.svg)

### Overview

The `Formats` subsystem is the only part of SbomMarkCore that knows the SBOM file formats and the CycloneDX libraries.
It detects the format of a file from its content, reads CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3 into the neutral
model, and writes the model as CycloneDX 1.6 and SPDX 2.3 JSON. Both writers produce their format natively from the
same model; no format is converted into the other.

Only this subsystem references CycloneDX.Core and CycloneDX.Spdx. The subsystem is designed to contain these planned
units, which are documented in this document until the implementing PRs give each one its own unit design document:

- `FormatDetector`
- `CycloneDxWriter` and `CycloneDxReader`
- `SpdxWriter` and `SpdxReader`
- `JsonOutput`

### Interfaces

The Formats subsystem is internal. It provides:

- **Detect**: determines the format family and version from the JSON content (the SPDX `spdxVersion` is probed in the
  raw JSON first), never from the file name. Unsupported content gives SBM1001 to SBM1004.
- **Read**: a stream becomes a neutral model, with load diagnostics (SBM11xx). Foreign data with no neutral field goes
  to the extension bag.
- **Write**: a neutral model becomes the bytes of a CycloneDX 1.6 or SPDX 2.3 document, with diagnostics (SBM20xx) for
  every piece of data the target format cannot carry.
- **Projection**: the CycloneDX writer's field placement is available to Conformance, so that the BSI rules check what
  is written.

It consumes the Model subsystem (the model types, identity, ordering and the extension bag), the CycloneDX.Core and
CycloneDX.Spdx libraries (see the OTS design documents), and the diagnostic catalog of the Api subsystem. Callers are
`SbomDocument` (load and save), Packaging (embedding and verification) and Conformance (the projection).

### Design

#### Format libraries

- **CycloneDX.Core** provides `Json.Serializer` and `Json.Validator` for CycloneDX 1.6. The writer never writes below
  1.6 (experiment E7). The library reads 1.7 [D24]. Output from the library is normalized by `JsonOutput` (experiment
  E8).
- **CycloneDX.Spdx** provides the `Models.v2_3` model and a `JsonSerializer`. The library fixes `spdxVersion`,
  `dataLicense` and the document `SPDXID`, so the written version is always 2.3. Its validator checks the schema only;
  `pyspdxtools` is the real validity gate.
- JSON properties that a library does not deserialize are lost on load (relevant only to schema-invalid input).

#### Format detection

`FormatDetector` reads the JSON and decides the family: a CycloneDX document has `bomFormat` and `specVersion`; an
SPDX document has `spdxVersion`. The `spdxVersion` is probed in the raw JSON before deserializing, because the library
model is fixed at 2.3. Invalid JSON, a non-SBOM document and an unsupported version produce SBM1002 to SBM1004.

#### CycloneDX 1.6 writer: document level

- **Format and version** (no model field) maps to `bomFormat` and `specVersion: "1.6"`: always 1.6 [D24].
- **Identity** maps to `serialNumber` and `version` (see *Model Design*).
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
- **Kind** maps to `type`: every 1.6 type; Archive becomes `library` plus the property `sbommark:kind=archive`.
- **Group, Name, Version, Description, Copyright, Purl and Cpe** map to the same-named fields.
- **Supplier** maps to `supplier {name, url[], contact[]}`; `Source=Inferred` adds the property
  `sbommark:supplierSource=inferred`.
- **Manufacturer** maps to `manufacturer {name, url[], contact[]}` (BSI).
- **Originators** map to `authors[]`.
- **Hashes** map to `hashes[]`.
- **Distribution** maps to `externalReferences[{type: distribution, url, hashes}]` when a URL is known. Without a URL
  the hashes stay in `hashes`, and the BSI check flags it.
- **SourceRepository and Homepage** map to `externalReferences[{type: vcs}]` and `externalReferences[{type: website}]`.
- **FileName and Classification** map to the `properties` `bsi:component:filename`, `bsi:component:executable`,
  `bsi:component:archive` and `bsi:component:structured` (literals per the BSI CycloneDX property taxonomy, confirmed
  in PR 3). They are always written [D22].
- **Properties** map to `properties[]`. **NoticeText** maps to the property `sbommark:noticeText` (D25).
- **FileEntry** maps to a component with `type: file`, `name` = Path, `version` = the container version plus
  `sbommark:versionSource=container`, supplier and manufacturer = the container's, `hashes`, and the bsi properties.
  File kinds are dropped with SBM2015.

#### CycloneDX 1.6 writer: licenses

- **Declared** maps to a `licenses` entry with `acknowledgement: declared`.
- **Concluded** maps to a `licenses` entry with `acknowledgement: concluded` plus
  `properties[{sbommark:licenseProvenance}]`.
- **A single listed id** maps to `license{id}`.
- **A single `LicenseRef-`** maps to `license{name: "LicenseRef-...", text{content, contentType: "text/plain"}}`; the
  text is kept.
- **A compound expression** maps to `expression` (one entry only, a schema rule). If both the declared and the
  concluded licenses are compound, the concluded one is kept and the declared one is dropped (SBM2003). A compound
  expression with a `LicenseRef-` loses that text (SBM2004).

#### CycloneDX 1.6 writer: relationships

- **contains (C to a file)**: the file is nested in C's `components[]` (the subject: `metadata.component.components`)
  [D14].
- **contains (C to a component X)**: X is at top level; C's `dependencies[].dependsOn` includes X;
  `compositions[{aggregate: complete, assemblies: [C, ...]}]` is added; X carries `sbommark:containedBy=C` (a
  round-trip hint only) [D14].
- **depends-on** maps to `dependencies[{ref, dependsOn}]`, one entry per component, including empty ones.
- **Scope**: the target gets `scope: required` if any Runtime edge reaches it; otherwise `scope: excluded` plus
  `sbommark:dependencyScope=build` or `development`. Mixed scopes give SBM2008.
- **Completeness** maps to `compositions`: one per (aggregate, kind) group, `complete`, `incomplete` or `unknown`,
  listing `dependencies` refs (dependency completeness) and `assemblies` refs (content completeness) [D20].
- **Relationship.Comment** has no CycloneDX field and is dropped with SBM2002.
- **Extensions**: for a same-family document they are restored; for another family they give SBM2006.

#### CycloneDX reader (1.4 to 1.7)

- **`specVersion` 1.4 to 1.7** maps to SourceFormat (1.7 [D24]); other values give SBM1004.
- **`metadata.component` and nested components**: the subject. Nested `file` components become files contained by the
  subject; other nested components become *contains* relationships.
- **Top-level `components`** map to Component; a top-level `file` is contained by the subject.
- **`dependencies` A to B, with B in A's `compositions.assemblies`** maps to contains(A to B) plus depends-on Runtime
  [D14].
- **Other `dependencies`** map to depends-on, with the scope from B's `scope` (`excluded` becomes Build, or Development
  according to the property).
- **`compositions`** map to Completeness (unlisted elements are Unknown).
- **`metadata.tools`** (legacy or 1.5 and later) maps to Tools (services go to Extensions).
- **`metadata.manufacturer` and `metadata.authors`** map to Organizations and Persons.
- **`metadata.manufacture`** (deprecated) maps to the subject's Manufacturer.
- **`metadata.supplier`** maps to the subject's Supplier if it is unset.
- **`licenses`** (id, name plus text, expression, acknowledgement, properties) map to Declared and Concluded (plus
  provenance); a named license without an id becomes a `LicenseRef-` plus an ExtractedLicense.
- **externalReferences `distribution`, `vcs` and `website`** map to Distribution, SourceRepository and Homepage;
  other references go to Extensions.
- **`bsi:*` properties** map to FileName and Classification.
- **1.7-only fields, `services`, `vulnerabilities`, `annotations`, `formulation`, `declarations`, `definitions`,
  `signature`, `pedigree`, `evidence` and similar** go to Extensions (signature rules: [D21]).
- A dangling reference is dropped (SBM1101); a duplicate `bom-ref` is renamed (SBM1102); a CycloneDX 1.4, 1.5 or 1.7
  source that is later written as 1.6 gives SBM1105 or SBM1106.

#### SPDX 2.3 writer: document level

- **Format** (no model field) maps to `spdxVersion: SPDX-2.3`, `dataLicense: CC0-1.0` and
  `SPDXID: SPDXRef-DOCUMENT`; the library fixes these.
- **Identity** maps to `documentNamespace` (see *Model Design*).
- **Timestamp** maps to `creationInfo.created`, in whole seconds (`pyspdxtools` rejects fractions).
- **Creators** map to `creators[]`: `Organization: X (email)`, `Person: ...` and `Tool: name-version`. Creator URLs
  have no SPDX field.
- **Lifecycle, Context and Comment** map to `creationInfo.comment` (the CISA generation context).
- **DescribedKeys** map to `DESCRIBES` relationships only; `documentDescribes` is not written (deprecated in the 2.3
  schema). The reader reads both.
- **Extensions**: for a same-family document they are restored; for another family they give SBM2006.

#### SPDX 2.3 writer: packages and files

- **Component** maps to `packages[]`, with the SPDXID
  `SPDXRef-Package-{sanitize(name)}-{sanitize(version)}-{hash8(key)}` or the loaded id verbatim.
- **Supplier and Originators** map to `supplier` and `originator`. A Manufacturer becomes `originator` when there are
  no originators; an inferred supplier is noted in `comment`. Extra originators are dropped (SBM2010).
- **Version, Hashes, Homepage, Description and Copyright** map to `versionInfo`, `checksums`, `homepage`, `description`
  and `copyrightText`.
- **Distribution.Url** maps to `downloadLocation` (otherwise `NOASSERTION`).
- **FileName** maps to `packageFileName`.
- **Declared and Concluded** map to `licenseDeclared` and `licenseConcluded`; the provenance and the source URL go to
  `licenseComments` [D5, D23].
- **Purl and Cpe** map to `externalRefs` (PACKAGE-MANAGER purl, and SECURITY cpe23Type).
- **Kind** maps to `primaryPackagePurpose`; kinds that exist only in CycloneDX 1.6 become OTHER plus SBM2018.
- **Properties and Classification** map to `comment` as sorted `name=value` lines. **NoticeText** maps to
  `attributionTexts` (D25).
- **contains (C to files)** maps to `hasFiles`, `filesAnalyzed: true` and a `packageVerificationCode` (optional in 2.3;
  emitted). A file without SHA-1 gives SBM2011 and SBM2012.
- **A component without files** gets `filesAnalyzed: false` and no verification code.
- **contains (C to a component)** maps to `CONTAINS`.
- **FileEntry** maps to `files[]` with `fileName` `./{Path}`, `checksums` (SHA-1, SHA-256 and SHA-512), `fileTypes`,
  `licenseConcluded` and `copyrightText`.
- **ExtractedLicenses** map to `hasExtractedLicensingInfos[]` with the actual `extractedText` [D5].

#### SPDX 2.3 writer: relationships

- **depends-on Runtime** maps to `A DEPENDS_ON B`.
- **depends-on Development** maps to `B DEV_DEPENDENCY_OF A`.
- **depends-on Build** maps to `B BUILD_TOOL_OF A` [D6]. Unchanged loaded relationships keep their type.
- **Completeness** [D20]: known-empty dependencies map to `A DEPENDS_ON NONE`; Unknown maps to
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
- **`X DEPENDS_ON NONE` and `X DEPENDS_ON NOASSERTION`** map to X DependencyCompleteness Complete and Unknown.
- **Other relationship types** go to the document Extensions (raw, with the original SPDXIDs).
- **`packageFileName`** maps to FileName.
- **`licenseComments`, `originator`, `supplier`, `downloadLocation` and `creationInfo`** map as in the writer;
  unmapped data goes to Extensions.
- **Annotations, snippets, `externalDocumentRefs` and reviews** go to the document Extensions.
- An SPDX 2.2 source that is later written as 2.3 gives SBM1103.

#### JSON bytes

`JsonOutput` makes the bytes of both writers deterministic:

- `\r\n` becomes `\n`;
- a single final newline;
- UTF-8 without a BOM;
- the library's default escaping.

The canonical ordering of the model (see *Model Design*) is applied before writing, so identical models give
byte-identical files on all platforms.

#### Extension handling in the writers

The writers use the extension bag of the Model subsystem for round trips:

- A same-family writer starts from the cloned library object of each loaded element, overwrites every mapped field
  from the model, rebuilds the structure, writes unchanged loaded relationships with their original type, and drops
  restored relationships whose endpoints are gone (SBM2016).
- A signature on a loaded CycloneDX document is kept only on a no-op save; otherwise it is removed (SBM2017).
- An other-family writer reports one SBM2006 per non-empty unmapped category, with counts.
- CycloneDX 1.7-only data cannot be written to 1.6 (SBM2006) [D24].
- A hash algorithm that the target format does not support is reported (SBM2009).

#### Units

- **FormatDetector**: detects the family and version from the JSON content.
- **CycloneDxWriter**: writes the model as CycloneDX 1.6, with the placement rules above, and exposes the field
  placement (the projection) to Conformance.
- **CycloneDxReader**: reads CycloneDX 1.4 to 1.7 into the model.
- **SpdxWriter**: writes the model as SPDX 2.3 that passes the official validator.
- **SpdxReader**: reads SPDX 2.2 and 2.3 into the model, keeping the source relationship types.
- **JsonOutput**: serializes through the format library and normalizes the bytes.
