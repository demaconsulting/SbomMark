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

- CycloneDX.Core (*cyclonedx-core.md*) — CycloneDX model, serializer and validator, used by the Formats subsystem
- CycloneDX.Spdx (*cyclonedx-spdx.md*) — SPDX 2.3 model and serializer, used by the Formats subsystem
- YamlDotNet (*yamldotnet.md*) — YAML node model, used by the Decoration and Conformance subsystems
- Polyfill (*polyfill.md*) — source-only language support compiled into the `netstandard2.0` assembly of SbomMarkCore,
  so it ships as embedded code
- HelpCards (*help-cards.md*) — built-in help library, used by `HelpCommand`
- TestResults (*test-results.md*) — test-results serialization library, used by `Validation`

## OTS Tools

OTS tools build, test, and document the tool but never ship. They are parts of the `Toolchain` in
`docs/sysml2/model/tools.sysml`, and their design documents are in `ots/tools/`:

![OTS Tools](ToolchainView.svg)

- BuildMark (*buildmark.md*) — build-notes documentation tool
- CanvasNet (*canvasnet.md*) — diagram rendering tool run as a Pandoc filter
- FileAssert (*fileassert.md*) — document assertion tool
- LintMark (*lintmark.md*) — Markdown lint and auto-fix tool
- Pandoc (*pandoc.md*) — Markdown-to-HTML conversion tool
- Sbomqs (*sbomqs.md*) — SBOM quality scoring tool, a downstream consumer of the generated CycloneDX documents
- ReqStream (*reqstream.md*) — requirements traceability tool
- ReviewMark (*reviewmark.md*) — file review enforcement tool
- SarifMark (*sarifmark.md*) — SARIF report conversion tool
- SonarMark (*sonarmark.md*) — SonarCloud quality report tool
- SonarScanner (*sonarscanner.md*) — SonarCloud static-analysis submission tool
- SpdxTools (*spdx-tools.md*) — SPDX validator (`pyspdxtools`) for the generated SPDX documents
- SysML2Tools (*sysml2tools.md*) — architecture model validation and diagram rendering tool
- TextLint (*textlint.md*) — spell-checking tool
- VersionMark (*versionmark.md*) — tool-version documentation tool
- WeasyPrint (*weasyprint.md*) — HTML-to-PDF conversion tool
- xUnit (*xunit.md*) — unit-testing framework
- YamlLint (*yamllint.md*) — YAML lint and auto-fix tool

## References

N/A
