### GenerateCommand

#### Verification Approach

`GenerateCommand` is verified with unit tests defined in `GenerateCommandTests.cs` and, for the embedding, the report
files and the legacy identity, in `GenerateCommandEmbedTests.cs`. Each test creates a silent
`Context` that logs to a file, runs `GenerateCommand.Run` on it and reads the log, which holds everything the
context wrote, errors included. No mocking is applied: the tests use the real SbomMarkCore library on a small
package fixture that they write to a temporary folder.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- One file per requested format is written, named after the package, in an output folder that is created.
- The same inputs and time stamp give byte-identical files.
- A bad option value is an `ArgumentException` with a descriptive message.
- A diagnostic of the generator is reported with its severity and code, and an error leaves exit code 1 and no
  file.
- A decoration file given with `--decoration` and `--variable` is applied to both SBOMs, and an invalid decoration is
  reported with its code and position and writes nothing.
- `--upstream-conformance` reaches the generator: the default and `warn` print the upstream finding as
  `warning SBM7308:` and exit with 0, `error` prints `error SBM7309:` and exits with 1, `ignore` prints `info SBM7310:`,
  and another value is an `ArgumentException` (decision D69; the tests pass `--verbose`, which prints each finding).
- By default one summary line is printed for each profile and the warnings and the information of the conformance
  evaluation are not, an error finding is always printed, and the exit code of a run with findings is 0 with and
  without `--verbose`; `--conformance-report` writes a deterministic JSON report that the embedded schema accepts and
  whose folder is created, the path being used as it is; `--conformance-fail-on warning|error` fails with SBM7311 and
  exit code 1 after the report is written and leaves the SBOMs; an unknown gate value, a blank report file and a report
  or a gate with `--conformance none` are argument errors (decision D80).
- `--embed` adds the SBOMs, and with `--embed-notices` the notices, to the package; a signed package is refused with
  SBM5007 and left as it was, with no sidecar file; sidecar files are byte copies of the embedded SBOMs.
- The report and notices files are written with LF line endings and no byte order mark, at the depths that the options
  give, with the report defaults of the report command; a legacy identity that differs from the nuspec is SBM5003.
- An MSI is described through its administrative image, or, when none can be made and a fallback folder is given,
  through that folder with the label of fallback evidence; the payload that is bound into an installer is labeled as
  such; the options that do not fit are rejected.
- `--detector` names the standard detectors or fails with SBM3024 and no file, and with a folder it is ignored: the
  SBOMs are written and the warning SBM3028 is printed (decision D31).
- `--subject-license`, `--subject-purl` and `--subject-url` give the subject of a folder or an installer its license,
  package URL and home page: the SBOM passes `check --profile ntia-2021` with no finding and no decoration file; an
  invalid value is SBM3051 with exit code 1 and no file; with `--nupkg` the options are rejected (decision D74). Several
  target frameworks of one assets file are read in the list form and in the repeated form.
- `--exclude-package` and `--exclude-implicit-packages` reach the generator: a build-only package that is named (in any
  letter case, repeated) or that the restore data marks as added by the SDK is not in the written SBOM, and nothing is
  left out without them (decision D75).
- A real installer that the test writes with the Windows Installer API is described through its administrative image,
  and the SBOMs carry the hash of the installed bytes (Windows only).
- A run without a waiver prints the summary line that it always did; a waived finding is counted as `waived`, is
  printed with `--verbose`, is listed in the JSON report under `waivedFindings` with the documented members, never
  fails `--conformance-fail-on`, while a stale and an expired waiver are warnings that do; the report is valid against
  the embedded schema and is the same bytes on every run, and it has the member `recordedWaivers` (always empty for a
  generation, whose recorded waivers are all applied) (decision D82).
- `--waive` waives by package id, by package URL, by `subject` and by the id of a decoration component, with every
  value percent-encoded, and is recorded in both written SBOMs; an invalid or malformed value, an ambiguous name or
  package URL and a duplicate are errors before any file is written. The parsing of `--waive`, `--decoration` and
  the variables is the code that `check` shares (`CommandOptions`).

#### Test Scenarios

**GenerateCommand_Run_NoWaiver_SummaryLineUnchanged**: A run without a waiver prints the summary line of earlier
versions. This scenario is tested by the test of the same name (in `Commands/GenerateCommandWaiverTests.cs`).

**GenerateCommand_Run_WaivedFinding_SummaryCountsWaivedAndVerbosePrintsTheWaivedLine**: A waived finding is not counted,
the summary says `No findings, 1 waived.` with the hint, and `--verbose` prints the waived line before the summary. This
scenario is tested by the test of the same name.

**GenerateCommand_Run_ConformanceFailOnWarning_IgnoresWaivedAndCountsStaleAndExpired**: With `--conformance-fail-on
warning`, a waived finding does not fail the run, the same run without the waiver does, and a stale and an expired
waiver are warnings that do. This scenario is tested by the test of the same name.

**GenerateCommand_Run_WaivedFinding_ReportHasWaivedMembersAndIsDeterministic** and
**GenerateCommand_Run_WaiverWithoutOptionalKeys_ReportHasNullMembers**: The report lists the waived finding under
`waivedFindings` and not under `findings`, with the members in the documented order, counts it in `waived` and
`summary.waived`, is valid against the embedded schema and has the same bytes on every run; a waiver without a reviewer
and an expiry has null members, and a run without waivers has empty waived members. These scenarios are tested by the
tests of the same names.

**GenerateCommand_Run_InvalidWaiver_ErrorWithCodeAndNoOutput**: An invalid waiver in a decoration is an error with its
code and exit code 1 and no file is written. This scenario is tested by the test of the same name.

