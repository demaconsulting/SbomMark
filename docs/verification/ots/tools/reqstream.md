## ReqStream Verification

This document provides the verification evidence for the `ReqStream` OTS software item.

### Required Functionality

DemaConsulting.ReqStream processes requirements.yaml and the TRX test-result files to produce a
requirements report, justifications document, and traceability matrix. When run with `--enforce`, it
exits with a non-zero code if any requirement lacks test evidence or is orphaned (not reachable from a
root-tagged requirement), making unproven and unjustified requirements build-breaking conditions. A
successful pipeline run with `--enforce` proves all requirements are covered and traced to a root, and
that ReqStream is functioning.

### Verification Approach

ReqStream is verified by two complementary layers of evidence. First, the CI pipeline runs
`reqstream --validate --results artifacts/reqstream-self-validation.trx`, which exercises
ReqStream's built-in self-validation suite against internal test requirements and records
results.

Second, the pipeline invokes `reqstream --enforce` with `requirements.yaml` and all TRX
test-evidence files accumulated during the build. ReqStream generates `requirements.md`,
`justifications.md`, and `trace_matrix.md`. If ReqStream failed or produced no output, the
subsequent PrintMark step would fail, breaking the CI build. Additionally, `--enforce` exits
non-zero if any requirement lacks test evidence or is orphaned, which would also fail the build.
A passing CI build proves ReqStream correctly processed the project's real requirements and found
complete test coverage and no orphans.

### Test Scenarios

#### ReqStream_RequirementsProcessing

**Scenario**: ReqStream self-validation loads and processes a set of requirements YAML files.

**Expected**: Correctly loads and parses all requirements.

**Requirement coverage**: `SbomMark-OTS-ReqStream`.

#### ReqStream_TraceMatrix

**Scenario**: ReqStream self-validation generates a trace matrix from requirements and TRX test
results.

**Expected**: Produces a correctly linked trace matrix.

**Requirement coverage**: `SbomMark-OTS-ReqStream`.

#### ReqStream_ReportExport

**Scenario**: ReqStream self-validation exports a requirements report to a markdown file.

**Expected**: Produces a correctly formatted requirements report.

**Requirement coverage**: `SbomMark-OTS-ReqStream`.

#### ReqStream_TagsFiltering

**Scenario**: ReqStream self-validation filters requirements by tags.

**Expected**: Returns only requirements matching the specified tags.

**Requirement coverage**: `SbomMark-OTS-ReqStream`.

#### ReqStream_EnforcementMode

**Scenario**: ReqStream self-validation exercises enforcement mode where all requirements have test
coverage.

**Expected**: Exits 0; would exit non-zero if any requirement lacked coverage.

**Requirement coverage**: `SbomMark-OTS-ReqStream`.

#### ReqStream_OrphanDetection

**Scenario**: ReqStream self-validation runs orphan detection with `--root-tags` in three modes: a
requirements file where one requirement is not reachable from the root-tagged requirement, first
without and then with `--enforce`, and a file with no orphans run with `--enforce`.

**Expected**: Without `--enforce` the orphan is reported as a warning and ReqStream exits 0; with
`--enforce` the orphan is an error and ReqStream exits non-zero; with no orphans `--enforce` exits 0.

**Requirement coverage**: `SbomMark-OTS-ReqStream`.

#### ReqStream_Lint

**Scenario**: ReqStream self-validation exercises lint mode against a requirements file with
deliberate issues.

**Expected**: Correctly identifies and reports the issues.

**Requirement coverage**: `SbomMark-OTS-ReqStream`.
