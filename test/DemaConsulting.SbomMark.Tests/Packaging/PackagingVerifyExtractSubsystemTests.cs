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
///     Subsystem tests of the verification and extraction of the Packaging subsystem: the verifier and the extractor
///     working with the embedder, the generator, the writers and the readers, on real package files.
/// </summary>
public class PackagingVerifyExtractSubsystemTests
{
    /// <summary>
    ///     Proves that a package that was changed in all three ways at once gets one finding for each way.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Verify_ChangedExtraAndMissingFile_OneFindingEach()
    {
        // Arrange: the generated SBOMs are embedded, then the nuspec changes, a file is removed and one is added
        using var fixture = new VerifyFixture();
        var nuspec = fixture.PayloadNames.Single(n => n.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        fixture.Replace(nuspec, [1]);
        fixture.Remove(fixture.SomePayloadFile);
        fixture.Add("content/added.txt", "added");

        // Act
        var findings = NupkgSbom.Verify(fixture.Package);

        // Assert: the codes in the order of the catalog, each once
        Assert.Equal(["SBM6002", "SBM6003", "SBM6004"], findings.Where(f => f.Code.StartsWith("SBM60", StringComparison.Ordinal)).Select(f => f.Code));
        Assert.All(findings.Where(f => f.Code.StartsWith("SBM60", StringComparison.Ordinal)), f => Assert.Equal(SbomSeverity.Error, f.Severity));
    }

    /// <summary>
    ///     Proves that a package that was embedded into twice, and so was not changed since, verifies.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Verify_EmbeddedTwice_NoFindings()
    {
        using var fixture = new VerifyFixture();
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });

        Assert.Empty(NupkgSbom.Verify(fixture.Package));
    }

    /// <summary>
    ///     Proves that verification does not change the package, and that a signed package verifies without findings.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Verify_PackageBytes_UnchangedAndSignedVerifies()
    {
        // Arrange: a package with a difference, and the same package signed after the SBOMs were embedded
        using var fixture = new VerifyFixture();
        fixture.MarkSigned();
        var signed = File.ReadAllBytes(fixture.Package);

        // Act: verify the signed package, then one that also differs from its SBOMs
        var signedFindings = NupkgSbom.Verify(fixture.Package);
        var afterSigned = File.ReadAllBytes(fixture.Package);
        fixture.Add("content/added.txt", "added");
        var differing = File.ReadAllBytes(fixture.Package);
        var differingFindings = NupkgSbom.Verify(fixture.Package);

        // Assert: no findings for the signed package, a finding for the other, and no bytes written by either
        Assert.Empty(signedFindings);
        Assert.Equal(signed, afterSigned);
        Assert.Contains(differingFindings, f => f.Code == "SBM6003");
        Assert.Equal(differing, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Proves that the sidecars carry the SHA-512 of the package as the hash of the subject and are revisions of the
    ///     embedded SBOMs: the CycloneDX serial number stays and its version increments, and the SPDX namespace changes.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Extract_Sidecars_CarryPackageHashAndRevisionMetadata()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var output = Path.Join(fixture.Folder, "sidecars");
        var name = Path.GetFileNameWithoutExtension(fixture.Package);

        // Act
        var diagnostics = NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        // Assert: both sidecars carry the SHA-512 of the package file
        Assert.DoesNotContain(diagnostics, d => d.Severity == SbomSeverity.Error);
        foreach (var document in new[] { name + ".cdx.json", name + ".spdx.json" }.Select(file => SbomDocument.Load(Path.Join(output, file))))
        {
            Assert.Equal(fixture.PackageSha512(), document.Model.Subject!.Hashes[HashAlgorithmId.Sha512]);
        }

        // Assert: the revision metadata
        using var embedded = JsonDocument.Parse(fixture.ReadText(NupkgEmbedder.CycloneDxPath));
        using var extracted = JsonDocument.Parse(File.ReadAllText(Path.Join(output, name + ".cdx.json")));
        Assert.Equal(embedded.RootElement.GetProperty("serialNumber").GetString(), extracted.RootElement.GetProperty("serialNumber").GetString());
        Assert.Equal(
            embedded.RootElement.GetProperty("version").GetInt32() + 1,
            extracted.RootElement.GetProperty("version").GetInt32());
        using var embeddedSpdx = JsonDocument.Parse(fixture.ReadText(NupkgEmbedder.SpdxPath));
        using var extractedSpdx = JsonDocument.Parse(File.ReadAllText(Path.Join(output, name + ".spdx.json")));
        Assert.NotEqual(
            embeddedSpdx.RootElement.GetProperty("documentNamespace").GetString(),
            extractedSpdx.RootElement.GetProperty("documentNamespace").GetString());
    }

    /// <summary>
    ///     Proves that extraction leaves the package as it was and that the sidecars load, save and verify again.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Extract_Sidecars_PackageUnchangedAndSidecarsRoundTrip()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var before = File.ReadAllBytes(fixture.Package);
        var output = Path.Join(fixture.Folder, "sidecars");

        // Act
        var diagnostics = NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        // Assert: nothing was written into the package, and extracting a sidecar again gives a document that saves
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
        Assert.DoesNotContain(diagnostics, d => d.Severity == SbomSeverity.Error);
        foreach (var file in Directory.GetFiles(output))
        {
            var loaded = SbomDocument.Load(file);
            using var stream = new MemoryStream();
            loaded.Save(stream, loaded.Format!.Value);
            Assert.Equal(File.ReadAllBytes(file), stream.ToArray());
        }
    }

    /// <summary>
    ///     Proves that the SPDX sidecar of a package that was generated under a namespace base gets a new namespace
    ///     under that base, the same bytes on every run, and that the CycloneDX sidecar keeps its serial number.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar()
    {
        // Arrange: a package whose embedded SBOMs were generated under a namespace base
        const string namespaceBase = "https://example.com/project/sbom";
        using var fixture = new VerifyFixture(namespaceBase);
        var first = Path.Join(fixture.Folder, "first");
        var second = Path.Join(fixture.Folder, "second");
        var name = Path.GetFileNameWithoutExtension(fixture.Package);

        // Act: extract twice
        NupkgSbom.Extract(fixture.Package, first, [SbomFormat.CycloneDx, SbomFormat.Spdx]);
        NupkgSbom.Extract(fixture.Package, second, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        // Assert: the SPDX sidecar is a new document under the base of the embedded document
        using var embeddedSpdx = JsonDocument.Parse(fixture.ReadText(NupkgEmbedder.SpdxPath));
        using var extractedSpdx = JsonDocument.Parse(File.ReadAllText(Path.Join(first, name + ".spdx.json")));
        var embeddedNamespace = embeddedSpdx.RootElement.GetProperty("documentNamespace").GetString()!;
        var extractedNamespace = extractedSpdx.RootElement.GetProperty("documentNamespace").GetString()!;
        Assert.StartsWith(namespaceBase + "/", embeddedNamespace, StringComparison.Ordinal);
        Assert.StartsWith(namespaceBase + "/", extractedNamespace, StringComparison.Ordinal);
        Assert.NotEqual(embeddedNamespace, extractedNamespace);

        // Assert: the CycloneDX sidecar keeps its serial number, and both runs give the same bytes
        using var embedded = JsonDocument.Parse(fixture.ReadText(NupkgEmbedder.CycloneDxPath));
        using var extracted = JsonDocument.Parse(File.ReadAllText(Path.Join(first, name + ".cdx.json")));
        Assert.Equal(embedded.RootElement.GetProperty("serialNumber").GetString(), extracted.RootElement.GetProperty("serialNumber").GetString());
        foreach (var file in Directory.GetFiles(first))
        {
            Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(Path.Join(second, Path.GetFileName(file))));
        }
    }

    /// <summary>
    ///     Proves that a namespace base that the caller gives places the SPDX sidecar under it instead of the base of
    ///     the embedded document, and that an invalid base is SBM3011 with nothing written.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Extract_NamespaceBaseOption_SetsBaseOrRejectsInvalid()
    {
        // Arrange: a package whose embedded SBOMs were generated under one base
        using var fixture = new VerifyFixture("https://example.com/project/sbom");
        var output = Path.Join(fixture.Folder, "release");
        var rejected = Path.Join(fixture.Folder, "rejected");
        var name = Path.GetFileNameWithoutExtension(fixture.Package);

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "https://example.com/releases/1.0.0" });
        var exception = Assert.Throws<SbomException>(() =>
            NupkgSbom.Extract(fixture.Package, rejected, [SbomFormat.CycloneDx, SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "file:///tmp/sbom" }));

        // Assert: the SPDX sidecar is under the caller's base and still a revision of the embedded document
        using var extractedSpdx = JsonDocument.Parse(File.ReadAllText(Path.Join(output, name + ".spdx.json")));
        Assert.StartsWith(
            "https://example.com/releases/1.0.0/Fixture.Lib-1.0.0-",
            extractedSpdx.RootElement.GetProperty("documentNamespace").GetString(),
            StringComparison.Ordinal);
        Assert.Equal(fixture.PackageSha512(), SbomDocument.Load(Path.Join(output, name + ".spdx.json")).Model.Subject!.Hashes[HashAlgorithmId.Sha512]);

        // Assert: an invalid base is a coded error and nothing is written
        Assert.Equal("SBM3011", exception.Diagnostics[0].Code);
        Assert.False(Directory.Exists(rejected));
    }

    /// <summary>
    ///     Proves that the read, the verification and the extraction, also under a namespace base of the extraction
    ///     options, refuse a package whose embedded SBOM expands beyond the limit of 16 MiB with SBM3007, without
    ///     reading it into memory, and write no file.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Read_EmbeddedSbomBeyondLimit_RejectedSbm3007()
    {
        // Arrange: a package whose SPDX SBOM expands to one byte more than the limit
        using var fixture = new EmbedFixture();
        HostileArchive.AddExpandingEntry(fixture.Package, "_manifest/spdx_2.3/manifest.spdx.json", NupkgVerifier.MaxSbomBytes + 1);
        var output = Path.Join(fixture.Folder, "out");

        // Act
        var exceptions = new[]
        {
            Assert.Throws<SbomException>(() => NupkgSbom.ReadEmbedded(fixture.Package)),
            Assert.Throws<SbomException>(() => NupkgSbom.Verify(fixture.Package)),
            Assert.Throws<SbomException>(() => NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx])),
            Assert.Throws<SbomException>(() => NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "https://example.com/releases/1.0.0" })),
        };

        // Assert
        Assert.All(exceptions, ex => Assert.Equal("SBM3007", Assert.Single(ex.Diagnostics).Code));
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Proves that the read, the verifications and the extraction, also under a namespace base of the extraction
    ///     options, report a package whose entries the zip reader cannot open (encrypted entries, which the zip reader
    ///     of .NET 11 refuses) as SBM3007 and write no file. The zip reader of .NET 10 ignores the encryption flag and
    ///     reads such entries as they are.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Read_UnreadableEntries_RejectedSbm3007()
    {
        // Arrange: a package with embedded SBOMs whose entries are then marked as encrypted
        using var fixture = new EmbedFixture();
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());
        HostileArchive.MarkEncrypted(fixture.Package);
        var output = Path.Join(fixture.Folder, "out");

        // Act
        var exceptions = new[]
        {
            Record.Exception(() => NupkgSbom.ReadEmbedded(fixture.Package)),
            Record.Exception(() => NupkgSbom.Verify(fixture.Package)),
            Record.Exception(() => NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx])),
            Record.Exception(() => NupkgSbom.Extract(fixture.Package, Path.Join(fixture.Folder, "based"), [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "https://example.com/releases/1.0.0" })),
        };

        // Assert
