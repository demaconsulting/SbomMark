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

using DemaConsulting.SbomMark.Tests.Generation;

namespace DemaConsulting.SbomMark.Tests;

/// <summary>
///     Keeps the example of the packaged API reference (the <c>ApiMarkLibraryDescription</c> of the core library
///     project, shown on the landing page of <c>api/api.md</c>) compiling and working: the test runs the same calls on
///     fixture files.
/// </summary>
public class ApiReferenceExampleTests
{
    /// <summary>
    ///     Proves that the calls of the landing-page example compile against the public API and work together:
    ///     generate the SBOM of a package, embed it, verify it, then load, check and list an SBOM.
    /// </summary>
    [Fact]
    public void ApiReferenceExample_GenerateEmbedVerifyLoadCheck_RunsAsDocumented()
    {
        // Arrange: a package, its restore data and the package folders, as the example names them
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);

        // Act: generate the SBOM of the package from the package and the restore data of its project
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            PackageFolders = [fixture.Packages],
            Timestamp = GenerationScenarios.Timestamp,
        });

        // Act: warnings and information come back as coded diagnostics
        var codes = new List<string>();
        foreach (var diagnostic in result.Diagnostics)
        {
            codes.Add(diagnostic.ToString());
        }

        // Act: embed the CycloneDX and SPDX SBOMs in the package and check that they still describe it
        NupkgSbom.Embed(package, result.Document, new SbomEmbedOptions());
        var findings = NupkgSbom.Verify(package);

        // Act: load an SBOM (the format is detected from the content), check it and list its components
        var sbomPath = Path.Combine(fixture.Root, "bom.cdx.json");
        result.Document.Save(sbomPath, SbomFormat.CycloneDx);
        var document = SbomDocument.Load(sbomPath);
        var problems = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] });
        var lines = new List<string>();
        foreach (var component in document.Components)
        {
            lines.Add(component.Name + " " + component.Version + " " + component.License);
        }

        // Assert: the package verifies, the document round-trips and the check ran
        Assert.Empty(findings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == SbomSeverity.Error);
        Assert.Equal(codes.Count, result.Diagnostics.Count);
        Assert.Equal(SbomFormat.CycloneDx, document.Format);
        Assert.Equal("Fixture.Lib", document.Subject?.Name);
        Assert.Equal(document.Components.Count, lines.Count);
        Assert.NotNull(problems);
    }
}
