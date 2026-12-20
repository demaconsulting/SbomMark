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

using System.Text;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Packaging;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     Unit tests of <see cref="NupkgVerifier"/>, reached through <see cref="NupkgSbom"/>, against real packages.
/// </summary>
public class NupkgVerifierTests
{
    /// <summary>
    ///     Proves that a package that embeds the provenance that SbomMark 0.1.0 wrote, a sentence with the creation time
    ///     in <c>sbommark:sourceSbom</c>, is read, verified and written again without a finding and with the sentence
    ///     unchanged in both formats: the readers carry the value as text and do not parse it (decision D63).
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_ProvenanceSentenceOf010_NoFindingsAndReadBackUnchanged()
    {
        // Arrange: the sentence of 0.1.0 on the subject of the document that the package embeds
        const string sentence = "pkg:nuget/Contoso.Widgets@1.2.0 (CycloneDX 1.6, 2026-01-02T03:04:05Z)";
        using var fixture = new EmbedFixture();
        fixture.Document.Model.Subject!.Properties["sbommark:sourceSbom"] = sentence;
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Act
        var findings = NupkgSbom.Verify(fixture.Package);
        var embedded = NupkgSbom.ReadEmbedded(fixture.Package)!;
        var cdx = TestSupport.Load(TestSupport.Save(fixture.Document, SbomFormat.CycloneDx).Bytes).Model.Subject;
        var spdx = TestSupport.Load(TestSupport.Save(fixture.Document, SbomFormat.Spdx).Bytes).Model.Subject;

        // Assert
        Assert.Empty(findings);
        Assert.Equal(sentence, embedded.Model.Subject!.Properties["sbommark:sourceSbom"]);
        Assert.Equal(sentence, cdx?.Properties["sbommark:sourceSbom"]);
        Assert.Equal(sentence, spdx?.Properties["sbommark:sourceSbom"]);
    }

    /// <summary>
    ///     Proves that a package whose payload is untouched has no findings.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_UntouchedPackage_NoFindings()
    {
        using var fixture = new VerifyFixture();

        Assert.Empty(NupkgSbom.Verify(fixture.Package));
    }

