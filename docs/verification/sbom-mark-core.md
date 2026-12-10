# SbomMarkCore

## Verification Approach

System-level verification of the core library proves its behavior through the public API, as a caller sees it. The
system tests in `test/DemaConsulting.SbomMark.Tests/IntegrationTests.cs` load, view and save SBOMs with the real Api,
Model and Formats subsystems; nothing is mocked. Their inputs are:

- **The corpus models** (`Corpus/CorpusModels.cs`): internal model builders for the cases `minimal`, `full-package` (a
  BSI-attributed package with nested files, three hashes, scopes, completeness statements, license references with
  text and non-ASCII strings), `every-drop` (every kind of data that a format cannot carry), `cycle` (a cyclic
  dependency graph), `every-field` (every field that the writers emit: every component and file kind, every hash
  algorithm that both validators accept, every license form and provenance, every scope and completeness value) and
  `escaping` (strings with every character class that JSON escaping treats specially). They are wrapped as generated
  documents by the test support, because the public API has no generation yet.
- **The foreign fixtures** (`Fixtures/Foreign`): SBOMs written by other tools: a Microsoft SBOM tool SPDX 2.2 manifest,
  an SpdxTool-decorated SPDX document, an annotated SPDX 2.3 document, hand-made CycloneDX 1.4 and 1.5 documents, and
  a dotnet-CycloneDX 1.6 document.
- **The unsupported fixtures** (`Fixtures/Unsupported`): CycloneDX 1.3 and 1.7 and SPDX 3.0 documents.
- **The golden files** (`Fixtures/Golden`): the committed CycloneDX and SPDX bytes of the `full-package` model, and in
  `Fixtures/Golden/Corpus` the bytes and the load and save diagnostics of every corpus document in both formats. The
  corpus golden files were generated with the CycloneDX library implementation of the formats, before SbomMark's own
  format types replaced it (decision D29), so they prove that the output did not change.
- **The official schemas** (`Fixtures/Schemas`): vendored, byte-identical copies of the official CycloneDX 1.6 and SPDX
  2.3 JSON schemas, with their sources, versions, SHA-256 values and licenses in the README of the folder.

In-process, every written CycloneDX document is validated against the official CycloneDX 1.6 schema, and every written
SPDX document against the official SPDX 2.3 schema and the semantic rules that the official SPDX validator checks; the
schemas are applied by NJsonSchema, a JSON Schema engine independent of the writers, offline from the vendored files,
and each schema test also checks that a negative control is rejected. Independent validators then check the same
documents: with the opt-in `build.ps1 -Validators`
switch, the system tests export the corpus (every corpus model and every re-saved foreign fixture, in both formats, for
every target framework) to `artifacts/corpus/{tfm}/`, and `pyspdxtools`, the official CycloneDX 1.6 schema applied by
the Python `jsonschema` package, and sbomqs check every document, reject negative controls, and the script compares
the bytes written by the target frameworks. FileAssert checks the logs of the validators.

The delivered package is checked by FileAssert: it opens the packed `DemaConsulting.SbomMark` package in the CI build
and checks its target frameworks, its dependencies, its third-party notices, its readme and its embedded SBOM.

## Test Environment

- **Operating systems**: the system tests and the FileAssert package check run in the CI build job on Windows, Linux
  and macOS.
- **Target frameworks**: the system tests run on .NET Framework 4.8.1 (`net481`, Windows only, which exercises the
  `netstandard2.0` build of the library and of System.Text.Json), .NET 10 (`net10.0`) and .NET 11 (`net11.0`).
- **Validators**: `build.ps1 -Validators` runs in the Ubuntu build job after Python is set up. It installs the pinned
  validators into `.validators/` (gitignored), verifies the downloaded sbomqs archive and schema files against pinned
  SHA-256 values, writes its logs to `artifacts/validators/`, and FileAssert (tag `validators`) checks them.
- **Files**: the fixtures are copied to the test output folder; the test that writes a file uses a unique name in the
  temporary folder and deletes it afterwards.

## Acceptance Criteria

- All system tests pass on every operating system and target framework.
- Every CycloneDX document written from the corpus and the foreign fixtures is valid against the CycloneDX 1.6 schema,
  in-process and with the official schema files in CI.
- Every SPDX document written from the corpus and the foreign fixtures passes the SPDX 2.3 schema and semantic rules
  in-process, and `pyspdxtools` in CI.
