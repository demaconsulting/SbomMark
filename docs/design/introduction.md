# Introduction

This document provides the detailed design for SbomMark, which generates CycloneDX and SPDX software
bills of materials during .NET builds and embeds them in NuGet packages and installers. SbomMark is
structured as three systems that share one engine: SbomMarkCore (the core library, package
`DemaConsulting.SbomMark`), SbomMarkMsbuild (the MSBuild extension, package
`DemaConsulting.SbomMark.MSBuild`), and SbomMarkTool (the command-line tool, package
`DemaConsulting.SbomMark.Tool`). SbomMarkMsbuild and SbomMarkTool call SbomMarkCore through its public
API only. The document covers local software items (systems, subsystems, and units) and the OTS software
items they consume.

## Purpose

The purpose of this document is to describe the internal design of each software unit that
comprises SbomMark. It captures data models, algorithms, key methods, and
inter-unit interactions at a level of detail sufficient for formal code review, compliance
verification, and future maintenance. A reviewer should be able to understand how each item
satisfies its requirements without reading source code. The document does not restate
requirements; it explains how they are realized.

## Scope

Local items:

- **SbomMarkCore**: system design of the core library, with its subsystems: Api (the public API and the diagnostic
  catalog), Model (the internal neutral SBOM model), Formats (the CycloneDX and SPDX adapters), Generation (the SBOM
  generator), Decoration (the decoration engine), Packaging (embedding in, verifying and extracting from `.nupkg`
  files), Conformance (the NTIA, CISA and BSI TR-03183-2 checks and the license policy) and Reporting (Markdown
  dependency report and third-party notices). All of them are implemented, and every unit has a unit design document.
  The unit `SbomMarkLibrary` reports the informational version of the core library and belongs to no subsystem.
- **SbomMarkMsbuild**: system and unit design of the MSBuild extension: the pack hook, the tasks that write the settings
  and run the bundled tool out of process, and the package layout.
- **SbomMarkTool**: system, subsystem, and unit design of the command-line tool, including the Commands
  subsystem (its `generate`, `report`, `check`, `verify` and `extract` commands).

OTS items:

- **ApiMark**: integration and usage design.
- **BuildMark**: integration and usage design.
- **CanvasNet**: integration and usage design.
- **FileAssert**: integration and usage design.
- **FileScope**: integration and usage design of the library that confines the reads of untrusted package paths.
- **HelpCards**: integration and usage design.
- **LibFuzzer**: integration and usage design of the driver of the scheduled fuzz campaign.
- **LintMark**: integration and usage design.
- **NJsonSchema**: integration and usage design of the JSON Schema engine that the tool uses to validate SBOMs against
  the embedded official schemas.
- **Polyfill**: integration and usage design.
- **PrintMark**: integration and usage design.
- **PythonJsonSchema**: integration and usage design of the Python `jsonschema` package.
- **ReqStream**: integration and usage design.
- **ReviewMark**: integration and usage design.
- **SarifMark**: integration and usage design.
- **Sbomqs**: integration and usage design.
- **SharpFuzz**: integration and usage design of the instrumentation tool and library of the fuzz harness.
- **SharpYaml**: integration and usage design of the YAML library that reads decoration and license policy files.
- **SonarMark**: integration and usage design.
- **SonarScanner**: integration and usage design.
- **SpdxTools**: integration and usage design.
- **SysML2Tools**: integration and usage design.
- **TestResults**: integration and usage design.
- **TextLint**: integration and usage design.
- **VersionMark**: integration and usage design.
- **xUnit**: integration and usage design.
- **YamlLint**: integration and usage design.

The third-party material that the packages embed or redistribute is acknowledged in `THIRD-PARTY-NOTICES.md` at the
repository root, which every package carries at its root. The file is written by hand and lists no versions; it is
interim until SbomMark generates the notices of its own packages from their SBOMs and embeds them [D16, D25], which a
later pull request does. The generation and the embedding exist (`SbomMarkEmbedNotices`), and the package tests prove,
on a copy of the MSBuild package, that the generated notices cover its SBOM.

The design decisions that fix the contracts of SbomMark (file paths, formats, property names, identity and defaults)
are recorded in the *Design Decisions* chapter at the end of this document. Every decision D1 to D62 is Approved or
Accepted: the decisions that were Proposed or Revised during development are Accepted for 0.1.0 (2026-12-14).

