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
  generator), Decoration (the decoration engine), Packaging (embedding in and verifying `.nupkg` files), Conformance
  (the NTIA, CISA and BSI TR-03183-2 checks and the license policy) and Reporting (Markdown dependency report and
  third-party notices). Api, Model, Formats, Generation, Reporting and Decoration are implemented, and so is the
  embedding unit (`NupkgEmbedder`) of Packaging: their units have unit design documents, and the units that later pull
  requests add stay described inside the subsystem design. The verify and extract units of Packaging and Conformance
  are designed and planned: their classes are planned units, described inside the subsystem
  design until the implementing pull requests give them their own documents. The placeholder unit `SbomMarkLibrary` of
  the scaffold stays until the core library implementation replaces it.
- **SbomMarkMsbuild**: system and unit design of the MSBuild extension: the pack hook, the tasks that write the settings
  and run the bundled tool out of process, and the package layout.
- **SbomMarkTool**: system, subsystem, and unit design of the command-line tool, including the Commands
  subsystem (its `generate`, with embedding, and `report` commands; the others are planned).

OTS items:

- **BuildMark**: integration and usage design.
- **CanvasNet**: integration and usage design.
- **FileAssert**: integration and usage design.
- **HelpCards**: integration and usage design.
- **LintMark**: integration and usage design.
- **NJsonSchema**: integration and usage design of the test-only JSON Schema engine.
- **Pandoc**: integration and usage design.
- **Polyfill**: integration and usage design.
- **PythonJsonSchema**: integration and usage design of the Python `jsonschema` package.
- **ReqStream**: integration and usage design.
- **ReviewMark**: integration and usage design.
- **SarifMark**: integration and usage design.
- **Sbomqs**: integration and usage design.
- **SonarMark**: integration and usage design.
- **SonarScanner**: integration and usage design.
- **SpdxTools**: integration and usage design.
- **SysML2Tools**: integration and usage design.
- **TestResults**: integration and usage design.
- **TextLint**: integration and usage design.
- **VersionMark**: integration and usage design.
- **WeasyPrint**: integration and usage design.
- **xUnit**: integration and usage design.
- **YamlDotNet**: integration and usage design.
- **YamlLint**: integration and usage design.

The third-party material that the packages embed or redistribute is acknowledged in `THIRD-PARTY-NOTICES.md` at the
repository root, which every package carries at its root. The file is written by hand and lists no versions; it is
interim until SbomMark generates the notices of its own packages from their SBOMs and embeds them [D16, D25], which a
later pull request does. The generation and the embedding exist (`SbomMarkEmbedNotices`), and the package tests prove,
on a copy of the MSBuild package, that the generated notices cover its SBOM.

The design decisions that fix the contracts of SbomMark (file paths, formats, property names, identity and defaults)
are recorded in the *Design Decisions* chapter at the end of this document. Decisions with the status Proposed or
Revised await the owner's sign-off.

The following topics are out of scope:

- Design documents are not produced for the test projects or build pipeline CI configuration
- The internal design of OTS software items is excluded; only integration and usage design is documented

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the diagram
below by SysML2Tools as part of the build pipeline. AI agents should query the SysML2 model
directly (see the `sysml2tools-query` skill) rather than parsing this diagram or the prose
elsewhere in this document. The systems capture the shipped runtime composition only: their
subsystems, units, and the runtime OTS libraries (`docs/sysml2/model/ots.sysml`): YamlDotNet and Polyfill (source
compiled into the `netstandard2.0` assembly) in SbomMarkCore, and
HelpCards and TestResults in SbomMarkTool.
The other OTS items listed in Scope above are OTS tools that never ship; they are parts of the
`Toolchain` in `docs/sysml2/model/tools.sysml`, drawn in *OTS Software Integration Design*.

![Software Structure](SoftwareStructureView.svg)

The diagram below is a placeholder that complements the structure view by showing how data flows
at run time: replace its TODO boxes to show how your tool's entry point, Cli, subsystems, inputs,
and outputs fit together.

![Placeholder architecture diagram: replace the TODO boxes for your tool entry point, Cli,
subsystems, support units, dependencies, inputs, and outputs with the real ones](architecture.svg)

## Folder Layout

- **src/** - source files and projects
  - **DemaConsulting.SbomMark/** - core library source, with the `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`
    declarations of its public API; one folder per subsystem, of which the folders of the planned subsystems
    (`Conformance`) are added by the implementing pull requests
    - **Api/** - public API subsystem: `SbomDocument`, `ComponentInfo`, `SbomGenerator` with its options and result
      types, `SbomDecoration`, the diagnostics and the diagnostic catalog
    - **Decoration/** - decoration subsystem: the decoration file reader, the engine, the glob matcher, and
      `sbommark-decoration-1.schema.json`, the JSON Schema of the file embedded as a resource
    - **Model/** - neutral SBOM model subsystem, with `spdx-license-list.tsv`, the SPDX License List identifiers
      embedded as a resource
    - **Formats/** - format detection, the format adapter registry, SbomMark's own CycloneDX and SPDX JSON models,
      and the CycloneDX and SPDX readers and writers
    - **Generation/** - SBOM generation for a NuGet package: payload, restore graph, metadata, licenses,
      classification and the engine
    - **Reporting/** - the Markdown dependency report and third-party notices, with `license-texts/`, the standard
      license texts embedded as resources
    - **Packaging/** - embedding into a NuGet package (`NupkgEmbedder.cs`; its public entry point is in `Api/`)
  - **DemaConsulting.SbomMark.MSBuild/** - MSBuild task source (`SbomMarkTask.cs` and `SbomMarkWriteSettings.cs`)
    - **build/**, **buildMultiTargeting/** and **buildTransitive/** - props and targets packed into the folders of the
      same names, which import the shared files of `buildCommon/`
    - **buildCommon/** - the shared props and targets: defaults, `UsingTask` and the pack hook
  The package also holds the task assembly in `tasks/netstandard2.0/` and the published tool in `tools/net10.0/`,
  which the project builds into the package (see *SbomMarkMsbuild*).
  - **DemaConsulting.SbomMark.Tool/** - command-line tool source
    - **Cli/** - command-line interface subsystem, including `HelpCommand.cs` for the built-in help
    - **Commands/** - SBOM commands subsystem (`GenerateCommand.cs`, including `--embed`, and `ReportCommand.cs`)
    - **Help/** - built-in help cards (Markdown with front matter), embedded in the assembly
    - **SelfTest/** - self-validation subsystem
    - **Utilities/** - shared utilities subsystem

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
- Tests of the runtime OTS items of SbomMarkCore: `test/OtsSoftwareTests/{Item}Tests.cs`
- OTS tools use the same paths under an `ots/tools/` subfolder; they are verified by the evidence of their CI run

Review-sets: defined in `.reviewmark.yaml`

Subsystems and units that are designed but not yet implemented (the Conformance subsystem and the verify and extract
units of the Packaging subsystem of
SbomMarkCore, the planned units of its Api and Model subsystems, and the check, verify and extract commands of the
Commands subsystem of SbomMarkTool) have design documents now. Their requirements are
introduced phase by phase, with the
implementation and the tests that prove them (see the roadmap in `ROADMAP.md`, which lists the requirement groups of
each pull request); their verification design, source, tests and unit documents arrive in the same pull requests.

## References

- SbomMark User Guide
- SbomMark Repository (<https://github.com/demaconsulting/SbomMark>)