- A loaded document saved in its own format keeps the data that the model does not represent, with no dropped-data
  warning; the Microsoft SPDX 2.2 manifest keeps every file, package, checksum, license statement and relationship.
- An unchanged save keeps the identity and a signature; a modified or upgraded document is a revision (CycloneDX
  serial number kept and version incremented, SPDX namespace derived deterministically from the source namespace and
  the content), and a revision removes a signature with SBM2017.
- A CycloneDX 1.7 document is saved as valid CycloneDX 1.6, with SBM1106 and a warning that counts the 1.7-only data.
- Each validator log ends with `Summary: N documents checked, 0 failed`, and the negative controls are rejected.
- The output matches the committed golden files byte for byte on every operating system and target framework, and the
  corpus written by each target framework is byte-identical.
- The package holds `DemaConsulting.SbomMark.dll` under `lib/` for `netstandard2.0`, `net10.0` and `net11.0` and for
  no other target framework, depends only on System.Text.Json and only for `netstandard2.0` (no SBOM format library,
  not on Polyfill), and holds
  `THIRD-PARTY-NOTICES.md`, its readme and an SPDX SBOM under `_manifest/`.

## Test Scenarios

**SbomMarkCore_Save_CycloneDx_PassesOfficialSchema**: Every corpus model and every foreign fixture is saved as
CycloneDX, and each output is valid against the official CycloneDX 1.6 schema; a copy of the full-package output with
an unknown component type is rejected. When `SBOMMARK_CORPUS_DIR` is set, the test also exports the corpus for the
validators. This scenario is tested by `SbomMarkCore_Save_CycloneDx_PassesOfficialSchema`.

**SbomMarkCore_Save_Spdx_PassesSchemaAndSemanticRules**: Every corpus model and every foreign fixture is saved as SPDX,
and each output passes the official SPDX 2.3 schema and the semantic rules of the official validator: a SHA-1 on every
file, `filesAnalyzed` exactly when the package lists files and a verification code only then, prefixed suppliers,
creators, a DESCRIBES relationship, a whole-second timestamp, and text for every `LicenseRef-`; a copy of the
full-package output without `spdxVersion` is rejected. This scenario is tested by
`SbomMarkCore_Save_Spdx_PassesSchemaAndSemanticRules`.

**SbomMarkCore_Save_BothFormats_SameNtiaContent**: The full-package document is saved in both formats and each file is
loaded back; matched by purl, every component has the same name, version, CPE, supplier, hashes, declared and
concluded licenses, completeness and dependencies, and the files have the same hashes. This scenario is tested by
`SbomMarkCore_Save_BothFormats_SameNtiaContent`.

**SbomMarkCore_Load_MicrosoftSpdx22Manifest_Succeeds**: The Microsoft SBOM tool SPDX 2.2 manifest loads as SPDX 2.2 with
a subject, its 14 components, the author `DEMA Consulting` and a timestamp. This scenario is tested by
`SbomMarkCore_Load_MicrosoftSpdx22Manifest_Succeeds`.

**SbomMarkCore_Load_CycloneDx14To17_Succeeds**: The CycloneDX 1.4, 1.5, 1.6 and 1.7 fixtures load as CycloneDX with
their versions, a subject and components. This scenario is tested by `SbomMarkCore_Load_CycloneDx14To17_Succeeds`.

**SbomMarkCore_Load_SpdxToolDecoratedSbom_Succeeds**: The SpdxTool-decorated SBOM, which the official validator rejects
as written, loads with its 6 components and saves as SPDX that satisfies the semantic rules. This scenario is tested
by `SbomMarkCore_Load_SpdxToolDecoratedSbom_Succeeds`.

**SbomMarkCore_RoundTrip_CycloneDx16_PreservesServicesAndProperties**: A CycloneDX 1.6 document with a service, a
vulnerability, an annotation, document and component properties, external references, a pedigree, a `mime-type`
member and a `provides` entry is loaded and saved as CycloneDX; the output holds all of it, no diagnostic is returned,
and loading and saving the output again gives the same bytes. This scenario is tested by
`SbomMarkCore_RoundTrip_CycloneDx16_PreservesServicesAndProperties`.

**SbomMarkCore_RoundTrip_Spdx23_PreservesAnnotationsAndRelationshipTypes**: The annotated SPDX 2.3 document is loaded
and saved as SPDX; its annotations are restored, every relationship of the source (including `DEV_DEPENDENCY_OF`,
`BUILD_TOOL_OF` and `GENERATED_FROM`) is written with its type and direction, and no SBM2001, SBM2006 or SBM2009 warning
is returned. This scenario is tested by `SbomMarkCore_RoundTrip_Spdx23_PreservesAnnotationsAndRelationshipTypes`.

