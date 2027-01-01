## Program

### Verification Approach

`Program` is verified with unit tests defined in `ProgramTests.cs`. Because `Program` directly
instantiates `Context` from real arguments and calls `Validation.Run` when needed, no mocking
is required. Tests pass controlled argument arrays and assert on captured console output and
exit codes.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All unit tests pass with zero failures.
- Exit code 0 is returned for all valid flag combinations.
- Exit code 1 is returned when invalid arguments are supplied to `Program.Main`.
- Exit code 1 and one `Error:` line on stderr are returned by `Program.Main` for an invalid
  argument and for a log file that cannot be opened.
- Argument, operation, file-system, and bad-data exceptions are classed as expected errors;
  other exceptions are not.
- `Program.Version` returns a non-empty, non-null string.
- `Program.Main` answers the `help` command before the options are parsed, and the usage
  information ends with the pointer to the help command.
- The check, validate, verify and extract commands are dispatched without the banner.
- An expected failure of the `validate` command exits with 2, and one of every other command, of self-validation and of
  arguments that name no command exits with 1 (decision D81).

### Test Scenarios

**Program_Run_WithVersionFlag_DisplaysVersionOnly**: `Program.Run` is called with a context
created from `["--version"]`; the output contains the version string, "Copyright" does not
appear, the banner prefix does not appear, and exit code is 0, confirming version-only output
with no banner. This scenario is tested by `Program_Run_WithVersionFlag_DisplaysVersionOnly`.

**Program_Run_WithHelpFlag_DisplaysUsageInformation**: `Program.Run` is called with a context
from `["--help"]`; the output contains "Usage:", "Options:", "--version", "--help", the
`--results, --result <file>` line, and the
`help [topic]` usage line, ends with the pointer to the help command, and exit code is 0. This
scenario is tested by `Program_Run_WithHelpFlag_DisplaysUsageInformation`.

**Program_Main_ResultsWithoutValidate_ReportsUsageErrorAndWritesNothing**: `Program.Main` is invoked with `--results` or
`--result` and a path, alone and together with `--version` or `--help`, and without `--validate`; standard error is
exactly `Error: --results (--result) can only be used with --validate`, the exit code is 1, no file is written and no
other action (no banner) runs. This scenario is tested by
`Program_Main_ResultsWithoutValidate_ReportsUsageErrorAndWritesNothing`.

**Program_Run_WithValidateFlag_RunsValidation**: `Program.Run` is called with a context from
`["--validate"]`; the output contains "Total Tests:" and exit code is 0, confirming the
self-validation suite is invoked and completes successfully. This scenario is tested by
`Program_Run_WithValidateFlag_RunsValidation`.

**Program_Run_NoArguments_DisplaysDefaultBehavior**: `Program.Run` is called with an empty
argument array; the output contains the tool name and copyright notice and exit code is 0.
This scenario is tested by `Program_Run_NoArguments_DisplaysDefaultBehavior`.

**Program_Version_ReturnsNonEmptyString**: The `Program.Version` static property is read; the
returned string is non-empty and non-null, confirming the version is resolvable from the
assembly attributes. This scenario is tested by `Program_Version_ReturnsNonEmptyString`.

**Program_Main_WithInvalidArgs_ReturnsNonZeroExitCode**: `Program.Main` is invoked with
`["--invalid-argument"]`; the exit code is 1, confirming that invalid arguments are caught and
handled without re-throwing. This scenario is tested by
`Program_Main_WithInvalidArgs_ReturnsNonZeroExitCode`.

**Program_IsExpectedError_ExpectedFailure_ReturnsTrue**: `Program.IsExpectedError` is called
with an `ArgumentException`, `InvalidOperationException`, `IOException`,
`FileNotFoundException`, `DirectoryNotFoundException`, `UnauthorizedAccessException`,
`NotSupportedException`, `FormatException`, and `InvalidDataException`; it returns true for each.
This verifies only the classification: these types take the expected-error catch of
`Program.Main`, whose report and exit code are verified end to end by the `Program_Main_*` error
scenarios, because the template has no real input that raises the other types. This scenario is tested by
`Program_IsExpectedError_ExpectedFailure_ReturnsTrue`.

**Program_IsExpectedError_UnexpectedFailure_ReturnsFalse**: `Program.IsExpectedError` is
called with a `NullReferenceException`; it returns false, so the failure is not classed as
expected and stays on the unexpected-error path. This scenario is tested by
`Program_IsExpectedError_UnexpectedFailure_ReturnsFalse`.

**Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne**: `Program.Main` is invoked
with a `--log` path whose folder name is taken by an existing file; standard error holds one
line that starts with `Error: Failed to open log file` and the exit code is 1, confirming a
file failure goes through the expected-error catch of `Main`. This scenario is tested by
`Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne`.

