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

using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the small units of the Generation subsystem: <c>NuGetVersion</c>, <c>ContentSniffer</c>,
///     <c>PayloadReader</c>, <c>AssetsFile</c>, <c>PackageMetadataResolver</c> and <c>LicenseResolver</c>.
/// </summary>
public class GenerationUnitTests
{
    /// <summary>
    ///     Proves that versions normalize to NuGet's form: three parts, a fourth only when it is not zero, no build
    ///     metadata.
    /// </summary>
    /// <param name="text">The version text.</param>
    /// <param name="expected">The normalized version.</param>
    [Theory]
    [InlineData("1.0", "1.0.0")]
    [InlineData("1.2.3.0", "1.2.3")]
    [InlineData("1.2.3.4", "1.2.3.4")]
    [InlineData("1.0.0+abc", "1.0.0")]
    [InlineData("1.0.0-Beta.1", "1.0.0-Beta.1")]
    [InlineData("not a version", "not a version")]
    public void NuGetVersion_Normalize_GivesNuGetForm(string text, string expected) =>
        Assert.Equal(expected, NuGetVersion.Normalize(text));

    /// <summary>
    ///     Proves the version range rules: lower bound, exact, bounded and exclusive forms.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="version">The version.</param>
    /// <param name="expected">Whether the version is in the range.</param>
    [Theory]
    [InlineData("1.0.0", "1.0.0", true)]
    [InlineData("1.0.0", "0.9.0", false)]
    [InlineData("[1.0.0]", "1.0.1", false)]
    [InlineData("[1.0.0, 2.0.0)", "2.0.0", false)]
    [InlineData("[1.0.0, 2.0.0)", "1.9.9", true)]
    [InlineData("(1.0.0, )", "1.0.0", false)]
    [InlineData("1.0.0-beta", "1.0.0", true)]
    [InlineData("1.0.*", "0.1.0", true)]
    public void NuGetVersion_Satisfies_FollowsRangeRules(string range, string version, bool expected)
    {
        Assert.True(NuGetVersion.TryParse(version, out var parsed));
        Assert.Equal(expected, NuGetVersion.Satisfies(range, parsed));
    }

    /// <summary>
    ///     Proves that a stable version is greater than its pre-release and that numeric labels compare numerically.
    /// </summary>
    [Fact]
    public void NuGetVersion_CompareTo_PrereleaseBeforeStable()
    {
        Assert.True(NuGetVersion.TryParse("1.0.0-beta.2", out var beta2));
        Assert.True(NuGetVersion.TryParse("1.0.0-beta.10", out var beta10));
        Assert.True(NuGetVersion.TryParse("1.0.0", out var stable));
        Assert.True(beta2.CompareTo(beta10) < 0);
        Assert.True(beta10.CompareTo(stable) < 0);
    }

    /// <summary>
    ///     Proves that the magic numbers classify executables and archives, and the extension refines the structure.
    /// </summary>
    [Fact]
    public void ContentSniffer_Sniff_MagicNumbers_ClassifyByContent()
    {
        // Act
        var pe = Sniff("a.dll", [0x4D, 0x5A, 0, 0]);
        var elf = Sniff("libx.so", [0x7F, 0x45, 0x4C, 0x46]);
        var script = Sniff("run", [0x23, 0x21, 0x2F]);
        var zip = Sniff("x.zip", [0x50, 0x4B, 3, 4]);
        var nupkg = Sniff("x.nupkg", [0x50, 0x4B, 3, 4]);
        var java = Sniff("X.class", [0xCA, 0xFE, 0xBA, 0xBE]);
        var text = Sniff("README.md", [0x23, 0x20]);

        // Assert
        Assert.True(pe.IsBinary);
        Assert.True(elf.IsBinary);
        Assert.True(script.Executable && !script.IsBinary);
        Assert.True(zip.Archive && !zip.Structured);
        Assert.True(nupkg.Archive && nupkg.Structured);
        Assert.False(java.Executable);
        Assert.False(text.Executable);
        Assert.Equal(FileKind.Documentation, text.Kind);
    }

