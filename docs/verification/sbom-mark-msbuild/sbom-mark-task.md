## SbomMarkTask

### Verification Approach

The `SbomMarkTask` unit, the two tasks `SbomMarkTask` and `SbomMarkWriteSettings`, is verified with unit tests defined
in `SbomMarkTaskTests.cs` and `SbomMarkWriteSettingsTests.cs`. The tests create the tasks directly, outside an MSBuild
host, with a recording build engine (a test double for `IBuildEngine`, in `RecordingBuildEngine.cs`) that keeps the
logged messages, warnings and errors, and check the arguments, the settings file and the log. The `dotnet` host search
is verified with real files in a temporary folder and an injected environment. Running the real tool process is verified
by the package tests of the system (see *SbomMarkMsbuild Verification*).

### Test Environment

N/A - standard test environment. The test project references `Microsoft.Build.Framework` and
`Microsoft.Build.Utilities.Core` with their run-time assemblies, which an MSBuild host would otherwise provide.

### Acceptance Criteria

- All unit tests pass with zero failures.
- The tool arguments name the command, the package, the embedding, the assets bindings, the sidecar, report and notices
  options and the settings file, and are quoted for the command line only when needed.
- The arguments of an installer name the MSI or the payload folder, the fallback folder and the subject, and no
  package option; a task without exactly one input is SBM5005.
- A missing `dotnet` host, and a host without a .NET 10 or later runtime, are SBM5004 (the package stays), a host that
  cannot list its runtimes is not rejected, a tool error line without a code is SBM5005, and a failed tool without an
  error in the log is SBM5005 with its exit code.
- The settings file has one option and one value per line, changes when the epoch or any setting changes, and keeps its
  time stamp when nothing changes; each dead property that is set is SBM5011. A value that starts with `@` is escaped,
  and a value that starts with `#` or holds a line break reaches the tool on the command line.
- An entry of the decoration variables property with an empty value is not passed, so the default of the decoration
  file applies, while a variable item with an empty value is (decision D76).
- Each `SbomMarkWaive` item is one `--waive` argument with percent-encoded values (the component is the `Component`
  metadata, else the item; the reviewer and the last day are left out when empty), an item without a rule or a reason is
  passed on, a changed item changes the settings content, and a line about a waiver is a message of the build, while
  SBM7312 and SBM7313 stay warnings that `TreatWarningsAsErrors` does not promote (decision D82).

### Test Scenarios

**SbomMarkWriteSettings_BuildArguments_WaiveItems_OneEncodedArgumentEach**: Each waiver item becomes one `--waive`
argument whose values are percent-encoded, so that a reason with `;`, `&`, `=`, `%` and a line break reaches the tool
unchanged; the item is the component, the `Component` metadata wins, and the reviewer and the last day are left out
when not set. This scenario is tested by the test of the same name.

**SbomMarkWriteSettings_BuildArguments_WaiveItemWithoutMetadata_PassedOnAndNoItemsNoArgument**: An item without a rule
or a reason is still passed on, so that the library reports the one error, and no item gives no argument. This scenario
is tested by the test of the same name.

**SbomMarkWriteSettings_BuildContent_WaiveItemChanged_ContentDiffers**: A changed or added waiver changes the settings
content, the input of the incremental build. This scenario is tested by the test of the same name.

**SbomMarkTask_RelayToolLine_WaivedLine_IsMessageAndStaleWaiverStaysWarning**: A `waived` line is logged as a message,
also when `TreatWarningsAsErrors` is set, and the SBM7312 and SBM7313 warnings stay warnings. This scenario is tested by
the test of the same name.

**SbomMarkTask_BuildToolArguments_AllInputsSet_GeneratesEmbedCommand**: With every input set, the arguments are
`generate --nupkg ... --embed --msbuild-diagnostics`, one `--assets` per file with its frameworks and runtime
identifier, `--output`, `--report-file`, `--notices-file` and the `@` settings file, in that order. This scenario is
tested by `SbomMarkTask_BuildToolArguments_AllInputsSet_GeneratesEmbedCommand`.

**SbomMarkTask_BuildToolArguments_OnlyRequiredInputs_OmitsOptionalOptions**: With only the required inputs, the optional
options are left out. This scenario is tested by
`SbomMarkTask_BuildToolArguments_OnlyRequiredInputs_OmitsOptionalOptions`.