    /// <summary>
    ///     Proves that a changed file is SBM6002 and names the file.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_ChangedFile_ErrorSbm6002NamesFile()
    {
        using var fixture = new VerifyFixture();
        var file = fixture.SomePayloadFile;
        fixture.Replace(file, [1, 2, 3, 4]);

        var findings = NupkgSbom.Verify(fixture.Package);

        var finding = Assert.Single(findings, f => f.Code == "SBM6002");
        Assert.Equal(SbomSeverity.Error, finding.Severity);
        Assert.Contains(file, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file that is wrong in both embedded SBOMs is one finding.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_ChangedFile_ReportedOnceForBothSboms()
    {
        using var fixture = new VerifyFixture();
        fixture.Replace(fixture.SomePayloadFile, [1, 2, 3, 4]);

        var finding = Assert.Single(NupkgSbom.Verify(fixture.Package), f => f.Code == "SBM6002");

        Assert.Contains("1 occurrence(s)", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that verification only reads the package: its bytes are the same afterwards, with or without findings.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_Package_BytesUnchanged()
    {
        // Arrange: a package with a changed file, so that findings are produced
        using var fixture = new VerifyFixture();
        fixture.Replace(fixture.SomePayloadFile, [1, 2, 3, 4]);
        var before = File.ReadAllBytes(fixture.Package);

        // Act
        var findings = NupkgSbom.Verify(fixture.Package);

        // Assert
        Assert.NotEmpty(findings);
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Proves that a file that the SBOM does not list is SBM6003.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_ExtraFile_ErrorSbm6003()
    {
        using var fixture = new VerifyFixture();
        fixture.Add("content/extra.txt", "added after the SBOM");

        var finding = Assert.Single(NupkgSbom.Verify(fixture.Package), f => f.Code == "SBM6003");

        Assert.Contains("content/extra.txt", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a listed file that the package lacks is SBM6004.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_MissingFile_ErrorSbm6004()
    {
        using var fixture = new VerifyFixture();
        var file = fixture.SomePayloadFile;
        fixture.Remove(file);

        var finding = Assert.Single(NupkgSbom.Verify(fixture.Package), f => f.Code == "SBM6004");

        Assert.Contains(file, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that many extra files are aggregated into one finding that gives their number and names only the first
    ///     five of them.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_ManyExtraFiles_OneFindingWithFiveExamples()
    {
        // Arrange: eight files that the SBOM does not list
        using var fixture = new VerifyFixture();
        for (var i = 1; i <= 8; i++)
        {
            fixture.Add($"content/extra{i}.txt", "added after the SBOM " + i);
        }

        // Act
        var finding = Assert.Single(NupkgSbom.Verify(fixture.Package), f => f.Code == "SBM6003");

        // Assert: the count and the first five names in order, and not the sixth
        Assert.Contains("8", finding.Message, StringComparison.Ordinal);
        for (var i = 1; i <= 5; i++)
        {
            Assert.Contains($"content/extra{i}.txt", finding.Message, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("content/extra6.txt", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a verification never changes the package, whether it finds a difference or not.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_PackageBytes_UnchangedAfterVerification()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var untouched = File.ReadAllBytes(fixture.Package);

        // Act: verify the untouched package, then a tampered one
        var clean = NupkgSbom.Verify(fixture.Package);
        var afterClean = File.ReadAllBytes(fixture.Package);
        fixture.Add("content/extra.txt", "added after the SBOM");
        var tampered = File.ReadAllBytes(fixture.Package);
        var findings = NupkgSbom.Verify(fixture.Package);

        // Assert: neither verification wrote anything
        Assert.Empty(clean);
        Assert.Equal(untouched, afterClean);
        Assert.NotEmpty(findings);
        Assert.Equal(tampered, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Proves that a package without an embedded SBOM is SBM6001 and nothing else.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_NoSbom_ErrorSbm6001()
    {
        using var fixture = new EmbedFixture();

        var finding = Assert.Single(NupkgSbom.Verify(fixture.Package));

        Assert.Equal("SBM6001", finding.Code);
        Assert.Null(NupkgSbom.ReadEmbedded(fixture.Package));
    }

    /// <summary>
    ///     Proves that two embedded SBOMs that list different files are SBM6005.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_SbomsDisagree_ErrorSbm6005()
    {
        // Arrange: the SPDX SBOM is changed so that it records another hash for one file
        using var fixture = new VerifyFixture();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(fixture.ReadText(NupkgEmbedder.SpdxPath)));
        var spdx = SbomDocument.Load(stream);
        var file = spdx.Model.Files.Values.First();
        file.Hashes.Add(HashAlgorithmId.Sha1, new string('1', 40));
        file.Hashes.Add(HashAlgorithmId.Sha256, new string('2', 64));
        file.Hashes.Add(HashAlgorithmId.Sha512, new string('3', 128));
        using var changed = new MemoryStream();
        spdx.Save(changed, SbomFormat.Spdx);
        fixture.Replace(NupkgEmbedder.SpdxPath, changed.ToArray());

        // Act
        var findings = NupkgSbom.Verify(fixture.Package);

        // Assert
        var disagreement = Assert.Single(findings, f => f.Code == "SBM6005");
        Assert.Contains(file.Path, disagreement.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a signed package is verified like any other and that the signature is not payload.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_SignedPackage_NoFindings()
    {
        using var fixture = new VerifyFixture();
        fixture.MarkSigned();

        Assert.Empty(NupkgSbom.Verify(fixture.Package));
    }

    /// <summary>
    ///     Proves that an SBOM that the caller supplies is compared with the payload, and that it needs no embedded
    ///     SBOM in the package.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_SuppliedDocument_ComparesPayload()
    {
        // Arrange: a package without SBOMs and the document that describes it
        using var fixture = new EmbedFixture();

        // Act and assert: the document matches, and no longer does after the package changes
        Assert.Empty(NupkgSbom.Verify(fixture.Package, fixture.Document));
        EmbedFixture.AddEntry(fixture.Package, "content/extra.txt", "extra");
        Assert.Equal("SBM6003", Assert.Single(NupkgSbom.Verify(fixture.Package, fixture.Document)).Code);
    }

    /// <summary>
    ///     Proves that a package that is missing, not a zip archive or has an invalid SBOM is an error and that the
    ///     arguments are checked.
    /// </summary>
    [Fact]
    public void NupkgVerifier_Verify_BadInput_Rejected()
    {
        using var fixture = new VerifyFixture();
        var notZip = Path.Join(fixture.Folder, "not-a-zip.nupkg");
        File.WriteAllText(notZip, "text");

        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Verify(null!));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Verify(fixture.Package, null!));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Verify(" "));
        Assert.Equal("SBM3007", Assert.Throws<SbomException>(() => NupkgSbom.Verify(Path.Join(fixture.Folder, "missing.nupkg"))).Diagnostics[0].Code);
        Assert.Equal("SBM3007", Assert.Throws<SbomException>(() => NupkgSbom.Verify(notZip)).Diagnostics[0].Code);

        // An embedded SBOM that is not an SBOM is reported with the entry that holds it
        fixture.Replace(NupkgEmbedder.CycloneDxPath, Encoding.UTF8.GetBytes("{ \"not\": \"an sbom\" }"));
        var exception = Assert.Throws<SbomException>(() => NupkgSbom.Verify(fixture.Package));
        Assert.Equal("SBM1003", exception.Diagnostics[0].Code);
        Assert.Equal(NupkgEmbedder.CycloneDxPath, exception.Diagnostics[0].Location);
    }

    /// <summary>
    ///     Proves that the embedded SBOM that is read back is the CycloneDX one and describes the package.
    /// </summary>
    [Fact]
    public void NupkgVerifier_ReadEmbedded_Package_ReturnsCycloneDx()
    {
        using var fixture = new VerifyFixture();

        var document = NupkgSbom.ReadEmbedded(fixture.Package);

        Assert.NotNull(document);
        Assert.Equal(SbomFormat.CycloneDx, document.Format);
        Assert.Equal(fixture.Document.Subject!.Purl, document.Subject!.Purl);
    }

    /// <summary>
    ///     Proves that a package without the SbomMark entries falls back to another SBOM of the manifest folder, for
    ///     example the manifest of Microsoft's tooling.
    /// </summary>
    [Fact]
    public void NupkgVerifier_ReadEmbedded_ForeignManifestOnly_ReturnsThatSbom()
    {
        // Arrange: the SPDX bytes of the document, stored under a foreign manifest path
        using var fixture = new EmbedFixture();
        using var buffer = new MemoryStream();
        fixture.Document.Save(buffer, SbomFormat.Spdx);
        EmbedFixture.AddEntry(fixture.Package, "_manifest/spdx_2.2/manifest.spdx.json", Encoding.UTF8.GetString(buffer.ToArray()));

        // Act
        var document = NupkgSbom.ReadEmbedded(fixture.Package);

        // Assert: the foreign SBOM is read, and verification compares the payload with it
        Assert.Equal(SbomFormat.Spdx, document!.Format);
        Assert.Empty(NupkgSbom.Verify(fixture.Package));
    }

    /// <summary>
    ///     Proves that the globs of the embedded SBOMs find a foreign CycloneDX file in a sub-folder, prefer it to a
    ///     foreign SPDX file that sorts first, and ignore other JSON files.
    /// </summary>
    [Fact]
    public void NupkgVerifier_ReadEmbedded_ForeignGlobs_FindsCycloneDxInSubfolder()
    {
        // Arrange: a foreign SPDX file that sorts first, a foreign CycloneDX file two levels down, and a JSON file
        using var fixture = new EmbedFixture();
        using var spdx = new MemoryStream();
        using var cdx = new MemoryStream();
        fixture.Document.Save(spdx, SbomFormat.Spdx);
        fixture.Document.Save(cdx, SbomFormat.CycloneDx);
        EmbedFixture.AddEntry(fixture.Package, "_manifest/a-vendor/first.spdx.json", Encoding.UTF8.GetString(spdx.ToArray()));
        EmbedFixture.AddEntry(fixture.Package, "_manifest/vendor/deep/bom.cdx.json", Encoding.UTF8.GetString(cdx.ToArray()));
        EmbedFixture.AddEntry(fixture.Package, "_manifest/a-notes.json", "{ not an sbom");

        // Act
        var document = NupkgSbom.ReadEmbedded(fixture.Package);

        // Assert
        Assert.Equal(SbomFormat.CycloneDx, document!.Format);
    }

    /// <summary>
    ///     Proves that a package whose entries the zip reader cannot open (encrypted entries, which the zip reader of
    ///     .NET 11 refuses with <see cref="NotSupportedException"/>) is reported as an unreadable archive (SBM3007) by the
    ///     read, both verifications and the extraction, instead of escaping as another exception. The zip reader of .NET
    ///     10 ignores the encryption flag and reads such entries as they are.
    /// </summary>
    [Fact]
    public void NupkgVerifier_UnreadableEntries_ThrowSbm3007()
    {
        // Arrange: a package with embedded SBOMs whose entries are then marked as encrypted
        using var fixture = new EmbedFixture();
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());
        HostileArchive.MarkEncrypted(fixture.Package);
        var output = Path.Join(fixture.Folder, "out");

        // Act
        var read = Record.Exception(() => NupkgSbom.ReadEmbedded(fixture.Package));
        var verify = Record.Exception(() => NupkgSbom.Verify(fixture.Package));
        var verifyAgainst = Record.Exception(() => NupkgSbom.Verify(fixture.Package, fixture.Document));
        var extract = Record.Exception(() => NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx]));

        // Assert
#if NET11_0_OR_GREATER
        Assert.All([read, verify, verifyAgainst, extract], ex => Assert.Equal("SBM3007", Assert.Single(Assert.IsType<SbomException>(ex).Diagnostics).Code));
        Assert.False(Directory.Exists(output));
#else
        Assert.All([read, verify, verifyAgainst, extract], Assert.Null);
#endif
    }

    /// <summary>
    ///     Proves that an embedded SBOM that expands beyond the limit of 16 MiB is reported as SBM3007 that names the
    ///     entry and the limit, and is not read into memory.
    /// </summary>
    [Fact]
    public void NupkgVerifier_ReadEmbedded_SbomLargerThanLimit_ThrowsSbm3007()
    {
        // Arrange: a package whose only SBOM expands to one byte more than the limit
        using var fixture = new EmbedFixture();
        HostileArchive.AddExpandingEntry(fixture.Package, "_manifest/cyclonedx_1.6/manifest.cdx.json", NupkgVerifier.MaxSbomBytes + 1);

        // Act
        var read = Assert.Throws<SbomException>(() => NupkgSbom.ReadEmbedded(fixture.Package));
        var verify = Assert.Throws<SbomException>(() => NupkgSbom.Verify(fixture.Package));

        // Assert
        foreach (var diagnostic in new[] { read, verify }.Select(ex => Assert.Single(ex.Diagnostics)))
        {
            Assert.Equal("SBM3007", diagnostic.Code);
            Assert.Contains("_manifest/cyclonedx_1.6/manifest.cdx.json", diagnostic.Message, StringComparison.Ordinal);
            Assert.Contains("16 MiB", diagnostic.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the SBOMs of a package are selected by name before any is read: a package with both owned SBOMs
    ///     and another SBOM that expands beyond the limit of 16 MiB is read, verified and extracted, because the other
    ///     SBOM is never read.
    /// </summary>
    [Fact]
    public void NupkgVerifier_ReadEmbedded_OwnedSbomsWithOversizeOther_ReadsOwnedOnly()
    {
        // Arrange: a package with both owned SBOMs and an oversize SBOM of another tool
        using var fixture = new EmbedFixture();
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());
        HostileArchive.AddExpandingEntry(fixture.Package, "_manifest/vendor/other.cdx.json", NupkgVerifier.MaxSbomBytes + 1);
        var output = Path.Join(fixture.Folder, "out");

        // Act
        var read = NupkgSbom.ReadEmbedded(fixture.Package);
        var findings = NupkgSbom.Verify(fixture.Package);
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx, SbomFormat.Spdx]);

        // Assert: the owned SBOMs are used and the oversize SBOM is not read
        Assert.NotNull(read);
        Assert.Empty(findings);
        Assert.Equal(2, Directory.GetFiles(output).Length);
    }

    /// <summary>
    ///     Proves that the SBOMs of a package without owned SBOMs are read for at most 32 MiB in total: three other SBOMs
    ///     of 12 MiB each are refused with SBM3007 that names the total limit.
    /// </summary>
    [Fact]
    public void NupkgVerifier_ReadEmbedded_OtherSbomsBeyondTotalLimit_ThrowsSbm3007()
    {
        // Arrange: a package with three other SBOMs, each under the limit of one SBOM, together beyond the total
        using var fixture = new EmbedFixture();
        for (var i = 0; i < 3; i++)
        {
            HostileArchive.AddExpandingEntry(fixture.Package, $"_manifest/vendor/sbom{i}.cdx.json", 12L * 1024 * 1024);
        }

        // Act
        var read = Assert.Throws<SbomException>(() => NupkgSbom.ReadEmbedded(fixture.Package));
        var verify = Assert.Throws<SbomException>(() => NupkgSbom.Verify(fixture.Package));

        // Assert
        foreach (var diagnostic in new[] { read, verify }.Select(ex => Assert.Single(ex.Diagnostics)))
        {
            Assert.Equal("SBM3007", diagnostic.Code);
            Assert.Contains("32 MiB in total", diagnostic.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a package without owned SBOMs is read for at most 32 SBOMs: thirty-three small other SBOMs are
    ///     refused with SBM3007 that names the limit, before any of them is loaded.
    /// </summary>
    [Fact]
    public void NupkgVerifier_ReadEmbedded_TooManyOtherSboms_ThrowsSbm3007()
    {
        // Arrange: a package with one SBOM more than the limit
        using var fixture = new EmbedFixture();
        HostileArchive.AddEntries(
            fixture.Package,
            Enumerable.Range(0, NupkgVerifier.MaxSbomEntries + 1).Select(i => $"_manifest/vendor/{i:D2}.cdx.json"),
            "{}");

        // Act
        var read = Assert.Throws<SbomException>(() => NupkgSbom.ReadEmbedded(fixture.Package));
        var verify = Assert.Throws<SbomException>(() => NupkgSbom.Verify(fixture.Package));

        // Assert: the limit, not the invalid content, is reported
        foreach (var diagnostic in new[] { read, verify }.Select(ex => Assert.Single(ex.Diagnostics)))
        {
            Assert.Equal("SBM3007", diagnostic.Code);
            Assert.Contains("more than 32 SBOMs", diagnostic.Message, StringComparison.Ordinal);
        }
    }
}