The following topics are out of scope:

- Design documents are not produced for the test projects or build pipeline CI configuration
- The internal design of OTS software items is excluded; only integration and usage design is documented

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the diagram below by SysML2Tools as
part of the build pipeline. AI agents should query the SysML2 model directly (see the `sysml2tools-query` skill) rather
than parsing this diagram or the prose elsewhere in this document. The systems capture the shipped runtime composition
only: their subsystems, units, and the runtime OTS libraries (`docs/sysml2/model/ots.sysml`): SharpYaml and FileScope in
SbomMarkCore, Polyfill (source compiled into the `netstandard2.0` task assembly) in SbomMarkMsbuild, and HelpCards,
NJsonSchema and TestResults in SbomMarkTool. The other OTS items listed in Scope above are OTS tools that never ship;
they are parts of the `Toolchain` in `docs/sysml2/model/tools.sysml`, drawn in *OTS Software Integration Design*.

![Software Structure](SoftwareStructureView.svg)

## Folder Layout

- **src/** - source files and projects
  - **Directory.Build.props** and **Directory.Build.targets** - the self-hosting of the three projects below: they
    import the props and targets of the MSBuild extension from its source folder, so that the packages embed their own
    SBOMs with the build of this working tree (decision D47); the test projects are outside this folder
  - **DemaConsulting.SbomMark/** - core library source, with the `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`
    declarations of its public API; one folder per subsystem; `NamespaceDoc.cs` documents the one public namespace for
    the packaged API reference
    - **Api/** - public API subsystem: `SbomDocument`, `ComponentInfo`, `SbomGenerator` with its options and result
      types, `SbomDecoration`, `NupkgSbom`, the diagnostics and the diagnostic catalog
    - **Conformance/** - conformance subsystem: the rule engine, the NTIA, CISA and BSI profiles and the license policy
    - **Decoration/** - decoration subsystem: the decoration file reader, the engine, the glob matcher, and
      `sbommark-decoration-1.schema.json`, the JSON Schema of the file embedded as a resource
    - **Model/** - neutral SBOM model subsystem, with `spdx-license-list.tsv`, the SPDX License List identifiers
      embedded as a resource
    - **Formats/** - format detection, the format adapter registry, SbomMark's own CycloneDX and SPDX JSON models,
      and the CycloneDX and SPDX readers and writers
    - **Generation/** - SBOM generation for a NuGet package or a folder: payload, restore graph, metadata, confined
      reads, trusted package folders, licenses, classification and the engines
    - **Reporting/** - the Markdown dependency report and third-party notices, with `license-texts/` and
      `exception-texts/`, the standard license and license exception texts embedded as resources
    - **Packaging/** - embedding into, verifying and extracting from a NuGet package (`NupkgEmbedder.cs`,
      `NupkgVerifier.cs` and `NupkgExtractor.cs`; the public entry point `NupkgSbom` is in `Api/`)
  - **DemaConsulting.SbomMark.MSBuild/** - MSBuild task source (`SbomMarkTask.cs` and `SbomMarkWriteSettings.cs`)
    - **build/**, **buildMultiTargeting/** and **buildTransitive/** - props and targets packed into the folders of the
      same names, which import the shared files of `buildCommon/`
    - **buildCommon/** - the shared props and targets: defaults, `UsingTask` and the pack hook, and the project probe
      that reads the licenses of the sibling projects (`DemaConsulting.SbomMark.MSBuild.ProjectProbe.targets`)
  The package also holds the task assembly in `tasks/netstandard2.0/` and the published tool in `tools/net10.0/`,
  which the project builds into the package (see *SbomMarkMsbuild*).
  - **DemaConsulting.SbomMark.Tool/** - command-line tool source
    - **Cli/** - command-line interface subsystem, including `HelpCommand.cs` for the built-in help
    - **Commands/** - SBOM commands subsystem (`GenerateCommand.cs`, including `--embed` and the folder and MSI forms,
      `ReportCommand.cs`, `CheckCommand.cs`, `VerifyCommand.cs`, `ExtractCommand.cs` and `ValidateCommand.cs`), with the
      schema validation of the `validate` command: the units `SbomValidator` and `SchemaValidator` (the only code that
      references NJsonSchema), their result and exception types, and `Schemas/`, the embedded official CycloneDX and
      SPDX JSON schemas with a README that records their sources
    - **Help/** - built-in help cards (Markdown with front matter), embedded in the assembly
    - **SelfTest/** - self-validation subsystem
    - **Utilities/** - shared utilities subsystem
- **fuzz/** - fuzz testing of the readers of untrusted input (test code, built but not run by the normal build; see
  `fuzz/README.md`)
  - **DemaConsulting.SbomMark.Fuzz/** - the harness: the fuzz targets (`Targets/`, also compiled into the core library
    tests, which replay the corpora; `ToolTargets/`, the `schema` target of the tool, compiled into and replayed by the
    tool tests), the seed generator (`Seeds/`) and the entry point
  - **corpus/** - the committed seed corpora, one folder per target, including the `regression-*.seed` inputs of every
    finding
  - **dict/** - the libFuzzer dictionaries, one per target
  - **run-fuzz.ps1** - builds, instruments and runs the harness, or replays the corpora

## Document Conventions

Throughout this document:

- Class names, method names, property names, and file names appear in `monospace` font.
- The word **shall** denotes a design constraint that the implementation must satisfy.
- Section headings within each unit chapter follow a consistent structure: overview, data model,
  methods/algorithms, and interactions with other units.
- Text tables are used in preference to diagrams, which may not render in all PDF viewers.

## Companion Artifact Structure

Local software items have corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/{Project}/.../{Item}.cs` (PascalCase for C#), where `{Project}` is `DemaConsulting.SbomMark`
  (SbomMarkCore), `DemaConsulting.SbomMark.MSBuild` (SbomMarkMsbuild), or `DemaConsulting.SbomMark.Tool` (SbomMarkTool)
- Tests: `test/{Project}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

OTS items have integration/usage design documentation parallel to system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml`
- Design: `docs/design/ots/{ots-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md`
- Tests of the runtime OTS items: `test/OtsSoftwareTests/{Item}Tests.cs`
- OTS tools use the same paths under an `ots/tools/` subfolder; they are verified by the evidence of their CI run

Review-sets: defined in `.reviewmark.yaml`

## References

- CycloneDX 1.6 JSON reference (<https://cyclonedx.org/docs/1.6/json/>); standardized as ECMA-424
  (<https://ecma-international.org/publications-and-standards/standards/ecma-424/>)
- SPDX Specification 2.3 (<https://spdx.github.io/spdx-spec/v2.3/>)
- SPDX Specification 3.0.1 (<https://spdx.github.io/spdx-spec/v3.0.1/>), which BSI TR-03183-2 requires for SPDX
- SPDX License List (<https://spdx.org/licenses/>)
- NTIA, The Minimum Elements For a Software Bill of Materials, 2021
  (<https://www.ntia.gov/report/2021/minimum-elements-software-bill-materials-sbom>)
- CISA, 2025 Minimum Elements for a Software Bill of Materials, draft
  (<https://www.cisa.gov/resources-tools/resources/2025-minimum-elements-software-bill-materials-sbom>)
- BSI TR-03183, Cyber Resilience Requirements for Manufacturers and Products, Part 2: Software Bill of Materials
  (<https://www.bsi.bund.de/DE/Themen/Unternehmen-und-Organisationen/Standards-und-Zertifizierung/Technische-Richtlinien/TR-nach-Thema-sortiert/tr03183/TR-03183_node.html>)
- Package URL specification (<https://github.com/package-url/purl-spec>)
- NuGet `.nuspec` reference (<https://learn.microsoft.com/en-us/nuget/reference/nuspec>)
- NuGet package restore, which writes `project.assets.json`
  (<https://learn.microsoft.com/en-us/nuget/consume-packages/package-restore>)
- .NET runtime configuration files, `*.deps.json`
  (<https://github.com/dotnet/sdk/blob/main/documentation/specs/runtime-configuration-file.md>)
- Windows Installer administrative installation
  (<https://learn.microsoft.com/en-us/windows/win32/msi/administrative-installation>)

The SbomMark User Guide and the SbomMark repository (<https://github.com/demaconsulting/SbomMark>) are not external
specifications; the design decisions behind this design are in the Design Decisions document.