**SbomMarkTask_BuildToolArguments_Msi_GeneratesMsiCommand**: With an MSI, the arguments are `generate --msi ...`, the
fallback folder, the subject name and version, `--msbuild-diagnostics`, `--assets` with the framework of the project
(decision D45), `--output` and the settings file, and the embedding of a package is left out. This scenario is tested by
`SbomMarkTask_BuildToolArguments_Msi_GeneratesMsiCommand`.

**SbomMarkTask_BuildToolArguments_PayloadFolder_GeneratesMsiPayloadCommand**: With a payload folder that is the payload
of an installer, the arguments are `generate --folder ... --msi-payload` with the subject. This scenario is tested by
`SbomMarkTask_BuildToolArguments_PayloadFolder_GeneratesMsiPayloadCommand`.

**SbomMarkTask_BuildToolArguments_OutputFolderWithPackagesConfig_GeneratesFolderCommand**: With the output folder of a
project, the arguments are `generate --folder ...` without `--msi-payload`, the subject, `--msbuild-diagnostics`, the
`--assets` value of the project without a framework, one
`--packages-config` with the full path per item, `--packages-dir`, `--output`, the report and notices files and the
settings file. This scenario is tested by
`SbomMarkTask_BuildToolArguments_OutputFolderWithPackagesConfig_GeneratesFolderCommand`.

**SbomMarkTask_BuildToolArguments_BundledMetadata_AddsBundledPart**: An extra assets file with the metadata
`Bundled="true"` is passed as `--assets <file>;tfm=<tfm>;bundled`, and one with `Bundled="false"` without the part. This
scenario is tested by `SbomMarkTask_BuildToolArguments_BundledMetadata_AddsBundledPart`.

**SbomMarkTask_Execute_NotExactlyOneInput_ErrorSbm5005**: A task with no input, or with a package and an MSI, fails with
SBM5005 before it looks for the host. This scenario is tested by `SbomMarkTask_Execute_NotExactlyOneInput_ErrorSbm5005`.

**SbomMarkTask_Quote_Argument_QuotedWhenNeeded**: A plain argument is unchanged; one with a blank, a semicolon or a
quote, a trailing backslash or no characters is quoted. This scenario is tested by
`SbomMarkTask_Quote_Argument_QuotedWhenNeeded`.

**SbomMarkTask_GenerateCommandLine_PathsWithBlanks_Quoted**: The command line starts with the quoted tool assembly and
quotes the package, the assets value and the settings file. This scenario is tested by
`SbomMarkTask_GenerateCommandLine_PathsWithBlanks_Quoted`.

**SbomMarkTask_Execute_HostMissing_ErrorSbm5004**: With an environment that names no host, `Execute` returns `false` and
logs the one error SBM5004. This scenario is tested by `SbomMarkTask_Execute_HostMissing_ErrorSbm5004`.

**SbomMarkTask_Execute_HostWithoutRuntime10_ErrorSbm5004**: A stand-in host that lists only `Microsoft.NETCore.App`
runtimes older than 10 (an ASP.NET runtime of 10 does not count), or none, makes `Execute` return `false` with the one
error SBM5004, which names the requirement, the versions that the host has and `DOTNET_ROOT`; the package stays and
the tool is not started. This scenario is tested by `SbomMarkTask_Execute_HostWithoutRuntime10_ErrorSbm5004`.

**SbomMarkTask_Execute_HostWithRuntime10OrUnknown_StartsTool**: A stand-in host that lists a runtime of version 10 or
later, and one that fails to list its runtimes, are not rejected: the tool is started, and its failure is SBM5005, not
SBM5004. This scenario is tested by `SbomMarkTask_Execute_HostWithRuntime10OrUnknown_StartsTool`.

**SbomMarkTask_BuildToolArguments_LiteralSettings_FollowResponseFile**: A settings file with a supplier that starts
with `#` and an author with a line break gives, after the response file, the two option and value pairs, and the
command line quotes the value with the line break. This scenario is tested by
`SbomMarkTask_BuildToolArguments_LiteralSettings_FollowResponseFile`.

**SbomMarkTask_BuildToolArguments_ValueStartsWithAt_Escaped**: A sidecar folder that starts with `@` is passed as `@@`.
This scenario is tested by `SbomMarkTask_BuildToolArguments_ValueStartsWithAt_Escaped`.

