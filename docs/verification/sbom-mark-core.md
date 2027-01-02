# SbomMarkCore

## Verification Approach

System-level verification of the core library proves its behavior through the public API, as a caller sees it. The
system tests in `test/DemaConsulting.SbomMark.Tests/IntegrationTests.cs` (and `Decoration/DecorationSystemTests.cs` for
decoration, `Packaging/PackagingSystemTests.cs` and `Packaging/PackagingVerifyExtractSystemTests.cs` for embedding,
verification and extraction, and `Generation/FolderGenerationTests.cs` for the SBOM of a folder) load, view and save
SBOMs with the real Api,
Model and Formats subsystems; nothing is mocked. Their inputs are:

- **The corpus models** (`Corpus/CorpusModels.cs`): internal model builders for the cases `minimal`, `full-package` (a
  BSI-attributed package with nested files, three hashes, scopes, completeness statements, license references with
  text and non-ASCII strings), `every-drop` (every kind of data that a format cannot carry), `cycle` (a cyclic
  dependency graph), `every-field` (every field that the writers emit: every component and file kind, every hash
  algorithm that both validators accept, every license form and provenance, every scope and completeness value) and
  `escaping` (strings with every character class that JSON escaping treats specially). They are wrapped as generated
  documents by the test support, so that the writers are tested independently of the generator.
- **The generation fixtures** (`Generation/PackageFixture.cs` and `Generation/GenerationScenarios.cs`): the fixture
  builds a real `.nupkg`, a package cache (the folders `{id}/{version}` of restored packages) and a
  `project.assets.json` in a temporary folder, so that the generator runs from files only. The scenarios reproduce an
  ApiMark.Tool-shaped tool package that bundles project references (an internal project with Antlr4,
  FileSystemGlobbing and Mono.Cecil, a source-only package and two build tools), a Speech.Cli-shaped package with native
  onnxruntime and portaudio binaries, and libraries with declared dependencies. The system tests of generation and
  reporting are in `Generation/GenerationIntegrationTests.cs`.
- **The generation golden files** (`Fixtures/Reports`): the committed CycloneDX and SPDX bytes of the package generated
  from the tool scenario (the library version of the creation tool is masked), and the dependency reports (default and
  full) and the third-party notices of the same package, all compared byte for byte; setting `SBOMMARK_UPDATE_GOLDEN=1`
  rewrites them, and the changes are then reviewed in the diff.
- **The foreign fixtures** (`Fixtures/Foreign`): SBOMs written by other tools: a Microsoft SBOM tool SPDX 2.2 manifest,
  an SpdxTool-decorated SPDX document, an annotated SPDX 2.3 document, hand-made CycloneDX 1.4 and 1.5 documents, and
  a dotnet-CycloneDX 1.6 document.
- **The unsupported fixtures** (`Fixtures/Unsupported`): CycloneDX 1.3 and 1.7 and SPDX 3.0 documents.
- **The golden files** (`Fixtures/Golden`): the committed CycloneDX and SPDX bytes of the `full-package` model, and in
  `Fixtures/Golden/Corpus` the bytes and the load and save diagnostics of every corpus document in both formats. The
  corpus golden files were generated with the CycloneDX library implementation of the formats, before SbomMark's own
  format types replaced it (decision D29), so they prove that the output did not change.
- **The official schemas** (`Fixtures/Schemas`): the byte-identical copies of the official CycloneDX 1.4 to 1.7 and SPDX
  2.2 and 2.3 JSON schemas that the tool embeds for its `validate` command (the `Commands/Schemas` folder of the tool
  project), linked into the test project, with their sources, versions, SHA-256 values and licenses in the README of
  that folder. The library tests use the CycloneDX 1.6 and SPDX 2.3 files.

In-process, every written CycloneDX document is validated against the official CycloneDX 1.6 schema, and every written
SPDX document against the official SPDX 2.3 schema and the semantic rules that the official SPDX validator checks; the
schemas are applied by NJsonSchema, a JSON Schema engine independent of the writers, offline from the linked files
(a dependency of the test project only: the library does not use it, decision D81),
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
- **Target frameworks**: the system tests run on .NET 10 (`net10.0`) and .NET 11 (`net11.0`).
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
- The extracted SPDX document of a package is under the namespace base of the embedded document, or under the base that
  the caller gives; an invalid base is SBM3011 and nothing is written.
- A CycloneDX 1.7 document is saved as valid CycloneDX 1.6, with SBM1106 and a warning that counts the 1.7-only data.
- Each validator log ends with `Summary: N documents checked, 0 failed`, and the negative controls are rejected.
- A PandocTool-shaped package decorated with the Pandoc decoration lists Pandoc, the wrapper and the SDK, moves the
  binaries under the components that contain them, matches the declared hash to the file hash, and writes valid
  CycloneDX 1.6 and SPDX 2.3 documents; a decoration with an unsupported schema version or a YAML anchor is rejected.
