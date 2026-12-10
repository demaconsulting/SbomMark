## sbomqs Verification

This document provides the verification evidence for the `sbomqs` OTS software item.
Requirements for this OTS item are defined in the sbomqs OTS Software Requirements document.

### Required Functionality

sbomqs (`SbomMark-OTS-Sbomqs-Consume`) shall read the CycloneDX documents that SbomMark generates and report their
quality score.

### Verification Approach

sbomqs has no self-validation mode, so it is verified by the evidence of its CI run. In the Ubuntu build job,
`build.ps1 -Project DemaConsulting.SbomMark.Tests -Validators` runs the core library tests, which export the CycloneDX
documents of the corpus for every target framework, and then runs `sbomqs score --json` over each document. sbomqs
always exits with code 0, so the script checks its report instead: the report must name the specification
`cyclonedx` with version `1.6` and at least as many components as the top-level `components` array of the document.
This check is itself the control against a consumer that reads nothing: a document that sbomqs cannot read gives no
report and fails. The script writes `artifacts/validators/sbomqs.log`, with one `OK` line per document (with its
component count and score) or a `FAIL` line, and the summary line. The build job then runs
`dotnet fileassert --results artifacts/fileassert-validators.trx validators`, which checks the log and stores the
results as OTS evidence.

### Test Scenarios

#### Sbomqs_Corpus_Consumed

**Scenario**: After `build.ps1 -Validators`, FileAssert checks `artifacts/validators/sbomqs.log`.

**Expected**: Exactly one log exists; it contains the summary `Summary: N documents checked, 0 failed` and no `FAIL`
line.

**Requirement coverage**: `SbomMark-OTS-Sbomqs-Consume`.