**SbomMarkTask_BuildToolArguments_EveryValueStartsWithAt_Escaped**: The package, the installer, the payload folder, the
fallback folder, the subject name and version, the assets file, the packages folder and, in the literal settings, a
value that starts with `@` and holds a line break are passed with a second `@`; only the response file that the task
names itself keeps its single `@`. This scenario is tested by
`SbomMarkTask_BuildToolArguments_EveryValueStartsWithAt_Escaped` and
`SbomMarkTask_BuildToolArguments_LiteralSettings_FollowResponseFile`.

**SbomMarkTask_Execute_FailureWithDeleteOnFailure_DeletesPackageUnlessSigned**: Packages given to a task whose tool runs
under a real host and fails: the one run with `DeletePackageOnFailure` is deleted together with its `.snupkg`, the one
run without it stays, and a package with the `.signature.p7s` entry stays although the flag is set; the log has the
message that says so. A package given to a task that fails before the tool starts (no host, two inputs) stays. This
scenario is tested by `SbomMarkTask_Execute_FailureWithDeleteOnFailure_DeletesPackageUnlessSigned` (decision D51).

**SbomMarkTask_ResolveHost_OverrideAndEnvironment_FindsHost**: The override wins over `DOTNET_HOST_PATH`, the variable
is used without an override, and a missing override file gives none. This scenario is tested by
`SbomMarkTask_ResolveHost_OverrideAndEnvironment_FindsHost`.

**SbomMarkTask_TryLogToolError_ErrorLine_LogsSbm5005**: A line that starts with `Error:` is logged as the error SBM5005
without its prefix; another line is not logged. This scenario is tested by
`SbomMarkTask_TryLogToolError_ErrorLine_LogsSbm5005`.

**SbomMarkTask_RelayToolLine_TreatWarningsAsErrors_LogsErrorWithCode**: A warning line of the tool with an SBM code is a
warning with that code by default, and an error with the same code and message when `TreatWarningsAsErrors` is set. This
scenario is tested by `SbomMarkTask_RelayToolLine_TreatWarningsAsErrors_LogsErrorWithCode`.

**SbomMarkTask_IsPromotedToError_WarningControlLists_ExemptCodes**: A code in `WarningsNotAsErrors` or in `NoWarn`
(separated by semicolons, commas or white space, in any letter case) is not promoted; any other generation or packaging
code is; a conformance finding (`SBM7xxx`) is never promoted; and nothing is promoted without `TreatWarningsAsErrors`.
This scenario is tested by `SbomMarkTask_IsPromotedToError_WarningControlLists_ExemptCodes`.

**SbomMarkTask_PromoteWarning_Line_RewritesOnlySbmWarnings**: Only a warning line with a generation or packaging SBM
code, also one with a file and a position, becomes an error line; conformance findings, other warnings, errors and plain
messages stay as they are. This scenario is tested by
`SbomMarkTask_PromoteWarning_Line_RewritesOnlySbmWarnings`.

**SbomMarkTask_ReportToolFailure_NoErrorLogged_ErrorSbm5005**: A failed tool that logged no error gives SBM5005; one
that logged an error does not get a second. This scenario is tested by
`SbomMarkTask_ReportToolFailure_NoErrorLogged_ErrorSbm5005`.

**SbomMarkWriteSettings_BuildContent_ValueStartsWithAt_EscapedWithDoubleAt**: A supplier that starts with `@` is a line
that starts with `@@` in the file, the argument list is unchanged, and no literal line is written. This scenario is
tested by `SbomMarkWriteSettings_BuildContent_ValueStartsWithAt_EscapedWithDoubleAt`.

**SbomMarkWriteSettings_BuildContent_ValueNeedsLiteral_WrittenAsLiteralCommentLine**: A supplier that starts with `#`,
is only `#`, or holds a line break (LF or CR LF) is neither the option nor the value as a line of the file, but one
`#!literal` comment line that decodes to the same option and value; the next setting is a line as before. This scenario
is tested by `SbomMarkWriteSettings_BuildContent_ValueNeedsLiteral_WrittenAsLiteralCommentLine`.

