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

using DemaConsulting.SbomMark.Tests.Packaging;

namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Unit tests of the <see cref="NupkgSbom"/> class, the public facade of the Packaging subsystem: it checks its
///     arguments and hands each call to the unit that does the work. The behavior behind each method is tested by the
///     tests of the Packaging units.
/// </summary>
public class NupkgSbomTests
{
    /// <summary>
    ///     Proves that the facade embeds the SBOMs of a package and that the embedded SBOM is read back as a document
    ///     of the same component; a package without an embedded SBOM reads as null.
    /// </summary>
    [Fact]
    public void NupkgSbom_EmbedAndReadEmbedded_EmbeddedDocument_ReadBack()
    {
        // Arrange: a package without an embedded SBOM
        using var fixture = new EmbedFixture();
        Assert.Null(NupkgSbom.ReadEmbedded(fixture.Package));

        // Act: embed both formats and read the embedded document
        var diagnostics = NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());
        var embedded = NupkgSbom.ReadEmbedded(fixture.Package);

        // Assert: nothing needed a warning, and the document describes the same subject
        Assert.DoesNotContain(diagnostics, d => d.Severity == SbomSeverity.Error);
        Assert.NotNull(embedded);
        Assert.NotNull(fixture.Document.Subject);
        Assert.Equal(fixture.Document.Subject.Name, embedded.Subject?.Name);
    }

    /// <summary>
    ///     Proves that the facade verifies a package against its embedded SBOMs and against a document that the caller
    ///     supplies, and that a changed payload is reported through both forms.
    /// </summary>
    [Fact]
    public void NupkgSbom_Verify_EmbeddedAndSuppliedDocument_ReportsNoFindingsThenTamper()
    {
        // Arrange: a package that embeds its SBOMs
        using var fixture = new VerifyFixture();

        // Act and assert: a consistent package has no findings in either form
        Assert.Empty(NupkgSbom.Verify(fixture.Package));
        Assert.Empty(NupkgSbom.Verify(fixture.Package, fixture.Document));

        // Act and assert: a changed payload file is reported by both forms
        fixture.Replace(fixture.SomePayloadFile, [1, 2, 3, 4]);
        Assert.Contains(NupkgSbom.Verify(fixture.Package), d => d.Code == "SBM6002");
        Assert.Contains(NupkgSbom.Verify(fixture.Package, fixture.Document), d => d.Code == "SBM6002");
    }

    /// <summary>
    ///     Proves that the facade extracts the embedded SBOMs of a package as one file per requested format into a
    ///     folder that it creates.
    /// </summary>
    [Fact]
    public void NupkgSbom_Extract_BothFormats_WritesOneFilePerFormat()
    {
        // Arrange: a package that embeds its SBOMs, and an output folder that does not exist
        using var fixture = new VerifyFixture();
        var output = Path.Join(fixture.Folder, "sidecars");

        // Act: extract both formats
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        // Assert: one file of each format was written
        var names = Directory.GetFiles(output).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(2, names.Length);
        Assert.EndsWith(".cdx.json", names[0], StringComparison.Ordinal);
        Assert.EndsWith(".spdx.json", names[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the facade passes a namespace base to the extraction: the SPDX file is written under it.
    /// </summary>
    [Fact]
    public void NupkgSbom_Extract_NamespaceBase_WritesSpdxUnderBase()
    {
        // Arrange: a package that embeds its SBOMs under the default base
        using var fixture = new VerifyFixture();
        var output = Path.Join(fixture.Folder, "based");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "https://example.com/facade" });

        // Assert: the one SPDX file has its namespace under the base
        var file = Assert.Single(Directory.GetFiles(output));
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
        Assert.StartsWith(
            "https://example.com/facade/",
            json.RootElement.GetProperty("documentNamespace").GetString(),
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that default extraction options keep the namespace base of the embedded document: the files have the
    ///     same bytes as those of the overload without options.
    /// </summary>
    [Fact]
    public void NupkgSbom_Extract_DefaultOptions_SameBytesAsWithoutOptions()
    {
        // Arrange: a package that embeds its SBOMs under a base, and default options
        using var fixture = new VerifyFixture("https://example.com/embedded");
        var plain = Path.Join(fixture.Folder, "plain");
        var defaults = Path.Join(fixture.Folder, "defaults");
        var options = new SbomExtractOptions();

        // Act
        NupkgSbom.Extract(fixture.Package, plain, [SbomFormat.CycloneDx, SbomFormat.Spdx]);
        NupkgSbom.Extract(fixture.Package, defaults, [SbomFormat.CycloneDx, SbomFormat.Spdx], options);

        // Assert: no base is set by default, and both files are the same as without options
        Assert.Null(options.NamespaceBase);
        var name = Path.GetFileNameWithoutExtension(fixture.Package);
        Assert.Equal(File.ReadAllBytes(Path.Join(plain, name + ".cdx.json")), File.ReadAllBytes(Path.Join(defaults, name + ".cdx.json")));
        Assert.Equal(File.ReadAllBytes(Path.Join(plain, name + ".spdx.json")), File.ReadAllBytes(Path.Join(defaults, name + ".spdx.json")));
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(defaults, name + ".spdx.json")));
        Assert.StartsWith(
            "https://example.com/embedded/",
            json.RootElement.GetProperty("documentNamespace").GetString(),
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that every method of the facade rejects a null argument with an <see cref="ArgumentNullException"/>,
    ///     and an empty path with an <see cref="ArgumentException"/>, before it touches the package.
    /// </summary>
    [Fact]
    public void NupkgSbom_Methods_NullAndEmptyArguments_Rejected()
    {
        // Arrange: a document and a package path that is never opened
        using var fixture = new EmbedFixture();
        var document = fixture.Document;
        const string missing = "missing.nupkg";

        // Act and assert: null arguments
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Embed(null!, document, new SbomEmbedOptions()));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Embed(missing, null!, new SbomEmbedOptions()));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Embed(missing, document, null!));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.ReadEmbedded(null!));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Verify(null!));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Verify(null!, document));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Verify(missing, null!));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(null!, "out", [SbomFormat.Spdx]));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(missing, null!, [SbomFormat.Spdx]));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(missing, "out", null!));
        var based = new SbomExtractOptions { NamespaceBase = "https://example.com/sbom" };
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(null!, "out", [SbomFormat.Spdx], based));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(missing, null!, [SbomFormat.Spdx], based));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(missing, "out", null!, based));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Extract(missing, "out", [SbomFormat.Spdx], null!));

        // Act and assert: empty paths
        Assert.Throws<ArgumentException>(() => NupkgSbom.ReadEmbedded(" "));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Verify(" "));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Embed(" ", document, new SbomEmbedOptions()));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Extract(" ", "out", [SbomFormat.Spdx]));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Extract(" ", "out", [SbomFormat.Spdx], new SbomExtractOptions()));
    }
}
