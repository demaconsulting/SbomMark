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
using DemaConsulting.SbomMark.Tool.Commands;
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
    ///     The path of the assembly of the fixture package, which the tests that change the package replace.
    /// </summary>
    private const string FixtureAssemblyEntry = "lib/net10.0/Fixture.Lib.dll";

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

        // Run the negative and edge tests: each proves that the tool fails, and fails the right way, where it must
        RunGenerateSingleFormatsTest(context, testResults);
        RunVerifyModifiedTest(context, testResults);
        RunVerifyRemovedTest(context, testResults);
        RunExtractRoundTripTest(context, testResults);
        RunNoEmbeddedSbomTest(context, testResults);
        RunCheckFailsTest(context, testResults);
        RunCheckPassesTest(context, testResults);
        RunCheckRejectsBadInputTest(context, testResults);
        RunBothFormatsTest(context, testResults);
        RunUsageErrorsTest(context, testResults);
        RunValidateCommandTest(context, testResults, SchemaValidator.IsEngineAvailable);
        var totalTests = testResults.Results.Count;
        var passedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Passed);
        var failedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Failed);
        var skippedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.NotExecuted);

        // Print summary
        context.WriteLine("");
        context.WriteLine($"Total Tests: {totalTests}");
        context.WriteLine($"Passed: {passedTests}");
        if (skippedTests > 0)
        {
            context.WriteLine($"Skipped: {skippedTests}");
        }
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
    ///     Runs a test that the extracted SBOMs carry the SHA-512 of the package, and that the SPDX file keeps the
    ///     namespace base of the embedded document.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunExtractTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_ExtractSidecars", directory =>
        {
            // Embed under a namespace base of the project, extract, and look for the hash of the package in the sidecar
            const string namespaceBase = "https://example.com/sbommark-validation";
            var fixture = CreateFixture(directory);
            var sidecars = Path.Join(directory, "sidecars");
            if (RunProgram([.. GenerateArguments(fixture, Path.Join(directory, "out")), "--embed", "--namespace-base", namespaceBase]) != 0 ||
                RunProgram("extract", fixture.Package, "--output", sidecars) != 0)
            {
                return "Embedding or extraction failed";
            }

            var hash = Convert.ToHexString(System.Security.Cryptography.SHA512.HashData(File.ReadAllBytes(fixture.Package))).ToLowerInvariant();
            var sidecar = File.ReadAllText(Path.Join(sidecars, FixtureCycloneDxName));
            if (!sidecar.Contains(hash, StringComparison.Ordinal) || !File.Exists(Path.Join(sidecars, FixtureSpdxName)))
            {
                return "The sidecar does not carry the SHA-512 of the package";
            }

            // The SPDX sidecar is a new document, but under the base that the embedded document was generated with
            using var spdx = JsonDocument.Parse(File.ReadAllText(Path.Join(sidecars, FixtureSpdxName)));
            var documentNamespace = spdx.RootElement.TryGetProperty("documentNamespace", out var value) ? value.GetString() : null;
            return documentNamespace != null && documentNamespace.StartsWith(namespaceBase + "/", StringComparison.Ordinal)
                ? null
                : $"The SPDX sidecar namespace {documentNamespace} is not under the embedded base {namespaceBase}";
        });

    /// <summary>
    ///     Runs a test that each output format can be generated alone, and that only the requested one is written.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunGenerateSingleFormatsTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_GenerateSingleFormats", directory =>
        {
            // Generate each format alone from the same fixture
            var fixture = CreateFixture(directory);
            var cyclonedx = Path.Join(directory, "cyclonedx");
            var spdx = Path.Join(directory, "spdx");
            if (RunProgram(GenerateArguments(fixture, cyclonedx, "cyclonedx")) != 0 ||
                RunProgram(GenerateArguments(fixture, spdx, "spdx")) != 0)
            {
                return "Generation of a single format failed";
            }

            if (!File.Exists(Path.Join(cyclonedx, FixtureCycloneDxName)) || File.Exists(Path.Join(cyclonedx, FixtureSpdxName)))
            {
                return "--format cyclonedx did not write exactly the CycloneDX file";
            }

            return File.Exists(Path.Join(spdx, FixtureSpdxName)) && !File.Exists(Path.Join(spdx, FixtureCycloneDxName))
                ? null
                : "--format spdx did not write exactly the SPDX file";
        });

    /// <summary>
    ///     Runs a test that verification fails for a package whose file was changed after the SBOMs were embedded.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunVerifyModifiedTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_VerifyDetectsModifiedFile", directory =>
        {
            // Embed, then replace the assembly of the package by another one
            var fixture = CreateEmbeddedFixture(directory);
            using (var archive = ZipFile.Open(fixture.Package, ZipArchiveMode.Update))
            {
                archive.GetEntry(FixtureAssemblyEntry)?.Delete();
                AddEntry(archive, FixtureAssemblyEntry, [(byte)'M', (byte)'Z', 1, .. new byte[61]]);
            }

            return ExpectCodedFailure(directory, "A package with a modified file", "SBM60", "verify", fixture.Package);
        });

    /// <summary>
    ///     Runs a test that verification fails for a package from which a file was removed after the SBOMs were embedded.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunVerifyRemovedTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_VerifyDetectsRemovedFile", directory =>
        {
            // Embed, then delete the readme of the package
            var fixture = CreateEmbeddedFixture(directory);
            using (var archive = ZipFile.Open(fixture.Package, ZipArchiveMode.Update))
            {
                archive.GetEntry("README.md")?.Delete();
            }

            return ExpectCodedFailure(directory, "A package with a removed file", "SBM60", "verify", fixture.Package);
        });

    /// <summary>
    ///     Runs a test that the SBOMs extracted from a package verify against that package, and can be reported on.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunExtractRoundTripTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_ExtractRoundTrip", directory =>
        {
            // Embed and extract, then use each extracted file as the SBOM that the package is verified against
            var fixture = CreateEmbeddedFixture(directory);
            var sidecars = Path.Join(directory, "sidecars");
            if (RunProgram("extract", fixture.Package, "--output", sidecars) != 0)
            {
                return "Extraction failed";
            }

            var cyclonedx = Path.Join(sidecars, FixtureCycloneDxName);
            var spdx = Path.Join(sidecars, FixtureSpdxName);
            return ExpectSuccess(directory, "Verification against the extracted CycloneDX file", "verify", fixture.Package, "--sbom", cyclonedx) ??
                   ExpectSuccess(directory, "Verification against the extracted SPDX file", "verify", fixture.Package, "--sbom", spdx) ??
                   ExpectSuccess(directory, "The report of the extracted CycloneDX file", "report", cyclonedx, "--output", Path.Join(directory, "round-trip.md")) ??
                   (File.ReadAllText(Path.Join(directory, "round-trip.md")).Contains("Fixture.Dep", StringComparison.Ordinal)
                       ? null
                       : "The report of the extracted file does not list Fixture.Dep");
        });

    /// <summary>
    ///     Runs a test that every command that needs an embedded SBOM fails with SBM6001 for a package without one.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunNoEmbeddedSbomTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_NoEmbeddedSbom", directory =>
        {
            // The fixture package is not embedded into
            var fixture = CreateFixture(directory);
            var sidecars = Path.Join(directory, "sidecars");
            return ExpectCodedFailure(directory, "Verification", "SBM6001", "verify", fixture.Package) ??
                   ExpectCodedFailure(directory, "The check", "SBM6001", "check", fixture.Package) ??
                   ExpectCodedFailure(directory, "The report", "SBM6001", "report", fixture.Package) ??
                   ExpectCodedFailure(directory, "The extraction", "SBM6001", "extract", fixture.Package, "--output", sidecars) ??
                   (Directory.Exists(sidecars) ? "The extraction wrote files for a package without an SBOM" : null);
        });

    /// <summary>
    ///     Runs a test that a license policy that denies a license of the SBOM fails the check with exit code 1.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunCheckFailsTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_CheckFailsOnFinding", directory =>
        {
            // Check the generated SBOM against a policy that denies MIT, the license of every component of the fixture
            var fixture = CreateFixture(directory);
            var output = Path.Join(directory, "out");
            if (RunProgram(GenerateArguments(fixture, output, "cyclonedx")) != 0)
            {
                return "Generation failed";
            }

            var policy = WritePolicy(directory, "deny.yaml", "deny: [MIT]");
            return ExpectCodedFailure(
                directory,
                "The check against a policy that denies MIT",
                "SBM7301",
                "check", Path.Join(output, FixtureCycloneDxName), "--policy", policy, "--fail-on", "error");
        });

    /// <summary>
    ///     Runs a test that a document without a finding passes the check with exit code 0.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunCheckPassesTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_CheckPassesCleanDocument", directory =>
        {
            // Check the generated SBOM against a policy that allows MIT, and gate on any finding
            var fixture = CreateFixture(directory);
            var output = Path.Join(directory, "out");
            if (RunProgram(GenerateArguments(fixture, output, "cyclonedx")) != 0)
            {
                return "Generation failed";
            }

            var policy = WritePolicy(directory, "allow.yaml", "allow: [MIT]");
            var (exitCode, log) = RunLogged(directory, "check", Path.Join(output, FixtureCycloneDxName), "--policy", policy, "--fail-on", "warning");
            return exitCode == 0 && log.Contains("No findings.", StringComparison.Ordinal)
                ? null
                : $"Exit code {exitCode}, and the log does not say 'No findings.'";
        });

    /// <summary>
    ///     Runs a test that a missing SBOM, an unknown profile and a missing policy file fail the check with their codes.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunCheckRejectsBadInputTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_CheckRejectsBadInput", directory =>
        {
            var fixture = CreateFixture(directory);
            var output = Path.Join(directory, "out");
            if (RunProgram(GenerateArguments(fixture, output, "cyclonedx")) != 0)
            {
                return "Generation failed";
            }

            var document = Path.Join(output, FixtureCycloneDxName);
            return ExpectCodedFailure(directory, "A missing SBOM file", "SBM1001", "check", Path.Join(directory, "missing.cdx.json")) ??
                   ExpectCodedFailure(directory, "An unknown profile", "SBM7306", "check", document, "--profile", "no-such-profile") ??
                   ExpectCodedFailure(directory, "A missing policy file", "SBM7305", "check", document, "--policy", Path.Join(directory, "missing.yaml"));
        });

    /// <summary>
    ///     Runs a test that the check and the report accept the SBOMs of both formats.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunBothFormatsTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_CheckAndReportBothFormats", directory =>
        {
            var fixture = CreateFixture(directory);
            var output = Path.Join(directory, "out");
            if (RunProgram(GenerateArguments(fixture, output)) != 0)
            {
                return "Generation failed";
            }

            var allow = WritePolicy(directory, "allow.yaml", "allow: [MIT]");
            var deny = WritePolicy(directory, "deny.yaml", "deny: [MIT]");
            foreach (var name in FixtureDocumentNames)
            {
                var document = Path.Join(output, name);
                var report = Path.Join(directory, name + ".md");
                var failure =
                    ExpectSuccess(directory, $"The check of {name} against a policy that allows its license", "check", document, "--policy", allow) ??
                    ExpectCodedFailure(directory, $"The check of {name} against a policy that denies its license", "SBM7301", "check", document, "--policy", deny, "--fail-on", "error") ??
                    ExpectSuccess(directory, $"The report of {name}", "report", document, "--output", report) ??
                    (File.ReadAllText(report).Contains("Fixture.Dep", StringComparison.Ordinal) ? null : $"The report of {name} does not list Fixture.Dep");
                if (failure != null)
                {
                    return failure;
                }
            }

            return null;
        });

    /// <summary>
    ///     Runs a test that invalid command lines are usage errors, which the tool reports with exit code 1.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunUsageErrorsTest(Context context, DemaConsulting.TestResults.TestResults testResults) =>
        RunCheck(context, testResults, "SbomMarkTool_UsageErrors", directory =>
        {
            var fixture = CreateFixture(directory);
            var output = Path.Join(directory, "out");
            var results = Path.Join(directory, "results.trx");

            // Every one of these must be refused as a usage error, before any work is done
            (string Name, string[] Arguments)[] cases =
            [
                ("an unknown command", ["no-such-command"]),
                ("an unknown option", ["--no-such-option"]),
                ("a command without its input", ["check"]),
                ("a generate command without a source", ["generate", "--output", output]),
                ("an option without its value", ["generate", "--nupkg"]),
                ("an unknown format", [.. GenerateArguments(fixture, output, "xml")]),
                ("an extract command without its folder", ["extract", fixture.Package]),
                ("--results without --validate", ["--results", results]),
            ];
            foreach (var (name, arguments) in cases)
            {
                if (!IsUsageError(arguments))
                {
                    return $"{name} was not refused as a usage error";
                }
            }

            return Directory.Exists(output) || File.Exists(results)
                ? "A refused command line left files behind"
                : null;
        });

    /// <summary>
    ///     Runs a test that the validate command accepts the generated SBOMs of both formats (exit code 0), rejects a
    ///     corrupted copy with the code of a schema violation (exit code 1), and refuses a call without a file and a file
    ///     that does not exist as usage errors (exit code 2). The test is skipped, and recorded as not executed rather
    ///     than failed, when this copy of the tool has no schema engine (the tool that the MSBuild package bundles leaves
    ///     it out, decision D81), because <c>validate</c> cannot run there.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <param name="engineAvailable">Whether this copy of the tool has the schema engine.</param>
    internal static void RunValidateCommandTest(
        Context context,
        DemaConsulting.TestResults.TestResults testResults,
        bool engineAvailable)
    {
        const string testName = "SbomMarkTool_ValidateCommand";
        if (!engineAvailable)
        {
            var skipped = CreateTestResult(testName);
            skipped.Outcome = DemaConsulting.TestResults.TestOutcome.NotExecuted;
            skipped.ErrorMessage = "Skipped: this copy of the tool has no schema engine (NJsonSchema), so validate cannot run";
            context.WriteLine($"- {testName} - Skipped: this copy of the tool has no schema engine, so validate cannot run");
            FinalizeTestResult(skipped, DateTime.UtcNow, testResults);
            return;
        }

        RunCheck(context, testResults, testName, ValidateCommandCheck);
    }

    /// <summary>
    ///     The check of <c>SbomMarkTool_ValidateCommand</c>.
    /// </summary>
    /// <param name="directory">The temporary folder.</param>
    /// <returns>Null when the test passes; otherwise the reason it failed.</returns>
    private static string? ValidateCommandCheck(string directory)
    {
        var fixture = CreateFixture(directory);
        var output = Path.Join(directory, "out");
        if (RunProgram(GenerateArguments(fixture, output)) != 0)
        {
            return "Generation failed";
        }

        // Both generated documents conform to the official schema of their format
        foreach (var name in FixtureDocumentNames)
        {
            var accepted = ExpectSuccess(directory, $"The validation of {name}", "validate", Path.Join(output, name));
            if (accepted != null)
            {
                return accepted;
            }
        }

        // A copy with a component of an unknown type does not, and is reported with the code of a schema violation
        var document = Path.Join(output, FixtureCycloneDxName);
        const string valid = "\"type\": \"library\"";
        var text = File.ReadAllText(document);
        if (!text.Contains(valid, StringComparison.Ordinal))
        {
            return "The generated CycloneDX SBOM has no library component to corrupt";
        }

        var corrupted = Path.Join(directory, "corrupted.cdx.json");
        File.WriteAllText(corrupted, text.Replace(valid, "\"type\": \"gadget\"", StringComparison.Ordinal));
        var rejected = ExpectCodedFailure(directory, "The validation of a corrupted SBOM", "SBM8001", "validate", corrupted);
        if (rejected != null)
        {
            return rejected;
        }

        // A call without a file and a file that does not exist are usage errors, which exit with 2 and not with 1
        var missing = Path.Join(directory, "missing.cdx.json");
        if (!IsUsageError(["validate"]) || !IsUsageError(["validate", missing]))
        {
            return "A validate command without a file, or with a missing file, was not refused as a usage error";
        }

        return Program.ExitCodeOfExpectedError(["validate", missing]) == 2 && Program.ExitCodeOfExpectedError(["check", missing]) == 1
            ? null
            : "The usage error of validate does not exit with 2, or another command does not exit with 1";
    }

    /// <summary>
    ///     Runs a command and checks that it exits with 0.
    /// </summary>
    /// <param name="directory">The temporary folder, which receives the log of the run.</param>
    /// <param name="what">What the run does, for the failure message.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>Null when it exits with 0; otherwise the reason it failed.</returns>
    private static string? ExpectSuccess(string directory, string what, params string[] args)
    {
        var (exitCode, log) = RunLogged(directory, args);
        return exitCode == 0 ? null : $"{what} exited with code {exitCode}: {FirstLine(log)}";
    }

    /// <summary>
    ///     Runs a command and checks that it exits with 1 and reports an error whose code starts as given.
    /// </summary>
    /// <param name="directory">The temporary folder, which receives the log of the run.</param>
    /// <param name="what">What the run does, for the failure message.</param>
    /// <param name="code">The code, or the start of the code, that the error must carry.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>Null when it fails as expected; otherwise the reason it did not.</returns>
    private static string? ExpectCodedFailure(string directory, string what, string code, params string[] args)
    {
        var (exitCode, log) = RunLogged(directory, args);
        if (exitCode != 1)
        {
            return $"{what} exited with code {exitCode} instead of 1";
        }

        return log.Contains($"error {code}", StringComparison.Ordinal)
            ? null
            : $"{what} did not report an error {code}: {FirstLine(log)}";
    }

    /// <summary>
    ///     Gets the first line of a text, for a failure message.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The first line, or a note that the text is empty.</returns>
    private static string FirstLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "no output";

    /// <summary>
    ///     Writes a license policy file.
    /// </summary>
    /// <param name="directory">The folder that receives the file.</param>
    /// <param name="name">The file name.</param>
    /// <param name="rules">The rules, as YAML lines that follow the schema line.</param>
    /// <returns>The path of the file.</returns>
    private static string WritePolicy(string directory, string name, string rules)
    {
        var path = Path.Join(directory, name);
        File.WriteAllText(path, $"schema: sbommark-license-policy/1\n{rules}\nnoassertion: ignore\n");
        return path;
    }

    /// <summary>
    ///     Writes the fixture package and embeds the SBOMs of both formats into it.
    /// </summary>
    /// <param name="directory">The folder that receives the files.</param>
    /// <returns>The fixture files.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the embedding fails.</exception>
    private static GenerationFixture CreateEmbeddedFixture(string directory)
    {
        var fixture = CreateFixture(directory);
        return RunProgram([.. GenerateArguments(fixture, Path.Join(directory, "out")), "--embed"]) == 0
            ? fixture
            : throw new InvalidOperationException("Embedding failed");
    }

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
    ///     Runs the program with arguments, without console output, and returns its exit code and its log.
    /// </summary>
    /// <param name="directory">The folder that receives the log file.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code of the run and everything it wrote, errors included.</returns>
    private static (int ExitCode, string Log) RunLogged(string directory, params string[] args)
    {
        var logFile = Path.Join(directory, $"run-{Guid.NewGuid():N}.log");
        var exitCode = RunProgram([.. args, "--log", logFile]);
        return (exitCode, File.Exists(logFile) ? File.ReadAllText(logFile) : string.Empty);
    }

    /// <summary>
    ///     Runs the program with arguments and tells whether it refused them as a usage error.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>
    ///     <see langword="true"/> when the arguments were refused with an <see cref="ArgumentException"/>, which
    ///     <see cref="Program.Main"/> reports as an <c>Error:</c> line with exit code 1; otherwise
    ///     <see langword="false"/>.
    /// </returns>
    private static bool IsUsageError(string[] args)
    {
        try
        {
            RunProgram(args);
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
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
            AddEntry(archive, FixtureAssemblyEntry, [(byte)'M', (byte)'Z', .. new byte[62]]);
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
