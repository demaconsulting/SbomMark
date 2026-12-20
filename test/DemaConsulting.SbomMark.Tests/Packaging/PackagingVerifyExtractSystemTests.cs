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

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     System tests of the verification and extraction capabilities of SbomMarkCore, through the public API only.
/// </summary>
public class PackagingVerifyExtractSystemTests
{
    /// <summary>
    ///     Proves that a changed file of a package is reported as a hash mismatch that names the file.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Verify_TamperedFile_ReportsHashMismatch()
    {
        // Arrange: a package that embeds its SBOMs, and then one of its files is changed
        using var fixture = new VerifyFixture();
        Assert.Empty(NupkgSbom.Verify(fixture.Package));
        var file = fixture.SomePayloadFile;
        fixture.Replace(file, [9, 9, 9]);

        // Act
        var findings = NupkgSbom.Verify(fixture.Package);

        // Assert
        var finding = Assert.Single(findings, f => f.Code == "SBM6002");
        Assert.Equal(SbomSeverity.Error, finding.Severity);
        Assert.Contains(file, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the sidecars of a signed package carry the SHA-512 of the signed package, as a revision of the
    ///     embedded SBOM.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Extract_SignedPackage_SidecarHasArtifactSha512()
    {
        // Arrange: the package is signed after the SBOMs were embedded
        using var fixture = new VerifyFixture();
        fixture.MarkSigned();
        var output = Path.Join(fixture.Folder, "release");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        // Assert: the CycloneDX file holds the hash of the signed package as the hash of the subject component
        var name = Path.GetFileNameWithoutExtension(fixture.Package);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Join(output, name + ".cdx.json")));
        var hashes = json.RootElement.GetProperty("metadata").GetProperty("component").GetProperty("hashes");
        var sha512 = hashes.EnumerateArray().Single(h => h.GetProperty("alg").GetString() == "SHA-512").GetProperty("content").GetString();
        Assert.Equal(fixture.PackageSha512(), sha512);

        // Assert: it is a revision of the embedded SBOM, and it still describes the package
        Assert.Equal(2, json.RootElement.GetProperty("version").GetInt32());
        Assert.Empty(NupkgSbom.Verify(fixture.Package, SbomDocument.Load(Path.Join(output, name + ".cdx.json"))));
        Assert.Empty(NupkgSbom.Verify(fixture.Package, SbomDocument.Load(Path.Join(output, name + ".spdx.json"))));
    }

    /// <summary>
    ///     Proves that the SPDX sidecar of a package that was generated under a namespace base is a new document under
    ///     that base, as the issue of the project address space requires (decision D72).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar()
    {
        // Arrange: a package whose SBOMs were generated under the namespace base of the project and embedded
        const string namespaceBase = "https://github.com/demaconsulting/FileScope/sbom";
        using var fixture = new VerifyFixture(namespaceBase);
        var output = Path.Join(fixture.Folder, "release");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx]);

        // Assert: the namespace of the sidecar is new, and under the same base as the embedded namespace
        var name = Path.GetFileNameWithoutExtension(fixture.Package);
        using var embedded = JsonDocument.Parse(fixture.ReadText("_manifest/spdx_2.3/manifest.spdx.json"));
        using var extracted = JsonDocument.Parse(File.ReadAllText(Path.Join(output, name + ".spdx.json")));
        var embeddedNamespace = embedded.RootElement.GetProperty("documentNamespace").GetString()!;
        var extractedNamespace = extracted.RootElement.GetProperty("documentNamespace").GetString()!;
        Assert.StartsWith(namespaceBase + "/Fixture.Lib-1.0.0-", embeddedNamespace, StringComparison.Ordinal);
        Assert.StartsWith(namespaceBase + "/Fixture.Lib-1.0.0-", extractedNamespace, StringComparison.Ordinal);
        Assert.NotEqual(embeddedNamespace, extractedNamespace);
    }

    /// <summary>
    ///     Proves that a caller can set the namespace base of the extracted SPDX document, for example to the address of
    ///     the release assets, and that an invalid base is rejected with SBM3011 without writing a file (decision D72).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Extract_NamespaceBaseOption_SetsBaseOrRejectsInvalid()
    {
        // Arrange: a package whose SBOMs were generated under the namespace base of the project and embedded
        using var fixture = new VerifyFixture("https://github.com/demaconsulting/FileScope/sbom");
        var output = Path.Join(fixture.Folder, "release");
        var rejected = Path.Join(fixture.Folder, "rejected");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "https://github.com/demaconsulting/FileScope/releases/download/v1.0.0" });
        var exception = Assert.Throws<SbomException>(() =>
            NupkgSbom.Extract(fixture.Package, rejected, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "not a uri" }));

        // Assert: the namespace is under the caller's base, and the invalid base wrote nothing
        var name = Path.GetFileNameWithoutExtension(fixture.Package);
        using var extracted = JsonDocument.Parse(File.ReadAllText(Path.Join(output, name + ".spdx.json")));
        Assert.StartsWith(
            "https://github.com/demaconsulting/FileScope/releases/download/v1.0.0/Fixture.Lib-1.0.0-",
            extracted.RootElement.GetProperty("documentNamespace").GetString(),
            StringComparison.Ordinal);
        Assert.Equal("SBM3011", exception.Diagnostics[0].Code);
        Assert.Equal(SbomSeverity.Error, exception.Diagnostics[0].Severity);
        Assert.False(Directory.Exists(rejected));
    }
}
