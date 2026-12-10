## sbomqs OTS Design

sbomqs is a quality scoring tool for SBOMs that reads CycloneDX and SPDX documents. It is an OTS tool that never
ships.

### Purpose

A document that is valid against the schema can still be unusable by downstream tools. sbomqs consumes the CycloneDX
documents that SbomMark writes as a downstream consumer would, so the tests can record that the documents are read as
CycloneDX 1.6 and that their components, including bundled components, are visible to it.

### Features Used

- `sbomqs score --json <file>`: the JSON report of the scoring run, from which the detected specification and version,
  the number of components and the quality score are read.

### Integration Pattern

The tool is a single executable and is not part of the .NET tool manifest. It runs through the opt-in
`build.ps1 -Validators` switch, which CI runs in the Ubuntu build job:

- **Installation**: the script downloads the release archive for the operating system and processor of the machine
  into `.validators/sbomqs` (gitignored), verifies it against the SHA-256 value pinned in `build.ps1` before
  extracting it, and reuses it on later runs.
- **Consumer check**: for every `*.cdx.json` document of the exported corpus, the report must name the specification
  `cyclonedx` with version `1.6` and at least as many components as the document's top-level `components` array.
  sbomqs always exits with code 0, so the script evaluates the report instead of the exit code.
- **Log and evidence**: `artifacts/validators/sbomqs.log` lists every document with its component count and score and
  ends with `Summary: N documents checked, M failed`; any failure fails the build. FileAssert checks the log (test
  `Sbomqs_Corpus_Consumed`, tag `validators`), and VersionMark captures the installed version.

The tool reads local files only; network access is needed only to download it on the first run.
