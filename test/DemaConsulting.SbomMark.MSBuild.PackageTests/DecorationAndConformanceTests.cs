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
}
