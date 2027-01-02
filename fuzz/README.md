# SbomMark Fuzz Testing

This folder holds the fuzz testing of SbomMark: a harness with seventeen targets, the seed corpora, the libFuzzer
dictionaries, and `run-fuzz.ps1`, which builds, instruments, and runs them. The harness is in `SbomMark.slnx` (so that
Dependabot sees it) but outside the project roots of `build.ps1`, so the normal test runs never run it. What the normal
build does run is the replay of every committed seed: `Fuzz/FuzzCorpusReplayTests.cs` of the core library tests replays
the sixteen targets of the core library, and `Fuzz/SchemaFuzzReplayTests.cs` of the tool tests replays the `schema`
target of the tool.

## Approach

SbomMark reads files that it does not control: the SBOMs and packages of suppliers, the restore files of a build, and
decoration, variable and license policy files from shared repositories. A *target* is one real code path of the core
library (or, for `schema`, of the tool) driven by one input:

- A target returns normally when the input was handled, including when SbomMark refused it with a coded diagnostic
  (an `SbomException` or a returned finding), which is the documented outcome for a bad input.
- A target throws when SbomMark threw something that it does not document for that input, when a safety net of the
  public API reported the internal error `SBM9001` (the net is right for a user and wrong for a fuzzer, which must
  treat every contained surprise as a defect), or when an invariant failed: every document that SbomMark wrote must
  load again, and the canonical text of a license expression or a package URL must parse to itself.
- A hang, an out-of-memory condition, and a stack overflow cannot be caught. They are found by the limits of the
  driver (`-timeout=30` seconds, `-rss_limit_mb=4096`, and the .NET heap limit, all set by `run-fuzz.ps1`, which the
  scheduled workflow runs). The replay tests in the normal build enforce a time deadline of 30 seconds per seed (a hang
  fails the test and names the seed) but do not isolate memory exhaustion: that is caught by the scheduled libFuzzer
  runs, not by the normal test run.

An input is at most 256 KiB (`-max_len`, see *Running*), so the campaign does not exercise the size of a file. A small
package can still expand to gigabytes, which the `nupkg` target covers; the size limits of decision D73 are proven by
unit tests, and the reads that are not size-limited yet are listed under *Open Items*.

**SharpFuzz** instruments the assemblies under test (the SbomMark core library and tool, SharpYaml, FileScope and the
libraries of the schema engine), so that
**libFuzzer** (`libfuzzer-dotnet`) can mutate inputs toward new branches. The assembly that holds the loop
(`DemaConsulting.SbomMark.Fuzz`) must never be instrumented: that crashes the process at start-up. The target code is
therefore in the harness and the code under test is in the instrumented libraries. The .NET framework assemblies
(`System.Text.Json`, `System.IO.Compression`, `System.Xml`) are ReadyToRun images that SharpFuzz cannot instrument, so
the fuzzer mutates their input without feedback from them.

The targets that read files (packages, folders, restore files) write the input into a fresh scratch folder per
execution, which is deleted afterwards; `run-fuzz.ps1` puts the scratch folders in the memory-backed `/dev/shm` on
Linux (environment variable `SBOMMARK_FUZZ_SCRATCH`), and the tests use the temporary folder. No part of an input
becomes a path. Every target is stateless, so an input reproduces in every mode.

## Targets

- `cyclonedx` and `spdx`: `SbomDocument.Load` (format detection and the readers); on success both writers, a read back
  of each output, the dependency report, the third-party notices and the check against every profile. Handled by
  design: SBM1002 to SBM1004.
- `decoration`: `SbomDecoration.Parse` (YAML loader, schema, validation); on success `SbomDocument.Apply` to a fixed
  SBOM and the operations above. Handled by design: SBM4001 to SBM4010.
- `variables`: the variable file reader; the variables fill a fixed decoration that is applied. Handled by design:
  SBM4010, and SBM4001 to SBM4009 from the decoration.
- `license-policy`: the license policy reader, and on success its evaluation over a fixed SBOM. Handled by design:
  SBM7305.
- `license-expression`: `LicenseExpression.TryParse`; the canonical text must parse to itself. Handled by design:
  `false`.
- `purl`: `PackageUrl.TryParse`; the canonical text must parse to the same text and key. Handled by design: `false`.
- `version-range`: NuGet versions and ranges, and reviewed version ranges (a range, a line feed, a version). Handled by
  design: `false` or `null`.
