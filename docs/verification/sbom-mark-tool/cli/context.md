### Context

#### Verification Approach

`Context` is verified with unit tests defined in `ContextTests.cs`. `Context` depends on .NET
BCL types (`Console`, `StreamWriter`) and on `PathHelpers` for creating the log folder; these
are used as they are, so no mocking or test doubles are required.
Tests call `Context.Create` with controlled argument arrays, inspect the resulting properties
and exit codes, and verify output written to captured streams.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- All flag properties are correctly set for each recognized argument.
- `ArgumentException` is thrown for all unknown or malformed arguments, including an option of
  the tool given in place of a required value, and its message has no parameter-name suffix.
- `ExitCode` is 1 after `WriteError` is called and 0 otherwise.
- Silent mode suppresses console output but does not affect the log file.
- A command is parsed with its input and options, a repeated option keeps every value, a word that is not a command and
  an option of no command are `ArgumentException`s, and a diagnostic is written as its severity, code, message and
  clause with an error setting the exit code.
- The verify and extract commands are parsed with their own input and options, and reject the options of other commands.
- `--waive` is a value option of `generate` that repeats, keeps every value, and is refused by the other commands
  (decision D82).

#### Test Scenarios

**Context_Parse_GenerateWaive_IsRepeatableValueOption**: `--waive` given twice to `generate`, with percent-encoded
values that hold `&` and `=` as separators, gives both values unchanged, and the other commands refuse the option. This
scenario is tested by the test of the same name.

**Context_Create_NoArguments_ReturnsDefaultContext**: `Context.Create` is called with an empty
argument array; all boolean flags are false, `ResultsFile` is null, `HeadingDepth` is 1, and
exit code is 0. This scenario is tested by `Context_Create_NoArguments_ReturnsDefaultContext`.

**Context_Create_VersionFlag_SetsVersionTrue**: `Context.Create` is called with `["--version"]`;
the `Version` property is true. This scenario is tested by
`Context_Create_VersionFlag_SetsVersionTrue`.

**Context_Create_ShortVersionFlag_SetsVersionTrue**: `Context.Create` is called with `["-v"]`;
the `Version` property is true. This scenario is tested by
`Context_Create_ShortVersionFlag_SetsVersionTrue`.

**Context_Create_HelpFlag_SetsHelpTrue**: `Context.Create` is called with `["--help"]`; the
`Help` property is true. This scenario is tested by `Context_Create_HelpFlag_SetsHelpTrue`.

**Context_Create_ShortHelpFlag_H_SetsHelpTrue**: `Context.Create` is called with `["-h"]`; the
`Help` property is true. This scenario is tested by
`Context_Create_ShortHelpFlag_H_SetsHelpTrue`.

**Context_Create_ShortHelpFlag_Question_SetsHelpTrue**: `Context.Create` is called with `["-?"]`;
the `Help` property is true. This scenario is tested by
`Context_Create_ShortHelpFlag_Question_SetsHelpTrue`.

**Context_Create_SilentFlag_SetsSilentTrue**: `Context.Create` is called with `["--silent"]`;
the `Silent` property is true. This scenario is tested by
`Context_Create_SilentFlag_SetsSilentTrue`.

**Context_Create_ValidateFlag_SetsValidateTrue**: `Context.Create` is called with
`["--validate"]`; the `Validate` property is true. This scenario is tested by
`Context_Create_ValidateFlag_SetsValidateTrue`.

**Context_Create_ResultsFlag_SetsResultsFile**: `Context.Create` is called with
`["--results", "output.trx"]`; `ResultsFile` equals `"output.trx"`. This scenario is tested by
`Context_Create_ResultsFlag_SetsResultsFile`.

**Context_Create_LogFlag_OpensLogFile**: `Context.Create` is called with
`["--log", "<tmp>.log"]` and then `WriteLine` is called with a test message; the log file is
created and contains the test message. This scenario is tested by
`Context_Create_LogFlag_OpensLogFile`.