- The output matches the committed golden files byte for byte on every operating system and target framework, and the
  corpus written by each target framework is byte-identical.
- The generated SBOM of a package describes its subject, files and dependencies with the NTIA minimum elements and the
  BSI fields that generation derives, lists every dependency (including those bundled through project references and the
  build-only ones) with its classification, maps every shipped binary to a component, and is byte-identical for
  identical inputs and matches its committed golden files on every operating system and target framework.
- The dependency report and the third-party notices of the tool scenario match their golden files, and the options of
  the report list what they promise and no more.
- The package holds `DemaConsulting.SbomMark.dll` under `lib/` for `net10.0` and `net11.0` and for
  no other target framework, depends on SharpYaml and FileScope for every target framework (no SBOM format library,
  not on Polyfill or System.Text.Json), and holds
  `THIRD-PARTY-NOTICES.md`, its readme and an SPDX SBOM under `_manifest/`.
- Generation evaluates the BSI profile on the generated SBOM and reports each failed rule once, as a warning.
- The generation result groups the conformance findings by profile, as the same diagnostics, without changing them
  (decision D80).
- A decoration file nested beyond 64 levels (even 100,000 levels) is SBM4001 at its position and a license policy file
  whose aliases expand beyond 100,000 nodes is SBM7305 with the limit and a line and column; the test process survives.
- Checking an SBOM against the BSI profile reports an SPDX 2.3 document by format only (SBM7210), the NTIA profile
  reports a component without a supplier by name, and a license policy reports a denied license as an error.
- A conformance waiver that a run records in the SBOM is shown and not applied by a later check: a component finding
  that an option waiver accepts leaves the diagnostics and the counts of the run and is listed as waived, both written
  formats record the waiver, the check of the loaded file lists the record and keeps the finding, the check that is
  given the same waiver lists the same waived finding, and the expiry is compared with the timestamp of the SBOM and
  not the date of today (decision D82).

## Test Scenarios

**SbomMarkCore_Generate_Waiver_ExcludedFromTheGateRecordedInBothFormatsAndCheckedBack**: A waiver that an option gives
for a component of the package leaves the finding out of the diagnostics and the counts of the generation run and is
listed as waived; the SBOM records it in CycloneDX and in SPDX, and a check of each written file, loaded back, lists the
record as not applied and keeps the finding, while a check that is given the same waiver lists the same waived finding;
the waiver holds on the day it names and has expired the day after, judged by the timestamp of the SBOM,
with the finding returning with SBM7313. This scenario is tested by the test of the same name.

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
in `Fixtures/Golden/Corpus` exactly; the test runs on Windows, Linux and macOS and on `net10.0` and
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
`bsi:component:effectiveLicense` properties, the concluded license, the SHA-512 hash of the distribution reference, the
source code URI (as `vcs` and `source-distribution` references) and the completeness statements. This scenario is tested
by `SbomMarkCore_Save_BsiAttributedModel_CycloneDxCarriesBsiFields`.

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
loaded back, and the format, the subject and the component purls come back; the test runs on `net10.0` and
`net11.0`. This scenario is tested by `SbomMarkCore_SaveLoad_Stream_RoundTripsContent`.

**SbomMarkCore_SaveLoad_FilePath_RoundTripsContent**: The full-package document is saved to a temporary file as SPDX
and loaded back, and the subject and the number of components come back. This scenario is tested by
`SbomMarkCore_SaveLoad_FilePath_RoundTripsContent`.

**SbomMarkCore_Apply_PandocDecoration_PandocContainedWithFiles**: A generated model shaped on the PandocTool package (a
bundled Pandoc binary, its license text, the wrapper DLL and a Microsoft package) is decorated with the Pandoc
decoration of the Decoration design, with the variables given by the caller (including the SHA-256 of the binary). The
document lists Pandoc (GPL-2.0-or-later, concluded with the provenance decoration, incomplete dependencies, a GitHub
purl and John MacFarlane as supplier), the wrapper and the .NET SDK (a build dependency), the Microsoft package gets
its corrected supplier, the binary sits under Pandoc and the wrapper DLL under the wrapper while the license text stays
with the subject, and the declared hash of Pandoc equals the hash of the binary. The CycloneDX output is valid against
the official 1.6 schema and shows Pandoc with its nested file and the SDK as excluded; the SPDX output passes the
schema and semantic rules and shows Pandoc as a package with its file and a CONTAINS relationship. This scenario is
tested by `SbomMarkCore_Apply_PandocDecoration_PandocContainedWithFiles`.

**SbomMarkCore_Apply_HashFileDecoration_HashesComeFromTheArchive**: A Pandoc component of a decoration declares
`hashes.sha512-file` with the path of an upstream archive on disk instead of literal hashes, and the decoration is
parsed and applied to the PandocTool-shaped document. The component has the SHA-256 and SHA-512 that the .NET hash
functions give for the archive, both saved formats contain them, no warning is returned and the model is valid. This
scenario is tested by `SbomMarkCore_Apply_HashFileDecoration_HashesComeFromTheArchive` (decision D76).

