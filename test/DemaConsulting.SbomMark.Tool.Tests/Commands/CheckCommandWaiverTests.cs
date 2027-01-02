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

using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the waivers in the output of the <see cref="CheckCommand"/> class (issue 101), which checks the SBOMs
///     that <c>generate</c> wrote: a waiver that the SBOM records is shown and never applied, while the waivers that the
///     caller gives (<c>--decoration</c>, <c>--waive</c>) make the two commands agree.
/// </summary>
[Collection("Sequential")]
public class CheckCommandWaiverTests
{
    /// <summary>
    ///     The decoration that makes the supplier of Fixture.Dep unknown and waives the finding until the middle of 2027.
    /// </summary>
    private const string Decoration =
        "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Fixture.Dep }\n    supplier: unknown\n" +
        "waivers:\n  - rule: SBM7001\n    component: \"purl:pkg:nuget/Fixture.Dep@1.2.3\"\n" +
        "    reason: Supplier of the vendored library cannot be identified.\n    reviewed-by: build-team\n    until: 2027-06-30\n";

    /// <summary>
    ///     The name of the decoration file that <see cref="Generate"/> writes into the folder.
    /// </summary>
    private const string DecorationFile = "waivers.decoration.yaml";

    /// <summary>
    ///     The <c>--waive</c> value that states the same waiver as <see cref="Decoration"/>.
    /// </summary>
    private const string WaiveOption =
        "rule=SBM7001&component=purl:pkg:nuget/Fixture.Dep@1.2.3&reason=Supplier of the vendored library cannot be identified.&reviewed-by=build-team&until=2027-06-30";

    /// <summary>
    ///     The <c>recorded waiver</c> line of the waiver of <see cref="Decoration"/>.
    /// </summary>
    private const string RecordedLine =
        "recorded waiver, not applied, SBM7001: Fixture.Dep; reason: Supplier of the vendored library cannot be identified.; reviewed by build-team; until 2027-06-30";

    /// <summary>
    ///     The <c>waived</c> line of the waiver of <see cref="Decoration"/>.
    /// </summary>
    private const string WaivedLine =
        "waived SBM7001: Components have no supplier: Fixture.Dep; reason: Supplier of the vendored library cannot be identified.; reviewed by build-team; until 2027-06-30";