**GenerateCommand_Run_WaiveOption_WaivesByPackageIdAndRecordsInBothFormats** and
**GenerateCommand_Run_WaiveOptionComponentForms_ResolveTheComponent** and
**GenerateCommand_Run_WaiveOptionDecorationId_WaivesTheDecorationComponent**: `--waive` with a package id, a package
URL, `subject` or the id of a decoration component waives the finding; a reason that holds `;`, `&`, `=` and `%` reaches
the waived line unchanged, and the waiver is recorded in both written SBOMs. These scenarios are tested by the tests of
the same names.

**GenerateCommand_Run_WaiveOptionInvalid_ErrorWithCodeAndNoOutput**,
**GenerateCommand_Run_WaiveOptionAmbiguousOrDuplicate_PurlResolvesAndDuplicateFails** and
**GenerateCommand_Run_WaiveOptionMalformed_FailsWithArgumentError**: An invalid value is an error with its code and
nothing is written; a package id of two versions is waived by a package URL, and the same rule and component twice with
different reasons is SBM4006; a part that is empty, unknown or repeated is an argument error. These scenarios are tested
by the tests of the same names.

**ConformanceReport_Counts_AndWaivedLine_TextOfTheOutput**: The text of the counts, with and without waived findings and
recorded waivers that were not applied, each part only when it is not zero. This scenario is tested by the test of the
same name.

**GenerateCommand_Run_UpstreamConformance_FollowsTheSetting**: `generate` is run on the fixture package whose dependency
`Fixture.Dep` embeds an SBOM that lists an npm package without a supplier, with the NTIA profile and with no option,
`warn`, `WARN`, `error` and `ignore`; the log has `warning SBM7308:` with exit code 0, `error SBM7309:` with exit code
1, or `info SBM7310:` with exit code 0, and never an `SBM7001:` line. This scenario is tested by the test of the same
name (a theory).

**GenerateCommand_Run_UpstreamConformanceInvalidValue_IsAnArgumentError**: `--upstream-conformance maybe` throws an
`ArgumentException` that says the value must be warn, error or ignore. This scenario is tested by the test of the same
name.
**GenerateCommand_Run_DecorationWithVariable_AppliedToSbom**: a decoration file that adds a bundled tool with a
`${tool-version}` variable is given with `--variable tool-version=2.5`; both written SBOMs list the tool with the
version 2.5 as a dependency of the subject. This scenario is tested by
`GenerateCommand_Run_DecorationWithVariable_AppliedToSbom`.

**GenerateCommand_Run_InvalidDecoration_ReportsErrorAndWritesNothing**: a decoration with a YAML anchor gives
`error SBM4003:` with the file and line in the log, exit code 1 and no output folder; `--variable` without
`--decoration`, and a `--variable` without `=`, throw an `ArgumentException`. This scenario is tested by
`GenerateCommand_Run_InvalidDecoration_ReportsErrorAndWritesNothing`.

**GenerateCommand_Run_FormatSpdx_WritesOnlySpdx**: `--format spdx` writes `Fixture.Lib.1.0.0.spdx.json` into a folder
that did not exist, no CycloneDX file, and a `Wrote` line for the file. This scenario is tested by
`GenerateCommand_Run_FormatSpdx_WritesOnlySpdx`.

**GenerateCommand_Run_FixedTimestamp_WritesIdenticalFiles**: the command runs twice with the same inputs and a fixed
time stamp; both formats are byte-identical. This scenario is tested by
`GenerateCommand_Run_FixedTimestamp_WritesIdenticalFiles`.

**GenerateCommand_Run_AssetsWithoutTfm_ReportsErrorAndWritesNothing**: an assets value without `tfm=` is passed on;
the log has `error SBM3002:`, the exit code is 1 and the output folder was not created. This scenario is tested by
`GenerateCommand_Run_AssetsWithoutTfm_ReportsErrorAndWritesNothing`.

**GenerateCommand_Run_MissingPackage_ReportsErrorAndExitsOne**: a package path that does not exist gives an error
diagnostic with an SBM code, exit code 1 and no output folder. This scenario is tested by
`GenerateCommand_Run_MissingPackage_ReportsErrorAndExitsOne`.

**GenerateCommand_Run_PackageWithoutLicense_ReportsWarningAndSucceeds**: a package without a declared license gives
`warning SBM3010:` in the log, exit code 0 and the written SBOM. This scenario is tested by
`GenerateCommand_Run_PackageWithoutLicense_ReportsWarningAndSucceeds`.

**GenerateCommand_Run_MissingNupkgOption_ThrowsArgumentException**: `generate` without `--nupkg` throws an
`ArgumentException` that says `generate requires --nupkg <file>`. This scenario is tested by
`GenerateCommand_Run_MissingNupkgOption_ThrowsArgumentException`.

**GenerateCommand_Run_InvalidOptionValue_ThrowsArgumentException**: an invalid `--format`, an invalid
`--build-dependencies`, an `--assets` part that is neither `tfm=` nor `rid=`, and an empty `--assets` path each
throw an `ArgumentException` that names the option. This scenario is tested by
`GenerateCommand_Run_InvalidOptionValue_ThrowsArgumentException`.

**GenerateCommand_Run_EmbedNoticesWithoutEmbed_ThrowsArgumentException**: `--embed-notices` without `--embed` throws an
`ArgumentException` that says `--embed-notices requires --embed`. This scenario is tested by
`GenerateCommand_Run_EmbedNoticesWithoutEmbed_ThrowsArgumentException`.

**GenerateCommand_Run_InvalidReportOption_ThrowsArgumentException**: an invalid `--notices-depth`, `--report-group` or
`--report-dependencies` throws an `ArgumentException` that names the option. This scenario is tested by
`GenerateCommand_Run_InvalidReportOption_ThrowsArgumentException`.

**GenerateCommand_Run_Embed_AddsSbomsToPackage**: `--embed` adds both SBOMs to the package, the log has the
`Embedded the SBOMs into` line, the embedded CycloneDX document loads, and no other file is written. This scenario is
tested by `GenerateCommand_Run_Embed_AddsSbomsToPackage`.

