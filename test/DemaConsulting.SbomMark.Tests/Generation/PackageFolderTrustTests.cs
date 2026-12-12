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
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <c>PackageFolderTrust</c>, the trust boundary of the package folders: the <c>packageFolders</c> of
///     a <c>project.assets.json</c> are restore output that can be tampered with, so only a package folder of the NuGet
///     configuration of the build is read.
/// </summary>
public class PackageFolderTrustTests
{
    /// <summary>
    ///     Gets the canonical form of a folder, which is the spelling that the trust boundary uses (on macOS the temporary
    ///     folder is below a link, <c>/var</c>, to <c>/private/var</c>).
    /// </summary>
    /// <param name="path">The folder.</param>
    /// <returns>The canonical path.</returns>
    private static string Canonical(string path) => PathIdentity.Canonicalize(path)!;

    /// <summary>
    ///     Proves that a folder of the assets file that is a trusted folder is selected, whatever its spelling: a
    ///     trailing separator and a relative segment, and that the trusted spelling is used.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Select_TrustedFolder_SelectedWhateverTheSpelling()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var trusted = PackageFolderTrust.TrustedFolders([fixture.Packages + Path.DirectorySeparatorChar]);
        var diagnostics = new DiagnosticList();

        // Act
        var selected = PackageFolderTrust.Select(
            [fixture.Packages + Path.DirectorySeparatorChar, Path.Join(fixture.Packages, "..", "packages")],
            trusted,
            false,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            diagnostics);