    /// <summary>
    ///     Generates both SBOMs of the fixture with the decoration, with NTIA as the profile.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="decoration">The text of the decoration.</param>
    /// <returns>The folder of the SBOMs.</returns>
    private static string Generate(TestFolder folder, string decoration)
    {
        var fixture = GenerationFixture.Create(folder.Path);
        var path = folder.Combine(DecorationFile);
        File.WriteAllText(path, decoration);
        var output = folder.Combine("sbom");
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(output, "--decoration", path, "--conformance", "ntia-2021"));
        Assert.True(exitCode == 0, log);
        return output;
    }

    /// <summary>
    ///     Splits the output of a check into lines.
    /// </summary>
    /// <param name="output">The output.</param>
    /// <returns>The lines without line ends.</returns>
    private static List<string> Lines(string output) => [.. output.Split('\n').Select(l => l.TrimEnd('\r'))];

    /// <summary>
    ///     Proves that a check of the written SBOM does not apply the waiver that the SBOM records, in both formats: the
    ///     finding stays and fails the run, the record is named on a <c>recorded waiver, not applied</c> line and counted
    ///     apart, and no <c>waived</c> line appears.
    /// </summary>
    /// <param name="extension">The extension of the SBOM that is checked.</param>
    [Theory]
    [InlineData(".cdx.json")]
    [InlineData(".spdx.json")]
    public void CheckCommand_Run_SbomWithWaiver_RecordedWaiverShownNotApplied(string extension)
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = Path.Join(Generate(folder, Decoration), GenerationFixture.BaseName + extension);

        // Act
        var (exitCode, output, error) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021");

        // Assert: the finding is there and fails the gate
        Assert.Equal(1, exitCode);
        Assert.Contains("Check failed: 1 finding(s) at or above warning.", error, StringComparison.Ordinal);
        var lines = Lines(output);
        Assert.Contains(lines, l => l.StartsWith("warning SBM7001:", StringComparison.Ordinal) && l.Contains("Fixture.Dep", StringComparison.Ordinal));

        // Assert: the record is named as not applied and counted apart, and nothing is waived
        Assert.Contains(RecordedLine, lines);
        Assert.Contains("1 finding(s): 0 error(s), 1 warning(s), 1 recorded waiver(s) not applied.", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("waived ", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a check that is given the decoration of the generation (or the same waiver as <c>--waive</c>) agrees
    ///     with generate for both formats: the waived finding is named on a <c>waived</c> line, is counted apart, does not
    ///     fail the run, and the record is not listed again, so the exit code is 0.
    /// </summary>
    /// <param name="extension">The extension of the SBOM that is checked.</param>
    /// <param name="how">The option that supplies the waiver: <c>decoration</c> or <c>waive</c>.</param>
    [Theory]
    [InlineData(".cdx.json", "decoration")]
    [InlineData(".spdx.json", "decoration")]
    [InlineData(".cdx.json", "waive")]
    [InlineData(".spdx.json", "waive")]
    public void CheckCommand_Run_SbomWithWaiver_SameWaiverGivenToCheck_WaivedLineAndSummaryAgreeWithGenerate(string extension, string how)
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = Path.Join(Generate(folder, Decoration), GenerationFixture.BaseName + extension);
        var option = how == "decoration" ? new[] { "--decoration", folder.Combine(DecorationFile) } : ["--waive", WaiveOption];

        // Act
        var (exitCode, output, error) = CheckCommandTests.Run(["check", sbom, "--profile", "ntia-2021", .. option]);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, error);
        var lines = Lines(output);
        Assert.Contains(WaivedLine, lines);
        Assert.Contains("No findings, 1 waived.", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("warning SBM7001", StringComparison.Ordinal) || l.StartsWith("recorded waiver", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the Markdown report lists the waived findings in a second table and the recorded waivers that were
    ///     not applied in a third, and that a report without either has none.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_ReportOption_WaivedAndRecordedTables()
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = Path.Join(Generate(folder, Decoration), GenerationFixture.BaseName + ".cdx.json");
        var waivedReport = folder.Combine("waived.md");
        var recordedReport = folder.Combine("recorded.md");

        // Act
        var (waivedExit, _, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--decoration", folder.Combine(DecorationFile), "--report", waivedReport);
        var (recordedExit, _, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--report", recordedReport);

        // Assert: the waiver of the caller is a table of waived findings
        Assert.Equal(0, waivedExit);
        var text = File.ReadAllText(waivedReport);
        Assert.Contains("No findings.\n", text, StringComparison.Ordinal);
        Assert.Contains("## Waived findings\n\n| Code | Finding | Component | Reason | Reviewed by | Until |\n", text, StringComparison.Ordinal);
        Assert.Contains(
            "| SBM7001 | Components have no supplier | Fixture.Dep | Supplier of the vendored library cannot be identified. | build-team | 2027-06-30 |\n",
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Recorded waivers", text, StringComparison.Ordinal);

        // Assert: the record that nobody applied is a table of its own, and the finding stays in the findings table
        Assert.Equal(1, recordedExit);
        var recorded = File.ReadAllText(recordedReport);
        Assert.DoesNotContain("Waived findings", recorded, StringComparison.Ordinal);
        Assert.Contains("| warning | SBM7001 |", recorded, StringComparison.Ordinal);
        Assert.Contains("## Recorded waivers, not applied\n\n", recorded, StringComparison.Ordinal);
        Assert.Contains("| Rule | Component | Reason | Reviewed by | Until |\n", recorded, StringComparison.Ordinal);
        Assert.Contains(
            "| SBM7001 | Fixture.Dep | Supplier of the vendored library cannot be identified. | build-team | 2027-06-30 |\n",
            recorded,
            StringComparison.Ordinal);
        var empty = CheckCommand.BuildReport("x.json", ["ntia-2021"], null, [], 1);
        Assert.DoesNotContain("Waived findings", empty, StringComparison.Ordinal);
        Assert.DoesNotContain("Recorded waivers", empty, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a waiver in the SBOM that matches no finding is only a record for a check: it is named as not
    ///     applied and is no finding, so the check passes; the decoration of the generation makes it the warning SBM7312,
    ///     which counts as a finding and fails the default gate of a check, but not the gate of <c>--fail-on error</c>.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_StaleWaiver_RecordOnlyUnlessGivenToCheck()
    {
        // Arrange: a waiver for a component that has no finding
        using var folder = new TestFolder();
        var sbom = Path.Join(
            Generate(folder, "schema: sbommark-decoration/1\nwaivers:\n  - { rule: SBM7001, component: \"purl:pkg:nuget/Fixture.Dep@1.2.3\", reason: old }\n"),
            GenerationFixture.BaseName + ".cdx.json");
        var decoration = folder.Combine(DecorationFile);

        // Act
        var (asRecorded, recordedOutput, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021");
        var (exitCode, output, error) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--decoration", decoration);
        var (errorGate, _, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--decoration", decoration, "--fail-on", "error");

        // Assert: as recorded the waiver is no stale warning and no finding
        Assert.Equal(0, asRecorded);
        Assert.DoesNotContain("SBM7312", recordedOutput, StringComparison.Ordinal);
        Assert.Contains("No findings, 1 recorded waiver(s) not applied.", recordedOutput, StringComparison.Ordinal);

        // Assert: given to the check, SBM7312 is a warning, counted as a finding
        Assert.Equal(1, exitCode);
        Assert.Contains("warning SBM7312:", output, StringComparison.Ordinal);
        Assert.Contains("1 finding(s): 0 error(s), 1 warning(s).", output, StringComparison.Ordinal);
        Assert.Contains("Check failed: 1 finding(s) at or above warning.", error, StringComparison.Ordinal);
        Assert.Equal(0, errorGate);
    }

    /// <summary>
    ///     Proves that an expired waiver is a record only for a check, so it returns no SBM7313 and the finding stays, and
    ///     that the decoration of the generation makes it expired: the finding returns and adds the warning SBM7313. The
    ///     check uses the creation time of the SBOM, not the time of the check.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_ExpiredWaiver_RecordOnlyUnlessGivenToCheck()
    {
        // Arrange: the SBOM was created on 2026-01-01 and the waiver ended the day before
        using var folder = new TestFolder();
        var sbom = Path.Join(Generate(folder, Decoration.Replace("2027-06-30", "2025-12-31", StringComparison.Ordinal)), GenerationFixture.BaseName + ".cdx.json");

        // Act
        var (asRecorded, recordedOutput, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021");
        var (exitCode, output, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--decoration", folder.Combine(DecorationFile));

        // Assert: the finding stays and the record is shown with its date, without a warning about it
        Assert.Equal(1, asRecorded);
        Assert.Contains("warning SBM7001:", recordedOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7313", recordedOutput, StringComparison.Ordinal);
        Assert.Contains("until 2025-12-31", recordedOutput, StringComparison.Ordinal);

        // Assert: given to the check, the finding returns with the expiry warning
        Assert.Equal(1, exitCode);
        Assert.Contains("warning SBM7001:", output, StringComparison.Ordinal);
        Assert.Contains("warning SBM7313:", output, StringComparison.Ordinal);
        Assert.Contains("expired on 2025-12-31 (SBOM created 2026-01-01)", output, StringComparison.Ordinal);
        Assert.Contains("2 finding(s): 0 error(s), 2 warning(s).", output, StringComparison.Ordinal);
        Assert.DoesNotContain("waived", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Regression for the trust boundary of a check (issue 101): a foreign, hand-written CycloneDX SBOM that records a
    ///     waiver of its own gap does not excuse it. The check reports the finding, exits 1, and names the record as not
    ///     applied.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_ForeignSbomWithWaiverOfItsOwnGap_StillFailsTheGate()
    {
        // Arrange: a dependency without a supplier that records a waiver of the supplier rule, far in the future
        using var folder = new TestFolder();
        var sbom = folder.Combine("foreign.cdx.json");
        File.WriteAllText(
            sbom,
            """
            {
              "bomFormat": "CycloneDX",
              "specVersion": "1.5",
              "version": 1,
              "metadata": {
                "timestamp": "2026-12-01T12:00:00Z",
                "component": { "type": "application", "name": "Foreign", "version": "1.0", "bom-ref": "root" }
              },
              "components": [
                {
                  "type": "library", "name": "Gap.Lib", "version": "1.0", "bom-ref": "gap",
                  "properties": [
                    { "name": "sbommark:waiver:SBM7001", "value": "Accepted by the producer" },
                    { "name": "sbommark:waiver:SBM7001:until", "value": "2999-12-31" }
                  ]
                }
              ],
              "dependencies": [ { "ref": "root", "dependsOn": [ "gap" ] } ]
            }
            """);

        // Act
        var (exitCode, output, error) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Check failed:", error, StringComparison.Ordinal);
        var lines = Lines(output);
        Assert.Contains(lines, l => l.StartsWith("warning SBM7001:", StringComparison.Ordinal) && l.Contains("Gap.Lib", StringComparison.Ordinal));
        Assert.Contains("recorded waiver, not applied, SBM7001: Gap.Lib; reason: Accepted by the producer; until 2999-12-31", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("waived ", StringComparison.Ordinal));
        Assert.DoesNotContain("SBM7312", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a waiver that the caller gives to a check and cannot be applied is an error with its code: an
    ///     unknown component is SBM4005 for <c>--waive</c>, a decoration id that the SBOM does not record is SBM4005, and an
    ///     invalid waiver is SBM4009; the check prints no finding then.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_WaiverThatCannotBeApplied_ErrorWithItsCode()
    {
        // Arrange: a generated SBOM and a decoration that names a component id that the SBOM does not record
        using var folder = new TestFolder();
        var sbom = Path.Join(Generate(folder, Decoration), GenerationFixture.BaseName + ".cdx.json");
        var other = folder.Combine("other.decoration.yaml");
        File.WriteAllText(
            other,
            "schema: sbommark-decoration/1\ncomponents:\n  - { id: native, name: Native.Core }\nwaivers:\n  - { rule: SBM7001, component: native, reason: why }\n");

        // Act
        var (unknown, _, unknownError) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--waive", "rule=SBM7001&component=No.Such&reason=r");
        var (notRecorded, _, notRecordedError) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--decoration", other);
        var (invalid, _, invalidError) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--waive", "rule=SBM9999&component=subject&reason=r");
        var (usage, _, usageError) = CheckCommandTests.Run("check", sbom, "--variable", "a=b");

        // Assert
        Assert.Equal(1, unknown);
        Assert.Contains("SBM4005", unknownError, StringComparison.Ordinal);
        Assert.Equal(1, notRecorded);
        Assert.Contains("SBM4005", notRecordedError, StringComparison.Ordinal);
        Assert.Contains("sbommark:decorationId", notRecordedError, StringComparison.Ordinal);
        Assert.Equal(1, invalid);
        Assert.Contains("SBM4009", invalidError, StringComparison.Ordinal);
        Assert.Equal(1, usage);
        Assert.Contains("--variable and --variable-file require --decoration", usageError, StringComparison.Ordinal);
    }
}