**GenerateCommand_Run_EmbedWithOutput_SidecarsEqualEmbeddedSboms**: with `--output`, the sidecar files are
byte-identical to the embedded entries. This scenario is tested by
`GenerateCommand_Run_EmbedWithOutput_SidecarsEqualEmbeddedSboms`.

**GenerateCommand_Run_EmbedWithFormat_EmbedsOnlyThatFormat**: `--format cyclonedx` embeds only the CycloneDX SBOM. This
scenario is tested by `GenerateCommand_Run_EmbedWithFormat_EmbedsOnlyThatFormat`.

**GenerateCommand_Run_EmbedNotices_AddsNoticesEntry**: `--embed-notices` adds the notices entry, which starts with a
level-1 title. This scenario is tested by `GenerateCommand_Run_EmbedNotices_AddsNoticesEntry`.

**GenerateCommand_Run_EmbedNoticesWithTextFiles_NoticesAndReportCarryTheLicenseText**: A package with an RTF license
file and a copyright file is generated with `--decoration` (a component with `license-text-file`, `copyright-file` and
`copyright-pattern`), `--embed` and `--embed-notices`, and `report --notices` is run on the package. The embedded
notices entry and the report have the text of the RTF file (with its Unicode escape converted) and no link in place of
the text, and the embedded CycloneDX SBOM has the copyright line of the shipped file. This scenario is tested by the
test of the same name (decision D77).

