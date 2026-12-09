## spdx-tools OTS Design

spdx-tools is the SPDX Python tool set, whose `pyspdxtools` command validates SPDX documents. It is an OTS tool that
never ships.

### Purpose

The SPDX library that SbomMark uses validates the schema only. `pyspdxtools` is the official validator that also checks
the semantic rules, so it is the real gate for the SPDX 2.3 documents that SbomMark generates (SHA-1 on every file,
a DESCRIBES relationship, actual license text for every `LicenseRef-`, and so on).

### Features Used

- Validation of an SPDX 2.3 JSON document with `pyspdxtools --infile <file>`, which reports whether the document is
  valid.

### Integration Pattern

The tool is a Python package that CI installs at a pinned version (`build.ps1 -Validators`); it needs Python and is
not part of the .NET tool manifest. The core library tests generate a corpus of documents and run the validator over
it, and the result of the CI step is the evidence for its requirement. It reads local files only and needs no network
access at validation time.