        // Assert: both spellings are the trusted folder, and nothing is reported
        Assert.Equal(2, selected.Count);
        Assert.All(selected, folder => Assert.Equal(Canonical(fixture.Packages), folder));
        Assert.Empty(diagnostics.ToList());
    }

    /// <summary>
    ///     Proves that a folder that only the assets file names is skipped and reported once with SBM3021, and that a
    ///     folder below or above a trusted one is not trusted.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Select_UntrustedFolders_SkippedAndReportedOnce()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var trusted = PackageFolderTrust.TrustedFolders([fixture.Packages]);
        var outside = Path.Join(fixture.Root, "elsewhere");
        var diagnostics = new DiagnosticList();
        var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Act: select twice (two target frameworks), with a folder inside and the parent of the trusted folder
        var first = PackageFolderTrust.Select([outside, Path.Join(fixture.Packages, "inside"), fixture.Root], trusted, false, reported, diagnostics);
        var second = PackageFolderTrust.Select([outside], trusted, false, reported, diagnostics);

        // Assert: nothing is selected, and each folder is reported once as a warning that names it
        Assert.Empty(first);
        Assert.Empty(second);
        var warning = Assert.Single(diagnostics.ToList(), d => d.Code == "SBM3021");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("3 occurrence(s)", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a value of <c>packageFolders</c> that is not a usable path is not read and is reported with
    ///     SBM3021 like any other untrusted folder.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Select_InvalidPathValue_SkippedAndReported()
    {
        // Arrange
        var diagnostics = new DiagnosticList();

        // Act: a value with an embedded null character, and a blank value
        var selected = PackageFolderTrust.Select(["bad\0folder", "  "], PackageFolderTrust.TrustedFolders([]), false, [], diagnostics);

        // Assert: only the invalid, non-blank value is reported
        Assert.Empty(selected);
        var warning = Assert.Single(diagnostics.ToList(), d => d.Code == "SBM3021");
        Assert.Contains("1 occurrence(s)", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that where letter case matters (everywhere but Windows) a folder that differs from a trusted one only
    ///     by case is not trusted, is reported separately from its case variant, and that a relative package path
    ///     cannot reach the case-variant sibling of the package folder.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Select_CaseVariantFolder_NotTrustedWhereCaseMatters()
    {
        // Arrange
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows file systems ignore letter case.");
        }

        using var fixture = new PackageFixture();
        var trusted = PackageFolderTrust.TrustedFolders([fixture.Packages]);
        var variant = Path.Join(fixture.Root, "Packages");
        var diagnostics = new DiagnosticList();
        var reported = new HashSet<string>(PackageFolderTrust.PathComparer);

        // Act
        var selected = PackageFolderTrust.Select([variant, fixture.Packages, variant.ToUpperInvariant()], trusted, false, reported, diagnostics);

        // Assert: only the exact folder is selected, and the two variants are two reports
        Assert.Equal([Canonical(fixture.Packages)], selected);
        Assert.Contains("2 occurrence(s)", Assert.Single(diagnostics.ToList(), d => d.Code == "SBM3021").Message, StringComparison.Ordinal);
        Assert.Null(PackageMetadataResolver.ConfinedPath(fixture.Packages, "../Packages/pkg/1.0.0"));
    }

    /// <summary>
    ///     Proves that the opt-in trusts the folders of the assets file as they are, without a diagnostic.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Select_TrustAssets_SelectsEveryFolder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var diagnostics = new DiagnosticList();

        // Act
        var selected = PackageFolderTrust.Select([fixture.Packages, fixture.Root], PackageFolderTrust.TrustedFolders([]), true, [], diagnostics);

        // Assert
        Assert.Equal([Canonical(fixture.Packages), Canonical(fixture.Root)], selected);
        Assert.Empty(diagnostics.ToList());
    }

    /// <summary>
    ///     Proves that the trusted folders come from the caller, the <c>NUGET_PACKAGES</c> variable and the default
    ///     global packages folder, without duplicates or blank entries.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_TrustedFolders_ConfiguredEnvironmentAndDefault()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var folders = PackageFolderTrust.TrustedFolders([fixture.Packages, fixture.Packages + Path.DirectorySeparatorChar, " ", string.Empty]);

        // Assert: the configured folder once, and the default global folder of the user profile
        Assert.Single(folders, f => string.Equals(f, Canonical(fixture.Packages), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith(Path.Join(".nuget", "packages"), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Proves that a package folder that only the assets file names is not read: the package is not found
    ///     (SBM3003), the folder is reported (SBM3021), and nothing of it enters the SBOM.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Generate_FolderOnlyInAssetsFile_NotReadAndReported()
    {
        // Arrange: the assets file names the fixture package folder, which the build did not configure
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = Timestamp,
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: one warning names the folder, the packages are unresolved, and their license was not read
        var untrusted = Assert.Single(result.Diagnostics, d => d.Code == "SBM3021");
        Assert.Equal(SbomSeverity.Warning, untrusted.Severity);
        Assert.Contains(fixture.Packages, untrusted.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3003");
        var declared = Find(ModelOf(result), "Declared.Pkg");
        Assert.NotEqual("Apache-2.0", declared.DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that the same inputs are read when the package folder is one of the NuGet configuration of the
    ///     build: no SBM3021, the packages are found and their metadata is read.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Generate_ConfiguredFolder_ReadWithoutWarning()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = Timestamp,
            PackageFolders = [fixture.Packages + Path.DirectorySeparatorChar],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3021" or "SBM3003");
        Assert.Equal("Apache-2.0", Find(ModelOf(result), "Declared.Pkg").DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that a folder of the NuGet configuration cannot be replaced by an assets file that names another
    ///     folder with a crafted package: only the configured folder is read, and the crafted package of the
    ///     assets-only folder is neither read nor trusted.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Generate_AssetsNameDecoyFolder_DecoyNotRead()
    {
        // Arrange: the configured folder holds no package, and the assets file names a decoy folder that holds them
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var configured = Path.Join(fixture.Root, "configured");
        Directory.CreateDirectory(configured);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = Timestamp,
            PackageFolders = [configured],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: the decoy is refused, the packages are not found in the configured folder
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3021" && d.Message.Contains(fixture.Packages, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3003");
        Assert.NotEqual("Apache-2.0", Find(ModelOf(result), "Declared.Pkg").DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that the explicit option trusts the package folders of the assets file: they are read without a
    ///     warning.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Generate_TrustAssetsOption_ReadWithoutWarning()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = Timestamp,
            TrustAssetsPackageFolders = true,
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3021" or "SBM3003");
        Assert.Equal("Apache-2.0", Find(ModelOf(result), "Declared.Pkg").DeclaredLicense.ToString());
    }
}
