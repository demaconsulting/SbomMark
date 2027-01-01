# Introduction

This document provides the verification design for SbomMark, which generates CycloneDX and SPDX
software bills of materials during .NET builds. SbomMark is structured as three systems: SbomMarkCore
(the core library), SbomMarkMsbuild (the MSBuild extension), and SbomMarkTool (the command-line tool).

## Purpose

The purpose of this document is to describe how each requirement for SbomMark is
verified. For every software item — system, subsystem, and unit — this document names the
verification approach, identifies the test scenarios (including boundary conditions and error
paths), describes what is mocked or stubbed, and maps each requirement to at least one named
test scenario. The document does not restate design; it explains how the design is proven correct.

## Scope

This document covers the verification design for the following software items:

**Local items:**

- **SbomMarkCore** — system, subsystem, and unit verification:
  - **SbomMarkLibrary** — public type reporting the informational version of the core library
  - **Api** subsystem
    - **SbomDocument** — loading, read-only view and saving of SBOMs
    - **ComponentInfo** — read-only view of a component
    - **SbomDiagnostic** — coded diagnostics, `SbomException` and the diagnostic catalog
    - **SbomGenerator** — the generator entry point with its options and result types
    - **NupkgSbom** — the public facade of the Packaging subsystem
  - **Model** subsystem
    - **SbomModel** — neutral SBOM model and its data types
    - **ContentHashes** — content hashes and payload file hashes
    - **LicenseExpression** — license values and SPDX license expressions
    - **SpdxLicenseList** — embedded SPDX License List identifiers
    - **PackageUrl** — package URL parsing and canonical rendering
    - **SbomIdentity** — serial numbers and document namespaces
    - **ModelOrdering** — canonical ordering
  - **Formats** subsystem
    - **FormatDetector** — format detection from the content
    - **FormatRegistry** — the format adapters and their registry
    - **CycloneDxWriter** — CycloneDX 1.6 writer
    - **CycloneDxReader** — CycloneDX 1.4 to 1.7 reader
    - **SpdxWriter** — SPDX 2.3 writer
    - **SpdxReader** — SPDX 2.2 and 2.3 reader
    - **JsonOutput** — deterministic JSON bytes
    - **CycloneDxJsonModel** — SbomMark's own CycloneDX JSON data types
    - **SpdxJsonModel** — SbomMark's own SPDX JSON data types
    - **FormatShared** — the helpers that the readers, the writers and the format models share
  - **Generation** subsystem
    - **PayloadReader** — payload files, hashes and nuspec of a package
    - **ContentSniffer** — executable, archive and structured classification from content
    - **AssetsFile** — restore data reading, with the NuGet version helper
    - **PackageMetadataResolver** — package folder metadata, with the nuspec parser
    - **ConfinedFiles** — confined reads of the files of a package folder
    - **PackageFolderTrust** — the choice of the package folders that may be read
    - **LicenseResolver** — declared and concluded licenses
    - **DependencyClassifier** — shipping evidence and project reference roles
    - **GenerationEngine** — the generation pipeline of a package
    - **FolderEngine** — the generation pipeline of a folder, including an MSI image
    - **DepsFile** — the reader of a `*.deps.json` file
    - **DetectorSelection** — the choice of the detectors that run, with the plugin adapter
    - **AssetsDetector** — the standard detector of the restore graph
    - **NuspecDetector** — the standard detector of the dependencies that the nuspec declares
    - **PackagesConfigDetector** — the standard detector of the packages that a `packages.config` lists
    - **InputSbomDetector** — the standard detector of the SBOMs that the caller names, with the role of their root
    - **DependencyGraphStage** — the classification, components and relationships that both engines share
    - **DetectorCombiner** — the combination of the results of plugin detectors
    - **EmbeddedSbomDetector** — the standard detector of the SBOMs that dependency packages carry
    - **EmbeddedSbomMerger** — the merge of such an SBOM beneath its dependency
  - **Decoration** subsystem
    - **DecorationFileReader** — reading and validation of a decoration file
    - **DecorationEngine** — applying a decoration to a model
    - **YamlLoader** — reading YAML within fixed bounds, for the decoration file and the license policy file
  - **Conformance** subsystem
    - **RuleEngine** — evaluation of the conformance rules
    - **NtiaProfile**, **CisaProfile** and **BsiProfile** — the conformance profiles
    - **LicensePolicy** — the license allow and deny policy
  - **Reporting** subsystem
    - **MarkdownReporter** — dependency report and third-party notices
    - **MarkdownText** — escaping of untrusted text into inert Markdown
  - **Packaging** subsystem
    - **NupkgEmbedder** — atomic embedding of the SBOMs and notices into a package
    - **NupkgVerifier** — comparison of the payload of a package with its embedded SBOMs
    - **NupkgExtractor** — extraction of the embedded SBOMs as sidecar files