**GenerateCommand_Run_EmbedNotices_ExceptionTextInEmbeddedNotices**: A package with a native file is generated with a
decoration that declares the component `Apache-2.0 WITH LLVM-exception` (GitHub issue #98), `--embed` and
`--embed-notices`; the embedded notices entry has the subsections `### Apache-2.0` and `### LLVM-exception`, the text of
the exception and `Used by: Native.`. This scenario is tested by the test of the same name.

**GenerateCommand_Run_EmbedIntoSignedPackage_ReportsSbm5007AndWritesNothing**: a package with a signature entry gives
`error SBM5007:`, exit code 1, an unchanged package and no sidecar folder. This scenario is tested by
`GenerateCommand_Run_EmbedIntoSignedPackage_ReportsSbm5007AndWritesNothing`.

**GenerateCommand_Run_ReportAndNoticesFiles_WritesDocuments**: `--report-file` and `--notices-file` write the documents
into folders that did not exist, with LF line endings, no byte order mark and the depths of `--depth` and
`--notices-depth`. This scenario is tested by `GenerateCommand_Run_ReportAndNoticesFiles_WritesDocuments`.

**GenerateCommand_Run_NoticesFile_ExceptionTextUnderItsOwnHeading**: A folder with a native file is generated with the
decoration of the issue (`Apache-2.0 WITH LLVM-exception`) and `--notices-file`; the file has the subsections
`### Apache-2.0` and `### LLVM-exception`, the text of the exception and `Used by: Native.`. This scenario is tested by
the test of the same name.

**GenerateCommand_Run_ReportFileDefaults_ListsDirectDependenciesOnly**: the default report lists the direct dependency
and not the transitive one. This scenario is tested by
`GenerateCommand_Run_ReportFileDefaults_ListsDirectDependenciesOnly`.

**GenerateCommand_Run_ExpectedIdentityDiffers_ReportsWarningSbm5003**: a legacy name and version that differ from the
nuspec give `warning SBM5003:` naming the nuspec version, with exit code 0. This scenario is tested by
`GenerateCommand_Run_ExpectedIdentityDiffers_ReportsWarningSbm5003`.

**GenerateCommand_Run_Folder_WritesSbomsOfDepsFile**: Defined in `GenerateCommandFolderTests.cs`. `--folder` with a
subject name and version writes `MyApp.1.2.3.cdx.json` and `MyApp.1.2.3.spdx.json`, whose subject and component come
from the folder and its deps file. This scenario is tested by `GenerateCommand_Run_Folder_WritesSbomsOfDepsFile`.

**GenerateCommand_Run_FolderOptionMisuse_Rejected**: `--nupkg` with `--folder`, no input, a folder without a subject
version, `--embed`, `--embed-notices` or `--expected-name` with a folder, and `--subject-name` with a package are each
an `ArgumentException` with the reason. This scenario is tested by `GenerateCommand_Run_FolderOptionMisuse_Rejected`.

**GenerateCommand_Run_FolderWithAssets_AddsRestoreGraph**: `--assets` (without `tfm=`), `--package-folder` and
`--build-dependencies` with a folder: the packages of the deps file and of the assets file of the fixture package are
components, the license comes from the package folder, and with `exclude` the build-only package is left out with
SBM3013. This scenario is tested by the test of the same name.

**GenerateCommand_Run_FolderWithMissingAssets_ErrorSbm3001**: An assets file that does not exist gives SBM3001, exit
code 1 and no output folder. This scenario is tested by the test of the same name.

**GenerateCommand_Run_FolderAssetsSeveralFrameworks_BothTargetsRead**: The fixture's assets file gets a second target,
`net8.0`, with a package that the `net10.0` target lacks. `--assets "<file>;tfm=net8.0,net10.0"` (list form) and two
`--assets` options with one framework each (repeated form) give the packages of both targets in the SBOM of a wrapper
folder, with no SBM3002; one framework gives that target only. This scenario is tested by the test of the same name
(decision D74).

**GenerateCommand_Run_FrameworkOption_WritesSameFilesAsTfmPart**: The fixture package is generated with
`--assets "<file>;tfm=net10.0"` and with `--assets <file> --framework net10.0`; both exit with 0 and write
byte-identical CycloneDX and SPDX files. `--assets "<file>;bundled" --framework net10.0` is accepted, so the part that
has no separate option still works beside the option. This scenario is tested by the test of the same name (decision
D78).

**GenerateCommand_Run_FrameworkList_ReadsEveryTarget**: Defined in `GenerateCommandAssetsTests.cs`. The assets file gets
the second target `net8.0` as in the folder scenario above, and the wrapper folder is generated with
`--framework net8.0,net10.0`, `--framework "net8.0;net10.0"` and the same list with blanks around the values; each call
exits with 0, has no SBM3002 and lists the packages of both targets. This scenario is tested by the test of the same
name.

**GenerateCommand_Run_FrameworkRepeatedAndSeveralAssets_AppliesToEveryValue**: The same two-target assets file is named
in two `--assets` options without `tfm=`, with `--framework net8.0 --framework net10.0`. The call exits with 0 and has
no SBM3002 (each value alone would be ambiguous), so the frameworks apply to every value, and the packages of both
targets are listed. This scenario is tested by the test of the same name.

**GenerateCommand_Run_RuntimeOption_ChoosesRuntimeTargetLikeRidPart**: The assets file gets the runtime target
`net10.0/win-x64` with a package that only that target has. `--framework net10.0 --runtime win-x64` writes the bytes
that `;tfm=net10.0;rid=win-x64` writes and lists the runtime package; the call with `tfm=net10.0` alone does not list
it. This scenario is tested by the test of the same name.

**GenerateCommand_Run_SeparateOptionsWithCombinedParts_ThrowsArgumentException**: `--framework` with `;tfm=`,
`--runtime` with `;rid=`, `--framework` with `;rid=`, `--runtime` with `;tfm=` and `--framework` with an empty `;tfm=`
part each throw an `ArgumentException` with the message
`--framework and --runtime cannot be combined with the tfm= and rid= parts of --assets; use one form`.
**GenerateCommand_Run_SeparateOptionWithOneCombinedValueOfSeveral_ThrowsArgumentException**: one such value among
several is enough. These scenarios are tested by the tests of the same names.

**GenerateCommand_Run_SeparateOptionWithoutAssets_ThrowsArgumentException**: `--framework` or `--runtime` without
`--assets` throws an `ArgumentException` that says `{option} requires --assets <file>`. This scenario is tested by the
test of the same name.

**GenerateCommand_Run_InvalidSeparateOptions_ThrowsArgumentException**: a second `--runtime`, a `--framework` list with
an empty element, a blank `--framework` and a blank `--runtime` each throw an `ArgumentException` that names the option.
This scenario is tested by the test of the same name.

**GenerateCommand_Run_OutputNameFields_WritesNamedFilesWithDefaultBytes**: Defined in
`GenerateCommandOutputNameTests.cs`. The fixture package is generated with the default names and with
`--output-name "{subject}-{version}.{format}"`; the second folder holds exactly `Fixture.Lib-1.0.0.cdx.json` and
`Fixture.Lib-1.0.0.spdx.json`, byte-identical to the default files, and the log has a `Wrote` line with the path. This
scenario is tested by the test of the same name (decision D79).

**GenerateCommand_Run_OutputNameRuntimeField_UsesRuntimeOptionOrRidPart**: The wrapper folder with an assets file that
has the runtime target `net10.0/win-x64` is generated with `--runtime win-x64` and with a `rid=win-x64` part, and the
patterns `{Subject}_{VERSION}_{rid}.{format}` (the field names are not case sensitive) and `{rid}.{format}` with
`--format spdx`. The files are `DotnetToolWrapper_1.0.0_win-x64.cdx.json` and `.spdx.json`, and `win-x64.spdx.json`.
This scenario is tested by the test of the same name.

**GenerateCommand_Run_OutputNameLiteral_WritesThatFileForOneFormat**: `--format cyclonedx --output-name bom.json` and
`--format SPDX --output-name release.spdx` each write that one file, which loads as the format that was asked for. This
scenario is tested by the test of the same name.

**GenerateCommand_Run_OutputNameLiteralWithBothFormats_ThrowsBeforeAnyWork**: `--output-name bom.json` with the default
format `all` throws an `ArgumentException` that says
`--output-name without {format} names one file; give --format cyclonedx or --format spdx, or put {format} in the name`,
although the package does not exist, and the output folder is not created. This scenario is tested by the test of the
same name.

**GenerateCommand_Run_OutputNameInvalidPattern_ThrowsArgumentException**: Each pattern throws an `ArgumentException`
that starts with `--output-name '{pattern}'` and names the problem, and the output folder is not created: an empty and a
blank name (`is empty`), an unknown field (`{size}`), a `{` without a `}`, a `}` without a `{`, `../x.json`,
`sub/{subject}.json`, `sub\{subject}.json`, `{subject}\x.json` and `a/../b.json` (`has a path separator`, for both
separators on every platform), `..` and `.` (`is not a file name`) and `/x.json` (`is a rooted path`). This scenario is
tested by the test of the same name.

**GenerateCommand_Run_OutputNameWithDotsInName_WritesOneFileOfTheFolder**: `a..b.json`, `..a.json`,
`{subject}..{format}` and `.hidden` are file names: each is written as one file of the output folder, the only entry.
This scenario is tested by the test of the same name.

**GenerateCommand_Run_OutputNameDrivePath_ThrowsArgumentException**: `C:\x.json` is rejected on every platform: it is
rooted on Windows and has a separator everywhere. This scenario is tested by the test of the same name.

**GenerateCommand_Run_OutputNameRuntimeFieldWithoutRuntime_ThrowsArgumentException**: `{rid}` with an assets file that
names no runtime identifier throws `--output-name uses {rid} but no runtime identifier is known; give --runtime`. This
scenario is tested by the test of the same name.

**GenerateCommand_Run_OutputNameWithEmbedAndNoOutput_ThrowsArgumentException**: `--output-name` with `--embed` and no
`--output` throws an `ArgumentException` that says that `--output` is required, because no file is written. This
scenario is tested by the test of the same name.

**GenerateCommand_Run_OutputNameHostileSubject_SanitizedInsideOutputFolderOrRejected**: A folder with the subject name
`..` and the pattern `{subject}` with `--format cyclonedx` throws an `ArgumentException` that names the expansion
(`gives the file name '..', which is not a file name`) and the output folder is not created. The subject `a/b\c` gives
`a_b_c.cdx.json` and `a_b_c.spdx.json`, and the subject `../../evil` gives `.._.._evil.cdx.json` and
`.._.._evil.spdx.json` (a sanitized value with dots inside a larger name is fine): the only entries of their output
folders. This scenario is tested by the test of the same name.

**GenerateCommand_Run_OutputNameWithEmbedAndOutput_WritesNamedSidecars**: `--embed --output <folder> --output-name
"sbom-{version}.{format}"` embeds the SBOMs and writes `sbom-1.0.0.cdx.json` and `sbom-1.0.0.spdx.json` into the folder.
This scenario is tested by the test of the same name.

**GenerateCommand_OutputName_Expand_ValuesMadeIntoFileNames**: The pattern `{SUBJECT}@{Version}#{rid}.{Format}` expands
to `My_Lib_Core@1.0.0+build_#linux_x64.cdx.json` for the subject `My/Lib\Core`, the version `1.0.0+build<NUL>` and the
runtime `linux/x64` (each separator and NUL replaced by `_`, the blanks at the ends trimmed), and to
`My.Lib@1.0.0#linux-x64.spdx.json` for SPDX; the extensions are `cdx.json` and `spdx.json`. This scenario is tested by
the test of the same name.

**GenerateCommand_OutputName_Parse_NulCharacterAndMissingVersion_Rejected**: A NUL character in the pattern is rejected
like any other character that a file name cannot hold (`contains the control character U+0000`), and `{version}` for a
subject without a version throws `--output-name uses {version} but the subject has no version`. This scenario is tested
by the test of the same name.

**GenerateCommand_Run_ConformanceDefault_PrintsOneSummaryLineAndNoFindings**: Defined in
`GenerateCommandConformanceTests.cs`. The fixture package is generated with the default profile; the log has exactly one
line that starts with `Conformance `, of the form `Conformance bsi-tr-03183-2: N finding(s): 0 error(s), N warning(s).
Use --verbose or --conformance-report <file> for the findings.`, no `warning SBM7` and no `info SBM7` line, and both
SBOM files exist, with exit code 0. This scenario is tested by the test of the same name (decision D80).

**GenerateCommand_Run_ConformanceFindings_DefaultExitCodeIsUnchanged**: The same package is generated by default, with
`--verbose` and with `--conformance-fail-on none`: the findings exist (`warning SBM72` lines with `--verbose`), there is
no SBM7311, and all three runs exit with 0, as before the summary line existed. This scenario is tested by the test of
the same name.

**GenerateCommand_Run_ConformanceVerbose_PrintsEachFindingAndSummary**: With `--verbose` every finding is printed as
`warning SBM72xx:`, and the one summary line counts exactly the findings that were printed, without the hint. This
scenario is tested by the test of the same name.

**GenerateCommand_Run_SeveralProfiles_OneSummaryLineEachInOrder**: `--conformance ntia-2021,cisa-2025` with
`--conformance-report` gives the line `Conformance ntia-2021: No findings.` and then the CISA line with the hint that
names the report, and the report lists the two profiles in that order. This scenario is tested by the test of the same
name.

**GenerateCommand_Run_ErrorFinding_IsPrintedAndFailsByDefault**: A consumer whose upstream SBOM lacks a supplier, with
`--conformance ntia-2021 --upstream-conformance error`, prints each `error SBM7309:` line without `--verbose`, no
`warning SBM7` line, a summary line that counts the errors, and no SBM7311, with exit code 1. This scenario is tested by
the test of the same name.

**GenerateCommand_Run_UpstreamWarning_IsNamedApartAndNotCounted**: The same package with the default upstream setting
prints `upstream data-quality warning(s) (SBM7308) do not count.` in the summary line and exits with 0; in the report
the profile's `upstreamWarnings` equals the SBM7308 findings, its `warnings` equals the warning findings without them,
and the summary has the same upstream count. This scenario is tested by the test of the same name.

**GenerateCommand_Run_ConformanceNone_PrintsNoConformanceLine**: `--conformance none --verbose --conformance-fail-on
none` prints no `Conformance ` line and no SBM7xxx code, with exit code 0. This scenario is tested by the test of the
same name.

**GenerateCommand_Run_FailOnWarning_FailsWithSbm7311AfterWritingReport**: `--conformance-fail-on Warning` (the value is
not case sensitive) with a report exits with 1 and prints `error SBM7311: Conformance failed: N finding(s) at or above
warning.` with a positive N; the report exists and says `summary.failed` is true and `options.failOn` is `warning`; the
SBOM files are written. This scenario is tested by the test of the same name.

**GenerateCommand_Run_FailOnError_WarningsOnly_ExitsZero** and
**GenerateCommand_Run_FailOnError_ErrorFinding_FailsWithSbm7311**: `--conformance-fail-on error` on warnings alone exits
with 0, prints no SBM7311 and leaves `summary.failed` false in the report; on an error finding (SBM7309) it prints the
error of the finding and `error SBM7311: Conformance failed: N finding(s) at or above error.` with N equal to the number
of SBM7309 lines, and exits with 1. These scenarios are tested by the tests of the same names.

**GenerateCommand_Run_ConformanceReport_IsDeterministicWithDocumentedMembers**: A package with a build-only analyzer is
generated twice with a report in a folder that does not exist; the folder is created, the log has `Wrote {path}`, the
two reports are byte-identical, do not start with a byte order mark, have no CR and end with a line feed. The members of
the report, of `options`, of a profile and of a finding are those of the user guide in that order, the schema name is
`sbommark-conformance-report/1`, the tool version is `Program.Version`, the subject is `Fixture.Lib` 1.0.0, the profile
result is `fail`, the clause of a finding starts with `BSI TR-03183-2 v2.1.0`, and the only note is SBM7307 (`info`,
with a null clause). This scenario is tested by the test of the same name.

**ConformanceReport_Schema_AcceptsGeneratedReportsAndRejectsInvalidOnes**: The embedded JSON Schema
`sbommark-conformance-report-1.schema.json` (loaded with NJsonSchema, a test-only dependency) accepts the report of a
failed gate with a note, and the report of two profiles with SBM7309 errors from an upstream SBOM; it rejects the same
report with a member that the schema does not know, with the schema name `/2` and with the severity `fatal`. This
scenario is tested by the test of the same name.

**GenerateCommand_Run_InvalidConformanceOutputOptions_ThrowBeforeAnyWork**: With a package that does not exist,
`--conformance none` with `--conformance-report`, and with `--conformance-fail-on warning`, an unknown gate value
(`fatal`) and a blank report file each throw an `ArgumentException` with the message
`--conformance-report requires a conformance profile, but --conformance none evaluates none`, the same for
`--conformance-fail-on`, `--conformance-fail-on must be none, warning or error, not 'fatal'` and
`--conformance-report requires a file name`; no report and no output folder is created. This scenario is tested by the
test of the same name.

**GenerateCommand_Run_ReportPath_IsUsedAsItIs**: A report path with a dot segment, a parent segment and the name
`r..json` is written where the operating system resolves the path, with exit code 0: no decision depends on the text of
the path. This scenario is tested by the test of the same name.

**GenerateCommand_Run_FolderSubjectOptions_WritesCompleteSubject**: Defined in `GenerateCommandFolderTests.cs`. The
folder of a tool wrapper (the wrapper assembly, a bundled `pandoc.exe` and its runtime configuration, with no deps file;
invented names) is generated with `--subject-license MIT`,
`--subject-purl pkg:github/demaconsulting/dotnettoolwrapper@1.0.0` and
`--subject-url https://github.com/demaconsulting/DotnetToolWrapper`, with no decoration. The log has no SBM3010; both
documents give the subject the license and the package URL, and the CycloneDX document holds the home page. This
scenario is tested by the test of the same name (decision D74).

**GenerateCommand_Run_FolderSubjectOptions_PassNtia2021WithoutFindings**: The same folder with the restore graph of the
fixture and `--conformance ntia-2021` gives no SBM70xx line and no SBM3010 on generation, and
`check --profile ntia-2021` over each written file exits with 0 and prints `No findings.` This scenario is the
acceptance of the issue and is tested by the test of the same name.

**GenerateCommand_Run_FolderInvalidSubjectOption_ErrorSbm3051**: `--subject-license Not-A-License`, `--subject-purl`
without the `pkg:` scheme and `--subject-url` without a scheme each give `error SBM3051:` that names the option, exit
code 1 and no output folder. This scenario is tested by the test of the same name.

**GenerateCommand_Run_NupkgWithSubjectOptions_Rejected**: `--subject-license`, `--subject-purl` and `--subject-url`
with `--nupkg` are each an `ArgumentException` that says that the option applies only with `--folder` or `--msi`. This
scenario is tested by the test of the same name.

**GenerateCommand_Run_FolderWithSingleFileBundle_InformsSbm3043**: A folder that holds only a host with the bundle
marker gives SBM3043 that names the executable; with `--assets` the information is gone and the packages of the file are
listed. This scenario is tested by the test of the same name.

**GenerateCommand_Run_MsiWithAssets_AddsRestoreGraph**: `--msi` with a fallback folder, `--assets` and
`--package-folder` describes the folder with the packages of its deps file and of the assets file, still labeled as
fallback evidence. This scenario is tested by the test of the same name.

**GenerateCommand_Run_MsiSubjectOptions_Accepted**: `--msi` with a fallback folder and the three subject options gives
SBM3022 and no SBM3010, and the SBOM of the installer has the license and the package URL of the options. This scenario
is tested by the test of the same name (decision D74).

**GenerateCommand_Run_MsiAdministrativeImageWithAssets_ListsRestoreGraph**: On Windows, the administrative image of the
installer of the test (which holds no deps file) and `--assets` give the packages of the file as components with the
license of their package folder; on another operating system the test is skipped. This scenario is tested by the test of
the same name.

**GenerateCommand_Run_MissingFolder_ErrorSbm3007**: A folder that does not exist gives SBM3007, exit code 1 and no
output folder. This scenario is tested by `GenerateCommand_Run_MissingFolder_ErrorSbm3007`.

**GenerateCommand_Run_PackageFolderOptions_TrustOnlyConfiguredFolders**: without `--package-folder` the package folder
of the assets file is refused (`SBM3021`, then `SBM3003`); with `--package-folder`, or with
`--trust-assets-package-folders`, the packages are found and neither code is printed. This scenario is tested by
`GenerateCommand_Run_PackageFolderOptions_TrustOnlyConfiguredFolders`.

**GenerateCommand_Run_AssetsBundledAndPublishedProjectVersion_ReachesGenerator**: `--assets <file>;tfm=net10.0;bundled`
and `--published-project Some.Project=1.2.3` are accepted by the parser, the generator runs and writes the files. This
scenario is tested by `GenerateCommand_Run_AssetsBundledAndPublishedProjectVersion_ReachesGenerator`.

**GenerateCommand_Run_AssemblyName_OwnBinaryNotReported**: a package whose binary is named `Custom.Name.dll` gives
`SBM3016` without `--assembly-name Custom.Name` and not with it. This scenario is tested by
`GenerateCommand_Run_AssemblyName_OwnBinaryNotReported`.

**GenerateCommand_Run_MsiPayload_LabelsPayloadEvidence**: Defined in `GenerateCommandMsiTests.cs`. `--folder` with
`--msi-payload` gives the message SBM3023 and a document that says that the payload is bound into the installer, with
a serial number that differs from that of the same folder without the flag. This scenario is tested by
`GenerateCommand_Run_MsiPayload_LabelsPayloadEvidence`.

**GenerateCommand_Run_MsiUnreadable_UsesFallbackFolder**: A file that is not an installer cannot be extracted on any
operating system, so with `--fallback-folder` the command describes that folder, prints the reason, reports SBM3022,
names the evidence in both documents and writes `Setup.cdx.json` and `Setup.spdx.json`, named after the MSI. This
scenario is tested by `GenerateCommand_Run_MsiUnreadable_UsesFallbackFolder`.

**GenerateCommand_Run_MsiUnreadableWithoutFallback_Fails**: The same file without a fallback folder gives an error that
names the MSI, exit code 1 and no output folder. This scenario is tested by
`GenerateCommand_Run_MsiUnreadableWithoutFallback_Fails`.

**GenerateCommand_Run_MsiMissing_Fails**: An MSI that does not exist is an error that names it, with exit code 1. This
scenario is tested by `GenerateCommand_Run_MsiMissing_Fails`.

**GenerateCommand_Run_MsiOptionMisuse_Rejected**: `--msi` without a subject, with `--folder`, with `--embed`, a
`--fallback-folder` without `--msi` and `--msi-payload` without `--folder` are each an `ArgumentException` with the
reason. This scenario is tested by `GenerateCommand_Run_MsiOptionMisuse_Rejected`.

The administrative image of a real MSI is made by `msiexec /a`, which only a Windows host can run; it is verified
against a built installer by the package tests of the MSBuild extension, which compare the SBOMs with an independent
administrative install (see *SbomMarkMsbuild Verification*).

**GenerateCommand_Run_MsiAdministrativeImage_HashesInstalledBytes**: On Windows, the test writes a small uncompressed
installer with one file through the Windows Installer API (no WiX, no user interface), and `generate --msi` runs
`msiexec /a` on it; the command exits with 0 without the fallback message, both SBOMs are named after the installer and
list `payload.txt` with the SHA-256 of the bytes that the installer installs, and carry no fallback label. On another
operating system the test is skipped. This scenario is tested by
`GenerateCommand_Run_MsiAdministrativeImage_HashesInstalledBytes`.

**GenerateCommand_Run_DetectorStandard_SameFilesAsDefault**: The standard detector, named twice in two letter cases,
writes the same two files as a call without the option. This scenario is tested by
`GenerateCommand_Run_DetectorStandard_SameFilesAsDefault`.

**GenerateCommand_Run_NoAssetsFile_DependenciesFromNuspec**: The fixture package is generated without `--assets`: the
exit code is 0, the log holds `SBM3034` and no `SBM3001`, and the CycloneDX file lists the dependency that the nuspec
declares with the provenance `nuspec`. This scenario is tested by
`GenerateCommand_Run_NoAssetsFile_DependenciesFromNuspec`.

**GenerateCommand_Run_RestoreGraphNamedWithoutAssets_ReportsSbm3001**: `--detector project-assets` without `--assets` is
reported as `error SBM3001:`, the exit code is 1 and the output folder is not created. This scenario is tested by
`GenerateCommand_Run_RestoreGraphNamedWithoutAssets_ReportsSbm3001`.

**GenerateCommand_Run_DetectorUnknown_ReportsSbm3024AndWritesNothing**: A detector name that the tool does not have is
reported as `error SBM3024:`, the exit code is 1 and the output folder is not created. This scenario is tested by
`GenerateCommand_Run_DetectorUnknown_ReportsSbm3024AndWritesNothing`.

**GenerateCommand_Run_FolderWithDetector_WritesSbomsAndWarnsSbm3028**: `--detector project-assets` with `--folder` exits
with 0, prints `warning SBM3028:`, and writes both SBOMs with the packages of the deps file. This scenario is tested by
`GenerateCommand_Run_FolderWithDetector_WritesSbomsAndWarnsSbm3028`.

**GenerateCommand_Run_MsiWithDetector_WritesSbomsAndWarnsSbm3028**: `--detector embedded-sbom` with `--msi` (a file that
is not an installer, with a fallback folder, so that the scenario runs on every operating system) exits with 0, prints
`warning SBM3028:` and writes both SBOMs named after the installer. This scenario is tested by
`GenerateCommand_Run_MsiWithDetector_WritesSbomsAndWarnsSbm3028`.

**GenerateCommand_Run_NupkgWithPackagesConfig_WritesSbomsOfListedPackages**: `--nupkg` with `--packages-config` and no
`--assets` exits with 0; the SBOMs list the package of the file at its version and the headers package that its nuspec
depends on (found in the `packages` folder beside the file, laid out as `nuget install -x` leaves it), SPDX writes
`STATIC_LINK` and CycloneDX the property `sbommark:linkage`. This scenario is tested by the test of the same name.

**GenerateCommand_Run_FolderWithPackagesConfig_WritesSbomsOfListedPackages** and
**GenerateCommand_Run_PackagesDirWithoutConfig_Rejected**: `--folder`, also with `--msi-payload`, takes
`--packages-config` and `--packages-dir`, the log names the packages folder that was read (SBM3040) and the SBOMs list
the packages of the file and of the deps file; `--packages-dir` without `--packages-config` is an `ArgumentException`.
These scenarios are tested by the tests of the same names.

**GenerateCommand_Run_InputSbomAndSharedToolchain_WritesMergedSboms**: `--folder` with `--input-sbom` (the default
role), two `--decoration` files, a `--variable-file` capture and a `--variable` that wins over it exits with 0; the
CycloneDX SBOM holds the vendor bundle and its RTOS, the compiler at the version of the capture and NuGet at the version
of the option, and SPDX writes `BUILD_TOOL_OF`. This scenario is tested by the test of the same name.

**GenerateCommand_Run_InputSbomRoles_ReachTheGenerator**, **GenerateCommand_Run_InputOptionMisuse_Rejected** and
**GenerateCommand_Run_InvalidVariableFileAndDuplicateId_ReportCodes**: The role `static-link` gives `STATIC_LINK`, a
role that is not allowed is SBM3041 with exit code 1 and no output folder; a value without a path, with an unknown part
or with a part twice, and a variable option without `--decoration`, are an `ArgumentException`; an invalid variable file
is SBM4010 and a component id of two files SBM4006, both with exit code 1 and no files. These scenarios are tested by
the tests of the same names.

**GenerateCommand_Run_ConcludeLicense_AppliedToComponent**: The fixture package is generated with
`--conclude-license "id=FIXTURE.dep&version=1.2.3&license=MIT&reason=Reviewed%20the%20license%20file."`; the exit code
is 0, there is no SBM3046 or SBM3047, the CycloneDX SBOM has the reason property and the provenance `review`, and the
SPDX package `Fixture.Dep` has `licenseConcluded` `MIT` and the reason in its license comments (the package id matches
ignoring letter case). This scenario is tested by the test of the same name (decision D54).

**GenerateCommand_Run_ConcludeLicenseEncodedReason_RoundTrips**: A reason with `;`, `&`, `=`, `%` and a line break,
encoded with `Uri.EscapeDataString`, reaches the document as `Checked a;b & c=d at 100% of the files` (the line break
is one space). This scenario is tested by the test of the same name.

**GenerateCommand_Run_ConcludeLicenseMalformed_FailsWithArgumentError**: A theory over a value with an unknown key, a
part without `=`, a repeated key, a value without any key, and an empty part (a doubled, leading or trailing `&`, or an
empty value): each throws an `ArgumentException` that names `--conclude-license`, and no output folder is created. This
scenario is tested by the test of the same name.

**GenerateCommand_Run_ExcludePackageAndExcludeImplicitPackages_ReachGenerator**: The fixture package with a build-only
analyzer is generated four ways: without the options (the analyzer is in the SBOM), with `--exclude-package` for the
analyzer in capitals and for a name that no package has (the analyzer is gone and SBM3013 is printed, no SBM3052), with
`--exclude-implicit-packages` while the restore data does not mark the analyzer (it stays), and with the flag after the
restore data marks the analyzer `autoReferenced` (it is gone, and `Fixture.Dep` stays); the default run on the marked
file still lists it. This scenario is tested by the test of the same name (decision D75).

**GenerateCommand_Run_ConcludeLicenseInvalidStaleUnused_ReportsCodes**: A conclusion with an invalid license and one
without a reason exit with 1, print `error SBM3048:` with both problems and write nothing; a conclusion of a version
that is not resolved and one of a package that is not in the graph exit with 0 and print `warning SBM3046:` and
`warning SBM3047:`. This scenario is tested by the test of the same name.

**GenerateCommand_Run_ConcludeLicenseRangeAndDeclared_AppliedAndRecorded**: The fixture package (`Fixture.Dep` 1.2.3
declares MIT) is generated with a conclusion whose version is `[1.0.0, 2.0.0)` and whose declared license is `mit`; the
exit code is 0, there is no SBM3046 or SBM3049, the CycloneDX component has the property
`sbommark:licenseReviewedDeclared` `MIT` and the SPDX package has the concluded `Apache-2.0` and the comment line
`sbommark:licenseReviewedDeclared=MIT`. This scenario is tested by the test of the same name (decision D55).

**GenerateCommand_Run_ConcludeLicenseDeclaredChangedOrInvalid_ReportsCodes**: A declared license of `Apache-2.0` exits
with 0 and prints `warning SBM3049:` with "declared license changed since review: was Apache-2.0, now MIT" and the SBOM
has no reason property; the range `[2.0.0, 3.0.0)` exits with 0 and prints `warning SBM3046:` that says "outside the
reviewed version range"; a declared license that is not an SPDX expression and the range `[2.0.0, 1.0.0]` exit with 1,
print both problems in `error SBM3048:` lines and write no folder. This scenario is tested by the test of the same name.

**GenerateCommand_Run_ProjectLicense_AppliedToSibling**: The fixture package whose restore data lists the project
`Fixture.Sibling` as a dependency (`withSibling`) is generated with `--project-license` for the sibling: an expression
(found by the name in another letter case) is declared and concluded `Apache-2.0` in the SPDX package while
`Fixture.Lib` keeps `MIT` and no SBM3004 is printed; a license file found through the alias is a
`LicenseRef-sbommark-Fixture.Sibling-` that is not concluded; without the option the sibling is `NOASSERTION` and
`warning SBM3004:` is printed. This scenario is tested by the test of the same name (decision D68).

**GenerateCommand_Run_ProjectLicenseMalformed_FailsWithArgumentError** and
**GenerateCommand_Run_ProjectLicenseInvalid_FailsWithArgumentError**: A theory over a value with an unknown key, a part
without a value separator, a repeated key, a bare name or an empty part is an `ArgumentException` that names
`--project-license`; a theory over a value without a name, without a license and without a file, or with both a license
and a file is rejected by the generator as an `ArgumentException` that names the project license; nothing is written.
These scenarios are tested by the tests of the same names.

**GenerateCommand_Run_ProjectLicenseDecoration_ConcludedLicenseCarried**: The sibling's decoration, variable file and
variable are percent-encoded in a folder whose name holds a semicolon. The decoration names the sibling and the
conclusion by two variables, one of which the `variable=` part overrides: the SPDX package of the sibling declares
`Apache-2.0`, concludes `Apache-2.0 AND OFL-1.1-RFN` and has the comment line
`sbommark:concludedSource=sibling-decoration`; with a `--conclude-license` of the consumer the conclusion is `ISC`
without the marker; without decoration the conclusion is the first-party `Apache-2.0`. This scenario is tested by the
test of the same name (decision D68, 0.1.6).

**GenerateCommand_Run_ProjectLicenseDecorationInvalid_FailsAndWritesNothing**: A variable without a decoration, a
variable file without a decoration, a variable without `=` and a repeated `license=` are argument errors that name
`--project-license`; a decoration file that is missing and one that is not valid YAML end the command with exit code 1
and an `error SBM40xx` that names the file, and nothing is written. This scenario is tested by the test of the same
name.
