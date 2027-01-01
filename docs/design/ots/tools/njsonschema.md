## NJsonSchema OTS Design

NJsonSchema is a JSON Schema library for .NET (MIT license). SbomMark uses it in the core library tests to validate
the CycloneDX and SPDX documents that it writes against the official JSON schemas of both formats. It is an OTS tool:
a test-only package reference of `test/DemaConsulting.SbomMark.Tests` that never ships. The tool tests
(`test/DemaConsulting.SbomMark.Tool.Tests`) also reference it, to validate the JSON conformance report of `generate`
against its own embedded schema (decision D80); the same version is pinned in both project files.

### Purpose

The writers must produce documents that are valid against the official schemas, on every target framework. A check
that uses the writers' own types or assumptions would not be independent, so the tests apply the official schema files
with a separate JSON Schema engine. NJsonSchema runs in process on `net10.0` and `net11.0`, resolves the
relative references between schema files, and checks the string formats that the schemas declare. It is MIT-licensed
and is not under a fee agreement or EULA, which decision D29 requires of every dependency, including test-only ones.

### Features Used

- **Draft-07 validation**: `JsonSchema.FromFileAsync` loads a schema file, and `JsonSchema.Validate` returns every
  violation with its path and kind.
- **File references**: the relative `$ref`s of `bom-1.6.schema.json` to `spdx.schema.json` and `jsf-0.82.schema.json`
  are resolved from the folder of the loaded file.
- **Format checks**: the string formats that the schemas declare (for example `date-time`) are checked.
- **Custom reference resolver**: a subclass of `JsonReferenceResolver` refuses every URL reference, so validation
  stays offline.

### Integration Pattern

- **Schemas**: the official files are vendored, byte-identical, under
  `test/DemaConsulting.SbomMark.Tests/Fixtures/Schemas/`: `cyclonedx/bom-1.6.schema.json`,
  `cyclonedx/jsf-0.82.schema.json` and `cyclonedx/spdx.schema.json` (CycloneDX/specification, the same commits and
  SHA-256 values that `build.ps1` pins for the Python `jsonschema` check) and `spdx-2.3/spdx-schema.json`
  (spdx/spdx-spec tag `v2.3`). The README in that folder records the source, version, SHA-256 and license of each file.
  The test project copies them to its output folder.
- **Loader**: `Corpus/OfficialSchemas.cs` loads each schema once per test run with the offline reference resolver and
  exposes `ValidateCycloneDxAsync` and `ValidateSpdxAsync`, which return the violations as text.
- **Tests**: the system tests `SbomMarkCore_Save_CycloneDx_PassesOfficialSchema` and
  `SbomMarkCore_Save_Spdx_PassesSchemaAndSemanticRules` validate the CycloneDX and SPDX output of every corpus document
  and every re-saved foreign fixture, and each validates a negative control that the schema must reject (a component of
  an unknown type; a document without `spdxVersion`), which shows that the schema is applied.
- **Version**: the package version is pinned in the test project file, and Dependabot proposes updates.

Validation reads local files only; network access is needed only to restore the package.
