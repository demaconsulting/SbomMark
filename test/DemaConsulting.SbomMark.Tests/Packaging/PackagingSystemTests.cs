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

using System.IO.Compression;
using DemaConsulting.SbomMark.Packaging;
using DemaConsulting.SbomMark.Tests.Generation;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     System tests of the embedding capability of SbomMarkCore: a package is generated, embedded into and read
///     back through the public API.
/// </summary>
public class PackagingSystemTests
{
    /// <summary>
    ///     Proves that embedding adds the SBOMs at the documented paths and leaves every other entry unchanged.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Embed_Nupkg_OtherEntriesUnchanged()
    {
        // Arrange: a generated package and its document
        using var fixture = new EmbedFixture();
        var before = EmbedFixture.Entries(fixture.Package);
        var compressedBefore = CompressedLengths(fixture.Package);

        // Act: embed both SBOMs and the notices
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });

        // Assert: the documented paths exist and the original entries are byte-identical
        var after = EmbedFixture.Entries(fixture.Package);
        Assert.Equal(
            [
                "_manifest/cyclonedx_1.6/manifest.cdx.json",
                "_manifest/spdx_2.3/manifest.spdx.json",
                "_manifest/notices/THIRD-PARTY-NOTICES.md",
            ],
            after.Skip(before.Count).Select(e => e.Name));
        foreach (var (name, content) in before)
        {
            Assert.Equal(content, after.Single(e => e.Name == name).Content);
        }

        // Assert: the untouched entries keep their compressed size, so they were copied and not recompressed
        var compressedAfter = CompressedLengths(fixture.Package);
        foreach (var (name, length) in compressedBefore)
        {
            Assert.Equal(length, compressedAfter[name]);
        }

        // Assert: the embedded SBOM loads again and describes the package
        using var stream = new MemoryStream(after.Single(e => e.Name == NupkgEmbedder.CycloneDxPath).Content);
        Assert.Equal(fixture.Document.Subject!.Purl, SbomDocument.Load(stream).Subject!.Purl);
    }

    /// <summary>
    ///     Proves that a failure while the package is rewritten leaves the original package intact.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Embed_FailureMidWrite_OriginalIntact()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var before = File.ReadAllBytes(fixture.Package);

        // Act: fail after the copy is written and before it replaces the package
        Assert.Throws<IOException>(() => NupkgEmbedder.Embed(
            fixture.Package,
            fixture.Document,
            new SbomEmbedOptions(),
            () => throw new IOException("write failed")));

        // Assert: the package is byte-identical and nothing is left next to it
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
        Assert.Equal([Path.GetFileName(fixture.Package)], Directory.GetFiles(fixture.Folder, "*.nupkg").Select(Path.GetFileName));
        Assert.Empty(Directory.GetFiles(fixture.Folder, "*.tmp"));
    }

    /// <summary>
    ///     Proves that an expected identity that differs from the nuspec gives SBM5003 and that the nuspec wins.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ExpectedIdentityDiffers_WarnsNuspecWins()
    {
        // Arrange: a legacy name and version that differ from the nuspec of the fixture package
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ExpectedName = "Legacy.Name",
            ExpectedVersion = "9.9.9",
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: one warning per differing value, naming both values, and the nuspec identity in the document
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == "SBM5003" && d.Severity == SbomSeverity.Warning));
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM5003" && d.Message.Contains("Legacy.Name") && d.Message.Contains("Fixture.Lib"));
        Assert.Equal("Fixture.Lib", result.Document.Subject!.Name);
        Assert.Equal("1.0.0", result.Document.Subject.Version);
    }

    /// <summary>
    ///     Proves that an expected identity that equals the nuspec gives no warning.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ExpectedIdentityMatches_NoWarning()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ExpectedName = "fixture.lib",
            ExpectedVersion = "1.0.0",
        };

        // Act and assert
        Assert.DoesNotContain(SbomGenerator.Generate(options).Diagnostics, d => d.Code == "SBM5003");
    }

    /// <summary>
    ///     Reads the compressed size of every entry of a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns>The compressed sizes by entry name.</returns>
    private static Dictionary<string, long> CompressedLengths(string package)
    {
        using var archive = ZipFile.OpenRead(package);
        return archive.Entries.ToDictionary(e => e.FullName, e => e.CompressedLength, StringComparer.Ordinal);
    }
}
