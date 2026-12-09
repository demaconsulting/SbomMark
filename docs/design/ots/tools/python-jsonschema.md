## Python jsonschema OTS Design

The Python `jsonschema` package is a JSON Schema validation engine. SbomMark uses it to apply the official CycloneDX
1.6 JSON schema to the CycloneDX documents that it writes. It is an OTS tool that never ships.

### Purpose

The in-process schema tests (NJsonSchema) run in the same .NET test process as the writer. The Python `jsonschema`
package applies the official CycloneDX 1.6 schema files, taken from the CycloneDX specification repository, again with
an engine in a separate runtime and with its own format checks, so it is the second, independent schema gate for the
CycloneDX output.

### Features Used

- **Draft-07 validation**: the `Draft7Validator` of the package validates each document against
  `bom-1.6.schema.json` and reports every violation with its location in the document.
- **Offline references**: a `referencing` registry resolves the schemas that `bom-1.6.schema.json` references
  (`spdx.schema.json` and `jsf-0.82.schema.json`) from local files, so no schema is fetched while validating.
- **Format checks**: the format checker of the package (installed with its format extras) checks the string formats
  that the schema declares, such as date-time, IRI references and email addresses.

### Integration Pattern

The package is installed and run through the opt-in `build.ps1 -Validators` switch, which CI runs in the Ubuntu build
job:

- **Installation**: the script installs the package, its `referencing` dependency and the format checker packages at
  the versions pinned in `build.ps1` into the Python virtual environment in `.validators/venv` (gitignored). It
  downloads the three official schema files from pinned commits of the CycloneDX specification repository into
  `.validators/schemas` and verifies each against its pinned SHA-256 value.
- **Check**: a short Python script, kept in `build.ps1` and piped to the Python of the virtual environment, validates
  every `*.cdx.json` document of the exported corpus and prints `OK` or `FAIL` with the first violations.
- **Negative control**: a copy of the full-package document with an unknown component type must be rejected, which
  shows that the schema is applied.
- **Log and evidence**: `artifacts/validators/cyclonedx-schema.log` holds the results and the negative control result
  and ends with `Summary: N documents checked, M failed`; any failure fails the build. FileAssert checks the log (test
  `PythonJsonSchema_Corpus_Validated`, tag `validators`), and VersionMark captures the installed version.

Validation reads local files only; network access is needed only to install the package and download the schemas on
the first run.
