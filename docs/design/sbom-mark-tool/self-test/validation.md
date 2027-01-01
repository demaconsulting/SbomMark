### Validation

![SelfTest Structure](SelfTestView.svg)

#### Purpose

`Validation` orchestrates the self-validation test suite. Its single responsibility is to run a
fixed set of internal tests that exercise the tool's own functionality, print a summary to the
provided `Context`, and optionally serialize the results to a file. It does not define the
tool's requirements; it verifies that the tool behaves correctly in the deployment environment.

#### Data Model

`Validation` holds no instance state. The class is `internal static`; all state is local to
`Run` and the private test methods. **MinimumNameWidth**: `int` constant (19) — the minimum
width of the name column of the information table. **MinimumValueWidth**: `int` constant (50) —
the minimum width of the value column of the information table.

#### Key Methods

**Run**: Entry point for the self-validation suite.

- *Parameters*: `Context context` — the output channel and results configuration.
- *Returns*: `void`.
- *Preconditions*: `context` is not null.
- *Postconditions*: A summary has been printed; if `context.ResultsFile` was set, a results
  file has been written or an error has been recorded for an unsupported extension.

Calls `PrintValidationHeader`, constructs a `TestResults` object named `"SbomMark Self-Validation"`, calls
`RunVersionTest`, `RunHelpTest`, `RunGenerateTest`, `RunDeterminismTest`, `RunReportTest`, `RunVerifyTest` and
`RunExtractTest`, then the eleven negative and edge runners (`RunGenerateSingleFormatsTest`, `RunVerifyModifiedTest`,
`RunVerifyRemovedTest`, `RunExtractRoundTripTest`, `RunNoEmbeddedSbomTest`, `RunCheckFailsTest`, `RunCheckPassesTest`,
`RunCheckRejectsBadInputTest`, `RunBothFormatsTest`, `RunUsageErrorsTest` and `RunValidateCommandTest`), prints totals
(using `WriteError` if any tests failed; a `Skipped` line when a test was not executed), and calls `WriteResultsFile` if
`context.ResultsFile` is set.

**PrintValidationHeader**: Writes the report heading and the information table.

- *Parameters*: `Context context` — the output channel and heading depth.
- *Returns*: `void`.

Writes a heading at `context.HeadingDepth`, then the lines that `FormatInformationTable` returns
for the tool version, machine name, OS version, .NET runtime, and UTC time stamp.

**FormatInformationTable**: Formats the information table as Markdown lines of one width.

- *Parameters*: `IReadOnlyList<(string Name, string Value)> rows` — the name and value of each row.
- *Returns*: `IReadOnlyList<string>` — the header line, the separator line, and one line per row.
- *Preconditions*: `rows` is not null (`ArgumentNullException` otherwise).

Computes the two column widths once: the name column is `MinimumNameWidth` (19) characters wide
and the value column `MinimumValueWidth` (50), or as wide as the longest entry of that column
(including its header text, `Information` or `Value`) when one is longer. The header, the
separator, and every row are padded from these same widths, so every line of the table has the
same width. The method is `internal` so that the tests can format a table with long entries.

**RunVersionTest**: Verifies that `--version` produces a version string.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Creates a `TemporaryDirectory`, constructs a log path with `Path.Join`,
invokes `Program.Run` with `["--silent", "--log", logFile, "--version"]`, reads the log, and
asserts the content matches a semver-like regex (`\b\d+\.\d+\.\d+`). Records pass or fail.
Any exception is caught by a broad `catch (Exception)` and recorded via `HandleTestException`.

**RunHelpTest**: Verifies that `--help` produces usage text.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Creates a `TemporaryDirectory`, constructs a log path with `Path.Join`,
invokes `Program.Run` with `["--silent", "--log", logFile, "--help"]`, reads the log, and
asserts the content contains both `"Usage:"` and `"Options:"`. Records pass or fail. Any
exception is caught by a broad `catch (Exception)` and recorded via `HandleTestException`.

