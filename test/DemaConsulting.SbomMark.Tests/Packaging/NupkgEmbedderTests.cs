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
using System.Text;
using DemaConsulting.SbomMark.Packaging;

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     Unit tests of <see cref="NupkgEmbedder"/> through its public entry point <see cref="NupkgSbom"/>.
/// </summary>
public class NupkgEmbedderTests
{
    /// <summary>
    ///     Proves that both SBOMs are added as the owned entries and every other entry keeps its bytes.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_AddsBothSboms_KeepsOtherEntries()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var before = EmbedFixture.Entries(fixture.Package);

        // Act
        var diagnostics = NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Assert: the original entries are unchanged and in order, followed by the two SBOMs
        var after = EmbedFixture.Entries(fixture.Package);
        Assert.Equal(before.Count + 2, after.Count);
        Assert.Equal(before.Select(e => e.Name), after.Take(before.Count).Select(e => e.Name));
        for (var i = 0; i < before.Count; i++)
        {
            Assert.Equal(before[i].Content, after[i].Content);
        }

        Assert.Equal(
            [NupkgEmbedder.CycloneDxPath, NupkgEmbedder.SpdxPath],
            after.Skip(before.Count).Select(e => e.Name));
        Assert.DoesNotContain(diagnostics, d => d.Severity == SbomSeverity.Error);
        Assert.Contains("\"specVersion\": \"1.6\"", Encoding.UTF8.GetString(after[^2].Content), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the changed copy is written next to the package, replaces it, and leaves no temporary file.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_Success_CopyBesidePackageReplacesItLeavingNoTemporaryFile()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var temporaryFilesWhileCopyExists = -1;

        // Act: look at the folder when the copy is complete and before it replaces the package
        NupkgEmbedder.Embed(
            fixture.Package,
            fixture.Document,
            new SbomEmbedOptions(),
            () => temporaryFilesWhileCopyExists = Directory.GetFiles(fixture.Folder, "*.tmp").Length);

        // Assert: one copy beside the package while it was written, none afterward, and the package has the SBOMs
        Assert.Equal(1, temporaryFilesWhileCopyExists);
        Assert.Empty(Directory.GetFiles(fixture.Folder, "*.tmp"));
        Assert.Contains(EmbedFixture.Entries(fixture.Package), e => e.Name == NupkgEmbedder.CycloneDxPath);
    }

    /// <summary>
    ///     Proves that a package that another process holds is refused with SBM5009 and left as it was.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_LockedPackage_ErrorSbm5009()
    {
        // Arrange: another reader holds the package without sharing
        using var fixture = new EmbedFixture();
        var before = File.ReadAllBytes(fixture.Package);
        SbomException exception;
        using (new FileStream(fixture.Package, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            // Act
            exception = Assert.Throws<SbomException>(() => NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions()));
        }

        // Assert
        Assert.Equal("SBM5009", Assert.Single(exception.Diagnostics).Code);
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Proves that a failure and a cancellation after the copy is complete leave the package as it was and delete the
    ///     temporary file.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_FailureOrCancellation_OriginalIntactTempRemoved()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var before = File.ReadAllBytes(fixture.Package);
        using var cancellation = new CancellationTokenSource();

        // Act: a failure, then a cancellation, each after the copy exists
        Assert.Throws<IOException>(() => NupkgEmbedder.Embed(
            fixture.Package,
            fixture.Document,
            new SbomEmbedOptions(),
            () => throw new IOException("disk full")));
        Assert.Throws<OperationCanceledException>(() => NupkgEmbedder.Embed(
            fixture.Package,
            fixture.Document,
            new SbomEmbedOptions { CancellationToken = cancellation.Token },
            cancellation.Cancel));

        // Assert
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
        Assert.Empty(Directory.GetFiles(fixture.Folder, "*.tmp"));
    }

    /// <summary>
    ///     Proves that the entries that SbomMark does not own keep their bytes and their metadata: name, time stamp,
    ///     sizes, compression method and attributes.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_UnownedEntries_PreserveBytesAndMetadata()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var before = EntryMetadata(fixture.Package);