**Context_Create_UnknownArgument_ThrowsArgumentException**: `Context.Create` is called with
`["--unknown"]`; an `ArgumentException` containing "Unsupported argument" is thrown. This
scenario is tested by `Context_Create_UnknownArgument_ThrowsArgumentException`.

**Context_Create_UnknownArgument_MessageHasNoParameterName**: `Context.Create` is called with
`["--unknown"]`; the `ArgumentException` message is exactly `Unsupported argument '--unknown'`,
with no `(Parameter 'args')` suffix. This scenario is tested by
`Context_Create_UnknownArgument_MessageHasNoParameterName`.

**Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException**: `Context.Create` is called
with `["--log", "--silent"]`; the option `--silent` is not taken as the file name, and an
`ArgumentException` with the message `--log requires a filename argument` is thrown. This
scenario is tested by `Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException`.

**Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException**: `Context.Create` is
called with `["--results", "--validate"]`; an `ArgumentException` with the message
`--results requires a results filename argument` is thrown. This scenario is tested by
`Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException`.

**Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile**: `Context.Create` is called
with `["--results", "-results.trx"]`; a value that starts with `-` but is not an option of the
tool is accepted, and `ResultsFile` equals `"-results.trx"`. This scenario is tested by
`Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile`.

**Context_Create_LogFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--log"]` (value missing); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_LogFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--results"]` (value missing); an `ArgumentException` is thrown. This scenario is tested
by `Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_ResultAliasFlag_SetsResultsFile**: `Context.Create` is called with
`["--result", "output.trx"]` (legacy alias); `ResultsFile` equals `"output.trx"`, identical to
the `--results` flag behavior. This scenario is tested by
`Context_Create_ResultAliasFlag_SetsResultsFile`.

**Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is
called with `["--result"]` (value missing); an `ArgumentException` is thrown. This scenario is
tested by `Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_SetsHeadingDepth**: `Context.Create` is called with
`["--depth", "3"]`; `HeadingDepth` equals 3. This scenario is tested by
`Context_Create_DepthFlag_SetsHeadingDepth`.

**Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth**: `Context.Create` is called with an
empty argument array; `HeadingDepth` equals 1 (the default; valid range is 1–6). This scenario
is tested by `Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth`.

**Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--depth"]` (value missing); an `ArgumentException` is thrown. This scenario is tested
by `Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException**: `Context.Create` is
called with `["--depth", "abc"]`; an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException**: `Context.Create` is called with
`["--depth", "0"]` (below the minimum of 1); an `ArgumentException` is thrown. This scenario
is tested by `Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException**: `Context.Create` is
called with `["--depth", "7"]` (above the maximum of 6); an `ArgumentException` is thrown.
This scenario is tested by `Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException`.

**Context_WriteLine_NotSilent_WritesToConsole**: A non-silent `Context` calls `WriteLine` with
a test message; the message appears on standard output. This scenario is tested by
`Context_WriteLine_NotSilent_WritesToConsole`.

**Context_WriteLine_Silent_DoesNotWriteToConsole**: A silent `Context` (created with
`["--silent"]`) calls `WriteLine`; standard output receives nothing, confirming `--silent`
suppresses normal output. This scenario is tested by
`Context_WriteLine_Silent_DoesNotWriteToConsole`.

**Context_WriteError_Silent_DoesNotWriteToConsole**: A silent `Context` calls `WriteError`;
standard error receives nothing, confirming `--silent` also suppresses error output. This
scenario is tested by `Context_WriteError_Silent_DoesNotWriteToConsole`.

**Context_WriteError_SetsErrorExitCode**: A `Context` calls `WriteError`; `ExitCode` is 1
after the call. This scenario is tested by `Context_WriteError_SetsErrorExitCode`.

