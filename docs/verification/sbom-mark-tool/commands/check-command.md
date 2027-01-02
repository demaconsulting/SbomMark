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
- A CycloneDX `scope: excluded` component and an SPDX `BUILD_TOOL_OF` component are skipped by default (one `info
  SBM7307` line, `No findings.` and exit code 0) and evaluated with `--include-excluded` (a warning and exit code 1);
  the summary counts warnings and errors only, and the report lists the information without counting it.
- The upstream data-quality warning SBM7308 is printed and named apart in the summary, and does not fail the check, with
  the default gate and with `--fail-on error`; `--upstream-conformance error` makes it SBM7309 and fails the check,
  `ignore` prints one SBM7310 information; a gap in another component still fails with its rule code, and another value
  of the option exits with 1 and the reason (decision D69).
- A check applies only the waivers that its caller gives it with `--waive` and `--decoration` (the `waivers` of the
  file, the rest of it being ignored). A waiver that the SBOM records is named on a `recorded waiver, not applied` line
  and counted apart in the summary, and it changes no finding: a foreign SBOM that records a waiver of its own gap
  still fails. A check that is given the decoration or the waiver of the `generate` run that wrote the SBOM agrees
  with that run: the waived finding is named on a `waived` line and counted, and it never fails `--fail-on`; a stale
  waiver of the caller (SBM7312) does, and an expired one (SBM7313) returns the finding, the creation time of the SBOM
  and not the time of the check being the date that it is compared with; a waiver that cannot be applied is its error
  (SBM4005, SBM4006, SBM4009) and exits with 1; the Markdown report has a second table for the waived findings and a
  third for the recorded waivers (decision D82).

#### Test Scenarios

**CheckCommand_Run_SbomWithWaiver_RecordedWaiverShownNotApplied**: The check of the SBOM that a run wrote, in both
formats, names the recorded waiver on a `recorded waiver, not applied` line, counts it apart, keeps the finding, prints
no `waived` line and exits with 1. This scenario is tested by the test of the same name (a theory, in
`Commands/CheckCommandWaiverTests.cs`).

**CheckCommand_Run_SbomWithWaiver_SameWaiverGivenToCheck_WaivedLineAndSummaryAgreeWithGenerate**: The check that is
given the decoration of the run, or the same `--waive`, names the waived finding, prints the summary that the run
printed, lists no record and exits with 0. This scenario is tested by the test of the same name (a theory).

**CheckCommand_Run_ForeignSbomWithWaiverOfItsOwnGap_StillFailsTheGate**: A hand-written CycloneDX SBOM that records a
waiver of its own gap is checked: the finding is reported, the record is named as not applied and the exit code is 1.
This scenario is tested by the test of the same name.

**CheckCommand_Run_WaiverThatCannotBeApplied_ErrorWithItsCode**: An unknown component of `--waive` and a decoration id
that the SBOM does not record are SBM4005, an invalid waiver is SBM4009, each exits with 1 and prints no finding. This
scenario is tested by the test of the same name.

**CheckCommand_Run_ReportOption_WaivedAndRecordedTables**: The Markdown report lists the waived findings in a second
table and the recorded waivers in a third, and a report without either has none. This scenario is tested by the test of
the same name.

**CheckCommand_Run_StaleWaiver_RecordOnlyUnlessGivenToCheck**: A recorded waiver that matches no finding is only named
as not applied and the check passes; the decoration of the run makes it the warning SBM7312, which is a finding and
fails the default gate but not `--fail-on error`. This scenario is tested by the test of the same name.

**CheckCommand_Run_ExpiredWaiver_RecordOnlyUnlessGivenToCheck**: An expired recorded waiver returns no SBM7313 and the
finding stays; the decoration of the run makes it expired, so the finding returns and SBM7313 is added, judged by the
creation time of the SBOM and not the time of the check. This scenario is tested by the test of the same name.