**SbomMarkWriteSettings_ReadLiteralArguments_OtherLines_Ignored**: Comments and options that are not literal lines are
not read as literal arguments, and a malformed literal line is ignored. This scenario is tested by
`SbomMarkWriteSettings_ReadLiteralArguments_OtherLines_Ignored`.

**SbomMarkWriteSettings_BuildArguments_AllSettingsSet_MapsToToolOptions**: Every setting maps to its option, in the
fixed order, with the formats as `all` and the supplier without its prefix. This scenario is tested by
`SbomMarkWriteSettings_BuildArguments_AllSettingsSet_MapsToToolOptions`.

**SbomMarkWriteSettings_BuildArguments_OutputName_MapsToOutputNameOption**: The name pattern `OutputName` maps to
`--output-name` with its fields as written and its blanks trimmed, a literal name maps as it is, and an empty or blank
value gives no option (decision D79). The all-settings scenario above also has it, right after `--format`. This scenario
is tested by `SbomMarkWriteSettings_BuildArguments_OutputName_MapsToOutputNameOption`.

**SbomMarkTask_RelayToolLine_WroteLines_ListedAsWrittenFiles**: Two `Wrote {path}` lines of the tool (a path with a
space) give the two files in `WrittenFiles`, in that order; a `Wrote` line without a path and another line give nothing,
and no error is logged (decision D79). This scenario is tested by
`SbomMarkTask_RelayToolLine_WroteLines_ListedAsWrittenFiles`.

**SbomMarkTask_RelayToolLine_WroteLineWithTrailingWhiteSpace_KeepsThePathText**: A `Wrote {path}` line whose path ends
in a space, and the same line with a CR LF terminator, both give that path exactly, trailing space included and
terminator removed. This scenario is tested by
`SbomMarkTask_RelayToolLine_WroteLineWithTrailingWhiteSpace_KeepsThePathText`.

**SbomMarkWriteSettings_BuildArguments_ConformanceOutput_MapsToVerboseFailOnAndReport**: `ConformanceVerbose` `TRUE`
maps to `--verbose`, `ConformanceFailOn` to `--conformance-fail-on` and `ConformanceReportFile` to
`--conformance-report`, trimmed, right after `--conformance`; an unset property, `ConformanceVerbose` `false` and a
blank value give no argument; and each property changes the content of the settings file (decision D80). This scenario
is tested by `SbomMarkWriteSettings_BuildArguments_ConformanceOutput_MapsToVerboseFailOnAndReport`.

**SbomMarkWriteSettings_BuildArguments_TrustAssetsPackageFolders_MapsToFlag**: The trust option of the package folders
maps to `--trust-assets-package-folders`; the package folders and the assembly name of the all-settings scenario map to
`--package-folder` (each folder once) and `--assembly-name`. This scenario is tested by
`SbomMarkWriteSettings_BuildArguments_TrustAssetsPackageFolders_MapsToFlag`.

**SbomMarkWriteSettings_BuildArguments_Detectors_SplitIntoRepeatedOption**: The detectors
`project-assets; ;embedded-sbom;` become `--detector project-assets --detector embedded-sbom` (blanks ignored, order
kept), and a blank value gives no option. This scenario is tested by
`SbomMarkWriteSettings_BuildArguments_Detectors_SplitIntoRepeatedOption`.

**SbomMarkWriteSettings_BuildArguments_ConformanceAndDecoration_MapsToToolOptions**: The conformance profiles, the
decoration file and each variable map to `--conformance`, `--decoration` and `--variable`, and an empty variable entry
is dropped. This scenario is tested by
`SbomMarkWriteSettings_BuildArguments_ConformanceAndDecoration_MapsToToolOptions`.

**SbomMarkWriteSettings_BuildArguments_DecorationVariablesEmptyValue_Skipped**: The property value
`a=;b=1; c = ;d=x=;e=` gives only `--variable b=1` and `--variable d=x=`: an entry whose value is empty (also with
blanks around it) is skipped so that the default of the decoration file applies, and an entry whose value ends with an
equals sign after text stays. This scenario is tested by the test of the same name (decision D76).

**SbomMarkWriteSettings_BuildArguments_VariableItemWithEmptyValue_StillPassed**: An item with an empty `Value` gives
`--variable channel=` while an empty property entry next to it is skipped. This scenario is tested by the test of the
same name.