- `glob`: a decoration glob and a policy exception pattern, matched against fixed names. Handled by design: a pattern
  too complex to compile.
- `nupkg`: `NupkgSbom.ReadEmbedded`, both `Verify`, `Extract` (every extracted file must load) and `Embed` into a copy.
  `Extract` runs without options, with default `SbomExtractOptions` (same outcome and bytes), and with a
  `SbomExtractOptions.NamespaceBase` taken from the input: the text after the last NUL byte of its final 512 bytes,
  which is the zip comment of a package, or `https://example.com/releases/1.0.0` when that text is empty. A blank base
  must give the outcome and bytes of the extraction without options, one that is invalid by the documented rule (after
  trimming, not an absolute http or https URI, or with a `?` or `#`; decided by the target itself) exactly SBM3011 with
  no file written, and a valid one the same outcome and CycloneDX bytes with the SPDX namespace under the base. Handled
  by design: SBM3007, SBM1002 to SBM1004, SBM6001, SBM3011 and SBM5007.
- `generate`: `SbomGenerator.Generate` of the input as a package.
- `assets`: the generation of a fixed folder with the input as its `project.assets.json`.
- `deps`: the generation of a fixed folder with the input as its `*.deps.json`.
- `input-sbom`: the generation of a fixed folder with the input as an input SBOM (role `contained`).
- `embedded-sbom`: the generation of a fixed folder whose restored dependency carries the input in `_manifest/`.
- `xml`: the nuspec reader and the `packages.config` reader. Handled by design: `XmlException` (nuspec).
- `schema`: the `validate` command of the tool: `SbomValidator.Validate` (the embedded official JSON schemas, applied
  with NJsonSchema, which parses with Newtonsoft.Json). The validator is internal to the tool, which exposes its
  internals to the harness (`InternalsVisibleTo`), and the target source is in `ToolTargets/SchemaTarget.cs`, registered
  by `ToolTargets/FuzzTargets.Tool.cs`; the tool tests compile and replay it, and the core tests compile the other
  sixteen targets. A validation never throws for a document, so any exception is a defect; the target checks the
  promises of the result (valid exactly when it has no finding, errors only, a valid result names its format and
  version, at most 100 violations listed and the count not smaller than the list), and that a document the schema
  accepts loads without an internal error. Handled by design: every finding of the result (SBM1002 to SBM1004 and
  SBM8001 to SBM8003).

For the five generation targets, any diagnostic code except SBM9001 is handled by design.

The `generate`, `assets`, `deps`, `input-sbom` and `embedded-sbom` targets run every operation that reads a document
over the generated SBOM, as the SBOM targets do. The options of the generation targets are fixed and valid, so an
`ArgumentException` (documented for invalid options only) is a defect too.

## Running

Run the script from any folder:

```text
pwsh ./fuzz/run-fuzz.ps1 -Help
pwsh ./fuzz/run-fuzz.ps1 -Mode Replay -Target All      # the committed seeds and saved crashes, no fuzzer, any OS
pwsh ./fuzz/run-fuzz.ps1 -Target cyclonedx -Duration 60   # one target for one minute
pwsh ./fuzz/run-fuzz.ps1 -Target All -Duration 600     # every target, ten minutes each, one after the other
pwsh ./fuzz/run-fuzz.ps1 -Mode Build                   # only publish and instrument the harness
```

The script refuses to build when the `SharpFuzz` package of the harness and the `sharpfuzz.commandline` tool of
`.config/dotnet-tools.json` differ in version, publishes the harness to `fuzz/bin/plain` with
`-p:TargetFrameworks=net10.0` (the core library multi-targets `net10.0` and `net11.0`; the harness needs one),
instruments a copy in `fuzz/bin/instrumented`, downloads the pinned `libfuzzer-dotnet` release into `fuzz/.tools` (the
tag and the SHA-256 are in the script; a mismatch stops it), and fuzzes each target with a working corpus under
`fuzz/work/corpus/{target}` that starts from the committed seeds. Crash artifacts are saved under
`fuzz/work/crashes/{target}`, the log under `fuzz/work/{target}.log`. The exit code is 1 when an artifact was saved, and
the script prints the exact `replay` command for each.

