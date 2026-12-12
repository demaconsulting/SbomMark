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

using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Generation;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Tests of the decorations that decision D37 adds: several decorations in one run, shared toolchain files with
///     variables, and the <c>linkage</c> key of decision D36.
/// </summary>
public class DecorationMultiAndLinkageTests
{
    /// <summary>
    ///     The first line of every test decoration.
    /// </summary>
    private const string Header = "schema: sbommark-decoration/1\n";

    /// <summary>
    ///     A shared toolchain file: a compiler with a version variable and a build edge from the subject.
    /// </summary>
    private const string Toolchain = Header + """
        variables:
          arm-version: "0.0.0"
        components:
          - id: arm-compiler
            name: Example ARM Compiler
            version: ${arm-version}
            kind: application
            supplier: { organization: Example Tools AB }
            license: LicenseRef-example-eula
            license-text: The Example ARM Compiler is licensed under the Example EULA.
        relationships:
          - { from: subject, type: depends-on, to: arm-compiler, scope: build }
        """;

    /// <summary>
    ///     Builds a package with a static library, a headers package and a shared library that matches the payload.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The package and its assets file.</returns>
    private static (string Package, string Assets) LinkagePackage(PackageFixture fixture)
    {
        const string metadata = "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>";
        fixture.AddCachedPackage("Contoso.Static", "1.0.0", metadata, new Dictionary<string, byte[]> { ["lib/native/x64/static.lib"] = NativePackageScenarios.StaticLibrary("s") });
        fixture.AddCachedPackage("Contoso.Headers", "1.0.0", metadata, new Dictionary<string, byte[]> { ["include/a.h"] = PackageFixture.Text("#pragma once") });
        var assets = fixture.Assets("Fixture.Lib")
            .Package("Contoso.Static", "1.0.0", ["lib/native/x64/static.lib"], direct: true)
            .Package("Contoso.Headers", "1.0.0", ["include/a.h"], direct: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec(
                "Fixture.Lib",
                "1.0.0",
                metadata,
                new Dictionary<string, string> { ["Contoso.Static"] = "1.0.0", ["Contoso.Headers"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");
        return (package, assets);
    }

    /// <summary>
    ///     Parses decoration text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="name">The source name.</param>
    /// <param name="variables">The variables, or null.</param>
    /// <returns>The decoration.</returns>
    private static SbomDecoration Parse(string text, string name, IReadOnlyDictionary<string, string>? variables = null) =>
        SbomDecoration.Parse(text, name, variables);

    /// <summary>
    ///     Proves that several decorations are applied in order: the shared toolchain file adds a compiler whose version
    ///     comes from a variable, the product file adds a component and an override that sees what the first one added,
    ///     and <see cref="SbomGenerationOptions.Decoration"/> applies before the list.
    /// </summary>
    [Fact]
    public void DecorationMultiAndLinkage_SeveralDecorations_AppliedInOrder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LinkagePackage(fixture);
        var options = Options(package, assets);
        var variables = new Dictionary<string, string> { ["arm-version"] = "9.60.2" };
        var first = Parse(Header + "overrides:\n  - { match: { name: Contoso.Headers }, supplier: { organization: Headers Corp } }\n", "first.yaml");
        var second = Parse(Toolchain, "toolchain.yaml", variables);
        var third = Parse(Header + """
            components:
              - id: flasher
                name: Example Flasher
                version: "3.0.0"
            overrides:
              - match: { name: Example ARM Compiler }
                license: LicenseRef-example-eula
                supplier: { organization: Example Tools Ltd }
            relationships:
              - { from: subject, type: depends-on, to: flasher, scope: build }
            """, "product.yaml");

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            Assets = options.Assets,
            PackageFolders = options.PackageFolders,
            Timestamp = options.Timestamp,
            Decoration = first,
            Decorations = [second, third],
        });
        var model = ModelOf(result);

        // Assert
        Assert.Equal("Headers Corp", Find(model, "Contoso.Headers").Supplier!.Name);
        var compiler = Find(model, "Example ARM Compiler");
        Assert.Equal("9.60.2", compiler.Version);
        Assert.Equal("Example Tools Ltd", compiler.Supplier!.Name);
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.To == compiler.Key && r.Scope == DependencyScope.Build);
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.To == Find(model, "Example Flasher").Key && r.Scope == DependencyScope.Build);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code.StartsWith("SBM40", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a component id that two files declare is SBM4006, whichever file comes first, and that the model of a
    ///     failed run is not returned.
    /// </summary>
    [Fact]
    public void DecorationMultiAndLinkage_DuplicateIdAcrossFiles_ThrowsSbm4006()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LinkagePackage(fixture);
        var options = Options(package, assets);

        // Act
        var ex = Assert.Throws<SbomException>(() => SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            Assets = options.Assets,
            PackageFolders = options.PackageFolders,
            Timestamp = options.Timestamp,
            Decorations = [Parse(Toolchain, "shared.yaml"), Parse(Header + "components:\n  - id: arm-compiler\n    name: Another Compiler\n", "product.yaml")],
        }));

        // Assert
        var diagnostic = Assert.Single(ex.Diagnostics);
        Assert.Equal("SBM4006", diagnostic.Code);
        Assert.Contains("'arm-compiler' is declared by shared.yaml and by product.yaml", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an override of the decoration sets the linkage with the basis <c>declared</c>, that it replaces an
    ///     inferred linkage, that <c>none</c> removes it, and that SPDX writes the link type.
    /// </summary>
    [Fact]
    public void DecorationMultiAndLinkage_LinkageOverride_DeclaredReplacesAndNoneRemoves()
    {
        // Arrange: Contoso.Static is inferred static, Contoso.Headers is inferred embedded-source
        using var fixture = new PackageFixture();
        var (package, assets) = LinkagePackage(fixture);
        var options = Options(package, assets);
        var plain = ModelOf(SbomGenerator.Generate(options));
        Assert.Equal("static", Find(plain, "Contoso.Static").Properties["sbommark:linkage"]);
        Assert.Equal("package-content", Find(plain, "Contoso.Static").Properties["sbommark:linkageBasis"]);

        // Act
        var model = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            Assets = options.Assets,
            PackageFolders = options.PackageFolders,
            Timestamp = options.Timestamp,
            Decoration = Parse(Header + """
                overrides:
                  - { match: { name: Contoso.Static }, linkage: dynamic }
                  - { match: { name: Contoso.Headers }, linkage: none }
                """, "linkage.yaml"),
        }));
        var (spdx, _) = SaveJson(model, SbomFormat.Spdx);

        // Assert
        Assert.Equal("dynamic", Find(model, "Contoso.Static").Properties["sbommark:linkage"]);
        Assert.Equal("declared", Find(model, "Contoso.Static").Properties["sbommark:linkageBasis"]);
        Assert.DoesNotContain("sbommark:linkage", Find(model, "Contoso.Headers").Properties.Keys);
        Assert.DoesNotContain("sbommark:linkageBasis", Find(model, "Contoso.Headers").Properties.Keys);
        string? Id(string name) => Text(SpdxPackage(spdx, name), "SPDXID");
        Assert.Single(SpdxRelationships(spdx, Id("Fixture.Lib"), "DYNAMIC_LINK", Id("Contoso.Static")));
        Assert.Single(SpdxRelationships(spdx, Id("Fixture.Lib"), "DEPENDS_ON", Id("Contoso.Headers")));
    }

    /// <summary>
    ///     Proves that a component that the decoration adds can state its linkage, and that the value is checked.
    /// </summary>
    [Fact]
    public void DecorationMultiAndLinkage_AddedComponentLinkage_RecordedAndValidated()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LinkagePackage(fixture);
        var options = Options(package, assets);
        var decoration = Parse(Header + """
            components:
              - id: vendor-lib
                name: Vendor Lib
                version: "2.0"
                linkage: static
            relationships:
              - { from: subject, type: depends-on, to: vendor-lib }
            """, "added.yaml");

        // Act
        var model = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            Assets = options.Assets,
            PackageFolders = options.PackageFolders,
            Timestamp = options.Timestamp,
            Decoration = decoration,
        }));
        var invalid = Assert.Throws<SbomException>(() => Parse(Header + "overrides:\n  - { match: { name: X }, linkage: sometimes }\n", "bad.yaml"));

        // Assert
        Assert.Equal("static", Find(model, "Vendor Lib").Properties["sbommark:linkage"]);
        Assert.Equal("declared", Find(model, "Vendor Lib").Properties["sbommark:linkageBasis"]);
        var diagnostic = Assert.Single(invalid.Diagnostics);
        Assert.Equal("SBM4009", diagnostic.Code);
        Assert.Contains("is not one of static, dynamic, embedded-source, none", diagnostic.Message, StringComparison.Ordinal);
    }
}
