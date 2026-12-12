### CheckCommand

#### Verification Approach

`CheckCommand` is verified with unit tests defined in `CheckCommandTests.cs`. Each test writes sample SBOMs, packages
and policies to a scratch folder with `CheckFixtures`, runs the tool in process through `Program.Main` with the console
captured, and compares the exit code and the output. The conformant sample is a CycloneDX 1.6 JSON text that satisfies
every rule of the three profiles; the deficient sample has one component with only a name and a version. No mocking is
applied.

#### Test Environment

The tests belong to the `Sequential` collection, because they replace the console writers of the process.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A conformant SBOM prints `No findings.` and exits with 0 under all three profiles.
- A deficient SBOM prints one line per finding with its severity, code, message and clause, a summary, and
  `Check failed:` on standard error, and exits with 1 by default.
- `--fail-on error` lets warnings pass and still fails on an error such as a denied license.
- With only `--policy`, no profile is checked.
- A package input is checked through its embedded CycloneDX SBOM.
- `--report` writes a Markdown table at the heading depth with LF line endings and no byte order mark, and creates the
  folder.
- A missing or second input, an unknown profile, an invalid policy, a missing file or package and an invalid `--fail-on`
  each exit with 1 and the reason.

#### Test Scenarios

**CheckCommand_Run_ConformantSbom_NoFindingsExitsZero**: The conformant sample is checked with the three profiles named
in two ways (repeated, and separated by `;`); the output holds `No findings.`, the exit code is 0 and nothing is written
to standard error. This scenario is tested by `CheckCommand_Run_ConformantSbom_NoFindingsExitsZero`.

**CheckCommand_Run_DeficientSbom_PrintsFindingsWithClausesAndExitsOne**: The deficient sample is checked with the
default profile; the output holds `warning SBM7201:` with its clause, `warning SBM7203:` and the summary, standard error
holds `Check failed:`, and the exit code is 1. This scenario is tested by
`CheckCommand_Run_DeficientSbom_PrintsFindingsWithClausesAndExitsOne`.

**CheckCommand_Run_FailOnError_WarningsPassErrorsFail**: The deficient sample with `--fail-on error` prints its
warnings and exits with 0; a conformant sample with a GPL dependency, a policy that denies GPL-3.0-only and
`--fail-on error` prints `error SBM7301:` naming `Dep.One (GPL-3.0-only)` and exits with 1. This scenario is tested by
`CheckCommand_Run_FailOnError_WarningsPassErrorsFail`.

**CheckCommand_Run_PolicyOnly_NoDefaultProfile**: The deficient sample is checked with a policy that ignores
NOASSERTION and no profile; the output holds `No findings.` and the exit code is 0. This scenario is tested by
`CheckCommand_Run_PolicyOnly_NoDefaultProfile`.

**CheckCommand_Run_NupkgInput_ChecksEmbeddedCycloneDx**: A package that embeds the conformant sample under `_manifest/`
is checked; the output holds `No findings.` and the exit code is 0. This scenario is tested by
`CheckCommand_Run_NupkgInput_ChecksEmbeddedCycloneDx`.

**CheckCommand_Run_ReportOption_WritesMarkdownTable**: The deficient sample is checked with `--depth 2` and `--report`
in a folder that does not exist yet, and the conformant sample with `--report`; the first report starts with the level 2
title, the input, the profile and the table header, has a row for SBM7201, no carriage return and no byte order mark,
and the second ends with `No findings.`. This scenario is tested by `CheckCommand_Run_ReportOption_WritesMarkdownTable`.

**CheckCommand_BuildReport_NoProfilesNoPolicyNoFindings_ReportsNone**: The report of a check without profiles, policy
and findings is the title, `Profiles: none`, `License policy: none` and `No findings.`. This scenario is tested by
`CheckCommand_BuildReport_NoProfilesNoPolicyNoFindings_ReportsNone`.

**CheckCommand_BuildReport_HostileNames_StayInsideCodeSpans** and
**CheckCommand_Run_HostileSbomMetadata_ReportCannotInjectMarkdown**: An input, profile and policy name with backticks,
brackets, angle brackets and pipes stays inside code spans whose delimiter is longer than any backtick run, and the
findings table of an SBOM with crafted component metadata has one heading and rows of exactly four cells, without raw
HTML. These scenarios are tested by `CheckCommand_BuildReport_HostileNames_StayInsideCodeSpans` and
`CheckCommand_Run_HostileSbomMetadata_ReportCannotInjectMarkdown`.

**CheckCommand_Run_InvalidInputOrOptions_ExitsOneWithMessage**: A missing input, two inputs, the profile `pci-dss`, a
blank profile value, a policy with a wrong schema, a missing file, `--fail-on info` and a missing package each exit with
1 and the reason (`check requires one input`, SBM7306 for both profiles, SBM7305, SBM1001,
`--fail-on must be error or warning` and `was not found`). This
scenario is tested by `CheckCommand_Run_InvalidInputOrOptions_ExitsOneWithMessage`.

**CheckCommand_Run_EmbeddedSbomWithoutSubjectHash_NoSbm7208ForPackageOnly**: The same SBOM, whose subject has no hash,
is checked as the embedded SBOM of a package, which has no findings, and as a file, which names the subject for SBM7208.
This scenario is tested by the test of the same name (decision D48).