**Program_Main_LogPathWithNulCharacter_ReportsErrorAndReturnsOne**: `Program.Main` is invoked
with a `--log` path that contains a NUL character, which is not a valid path on any platform;
standard error holds one line that starts with `Error: Failed to open log file` and the exit
code is 1, confirming that the `ArgumentException` of a malformed output path is reported as an
expected error and not as a crash. This scenario is tested by
`Program_Main_LogPathWithNulCharacter_ReportsErrorAndReturnsOne`.

**Program_Main_ResultsPathWithNulCharacter_ReportsErrorAndReturnsOne**: `Program.Main` is
invoked with `--validate` and a `--results` path that contains a NUL character; the
self-validation summary is printed, standard error starts with
`Error: Failed to write results file:`, and the exit code is 1, confirming the results writer
reports a malformed output path as an expected error. This scenario is tested by
`Program_Main_ResultsPathWithNulCharacter_ReportsErrorAndReturnsOne`.

**Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName**: `Program.Main` is invoked
with `["--invalid-argument"]`; the exit code is 1 and standard error is exactly
`Error: Unsupported argument '--invalid-argument'`, with no `(Parameter 'args')` suffix. This
scenario is tested by `Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName`.

**Program_Run_WithShortVersionFlag_DisplaysVersion**: `Program.Run` is called with a context
from `["-v"]`; the output contains the version string and exit code is 0. This scenario is
tested by `Program_Run_WithShortVersionFlag_DisplaysVersion`.

**Program_Run_WithShortHelpFlag_DisplaysUsage**: `Program.Run` is called with a context from
`["-h"]`; the output contains "Usage:" and "Options:" and exit code is 0. This scenario is
tested by `Program_Run_WithShortHelpFlag_DisplaysUsage`.

**Program_Run_WithQuestionMarkFlag_DisplaysUsage**: `Program.Run` is called with a context from
`["-?"]`; the output contains "Usage:" and "Options:" and exit code is 0. This scenario is
tested by `Program_Run_WithQuestionMarkFlag_DisplaysUsage`.

**Program_Main_WithHelpVerb_PrintsHelpIndex**: `Program.Main` is invoked with `["help"]`, which
is not an option; the captured console output has the help topic index header and an `id  description`
row for every root topic, no banner, and
the exit code is 0, confirming the help command is answered before the options are parsed. This
scenario is tested by `Program_Main_WithHelpVerb_PrintsHelpIndex`.

**Program_Run_WithHelpFlag_ListsCommands**: `Program.Run` is called with a context from `["--help"]`; the usage text
lists the `generate`, `report`, `check`, `verify` and `extract` commands, `--msbuild-diagnostics` and the `@<file>`
response file syntax. This scenario is tested by `Program_Run_WithHelpFlag_ListsCommands`.

**Program_Run_WithHelpFlagAfterCommand_DisplaysCommandHelp**: `Program.Run` is called with a context from each of
`generate --help`, `report --help`, `check --help`, `verify --help` and `extract --help`; the output is the help of
that command, with its own options (for example `--fail-on` for `check`), and not the usage of the whole tool, and the
exit code is 0. This scenario is tested by `Program_Run_WithHelpFlagAfterCommand_DisplaysCommandHelp`.

**Program_Run_Command_PrintsNoBanner**: `Program.Run` is called with a context from `["report", "missing-sbom.json"]`;
the command ran and reported `error SBM1001:` on standard error, the exit code is 1, and nothing, no banner either, was
written to standard output. This scenario is tested by `Program_Run_Command_PrintsNoBanner`.

**Program_Run_CheckCommand_IsDispatchedWithoutBanner**, **Program_Run_VerifyCommand_IsDispatchedWithoutBanner** and
**Program_Run_ExtractCommand_IsDispatchedWithoutBanner**: `Program.Run` is called with a context from `check
missing-sbom.json`, `verify missing-package.nupkg` and `extract missing-package.nupkg --output out`; each command ran
and reported an `error SBM` diagnostic, the exit code is 1 and no banner was written. These scenarios are tested by
`Program_Run_CheckCommand_IsDispatchedWithoutBanner`, `Program_Run_VerifyCommand_IsDispatchedWithoutBanner` and
`Program_Run_ExtractCommand_IsDispatchedWithoutBanner`.

**Program_Run_ValidateCommand_IsDispatchedWithoutBanner**: `Program.Run` is called with a context from `validate` alone;
the command ran and refused the call without a file, and no banner was written. This scenario is tested by
`Program_Run_ValidateCommand_IsDispatchedWithoutBanner`.

**Program_ExitCodeOfExpectedError_Arguments_TwoOnlyForValidate**: the exit code of an expected failure is 2 for
`validate` (without a file, with a missing file, behind `--silent`) and 1 for `check`, `generate`, self-validation with
an unknown option, a results file without `--validate`, an unknown command and no arguments (decision D81). This
scenario is tested by `Program_ExitCodeOfExpectedError_Arguments_TwoOnlyForValidate`.