        // Act
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Assert: every original entry is still there, in the same order, with the same metadata
        var after = EntryMetadata(fixture.Package);
        Assert.Equal(before, after.Take(before.Count));
        Assert.Equal(before.Count + 2, after.Count);
    }

    /// <summary>
    ///     Reads the metadata of every entry of a package, in package order.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns>The metadata of the entries.</returns>
    private static List<string> EntryMetadata(string package)
    {
        using var archive = ZipFile.OpenRead(package);
        return
        [
            .. archive.Entries.Select(e =>
                $"{e.FullName}|{e.LastWriteTime.UtcDateTime:O}|{e.Length}|{e.CompressedLength}|{e.ExternalAttributes}")
        ];
    }

    /// <summary>
    ///     Proves that the embedded SBOMs are those of <see cref="SbomDocument.Save(Stream, SbomFormat)"/>.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_EmbeddedBytes_EqualSavedBytes()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        using var expected = new MemoryStream();
        fixture.Document.Save(expected, SbomFormat.Spdx);

        // Act
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Assert
        var spdx = EmbedFixture.Entries(fixture.Package).Single(e => e.Name == NupkgEmbedder.SpdxPath);
        Assert.Equal(expected.ToArray(), spdx.Content);
    }

    /// <summary>
    ///     Proves that the notices are embedded as the third owned entry only when asked, LF-terminated and without a
    ///     byte order mark.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_Notices_AddsNoticesEntry()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var withoutNotices = fixture.Copy("without.nupkg");

        // Act
        NupkgSbom.Embed(withoutNotices, fixture.Document, new SbomEmbedOptions());
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });

        // Assert
        Assert.DoesNotContain(EmbedFixture.Entries(withoutNotices), e => e.Name == NupkgEmbedder.NoticesPath);
        var notices = EmbedFixture.Entries(fixture.Package).Single(e => e.Name == NupkgEmbedder.NoticesPath).Content;
        Assert.NotEqual(0xEF, notices[0]);
        Assert.DoesNotContain((byte)'\r', notices);
        Assert.StartsWith("# ", Encoding.UTF8.GetString(notices), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a format that is not requested is not embedded.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_OneFormat_EmbedsOnlyThatFormat()
    {
        // Arrange
        using var fixture = new EmbedFixture();

        // Act
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Formats = [SbomFormat.CycloneDx] });

        // Assert
        var names = EmbedFixture.Entries(fixture.Package).Select(e => e.Name).ToList();
        Assert.Contains(NupkgEmbedder.CycloneDxPath, names);
        Assert.DoesNotContain(NupkgEmbedder.SpdxPath, names);
    }

    /// <summary>
    ///     Proves that a second embedding removes the owned entries that it does not request again.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_SecondRunWithFewerEntries_RemovesStaleEntries()
    {
        // Arrange: a first embedding with both formats and the notices
        using var fixture = new EmbedFixture();
        NupkgSbom.Embed(
            fixture.Package, fixture.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });
        Assert.Contains(NupkgEmbedder.NoticesPath, EmbedFixture.Entries(fixture.Package).Select(e => e.Name));

        // Act: the second embedding asks for one format and no notices
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Formats = [SbomFormat.CycloneDx] });

        // Assert
        var names = EmbedFixture.Entries(fixture.Package).Select(e => e.Name).ToList();
        Assert.Contains(NupkgEmbedder.CycloneDxPath, names);
        Assert.DoesNotContain(NupkgEmbedder.SpdxPath, names);
        Assert.DoesNotContain(NupkgEmbedder.NoticesPath, names);
    }

    /// <summary>
    ///     Proves that the new entries take the time of the nuspec entry, clamped to the DOS range at two seconds.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_EntryTime_CopiesNuspecTimeRoundedToTwoSeconds()
    {
        // Arrange: a nuspec entry with an odd second
        using var fixture = new EmbedFixture();
        var stamp = new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.Zero);
        using (var archive = ZipFile.Open(fixture.Package, ZipArchiveMode.Update))
        {
            archive.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).LastWriteTime = stamp;
        }

        // Act
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Assert: 2024-05-06 07:08:08, the even second below the nuspec time
        using var embedded = ZipFile.OpenRead(fixture.Package);
        Assert.Equal(
            new DateTime(2024, 5, 6, 7, 8, 8, DateTimeKind.Unspecified),
            embedded.GetEntry(NupkgEmbedder.CycloneDxPath)!.LastWriteTime.DateTime);
    }

    /// <summary>
    ///     Proves that an embedded package is embedded again by replacing the owned entries, not by adding entries.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_Twice_ReplacesOwnedEntries()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());
        var first = File.ReadAllBytes(fixture.Package);

        // Act
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Assert: the same entries, the same bytes
        var names = EmbedFixture.Entries(fixture.Package).Select(e => e.Name).ToList();
        Assert.Single(names, n => n == NupkgEmbedder.CycloneDxPath);
        Assert.Single(names, n => n == NupkgEmbedder.SpdxPath);
        Assert.Equal(first, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Proves that a symbol package is refused.
    /// </summary>
    /// <param name="name">The file name of the symbol package.</param>
    [Theory]
    [InlineData("x.1.0.0.snupkg")]
    [InlineData("x.1.0.0.symbols.nupkg")]
    public void NupkgEmbedder_Embed_SymbolPackage_Refused(string name)
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var symbols = fixture.Copy(name);
        var before = File.ReadAllBytes(symbols);

        // Act and assert
        Assert.Throws<ArgumentException>(() => NupkgSbom.Embed(symbols, fixture.Document, new SbomEmbedOptions()));
        Assert.Equal(before, File.ReadAllBytes(symbols));
    }

    /// <summary>
    ///     Proves that an empty list of formats and a missing package are rejected.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_BadInput_Rejected()
    {
        // Arrange
        using var fixture = new EmbedFixture();

        // Act and assert
        Assert.Throws<ArgumentException>(() => NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Formats = [] }));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Embed(" ", fixture.Document, new SbomEmbedOptions()));
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Embed(fixture.Package, null!, new SbomEmbedOptions()));
        var exception = Assert.Throws<SbomException>(() =>
            NupkgSbom.Embed(Path.Join(fixture.Folder, "missing.nupkg"), fixture.Document, new SbomEmbedOptions()));
        Assert.Equal("SBM3007", exception.Diagnostics[0].Code);
    }

    /// <summary>
    ///     Proves that a format value that is not defined is rejected before the package is touched, whether it stands
    ///     alone or is mixed with a defined one, while duplicate defined formats are accepted.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_UndefinedFormat_RejectedPackageUntouched()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var before = File.ReadAllBytes(fixture.Package);

        // Act and assert: an undefined value alone would otherwise embed nothing and still replace the package
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Formats = [(SbomFormat)99] }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Formats = [SbomFormat.Spdx, (SbomFormat)(-1)] }));
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));

        // Duplicates of a defined format are harmless
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Formats = [SbomFormat.Spdx, SbomFormat.Spdx] });
        Assert.NotNull(NupkgSbom.ReadEmbedded(fixture.Package));
    }

    /// <summary>
    ///     Proves that a file that is not a zip archive is reported as SBM3007 and left untouched.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_NotAZipArchive_ErrorSbm3007()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var path = Path.Join(fixture.Folder, "broken.nupkg");
        File.WriteAllText(path, "this is not a zip archive");

        // Act
        var exception = Assert.Throws<SbomException>(() => NupkgSbom.Embed(path, fixture.Document, new SbomEmbedOptions()));

        // Assert
        Assert.Equal("SBM3007", exception.Diagnostics[0].Code);
        Assert.Equal("this is not a zip archive", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(fixture.Folder, "*.tmp"));
    }

    /// <summary>
    ///     Proves that a temporary file of an earlier run that is older than the package is removed with SBM5010, and
    ///     a newer one is left alone.
    /// </summary>
    [Fact]
    public void NupkgEmbedder_Embed_StaleTemporaryFile_RemovedWithInformation()
    {
        // Arrange: one stale and one fresh temporary file of other processes
        using var fixture = new EmbedFixture();
        var stale = fixture.Package + ".sbommark-1.tmp";
        var fresh = fixture.Package + ".sbommark-2.tmp";
        File.WriteAllText(stale, "stale");
        File.WriteAllText(fresh, "fresh");
        File.SetLastWriteTimeUtc(stale, File.GetLastWriteTimeUtc(fixture.Package).AddMinutes(-5));
        File.SetLastWriteTimeUtc(fresh, File.GetLastWriteTimeUtc(fixture.Package).AddMinutes(5));

        // Act
        var diagnostics = NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Assert
        Assert.False(File.Exists(stale));
        Assert.True(File.Exists(fresh));
        var information = Assert.Single(diagnostics, d => d.Code == "SBM5010");
        Assert.Equal(SbomSeverity.Info, information.Severity);
    }
}