**SbomMarkCore_RoundTrip_MicrosoftSpdx22Manifest_KeepsEverySourceFact**: The Microsoft SBOM tool manifest of the
ReqStream 2.0.0 package (SPDX 2.2) is loaded and saved as SPDX; the output is SPDX 2.3 with SBM1103 as the only
diagnostic, and every file keeps its SPDXID, name, checksums, license statements and copyright, every package its
identifiers, supplier and external references, and every relationship comes back. This scenario is tested by
`SbomMarkCore_RoundTrip_MicrosoftSpdx22Manifest_KeepsEverySourceFact`.

**SbomMarkCore_Revise_Spdx_NewDeterministicNamespace**: The Microsoft manifest is saved unchanged (an upgrade to 2.3)
and with edits; every namespace differs from the source namespace, the same edit gives the same namespace, another edit
another one, and the namespace has the form of a version 5 UUID under the default base. This scenario is tested by
`SbomMarkCore_Revise_Spdx_NewDeterministicNamespace`.

**SbomMarkCore_NoOpSave_KeepsIdentity**: An unchanged SPDX 2.3 document and an unchanged signed CycloneDX 1.6 document
are saved in their own format; the namespace, the serial number, the version and the signature are kept, the documents
are not modified, and no diagnostic is returned. This scenario is tested by `SbomMarkCore_NoOpSave_KeepsIdentity`.

**SbomMarkCore_Revise_CycloneDx_VersionIncremented**: A modified CycloneDX 1.6 document and an unmodified CycloneDX 1.5
document are saved as CycloneDX; both keep their serial number and the version is incremented. This scenario is tested
by `SbomMarkCore_Revise_CycloneDx_VersionIncremented`.

**SbomMarkCore_Revise_SignedCycloneDx_SignatureRemovedWithWarning**: A signed CycloneDX document is modified and saved;
neither the document signature nor the component signature is written, and one SBM2017 warning counts two
occurrences. This scenario is tested by `SbomMarkCore_Revise_SignedCycloneDx_SignatureRemovedWithWarning`.

**SbomMarkCore_Save_CycloneDx17Source_Writes16AndReportsOnly17Data**: A CycloneDX 1.7 document with 1.7-only data is
loaded and saved as CycloneDX; the output is 1.6 and valid against the official 1.6 schema, SBM1106, SBM2006 and SBM2009
are returned, and none of the 1.7-only members is written while the other data is kept. This scenario is tested by
`SbomMarkCore_Save_CycloneDx17Source_Writes16AndReportsOnly17Data`.

**SbomMarkCore_Load_UnsupportedVersion_ReportsFormatAndVersion**: The CycloneDX 1.3, CycloneDX 1.7 and SPDX 3.0
fixtures are rejected with an `SbomException` carrying one SBM1004 error whose message names the detected format and
version. This scenario is tested by `SbomMarkCore_Load_UnsupportedVersion_ReportsFormatAndVersion`.

**SbomMarkCore_Save_SpdxAnnotationsToCycloneDx_WarnsSbm2006**: The annotated SPDX 2.3 document is saved as CycloneDX,
and one SBM2006 warning names the annotations with their count of 2. This scenario is tested by
`SbomMarkCore_Save_SpdxAnnotationsToCycloneDx_WarnsSbm2006`.

**SbomMarkCore_Save_SameDocumentTwice_IdenticalBytes**: Two documents built from the same content are saved in each
format and give identical bytes. This scenario is tested by `SbomMarkCore_Save_SameDocumentTwice_IdenticalBytes`.

**SbomMarkCore_Save_GoldenModel_MatchesCommittedBytes**: The full-package document is saved in both formats, and the
bytes match the committed golden files exactly; the test runs on Windows, Linux and macOS and on every target
framework. This scenario is tested by `SbomMarkCore_Save_GoldenModel_MatchesCommittedBytes`.

**SbomMarkCore_Save_CorpusDocuments_MatchCommittedBytes**: Every corpus model and every foreign fixture is saved in
both formats, and the bytes and the load and save diagnostics (code, severity and message) match the committed files
in `Fixtures/Golden/Corpus` exactly; the test runs on Windows, Linux and macOS and on `net481`, `net10.0` and
`net11.0`. This scenario is tested by `SbomMarkCore_Save_CorpusDocuments_MatchCommittedBytes`.

