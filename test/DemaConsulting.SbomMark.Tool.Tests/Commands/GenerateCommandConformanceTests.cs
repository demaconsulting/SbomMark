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

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Tool.Commands;
using NJsonSchema;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the conformance output of the GenerateCommand class and its helper <c>ConformanceReport</c>: the
///     summary line, <c>--verbose</c>, the JSON report <c>--conformance-report</c> and the opt-in gate
///     <c>--conformance-fail-on</c> (decision D80).
/// </summary>
public class GenerateCommandConformanceTests
{
    /// <summary>
    ///     The name of the embedded JSON Schema of the report.
    /// </summary>
    private const string SchemaResource = "DemaConsulting.SbomMark.Tool.Commands.sbommark-conformance-report-1.schema.json";

    /// <summary>
    ///     Test that the default output prints one summary line for the profile and none of its findings, says where the
    ///     findings are, and still writes both SBOMs.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConformanceDefault_PrintsOneSummaryLineAndNoFindings()
    {
        // Arrange: the fixture package, whose SBOM fails several BSI rules
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(folder.Combine("out")));

        // Assert: one line with the counts and the hint, no finding line, and the files
        Assert.Equal(0, exitCode);
        var lines = Lines(log);
        var summary = Assert.Single(lines, l => l.StartsWith("Conformance ", StringComparison.Ordinal));
        Assert.Matches(@"^Conformance bsi-tr-03183-2: \d+ finding\(s\): 0 error\(s\), \d+ warning\(s\)\. Use --verbose or --conformance-report <file> for the findings\.$", summary);
        Assert.DoesNotContain(lines, l => l.StartsWith("warning SBM7", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.StartsWith("info SBM7", StringComparison.Ordinal));
        Assert.True(File.Exists(Path.Join(folder.Combine("out"), GenerationFixture.BaseName + ".cdx.json")));
        Assert.True(File.Exists(Path.Join(folder.Combine("out"), GenerationFixture.BaseName + ".spdx.json")));
    }

