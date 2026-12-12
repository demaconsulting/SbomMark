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

using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Tests of the linkage of the packages of a restore graph (decision D36): what is inferred from the content of a
///     package, what is not, and how both formats write it.
/// </summary>
public class LinkageTests
{
    /// <summary>
    ///     Proves that the rules apply to the packages of a restore graph too: a package with a static library below
    ///     <c>lib/native</c> is static, a package of headers only is embedded source, a managed package that is copied to the
    ///     payload gets no linkage, and a native package that has no library gets none; the basis is
    ///     <c>package-content</c>, SBM3039 counts the packages, and both formats write the link.
    /// </summary>
    [Fact]
    public void Linkage_RestoreGraph_InferredFromPackageContent()
    {
        // Arrange
        using var fixture = new PackageFixture();
        const string metadata = "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>";
        fixture.AddCachedPackage("Contoso.Static", "1.0.0", metadata, new Dictionary<string, byte[]> { ["lib/native/x64/static.lib"] = NativePackageScenarios.StaticLibrary("s") });
        fixture.AddCachedPackage("Contoso.Headers", "1.0.0", metadata, new Dictionary<string, byte[]> { ["include/a.h"] = PackageFixture.Text("#pragma once") });
        fixture.AddCachedPackage("Contoso.Managed", "1.0.0", metadata, new Dictionary<string, byte[]> { ["lib/net10.0/Managed.dll"] = PackageFixture.Binary("managed") });
        fixture.AddCachedPackage("Contoso.Docs", "1.0.0", metadata, new Dictionary<string, byte[]> { ["docs/readme.txt"] = PackageFixture.Text("x") });
        var assets = fixture.Assets("Fixture.Lib")
            .Package("Contoso.Static", "1.0.0", ["lib/native/x64/static.lib"], direct: true)
            .Package("Contoso.Headers", "1.0.0", ["include/a.h"], direct: true)
            .Package("Contoso.Managed", "1.0.0", ["lib/net10.0/Managed.dll"], direct: true)
            .Package("Contoso.Docs", "1.0.0", ["docs/readme.txt"], direct: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec(
                "Fixture.Lib",
                "1.0.0",
                metadata,
                new Dictionary<string, string>
                {
                    ["Contoso.Static"] = "1.0.0",
                    ["Contoso.Headers"] = "1.0.0",
                    ["Contoso.Managed"] = "1.0.0",
                    ["Contoso.Docs"] = "1.0.0",
                }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Managed.dll"] = PackageFixture.Binary("managed") },
            "Fixture.Lib.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);
        var (spdx, _) = SaveJson(model, SbomFormat.Spdx);
        var (cdx, _) = SaveJson(model, SbomFormat.CycloneDx);

        // Assert
        Assert.Equal("static", Find(model, "Contoso.Static").Properties["sbommark:linkage"]);
        Assert.Equal("package-content", Find(model, "Contoso.Static").Properties["sbommark:linkageBasis"]);
        Assert.Equal("embedded-source", Find(model, "Contoso.Headers").Properties["sbommark:linkage"]);

        // A managed assembly that is copied to the payload is a dependency, not a link
        Assert.DoesNotContain("sbommark:linkage", Find(model, "Contoso.Managed").Properties.Keys);
        Assert.DoesNotContain("sbommark:linkage", Find(model, "Contoso.Docs").Properties.Keys);
        Assert.Contains("2 occurrence", Assert.Single(result.Diagnostics, d => d.Code == "SBM3039").Message, StringComparison.Ordinal);

        // Both formats write the link
        string? Id(string name) => Text(SpdxPackage(spdx, name), "SPDXID");
        Assert.Single(SpdxRelationships(spdx, Id("Fixture.Lib"), "STATIC_LINK", Id("Contoso.Static")));
        Assert.Single(SpdxRelationships(spdx, Id("Fixture.Lib"), "DEPENDS_ON", Id("Contoso.Headers")));
        var component = AllCdxComponents(cdx).First(c => Text(c, "name") == "Contoso.Static");
        Assert.Equal(["static"], Properties(component, "sbommark:linkage"));
    }

    /// <summary>
    ///     Proves that a package without any native content or linkage evidence raises no linkage information, so that
    ///     the SBOM of an ordinary package is unchanged.
    /// </summary>
    [Fact]
    public void Linkage_OrdinaryPackage_NoLinkageAndNoInformation()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3039");
        Assert.DoesNotContain(ModelOf(result).Components.Values, c => c.Properties.ContainsKey("sbommark:linkage"));
    }
}