- **SbomMarkMsbuild** — system and unit verification:
  - **SbomMarkTask** — the MSBuild tasks that write the settings and run the bundled tool after `dotnet pack`
- **SbomMarkTool** — system, subsystem, and unit verification:
  - **Program** — entry point and execution orchestrator
  - **Cli** subsystem
    - **Context** — argument parser and I/O owner
    - **HelpCommand** — built-in help command
  - **Commands** subsystem
    - **GenerateCommand** — the `generate` command, including `--embed` and the folder and MSI forms
    - **ReportCommand** — the `report` command
    - **CheckCommand** — the `check` command
    - **VerifyCommand** — the `verify` command
    - **ExtractCommand** — the `extract` command
    - **ValidateCommand** — the `validate` command
    - **SbomValidator** — the validation of an SBOM file against its official JSON schema
    - **SchemaValidator** — the JSON Schema engine adapter and the embedded official schemas
  - **SelfTest** subsystem
    - **Validation** — self-validation test runner
  - **Utilities** subsystem
    - **PathHelpers** — safe path combination utilities

**OTS items:**

- **ApiMark** — Markdown API reference generation tool
- **BuildMark** — build-notes documentation tool
- **CanvasNet** — diagram and image tool that draws the README hero image at authoring time
- **FileAssert** — document assertion tool
- **FileScope** — confined file access library of the core library (`net10.0` and `net11.0`)
- **HelpCards** — built-in help library
- **LibFuzzer** — fuzzing driver (`libfuzzer-dotnet`) of the scheduled fuzz campaign
- **LintMark** — Markdown lint and auto-fix tool
- **NJsonSchema** — JSON Schema engine of the SchemaValidator unit of the tool, which validates SBOMs against the
  embedded official schemas (`net10.0` and `net11.0`)
- **Polyfill** — source-only language support for the `netstandard2.0` MSBuild task assembly
- **PrintMark** — Markdown-to-PDF document compiler
- **PythonJsonSchema** — the Python `jsonschema` package, which applies the official CycloneDX 1.6 schema
- **ReqStream** — requirements traceability tool
- **ReviewMark** — file review enforcement tool
- **SarifMark** — SARIF report conversion tool
- **Sbomqs** — SBOM quality scoring tool, a downstream consumer of the CycloneDX output
- **SharpFuzz** — assembly instrumentation tool and library of the fuzz harness
- **SharpYaml** — YAML parser of the YamlLoader unit (`net10.0` and `net11.0`)
- **SonarMark** — SonarCloud quality report tool
- **SonarScanner** — SonarCloud static-analysis submission tool
- **SpdxTools** — SPDX validator (`pyspdxtools`)
- **SysML2Tools** — architecture model validation and diagram rendering tool
- **TestResults** — test-results serialization library
- **TextLint** — spell-checking tool
- **VersionMark** — tool-version documentation tool
- **xUnit** — unit-testing framework
- **YamlLint** — YAML lint and auto-fix tool

The runtime OTS libraries are verified by integration tests in the fixed project `test/OtsSoftwareTests/`, one test file
per item: Polyfill (the library of the MSBuild task, with a `net481` leg on Windows), SharpYaml and FileScope (the
libraries of the core library) and HelpCards, NJsonSchema and TestResults (the libraries of the tool). The SBOM
validators (SpdxTools, PythonJsonSchema and Sbomqs) are verified by the evidence of their CI run: FileAssert checks the
logs that `build.ps1 -Validators` writes, including the rejection of negative controls. The core library schema system
tests that use NJsonSchema (a test-only reference of the core tests, not a dependency of the core package) contain
negative controls and run on every target framework, as independent evidence for it.