**RunGenerateTest**, **RunDeterminismTest**, **RunReportTest**: Verify generation and reporting.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Each calls `RunCheck`, which creates a `TemporaryDirectory`, passes its path to the check and records the
outcome (`SbomMarkTool_GenerateBothFormats`, `SbomMarkTool_GenerateDeterminism`,
`SbomMarkTool_ReportDependencies`). The checks write a small fixture with `CreateFixture`: a `.nupkg` with a
nuspec, an assembly and a readme, a `project.assets.json` with one dependency, and the package folder of that
dependency. They then run `Program.Run` with the `generate` and `report` commands (through `RunProgram`, a
silent context): the first generates both formats and loads each file with `SbomDocument.Load` to check its
format and subject; the second generates twice with a fixed time stamp and compares the bytes of both files; the
third generates CycloneDX, writes the dependency report at depth 2 and checks that it starts with a level-2
heading and names the dependency. A check returns `null` when it passes and the reason otherwise; an exception is
recorded through `HandleTestException`.

**RunVerifyTest**, **RunExtractTest**: Verify the verification and the extraction (`SbomMarkTool_VerifyPackage` and
`SbomMarkTool_ExtractSidecars`). Both run `generate --embed` on the fixture package, so that it embeds its SBOMs. The
first runs `verify`, which must exit with 0, adds an entry to the package and runs `verify` again, which must exit
with 1. The second embeds with `--namespace-base https://example.com/sbommark-validation`, runs `extract` into a folder
and checks that the CycloneDX file contains the SHA-512 of the package, as lowercase hexadecimal text, and that the
`documentNamespace` of the SPDX file starts with that base followed by `/` (decision D72).

**The negative and edge runners**: Prove that the tool fails where it must, with stable test names that requirements
and qualification documents cite (decision D61). Each is a `RunCheck` over a temporary folder with its own fixture.
The helpers `RunLogged` (a run whose log is read back), `ExpectSuccess`, `ExpectCodedFailure` (exit code 1 and an
`error {code}` line in the log), `IsUsageError` (the run throws `ArgumentException`, which `Program.Main` reports as
`Error:` with exit code 1) and `WritePolicy` keep them short.

- `SbomMarkTool_GenerateSingleFormats`: `--format cyclonedx` and `--format spdx` each write only that file.
- `SbomMarkTool_VerifyDetectsModifiedFile`: `verify` exits 1 with an `SBM60xx` error after the assembly of an embedded
  package was replaced.
- `SbomMarkTool_VerifyDetectsRemovedFile`: `verify` exits 1 with an `SBM60xx` error after a file was removed.
- `SbomMarkTool_ExtractRoundTrip`: the package verifies against each extracted file (`verify --sbom`), and the
  extracted file can be reported on.
- `SbomMarkTool_NoEmbeddedSbom`: `verify`, `check`, `report` and `extract` each exit 1 with SBM6001 for a package
  without an SBOM, and `extract` writes nothing.
- `SbomMarkTool_CheckFailsOnFinding`: `check` against a policy that denies MIT exits 1 with SBM7301.
- `SbomMarkTool_CheckPassesCleanDocument`: `check` against a policy that allows MIT exits 0 with `No findings.`
- `SbomMarkTool_CheckRejectsBadInput`: a missing SBOM (SBM1001), an unknown profile (SBM7306) and a missing policy file
  (SBM7305) exit 1.
- `SbomMarkTool_CheckAndReportBothFormats`: `check` (pass and fail) and `report` work for the CycloneDX and the SPDX
  document.
- `SbomMarkTool_UsageErrors`: an unknown command or option, a command without its input, a missing option value, an
  unknown format and `--results` without `--validate` are refused, and leave no file.