**SbomMarkCore_Generate_TextFilesDecoration_NoticesCarryLicenseTextAndCopyrightFromThePackage**: The package of a
repackaged Pandoc ships `docs/COPYING.rtf` and `docs/COPYRIGHT.txt`, and a decoration names them with
`license-text-file`, `copyright-file` and `copyright-pattern`. The package is generated through the public API and the
third-party notices are written: they print the text that was read from the RTF file (a sentence of it, no control
words) and the copyright line of the shipped file, and not the sentence that links to the license list; the generation
returns no error. This scenario is tested by the test of the same name (decision D77).

**SbomMarkCore_Apply_UnsupportedSchemaVersion_Rejected**: A decoration file that declares `sbommark-decoration/2` is
rejected with one SBM4002 error that names the version, the supported identifier and the position. This scenario is
tested by `SbomMarkCore_Apply_UnsupportedSchemaVersion_Rejected`.

**SbomMarkCore_Apply_YamlAnchor_Rejected**: A decoration file that shares a party through an anchor and an alias is
rejected with two SBM4003 errors, one for each, with their positions. This scenario is tested by
`SbomMarkCore_Apply_YamlAnchor_Rejected`.

**SbomMarkCore_Apply_DecorationNestedBeyondLimit_RejectedSbm4001**: A decoration whose component name is nested 65
levels deep, and one nested 100,000 levels deep, are parsed through `SbomDecoration.Parse`; each gives one SBM4001 at
line 4, column 72 (the level that exceeds the limit), the message names the limit of 64, and the process survives. This
scenario is tested by `SbomMarkCore_Apply_DecorationNestedBeyondLimit_RejectedSbm4001`.

**SbomMarkCore_Apply_LoadedDocument_SavesAsRevision**: A loaded CycloneDX document is decorated with a bundled
component; the saved document lists it, the read-only view shows it, and the document version is the next one (a
revision). This scenario is tested by `SbomMarkCore_Apply_LoadedDocument_SavesAsRevision`.

**SbomMarkCore_Generate_ThirdPartyWithoutConcluded_WarnsSbm7207Once**: The package with a declared third-party
dependency is generated with the default profile; the diagnostics hold exactly one SBM7207 warning that names
`Declared.Pkg` and cites its clause, and no SBM72xx code appears twice. This scenario is tested by
`SbomMarkCore_Generate_ThirdPartyWithoutConcluded_WarnsSbm7207Once`.

**SbomMarkCore_Generate_ConformanceProfiles_NoneOtherAndUnknown**: The same package is generated with no profile (no
SBM7xxx diagnostic), with `ntia-2021` (no SBM72xx diagnostic) and with an unknown profile (SBM7306). This scenario is
tested by `SbomMarkCore_Generate_ConformanceProfiles_NoneOtherAndUnknown`.

**SbomMarkCore_Generate_ConformanceSummary_ListsFindingsOfTheDefaultProfile**: The package with a declared third-party
dependency is generated with the default profile and with no profile. The first result has one profile,
`bsi-tr-03183-2`, whose findings hold the SBM7207 warning of the diagnostics (the same object), with no error and as
many warnings as findings; the second has a summary that is not null, without profiles and without notes (decision
D80). This scenario is tested by `SbomMarkCore_Generate_ConformanceSummary_ListsFindingsOfTheDefaultProfile`.

**SbomMarkCore_Check_BsiOnSpdx23_FormatFinding**: The SPDX 2.3 fixture `spdx-annotated-23.spdx.json` is loaded and
checked against the BSI profile; the only finding is SBM7210, naming SPDX 2.3 and citing clause 4 of the guideline. This
scenario is tested by `SbomMarkCore_Check_BsiOnSpdx23_FormatFinding`.

**SbomMarkCore_Check_NtiaMissingSupplier_Finding**: The conformant sample, with and without the supplier of a
dependency, is saved as CycloneDX, loaded and checked against the NTIA profile; the first has no finding and the second
has SBM7001, naming the dependency and citing the NTIA clause. This scenario is tested by
`SbomMarkCore_Check_NtiaMissingSupplier_Finding`.

**SbomMarkCore_Generate_BuildOnlyPackage_ConformanceSkipsItByDefault**: Generating the SBOM of a tool with build-only
analyzers under all three profiles keeps the analyzers in both formats (`scope: excluded` in CycloneDX) but names none
of them in a warning, reports them in one SBM7307 information, and names them in SBM7207 when
`ConformanceIncludeExcluded` is set. This scenario is tested by the test of the same name; the check of a loaded
document is covered by the Conformance subsystem scenarios.

