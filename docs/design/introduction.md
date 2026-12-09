# Introduction

This document provides the detailed design for the Template DotNet Tool, a .NET command-line
application demonstrating best practices for DEMA Consulting DotNet Tools. It covers local
software items (systems, subsystems, and units) and the OTS software items they consume.

## Purpose

The purpose of this document is to describe the internal design of each software unit that
comprises the Template DotNet Tool. It captures data models, algorithms, key methods, and
inter-unit interactions at a level of detail sufficient for formal code review, compliance
verification, and future maintenance. A reviewer should be able to understand how each item
satisfies its requirements without reading source code. The document does not restate
requirements; it explains how they are realized.

## Scope

Local items:

- **TemplateDotNetTool**: system, subsystem, and unit design for all local components.

OTS items:

- **BuildMark**: integration and usage design.
- **CanvasNet**: integration and usage design.
- **FileAssert**: integration and usage design.
- **HelpCards**: integration and usage design.
- **LintMark**: integration and usage design.
- **Pandoc**: integration and usage design.
- **ReqStream**: integration and usage design.
- **ReviewMark**: integration and usage design.
- **SarifMark**: integration and usage design.
- **SonarMark**: integration and usage design.
- **SonarScanner**: integration and usage design.
- **SysML2Tools**: integration and usage design.
- **TestResults**: integration and usage design.
- **TextLint**: integration and usage design.
- **VersionMark**: integration and usage design.
- **WeasyPrint**: integration and usage design.
- **xUnit**: integration and usage design.
- **YamlLint**: integration and usage design.

The following topics are out of scope:

- Design documents are not produced for the test projects or build pipeline CI configuration
- The internal design of OTS software items is excluded; only integration and usage design is documented

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the diagram
below by SysML2Tools as part of the build pipeline. AI agents should query the SysML2 model
directly (see the `sysml2tools-query` skill) rather than parsing this diagram or the prose
elsewhere in this document. The system captures the shipped runtime composition only: its
subsystems, units, and the runtime OTS libraries HelpCards and TestResults (`docs/sysml2/model/ots.sysml`).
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
  - **DemaConsulting.TemplateDotNetTool/** - main application source
    - **Cli/** - command-line interface subsystem, including `HelpCommand.cs` for the built-in help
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
- Source code: `src/{System}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/{System}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

OTS items have integration/usage design documentation parallel to system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml`
- Design: `docs/design/ots/{ots-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md`
- OTS tools use the same paths under an `ots/tools/` subfolder

Review-sets: defined in `.reviewmark.yaml`

## References

- Template DotNet Tool User Guide
- Template DotNet Tool Repository (<https://github.com/demaconsulting/TemplateDotNetTool>)
