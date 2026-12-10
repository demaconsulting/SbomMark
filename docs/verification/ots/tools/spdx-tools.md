## spdx-tools Verification

This document provides the verification evidence for the `spdx-tools` OTS software item (the `pyspdxtools` command).
Requirements for this OTS item are defined in the spdx-tools OTS Software Requirements document.

### Required Functionality

`pyspdxtools` (`SbomMark-OTS-SpdxTools-Validate`) shall validate SPDX 2.3 JSON documents and report whether they are
valid.

### Verification Approach

spdx-tools has no self-validation mode, so it is verified by the evidence of its CI run. In the Ubuntu build job,
`build.ps1 -Project DemaConsulting.SbomMark.Tests -Validators` runs the core library tests, which export the SPDX
documents of the corpus for every target framework, and then runs `pyspdxtools -i` over each document. A negative
control proves that the validator rejects invalid input: a copy of the full-package document with the SHA-1 removed
from a file must fail. The script writes `artifacts/validators/pyspdxtools.log`, with one `OK` or `FAIL` line per
document, the negative control result, and the summary line. The build job then runs
`dotnet fileassert --results artifacts/fileassert-validators.trx validators`, which checks the log and stores the
results as OTS evidence.

### Test Scenarios

#### SpdxTools_Corpus_Validated

**Scenario**: After `build.ps1 -Validators`, FileAssert checks `artifacts/validators/pyspdxtools.log`.

**Expected**: Exactly one log exists; it contains the summary `Summary: N documents checked, 0 failed` and
`Negative control rejected`, and no `FAIL` line.

**Requirement coverage**: `SbomMark-OTS-SpdxTools-Validate`.