**Context_WriteError_NotSilent_WritesToConsole**: A non-silent `Context` calls `WriteError`
with a test message; the message appears on standard error. This scenario is tested by
`Context_WriteError_NotSilent_WritesToConsole`.

**Context_WriteError_WritesToLogFile**: A `Context` created with
`["--silent", "--log", "<tmp>.log"]` calls `WriteError` with a test message; the message appears
in the log file, confirming errors are always written to the log regardless of `--silent`. This
scenario is tested by `Context_WriteError_WritesToLogFile`.

**Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException**:
`Context.Create` is called with `["--log", "/invalid/\x00path.log"]`; an
`InvalidOperationException` is thrown because the log file cannot be opened. This
scenario is tested by `Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException`.

**Context_Create_LogFlag_MissingFolder_CreatesLogFile**: `Context.Create` is called with a
`--log` path below a folder that does not exist, and `WriteLine` is called; the folder is
created and the log file contains the message. This scenario is tested by
`Context_Create_LogFlag_MissingFolder_CreatesLogFile`.

**Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException**:
`Context.Create` is called with a `--log` path whose folder name is taken by an existing file;
an `InvalidOperationException` whose message starts with `Failed to open log file` is thrown.
This scenario is tested by
`Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException`.

**Context_Create_GenerateCommand_ParsesOptions**: `Context.Create` is called with a `generate` command line that repeats
`--assets` and `--detector` and uses value options, flags, `--silent` and `--msbuild-diagnostics`; the command, every
value (repeated ones in order), the flags and the global options are exposed. This scenario is tested by
`Context_Create_GenerateCommand_ParsesOptions`.

**Context_Create_GenerateDetector_TakesAValue**: `--detector` takes the next argument as its value, has no value when it
is not given, and is the error `--detector requires a value` at the end of the command line or before another option.
This scenario is tested by `Context_Create_GenerateDetector_TakesAValue`.

**Context_Create_ReportCommand_ParsesInputAndFlags**: a `report` command line with `--depth` before the command and
`--build-dependencies` as a flag exposes the input as the positional argument, the flags and the depth. This
scenario is tested by `Context_Create_ReportCommand_ParsesInputAndFlags`.

**Context_Create_UnknownCommand_ThrowsArgumentException**: a word that is not a command throws an
`ArgumentException` with the message `Unknown command 'deploy'`. This scenario is tested by
`Context_Create_UnknownCommand_ThrowsArgumentException`.

**Context_Create_CommandOptionOutsideItsCommand_ThrowsArgumentException**: `--nupkg` without a command or with
`report`, and `--notices` with `generate`, throw `Unsupported argument`. This scenario is tested by
`Context_Create_CommandOptionOutsideItsCommand_ThrowsArgumentException`.

**Context_Create_CommandOptionWithoutValue_ThrowsArgumentException**: a command option at the end of the arguments,
or followed by an option of the tool, throws `{option} requires a value`. This scenario is tested by
`Context_Create_CommandOptionWithoutValue_ThrowsArgumentException`.

**Context_Create_GenerateCommand_PositionalArgument_ThrowsArgumentException**: a word after `generate` throws
`Unsupported argument`. This scenario is tested by
`Context_Create_GenerateCommand_PositionalArgument_ThrowsArgumentException`.

**Context_Create_ResponseFile_ExpandsArguments**: a response file with a comment, a blank line, an indented line
and a value with blanks is expanded in place between other arguments; each line is one trimmed argument. This
scenario is tested by `Context_Create_ResponseFile_ExpandsArguments`.

**Context_Create_ResponseFile_Nested_ResolvesRelativeToContainingFile**: a response file that names another one by a
relative path finds it in its own folder. This scenario is tested by
`Context_Create_ResponseFile_Nested_ResolvesRelativeToContainingFile`.

**Context_Create_ResponseFile_Missing_ThrowsArgumentException**: a missing response file throws an
`ArgumentException` that names it. This scenario is tested by
`Context_Create_ResponseFile_Missing_ThrowsArgumentException`.

