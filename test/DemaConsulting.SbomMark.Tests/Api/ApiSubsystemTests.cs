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


using DemaConsulting.SbomMark.Tests.Corpus;
using DemaConsulting.SbomMark.Tests.Packaging;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Subsystem tests of the Api subsystem: the public document, view and diagnostic types working together.
/// </summary>
public class ApiSubsystemTests
{
    /// <summary>
    ///     Proves that the format is detected from the content: a CycloneDX file named like SPDX loads as CycloneDX.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Load_MisnamedCycloneDxFile_Detected()
    {
        // Arrange: a CycloneDX document saved under an SPDX file name
        var path = Path.Join(Path.GetTempPath(), $"misnamed-{Guid.NewGuid():N}.spdx.json");
        File.Copy(Fixture("Foreign", "hand-made-15.cdx.json"), path);
        try
        {
            // Act: load the file
            var document = SbomDocument.Load(path);

            // Assert: CycloneDX 1.5
            Assert.Equal(SbomFormat.CycloneDx, document.Format);
            Assert.Equal("1.5", document.FormatVersion);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that a save that drops data returns coded warnings.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Save_DroppedData_ReturnsCodedWarning()
    {
        // Arrange: a CycloneDX document with a service
        var document = SbomDocument.Load(Fixture("Foreign", "hand-made-15.cdx.json"));

        // Act: save it
        var diagnostics = Save(document, SbomFormat.Spdx).Diagnostics;

        // Assert: the service is reported as a coded warning
        var warning = Assert.Single(diagnostics, d => d.Code == "SBM2006" && d.Message.Contains("services"));
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
    }

    /// <summary>
    ///     Proves that invalid input is rejected with a coded exception.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Load_InvalidJson_ThrowsCodedException()
    {
        // Arrange: a stream with broken JSON
        using var stream = new MemoryStream("{\"bomFormat\": "u8.ToArray());

        // Act: load it
        var exception = Assert.Throws<SbomException>(() => SbomDocument.Load(stream));

        // Assert: one coded error
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM1002", diagnostic.Code);
        Assert.Equal(SbomSeverity.Error, diagnostic.Severity);
    }

    /// <summary>
    ///     Proves that the package entry point embeds both SBOMs of a document at their fixed paths and returns no error.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Package_Embed_AddsBothSbomsToPackage()
    {
        // Arrange: a package and the document that describes it
        using var fixture = new EmbedFixture();

        // Act
        var diagnostics = NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Assert: both SBOMs are in the package
        Assert.DoesNotContain(diagnostics, d => d.Severity == SbomSeverity.Error);
        var names = EmbedFixture.Entries(fixture.Package).Select(e => e.Name).ToList();
        Assert.Contains("_manifest/cyclonedx_1.6/manifest.cdx.json", names);
        Assert.Contains("_manifest/spdx_2.3/manifest.spdx.json", names);
    }

    /// <summary>
    ///     Proves that the package entry point reads the embedded SBOM back, and returns nothing for a package that
    ///     embeds none.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Package_ReadEmbedded_ReturnsDocumentOrNothing()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        Assert.Null(NupkgSbom.ReadEmbedded(fixture.Package));
        NupkgSbom.Embed(fixture.Package, fixture.Document, new SbomEmbedOptions());

        // Act
        var embedded = NupkgSbom.ReadEmbedded(fixture.Package);

        // Assert: the document of the package
        Assert.NotNull(embedded);
        Assert.Equal(fixture.Document.Subject?.Name, embedded.Subject?.Name);
    }

    /// <summary>
    ///     Proves that the package entry point verifies the payload against the embedded SBOMs and reports a change.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Package_Verify_ReportsDifferences()
    {
        // Arrange: a package with embedded SBOMs
        using var fixture = new VerifyFixture();
        Assert.Empty(NupkgSbom.Verify(fixture.Package));

        // Act: add a file that the SBOMs do not list
        fixture.Add("content/added.txt", "added");
        var findings = NupkgSbom.Verify(fixture.Package);

        // Assert: one coded error
        Assert.Contains(findings, f => f.Code == "SBM6003" && f.Severity == SbomSeverity.Error);
    }

    /// <summary>
    ///     Proves that the package entry point verifies the payload against a document that the caller supplies, and
    ///     reports a difference from it.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Package_Verify_SuppliedDocument_ReportsDifferences()
    {
        // Arrange: a package and the document that describes it
        using var fixture = new VerifyFixture();
        Assert.Empty(NupkgSbom.Verify(fixture.Package, fixture.Document));

        // Act: add a file that the supplied document does not list
        fixture.Add("content/added.txt", "added");
        var findings = NupkgSbom.Verify(fixture.Package, fixture.Document);

        // Assert: one coded error
        Assert.Contains(findings, f => f.Code == "SBM6003" && f.Severity == SbomSeverity.Error);
    }
    /// <summary>
    ///     Proves that the package entry point writes one file per requested format into the folder that the caller
    ///     names.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Package_Extract_WritesOneFilePerFormat()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var output = Path.Join(fixture.Folder, "sidecars");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.CycloneDx]);

        // Assert: only the requested format
        var files = Directory.GetFiles(output);
        var file = Assert.Single(files);
        Assert.EndsWith(".cdx.json", file, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the package entry point writes the SPDX file under the namespace base that the caller names, and
    ///     rejects an invalid base with a coded error without writing a file.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Package_Extract_NamespaceBase_WritesSpdxUnderBase()
    {
        // Arrange
        using var fixture = new VerifyFixture();
        var output = Path.Join(fixture.Folder, "based");
        var rejected = Path.Join(fixture.Folder, "rejected");

        // Act
        NupkgSbom.Extract(fixture.Package, output, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "https://example.com/api" });
        var exception = Assert.Throws<SbomException>(() =>
            NupkgSbom.Extract(fixture.Package, rejected, [SbomFormat.Spdx], new SbomExtractOptions { NamespaceBase = "https://example.com/api?x" }));

        // Assert: the namespace is under the base, and the invalid base wrote nothing
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(output))));
        Assert.StartsWith(
            "https://example.com/api/",
            json.RootElement.GetProperty("documentNamespace").GetString(),
            StringComparison.Ordinal);
        Assert.Equal("SBM3011", exception.Diagnostics[0].Code);
        Assert.False(Directory.Exists(rejected));
    }

    /// <summary>
    ///     Proves that the package entry point rejects a null argument and an empty package path without touching the
    ///     package.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Package_InvalidCall_RejectedWithoutTouchingPackage()
    {
        // Arrange
        using var fixture = new EmbedFixture();
        var before = File.ReadAllBytes(fixture.Package);

        // Act and assert: each bad call is an argument exception
        Assert.Throws<ArgumentNullException>(() => NupkgSbom.Embed(fixture.Package, null!, new SbomEmbedOptions()));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Embed(string.Empty, fixture.Document, new SbomEmbedOptions()));
        Assert.Throws<ArgumentException>(() => NupkgSbom.Verify(string.Empty));
        Assert.Throws<ArgumentException>(() => NupkgSbom.ReadEmbedded(string.Empty));

        // Assert: the package was not changed
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Proves that cyclic dependencies are exposed as references that a caller can traverse safely.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Components_CyclicDependencies_Exposed()
    {
        // Arrange: a document with a cycle, saved and loaded through the public API
        var bytes = Save(Document(CorpusModels.Cycle()), SbomFormat.CycloneDx).Bytes;
        var document = Load(bytes);

        // Act: traverse the graph from the subject, tracking the visited views
        var visited = new HashSet<ComponentInfo>();
        var stack = new Stack<ComponentInfo>([document.Subject!]);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (visited.Add(current))
            {
                foreach (var dependency in current.DependsOn)
                {
                    stack.Push(dependency);
                }
            }
        }

        // Assert: the traversal ends and reaches the subject and both cycle members
        Assert.Equal(["Cycle.A", "Cycle.B", "Demo.Cycle"], visited.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
    }
}
