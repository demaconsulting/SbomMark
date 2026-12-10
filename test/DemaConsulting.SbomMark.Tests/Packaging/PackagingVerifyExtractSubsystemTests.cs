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
    ///     Proves that extraction leaves the package as it was and that the sidecars load, save and verify again.
    /// </summary>
    [Fact]
    public void PackagingSubsystem_Extract_Sidecars_PackageUnchangedAndSidecarsRoundTrip()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var before = File.ReadAllBytes(fixture.Package);
        var output = Path.Combine(fixture.Folder, "sidecars");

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
}
