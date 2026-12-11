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

using DemaConsulting.SbomMark.Packaging;

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     Subsystem tests of the Packaging subsystem: the embedder working with the generated document, the writers and
///     real package files.
/// </summary>
public class PackagingSubsystemTests
{
    /// <summary>
    ///     Proves that a package that another process holds is refused with SBM5009 and left intact.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Embed_LockedPackage_ErrorSbm5009()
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

        // Assert: the error is SBM5009, the package is as it was, and no temporary file is left
        Assert.Equal("SBM5009", Assert.Single(exception.Diagnostics).Code);
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
        Assert.Empty(Directory.GetFiles(fixture.Folder, "*.tmp"));
    }

    /// <summary>
    ///     Proves that a second embedder is refused while the first holds the package, and that the package can be
    ///     embedded into afterward.
    /// </summary>
    [Fact]
    public async Task PackagingSubsystem_Embed_ConcurrentEmbed_SecondRefusedWhileFirstHoldsLock()
    {
        // Arrange: the first embed pauses before it replaces the package, holding the lock
        using var fixture = new EmbedFixture();
        using var paused = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        var first = Task.Run(() => NupkgEmbedder.Embed(
            fixture.Package,
            fixture.Document,
            new SbomEmbedOptions(),
            () =>
            {
                paused.Set();
                resume.Wait(TestContext.Current.CancellationToken);
            }), TestContext.Current.CancellationToken);
        Assert.True(paused.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));

        // Act: a second embed while the first holds the package
        var exception = Assert.Throws<SbomException>(() => NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions()));
        resume.Set();
        await first;

        // Assert: the second failed with SBM5009 and the first completed
        Assert.Equal("SBM5009", exception.Diagnostics[0].Code);
        Assert.Contains(EmbedFixture.Entries(fixture.Package), e => e.Name == NupkgEmbedder.CycloneDxPath);
        Assert.Empty(Directory.GetFiles(fixture.Folder, "*.tmp"));
    }

    /// <summary>
    ///     Proves that a cancelled embed leaves the original package intact and removes its temporary file.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Embed_Cancelled_OriginalIntactTempRemoved()
    {
        // Arrange: cancel after the copy is complete and before it replaces the package
        using var fixture = new EmbedFixture();
        var before = File.ReadAllBytes(fixture.Package);
        using var cancellation = new CancellationTokenSource();

        // Act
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
    ///     Proves that a failure after the copy is complete leaves the original package intact and removes the
    ///     temporary file.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Embed_FailureBeforeReplace_OriginalIntactTempRemoved()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var before = File.ReadAllBytes(fixture.Package);

        // Act: the failure happens when the copy exists next to the package
        var exception = Assert.Throws<IOException>(() => NupkgEmbedder.Embed(
            fixture.Package,
            fixture.Document,
            new SbomEmbedOptions(),
            () =>
            {
                Assert.Single(Directory.GetFiles(fixture.Folder, "*.tmp"));
                throw new IOException("disk full");
            }));

        // Assert
        Assert.Equal("disk full", exception.Message);
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
        Assert.Empty(Directory.GetFiles(fixture.Folder, "*.tmp"));
    }

    /// <summary>
    ///     Proves that two embeds of the same document into copies of one package give identical package bytes.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Embed_Twice_IdenticalPackageBytes()
    {
        // Arrange: two copies of one package
        using var fixture = new EmbedFixture();
        var first = fixture.Copy("first.nupkg");
        var second = fixture.Copy("second.nupkg");

        // Act
        NupkgSbom.Embed(first, fixture.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });
        NupkgSbom.Embed(second, fixture.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });

        // Assert
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
    }

    /// <summary>
    ///     Proves that a foreign SPDX 2.2 manifest of Microsoft's tooling is kept and reported with SBM5006, next to
    ///     the SbomMark entries.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_ExistingSpdx22Manifest_KeptWithWarning()
    {
        // Arrange: a package with Microsoft's manifest entries
        using var fixture = new EmbedFixture();
        EmbedFixture.AddEntry(fixture.Package, "_manifest/spdx_2.2/manifest.spdx.json", "{ \"foreign\": true }");
        EmbedFixture.AddEntry(fixture.Package, "_manifest/spdx_2.2/manifest.spdx.json.sha256", "abc");

        // Act
        var diagnostics = NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Assert: both foreign entries are kept byte for byte, with one warning that counts them
        var entries = EmbedFixture.Entries(fixture.Package);
        Assert.Equal("{ \"foreign\": true }", System.Text.Encoding.UTF8.GetString(entries.Single(e => e.Name == "_manifest/spdx_2.2/manifest.spdx.json").Content));
        Assert.Contains(entries, e => e.Name == "_manifest/spdx_2.2/manifest.spdx.json.sha256");
        var warning = Assert.Single(diagnostics, d => d.Code == "SBM5006");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("2 occurrence(s)", warning.Message, StringComparison.Ordinal);
        Assert.Contains(entries, e => e.Name == NupkgEmbedder.CycloneDxPath);
    }

    /// <summary>
    ///     Proves that the owned entries are replaced once and every other entry keeps its bytes, also after a second
    ///     embedding with notices.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Embed_OwnedEntries_ReplacedOnceOthersKeptByteForByte()
    {
        // Arrange: a package that embeds its SBOMs, and a foreign entry
        using var fixture = new EmbedFixture();
        EmbedFixture.AddEntry(fixture.Package, "content/other.txt", "other");
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());
        var others = EmbedFixture.Entries(fixture.Package).Where(e => !e.Name.StartsWith("_manifest/", StringComparison.Ordinal)).ToList();

        // Act: embed again, now with the notices
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });

        // Assert: each owned entry once, the notices added, and the other entries as they were
        var after = EmbedFixture.Entries(fixture.Package);
        Assert.Single(after, e => e.Name == "_manifest/cyclonedx_1.6/manifest.cdx.json");
        Assert.Single(after, e => e.Name == "_manifest/spdx_2.3/manifest.spdx.json");
        Assert.Single(after, e => e.Name == "_manifest/notices/THIRD-PARTY-NOTICES.md");
        var othersAfter = after.Where(e => !e.Name.StartsWith("_manifest/", StringComparison.Ordinal)).ToList();
        Assert.Equal(others.Select(e => e.Name), othersAfter.Select(e => e.Name));
        for (var i = 0; i < others.Count; i++)
        {
            Assert.Equal(others[i].Content, othersAfter[i].Content);
        }
    }

    /// <summary>
    ///     Proves that a symbol package is refused and left as it was.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Embed_SymbolPackage_Refused()
    {
        // Arrange: a copy of the package under the name of a symbol package
        using var fixture = new EmbedFixture();
        var symbols = fixture.Copy("x.1.0.0.snupkg");
        var before = File.ReadAllBytes(symbols);

        // Act and assert
        Assert.Throws<ArgumentException>(() => NupkgSbom.Embed(symbols, fixture.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() }));
        Assert.Equal(before, File.ReadAllBytes(symbols));
    }

    /// <summary>
    ///     Proves that a signed package is refused with SBM5007 and left intact.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_SignedPackage_ErrorSbm5007()
    {
        // Arrange: a package with a signature entry
        using var fixture = new EmbedFixture();
        EmbedFixture.AddEntry(fixture.Package, ".signature.p7s", "signature");
        var before = File.ReadAllBytes(fixture.Package);

        // Act
        var exception = Assert.Throws<SbomException>(() => NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions()));

        // Assert
        var error = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM5007", error.Code);
        Assert.Equal(SbomSeverity.Error, error.Severity);
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
        Assert.Empty(Directory.GetFiles(fixture.Folder, "*.tmp"));
    }
}
