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

- **SbomMarkCore** — system and unit verification:
  - **SbomMarkLibrary** — placeholder public type reporting the library version
- **SbomMarkMsbuild** — system and unit verification:
  - **SbomMarkTask** — MSBuild task run during `dotnet pack`
- **SbomMarkTool** — system, subsystem, and unit verification:
  - **Program** — entry point and execution orchestrator
  - **Cli** subsystem
    - **Context** — argument parser and I/O owner
    - **HelpCommand** — built-in help command
  - **SelfTest** subsystem
    - **Validation** — self-validation test runner
  - **Utilities** subsystem
    - **PathHelpers** — safe path combination utilities

**OTS items:**

- **BuildMark** — build-notes documentation tool
- **CanvasNet** — diagram rendering tool run as a Pandoc filter
- **FileAssert** — document assertion tool
- **HelpCards** — built-in help library
- **LintMark** — Markdown lint and auto-fix tool
- **Pandoc** — Markdown-to-HTML conversion tool
- **ReqStream** — requirements traceability tool
- **ReviewMark** — file review enforcement tool
- **SarifMark** — SARIF report conversion tool
- **SonarMark** — SonarCloud quality report tool
- **SonarScanner** — SonarCloud static-analysis submission tool
- **SysML2Tools** — architecture model validation and diagram rendering tool
- **TestResults** — test-results serialization library
- **TextLint** — spell-checking tool
- **VersionMark** — tool-version documentation tool
- **WeasyPrint** — HTML-to-PDF conversion tool
- **xUnit** — unit-testing framework
- **YamlLint** — YAML lint and auto-fix tool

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
├── DemaConsulting.SbomMark.Tests/            — SbomMarkCore unit tests
├── DemaConsulting.SbomMark.MSBuild.PackageTests/  — SbomMarkMsbuild package tests (with the Fixtures/ sample projects)
├── DemaConsulting.SbomMark.MSBuild.Tests/         — SbomMarkMsbuild unit tests
└── DemaConsulting.SbomMark.Tool.Tests/            — SbomMarkTool unit and integration tests
```

## Companion Artifact Structure

In-house items have corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/{Project}/.../{Item}.cs` (PascalCase for C#), where `{Project}` is `DemaConsulting.SbomMark`
  (SbomMarkCore), `DemaConsulting.SbomMark.MSBuild` (SbomMarkMsbuild), or `DemaConsulting.SbomMark.Tool` (SbomMarkTool)
- Tests: `test/{Project}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

OTS items have parallel artifacts in:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml` (kebab-case)
- Verification: `docs/verification/ots/{ots-name}.md` (kebab-case)
- OTS tools use the same paths under an `ots/tools/` subfolder

Review-sets: defined in `.reviewmark.yaml`

## References

- SbomMark Software Design Document
- SbomMark releases (<https://github.com/demaconsulting/SbomMark/releases>)