**SbomMarkWriteSettings_BuildArguments_ConformanceIncludeExcluded_AddsFlagOnlyWhenTrue**: The
`ConformanceIncludeExcluded` parameter with the values `true` and `TRUE` adds `--conformance-include-excluded` right
after `--conformance`, and `false`, an empty value and null add nothing; changing the value changes the content of the
settings file, which is the input of the incremental build. This scenario is tested by the test of the same name (a
theory).

**SbomMarkWriteSettings_BuildArguments_UpstreamConformance_EmitsOptionOnlyWhenSet**: The `UpstreamConformance` parameter
with `warn`, `error` or `ignore` adds `--upstream-conformance` with the value right after `--conformance`, and an empty
value and null add nothing; changing the value changes the content of the settings file (decision D69). This scenario is
tested by the test of the same name (a theory).

**SbomMarkWriteSettings_BuildArguments_ExcludePackageItems_MapToRepeatedOptionAndFlag**: Items for two ids (one twice
in another letter case, one blank) with `ExcludeImplicitPackages=true` give `--exclude-package` for each distinct id in
ordinal order and then `--exclude-implicit-packages`; the same ids in another order give the same arguments; a changed
list changes the content of the settings file; an empty list with `false`, and an empty value, add nothing (decision
D75). This scenario is tested by the test of the same name.

**SbomMarkTask_RelayToolLine_UpstreamFindings_WarningStaysAndErrorFails**: The line `warning SBM7308:` of the tool is
logged as a warning with its code although `TreatWarningsAsErrors` is set (it is a conformance finding), and the line
`error SBM7309:` is logged as an error, so the task fails. This scenario is tested by the test of the same name, and the
code is also a case of the theories `SbomMarkTask_IsPromotedToError_WarningControlLists_ExemptCodes` and
`SbomMarkTask_PromoteWarning_Line_RewritesOnlySbmWarnings`.

**SbomMarkWriteSettings_BuildArguments_ConcludeItems_OneEncodedArgumentEach**: Two `SbomMarkConclude` items (one with a
version, a compound license and a reason with `;`, `&`, `=`, `%` and a line break; one without a version) become two
`--conclude-license` arguments whose values are percent-encoded (no blank, `;` or line break in them), whose version is
left out when it is not set, and whose reason decodes to the original. This scenario is tested by the test of the same
name (decision D54).

**SbomMarkWriteSettings_BuildArguments_ConcludeItemWithRangeAndDeclared_PassedAsEncodedParts**: Three items (a version
range with the declared license `MIT`, a bare version with the declared license `Apache-2.0 OR MIT`, and an item whose
declared license is white space) become
`id=YamlDotNet&version=%5B18.0.0%2C%2019.0.0%29&declared=MIT&license=MIT&reason=...`, the same with
`version=1.0.0&declared=Apache-2.0%20OR%20MIT`, and an argument without a `declared` part; the range decodes to
`[18.0.0, 19.0.0)`, and changing the declared license changes the content of the settings file. This scenario is tested
by the test of the same name (decision D55).

**SbomMarkWriteSettings_BuildArguments_ConcludeItemWithoutMetadata_PassedOnAndNoItemsNoArgument**: An item without a
license and a reason is passed on as `id=Example.Library&license=&reason=`, so that the library reports SBM3048; no
items and a null item list give no argument. This scenario is tested by the test of the same name.

**SbomMarkWriteSettings_BuildContent_ConcludeItemChanged_ContentDiffers**: A changed reason, a changed license and the
removal of the item each give another settings file content, which is the input of the incremental build. This scenario
is tested by the test of the same name.

**SbomMarkWriteSettings_BuildArguments_ProjectLicenseItems_OneEncodedArgumentEach**: Project license items (an
expression with an alias, a license file whose path holds a semicolon, an item with both, an item with neither and an
item without a name) become one `--project-license` argument each for the first three, with percent-encoded parts, the
alias only when it is set and the expression preferred to the file; the other two are left out, no item gives no
argument, and a changed item changes the settings content. This scenario is tested by the test of the same name
(decision D68).

**SbomMarkWriteSettings_BuildArguments_ProjectLicenseDecorations_PassedOnAsParts**: An item that states a license and
carries the metadata `DecorationFile`, `VariableFile` and `Variables` (lists of percent-encoded values separated by
semicolons, escaped once more as MSBuild requires) becomes one argument with the parts `decoration=`, `variable-file=`
and `variable=` after the license, in that order, each value as it is and no semicolon in the argument; variables
without a decoration and an item without a license give no such parts or no argument; a changed decoration changes the
settings content. This scenario is tested by the test of the same name (decision D68, 0.1.6).

