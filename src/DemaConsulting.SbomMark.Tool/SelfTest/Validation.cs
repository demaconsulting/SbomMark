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

using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.Utilities;
using DemaConsulting.TestResults.IO;

namespace DemaConsulting.SbomMark.Tool.SelfTest;

/// <summary>
///     Provides self-validation functionality for the SbomMark.
/// </summary>
internal static class Validation
{
    /// <summary>
    ///     The option that silences the output of a command that a test runs.
    /// </summary>
    private const string SilentOption = "--silent";

    /// <summary>
    ///     The name of the CycloneDX document that the fixture package generates.
    /// </summary>
    private const string FixtureCycloneDxName = "Fixture.Lib.1.0.0.cdx.json";

    /// <summary>
    ///     The name of the SPDX document that the fixture package generates.
    /// </summary>
    private const string FixtureSpdxName = "Fixture.Lib.1.0.0.spdx.json";

    /// <summary>
    ///     The names of the two documents that the fixture package generates.
    /// </summary>
    private static readonly string[] FixtureDocumentNames = [FixtureCycloneDxName, FixtureSpdxName];

    /// <summary>
    ///     Runs self-validation tests and optionally writes results to a file.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <remarks>
    ///     If any self-test fails, <c>context.WriteError</c> is called for each failure, which sets
    ///     <c>context.ExitCode</c> to 1 as a side-effect. If a results file is requested and its
    ///     extension is unsupported, <c>context.WriteError</c> is also called, resulting in a
    ///     non-zero exit code.
    /// </remarks>
    public static void Run(Context context)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(context);

        // Print validation header
        PrintValidationHeader(context);

        // Create test results collection
        var testResults = new DemaConsulting.TestResults.TestResults
        {
            Name = "SbomMark Self-Validation"
        };

        // Run core functionality tests
        RunVersionTest(context, testResults);
        RunHelpTest(context, testResults);

        // Run generation and report tests, which build a small package in a temporary folder
        RunGenerateTest(context, testResults);
        RunDeterminismTest(context, testResults);
        RunReportTest(context, testResults);