Dependabot updates the packages of the harness with the one NuGet entry of the repository (group
`nuget-dependencies`): the harness is in `SbomMark.slnx`, which that entry reads, and the entry also finds the tools of
`.config/dotnet-tools.json`. `SharpFuzz` and `sharpfuzz.commandline` therefore bump together in the same pull request;
keep them on the same version.

The core library uses C# 15, so building the harness needs the **.NET 11 SDK** (the harness runs on .NET 10 or later).

Where to run it:

- **Linux and WSL**: fully supported (the verified setup is Ubuntu 24.04 on WSL2 with clang and PowerShell). Install
  the .NET 11 SDK for the user if the distribution has an older one, and put it first on the path:

  ```text
  curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --channel 11.0 --install-dir ~/.dotnet11
  bash /tmp/dotnet-install.sh --channel 10.0 --runtime dotnet --install-dir ~/.dotnet11
  export DOTNET_ROOT=~/.dotnet11 PATH=~/.dotnet11:$PATH
  ```

  On WSL, use a copy of the repository on the WSL file system, not under `/mnt/c`: that file system is very slow for the
  build and for the many small files of a fuzz run. The targets are independent processes, so several can run at once
  (for example one `pwsh ./fuzz/run-fuzz.ps1 -NoBuild -Target {target}` per target in the background), which is how
  the campaign below was run.
- **Windows**: the script uses the Windows release of the driver.
- **GitHub Actions**: the scheduled workflow `.github/workflows/fuzz.yaml` runs the script for every target in parallel
  jobs (weekly, and on demand with a target and a duration), and uploads the artifacts. It is not part of the pull
  request build.
- **macOS**: only `-Mode Replay` and `-Mode Build`; the driver has no macOS release.

The libFuzzer limits are fixed in the script: an input that runs for 30 seconds is a hang (above the regular expression
timeouts of SbomMark), and the .NET heap is capped at 4 GiB so that a runaway allocation is an exception (a crash
artifact) instead of a stalled machine. The longest input is 4 KiB for `purl`, `version-range` and `glob`, 256 KiB for
`cyclonedx`, `spdx`, `schema`, `nupkg`, `generate`, `input-sbom` and `embedded-sbom`, and 64 KiB for the others.

## Without the Script

The equivalent commands, for a machine where PowerShell is not available:

```text
dotnet tool restore
dotnet publish fuzz/DemaConsulting.SbomMark.Fuzz -c Release -p:TargetFrameworks=net10.0 -o fuzz/bin/plain
cp -r fuzz/bin/plain fuzz/bin/instrumented
ls fuzz/bin/instrumented/*.dll | grep -Ev '/(DemaConsulting.SbomMark.Fuzz|SharpFuzz.*|System.*|dnlib).dll$' \
  | xargs -n1 dotnet sharpfuzz
mkdir -p fuzz/work/corpus/spdx fuzz/work/crashes/spdx && cp fuzz/corpus/spdx/* fuzz/work/corpus/spdx/
SBOMMARK_FUZZ_TARGET=spdx SBOMMARK_FUZZ_SCRATCH=/dev/shm DOTNET_GCHeapHardLimit=0x100000000 \
  ./fuzz/.tools/libfuzzer-dotnet-ubuntu -max_total_time=60 -timeout=30 -rss_limit_mb=4096 -max_len=262144 \
  -dict=fuzz/dict/spdx.dict -artifact_prefix=fuzz/work/crashes/spdx/ \
  --target_path=dotnet --target_arg=$PWD/fuzz/bin/instrumented/DemaConsulting.SbomMark.Fuzz.dll \
  fuzz/work/corpus/spdx fuzz/corpus/spdx
dotnet fuzz/bin/plain/DemaConsulting.SbomMark.Fuzz.dll replay spdx fuzz/work/crashes/spdx
```

## Triage of a Finding

1. Reproduce it: `dotnet fuzz/bin/plain/DemaConsulting.SbomMark.Fuzz.dll replay {target} {artifact}` (the script
   prints the command). The stack trace tells whether the defect is in SbomMark or in a third-party library, and the
   inner exception of an `SBM9001` locates the code that failed.
2. Minimize it: run libFuzzer with `-minimize_crash=1` on the artifact, or reduce it by hand.
3. Fix the root cause in the unit that owns it, so that the input gets the diagnostic code of its problem. A defect of a
   third-party library is contained in SbomMark (a bound, a check before the call) and recorded below. A finding that
   needs a design change is recorded as an open item with its repro instead of being fixed in passing.