- `SbomMarkTool_ValidateCommand`: `validate` exits 0 for the generated CycloneDX and SPDX SBOMs, exits 1 with SBM8001
  for a copy with a component of an unknown type, and a call without a file and a missing file are refused as usage
  errors that exit with 2 (`Program.ExitCodeOfExpectedError`), while another command exits with 1 (decision D81).
  `RunValidateCommandTest` is `internal` and takes whether the schema engine is available, which `Run` passes from
  `SchemaValidator.IsEngineAvailable` (the NJsonSchema assembly loads). The copy of the tool that the MSBuild package
  bundles leaves the engine out (decision D81) and cannot run `validate`, so there the test is skipped: it is recorded
  with the outcome `NotExecuted` (never `Failed`), `✓`/`✗` is replaced by a `- ... - Skipped` line, and `Run` prints a
  `Skipped: {n}` line in the summary, after `Passed` and only when a test was skipped, so the exit code of
  `--validate` stays 0. The decision rests on whether the assembly loads (a `FileNotFoundException` of
  `Assembly.Load`), never on a path.

**WriteResultsFile**: Serializes `testResults` to `context.ResultsFile`.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Determines the format from the file extension: `.trx` uses `TrxSerializer.Serialize`; `.xml`
uses `JUnitSerializer.Serialize`. Any other extension calls `context.WriteError` with a
descriptive message and returns without writing. Before writing, it calls
`PathHelpers.CreateParentDirectory` so the folder of the results file is created when it does
not exist. Folder-creation and file-write exceptions are caught by a broad
`catch (Exception)` and reported via `context.WriteError`.

**CreateTestResult**: Creates a `TestResult` pre-populated with class and code-base metadata.

- *Parameters*: `string testName`.
- *Returns*: `DemaConsulting.TestResults.TestResult` with `ClassName = "Validation"` and
  `CodeBase = "SbomMark"`.

**FinalizeTestResult**: Sets elapsed duration and appends the result to the collection.

- *Parameters*: `DemaConsulting.TestResults.TestResult test`, `DateTime startTime`,
  `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

**HandleTestException**: Records a test failure from a caught exception.

- *Parameters*: `DemaConsulting.TestResults.TestResult test`, `Context context`,
  `string testName`, `Exception ex`.
- *Returns*: `void`.

Sets `test.Outcome` to `Failed`, records `ex.Message` as `test.ErrorMessage`, and calls
`context.WriteError` with a failure message.

**TemporaryDirectory** (nested class): Manages a temporary directory for test execution.
Implements `IDisposable`. The constructor calls `Directory.CreateDirectory` and wraps
`IOException`, `UnauthorizedAccessException`, and `ArgumentException` in
`InvalidOperationException`. `Dispose` attempts best-effort deletion of the directory tree;
`IOException` and `UnauthorizedAccessException` during cleanup are silently ignored.

#### Error Handling

`Run` throws `ArgumentNullException` if `context` is null. Each test runner wraps its body in
a broad `catch (Exception)` to ensure test-suite robustness: any unexpected exception is
recorded as a test failure via `HandleTestException` and execution continues with the next test.
`WriteResultsFile` catches file-write exceptions and reports them via `context.WriteError`.

An unsupported `context.ResultsFile` extension is treated as a user error: `WriteError` is
called with a descriptive message
(e.g., `"Error: Unsupported results file format '.json'. Use .trx or .xml extension."`) and
the method returns without writing a file, causing `context.ExitCode` to return 1.

#### Dependencies

- **Context** — output channel for header lines, test result lines, and summary totals.
- **Program** — `Program.Run` is called within each test runner to exercise the tool, including the `generate`
  and `report` commands.
- **SbomMarkCore** — `SbomDocument.Load` checks the files that the generation tests write.
- **PathHelpers** — `CreateParentDirectory` creates the folder of the results file.
- **TestResults** (OTS) — `TestResults`, `TestResult`, and `TestOutcome` types for accumulating and
  representing self-validation results, and `TrxSerializer` and `JUnitSerializer`
  (`DemaConsulting.TestResults.IO`) for serializing them to `.trx` and `.xml` files; see
  *TestResults*, the OTS integration design.

#### Callers

- **Program** — calls `Validation.Run(context)` when the `--validate` flag is set.