**SbomMarkCore_Generate_ReviewedConclusion_ConcludedInBothFormatsAndSatisfiesSbm7207**: The fixture library with a
declared dependency (`Declared.Pkg`, declared `Apache-2.0`) is generated with a reviewed conclusion of `MIT` for
`declared.pkg` at version `1.0.0`. The model has the concluded license `MIT`, the provenance review and the declared
license unchanged; the CycloneDX component has a license object acknowledged `concluded` with
`sbommark:licenseProvenance=review` and the reason property; the SPDX package has `licenseConcluded` `MIT` and the
reason in its license comments; the SBM7207 finding no longer names `Declared.Pkg` and still names the dependency that
has no conclusion. This scenario is tested by the test of the same name (decision D54).

**SbomMarkCore_Generate_ReviewedConclusion_PrecedenceDecorationThenItemThenDeclaredCopy**: The same package is generated
with `ConcludeFromDeclared` (the conclusion is the declared `Apache-2.0` with the provenance declared-copy), with the
reviewed conclusion added (`MIT`, review), and with a decoration that states `concluded-license: BSD-3-Clause`
(`BSD-3-Clause`, decoration, and no reason or reviewed declared property); a decoration that states no concluded license
leaves the reviewed conclusion, its reason and its reviewed declared license (`Apache-2.0`). This scenario is tested by
the test of the same name.

**SbomMarkCore_Generate_ReviewedConclusion_RangeAndDeclaredGuard_RecordedInBothFormatsOrWarnsSbm3049**: The same package
(declared `Apache-2.0`) is generated with a reviewed conclusion for the range `[1.0.0, 2.0.0)` and the declared license
`apache-2.0`: the model, the CycloneDX component (a property) and the SPDX package (a comment line) record the reviewed
declared license `Apache-2.0` next to the reason, with no SBM3046, SBM3047 or SBM3049. With the declared license `MIT`
there is one SBM3049 warning that names both licenses, and no conclusion. This scenario is tested by the test of the
same name (decision D55).

**SbomMarkCore_Generate_ReviewedConclusion_ResolvesSbm3004**: A dependency whose nuspec names no license gives SBM3004;
with a reviewed conclusion for it there is no SBM3004 and the component is concluded `MIT`. This scenario is tested by
the test of the same name (decision D50 skips a component whose concluded license is an expression).
**SbomMarkCore_Check_DeniedLicense_Error**: An MIT package with a GPL-3.0-only dependency is saved as CycloneDX, loaded
and checked against a policy that denies GPL-3.0-only; the only finding is the error SBM7301, naming
`Gpl.Dependency (GPL-3.0-only)`. This scenario is tested by `SbomMarkCore_Check_DeniedLicense_Error`.

**SbomMarkCore_Check_PolicyAliasBomb_RejectedSbm7305**: A loaded document is checked through `SbomDocument.Check`
against a license policy file whose aliases expand to more than half a million nodes; the check throws one SBM7305 at
the policy file whose message names the limit of 100,000 and a line and column. This scenario is tested by
`SbomMarkCore_Check_PolicyAliasBomb_RejectedSbm7305`.

**SbomMarkCore_Generate_PublishFolder_ListsDepsJsonPackages**: The SBOM of a small publish folder, generated through the
public API, has the folder as its subject, the packages of the deps file as its components (with their versions) and the
files of the folder. This scenario is tested by `SbomMarkCore_Generate_PublishFolder_ListsDepsJsonPackages`.

**SbomMarkCore_Verify_TamperedFile_ReportsHashMismatch**: A package that embeds its SBOMs verifies without a finding;
after one of its files is replaced, `NupkgSbom.Verify` reports SBM6002, an error that names the file. This scenario is
tested by `SbomMarkCore_Verify_TamperedFile_ReportsHashMismatch`.

**SbomMarkCore_Extract_SignedPackage_SidecarHasArtifactSha512**: After a signature entry is added to a package that
embeds its SBOMs, `NupkgSbom.Extract` writes sidecars whose subject has the SHA-512 of the signed package, whose
CycloneDX version is 2, and that verify the package. This scenario is tested by
`SbomMarkCore_Extract_SignedPackage_SidecarHasArtifactSha512`.

**SbomMarkCore_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar**: A package whose SBOMs were generated under the
namespace base `https://github.com/demaconsulting/FileScope/sbom` and embedded is extracted as SPDX; the namespaces of
the embedded and the extracted document both start with that base followed by `/Fixture.Lib-1.0.0-`, and they differ
(decision D72). This scenario is tested by `SbomMarkCore_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar`.

**SbomMarkCore_Extract_NamespaceBaseOption_SetsBaseOrRejectsInvalid**: A package whose SBOMs were generated under a
project base is extracted as SPDX with the namespace base of `SbomExtractOptions`
`https://github.com/demaconsulting/FileScope/releases/download/v1.0.0`; the namespace of the sidecar starts with that
base followed by `/Fixture.Lib-1.0.0-`. The base `not a uri` throws an `SbomException` with the error SBM3011, and no
folder is created (decision D72). This scenario is tested by
`SbomMarkCore_Extract_NamespaceBaseOption_SetsBaseOrRejectsInvalid`.

