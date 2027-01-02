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

using System.Text.Json;
using DemaConsulting.SbomMark.Tool.Commands;
using NJsonSchema;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the conformance waivers in the output of the GenerateCommand class and its helper
///     <c>ConformanceReport</c> (issue 101): the summary line, <c>--verbose</c>, the JSON report and the gate.
/// </summary>
/// <remarks>
///     The fixture package has no NTIA finding. A decoration that makes the supplier of <c>Fixture.Dep</c> unknown gives
///     SBM7001 for it, which the waivers of the tests accept. The fixed timestamp of the fixture is 2026-01-01.
/// </remarks>
public class GenerateCommandWaiverTests
{
    /// <summary>
    ///     The decoration that makes the supplier of Fixture.Dep unknown, without a waiver.
    /// </summary>
    private const string UnknownSupplier =
        "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Fixture.Dep }\n    supplier: unknown\n";

    /// <summary>
    ///     The waiver that accepts the missing supplier of Fixture.Dep until the middle of 2027.
    /// </summary>
    private const string SupplierWaiver =
        "waivers:\n  - rule: SBM7001\n    component: \"purl:pkg:nuget/Fixture.Dep@1.2.3\"\n" +
        "    reason: Supplier of the vendored library cannot be identified.\n    reviewed-by: build-team\n    until: 2027-06-30\n";

    /// <summary>
    ///     Writes a decoration file and returns the arguments that a run needs to use it with the NTIA profile.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="decoration">The text of the decoration.</param>
    /// <param name="extra">More arguments.</param>
    /// <returns>The arguments after the fixture arguments.</returns>
    private static string[] With(TestFolder folder, string decoration, params string[] extra)
    {
        var path = folder.Combine("waivers.decoration.yaml");
        File.WriteAllText(path, decoration);
        return ["--decoration", path, "--conformance", "ntia-2021", .. extra];
    }

    /// <summary>
    ///     Runs generate on the fixture with the decoration and the extra arguments.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="decoration">The text of the decoration.</param>
    /// <param name="log">The output.</param>
    /// <param name="output">The name of the output folder.</param>
    /// <param name="extra">More arguments.</param>
    /// <returns>The exit code.</returns>
    private static int Generate(TestFolder folder, string decoration, out string log, string output, params string[] extra)
    {
        var fixture = File.Exists(folder.Combine("Fixture.Lib.1.0.0.nupkg")) ? new GenerationFixture(
            folder.Combine("Fixture.Lib.1.0.0.nupkg"), folder.Combine("project.assets.json"), folder.Combine("packages")) : GenerationFixture.Create(folder.Path);
        return CommandRunner.Run(GenerateCommand.Run, folder, out log, fixture.GenerateArguments(folder.Combine(output), With(folder, decoration, extra)));
    }

