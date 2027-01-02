## SharpFuzz Verification

This document provides the verification evidence for the `SharpFuzz` OTS software item.
Requirements for this OTS item are defined in the SharpFuzz OTS Software Requirements document.

### Required Functionality

SharpFuzz (`SbomMark-OTS-SharpFuzz-Instrumentation`) shall instrument the SbomMark core library and the third-party
libraries that read its input, so that a coverage-guided fuzzer can drive the readers of untrusted input.

### Verification Approach

SharpFuzz has no self-validation, and the instrumentation and the fuzzing run only in the scheduled fuzz campaign, which
is not part of the build and has no pass or fail result that a requirement can name. The evidence that the build records
is therefore indirect but complete in what it can claim: the fuzz targets are the code that SharpFuzz instruments and
drives, and the corpus replay tests compile the same target source files into the core library tests and run every
committed seed through its target, on every build and on every supported platform and runtime. A seed that exposes a
defect, a target that was renamed or removed, a corpus folder that no target reads, or a target without a seed fails the
build. Each seed runs on a background task with a deadline of 30 seconds, so a target that hangs fails the test and
names the seed instead of hanging the run. Memory exhaustion is not isolated in the normal test run: the scheduled
libFuzzer runs catch it (`run-fuzz.ps1` passes `-rss_limit_mb=4096` and `-timeout=30` to the driver).

The scheduled campaign adds supplementary evidence that is not part of the trace matrix: the workflow instruments the
assemblies with the pinned `sharpfuzz` tool, runs each target with LibFuzzer, and records the log (executions per
second, the coverage features that grew) and any crash artifacts. A campaign in which the coverage features of a target
do not grow shows that the instrumentation is not effective, which is investigated before the campaign result is
accepted.

**Limitation**: the scheduled workflow does not run in a pull request and is not linked to a requirement. If it were
disabled, the build would still replay the corpora and pass; a reviewer must therefore check that the workflow has run
recently when this item is reviewed.

### Test Scenarios

#### FuzzCorpusReplay_CycloneDxTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/cyclonedx` is run through the SBOM target, which loads each seed as an SBOM
(format detection and the CycloneDX reader) and, when it loads, writes it in both formats, reads each output back,
writes the dependency report and the third-party notices, and checks it against every profile.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_SpdxTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/spdx` is run through the SBOM target, as for the CycloneDX corpus, with the
SPDX reader.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_DecorationTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/decoration` is run through the decoration target, which parses each seed as a
decoration file and applies it to a fixed SBOM.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_VariablesTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/variables` is run through the variables target, which parses each seed as a
variable file and uses the variables in a fixed decoration.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_LicensePolicyTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/license-policy` is run through the license policy target, which parses each
seed as a policy and evaluates it over a fixed SBOM.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_LicenseExpressionTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/license-expression` is run through the license expression target, which parses
each seed and parses its canonical rendering again.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_PurlTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/purl` is run through the package URL target, which parses each seed and parses
its canonical rendering again.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_VersionRangeTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/version-range` is run through the version range target, which evaluates each
seed as a NuGet version range and version.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_GlobTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/glob` is run through the glob target, which matches each seed as a decoration
glob and as a policy exception pattern against fixed names.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_NupkgTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/nupkg` is run through the package target, which reads, verifies, extracts and
embeds the SBOMs of each seed as a package; it extracts without options, with default extraction options, and under a
namespace base that the seed carries in its zip comment (blank, valid, and invalid bases).

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_GenerateTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/generate` is run through the generate target, which generates the SBOM of each
seed as a package.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_AssetsTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/assets` is run through the assets target, which generates the SBOM of a fixed
folder with each seed as its assets file.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_DepsTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/deps` is run through the deps target, which generates the SBOM of a fixed
folder with each seed as its dependency manifest.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_InputSbomTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/input-sbom` is run through the input SBOM target, which generates the SBOM of a
fixed folder with each seed as an input SBOM.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_EmbeddedSbomTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/embedded-sbom` is run through the embedded SBOM target, which generates the
SBOM of a fixed folder whose restored dependency carries each seed as its SBOM.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_XmlTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/xml` is run through the XML target, which reads each seed as a nuspec and as a
packages.config file.

**Expected**: Every seed is handled: SbomMark returns a result or refuses the seed with a coded diagnostic other than
the internal error SBM9001, and every invariant of the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### SchemaFuzzReplay_SchemaTarget_EverySeed_IsHandled

**Scenario**: Every seed of `fuzz/corpus/schema` is run through the schema target, which validates each seed as a
CycloneDX or SPDX document with the `validate` command's validator. The target is compiled into the tool tests (it needs
the tool), which replay this corpus; the core library tests replay the other corpora.

**Expected**: Every seed is handled: the validator returns a result and never an internal error, and every invariant of
the target holds.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`, `SbomMark-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpusReplay_Seeds_EveryTarget_HasAtLeastOneSeed

**Scenario**: The seed files of every registered target are counted.

**Expected**: Every target has at least one seed, so that no replay passes over nothing.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpusReplay_Registry_CorpusFolders_MatchTargets

**Scenario**: The corpus folders next to the tests are compared with the registered target names.

**Expected**: The two lists are equal and not empty.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpusReplay_Target_InternalError_IsReportedAsCrash

**Scenario**: The defect check of the targets is given an `SbomException` that carries the internal error SBM9001, and
one that carries the ordinary refusal SBM1002.

**Expected**: The internal error is reported as a crash that names the contained failure and keeps it as its cause; the
ordinary refusal is accepted as the handled outcome of an input.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpusReplay_Deadline_HangingTarget_IsReportedAsFailure

**Scenario**: The replay mechanism runs a fake target that never returns, with a 200 ms deadline, then a target that
returns at once and a target that throws.

**Expected**: The hang is reported as a failure that names the seed and the deadline (`did not finish within 0.2 seconds
(a hang)`); the quick target is a success; the throwing target is reported with its exception type and message.

**Requirement coverage**: `SbomMark-OTS-SharpFuzz-Instrumentation`.

### Acceptance Criteria

- The twenty scenarios above pass on every supported platform and runtime, and the requirement
  `SbomMark-OTS-SharpFuzz-Instrumentation` is linked to them in the ReqStream trace matrix.
- `pwsh ./fuzz/run-fuzz.ps1 -Mode Build` publishes and instruments the harness without error, and a campaign run of
  every target shows coverage features that grow (the supplementary evidence above).
