# OTS Software Verification

This section provides verification evidence for all Off-The-Shelf (OTS) software items
used by the SbomMark.

## Scope

Each OTS item is verified according to its category:

- **Runtime OTS items** ship in the packages and are verified by integration tests, one test file per item in the fixed
  project `test/OtsSoftwareTests/`: Polyfill (the library of the MSBuild task, which runs on .NET Framework in Visual
  Studio) runs on `net481` (Windows only), `net10.0` and `net11.0`; SharpYaml and FileScope (`net10.0` and `net11.0`
  only, the frameworks of the core library), HelpCards, NJsonSchema and TestResults (the libraries of the tool) run on
  `net10.0` and `net11.0`. The tests of the units that use the items in the core library and the tool give further
  evidence
- **OTS tools** never ship and are verified by the evidence they produce in CI: their own
  self-validation results (where the tool supports `--validate`), FileAssert assertions on the
  documents or logs they produce, or, for a test framework such as xUnit, the test run itself

Internal OTS design is out of scope; only integration and usage evidence is documented.

## Runtime OTS Items

- Polyfill (*polyfill.md*) — source-only language support for the `netstandard2.0` MSBuild task assembly
- SharpYaml (*sharpyaml.md*) — YAML parser of the YamlLoader unit, which reads the decoration and license policy files
- FileScope (*filescope.md*) — confined file access for untrusted package paths on `net10.0` and `net11.0`
- NJsonSchema (*njsonschema.md*) — JSON Schema engine of the `SchemaValidator` unit of the tool (SbomMarkTool), which
  validates SBOMs against the embedded official schemas without network access, on `net10.0` and `net11.0`
- HelpCards (*help-cards.md*) — built-in help library
- TestResults (*test-results.md*) — test-results serialization library

## OTS Tools

The verification evidence of the OTS tools is in `ots/tools/`:

- ApiMark (*apimark.md*) — Markdown API reference generator for the core library package
- BuildMark (*buildmark.md*) — build-notes documentation tool
- CanvasNet (*canvasnet.md*) — diagram and image tool that draws the README hero image at authoring time
- FileAssert (*fileassert.md*) — document assertion tool
- LibFuzzer (*libfuzzer.md*) — fuzzing driver (`libfuzzer-dotnet`) of the scheduled fuzz campaign
- LintMark (*lintmark.md*) — Markdown lint and auto-fix tool
- PrintMark (*printmark.md*) — Markdown-to-PDF document compiler
- PythonJsonSchema (*python-jsonschema.md*) — the Python `jsonschema` package, which applies the official CycloneDX 1.6
  schema
- ReqStream (*reqstream.md*) — requirements traceability tool
- ReviewMark (*reviewmark.md*) — file review enforcement tool
- SarifMark (*sarifmark.md*) — SARIF report conversion tool
- Sbomqs (*sbomqs.md*) — SBOM quality scoring tool, a downstream consumer of the CycloneDX output
- SharpFuzz (*sharpfuzz.md*) — assembly instrumentation tool and library of the fuzz harness
- SonarMark (*sonarmark.md*) — SonarCloud quality report tool
- SonarScanner (*sonarscanner.md*) — SonarCloud static-analysis submission tool
- SpdxTools (*spdx-tools.md*) — SPDX validator (`pyspdxtools`)
- SysML2Tools (*sysml2tools.md*) — architecture model validation and diagram rendering tool
- TextLint (*textlint.md*) — spell-checking tool
- VersionMark (*versionmark.md*) — tool-version documentation tool
- xUnit (*xunit.md*) — unit-testing framework
- YamlLint (*yamllint.md*) — YAML lint and auto-fix tool
