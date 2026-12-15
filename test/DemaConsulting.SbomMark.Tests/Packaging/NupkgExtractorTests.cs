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
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Packaging;

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     Unit tests of <see cref="NupkgExtractor"/>, reached through <see cref="NupkgSbom"/>, against real packages.
/// </summary>
public class NupkgExtractorTests
{
    /// <summary>
    ///     Proves that both SBOMs are written, named after the package, and carry the SHA-512 of the package as the
    ///     hash of the subject.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_BothFormats_SidecarsCarryPackageSha512()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var output = Path.Join(fixture.Folder, "sidecars", "nested");
        var packageName = Path.GetFileNameWithoutExtension(fixture.Package);

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        // Assert: the files exist under the documented names, and each subject has the package hash
        Assert.Equal(
            [packageName + ".cdx.json", packageName + ".spdx.json"],
            Directory.GetFiles(output).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));
        foreach (var name in new[] { ".cdx.json", ".spdx.json" })
        {
            var document = SbomDocument.Load(Path.Join(output, packageName + name));
            Assert.Equal(fixture.PackageSha512(), document.Model.Subject!.Hashes[HashAlgorithmId.Sha512]);
        }
    }

    /// <summary>
    ///     Proves that extraction only reads the package: its bytes are the same afterwards.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_Package_BytesUnchanged()
    {
        // Arrange: the package bytes before extraction
        using var fixture = new VerifyFixture();
        var before = File.ReadAllBytes(fixture.Package);

        // Act
        NupkgSbom.Extract(fixture.Package, Path.Join(fixture.Folder, "unchanged-out"), [SbomFormat.CycloneDx]);

        // Assert
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Proves that the extracted CycloneDX document is a revision of the embedded one: the serial number stays and
    ///     the version is 2, while the SPDX document gets a new namespace.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_Sidecars_AreRevisionsOfEmbeddedSboms()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var output = Path.Join(fixture.Folder, "out");
        var packageName = Path.GetFileNameWithoutExtension(fixture.Package);

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        // Assert: CycloneDX keeps the serial number and increments the version
        using var embedded = JsonDocument.Parse(fixture.ReadText(NupkgEmbedder.CycloneDxPath));
        using var extracted = JsonDocument.Parse(File.ReadAllText(Path.Join(output, packageName + ".cdx.json")));
        Assert.Equal(embedded.RootElement.GetProperty("serialNumber").GetString(), extracted.RootElement.GetProperty("serialNumber").GetString());
        Assert.Equal(1, embedded.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(2, extracted.RootElement.GetProperty("version").GetInt32());

        // Assert: SPDX gets another namespace
        using var embeddedSpdx = JsonDocument.Parse(fixture.ReadText(NupkgEmbedder.SpdxPath));
        using var extractedSpdx = JsonDocument.Parse(File.ReadAllText(Path.Join(output, packageName + ".spdx.json")));
        Assert.NotEqual(
            embeddedSpdx.RootElement.GetProperty("documentNamespace").GetString(),
            extractedSpdx.RootElement.GetProperty("documentNamespace").GetString());
    }

    /// <summary>
    ///     Proves that an extraction does not write into the package: its bytes are the same before and after, also
    ///     when a requested format is missing.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_BothFormatsTwice_PackageBytesUnchanged()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var before = File.ReadAllBytes(fixture.Package);

        // Act: extract both formats, and extract again into another folder
        NupkgSbom.Extract(fixture.Package, Path.Join(fixture.Folder, "first"), [SbomFormat.CycloneDx, SbomFormat.Spdx]);
        NupkgSbom.Extract(fixture.Package, Path.Join(fixture.Folder, "second"), [SbomFormat.Spdx]);

        // Assert
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Proves that a signed package is extracted from, and that the hash is that of the signed bytes.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_SignedPackage_HashIsOfSignedBytes()
    {
        // Arrange: the signature entry changes the bytes of the package after the SBOMs were embedded
        using var fixture = new VerifyFixture();
        var unsigned = fixture.PackageSha512();
        fixture.MarkSigned();
        var output = Path.Join(fixture.Folder, "signed");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx]);

        // Assert
        var document = SbomDocument.Load(Path.Join(output, Path.GetFileNameWithoutExtension(fixture.Package) + ".cdx.json"));
        Assert.Equal(fixture.PackageSha512(), document.Model.Subject!.Hashes[HashAlgorithmId.Sha512]);
        Assert.NotEqual(unsigned, document.Model.Subject.Hashes[HashAlgorithmId.Sha512]);
    }

    /// <summary>
    ///     Proves that extracting the same package twice gives the same bytes.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_Twice_IdenticalBytes()
    {
        using var fixture = new VerifyFixture();
        var first = Path.Join(fixture.Folder, "first");
        var second = Path.Join(fixture.Folder, "second");

        NupkgSbom.Extract(fixture.Package, first, [SbomFormat.CycloneDx, SbomFormat.Spdx]);
        NupkgSbom.Extract(fixture.Package, second, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        foreach (var file in Directory.GetFiles(first))
        {
            Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(Path.Join(second, Path.GetFileName(file))));
        }
    }

    /// <summary>
    ///     Proves that a requested format that the package does not embed is SBM6001 and that nothing is written.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_FormatNotEmbedded_ErrorSbm6001WritesNothing()
    {
        // Arrange: a package that embeds CycloneDX only
        using var fixture = new EmbedFixture();
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Formats = [SbomFormat.CycloneDx] });
        var output = Path.Join(fixture.Folder, "none");

        // Act
        var exception = Assert.Throws<SbomException>(() =>
            NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx]));

        // Assert
        Assert.Equal("SBM6001", exception.Diagnostics[0].Code);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Proves that a package without any SBOM, a missing package and bad arguments are rejected.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_BadInput_Rejected()
    {
        using var fixture = new EmbedFixture();
        var output = Path.Join(fixture.Folder, "bad");

        Assert.Equal("SBM6001", Assert.Throws<SbomException>(() => NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx])).Diagnostics[0].Code);
        Assert.Equal("SBM3007", Assert.Throws<SbomException>(() => NupkgSbom.Extract(Path.Join(fixture.Folder, "missing.nupkg"), output, [SbomFormat.Spdx])).Diagnostics[0].Code);
        Assert.Throws<ArgumentException>(() => NupkgSbom.Extract(fixture.Package, output, []));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Extract(fixture.Package, " ", [SbomFormat.Spdx]));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(null!, output, [SbomFormat.Spdx]));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(fixture.Package, null!, [SbomFormat.Spdx]));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(fixture.Package, output, null!));
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Proves that a format value that is not defined is rejected as out of range, not reported as a missing SBOM,
    ///     and that nothing is written.
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_UndefinedFormat_RejectedWritesNothing()
    {
        // Arrange: a package that embeds both formats, so that only the undefined value can be at fault
        using var fixture = new EmbedFixture();
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());
        var output = Path.Join(fixture.Folder, "undefined");

        // Act and assert: the undefined value alone, and mixed with a defined one
        Assert.Throws<ArgumentOutOfRangeException>(() => NupkgSbom.Extract(fixture.Package, output, [(SbomFormat)99]));
        Assert.Throws<ArgumentOutOfRangeException>(() => NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx, (SbomFormat)(-1)]));
        Assert.False(Directory.Exists(output));
    }
}