The readers of untrusted input are fuzz tested (`Quality-FuzzTesting`). A harness
(`fuzz/DemaConsulting.SbomMark.Fuzz`, see `fuzz/README.md`) drives seventeen targets, each a real code path that reads
untrusted input: sixteen of the core library and `schema`, the validator of the tool, which the harness reaches through
`InternalsVisibleTo`. SharpFuzz instruments the core library, SharpYaml and FileScope, and libFuzzer mutates the
inputs. A target treats any exception that the API does not document, and any internal error SBM9001, as a
crash. The scheduled workflow `.github/workflows/fuzz.yaml` runs the campaign weekly and on demand; it is not part of
the pull request build. Every committed seed, including the `regression-*.seed` input of every finding, is replayed
through its target on every build: by `Fuzz/FuzzCorpusReplayTests.cs` of the core library tests, which compile the
sixteen targets of the core library, and by `Fuzz/SchemaFuzzReplayTests.cs` of the tool tests, which compile the
`schema` target, so a finding cannot return unnoticed; these tests are the evidence of the SharpFuzz and LibFuzzer OTS
items.

The licenses of the package dependencies (`Quality-DependencyLicenses`) are verified by the `licenses` check of
`lint.ps1`, which runs in the CI merge gate. It reads the license metadata of the restored packages: every package
that the core library, the tool and the MSBuild extension bring to their consumers must be under an allow-listed
license (MIT, Apache-2.0, BSD-2-Clause or BSD-3-Clause, or a reviewed Microsoft license URL), and no project may use a
package with a license file (custom license terms) outside the reviewed build-only exceptions. Its built-in negative
controls (an end-user license agreement package and a GPL package) must be rejected on every run. FileAssert (test
`SbomMark_DependencyLicenses_AllowListed`) checks the log `artifacts/licenses/dependency-licenses.log` that the check
writes.

The following topics are out of scope:

- Verification documents are not produced for the test projects themselves — they are the
  means of verification, not subjects of it
- Build pipeline CI configuration is excluded
- The internal implementation of OTS software items is excluded; only integration and usage
  are verified

## Folder Layout

The test folder structure mirrors the source subsystem breakdown:

```text
test/
├── DemaConsulting.SbomMark.Tests/                 — SbomMarkCore system, subsystem and unit tests
│   ├── Api/, Model/, Formats/, Generation/, Decoration/, Conformance/, Reporting/, Packaging/ — subsystem and unit tests,
│   │                                                one folder per subsystem
│   ├── Corpus/                                    — corpus models and shared test support
│   ├── Fuzz/                                      — replay of the fuzz corpora through the fuzz targets
│   └── Fixtures/                                  — foreign, unsupported, golden and report SBOM and Markdown files
├── DemaConsulting.SbomMark.MSBuild.PackageTests/  — SbomMarkMsbuild package tests (with the Fixtures/ sample projects)
├── DemaConsulting.SbomMark.MSBuild.Tests/         — SbomMarkMsbuild unit tests
├── DemaConsulting.SbomMark.Tool.Tests/            — SbomMarkTool unit and integration tests (with Fuzz/, the replay of
│                                                    the `schema` fuzz target)
└── OtsSoftwareTests/                              — integration tests of the runtime OTS items
```

## Companion Artifact Structure

In-house items have corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/{Project}/.../{Item}.cs` (PascalCase for C#), where `{Project}` is `DemaConsulting.SbomMark`
  (SbomMarkCore), `DemaConsulting.SbomMark.MSBuild` (SbomMarkMsbuild), or `DemaConsulting.SbomMark.Tool` (SbomMarkTool)
- Tests: `test/{Project}.Tests/.../{Item}Tests.cs` (PascalCase for C#); system tests in `IntegrationTests.cs` and
  subsystem tests in `{Subsystem}/{Subsystem}SubsystemTests.cs`

OTS items have parallel artifacts in:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml` (kebab-case)
- Verification: `docs/verification/ots/{ots-name}.md` (kebab-case)
- Tests of the runtime OTS items: `test/OtsSoftwareTests/{Item}Tests.cs`
- OTS tools use the same paths under an `ots/tools/` subfolder; their evidence is the FileAssert tests in
  `.fileassert.yaml` or their own self-validation

Review-sets: defined in `.reviewmark.yaml`

## References

- SbomMark Software Design Document
- SbomMark releases (<https://github.com/demaconsulting/SbomMark/releases>)