**SbomMarkCore_Embed_Nupkg_OtherEntriesUnchanged**: A generated package gets both SBOMs and the notices embedded; the
documented paths `_manifest/cyclonedx_1.6/manifest.cdx.json`, `_manifest/spdx_2.3/manifest.spdx.json` and
`_manifest/notices/THIRD-PARTY-NOTICES.md` follow the original entries, every original entry is byte-identical and keeps
its compressed size (it was copied, not recompressed), and the embedded CycloneDX SBOM loads and describes the package.
This scenario is tested by `SbomMarkCore_Embed_Nupkg_OtherEntriesUnchanged`.

**SbomMarkCore_Embed_FailureMidWrite_OriginalIntact**: The embedding fails after the changed copy is written and before
it replaces the package; the package is byte-identical to the original and no temporary file is left next to it. This
scenario is tested by `SbomMarkCore_Embed_FailureMidWrite_OriginalIntact`.

**SbomMarkCore_Generate_ExpectedIdentityDiffers_WarnsNuspecWins**: A legacy name and version that differ from the
nuspec of the package give one SBM5003 warning for each differing value, naming both values, and the document has the
identity of the nuspec. This scenario is tested by `SbomMarkCore_Generate_ExpectedIdentityDiffers_WarnsNuspecWins`.

**SbomMarkCore_Generate_ExpectedIdentityMatches_NoWarning**: An expected name and version that equal those of the nuspec
give no SBM5003 warning. This scenario is tested by `SbomMarkCore_Generate_ExpectedIdentityMatches_NoWarning`.

**SbomMarkCore_Package_Layout**: FileAssert opens the packed `DemaConsulting.SbomMark` package and checks its entries
and its package manifest against the acceptance criteria above. This scenario is tested by the FileAssert test
`SbomMarkCore_Package_Layout` in `.fileassert.yaml`.

**SbomMarkCore_Generate_Package_DescribesSubjectFilesAndDependencies**: A package with a declared dependency is
generated and saved; the document describes the package as the subject with its payload files and its dependencies. This
scenario is tested by `SbomMarkCore_Generate_Package_DescribesSubjectFilesAndDependencies`.

**SbomMarkCore_Generate_PackageVersionFromNuspec_NotProjectVersion**: The subject has the id and the version of the
nuspec inside the package, whatever the project version says. This scenario is tested by
`SbomMarkCore_Generate_PackageVersionFromNuspec_NotProjectVersion`.

**SbomMarkCore_Generate_Package_EveryFileHasSha1Sha256Sha512**: Every payload file of the generated SBOM has SHA-1,
SHA-256 and SHA-512 hashes. This scenario is tested by `SbomMarkCore_Generate_Package_EveryFileHasSha1Sha256Sha512`.

**SbomMarkCore_Generate_Package_ExcludesOpcPartsAndManifest**: The OPC parts, the signature and the `_manifest/` entries
of a package are not files of the SBOM, and the nuspec is. This scenario is tested by
`SbomMarkCore_Generate_Package_ExcludesOpcPartsAndManifest`.

**SbomMarkCore_Generate_CaseCollidingEntries_Rejected**: A package with two entries that differ only by case is
rejected with SBM3012. This scenario is tested by `SbomMarkCore_Generate_CaseCollidingEntries_Rejected`.

**SbomMarkCore_Generate_NoNetwork_Succeeds**: The library references no `System.Net` assembly, and generation from files
only succeeds. This scenario is tested by `SbomMarkCore_Generate_NoNetwork_Succeeds`.

**SbomMarkCore_Generate_PrivateSourceOnlyPackage_ListedAsEmbedded**: A source-only package is listed as embedded source
and as shipped. This scenario is tested by `SbomMarkCore_Generate_PrivateSourceOnlyPackage_ListedAsEmbedded`.

**SbomMarkCore_Generate_BundledToolDependency_ContainsMatchedFile**: A package whose file is byte-identical to a payload
file of the tool contains that file. This scenario is tested by
`SbomMarkCore_Generate_BundledToolDependency_ContainsMatchedFile`.

**SbomMarkCore_Generate_AnalyzerPackage_ListedAsBuildScope**: An analyzer package is listed with the Build scope. This
scenario is tested by `SbomMarkCore_Generate_AnalyzerPackage_ListedAsBuildScope`.

**SbomMarkCore_Generate_ProjectReferenceBundledAssemblies_AllListed**: In the ApiMark.Tool-shaped package, Antlr4,
FileSystemGlobbing and Mono.Cecil, which the bundled project reference brings, are all listed. This scenario is tested
by `SbomMarkCore_Generate_ProjectReferenceBundledAssemblies_AllListed`.

**SbomMarkCore_Generate_DirectAndTransitive_BothListed**: A direct and a transitive dependency are both listed, with the
transitive one reached through the direct one. This scenario is tested by
`SbomMarkCore_Generate_DirectAndTransitive_BothListed`.

**SbomMarkCore_Generate_Default_IncludesBuildDependencies**: The default run lists the build-time and development-only
packages. This scenario is tested by `SbomMarkCore_Generate_Default_IncludesBuildDependencies`.

