## LibFuzzer Verification

This document provides the verification evidence for the `LibFuzzer` OTS software item.
Requirements for this OTS item are defined in the LibFuzzer OTS Software Requirements document.

### Required Functionality

LibFuzzer (`SbomMark-OTS-LibFuzzer-CrashDetection`) shall report any input that crashes, hangs, or exhausts the memory
of a fuzz target, and save it as a file that reproduces the defect.

### Verification Approach

LibFuzzer has no self-validation and runs only in the scheduled fuzz campaign, which is not part of the build. The
campaign was shown to find defects (its first runs found, within minutes, inputs that crashed the SBOM, assets, deps,
generate, glob, package and variables targets, saved as `crash-{hash}` files that the harness replays without the
driver), but a campaign result cannot be named by a requirement.

The evidence that the build records is the replay of seeds of exactly this form. A saved crash artifact is a plain file
of bytes that the harness replays with `replay {target} {file}`; after the defect is fixed, the minimized file is
committed as `fuzz/corpus/{target}/regression-{id}.seed`. The corpus replay tests run every committed seed, including
every regression seed, through its target on every build, so the build proves that every input that LibFuzzer once saved
for a defect is still handled, and that the artifacts of the driver are in the form that the replay accepts.

**Limitation**: the replay tests do not run the driver, so they do not prove that the driver still detects a crash. That
evidence is the scheduled workflow, which is not part of the trace matrix and does not run in a pull request. The replay
tests enforce a time deadline of 30 seconds per seed, so a seed that makes a target hang fails the test with the seed
named instead of hanging the run; they do not isolate memory exhaustion, which is caught by the scheduled libFuzzer runs
(`run-fuzz.ps1` passes `-timeout=30` and `-rss_limit_mb=4096` to the driver).

### Test Scenarios

The scenarios are the corpus replay tests that also verify SharpFuzz; each replays every seed of one target.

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

### Acceptance Criteria

- The seventeen scenarios above pass on every supported platform and runtime, and the requirement
  `SbomMark-OTS-LibFuzzer-CrashDetection` is linked to them in the ReqStream trace matrix.
- `pwsh ./fuzz/run-fuzz.ps1 -Target {target} -Duration 60` runs the driver, and a crash that it finds is saved as a file
  that `replay` reproduces (the supplementary evidence above).