4. Keep the minimized input as `fuzz/corpus/{target}/regression-{short-id}.seed` and add a named unit test at the level
   of the unit that was fixed. The seeds are binary: they are marked `binary` in `.gitattributes` so that line endings
   are never rewritten, and they must stay small and free of secrets. A seed that ends the process (a stack overflow)
   must not be committed before its fix: it would end the test run.
5. Regenerate the starting seeds with `dotnet fuzz/bin/plain/DemaConsulting.SbomMark.Fuzz.dll seed fuzz/corpus` (the
   seeds named `regression-*` and `found-*` are kept). The SBOM seeds are copies of the core library test fixtures and
   the decoration and policy seeds are the YAML examples of the user guide, so the regeneration follows them.

## Findings

Every finding below was fixed in SbomMark (decision D73); its minimized input is a `regression-*.seed` that the replay
tests run, and a named unit test asserts the coded diagnostic. None is a defect of a third-party library: two are
behaviors of the .NET runtime that SbomMark did not handle (an escaped surrogate without its pair, which
`System.Text.Json` refuses to decode with `InvalidOperationException`, and an encrypted zip entry, which the zip reader
of .NET 11 refuses with `NotSupportedException`).

Found by the hand-written probes and the first runs (minutes):

- Stack overflow (the process ends) in the license expression parser for an expression nested a few thousand levels
  deep, and in the rendering of a chain of about eight thousand licenses, joined by the parser or by the CycloneDX
  reader from a list of licenses. Fixed by a nesting limit of 64 levels and by balanced trees. Repros:
  `license-expression/regression-deep-parentheses.seed`, `license-expression/regression-long-or-chain.seed`,
  `cyclonedx/regression-deep-license-parentheses.seed`, `cyclonedx/regression-many-licenses.seed`.
- `NullReferenceException` (SBM9001) in both readers for a null array element. Now SBM1003 (refined after review: only
  in the arrays that the format types define; an extension member keeps its null elements, probe
  `probe-extension-null.seed` of both targets). Repros: `cyclonedx/regression-null-array-element.seed`,
  `spdx/regression-null-array-element.seed`.
- `InvalidOperationException` (SBM9001) for an escaped surrogate without its pair in an extension member of an SPDX
  package, and escaping `SbomDecoration.LoadVariables` undocumented for one in a variable file. Now SBM1002 and SBM4010.
  Repros: `spdx/regression-unpaired-surrogate.seed`, `variables/regression-unpaired-surrogate-name.seed`.
- `FormatException` (SBM9001) for a CycloneDX timestamp that is not a date. Now SBM1003. Repro:
  `cyclonedx/regression-invalid-timestamp.seed`.
- `FormatException` (SBM9001) for an invalid package URL built from an assets file or a `*.deps.json` file whose
  library key has an empty or white-space name or version. Now SBM3001 and SBM3019. Repros:
  `assets/regression-key-without-version.seed`, `assets/regression-whitespace-version.seed`,
  `deps/regression-key-without-name.seed`.
- `NotSupportedException` of the zip reader of .NET 11 for an encrypted entry, escaping `NupkgSbom.Verify`
  undocumented and SBM9001 in a generation. Now SBM3007. Repros: `nupkg/regression-unsupported-entry.seed`,
  `generate/regression-unsupported-entry.seed`.
- `IOException` ("Stream was too long", escaping `NupkgSbom.ReadEmbedded` undocumented) for an embedded SBOM entry that
  expands beyond 2 GiB from a package of 10 MB; one that expands to less than that was read into memory whole. Now
  SBM3007 beyond the fixed limit of 16 MiB. Repro (of the limit, not of the original 10 MB input, which is too large to
  commit): `nupkg/regression-oversize-embedded-sbom.seed`.
- `RegexMatchTimeoutException` (escaping, and SBM9001 in a check) for a glob or policy pattern with many wildcards
  matched against a long name. Fixed by the non-backtracking engine. Repros: `glob/pattern-14.seed`,
  `glob/regression-backtracking-pattern.seed`.

Found by the first final campaign run (fixed, then the campaign was run again on the final code):

- `NotSupportedException` of the non-backtracking engine for a pattern with about a thousand wildcards, whose automaton
  is larger than the engine accepts. Now SBM4009 in a decoration and SBM7305 in a license policy. Repros:
  `glob/regression-too-many-wildcards.seed`, `decoration/regression-too-many-wildcards.seed`,
  `license-policy/regression-too-many-wildcards.seed`.