**SbomMarkCore_Generate_ExcludeBuildDependencies_OmitsThemAndReportsSbm3013**: With the option off, they are omitted and
one SBM3013 information diagnostic names them. This scenario is tested by
`SbomMarkCore_Generate_ExcludeBuildDependencies_OmitsThemAndReportsSbm3013`.

**SbomMarkCore_Generate_ExcludeImplicitPackages_PackOnlyProjectHasNoImplicitPackages**: The pack-only project is
generated with and without `ExcludeImplicitPackages` and each document is written in both formats: the default lists
`NETStandard.Library` and `Microsoft.NETCore.Platforms` in CycloneDX and in SPDX, the option leaves both out of both
formats, the build tool that the project references itself stays, and one SBM3013 information names what was left out.
This scenario is tested by `SbomMarkCore_Generate_ExcludeImplicitPackages_PackOnlyProjectHasNoImplicitPackages`
(decision D75).

**SbomMarkCore_Generate_DotnetToolPackageType_SubjectIsApplication**: A package whose nuspec declares the package type
`DotnetTool` is generated with no kind, with the kind `library`, and beside a package without the package type, and each
document is written in both formats: the tool is CycloneDX type `application` and SPDX `primaryPackagePurpose`
`APPLICATION`, the explicit `library` wins and gives `library` and `LIBRARY`, and the package without the package type
is a library in both formats. This scenario is tested by
`SbomMarkCore_Generate_DotnetToolPackageType_SubjectIsApplication` (decision D76).

**SbomMarkCore_Generate_PackableProjectReference_NuGetDependencyWithBuiltVersion**: A packable project reference is a
NuGet dependency with the version that was built. This scenario is tested by
`SbomMarkCore_Generate_PackableProjectReference_NuGetDependencyWithBuiltVersion`.

**SbomMarkCore_Generate_BundledPublishedProject_ContainedWithRealPurl**: A bundled project whose id is in
`PublishedProjects` is contained and has its real `pkg:nuget` purl. This scenario is tested by
`SbomMarkCore_Generate_BundledPublishedProject_ContainedWithRealPurl`.

**SbomMarkCore_Generate_BundledInternalProject_FirstPartyGenericPurl**: A bundled project that is not published is a
first-party component with the generic purl `pkg:generic/{name}@{version}` and no NuGet purl. This scenario is tested by
`SbomMarkCore_Generate_BundledInternalProject_FirstPartyGenericPurl`.

**SbomMarkCore_Generate_PublishedProjectWithUnsetRestoreVersion_TakesVersionOfPackage**: A published bundled project
whose restore data says `0.0.0` has the version of the package in its purl, and no SBM3017 is reported. This scenario is
tested by `SbomMarkCore_Generate_PublishedProjectWithUnsetRestoreVersion_TakesVersionOfPackage`.

**SbomMarkCore_Generate_PublishedProjectEntryWithVersion_UsesThatVersion**: An `id=version` entry of
`PublishedProjects` gives the project that version. This scenario is tested by
`SbomMarkCore_Generate_PublishedProjectEntryWithVersion_UsesThatVersion`.

**SbomMarkCore_Generate_PublishedProjectEntryInvalid_ThrowsSbm3044**: An entry with a version that is not a package
version (`Fixture.Core=not-a-version`), with an empty version or with no id throws `SbomException` with the error
SBM3044 that names the entry, and the release version is not substituted. This scenario is tested by
`SbomMarkCore_Generate_PublishedProjectEntryInvalid_ThrowsSbm3044`.

**SbomMarkCore_Generate_BundledAssetsBinding_AttributesTheBundledToolAndItsGraph**: A package that bundles a tool and
an internal library under `tools/` with the restore data of the tool bound as `Bundled`: the tool and the library are
published siblings with the version of the package, the package of the library has its purl and license, the subject
contains the tool and the library, the tool depends on the library and the library on the package, each binary, the
`.deps.json`, the `.runtimeconfig.json` and the `.xml` file belongs to the component that brought it, and the run
reports no SBM3016. This scenario is tested by
`SbomMarkCore_Generate_BundledAssetsBinding_AttributesTheBundledToolAndItsGraph`.

**SbomMarkCore_Generate_BundledAssetsBindingNotPublished_FirstPartyComponentWithGraph**: The same package without the
published ids has the tool and the library as first-party components without a purl, the package with its purl, and no
SBM3016. This scenario is tested by
`SbomMarkCore_Generate_BundledAssetsBindingNotPublished_FirstPartyComponentWithGraph`.

**SbomMarkCore_Generate_RootDocumentIdenticalToDependencyFile_StaysWithSubject**: An `Icon.png` at the root of a package
that is byte-identical to a file of a dependency belongs to the subject, while the dependency's binary belongs to the
dependency. This scenario is tested by `SbomMarkCore_Generate_RootDocumentIdenticalToDependencyFile_StaysWithSubject`.

