## Python jsonschema Verification

This document provides the verification evidence for the Python `jsonschema` OTS software item.
Requirements for this OTS item are defined in the Python jsonschema OTS Software Requirements document.

### Required Functionality

The Python `jsonschema` package (`SbomMark-OTS-PythonJsonSchema-Validate`) shall validate JSON documents against the
official CycloneDX 1.6 schema and its referenced schemas, offline, and report every violation.

### Verification Approach

The package has no self-validation mode, so it is verified by the evidence of its CI run. In the Ubuntu build job,
`build.ps1 -Project DemaConsulting.SbomMark.Tests -Validators` runs the core library tests, which export the CycloneDX
documents of the corpus for every target framework. The script then validates each document against the official
`bom-1.6.schema.json`, with `spdx.schema.json` and `jsf-0.82.schema.json` resolved from local files verified against
pinned SHA-256 values, using the draft-07 validator with format checks. A negative control proves that the schema is
applied: a copy of the full-package document with an unknown component type must fail. The script writes
`artifacts/validators/cyclonedx-schema.log`, with one `OK` or `FAIL` line per document (and the first violations of a
failed document), the negative control result, and the summary line. The build job then runs
`dotnet fileassert --results artifacts/fileassert-validators.trx validators`, which checks the log and stores the
results as OTS evidence.

### Test Scenarios

#### PythonJsonSchema_Corpus_Validated

**Scenario**: After `build.ps1 -Validators`, FileAssert checks `artifacts/validators/cyclonedx-schema.log`.

**Expected**: Exactly one log exists; it contains the summary `Summary: N documents checked, 0 failed` and
`Negative control rejected`, and no `FAIL` line.

**Requirement coverage**: `SbomMark-OTS-PythonJsonSchema-Validate`.
