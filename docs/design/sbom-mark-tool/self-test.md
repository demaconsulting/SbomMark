## SelfTest

![SelfTest Structure](SelfTestView.svg)

### Overview

The `SelfTest` subsystem provides the self-validation framework for SbomMarkTool.
It is invoked when the user passes `--validate` on the command line. The subsystem runs a
built-in suite of tests that exercise the tool's own capabilities, prints a pass/fail summary,
and optionally writes the results to a TRX or JUnit XML file for CI/CD integration. The
`SelfTest` subsystem contains one unit: `Validation`. The suite has seventeen tests. Seven prove the main paths: version
display, help display, generation of both formats, generation determinism, the dependency report, package verification
and sidecar extraction. Ten prove the failure paths and the edge cases (D61): generation of each format alone,
verification of a package whose file was replaced or removed, the extraction round trip, a package without an embedded
SBOM, a failing and a passing `check`, bad input to `check`, `check` and `report` of both formats, and usage errors.

### Interfaces

**Validation.Run**: Runs all self-validation tests, prints a summary, and optionally writes a
results file.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts a `Context` argument. Prints a Markdown-formatted heading (depth controlled by
  `context.HeadingDepth`) and a table of environment metadata, executes each test runner (`RunVersionTest`,
  `RunHelpTest`, `RunGenerateTest`, `RunDeterminismTest`, `RunReportTest`, `RunVerifyTest`, `RunExtractTest` and the ten
  negative and edge runners), prints aggregate totals (`Total Tests:`, `Passed:`, `Failed:`), and writes a results file
  if `context.ResultsFile` is set. Calls `context.WriteError` for each failed test and for unsupported results file
  extensions, causing `context.ExitCode` to return 1.
- *Constraints*: Throws `ArgumentNullException` if `context` is null. Each test runner wraps
  its execution in a broad `catch (Exception)` handler so that one test failure does not prevent
  remaining tests from running.

### Design

The `SelfTest` subsystem contains only the `Validation` unit. When `Program.Run` detects the
`--validate` flag, it calls `Validation.Run(context)`. The flow within `Validation.Run` is:

1. `PrintValidationHeader` writes a Markdown heading and a table containing tool version,
   machine name, OS description, .NET runtime description, and timestamp.
2. A `DemaConsulting.TestResults.TestResults` object is constructed to accumulate results.
3. Each test runner creates a `TemporaryDirectory` and invokes `Program.Run` with controlled arguments, then asserts
   the expected outcome. Pass or fail is recorded; any exception is caught and recorded via `HandleTestException` so
   execution continues with the next test. The runners fall into three groups:
   - `RunVersionTest` (`SbomMarkTool_VersionDisplay`) and `RunHelpTest` (`SbomMarkTool_HelpDisplay`) capture the output
     of `--version` and `--help` through `--log` (the log file path is built with `Path.Join`), read the log, and
     assert that it holds a version number or the `Usage:` and `Options:` text.
   - `RunGenerateTest` (`SbomMarkTool_GenerateBothFormats`), `RunDeterminismTest`
     (`SbomMarkTool_GenerateDeterminism`) and `RunReportTest` (`SbomMarkTool_ReportDependencies`) write a small
     fixture package and run `generate` and `report` on it: the SBOMs load in both formats, two runs give identical
     bytes, and the dependency report names the dependency.
   - `RunVerifyTest` (`SbomMarkTool_VerifyPackage`) and `RunExtractTest` (`SbomMarkTool_ExtractSidecars`) run
     `generate --embed` on the fixture package and then `verify`, which must pass and then fail after the package is
     changed, and `extract`, whose CycloneDX file must carry the SHA-512 of the package.
   - The negative and edge runners (below) use the same fixture and prove that the tool fails where it must. Each
     failure test checks the exit code and the code of the error that it writes to its own log (`RunLogged`), so a
     command that fails for the wrong reason does not pass.
4. Totals are printed; `WriteError` is used for the failed count if any tests failed.
5. If `context.ResultsFile` is set, `WriteResultsFile` serializes the results. An unsupported
   file extension causes `WriteError` to be called and no file is written.

The `TemporaryDirectory` nested class manages temporary directory creation and deletion. Its
constructor wraps `IOException`, `UnauthorizedAccessException`, and `ArgumentException` in
`InvalidOperationException`. Its `Dispose` method attempts best-effort deletion; `IOException`
and `UnauthorizedAccessException` during cleanup are silently ignored.
