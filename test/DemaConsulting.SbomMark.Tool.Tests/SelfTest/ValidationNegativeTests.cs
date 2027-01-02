// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.SelfTest;

namespace DemaConsulting.SbomMark.Tool.Tests.SelfTest;

/// <summary>
///     Unit tests for the negative and edge tests of the Validation class: the tests that prove the tool fails, and
///     fails the right way, where it must.
/// </summary>
public class ValidationNegativeTests
{
    /// <summary>
    ///     The stable names of the negative and edge tests, which requirements and qualification documents cite.
    /// </summary>
    private static readonly string[] NegativeTestNames =
    [
        "SbomMarkTool_GenerateSingleFormats",
        "SbomMarkTool_VerifyDetectsModifiedFile",
        "SbomMarkTool_VerifyDetectsRemovedFile",
        "SbomMarkTool_ExtractRoundTrip",
        "SbomMarkTool_NoEmbeddedSbom",
        "SbomMarkTool_CheckFailsOnFinding",
        "SbomMarkTool_CheckPassesCleanDocument",
        "SbomMarkTool_CheckRejectsBadInput",
        "SbomMarkTool_CheckAndReportBothFormats",
        "SbomMarkTool_UsageErrors",
        "SbomMarkTool_ValidateCommand",
    ];

    /// <summary>
    ///     Test that Run includes every negative and edge test and that each passes.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_PassesNegativeAndEdgeTests()
    {
        // Arrange: a unique log file captures the output of the silent context
        var logFile = Path.Join(Path.GetTempPath(), $"validation_negative_test_{Guid.NewGuid()}.log");
        try
        {
            int exitCode;
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation, which builds a package, changes it, and runs the commands against it
                Validation.Run(context);
                exitCode = context.ExitCode;
            }

            // Assert: every test is listed as passed, and none failed
            var log = File.ReadAllText(logFile);
            Assert.Equal(0, exitCode);
            Assert.All(NegativeTestNames, name => Assert.Contains($"✓ {name} - Passed", log));
            Assert.DoesNotContain("✗", log, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that the validate self-test is skipped, not failed, and is recorded as not executed, when the copy of the
    ///     tool has no schema engine (the tool that the MSBuild package bundles), and that it runs when it has one.
    /// </summary>
    [Fact]
    public void Validation_RunValidateCommandTest_WithoutSchemaEngine_IsSkippedNotFailed()
    {
        // Arrange: a unique log file and an empty result collection
        var logFile = Path.Join(Path.GetTempPath(), $"validation_skip_test_{Guid.NewGuid()}.log");
        try
        {
            var results = new DemaConsulting.TestResults.TestResults { Name = "skip" };
            int exitCode;
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run the test as a copy of the tool without the engine would
                Validation.RunValidateCommandTest(context, results, false);
                exitCode = context.ExitCode;
            }

            // Assert: one result, not executed and not failed, and the exit code stays 0
            var result = Assert.Single(results.Results);
            Assert.Equal("SbomMarkTool_ValidateCommand", result.Name);
            Assert.Equal(DemaConsulting.TestResults.TestOutcome.NotExecuted, result.Outcome);
            Assert.Equal(0, exitCode);
            var log = File.ReadAllText(logFile);
            Assert.Contains("SbomMarkTool_ValidateCommand - Skipped", log, StringComparison.Ordinal);
            Assert.DoesNotContain("✗", log, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that this copy of the tool, which has the schema engine next to it, reports the engine as available, so
    ///     that the self-test of the tool package is never skipped.
    /// </summary>
    [Fact]
    public void SchemaValidator_IsEngineAvailable_ToolWithEngine_IsTrue()
    {
        // Act and assert: the test host of the tool has NJsonSchema
        Assert.True(DemaConsulting.SbomMark.Tool.Commands.SchemaValidator.IsEngineAvailable);
    }

    /// <summary>
    ///     Test that the results file lists every negative and edge test by its stable name, so that a requirements
    ///     file can cite it as evidence.
    /// </summary>
    [Fact]
    public void Validation_Run_WithTrxResultsFile_ListsNegativeAndEdgeTestsByName()
    {
        // Arrange: a unique results file
        var trxFile = Path.Join(Path.GetTempPath(), $"validation_negative_{Guid.NewGuid()}.trx");
        try
        {
            using (var context = Context.Create(["--silent", "--results", trxFile]))
            {
                // Act
                Validation.Run(context);
            }

            // Assert: each test is a named result of the TRX file
            var trx = File.ReadAllText(trxFile);
            Assert.All(NegativeTestNames, name => Assert.Contains($"testName=\"{name}\"", trx, StringComparison.Ordinal));
        }
        finally
        {
            if (File.Exists(trxFile))
            {
                File.Delete(trxFile);
            }
        }
    }
}
