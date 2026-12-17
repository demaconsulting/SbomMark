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
    ///     Proves that a CycloneDX component with <c>scope: excluded</c> is not evaluated by default, that the run
    ///     still passes, and that one information says how many components were skipped.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_Default_PrintsSkippedInfoAndNoFindings()
    {
        // Arrange: a document whose only defects are on a build-only analyzer
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteWithExcludedAnalyzer();

        // Act: check NTIA
        var (exitCode, output, error) = Run("check", sbom, "--profile", "ntia-2021");

        // Assert: the information, no finding, and exit code 0
        Assert.Equal(0, exitCode);
        Assert.Contains("info SBM7307:", output, StringComparison.Ordinal);
        Assert.Contains("1 skipped (Analyzer.One)", output, StringComparison.Ordinal);
        Assert.Contains("No findings.", output, StringComparison.Ordinal);
        Assert.DoesNotContain("warning SBM", output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, error);
    }

    /// <summary>
    ///     Proves that <c>--include-excluded</c> evaluates the build-only component, so its defect is a warning that
    ///     fails the run, and that there is no information about skipped components.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_IncludeExcludedFlag_EvaluatesBuildOnlyComponents()
    {
        // Arrange
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteWithExcludedAnalyzer();
        var report = Path.Join(fixtures.Directory, "strict.md");

        // Act
        var (exitCode, output, error) = Run("check", sbom, "--profile", "ntia-2021", "--include-excluded", "--report", report);

        // Assert: the supplier of the analyzer is missing, the run fails, and the report says that they were evaluated
        Assert.Equal(1, exitCode);
        Assert.Contains("warning SBM7001:", output, StringComparison.Ordinal);
        Assert.Contains("Analyzer.One", output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7307", output, StringComparison.Ordinal);
        Assert.Contains("1 finding(s): 0 error(s), 1 warning(s).", output, StringComparison.Ordinal);
        Assert.Contains("Check failed:", error, StringComparison.Ordinal);
        Assert.Contains("- Components that do not ship: evaluated\n", File.ReadAllText(report), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SPDX document with a <c>BUILD_TOOL_OF</c> relationship gets the same decision as the CycloneDX
    ///     <c>scope: excluded</c>: skipped by default, evaluated with the flag.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_SpdxBuildToolOf_SkippedByDefaultEvaluatedWithFlag()
    {
        // Arrange
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteSpdxWithBuildTool();

        // Act
        var byDefault = Run("check", sbom, "--profile", "ntia-2021");
        var strict = Run("check", sbom, "--profile", "ntia-2021", "--include-excluded");

        // Assert: the analyzer is skipped by default and reported with the flag
        Assert.Contains("info SBM7307:", byDefault.Output, StringComparison.Ordinal);
        Assert.Contains("1 skipped (Analyzer.One)", byDefault.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7001", byDefault.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7307", strict.Output, StringComparison.Ordinal);
        Assert.Contains("warning SBM7001:", strict.Output, StringComparison.Ordinal);
        Assert.Contains("Analyzer.One", strict.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves decision D69 for the gate: with the default setting the upstream data-quality finding is a warning
    ///     (SBM7308) that is printed, named apart in the summary, and does not fail the check, with the default
    ///     <c>--fail-on warning</c> as well as with <c>error</c>.
    /// </summary>
    [Theory]
    [InlineData("--fail-on", "warning")]
    [InlineData("--fail-on", "error")]
    [InlineData("--upstream-conformance", "warn")]
    public void CheckCommand_Run_UpstreamWarnings_DoNotFailDefaultFailOnWarning(string option, string value)
    {
        // Arrange: a document whose only gap is a component that only an upstream SBOM describes
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteWithUpstreamComponent();

        // Act: the default gate, and the gate that each option names
        var (exitCode, output, error) = Run("check", sbom, "--profile", "ntia-2021", option, value);
        var byDefault = Run("check", sbom, "--profile", "ntia-2021");

        // Assert: the warning is printed, the summary names it apart, and the run passes
        Assert.Equal(0, byDefault.ExitCode);
        Assert.Equal(0, exitCode);
        Assert.Contains("warning SBM7308:", output, StringComparison.Ordinal);
        Assert.Contains("Upstream.Js", output, StringComparison.Ordinal);
        Assert.Contains("upstream: pkg:nuget/Dep.One@2.0.0 _manifest/cyclonedx/bom.cdx.json", output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7001:", output, StringComparison.Ordinal);
        Assert.Contains("No findings. 1 upstream data-quality warning(s) (SBM7308) do not fail the check.", output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, error);
        Assert.Equal(string.Empty, byDefault.Error);
    }

    /// <summary>
    ///     Proves that the setting <c>error</c> makes the same finding an SBM7309 error that fails the check, and that
    ///     the setting <c>ignore</c> reports one information and passes.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_UpstreamErrorAndIgnore_FailAndPassAsConfigured()
    {
        // Arrange
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteWithUpstreamComponent();

        // Act
        var failing = Run("check", sbom, "--profile", "ntia-2021", "--upstream-conformance", "error", "--fail-on", "error");
        var ignored = Run("check", sbom, "--profile", "ntia-2021", "--upstream-conformance", "ignore");

        // Assert
        Assert.Equal(1, failing.ExitCode);
        Assert.Contains("error SBM7309:", failing.Output, StringComparison.Ordinal);
        Assert.Contains("1 finding(s): 1 error(s), 0 warning(s).", failing.Output, StringComparison.Ordinal);
        Assert.Contains("Check failed:", failing.Error, StringComparison.Ordinal);
        Assert.Equal(0, ignored.ExitCode);
        Assert.Contains("info SBM7310:", ignored.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7308", ignored.Output, StringComparison.Ordinal);
        Assert.Contains("No findings.", ignored.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a gap in a component that no upstream SBOM describes still fails the check next to the upstream
    ///     warnings, with its rule code and the strict gate, whatever the upstream setting.
    /// </summary>
    [Theory]
    [InlineData("warn")]
    [InlineData("ignore")]
    public void CheckCommand_Run_FirstPartyGapNextToUpstream_Fails(string mode)
    {
        // Arrange
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteWithUpstreamComponent(firstPartyGap: true);

        // Act
        var (exitCode, output, error) = Run("check", sbom, "--profile", "ntia-2021", "--upstream-conformance", mode);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("warning SBM7001:", output, StringComparison.Ordinal);
        Assert.Contains("1 affected (First.Gap)", output, StringComparison.Ordinal);
        Assert.Contains("1 finding(s): 0 error(s), 1 warning(s).", output, StringComparison.Ordinal);
        Assert.Contains("Check failed: 1 finding(s) at or above warning.", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a value of <c>--upstream-conformance</c> that is not <c>warn</c>, <c>error</c> or <c>ignore</c> is
    ///     rejected before anything is checked.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_UpstreamConformanceInvalidValue_ExitsOneWithMessage()
    {
        // Arrange
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteGood();

        // Act
        var (exitCode, _, error) = Run("check", sbom, "--upstream-conformance", "maybe");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("--upstream-conformance must be warn, error or ignore, not 'maybe'", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the summary counts warnings and errors only: an information line is printed but not counted.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_SkippedInfoWithWarnings_SummaryCountsWarningsOnly()
    {
        // Arrange: a document whose shipped dependency has no license (CISA), plus the skipped analyzer
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteWithExcludedAnalyzer();

        // Act
        var (exitCode, output, _) = Run("check", sbom, "--profile", "cisa-2025");

        // Assert: the information is a line of its own, and the summary counts the warnings
        var lines = output.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var warnings = lines.Count(l => l.StartsWith("warning SBM", StringComparison.Ordinal));
        Assert.Equal(1, exitCode);
        Assert.True(warnings > 0, output);
        Assert.Single(lines, l => l.StartsWith("info SBM7307:", StringComparison.Ordinal));
        Assert.Contains($"{warnings} finding(s): 0 error(s), {warnings} warning(s).", lines);
    }

    /// <summary>
    ///     Proves that the report of a check that has only the skipped information says that there are no findings and
    ///     lists the information.
    /// </summary>
    [Fact]
    public void CheckCommand_BuildReport_OnlyInformation_NoFindingsAndInformationRow()
    {
        // Arrange: the information that a check of a document with a skipped component returns
        using var fixtures = new CheckFixtures();
        var document = SbomDocument.Load(fixtures.WriteWithExcludedAnalyzer());
        var findings = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] });

        // Act
        var text = CheckCommand.BuildReport("a.json", ["ntia-2021"], null, findings, 1);

        // Assert
        Assert.Contains("\nNo findings.\n\n| Severity | Code | Finding | Clause |", text, StringComparison.Ordinal);
        Assert.Contains("| info | SBM7307 |", text, StringComparison.Ordinal);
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
    ///     Proves that checking the SBOM that a package embeds does not ask for the hash of that package (a package
    ///     cannot hold its own hash), while the same document as a file is flagged until <c>extract</c> adds the hash.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_EmbeddedSbomWithoutSubjectHash_NoSbm7208ForPackageOnly()
    {
        // Arrange: the same SBOM, embedded in a package and as a file
        using var fixtures = new CheckFixtures();
        var package = fixtures.WritePackageWithoutSubjectHash();
        var file = fixtures.WriteWithoutSubjectHash();

        // Act
        var embedded = Run("check", package);
        var standalone = Run("check", file);

        // Assert: the package is clean, and the file names the subject for SBM7208
        Assert.Equal(0, embedded.ExitCode);
        Assert.Contains("No findings.", embedded.Output, StringComparison.Ordinal);
        Assert.Equal(1, standalone.ExitCode);
        Assert.Contains("SBM7208", standalone.Output, StringComparison.Ordinal);
        Assert.Contains("Demo.Good", standalone.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a package whose only CycloneDX SBOM is a foreign file below a vendor folder, next to a foreign
    ///     SPDX file that sorts first, is still found by the globs of the embedded SBOMs and checked.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_ForeignCycloneDxInSubfolder_FoundByGlob()
    {
        // Arrange
        using var fixtures = new CheckFixtures();
        var package = fixtures.WriteForeignSbomPackage();

        // Act
        var (exitCode, output, error) = Run("check", package, "--profile", "ntia-2021");

        // Assert: the CycloneDX file was loaded and checked, not reported as missing
        Assert.Equal(0, exitCode);
        Assert.Contains("No findings.", output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM6001", error, StringComparison.Ordinal);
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
    ///     Proves that a package without an embedded CycloneDX SBOM is reported as missing input, not checked through
    ///     another SBOM.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_NupkgWithOnlySpdx_ReportsMissingCycloneDx()
    {
        // Arrange: a package that embeds only an SPDX SBOM
        using var fixtures = new CheckFixtures();
        var package = fixtures.WriteSpdxOnlyPackage();

        // Act: check it
        var (exitCode, _, error) = Run("check", package);

        // Assert: the run fails with the coded missing-input error
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM6001:", error, StringComparison.Ordinal);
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
        var report = Path.Join(fixtures.Directory, "reports", "check.md");
        var goodReport = Path.Join(fixtures.Directory, "good.md");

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
        var missing = Run("check", Path.Join(fixtures.Directory, "missing.json"));
        var failOn = Run("check", good, "--fail-on", "info");
        var missingPackage = Run("check", Path.Join(fixtures.Directory, "missing.nupkg"));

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
    ///     Proves that the Markdown report of a check cannot be broken by untrusted text: a file name and profile
    ///     names with backticks, brackets and pipes stay inside code spans, whatever the text holds.
    /// </summary>
    [Fact]
    public void CheckCommand_BuildReport_HostileNames_StayInsideCodeSpans()
    {
        // Act: build the report of a check whose input, profile and policy names are crafted
        var text = CheckCommand.BuildReport("dir/evil`x[y](z)#.json", ["bad`profile", "<b>x</b>"], "my|policy`.yaml", [], 2);

        // Assert: each name is one code span with a delimiter longer than any backtick run inside it
        Assert.Equal(
            "## SBOM check report\n\n" +
            "- Input: ``evil`x[y](z)#.json``\n" +
            "- Profiles: ``bad`profile``, `<b>x</b>`\n" +
            "- License policy: ``my|policy`.yaml``\n\n" +
            "No findings.\n",
            text);
    }

    /// <summary>
    ///     Proves that the findings table of a check report written from an SBOM with crafted metadata has one row
    ///     per finding and no unescaped Markdown or HTML from the SBOM.
    /// </summary>
    [Fact]
    public void CheckCommand_Run_HostileSbomMetadata_ReportCannotInjectMarkdown()
    {
        // Arrange: an SBOM whose component name, version and supplier carry Markdown and HTML
        using var fixtures = new CheckFixtures();
        var sbom = Path.Join(fixtures.Directory, "hostile.cdx.json");
        File.WriteAllText(
            sbom,
            """
            {
              "bomFormat": "CycloneDX",
              "specVersion": "1.6",
              "version": 1,
              "metadata": { "component": { "type": "application", "bom-ref": "app", "name": "App\n# Fake", "version": "1.0.0" } },
              "components": [
                { "type": "library", "bom-ref": "c", "name": "evil|<script>alert(1)</script>\n# Injected [x](javascript:alert(1))", "version": "1`|", "supplier": { "name": "<b>Acme</b>" } }
              ],
              "dependencies": [ { "ref": "app", "dependsOn": [ "c" ] } ]
            }
            """);
        var report = Path.Join(fixtures.Directory, "hostile.md");

        // Act
        Run("check", sbom, "--report", report);

        // Assert: the report has one heading, and every table row has the four cells of the table
        var text = File.ReadAllText(report);
        Assert.Single(text.Split('\n'), l => l.StartsWith('#'));
        Assert.DoesNotContain("<script>", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", text, StringComparison.Ordinal);
        Assert.All(
            text.Split('\n').Where(l => l.StartsWith('|')),
            row => Assert.Equal(5, row.Replace("\\|", string.Empty).Count(c => c == '|')));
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