**SbomMarkWriteSettings_BuildArguments_SeveralDecorationAndVariableFiles_RepeatedInOrder**: A list of two decoration
files and a list of variable files with an empty entry become one `--decoration` and one `--variable-file` per file, in
order, before the `--variable` options. This scenario is tested by
`SbomMarkWriteSettings_BuildArguments_SeveralDecorationAndVariableFiles_RepeatedInOrder`.

**SbomMarkWriteSettings_BuildArguments_InputSbomItems_MapToInputSbomOption**: Each `SbomMarkInputSbom` item becomes
`--input-sbom` with its full path and the `;role=` and `;scope=` parts that its metadata sets. This scenario is tested
by `SbomMarkWriteSettings_BuildArguments_InputSbomItems_MapToInputSbomOption`.

**SbomMarkWriteSettings_BuildArguments_NothingSet_NoArguments**: Without settings there are no arguments. This scenario
is tested by `SbomMarkWriteSettings_BuildArguments_NothingSet_NoArguments`.

**SbomMarkWriteSettings_BuildArguments_Formats_MappedToFormatOption**: The formats map to `all`, a single format or the
text as written, and none gives no option. This scenario is tested by
`SbomMarkWriteSettings_BuildArguments_Formats_MappedToFormatOption`.

**SbomMarkWriteSettings_StripSupplierPrefix_Supplier_PrefixRemoved**: The `Organization:` and `Person:` prefixes are
removed in any letter case; a blank supplier is none. This scenario is tested by
`SbomMarkWriteSettings_StripSupplierPrefix_Supplier_PrefixRemoved`.

**SbomMarkWriteSettings_BuildContent_EpochChanged_ContentDiffers**: A changed epoch changes the content; the content has
the tool version comment, ends with the arguments and has LF line endings. This scenario is tested by
`SbomMarkWriteSettings_BuildContent_EpochChanged_ContentDiffers`.

**SbomMarkWriteSettings_BuildContent_Selection_SortedCommentsChangeContent**: The selection items are `# selection:`
comment lines in ordinal order before the arguments, and a changed selection changes the content. This scenario is
tested by `SbomMarkWriteSettings_BuildContent_Selection_SortedCommentsChangeContent`.

**SbomMarkWriteSettings_Execute_SubjectWithInvalidCharacter_SidecarBaseNameSanitized**: The output `SidecarBaseName` is
the trimmed name and version joined by a dot with a character that a file name cannot hold replaced by an underscore,
and none for a blank version. This scenario is tested by
`SbomMarkWriteSettings_Execute_SubjectWithInvalidCharacter_SidecarBaseNameSanitized`.

**SbomMarkWriteSettings_Execute_UnchangedContent_KeepsFileTimeStamp**: The file and its folder are created; a second run
with the same settings keeps the time stamp; a changed setting rewrites the file. This scenario is tested by
`SbomMarkWriteSettings_Execute_UnchangedContent_KeepsFileTimeStamp`.

**SbomMarkWriteSettings_Execute_FileCannotBeWritten_ErrorSbm5005**: A settings path that is a folder fails the task with
SBM5005. This scenario is tested by `SbomMarkWriteSettings_Execute_FileCannotBeWritten_ErrorSbm5005`.

**SbomMarkWriteSettings_Execute_DeadProperties_WarnsSbm5011**: A dead name and a dead supplier each give SBM5011 naming
the live property, in words that are right for that property and hold with or without Microsoft.Sbom.Targets; a blank
version gives none. This scenario
is tested by `SbomMarkWriteSettings_Execute_DeadProperties_WarnsSbm5011`.

**SbomMarkWriteSettings_Execute_DeadPropertyTreatWarningsAsErrors_ErrorSbm5011**: With `TreatWarningsAsErrors`, a dead
property is the error SBM5011 and the task fails; `WarningsNotAsErrors` naming the code keeps it a warning. This
scenario is tested by `SbomMarkWriteSettings_Execute_DeadPropertyTreatWarningsAsErrors_ErrorSbm5011`.
