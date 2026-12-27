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
///     Unit tests of the <c>DependencyClassifier</c> class.
/// </summary>
public class DependencyClassifierTests
{
    /// <summary>
    ///     Proves that a package file name in the assets file that escapes the package folder is not opened: a file
    ///     outside the folder with the same bytes as a payload file does not attribute that payload file to the package.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_FileNameEscapesPackageFolder_NotAttributed()
    {
        // Arrange: the payload DLL is byte-identical to a file outside the package cache that the assets file names
        // through a traversal, and the package folder itself holds no such file
        using var fixture = new PackageFixture();
        File.WriteAllBytes(Path.Join(fixture.Root, "outside.dll"), PackageFixture.Binary("outside"));
        fixture.AddCachedPackage("Evil.Pkg", "1.0.0", "<authors>Evil</authors><license type=\"expression\">MIT</license>");
        var assets = fixture.Assets("Fixture.Evil")
            .Package("Evil.Pkg", "1.0.0", ["../../../outside.dll"], direct: true, suppress: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.evil.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Evil", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/outside.dll"] = PackageFixture.Binary("outside") },
            "Fixture.Evil.nuspec");

        // Act
        var result = SbomGenerator.Generate(GenerationScenarios.Options(package, assets));
        var model = GenerationScenarios.ModelOf(result);

        // Assert: the payload file stays with the subject, is reported as unattributed, and the package is build-only
        var evil = GenerationScenarios.Find(model, "Evil.Pkg");
        Assert.False(GenerationScenarios.ContainsFile(model, evil, "lib/net10.0/outside.dll"));
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3016");
        Assert.Equal([DependencyScope.Development], GenerationScenarios.Scopes(model, evil));
    }

    /// <summary>
    ///     Proves that without an exclusion the packages that the SDK adds are recorded as before: the default output of
    ///     a package does not change.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_NoExclusion_RecordsImplicitPackages()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.PackOnlyProject(fixture, platformsAlsoNeededByTool: false);

        // Act
        var result = SbomGenerator.Generate(ExclusionOptions(fixture, package, assets));

        // Assert
        var names = ComponentNames(result);
        Assert.Contains("NETStandard.Library", names);
        Assert.Contains("Microsoft.NETCore.Platforms", names);
        Assert.Contains("Fixture.BuildTool", names);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3013" or "SBM3052");
    }

    /// <summary>
    ///     Proves that excluding the implicit packages leaves out the packages that the SDK adds and what only they
    ///     bring, keeps the package that the project references itself, and names what was left out in SBM3013.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_ExcludeImplicitPackages_LeavesOutTheImplicitClosure()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.PackOnlyProject(fixture, platformsAlsoNeededByTool: false);
        var options = ExclusionOptions(fixture, package, assets, excludeImplicit: true);

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: both packages of the issue are gone and named; the explicit build tool stays; no warning
        var names = ComponentNames(result);
        Assert.DoesNotContain("NETStandard.Library", names);
        Assert.DoesNotContain("Microsoft.NETCore.Platforms", names);
        Assert.Contains("Fixture.BuildTool", names);
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == "SBM3013");
        Assert.Contains("NETStandard.Library", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("Microsoft.NETCore.Platforms", diagnostic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3052");
    }

    /// <summary>
    ///     Proves the closure rule: a package that the implicit packages bring but that a reference of the project also
    ///     brings stays, and a package that the project references itself stays even when the SDK adds it too.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_ExcludeImplicitPackages_PackageAlsoReachedByAnExplicitReference_Stays()
    {
        // Arrange: the build tool also depends on Microsoft.NETCore.Platforms
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.PackOnlyProject(fixture, platformsAlsoNeededByTool: true);

        // Act
        var result = SbomGenerator.Generate(ExclusionOptions(fixture, package, assets, excludeImplicit: true));

        // Assert: only what the implicit package alone brings is left out
        var names = ComponentNames(result);
        Assert.DoesNotContain("NETStandard.Library", names);
        Assert.Contains("Microsoft.NETCore.Platforms", names);
        Assert.Contains("Fixture.BuildTool", names);
    }

    /// <summary>
    ///     Proves that an implicit package that the project also references explicitly is not left out.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_ExcludeImplicitPackages_ReferencedExplicitlyToo_Stays()
    {
        // Arrange: both frameworks list the package as a reference of the project, but only the first one says that the SDK
        // added it (the mark is removed from the last framework of the file by hand)
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Shared.Library", "1.0.0", "<authors>Shared</authors><license type=\"expression\">MIT</license>");
        var assets = fixture.Assets("Fixture.Native", "net10.0", "net8.0")
            .Package("Shared.Library", "1.0.0", direct: true, autoReferenced: true)
            .Write();
        var text = File.ReadAllText(assets);
        const string mark = ",\"autoReferenced\":true";
        var last = text.LastIndexOf(mark, StringComparison.Ordinal);
        Assert.True(last > text.IndexOf(mark, StringComparison.Ordinal));
        File.WriteAllText(assets, text.Remove(last, mark.Length));
        var package = fixture.WriteNupkg(
            "fixture.native.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Native", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]>(),
            "Fixture.Native.nuspec");

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0", "net8.0"] }],
            Timestamp = GenerationScenarios.Timestamp,
            ExcludeImplicitPackages = true,
        });

        // Assert
        Assert.Contains("Shared.Library", ComponentNames(result));
    }

    /// <summary>
    ///     Proves that the named packages are left out of the SBOM when they do not ship, that the names are compared
    ///     without regard to case, that a name that matches no package is ignored, and that nothing else changes.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_ExcludedPackages_LeavesNamedBuildOnlyPackagesOut()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.PackOnlyProject(fixture, platformsAlsoNeededByTool: false);
        var options = ExclusionOptions(fixture, package, assets, "netstandard.library", "Microsoft.NetCore.Platforms", "No.Such.Package");

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert
        var names = ComponentNames(result);
        Assert.DoesNotContain("NETStandard.Library", names);
        Assert.DoesNotContain("Microsoft.NETCore.Platforms", names);
        Assert.Contains("Fixture.BuildTool", names);
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == "SBM3013");
        Assert.DoesNotContain("No.Such.Package", diagnostic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3052");
    }

    /// <summary>
    ///     Proves that a named package that ships is kept and reported with SBM3052, so that shipped content never
    ///     vanishes from the SBOM, while a named build-only package of the same run is still left out.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_ExcludedPackageThatShips_KeptWithSbm3052()
    {
        // Arrange: the nuspec declares Declared.Pkg, which brings Declared.Transitive; Analyzer.Pkg is build-only
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = GenerationScenarios.Timestamp,
            ExcludedPackages = ["Declared.Pkg", "declared.transitive", "Analyzer.Pkg"],
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert
        var names = ComponentNames(result);
        Assert.Contains("Declared.Pkg", names);
        Assert.Contains("Declared.Transitive", names);
        Assert.DoesNotContain("Analyzer.Pkg", names);
        var warning = Assert.Single(result.Diagnostics, d => d.Code == "SBM3052");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Declared.Pkg", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Declared.Transitive", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Analyzer.Pkg", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Analyzer.Pkg", Assert.Single(result.Diagnostics, d => d.Code == "SBM3013").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a package that the nuspec declares is never left out by the implicit-package option, even when
    ///     the SDK added it.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_ExcludeImplicitPackages_PackageThatShips_Stays()
    {
        // Arrange: the nuspec declares NETStandard.Library, which the SDK added too
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("NETStandard.Library", "2.0.3", "<authors>Microsoft</authors><license type=\"expression\">MIT</license>");
        var assets = fixture.Assets("Fixture.Native", "netstandard2.0")
            .Package("NETStandard.Library", "2.0.3", direct: true, autoReferenced: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.native.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Native", "1.0.0", "<authors>DEMA Consulting</authors>", new Dictionary<string, string> { ["NETStandard.Library"] = "2.0.3" }),
            new Dictionary<string, byte[]>(),
            "Fixture.Native.nuspec");

        // Act
        var result = SbomGenerator.Generate(ExclusionOptions(fixture, package, assets, excludeImplicit: true));

        // Assert: it ships, so it stays, and the automatic skip stays silent
        Assert.Contains("NETStandard.Library", ComponentNames(result));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3013" or "SBM3052");
    }

    /// <summary>
    ///     Creates the options of a package with the exclusions of a test.
    /// </summary>
    /// <param name="fixture">The fixture that holds the package folder.</param>
    /// <param name="package">The package path.</param>
    /// <param name="assets">The assets file path.</param>
    /// <param name="excluded">The ids of <see cref="SbomGenerationOptions.ExcludedPackages"/>.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions ExclusionOptions(PackageFixture fixture, string package, string assets, params string[] excluded) =>
        ExclusionOptions(fixture, package, assets, false, excluded);

    /// <summary>
    ///     Creates the options of a package with the exclusions of a test.
    /// </summary>
    /// <param name="fixture">The fixture that holds the package folder.</param>
    /// <param name="package">The package path.</param>
    /// <param name="assets">The assets file path.</param>
    /// <param name="excludeImplicit">The value of <see cref="SbomGenerationOptions.ExcludeImplicitPackages"/>.</param>
    /// <param name="excluded">The ids of <see cref="SbomGenerationOptions.ExcludedPackages"/>.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions ExclusionOptions(
        PackageFixture fixture,
        string package,
        string assets,
        bool excludeImplicit,
        params string[] excluded) =>
        new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["netstandard2.0"] }],
            Timestamp = GenerationScenarios.Timestamp,
            ExcludedPackages = excluded,
            ExcludeImplicitPackages = excludeImplicit,
        };

    /// <summary>
    ///     Lists the names of the components of a result.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The component names.</returns>
    private static HashSet<string> ComponentNames(SbomGenerationResult result) =>
        [.. GenerationScenarios.ModelOf(result).Components.Values.Select(c => c.Name)];
}