        // Run the verification and extraction tests, which embed into the package that they build
        RunVerifyTest(context, testResults);
        RunExtractTest(context, testResults);
        var totalTests = testResults.Results.Count;
        var passedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Passed);
        var failedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Failed);

        // Print summary
        context.WriteLine("");
        context.WriteLine($"Total Tests: {totalTests}");
        context.WriteLine($"Passed: {passedTests}");
        if (failedTests > 0)
        {
            context.WriteError($"Failed: {failedTests}");
        }
        else
        {
            context.WriteLine($"Failed: {failedTests}");
        }

        // Write results file if requested
        if (context.ResultsFile != null)
        {
            WriteResultsFile(context, testResults);
        }
    }

    /// <summary>
    ///     Minimum width of the name column of the validation information table.
    /// </summary>
    private const int MinimumNameWidth = 19;

    /// <summary>
    ///     Minimum width of the value column of the validation information table.
    /// </summary>
    /// <remarks>
    ///     Typical values fit in 50 characters; a longer value widens the whole column so every line
    ///     of the table keeps the same width.
    /// </remarks>
    private const int MinimumValueWidth = 50;

    /// <summary>
    ///     Prints the validation header with system information.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintValidationHeader(Context context)
    {
        var heading = new string('#', context.HeadingDepth);
        context.WriteLine($"{heading} DEMA Consulting SbomMark");
        context.WriteLine("");

        // Collect the rows first so each column can be as wide as its longest entry
        (string Name, string Value)[] rows =
        [
            ("Tool Version", Program.Version),
            ("Machine Name", Environment.MachineName),
            ("OS Version", RuntimeInformation.OSDescription),
            ("DotNet Runtime", RuntimeInformation.FrameworkDescription),
            ("Time Stamp", $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC")
        ];
        foreach (var line in FormatInformationTable(rows))
        {
            context.WriteLine(line);
        }

        context.WriteLine("");
    }

    /// <summary>
    ///     Formats the validation information table as Markdown lines of one width.
    /// </summary>
    /// <remarks>
    ///     The header, the separator, and every row are padded from the same two column widths: each
    ///     column is as wide as its minimum or its longest entry (including the header text), whichever
    ///     is larger.
    /// </remarks>
    /// <param name="rows">The name and value of each row of the table.</param>
    /// <returns>The header line, the separator line, and one line per row.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="rows"/> is null.</exception>
    internal static IReadOnlyList<string> FormatInformationTable(IReadOnlyList<(string Name, string Value)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        // Compute each column width once, from the header text and every row
        const string nameHeader = "Information";
        const string valueHeader = "Value";
        var nameWidth = Math.Max(
            MinimumNameWidth,
            Math.Max(nameHeader.Length, rows.Select(row => row.Name.Length).DefaultIfEmpty(0).Max()));
        var valueWidth = Math.Max(
            MinimumValueWidth,
            Math.Max(valueHeader.Length, rows.Select(row => row.Value.Length).DefaultIfEmpty(0).Max()));

        // Build the header, separator, and rows from the same widths
        var lines = new List<string>(rows.Count + 2)
        {
            $"| {nameHeader.PadRight(nameWidth)} | {valueHeader.PadRight(valueWidth)} |",
            $"| :{new string('-', nameWidth - 1)} | :{new string('-', valueWidth - 1)} |"
        };
        lines.AddRange(rows.Select(row => $"| {row.Name.PadRight(nameWidth)} | {row.Value.PadRight(valueWidth)} |"));
        return lines;
    }

    /// <summary>
    ///     Runs a test for version display functionality.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunVersionTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult("SbomMarkTool_VersionDisplay");

        try
        {
            using var tempDir = new TemporaryDirectory();
            var logFile = Path.Join(tempDir.DirectoryPath, "version-test.log");

            // Build command line arguments
            var args = new List<string>
            {
                SilentOption,
                "--log", logFile,
                "--version"
            };

            // Run the program
            int exitCode;
            using (var testContext = Context.Create([.. args]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            // Check if execution succeeded
            if (exitCode == 0)
            {
                // Read log content
                var logContent = File.ReadAllText(logFile);

                // Verify version string is in log (version contains dots like 0.0.0)
                var versionPattern = new System.Text.RegularExpressions.Regex(
                    @"\b\d+\.\d+\.\d+",
                    System.Text.RegularExpressions.RegexOptions.None,
                    TimeSpan.FromSeconds(1));
                if (!string.IsNullOrWhiteSpace(logContent) &&
                    versionPattern.IsMatch(logContent))
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                    context.WriteLine($"✓ SbomMarkTool_VersionDisplay - Passed");
                }
                else
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                    test.ErrorMessage = "Version string not found in log";
                    context.WriteError($"✗ SbomMarkTool_VersionDisplay - Failed: Version string not found in log");
                }
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                test.ErrorMessage = $"Program exited with code {exitCode}";
                context.WriteError($"✗ SbomMarkTool_VersionDisplay - Failed: Exit code {exitCode}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            HandleTestException(test, context, "SbomMarkTool_VersionDisplay", ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     Runs a test for help display functionality.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunHelpTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult("SbomMarkTool_HelpDisplay");

        try
        {
            using var tempDir = new TemporaryDirectory();
            var logFile = Path.Join(tempDir.DirectoryPath, "help-test.log");

            // Build command line arguments
            var args = new List<string>
            {
                SilentOption,
                "--log", logFile,
                "--help"
            };

            // Run the program
            int exitCode;
            using (var testContext = Context.Create([.. args]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            // Check if execution succeeded
            if (exitCode == 0)
            {
                // Read log content
                var logContent = File.ReadAllText(logFile);

                // Verify help text is in log
                if (logContent.Contains("Usage:") && logContent.Contains("Options:"))
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                    context.WriteLine($"✓ SbomMarkTool_HelpDisplay - Passed");
                }
                else
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                    test.ErrorMessage = "Help text not found in log";
                    context.WriteError($"✗ SbomMarkTool_HelpDisplay - Failed: Help text not found in log");
                }
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                test.ErrorMessage = $"Program exited with code {exitCode}";
                context.WriteError($"✗ SbomMarkTool_HelpDisplay - Failed: Exit code {exitCode}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            HandleTestException(test, context, "SbomMarkTool_HelpDisplay", ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     The fixed time stamp of the generation tests, so that the generated files do not depend on the clock.
    /// </summary>
    private const string FixedTimestamp = "2026-01-01T00:00:00Z";

    /// <summary>
    ///     Runs a test that generates both SBOM formats of a small package.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunGenerateTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_GenerateBothFormats", directory =>
        {
            // Generate both formats from the fixture and check that each file loads as its own format
            var fixture = CreateFixture(directory);
            var output = Path.Join(directory, "out");
            var exitCode = RunProgram(GenerateArguments(fixture, output));
            if (exitCode != 0)
            {
                return $"Exit code {exitCode}";
            }

            var cyclonedx = SbomDocument.Load(Path.Join(output, FixtureCycloneDxName));
            var spdx = SbomDocument.Load(Path.Join(output, FixtureSpdxName));
            return cyclonedx.Format == SbomFormat.CycloneDx && spdx.Format == SbomFormat.Spdx &&
                   cyclonedx.Subject?.Name == "Fixture.Lib" && spdx.Subject?.Name == "Fixture.Lib"
                ? null
                : "The generated files do not describe Fixture.Lib in both formats";
        });

    /// <summary>
    ///     Runs a test that generation with a fixed time stamp is deterministic.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunDeterminismTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_GenerateDeterminism", directory =>
        {
            // Generate twice from the same fixture and compare the bytes of every file
            var fixture = CreateFixture(directory);
            var first = Path.Join(directory, "first");
            var second = Path.Join(directory, "second");
            if (RunProgram(GenerateArguments(fixture, first)) != 0 || RunProgram(GenerateArguments(fixture, second)) != 0)
            {
                return "Generation failed";
            }

            var differing = FixtureDocumentNames
                .FirstOrDefault(name => !File.ReadAllBytes(Path.Join(first, name)).SequenceEqual(File.ReadAllBytes(Path.Join(second, name))));
            return differing == null ? null : $"{differing} differs between two runs";
        });

    /// <summary>
    ///     Runs a test that the dependency report names the dependencies of a generated SBOM.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunReportTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_ReportDependencies", directory =>
        {
            // Generate the SBOM, then write its dependency report one heading level down
            var fixture = CreateFixture(directory);
            var output = Path.Join(directory, "out");
            var report = Path.Join(directory, "dependencies.md");
            var exitCode = RunProgram(GenerateArguments(fixture, output, "cyclonedx"));
            if (exitCode == 0)
            {
                exitCode = RunProgram(
                    SilentOption, "report", Path.Join(output, FixtureCycloneDxName), "--output", report, "--depth", "2");
            }

            if (exitCode != 0)
            {
                return $"Exit code {exitCode}";
            }

            var text = File.ReadAllText(report);
            return text.StartsWith("## ", StringComparison.Ordinal) && text.Contains("Fixture.Dep", StringComparison.Ordinal)
                ? null
                : "The report has no level-2 title or does not list Fixture.Dep";
        });

    /// <summary>
    ///     Runs a test that verification accepts an untouched package and rejects a package with an extra file.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunVerifyTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_VerifyPackage", directory =>
        {
            // Embed the SBOMs into the fixture package, then verify it before and after a file is added
            var fixture = CreateFixture(directory);
            if (RunProgram([.. GenerateArguments(fixture, Path.Join(directory, "out")), "--embed"]) != 0)
            {
                return "Embedding failed";
            }

            if (RunProgram("verify", fixture.Package) != 0)
            {
                return "An untouched package did not verify";
            }

            using (var archive = ZipFile.Open(fixture.Package, ZipArchiveMode.Update))
            {
                AddEntry(archive, "content/added.txt", "added"u8.ToArray());
            }

            return RunProgram("verify", fixture.Package) == 1 ? null : "A package with an extra file did not fail verification";
        });

    /// <summary>
    ///     Runs a test that the extracted SBOMs carry the SHA-512 of the package.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunExtractTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_ExtractSidecars", directory =>
        {
            // Embed, extract, and look for the hash of the package in the sidecar
            var fixture = CreateFixture(directory);
            var sidecars = Path.Join(directory, "sidecars");
            if (RunProgram([.. GenerateArguments(fixture, Path.Join(directory, "out")), "--embed"]) != 0 ||
                RunProgram("extract", fixture.Package, "--output", sidecars) != 0)
            {
                return "Embedding or extraction failed";
            }

            var hash = Convert.ToHexString(System.Security.Cryptography.SHA512.HashData(File.ReadAllBytes(fixture.Package))).ToLowerInvariant();
            var sidecar = File.ReadAllText(Path.Join(sidecars, FixtureCycloneDxName));
            return sidecar.Contains(hash, StringComparison.Ordinal) && File.Exists(Path.Join(sidecars, FixtureSpdxName))
                ? null
                : "The sidecar does not carry the SHA-512 of the package";
        });

    /// <summary>
    ///     Runs one check in a temporary folder and records its outcome.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <param name="testName">The name of the test.</param>
    /// <param name="check">
    ///     The check: it gets the temporary folder and returns null when the test passes, or the reason it failed.
    /// </param>
    private static void RunCheck(
        Context context,
        DemaConsulting.TestResults.TestResults testResults,
        string testName,
        Func<string, string?> check)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult(testName);

        try
        {
            using var tempDir = new TemporaryDirectory();
            var failure = check(tempDir.DirectoryPath);
            if (failure == null)
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                context.WriteLine($"✓ {testName} - Passed");
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                test.ErrorMessage = failure;
                context.WriteError($"✗ {testName} - Failed: {failure}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            HandleTestException(test, context, testName, ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     Runs the program with arguments, without console output, and returns its exit code.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code of the run.</returns>
    private static int RunProgram(params string[] args)
    {
        using var testContext = Context.Create([.. args, SilentOption]);
        Program.Run(testContext);
        return testContext.ExitCode;
    }

    /// <summary>
    ///     Builds the arguments of the generate command for the fixture package.
    /// </summary>
    /// <param name="fixture">The fixture files.</param>
    /// <param name="output">The output folder.</param>
    /// <param name="format">The value of <c>--format</c>.</param>
    /// <returns>The arguments.</returns>
    private static string[] GenerateArguments(GenerationFixture fixture, string output, string format = "all") =>
    [
        "generate",
        "--nupkg", fixture.Package,
        "--assets", $"{fixture.Assets};tfm=net10.0",
        "--package-folder", fixture.Packages,
        "--output", output,
        "--format", format,
        "--timestamp", FixedTimestamp
    ];

    /// <summary>
    ///     Writes the files of a small package into a folder: the package, its <c>project.assets.json</c>, and the
    ///     package folder of its one dependency.
    /// </summary>
    /// <param name="directory">The folder that receives the files.</param>
    /// <returns>The paths of the package and of the assets file.</returns>
    private static GenerationFixture CreateFixture(string directory)
    {
        // The package folder of the dependency, as NuGet restores it
        var packages = Path.Join(directory, "packages");
        var dependencyFolder = Path.Join(packages, "fixture.dep", "1.2.3");
        Directory.CreateDirectory(dependencyFolder);
        File.WriteAllText(
            Path.Join(dependencyFolder, "fixture.dep.nuspec"),
            """
            <?xml version="1.0" encoding="utf-8"?>
            <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
              <metadata>
                <id>Fixture.Dep</id>
                <version>1.2.3</version>
                <authors>Fixture Dependency Author</authors>
                <description>Fixture dependency</description>
                <license type="expression">MIT</license>
              </metadata>
            </package>
            """);
        File.WriteAllText(
            Path.Join(dependencyFolder, ".nupkg.metadata"),
            """{"version":2,"contentHash":"AAAA","source":"https://api.nuget.org/v3/index.json"}""");

        // The package itself: a nuspec, an assembly (the MZ signature marks it as a binary), and a readme
        var package = Path.Join(directory, "Fixture.Lib.1.0.0.nupkg");
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            AddEntry(
                archive,
                "Fixture.Lib.nuspec",
                Encoding.UTF8.GetBytes(
                    """
                    <?xml version="1.0" encoding="utf-8"?>
                    <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
                      <metadata>
                        <id>Fixture.Lib</id>
                        <version>1.0.0</version>
                        <authors>Fixture Author</authors>
                        <description>Fixture library</description>
                        <license type="expression">MIT</license>
                        <dependencies>
                          <group targetFramework="net10.0">
                            <dependency id="Fixture.Dep" version="1.2.3" />
                          </group>
                        </dependencies>
                      </metadata>
                    </package>
                    """));
            AddEntry(archive, "lib/net10.0/Fixture.Lib.dll", [(byte)'M', (byte)'Z', .. new byte[62]]);
            AddEntry(archive, "README.md", "Fixture library"u8.ToArray());
        }

        // A restore result that lists the dependency for net10.0 and points at the package folder
        var assets = Path.Join(directory, "project.assets.json");
        File.WriteAllText(
            assets,
            $$"""
            {
              "version": 3,
              "targets": {
                "net10.0": {
                  "Fixture.Dep/1.2.3": {
                    "type": "package",
                    "compile": { "lib/net10.0/Fixture.Dep.dll": {} },
                    "runtime": { "lib/net10.0/Fixture.Dep.dll": {} }
                  }
                }
              },
              "libraries": {
                "Fixture.Dep/1.2.3": {
                  "sha512": "AAAA",
                  "type": "package",
                  "path": "fixture.dep/1.2.3",
                  "files": [ "fixture.dep.nuspec", "lib/net10.0/Fixture.Dep.dll" ]
                }
              },
              "projectFileDependencyGroups": { "net10.0": [ "Fixture.Dep >= 1.2.3" ] },
              "packageFolders": { {{JsonSerializer.Serialize(packages)}}: {} },
              "project": {
                "version": "1.0.0",
                "restore": { "projectName": "Fixture.Lib" },
                "frameworks": {
                  "net10.0": {
                    "targetAlias": "net10.0",
                    "dependencies": { "Fixture.Dep": { "target": "Package", "version": "[1.2.3, )" } }
                  }
                }
              }
            }
            """);

        return new GenerationFixture(package, assets, packages);
    }

    /// <summary>
    ///     Adds a file to a package archive.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="name">The path of the entry in the archive.</param>
    /// <param name="content">The content of the file.</param>
    private static void AddEntry(ZipArchive archive, string name, byte[] content)
    {
        using var stream = archive.CreateEntry(name).Open();
        stream.Write(content, 0, content.Length);
    }

    /// <summary>
    ///     The files that <see cref="CreateFixture"/> writes.
    /// </summary>
    /// <param name="Package">The path of the <c>.nupkg</c> file.</param>
    /// <param name="Assets">The path of the <c>project.assets.json</c> file.</param>
    /// <param name="Packages">The package folder, which the run is told is the NuGet package folder.</param>
    private sealed record GenerationFixture(string Package, string Assets, string Packages);

    /// <summary>
    ///     Writes test results to a file in TRX or JUnit format.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results to write.</param>
    private static void WriteResultsFile(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        if (context.ResultsFile == null)
        {
            return;
        }

        try
        {
            var extension = Path.GetExtension(context.ResultsFile).ToLowerInvariant();
            string content;

            if (extension == ".trx")
            {
                content = TrxSerializer.Serialize(testResults);
            }
            else if (extension == ".xml")
            {
                // Assume JUnit format for .xml extension
                content = JUnitSerializer.Serialize(testResults);
            }
            else
            {
                context.WriteError($"Error: Unsupported results file format '{extension}'. Use .trx or .xml extension.");
                return;
            }

            // Create the folder of the results file when it does not exist, then write the file
            PathHelpers.CreateParentDirectory(context.ResultsFile);
            File.WriteAllText(context.ResultsFile, content);
            context.WriteLine($"Results written to {context.ResultsFile}");
        }
        // Generic catch is justified here as a top-level handler that reports any failure to write the
        // results file as an 'Error:' line with exit code 1. Expected exceptions from
        // PathHelpers.CreateParentDirectory and the write are IOException, UnauthorizedAccessException,
        // NotSupportedException, and ArgumentException (a malformed path, such as one with a NUL character).
        catch (Exception ex)
        {
            context.WriteError($"Error: Failed to write results file: {ex.Message}");
        }
    }

    /// <summary>
    ///     Creates a new test result object with common properties.
    /// </summary>
    /// <param name="testName">The name of the test.</param>
    /// <returns>A new test result object.</returns>
    private static DemaConsulting.TestResults.TestResult CreateTestResult(string testName)
    {
        return new DemaConsulting.TestResults.TestResult
        {
            Name = testName,
            ClassName = "Validation",
            CodeBase = "SbomMark"
        };
    }

    /// <summary>
    ///     Finalizes a test result by setting its duration and adding it to the collection.
    /// </summary>
    /// <param name="test">The test result to finalize.</param>
    /// <param name="startTime">The start time of the test.</param>
    /// <param name="testResults">The test results collection to add to.</param>
    private static void FinalizeTestResult(
        DemaConsulting.TestResults.TestResult test,
        DateTime startTime,
        DemaConsulting.TestResults.TestResults testResults)
    {
        test.Duration = DateTime.UtcNow - startTime;
        testResults.Results.Add(test);
    }

    /// <summary>
    ///     Handles test exceptions by setting failure information and logging the error.
    /// </summary>
    /// <param name="test">The test result to update.</param>
    /// <param name="context">The context for output.</param>
    /// <param name="testName">The name of the test for error messages.</param>
    /// <param name="ex">The exception that occurred.</param>
    private static void HandleTestException(
        DemaConsulting.TestResults.TestResult test,
        Context context,
        string testName,
        Exception ex)
    {
        test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
        test.ErrorMessage = $"Exception: {ex.Message}";
        context.WriteError($"✗ {testName} - FAILED: {ex.Message}");
    }

    /// <summary>
    ///     Represents a temporary directory that is automatically deleted when disposed.
    /// </summary>
    private sealed class TemporaryDirectory : IDisposable
    {
        /// <summary>
        ///     Gets the path to the temporary directory.
        /// </summary>
        public string DirectoryPath { get; }

        /// <summary>
        ///     Initializes a new instance of the <see cref="TemporaryDirectory"/> class.
        /// </summary>
        public TemporaryDirectory()
        {
            DirectoryPath = Path.Join(Path.GetTempPath(), $"sbommark_validation_{Guid.NewGuid()}");

            try
            {
                Directory.CreateDirectory(DirectoryPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                throw new InvalidOperationException($"Failed to create temporary directory: {ex.Message}", ex);
            }
        }

        /// <summary>
        ///     Deletes the temporary directory and all its contents.
        /// </summary>
        public void Dispose()
        {
            try
            {
                if (Directory.Exists(DirectoryPath))
                {
                    Directory.Delete(DirectoryPath, true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Ignore cleanup errors during disposal
            }
        }
    }
}
