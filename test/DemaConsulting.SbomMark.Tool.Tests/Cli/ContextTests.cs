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
using DemaConsulting.SbomMark.Tool.Tests.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests;

/// <summary>
///     Unit tests for the Context class.
/// </summary>
[Collection("Sequential")]
public class ContextTests
{
    /// <summary>
    ///     Test creating a context with no arguments.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ReturnsDefaultContext()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.False(context.Silent);
        Assert.False(context.Validate);
        Assert.Null(context.ResultsFile);
        Assert.Equal(1, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the version flag.
    /// </summary>
    [Fact]
    public void Context_Create_VersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--version"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short version flag.
    /// </summary>
    [Fact]
    public void Context_Create_ShortVersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-v"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the help flag.
    /// </summary>
    [Fact]
    public void Context_Create_HelpFlag_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--help"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -h.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_H_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-h"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -?.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_Question_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-?"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the silent flag.
    /// </summary>
    [Fact]
    public void Context_Create_SilentFlag_SetsSilentTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--silent"]);

        // Assert: verify expected behavior
        Assert.True(context.Silent);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the validate flag.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateFlag_SetsValidateTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--validate"]);

        // Assert: verify expected behavior
        Assert.True(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the results flag.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_SetsResultsFile()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--results", "test.trx"]);

        // Assert: verify expected behavior
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the log flag.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OpensLogFile()
    {
        // Arrange: setup test conditions
        var logFile = Path.GetTempFileName();
        try
        {
            // Act: execute the operation being tested
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: verify expected behavior
            // Verify log file was written
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test message", logContent);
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
    ///     Test creating a context with an unknown argument throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));
        Assert.Contains("Unsupported argument", exception.Message);
    }

    /// <summary>
    ///     Test that an argument error message is exactly the intended text, with no parameter-name suffix.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_MessageHasNoParameterName()
    {
        // Act: parse an unknown argument
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));

        // Assert: the message is the intended text only, as Program prints it to the user
        Assert.Equal("Unsupported argument '--unknown'", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --log value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the log file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log", "--silent"]));

        // Assert: the usual missing-value error is reported instead of taking '--silent' as the file name
        Assert.Equal("--log requires a filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --results value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the results file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results", "--validate"]));

        // Assert: the usual missing-value error is reported
        Assert.Equal("--results requires a results filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that a value starting with '-' that is not an option of the tool is still accepted.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile()
    {
        // Act: give a file name that starts with '-' but is not an option name
        using var context = Context.Create(["--results", "-results.trx"]);

        // Assert: the value is taken as the file name
        Assert.Equal("-results.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --log flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log"]));
        Assert.Contains("--log", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --results flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results"]));
        Assert.Contains("--results", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the --result alias flag (legacy alias for --results).
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_SetsResultsFile()
    {
        // Act: execute the operation using the legacy --result alias
        using var context = Context.Create(["--result", "test.trx"]);

        // Assert: verify --result sets ResultsFile identically to --results
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --result flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--result"]));
        Assert.Contains("--result", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the depth flag.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_SetsHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--depth", "3"]);

        // Assert: verify expected behavior
        Assert.Equal(3, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with no depth flag returns default heading depth of 1.
    /// </summary>
    [Fact]
    public void Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify default depth is 1
        Assert.Equal(1, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --depth flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and non-integer value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "abc"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and zero value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "0"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and value exceeding maximum throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "7"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test WriteLine writes to console output when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteLine does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.DoesNotContain("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteError does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert - error output should be suppressed in silent mode
            var output = errWriter.ToString();
            Assert.DoesNotContain("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError sets exit code to 1.
    /// </summary>
    [Fact]
    public void Context_WriteError_SetsErrorExitCode()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            var output = errWriter.ToString();
            Assert.Contains("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteError_WritesToLogFile()
    {
        // Arrange: setup test conditions
        var logFile = Path.GetTempFileName();
        try
        {
            // Act - use silent to avoid console output; verify the error still goes to the log
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteError("Test error in log");
                Assert.Equal(1, context.ExitCode);
            }

            // Assert - log file should contain the error message
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test error in log", logContent);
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
    ///     Test that the generate command and its options are parsed, with repeated options kept in order.
    /// </summary>
    [Fact]
    public void Context_Create_GenerateCommand_ParsesOptions()
    {
        // Act: parse a generate command line with a repeated option and the flags
        using var context = Context.Create(
        [
            "--silent", "generate", "--nupkg", "a.nupkg", "--assets", "x.json;tfm=net10.0", "--assets", "y.json;tfm=net8.0",
            "--format", "spdx", "--random-identity", "--build-dependencies", "exclude", "--msbuild-diagnostics",
            "--detector", "project-assets", "--detector", "embedded-sbom"
        ]);

        // Assert: the command, the values, the flags and the global options are all known
        Assert.Equal("generate", context.Command);
        Assert.Empty(context.Arguments);
        Assert.Equal("a.nupkg", context.GetOption("--nupkg"));
        Assert.Equal(["x.json;tfm=net10.0", "y.json;tfm=net8.0"], context.GetOptions("--assets"));
        Assert.Equal("y.json;tfm=net8.0", context.GetOption("--assets"));
        Assert.Equal("spdx", context.GetOption("--format"));
        Assert.Equal("exclude", context.GetOption("--build-dependencies"));
        Assert.Equal(["project-assets", "embedded-sbom"], context.GetOptions("--detector"));
        Assert.True(context.HasFlag("--random-identity"));
        Assert.False(context.HasFlag("--conclude-from-declared"));
        Assert.Null(context.GetOption("--output"));
        Assert.Empty(context.GetOptions("--output"));
        Assert.True(context.Silent);
        Assert.True(context.MsbuildDiagnostics);
    }

    /// <summary>
    ///     Test that --detector is a value option: it takes the next argument and does not take another option for its
    ///     value, and it has no value when it is not given.
    /// </summary>
    [Fact]
    public void Context_Create_GenerateDetector_TakesAValue()
    {
        // Act: a detector value, and the option at the end of a command line and before another option
        using var given = Context.Create(["generate", "--nupkg", "a.nupkg", "--detector", "embedded-sbom", "--format", "spdx"]);
        using var absent = Context.Create(["generate", "--nupkg", "a.nupkg"]);
        var atEnd = Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--nupkg", "a.nupkg", "--detector"]));
        var beforeOption = Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--detector", "--format", "spdx"]));

        // Assert
        Assert.Equal(["embedded-sbom"], given.GetOptions("--detector"));
        Assert.Equal("spdx", given.GetOption("--format"));
        Assert.Empty(absent.GetOptions("--detector"));
        Assert.Equal("--detector requires a value", atEnd.Message);
        Assert.Equal("--detector requires a value", beforeOption.Message);
    }

    /// <summary>
    ///     Test that --framework (repeatable) and --runtime are value options of generate only: they take the next
    ///     argument, repeat in order, and are unsupported for the other commands (decision D78).
    /// </summary>
    [Fact]
    public void Context_Create_GenerateFrameworkAndRuntime_ParsesValueOptionsOfGenerateOnly()
    {
        // Act
        using var context = Context.Create(
            ["generate", "--nupkg", "a.nupkg", "--assets", "x.json", "--framework", "net8.0", "--runtime", "win-x64", "--framework", "net10.0,net9.0"]);
        using var absent = Context.Create(["generate", "--nupkg", "a.nupkg"]);
        var atEnd = Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--nupkg", "a.nupkg", "--runtime"]));
        var beforeOption = Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--framework", "--format", "spdx"]));
        var report = Assert.Throws<ArgumentException>(() => Context.Create(["report", "sbom.cdx.json", "--framework", "net10.0"]));

        // Assert
        Assert.Equal(["net8.0", "net10.0,net9.0"], context.GetOptions("--framework"));
        Assert.Equal("win-x64", context.GetOption("--runtime"));
        Assert.Empty(absent.GetOptions("--framework"));
        Assert.Null(absent.GetOption("--runtime"));
        Assert.Equal("--runtime requires a value", atEnd.Message);
        Assert.Equal("--framework requires a value", beforeOption.Message);
        Assert.Equal("Unsupported argument '--framework'", report.Message);
    }

    /// <summary>
    ///     Test that --output-name is a value option of generate only: it takes the next argument exactly as given
    ///     (braces included), and is unsupported for the other commands, including extract (decision D79).
    /// </summary>
    [Fact]
    public void Context_Create_GenerateOutputName_ParsesValueOptionOfGenerateOnly()
    {
        // Act
        using var context = Context.Create(["generate", "--nupkg", "a.nupkg", "--output-name", "{subject}-{version}.{format}", "--output", "out"]);
        using var absent = Context.Create(["generate", "--nupkg", "a.nupkg"]);
        var atEnd = Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--nupkg", "a.nupkg", "--output-name"]));
        var extract = Assert.Throws<ArgumentException>(() => Context.Create(["extract", "a.nupkg", "--output", "out", "--output-name", "x.json"]));

        // Assert
        Assert.Equal("{subject}-{version}.{format}", context.GetOption("--output-name"));
        Assert.Equal("out", context.GetOption("--output"));
        Assert.Null(absent.GetOption("--output-name"));
        Assert.Equal("--output-name requires a value", atEnd.Message);
        Assert.Equal("Unsupported argument '--output-name'", extract.Message);
    }

    /// <summary>
    ///     Test that --verbose is a flag and --conformance-report and --conformance-fail-on are value options of generate
    ///     only, so that they are unsupported for the other commands, including check, which prints every finding anyway
    ///     (decision D80).
    /// </summary>
    [Fact]
    public void Context_Create_GenerateConformanceOutput_ParsesOptionsOfGenerateOnly()
    {
        // Act
        using var context = Context.Create(["generate", "--nupkg", "a.nupkg", "--verbose", "--conformance-report", "r.json", "--conformance-fail-on", "warning"]);
        using var absent = Context.Create(["generate", "--nupkg", "a.nupkg"]);
        var atEnd = Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--nupkg", "a.nupkg", "--conformance-report"]));
        var check = Assert.Throws<ArgumentException>(() => Context.Create(["check", "a.json", "--verbose"]));
        var report = Assert.Throws<ArgumentException>(() => Context.Create(["report", "a.json", "--conformance-fail-on", "error"]));

        // Assert
        Assert.True(context.HasFlag("--verbose"));
        Assert.Equal("r.json", context.GetOption("--conformance-report"));
        Assert.Equal("warning", context.GetOption("--conformance-fail-on"));
        Assert.False(absent.HasFlag("--verbose"));
        Assert.Null(absent.GetOption("--conformance-report"));
        Assert.Null(absent.GetOption("--conformance-fail-on"));
        Assert.Equal("--conformance-report requires a value", atEnd.Message);
        Assert.Equal("Unsupported argument '--verbose'", check.Message);
        Assert.Equal("Unsupported argument '--conformance-fail-on'", report.Message);
    }

    /// <summary>
    ///     Test that --exclude-package is a value option that repeats in order and --exclude-implicit-packages is a flag
    ///     that takes no value, so the package list that follows it is not swallowed (decision D75).
    /// </summary>
    [Fact]
    public void Context_Create_GenerateExcludePackages_ParsesValueOptionAndFlag()
    {
        // Act
        using var context = Context.Create(
            ["generate", "--nupkg", "a.nupkg", "--exclude-package", "NETStandard.Library", "--exclude-implicit-packages", "--exclude-package", "Other.Package"]);
        using var absent = Context.Create(["generate", "--nupkg", "a.nupkg"]);
        var atEnd = Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--nupkg", "a.nupkg", "--exclude-package"]));

        // Assert
        Assert.Equal(["NETStandard.Library", "Other.Package"], context.GetOptions("--exclude-package"));
        Assert.True(context.HasFlag("--exclude-implicit-packages"));
        Assert.Empty(absent.GetOptions("--exclude-package"));
        Assert.False(absent.HasFlag("--exclude-implicit-packages"));
        Assert.Equal("--exclude-package requires a value", atEnd.Message);
    }

    /// <summary>
    ///     Test that the report command takes its input as a positional argument and --build-dependencies as a flag.
    /// </summary>
    [Fact]
    public void Context_Create_ReportCommand_ParsesInputAndFlags()
    {
        // Act: parse a report command line with a global option before the command
        using var context = Context.Create(
            ["--depth", "2", "report", "sbom.cdx.json", "--build-dependencies", "--third-party-only", "--purl", "--group", "license"]);

        // Assert: the input, the flags and the global depth are known; --build-dependencies has no value here
        Assert.Equal("report", context.Command);
        Assert.Equal(["sbom.cdx.json"], context.Arguments);
        Assert.True(context.HasFlag("--build-dependencies"));
        Assert.True(context.HasFlag("--third-party-only"));
        Assert.True(context.HasFlag("--purl"));
        Assert.Equal("license", context.GetOption("--group"));
        Assert.Equal(2, context.HeadingDepth);
    }

    /// <summary>
    ///     Test that an unknown command is an argument error that names the command.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownCommand_ThrowsArgumentException()
    {
        // Act: give a word that is not a command
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--silent", "deploy"]));

        // Assert: the message names the word
        Assert.Equal("Unknown command 'deploy'", exception.Message);
    }

    /// <summary>
    ///     Test that an option of a command is unsupported without that command, and for the other command.
    /// </summary>
    [Fact]
    public void Context_Create_CommandOptionOutsideItsCommand_ThrowsArgumentException()
    {
        // Act and assert: --nupkg belongs to generate only, and --notices to report only
        Assert.Equal(
            "Unsupported argument '--nupkg'",
            Assert.Throws<ArgumentException>(() => Context.Create(["--nupkg", "a.nupkg"])).Message);
        Assert.Equal(
            "Unsupported argument '--nupkg'",
            Assert.Throws<ArgumentException>(() => Context.Create(["report", "--nupkg", "a.nupkg"])).Message);
        Assert.Equal(
            "Unsupported argument '--notices'",
            Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--notices"])).Message);
    }

    /// <summary>
    ///     Test that a command option without its value, or with another option in its place, is a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_CommandOptionWithoutValue_ThrowsArgumentException()
    {
        // Act and assert: no value at the end, and an option of the tool where the value belongs
        Assert.Equal(
            "--nupkg requires a value",
            Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--nupkg"])).Message);
        Assert.Equal(
            "--output requires a value",
            Assert.Throws<ArgumentException>(() => Context.Create(["report", "a.json", "--output", "--silent"])).Message);
    }

    /// <summary>
    ///     Test that a second positional argument of generate is unsupported.
    /// </summary>
    [Fact]
    public void Context_Create_GenerateCommand_PositionalArgument_ThrowsArgumentException()
    {
        // Act and assert: generate takes options only
        Assert.Equal(
            "Unsupported argument 'extra'",
            Assert.Throws<ArgumentException>(() => Context.Create(["generate", "extra"])).Message);
    }

    /// <summary>
    ///     Test that the arguments of a response file replace the @ argument, with comments and blank lines ignored.
    /// </summary>
    [Fact]
    public void Context_Create_ResponseFile_ExpandsArguments()
    {
        // Arrange: a response file with a comment, a blank line, indentation and a value with blanks
        using var folder = new TestFolder();
        var responseFile = folder.Combine("report.rsp");
        File.WriteAllLines(
            responseFile,
            ["# the report", "report", "  sbom file.json  ", string.Empty, "--title", "My Report Title", "--third-party-only"]);

        // Act: parse the response file between other arguments
        using var context = Context.Create(["--silent", $"@{responseFile}", "--group", "supplier"]);

        // Assert: the lines are single arguments, trimmed, and the arguments around the file are kept
        Assert.True(context.Silent);
        Assert.Equal("report", context.Command);
        Assert.Equal(["sbom file.json"], context.Arguments);
        Assert.Equal("My Report Title", context.GetOption("--title"));
        Assert.True(context.HasFlag("--third-party-only"));
        Assert.Equal("supplier", context.GetOption("--group"));
    }

    /// <summary>
    ///     Test that a response file can name another one, relative to the folder of the file that names it.
    /// </summary>
    [Fact]
    public void Context_Create_ResponseFile_Nested_ResolvesRelativeToContainingFile()
    {
        // Arrange: an outer file in a subfolder that names an inner file next to it
        using var folder = new TestFolder();
        Directory.CreateDirectory(folder.Combine("rsp"));
        File.WriteAllLines(folder.Combine(Path.Join("rsp", "inner.rsp")), ["--title", "Inner"]);
        File.WriteAllLines(folder.Combine(Path.Join("rsp", "outer.rsp")), ["report", "a.json", "@inner.rsp"]);

        // Act: parse from a different current folder
        using var context = Context.Create([$"@{folder.Combine(Path.Join("rsp", "outer.rsp"))}"]);

        // Assert: the inner file was found and expanded in place
        Assert.Equal("report", context.Command);
        Assert.Equal("Inner", context.GetOption("--title"));
    }

    /// <summary>
    ///     Test that a missing response file is an argument error that names the file.
    /// </summary>
    [Fact]
    public void Context_Create_ResponseFile_Missing_ThrowsArgumentException()
    {
        // Act: name a response file that does not exist
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["@missing-response-file.rsp"]));

        // Assert: the message names the file
        Assert.Equal("Response file 'missing-response-file.rsp' was not found", exception.Message);
    }

    /// <summary>
    ///     Test that a response file that names itself is stopped by the nesting limit.
    /// </summary>
    [Fact]
    public void Context_Create_ResponseFile_NamesItself_ThrowsArgumentException()
    {
        // Arrange: a response file that includes itself
        using var folder = new TestFolder();
        var responseFile = folder.Combine("loop.rsp");
        File.WriteAllLines(responseFile, ["--silent", "@loop.rsp"]);

        // Act: parse it
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([$"@{responseFile}"]));

        // Assert: the message says that it is nested too deeply
        Assert.Contains("nested more than", exception.Message);
    }

    /// <summary>
    ///     Test that @@ gives a literal argument that starts with @, and that a bare @ is an error.
    /// </summary>
    [Fact]
    public void Context_Create_AtSignArguments_LiteralAndBare()
    {
        // Act: a literal @ value is not a response file
        using var context = Context.Create(["report", "a.json", "--title", "@@home"]);

        // Assert: the first @ is removed; a bare @ names no file
        Assert.Equal("@home", context.GetOption("--title"));
        Assert.Equal("@ requires a response file name", Assert.Throws<ArgumentException>(() => Context.Create(["@"])).Message);
    }

    /// <summary>
    ///     Test that an error diagnostic is written as an error line and sets the exit code.
    /// </summary>
    [Fact]
    public void Context_WriteDiagnostic_Error_WritesErrorLineAndSetsExitCode()
    {
        // Arrange: the error of loading a file that does not exist
        using var folder = new TestFolder();
        var diagnostic = Assert.Throws<SbomException>(() => SbomDocument.Load(folder.Combine("missing.json"))).Diagnostics[0];
        var logFile = folder.Combine("context.log");

        // Act: write it plainly and in the MSBuild format
        using (var plain = Context.Create(["--silent", "--log", logFile]))
        {
            plain.WriteDiagnostic(diagnostic);
            Assert.Equal(1, plain.ExitCode);
        }

        var plainLog = File.ReadAllText(logFile);
        using (var msbuild = Context.Create(["--silent", "--msbuild-diagnostics", "--log", logFile]))
        {
            msbuild.WriteDiagnostic(diagnostic);
            Assert.Equal(1, msbuild.ExitCode);
        }

        var msbuildLog = File.ReadAllText(logFile);

        // Assert: the plain line starts with the severity, the MSBuild line with the origin, and both end with the location
        Assert.StartsWith("error SBM1001: ", plainLog);
        Assert.StartsWith("SbomMark : error SBM1001: ", msbuildLog);
        Assert.Contains("missing.json", msbuildLog);
    }

    /// <summary>
    ///     Test that an error with a code that the tool found itself is written as an error line, in the MSBuild format
    ///     when requested, and sets the exit code.
    /// </summary>
    [Fact]
    public void Context_WriteCodedError_PlainAndMsbuild_WritesErrorLineAndSetsExitCode()
    {
        // Arrange
        using var folder = new TestFolder();
        var logFile = folder.Combine("context.log");

        // Act: write it plainly and in the MSBuild format
        using (var plain = Context.Create(["--silent", "--log", logFile]))
        {
            Assert.Equal(0, plain.ExitCode);
            plain.WriteCodedError("SBM6001", "The package has no embedded SBOM (a.nupkg)");
            Assert.Equal(1, plain.ExitCode);
        }

        var plainLog = File.ReadAllText(logFile);
        using (var msbuild = Context.Create(["--silent", "--msbuild-diagnostics", "--log", logFile]))
        {
            msbuild.WriteCodedError("SBM6001", "The package has no embedded SBOM (a.nupkg)");
            Assert.Equal(1, msbuild.ExitCode);
            Assert.Throws<ArgumentNullException>(() => msbuild.WriteCodedError(null!, "message"));
            Assert.Throws<ArgumentNullException>(() => msbuild.WriteCodedError("SBM6001", null!));
        }

        var msbuildLog = File.ReadAllText(logFile);

        // Assert: the same shape as the line of a diagnostic
        Assert.Equal("error SBM6001: The package has no embedded SBOM (a.nupkg)", plainLog.Trim());
        Assert.Equal("SbomMark : error SBM6001: The package has no embedded SBOM (a.nupkg)", msbuildLog.Trim());
    }

    /// <summary>
    ///     Test that a warning diagnostic leaves the exit code alone and can be directed to the error output.
    /// </summary>
    [Fact]
    public void Context_WriteDiagnostic_Warning_KeepsExitCodeZeroAndHonorsErrorStream()
    {
        // Arrange: a generation result with a warning, from a package without a license
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, declareLicense: false);
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = fixture.Package,
            PackageFolders = [fixture.PackagesFolder],
            Assets = [new SbomAssetsBinding { Path = fixture.Assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = GenerationFixture.Timestamp
        });
        var warning = result.Diagnostics.First(d => d.Severity == SbomSeverity.Warning);
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: write the warning to the output and then to the error output
            context.WriteDiagnostic(warning);
            var afterOutput = (outWriter.ToString(), errWriter.ToString());
            context.WriteDiagnostic(warning, useErrorStream: true);

            // Assert: the first went to the output, the second to the error output, and neither failed the run
            Assert.StartsWith("warning SBM", afterOutput.Item1);
            Assert.Equal(string.Empty, afterOutput.Item2);
            Assert.StartsWith("warning SBM", errWriter.ToString());
            Assert.Equal(afterOutput.Item1, outWriter.ToString());
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test creating a context with --log flag pointing to an invalid path throws InvalidOperationException.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException()
    {
        // Arrange: a path that cannot be opened as a file (directory or invalid characters)
        // Use a directory path so it cannot be opened as a file
        var invalidLogPath = Path.GetTempPath(); // temp directory itself, not a file

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", invalidLogPath]));
    }

    /// <summary>
    ///     Test that --log creates the folder of the log file when it does not exist.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_MissingFolder_CreatesLogFile()
    {
        // Arrange: a log file path below a folder that does not exist
        var rootDir = Path.Join(Path.GetTempPath(), $"context_test_{Guid.NewGuid()}");
        var logFile = Path.Join(rootDir, "missing", "output.log");
        try
        {
            // Act: open the log and write to it
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
            }

            // Assert: the folder and the log file were created
            Assert.Contains("Test message", File.ReadAllText(logFile));
        }
        finally
        {
            if (Directory.Exists(rootDir))
            {
                Directory.Delete(rootDir, true);
            }
        }
    }

    /// <summary>
    ///     Test that --log reports an InvalidOperationException when the folder of the log file cannot be created.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException()
    {
        // Arrange: a file that stands where the folder of the log file must be
        var blockingFile = Path.Join(Path.GetTempPath(), $"context_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            // Act & Assert: the usual log-open error is reported
            var exception = Assert.Throws<InvalidOperationException>(() =>
                Context.Create(["--log", Path.Join(blockingFile, "output.log")]));
            Assert.StartsWith("Failed to open log file", exception.Message);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that the check command is parsed with its input, repeated options and global options in any position.
    /// </summary>
    [Fact]
    public void Context_Create_CheckCommand_ParsesInputAndOptions()
    {
        // Act: a global option before the command, and the options of the command after it
        using var context = Context.Create(["--silent", "check", "a.json", "--profile", "ntia-2021", "--policy", "p.yaml", "--profile", "bsi-tr-03183-2", "--depth", "3"]);

        // Assert: the command, its input, its repeated and single options, and the global options
        Assert.Equal("check", context.Command);
        Assert.Equal(["a.json"], context.Arguments);
        Assert.Equal(["ntia-2021", "bsi-tr-03183-2"], context.GetOptions("--profile"));
        Assert.Equal("bsi-tr-03183-2", context.GetOption("--profile"));
        Assert.Equal("p.yaml", context.GetOption("--policy"));
        Assert.Null(context.GetOption("--report"));
        Assert.Empty(context.GetOptions("--report"));
        Assert.False(context.HasFlag("--anything"));
        Assert.True(context.Silent);
        Assert.Equal(3, context.HeadingDepth);
    }

    /// <summary>
    ///     Test that <c>--include-excluded</c> is a flag of the check command (it takes no value, so the input after it
    ///     stays an input) and that the other commands refuse it.
    /// </summary>
    [Fact]
    public void Context_Parse_CheckIncludeExcluded_IsAFlag()
    {
        // Act: the flag before the input, and without the flag
        using var flagged = Context.Create(["check", "--include-excluded", "a.json"]);
        using var plain = Context.Create(["check", "a.json"]);

        // Assert: the flag is set and the input is kept; the generate and verify commands do not know it
        Assert.True(flagged.HasFlag("--include-excluded"));
        Assert.Equal(["a.json"], flagged.Arguments);
        Assert.False(plain.HasFlag("--include-excluded"));
        Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--include-excluded"]));
        Assert.Throws<ArgumentException>(() => Context.Create(["verify", "a.nupkg", "--include-excluded"]));
    }

    /// <summary>
    ///     Test that <c>--conformance-include-excluded</c> is a flag of the generate command and that the check command
    ///     refuses it.
    /// </summary>
    [Fact]
    public void Context_Parse_GenerateConformanceIncludeExcluded_IsAFlag()
    {
        // Act: the flag between two value options
        using var context = Context.Create(["generate", "--conformance", "ntia-2021", "--conformance-include-excluded", "--format", "spdx"]);

        // Assert: the flag is set, and the options around it keep their values
        Assert.True(context.HasFlag("--conformance-include-excluded"));
        Assert.Equal("ntia-2021", context.GetOption("--conformance"));
        Assert.Equal("spdx", context.GetOption("--format"));
        Assert.Throws<ArgumentException>(() => Context.Create(["check", "a.json", "--conformance-include-excluded"]));
    }

    /// <summary>
    ///     Test that <c>--subject-license</c>, <c>--subject-purl</c> and <c>--subject-url</c> are value options of the
    ///     generate command, whose values reach the command unchanged, and that the other commands refuse them.
    /// </summary>
    [Fact]
    public void Context_Parse_GenerateSubjectOptions_AreValueOptions()
    {
        // Act: the options between other options
        using var context = Context.Create(
        [
            "generate", "--folder", "publish", "--subject-license", "MIT OR Apache-2.0",
            "--subject-purl", "pkg:github/demaconsulting/dotnettoolwrapper@1.0.0", "--format", "spdx",
            "--subject-url", "https://github.com/demaconsulting/DotnetToolWrapper"
        ]);

        // Assert: the values are kept, and the options around them keep theirs
        Assert.Equal("MIT OR Apache-2.0", context.GetOption("--subject-license"));
        Assert.Equal("pkg:github/demaconsulting/dotnettoolwrapper@1.0.0", context.GetOption("--subject-purl"));
        Assert.Equal("https://github.com/demaconsulting/DotnetToolWrapper", context.GetOption("--subject-url"));
        Assert.Equal("spdx", context.GetOption("--format"));
        Assert.Throws<ArgumentException>(() => Context.Create(["check", "a.json", "--subject-license", "MIT"]));
        Assert.Throws<ArgumentException>(() => Context.Create(["report", "a.json", "--subject-purl", "pkg:generic/a@1"]));
    }

    /// <summary>
    ///     Test that <c>--upstream-conformance</c> is a value option of the generate and the check commands, and that the
    ///     other commands refuse it (decision D69).
    /// </summary>
    [Fact]
    public void Context_Parse_UpstreamConformanceOption_AcceptedForGenerateAndCheck()
    {
        // Act: the option between other options, in both commands
        using var generate = Context.Create(["generate", "--conformance", "ntia-2021", "--upstream-conformance", "error", "--format", "spdx"]);
        using var check = Context.Create(["check", "a.json", "--upstream-conformance", "ignore", "--fail-on", "error"]);

        // Assert: the value is kept, and the options around it keep theirs
        Assert.Equal("error", generate.GetOption("--upstream-conformance"));
        Assert.Equal("spdx", generate.GetOption("--format"));
        Assert.Equal("ignore", check.GetOption("--upstream-conformance"));
        Assert.Equal("error", check.GetOption("--fail-on"));
        Assert.Throws<ArgumentException>(() => Context.Create(["report", "a.json", "--upstream-conformance", "warn"]));
        Assert.Throws<ArgumentException>(() => Context.Create(["verify", "a.nupkg", "--upstream-conformance", "warn"]));
    }

    /// <summary>
    ///     Test that <c>--conclude-license</c> is a repeatable value option of the generate command, whose percent-encoded
    ///     values (which hold <c>&amp;</c> and <c>=</c> as separators) reach the command unchanged, and that the other
    ///     commands refuse it.
    /// </summary>
    [Fact]
    public void Context_Parse_GenerateConcludeLicense_IsRepeatableValueOption()
    {
        // Arrange
        const string first = "id=Example.Library&version=2.1.0&license=MIT&reason=Checked%20a%3Bb%20%26%20c%3Dd%20at%20100%25";
        const string second = "id=Example.Other&license=Apache-2.0&reason=Reviewed";

        // Act: two values around another option
        using var context = Context.Create(["generate", "--conclude-license", first, "--format", "spdx", "--conclude-license", second]);

        // Assert
        Assert.Equal([first, second], context.GetOptions("--conclude-license"));
        Assert.Equal("spdx", context.GetOption("--format"));
        Assert.Throws<ArgumentException>(() => Context.Create(["check", "a.json", "--conclude-license", first]));
        Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--conclude-license"]));
    }

    /// <summary>
    ///     Test that <c>--waive</c> is a repeatable value option of the generate and check commands, whose percent-encoded
    ///     values (which hold <c>&amp;</c> and <c>=</c> as separators) reach the command unchanged, and that the other
    ///     commands refuse it.
    /// </summary>
    [Fact]
    public void Context_Parse_GenerateWaive_IsRepeatableValueOption()
    {
        // Arrange
        const string first = "rule=SBM7001&component=Example.Library&reason=Checked%20a%3Bb%20%26%20c%3Dd&until=2027-06-30";
        const string second = "rule=SBM7004&component=subject&reason=Reviewed&reviewed-by=build-team";

        // Act: two values around another option
        using var context = Context.Create(["generate", "--waive", first, "--format", "spdx", "--waive", second]);
        using var check = Context.Create(["check", "a.json", "--waive", first, "--decoration", "a.yaml", "--waive", second, "--decoration", "b.yaml", "--variable", "a=b", "--variable-file", "v.yaml"]);

        // Assert
        Assert.Equal([first, second], context.GetOptions("--waive"));
        Assert.Equal("spdx", context.GetOption("--format"));
        Assert.Equal([first, second], check.GetOptions("--waive"));
        Assert.Equal(["a.yaml", "b.yaml"], check.GetOptions("--decoration"));
        Assert.Equal(["a=b"], check.GetOptions("--variable"));
        Assert.Equal(["v.yaml"], check.GetOptions("--variable-file"));
        Assert.Throws<ArgumentException>(() => Context.Create(["verify", "a.nupkg", "--waive", first]));
        Assert.Throws<ArgumentException>(() => Context.Create(["report", "a.json", "--decoration", "a.yaml"]));
        Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--waive"]));
    }

    /// <summary>
    ///     Test that the verify command is parsed with its package input and its --sbom option.
    /// </summary>
    [Fact]
    public void Context_Create_VerifyCommand_ParsesInputAndSbomOption()
    {
        // Act: parse the verify command
        using var context = Context.Create(["verify", "a.nupkg", "--sbom", "b.json"]);

        // Assert: the command, its input and its option
        Assert.Equal("verify", context.Command);
        Assert.Equal(["a.nupkg"], context.Arguments);
        Assert.Equal("b.json", context.GetOption("--sbom"));
        Assert.Throws<ArgumentException>(() => Context.Create(["verify", "a.nupkg", "--format", "spdx"]));
    }

    /// <summary>
    ///     Test that the extract command is parsed with its package input and its --output, --format and
    ///     --namespace-base options.
    /// </summary>
    [Fact]
    public void Context_Create_ExtractCommand_ParsesInputAndOptions()
    {
        // Act: parse the extract command
        using var context = Context.Create(["extract", "a.nupkg", "--output", "out", "--format", "spdx", "--namespace-base", "https://example.com/sbom"]);

        // Assert: the command, its input and its options
        Assert.Equal("extract", context.Command);
        Assert.Equal(["a.nupkg"], context.Arguments);
        Assert.Equal("out", context.GetOption("--output"));
        Assert.Equal("spdx", context.GetOption("--format"));
        Assert.Equal("https://example.com/sbom", context.GetOption("--namespace-base"));
        Assert.Throws<ArgumentException>(() => Context.Create(["extract", "a.nupkg", "--sbom", "b.json"]));
    }

    /// <summary>
    ///     Test that an unknown command, a command option before the command, a command option without its value and an
    ///     option of no command are rejected.
    /// </summary>
    [Fact]
    public void Context_Create_CommandErrors_ThrowArgumentException()
    {
        // Act and assert: each mistake is an ArgumentException with its reason
        Assert.Equal("Unknown command 'deploy'", Assert.Throws<ArgumentException>(() => Context.Create(["deploy", "a.json"])).Message);
        Assert.Equal("Unsupported argument '--profile'", Assert.Throws<ArgumentException>(() => Context.Create(["--profile", "x", "check"])).Message);
        Assert.Equal("--policy requires a value", Assert.Throws<ArgumentException>(() => Context.Create(["check", "a.json", "--policy"])).Message);
        Assert.Equal("--policy requires a value", Assert.Throws<ArgumentException>(() => Context.Create(["check", "--policy", "--silent"])).Message);
        Assert.Equal("Unsupported argument '--nupkg'", Assert.Throws<ArgumentException>(() => Context.Create(["check", "a.json", "--nupkg", "b"])).Message);
    }

    /// <summary>
    ///     Test that a diagnostic is formatted with its severity, code, message, location and clause, and that an error
    ///     diagnostic makes the exit code 1.
    /// </summary>
    [Fact]
    public void Context_WriteDiagnostic_ErrorAndWarning_FormattedAndExitCodeSet()
    {
        // Arrange: the diagnostics of a missing policy (an error) and a failed rule (a warning)
        var error = Assert.Throws<SbomException>(() => SbomDocument.Load("missing-" + Guid.NewGuid().ToString("N") + ".json")).Diagnostics[0];
        using var good = new Commands.CheckFixtures();
        var warning = SbomDocument.Load(good.WriteDeficient()).Check(new SbomCheckOptions { Profiles = ["bsi-tr-03183-2"] })
            .First(d => d.Code == "SBM7202");
        using var context = Context.Create(["--silent"]);

        // Act: write the warning, then the error
        context.WriteDiagnostic(warning);
        var afterWarning = context.ExitCode;
        context.WriteDiagnostic(error);

        // Assert: the warning keeps the exit code, the error sets it, and the line shapes are as documented
        Assert.Equal(0, afterWarning);
        Assert.Equal(1, context.ExitCode);
        Assert.Equal("warning SBM7202: The SBOM has no timestamp. [BSI TR-03183-2 v2.1.0, 5.2.1 (Timestamp)]", Context.FormatDiagnostic(warning));
        Assert.StartsWith("error SBM1001:", Context.FormatDiagnostic(error), StringComparison.Ordinal);
        Assert.EndsWith(")", Context.FormatDiagnostic(error), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the validate command takes its files as positional arguments and <c>--profile</c> as a repeatable
    ///     value option, and that the options of the other commands are not accepted.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateCommand_ParsesFilesAndProfiles()
    {
        // Act: parse a validate command with two files and two profile values
        using var context = Context.Create(["validate", "a.cdx.json", "--profile", "ntia-2021", "b.spdx.json", "--profile", "cisa-2025;bsi-tr-03183-2"]);

        // Assert: the command, the files in order and the profile values in order
        Assert.Equal("validate", context.Command);
        Assert.Equal(["a.cdx.json", "b.spdx.json"], context.Arguments);
        Assert.Equal(["ntia-2021", "cisa-2025;bsi-tr-03183-2"], context.GetOptions("--profile"));
        Assert.Equal(0, context.ExitCode);
        Assert.Throws<ArgumentException>(() => Context.Create(["validate", "a.json", "--policy", "p.yaml"]));
        Assert.Throws<ArgumentException>(() => Context.Create(["validate", "a.json", "--profile"]));
        Assert.Throws<ArgumentException>(() => Context.Create(["generate", "--profile", "ntia-2021"]));
    }

    /// <summary>
    ///     Test that the command of arguments is found without a context and without failing: the command word decides,
    ///     global options and response files are followed, and invalid arguments name no command.
    /// </summary>
    /// <param name="expected">The expected command, or null.</param>
    /// <param name="arguments">The arguments.</param>
    [Theory]
    [InlineData("validate", "validate")]
    [InlineData("validate", "validate", "--unknown")]
    [InlineData("validate", "--silent", "validate", "a.json")]
    [InlineData("validate", "--log", "run.log", "validate")]
    [InlineData("check", "check", "validate")]
    [InlineData(null, "--unknown", "validate")]
    [InlineData(null, "transmogrify", "validate")]
    [InlineData(null, "--validate")]
    [InlineData(null, "@missing-response-file.rsp")]
    public void Context_TryFindCommand_Arguments_ReturnsCommandOrNull(string? expected, params string[] arguments)
    {
        // Act and assert: the command word, or null when the arguments name none or are invalid
        Assert.Equal(expected, Context.TryFindCommand(arguments));
    }

    /// <summary>
    ///     Test that the command inside a response file is found.
    /// </summary>
    [Fact]
    public void Context_TryFindCommand_ResponseFile_FollowsTheFile()
    {
        // Arrange: a response file with the validate command
        var file = Path.Join(Path.GetTempPath(), $"context_test_{Guid.NewGuid()}.rsp");
        File.WriteAllText(file, "--silent\nvalidate\na.json\n");
        try
        {
            // Act and assert: the command is found in the file
            Assert.Equal("validate", Context.TryFindCommand(["@" + file]));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
