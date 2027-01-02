# OTS Software Integration Design

This document provides the integration and usage design for all Off-The-Shelf (OTS) software
items used by SbomMark.

## Scope

OTS items are third-party libraries and tools consumed by the project. This document covers the
integration pattern and usage design for each item. The internal design of OTS items is out of
scope; only how this project integrates and uses each item is documented.

## Runtime OTS Items

Runtime OTS items are linked into, or compiled into, the shipped packages. They are parts of the systems in
`docs/sysml2/model/ots.sysml`, and each unit that uses one declares a dependency on it (subsystems are containers and
declare none):

- SharpYaml (*sharpyaml.md*) — YAML 1.2 parsing events and bounded node tree with source marks, used only by the
  `YamlLoader` unit of the Decoration subsystem, which reads the decoration files and, for the Conformance subsystem,
  the license policy files within fixed limits (decision D71)
- NJsonSchema (*njsonschema.md*) — JSON Schema engine, used only by the `SchemaValidator` unit of the Commands subsystem
  of the tool (SbomMarkTool) to validate CycloneDX and SPDX documents against the embedded official schemas without
  network access (decision D81). It ships in the tool package only: the core package and the MSBuild package do not
  carry it. The core library tests use it, as a test-only reference, to validate everything that SbomMark writes
- Polyfill (*polyfill.md*) — source-only language support compiled into the MSBuild task assembly for
  `netstandard2.0`, so it ships as embedded code
- FileScope (*filescope.md*) — confined file access for the untrusted paths of package folders, a package dependency of
  the core library (decision D12)
- HelpCards (*help-cards.md*) — built-in help library, used by `HelpCommand`
- TestResults (*test-results.md*) — test-results serialization library, used by `Validation`

The packages acknowledge the third-party material they embed or redistribute in `THIRD-PARTY-NOTICES.md`, a
hand-written, version-free file packed at the root of every package until generated notices replace it (decision D25).

## OTS Tools

OTS tools build, test, and document the tool but never ship. They are parts of the `Toolchain` in
`docs/sysml2/model/tools.sysml`, and their design documents are in `ots/tools/`:

![OTS Tools](ToolchainView.svg)

- ApiMark (*apimark.md*) — Markdown API reference generator, whose output ships in the `api/` folder of the core library
  package
- BuildMark (*buildmark.md*) — build-notes documentation tool
- CanvasNet (*canvasnet.md*) — diagram and image tool that draws the README hero image at authoring time
- FileAssert (*fileassert.md*) — document assertion tool
- LibFuzzer (*libfuzzer.md*) — fuzzing driver (`libfuzzer-dotnet`) of the scheduled fuzz campaign
- LintMark (*lintmark.md*) — Markdown lint and auto-fix tool
- PrintMark (*printmark.md*) — Markdown-to-PDF document compiler
- PythonJsonSchema (*python-jsonschema.md*) — the Python `jsonschema` package, which applies the official CycloneDX
  1.6 schema to the generated CycloneDX documents
- ReqStream (*reqstream.md*) — requirements traceability tool
- ReviewMark (*reviewmark.md*) — file review enforcement tool
- SarifMark (*sarifmark.md*) — SARIF report conversion tool
- Sbomqs (*sbomqs.md*) — SBOM quality scoring tool, a downstream consumer of the generated CycloneDX documents
- SharpFuzz (*sharpfuzz.md*) — assembly instrumentation tool and library of the fuzz harness
- SonarMark (*sonarmark.md*) — SonarCloud quality report tool
- SonarScanner (*sonarscanner.md*) — SonarCloud static-analysis submission tool
- SpdxTools (*spdx-tools.md*) — SPDX validator (`pyspdxtools`) for the generated SPDX documents
- SysML2Tools (*sysml2tools.md*) — architecture model validation and diagram rendering tool
- TextLint (*textlint.md*) — spell-checking tool
- VersionMark (*versionmark.md*) — tool-version documentation tool
- xUnit (*xunit.md*) — unit-testing framework
- YamlLint (*yamllint.md*) — YAML lint and auto-fix tool

The three SBOM validators (PythonJsonSchema, Sbomqs and SpdxTools) run through the opt-in `build.ps1 -Validators`
switch over the corpus that the core library tests export; CI runs it in the Ubuntu build job, and FileAssert checks
their logs as evidence.

## References

N/A
