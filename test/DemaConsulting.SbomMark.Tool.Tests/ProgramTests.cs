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
using DemaConsulting.SbomMark.Tool.Tests.Cli;

namespace DemaConsulting.SbomMark.Tool.Tests;

/// <summary>
///     Unit tests for the Program class.
/// </summary>
[Collection("Sequential")]
public class ProgramTests
{
    /// <summary>
    ///     Test that Run with version flag displays version only.
    /// </summary>
    [Fact]
    public void Program_Run_WithVersionFlag_DisplaysVersionOnly()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--version"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains(Program.Version, output);
            Assert.DoesNotContain("Copyright", output);
            Assert.DoesNotContain("SbomMark version", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with help flag displays usage information, including the `--result` alias of `--results`.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_DisplaysUsageInformation()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
            Assert.Contains("--version", output);
            Assert.Contains("--help", output);
            Assert.Contains("--results, --result <file>", output);
            Assert.Contains($"{HelpCommand.ToolName} help [topic]", output);
            Assert.EndsWith(HelpCommand.Default.Footer, output.TrimEnd());
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that a results file without --validate is a usage error, with exit code 1, no results file and no
    ///     other action, for every spelling of the option and with the other actions.
    /// </summary>
    /// <param name="option">The spelling of the option.</param>
    /// <param name="other">An argument that selects another action, or an empty string for none.</param>
    [Theory]
    [InlineData("--results", "")]
    [InlineData("--result", "")]
    [InlineData("--results", "--version")]
    [InlineData("--results", "--help")]
    public void Program_Main_ResultsWithoutValidate_ReportsUsageErrorAndWritesNothing(string option, string other)
    {
        // Arrange: a results path and a captured console
        var originalOut = Console.Out;
        var originalError = Console.Error;
        var resultsFile = Path.Join(Path.GetTempPath(), $"results_without_validate_{Guid.NewGuid()}.trx");
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            var args = other.Length == 0 ? new[] { option, resultsFile } : [option, resultsFile, other];

            // Act
            var result = Program.Main(args);

            // Assert: a one-line error, exit code 1, no file, and no action ran
            Assert.Equal(1, result);
            Assert.Equal("Error: --results (--result) can only be used with --validate", errWriter.ToString().Trim());
            Assert.False(File.Exists(resultsFile));
            Assert.DoesNotContain("SbomMark version", outWriter.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Run with the help flag after a command displays the help of that command and not the usage of the
    ///     whole tool.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="option">An option that only that command has.</param>
    [Theory]
    [InlineData("generate", "--nupkg")]
    [InlineData("report", "--notices")]
    [InlineData("check", "--fail-on")]
    [InlineData("verify", "--sbom")]
    [InlineData("extract", "--format")]
    public void Program_Run_WithHelpFlagAfterCommand_DisplaysCommandHelp(string command, string option)
    {
        // Arrange: capture the output of a command followed by the help flag
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([command, "--help"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: the options of the command are listed, and the usage of the tool (its option list) is not
            var output = outWriter.ToString();
            Assert.Contains($"{HelpCommand.ToolName} {command}", output);
            Assert.Contains(option, output);
            Assert.DoesNotContain("Options:\n  -v, --version", output.ReplaceLineEndings("\n"));
            Assert.DoesNotContain("--msbuild-diagnostics      Print diagnostics", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with validate flag runs validation.
    /// </summary>
    [Fact]
    public void Program_Run_WithValidateFlag_RunsValidation()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--validate"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Total Tests:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with no arguments displays default behavior.
    /// </summary>
    [Fact]
    public void Program_Run_NoArguments_DisplaysDefaultBehavior()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("SbomMark version", output);
            Assert.Contains("Copyright", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the usage text lists the commands and the response file syntax.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_ListsCommands()
    {
        // Arrange: capture the console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act: print the usage text
            Program.Run(context);

            // Assert: all five commands, the diagnostics option and the response file syntax are listed
            var output = outWriter.ToString();
            Assert.Contains("generate --nupkg", output);
            Assert.Contains("report <sbom|nupkg>", output);
            Assert.Contains("check <sbom|nupkg>", output);
            Assert.Contains("verify <nupkg>", output);
            Assert.Contains("extract <nupkg>", output);
            Assert.Contains("--msbuild-diagnostics", output);
            Assert.Contains("@<file>", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that a command prints no banner, so that its standard output can be a document.
    /// </summary>
    [Fact]
    public void Program_Run_Command_PrintsNoBanner()
    {
        // Arrange: capture the console output; the command fails on a missing file, which is enough to dispatch it
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create(["report", "missing-sbom.json"]);

            // Act: run the report command
            Program.Run(context);

            // Assert: the command ran and reported its error, and nothing but that was printed
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(string.Empty, outWriter.ToString());
            Assert.Contains("error SBM1001:", errWriter.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the check command is dispatched, without the banner.
    /// </summary>
    [Fact]
    public void Program_Run_CheckCommand_IsDispatchedWithoutBanner() => AssertCommandDispatched("check", "missing-sbom.json");

    /// <summary>
    ///     Test that the verify command is dispatched, without the banner.
    /// </summary>
    [Fact]
    public void Program_Run_VerifyCommand_IsDispatchedWithoutBanner() => AssertCommandDispatched("verify", "missing-package.nupkg");

    /// <summary>
    ///     Test that the extract command is dispatched, without the banner.
    /// </summary>
    [Fact]
    public void Program_Run_ExtractCommand_IsDispatchedWithoutBanner() => AssertCommandDispatched("extract", "missing-package.nupkg");

    /// <summary>
    ///     Runs a command on a missing input and asserts that it was dispatched, failed and printed no banner.
    /// </summary>
    /// <param name="command">The command word.</param>
    /// <param name="input">The input that is missing, which is enough to dispatch the command.</param>
    private static void AssertCommandDispatched(string command, string input)
    {
        // Arrange: capture the console output; the command fails on a missing file, which is enough to dispatch it
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            string[] arguments = command == "extract" ? [command, input, "--output", "out"] : [command, input];
            using var context = Context.Create(arguments);

            // Act: run the command
            Program.Run(context);

            // Assert: the command ran and reported an error with exit code 1, and printed no banner
            Assert.Equal(1, context.ExitCode);
            Assert.DoesNotContain("Copyright", $"{outWriter}");
            Assert.Contains("error SBM", $"{errWriter}{outWriter}");
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that version property returns non-empty version string.
    /// </summary>
    [Fact]
    public void Program_Version_ReturnsNonEmptyString()
    {
        // Act: execute the operation being tested
        var version = Program.Version;

        // Assert: verify expected behavior
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Test that Main with invalid arguments returns non-zero exit code.
    /// </summary>
    [Fact]
    public void Program_Main_WithInvalidArgs_ReturnsNonZeroExitCode()
    {
        // Arrange: redirect stderr to suppress error output during test
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with an invalid argument
            var result = Program.Main(["--invalid-argument"]);

            // Assert: invalid arguments produce a non-zero exit code
            Assert.Equal(1, result);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main prints an argument error as exactly 'Error: ' and the intended message.
    /// </summary>
    [Fact]
    public void Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName()
    {
        // Arrange: capture stderr
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with an invalid argument
            var result = Program.Main(["--invalid-argument"]);

            // Assert: exit code 1 and the message carries no "(Parameter 'args')" suffix
            Assert.Equal(1, result);
            Assert.Equal("Error: Unsupported argument '--invalid-argument'", errWriter.ToString().Trim());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main reports a file failure (a log file that cannot be opened) as one 'Error:' line with exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne()
    {
        // Arrange: a file that stands where the folder of the log file must be; capture stderr
        var blockingFile = Path.Join(Path.GetTempPath(), $"program_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with a log file that cannot be created
            var result = Program.Main(["--log", Path.Join(blockingFile, "tool.log")]);

            // Assert: Main's expected-error catch printed one 'Error:' line and returned 1
            var error = errWriter.ToString().Trim();
            Assert.Equal(1, result);
            Assert.StartsWith("Error: Failed to open log file", error);
            Assert.Single(error.Split('\n'));
        }
        finally
        {
            Console.SetError(originalError);
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that Main reports a malformed log path (a NUL character) as one 'Error:' line with exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_LogPathWithNulCharacter_ReportsErrorAndReturnsOne()
    {
        // Arrange: a log path that is not a valid path on any platform; capture stderr
        var logFile = Path.Join(Path.GetTempPath(), "bad\0name.log");
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with the malformed log path
            var result = Program.Main(["--log", logFile]);

            // Assert: the ArgumentException of the malformed path is an expected error, not a crash
            var error = errWriter.ToString().Trim();
            Assert.Equal(1, result);
            Assert.StartsWith("Error: Failed to open log file", error, StringComparison.Ordinal);
            Assert.Single(error.Split('\n'));
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main reports a malformed results path (a NUL character) as an 'Error:' line with exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_ResultsPathWithNulCharacter_ReportsErrorAndReturnsOne()
    {
        // Arrange: a results path that is not a valid path on any platform; capture stdout and stderr
        var resultsFile = Path.Join(Path.GetTempPath(), "bad\0name.trx");
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);

            // Act: invoke Main to run self-validation and write its results to the malformed path
            var result = Program.Main(["--validate", "--results", resultsFile]);

            // Assert: the self-validation ran, and the failed write is reported as an error with exit code 1
            Assert.Equal(1, result);
            Assert.Contains("Total Tests:", outWriter.ToString(), StringComparison.Ordinal);
            Assert.StartsWith("Error: Failed to write results file:", errWriter.ToString().Trim(), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the classification used by Main's expected-error catch includes every argument, file, and
    ///     data failure type.
    /// </summary>
    /// <remarks>
    ///     Only the classification is verified here. Main's catch, stderr format, and exit code are verified
    ///     end to end by the Program_Main_* tests, with an argument failure and a file failure, because the
    ///     template has no real input that raises the other types.
    /// </remarks>
    [Fact]
    public void Program_IsExpectedError_ExpectedFailure_ReturnsTrue()
    {
        // Arrange: one failure of every expected kind, including IOException subclasses
        Exception[] failures =
        [
            new ArgumentException("message"),
            new InvalidOperationException("message"),
            new IOException("message"),
            new FileNotFoundException("message"),
            new DirectoryNotFoundException("message"),
            new UnauthorizedAccessException("message"),
            new NotSupportedException("message"),
            new FormatException("message"),
            new InvalidDataException("message")
        ];

        // Act & Assert: each is classed as an expected error
        Assert.All(failures, failure => Assert.True(Program.IsExpectedError(failure), failure.GetType().Name));
    }

    /// <summary>
    ///     Test that a programming fault is not classed as an expected error.
    /// </summary>
    [Fact]
    public void Program_IsExpectedError_UnexpectedFailure_ReturnsFalse()
    {
        // Arrange: a failure that indicates a defect, not bad input
        var exception = new NullReferenceException("message");

        // Act: classify the failure
        var expected = Program.IsExpectedError(exception);

        // Assert: it is not classed as expected, so it stays on the unexpected-error path
        Assert.False(expected);
    }

    /// <summary>
    ///     Test that Main answers the help verb from the help cards before the options are parsed.
    /// </summary>
    [Fact]
    public void Program_Main_WithHelpVerb_PrintsHelpIndex()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);

            // Act: invoke Main with the help verb, which is not an option
            var result = Program.Main(["help"]);

            // Assert: the topic index is printed without the banner, and the exit code is success
            var output = outWriter.ToString();
            Assert.Equal(0, result);
            HelpCommandTests.AssertIndexListsRootTopics(output);
            Assert.DoesNotContain("Copyright", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short version flag -v displays version.
    /// </summary>
    [Fact]
    public void Program_Run_WithShortVersionFlag_DisplaysVersion()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-v"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains(Program.Version, output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short help flag -h displays usage.
    /// </summary>
    [Fact]
    public void Program_Run_WithShortHelpFlag_DisplaysUsage()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-h"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with short help flag -? displays usage.
    /// </summary>
    [Fact]
    public void Program_Run_WithQuestionMarkFlag_DisplaysUsage()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["-?"]);

            // Act: execute the operation being tested
            Program.Run(context);

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that the validate command is dispatched, without the banner, and that a missing file is a usage error.
    /// </summary>
    [Fact]
    public void Program_Run_ValidateCommand_IsDispatchedWithoutBanner()
    {
        // Arrange: capture the console
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create(["validate"]);

            // Act and assert: the command ran and refused the call without a file, and printed no banner
            var exception = Assert.Throws<ArgumentException>(() => Program.Run(context));
            Assert.Contains("validate requires at least one SBOM file", exception.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("Copyright", $"{outWriter}");
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the exit code of an expected failure is 2 for the validate command and 1 for every other command and
    ///     for arguments without a command, and that self-validation keeps 1.
    /// </summary>
    /// <param name="expected">The expected exit code.</param>
    /// <param name="arguments">The arguments of the failed run.</param>
    [Theory]
    [InlineData(2, "validate")]
    [InlineData(2, "validate", "missing.json")]
    [InlineData(2, "--silent", "validate", "--profile")]
    [InlineData(1, "check")]
    [InlineData(1, "generate", "--nupkg")]
    [InlineData(1, "--validate", "--unknown")]
    [InlineData(1, "--results", "x.trx")]
    [InlineData(1, "transmogrify")]
    [InlineData(1)]
    public void Program_ExitCodeOfExpectedError_Arguments_TwoOnlyForValidate(int expected, params string[] arguments)
    {
        // Act and assert: the exit code follows the command word
        Assert.Equal(expected, Program.ExitCodeOfExpectedError(arguments));
    }
}