#if NET11_0_OR_GREATER
        Assert.All(exceptions, ex => Assert.Equal("SBM3007", Assert.Single(Assert.IsType<SbomException>(ex).Diagnostics).Code));
        Assert.False(Directory.Exists(output));
        Assert.False(Directory.Exists(Path.Join(fixture.Folder, "based")));
#else
        Assert.All(exceptions, Assert.Null);
#endif
    }

    /// <summary>
    ///     Proves that the read, the verification and the extraction read only the SBOMs that they use and bound the
    ///     rest: a package with both owned SBOMs and an oversize SBOM of another tool is read, verified and extracted,
    ///     while a package without owned SBOMs whose other SBOMs are beyond 32 MiB in total is refused with SBM3007, also
    ///     under a namespace base of the extraction options, and no file is written.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Read_ManyEmbeddedSboms_OnlyUsedReadOrRejectedSbm3007()
    {
        // Arrange: an owned package with an oversize other SBOM, and a package of other SBOMs beyond the total limit
        using var owned = new EmbedFixture();
        NupkgSbom.Embed(owned.Package, owned.Document, new SbomEmbedOptions());
        HostileArchive.AddExpandingEntry(owned.Package, "_manifest/vendor/other.spdx.json", NupkgVerifier.MaxSbomBytes + 1);
        var ownedOutput = Path.Join(owned.Folder, "out");
        using var others = new EmbedFixture();
        for (var i = 0; i < 3; i++)
        {
            HostileArchive.AddExpandingEntry(others.Package, $"_manifest/vendor/sbom{i}.spdx.json", 12L * 1024 * 1024);
        }

        var output = Path.Join(others.Folder, "out");

        // Act
        var read = NupkgSbom.ReadEmbedded(owned.Package);
        var findings = NupkgSbom.Verify(owned.Package);
        NupkgSbom.Extract(owned.Package, ownedOutput, [SbomFormat.Spdx]);
        var exceptions = new[]
        {
            Assert.Throws<SbomException>(() => NupkgSbom.ReadEmbedded(others.Package)),
            Assert.Throws<SbomException>(() => NupkgSbom.Verify(others.Package)),
            Assert.Throws<SbomException>(() => NupkgSbom.Extract(others.Package, output, [SbomFormat.Spdx])),
            Assert.Throws<SbomException>(() => NupkgSbom.Extract(others.Package, output, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "https://example.com/releases/1.0.0" })),
        };

        // Assert
        Assert.NotNull(read);
        Assert.Empty(findings);
        Assert.Single(Directory.GetFiles(ownedOutput));
        Assert.All(exceptions, ex => Assert.Equal("SBM3007", Assert.Single(ex.Diagnostics).Code));
        Assert.False(Directory.Exists(output));
    }
}