**SbomMarkCore_Save_GeneratedPackageModel_IdentityFromArtifactAndPackage**: The generated full-package document is saved
in both formats; the CycloneDX serial number is `urn:uuid:` with the UUIDv5 derived from the artifact type `nupkg` and
the purl of the package with its version (decision D8), the CycloneDX version is 1, and the SPDX document namespace
ends with the same UUID. This scenario is tested by
`SbomMarkCore_Save_GeneratedPackageModel_IdentityFromArtifactAndPackage`.

**SbomMarkCore_Save_DifferentPackageVersion_DifferentIdentity**: Two versions of the same package give different serial
numbers. This scenario is tested by `SbomMarkCore_Save_DifferentPackageVersion_DifferentIdentity`.

**SbomMarkCore_Save_RandomIdentityRequested_DiffersPerSave**: A generated document that requests random identifiers is
saved twice, and the serial numbers differ and are version 4 UUIDs. This scenario is tested by
`SbomMarkCore_Save_RandomIdentityRequested_DiffersPerSave`.

**SbomMarkCore_Save_BsiAttributedModel_CycloneDxCarriesBsiFields**: The BSI-attributed full-package document is saved as
CycloneDX, and the output carries the SBOM creator with a URL and an email, the timestamp, the component creator, the
`bsi:component:filename`, `bsi:component:executable`, `bsi:component:archive`, `bsi:component:structured` and
`bsi:component:effectiveLicence` properties, the concluded license, the SHA-512 hash of the distribution reference,
the source code URI and the completeness statements. This scenario is tested by
`SbomMarkCore_Save_BsiAttributedModel_CycloneDxCarriesBsiFields`.

**SbomMarkCore_Load_Spdx_ExposesNtiaElements**: The annotated SPDX 2.3 document exposes its format, version, timestamp
and authors, and a subject with its name, version, supplier, purl, license and depended-on components. This scenario
is tested by `SbomMarkCore_Load_Spdx_ExposesNtiaElements`.

**SbomMarkCore_Load_CycloneDx_ExposesNtiaElements**: The CycloneDX 1.4 document exposes its format, version, timestamp
and authors, and a subject with its name, version, purl, license and a depended-on component with its supplier and
version. This scenario is tested by `SbomMarkCore_Load_CycloneDx_ExposesNtiaElements`.

**SbomMarkCore_PublicApi_AllExportedTypes_ReferenceNoThirdPartyTypes**: Every type that appears in a public or
protected signature of an exported type of the library comes from the library or the framework. This scenario is
tested by `SbomMarkCore_PublicApi_AllExportedTypes_ReferenceNoThirdPartyTypes`.

**SbomMarkCore_SaveLoad_Stream_RoundTripsContent**: The full-package document is saved to a stream in each format and
loaded back, and the format, the subject and the component purls come back; the test runs on `net481`, `net10.0` and
`net11.0`. This scenario is tested by `SbomMarkCore_SaveLoad_Stream_RoundTripsContent`.

**SbomMarkCore_SaveLoad_FilePath_RoundTripsContent**: The full-package document is saved to a temporary file as SPDX
and loaded back, and the subject and the number of components come back. This scenario is tested by
`SbomMarkCore_SaveLoad_FilePath_RoundTripsContent`.

**SbomMarkCore_Package_Layout**: FileAssert opens the packed `DemaConsulting.SbomMark` package and checks its entries
and its package manifest against the acceptance criteria above. This scenario is tested by the FileAssert test
`SbomMarkCore_Package_Layout` in `.fileassert.yaml`.

**SpdxTools_Corpus_Validated**: `pyspdxtools` validates every exported SPDX document and rejects the negative control
(a file without a SHA-1); this is independent evidence that the library writes valid SPDX 2.3. This scenario is
tested by the FileAssert test `SpdxTools_Corpus_Validated` in `.fileassert.yaml`.

**PythonJsonSchema_Corpus_Validated**: The official CycloneDX 1.6 schema files, applied by the Python `jsonschema`
package, accept every exported CycloneDX document and reject the negative control (an unknown component type); this is
independent evidence that the library writes valid CycloneDX 1.6. This scenario is tested by the FileAssert test
`PythonJsonSchema_Corpus_Validated` in `.fileassert.yaml`.
