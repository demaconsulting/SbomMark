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

using DemaConsulting.SbomMark.Tests.Corpus;
using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Subsystem tests for the Commands subsystem: the generate and report commands run through
///     <see cref="Program.Main"/>, which parses the arguments with the Cli subsystem and dispatches the command.
/// </summary>
[Collection("Sequential")]
public class CommandsSubsystemTests
{
    /// <summary>
    ///     Test that generate --nupkg writes the CycloneDX and the SPDX SBOM of the package.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_Nupkg_WritesBothFormats()
    {
        // Arrange: the fixture package and an output folder
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act: run the generate command
        var exitCode = InProcessTool.Run(out var stdout, out var stderr, fixture.GenerateArguments(output));

        // Assert: both files exist and load as their formats, and the run printed no banner and no error
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, stderr);
        Assert.DoesNotContain("Copyright", stdout);
        var cyclonedx = SbomDocument.Load(Path.Join(output, GenerationFixture.BaseName + ".cdx.json"));
        var spdx = SbomDocument.Load(Path.Join(output, GenerationFixture.BaseName + ".spdx.json"));
        Assert.Equal(SbomFormat.CycloneDx, cyclonedx.Format);
        Assert.Equal(SbomFormat.Spdx, spdx.Format);
        Assert.Equal("Fixture.Lib", cyclonedx.Subject?.Name);
        Assert.Equal("Fixture.Lib", spdx.Subject?.Name);
    }

    /// <summary>
    ///     Test that generate --detector chooses the detectors: the standard detector gives the SBOM with its
    ///     provenance, and an unknown name fails with SBM3024 and writes nothing.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_Detector_StandardWritesProvenanceUnknownFails()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var named = folder.Combine("named");
        var unknown = folder.Combine("unknown");

        // Act: name the standard detector, then a detector that the tool does not have
        var standardExit = InProcessTool.Run(out _, out _, fixture.GenerateArguments(named, "--detector", "project-assets"));
        var unknownExit = InProcessTool.Run(out var stdout, out var stderr, fixture.GenerateArguments(unknown, "--detector", "vendor-list"));

        // Assert: the dependencies of the SBOM record the detector, and the unknown name is an error without output
        Assert.Equal(0, standardExit);
        Assert.Contains("sbommark:detector", File.ReadAllText(Path.Join(named, GenerationFixture.BaseName + ".cdx.json")), StringComparison.Ordinal);
        Assert.Equal(1, unknownExit);
        Assert.Contains("SBM3024", stdout + stderr, StringComparison.Ordinal);
        Assert.False(Directory.Exists(unknown));
    }

    /// <summary>
    ///     Test that generate takes the target framework and the runtime identifier of the assets file as separate options
    ///     (the SBOMs equal those of the combined value), and that the two forms together and either option without
    ///     --assets fail with an error and write nothing (decision D78).
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_FrameworkAndRuntime_SameSbomAsCombinedFormAndMixtureFails()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var combined = folder.Combine("combined");
        var separate = folder.Combine("separate");
        var mixed = folder.Combine("mixed");
        var without = folder.Combine("without");
        string[] common = ["generate", "--nupkg", fixture.Package, "--package-folder", fixture.PackagesFolder, "--timestamp", GenerationFixture.Timestamp];

        // Act: the combined value, the separate option, both together, and the option without an assets file
        var combinedExit = InProcessTool.Run(out _, out _, [.. common, "--output", combined, "--assets", fixture.AssetsArgument]);
        var separateExit = InProcessTool.Run(out _, out var separateError, [.. common, "--output", separate, "--assets", fixture.Assets, "--framework", "net10.0"]);
        var mixedExit = InProcessTool.Run(out _, out var mixedError, [.. common, "--output", mixed, "--assets", fixture.AssetsArgument, "--framework", "net10.0"]);
        var withoutExit = InProcessTool.Run(out _, out var withoutError, [.. common, "--output", without, "--runtime", "win-x64"]);

        // Assert: the separate form writes the bytes of the combined form, and the rejected calls write nothing
        Assert.Equal(0, combinedExit);
        Assert.Equal(0, separateExit);
        Assert.Equal(string.Empty, separateError);
        foreach (var name in new[] { ".cdx.json", ".spdx.json" }.Select(extension => GenerationFixture.BaseName + extension))
        {
            Assert.Equal(File.ReadAllBytes(Path.Join(combined, name)), File.ReadAllBytes(Path.Join(separate, name)));
        }

        Assert.Equal(1, mixedExit);
        Assert.Contains("use one form", mixedError, StringComparison.Ordinal);
        Assert.Equal(1, withoutExit);
        Assert.Contains("--runtime requires --assets <file>", withoutError, StringComparison.Ordinal);
        Assert.False(Directory.Exists(mixed));
        Assert.False(Directory.Exists(without));
    }

    /// <summary>
    ///     Test that generate through the Commands subsystem summarizes the conformance by default (one line, exit 0 with
    ///     findings), prints the findings with --verbose, writes the JSON report, and fails with SBM7311 only when
    ///     --conformance-fail-on asks for it, while an error finding keeps failing the run (decision D80).
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_ConformanceSummaryReportAndGate_AreOptInAndExitCodeIsUnchanged()
    {
        // Arrange: the fixture package, and one with an upstream error finding
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var upstream = GenerationFixture.Create(folder.Combine("upstream")).WithUpstreamSbom();
        var report = folder.Combine("reports/conformance.json");

        // Act
        var quiet = InProcessTool.Run(out var quietOutput, out var quietError, fixture.GenerateArguments(folder.Combine("quiet"), "--conformance-report", report));
        var verbose = InProcessTool.Run(out var verboseOutput, out _, fixture.GenerateArguments(folder.Combine("verbose"), "--verbose"));
        var gate = InProcessTool.Run(out _, out var gateError, fixture.GenerateArguments(folder.Combine("gate"), "--conformance-fail-on", "warning"));
        var error = InProcessTool.Run(
            out _, out var errorError,
            upstream.GenerateArguments(folder.Combine("error"), "--conformance", "ntia-2021", "--upstream-conformance", "error"));

        // Assert: the default exit code is 0 with findings, and the findings are in the report and not in the output
        Assert.Equal(0, quiet);
        Assert.Equal(string.Empty, quietError);
        Assert.DoesNotContain("warning SBM72", quietOutput, StringComparison.Ordinal);
        Assert.Contains("Conformance bsi-tr-03183-2: ", quietOutput, StringComparison.Ordinal);
        Assert.True(File.Exists(report));
        Assert.Equal(0, verbose);
        Assert.Contains("warning SBM72", verboseOutput, StringComparison.Ordinal);

        // Assert: the gate and an error finding fail, with their codes
        Assert.Equal(1, gate);
        Assert.Contains("error SBM7311: Conformance failed:", gateError, StringComparison.Ordinal);
        Assert.Equal(1, error);
        Assert.Contains("error SBM7309:", errorError, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that generate names the files with --output-name (the fields and a literal name), and that a name that is
    ///     not a file name or a literal name for two formats fails with an error and writes nothing (decision D79).
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_OutputName_WritesNamedFilesAndRejectsBadNames()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var named = folder.Combine("named");
        var literal = folder.Combine("literal");
        var path = folder.Combine("path");
        var both = folder.Combine("both");
        string[] common = ["generate", "--nupkg", fixture.Package, "--package-folder", fixture.PackagesFolder, "--timestamp", GenerationFixture.Timestamp, "--assets", fixture.AssetsArgument];

        // Act: a pattern, a literal name for one format, a path, and a literal name for two formats
        var namedExit = InProcessTool.Run(out _, out var namedError, [.. common, "--output", named, "--output-name", "{subject}_{version}.{format}"]);
        var literalExit = InProcessTool.Run(out _, out var literalError, [.. common, "--output", literal, "--format", "spdx", "--output-name", "bom.spdx.json"]);
        var pathExit = InProcessTool.Run(out _, out var pathError, [.. common, "--output", path, "--output-name", "../{subject}.{format}"]);
        var bothExit = InProcessTool.Run(out _, out var bothError, [.. common, "--output", both, "--output-name", "bom.json"]);

        // Assert: the files carry the names, and the rejected calls exit 1 with a message and write nothing
        Assert.Equal(0, namedExit);
        Assert.Equal(string.Empty, namedError);
        Assert.Equal(
            ["Fixture.Lib_1.0.0.cdx.json", "Fixture.Lib_1.0.0.spdx.json"],
            Directory.GetFiles(named).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(0, literalExit);
        Assert.Equal(string.Empty, literalError);
        Assert.Equal(["bom.spdx.json"], Directory.GetFiles(literal).Select(Path.GetFileName));
        Assert.Equal(1, pathExit);
        Assert.Contains("has a path separator", pathError, StringComparison.Ordinal);
        Assert.Equal(1, bothExit);
        Assert.Contains("--output-name without {format} names one file", bothError, StringComparison.Ordinal);
        Assert.False(Directory.Exists(path));
        Assert.False(Directory.Exists(both));
    }

    /// <summary>
    ///     Test that generate without --assets describes a package that was packed by hand: the SBOMs are written with
    ///     the dependency of the nuspec and its provenance, and the restore graph is not an error.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_NoAssetsFile_WritesSbomFromNuspec()
    {
        // Arrange: the fixture package and its package folder, without --assets
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sbom");

        // Act
        var exitCode = InProcessTool.Run(
            out var stdout,
            out var stderr,
            "generate",
            "--nupkg", fixture.Package,
            "--package-folder", fixture.PackagesFolder,
            "--output", output,
            "--timestamp", GenerationFixture.Timestamp);

        // Assert: both formats list the dependency, and no error is printed
        Assert.Equal(0, exitCode);
        Assert.DoesNotMatch(@"(?m)^error ", stdout + stderr);
        Assert.Contains("Fixture.Dep", SbomDocument.Load(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")).Components.Select(c => c.Name));
        Assert.Contains("Fixture.Dep", SbomDocument.Load(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")).Components.Select(c => c.Name));
    }

    /// <summary>
    ///     Test that generate with --packages-config describes a package from the packages that the file lists: both SBOMs
    ///     are written with the listed package and its headers, and no error is printed.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_PackagesConfig_WritesSbomOfListedPackages()
    {
        // Arrange: a firmware package, a packages.config and the packages beside it
        using var folder = new TestFolder();
        var (config, _) = GenerateCommandPackagesConfigTests.WriteProject(folder);
        var package = GenerateCommandPackagesConfigTests.WritePackage(folder);
        var output = folder.Combine("sbom");

        // Act
        var exitCode = InProcessTool.Run(
            out var stdout,
            out var stderr,
            "generate",
            "--nupkg", package,
            "--packages-config", config,
            "--supplier", "Contoso Ltd.",
            "--output", output,
            "--timestamp", GenerationFixture.Timestamp);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotMatch(@"(?m)^error ", stdout + stderr);
        Assert.Contains("Contoso.Platform.arm", SbomDocument.Load(Path.Join(output, "contoso.firmware.1.0.0.cdx.json")).Components.Select(c => c.Name));
        Assert.Contains("Contoso.Platform.headers", SbomDocument.Load(Path.Join(output, "contoso.firmware.1.0.0.spdx.json")).Components.Select(c => c.Name));
    }

    /// <summary>
    ///     Test that generate --detector with a folder continues (decision D31): the tool writes both SBOMs of the folder
    ///     and prints the warning SBM3028 that the selection was ignored, with exit code 0.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_FolderWithDetector_WritesBothSbomsAndWarnsSbm3028()
    {
        // Arrange: a publish folder
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var output = folder.Combine("out");

        // Act
        var exitCode = InProcessTool.Run(out var stdout, out var stderr, GenerateCommandFolderTests.FolderArguments(publish, "--output", output, "--detector", "embedded-sbom"));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3028", stdout + stderr, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(output, "MyApp.1.2.3.cdx.json")));
        Assert.True(File.Exists(Path.Join(output, "MyApp.1.2.3.spdx.json")));
    }

    /// <summary>
    ///     Test that the global --depth option sets the level of the report's title and offsets the other headings.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Report_Depth_OffsetsHeadings()
    {
        // Arrange: a generated SBOM
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");
        Assert.Equal(0, InProcessTool.Run(out _, out _, fixture.GenerateArguments(output)));
        var sbom = Path.Join(output, GenerationFixture.BaseName + ".cdx.json");

        // Act: report at depth 1 and at depth 3, to standard output
        var depth1 = InProcessTool.Run(out var level1, out _, "report", sbom);
        var depth3 = InProcessTool.Run(out var level3, out _, "report", sbom, "--depth", "3");

        // Assert: every heading of the level-3 report is the same heading of the level-1 report, two levels down
        Assert.Equal(0, depth1);
        Assert.Equal(0, depth3);
        Assert.StartsWith("# ", level1);
        Assert.StartsWith("### ", level3);
        var headings1 = level1.Split('\n').Where(line => line.StartsWith('#')).ToList();
        var headings3 = level3.Split('\n').Where(line => line.StartsWith('#')).ToList();
        Assert.Equal(headings1.Select(line => "##" + line), headings3);
    }

    /// <summary>
    ///     Test that --notices writes the notices to the --output file instead of the dependency report.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Report_NoticesOption_WritesNotices()
    {
        // Arrange: a generated SBOM
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");
        Assert.Equal(0, InProcessTool.Run(out _, out _, fixture.GenerateArguments(output)));
        var sbom = Path.Join(output, GenerationFixture.BaseName + ".spdx.json");
        var notices = folder.Combine("notices.md");
        var report = folder.Combine("report.md");

        // Act: write the notices and the report of the same SBOM
        var noticesExit = InProcessTool.Run(out _, out _, "report", sbom, "--notices", "--output", notices);
        var reportExit = InProcessTool.Run(out _, out _, "report", sbom, "--output", report);

        // Assert: both files exist and differ, and the notices name a component of the SBOM
        Assert.Equal(0, noticesExit);
        Assert.Equal(0, reportExit);
        Assert.NotEqual(File.ReadAllText(report), File.ReadAllText(notices));
        Assert.Contains("Fixture.Dep", File.ReadAllText(notices));
    }

    /// <summary>
    ///     Test that --msbuild-diagnostics prints each diagnostic as an MSBuild canonical line with its code, and that
    ///     an error diagnostic gives exit code 1.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_MsbuildDiagnostics_PrintsCanonicalFormat()
    {
        // Arrange: a package whose nuspec declares no license (a warning) and an assets value without tfm= (an error)
        using var folder = new TestFolder();
        var withoutLicense = GenerationFixture.Create(folder.Path, declareLicense: false);
        var warningFolder = folder.Combine("warning");
        var errorFolder = folder.Combine("error");

        // Act: run both with --msbuild-diagnostics
        var warningExit = InProcessTool.Run(
            out var warningOut,
            out _,
            withoutLicense.GenerateArguments(warningFolder, "--msbuild-diagnostics"));
        var errorExit = InProcessTool.Run(
            out _,
            out var errorOut,
            "generate", "--msbuild-diagnostics", "--nupkg", withoutLicense.Package, "--assets", withoutLicense.Assets,
            "--output", errorFolder);

        // Assert: the warning is an MSBuild warning line that leaves the exit code 0, the error an error line with 1
        Assert.Equal(0, warningExit);
        Assert.Matches(@"(?m)^SbomMark : warning SBM3010: .+$", warningOut);
        Assert.Equal(1, errorExit);
        Assert.Matches(@"(?m)^SbomMark : error SBM3002: .+$", errorOut);
    }

    /// <summary>
    ///     Test that without --msbuild-diagnostics a diagnostic is a plain line with its severity and code.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_PlainDiagnostics_PrintsSeverityAndCode()
    {
        // Arrange: a package whose nuspec declares no license
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, declareLicense: false);

        // Act: generate without the MSBuild format
        var exitCode = InProcessTool.Run(out var stdout, out _, fixture.GenerateArguments(folder.Combine("out")));

        // Assert: the line has no origin
        Assert.Equal(0, exitCode);
        Assert.Matches(@"(?m)^warning SBM3010: .+$", stdout);
        Assert.DoesNotContain("SbomMark :", stdout);
    }

    /// <summary>
    ///     Test that generate skips a build-only package in the conformance rules by default, says so with one
    ///     SBM7307 information, and evaluates it with <c>--conformance-include-excluded</c>; the package stays in the
    ///     SBOM either way.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_ConformanceIncludeExcluded_EvaluatesBuildOnlyPackage()
    {
        // Arrange: the fixture package with a build-only analyzer in the restore result
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithBuildOnlyAnalyzer();

        // Act: generate with the default, and with the strict flag
        var byDefault = InProcessTool.Run(out var defaultOutput, out _, fixture.GenerateArguments(folder.Combine("out"), "--verbose"));
        var strict = InProcessTool.Run(out var strictOutput, out _, fixture.GenerateArguments(folder.Combine("out-strict"), "--verbose", "--conformance-include-excluded"));

        // Assert: skipped by default with the information, named by a warning when strict; the SBOM lists it both times
        Assert.Equal(0, byDefault);
        Assert.Equal(0, strict);
        var lines = defaultOutput.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.Single(lines, l => l.StartsWith("info SBM7307:", StringComparison.Ordinal) && l.Contains("Fixture.Analyzer", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.StartsWith("warning SBM72", StringComparison.Ordinal) && l.Contains("Fixture.Analyzer", StringComparison.Ordinal));
        Assert.DoesNotContain("SBM7307", strictOutput, StringComparison.Ordinal);
        Assert.Contains(strictOutput.Split('\n'), l => l.StartsWith("warning SBM72", StringComparison.Ordinal) && l.Contains("Fixture.Analyzer", StringComparison.Ordinal));
        foreach (var output in new[] { "out", "out-strict" })
        {
            var document = SbomDocument.Load(Path.Join(folder.Combine(output), GenerationFixture.BaseName + ".cdx.json"));
            Assert.Contains(document.Components, c => c.Name == "Fixture.Analyzer");
        }
    }

    /// <summary>
    ///     Test that generate leaves the packages that --exclude-package names out of the SBOMs, in both formats, reports
    ///     them in SBM3013, keeps a named package that ships with the warning SBM3052, and changes nothing without the
    ///     options (decision D75).
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_ExcludePackages_LeavesThemOutAndKeepsTheRest()
    {
        // Arrange: the fixture package with a build-only analyzer; Fixture.Dep is declared by the nuspec
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithBuildOnlyAnalyzer();

        // Act
        var plain = InProcessTool.Run(out var plainOutput, out _, fixture.GenerateArguments(folder.Combine("plain")));
        var excluded = InProcessTool.Run(
            out var excludedOutput,
            out _,
            fixture.GenerateArguments(folder.Combine("excluded"), "--exclude-package", "Fixture.Analyzer", "--exclude-package", "Fixture.Dep"));

        // Assert: nothing is reported without the option; with it the analyzer is gone from both formats and named, and
        // the shipped package stays with its warning
        Assert.Equal(0, plain);
        Assert.Equal(0, excluded);
        Assert.DoesNotContain("SBM3013", plainOutput, StringComparison.Ordinal);
        Assert.Contains(excludedOutput.Split('\n'), l => l.StartsWith("info SBM3013:", StringComparison.Ordinal) && l.Contains("Fixture.Analyzer", StringComparison.Ordinal));
        Assert.Contains(excludedOutput.Split('\n'), l => l.StartsWith("warning SBM3052:", StringComparison.Ordinal) && l.Contains("Fixture.Dep", StringComparison.Ordinal));
        Assert.Contains(SbomDocument.Load(Path.Join(folder.Combine("plain"), GenerationFixture.BaseName + ".cdx.json")).Components, c => c.Name == "Fixture.Analyzer");
        foreach (var extension in new[] { ".cdx.json", ".spdx.json" })
        {
            var document = SbomDocument.Load(Path.Join(folder.Combine("excluded"), GenerationFixture.BaseName + extension));
            Assert.DoesNotContain(document.Components, c => c.Name == "Fixture.Analyzer");
            Assert.Contains(document.Components, c => c.Name == "Fixture.Dep");
        }
    }

    /// <summary>
    ///     Test that generate applies a reviewed license conclusion through the Commands subsystem: the written SBOM holds
    ///     the concluded license with the review provenance and the reason, the BSI distribution license finding no longer
    ///     names the package, a version range and the declared license of the conclusion reach the generator, a declared
    ///     license that the package no longer declares is the warning SBM3049, and an invalid conclusion is the error
    ///     SBM3048 with exit code 1 (decisions D54 and D55).
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_ConcludeLicense_AppliedAndInvalidRejected()
    {
        // Arrange: Fixture.Dep 1.2.3 declares MIT; the version is a range, percent-encoded as the MSBuild task writes it
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        const string conclusion = "id=Fixture.Dep&version=%5B1.0.0%2C%202.0.0%29&declared=MIT&license=Apache-2.0&reason=Reviewed%20the%20license%20file.";
        const string changed = "id=Fixture.Dep&declared=Apache-2.0&license=Apache-2.0&reason=Reviewed%20the%20license%20file.";

        // Act
        var plain = InProcessTool.Run(out var plainOutput, out _, fixture.GenerateArguments(folder.Combine("plain"), "--verbose"));
        var concluded = InProcessTool.Run(out var concludedOutput, out _, fixture.GenerateArguments(folder.Combine("out"), "--verbose", "--conclude-license", conclusion));
        var stale = InProcessTool.Run(out var staleOutput, out _, fixture.GenerateArguments(folder.Combine("stale"), "--conclude-license", changed));
        var invalid = InProcessTool.Run(out var invalidOutput, out var invalidErrors, fixture.GenerateArguments(folder.Combine("bad"), "--conclude-license", "id=Fixture.Dep&license=Apache-2.0"));

        // Assert: the package has a distribution license only with the conclusion
        Assert.Equal(0, plain);
        Assert.Equal(0, concluded);
        Assert.True(plainOutput.Split('\n').Any(l => l.StartsWith("warning SBM7207:", StringComparison.Ordinal) && l.Contains("Fixture.Dep", StringComparison.Ordinal)), plainOutput);
        Assert.DoesNotContain(concludedOutput.Split('\n'), l => l.StartsWith("warning SBM7207:", StringComparison.Ordinal) && l.Contains("Fixture.Dep", StringComparison.Ordinal));
        Assert.DoesNotContain("SBM3049", concludedOutput, StringComparison.Ordinal);
        using var spdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(folder.Combine("out"), GenerationFixture.BaseName + ".spdx.json")));
        var package = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Fixture.Dep");
        Assert.Equal("Apache-2.0", package.GetProperty("licenseConcluded").GetString());
        Assert.Contains("Reviewed the license file.", package.GetProperty("licenseComments").GetString(), StringComparison.Ordinal);
        Assert.Contains("sbommark:licenseReviewedDeclared=MIT", package.GetProperty("comment").GetString(), StringComparison.Ordinal);

        // Assert: a declared license that is no longer the reviewed one is a warning and the conclusion is not applied
        Assert.Equal(0, stale);
        Assert.Contains("warning SBM3049:", staleOutput, StringComparison.Ordinal);
        Assert.Contains("declared license changed since review: was Apache-2.0, now MIT", staleOutput, StringComparison.Ordinal);

        // Assert: the invalid one fails and writes nothing
        Assert.Equal(1, invalid);
        Assert.Contains("error SBM3048:", invalidOutput + invalidErrors, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folder.Combine("bad")));
    }

    /// <summary>
    ///     Test that generate gives a sibling project of the build the license of its own project through the Commands
    ///     subsystem (decision D68): with <c>--project-license</c> the written SBOM states it for the sibling while the
    ///     package keeps its own, without the option the sibling has no license and SBM3004 reports it, and an invalid
    ///     value is an argument error and writes nothing.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_ProjectLicense_AppliedToSiblingAndInvalidRejected()
    {
        // Arrange: Fixture.Lib (MIT) depends on the project Fixture.Sibling of the same build
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);

        // Act
        var plain = InProcessTool.Run(out var plainOutput, out _, fixture.GenerateArguments(folder.Combine("plain")));
        var stated = InProcessTool.Run(out var statedOutput, out _, fixture.GenerateArguments(folder.Combine("out"), "--project-license", "name=Fixture.Sibling&license=Apache-2.0"));
        var invalid = InProcessTool.Run(out _, out var invalidErrors, fixture.GenerateArguments(folder.Combine("bad"), "--project-license", "name=Fixture.Sibling"));

        // Assert: the sibling has the license of its project only when it is stated, the package keeps its own
        Assert.Equal(0, plain);
        Assert.Equal(0, stated);
        Assert.Contains("warning SBM3004:", plainOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3004", statedOutput, StringComparison.Ordinal);
        using var spdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(folder.Combine("out"), GenerationFixture.BaseName + ".spdx.json")));
        var packages = spdx.RootElement.GetProperty("packages").EnumerateArray().ToList();
        Assert.Equal("Apache-2.0", packages.Single(p => p.GetProperty("name").GetString() == "Fixture.Sibling").GetProperty("licenseDeclared").GetString());
        Assert.Equal("MIT", packages.Single(p => p.GetProperty("name").GetString() == "Fixture.Lib").GetProperty("licenseDeclared").GetString());

        // Assert: the invalid value fails and writes nothing
        Assert.NotEqual(0, invalid);
        Assert.Contains("project license", invalidErrors, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(folder.Combine("bad")));
    }

    /// <summary>
    ///     Test that generate carries the concluded license that a sibling project states in its own decoration through the
    ///     Commands subsystem (decision D68, 0.1.6): with the decoration parts of <c>--project-license</c> the written SBOM
    ///     concludes the sibling by its own decoration (as an AND expression), a decoration that cannot be loaded ends the
    ///     command with the error that names the file and writes nothing, and the sibling without a decoration is
    ///     unchanged.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_ProjectLicenseDecoration_CarriesConclusionAndRejectsBrokenFile()
    {
        // Arrange: Fixture.Sibling declares Apache-2.0 and concludes "Apache-2.0 AND Zlib" in its own decoration
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);
        var decoration = folder.Combine("sibling-decoration.yaml");
        File.WriteAllText(decoration, "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Fixture.Sibling }\n    concluded-license: \"Apache-2.0 AND Zlib\"\n");
        var stated = "name=Fixture.Sibling&license=Apache-2.0";
        var missing = folder.Combine("missing.yaml");

        // Act
        var carried = InProcessTool.Run(out _, out _, fixture.GenerateArguments(folder.Combine("out"), "--project-license", stated + "&decoration=" + Uri.EscapeDataString(decoration)));
        var plain = InProcessTool.Run(out _, out _, fixture.GenerateArguments(folder.Combine("plain"), "--project-license", stated));
        var broken = InProcessTool.Run(out var brokenOutput, out var brokenErrors, fixture.GenerateArguments(folder.Combine("bad"), "--project-license", stated + "&decoration=" + Uri.EscapeDataString(missing)));

        // Assert: the sibling's own conclusion is carried with the marker; without a decoration it is the first-party one
        Assert.Equal(0, carried);
        Assert.Equal(0, plain);
        using var spdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(folder.Combine("out"), GenerationFixture.BaseName + ".spdx.json")));
        var sibling = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Fixture.Sibling");
        Assert.Equal("Apache-2.0", sibling.GetProperty("licenseDeclared").GetString());
        Assert.Equal("Apache-2.0 AND Zlib", sibling.GetProperty("licenseConcluded").GetString());
        Assert.Contains("sbommark:concludedSource=sibling-decoration", sibling.GetProperty("comment").GetString(), StringComparison.Ordinal);
        using var plainSpdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(folder.Combine("plain"), GenerationFixture.BaseName + ".spdx.json")));
        var plainSibling = plainSpdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Fixture.Sibling");
        Assert.Equal("Apache-2.0", plainSibling.GetProperty("licenseConcluded").GetString());

        // Assert: a decoration that cannot be loaded names the file, fails and writes nothing
        Assert.NotEqual(0, broken);
        Assert.Contains("missing.yaml", brokenOutput + brokenErrors, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folder.Combine("bad")));
    }

    /// <summary>
    ///     Test that generate --verbose prints the aggregated BSI conformance findings as warnings, one line per failed
    ///     rule, and that --conformance none prints none.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_Conformance_PrintsOneWarningPerRule()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act: generate with the default profile, and with none
        var exitCode = InProcessTool.Run(out var stdout, out _, fixture.GenerateArguments(folder.Combine("out"), "--verbose"));
        InProcessTool.Run(out var quiet, out _, fixture.GenerateArguments(folder.Combine("out-none"), "--conformance", "none", "--verbose"));

        // Assert: warnings with the SBM72xx codes and their clauses, each code once, and none with the option
        Assert.Equal(0, exitCode);
        var lines = stdout.Split('\n').Where(l => l.StartsWith("warning SBM72", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(lines);
        Assert.Contains(lines, l => l.Contains("[BSI TR-03183-2 v2.1.0", StringComparison.Ordinal));
        Assert.Equal(lines.Count, lines.Select(l => l.Substring(0, 19)).Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain("SBM72", quiet, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that generate --embed embeds the SBOMs into the package through <see cref="Program.Main"/> and that an
    ///     embedding that fails is an error with the diagnostic code and exit code 1.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_Embed_EmbedsSbomsAndReportsFailures()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        string[] embed = ["generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder, "--timestamp", GenerationFixture.Timestamp, "--embed"];

        // Act: embed into the package, then try again into a signed copy of it
        var embedded = InProcessTool.Run(out var stdout, out _, embed);
        var signed = folder.Combine("signed.nupkg");
        File.Copy(fixture.Package, signed);
        using (var archive = System.IO.Compression.ZipFile.Open(signed, System.IO.Compression.ZipArchiveMode.Update))
        {
            using var writer = new StreamWriter(archive.CreateEntry(".signature.p7s").Open());
            writer.Write("signature");
        }

        var refused = InProcessTool.Run(out _, out var stderr, [.. embed[..2], signed, .. embed[3..], "--msbuild-diagnostics"]);

        // Assert
        Assert.Equal(0, embedded);
        Assert.Contains("Embedded the SBOMs into", stdout);
        Assert.Equal(1, refused);
        Assert.Matches(@"(?m)^SbomMark : error SBM5007: .+$", stderr);
    }

    /// <summary>
    ///     Test that generate writes the report and the notices files that the caller asks for, from the generated
    ///     document.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_ReportAndNoticesFiles_Written()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine(Path.Join("docs", "dependencies.md"));
        var notices = folder.Combine(Path.Join("docs", "notices.md"));

        // Act
        var exitCode = InProcessTool.Run(
            out _,
            out var stderr,
            fixture.GenerateArguments(folder.Combine("out"), "--report-file", report, "--notices-file", notices, "--notices-depth", "2"));

        // Assert: both documents exist, the report lists the direct dependency, the notices start at their own depth
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, stderr);
        Assert.StartsWith("# ", File.ReadAllText(report));
        Assert.Contains("Fixture.Dep", File.ReadAllText(report));
        Assert.StartsWith("## ", File.ReadAllText(notices));
        Assert.Contains("Fixture.Dep", File.ReadAllText(notices));
    }

    /// <summary>
    ///     Test that generate describes the payload that is bound into an installer, and the fallback folder of an
    ///     installer that cannot be extracted, each labeled as what it is.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_Msi_PayloadAndFallbackAreLabeled()
    {
        // Arrange: a publish folder, and a file that is not an installer
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var msi = folder.Combine("Setup.msi");
        File.WriteAllText(msi, "this is not a Windows Installer package");

        // Act
        var payloadExit = InProcessTool.Run(
            out var payloadOut,
            out _,
            GenerateCommandFolderTests.FolderArguments(publish, "--msi-payload", "--output", folder.Combine("payload")));
        var fallbackExit = InProcessTool.Run(
            out var fallbackOut,
            out _,
            "generate", "--msi", msi, "--fallback-folder", publish, "--subject-name", "MyApp", "--subject-version", "1.2.3",
            "--supplier", "Fixture Corp", "--timestamp", GenerationFixture.Timestamp, "--output", folder.Combine("fallback"));

        // Assert: the payload is labeled, the fallback is labeled, and the files are named after the input
        Assert.Equal(0, payloadExit);
        Assert.Contains("SBM3023", payloadOut);
        Assert.True(File.Exists(Path.Join(folder.Combine("payload"), "MyApp.1.2.3.cdx.json")));
        Assert.Equal(0, fallbackExit);
        Assert.Contains("SBM3022", fallbackOut);
        Assert.True(File.Exists(Path.Join(folder.Combine("fallback"), "Setup.spdx.json")));
    }

    /// <summary>
    ///     Test that generate describes a real installer through its administrative image, with the hash of the
    ///     installed bytes (Windows only).
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task CommandsSubsystem_Generate_Msi_AdministrativeImage_HashesInstalledBytes()
    {
        // Arrange: a small uncompressed installer that the test writes with the Windows Installer API
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("An administrative install needs Windows.");
        }

        using var folder = new TestFolder();
        var msi = GenerateCommandMsiImageTests.WriteInstaller(folder);
        var output = folder.Combine("out");

        // Act: the Windows Installer service runs one installation at a time, so a collision is repeated
        var exitCode = -1;
        var stdout = string.Empty;
        for (var attempt = 1; attempt <= 5 && exitCode != 0; attempt++)
        {
            exitCode = InProcessTool.Run(
                out stdout,
                out _,
                "generate", "--msi", msi, "--subject-name", "MyApp", "--subject-version", "1.2.3", "--supplier", "Fixture Corp",
                "--timestamp", GenerationFixture.Timestamp, "--output", output);
            if (exitCode != 0)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
        }

        // Assert: the SBOMs are named after the installer, carry the installed hash and are not labeled as fallback
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM3022", stdout);
        var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(GenerateCommandMsiImageTests.PayloadBytes));
        var spdx = await File.ReadAllTextAsync(Path.Join(output, "Setup.spdx.json"), TestContext.Current.CancellationToken);
        Assert.Contains(expected, spdx, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fallback evidence", spdx, StringComparison.Ordinal);
    }
    /// <summary>
    ///     Test that report reads the SBOM that a package embeds.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Report_NupkgInput_ReportsEmbeddedSbom()
    {
        // Arrange: a package that embeds its SBOMs
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);

        // Act
        var exitCode = InProcessTool.Run(out var stdout, out _, "report", fixture.Package);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.StartsWith("# ", stdout);
        Assert.Contains("Fixture.Dep", stdout);
    }

    /// <summary>
    ///     Test that the report options of the Reporting subsystem are reachable from the command line: the grouping and
    ///     the dependencies option change the report.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Report_Options_GroupAndDependenciesChangeReport()
    {
        // Arrange: a generated SBOM
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");
        Assert.Equal(0, InProcessTool.Run(out _, out _, fixture.GenerateArguments(output)));
        var sbom = Path.Join(output, GenerationFixture.BaseName + ".cdx.json");

        // Act
        InProcessTool.Run(out var plain, out _, "report", sbom);
        InProcessTool.Run(out var grouped, out _, "report", sbom, "--group", "license", "--dependencies", "all");

        // Assert: the transitive dependency and the license headings appear only with the options
        Assert.DoesNotContain("Fixture.Transitive", plain);
        Assert.Contains("Fixture.Transitive", grouped);
        Assert.Contains("### MIT", grouped);
        Assert.Contains("### Apache-2.0", grouped);
    }

    /// <summary>
    ///     Test that verify says that an untouched package matches its SBOM and exits with 0.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Verify_UntouchedPackage_ReportsMatchAndExitsZero()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);

        // Act
        var exitCode = InProcessTool.Run(out var stdout, out _, "verify", fixture.Package);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("matches", stdout);
    }

    /// <summary>
    ///     Test that an unknown command is an error with exit code 1.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_UnknownCommand_Provided_ReturnsError()
    {
        // Act: run a command that does not exist
        var exitCode = InProcessTool.Run(out _, out var stderr, "deploy");

        // Assert: the error names the command
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Unknown command 'deploy'", stderr);
    }

    /// <summary>
    ///     Proves that the check command reports the findings that only an upstream SBOM causes by the upstream
    ///     conformance setting (decision D69): the default prints SBM7308 warnings and passes, <c>error</c> prints SBM7309
    ///     errors and fails, and <c>ignore</c> prints one SBM7310 information and passes.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Check_UpstreamConformance_DefaultWarnPassesErrorFails()
    {
        // Arrange: a document whose only gap is a component that only an upstream SBOM describes
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteWithUpstreamComponent();

        // Act
        var byDefault = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021");
        var error = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--upstream-conformance", "error");
        var ignore = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--upstream-conformance", "ignore");

        // Assert
        Assert.Equal(0, byDefault.ExitCode);
        Assert.Contains("warning SBM7308:", byDefault.Output, StringComparison.Ordinal);
        Assert.Equal(1, error.ExitCode);
        Assert.Contains("error SBM7309:", error.Output, StringComparison.Ordinal);
        Assert.Equal(0, ignore.ExitCode);
        Assert.Contains("info SBM7310:", ignore.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the conformance waivers through the commands (issue 101): the generate command accepts a waiver from
    ///     <c>--waive</c>, leaves it out of a <c>--conformance-fail-on warning</c> gate and names it in the summary; the
    ///     check command shows the waiver that the written SBOMs record as not applied and fails on the finding, and
    ///     applies it, with the same waived finding and no failure, only when it is given the same waiver.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Waivers_GenerateWaiveOption_GateIgnoresItAndCheckNeedsTheSameWaiver()
    {
        // Arrange: a decoration that makes the supplier of Fixture.Dep unknown (SBM7001), waived by the package id
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var decoration = folder.Combine("unknown-supplier.decoration.yaml");
        File.WriteAllText(decoration, "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Fixture.Dep }\n    supplier: unknown\n");
        var output = folder.Combine("out");
        var waive = "rule=SBM7001&component=Fixture.Dep&reason=Supplier%20cannot%20be%20identified&reviewed-by=build-team&until=2027-06-30";

        // Act: generate with the waiver and the strictest gate, then check both written SBOMs as they are and with the waiver
        var generated = InProcessTool.Run(
            out var stdout,
            out _,
            fixture.GenerateArguments(output, "--decoration", decoration, "--conformance", "ntia-2021", "--conformance-fail-on", "warning", "--waive", waive));
        var asRecorded = new[] { ".cdx.json", ".spdx.json" }
            .Select(extension => CheckCommandTests.Run("check", Path.Join(output, GenerationFixture.BaseName + extension), "--profile", "ntia-2021"))
            .ToList();
        var withWaiver = new[] { ".cdx.json", ".spdx.json" }
            .Select(extension => CheckCommandTests.Run("check", Path.Join(output, GenerationFixture.BaseName + extension), "--profile", "ntia-2021", "--waive", waive))
            .ToList();

        // Assert: the gate passes and the summary names the waived finding
        Assert.Equal(0, generated);
        Assert.Contains("Conformance ntia-2021: No findings, 1 waived.", stdout, StringComparison.Ordinal);

        // Assert: a check of the written SBOM applies nothing: the finding fails it and the record is named as not applied
        Assert.All(asRecorded, c =>
        {
            Assert.Equal(1, c.ExitCode);
            Assert.Contains("warning SBM7001:", c.Output, StringComparison.Ordinal);
            Assert.Contains("recorded waiver, not applied, SBM7001: ", c.Output, StringComparison.Ordinal);
            Assert.Contains("1 finding(s): 0 error(s), 1 warning(s), 1 recorded waiver(s) not applied.", c.Output, StringComparison.Ordinal);
        });

        // Assert: a check that is given the same waiver agrees with generate
        Assert.All(withWaiver, c =>
        {
            Assert.Equal(0, c.ExitCode);
            Assert.Contains("waived SBM7001: ", c.Output, StringComparison.Ordinal);
            Assert.Contains("reviewed by build-team; until 2027-06-30", c.Output, StringComparison.Ordinal);
            Assert.Contains("No findings, 1 waived.", c.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("recorded waiver", c.Output, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     Proves that the check command fails on a finding that reaches <c>--fail-on</c>, and passes below it.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Check_FailOnWarning_ExitsOne()
    {
        // Arrange: a deficient SBOM, whose findings are warnings
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteDeficient();

        // Act: check it with each threshold
        var onWarning = CheckCommandTests.Run("check", sbom, "--fail-on", "warning");
        var onError = CheckCommandTests.Run("check", sbom, "--fail-on", "error");

        // Assert: warnings fail the first run and pass the second
        Assert.Equal(1, onWarning.ExitCode);
        Assert.Equal(0, onError.ExitCode);
        Assert.Equal(onWarning.Output, onError.Output);
    }

    /// <summary>
    ///     Proves that the check command evaluates the requested profiles and the license policy in one run, and
    ///     reports each finding with its code.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Check_ProfilesAndPolicy_ReportedTogether()
    {
        // Arrange: an SBOM with a denied license
        using var fixtures = new CheckFixtures();
        var sbom = fixtures.WriteGood("gpl.cdx.json", "GPL-3.0-only");
        var policy = fixtures.WriteDenyPolicy();

        // Act: check the NTIA profile and the policy
        var (exitCode, output, _) = CheckCommandTests.Run("check", sbom, "--profile", "ntia-2021", "--policy", policy);

        // Assert: the denied license is reported with its code, and the run fails on the error
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM7301:", output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM72", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an unknown command is an error and that an option of another command is not accepted.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_UnknownCommandOrOption_ExitsOne()
    {
        // Act: run an unknown command, and the check command with an unknown option
        var unknown = CheckCommandTests.Run("transmogrify", "x");
        var option = CheckCommandTests.Run("check", "x.json", "--nupkg", "y");

        // Assert: both are errors with exit code 1
        Assert.Equal(1, unknown.ExitCode);
        Assert.Contains("Unknown command 'transmogrify'", unknown.Error, StringComparison.Ordinal);
        Assert.Equal(1, option.ExitCode);
        Assert.Contains("Unsupported argument '--nupkg'", option.Error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that generate with --input-sbom, two --decoration files and --variable-file describes a folder with the
    ///     vendored code and the toolchain whose versions come from the capture, and prints no error.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_InputSbomAndSharedToolchain_WritesMergedSboms()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var (sbom, toolchain, capture) = GenerateCommandInputSbomTests.WriteFiles(folder);
        var output = folder.Combine("sbom");

        // Act
        var exitCode = InProcessTool.Run(
            out var stdout,
            out var stderr,
            GenerateCommandFolderTests.FolderArguments(publish, "--output", output, "--input-sbom", sbom, "--decoration", toolchain, "--variable-file", capture));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotMatch(@"(?m)^error ", stdout + stderr);
        var components = SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.spdx.json")).Components;
        Assert.Contains(components, c => c.Name == "Vendored RTOS");
        Assert.Contains(components, c => c.Name == "Example ARM Compiler" && c.Version == "9.60.2");
    }

    /// <summary>
    ///     Test that validate accepts the SBOMs that generate writes (CycloneDX 1.6 and SPDX 2.3, exit 0), rejects a
    ///     corrupted copy with the code of a schema violation (exit 1), and separates a wrong call (exit 2) from an invalid
    ///     document, while check still exits 1 for its errors (decision D81).
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Validate_GeneratedSbomsAndCorruptedCopy_ExitCodesZeroOneAndTwo()
    {
        // Arrange: the fixture package, both SBOMs generated, and a corrupted copy of the CycloneDX SBOM
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");
        Assert.Equal(0, InProcessTool.Run(out _, out _, fixture.GenerateArguments(output)));
        var cyclonedx = Path.Join(output, GenerationFixture.BaseName + ".cdx.json");
        var spdx = Path.Join(output, GenerationFixture.BaseName + ".spdx.json");
        var corrupted = folder.Combine("corrupted.cdx.json");
        File.WriteAllText(corrupted, File.ReadAllText(cyclonedx).Replace("\"type\": \"library\"", "\"type\": \"gadget\"", StringComparison.Ordinal));

        // Act: validate the generated files, the corrupted copy, a call without a file and a missing file, and a wrong check
        var valid = InProcessTool.Run(out var validOutput, out var validError, "validate", cyclonedx, spdx);
        var invalid = InProcessTool.Run(out var invalidOutput, out _, "validate", corrupted);
        var usage = InProcessTool.Run(out _, out var usageError, "validate");
        var missing = InProcessTool.Run(out _, out _, "validate", folder.Combine("missing.json"));
        var check = InProcessTool.Run(out _, out _, "check");

        // Assert: 0 for the generated files (CycloneDX 1.6 and SPDX 2.3), 1 for the corrupted copy, 2 for the wrong calls
        Assert.Equal(0, valid);
        Assert.Equal(string.Empty, validError);
        Assert.Contains(": valid (CycloneDX 1.6)", validOutput, StringComparison.Ordinal);
        Assert.Contains(": valid (SPDX 2.3)", validOutput, StringComparison.Ordinal);
        Assert.Equal(1, invalid);
        Assert.Contains("error SBM8001:", invalidOutput, StringComparison.Ordinal);
        Assert.Equal(2, usage);
        Assert.Contains("validate requires at least one SBOM file", usageError, StringComparison.Ordinal);
        Assert.Equal(2, missing);
        Assert.Equal(1, check);
    }

    /// <summary>
    ///     Test that only the command word decides the exit code of a usage error: validate exits 2 for every kind of usage
    ///     error (an unknown option, a missing value, an unknown profile, a response file with the command), while every
    ///     other command and a line without a command exit 1.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_UsageErrors_OnlyValidateExitsTwo()
    {
        // Arrange: a response file that holds the validate command alone
        using var folder = new TestFolder();
        var response = folder.Combine("args.rsp");
        File.WriteAllText(response, "validate\n");

        // Act
        var validateCases = new[]
        {
            CheckCommandTests.Run("validate", "--unknown"),
            CheckCommandTests.Run("validate", "a.json", "--profile"),
            CheckCommandTests.Run("validate", "a.json", "--profile", "nope"),
            CheckCommandTests.Run("--silent", "validate"),
            CheckCommandTests.Run("@" + response),
        };
        var otherCases = new[]
        {
            CheckCommandTests.Run("check"),
            CheckCommandTests.Run("verify"),
            CheckCommandTests.Run("report"),
            CheckCommandTests.Run("extract"),
            CheckCommandTests.Run("generate"),
            CheckCommandTests.Run("--unknown"),
            CheckCommandTests.Run("@missing-response.rsp"),
            CheckCommandTests.Run("--results", "validation.trx"),
        };

        // Assert: 2 for validate, 1 for everything else
        Assert.All(validateCases, result => Assert.Equal(2, result.ExitCode));
        Assert.All(otherCases, result => Assert.Equal(1, result.ExitCode));
    }

    /// <summary>
    ///     Test that the official JSON schemas are applied in one place only: the SchemaValidator unit is the only code
    ///     of the tool that references NJsonSchema and the libraries it brings (an architecture rule of the NJsonSchema
    ///     design, decision D81), so no other type uses one of their types in a signature, a field, a base type or a
    ///     call in its compiled code, while the validator does.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_NJsonSchema_ReferencedOnlyBySchemaValidator()
    {
        // Arrange: every type of the tool assembly, with the validator (and its nested and compiler-generated types)
        // set apart
        var validator = typeof(SchemaValidator).FullName!;
        bool IsValidator(Type type)
        {
            var name = type.FullName ?? string.Empty;
            return name == validator || name.StartsWith(validator + "+", StringComparison.Ordinal);
        }

        string[] assemblies = ["NJsonSchema", "NJsonSchema.Annotations", "Newtonsoft.Json", "Namotion.Reflection"];

        // Act: find the types that use one of the assemblies
        var users = typeof(SchemaValidator).Assembly.GetTypes()
            .Where(type => assemblies.Any(assembly => AssemblyUsage.Uses(type, assembly)))
            .ToList();

        // Assert: the validator does, and nothing else does
        Assert.Contains(users, IsValidator);
        Assert.Empty(users.Where(t => !IsValidator(t)).Select(t => t.FullName));
    }

    /// <summary>
    ///     Test that the documents that the core library saves validate against the official schemas through the
    ///     subsystem: a document that the library writes in each format is valid, and a tampered copy is not.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_SchemaValidation_SavedDocuments_ValidAndTamperedInvalid()
    {
        // Arrange: a foreign document that the core library loads and saves in both formats
        var document = SbomDocument.Load(SbomValidatorTests.Fixture("Foreign", "dotnet-cyclonedx-16.cdx.json"));

        // Act and assert: the saved CycloneDX 1.6 and SPDX 2.3 documents are valid; a tampered copy of each is not
        foreach (var (format, version, original, tampered) in new[]
                 {
                     (SbomFormat.CycloneDx, "1.6", "\"type\": \"library\"", "\"type\": \"gadget\""),
                     (SbomFormat.Spdx, "2.3", "\"dataLicense\": \"CC0-1.0\"", "\"dataLicense\": 5"),
                 })
        {
            using var buffer = new MemoryStream();
            document.Save(buffer, format);
            var text = System.Text.Encoding.UTF8.GetString(buffer.ToArray());
            Assert.Contains(original, text, StringComparison.Ordinal);

            using var validBytes = new MemoryStream(buffer.ToArray());
            using var invalidBytes = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text.Replace(original, tampered, StringComparison.Ordinal)));
            var valid = SbomValidator.Validate(validBytes);
            var invalid = SbomValidator.Validate(invalidBytes);

            Assert.True(valid.IsValid, string.Join("; ", valid.Findings.Select(f => f.Message)));
            Assert.Equal((format, version), (valid.Format, valid.FormatVersion));
            Assert.False(invalid.IsValid);
            Assert.All(invalid.Findings, f => Assert.Equal("SBM8001", f.Code));
        }
    }
}