**SbomMarkCore_Generate_BundledProject_StatesCompletenessAndCarriesAssemblyHashes**: The bundled first-party project of
the tool package has complete dependencies and contents, the SHA-512 of its shipped assembly, its file name and the
properties `sbommark:completenessSource=build` and `sbommark:hashSource=payload`, both formats write them, SBM7206 and
SBM7208 do not name it, and a third-party package of the same package keeps its unknown contents. This scenario is
tested by `SbomMarkCore_Generate_BundledProject_StatesCompletenessAndCarriesAssemblyHashes` (decision D67).

**SbomMarkCore_Generate_SiblingPackages_SameIdentityForSameComponent**: The SBOMs of two sibling packages give the same
component the same purl and reference identifier in both formats. This scenario is tested by
`SbomMarkCore_Generate_SiblingPackages_SameIdentityForSameComponent`.

**SbomMarkCore_Generate_BundledDllWithOtherTfm_RecordsShippedTfm**: A bundled assembly of another target framework
records the framework that ships. This scenario is tested by
`SbomMarkCore_Generate_BundledDllWithOtherTfm_RecordsShippedTfm`.

**SbomMarkCore_Generate_NoSelfReferenceAndNoZeroVersion**: The subject is not its own dependency and no component has
the version 0.0.0. This scenario is tested by `SbomMarkCore_Generate_NoSelfReferenceAndNoZeroVersion`.

**SbomMarkCore_Generate_EveryShippedDll_MapsToComponent**: Every DLL of the package that bundles project references is a
file of a component or of the subject. This scenario is tested by
`SbomMarkCore_Generate_EveryShippedDll_MapsToComponent`.

**SbomMarkCore_Generate_UnattributedBinary_WarnsSbm3016**: A binary that nothing accounts for gives the warning SBM3016.
This scenario is tested by `SbomMarkCore_Generate_UnattributedBinary_WarnsSbm3016`.

**SbomMarkCore_Generate_Package_HasNtiaMinimumElements**: Every component of a generated package has a supplier, a name,
a version and a unique identifier, and the document has the dependency relationships, the author and the timestamp. This
scenario is tested by `SbomMarkCore_Generate_Package_HasNtiaMinimumElements`.

**SbomMarkCore_Generate_LeafPackage_KnownEmptyInBothFormats**: A package without dependencies is a known-empty
dependency set, distinct from unknown, in both formats. This scenario is tested by
`SbomMarkCore_Generate_LeafPackage_KnownEmptyInBothFormats`.

**SbomMarkCore_Generate_UnmatchedNuspecDependency_UnknownInBothFormats**: A nuspec dependency that the restore data
lacks is an unknown dependency set in both formats. This scenario is tested by
`SbomMarkCore_Generate_UnmatchedNuspecDependency_UnknownInBothFormats`.

**SbomMarkCore_Generate_StaleAssets_WarnsSbm3014**: An assets file that does not match the nuspec dependencies gives the
warning SBM3014. This scenario is tested by `SbomMarkCore_Generate_StaleAssets_WarnsSbm3014`.

**SbomMarkCore_Generate_UnboundExtraAssets_ErrorSbm3002**: An extra assets file without a binding to a target framework
is rejected with SBM3002. This scenario is tested by `SbomMarkCore_Generate_UnboundExtraAssets_ErrorSbm3002`.

**SbomMarkCore_Generate_ThirdPartyDefault_NoConcluded**: A third-party package has no concluded license by default. This
scenario is tested by `SbomMarkCore_Generate_ThirdPartyDefault_NoConcluded`.

**SbomMarkCore_Generate_ConcludeFromDeclared_ConcludedWithProvenance**: With `ConcludeFromDeclared`, the concluded
license is the declared one with the provenance `declared-copy`. This scenario is tested by
`SbomMarkCore_Generate_ConcludeFromDeclared_ConcludedWithProvenance`.

**SbomMarkCore_Generate_Subject_ConcludedFirstParty**: The subject has its declared license as concluded license with
the provenance `first-party`. This scenario is tested by `SbomMarkCore_Generate_Subject_ConcludedFirstParty`.

**SbomMarkCore_Generate_SameInputs_IdenticalBytes**: Two runs with the same inputs and timestamp give identical bytes in
both formats. This scenario is tested by `SbomMarkCore_Generate_SameInputs_IdenticalBytes`.

**SbomMarkCore_Generate_GoldenFile_MatchesOnAllPlatforms**: The tool scenario is generated and saved in both formats,
and the bytes (with the tool version masked) match the committed golden files in `Fixtures/Reports`; the test runs on
Windows, Linux and macOS and on every target framework. This scenario is tested by
`SbomMarkCore_Generate_GoldenFile_MatchesOnAllPlatforms`.

**SbomMarkCore_Generate_SameIdVersion_SameSerialAndNamespaceUuid**: Two builds of one package id and version with
different content give the same serial number and namespace UUID. This scenario is tested by
`SbomMarkCore_Generate_SameIdVersion_SameSerialAndNamespaceUuid`.

