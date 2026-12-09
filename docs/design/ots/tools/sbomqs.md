## sbomqs OTS Design

sbomqs is a quality scoring tool for SBOMs that reads CycloneDX and SPDX documents. It is an OTS tool that never
ships.

### Purpose

A document that is valid against the schema can still be unusable by downstream tools. sbomqs consumes the CycloneDX
documents that SbomMark generates as a downstream consumer would, so the tests can record that bundled components and
completeness statements are visible to it.

### Features Used

- Scoring of a CycloneDX document, and the listing of the features it finds, run over the CycloneDX corpus of the core
  library tests.

### Integration Pattern

The tool is installed in CI at a pinned version (`build.ps1 -Validators`) and is not part of the .NET tool manifest.
The consumer run starts with the first core library PR, and the result of the CI step is the evidence for its
requirement. It reads local files only.
