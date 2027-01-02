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

using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.Tests.Cli;
using DemaConsulting.SbomMark.Tool.Tests.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests;

/// <summary>
///     System-level integration tests that run the SbomMark application via dotnet.
/// </summary>
[Collection("Sequential")]
public class IntegrationTests
{
    private readonly string _dllPath;

    /// <summary>
    ///     Initialize test by locating the SbomMark DLL.
    /// </summary>
    public IntegrationTests()
    {
        // The DLL should be in the same directory as the test assembly
        // because the test project references the main project
        var baseDir = AppContext.BaseDirectory;
        _dllPath = Path.Join(baseDir, "DemaConsulting.SbomMark.Tool.dll");

        Assert.True(File.Exists(_dllPath), $"Could not find SbomMark DLL at {_dllPath}");
    }

    /// <summary>
    ///     Test that version flag outputs version information.
    /// </summary>
    [Fact]
    public void SbomMarkTool_VersionFlag_Provided_OutputsVersion()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with version flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--version");

        // Assert: version string is printed; no banner or errors
        Assert.Equal(0, exitCode);
        Assert.Matches(@"\d+\.\d+\.\d+", output);
        Assert.DoesNotContain("Error", output);
        Assert.DoesNotContain("Copyright", output);
    }

    /// <summary>
    ///     Test that help flag outputs usage information.
    /// </summary>
    [Fact]
    public void SbomMarkTool_HelpFlag_Provided_OutputsUsageInformation()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with help flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--help");

        // Assert: usage text contains required sections and key flags
        Assert.Equal(0, exitCode);
        Assert.Contains("Usage:", output);
        Assert.Contains("Options:", output);
        Assert.Contains("--version", output);
        Assert.Contains("--help", output);
    }

    /// <summary>
    ///     Test that no arguments displays the tool banner and runs default logic.
    /// </summary>
    [Fact]
    public void SbomMarkTool_NoArguments_Invoked_DisplaysBanner()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with no arguments
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath);

        // Assert: banner is displayed with tool name and copyright; exit code is success
        Assert.Equal(0, exitCode);
        Assert.Contains("SbomMark version", output);
        Assert.Contains("Copyright", output);
    }

    /// <summary>
    ///     Test that validate flag runs self-validation and outputs summary.
    /// </summary>
    [Fact]
    public void SbomMarkTool_ValidateFlag_Provided_RunsValidation()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with validate flag
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--validate");

        // Assert: validation summary is present; exit code is success
        Assert.Equal(0, exitCode);
        Assert.Contains("Total Tests:", output);
        Assert.Contains("Passed:", output);
    }

    /// <summary>
    ///     Test that validate with --results flag generates a TRX file.
    /// </summary>
    [Fact]
    public void SbomMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile()
    {
        // Arrange: temporary TRX results file path
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.trx");

        try
        {
            // Act: run validation with TRX results output
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: results file is created with valid TRX structure
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created");

            var trxContent = File.ReadAllText(resultsFile);
            Assert.Contains("<TestRun", trxContent);
            Assert.Contains("</TestRun>", trxContent);
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that validate with --result (legacy alias) flag generates a results file.
    /// </summary>
    [Fact]
    public void SbomMarkTool_ResultAlias_LegacyFlag_WritesResultsFile()
    {
        // Arrange: temporary TRX results file path; use legacy --result alias
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.trx");

        try
        {
            // Act: run validation with legacy --result alias
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--result",
                resultsFile);

            // Assert: results file is created; exit code is success
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created for legacy --result alias");
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that validate with an unsupported results extension returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void SbomMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero()
    {
        // Arrange: unsupported results file extension triggers WriteError → ExitCode 1
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.bad");

        try
        {
            // Act: run validation with unsupported extension
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: non-zero exit code indicates the error path was triggered
            Assert.NotEqual(0, exitCode);
            Assert.False(File.Exists(resultsFile), "No file should be created for unsupported extension");
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that silent flag suppresses output.
    /// </summary>
    [Fact]
    public void SbomMarkTool_SilentFlag_Provided_SuppressesOutput()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with --version and --silent to produce deterministic silent output
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--version",
            "--silent");

        // Assert: no console output in silent mode
        Assert.Equal(0, exitCode);
        Assert.True(string.IsNullOrWhiteSpace(output), $"Expected no output in silent mode but got: {output}");
    }

    /// <summary>
    ///     Test that log flag writes output to a file.
    /// </summary>
    [Fact]
    public void SbomMarkTool_LogFlag_Provided_WritesOutputToFile()
    {
        // Arrange: temporary log file path
        var logFile = Path.GetTempFileName();

        try
        {
            // Act: run the tool with log flag
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--log",
                logFile);

            // Assert: log file is created and contains tool output; console output matches
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(logFile), "Log file was not created");

            var logContent = File.ReadAllText(logFile);
            Assert.Contains("SbomMark version", logContent);
            Assert.Contains("SbomMark version", output);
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
    ///     Test that validate with --results flag generates a JUnit XML file.
    /// </summary>
    [Fact]
    public void SbomMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile()
    {
        // Arrange: temporary XML results file path
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.xml");

        try
        {
            // Act: run validation with JUnit XML results output
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert: results file is created with valid JUnit structure
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created");

            var xmlContent = File.ReadAllText(resultsFile);
            Assert.Contains("<testsuites", xmlContent);
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that an unknown argument causes an error message and non-zero exit code.
    /// </summary>
    [Fact]
    public void SbomMarkTool_UnknownArgument_Provided_ReturnsError()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with an unknown argument
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--unknown");

        // Assert: non-zero exit code and error message naming the unrecognized flag
        Assert.NotEqual(0, exitCode);
        Assert.Contains("Error", output);
        Assert.Contains("--unknown", output);
    }

    /// <summary>
    ///     Test that --log and --results write into folders that do not exist yet, creating them.
    /// </summary>
    [Fact]
    public void SbomMarkTool_OutputFiles_MissingFolder_CreatesFolders()
    {
        // Arrange: log and results paths below folders that do not exist
        var rootDir = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}");
        var logFile = Path.Join(rootDir, "logs", "tool.log");
        var resultsFile = Path.Join(rootDir, "results", "validation.trx");

        try
        {
            // Act: run validation with both output files in missing folders
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--log",
                logFile,
                "--results",
                resultsFile);

            // Assert: success, and both files were written into the new folders
            Assert.Equal(0, exitCode);
            Assert.Contains("Total Tests:", File.ReadAllText(logFile));
            Assert.Contains("<TestRun", File.ReadAllText(resultsFile));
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
    ///     Test that a log folder that cannot be created is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void SbomMarkTool_LogFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: a file that stands where the folder of the log file must be
        var blockingFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");

        try
        {
            // Act: run the tool with a log file inside the blocking file
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--log",
                Path.Join(blockingFile, "tool.log"));

            // Assert: a single error line and exit code 1, not a crash
            Assert.Equal(1, exitCode);
            Assert.StartsWith("Error: Failed to open log file", output.Trim());
            Assert.DoesNotContain("Unexpected error", output);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that a results folder that cannot be created is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void SbomMarkTool_ResultsFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: a file that stands where the folder of the results file must be
        var blockingFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");

        try
        {
            // Act: run validation with the results file inside the blocking file
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                Path.Join(blockingFile, "validation.trx"));

            // Assert: the tests ran, the write failure is an error line, and the exit code is 1, not a crash
            Assert.Equal(1, exitCode);
            Assert.Contains("Total Tests:", output);
            Assert.Contains("Error: Failed to write results file:", output);
            Assert.DoesNotContain("Unexpected error", output);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that an option of the tool given as the --log value is a missing-value error, not a file name.
    /// </summary>
    [Fact]
    public void SbomMarkTool_LogFlag_FollowedByOption_ReportsMissingValue()
    {
        // Arrange: an empty working folder, so a stray file named '--silent' would be visible
        var workDir = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(workDir);

        try
        {
            // Act: run the tool with another option where the log file name belongs
            var exitCode = Runner.RunInDirectory(
                out var output,
                workDir,
                "dotnet",
                _dllPath,
                "--log",
                "--silent");

            // Assert: exit code 1, the plain missing-value message, and no file created
            Assert.Equal(1, exitCode);
            Assert.Equal("Error: --log requires a filename argument", output.Trim());
            Assert.Empty(Directory.GetFileSystemEntries(workDir));
        }
        finally
        {
            Directory.Delete(workDir, true);
        }
    }

    /// <summary>
    ///     Test that validate with depth flag outputs headings at the specified depth.
    /// </summary>
    [Fact]
    public void SbomMarkTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run validation with heading depth 3
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--validate",
            "--depth",
            "3");

        // Assert: output contains level-3 markdown headings
        Assert.Equal(0, exitCode);
        Assert.Contains("###", output);
    }

    /// <summary>
    ///     Test that the help verb lists the help topics.
    /// </summary>
    [Fact]
    public void SbomMarkTool_HelpTopics_HelpVerb_ListsTopics()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with the help verb
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "help");

        // Assert: every topic is listed under the index header, without the banner
        Assert.Equal(0, exitCode);
        HelpCommandTests.AssertIndexListsRootTopics(output);

        Assert.DoesNotContain("Copyright", output);
    }

    /// <summary>
    ///     Test that an unknown help topic returns the usage-error exit code.
    /// </summary>
    [Fact]
    public void SbomMarkTool_HelpTopics_UnknownTopic_ReturnsUsageError()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: ask for a topic that does not exist
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "help",
            "no-such-topic");

        // Assert: exit code 2 and a message that names the topic
        Assert.Equal(2, exitCode);
        Assert.Contains("no-such-topic", output);
    }

    /// <summary>
    ///     Test that every command example in the help cards gives the result that its card states.
    /// </summary>
    [Fact]
    public void SbomMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults()
    {
        // Arrange: the catalog the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: run every command example against the built tool in the runner's scratch folder; the runner
        // compares the exit codes and the 'expect' fragments. A tool whose examples read input files that the
        // user does not author copies them from the test project into invocation.WorkingDirectory here first.
        var report = HelpExampleRunner.Run(catalog, invocation =>
        {
            // The examples of the validate card read two small SBOMs that the reader of the card would write themselves
            File.WriteAllText(
                Path.Join(invocation.WorkingDirectory, "good.cdx.json"),
                "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"components\":[{\"type\":\"library\",\"name\":\"x\"}]}");
            File.WriteAllText(
                Path.Join(invocation.WorkingDirectory, "bad.cdx.json"),
                "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"components\":[{\"type\":\"gadget\",\"name\":\"x\"}]}");
            var exitCode = Runner.RunInDirectory(
                out var output,
                invocation.WorkingDirectory,
                "dotnet",
                [_dllPath, .. invocation.Arguments]);
            return new HelpExampleOutcome(exitCode, output);
        });

        // Assert: the cards hold command examples, and every one gave the result its card states
        Assert.True(report.CommandsRun > 0, "The help cards contain no command examples.");
        report.AssertSucceeded();
    }

    /// <summary>
    ///     Generates the SBOMs of the fixture package with the built tool.
    /// </summary>
    /// <param name="folder">The test folder, which receives the fixture and the <c>sbom</c> output folder.</param>
    /// <returns>The path of the CycloneDX SBOM, and the fixture.</returns>
    private (string Sbom, GenerationFixture Fixture) GenerateFixtureSbom(TestFolder folder)
    {
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sbom");
        var exitCode = Runner.Run(out var generated, "dotnet", [_dllPath, .. fixture.GenerateArguments(output)]);
        Assert.True(exitCode == 0, generated);
        return (Path.Join(output, GenerationFixture.BaseName + ".cdx.json"), fixture);
    }

    /// <summary>
    ///     Test that the generate command writes the CycloneDX and the SPDX SBOM of a package.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_Nupkg_WritesBothFormats()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sbom");

        // Act: run the tool with the generate command
        var exitCode = Runner.Run(out var text, "dotnet", [_dllPath, .. fixture.GenerateArguments(output)]);

        // Assert: both files exist and load as their formats
        Assert.True(exitCode == 0, text);
        Assert.Equal(
            SbomFormat.CycloneDx,
            SbomDocument.Load(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")).Format);
        Assert.Equal(
            SbomFormat.Spdx,
            SbomDocument.Load(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")).Format);
    }

    /// <summary>
    ///     Test that the built tool takes --framework and --runtime for --assets: the SBOM equals that of the combined
    ///     value, and both forms together exit 1 with a message.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_FrameworkOption_SameSbomAsCombinedFormAndMixtureFails()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var combined = folder.Combine("combined");
        var separate = folder.Combine("separate");
        string[] common = ["generate", "--nupkg", fixture.Package, "--package-folder", fixture.PackagesFolder, "--timestamp", GenerationFixture.Timestamp];

        // Act: the combined value, the separate option, and both together
        var combinedExit = Runner.Run(out var combinedText, "dotnet", [_dllPath, .. common, "--output", combined, "--assets", fixture.AssetsArgument]);
        var separateExit = Runner.Run(out var separateText, "dotnet", [_dllPath, .. common, "--output", separate, "--assets", fixture.Assets, "--framework", "net10.0"]);
        var mixedExit = Runner.Run(out var mixedText, "dotnet", [_dllPath, .. common, "--output", folder.Combine("mixed"), "--assets", fixture.AssetsArgument, "--framework", "net10.0"]);

        // Assert: identical files for the two forms, and an error for the mixture
        Assert.True(combinedExit == 0, combinedText);
        Assert.True(separateExit == 0, separateText);
        foreach (var name in new[] { ".cdx.json", ".spdx.json" }.Select(extension => GenerationFixture.BaseName + extension))
        {
            Assert.Equal(File.ReadAllBytes(Path.Join(combined, name)), File.ReadAllBytes(Path.Join(separate, name)));
        }

        Assert.Equal(1, mixedExit);
        Assert.Contains("use one form", mixedText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the built tool prints one conformance summary line and exits 0 with findings by default, writes the
    ///     JSON report that its embedded schema accepts, and exits 1 with SBM7311 when --conformance-fail-on asks for it.
    /// </summary>
    [Fact]
    public async Task SbomMarkTool_Generate_ConformanceReportAndGate_WritesValidReportAndFailsOnRequest()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine("conformance.json");
        string[] common = ["generate", "--nupkg", fixture.Package, "--package-folder", fixture.PackagesFolder, "--timestamp", GenerationFixture.Timestamp, "--assets", fixture.AssetsArgument];

        // Act: the default exit code with a report, then the gate
        var defaultExit = Runner.Run(out var defaultText, "dotnet", [_dllPath, .. common, "--output", folder.Combine("a"), "--conformance-report", report]);
        var gateExit = Runner.Run(out var gateText, "dotnet", [_dllPath, .. common, "--output", folder.Combine("b"), "--conformance-fail-on", "warning"]);

        // Assert: exit 0 with one summary line and no finding lines, and a report that matches the schema
        Assert.True(defaultExit == 0, defaultText);
        Assert.Contains("Conformance bsi-tr-03183-2: ", defaultText, StringComparison.Ordinal);
        Assert.DoesNotContain("warning SBM72", defaultText, StringComparison.Ordinal);
        var schema = await NJsonSchema.JsonSchema.FromJsonAsync(Commands.GenerateCommandConformanceTests.ReadEmbeddedSchema(), TestContext.Current.CancellationToken);
        Assert.Empty(schema.Validate(await File.ReadAllTextAsync(report, TestContext.Current.CancellationToken)));

        // Assert: the gate fails the run
        Assert.Equal(1, gateExit);
        Assert.Contains("error SBM7311: Conformance failed:", gateText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the built tool honors a waiver of a decoration end to end: without the waiver the finding fails the
    ///     gate, with it the run passes the gate and names the waived finding in the summary; the check of both written
    ///     SBOMs shows the waiver as recorded and not applied (exit code 1) and gives the same result as generate (the
    ///     waived line, no finding and exit code 0) when it is given the decoration.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_DecorationWaiver_GateIgnoresItAndCheckNeedsTheDecoration()
    {
        // Arrange: a decoration that makes the supplier of Fixture.Dep unknown (SBM7001), with and without a waiver
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        const string unknownSupplier =
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Fixture.Dep }\n    supplier: unknown\n";
        const string waiver =
            "waivers:\n  - rule: SBM7001\n    component: \"purl:pkg:nuget/Fixture.Dep@1.2.3\"\n" +
            "    reason: Supplier of the vendored library cannot be identified.\n    reviewed-by: build-team\n    until: 2027-06-30\n";
        var plain = folder.Combine("plain.decoration.yaml");
        var waived = folder.Combine("waived.decoration.yaml");
        File.WriteAllText(plain, unknownSupplier);
        File.WriteAllText(waived, unknownSupplier + waiver);
        string[] gate = ["--conformance", "ntia-2021", "--conformance-fail-on", "warning"];
        var output = folder.Combine("waived");

        // Act: generate without the waiver, then with it, then check both written SBOMs as they are and with the decoration
        var plainExit = Runner.Run(out var plainText, "dotnet", [_dllPath, .. fixture.GenerateArguments(folder.Combine("plain"), ["--decoration", plain, .. gate])]);
        var waivedExit = Runner.Run(out var waivedText, "dotnet", [_dllPath, .. fixture.GenerateArguments(output, ["--decoration", waived, .. gate])]);
        var cdxExit = Runner.Run(out var cdxText, "dotnet", _dllPath, "check", Path.Join(output, GenerationFixture.BaseName + ".cdx.json"), "--profile", "ntia-2021", "--decoration", waived);
        var spdxExit = Runner.Run(out var spdxText, "dotnet", _dllPath, "check", Path.Join(output, GenerationFixture.BaseName + ".spdx.json"), "--profile", "ntia-2021", "--decoration", waived);
        var asRecordedExit = Runner.Run(out var asRecordedText, "dotnet", _dllPath, "check", Path.Join(output, GenerationFixture.BaseName + ".cdx.json"), "--profile", "ntia-2021");

        // Assert: the finding fails the gate without the waiver, and the waived run passes and says so
        Assert.Equal(1, plainExit);
        Assert.Contains("error SBM7311: Conformance failed:", plainText, StringComparison.Ordinal);
        Assert.True(waivedExit == 0, waivedText);
        Assert.Contains("Conformance ntia-2021: No findings, 1 waived.", waivedText, StringComparison.Ordinal);

        // Assert: the check of each format that is given the decoration gives the waived line and no finding
        foreach (var (exit, text) in new[] { (cdxExit, cdxText), (spdxExit, spdxText) })
        {
            Assert.True(exit == 0, text);
            Assert.Contains("waived SBM7001: Components have no supplier: Fixture.Dep; reason: ", text, StringComparison.Ordinal);
            Assert.Contains("No findings, 1 waived.", text, StringComparison.Ordinal);
        }

        // Assert: the check that is not given the decoration applies nothing and fails on the finding
        Assert.Equal(1, asRecordedExit);
        Assert.Contains("recorded waiver, not applied, SBM7001: Fixture.Dep", asRecordedText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the built tool names the SBOM files with --output-name: a CI name with the version and the format,
    ///     and a path in the name exits 1 with a message.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_OutputName_WritesNamedFilesAndRejectsPath()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("named");
        string[] common = ["generate", "--nupkg", fixture.Package, "--package-folder", fixture.PackagesFolder, "--timestamp", GenerationFixture.Timestamp, "--assets", fixture.AssetsArgument];

        // Act: a name with fields, and a name with a path
        var namedExit = Runner.Run(out var namedText, "dotnet", [_dllPath, .. common, "--output", output, "--output-name", "{subject}-{version}.{format}"]);
        var pathExit = Runner.Run(out var pathText, "dotnet", [_dllPath, .. common, "--output", folder.Combine("path"), "--output-name", "a\\{subject}.{format}"]);

        // Assert: the files have the names and load as their formats, and the path is refused
        Assert.True(namedExit == 0, namedText);
        Assert.Equal(SbomFormat.CycloneDx, SbomDocument.Load(Path.Join(output, "Fixture.Lib-1.0.0.cdx.json")).Format);
        Assert.Equal(SbomFormat.Spdx, SbomDocument.Load(Path.Join(output, "Fixture.Lib-1.0.0.spdx.json")).Format);
        Assert.False(File.Exists(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        Assert.Equal(1, pathExit);
        Assert.Contains("has a path separator", pathText, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folder.Combine("path")));
    }

    /// <summary>
    ///     Test that the generate command takes --detector: the standard detector writes the SBOM with the provenance of
    ///     its dependencies, and a detector that the tool does not have fails with SBM3024.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_Detector_StandardWorksUnknownFails()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sbom");

        // Act: run the tool with the standard detector and with an unknown one
        var standard = Runner.Run(out var standardText, "dotnet", [_dllPath, .. fixture.GenerateArguments(output, "--detector", "project-assets")]);
        var unknown = Runner.Run(out var unknownText, "dotnet", [_dllPath, .. fixture.GenerateArguments(folder.Combine("other"), "--detector", "vendor-list")]);

        // Assert
        Assert.True(standard == 0, standardText);
        Assert.Contains("sbommark:detector", File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")), StringComparison.Ordinal);
        Assert.Equal(1, unknown);
        Assert.Contains("SBM3024", unknownText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the generate command describes a package that was packed by hand, with no --assets: the dependencies
    ///     come from its nuspec and the run ends with exit code 0.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_NoAssetsFile_DependenciesFromNuspec()
    {
        // Arrange: the fixture package, whose nuspec declares Fixture.Dep, and its package folder
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sbom");

        // Act
        var exitCode = Runner.Run(
            out var text,
            "dotnet",
            _dllPath,
            "generate",
            "--nupkg", fixture.Package,
            "--package-folder", fixture.PackagesFolder,
            "--output", output,
            "--timestamp", GenerationFixture.Timestamp);

        // Assert
        Assert.True(exitCode == 0, text);
        Assert.Contains("pkg:nuget/Fixture.Dep@1.2.3", File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")), StringComparison.Ordinal);
    }
    /// <summary>
    ///     Test that the generate command describes a firmware package from a packages.config: the dependencies come from
    ///     the packages that the file lists, the static libraries make them static, and SPDX writes STATIC_LINK.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_PackagesConfig_ListedPackagesWithLinkage()
    {
        // Arrange: a firmware package, a packages.config and the packages beside it
        using var folder = new TestFolder();
        var (config, _) = GenerateCommandPackagesConfigTests.WriteProject(folder);
        var package = GenerateCommandPackagesConfigTests.WritePackage(folder);
        var output = folder.Combine("sbom");

        // Act
        var exitCode = Runner.Run(
            out var text,
            "dotnet",
            _dllPath,
            "generate",
            "--nupkg", package,
            "--packages-config", config,
            "--supplier", "Contoso Ltd.",
            "--output", output,
            "--timestamp", GenerationFixture.Timestamp);

        // Assert
        Assert.True(exitCode == 0, text);
        Assert.Contains("pkg:nuget/Contoso.Platform.arm@1.1.0", File.ReadAllText(Path.Join(output, "contoso.firmware.1.0.0.cdx.json")), StringComparison.Ordinal);
        Assert.Contains("\"STATIC_LINK\"", File.ReadAllText(Path.Join(output, "contoso.firmware.1.0.0.spdx.json")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the tool describes a folder with the SBOM of vendored code (the default role, contained), the shared
    ///     toolchain decoration and the versions of a VersionMark capture.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_InputSbomAndToolchain_WritesMergedSboms()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var (sbom, toolchain, capture) = GenerateCommandInputSbomTests.WriteFiles(folder);
        var output = folder.Combine("sbom");

        // Act
        var exitCode = Runner.Run(
            out var text,
            "dotnet",
            _dllPath,
            "generate",
            "--folder", publish,
            "--subject-name", "MyApp",
            "--subject-version", "1.2.3",
            "--supplier", "Contoso Ltd.",
            "--input-sbom", sbom,
            "--decoration", toolchain,
            "--variable-file", capture,
            "--output", output,
            "--timestamp", GenerationFixture.Timestamp);

        // Assert
        Assert.True(exitCode == 0, text);
        var cyclonedx = File.ReadAllText(Path.Join(output, "MyApp.1.2.3.cdx.json"));
        Assert.Contains("pkg:github/contoso/vendored-rtos@11.2.0", cyclonedx, StringComparison.Ordinal);
        Assert.Contains("\"9.60.2\"", cyclonedx, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --variable-file accepts a VersionMark capture that starts with a UTF-8 byte order mark, as
    ///     VersionMark 2.1.1 writes it, and the versions of the capture reach the SBOMs (issue 96).
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_VariableFileWithByteOrderMark_VersionsReachTheSboms()
    {
        // Arrange: the capture of the usual fixture, rewritten with the mark in front of the JSON
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var (sbom, toolchain, capture) = GenerateCommandInputSbomTests.WriteFiles(folder);
        File.WriteAllBytes(capture, [0xEF, 0xBB, 0xBF, .. File.ReadAllBytes(capture)]);
        var output = folder.Combine("sbom");

        // Act
        var exitCode = Runner.Run(
            out var text,
            "dotnet",
            _dllPath,
            "generate",
            "--folder", publish,
            "--subject-name", "MyApp",
            "--subject-version", "1.2.3",
            "--supplier", "Contoso Ltd.",
            "--input-sbom", sbom,
            "--decoration", toolchain,
            "--variable-file", capture,
            "--output", output,
            "--timestamp", GenerationFixture.Timestamp);

        // Assert: no SBM4010, and the version of the capture is in the SBOM
        Assert.True(exitCode == 0, text);
        Assert.DoesNotContain("SBM4010", text, StringComparison.Ordinal);
        Assert.Contains("\"9.60.2\"", File.ReadAllText(Path.Join(output, "MyApp.1.2.3.cdx.json")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the report command writes Markdown with its title at the heading depth that --depth gives.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Report_Depth2_WritesMarkdown()
    {
        // Arrange: a generated SBOM and an output file
        using var folder = new TestFolder();
        var (sbom, _) = GenerateFixtureSbom(folder);
        var markdown = folder.Combine("dependencies.md");

        // Act: write the report at depth 2
        var exitCode = Runner.Run(out var text, "dotnet", _dllPath, "report", sbom, "--depth", "2", "--output", markdown);

        // Assert: the file starts with a level-2 heading, and no level-1 heading is in it
        Assert.True(exitCode == 0, text);
        var content = File.ReadAllText(markdown);
        Assert.StartsWith("## ", content);
        Assert.DoesNotMatch(@"(?m)^# ", content);
    }

    /// <summary>
    ///     Test that the report lists the direct dependencies only unless --dependencies all is given.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Report_Default_DirectDependenciesOnly()
    {
        // Arrange: a generated SBOM whose direct dependency needs a transitive one
        using var folder = new TestFolder();
        var (sbom, _) = GenerateFixtureSbom(folder);

        // Act: write the report with the defaults and with --dependencies all, to standard output
        var defaultExit = Runner.Run(out var direct, "dotnet", _dllPath, "report", sbom);
        var allExit = Runner.Run(out var all, "dotnet", _dllPath, "report", sbom, "--dependencies", "all");

        // Assert: the default names the direct dependency only, and all adds the transitive one
        Assert.Equal(0, defaultExit);
        Assert.Equal(0, allExit);
        Assert.Contains("Fixture.Dep", direct);
        Assert.DoesNotContain("Fixture.Transitive", direct);
        Assert.Contains("Fixture.Transitive", all);
    }

    /// <summary>
    ///     Test that the notices name the components but not their versions.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Report_Notices_WritesNoticesWithoutVersions()
    {
        // Arrange: a generated SBOM whose components have versions 1.2.3 and 0.5.0
        using var folder = new TestFolder();
        var (sbom, _) = GenerateFixtureSbom(folder);
        var notices = folder.Combine("notices.md");

        // Act: write the notices
        var exitCode = Runner.Run(out var text, "dotnet", _dllPath, "report", sbom, "--notices", "--output", notices);

        // Assert: the notices exist, name the components and carry no version
        Assert.True(exitCode == 0, text);
        var content = File.ReadAllText(notices);
        Assert.Contains("Fixture.Dep", content);
        Assert.DoesNotContain("1.2.3", content);
        Assert.DoesNotContain("0.5.0", content);
    }

    /// <summary>
    ///     Test that --msbuild-diagnostics prints a diagnostic as an MSBuild canonical line that carries its code.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_MsbuildDiagnostics_PrintsCanonicalFormat()
    {
        // Arrange: the fixture package with an assets value that has no tfm=, which is an error
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act: run the tool with --msbuild-diagnostics
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "generate", "--msbuild-diagnostics", "--nupkg", fixture.Package, "--assets", fixture.Assets,
            "--output", folder.Combine("sbom"));

        // Assert: the error line has the origin, the severity, the code and the message, and the exit code is 1
        Assert.Equal(1, exitCode);
        Assert.Matches(@"(?m)^SbomMark : error SBM3002: .+$", output);
    }

    /// <summary>
    ///     Test that an @ argument is replaced by the arguments of the response file, one per line.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_ResponseFile_ReadsArguments()
    {
        // Arrange: a response file with comments, a blank line and an output folder name with a blank
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sbom output");
        var responseFile = folder.Combine("generate.rsp");
        File.WriteAllLines(
            responseFile,
            [
                "# Generate both SBOMs",
                "generate",
                "--nupkg",
                fixture.Package,
                string.Empty,
                "--assets",
                fixture.AssetsArgument,
                "--package-folder",
                fixture.PackagesFolder,
                "--output",
                output,
                "--timestamp",
                GenerationFixture.Timestamp
            ]);

        // Act: run the tool with the response file only
        var exitCode = Runner.Run(out var text, "dotnet", _dllPath, $"@{responseFile}");

        // Assert: the command ran with the arguments of the file
        Assert.True(exitCode == 0, text);
        Assert.True(File.Exists(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        Assert.True(File.Exists(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
    }

    /// <summary>
    ///     Test that a reviewed license conclusion that arrives through a response file, as the MSBuild task passes it to
    ///     the real tool process, is applied with its percent-encoded reason, version range and declared license, that a
    ///     declared license that the package no longer declares is the warning SBM3049, and that an invalid one is the
    ///     error SBM3048 with exit code 1 (decisions D54 and D55).
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_ConcludeLicense_ThroughResponseFile_AppliedOrRejected()
    {
        // Arrange: a response file with one conclusion whose reason holds the characters of the encoding
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sbom");
        var failed = folder.Combine("failed");
        var stale = folder.Combine("stale");
        string[] common =
        [
            "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder,
            "--timestamp", GenerationFixture.Timestamp
        ];
        var responseFile = folder.Combine("conclude.rsp");
        File.WriteAllLines(
            responseFile,
            [.. common, "--output", output, "--conclude-license", "id=Fixture.Dep&version=%5B1.0.0%2C%202.0.0%29&declared=MIT&license=Apache-2.0&reason=Checked%20a%3Bb%20%26%20c%3Dd"]);
        var staleFile = folder.Combine("stale.rsp");
        File.WriteAllLines(staleFile, [.. common, "--output", stale, "--conclude-license", "id=Fixture.Dep&declared=Apache-2.0&license=Apache-2.0&reason=x"]);
        var invalidFile = folder.Combine("invalid.rsp");
        File.WriteAllLines(invalidFile, [.. common, "--output", failed, "--conclude-license", "id=Fixture.Dep&license=NOT%20A%20LICENSE&reason=x"]);

        // Act
        var exitCode = Runner.Run(out var text, "dotnet", _dllPath, $"@{responseFile}");
        var staleExit = Runner.Run(out var staleText, "dotnet", _dllPath, $"@{staleFile}");
        var invalidExit = Runner.Run(out var invalidText, "dotnet", _dllPath, $"@{invalidFile}");

        // Assert: concluded with the review provenance, the decoded reason and the reviewed declared license
        Assert.True(exitCode == 0, text);
        using var cdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        var component = cdx.RootElement.GetProperty("components").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Fixture.Dep");
        var properties = component.GetProperty("properties").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("value").GetString());
        Assert.Equal("Checked a;b & c=d", properties["sbommark:licenseReason"]);
        Assert.Equal("MIT", properties["sbommark:licenseReviewedDeclared"]);
        Assert.Contains("\"review\"", component.GetRawText(), StringComparison.Ordinal);

        // Assert: a changed declared license is a warning that does not fail the run; the invalid one fails with its code
        Assert.True(staleExit == 0, staleText);
        Assert.Contains("warning SBM3049:", staleText, StringComparison.Ordinal);
        Assert.Equal(1, invalidExit);
        Assert.Contains("error SBM3048:", invalidText, StringComparison.Ordinal);
        Assert.False(Directory.Exists(failed));
    }

    /// <summary>
    ///     Test that the package exclusions arrive through a response file, as the MSBuild task passes them to the real tool
    ///     process: the build-only package that is named is left out of the SBOM, a named package that ships is kept with
    ///     the warning SBM3052, and the run still succeeds (decision D75).
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_ExcludePackages_ThroughResponseFile_LeavesBuildOnlyPackageOut()
    {
        // Arrange: a build-only analyzer and Fixture.Dep, which the nuspec declares
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithBuildOnlyAnalyzer();
        var output = folder.Combine("sbom");
        var responseFile = folder.Combine("exclude.rsp");
        File.WriteAllLines(
            responseFile,
            [
                "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder,
                "--timestamp", GenerationFixture.Timestamp, "--output", output,
                "--exclude-package", "Fixture.Analyzer", "--exclude-package", "Fixture.Dep", "--exclude-implicit-packages"
            ]);

        // Act
        var exitCode = Runner.Run(out var text, "dotnet", _dllPath, $"@{responseFile}");

        // Assert
        Assert.True(exitCode == 0, text);
        using var cdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        var names = cdx.RootElement.GetProperty("components").EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToList();
        Assert.DoesNotContain("Fixture.Analyzer", names);
        Assert.Contains("Fixture.Dep", names);
        Assert.Contains("warning SBM3052:", text, StringComparison.Ordinal);
        Assert.Contains("SBM3013", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a project license that arrives through a response file, as the MSBuild task passes it to the real tool
    ///     process, is applied to the sibling project with its percent-encoded license file path (which holds a
    ///     semicolon), while the package keeps its own license (decision D68).
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_ProjectLicense_ThroughResponseFile_AppliedToSibling()
    {
        // Arrange: a response file with the license file of the sibling, in a folder whose name holds a semicolon
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);
        var output = folder.Combine("sbom");
        Directory.CreateDirectory(folder.Combine("licenses;x"));
        var licenseFile = folder.Combine("licenses;x/SIBLING-LICENSE.md");
        File.WriteAllText(licenseFile, "Sibling License\n");
        var responseFile = folder.Combine("project-license.rsp");
        File.WriteAllLines(
            responseFile,
            [
                "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder,
                "--timestamp", GenerationFixture.Timestamp, "--output", output,
                "--project-license", "name=Fixture.Sibling&file=" + Uri.EscapeDataString(licenseFile)
            ]);

        // Act
        var exitCode = Runner.Run(out var text, "dotnet", _dllPath, $"@{responseFile}");

        // Assert: the sibling declares a license reference with the text of its file, the package its own license
        Assert.True(exitCode == 0, text);
        using var spdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
        var packages = spdx.RootElement.GetProperty("packages").EnumerateArray().ToList();
        Assert.StartsWith("LicenseRef-sbommark-Fixture.Sibling-", packages.Single(p => p.GetProperty("name").GetString() == "Fixture.Sibling").GetProperty("licenseDeclared").GetString(), StringComparison.Ordinal);
        Assert.Equal("MIT", packages.Single(p => p.GetProperty("name").GetString() == "Fixture.Lib").GetProperty("licenseDeclared").GetString());
        Assert.Contains("Sibling License", File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the decorations of a sibling project that arrive through a response file, as the MSBuild task passes
    ///     them to the real tool process (a decoration in a folder whose name holds a semicolon, a variable file and a
    ///     variable), carry the concluded license of the sibling as an AND expression, while the package keeps its own
    ///     license (decision D68, 0.1.6).
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_ProjectLicenseDecoration_ThroughResponseFile_ConcludedLicenseCarried()
    {
        // Arrange: the sibling declares a license file and concludes its own license in its own decoration
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);
        var output = folder.Combine("sbom");
        Directory.CreateDirectory(folder.Combine("sibling;x"));
        var licenseFile = folder.Combine("sibling;x/SIBLING-LICENSE.md");
        File.WriteAllText(licenseFile, "Sibling License\n");
        var decoration = folder.Combine("sibling;x/sbom-decoration.yaml");
        File.WriteAllText(
            decoration,
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Fixture.Sibling }\n    concluded-license: \"MIT AND ${extra}\"\n");
        var variables = folder.Combine("sibling;x/variables.json");
        File.WriteAllText(variables, "{ \"extra\": \"CC-BY-4.0\" }");
        var responseFile = folder.Combine("project-license-decoration.rsp");
        File.WriteAllLines(
            responseFile,
            [
                "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder,
                "--timestamp", GenerationFixture.Timestamp, "--output", output,
                "--project-license",
                "name=Fixture.Sibling&file=" + Uri.EscapeDataString(licenseFile) +
                "&decoration=" + Uri.EscapeDataString(decoration) +
                "&variable-file=" + Uri.EscapeDataString(variables)
            ]);

        // Act
        var exitCode = Runner.Run(out var text, "dotnet", _dllPath, $"@{responseFile}");

        // Assert: the sibling's own conclusion is carried with its marker, and the package keeps its own license
        Assert.True(exitCode == 0, text);
        using var spdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
        var packages = spdx.RootElement.GetProperty("packages").EnumerateArray().ToList();
        var sibling = packages.Single(p => p.GetProperty("name").GetString() == "Fixture.Sibling");
        Assert.StartsWith("LicenseRef-sbommark-Fixture.Sibling-", sibling.GetProperty("licenseDeclared").GetString(), StringComparison.Ordinal);
        Assert.Equal("MIT AND CC-BY-4.0", sibling.GetProperty("licenseConcluded").GetString());
        Assert.Contains("sbommark:concludedSource=sibling-decoration", sibling.GetProperty("comment").GetString(), StringComparison.Ordinal);
        Assert.Equal("MIT", packages.Single(p => p.GetProperty("name").GetString() == "Fixture.Lib").GetProperty("licenseDeclared").GetString());
    }

    /// <summary>
    ///     Test that generate --embed through a response file, as the MSBuild task runs it, embeds the SBOMs into the
    ///     package and writes the report and notices files, using the real tool process.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_Embed_EmbedsSbomsIntoPackage()
    {
        // Arrange: a response file with the settings, and the package passed on the command line
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine("docs/dependencies.md");
        var responseFile = folder.Combine("settings.rsp");
        File.WriteAllLines(responseFile, ["# SbomMark settings", "--timestamp", GenerationFixture.Timestamp, "--embed-notices"]);

        // Act: run the tool as the MSBuild task does
        var exitCode = Runner.Run(
            out var text,
            "dotnet",
            _dllPath,
            "generate",
            "--nupkg",
            fixture.Package,
            "--embed",
            "--msbuild-diagnostics",
            "--assets",
            fixture.AssetsArgument,
            "--package-folder",
            fixture.PackagesFolder,
            "--report-file",
            report,
            $"@{responseFile}");

        // Assert: the package holds the SBOMs and the notices, and the report was written
        Assert.True(exitCode == 0, text);
        using var archive = System.IO.Compression.ZipFile.OpenRead(fixture.Package);
        Assert.NotNull(archive.GetEntry("_manifest/cyclonedx_1.6/manifest.cdx.json"));
        Assert.NotNull(archive.GetEntry("_manifest/spdx_2.3/manifest.spdx.json"));
        Assert.NotNull(archive.GetEntry("_manifest/notices/THIRD-PARTY-NOTICES.md"));
        Assert.True(File.Exists(report));
    }

    /// <summary>
    ///     Test that self-validation, which includes generation and report tests, passes every test.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Validate_AllTestsPass()
    {
        // Act: run self-validation
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--validate");

        // Assert: every test passed, including the generation, determinism and report tests
        Assert.True(exitCode == 0, output);
        Assert.Contains("Failed: 0", output);
        Assert.Contains("SbomMarkTool_GenerateBothFormats - Passed", output);
        Assert.Contains("SbomMarkTool_GenerateDeterminism - Passed", output);
        Assert.Contains("SbomMarkTool_ReportDependencies - Passed", output);
        Assert.Contains("SbomMarkTool_VerifyPackage - Passed", output);
        Assert.Contains("SbomMarkTool_ExtractSidecars - Passed", output);
        Assert.Contains("SbomMarkTool_VersionDisplay - Passed", output);
        Assert.Contains("SbomMarkTool_HelpDisplay - Passed", output);

        // Assert: so did the negative and edge tests, which prove that the tool fails where it must
        foreach (var name in new[]
                 {
                     "GenerateSingleFormats", "VerifyDetectsModifiedFile", "VerifyDetectsRemovedFile", "ExtractRoundTrip",
                     "NoEmbeddedSbom", "CheckFailsOnFinding", "CheckPassesCleanDocument", "CheckRejectsBadInput",
                     "CheckAndReportBothFormats", "UsageErrors", "ValidateCommand"
                 })
        {
            Assert.Contains($"SbomMarkTool_{name} - Passed", output);
        }

        Assert.Contains("Total Tests: 18", output);
    }

    /// <summary>
    ///     Test that a results file without --validate is refused with exit code 1, in the built tool, and is not
    ///     silently ignored.
    /// </summary>
    [Fact]
    public void SbomMarkTool_ResultsWithoutValidate_Refused_ReturnsOneAndWritesNothing()
    {
        // Arrange: a results path that must stay unused
        var resultsFile = Path.Join(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.trx");

        try
        {
            // Act: name a results file without asking for self-validation
            var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--results", resultsFile);

            // Assert: a one-line error, exit code 1 and no file
            Assert.Equal(1, exitCode);
            Assert.Contains("--results (--result) can only be used with --validate", output);
            Assert.False(File.Exists(resultsFile));
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that the check command exits 1 on the findings of a deficient SBOM and 0 on a conformant one, in the
    ///     built tool.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Check_BsiFailing_ExitsOne()
    {
        // Arrange: a deficient and a conformant CycloneDX SBOM
        using var fixtures = new Commands.CheckFixtures();
        var deficient = fixtures.WriteDeficient();
        var good = fixtures.WriteGood();

        // Act: check both with the BSI profile
        var failing = Runner.Run(out var failingOutput, "dotnet", _dllPath, "check", deficient, "--profile", "bsi-tr-03183-2");
        var passing = Runner.Run(out var passingOutput, "dotnet", _dllPath, "check", good, "--profile", "bsi-tr-03183-2");

        // Assert: the deficient SBOM fails with its findings and clauses; the conformant one passes
        Assert.Equal(1, failing);
        Assert.Contains("warning SBM7201:", failingOutput);
        Assert.Contains("BSI TR-03183-2 v2.1.0", failingOutput);
        Assert.Equal(0, passing);
        Assert.Contains("No findings.", passingOutput);
    }

    /// <summary>
    ///     Test that the built tool's check command skips a build-only component by default (exit code 0, one
    ///     information) and evaluates it with <c>--include-excluded</c> (exit code 1), for CycloneDX and SPDX.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Check_IncludeExcluded_EvaluatesBuildOnlyComponents()
    {
        // Arrange: a CycloneDX and an SPDX document, each with a build-only analyzer that has no supplier
        using var fixtures = new Commands.CheckFixtures();
        var cyclonedx = fixtures.WriteWithExcludedAnalyzer();
        var spdx = fixtures.WriteSpdxWithBuildTool();

        // Act: check both without and with the flag
        foreach (var sbom in new[] { cyclonedx, spdx })
        {
            var byDefault = Runner.Run(out var defaultOutput, "dotnet", _dllPath, "check", sbom, "--profile", "ntia-2021");
            var strict = Runner.Run(out var strictOutput, "dotnet", _dllPath, "check", sbom, "--profile", "ntia-2021", "--include-excluded");

            // Assert: skipped with the information by default; named by the supplier rule with the flag
            Assert.Equal(0, byDefault);
            Assert.Contains("info SBM7307:", defaultOutput);
            Assert.DoesNotContain("SBM7001", defaultOutput);
            Assert.Equal(1, strict);
            Assert.Contains("warning SBM7001:", strictOutput);
            Assert.Contains("Analyzer.One", strictOutput);
            Assert.DoesNotContain("SBM7307", strictOutput);
        }
    }

    /// <summary>
    ///     Test that the built tool's check command passes a document whose only gap is a component that an upstream SBOM
    ///     alone describes, with the gap printed as the warning SBM7308 (decision D69), fails it with
    ///     <c>--upstream-conformance error</c>, and still fails a gap in another component.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Check_UpstreamConformance_DefaultWarnPassesErrorFails()
    {
        // Arrange
        using var fixtures = new Commands.CheckFixtures();
        var upstream = fixtures.WriteWithUpstreamComponent();
        var withGap = fixtures.WriteWithUpstreamComponent(firstPartyGap: true, name: "gap.cdx.json");

        // Act
        var byDefault = Runner.Run(out var defaultOutput, "dotnet", _dllPath, "check", upstream, "--profile", "ntia-2021", "--fail-on", "warning");
        var error = Runner.Run(out var errorOutput, "dotnet", _dllPath, "check", upstream, "--profile", "ntia-2021", "--upstream-conformance", "error");
        var gap = Runner.Run(out var gapOutput, "dotnet", _dllPath, "check", withGap, "--profile", "ntia-2021");

        // Assert
        Assert.Equal(0, byDefault);
        Assert.Contains("warning SBM7308:", defaultOutput);
        Assert.Equal(1, error);
        Assert.Contains("error SBM7309:", errorOutput);
        Assert.Equal(1, gap);
        Assert.Contains("warning SBM7001:", gapOutput);
    }

    /// <summary>
    ///     Test that the generate command writes the SBOMs of a folder, named after the subject and its version.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_Folder_WritesBothFormats()
    {
        // Arrange: a publish folder
        using var folder = new TestFolder();
        var publish = Commands.GenerateCommandFolderTests.PublishFolder(folder);
        var output = folder.Combine("sbom");

        // Act: run the tool with the generate command on the folder
        var exitCode = Runner.Run(
            out var text,
            "dotnet",
            [_dllPath, .. Commands.GenerateCommandFolderTests.FolderArguments(publish, "--output", output)]);

        // Assert: both files exist, load as their formats and describe the subject
        Assert.True(exitCode == 0, text);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.cdx.json"));
        Assert.Equal(SbomFormat.CycloneDx, cyclonedx.Format);
        Assert.Equal("MyApp", cyclonedx.Subject?.Name);
        Assert.Equal(SbomFormat.Spdx, SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.spdx.json")).Format);
    }

    /// <summary>
    ///     Test that the generate command writes the report and the notices files of the generated document.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_ReportAndNoticesFiles_WritesDocuments()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine("dependencies.md");
        var notices = folder.Combine("notices.md");

        // Act: run the tool with the generate command and both files
        var exitCode = Runner.Run(
            out var text,
            "dotnet",
            [_dllPath, .. fixture.GenerateArguments(folder.Combine("sbom"), "--report-file", report, "--notices-file", notices)]);

        // Assert: both documents exist and name the dependency
        Assert.True(exitCode == 0, text);
        Assert.Contains("Fixture.Dep", File.ReadAllText(report));
        Assert.Contains("Fixture.Dep", File.ReadAllText(notices));
    }

    /// <summary>
    ///     Test that the generate command describes the fallback folder of an installer that cannot be extracted, and
    ///     labels it as fallback evidence.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Generate_Msi_FallbackFolderIsLabeled()
    {
        // Arrange: a publish folder and a file that is not an installer
        using var folder = new TestFolder();
        var publish = Commands.GenerateCommandFolderTests.PublishFolder(folder);
        var msi = folder.Combine("Setup.msi");
        File.WriteAllText(msi, "this is not a Windows Installer package");
        var output = folder.Combine("sbom");

        // Act
        var exitCode = Runner.Run(
            out var text,
            "dotnet",
            _dllPath, "generate", "--msi", msi, "--fallback-folder", publish, "--subject-name", "MyApp", "--subject-version", "1.2.3",
            "--supplier", "Fixture Corp", "--timestamp", GenerationFixture.Timestamp, "--output", output);

        // Assert: the files are named after the installer, and the message says that the evidence is a fallback
        Assert.True(exitCode == 0, text);
        Assert.Contains("SBM3022", text);
        Assert.True(File.Exists(Path.Join(output, "Setup.cdx.json")));
        Assert.True(File.Exists(Path.Join(output, "Setup.spdx.json")));
    }

    /// <summary>
    ///     Test that the generate command describes a real installer through its administrative image, in the built
    ///     tool (Windows only).
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task SbomMarkTool_Generate_Msi_AdministrativeImage_HashesInstalledBytes()
    {
        // Arrange: a small uncompressed installer that the test writes with the Windows Installer API
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("An administrative install needs Windows.");
        }

        using var folder = new TestFolder();
        var msi = Commands.GenerateCommandMsiImageTests.WriteInstaller(folder);
        var output = folder.Combine("sbom");

        // Act: run the tool; the Windows Installer service runs one installation at a time, so a collision is repeated
        var exitCode = -1;
        var text = string.Empty;
        for (var attempt = 1; attempt <= 5 && exitCode != 0; attempt++)
        {
            exitCode = Runner.Run(
                out text,
                "dotnet",
                _dllPath, "generate", "--msi", msi, "--subject-name", "MyApp", "--subject-version", "1.2.3",
                "--supplier", "Fixture Corp", "--timestamp", GenerationFixture.Timestamp, "--output", output);
            if (exitCode != 0)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
        }

        // Assert: the SBOMs carry the hash of the installed bytes and no fallback label
        Assert.True(exitCode == 0, text);
        Assert.DoesNotContain("SBM3022", text);
        var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Commands.GenerateCommandMsiImageTests.PayloadBytes));
        var cyclonedx = await File.ReadAllTextAsync(Path.Join(output, "Setup.cdx.json"), TestContext.Current.CancellationToken);
        Assert.Contains(expected, cyclonedx, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fallback evidence", cyclonedx, StringComparison.Ordinal);
    }
    /// <summary>
    ///     Test that the report options group the components, leave out the first-party ones and list the build-time
    ///     ones, in the built tool.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Report_GroupThirdPartyAndBuildOptions_ChangeReport()
    {
        // Arrange: an SBOM with a first-party, two third-party and a build-time component
        using var folder = new TestFolder();
        var sbom = Commands.ReportCommandTests.WriteOptionsSbom(folder);

        // Act
        var grouped = Runner.Run(out var byLicense, "dotnet", _dllPath, "report", sbom, "--group", "license");
        var third = Runner.Run(out var thirdParty, "dotnet", _dllPath, "report", sbom, "--third-party-only");
        var build = Runner.Run(out var withBuild, "dotnet", _dllPath, "report", sbom, "--build-dependencies");
        Runner.Run(out var plain, "dotnet", _dllPath, "report", sbom);

        // Assert: the license groups, the filter, and the build section each appear only with their option
        Assert.Equal(0, grouped);
        Assert.Contains("### Apache-2.0", byLicense);
        Assert.Contains("| Name | Version | Supplier |", byLicense);
        Assert.DoesNotContain("License |", byLicense);
        Assert.DoesNotContain("### Apache-2.0", plain);
        Assert.Contains("| Name | Version | License | Supplier |", plain);
        Assert.Equal(0, third);
        Assert.Contains("| Acme.Own |", plain);
        Assert.DoesNotContain("| Acme.Own |", thirdParty);
        Assert.Equal(0, build);
        Assert.DoesNotContain("| Build.Tool |", plain);
        Assert.Contains("| Build.Tool |", withBuild);
    }

    /// <summary>
    ///     Test that the Purl column appears only with --purl, in the built tool.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Report_Purl_AddsPurlColumnOnlyWhenAsked()
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = Commands.ReportCommandTests.WriteOptionsSbom(folder);

        // Act
        var plain = Runner.Run(out var without, "dotnet", _dllPath, "report", sbom);
        var purl = Runner.Run(out var with, "dotnet", _dllPath, "report", sbom, "--purl");

        // Assert
        Assert.Equal(0, plain);
        Assert.Contains("| Name | Version | License | Supplier |", without);
        Assert.DoesNotContain("Purl", without);
        Assert.DoesNotContain("pkg:nuget/Zed.Lib@2.0.0", without);
        Assert.Equal(0, purl);
        Assert.Contains("| Supplier | Purl |", with);
        Assert.Contains("`pkg:nuget/Zed.Lib@2.0.0`", with);
    }

    /// <summary>
    ///     Test that the check command evaluates the license policy and fails on a denied license, in the built tool.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Check_DeniedLicensePolicy_ExitsOne()
    {
        // Arrange: an SBOM with a denied license and a policy that denies it
        using var fixtures = new Commands.CheckFixtures();
        var sbom = fixtures.WriteGood("gpl.cdx.json", "GPL-3.0-only");
        var policy = fixtures.WriteDenyPolicy();

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "check", sbom, "--policy", policy);

        // Assert: the denied license is an error with its code
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM7301:", output);
    }

    /// <summary>
    ///     Test that --fail-on sets the severity at which the check command fails, in the built tool.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Check_FailOn_ThresholdSetsExitCode()
    {
        // Arrange: a deficient SBOM, whose findings are warnings
        using var fixtures = new Commands.CheckFixtures();
        var deficient = fixtures.WriteDeficient();

        // Act
        var onWarning = Runner.Run(out _, "dotnet", _dllPath, "check", deficient, "--fail-on", "warning");
        var onError = Runner.Run(out _, "dotnet", _dllPath, "check", deficient, "--fail-on", "error");

        // Assert: warnings fail the first run and pass the second
        Assert.Equal(1, onWarning);
        Assert.Equal(0, onError);
    }

    /// <summary>
    ///     Test that the built tool validates the SBOMs that it generates (exit code 0, CycloneDX 1.6 and SPDX 2.3), rejects a
    ///     corrupted copy (exit code 1, with the code and the location of the violation), an SBOM of an unsupported version
    ///     (exit code 1), and a call without a file, a missing file and an unknown profile (exit code 2), with the real exit
    ///     codes of the process, and that the self-test flag still exits 0 (decision D81).
    /// </summary>
    [Fact]
    public void SbomMarkTool_Validate_GeneratedSbomsAndCorruptedCopies_ExitCodesZeroOneAndTwo()
    {
        // Arrange: the SBOMs of the fixture package, a corrupted copy and a CycloneDX 1.3 file
        using var folder = new TestFolder();
        var (cyclonedx, _) = GenerateFixtureSbom(folder);
        var spdx = Path.Join(Path.GetDirectoryName(cyclonedx)!, GenerationFixture.BaseName + ".spdx.json");
        var corrupted = folder.Combine("corrupted.cdx.json");
        File.WriteAllText(corrupted, File.ReadAllText(cyclonedx).Replace("\"type\": \"library\"", "\"type\": \"gadget\"", StringComparison.Ordinal));
        var old = folder.Combine("old.cdx.json");
        File.WriteAllText(old, "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.3\",\"version\":1}");

        // Act: run the built tool for each case
        var valid = Runner.Run(out var validOutput, "dotnet", _dllPath, "validate", cyclonedx, spdx);
        var invalid = Runner.Run(out var invalidOutput, "dotnet", _dllPath, "validate", corrupted);
        var unsupported = Runner.Run(out var unsupportedOutput, "dotnet", _dllPath, "validate", old);
        var noFile = Runner.Run(out var noFileOutput, "dotnet", _dllPath, "validate");
        var missing = Runner.Run(out _, "dotnet", _dllPath, "validate", folder.Combine("missing.json"));
        var profile = Runner.Run(out _, "dotnet", _dllPath, "validate", cyclonedx, "--profile", "no-such-profile");
        var selfTest = Runner.Run(out _, "dotnet", _dllPath, "--validate", "--silent");

        // Assert: the documented exit codes, and the output that explains each
        Assert.True(valid == 0, validOutput);
        Assert.Contains(": valid (CycloneDX 1.6)", validOutput);
        Assert.Contains(": valid (SPDX 2.3)", validOutput);
        Assert.Equal(1, invalid);
        Assert.Contains("error SBM8001:", invalidOutput);
        Assert.Contains("#/components[", invalidOutput);
        Assert.Equal(1, unsupported);
        Assert.Contains("error SBM1004:", unsupportedOutput);
        Assert.Equal(2, noFile);
        Assert.Contains("validate requires at least one SBOM file", noFileOutput);
        Assert.Equal(2, missing);
        Assert.Equal(2, profile);
        Assert.Equal(0, selfTest);
    }
}
