### Validation

#### Verification Approach

`Validation` is verified with unit tests defined in `ValidationTests.cs`. Tests supply a real
`Context` object (not mocked) with controlled arguments and assert on exit codes, output
content, and result files. `Program` and `PathHelpers` also execute their real implementations;
no test doubles are introduced. Temporary directories are used for result file paths to keep
tests isolated.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `Validation.Run` throws `ArgumentNullException` for a null context argument.
- The validation summary output contains "Total Tests:", "Passed:", and "Failed:".
- Every line of the validation information table (header, separator, and rows) has the same
  width, including when a name or value is longer than its column minimum.
- `context.ExitCode` is 0 when all sub-tests pass.
- The generation, determinism, and report tests run and pass.
- The validate self-test is skipped (outcome `NotExecuted`, a `Skipped` line, exit code 0) when the copy of the tool has
  no schema engine, and runs when it has one.
- TRX and JUnit XML result files are created with the correct XML root elements.
- An unsupported result file extension produces no file and an error message on the context.

#### Test Scenarios

**Validation_Run_NullContext_ThrowsArgumentNullException**: `Validation.Run` is called with a
null context argument; an `ArgumentNullException` is thrown, confirming the null guard at the
unit boundary. This scenario is tested by
`Validation_Run_NullContext_ThrowsArgumentNullException`.

**Validation_Run_WithSilentContext_PrintsSummary**: `Validation.Run` is called with a silent
context (output captured separately); the summary contains "Total Tests:", "Passed:", and
"Failed:", confirming the summary is always produced. This scenario is tested by
`Validation_Run_WithSilentContext_PrintsSummary`.

**Validation_Run_InformationTable_AllRowsHaveSameWidth**: `Validation.Run` is called with a silent
context and a log file; the information table in the log has seven rows (header, separator, and
five values, including the time stamp), and every row has the same width. This scenario is tested
by `Validation_Run_InformationTable_AllRowsHaveSameWidth`.

**Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth**:
`Validation.FormatInformationTable` is called with a name longer than the 19-character name
minimum and an 80-character value, longer than the 50-character value minimum; the header,
separator, and both rows have the same width and contain the long entries in full, confirming
that the header and separator widen with the rows. This scenario is tested by
`Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth`.

**Validation_Run_WithSilentContext_ExitCodeIsZero**: `Validation.Run` is called with a silent
context; `context.ExitCode` is 0 after the run, confirming all sub-tests pass in the standard
environment. This scenario is tested by `Validation_Run_WithSilentContext_ExitCodeIsZero`.

**Validation_Run_WithTrxResultsFile_WritesTrxFile**: `Validation.Run` is called with a context
whose `ResultsFile` points to a temporary `.trx` path; a file is created at the specified path
and it contains a `<TestRun` XML element. This scenario is tested by
`Validation_Run_WithTrxResultsFile_WritesTrxFile`.

**Validation_Run_WithResultsFileInMissingFolder_WritesFile**: `Validation.Run` is called with a
context whose `ResultsFile` is a `.trx` path below a folder that does not exist; the folder is
created, the file contains a `<TestRun` XML element, and `context.ExitCode` is 0. This scenario
is tested by `Validation_Run_WithResultsFileInMissingFolder_WritesFile`.

**Validation_Run_WithResultsFolderBlockedByFile_ReportsError**: `Validation.Run` is called with
a silent context, a log file, and a `.trx` results path whose folder name is taken by an
existing file; `context.ExitCode` is 1 and the log contains
`Error: Failed to write results file:`. This scenario is tested by
`Validation_Run_WithResultsFolderBlockedByFile_ReportsError`.

**Validation_Run_WithXmlResultsFile_WritesXmlFile**: `Validation.Run` is called with a context
whose `ResultsFile` points to a temporary `.xml` path; a file is created at the specified path
and it contains a `<testsuites` XML element. This scenario is tested by
`Validation_Run_WithXmlResultsFile_WritesXmlFile`.

**Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile**: `Validation.Run` is called
with a context whose `ResultsFile` has a `.json` extension (unsupported); no file is created,
no exception is thrown, and an error message indicating the unsupported format is written to
the context. This scenario is tested by
`Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile`.

**Validation_Run_WithSilentContext_PassesGenerationAndReportTests**: `Validation.Run` is called with a silent
context and a log file; the log has the `Passed` lines of `SbomMarkTool_GenerateBothFormats`,
`SbomMarkTool_GenerateDeterminism` and `SbomMarkTool_ReportDependencies`, and `context.ExitCode` is 0. This
scenario is tested by `Validation_Run_WithSilentContext_PassesGenerationAndReportTests`.

**Validation_Run_WithSilentContext_PassesVerifyAndExtractTests**: Defined in `ValidationVerifyExtractTests.cs`.
`Validation.Run` is called with a silent context and a log file; the log has the `Passed` lines of
`SbomMarkTool_VerifyPackage` and `SbomMarkTool_ExtractSidecars` (which also checks that the SPDX sidecar keeps the
namespace base of the embedded document), and `context.ExitCode` is 0. This scenario is tested by
`Validation_Run_WithSilentContext_PassesVerifyAndExtractTests`.

**Validation_Run_WithSilentContext_PassesNegativeAndEdgeTests**: Defined in `ValidationNegativeTests.cs`.
`Validation.Run` is called with a silent context and a log file; the log has the `Passed` lines of the eleven negative
and edge tests (`SbomMarkTool_GenerateSingleFormats`, `SbomMarkTool_VerifyDetectsModifiedFile`,
`SbomMarkTool_VerifyDetectsRemovedFile`, `SbomMarkTool_ExtractRoundTrip`, `SbomMarkTool_NoEmbeddedSbom`,
`SbomMarkTool_CheckFailsOnFinding`, `SbomMarkTool_CheckPassesCleanDocument`, `SbomMarkTool_CheckRejectsBadInput`,
`SbomMarkTool_CheckAndReportBothFormats`, `SbomMarkTool_UsageErrors` and `SbomMarkTool_ValidateCommand`), no line is
marked as failed, and `context.ExitCode` is 0. This scenario is tested by
`Validation_Run_WithSilentContext_PassesNegativeAndEdgeTests`.

**Validation_Run_WithTrxResultsFile_ListsNegativeAndEdgeTestsByName**: Defined in `ValidationNegativeTests.cs`.
`Validation.Run` is called with a context whose `ResultsFile` is a `.trx` path; the file names each of the eleven tests
as a result (`testName="..."`), so that a requirements file can cite them. This scenario is tested by
`Validation_Run_WithTrxResultsFile_ListsNegativeAndEdgeTestsByName`.

**Validation_RunValidateCommandTest_WithoutSchemaEngine_IsSkippedNotFailed**: Defined in `ValidationNegativeTests.cs`.
`Validation.RunValidateCommandTest` is called as a copy of the tool without the schema engine would call it (the engine
is not available); the one result of `SbomMarkTool_ValidateCommand` has the outcome `NotExecuted`, the log has a
`Skipped` line and no `✗` line, and the exit code of the context stays 0. This scenario is tested by
`Validation_RunValidateCommandTest_WithoutSchemaEngine_IsSkippedNotFailed`.

**SchemaValidator_IsEngineAvailable_ToolWithEngine_IsTrue**: Defined in `ValidationNegativeTests.cs`. The test host of
the tool has NJsonSchema next to it, so `SchemaValidator.IsEngineAvailable` is true and the self-test of the tool
package is never skipped. This scenario is tested by `SchemaValidator_IsEngineAvailable_ToolWithEngine_IsTrue`.