    /// <summary>
    ///     Test that a run without a waiver prints the summary line that it always did, so that waivers change nothing for
    ///     a build that has none.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_NoWaiver_SummaryLineUnchanged()
    {
        // Arrange / Act: the supplier is unknown and nothing waives it
        using var folder = new TestFolder();
        var exitCode = Generate(folder, UnknownSupplier, out var log, "out");

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains(
            "Conformance ntia-2021: 1 finding(s): 0 error(s), 1 warning(s). Use --verbose or --conformance-report <file> for the findings.",
            log,
            StringComparison.Ordinal);
        Assert.DoesNotContain("waived", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a waived finding is not counted, is named in the summary (<c>No findings, 1 waived.</c>) with the hint
    ///     that says where to look, and that <c>--verbose</c> prints the waived line before the summary.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_WaivedFinding_SummaryCountsWaivedAndVerbosePrintsTheWaivedLine()
    {
        // Arrange / Act: the same run, quiet and verbose
        using var folder = new TestFolder();
        var quietExit = Generate(folder, UnknownSupplier + SupplierWaiver, out var quiet, "quiet");
        var verboseExit = Generate(folder, UnknownSupplier + SupplierWaiver, out var verbose, "verbose", "--verbose");

        // Assert: the default line names the waived finding and keeps the hint
        Assert.Equal(0, quietExit);
        Assert.Equal(0, verboseExit);
        Assert.Contains(
            "Conformance ntia-2021: No findings, 1 waived. Use --verbose or --conformance-report <file> for the findings.",
            quiet,
            StringComparison.Ordinal);
        Assert.DoesNotContain("waived SBM7001", quiet, StringComparison.Ordinal);

        // Assert: verbose names the waiver, before the summary, and the summary has no hint
        var lines = verbose.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var waivedIndex = lines.FindIndex(l => l.StartsWith("waived SBM7001:", StringComparison.Ordinal));
        Assert.True(waivedIndex >= 0);
        Assert.Equal(
            "waived SBM7001: Components have no supplier: Fixture.Dep; reason: Supplier of the vendored library cannot be identified.; reviewed by build-team; until 2027-06-30",
            lines[waivedIndex]);
        Assert.Equal("Conformance ntia-2021: No findings, 1 waived.", lines[waivedIndex + 1]);
        Assert.DoesNotContain(lines, l => l.StartsWith("warning SBM7001", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that a waived finding never fails the gate, a run without the waiver does, and a stale waiver and an
    ///     expired waiver are warnings that do.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConformanceFailOnWarning_IgnoresWaivedAndCountsStaleAndExpired()
    {
        // Arrange: the decorations of the stale and the expired case
        using var folder = new TestFolder();
        var stale = "schema: sbommark-decoration/1\n" + SupplierWaiver;
        var expired = UnknownSupplier + SupplierWaiver.Replace("2027-06-30", "2025-12-31", StringComparison.Ordinal);

        // Act
        var waivedOnly = Generate(folder, UnknownSupplier + SupplierWaiver, out var waivedLog, "o1", "--conformance-fail-on", "warning");
        var withoutWaiver = Generate(folder, UnknownSupplier, out var openLog, "o2", "--conformance-fail-on", "warning");
        var staleExit = Generate(folder, stale, out var staleLog, "o3", "--conformance-fail-on", "warning");
        var expiredExit = Generate(folder, expired, out var expiredLog, "o4", "--conformance-fail-on", "warning");

        // Assert: only waived findings leave the gate open
        Assert.Equal(0, waivedOnly);
        Assert.DoesNotContain("SBM7311", waivedLog, StringComparison.Ordinal);
        Assert.Equal(1, withoutWaiver);
        Assert.Contains("Conformance failed: 1 finding(s) at or above warning.", openLog, StringComparison.Ordinal);
        Assert.Equal(1, staleExit);
        Assert.Contains("Conformance ntia-2021: 1 finding(s): 0 error(s), 1 warning(s).", staleLog, StringComparison.Ordinal);
        Assert.Equal(1, expiredExit);
        Assert.Contains("Conformance ntia-2021: 2 finding(s): 0 error(s), 2 warning(s).", expiredLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the JSON report lists the waived finding under <c>waivedFindings</c> and not under <c>findings</c>,
    ///     with the documented members in the documented order, counts it in <c>waived</c> and <c>summary.waived</c>, is
    ///     valid against the embedded schema, and is the same bytes on every run.
    /// </summary>
    [Fact]
    public async Task GenerateCommand_Run_WaivedFinding_ReportHasWaivedMembersAndIsDeterministic()
    {
        // Arrange
        using var folder = new TestFolder();
        var first = folder.Combine("first.json");
        var second = folder.Combine("second.json");

        // Act
        Generate(folder, UnknownSupplier + SupplierWaiver, out _, "o1", "--conformance-report", first);
        Generate(folder, UnknownSupplier + SupplierWaiver, out _, "o2", "--conformance-report", second);

        // Assert: the same bytes, and the documented members
        var bytes = await File.ReadAllBytesAsync(first, TestContext.Current.CancellationToken);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(second, TestContext.Current.CancellationToken));
        using var json = JsonDocument.Parse(bytes);
        var profile = json.RootElement.GetProperty("profiles")[0];
        Assert.Equal(
            ["name", "result", "errors", "warnings", "upstreamWarnings", "findings", "waived", "waivedFindings"],
            profile.EnumerateObject().Select(p => p.Name));
        Assert.Equal("pass", profile.GetProperty("result").GetString());
        Assert.Equal(0, profile.GetProperty("findings").GetArrayLength());
        Assert.Equal(1, profile.GetProperty("waived").GetInt32());
        var waived = Assert.Single(profile.GetProperty("waivedFindings").EnumerateArray());
        Assert.Equal(
            ["code", "severity", "message", "clause", "component", "reason", "reviewedBy", "until"],
            waived.EnumerateObject().Select(p => p.Name));
        Assert.Equal("SBM7001", waived.GetProperty("code").GetString());
        Assert.Equal("warning", waived.GetProperty("severity").GetString());
        Assert.Equal("Components have no supplier", waived.GetProperty("message").GetString());
        Assert.Equal("Fixture.Dep", waived.GetProperty("component").GetString());
        Assert.Equal("build-team", waived.GetProperty("reviewedBy").GetString());
        Assert.Equal("2027-06-30", waived.GetProperty("until").GetString());
        var summary = json.RootElement.GetProperty("summary");
        Assert.Equal(["errors", "warnings", "upstreamWarnings", "waived", "failed"], summary.EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, summary.GetProperty("waived").GetInt32());
        Assert.False(summary.GetProperty("failed").GetBoolean());

        // Assert: valid against the schema; a waived finding with an unknown member or without a reason is not
        var schema = await JsonSchema.FromJsonAsync(GenerateCommandConformanceTests.ReadEmbeddedSchema(), TestContext.Current.CancellationToken);
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Empty(schema.Validate(text));
        Assert.NotEmpty(schema.Validate(text.Replace("\"component\": \"Fixture.Dep\"", "\"component\": \"Fixture.Dep\",\n          \"extra\": 1", StringComparison.Ordinal)));
        Assert.NotEmpty(schema.Validate(text.Replace("\"until\": \"2027-06-30\"", "\"until\": \"soon\"", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Test that a waiver without a reviewer and an expiry date is written with null members, and that a report of a
    ///     run without waivers has empty waived members (so the shape is the same for every run).
    /// </summary>
    [Fact]
    public async Task GenerateCommand_Run_WaiverWithoutOptionalKeys_ReportHasNullMembers()
    {
        // Arrange
        using var folder = new TestFolder();
        var minimal = UnknownSupplier +
                      "waivers:\n  - { rule: SBM7001, component: \"purl:pkg:nuget/Fixture.Dep@1.2.3\", reason: known }\n";
        var waivedReport = folder.Combine("waived.json");
        var openReport = folder.Combine("open.json");

        // Act
        Generate(folder, minimal, out _, "o1", "--conformance-report", waivedReport);
        Generate(folder, "schema: sbommark-decoration/1\n", out _, "o2", "--conformance-report", openReport);

        // Assert
        using var waived = JsonDocument.Parse(await File.ReadAllBytesAsync(waivedReport, TestContext.Current.CancellationToken));
        var finding = Assert.Single(waived.RootElement.GetProperty("profiles")[0].GetProperty("waivedFindings").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, finding.GetProperty("reviewedBy").ValueKind);
        Assert.Equal(JsonValueKind.Null, finding.GetProperty("until").ValueKind);
        using var open = JsonDocument.Parse(await File.ReadAllBytesAsync(openReport, TestContext.Current.CancellationToken));
        var profile = open.RootElement.GetProperty("profiles")[0];
        Assert.Equal(0, profile.GetProperty("waived").GetInt32());
        Assert.Equal(0, profile.GetProperty("waivedFindings").GetArrayLength());
        Assert.Equal(0, open.RootElement.GetProperty("summary").GetProperty("waived").GetInt32());
    }

    /// <summary>
    ///     Test that an invalid waiver in a decoration is an error with its code and exit code 1, before any file is
    ///     written.
    /// </summary>
    [Theory]
    [InlineData("waivers:\n  - { rule: SBM7006, component: subject, reason: r }\n", "SBM4009")]
    [InlineData("waivers:\n  - { rule: SBM7001, component: subject }\n", "SBM4009")]
    [InlineData("waivers:\n  - { rule: SBM7001, component: nope, reason: r }\n", "SBM4005")]
    [InlineData("waivers:\n  - { rule: SBM7001, component: \"purl:pkg:nuget/Nope@1.0.0\", reason: r }\n", "SBM4005")]
    [InlineData("waivers:\n  - { rule: SBM7001, component: subject, reason: r, color: red }\n", "SBM4003")]
    public void GenerateCommand_Run_InvalidWaiver_ErrorWithCodeAndNoOutput(string waivers, string code)
    {
        // Arrange / Act
        using var folder = new TestFolder();
        var exitCode = Generate(folder, "schema: sbommark-decoration/1\n" + waivers, out var log, "out");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("error " + code + ":", log, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folder.Combine("out")));
    }

    /// <summary>
    ///     Test the text helpers of the waived output.
    /// </summary>
    [Fact]
    public void ConformanceReport_Counts_AndWaivedLine_TextOfTheOutput()
    {
        // Assert: the counts, with and without waived findings
        Assert.Equal("No findings.", ConformanceReport.Counts(0, 0, 0));
        Assert.Equal("No findings, 2 waived.", ConformanceReport.Counts(0, 0, 2));
        Assert.Equal("3 finding(s): 1 error(s), 2 warning(s).", ConformanceReport.Counts(1, 2, 0));
        Assert.Equal("3 finding(s): 1 error(s), 2 warning(s), 1 waived.", ConformanceReport.Counts(1, 2, 1));
    }
}