    /// <summary>
    ///     Proves that the payload reader applies the exclusion list, hashes the files and reads the nuspec.
    /// </summary>
    [Fact]
    public void PayloadReader_Read_Package_ExcludesPartsHashesAndReadsNuspec()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, _) = GenerationScenarios.DeclaredDependencies(fixture);

        // Act
        var diagnostics = new DiagnosticList();
        var payload = PayloadReader.Read(package, diagnostics);

        // Assert: the library and the nuspec are the payload; the nuspec yields the identity
        Assert.Equal(["Fixture.Lib.nuspec", "lib/net10.0/Fixture.Lib.dll"], payload.Entries.Select(e => e.Path).OrderBy(p => p, StringComparer.Ordinal));
        Assert.Equal("Fixture.Lib", payload.Nuspec?.Id);
        Assert.Equal(["Declared.Pkg"], payload.Nuspec!.Dependencies.Select(d => d.Id));
        Assert.All(payload.Entries, e => Assert.Equal(3, e.Hashes.Count));
        Assert.True(diagnostics.IsEmpty);
    }

    /// <summary>
    ///     Proves that a package with only its nuspec is reported as an empty payload (SBM3008).
    /// </summary>
    [Fact]
    public void PayloadReader_Read_OnlyNuspec_WarnsEmptyPayload()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = fixture.WriteNupkg("empty.nupkg", PackageFixture.Nuspec("Empty", "1.0.0"), new Dictionary<string, byte[]>(), "Empty.nuspec");

        // Act
        var diagnostics = new DiagnosticList();
        PayloadReader.Read(package, diagnostics);

        // Assert
        Assert.Equal(["SBM3008"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Proves that the assets file reader reads libraries, targets, direct dependencies and package folders, and
    ///     finds targets by long and short framework names.
    /// </summary>
    [Fact]
    public void AssetsFile_Read_Version3_ReadsGraphAndFindsTargets()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (_, path) = GenerationScenarios.ToolBundlingProjectReferences(fixture);

        // Act
        var diagnostics = new DiagnosticList();
        var file = AssetsFile.Read(path, diagnostics);

        // Assert
        Assert.NotNull(file);
        Assert.True(diagnostics.IsEmpty);
        Assert.Equal(3, file.Version);
        Assert.Equal("DemaConsulting.Fixture.Tool", file.ProjectName);
        Assert.Equal(new[] { "Microsoft.SourceLink.GitHub", "Polyfill", "SonarAnalyzer.CSharp" }, file.DirectPackages("net10.0").OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(["Fixture.Core"], file.DirectProjects("net10.0"));
        var target = file.FindTarget("net10.0", null);
        Assert.NotNull(target);
        Assert.True(target.Single(e => e.Name == "Fixture.Core").IsProject);
        Assert.True(target.Single(e => e.Name == "Polyfill").CompilesContent);
        Assert.Null(file.FindTarget("net8.0", null));
        Assert.Equal("netstandard2.0", AssetsFile.NormalizeFramework(".NETStandard,Version=v2.0"));
        Assert.Equal("net8.0", AssetsFile.NormalizeFramework(".NETCoreApp,Version=v8.0"));
        Assert.Equal("net48", AssetsFile.NormalizeFramework(".NETFramework,Version=v4.8"));
    }

    /// <summary>
    ///     Proves that a missing, malformed or unsupported assets file is reported with SBM3001.
    /// </summary>
    [Fact]
    public void AssetsFile_Read_MissingMalformedOrUnsupported_ReportsSbm3001()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var malformed = Path.Combine(fixture.Root, "bad.json");
        File.WriteAllText(malformed, "{ not json");
        var unsupported = Path.Combine(fixture.Root, "v2.json");
        File.WriteAllText(unsupported, "{\"version\": 2, \"targets\": {}}");

        // Act / Assert
        foreach (var path in new[] { Path.Combine(fixture.Root, "none.json"), malformed, unsupported })
        {
            var diagnostics = new DiagnosticList();
            Assert.Null(AssetsFile.Read(path, diagnostics));
            Assert.Equal(["SBM3001"], diagnostics.ToList().Select(d => d.Code));
        }
    }

    /// <summary>
    ///     Proves that the package metadata resolver finds a package in the folders, reads its source, and derives
    ///     the distribution URL and file name; a missing package resolves to null.
    /// </summary>
    [Fact]
    public void PackageMetadataResolver_Resolve_CachedPackage_ReadsNuspecAndSource()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Some.Pkg", "1.2.3", "<authors>Someone</authors>", source: "https://feed.example.org/index.json");
        var library = new AssetsLibrary("Some.Pkg", "1.2.3", false, null, "some.pkg/1.2.3", []);

        // Act
        var found = PackageMetadataResolver.Resolve([fixture.Packages], library);
        var missing = PackageMetadataResolver.Resolve([fixture.Packages], library with { Path = "other/1.0.0" });

        // Assert
        Assert.NotNull(found);
        Assert.Equal("Someone", found.Nuspec?.Authors);
        Assert.False(found.IsNuGetOrg);
        Assert.Null(missing);
        Assert.Equal("some.pkg.1.2.3.nupkg", PackageMetadataResolver.PackageFileName("Some.Pkg", "1.2.3"));
        Assert.Equal("https://api.nuget.org/v3-flatcontainer/some.pkg/1.2.3/some.pkg.1.2.3.nupkg", PackageMetadataResolver.DistributionUrl("Some.Pkg", "1.2.3"));
    }

    /// <summary>
    ///     Proves that a license file path that leaves the package folder is not read.
    /// </summary>
    [Fact]
    public void PackageMetadataResolver_ReadFileText_PathOutsideFolder_ReturnsNull()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Some.Pkg", "1.0.0", string.Empty);
        File.WriteAllText(Path.Combine(fixture.Packages, "secret.txt"), "secret");
        var directory = Path.Combine(fixture.Packages, "some.pkg", "1.0.0");

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(directory, "../../secret.txt"));
    }

    /// <summary>
    ///     Proves the license rules: an expression is declared, a licenses.nuget.org URL is declared, an unknown URL
    ///     is unresolved, an invalid expression is reported and none gives a warning.
    /// </summary>
    [Fact]
    public void LicenseResolver_Resolve_Rules_DeclaredConcludedAndUnresolved()
    {
        // Arrange
        var model = new SbomModel();
        var diagnostics = new DiagnosticList();
        var resolver = new LicenseResolver(model, diagnostics);
        NuspecInfo Nuspec(string metadata)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(PackageFixture.Nuspec("X", "1.0.0", metadata)));
            return NuspecInfo.Parse(stream);
        }

        // Act
        var expression = resolver.Resolve(Nuspec("<license type=\"expression\">MIT OR Apache-2.0</license>"), "X", _ => null, false);
        var nugetUrl = resolver.Resolve(Nuspec("<licenseUrl>https://licenses.nuget.org/MIT</licenseUrl>"), "X", _ => null, false);
        var unknownUrl = resolver.Resolve(Nuspec("<licenseUrl>https://example.org/license</licenseUrl>"), "X", _ => null, false);
        var invalid = resolver.Resolve(Nuspec("<license type=\"expression\">NOT A LICENSE</license>"), "X", _ => null, false);
        var none = resolver.Resolve(Nuspec(string.Empty), "X", _ => null, false);

        // Assert
        Assert.Equal("MIT OR Apache-2.0", expression.Declared.ToString());
        Assert.Equal("MIT", nugetUrl.Declared.ToString());
        Assert.Null(nugetUrl.Provenance);
        Assert.Equal(LicenseValue.NoAssertion, unknownUrl.Declared);
        Assert.Equal(LicenseValue.NoAssertion, invalid.Declared);
        Assert.Equal(LicenseValue.NoAssertion, none.Declared);
        Assert.Equal(["SBM1104", "SBM3004"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Proves that the license reference id depends on the text: another text gives another id.
    /// </summary>
    [Fact]
    public void LicenseResolver_LicenseRefId_DependsOnText()
    {
        // Act
        var one = LicenseResolver.LicenseRefId("A.B", "text one");
        var two = LicenseResolver.LicenseRefId("A.B", "text two");

        // Assert
        Assert.NotEqual(one, two);
        Assert.StartsWith("LicenseRef-sbommark-A.B-", one, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Classifies a file by magic bytes.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <param name="head">The first bytes.</param>
    /// <returns>The classification.</returns>
    private static ContentClass Sniff(string name, byte[] head) => ContentSniffer.Sniff(name, head, head.Length);
}
