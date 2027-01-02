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
///     Unit tests for the waived findings in the output of the <see cref="CheckCommand"/> class (issue 101), which checks
///     the SBOMs that <c>generate</c> wrote, so that the two commands are seen to agree.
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
    ///     Generates both SBOMs of the fixture with the decoration, with NTIA as the profile.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="decoration">The text of the decoration.</param>
    /// <returns>The folder of the SBOMs.</returns>
    private static string Generate(TestFolder folder, string decoration)
    {
        var fixture = GenerationFixture.Create(folder.Path);
        var path = folder.Combine("waivers.decoration.yaml");
        File.WriteAllText(path, decoration);
        var output = folder.Combine("sbom");
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(output, "--decoration", path, "--conformance", "ntia-2021"));
        Assert.True(exitCode == 0, log);
        return output;
    }

    /// <summary>
    ///     Proves that check agrees with generate for both formats: the waived finding is named on a <c>waived</c> line, is
    ///     counted apart, and does not fail the run, so the exit code is 0.
    /// </summary>
    /// <param name="extension">The extension of the SBOM that is checked.</param>
    [Theory]
    [InlineData(".cdx.json")]
    [InlineData(".spdx.json")]
    public void CheckCommand_Run_SbomWithWaiver_WaivedLineAndSummaryAgreeWithGenerate(string extension)
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = Path.Join(Generate(folder, Decoration), GenerationFixture.BaseName + extension);

        // Act
        var (exitCode, output, error) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021");

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, error);
        var lines = output.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.Contains(
            "waived SBM7001: Components have no supplier: Fixture.Dep; reason: Supplier of the vendored library cannot be identified.; reviewed by build-team; until 2027-06-30",
            lines);
        Assert.Contains("No findings, 1 waived.", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("warning SBM7001", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the Markdown report lists the waived findings in a second table, and that a report without waivers
    ///     has none.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_ReportOption_WaivedFindingsTable()
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = Path.Join(Generate(folder, Decoration), GenerationFixture.BaseName + ".cdx.json");
        var report = folder.Combine("check.md");

        // Act
        var (exitCode, _, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--report", report);

        // Assert
        Assert.Equal(0, exitCode);
        var text = File.ReadAllText(report);
        Assert.Contains("No findings.\n", text, StringComparison.Ordinal);
        Assert.Contains("## Waived findings\n\n| Code | Finding | Component | Reason | Reviewed by | Until |\n", text, StringComparison.Ordinal);
        Assert.Contains(
            "| SBM7001 | Components have no supplier | Fixture.Dep | Supplier of the vendored library cannot be identified. | build-team | 2027-06-30 |\n",
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Waived findings", CheckCommand.BuildReport("x.json", ["ntia-2021"], null, [], 1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a stale waiver in the SBOM (a waiver for a component that has no finding) is the warning SBM7312,
    ///     which counts as a finding and fails the default gate of a check, but not the gate of <c>--fail-on error</c>.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_StaleWaiverInTheSbom_WarningFailsTheDefaultGate()
    {
        // Arrange: a waiver for a component that has no finding
        using var folder = new TestFolder();
        var sbom = Path.Join(
            Generate(folder, "schema: sbommark-decoration/1\nwaivers:\n  - { rule: SBM7001, component: \"purl:pkg:nuget/Fixture.Dep@1.2.3\", reason: old }\n"),
            GenerationFixture.BaseName + ".cdx.json");

        // Act
        var (exitCode, output, error) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021");
        var (errorGate, _, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--fail-on", "error");

        // Assert: SBM7312 is a warning, counted as a finding
        Assert.Equal(1, exitCode);
        Assert.Contains("warning SBM7312:", output, StringComparison.Ordinal);
        Assert.Contains("1 finding(s): 0 error(s), 1 warning(s).", output, StringComparison.Ordinal);
        Assert.Contains("Check failed: 1 finding(s) at or above warning.", error, StringComparison.Ordinal);
        Assert.Equal(0, errorGate);
    }

    /// <summary>
    ///     Proves that an expired waiver in the SBOM returns the finding and adds the warning SBM7313: the check of the
    ///     written SBOM uses the creation time of the SBOM, not the time of the check.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_ExpiredWaiverInTheSbom_FindingReturnsWithSbm7313()
    {
        // Arrange: the SBOM was created on 2026-01-01 and the waiver ended the day before
        using var folder = new TestFolder();
        var sbom = Path.Join(Generate(folder, Decoration.Replace("2027-06-30", "2025-12-31", StringComparison.Ordinal)), GenerationFixture.BaseName + ".cdx.json");

        // Act
        var (exitCode, output, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("warning SBM7001:", output, StringComparison.Ordinal);
        Assert.Contains("warning SBM7313:", output, StringComparison.Ordinal);
        Assert.Contains("expired on 2025-12-31 (SBOM created 2026-01-01)", output, StringComparison.Ordinal);
        Assert.Contains("2 finding(s): 0 error(s), 2 warning(s).", output, StringComparison.Ordinal);
        Assert.DoesNotContain("waived", output, StringComparison.Ordinal);
    }
}