**SbomMarkCore_Generate_DifferentVersion_DifferentSerial**: Two versions of one package give different serial numbers.
This scenario is tested by `SbomMarkCore_Generate_DifferentVersion_DifferentSerial`.

**SbomMarkCore_Generate_RandomIdentity_DiffersPerRun**: With `RandomIdentity`, two runs give different serial numbers.
This scenario is tested by `SbomMarkCore_Generate_RandomIdentity_DiffersPerRun`.

**SbomMarkCore_Generate_Package_CycloneDxCarriesBsiFields**: The CycloneDX output of a generated package carries the BSI
fields that generation derives: the SBOM creator with a URL, the component creator, the file name, the executable,
archive and structured properties, the SHA-512 of the deployable component with its URL, and the source repository.
This scenario is tested by `SbomMarkCore_Generate_Package_CycloneDxCarriesBsiFields`.

**SbomMarkCore_Report_Golden_MatchesExpected**: The dependency report of the tool scenario, in its default and its full
form, matches the committed golden files in `Fixtures/Reports`. This scenario is tested by
`SbomMarkCore_Report_Golden_MatchesExpected`.

**SbomMarkCore_Report_Default_DirectShippedOnly**: The default report lists the direct, shipped dependencies only. This
scenario is tested by `SbomMarkCore_Report_Default_DirectShippedOnly`.

**SbomMarkCore_Report_AllDependencies_ListsTransitive**: With `Dependencies` set to `All`, the report also lists the
transitive dependencies. This scenario is tested by `SbomMarkCore_Report_AllDependencies_ListsTransitive`.

**SbomMarkCore_Report_BuildDependencies_SeparateSection**: With `IncludeBuildDependencies`, the build-time components
are in a separate section. This scenario is tested by `SbomMarkCore_Report_BuildDependencies_SeparateSection`.

**SbomMarkCore_Notices_Golden_NoVersions**: The third-party notices of the tool scenario match the committed golden file
and hold no component version. This scenario is tested by `SbomMarkCore_Notices_Golden_NoVersions`.

**SbomMarkCore_Notices_BundledTransitive_Covered**: The notices cover a transitive component that the package bundles.
This scenario is tested by `SbomMarkCore_Notices_BundledTransitive_Covered`.

**SpdxTools_Corpus_Validated**: `pyspdxtools` validates every exported SPDX document and rejects the negative control
(a file without a SHA-1); this is independent evidence that the library writes valid SPDX 2.3. This scenario is
tested by the FileAssert test `SpdxTools_Corpus_Validated` in `.fileassert.yaml`.

**PythonJsonSchema_Corpus_Validated**: The official CycloneDX 1.6 schema files, applied by the Python `jsonschema`
package, accept every exported CycloneDX document and reject the negative control (an unknown component type); this is
independent evidence that the library writes valid CycloneDX 1.6. This scenario is tested by the FileAssert test
`PythonJsonSchema_Corpus_Validated` in `.fileassert.yaml`.

The hostile input scenarios below and the fixed limits scenario cover the coded diagnostics of damaged and hostile
input, the structural limits of the parsers (nesting and license expressions) and the bounded reads from packages. The
size of a file that the caller names directly (an SBOM to load, a decoration or license policy file, the dependency
manifests of a payload folder) is not limited (decision D73), and no scenario tests it.

**SbomMarkCore_Load_HostileSboms_ReportedWithTheirCodes**: A CycloneDX document with a null component, an SPDX document
with a null package and a CycloneDX document whose timestamp holds NUL characters are each rejected with SBM1003, and
one whose component name escapes a surrogate without its pair with SBM1002, never SBM9001; a component with 20,000
license entries loads, and the SPDX document saved from it holds the conjunction of the 20,000 licenses. This scenario
is tested by
`SbomMarkCore_Load_HostileSboms_ReportedWithTheirCodes`.

**SbomMarkCore_FixedLimits_InputBeyondLimit_ReportedWithTheirCodes**: A CycloneDX license expression in 65 levels of
parentheses loads with the warning SBM1104 (the invalid license is replaced by NOASSERTION), while one in 64 levels
loads as `MIT` without it; a package whose embedded CycloneDX SBOM expands to one byte more than 16 MiB is refused by
`NupkgSbom.ReadEmbedded` with one SBM3007 that names the limit, and so is a package without the SBOMs of SbomMark whose
three other SBOMs of 12 MiB each are beyond 32 MiB in total. This scenario is tested by
`SbomMarkCore_FixedLimits_InputBeyondLimit_ReportedWithTheirCodes`.

**SbomMarkCore_Generate_HostileRestoreFiles_ReportedWithTheirCodes**: A folder whose dependency manifest has a library
key without a name generates with the warning SBM3019, and the same folder bound to an assets file whose library key has
no version fails with SBM3001 and without SBM9001. This scenario is tested by
`SbomMarkCore_Generate_HostileRestoreFiles_ReportedWithTheirCodes`.