**Context_Create_ResponseFile_NamesItself_ThrowsArgumentException**: a response file that names itself throws an
`ArgumentException` about nesting. This scenario is tested by
`Context_Create_ResponseFile_NamesItself_ThrowsArgumentException`.

**Context_Create_AtSignArguments_LiteralAndBare**: `@@home` is the literal `@home`, and a bare `@` throws an
`ArgumentException`. This scenario is tested by `Context_Create_AtSignArguments_LiteralAndBare`.

**Context_WriteDiagnostic_Error_WritesErrorLineAndSetsExitCode**: an error diagnostic is written as
`error SBM1001: ...` and, with `--msbuild-diagnostics`, as `SbomMark : error SBM1001: ...`; the exit code is 1.
This scenario is tested by `Context_WriteDiagnostic_Error_WritesErrorLineAndSetsExitCode`.

**Context_WriteDiagnostic_Warning_KeepsExitCodeZeroAndHonorsErrorStream**: a warning diagnostic goes to standard
output, or to standard error on request, and the exit code stays 0. This scenario is tested by
`Context_WriteDiagnostic_Warning_KeepsExitCodeZeroAndHonorsErrorStream`.

**Context_WriteCodedError_PlainAndMsbuild_WritesErrorLineAndSetsExitCode**: an error with a code that the tool found
itself is written as `error SBM6001: ...` and, with `--msbuild-diagnostics`, as `SbomMark : error SBM6001: ...`; the
exit code becomes 1, and a null code or message throws `ArgumentNullException`. This scenario is tested by
`Context_WriteCodedError_PlainAndMsbuild_WritesErrorLineAndSetsExitCode`.

**Context_Create_CheckCommand_ParsesInputAndOptions**: `Context.Create` is called with `--silent`, the command `check`,
an input, two `--profile` options, `--policy` and a global `--depth` after the command; `Command` is `check`,
`Arguments` holds the input, `GetOptions` returns both profiles in order and `GetOption` the last, an option that was
not given is null or empty, and the global options are set. This scenario is tested by
`Context_Create_CheckCommand_ParsesInputAndOptions`.

**Context_Parse_CheckIncludeExcluded_IsAFlag**: `check --include-excluded a.json` sets the flag and keeps `a.json` as
the input (the option takes no value); without it the flag is not set; `generate` and `verify` reject the option. This
scenario is tested by the test of the same name.

**Context_Parse_GenerateConformanceIncludeExcluded_IsAFlag**: `generate --conformance ntia-2021
--conformance-include-excluded --format spdx` sets the flag and keeps the values of the options around it; `check`
rejects the option. This scenario is tested by the test of the same name.

**Context_Parse_UpstreamConformanceOption_AcceptedForGenerateAndCheck**: `generate` and `check` keep the value of
`--upstream-conformance` and the values of the options around it; `report` and `verify` reject the option (decision
D69). This scenario is tested by the test of the same name.

**Context_Parse_GenerateSubjectOptions_AreValueOptions**: `generate --folder publish --subject-license "MIT OR
Apache-2.0" --subject-purl ... --format spdx --subject-url ...` keeps the three values exactly as given and the options
around them; `check` and `report` reject the options. This scenario is tested by the test of the same name (decision
D74).

**Context_Create_GenerateExcludePackages_ParsesValueOptionAndFlag**: `generate` with two `--exclude-package` values
around `--exclude-implicit-packages` keeps both values in order and sees the flag, which takes no value; without them
there are no values and no flag, and `--exclude-package` without a value is an argument error (decision D75). This
scenario is tested by the test of the same name.

**Context_Create_GenerateFrameworkAndRuntime_ParsesValueOptionsOfGenerateOnly**: `generate` with two `--framework`
values around `--runtime win-x64` keeps the frameworks in order and the runtime; without them there are no values;
`--runtime` at the end of the line and `--framework` before another option are argument errors that say `requires a
value`; and `report` with `--framework` is `Unsupported argument '--framework'` (decision D78). This scenario is tested
by the test of the same name.

