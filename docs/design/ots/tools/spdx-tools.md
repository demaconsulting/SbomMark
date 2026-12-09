## spdx-tools OTS Design

spdx-tools is the SPDX Python tool set, whose `pyspdxtools` command validates SPDX documents. It is an OTS tool that
never ships.

### Purpose

The SPDX library that SbomMark uses validates the schema only. `pyspdxtools` is the official validator that also checks
the semantic rules, so it is the real gate for the SPDX 2.3 documents that SbomMark writes (SHA-1 on every file,
a DESCRIBES relationship, actual license text for every `LicenseRef-`, and so on).

### Features Used

- Validation of an SPDX JSON document with `pyspdxtools -i <file>`, whose exit code reports whether the document is
  valid and whose output names each violation.

### Integration Pattern

The tool is a Python package and is not part of the .NET tool manifest. It runs through the opt-in
`build.ps1 -Validators` switch, which CI runs in the Ubuntu build job after setting up Python:

- **Installation**: the script creates a Python virtual environment in `.validators/venv` (gitignored) and installs
  `spdx-tools` with its dependencies at the versions pinned in `build.ps1`; later runs reuse the environment.
- **Corpus**: the core library tests export every corpus document and every re-saved foreign SBOM to
  `artifacts/corpus/{tfm}/` when the `SBOMMARK_CORPUS_DIR` variable is set; the script then runs `pyspdxtools` over
  every `*.spdx.json` file of every target framework.
- **Negative control**: a copy of the full-package document with the SHA-1 removed from a file must be rejected, which
  shows that the validator checks the semantic rules.
- **Log and evidence**: `artifacts/validators/pyspdxtools.log` lists every document with `OK` or `FAIL`, the negative
  control result, and ends with `Summary: N documents checked, M failed`; any failure fails the build. FileAssert
  checks the log (test `SpdxTools_Corpus_Validated`, tag `validators`), and VersionMark captures the installed
  version.

The validator reads local files only and needs no network access at validation time; network access is needed only to
install it on the first run.
