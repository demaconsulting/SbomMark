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
///     Unit tests for the <see cref="CheckCommand"/> class.
/// </summary>
[Collection("Sequential")]
public class CheckCommandTests
{
    /// <summary>
    ///     Runs the tool in process with the console captured.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The exit code, standard output and standard error.</returns>
    internal static (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Console.SetOut(output);
            Console.SetError(error);
            var exitCode = Program.Main(args);
            return (exitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Proves that a conformant SBOM has no findings and exits 0 under every profile.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_ConformantSbom_NoFindingsExitsZero()
    {
        // Arrange: the conformant sample
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteGood();

        // Act: check all three profiles
        var (exitCode, output, error) = Run("check", sbom, "--profile", "bsi-tr-03183-2", "--profile", "ntia-2021;cisa-2025");

        // Assert: no findings and no failure
        Assert.Equal(0, exitCode);
        Assert.Contains("No findings.", output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, error);
    }

    /// <summary>
    ///     Proves that a deficient SBOM prints one line per finding with its code and clause, and exits 1 by default.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_DeficientSbom_PrintsFindingsWithClausesAndExitsOne()
    {
        // Arrange: the deficient sample
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteDeficient();

        // Act: check with the default profile
        var (exitCode, output, error) = Run("check", sbom);

        // Assert: BSI findings with clauses, a summary, and the failure
        Assert.Equal(1, exitCode);
        Assert.Contains("warning SBM7201:", output, StringComparison.Ordinal);
        Assert.Contains("[BSI TR-03183-2 v2.1.0, 5.2.1 (Creator of the SBOM)]", output, StringComparison.Ordinal);
        Assert.Contains("warning SBM7203:", output, StringComparison.Ordinal);
        Assert.Contains("finding(s):", output, StringComparison.Ordinal);
        Assert.Contains("Check failed:", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>--fail-on error</c> lets warnings pass, and that an error finding still fails.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_FailOnError_WarningsPassErrorsFail()
    {
        // Arrange: a deficient SBOM, and a conformant one with a denied license
        using var fixtures = new CheckFixtures();
        var deficient = fixtures.WriteDeficient();
        var gpl = fixtures.WriteGood("gpl.cdx.json", "GPL-3.0-only");
        var policy = fixtures.WriteDenyPolicy();

        // Act: check both with --fail-on error
        var warnings = Run("check", deficient, "--fail-on", "error");
        var denied = Run("check", gpl, "--policy", policy, "--fail-on", "error");

        // Assert: the warnings are printed and the run passes; the denied license fails it
        Assert.Equal(0, warnings.ExitCode);
        Assert.Contains("warning SBM7201:", warnings.Output, StringComparison.Ordinal);
        Assert.Equal(1, denied.ExitCode);
        Assert.Contains("error SBM7301:", denied.Output, StringComparison.Ordinal);
        Assert.Contains("Dep.One (GPL-3.0-only)", denied.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a policy alone is checked without the default profile.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_PolicyOnly_NoDefaultProfile()
    {
        // Arrange: a deficient SBOM whose only component has no license, and a policy that ignores that
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteDeficient();
        var policy = fixtures.Write("ignore.yaml", "schema: sbommark-license-policy/1\nnoassertion: ignore\n");

        // Act: check with the policy only
        var (exitCode, output, _) = Run("check", sbom, "--policy", policy);

        // Assert: no profile ran, so there is nothing to report
        Assert.Equal(0, exitCode);
        Assert.Contains("No findings.", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a package input is checked through its embedded CycloneDX SBOM.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_NupkgInput_ChecksEmbeddedCycloneDx()
    {
        // Arrange: a package that embeds the conformant sample
        using var fixtures = new CheckFixtures();
        var package = fixtures.WritePackage();

        // Act: check it
        var (exitCode, output, _) = Run("check", package);

        // Assert: the embedded SBOM passes
        Assert.Equal(0, exitCode);
        Assert.Contains("No findings.", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>--report</c> writes the findings as a Markdown table at the heading depth, and that the
    ///     report of a conformant SBOM says so.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_ReportOption_WritesMarkdownTable()
    {
        // Arrange: a deficient and a conformant SBOM
        using var fixtures = new CheckFixtures();
        var deficient = fixtures.WriteDeficient();
        var good = fixtures.WriteGood();
        var report = Path.Combine(fixtures.Directory, "reports", "check.md");
        var goodReport = Path.Combine(fixtures.Directory, "good.md");

        // Act: check both with a report, the first at heading depth 2
        Run("--depth", "2", "check", deficient, "--report", report);
        Run("check", good, "--report", goodReport);

        // Assert: the table has one row per finding with the clause, LF line endings and no byte order mark
        var text = File.ReadAllText(report);
        Assert.StartsWith("## SBOM check report\n\n- Input: `deficient.cdx.json`\n- Profiles: `bsi-tr-03183-2`\n", text, StringComparison.Ordinal);
        Assert.Contains("| Severity | Code | Finding | Clause |", text, StringComparison.Ordinal);
        Assert.Contains("| warning | SBM7201 |", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
        Assert.NotEqual(0xEF, File.ReadAllBytes(report)[0]);
        Assert.EndsWith("No findings.\n", File.ReadAllText(goodReport), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a bad option or input is an error with exit code 1: a missing input, an unknown profile, an
    ///     invalid policy, a missing file and an invalid <c>--fail-on</c>.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_InvalidInputOrOptions_ExitsOneWithMessage()
    {
        // Arrange: a good SBOM and an invalid policy
        using var fixtures = new CheckFixtures();
        var good = fixtures.WriteGood();
        var badPolicy = fixtures.Write("bad.yaml", "schema: wrong\n");

        // Act: run each invalid command
        var noInput = Run("check");
        var twoInputs = Run("check", good, good);
        var unknownProfile = Run("check", good, "--profile", "pci-dss");
        var blankProfile = Run("check", good, "--profile", " ; ,");
        var invalidPolicy = Run("check", good, "--policy", badPolicy);
        var missing = Run("check", Path.Combine(fixtures.Directory, "missing.json"));
        var failOn = Run("check", good, "--fail-on", "info");
        var missingPackage = Run("check", Path.Combine(fixtures.Directory, "missing.nupkg"));

        // Assert: exit code 1 each time, with the reason
        Assert.All(new[] { noInput, twoInputs, unknownProfile, blankProfile, invalidPolicy, missing, failOn, missingPackage }, r => Assert.Equal(1, r.ExitCode));
        Assert.Contains("check requires one input", noInput.Error, StringComparison.Ordinal);
        Assert.Contains("check requires one input", twoInputs.Error, StringComparison.Ordinal);
        Assert.Contains("error SBM7306:", unknownProfile.Error, StringComparison.Ordinal);
        Assert.Contains("error SBM7306:", blankProfile.Error, StringComparison.Ordinal);
        Assert.Contains("error SBM7305:", invalidPolicy.Error, StringComparison.Ordinal);
        Assert.Contains("error SBM1001:", missing.Error, StringComparison.Ordinal);
        Assert.Contains("--fail-on must be error or warning", failOn.Error, StringComparison.Ordinal);
        Assert.Contains("was not found", missingPackage.Error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the Markdown report of a check without profiles, policy and findings says so.
    /// </summary>
    [Fact]
    public void CheckCommand_BuildReport_NoProfilesNoPolicyNoFindings_ReportsNone()
    {
        // Act: build the report of an empty check
        var text = CheckCommand.BuildReport("a.json", [], null, [], 1);

        // Assert: no profiles and no policy are reported as none
        Assert.Equal("# SBOM check report\n\n- Input: `a.json`\n- Profiles: none\n- License policy: none\n\nNo findings.\n", text);
    }
}
