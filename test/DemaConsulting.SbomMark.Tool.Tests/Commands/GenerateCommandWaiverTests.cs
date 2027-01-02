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
        Assert.Equal(
            ["errors", "warnings", "upstreamWarnings", "waived", "recordedWaivers", "failed"],
            summary.EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, summary.GetProperty("waived").GetInt32());
        Assert.Equal(0, summary.GetProperty("recordedWaivers").GetInt32());
        Assert.Equal(0, json.RootElement.GetProperty("recordedWaivers").GetArrayLength());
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
    ///     Encodes a value of <c>--waive</c> as the MSBuild task does.
    /// </summary>
    /// <param name="rule">The rule code.</param>
    /// <param name="component">The component.</param>
    /// <param name="reason">The reason.</param>
    /// <param name="reviewedBy">The reviewer, or null.</param>
    /// <param name="until">The last day, or null.</param>
    /// <returns>The option value.</returns>
    private static string Waive(string rule, string component, string reason, string? reviewedBy = null, string? until = null) =>
        "rule=" + Uri.EscapeDataString(rule) +
        "&component=" + Uri.EscapeDataString(component) +
        "&reason=" + Uri.EscapeDataString(reason) +
        (reviewedBy == null ? string.Empty : "&reviewed-by=" + Uri.EscapeDataString(reviewedBy)) +
        (until == null ? string.Empty : "&until=" + Uri.EscapeDataString(until));

    /// <summary>
    ///     Test that <c>--waive</c> with a package id waives the finding: it is not counted, is named by <c>--verbose</c>
    ///     with a reason that holds <c>;</c>, <c>&amp;</c>, <c>=</c> and <c>%</c>, and is recorded in both written SBOMs.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_WaiveOption_WaivesByPackageIdAndRecordsInBothFormats()
    {
        // Arrange / Act
        using var folder = new TestFolder();
        var exitCode = Generate(
            folder,
            UnknownSupplier,
            out var log,
            "out",
            "--verbose",
            "--waive",
            Waive("SBM7001", "Fixture.Dep", "Vendored a;b & c=d at 100%", "build-team", "2027-06-30"));

        // Assert: waived, not counted
        Assert.Equal(0, exitCode);
        Assert.Contains(
            "waived SBM7001: Components have no supplier: Fixture.Dep; reason: Vendored a;b & c=d at 100%; reviewed by build-team; until 2027-06-30",
            log,
            StringComparison.Ordinal);
        Assert.Contains("Conformance ntia-2021: No findings, 1 waived.", log, StringComparison.Ordinal);

        // Assert: CycloneDX property and SPDX annotation
        using var cdx = JsonDocument.Parse(File.ReadAllText(Path.Join(folder.Combine("out"), GenerationFixture.BaseName + ".cdx.json")));
        var component = cdx.RootElement.GetProperty("components").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Fixture.Dep");
        var reason = component.GetProperty("properties").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "sbommark:waiver:SBM7001");
        Assert.Equal("Vendored a;b & c=d at 100%", reason.GetProperty("value").GetString());
        using var spdx = JsonDocument.Parse(File.ReadAllText(Path.Join(folder.Combine("out"), GenerationFixture.BaseName + ".spdx.json")));
        var package = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Fixture.Dep");
        var annotation = Assert.Single(package.GetProperty("annotations").EnumerateArray());
        Assert.Equal("Person: build-team", annotation.GetProperty("annotator").GetString());
        Assert.Contains("sbommark:waiver:SBM7001=Vendored a;b & c=d at 100%", annotation.GetProperty("comment").GetString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>--waive</c> names a component by a package URL, a package id in another letter case, and the id of a
    ///     component of a decoration, and that the waiver gives the same result as the waiver of a decoration file.
    /// </summary>
    /// <param name="component">The component text.</param>
    [Theory]
    [InlineData("purl:pkg:nuget/Fixture.Dep@1.2.3")]
    [InlineData("FIXTURE.dep")]
    public void GenerateCommand_Run_WaiveOptionComponentForms_ResolveTheComponent(string component)
    {
        // Arrange / Act: the option, and the decoration waiver of the same component
        using var folder = new TestFolder();
        var byOption = Generate(folder, UnknownSupplier, out var optionLog, "o1", "--waive", Waive("SBM7001", component, "Known."));
        var byDecoration = Generate(folder, UnknownSupplier + SupplierWaiver, out var decorationLog, "o2");

        // Assert
        Assert.Equal(0, byOption);
        Assert.Equal(0, byDecoration);
        Assert.Contains("Conformance ntia-2021: No findings, 1 waived.", optionLog, StringComparison.Ordinal);
        Assert.Contains("Conformance ntia-2021: No findings, 1 waived.", decorationLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>--waive</c> accepts the id of a component that a decoration adds.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_WaiveOptionDecorationId_WaivesTheDecorationComponent()
    {
        // Arrange: a bundled component without a supplier, reached from the subject
        const string decoration =
            "schema: sbommark-decoration/1\n" +
            "components:\n  - { id: system-libs, name: System libraries, version: \"1.0\", kind: library }\n" +
            "relationships:\n  - { from: subject, type: contains, to: system-libs }\n";
        using var folder = new TestFolder();

        // Act
        var open = Generate(folder, decoration, out var openLog, "o1", "--verbose");
        var waived = Generate(folder, decoration, out var waivedLog, "o2", "--verbose", "--waive", Waive("SBM7001", "system-libs", "System library."));

        // Assert
        Assert.Equal(0, open);
        Assert.Contains("warning SBM7001", openLog, StringComparison.Ordinal);
        Assert.Equal(0, waived);
        Assert.Contains("waived SBM7001:", waivedLog, StringComparison.Ordinal);
        Assert.DoesNotContain("warning SBM7001", waivedLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a <c>--waive</c> value with a missing reason, an unknown rule, a rule about the document, or a
    ///     component that matches nothing, a package id that names two components, or a second waiver of the same rule
    ///     and component is an error with its code, exit code 1 and no output.
    /// </summary>
    /// <param name="value">The option value.</param>
    /// <param name="code">The code.</param>
    /// <param name="text">A text of the message.</param>
    [Theory]
    [InlineData("rule=SBM7001&component=Fixture.Dep", "SBM4009", "reason")]
    [InlineData("rule=SBM7001&component=Fixture.Dep&reason=", "SBM4009", "reason")]
    [InlineData("rule=SBM9999&component=Fixture.Dep&reason=Known", "SBM4009", "SBM9999")]
    [InlineData("rule=SBM7006&component=Fixture.Dep&reason=Known", "SBM4009", "SBM7006")]
    [InlineData("rule=SBM7001&component=Fixture.Dep&reason=Known&until=tomorrow", "SBM4009", "expiry")]
    [InlineData("component=Fixture.Dep&reason=Known", "SBM4009", "rule")]
    [InlineData("rule=SBM7001&reason=Known", "SBM4009", "component")]
    [InlineData("rule=SBM7001&component=Nope.Package&reason=Known", "SBM4005", "Nope.Package")]
    [InlineData("rule=SBM7001&component=Twin&reason=Known", "SBM4009", "2 components")]
    public void GenerateCommand_Run_WaiveOptionInvalid_ErrorWithCodeAndNoOutput(string value, string code, string text)
    {
        // Arrange: two components with the name Twin, so that the package id is ambiguous
        const string decoration =
            "schema: sbommark-decoration/1\n" +
            "components:\n  - { id: twin-1, name: Twin, version: \"1.0\", kind: library }\n  - { id: twin-2, name: Twin, version: \"2.0\", kind: library }\n" +
            "relationships:\n  - { from: subject, type: contains, to: twin-1 }\n  - { from: subject, type: contains, to: twin-2 }\n";
        using var folder = new TestFolder();

        // Act
        var exitCode = Generate(folder, decoration, out var log, "out", "--waive", value);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("error " + code + ":", log, StringComparison.Ordinal);
        Assert.Contains(text, log, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folder.Combine("out")));
    }

    /// <summary>
    ///     Test that a package id that names two versions is waived by a package URL, and that waiving the same rule and
    ///     component twice with different reasons is the error SBM4006.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_WaiveOptionAmbiguousOrDuplicate_PurlResolvesAndDuplicateFails()
    {
        // Arrange: two versions of one package, and two differing waivers of one component
        const string decoration =
            "schema: sbommark-decoration/1\n" +
            "components:\n  - { id: twin-1, name: Twin, version: \"1.0\", kind: library, purl: \"pkg:nuget/Twin@1.0\" }\n" +
            "  - { id: twin-2, name: Twin, version: \"2.0\", kind: library, purl: \"pkg:nuget/Twin@2.0\" }\n" +
            "relationships:\n  - { from: subject, type: contains, to: twin-1 }\n  - { from: subject, type: contains, to: twin-2 }\n";
        using var folder = new TestFolder();

        // Act
        var byPurl = Generate(folder, decoration, out var purlLog, "o1", "--waive", Waive("SBM7001", "purl:pkg:nuget/Twin@2.0", "Known."));
        var duplicate = Generate(
            folder,
            decoration,
            out var duplicateLog,
            "o2",
            "--waive", Waive("SBM7001", "purl:pkg:nuget/Twin@2.0", "First."),
            "--waive", Waive("SBM7001", "twin-2", "Second."));

        // Assert
        Assert.Equal(0, byPurl);
        Assert.Contains("1 waived.", purlLog, StringComparison.Ordinal);
        Assert.Equal(1, duplicate);
        Assert.Contains("error SBM4006:", duplicateLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a malformed <c>--waive</c> value (an unknown key, a part without a value separator, a repeated key, or
    ///     an empty part from a leading, trailing or doubled <c>&amp;</c>) is an argument error and nothing is written.
    /// </summary>
    /// <param name="value">The option value.</param>
    [Theory]
    [InlineData("rule=SBM7001&component=Fixture.Dep&bogus=1&reason=x")]
    [InlineData("rule=SBM7001&component")]
    [InlineData("rule=SBM7001&rule=SBM7002&component=Fixture.Dep&reason=x")]
    [InlineData("Fixture.Dep")]
    [InlineData("rule=SBM7001&&component=Fixture.Dep&reason=r")]
    [InlineData("rule=SBM7001&component=Fixture.Dep&reason=r&")]
    [InlineData("&rule=SBM7001&component=Fixture.Dep&reason=r")]
    [InlineData("")]
    public void GenerateCommand_Run_WaiveOptionMalformed_FailsWithArgumentError(string value)
    {
        // Arrange
        using var folder = new TestFolder();

        // Act
        var exception = Assert.Throws<ArgumentException>(() => Generate(folder, UnknownSupplier, out _, "out", "--waive", value));

        // Assert
        Assert.Contains("--waive", exception.Message, StringComparison.Ordinal);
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

        // Assert: the recorded waivers that were not applied, each part only when it is not zero
        Assert.Equal("No findings, 2 recorded waiver(s) not applied.", ConformanceReport.Counts(0, 0, 0, 2));
        Assert.Equal("3 finding(s): 0 error(s), 3 warning(s), 2 recorded waiver(s) not applied.", ConformanceReport.Counts(0, 3, 0, 2));
        Assert.Equal("3 finding(s): 0 error(s), 3 warning(s), 1 waived, 2 recorded waiver(s) not applied.", ConformanceReport.Counts(0, 3, 1, 2));
    }
}