**CheckCommand_Run_ConformantSbom_NoFindingsExitsZero**: The conformant sample is checked with the three profiles named
in two ways (repeated, and separated by `;`); the output holds `No findings.`, the exit code is 0 and nothing is written
to standard error. This scenario is tested by `CheckCommand_Run_ConformantSbom_NoFindingsExitsZero`.

**CheckCommand_Run_DeficientSbom_PrintsFindingsWithClausesAndExitsOne**: The deficient sample is checked with the
default profile; the output holds `warning SBM7201:` with its clause, `warning SBM7203:` and the summary, standard error
holds `Check failed:`, and the exit code is 1. This scenario is tested by
`CheckCommand_Run_DeficientSbom_PrintsFindingsWithClausesAndExitsOne`.

**CheckCommand_Run_Default_PrintsSkippedInfoAndNoFindings**: A CycloneDX document whose only defects are on a component
with `scope: excluded` is checked with the NTIA profile; the output has `info SBM7307:` with `1 skipped
(Analyzer.One)` and `No findings.`, there is no warning, standard error is empty, and the exit code is 0. This scenario
is tested by the test of the same name.

**CheckCommand_Run_IncludeExcludedFlag_EvaluatesBuildOnlyComponents**: The same document with `--include-excluded` and
`--report` prints `warning SBM7001:` naming `Analyzer.One`, no SBM7307, `1 finding(s): 0 error(s), 1 warning(s).` and
`Check failed:` on standard error, exits with 1, and the report says `Components that do not ship: evaluated`. This
scenario is tested by the test of the same name.

**CheckCommand_Run_SpdxBuildToolOf_SkippedByDefaultEvaluatedWithFlag**: An SPDX 2.3 document with a `BUILD_TOOL_OF`
analyzer is skipped by default (`info SBM7307:`, no SBM7001) and reported with the flag. This scenario is tested by the
test of the same name.

**CheckCommand_Run_SkippedInfoWithWarnings_SummaryCountsWarningsOnly**: With warnings and the skipped information, the
information is one line of its own and the summary counts the warning lines only. This scenario is tested by the test
of the same name.

**CheckCommand_Run_UpstreamWarnings_DoNotFailDefaultFailOnWarning**: A document whose only gap is a component that an
upstream SBOM alone describes (it records the detector `embedded-sbom` and its source SBOM) is checked with the NTIA
profile, by default, with `--fail-on warning`, with `--fail-on error` and with `--upstream-conformance warn`: the output
has `warning SBM7308:` naming the component and `upstream: pkg:nuget/Dep.One@2.0.0 _manifest/cyclonedx/bom.cdx.json`, no
SBM7001, and `No findings. 1 upstream data-quality warning(s) (SBM7308) do not fail the check.`; standard error is empty
and the exit code is 0. This scenario is tested by the test of the same name.

**CheckCommand_Run_UpstreamErrorAndIgnore_FailAndPassAsConfigured**: The same document with `--upstream-conformance
error` prints `error SBM7309:` and `1 finding(s): 1 error(s), 0 warning(s).`, writes `Check failed:` and exits with 1;
with `ignore` it prints `info SBM7310:` and no SBM7308 and exits with 0. This scenario is tested by the test of the same
name.

**CheckCommand_Run_FirstPartyGapNextToUpstream_Fails**: The document also holds a component without a supplier that no
upstream SBOM describes; with `warn` and with `ignore` the output has `warning SBM7001:` naming only that component, the
summary counts one warning, and the exit code is 1. This scenario is tested by the test of the same name.

**CheckCommand_Run_UpstreamConformanceInvalidValue_ExitsOneWithMessage**: `--upstream-conformance maybe` exits with 1
and says that the value must be warn, error or ignore. This scenario is tested by the test of the same name.

**CheckCommand_BuildReport_OnlyInformation_NoFindingsAndInformationRow**: The report of a check whose only finding is
the SBM7307 information says `No findings.` and then lists the information row. This scenario is tested by the test of
the same name.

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
