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
using System.Text.Json.Nodes;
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
    ///     Proves that the SPDX sidecar of a package that was generated under a namespace base gets its new namespace
    ///     under that base, in the form <c>{base}/{name}-{version}-{uuid}</c> (decision D72).
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar()
    {
        // Arrange: a package whose embedded SBOMs were generated under a namespace base
        const string namespaceBase = "https://example.com/sbom";
        using var fixture = new VerifyFixture(namespaceBase);
        var output = Path.Join(fixture.Folder, "based");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx]);

        // Assert: both namespaces are under the base, and they differ only in the UUID of the last segment
        var embedded = NamespaceOf(fixture.ReadText(NupkgEmbedder.SpdxPath));
        var extracted = NamespaceOf(File.ReadAllText(Path.Join(output, Path.GetFileNameWithoutExtension(fixture.Package) + ".spdx.json")));
        Assert.StartsWith(namespaceBase + "/Fixture.Lib-1.0.0-", embedded, StringComparison.Ordinal);
        Assert.StartsWith(namespaceBase + "/Fixture.Lib-1.0.0-", extracted, StringComparison.Ordinal);
        Assert.NotEqual(embedded, extracted);
    }

    /// <summary>
    ///     Proves that the SPDX sidecar of an embedded document whose namespace another tool wrote, or that SbomMark
    ///     wrote under the default base, is placed under the parent of the embedded namespace (decision D72).
    /// </summary>
    /// <param name="embeddedNamespace">The namespace of the embedded SPDX document.</param>
    /// <param name="expectedBase">The base that the namespace of the sidecar starts with.</param>
    [Theory]
    [InlineData("https://example.com/sbom/Fixture.Lib-1.0.0-7d3d1d6c-5a3c-5f8b-9a4e-0c1d2e3f4a5b", "https://example.com/sbom/")]
    [InlineData("https://example.com/spdx/Lib/1.0.0/0f6c5b0e-1a2b-4c3d-8e9f-a0b1c2d3e4f5", "https://example.com/spdx/Lib/1.0.0/")]
    [InlineData("https://example.com/a/doc/", "https://example.com/a/")]
    [InlineData("http://example.com/doc", "http://example.com/")]
    [InlineData("https://spdx.org/spdxdocs/X-1.0.0-7d3d1d6c-5a3c-5f8b-9a4e-0c1d2e3f4a5b", "https://spdx.org/spdxdocs/")]
    public void NupkgExtractor_Extract_ForeignNamespaceShapes_KeepParentBase(string embeddedNamespace, string expectedBase)
    {
        // Arrange: a package that embeds an SPDX document with the given namespace
        using var fixture = new EmbedFixture();
        EmbedSpdxWithNamespace(fixture, embeddedNamespace);
        var output = Path.Join(fixture.Folder, "foreign");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx]);

        // Assert: the new namespace is one segment below the expected base
        var extracted = NamespaceOf(File.ReadAllText(Path.Join(output, Path.GetFileNameWithoutExtension(fixture.Package) + ".spdx.json")));
        Assert.StartsWith(expectedBase, extracted, StringComparison.Ordinal);
        Assert.DoesNotContain('/', extracted[expectedBase.Length..]);
        Assert.NotEqual(embeddedNamespace, extracted);
    }

    /// <summary>
    ///     Proves that the base of a percent-encoded embedded namespace is kept exactly as written: the SPDX sidecar
    ///     namespace starts with the encoded base, and nothing is encoded again (decision D72).
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_PercentEncodedNamespace_KeepsBaseVerbatim()
    {
        // Arrange: a package that embeds an SPDX document whose namespace has a percent-encoded path segment
        using var fixture = new EmbedFixture();
        EmbedSpdxWithNamespace(fixture, "https://example.com/my%20sbom/Name-1.0-7d3d1d6c-5a3c-5f8b-9a4e-0c1d2e3f4a5b");
        var output = Path.Join(fixture.Folder, "encoded");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx]);

        // Assert: the encoded base is kept verbatim, with the new last segment below it, and not encoded twice
        var extracted = NamespaceOf(File.ReadAllText(Path.Join(output, Path.GetFileNameWithoutExtension(fixture.Package) + ".spdx.json")));
        Assert.StartsWith("https://example.com/my%20sbom/Fixture.Lib-1.0.0-", extracted, StringComparison.Ordinal);
        Assert.DoesNotContain("%25", extracted, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the SPDX sidecar of an embedded document whose namespace has no valid http or https base gets its
    ///     new namespace under the default base (decision D72).
    /// </summary>
    /// <param name="embeddedNamespace">The namespace of the embedded SPDX document.</param>
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://example.com/")]
    [InlineData("urn:uuid:0f6c5b0e-1a2b-4c3d-8e9f-a0b1c2d3e4f5")]
    [InlineData("ftp://example.com/sbom/doc")]
    [InlineData("https://example.com/a?x=1")]
    [InlineData("https://example.com/a#f")]
    public void NupkgExtractor_Extract_UnrecoverableNamespace_UsesDefaultBase(string embeddedNamespace)
    {
        // Arrange: a package that embeds an SPDX document with the given namespace
        using var fixture = new EmbedFixture();
        EmbedSpdxWithNamespace(fixture, embeddedNamespace);
        var output = Path.Join(fixture.Folder, "fallback");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx]);

        // Assert: the new namespace is one segment below the default base
        var extracted = NamespaceOf(File.ReadAllText(Path.Join(output, Path.GetFileNameWithoutExtension(fixture.Package) + ".spdx.json")));
        Assert.StartsWith(SbomIdentity.DefaultNamespaceBase + "/Fixture.Lib-1.0.0-", extracted, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a namespace base that the caller gives wins over the base of the embedded document for the SPDX
    ///     sidecar, and that it does not change the CycloneDX sidecar (decision D72).
    /// </summary>
    [Fact]
    public void NupkgExtractor_Extract_NamespaceBaseOption_OverridesEmbeddedBase()
    {
        // Arrange: a package whose SBOMs were generated under one base
        using var fixture = new VerifyFixture("https://example.com/embedded");
        var plain = Path.Join(fixture.Folder, "plain");
        var based = Path.Join(fixture.Folder, "based");
        var name = Path.GetFileNameWithoutExtension(fixture.Package);

        // Act: extract without a base and with another base (with a trailing slash and white space)
        NupkgSbom.Extract(fixture.Package, plain, [SbomFormat.CycloneDx, SbomFormat.Spdx]);
        NupkgSbom.Extract(fixture.Package, based, [SbomFormat.CycloneDx, SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = " https://example.com/release/ " });

        // Assert: the SPDX sidecar is under the caller's base, and the CycloneDX sidecar is the same as without it
        Assert.StartsWith(
            "https://example.com/release/Fixture.Lib-1.0.0-",
            NamespaceOf(File.ReadAllText(Path.Join(based, name + ".spdx.json"))),
            StringComparison.Ordinal);
        Assert.Equal(File.ReadAllBytes(Path.Join(plain, name + ".cdx.json")), File.ReadAllBytes(Path.Join(based, name + ".cdx.json")));
    }

    /// <summary>
    ///     Proves that a null, empty or blank namespace base means "not set": the SPDX sidecar keeps the base of the
    ///     embedded document and has the same bytes as an extraction without the argument.
    /// </summary>
    /// <param name="namespaceBase">The namespace base that means "not set".</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NupkgExtractor_Extract_BlankNamespaceBase_KeepsEmbeddedBase(string? namespaceBase)
    {
        // Arrange
        using var fixture = new VerifyFixture("https://example.com/embedded");
        var plain = Path.Join(fixture.Folder, "plain");
        var blank = Path.Join(fixture.Folder, "blank");
        var file = Path.GetFileNameWithoutExtension(fixture.Package) + ".spdx.json";

        // Act
        NupkgSbom.Extract(fixture.Package, plain, [SbomFormat.Spdx]);
        NupkgSbom.Extract(fixture.Package, blank, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = namespaceBase });

        // Assert
        Assert.StartsWith("https://example.com/embedded/", NamespaceOf(File.ReadAllText(Path.Join(blank, file))), StringComparison.Ordinal);
        Assert.Equal(File.ReadAllBytes(Path.Join(plain, file)), File.ReadAllBytes(Path.Join(blank, file)));
    }

    /// <summary>
    ///     Proves that an invalid namespace base is SBM3011 for any requested format, before the package is read, and
    ///     that nothing is written.
    /// </summary>
    /// <param name="namespaceBase">The invalid namespace base.</param>
    [Theory]
    [InlineData("ftp://example.com/sbom")]
    [InlineData("sbom/relative")]
    [InlineData("https://example.com/sbom?x=1")]
    [InlineData("https://example.com/sbom#f")]
    public void NupkgExtractor_Extract_InvalidNamespaceBase_ErrorSbm3011WritesNothing(string namespaceBase)
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var output = Path.Join(fixture.Folder, "invalid");
        var before = File.ReadAllBytes(fixture.Package);

        // Act: both formats, CycloneDX alone (which the base does not affect), and a package that does not exist
        var both = Assert.Throws<SbomException>(() =>
            NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = namespaceBase }));
        var cyclonedx = Assert.Throws<SbomException>(() =>
            NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx], new SbomExtractOptions { NamespaceBase = namespaceBase }));
        var missing = Assert.Throws<SbomException>(() =>
            NupkgSbom.Extract(Path.Join(fixture.Folder, "missing.nupkg"), output, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = namespaceBase }));

        // Assert: each is SBM3011, an error, and nothing was written or changed
        Assert.All(new[] { both, cyclonedx, missing }, e => Assert.Equal("SBM3011", e.Diagnostics[0].Code));
        Assert.Equal(SbomSeverity.Error, both.Diagnostics[0].Severity);
        Assert.False(Directory.Exists(output));
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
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

    /// <summary>
    ///     Reads the namespace of an SPDX document.
    /// </summary>
    /// <param name="json">The SPDX JSON text.</param>
    /// <returns>The value of <c>documentNamespace</c>.</returns>
    private static string NamespaceOf(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("documentNamespace").GetString()!;
    }

    /// <summary>
    ///     Embeds the SPDX document of a fixture with another namespace, the way that another tool may have written it.
    /// </summary>
    /// <param name="fixture">The fixture whose package has no embedded SBOM yet.</param>
    /// <param name="documentNamespace">The namespace to write into the embedded document.</param>
    private static void EmbedSpdxWithNamespace(EmbedFixture fixture, string documentNamespace)
    {
        // Write the document as SPDX and replace its namespace; the reader takes any namespace text
        using var buffer = new MemoryStream();
        fixture.Document.Save(buffer, SbomFormat.Spdx);
        var json = JsonNode.Parse(buffer.ToArray())!;
        json["documentNamespace"] = documentNamespace;

        // Add it under the path that the embedder owns
        EmbedFixture.AddEntry(fixture.Package, NupkgEmbedder.SpdxPath, json.ToJsonString());
    }
}
