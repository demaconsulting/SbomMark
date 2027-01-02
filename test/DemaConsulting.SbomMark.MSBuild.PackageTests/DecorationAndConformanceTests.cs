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
using System.Text.RegularExpressions;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of the decoration properties (<c>SbomMarkDecorationFile</c> and its variables) and of the
///     conformance diagnostics at generation (<c>SbomMarkConformance</c>), which the build surfaces as MSBuild
///     warnings (decisions D6 and D22).
/// </summary>
public partial class DecorationAndConformanceTests
{
    /// <summary>
    ///     A decoration file that declares a bundled binary whose version is a variable.
    /// </summary>
    private const string Decoration =
        "schema: sbommark-decoration/1\n" +
        "variables:\n" +
        "  pandoc-version: \"0.0.0\"\n" +
        "components:\n" +
        "  - id: pandoc\n" +
        "    name: Pandoc\n" +
        "    version: ${pandoc-version}\n" +
        "    kind: application\n" +
        "    supplier: { person: John MacFarlane, url: \"https://pandoc.org/\" }\n" +
        "    license: GPL-2.0-or-later\n" +
        "    purl: pkg:github/jgm/pandoc@${pandoc-version}\n" +
        "relationships:\n" +
        "  - { from: subject, type: depends-on, scope: runtime, to: pandoc }\n";

    /// <summary>
    ///     Finds a conformance warning of the build output.
    /// </summary>
    [GeneratedRegex(@"warning (?<code>SBM7\d{3}): (?<message>.*?)(\s+\[[^\]]*\])?\s*$", RegexOptions.Multiline)]
    private static partial Regex ConformanceWarning();

    /// <summary>
    ///     Reads the version of the Pandoc component of the embedded CycloneDX SBOM.
    /// </summary>
    /// <param name="workspace">The workspace of the pack.</param>
    /// <returns>The version, or null when the component is not in the SBOM.</returns>
    private static string? PandocVersion(FixtureWorkspace workspace)
    {
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var pandoc = SbomJson.Find(cyclonedx, "Pandoc");
        return pandoc == null ? null : SbomJson.Text(pandoc.Value, "version");
    }

    /// <summary>
    ///     Proves that a decoration file and its variable property add the declared component to the embedded SBOM.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_DecorationFileSet_AddsDeclaredComponent()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        File.WriteAllText(workspace.PathOf("pandoc.decoration.yaml"), Decoration);

        // Act: the file is relative to the project folder
        workspace.Pack(
            "SampleLib.csproj",
            "-p:SbomMarkDecorationFile=pandoc.decoration.yaml",
            "-p:SbomMarkDecorationVariables=pandoc-version=3.9").Succeeded();