- The canonical text of a package URL with a subpath segment `%2E` was not stable (the segment was kept, written as `.`,
  and dropped when the text was parsed again). Now dropped at once. Repro: `purl/regression-encoded-dot-subpath.seed`.

The probes that the seed generator writes for the YAML bounds of decision D71 (nesting beyond 64 levels, an alias
fan-out) are handled, as are the XML probes (a DTD, an undecodable encoding declaration).

Found by the review of the pull request (fixed, then the affected targets were run again, run 7 below):

- The detector refused a null element of any array, so an extension member such as `"x-top":[null]` was SBM1003
  instead of being kept. Now only the arrays that the format types define refuse it. Probes:
  `cyclonedx/probe-extension-null.seed`, `spdx/probe-extension-null.seed`.
- The read of the embedded SBOMs of a package held every SBOM entry of `_manifest/` (each up to 16 MiB) before it
  selected the ones to use, so a package of many SBOMs just under the limit could exhaust memory. Now the entries are
  selected by name first and at most 32 SBOMs and 32 MiB in total are read (SBM3007). Seed:
  `nupkg/many-manifest-sboms.seed`.

Found by the replay of the seeds of the `schema` target (fixed in the validator of the tool, issue #95):

- `InvalidCastException` (SBM9001) of the schema engine for an integer beyond 64 bits (for example
  `123456789012345678901234567890`), which it cannot convert. Now SBM8002. Repro: `schema/probe-huge-number.seed`,
  with a unit test of the `SchemaValidator` unit.

## Open Items

These items were found while hardening SbomMark against hostile input and need more than a local fix. They are
tracked in GitHub issue #71, after 0.2.0 (decision D73, item 9):

- The direct reads of files that the caller names are not size-limited: `SbomDocument.Load` (a path or a stream),
  `SbomDecoration.Load`, `LicensePolicy.Load`, and `DepsFile.Read` for the `*.deps.json` files of a payload folder read
  the whole file. Only their structure (nesting, alias expansion) is bounded.
- The reference view of a loaded SBOM (`SbomDocument.BuildView`) takes time that grows with the square of the number of
  elements, so a large SBOM is slow to load.
- `NupkgSbom` has no safety net that turns an unexpected exception into SBM9001, unlike the other entry points of the
  public API.
- The bytes that a generation or a verification hashes are not budgeted: a package with large payload entries is
  hashed whole.

## Campaign Results

The campaign below ran before the `schema` target (the validation of issue #95) existed, so its results cover the
other sixteen targets; the seeds of `schema` are replayed by the tests of every build, and its first libFuzzer run is
the next scheduled one.

The campaign ran in WSL (Ubuntu 24.04 on WSL2, 28 cores, the .NET 11.0.101 SDK, the harness rolled forward to the .NET
11.0.1 runtime, a copy of the repository on the ext4 file system), with SharpFuzz 2.3.0 instrumenting the SbomMark core
library, SharpYaml and FileScope, and libFuzzer from the pinned `libfuzzer-dotnet` release `v2025.05.02.0904`. Every
target ran as its own process, all sixteen in parallel, with the limits of `run-fuzz.ps1` (`-timeout=30`,
`-rss_limit_mb=4096`, a heap limit of 4 GiB). The `cov:` counter of libFuzzer is the counter of the driver itself (2 or
3 in every run); the size of the covered feature set is `ft:`.

The runs, in order (each later run continued from the working corpora of the earlier ones):

1. Five minutes per target on the first harness: eight targets crashed within seconds or minutes (the findings of the
   first group above); the other eight ran clean.
2. Ten minutes per target after the fixes: no crash, hang or out-of-memory in any target.
3. Fifteen minutes per target: three targets crashed (`assets`, `glob` and `purl`, the second group of findings);
   the other thirteen ran clean.
4. The final run below, sixteen minutes per target on the final code: **no crash, hang, out-of-memory or slow input in
   any target**, 30,454,803 executions in total.
5. After the rebase onto the extraction options of decision D72 (`SbomExtractOptions`, `extract --namespace-base`), the
   `nupkg` target, which now also extracts with options, ran fifteen minutes alone on the rebased code, continuing from
   its working corpus of run 4: **no crash, hang, out-of-memory or slow input**, 667,258 executions (row `nupkg` of run
   5 below); its working corpus (531 inputs) was then replayed against the plain harness with no failure. The other
   targets did not change with the rebase and were not run again.
6. After the target gained its own check of the namespace base validity rule (an invalid base must be exactly SBM3011,
   a valid one never SBM3011), the `nupkg` target ran five minutes alone, continuing from its working corpus of run 5:
   **no crash, hang, out-of-memory or slow input**, 160,388 executions (row `nupkg` of run 6 below).
7. After the review fixes (null elements refused only in the arrays that the formats define, and the embedded SBOMs
   of a package selected before they are read, with the package limits), the `cyclonedx`, `spdx` and `nupkg` targets
   ran five minutes each, in parallel, continuing from their working corpora of the earlier runs plus the new seeds:
   **no crash, hang, out-of-memory or slow input**, 1,214,741 executions in total (rows of run 7 below). Their working
   corpora (4,652, 7,213 and 701 inputs) were then replayed against the plain harness with no failure.

| Target | Run | Executions | Exec/s | ft | Corpus |
| :----- | :-- | ---: | ---: | ---: | :----- |
| assets | 16 min | 709,930 | 738 | 19,712 | 454 / 296Kb |
| cyclonedx | 16 min | 1,059,220 | 1,102 | 41,781 | 1838 / 17Mb |
| cyclonedx (run 7, review fixes) | 5 min | 508,306 | 1,688 | 43,037 | 1812 / 17Mb |
| decoration | 16 min | 1,548,175 | 1,611 | 35,649 | 2482 / 1617Kb |
| deps | 16 min | 335,818 | 349 | 15,396 | 399 / 371Kb |
| embedded-sbom | 16 min | 199,458 | 207 | 17,617 | 815 / 3555Kb |
| generate | 16 min | 1,644,713 | 1,711 | 15,963 | 192 / 264Kb |
| glob | 16 min | 296,823 | 308 | 6,278 | 266 / 72Kb |
| input-sbom | 16 min | 883,111 | 918 | 32,694 | 1742 / 7007Kb |
| license-expression | 16 min | 4,175,759 | 4,345 | 1,500 | 164 / 182Kb |
| license-policy | 16 min | 2,258,426 | 2,350 | 22,903 | 1699 / 419Kb |
| nupkg | 16 min | 342,000 | 355 | 16,824 | 132 / 441Kb |
| nupkg (run 5, rebased) | 15 min | 667,258 | 740 | 24,394 | 393 / 1787Kb |
| nupkg (run 6, validity oracle) | 5 min | 160,388 | 532 | 25,026 | 368 / 1636Kb |
| nupkg (run 7, review fixes) | 5 min | 142,032 | 471 | 27,299 | 398 / 1815Kb |
| purl | 16 min | 5,697,876 | 5,929 | 910 | 245 / 8688b |
| spdx | 16 min | 1,175,489 | 1,223 | 41,884 | 2192 / 20Mb |
| spdx (run 7, review fixes) | 5 min | 564,403 | 1,875 | 43,252 | 2318 / 21Mb |
| variables | 16 min | 2,634,121 | 2,741 | 2,739 | 228 / 45Kb |
| version-range | 16 min | 5,540,304 | 5,765 | 1,224 | 257 / 9143b |
| xml | 16 min | 1,953,580 | 2,032 | 1,887 | 357 / 911Kb |

What the numbers say. The SBOM, decoration, policy and generation targets have real coverage feedback (the core library,
SharpYaml and FileScope are instrumented) and their feature sets were still growing slowly at the end of the run. The
license expression, purl, version range, variables and XML targets saturate within minutes: the code of SbomMark that
they reach is small, and the parsers behind the variables and XML targets (`System.Text.Json`, `XmlReader`) are .NET
framework assemblies that cannot be instrumented. The package and folder targets are the slowest (200 to 1,700
executions per second), because every execution writes a package or a folder to the scratch folder and runs a whole
generation.

## Corpus

The committed corpus is the output of the seed generator (the core library test fixtures, the YAML examples of the user
guide, hand-written seeds and hostile probes, and packages built in memory with SbomMark itself) plus the
`regression-*.seed` inputs of the findings. The working corpora of the campaign (tens of megabytes for the SBOM
targets) are not committed; they grow again from the seeds in a few minutes. After the final run, the working corpora of
all sixteen targets (52,126 inputs) were replayed once against the plain harness with no failure.