    /// <summary>
    ///     Test that findings leave the exit code at 0 by default, with and without <c>--verbose</c>, so that the quiet
    ///     default changes what is printed and never the exit code (decision D80).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConformanceFindings_DefaultExitCodeIsUnchanged()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var quiet = CommandRunner.Run(GenerateCommand.Run, folder, out var quietLog, fixture.GenerateArguments(folder.Combine("quiet")));
        var verbose = CommandRunner.Run(GenerateCommand.Run, folder, out var verboseLog, fixture.GenerateArguments(folder.Combine("verbose"), "--verbose"));
        var gateOff = CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(folder.Combine("off"), "--conformance-fail-on", "none"));

        // Assert: the findings exist, and no run fails
        Assert.Contains(Lines(verboseLog), l => l.StartsWith("warning SBM72", StringComparison.Ordinal));
        Assert.DoesNotContain("SBM7311", quietLog + verboseLog, StringComparison.Ordinal);
        Assert.Equal(0, quiet);
        Assert.Equal(0, verbose);
        Assert.Equal(0, gateOff);
    }

    /// <summary>
    ///     Test that <c>--verbose</c> prints every finding as before and the summary line without the hint, and that the
    ///     number of findings printed equals the number that the summary counts.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConformanceVerbose_PrintsEachFindingAndSummary()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(folder.Combine("out"), "--verbose"));

        // Assert
        Assert.Equal(0, exitCode);
        var lines = Lines(log);
        var findings = lines.Where(l => l.StartsWith("warning SBM72", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(findings);
        var summary = Assert.Single(lines, l => l.StartsWith("Conformance ", StringComparison.Ordinal));
        Assert.Equal($"Conformance bsi-tr-03183-2: {findings.Count} finding(s): 0 error(s), {findings.Count} warning(s).", summary);
    }

    /// <summary>
    ///     Test that several profiles get one line each in the order given (a profile without findings says so and adds no
    ///     hint), and that the report lists the same profiles.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_SeveralProfiles_OneSummaryLineEachInOrder()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine("report.json");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log,
            fixture.GenerateArguments(folder.Combine("out"), "--conformance", "ntia-2021,cisa-2025", "--conformance-report", report));

        // Assert
        Assert.Equal(0, exitCode);
        var summaries = Lines(log).Where(l => l.StartsWith("Conformance ", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, summaries.Count);
        Assert.Equal("Conformance ntia-2021: No findings.", summaries[0]);
        Assert.StartsWith("Conformance cisa-2025: ", summaries[1], StringComparison.Ordinal);
        Assert.Contains("See the report or use --verbose for the findings.", summaries[1], StringComparison.Ordinal);
        using var json = JsonDocument.Parse(File.ReadAllBytes(report));
        Assert.Equal(
            ["ntia-2021", "cisa-2025"],
            json.RootElement.GetProperty("profiles").EnumerateArray().Select(p => p.GetProperty("name").GetString()));
    }

    /// <summary>
    ///     Test that an error finding (SBM7309 with <c>--upstream-conformance error</c>) is still printed individually
    ///     and still exits 1 by default, and that the summary counts it.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ErrorFinding_IsPrintedAndFailsByDefault()
    {
        // Arrange: an upstream SBOM lists a component with no supplier
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithUpstreamSbom();

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log,
            fixture.GenerateArguments(folder.Combine("out"), "--conformance", "ntia-2021", "--upstream-conformance", "error"));

        // Assert: the error is a line of its own without --verbose, with the exit code of today and no gate message
        Assert.Equal(1, exitCode);
        var lines = Lines(log);
        var errors = lines.Count(l => l.StartsWith("error SBM7309:", StringComparison.Ordinal));
        Assert.True(errors > 0);
        Assert.DoesNotContain(lines, l => l.StartsWith("warning SBM7", StringComparison.Ordinal));
        Assert.Equal(
            $"Conformance ntia-2021: {errors} finding(s): {errors} error(s), 0 warning(s). Use --verbose or --conformance-report <file> for the findings.",
            Assert.Single(lines, l => l.StartsWith("Conformance ", StringComparison.Ordinal)));
        Assert.DoesNotContain("SBM7311", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>--conformance-fail-on warning</c> exits 1 with the code SBM7311 when a profile has a warning, and
    ///     that the report and the SBOMs are written all the same.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FailOnWarning_FailsWithSbm7311AfterWritingReport()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine("report.json");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log,
            fixture.GenerateArguments(folder.Combine("out"), "--conformance-report", report, "--conformance-fail-on", "Warning"));

        // Assert: the gate message counts the findings, the report says the gate failed, and the files are there
        Assert.Equal(1, exitCode);
        var counted = Regex.Match(string.Join('\n', Lines(log)), @"(?m)^error SBM7311: Conformance failed: (\d+) finding\(s\) at or above warning\.$");
        Assert.True(counted.Success, log);
        Assert.True(int.Parse(counted.Groups[1].Value, CultureInfo.InvariantCulture) > 0);
        using var json = JsonDocument.Parse(File.ReadAllBytes(report));
        Assert.True(json.RootElement.GetProperty("summary").GetProperty("failed").GetBoolean());
        Assert.Equal("warning", json.RootElement.GetProperty("options").GetProperty("failOn").GetString());
        Assert.True(File.Exists(Path.Join(folder.Combine("out"), GenerationFixture.BaseName + ".cdx.json")));
    }

    /// <summary>
    ///     Test that <c>--conformance-fail-on error</c> does not fail on warnings alone, and that the report then says the
    ///     gate did not fail.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FailOnError_WarningsOnly_ExitsZero()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine("report.json");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log,
            fixture.GenerateArguments(folder.Combine("out"), "--conformance-report", report, "--conformance-fail-on", "error"));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM7311", log, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(File.ReadAllBytes(report));
        Assert.False(json.RootElement.GetProperty("summary").GetProperty("failed").GetBoolean());
        Assert.True(json.RootElement.GetProperty("summary").GetProperty("warnings").GetInt32() > 0);
    }

    /// <summary>
    ///     Test that <c>--conformance-fail-on error</c> fails the run with SBM7311 on an error finding, besides the error
    ///     of the finding itself.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FailOnError_ErrorFinding_FailsWithSbm7311()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithUpstreamSbom();

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log,
            fixture.GenerateArguments(
                folder.Combine("out"), "--conformance", "ntia-2021", "--upstream-conformance", "error", "--conformance-fail-on", "error"));

        // Assert
        Assert.Equal(1, exitCode);
        var lines = Lines(log);
        var errors = lines.Count(l => l.StartsWith("error SBM7309:", StringComparison.Ordinal));
        Assert.True(errors > 0);
        Assert.Contains($"error SBM7311: Conformance failed: {errors} finding(s) at or above error.", lines);
    }

    /// <summary>
    ///     Test that the upstream data-quality warning SBM7308 is named apart in the summary and in the report, and does
    ///     not count as a warning there or in the gate.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_UpstreamWarning_IsNamedApartAndNotCounted()
    {
        // Arrange: the upstream finding is a warning with the default setting
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithUpstreamSbom();
        var report = folder.Combine("report.json");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log,
            fixture.GenerateArguments(folder.Combine("out"), "--conformance", "ntia-2021", "--conformance-report", report));

        // Assert: the line names the upstream warnings, and the report's counts exclude them
        Assert.Equal(0, exitCode);
        Assert.Contains("upstream data-quality warning(s) (SBM7308) do not count.", log, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(File.ReadAllBytes(report));
        var profile = json.RootElement.GetProperty("profiles")[0];
        var findings = profile.GetProperty("findings").EnumerateArray().ToList();
        var upstream = findings.Count(f => f.GetProperty("code").GetString() == "SBM7308");
        var warnings = findings.Count(f => f.GetProperty("severity").GetString() == "warning");
        Assert.True(upstream > 0);
        Assert.Equal(upstream, profile.GetProperty("upstreamWarnings").GetInt32());
        Assert.Equal(warnings - upstream, profile.GetProperty("warnings").GetInt32());
        Assert.Equal(upstream, json.RootElement.GetProperty("summary").GetProperty("upstreamWarnings").GetInt32());
    }

    /// <summary>
    ///     Test that the report has the documented members in the documented order, lists the note SBM7307 for the
    ///     components that do not ship, creates the folder of the file, and is the same bytes on every run: UTF-8 without a
    ///     byte order mark, LF line ends and a final line feed.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConformanceReport_IsDeterministicWithDocumentedMembers()
    {
        // Arrange: a build-only analyzer that the rules skip (SBM7307)
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithBuildOnlyAnalyzer();
        var first = folder.Combine("a/b/first.json");
        var second = folder.Combine("second.json");

        // Act
        var code = CommandRunner.Run(GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(folder.Combine("out1"), "--conformance-report", first));
        CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(folder.Combine("out2"), "--conformance-report", second));

        // Assert: the same bytes, written with the documented encoding, and announced
        Assert.Equal(0, code);
        Assert.Contains($"Wrote {first}", log, StringComparison.Ordinal);
        var bytes = File.ReadAllBytes(first);
        Assert.Equal(bytes, File.ReadAllBytes(second));
        Assert.NotEqual(0xEF, bytes[0]);
        Assert.Equal((byte)'\n', bytes[^1]);
        Assert.DoesNotContain((byte)'\r', bytes);
        using var json = JsonDocument.Parse(bytes);
        Assert.Equal(
            ["schema", "tool", "subject", "options", "profiles", "notes", "recordedWaivers", "summary"],
            json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal("sbommark-conformance-report/1", json.RootElement.GetProperty("schema").GetString());
        Assert.Equal("SbomMark", json.RootElement.GetProperty("tool").GetProperty("name").GetString());
        Assert.Equal(Program.Version, json.RootElement.GetProperty("tool").GetProperty("version").GetString());
        Assert.Equal("Fixture.Lib", json.RootElement.GetProperty("subject").GetProperty("name").GetString());
        Assert.Equal("1.0.0", json.RootElement.GetProperty("subject").GetProperty("version").GetString());
        Assert.Equal(
            ["includeExcluded", "upstreamConformance", "failOn"],
            json.RootElement.GetProperty("options").EnumerateObject().Select(p => p.Name));
        var profile = json.RootElement.GetProperty("profiles")[0];
        Assert.Equal(
            ["name", "result", "errors", "warnings", "upstreamWarnings", "findings", "waived", "waivedFindings"],
            profile.EnumerateObject().Select(p => p.Name));
        Assert.Equal("fail", profile.GetProperty("result").GetString());
        var finding = profile.GetProperty("findings")[0];
        Assert.Equal(["code", "severity", "message", "clause"], finding.EnumerateObject().Select(p => p.Name));
        Assert.Equal("warning", finding.GetProperty("severity").GetString());
        Assert.StartsWith("BSI TR-03183-2 v2.1.0", finding.GetProperty("clause").GetString(), StringComparison.Ordinal);
        var note = Assert.Single(json.RootElement.GetProperty("notes").EnumerateArray());
        Assert.Equal("SBM7307", note.GetProperty("code").GetString());
        Assert.Equal("info", note.GetProperty("severity").GetString());
        Assert.Equal(JsonValueKind.Null, note.GetProperty("clause").ValueKind);
    }

    /// <summary>
    ///     Test that the embedded JSON Schema accepts the reports that the tool writes (a failed run, a run with a note and
    ///     an upstream warning) and rejects a report with a member that the schema does not know, a wrong schema name and
    ///     an unknown severity.
    /// </summary>
    [Fact]
    public async Task ConformanceReport_Schema_AcceptsGeneratedReportsAndRejectsInvalidOnes()
    {
        // Arrange: a report with findings and a note, and one with an upstream warning and an error
        using var folder = new TestFolder();
        var plain = GenerationFixture.Create(folder.Combine("plain")).WithBuildOnlyAnalyzer();
        var upstream = GenerationFixture.Create(folder.Combine("upstream")).WithUpstreamSbom();
        var plainReport = folder.Combine("plain.json");
        var upstreamReport = folder.Combine("upstream.json");
        CommandRunner.Run(GenerateCommand.Run, folder, out _, plain.GenerateArguments(folder.Combine("o1"), "--conformance-report", plainReport, "--conformance-fail-on", "warning"));
        CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            upstream.GenerateArguments(
                folder.Combine("o2"), "--conformance", "ntia-2021;cisa-2025", "--upstream-conformance", "error", "--conformance-report", upstreamReport));
        var schema = await JsonSchema.FromJsonAsync(ReadEmbeddedSchema(), TestContext.Current.CancellationToken);

        // Act
        var text = await File.ReadAllTextAsync(plainReport, TestContext.Current.CancellationToken);
        var upstreamText = await File.ReadAllTextAsync(upstreamReport, TestContext.Current.CancellationToken);
        var accepted = new[] { text, upstreamText }.Select(document => schema.Validate(document)).ToList();
        var extraMember = schema.Validate(text.Replace("\"schema\":", "\"extra\": 1,\n  \"schema\":", StringComparison.Ordinal));
        var wrongSchema = schema.Validate(text.Replace("conformance-report/1", "conformance-report/2", StringComparison.Ordinal));
        var badSeverity = schema.Validate(text.Replace("\"severity\": \"warning\"", "\"severity\": \"fatal\"", StringComparison.Ordinal));

        // Assert
        Assert.All(accepted, errors => Assert.Empty(errors));
        Assert.NotEmpty(extraMember);
        Assert.NotEmpty(wrongSchema);
        Assert.NotEmpty(badSeverity);
    }

    /// <summary>
    ///     Test that the conformance options are rejected before any work when nothing would be evaluated
    ///     (<c>--conformance none</c>), when the gate value is unknown, and when the report file is blank.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_InvalidConformanceOutputOptions_ThrowBeforeAnyWork()
    {
        // Arrange: the package does not exist, so that any error that names it would come from the generator
        using var folder = new TestFolder();
        var report = folder.Combine("report.json");
        string[] baseArguments = ["generate", "--nupkg", "missing.nupkg", "--output", folder.Combine("out")];

        // Act
        var noProfileReport = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, [.. baseArguments, "--conformance", "none", "--conformance-report", report]));
        var noProfileGate = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, [.. baseArguments, "--conformance", "none", "--conformance-fail-on", "warning"]));
        var badValue = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, [.. baseArguments, "--conformance-fail-on", "fatal"]));
        var blank = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, [.. baseArguments, "--conformance-report", " "]));

        // Assert: the messages say what to do, and nothing was written
        Assert.Equal("--conformance-report requires a conformance profile, but --conformance none evaluates none", noProfileReport.Message);
        Assert.Equal("--conformance-fail-on requires a conformance profile, but --conformance none evaluates none", noProfileGate.Message);
        Assert.Equal("--conformance-fail-on must be none, warning or error, not 'fatal'", badValue.Message);
        Assert.Equal("--conformance-report requires a file name", blank.Message);
        Assert.False(File.Exists(report));
        Assert.False(Directory.Exists(folder.Combine("out")));
    }

    /// <summary>
    ///     Test that <c>--conformance none</c> alone prints no conformance line, even with <c>--verbose</c>, and that the
    ///     gate value <c>none</c> is accepted with it.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConformanceNone_PrintsNoConformanceLine()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log,
            fixture.GenerateArguments(folder.Combine("out"), "--conformance", "none", "--verbose", "--conformance-fail-on", "none"));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("Conformance ", log, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the report path is used as it is, with no decision on its text: a path with dot segments and one with
    ///     a name that looks like a parent folder are written where they say, and a report of a run that fails still
    ///     exists.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ReportPath_IsUsedAsItIs()
    {
        // Arrange: a path that reaches its file through a dot segment and a parent segment
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var path = folder.Combine("reports/./nested/../r..json");

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(folder.Combine("out"), "--conformance-report", path));

        // Assert: the file is where the operating system resolves the path
        Assert.Equal(0, exitCode);
        Assert.True(File.Exists(Path.GetFullPath(path)));
    }

    /// <summary>
    ///     Reads the embedded JSON Schema of the report.
    /// </summary>
    /// <returns>The schema text.</returns>
    internal static string ReadEmbeddedSchema()
    {
        using var stream = typeof(GenerateCommand).Assembly.GetManifestResourceStream(SchemaResource);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    ///     Splits a log into lines.
    /// </summary>
    /// <param name="log">The log text.</param>
    /// <returns>The lines without line ends.</returns>
    private static List<string> Lines(string log) =>
        [.. log.Split('\n').Select(l => l.TrimEnd('\r'))];
}