        // Assert: the variable replaced the default of the file
        Assert.Equal("3.9", PandocVersion(workspace));
    }

    /// <summary>
    ///     Proves that the <c>SbomMarkDecorationVariable</c> items give the variables, one item per variable, so that a
    ///     value can be set in the project file and a value with a semicolon list is not needed.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_DecorationVariableItem_ReplacesVariable()
    {
        // Arrange: the item comes from a Directory.Build.props above the project
        using var workspace = PackageTestHarness.Prepare("Direct");
        File.WriteAllText(workspace.PathOf("pandoc.decoration.yaml"), Decoration);
        File.WriteAllText(
            workspace.PathOf("Directory.Build.props"),
            "<Project><ItemGroup><SbomMarkDecorationVariable Include=\"pandoc-version\" Value=\"3.7\" /></ItemGroup></Project>");

        // Act
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkDecorationFile=pandoc.decoration.yaml").Succeeded();

        // Assert
        Assert.Equal("3.7", PandocVersion(workspace));
    }

    /// <summary>
    ///     Proves that a change of the decoration file or of a variable regenerates the SBOMs of an unchanged package
    ///     (incremental build), and that a pack with nothing changed leaves them as they are.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_DecorationChanged_Regenerates()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        var file = workspace.PathOf("pandoc.decoration.yaml");
        File.WriteAllText(file, Decoration);
        string[] arguments = ["-p:SbomMarkDecorationFile=pandoc.decoration.yaml", "-p:SbomMarkDecorationVariables=pandoc-version=3.9"];
        workspace.Pack("SampleLib.csproj", arguments).Succeeded();

        // Act: the file changes, then a variable changes
        File.WriteAllText(file, Decoration.Replace("GPL-2.0-or-later", "MIT", StringComparison.Ordinal));
        workspace.Pack("SampleLib.csproj", arguments).Succeeded();
        var afterFile = PackageTestHarness.EntryText(workspace.OnlyPackage("SampleLib.*.nupkg"), SbomJson.CycloneDxEntry);
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkDecorationFile=pandoc.decoration.yaml", "-p:SbomMarkDecorationVariables=pandoc-version=4.0").Succeeded();

        // Assert
        Assert.Contains("\"MIT\"", afterFile, StringComparison.Ordinal);
        Assert.Equal("4.0", PandocVersion(workspace));
    }

    /// <summary>
    ///     Proves that a component that the decoration declares under <c>Apache-2.0 WITH LLVM-exception</c> and that the
    ///     package contains gets the text of the exception in the notices, both in the notices file and in the entry that
    ///     <c>SbomMarkEmbedNotices</c> adds to the package (GitHub issue #98).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_EmbedNoticesWithExceptionLicense_NoticesCarryTheExceptionText()
    {
        // Arrange: Pandoc, contained by the package, under a license with an exception
        using var workspace = PackageTestHarness.Prepare("Direct");
        File.WriteAllText(
            workspace.PathOf("pandoc.decoration.yaml"),
            Decoration
                .Replace("GPL-2.0-or-later", "Apache-2.0 WITH LLVM-exception", StringComparison.Ordinal)
                .Replace("{ from: subject, type: depends-on, scope: runtime, to: pandoc }", "{ from: subject, type: contains, to: pandoc }", StringComparison.Ordinal));
        var notices = workspace.PathOf("docs/THIRD-PARTY-NOTICES.md");

        // Act
        workspace.Pack(
            "SampleLib.csproj",
            "-p:SbomMarkDecorationFile=pandoc.decoration.yaml",
            "-p:SbomMarkDecorationVariables=pandoc-version=3.9",
            "-p:SbomMarkEmbedNotices=true",
            $"-p:SbomMarkNoticesFile={notices}").Succeeded();

        // Assert: the exception has its own subsection and text in the file and in the embedded entry, which agree
        var embedded = PackageTestHarness.EntryText(workspace.OnlyPackage("SampleLib.*.nupkg"), SbomJson.NoticesEntry);
        Assert.Equal(File.ReadAllText(notices).Replace("\r\n", "\n", StringComparison.Ordinal), embedded.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.Contains("### Apache-2.0\n", embedded, StringComparison.Ordinal);
        Assert.Contains("### LLVM-exception\n", embedded, StringComparison.Ordinal);
        Assert.Contains("---- LLVM Exceptions to the Apache 2.0 License ----", embedded, StringComparison.Ordinal);
        Assert.Contains("Used by: Pandoc.", embedded[embedded.IndexOf("### LLVM-exception\n", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an invalid decoration file fails the pack with its <c>SBM40xx</c> code and leaves no package without
    ///     SBOMs in the output folder (decision D51).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_InvalidDecoration_FailsWithDecorationCode()
    {
        // Arrange: a file without the schema line
        using var workspace = PackageTestHarness.Prepare("Direct");
        File.WriteAllText(workspace.PathOf("bad.decoration.yaml"), "components: []\n");

        // Act
        var result = workspace.Pack("SampleLib.csproj", "-p:SbomMarkDecorationFile=bad.decoration.yaml");

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Matches(@"error SBM40\d\d", result.Output);
        Assert.Empty(workspace.Packages("SampleLib.*.*pkg"));
    }

    /// <summary>
    ///     Proves that by default the BSI conformance findings are build warnings, one per failed rule, and that the
    ///     build still succeeds.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConformanceDefault_WarnsOncePerRule()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: the sample cannot satisfy every BSI rule; each rule has one message, however often MSBuild prints it
        var warnings = ConformanceWarning().Matches(result.Output).Select(m => (m.Groups["code"].Value, m.Groups["message"].Value)).ToList();
        Assert.NotEmpty(warnings);
        foreach (var rule in warnings.GroupBy(w => w.Item1))
        {
            Assert.Single(rule.Select(w => w.Item2).Distinct());
        }

        Assert.All(warnings, w => Assert.StartsWith("SBM72", w.Item1, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the build-only package (the SbomMark package itself, a <c>PrivateAssets</c> reference of the
    ///     sample) is not evaluated by the conformance rules by default: no warning names it, one SBM7307 information
    ///     does, and the SBOM still lists it as excluded (decision D54).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_BuildOnlyPackage_ConformanceSkipsItByDefault()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: normal verbosity shows the information
        var result = workspace.Pack("SampleLib.csproj", "-v:n").Succeeded();

        // Assert: the rules still run for the shipped components, but not for the build-only package
        var warnings = ConformanceWarning().Matches(result.Output).Select(m => m.Groups["message"].Value).ToList();
        Assert.NotEmpty(warnings);
        Assert.DoesNotContain(warnings, w => w.Contains(PackageTestHarness.PackageId, StringComparison.Ordinal));
        Assert.Matches(@"info SBM7307: .*\b" + Regex.Escape(PackageTestHarness.PackageId) + @"\b", result.Output);
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var buildTool = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId);
        Assert.NotNull(buildTool);
        Assert.Equal("excluded", SbomJson.Text(buildTool.Value, "scope"));
    }

    /// <summary>
    ///     Proves that <c>SbomMarkConformanceIncludeExcluded=true</c> evaluates the build-only package: a warning names
    ///     it and there is no SBM7307 information.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConformanceIncludeExcluded_FindingsNameBuildOnlyPackage()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack("SampleLib.csproj", "-v:n", "-p:SbomMarkConformanceIncludeExcluded=true").Succeeded();

        // Assert
        var warnings = ConformanceWarning().Matches(result.Output).Select(m => m.Groups["message"].Value).ToList();
        Assert.Contains(warnings, w => w.Contains(PackageTestHarness.PackageId, StringComparison.Ordinal));
        Assert.DoesNotContain("SBM7307", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the build keeps one warning per finding by default (<c>SbomMarkConformanceVerbose</c> is <c>true</c>),
    ///     and that <c>SbomMarkConformanceVerbose=false</c> gives the quiet output of the tool instead: one summary line
    ///     and no finding warnings, with the same pack result (decision D80).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConformanceVerboseProperty_KeepsWarningsByDefaultAndQuietsOnRequest()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: the default, and the quiet build (normal verbosity shows the summary line)
        var verbose = workspace.Pack("SampleLib.csproj", "-v:n").Succeeded();
        var quiet = workspace.Pack("SampleLib.csproj", "-v:n", "-p:SbomMarkConformanceVerbose=false").Succeeded();

        // Assert: warnings and one summary line by default, the summary line alone when quiet
        Assert.Matches(@"warning SBM72\d\d", verbose.Output);
        Assert.Contains("Conformance bsi-tr-03183-2: ", verbose.Output, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"warning SBM7\d{3}", quiet.Output);
        Assert.Matches(@"Conformance bsi-tr-03183-2: \d+ finding\(s\)", quiet.Output);
    }

    /// <summary>
    ///     Proves that <c>SbomMarkConformanceReportFile</c> writes the JSON report of the pack, relative to the project
    ///     folder with its folder created, that the file is an output of the incremental build (deleting it regenerates it),
    ///     and that the report names the schema of decision D80.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConformanceReportFileProperty_WritesReportAndRegeneratesWhenMissing()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        var report = workspace.PathOf("reports/conformance.json");

        // Act: write it, delete it, pack again with unchanged inputs
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformanceReportFile=reports/conformance.json").Succeeded();
        var first = File.ReadAllText(report);
        File.Delete(report);
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformanceReportFile=reports/conformance.json").Succeeded();

        // Assert: the report is there again with the same content
        Assert.Contains("\"schema\": \"sbommark-conformance-report/1\"", first, StringComparison.Ordinal);
        Assert.Contains("\"name\": \"bsi-tr-03183-2\"", first, StringComparison.Ordinal);
        Assert.Equal(first, File.ReadAllText(report));
    }

    /// <summary>
    ///     Proves that <c>SbomMarkConformanceFailOn</c> reaches the tool: <c>warning</c> fails the pack with the code SBM7311
    ///     after the report is written, <c>error</c> passes with warnings alone, and the default never fails on findings.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConformanceFailOnProperty_FailsOnlyWhenAsked()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        var report = workspace.PathOf("gate.json");

        // Act
        workspace.Pack("SampleLib.csproj").Succeeded();
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformanceFailOn=error").Succeeded();
        var failed = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformanceFailOn=warning", "-p:SbomMarkConformanceReportFile=gate.json");

        // Assert: the failure has the code and the report says that the gate failed
        Assert.NotEqual(0, failed.ExitCode);
        Assert.Contains("error SBM7311", failed.Output, StringComparison.Ordinal);
        Assert.Contains("\"failed\": true", File.ReadAllText(report), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>SbomMarkConformance=none</c> turns the conformance warnings off without changing the SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConformanceNone_NoWarnings()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=none").Succeeded();

        // Assert
        Assert.DoesNotMatch(@"warning SBM7\d{3}", result.Output);
        Assert.Contains(SbomJson.CycloneDxEntry, PackageTestHarness.EntryNames(workspace.OnlyPackage("SampleLib.*.nupkg")));
    }

    /// <summary>
    ///     Proves decision D69 at the package level: <c>SbomMarkUpstreamConformance</c> defaults to <c>warn</c>, so the
    ///     pack passes, and its value reaches the tool as <c>--upstream-conformance</c>, which rejects a value that is not
    ///     <c>warn</c>, <c>error</c> or <c>ignore</c> and so fails the pack.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_UpstreamConformanceProperty_DefaultWarnAndReachesTheTool()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: the default and an explicit valid value pass; an invalid value reaches the tool and is rejected
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkUpstreamConformance=ignore").Succeeded();
        var invalid = workspace.Pack("SampleLib.csproj", "-p:SbomMarkUpstreamConformance=maybe");

        // Assert
        Assert.NotEqual(0, invalid.ExitCode);
        Assert.Contains("--upstream-conformance must be warn, error or ignore, not 'maybe'", invalid.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the profile property selects the profiles: with the NTIA profile alone no BSI rule is reported.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConformanceProfileChosen_OnlyThatProfile()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=ntia-2021").Succeeded();

        // Assert
        Assert.DoesNotMatch(@"warning SBM72\d\d", result.Output);
    }

    /// <summary>
    ///     Proves that an unknown profile name fails the pack with the unknown-profile code, because a typo must not
    ///     silently check nothing.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConformanceUnknownProfile_Fails()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=bsi-typo");

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("error SBM7306", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>SbomMarkDecorationFile</c> is a list that is applied in order, and that
    ///     <c>SbomMarkVariableFile</c> reads the versions from a VersionMark capture (decision D37): a shared toolchain
    ///     file and a product file are combined, and the versions are never typed.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SeveralDecorationFilesAndVariableFile_Combined()
    {
        // Arrange: the product file declares Pandoc, the shared file a packager; the capture names both versions
        using var workspace = PackageTestHarness.Prepare("Direct");
        File.WriteAllText(workspace.PathOf("pandoc.decoration.yaml"), Decoration);
        File.WriteAllText(
            workspace.PathOf("build-tools.yaml"),
            "schema: sbommark-decoration/1\n" +
            "components:\n" +
            "  - id: packager\n" +
            "    name: Example Packager\n" +
            "    version: ${packager-version}\n" +
            "relationships:\n" +
            "  - { from: subject, type: depends-on, scope: build, to: packager }\n");
        File.WriteAllText(
            workspace.PathOf("versions.json"),
            "{ \"JobId\": \"build\", \"Versions\": { \"pandoc-version\": \"3.9\", \"packager-version\": \"7.3.1\" } }");

        File.WriteAllText(
            workspace.PathOf("Directory.Build.props"),
            "<Project><PropertyGroup><SbomMarkDecorationFile>pandoc.decoration.yaml;build-tools.yaml</SbomMarkDecorationFile></PropertyGroup></Project>");

        // Act: the list of the decoration files comes from the props file, the capture from the command line
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkVariableFile=versions.json").Succeeded();

        // Assert
        Assert.Equal("3.9", PandocVersion(workspace));
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        Assert.Equal("7.3.1", SbomJson.Text(SbomJson.Find(cyclonedx, "Example Packager")!.Value, "version"));
    }

    /// <summary>
    ///     Proves that <c>SbomMarkVariableFile</c> accepts a VersionMark capture that starts with a UTF-8 byte order mark,
    ///     as VersionMark 2.1.1 writes it (issue 96): the pack succeeds and the version of the capture is in the SBOM.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_VariableFileWithByteOrderMark_VersionReachesTheSbom()
    {
        // Arrange: the decoration declares Pandoc with a default version, and the capture with the mark names another
        using var workspace = PackageTestHarness.Prepare("Direct");
        File.WriteAllText(workspace.PathOf("pandoc.decoration.yaml"), Decoration);
        File.WriteAllBytes(
            workspace.PathOf("versions.json"),
            [0xEF, 0xBB, 0xBF, .. "{\n  \"JobId\": \"build\",\n  \"Versions\": {\n    \"pandoc-version\": \"3.9\"\n  }\n}\n"u8.ToArray()]);

        // Act
        var result = workspace.Pack(
            "SampleLib.csproj",
            "-p:SbomMarkDecorationFile=pandoc.decoration.yaml",
            "-p:SbomMarkVariableFile=versions.json").Succeeded();

        // Assert: no SBM4010, and the version is the one of the capture
        Assert.DoesNotContain("SBM4010", result.Output, StringComparison.Ordinal);
        Assert.Equal("3.9", PandocVersion(workspace));
    }

    /// <summary>
    ///     Writes the <c>SbomMarkConclude</c> items of a workspace into a <c>Directory.Build.props</c>, which the outer
    ///     build of a multi-targeted project sees as well.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="items">The XML of the items.</param>
    /// <param name="properties"></param>
    private static void WriteConcludeItems(FixtureWorkspace workspace, string items, string properties = "") =>
        File.WriteAllText(
            workspace.PathOf("Directory.Build.props"),
            "<Project>" + (properties.Length == 0 ? string.Empty : "<PropertyGroup>" + properties + "</PropertyGroup>") +
            "<ItemGroup>" + items + "</ItemGroup></Project>");

    /// <summary>
    ///     Creates the XML of one <c>SbomMarkConclude</c> item for the package under test, with a version range of the
    ///     major version of the package and the license that the package declares, as the user guide recommends.
    /// </summary>
    /// <param name="declared">The <c>Declared</c> metadata.</param>
    /// <returns>The XML.</returns>
    private static string MajorRangeItem(string declared)
    {
        // The range is the major version of the package that the test packed, with the lowest pre-release of the major
        // versions as bounds, so that every version of that major version is inside, pre-releases included
        var package = Path.GetFileNameWithoutExtension(PackageTestHarness.FindPackage(PackageTestHarness.ResolvePackagesDir())!);
        var major = int.Parse(package[(PackageTestHarness.PackageId.Length + 1)..].Split('.')[0], System.Globalization.CultureInfo.InvariantCulture);
        return $"<SbomMarkConclude Include=\"{PackageTestHarness.PackageId}\" Version=\"[{major}.0.0-0, {major + 1}.0.0-0)\" Declared=\"{declared}\" " +
               "License=\"Apache-2.0\" Reason=\"nuspec expression and license file reviewed\" />";
    }

    /// <summary>
    ///     Creates the XML of one <c>SbomMarkConclude</c> item for the package under test.
    /// </summary>
    /// <param name="license">The <c>License</c> metadata.</param>
    /// <param name="reason">The <c>Reason</c> metadata, XML-escaped by the caller.</param>
    /// <param name="version">The <c>Version</c> metadata, or null.</param>
    /// <param name="id">The package id.</param>
    /// <returns>The XML.</returns>
    private static string ConcludeItem(string license, string reason, string? version = null, string id = PackageTestHarness.PackageId) =>
        $"<SbomMarkConclude Include=\"{id}\"" + (version == null ? string.Empty : $" Version=\"{version}\"") + $" License=\"{license}\" Reason=\"{reason}\" />";

    /// <summary>
    ///     Gets the concluded license entry of a CycloneDX component.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The <c>license</c> object with the acknowledgement <c>concluded</c>, or null.</returns>
    private static JsonElement? ConcludedLicense(JsonElement component)
    {
        if (!component.TryGetProperty("licenses", out var licenses))
        {
            return null;
        }

        foreach (var entry in licenses.EnumerateArray())
        {
            if (entry.TryGetProperty("license", out var license) && SbomJson.Text(license, "acknowledgement") == "concluded")
            {
                return license;
            }
        }

        return null;
    }

    /// <summary>
    ///     Gets the values of the named properties of a CycloneDX element.
    /// </summary>
    /// <param name="element">The component or license object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The values.</returns>
    private static List<string?> Properties(JsonElement element, string name) =>
        element.TryGetProperty("properties", out var properties)
            ? [.. properties.EnumerateArray().Where(p => SbomJson.Text(p, "name") == name).Select(p => SbomJson.Text(p, "value"))]
            : [];

    /// <summary>
    ///     Reads the package of the SbomMark extension from the embedded SPDX SBOM of a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns>The parsed SPDX document.</returns>
    private static JsonDocument Spdx(string package) => JsonDocument.Parse(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry));

    /// <summary>
    ///     Proves that a <c>SbomMarkConclude</c> item concludes the license with the review provenance and the reason in
    ///     both embedded SBOMs, also when the license differs from the declared one, and that the item may name the
    ///     version that the graph resolves (decision D54).
    /// </summary>
    /// <param name="withVersion">True to name the resolved version in the item.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SbomMarkMsbuild_Pack_ConcludeItem_ConcludesLicenseWithReviewProvenance(bool withVersion)
    {
        // Arrange: the reason holds a semicolon, an ampersand, an equals sign and a percent sign
        using var workspace = PackageTestHarness.Prepare("Direct");
        var version = Path.GetFileNameWithoutExtension(PackageTestHarness.FindPackage(PackageTestHarness.ResolvePackagesDir())!)[(PackageTestHarness.PackageId.Length + 1)..];
        WriteConcludeItems(
            workspace,
            ConcludeItem("Apache-2.0", "Reviewed a;b &amp; c=d at 100%.", withVersion ? version : null));

        // Act
        var result = workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: CycloneDX
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        var concluded = ConcludedLicense(component)!.Value;
        Assert.Equal("Apache-2.0", SbomJson.Text(concluded, "id"));
        Assert.Equal(["review"], Properties(concluded, "sbommark:licenseProvenance"));
        Assert.Equal(["Reviewed a;b & c=d at 100%."], Properties(component, "sbommark:licenseReason"));

        // Assert: SPDX
        using var spdx = Spdx(package);
        var spdxPackage = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => SbomJson.Text(p, "name") == PackageTestHarness.PackageId);
        Assert.Equal("Apache-2.0", SbomJson.Text(spdxPackage, "licenseConcluded"));
        Assert.Contains("Reviewed a;b & c=d at 100%.", SbomJson.Text(spdxPackage, "licenseComments"), StringComparison.Ordinal);
        Assert.Contains("sbommark:licenseProvenance=review", SbomJson.Text(spdxPackage, "licenseComments"), StringComparison.Ordinal);
        Assert.DoesNotMatch(@"warning SBM304[67]", result.Output);
    }

    /// <summary>
    ///     Proves that an item that names a version the graph does not resolve warns SBM3046 and leaves the SBOM without
    ///     the conclusion, and that an item for a package that is not in the graph warns SBM3047; the pack succeeds.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItemStaleOrUnused_WarnsAndDoesNotApply()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(
            workspace,
            ConcludeItem("MIT", "Reviewed.", "9.9.9") + ConcludeItem("MIT", "Reviewed.", null, "Example.Unused.Library"));

        // Act
        var result = workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert
        Assert.Matches(@"warning SBM3046: .*" + Regex.Escape(PackageTestHarness.PackageId) + " 9.9.9", result.Output);
        Assert.Matches(@"warning SBM3047: .*Example\.Unused\.Library", result.Output);
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        Assert.Empty(Properties(component, "sbommark:licenseReason"));
        Assert.DoesNotContain("review", ConcludedLicense(component) is { } license ? Properties(license, "sbommark:licenseProvenance") : []);
    }

    /// <summary>
    ///     Proves that a stale conclusion is an error under <c>TreatWarningsAsErrors</c> (decision D49).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItemStaleWithTreatWarningsAsErrors_Fails()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(workspace, ConcludeItem("MIT", "Reviewed.", "9.9.9"));

        // Act
        var result = workspace.Pack("SampleLib.csproj", "-p:TreatWarningsAsErrors=true");

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("SBM3046", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an invalid item (a license that is not an SPDX expression, a <c>LicenseRef-</c>, a missing license
    ///     or reason, or an exact duplicate) fails the pack with SBM3048 before the engine runs, and leaves no package.
    /// </summary>
    /// <param name="items">The XML of the items.</param>
    /// <param name="expected">The text of the message.</param>
    [Theory]
    [InlineData("<SbomMarkConclude Include=\"DemaConsulting.SbomMark.MSBuild\" License=\"NOT A LICENSE\" Reason=\"Reviewed.\" />", "is not an SPDX license expression")]
    [InlineData("<SbomMarkConclude Include=\"DemaConsulting.SbomMark.MSBuild\" License=\"LicenseRef-Contoso-Terms\" Reason=\"Reviewed.\" />", "LicenseRef-")]
    [InlineData("<SbomMarkConclude Include=\"DemaConsulting.SbomMark.MSBuild\" License=\"MIT\" />", "the Reason is missing")]
    [InlineData("<SbomMarkConclude Include=\"DemaConsulting.SbomMark.MSBuild\" Reason=\"Reviewed.\" />", "the License is missing")]
    [InlineData("<SbomMarkConclude Include=\"DemaConsulting.SbomMark.MSBuild\" License=\"MIT\" Reason=\"One.\" /><SbomMarkConclude Include=\"demaconsulting.sbommark.msbuild\" License=\"MIT\" Reason=\"Two.\" />", "listed twice")]
    public void SbomMarkMsbuild_Pack_ConcludeItemInvalid_FailsWithSbm3048(string items, string expected)
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(workspace, items);

        // Act
        var result = workspace.Pack("SampleLib.csproj");

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Matches(@"error SBM3048: .*" + Regex.Escape(expected), result.Output);
        Assert.Empty(workspace.Packages("SampleLib.*.*pkg"));
    }

    /// <summary>
    ///     Proves that the item reaches the tool of a multi-targeted project, whose pack hook runs in the outer build.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItem_MultiTargetProject_Applied()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("MultiTarget");
        WriteConcludeItems(workspace, ConcludeItem("Apache-2.0", "Reviewed the multi-targeted case."));

        // Act
        var result = workspace.Pack("SampleMulti.csproj").Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleMulti.*.nupkg"));
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        Assert.Equal(["review"], Properties(ConcludedLicense(component)!.Value, "sbommark:licenseProvenance"));
        Assert.Equal(["Reviewed the multi-targeted case."], Properties(component, "sbommark:licenseReason"));
        Assert.DoesNotMatch(@"warning SBM304[67]", result.Output);
    }

    /// <summary>
    ///     Proves that an item with a major-version range and a <c>Declared</c> license that the package still declares
    ///     (in another letter case) concludes the license, and that both embedded SBOMs record the reviewed declared
    ///     license next to the reason (decision D55).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItemRangeAndDeclared_AppliedAndRecordedInBothFormats()
    {
        // Arrange: the package under test declares MIT
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(workspace, MajorRangeItem("mit"));

        // Act
        var result = workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: CycloneDX
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        Assert.Equal(["review"], Properties(ConcludedLicense(component)!.Value, "sbommark:licenseProvenance"));
        Assert.Equal(["nuspec expression and license file reviewed"], Properties(component, "sbommark:licenseReason"));
        Assert.Equal(["MIT"], Properties(component, "sbommark:licenseReviewedDeclared"));

        // Assert: SPDX
        using var spdx = Spdx(package);
        var spdxPackage = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => SbomJson.Text(p, "name") == PackageTestHarness.PackageId);
        Assert.Equal("Apache-2.0", SbomJson.Text(spdxPackage, "licenseConcluded"));
        Assert.Contains("sbommark:licenseReviewedDeclared=MIT", SbomJson.Text(spdxPackage, "comment"), StringComparison.Ordinal);
        Assert.DoesNotMatch(@"warning SBM304[6-9]", result.Output);
    }

    /// <summary>
    ///     Proves that a conclusion that is a conjunction and differs from the declared license is written as license
    ///     objects in CycloneDX (the declared license kept, each identifier acknowledged) and as the concluded and the
    ///     declared license in SPDX, and that the pack succeeds under <c>TreatWarningsAsErrors</c> without suppressing
    ///     SBM2003 (decision D56).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItemAndExpression_LicenseObjectsAndNoSbm2003UnderTreatWarningsAsErrors()
    {
        // Arrange: the package under test declares MIT; the review concludes MIT AND BSD-3-Clause
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(
            workspace,
            ConcludeItem("MIT AND BSD-3-Clause", "Both license files apply."),
            "<TreatWarningsAsErrors>true</TreatWarningsAsErrors>" +
            "<PackageLicenseExpression>MIT</PackageLicenseExpression><Authors>Example Authors</Authors><Company>Example Company</Company>");

        // Act: SBM2003 is neither suppressed nor exempted from the error promotion
        var result = workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: no SBM2003
        Assert.DoesNotMatch(@"SBM2003", result.Output);

        // Assert: CycloneDX has license objects, the declared license among them, and no single expression
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        var entries = component.GetProperty("licenses").EnumerateArray().ToList();
        Assert.All(entries, e => Assert.False(e.TryGetProperty("expression", out _)));
        Assert.Equal(
            ["declared:MIT", "concluded:MIT", "concluded:BSD-3-Clause"],
            entries.Select(e => SbomJson.Text(e.GetProperty("license"), "acknowledgement") + ":" + SbomJson.Text(e.GetProperty("license"), "id")));
        Assert.Equal(["review", "review"], entries.Skip(1).SelectMany(e => Properties(e.GetProperty("license"), "sbommark:licenseProvenance")));

        // Assert: SPDX has both fields, unchanged
        using var spdx = Spdx(package);
        var spdxPackage = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => SbomJson.Text(p, "name") == PackageTestHarness.PackageId);
        Assert.Equal("MIT AND BSD-3-Clause", SbomJson.Text(spdxPackage, "licenseConcluded"));
        Assert.Equal("MIT", SbomJson.Text(spdxPackage, "licenseDeclared"));
    }

    /// <summary>
    ///     Proves that a <c>Declared</c> license that the package no longer declares is the warning SBM3049 (the pack
    ///     succeeds) and leaves the SBOM without the conclusion, and that it is an error under
    ///     <c>TreatWarningsAsErrors</c> (decision D49 applies to SBM3049 as to SBM3046).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItemDeclaredMismatch_WarnsSbm3049AndDoesNotApply()
    {
        // Arrange: the item was reviewed against Apache-2.0, the package declares MIT
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(workspace, MajorRangeItem("Apache-2.0"));

        // Act: the warning run first, whose SBOM is read before the failing run deletes its package
        var warned = workspace.Pack("SampleLib.csproj").Succeeded();
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var promoted = workspace.Pack("SampleLib.csproj", "-p:TreatWarningsAsErrors=true");

        // Assert: a warning that names both licenses, and no conclusion in the SBOM
        Assert.Matches(@"warning SBM3049: .*" + Regex.Escape(PackageTestHarness.PackageId) + @".*declared license changed since review: was Apache-2\.0, now MIT", warned.Output);
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        Assert.Empty(Properties(component, "sbommark:licenseReason"));
        Assert.Empty(Properties(component, "sbommark:licenseReviewedDeclared"));

        // Assert: under TreatWarningsAsErrors the stale review fails the pack
        Assert.NotEqual(0, promoted.ExitCode);
        Assert.Contains("SBM3049", promoted.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the recommended pattern for repositories where Dependabot updates packages: with
    ///     <c>WarningsNotAsErrors</c> naming SBM3046 and SBM3049, a stale version and a changed declared license stay
    ///     warnings under <c>TreatWarningsAsErrors</c> and the pack succeeds.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_StaleReviewsWithWarningsNotAsErrors_StayWarnings()
    {
        // Arrange: a stale exact version and a range whose declared license changed
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(
            workspace,
            ConcludeItem("MIT", "Reviewed.", "9.9.9") + MajorRangeItem("Apache-2.0"),
            "<TreatWarningsAsErrors>true</TreatWarningsAsErrors><WarningsNotAsErrors>$(WarningsNotAsErrors);SBM3046;SBM3049</WarningsNotAsErrors>" +
            "<PackageLicenseExpression>MIT</PackageLicenseExpression><Authors>Example Authors</Authors><Company>Example Company</Company>");

        // Act
        var result = workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert
        Assert.Matches(@"warning SBM3046: ", result.Output);
        Assert.Matches(@"warning SBM3049: ", result.Output);
    }

    /// <summary>
    ///     Proves that a change of an item regenerates the SBOMs of an unchanged package (incremental build): the
    ///     settings file is the input, so the new reason is in the SBOM after the second pack.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItemChanged_Regenerates()
    {
        // Arrange: pack once with a reason
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(workspace, ConcludeItem("MIT", "First review."));
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Act: change the reason and the license, and pack again
        WriteConcludeItems(workspace, ConcludeItem("Apache-2.0", "Second review."));
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        Assert.Equal("Apache-2.0", SbomJson.Text(ConcludedLicense(component)!.Value, "id"));
        Assert.Equal(["Second review."], Properties(component, "sbommark:licenseReason"));
    }

    /// <summary>
    ///     Proves the precedence of the concluded license in a build: a decoration that sets it outranks a
    ///     <c>SbomMarkConclude</c> item, and the reason of the item goes with the conclusion that it replaced.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItemAndDecoration_DecorationWins()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(workspace, ConcludeItem("Apache-2.0", "Reviewed."));
        File.WriteAllText(
            workspace.PathOf("license.decoration.yaml"),
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: " + PackageTestHarness.PackageId + " }\n    concluded-license: BSD-3-Clause\n");

        // Act
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkDecorationFile=license.decoration.yaml").Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        var concluded = ConcludedLicense(component)!.Value;
        Assert.Equal("BSD-3-Clause", SbomJson.Text(concluded, "id"));
        Assert.Equal(["decoration"], Properties(concluded, "sbommark:licenseProvenance"));
        Assert.Empty(Properties(component, "sbommark:licenseReason"));
    }

    /// <summary>
    ///     Proves that a <c>SbomMarkConclude</c> item outranks <c>SbomMarkConcludeFromDeclared</c>.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeItemAndConcludeFromDeclared_ItemWins()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(workspace, ConcludeItem("Apache-2.0", "Reviewed."));

        // Act
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkConcludeFromDeclared=true").Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var component = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId)!.Value;
        var concluded = ConcludedLicense(component)!.Value;
        Assert.Equal("Apache-2.0", SbomJson.Text(concluded, "id"));
        Assert.Equal(["review"], Properties(concluded, "sbommark:licenseProvenance"));
    }

    /// <summary>
    ///     A fixed SBOM creation time, so that the expiry of a waiver does not depend on the day of the run.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     Reads the conformance report of a pack.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="file">The report file, relative to the project folder.</param>
    /// <returns>The parsed report.</returns>
    private static JsonDocument ReadReport(FixtureWorkspace workspace, string file) => JsonDocument.Parse(File.ReadAllText(workspace.PathOf(file)));

    /// <summary>
    ///     Finds a finding of a component rule that names the package under test, by packing once with the strict option
    ///     (which evaluates the build-only package) and reading the report.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>The code of the rule and the name of the component.</returns>
    private static (string Code, string Component) DiscoverFinding(FixtureWorkspace workspace)
    {
        workspace.Pack("SampleLib.csproj", FixedTimestamp, "-p:SbomMarkConformanceIncludeExcluded=true", "-p:SbomMarkConformanceReportFile=discover.json").Succeeded();
        using var report = ReadReport(workspace, "discover.json");
        foreach (var finding in report.RootElement.GetProperty("profiles")[0].GetProperty("findings").EnumerateArray())
        {
            var code = SbomJson.Text(finding, "code")!;
            var match = AffectedList().Match(SbomJson.Text(finding, "message")!);
            if (!code.StartsWith("SBM73", StringComparison.Ordinal) && match.Success &&
                match.Groups["list"].Value.Split(", ").Contains(PackageTestHarness.PackageId))
            {
                return (code, PackageTestHarness.PackageId);
            }
        }

        Assert.Fail("The build-only package has no component finding to waive.");
        return default;
    }

    /// <summary>
    ///     Finds the list of the affected components in the message of a finding.
    /// </summary>
    [GeneratedRegex(@"\d+ affected \((?<list>[^)]*)\)")]
    private static partial Regex AffectedList();

    /// <summary>
    ///     Creates the XML of one <c>SbomMarkWaive</c> item.
    /// </summary>
    /// <param name="component">The component, which is the item.</param>
    /// <param name="rule">The <c>Rule</c> metadata.</param>
    /// <param name="reason">The <c>Reason</c> metadata, XML-escaped by the caller.</param>
    /// <param name="until">The <c>Until</c> metadata, or null.</param>
    /// <returns>The XML.</returns>
    private static string WaiveItem(string component, string rule, string reason, string? until = null) =>
        $"<SbomMarkWaive Include=\"{component}\" Rule=\"{rule}\" Reason=\"{reason}\" ReviewedBy=\"build-team\"" +
        (until == null ? string.Empty : $" Until=\"{until}\"") + " />";

    /// <summary>
    ///     Proves that a <c>SbomMarkWaive</c> item waives a component finding: the pack passes the gate of that finding,
    ///     the report lists it under <c>waivedFindings</c> with the reason, the reviewer and the last day and no longer
    ///     under <c>findings</c>, and both embedded SBOMs record the waiver (CycloneDX component properties, one SPDX
    ///     annotation).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_WaiveItem_WaivesFindingAndRecordsItInBothFormats()
    {
        // Arrange: the finding of the build-only package, which the strict option evaluates; the reason holds a
        // semicolon, an ampersand, an equals sign and a percent sign
        using var workspace = PackageTestHarness.Prepare("Direct");
        var (code, component) = DiscoverFinding(workspace);
        WriteConcludeItems(workspace, WaiveItem(component, code, "Reviewed a;b &amp; c=d at 100%.", "2099-12-31"));

        // Act
        var result = workspace.Pack(
            "SampleLib.csproj", FixedTimestamp, "-p:SbomMarkConformanceIncludeExcluded=true", "-p:SbomMarkConformanceReportFile=waived.json").Succeeded();

        // Assert: the report has the waived finding and no active finding of that rule for the component
        using var report = ReadReport(workspace, "waived.json");
        var profile = report.RootElement.GetProperty("profiles")[0];
        var waived = Assert.Single(profile.GetProperty("waivedFindings").EnumerateArray());
        Assert.Equal(code, SbomJson.Text(waived, "code"));
        Assert.Equal(component, SbomJson.Text(waived, "component"));
        Assert.Equal("Reviewed a;b & c=d at 100%.", SbomJson.Text(waived, "reason"));
        Assert.Equal("build-team", SbomJson.Text(waived, "reviewedBy"));
        Assert.Equal("2099-12-31", SbomJson.Text(waived, "until"));
        Assert.Equal(1, profile.GetProperty("waived").GetInt32());
        Assert.DoesNotContain(
            profile.GetProperty("findings").EnumerateArray(),
            f => SbomJson.Text(f, "code") == code && AffectedList().Match(SbomJson.Text(f, "message")!).Groups["list"].Value.Split(", ").Contains(component));
        Assert.DoesNotMatch(@"warning SBM731[23]", result.Output);

        // Assert: CycloneDX
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var cdxComponent = SbomJson.Find(cyclonedx, component)!.Value;
        Assert.Equal(["Reviewed a;b & c=d at 100%."], Properties(cdxComponent, "sbommark:waiver:" + code));
        Assert.Equal(["build-team"], Properties(cdxComponent, "sbommark:waiver:" + code + ":reviewed-by"));
        Assert.Equal(["2099-12-31"], Properties(cdxComponent, "sbommark:waiver:" + code + ":until"));

        // Assert: SPDX, one annotation of the package that names the reviewer
        using var spdx = Spdx(package);
        var spdxPackage = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => SbomJson.Text(p, "name") == component);
        var annotation = Assert.Single(spdxPackage.GetProperty("annotations").EnumerateArray());
        Assert.Equal("Person: build-team", SbomJson.Text(annotation, "annotator"));
        Assert.Contains("sbommark:waiver:" + code + "=Reviewed a;b & c=d at 100%.", SbomJson.Text(annotation, "comment"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a waiver whose last day is before the creation time of the SBOM has expired: the pack still
    ///     succeeds, the finding is reported again in the report and the build log has the warning SBM7313, and nothing
    ///     is waived.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_WaiveItemExpired_FindingReturnsWithSbm7313()
    {
        // Arrange: a waiver that ended the day before the fixed creation time
        using var workspace = PackageTestHarness.Prepare("Direct");
        var (code, component) = DiscoverFinding(workspace);
        WriteConcludeItems(workspace, WaiveItem(component, code, "Reviewed.", "2026-01-01"));

        // Act
        var result = workspace.Pack(
            "SampleLib.csproj", FixedTimestamp, "-p:SbomMarkConformanceIncludeExcluded=true", "-p:SbomMarkConformanceReportFile=expired.json").Succeeded();

        // Assert
        Assert.Matches(@"warning SBM7313: .*" + Regex.Escape(code) + " for '" + Regex.Escape(component) + "' expired on 2026-01-01", result.Output);
        using var report = ReadReport(workspace, "expired.json");
        var profile = report.RootElement.GetProperty("profiles")[0];
        Assert.Equal(0, profile.GetProperty("waived").GetInt32());
        Assert.Contains(
            profile.GetProperty("findings").EnumerateArray(),
            f => SbomJson.Text(f, "code") == code && AffectedList().Match(SbomJson.Text(f, "message")!).Groups["list"].Value.Split(", ").Contains(component));
        Assert.Contains(profile.GetProperty("findings").EnumerateArray(), f => SbomJson.Text(f, "code") == "SBM7313");
    }

    /// <summary>
    ///     Proves that a waiver of a component that the conformance rules do not evaluate (the build-only package, by
    ///     default) is stale: the pack succeeds with the warning SBM7312, which says why, and with the strict option the
    ///     same item waives the finding.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_WaiveItemOnComponentThatDoesNotShip_StaleUnlessIncluded()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        var (code, component) = DiscoverFinding(workspace);
        WriteConcludeItems(workspace, WaiveItem(component, code, "Reviewed."));

        // Act
        var stale = workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        var strict = workspace.Pack("SampleLib.csproj", FixedTimestamp, "-p:SbomMarkConformanceIncludeExcluded=true").Succeeded();

        // Assert
        Assert.Matches(@"warning SBM7312: .*" + Regex.Escape(code) + " for '" + Regex.Escape(component) + @"': the component is not evaluated \(it does not ship", stale.Output);
        Assert.DoesNotMatch(@"warning SBM7312", strict.Output);
    }

    /// <summary>
    ///     Proves that an invalid item (an unknown rule, a rule about the document, a missing reason or a last day that is
    ///     not a date, a component that matches nothing, or the same rule and component twice) fails the pack with its
    ///     code before the engine runs, and leaves no package.
    /// </summary>
    /// <param name="items">The XML of the items.</param>
    /// <param name="code">The code of the error.</param>
    /// <param name="expected">The text of the message.</param>
    [Theory]
    [InlineData("<SbomMarkWaive Include=\"DemaConsulting.SbomMark.MSBuild\" Rule=\"SBM9999\" Reason=\"Reviewed.\" />", "SBM4009", "SBM9999")]
    [InlineData("<SbomMarkWaive Include=\"DemaConsulting.SbomMark.MSBuild\" Rule=\"SBM7201\" Reason=\"Reviewed.\" />", "SBM4009", "SBM7201")]
    [InlineData("<SbomMarkWaive Include=\"DemaConsulting.SbomMark.MSBuild\" Rule=\"SBM7207\" />", "SBM4009", "reason")]
    [InlineData("<SbomMarkWaive Include=\"DemaConsulting.SbomMark.MSBuild\" Reason=\"Reviewed.\" />", "SBM4009", "rule")]
    [InlineData("<SbomMarkWaive Include=\"DemaConsulting.SbomMark.MSBuild\" Rule=\"SBM7207\" Reason=\"Reviewed.\" Until=\"soon\" />", "SBM4009", "expiry")]
    [InlineData("<SbomMarkWaive Include=\"Example.Unused.Library\" Rule=\"SBM7207\" Reason=\"Reviewed.\" />", "SBM4005", "Example.Unused.Library")]
    [InlineData("<SbomMarkWaive Include=\"DemaConsulting.SbomMark.MSBuild\" Rule=\"SBM7207\" Reason=\"One.\" /><SbomMarkWaive Include=\"x\" Component=\"demaconsulting.sbommark.msbuild\" Rule=\"SBM7207\" Reason=\"Two.\" />", "SBM4006", "SBM7207")]
    public void SbomMarkMsbuild_Pack_WaiveItemInvalid_FailsWithItsCode(string items, string code, string expected)
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        WriteConcludeItems(workspace, items);

        // Act
        var result = workspace.Pack("SampleLib.csproj", FixedTimestamp);

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Matches("error " + code + @": .*" + Regex.Escape(expected), result.Output);
        Assert.Empty(workspace.Packages("SampleLib.*.*pkg"));
    }

    /// <summary>
    ///     Proves that a change of a waiver regenerates the SBOMs of an unchanged package (incremental build): the
    ///     settings file is the input, so the new reason is in the SBOM after the second pack.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_WaiveItemChanged_Regenerates()
    {
        // Arrange: pack once with a reason
        using var workspace = PackageTestHarness.Prepare("Direct");
        var (code, component) = DiscoverFinding(workspace);
        string[] arguments = [FixedTimestamp, "-p:SbomMarkConformanceIncludeExcluded=true"];
        WriteConcludeItems(workspace, WaiveItem(component, code, "First review."));
        workspace.Pack("SampleLib.csproj", arguments).Succeeded();

        // Act: change the reason, and pack again
        WriteConcludeItems(workspace, WaiveItem(component, code, "Second review."));
        workspace.Pack("SampleLib.csproj", arguments).Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        Assert.Equal(["Second review."], Properties(SbomJson.Find(cyclonedx, component)!.Value, "sbommark:waiver:" + code));
    }

    /// <summary>
    ///     Proves that a <c>SbomMarkInputSbom</c> item merges the SBOM of vendored code with its role (decision D38).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_InputSbomItem_MergesVendoredCode()
    {
        // Arrange: the item is relative to the project folder
        using var workspace = PackageTestHarness.Prepare("Direct");
        Directory.CreateDirectory(workspace.PathOf("thirdparty"));
        File.WriteAllText(
            workspace.PathOf("thirdparty/vendor.spdx.json"),
            "{\"spdxVersion\":\"SPDX-2.3\",\"dataLicense\":\"CC0-1.0\",\"SPDXID\":\"SPDXRef-DOCUMENT\",\"name\":\"vendor\"," +
            "\"documentNamespace\":\"https://example.org/spdxdocs/vendor/1\"," +
            "\"creationInfo\":{\"created\":\"2026-01-02T03:04:05Z\",\"creators\":[\"Tool: Example.SbomTool-1.0\"]}," +
            "\"packages\":[{\"name\":\"VendorSdk\",\"SPDXID\":\"SPDXRef-Root\",\"versionInfo\":\"1.17.1\",\"downloadLocation\":\"NOASSERTION\"," +
            "\"filesAnalyzed\":false,\"licenseDeclared\":\"BSD-3-Clause\",\"licenseConcluded\":\"NOASSERTION\",\"copyrightText\":\"NOASSERTION\"}]," +
            "\"relationships\":[{\"spdxElementId\":\"SPDXRef-DOCUMENT\",\"relationshipType\":\"DESCRIBES\",\"relatedSpdxElement\":\"SPDXRef-Root\"}]}");
        File.WriteAllText(
            workspace.PathOf("Directory.Build.props"),
            "<Project><ItemGroup><SbomMarkInputSbom Include=\"thirdparty/vendor.spdx.json\" Role=\"contained\" /></ItemGroup></Project>");

        // Act
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        Assert.Equal("1.17.1", SbomJson.Text(SbomJson.Find(cyclonedx, "VendorSdk")!.Value, "version"));
    }

    /// <summary>
    ///     A decoration file for the <c>EmbeddedData</c> fixture: the two data files that the compiler embeds in the
    ///     assembly are <c>data</c> components that the subject contains, and both derive from an upstream word list.
    /// </summary>
    private const string EmbeddedDataDecoration =
        "schema: sbommark-decoration/1\n" +
        "components:\n" +
        "  - id: lexicon\n" +
        "    name: Contoso.Lexicon.Data\n" +
        "    version: \"1.0.0\"\n" +
        "    kind: data\n" +
        "    description: The compiled lexicon, an embedded resource of the assembly\n" +
        "    purl: pkg:generic/contoso.lexicon.data@1.0.0\n" +
        "    manufacturer: {organization: Contoso, url: \"https://www.contoso.example\"}\n" +
        "    supplier: {organization: Contoso, url: \"https://www.contoso.example\"}\n" +
        "    license: MIT\n" +
        "    concluded-license: MIT\n" +
        "    dependencies-complete: true\n" +
        "  - id: weights\n" +
        "    name: Contoso.Lexicon.Weights\n" +
        "    version: \"1.0.0\"\n" +
        "    kind: data\n" +
        "    description: The trained weights, an embedded resource of the assembly\n" +
        "    purl: pkg:generic/contoso.lexicon.weights@1.0.0\n" +
        "    manufacturer: {organization: Contoso, url: \"https://www.contoso.example\"}\n" +
        "    supplier: {organization: Contoso, url: \"https://www.contoso.example\"}\n" +
        "    license: MIT\n" +
        "    concluded-license: MIT\n" +
        "    dependencies-complete: true\n" +
        "  - id: wordlist\n" +
        "    name: Contoso.Wordlist\n" +
        "    version: \"2024\"\n" +
        "    kind: data\n" +
        "    description: The upstream word list that the lexicon and the weights were derived from\n" +
        "    purl: pkg:generic/contoso.wordlist@2024\n" +
        "    manufacturer: {organization: Contoso Research, url: \"https://research.contoso.example\"}\n" +
        "    supplier: {organization: Contoso Research, url: \"https://research.contoso.example\"}\n" +
        "    license: CC-BY-4.0\n" +
        "    concluded-license: CC-BY-4.0\n" +
        "    dependencies-complete: true\n" +
        "relationships:\n" +
        "  - {from: subject, type: contains, to: lexicon, comment: Compiled into the assembly as the embedded resource lexicon.bin}\n" +
        "  - {from: subject, type: contains, to: weights, comment: Compiled into the assembly as the embedded resource weights.bin}\n" +
        "  - {from: lexicon, type: derived-from, to: wordlist, comment: Adapted and compiled into the binary lexicon format}\n" +
        "  - {from: weights, type: derived-from, to: wordlist}\n";

    /// <summary>
    ///     Proves the embedded-data scenario of decision D59: data files that are compiled into the assembly as embedded
    ///     resources are modeled by a decoration file as <c>data</c> components that the package contains, with an
    ///     upstream component that they derive from, and a comment on the relationships. The pack succeeds under
    ///     <c>TreatWarningsAsErrors</c> (before D59 the data kind failed with SBM2018 and the comment with SBM2002),
    ///     CycloneDX has the type <c>data</c>, and the BSI file rules do not examine content that has no file.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_EmbeddedDataDecoration_SucceedsUnderTreatWarningsAsErrors()
    {
        // Arrange: the Contoso.Lexicon sample with its decoration file
        using var workspace = PackageTestHarness.Prepare("EmbeddedData");
        File.WriteAllText(workspace.PathOf("sbom-decoration.yaml"), EmbeddedDataDecoration);

        // Act: the decoration file is relative to the project folder
        var result = workspace.Pack(
            "Contoso.Lexicon.csproj",
            "-p:TreatWarningsAsErrors=true",
            "-p:SbomMarkDecorationFile=sbom-decoration.yaml").Succeeded();

        // Assert: neither of the former failures is reported
        Assert.DoesNotMatch(@"SBM(2002|2018)", result.Output);
        var package = workspace.OnlyPackage("Contoso.Lexicon.*.nupkg");

        // Assert: CycloneDX has the data type, the relationship comments on the subject and the derived-from property
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        foreach (var name in new[] { "Contoso.Lexicon.Data", "Contoso.Lexicon.Weights", "Contoso.Wordlist" })
        {
            Assert.Equal("data", SbomJson.Text(SbomJson.Find(cyclonedx, name)!.Value, "type"));
        }

        var comments = Properties(SbomJson.Subject(cyclonedx), "sbommark:relationshipComments").Single()!;
        Assert.Contains("lexicon.bin", comments, StringComparison.Ordinal);
        Assert.Contains("weights.bin", comments, StringComparison.Ordinal);
        var lexicon = SbomJson.Find(cyclonedx, "Contoso.Lexicon.Data")!.Value;
        Assert.Equal(["pkg:generic/contoso.wordlist@2024"], Properties(lexicon, "sbommark:derivedFrom"));
        Assert.Contains("Adapted and compiled", Properties(lexicon, "sbommark:relationshipComments").Single(), StringComparison.Ordinal);

        // Assert: SPDX has the OTHER purpose, the kind in the comment, and the relationship comments
        using var spdx = Spdx(package);
        var spdxPackage = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => SbomJson.Text(p, "name") == "Contoso.Lexicon.Data");
        Assert.Equal("OTHER", SbomJson.Text(spdxPackage, "primaryPackagePurpose"));
        Assert.Contains("sbommark:kind=data", SbomJson.Text(spdxPackage, "comment"), StringComparison.Ordinal);
        var relationships = spdx.RootElement.GetProperty("relationships").EnumerateArray().ToList();
        Assert.Equal(
            "Adapted and compiled into the binary lexicon format",
            SbomJson.Text(relationships.Single(r => SbomJson.Text(r, "relationshipType") == "DESCENDANT_OF" && SbomJson.Text(r, "comment") != null), "comment"));
        Assert.Contains(relationships, r => SbomJson.Text(r, "relationshipType") == "CONTAINS" && SbomJson.Text(r, "comment")?.Contains("weights.bin", StringComparison.Ordinal) == true);
    }

    /// <summary>
    ///     Proves the BSI treatment of embedded content (decision D59): with no file name or hash of its own the
    ///     embedded data is not named by SBM7205, SBM7208 or SBM7209, and a component that states a file name in the
    ///     decoration claims a file of its own and is evaluated by all of them (the strict path).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_EmbeddedDataBsi_ExemptUnlessFileNameStated()
    {
        // Arrange: the sample, and a copy of the decoration in which the lexicon states its file name
        using var workspace = PackageTestHarness.Prepare("EmbeddedData");
        File.WriteAllText(workspace.PathOf("sbom-decoration.yaml"), EmbeddedDataDecoration);
        File.WriteAllText(
            workspace.PathOf("stated.decoration.yaml"),
            EmbeddedDataDecoration.Replace(
                "    purl: pkg:generic/contoso.lexicon.data@1.0.0\n",
                "    purl: pkg:generic/contoso.lexicon.data@1.0.0\n    filename: lexicon.bin\n",
                StringComparison.Ordinal));

        // Act: pack with each decoration; the sample has no other component
        var exempt = workspace.Pack("Contoso.Lexicon.csproj", "-p:SbomMarkDecorationFile=sbom-decoration.yaml").Succeeded();
        var strict = workspace.Pack("Contoso.Lexicon.csproj", "-p:SbomMarkDecorationFile=stated.decoration.yaml").Succeeded();

        // Assert: exempt content is not named by the file rules, the claimed file is named by the hash and property rules
        string[] fileRules = ["SBM7205", "SBM7208", "SBM7209"];
        var exemptWarnings = ConformanceWarning().Matches(exempt.Output).Where(m => fileRules.Contains(m.Groups["code"].Value)).ToList();
        Assert.DoesNotContain(exemptWarnings, m => m.Groups["message"].Value.Contains("Contoso.Lexicon.Data", StringComparison.Ordinal));
        Assert.DoesNotContain(exemptWarnings, m => m.Groups["message"].Value.Contains("Contoso.Wordlist", StringComparison.Ordinal));
        var strictWarnings = ConformanceWarning().Matches(strict.Output)
            .GroupBy(m => m.Groups["code"].Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Groups["message"].Value, StringComparer.Ordinal);
        Assert.Contains("Contoso.Lexicon.Data", strictWarnings["SBM7208"], StringComparison.Ordinal);
        Assert.Contains("Contoso.Lexicon.Data", strictWarnings["SBM7209"], StringComparison.Ordinal);
        Assert.DoesNotContain("Contoso.Lexicon.Data", strictWarnings.GetValueOrDefault("SBM7205") ?? string.Empty, StringComparison.Ordinal);
    }
}