**Context_Create_GenerateOutputName_ParsesValueOptionOfGenerateOnly**: `generate` with `--output-name
{subject}-{version}.{format}` keeps the value exactly as given, next to `--output`; without it there is no value;
`--output-name` at the end of the line is an argument error that says `requires a value`; and `extract` with it is
`Unsupported argument '--output-name'` (decision D79). This scenario is tested by the test of the same name.

**Context_Create_GenerateConformanceOutput_ParsesOptionsOfGenerateOnly**: `generate` with `--verbose`,
`--conformance-report r.json` and `--conformance-fail-on warning` keeps the flag and the two values; without them the
flag is not set and the values are null; `--conformance-report` at the end of the line is an argument error that says
`requires a value`; `check` with `--verbose` is `Unsupported argument '--verbose'`, and `report` with
`--conformance-fail-on` is `Unsupported argument '--conformance-fail-on'` (decision D80). This scenario is tested by the
test of the same name.

**Context_Parse_GenerateConcludeLicense_IsRepeatableValueOption**: `generate` with two `--conclude-license` values
around `--format spdx` keeps both values exactly as given (they hold `&` and `=` as separators and `%3B`-style escapes)
in the order of the options and keeps the other option; `check` rejects the option, and the option without a value is an
argument error. This scenario is tested by the test of the same name (decision D54).
**Context_Create_CommandErrors_ThrowArgumentException**: An unknown command, a command option before the command, a
command option without its value (also when another option stands in its place), and an option of another command each
throw an `ArgumentException` with the documented message. This scenario is tested by
`Context_Create_CommandErrors_ThrowArgumentException`.

**Context_WriteDiagnostic_ErrorAndWarning_FormattedAndExitCodeSet**: A warning finding and an error diagnostic are
written; the warning leaves the exit code 0, the error makes it 1, and the formatted lines are
`warning SBM7202: The SBOM has no timestamp. [BSI TR-03183-2 v2.1.0, 5.2.1 (Timestamp)]` and an `error SBM1001:` line
that ends with its location. This scenario is tested by
`Context_WriteDiagnostic_ErrorAndWarning_FormattedAndExitCodeSet`.

**Context_Create_VerifyCommand_ParsesInputAndSbomOption**: a `verify` command line with a package and `--sbom` exposes
the command, the package as the positional argument and the value of `--sbom`; `--format` is rejected as an option of
another command. This scenario is tested by `Context_Create_VerifyCommand_ParsesInputAndSbomOption`.

**Context_Create_ExtractCommand_ParsesInputAndOptions**: an `extract` command line with a package, `--output`,
`--format` and `--namespace-base` exposes the command, the package and the three option values; `--sbom` is rejected as
an option of another command. This scenario is tested by `Context_Create_ExtractCommand_ParsesInputAndOptions`.

**Context_Create_ValidateCommand_ParsesFilesAndProfiles**: a `validate` command line with two files and two `--profile`
values exposes the command, the files in order and the profile values in order; `--policy` is rejected as an option of
another command, `--profile` without a value is an error and `--profile` is rejected for `generate`. This scenario is
tested by `Context_Create_ValidateCommand_ParsesFilesAndProfiles`.

**Context_TryFindCommand_Arguments_ReturnsCommandOrNull** and **Context_TryFindCommand_ResponseFile_FollowsTheFile**:
the command is found behind global options (`--silent`, `--log run.log`) and inside a response file, the first command
word wins, and an unknown command, an unknown option before the command, the self-test flag and a missing response file
give null without an exception. These scenarios are tested by `Context_TryFindCommand_Arguments_ReturnsCommandOrNull`
and `Context_TryFindCommand_ResponseFile_FollowsTheFile`.
