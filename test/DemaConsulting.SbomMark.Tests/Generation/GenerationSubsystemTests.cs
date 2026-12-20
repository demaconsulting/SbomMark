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
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Subsystem tests of the Generation subsystem: the units working together on fixture packages, restore data
///     and package folders.
/// </summary>
public class GenerationSubsystemTests
{
    /// <summary>
    ///     Proves that an assets file without target frameworks is rejected with SBM3002.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_ExtraAssetsWithoutTfm_ErrorSbm3002()
    {
        // Arrange: a valid scenario with an extra, unbound assets file
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Timestamp = Timestamp,
            Assets =
            [
                new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = assets },
            ],
        };

        // Act: generate
        var exception = Assert.Throws<SbomException>(() => SbomGenerator.Generate(options));

        // Assert: the unbound file is the only error
        Assert.Equal(["SBM3002"], exception.Diagnostics.Select(d => d.Code));
    }

    /// <summary>
    ///     Proves that a bound target that the assets file lacks is rejected with SBM3002.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_BoundTargetMissing_ErrorSbm3002()
    {
        // Arrange: bind a framework that the file does not have
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);

        // Act
        var exception = Assert.Throws<SbomException>(() => SbomGenerator.Generate(Options(package, assets, "net8.0")));

        // Assert
        Assert.Contains(exception.Diagnostics, d => d.Code == "SBM3002" && d.Message.Contains("net8.0"));
    }

    /// <summary>
    ///     Proves that a missing assets file is rejected with SBM3001.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_MissingAssetsFile_ErrorSbm3001()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, _) = DeclaredDependencies(fixture);

        // Act
        var exception = Assert.Throws<SbomException>(() => SbomGenerator.Generate(Options(package, Path.Join(fixture.Root, "missing.json"))));

        // Assert
        Assert.Equal("SBM3001", exception.Diagnostics[0].Code);
    }

    /// <summary>
    ///     Proves that the graph is the union over the target frameworks and that each package records its frameworks.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_MultiTfmAssets_UnionWithTfmProperty()
    {
        // Arrange: one package for both frameworks, one only for net8.0
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Both.Pkg", "1.0.0", "<authors>A</authors><license type=\"expression\">MIT</license>");
        fixture.AddCachedPackage("Only.Net8", "1.0.0", "<authors>A</authors><license type=\"expression\">MIT</license>");
        var assets = fixture.Assets("Fixture.Multi", "net8.0", "net10.0")
            .Package("Both.Pkg", "1.0.0", direct: true)
            .Package("Only.Net8", "1.0.0", direct: true, frameworks: ["net8.0"])
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.multi.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Multi", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["Both.Pkg"] = "1.0.0", ["Only.Net8"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Multi.dll"] = PackageFixture.Binary("multi") },
            "Fixture.Multi.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets, "net8.0", "net10.0")));

        // Assert: the union holds both packages with their frameworks
        Assert.Equal("net10.0,net8.0", Find(model, "Both.Pkg").Properties["sbommark:targetFrameworks"]);
        Assert.Equal("net8.0", Find(model, "Only.Net8").Properties["sbommark:targetFrameworks"]);
    }

    /// <summary>
    ///     Proves that a nuspec dependency that the restore graph does not satisfy is warned about (SBM3014) and
    ///     recorded with unknown completeness and its range.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_NuspecDependencyNotInAssets_UnknownAndWarned()
    {
        // Arrange: the nuspec declares a package that the assets do not know
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var package = fixture.WriteNupkg(
            "stale.1.0.0.nupkg",
            PackageFixture.Nuspec("Stale", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["Declared.Pkg"] = "1.0.0", ["Not.In.Assets"] = "[2.0.0, 3.0.0)" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Stale.dll"] = PackageFixture.Binary("stale") },
            "Stale.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert: the warning, and the unknown component with its range
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3014" && d.Message.Contains("Not.In.Assets"));
        var unmatched = Find(ModelOf(result), "Not.In.Assets");
        Assert.Equal(Completeness.Unknown, unmatched.DependencyCompleteness);
        Assert.Equal("[2.0.0, 3.0.0)", unmatched.Properties["sbommark:versionRange"]);
    }

    /// <summary>
    ///     Proves that a nuget.org package gets its distribution URL and SHA-512 from the local data.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_NuGetOrgPackage_DistributionUrlAndSha512()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: the flat container URL, the hash and the file name
        var declared = Find(model, "Declared.Pkg");
        Assert.Equal("https://api.nuget.org/v3-flatcontainer/declared.pkg/1.0.0/declared.pkg.1.0.0.nupkg", declared.Distribution?.Url);
        Assert.NotNull(declared.Hashes[HashAlgorithmId.Sha512]);
        Assert.Equal(128, declared.Hashes[HashAlgorithmId.Sha512]!.Length);
        Assert.Equal("declared.pkg.1.0.0.nupkg", declared.FileName);
        Assert.Equal("pkg:nuget/Declared.Pkg@1.0.0", declared.Purl);
    }

    /// <summary>
    ///     Proves that a package from a private feed gets a repository URL qualifier and no distribution URL.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_PrivateFeedPackage_RepositoryUrlQualifierNoDistributionUrl()
    {
        // Arrange: the dependency came from a private feed
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Private.Pkg", "1.0.0", "<authors>A</authors><license type=\"expression\">MIT</license>", source: "https://feed.example.org/v3/index.json");
        var assets = fixture.Assets("Fixture.Private").Package("Private.Pkg", "1.0.0", direct: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.private.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Private", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["Private.Pkg"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Private.dll"] = PackageFixture.Binary("private") },
            "Fixture.Private.nuspec");

        // Act
        var component = Find(ModelOf(SbomGenerator.Generate(Options(package, assets))), "Private.Pkg");

        // Assert
        Assert.Null(component.Distribution);
        Assert.Equal("pkg:nuget/Private.Pkg@1.0.0?repository_url=https:%2F%2Ffeed.example.org%2Fv3%2Findex.json", component.Purl);
    }

    /// <summary>
    ///     Proves that a license URL of the curated table is concluded (with its provenance), not declared.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_OpensourceOrgUrl_ConcludedNotDeclared()
    {
        // Arrange: the dependency names its license only by a URL
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Url.Pkg", "1.0.0", "<authors>A</authors><licenseUrl>https://opensource.org/licenses/MIT</licenseUrl>");
        var assets = fixture.Assets("Fixture.Url").Package("Url.Pkg", "1.0.0", direct: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.url.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Url", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["Url.Pkg"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Url.dll"] = PackageFixture.Binary("url") },
            "Fixture.Url.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));
        var component = Find(ModelOf(result), "Url.Pkg");

        // Assert: concluded MIT with the url-table provenance; declared stays NOASSERTION; information diagnostic
        Assert.Equal(LicenseValue.NoAssertion, component.DeclaredLicense);
        Assert.Equal("MIT", component.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.UrlTable, component.ConcludedProvenance);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3005" && d.Severity == SbomSeverity.Info);
    }

    /// <summary>
    ///     Proves that a license file becomes a content-hashed LicenseRef with the text from the package folder.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_LicenseFile_TextFromPackageFolder()
    {
        // Arrange: a dependency with a license file
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "File.Pkg",
            "1.0.0",
            "<authors>A</authors><license type=\"file\">LICENSE.txt</license>",
            new Dictionary<string, byte[]> { ["LICENSE.txt"] = PackageFixture.Text("Fixture License\r\n\r\nUse it freely.\r\n") });
        var assets = fixture.Assets("Fixture.File").Package("File.Pkg", "1.0.0", direct: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.file.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.File", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["File.Pkg"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.File.dll"] = PackageFixture.Binary("file") },
            "Fixture.File.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: a content-hashed reference whose text is the LF-normalized file
        var component = Find(model, "File.Pkg");
        var id = component.DeclaredLicense.ToString();
        Assert.StartsWith("LicenseRef-sbommark-File.Pkg-", id, StringComparison.Ordinal);
        Assert.Equal(12, id.Substring(id.LastIndexOf('-') + 1).Length);
        Assert.Equal(LicenseFileText, model.ExtractedLicenses[id].Text);
    }

    /// <summary>
    ///     Proves that a file-type NuGet license (<c>&lt;license type="file"&gt;licenses\LICENSE.txt</c>) of a
    ///     build-only package is recorded by both formats as the same license reference with the same text: SPDX as the
    ///     <c>LicenseRef</c> of the package, CycloneDX as a license object named after that reference with the text
    ///     attached.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_FileLicense_RecordedInBothFormats()
    {
        // Arrange: an analyzer package that ships its license in a subfolder, named with a backslash as NuGet does
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        fixture.AddCachedPackage(
            "SonarAnalyzer.CSharp",
            "10.0.0",
            "<authors>Analyzer Authors</authors><license type=\"file\">licenses\\LICENSE.txt</license><developmentDependency>true</developmentDependency>",
            new Dictionary<string, byte[]>
            {
                ["analyzers/dotnet/cs/SonarAnalyzer.dll"] = PackageFixture.Binary("analyzer"),
                ["licenses/LICENSE.txt"] = PackageFixture.Text("Analyzer License\r\n"),
            });
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [Path.Join(Path.GetDirectoryName(Path.GetFullPath(assets))!, "packages")],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            IncludeBuildDependencies = true,
        });
        var id = Find(ModelOf(result), "SonarAnalyzer.CSharp").DeclaredLicense.ToString();

        // Act: write both formats
        var cycloneDx = Path.Join(fixture.Root, "out.cdx.json");
        var spdx = Path.Join(fixture.Root, "out.spdx.json");
        result.Document.Save(cycloneDx, SbomFormat.CycloneDx);
        result.Document.Save(spdx, SbomFormat.Spdx);
        var cdxLicense = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(cycloneDx))!["components"]!.AsArray()
            .Single(c => (string?)c!["name"] == "SonarAnalyzer.CSharp")!["licenses"]!.AsArray().Single()!["license"]!;
        var spdxPackage = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(spdx))!["packages"]!.AsArray()
            .Single(p => (string?)p!["name"] == "SonarAnalyzer.CSharp")!;

        // Assert: the same reference and the same text in both
        Assert.StartsWith("LicenseRef-sbommark-SonarAnalyzer.CSharp-", id, StringComparison.Ordinal);
        Assert.Equal(id, (string?)cdxLicense["name"]);
        Assert.Equal("Analyzer License\n", (string?)cdxLicense["text"]!["content"]);
        Assert.Equal(id, (string?)spdxPackage["licenseDeclared"]);
    }

    /// <summary>
    ///     Proves that a missing license file gives NOASSERTION and SBM3015.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_LicenseFileMissing_WarnsSbm3015()
    {
        // Arrange: the nuspec names a license file that the package folder lacks
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Gone.Pkg", "1.0.0", "<authors>A</authors><license type=\"file\">LICENSE.txt</license>");
        var assets = fixture.Assets("Fixture.Gone").Package("Gone.Pkg", "1.0.0", direct: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.gone.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Gone", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["Gone.Pkg"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Gone.dll"] = PackageFixture.Binary("gone") },
            "Fixture.Gone.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        Assert.Equal(LicenseValue.NoAssertion, Find(ModelOf(result), "Gone.Pkg").DeclaredLicense);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3015");
    }

    /// <summary>
    ///     Proves that a dependency's supplier is inferred from its authors and its manufacturer carries the project
    ///     URL.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Dependency_SupplierInferredManufacturerUrl()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var declared = Find(ModelOf(SbomGenerator.Generate(Options(package, assets))), "Declared.Pkg");

        // Assert
        Assert.Equal("Declared Authors", declared.Supplier?.Name);
        Assert.Equal(ValueSource.Inferred, declared.Supplier?.Source);
        Assert.Equal("https://example.org/declared", declared.Manufacturer?.Url);
    }

    /// <summary>
    ///     Generates a package whose nuspec and whose one direct dependency have comma-separated authors.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="supplier">The supplier option of the generation, or null.</param>
    /// <returns>The generation result.</returns>
    private static SbomGenerationResult GenerateWithCommaAuthors(PackageFixture fixture, string? supplier = null)
    {
        fixture.AddCachedPackage(
            "Comma.Pkg",
            "6.1.0",
            "<authors>Contoso,Alexander Rose,graphql-dotnet</authors><license type=\"expression\">MIT</license><projectUrl>https://example.org/comma</projectUrl>",
            new Dictionary<string, byte[]> { ["lib/net10.0/Comma.Pkg.dll"] = PackageFixture.Binary("comma") });
        var assets = fixture.Assets("Fixture.Lib")
            .Package("Comma.Pkg", "6.1.0", ["lib/net10.0/Comma.Pkg.dll"], direct: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec(
                "Fixture.Lib",
                "1.0.0",
                "<authors>Alpha,Beta</authors><license type=\"expression\">MIT</license><projectUrl>https://example.org/lib</projectUrl>",
                new Dictionary<string, string> { ["Comma.Pkg"] = "6.1.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");
        var options = Options(package, assets);
        return SbomGenerator.Generate(supplier == null ? options : new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            PackageFolders = options.PackageFolders,
            Assets = options.Assets,
            Timestamp = options.Timestamp,
            Supplier = supplier,
        });
    }

    /// <summary>
    ///     Proves that comma-separated authors give a supplier and a manufacturer that are a list of names joined by a
    ///     comma and a space, still inferred, in the model and in both written formats, with the project URL kept.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Dependency_CommaSeparatedAuthors_SupplierAndManufacturerJoinedWithCommaSpace()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var result = GenerateWithCommaAuthors(fixture);
        var dependency = Find(ModelOf(result), "Comma.Pkg");

        // Assert: the model
        Assert.Equal("Contoso, Alexander Rose, graphql-dotnet", dependency.Supplier?.Name);
        Assert.Equal("Contoso, Alexander Rose, graphql-dotnet", dependency.Manufacturer?.Name);
        Assert.Equal(ValueSource.Inferred, dependency.Supplier?.Source);
        Assert.Equal(ValueSource.Inferred, dependency.Manufacturer?.Source);
        Assert.Equal("https://example.org/comma", dependency.Manufacturer?.Url);

        // Assert: both formats carry the text, and neither carries the original
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            var text = Encoding.UTF8.GetString(Corpus.TestSupport.Save(result.Document, format).Bytes);
            Assert.Contains("Contoso, Alexander Rose, graphql-dotnet", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Contoso,Alexander", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the subject supplier that is inferred from comma-separated nuspec authors is the same list.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Subject_CommaSeparatedAuthors_SupplierJoinedWithCommaSpace()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var subject = SubjectOf(ModelOf(GenerateWithCommaAuthors(fixture)));

        // Assert
        Assert.Equal("Alpha, Beta", subject.Supplier?.Name);
        Assert.Equal("Alpha, Beta", subject.Manufacturer?.Name);
    }

    /// <summary>
    ///     Proves that a supplier that the caller gives is used as given, even with commas.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Subject_SupplierOptionWithCommas_Unchanged()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var subject = SubjectOf(ModelOf(GenerateWithCommaAuthors(fixture, "Contoso,Inc.")));

        // Assert
        Assert.Equal("Contoso,Inc.", subject.Supplier?.Name);
        Assert.Equal("Contoso,Inc.", subject.Manufacturer?.Name);
    }

    /// <summary>
    ///     Proves that the subject supplier that repeats the package id is warned about (SBM3006).
    /// </summary>
    [Fact]
    public void GenerationSubsystem_SupplierEqualsPackageId_WarnsSbm3006()
    {
        // Arrange: a nuspec whose authors are the package id
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var package = fixture.WriteNupkg(
            "same.1.0.0.nupkg",
            PackageFixture.Nuspec("Same.Name", "1.0.0", "<authors>Same.Name</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/Same.Name.dll"] = PackageFixture.Binary("same") },
            "Same.Name.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3006");
    }

    /// <summary>
    ///     Proves that a subject supplier that repeats the project name of the assets file (which differs from the
    ///     package id) is warned about (SBM3006), and that the message names the project name condition.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_SupplierEqualsAssetsProjectName_WarnsSbm3006()
    {
        // Arrange: a nuspec whose authors are the project name of the assets file ("Fixture.Lib"), not the package id
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var package = fixture.WriteNupkg(
            "distinct.1.0.0.nupkg",
            PackageFixture.Nuspec("Distinct.Id", "1.0.0", "<authors>Fixture.Lib</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/Distinct.Id.dll"] = PackageFixture.Binary("distinct") },
            "Distinct.Id.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == "SBM3006");
        Assert.Contains("project name", diagnostic.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that a PE file is classified as executable.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_PeFile_Executable()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: the DLL is a binary executable, the nuspec is text
        var dll = model.Files["file:lib/net10.0/Fixture.Lib.dll"];
        Assert.True(dll.Classification.Executable);
        Assert.False(model.Files["file:Fixture.Lib.nuspec"].Classification.Executable);
    }

    /// <summary>
    ///     Proves that a package component is an archive with a defined structure and the subject is too.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_NupkgComponent_ArchiveStructured()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert
        foreach (var component in new[] { Find(model, "Declared.Pkg"), SubjectOf(model) })
        {
            Assert.True(component.Classification.Archive);
            Assert.True(component.Classification.Structured);
            Assert.False(component.Classification.Executable);
        }
    }

    /// <summary>
    ///     Proves that the packages reached through a project reference are classified like any other package.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_ProjectReferencePackages_ClassifiedLikeOthers()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: the packages that the project brings are shipped and own their payload files
        foreach (var name in new[] { "Antlr4.Runtime.Standard", "Microsoft.Extensions.FileSystemGlobbing", "Mono.Cecil" })
        {
            var component = Find(model, name);
            Assert.Equal([DependencyScope.Runtime], Scopes(model, component));
            Assert.True(ContainsFile(model, component, $"tools/net10.0/any/{name}.dll"));
        }
    }

    /// <summary>
    ///     Proves that an analyzer package is recorded with build scope, and a source-only package as embedded source.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Analyzer_BuildScope()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert
        Assert.Equal([DependencyScope.Build], Scopes(model, Find(model, "SonarAnalyzer.CSharp")));
        Assert.Equal([DependencyScope.Build], Scopes(model, Find(model, "Microsoft.SourceLink.GitHub")));
        var polyfill = Find(model, "Polyfill");
        Assert.Equal([DependencyScope.Runtime], Scopes(model, polyfill));
        Assert.Equal("embedded-source", polyfill.Properties["sbommark:linkage"]);
    }

    /// <summary>
    ///     Proves that direct and transitive dependencies are both recorded, and the graph tells them apart.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_DirectVsTransitive_FromGraph()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: the subject depends on the direct package only; the transitive one hangs off it
        var subject = SubjectOf(model);
        var declared = Find(model, "Declared.Pkg");
        var transitive = Find(model, "Declared.Transitive");
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.To == declared.Key && r.Kind == RelationshipKind.DependsOn);
        Assert.DoesNotContain(model.Relationships, r => r.From == subject.Key && r.To == transitive.Key);
        Assert.Contains(model.Relationships, r => r.From == declared.Key && r.To == transitive.Key && r.Scope == DependencyScope.Runtime);
        Assert.Equal(Completeness.Complete, transitive.DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that build-time packages are included by default.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_BuildDependencies_DefaultIncluded()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert: the analyzer is in the model and no SBM3013 is reported
        Assert.Contains(ModelOf(result).Components.Values, c => c.Name == "Analyzer.Pkg");
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3013");
    }

    /// <summary>
    ///     Proves that turning the option off omits build-time packages and names them in SBM3013.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_BuildDependenciesOff_NamesThemInSbm3013()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            IncludeBuildDependencies = false,
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: the three build tools are left out and named; the shipped packages remain
        var model = ModelOf(result);
        Assert.DoesNotContain(model.Components.Values, c => c.Name is "SonarAnalyzer.CSharp" or "Microsoft.SourceLink.GitHub");
        Assert.Contains(model.Components.Values, c => c.Name == "Mono.Cecil");
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == "SBM3013");
        Assert.Contains("SonarAnalyzer.CSharp", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("Microsoft.SourceLink.GitHub", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a packable project reference becomes a NuGet dependency with the version actually built, not
    ///     the range of the nuspec.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_PackableReference_BuiltVersionNotRange()
    {
        // Arrange: a library that references a packable project; the nuspec range is open
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("Fixture.App").Project("Fixture.Shared", "2.5.0", ["Fixture.Shared.dll"]).Write();
        var package = fixture.WriteNupkg(
            "fixture.app.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.App", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["Fixture.Shared"] = "2.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.App.dll"] = PackageFixture.Binary("app") },
            "Fixture.App.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: a NuGet component with the built version, depended on at runtime
        var shared = Find(model, "Fixture.Shared");
        Assert.Equal("pkg:nuget/Fixture.Shared@2.5.0", shared.Purl);
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.To == shared.Key && r.Kind == RelationshipKind.DependsOn && r.Scope == DependencyScope.Runtime);
    }

    /// <summary>
    ///     Proves that a bundled internal project is a first-party component with the provenance property, the
    ///     release version and no NuGet purl.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_BundledInternalProject_FirstPartyProvenanceProperty()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert
        var core = Find(model, "Fixture.Core");
        Assert.Equal("pkg:generic/Fixture.Core@1.2.3", core.Purl);
        Assert.Equal("1.2.3", core.Version);
        Assert.Equal("built-from-source", core.Properties["sbommark:provenance"]);
        Assert.Equal("DEMA Consulting", core.Supplier?.Name);
        Assert.Equal("MIT", core.DeclaredLicense.ToString());
        Assert.True(ContainsFile(model, core, "tools/net10.0/any/Fixture.Core.dll"));
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.To == core.Key && r.Kind == RelationshipKind.Contains);
    }

    /// <summary>
    ///     Proves that the subject is never its own dependency and no component has the version 0.0.0.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_SubjectNeverItsOwnDependency()
    {
        // Arrange: the assets file lists the project itself as a project entry
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("Fixture.Self").Project("Fixture.Self", "0.0.0", ["Fixture.Self.dll"]).Write();
        var package = fixture.WriteNupkg(
            "fixture.self.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Self", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Self.dll"] = PackageFixture.Binary("self") },
            "Fixture.Self.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert
        Assert.Single(model.Components);
        Assert.All(model.Relationships, r => Assert.NotEqual(r.From, r.To));
        Assert.DoesNotContain(model.Components.Values, c => c.Version == "0.0.0");
    }

    /// <summary>
    ///     Proves that a published project that was never given a version is reported (SBM3017), not written as 0.0.0.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_UnresolvedVersion_WarnsSbm3017()
    {
        // Arrange: a packable project reference with the default version 0.0.0
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("Fixture.App").Project("Fixture.Shared", "0.0.0", ["Fixture.Shared.dll"]).Write();
        var package = fixture.WriteNupkg(
            "fixture.app.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.App", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["Fixture.Shared"] = "0.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.App.dll"] = PackageFixture.Binary("app") },
            "Fixture.App.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3017" && d.Message.Contains("Fixture.Shared"));
        Assert.Null(Find(ModelOf(result), "Fixture.Shared").Version);
    }

    /// <summary>
    ///     Proves that sibling packages of one release give the same component the same identity: a published
    ///     project that is bundled has its real package identity in the SBOM of the package that bundles it.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_SiblingSboms_SameIdentityForSameComponent()
    {
        // Arrange: the tool bundles Fixture.Core, which is published in the same release
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            PublishedProjects = ["Fixture.Core"],
        };

        // Act: the tool SBOM, and the identity that the library package itself would give Fixture.Core
        var model = ModelOf(SbomGenerator.Generate(options));
        var core = Find(model, "Fixture.Core");

        // Assert: the real package identity, contained by the subject
        Assert.Equal("pkg:nuget/Fixture.Core@1.2.3", core.Purl);
        Assert.Equal("pkg:nuget/fixture.core@1.2.3", core.Key);
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.To == core.Key && r.Kind == RelationshipKind.Contains);
        Assert.Equal("built-from-source", core.Properties["sbommark:provenance"]);
    }

    /// <summary>
    ///     Proves that every DLL of a package that bundles project references maps to a component.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_BundledProjectReferenceDlls_EachMapsToComponent()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);

        // Assert: every shipped binary has a container, and nothing is unattributed
        var binaries = model.Files.Values.Where(f => f.Classification.Executable is true).ToList();
        Assert.Equal(5, binaries.Count);
        foreach (var binary in binaries)
        {
            Assert.Contains(model.Relationships, r => r.Kind == RelationshipKind.Contains && r.To == binary.Key && model.Components.ContainsKey(r.From));
        }

        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that a binary that no component accounts for is warned about (SBM3016).
    /// </summary>
    [Fact]
    public void GenerationSubsystem_UnattributedDll_WarnsSbm3016()
    {
        // Arrange: a stray DLL that no dependency and no project of the package owns
        using var fixture = new PackageFixture();
        var (_, assets) = ToolBundlingProjectReferences(fixture);
        var package = fixture.WriteNupkg(
            "stray.1.0.0.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Tool", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/DemaConsulting.Fixture.Tool.dll"] = PackageFixture.Binary("tool"),
                ["tools/net10.0/any/Stray.Library.dll"] = PackageFixture.Binary("stray"),
            },
            "DemaConsulting.Fixture.Tool.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert: the stray DLL is named and stays under the subject
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == "SBM3016");
        Assert.Contains("Stray.Library.dll", diagnostic.Message, StringComparison.Ordinal);
        var model = ModelOf(result);
        Assert.True(ContainsFile(model, SubjectOf(model), "tools/net10.0/any/Stray.Library.dll"));
    }

    /// <summary>
    ///     Proves that a project whose <c>AssemblyName</c> differs from its package id and project name is not reported
    ///     for its own binary (SBM3016) when the build gives the assembly name, and that without it the binary is
    ///     reported, as before.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_CustomAssemblyName_OwnBinaryAttributed()
    {
        // Arrange: a tool package whose binary is named after neither the package id nor the project, with a satellite
        using var fixture = new PackageFixture();
        var (_, assets) = ToolBundlingProjectReferences(fixture);
        var package = fixture.WriteNupkg(
            "custom.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Tool", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/Custom.Cli.dll"] = PackageFixture.Binary("custom-cli"),
                ["tools/net10.0/any/de/Custom.Cli.resources.dll"] = PackageFixture.Binary("custom-cli-de"),
            },
            "DemaConsulting.Fixture.Tool.nuspec");
        var without = Options(package, assets);
        var with = new SbomGenerationOptions
        {
            PackagePath = without.PackagePath,
            PackageFolders = without.PackageFolders,
            Assets = without.Assets,
            Timestamp = without.Timestamp,
            AssemblyNames = ["Custom.Cli"],
        };

        // Act
        var before = SbomGenerator.Generate(without);
        var after = SbomGenerator.Generate(with);

        // Assert: both binaries are reported without the assembly name, and none with it
        Assert.Contains(before.Diagnostics, d => d.Code == "SBM3016" && d.Message.Contains("Custom.Cli.dll", StringComparison.Ordinal));
        Assert.DoesNotContain(after.Diagnostics, d => d.Code == "SBM3016");
        var model = ModelOf(after);
        Assert.True(ContainsFile(model, SubjectOf(model), "tools/net10.0/any/Custom.Cli.dll"));
    }

    /// <summary>
    ///     Proves that a bundled project reference whose assembly name differs from its project name is attributed
    ///     with the assembly names of its restore entry, without any option, and stays under its own component.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_BundledProjectWithCustomAssemblyName_Attributed()
    {
        // Arrange: Fixture.Core is built as Fixture.Engine.dll, and the tool ships it
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("DemaConsulting.Fixture.Tool")
            .Project("Fixture.Core", "1.2.3", ["Fixture.Engine.dll"])
            .Write();
        var package = fixture.WriteNupkg(
            "bundled.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Tool", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/DemaConsulting.Fixture.Tool.dll"] = PackageFixture.Binary("tool"),
                ["tools/net10.0/any/Fixture.Engine.dll"] = PackageFixture.Binary("engine"),
            },
            "DemaConsulting.Fixture.Tool.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert: no unattributed binary, and the assembly is a file of the bundled project
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
        var model = ModelOf(result);
        Assert.True(ContainsFile(model, Find(model, "Fixture.Core"), "tools/net10.0/any/Fixture.Engine.dll"));
    }

    /// <summary>
    ///     Proves that the native binaries of a package map to the dependency components that bring them.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_NativeBinaries_MapToTheirPackages()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = NativeBinaries(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);

        // Assert: the managed and native files of each package belong to it
        var onnx = Find(model, "Microsoft.ML.OnnxRuntime");
        var portAudio = Find(model, "PortAudioSharp2");
        Assert.True(ContainsFile(model, onnx, "tools/net10.0/any/Microsoft.ML.OnnxRuntime.dll"));
        Assert.True(ContainsFile(model, onnx, "tools/net10.0/any/runtimes/win-x64/native/onnxruntime.dll"));
        Assert.True(ContainsFile(model, onnx, "tools/net10.0/any/runtimes/linux-x64/native/libonnxruntime.so"));
        Assert.True(ContainsFile(model, portAudio, "tools/net10.0/any/runtimes/win-x64/native/portaudio.dll"));
        Assert.True(model.Files["file:tools/net10.0/any/runtimes/linux-x64/native/libonnxruntime.so"].Classification.Executable);
        foreach (var binary in model.Files.Values.Where(f => f.Classification.Executable is true))
        {
            Assert.Contains(model.Relationships, r => r.Kind == RelationshipKind.Contains && r.To == binary.Key);
        }

        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that the license file text and the NOTICE text of a redistributed package are recorded offline.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_LicenseFileAndNoticeFile_TextsRecorded()
    {
        // Arrange: a bundled package with a license file and a NOTICE file
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "Bundled.Pkg",
            "1.0.0",
            "<authors>A</authors><license type=\"file\">LICENSE.txt</license>",
            new Dictionary<string, byte[]>
            {
                ["LICENSE.txt"] = PackageFixture.Text("Bundled License\n"),
                ["NOTICE.txt"] = PackageFixture.Text("Bundled notice text\n"),
                ["lib/net10.0/Bundled.Pkg.dll"] = PackageFixture.Binary("bundled"),
            });
        var assets = fixture.Assets("Fixture.Bundle").Package("Bundled.Pkg", "1.0.0", ["lib/net10.0/Bundled.Pkg.dll"], direct: true, suppress: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.bundle.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Bundle", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Fixture.Bundle.dll"] = PackageFixture.Binary("bundle"),
                ["lib/net10.0/Bundled.Pkg.dll"] = PackageFixture.Binary("bundled"),
            },
            "Fixture.Bundle.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert
        var component = Find(model, "Bundled.Pkg");
        Assert.Equal("Bundled notice text", component.NoticeText);
        Assert.Equal("Bundled License\n", model.ExtractedLicenses[component.DeclaredLicense.ToString()].Text);
    }

    /// <summary>
    ///     Proves that the timestamp precedence honors NuGet's deterministic timestamp before SOURCE_DATE_EPOCH, and
    ///     the explicit timestamp before both.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_DeterministicTimestampEpoch_UsedBeforeSourceDateEpoch()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var previous = Environment.GetEnvironmentVariable("SOURCE_DATE_EPOCH");
        try
        {
            Environment.SetEnvironmentVariable("SOURCE_DATE_EPOCH", "100");

            // Act: the deterministic timestamp, then none (the environment), then "true" (ignored), then explicit
            DateTimeOffset? Generate(string? timestamp, string? deterministic) =>
                SbomGenerator.Generate(new SbomGenerationOptions
                {
                    PackagePath = package,
                    PackageFolders = [fixture.Packages],
                    Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
                    Timestamp = timestamp,
                    DeterministicTimestamp = deterministic,
                }).Document.Timestamp;

            // Assert
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), Generate(null, "1700000000"));
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(100), Generate(null, null));
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(100), Generate(null, "true"));
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), Generate("2023-11-14T22:13:20.999Z", "1700000001"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SOURCE_DATE_EPOCH", previous);
        }
    }

    /// <summary>
    ///     Proves that an invalid timestamp is rejected with SBM3009.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_InvalidTimestamp_ErrorSbm3009()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = "yesterday",
        };

        // Act / Assert
        Assert.Equal("SBM3009", Assert.Throws<SbomException>(() => SbomGenerator.Generate(options)).Diagnostics[0].Code);
    }

    /// <summary>
    ///     Proves that the creation information records the author organization with URL and email, the tool, the
    ///     lifecycle and the generation context.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_CreationInfo_AuthorUrlAndContext()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            Author = "Fixture Author",
            AuthorUrl = "https://example.org/author",
            AuthorEmail = "sbom@example.org",
        };

        // Act
        var creation = ModelOf(SbomGenerator.Generate(options)).Creation;

        // Assert
        var author = Assert.Single(creation.Organizations);
        Assert.Equal("Fixture Author", author.Name);
        Assert.Equal("https://example.org/author", author.Url);
        Assert.Equal("sbom@example.org", author.Email);
        Assert.Equal("SbomMark", Assert.Single(creation.Tools).Name);
        Assert.Equal(LifecyclePhase.Build, creation.Lifecycle);
        Assert.Equal("Generated during dotnet pack from the produced package fixture.lib.1.0.0.nupkg", creation.Context);
    }

    /// <summary>
    ///     Proves that the concluded license has a basis: none for a third party by default, the declared license
    ///     with the declared-copy provenance when the caller opts in, and first-party for the subject.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_ConcludedLicense_OnlyWithBasis()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);

        // Act
        var defaults = ModelOf(SbomGenerator.Generate(Options(package, assets)));
        var optedIn = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConcludeFromDeclared = true,
        }));

        // Assert
        Assert.Equal(LicenseValue.NoAssertion, Find(defaults, "Declared.Pkg").ConcludedLicense);
        Assert.Equal("Apache-2.0", Find(optedIn, "Declared.Pkg").ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.DeclaredCopy, Find(optedIn, "Declared.Pkg").ConcludedProvenance);
        Assert.Equal(LicenseProvenance.FirstParty, SubjectOf(defaults).ConcludedProvenance);
        Assert.Equal("MIT", SubjectOf(defaults).ConcludedLicense.ToString());
        Assert.Empty(defaults.Validate());
    }

    /// <summary>
    ///     Proves that the explicit selection of the standard detector gives the same bytes as the default, in both
    ///     formats, so that naming a detector changes nothing for a project that has an assets file.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_DetectorSelection_ExplicitStandardDetector_SameBytesAsDefault()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var explicitOptions = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [Path.Join(Path.GetDirectoryName(Path.GetFullPath(assets))!, "packages")],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            Detectors = ["Project-Assets"],
        };

        // Act
        var byDefault = SbomGenerator.Generate(Options(package, assets)).Document;
        var named = SbomGenerator.Generate(explicitOptions).Document;

        // Assert
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            Assert.Equal(Corpus.TestSupport.Save(byDefault, format).Bytes, Corpus.TestSupport.Save(named, format).Bytes);
        }
    }

    /// <summary>
    ///     Proves that a plugin detector adds its components and edges to the SBOM beside the standard detector,
    ///     records itself as the provenance and is given the identity of the package.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Plugin_AddsComponentsEdgesAndProvenance()
    {
        // Arrange: a plugin that lists a native library and a dependency of it
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var plugin = ScriptedDetector.Returning(
            "native-list",
            new SbomDetectedComponent { Purl = "pkg:generic/zlib@1.3.1", License = "Zlib", DependsOn = ["pkg:generic/helper@2.0"] },
            new SbomDetectedComponent { Purl = "pkg:generic/helper@2.0", Direct = false });
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            DetectorPlugins = [plugin],
        };

        // Act
        var result = SbomGenerator.Generate(options);
        var model = ModelOf(result);

        // Assert: the plugin was called once with the package identity
        var context = Assert.Single(plugin.Contexts);
        Assert.Same(options, context.Options);
        Assert.Equal("Fixture.Lib", context.SubjectName);
        Assert.Equal("1.0.0", context.SubjectVersion);
        Assert.Equal("pkg:nuget/Fixture.Lib@1.0.0", context.SubjectPurl);

        // Assert: the new components, their edges and their provenance; the standard components keep theirs
        var zlib = Find(model, "zlib");
        Assert.Equal("native-list", zlib.Properties["sbommark:detector"]);
        Assert.Equal("Zlib", zlib.DeclaredLicense.ToString());
        Assert.Equal("project-assets", Find(model, "Declared.Pkg").Properties["sbommark:detector"]);
        var subject = SubjectOf(model);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.To == zlib.Key && r.Kind == RelationshipKind.DependsOn);
        Assert.Contains(model.Relationships, r => r.From == zlib.Key && r.To == Find(model, "helper").Key);
        Assert.DoesNotContain(model.Relationships, r => r.From == subject.Key && r.To == Find(model, "helper").Key);

        // Assert: the public view shows the dependency, and both formats are written with the provenance
        Assert.Contains(result.Document.Subject!.DependsOn, d => d.Name == "zlib");
        Assert.Contains("sbommark:detector=native-list", Encoding.UTF8.GetString(Corpus.TestSupport.Save(result.Document, SbomFormat.Spdx).Bytes), StringComparison.Ordinal);
        Assert.Empty(model.Validate());
    }

    /// <summary>
    ///     Proves that a plugin that reports a package that the restore graph also found makes one component, which
    ///     keeps the trusted data, records both detectors, and reports the differing license as information.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Plugin_SamePackageAsRestoreGraph_OneComponentWithBothDetectors()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var plugin = ScriptedDetector.Returning(
            "vendor-list",
            new SbomDetectedComponent { Purl = "pkg:nuget/declared.pkg@1.0.0", License = "MIT", Description = "Listed by the vendor" });
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            DetectorPlugins = [plugin],
        };

        // Act
        var result = SbomGenerator.Generate(options);
        var model = ModelOf(result);

        // Assert
        var component = Find(model, "Declared.Pkg");
        Assert.Equal("Apache-2.0", component.DeclaredLicense.ToString());
        Assert.Equal("Listed by the vendor", component.Description);
        Assert.Equal("project-assets,vendor-list", component.Properties["sbommark:detector"]);
        var info = Assert.Single(result.Diagnostics, d => d.Code == "SBM3027");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("'Apache-2.0' is kept, 'MIT'", info.Message, StringComparison.Ordinal);
        Assert.Equal(1, model.Components.Values.Count(c => c.Name == "Declared.Pkg"));
    }

    /// <summary>
    ///     Proves that naming only a plugin leaves the restore graph out: no assets file is needed, and the nuspec
    ///     dependencies that nothing satisfies stay unknown.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Plugin_OnlyPluginSelected_NoAssetsNeeded()
    {
        // Arrange: a package, no assets file, and only the plugin selected
        using var fixture = new PackageFixture();
        var (package, _) = DeclaredDependencies(fixture);
        var plugin = ScriptedDetector.Returning("only-me", new SbomDetectedComponent { Purl = "pkg:generic/lib@1.0" });
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = Timestamp,
            Detectors = ["only-me"],
            DetectorPlugins = [plugin],
        };

        // Act
        var result = SbomGenerator.Generate(options);
        var model = ModelOf(result);

        // Assert: the plugin component and the unmatched nuspec dependency are there, the restore graph is not
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3001");
        Assert.Equal("only-me", Find(model, "lib").Properties["sbommark:detector"]);
        Assert.Equal(Completeness.Unknown, Find(model, "Declared.Pkg").DependencyCompleteness);
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Analyzer.Pkg");
    }

    /// <summary>
    ///     Proves that a detector name that no detector has is the error SBM3024, a failing plugin is the error
    ///     SBM3026, and a warning of a plugin is the warning SBM3025.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Detectors_UnknownFailingAndWarning_AreReported()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        SbomGenerationOptions With(IReadOnlyList<string> names, params ISbomDetector[] plugins) => new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            Detectors = names,
            DetectorPlugins = plugins,
        };
        var failing = new ScriptedDetector("failing", _ => throw new InvalidOperationException("boom"));
        var warning = new ScriptedDetector("warns", _ => new SbomDetection { Warnings = ["no evidence found"] });

        // Act
        var unknown = Assert.Throws<SbomException>(() => SbomGenerator.Generate(With(["missing"])));
        var failed = Assert.Throws<SbomException>(() => SbomGenerator.Generate(With([], failing)));
        var warned = SbomGenerator.Generate(With([], warning));

        // Assert
        Assert.Equal("SBM3024", Assert.Single(unknown.Diagnostics).Code);
        var failure = Assert.Single(failed.Diagnostics);
        Assert.Equal("SBM3026", failure.Code);
        Assert.Contains("failing: boom", failure.Message, StringComparison.Ordinal);
        var finding = Assert.Single(warned.Diagnostics, d => d.Code == "SBM3025");
        Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Assert.Contains("warns: no evidence found", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a package detector that is named for a folder SBOM is ignored with the warning SBM3028 and nothing
    ///     else (decision D33).
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Detectors_Folder_IgnoredWithSbm3028()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var folder = Path.Join(fixture.Root, "publish");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Join(folder, "app.txt"), "x");

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = folder,
            SubjectName = "App",
            SubjectVersion = "1.0.0",
            Supplier = "Me",
            Timestamp = Timestamp,
            Detectors = ["project-assets", "nuspec"],
        });

        // Assert
        Assert.Equal(SbomSeverity.Warning, Assert.Single(result.Diagnostics, d => d.Code == "SBM3028").Severity);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3001" or "SBM3025");
    }

    /// <summary>
    ///     Proves that a folder SBOM runs the plugin detectors (decision D33) without a warning.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Detectors_Folder_PluginRuns()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var folder = Path.Join(fixture.Root, "publish");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Join(folder, "app.txt"), "x");
        var plugin = new ScriptedDetector("plugin");

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = folder,
            SubjectName = "App",
            SubjectVersion = "1.0.0",
            Supplier = "Me",
            Timestamp = Timestamp,
            DetectorPlugins = [plugin],
        });

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3028");
        Assert.Equal("App", Assert.Single(plugin.Contexts).SubjectName);
    }

    /// <summary>
    ///     Proves that the Generation subsystem merges the SBOM that the caller names, for a package and for a folder:
    ///     the root is contained in the subject with its tree, the detector and the file are recorded, and a build tool
    ///     of the vendored bundle is left out.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Generate_InputSbom_VendoredCodeInPackageAndFolder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = InputSbomScenarios.Write(fixture, InputSbomScenarios.VendorSdk());
        NativePackageScenarios.AddHeadersPackage(fixture, withSbom: false);
        var package = NativePackageScenarios.PlatformArm(fixture);
        var folder = Path.Join(fixture.Root, "publish");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Join(folder, "app.txt"), "x");
        var inputs = new[] { new SbomInputSbom { Path = path } };

        // Act
        var packageModel = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Timestamp = Timestamp,
            InputSboms = inputs,
        }));
        var folderModel = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = folder,
            SubjectName = "App",
            SubjectVersion = "1.0.0",
            Supplier = "Me",
            Timestamp = Timestamp,
            InputSboms = inputs,
        }));

        // Assert
        foreach (var model in new[] { packageModel, folderModel })
        {
            var root = Find(model, "VendorSdk");
            Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.Kind == RelationshipKind.Contains && r.To == root.Key);
            Assert.Equal(InputSbomScenarios.VendorSource, Find(model, "Vendored RTOS").Properties["sbommark:sourceSbom"]);
            Assert.DoesNotContain(model.Components.Values, c => c.Name == "Example Flasher");
        }
    }

    /// <summary>
    ///     Creates the options of the declared-dependencies scenario with reviewed license conclusions, for a package or
    ///     for a folder that is described with the same restore graph.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="subject">The package path, or the payload folder.</param>
    /// <param name="assets">The assets file path.</param>
    /// <param name="folder">Whether the subject is a folder.</param>
    /// <param name="conclusions">The conclusions.</param>
    /// <param name="decoration">The decoration text after the schema line, or null.</param>
    /// <param name="concludeFromDeclared">Whether the declared license is copied.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions ConclusionOptions(
        PackageFixture fixture,
        string subject,
        string assets,
        bool folder,
        SbomLicenseConclusion[] conclusions,
        string? decoration = null,
        bool concludeFromDeclared = false) =>
        new()
        {
            PackagePath = folder ? null : subject,
            PayloadDirectory = folder ? subject : null,
            SubjectName = folder ? "App" : null,
            SubjectVersion = folder ? "1.0.0" : null,
            Supplier = folder ? "Me" : null,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConcludeFromDeclared = concludeFromDeclared,
            LicenseConclusions = conclusions,
            Decoration = decoration == null ? null : SbomDecoration.Parse("schema: sbommark-decoration/1\n" + decoration, "gen.yaml", null),
        };

    /// <summary>
    ///     Creates a payload folder with one file.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The folder path.</returns>
    private static string PayloadFolder(PackageFixture fixture)
    {
        var folder = Path.Join(fixture.Root, "publish");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Join(folder, "app.txt"), "x");
        return folder;
    }

    /// <summary>
    ///     Proves that a reviewed conclusion with a version range and a declared license guard is applied to the package
    ///     of the restore graph by the generator, for a package and for a folder alike, with the review provenance, the
    ///     reason and the reviewed declared license.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_ReviewedConclusion_RangeAndDeclaredGuard_AppliedForPackageAndFolder()
    {
        // Arrange: Declared.Pkg 1.0.0 declares Apache-2.0
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var folder = PayloadFolder(fixture);
        SbomLicenseConclusion[] conclusions =
            [new() { PackageId = "declared.pkg", Version = "[1.0.0, 2.0.0)", Declared = " apache-2.0 ", License = "MIT", Reason = "Reviewed the license file." }];

        // Act
        var packageResult = SbomGenerator.Generate(ConclusionOptions(fixture, package, assets, false, conclusions));
        var folderResult = SbomGenerator.Generate(ConclusionOptions(fixture, folder, assets, true, conclusions));

        // Assert: both subjects conclude the license with the review provenance, and nothing is stale
        foreach (var result in new[] { packageResult, folderResult })
        {
            var component = Find(ModelOf(result), "Declared.Pkg");
            Assert.Equal("Apache-2.0", component.DeclaredLicense.ToString());
            Assert.Equal(("MIT", LicenseProvenance.Reviewed), (component.ConcludedLicense.ToString(), component.ConcludedProvenance!.Value));
            Assert.Equal("Reviewed the license file.", component.Properties["sbommark:licenseReason"]);
            Assert.Equal("Apache-2.0", component.Properties["sbommark:licenseReviewedDeclared"]);
            Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3046" or "SBM3047" or "SBM3049");
        }
    }

    /// <summary>
    ///     Proves that the generator reports a conclusion that no longer applies: a version that the graph does not
    ///     resolve (SBM3046), a package that is not in it (SBM3047) and a declared license that changed (SBM3049), none
    ///     of them applied, while a conclusion that still matches is.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_ReviewedConclusion_StaleUnusedAndChangedDeclared_WarnAndNotApplied()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);

        // Act
        var result = SbomGenerator.Generate(ConclusionOptions(
            fixture,
            package,
            assets,
            false,
            [
                new() { PackageId = "Declared.Pkg", Version = "9.9.9", License = "MIT", Reason = "Reviewed." },
                new() { PackageId = "Example.Missing", License = "MIT", Reason = "Reviewed." },
                new() { PackageId = "Declared.Transitive", Declared = "Apache-2.0", License = "MIT", Reason = "Reviewed." },
            ]));

        // Assert: one warning of each code, and nothing is concluded for the stale conclusions
        Assert.Equal(SbomSeverity.Warning, Assert.Single(result.Diagnostics, d => d.Code == "SBM3046").Severity);
        Assert.Contains("Declared.Pkg 9.9.9", Assert.Single(result.Diagnostics, d => d.Code == "SBM3046").Message, StringComparison.Ordinal);
        Assert.Contains("Example.Missing", Assert.Single(result.Diagnostics, d => d.Code == "SBM3047").Message, StringComparison.Ordinal);
        Assert.Contains("declared license changed since review", Assert.Single(result.Diagnostics, d => d.Code == "SBM3049").Message, StringComparison.Ordinal);
        Assert.Null(Find(ModelOf(result), "Declared.Pkg").ConcludedProvenance);
        Assert.Null(Find(ModelOf(result), "Declared.Transitive").ConcludedProvenance);
    }

    /// <summary>
    ///     Proves the precedence that the generator applies: a decoration outranks a reviewed conclusion, which outranks
    ///     the declared copy of <see cref="SbomGenerationOptions.ConcludeFromDeclared"/>.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_ReviewedConclusion_Precedence_DecorationThenItemThenDeclaredCopy()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        SbomLicenseConclusion[] conclusions = [new() { PackageId = "Declared.Pkg", License = "MIT", Reason = "Reviewed." }];

        // Act
        var copy = Find(ModelOf(SbomGenerator.Generate(ConclusionOptions(fixture, package, assets, false, [], concludeFromDeclared: true))), "Declared.Pkg");
        var item = Find(ModelOf(SbomGenerator.Generate(ConclusionOptions(fixture, package, assets, false, conclusions, concludeFromDeclared: true))), "Declared.Pkg");
        var decorated = Find(
            ModelOf(SbomGenerator.Generate(ConclusionOptions(
                fixture,
                package,
                assets,
                false,
                conclusions,
                "overrides:\n  - match: { name: Declared.Pkg }\n    concluded-license: BSD-3-Clause\n",
                concludeFromDeclared: true))),
            "Declared.Pkg");

        // Assert: declared copy < item < decoration
        Assert.Equal(("Apache-2.0", LicenseProvenance.DeclaredCopy), (copy.ConcludedLicense.ToString(), copy.ConcludedProvenance!.Value));
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (item.ConcludedLicense.ToString(), item.ConcludedProvenance!.Value));
        Assert.Equal(("BSD-3-Clause", LicenseProvenance.Decoration), (decorated.ConcludedLicense.ToString(), decorated.ConcludedProvenance!.Value));
    }

    /// <summary>
    ///     Proves that an invalid conclusion is rejected by the generator with SBM3048 before anything is generated, for
    ///     a package and for a folder.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_ReviewedConclusion_Invalid_ThrowsSbm3048()
    {
        // Arrange: a conclusion with an invalid license and one without a reason
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var folder = PayloadFolder(fixture);
        SbomLicenseConclusion[] conclusions =
        [
            new() { PackageId = "Declared.Pkg", License = "NOT A LICENSE", Reason = "Reviewed." },
            new() { PackageId = "Declared.Transitive", License = "MIT", Reason = "" },
        ];

        // Act
        var packageException = Assert.Throws<SbomException>(() => SbomGenerator.Generate(ConclusionOptions(fixture, package, assets, false, conclusions)));
        var folderException = Assert.Throws<SbomException>(() => SbomGenerator.Generate(ConclusionOptions(fixture, folder, assets, true, conclusions)));

        // Assert
        Assert.Equal(["SBM3048", "SBM3048"], packageException.Diagnostics.Select(d => d.Code));
        Assert.Equal(["SBM3048", "SBM3048"], folderException.Diagnostics.Select(d => d.Code));
    }

    /// <summary>
    ///     Proves that the generation reports damaged inputs with their codes and never as the internal error SBM9001: an
    ///     assets file whose dependency has no id is malformed (SBM3001), a dependency manifest whose library has no name
    ///     is not read (SBM3019), and a package whose entries the zip reader of .NET 11 cannot open is an unreadable
    ///     payload source (SBM3007; the zip reader of .NET 10 ignores the encryption flag and reads such entries).
    /// </summary>
    [Fact]
    public void GenerationSubsystem_HostileInput_ReportedWithTheirCodes()
    {
        // Arrange: a valid package scenario whose assets file gets a dependency without an id, a folder with a
        // nameless library, and a copy of the package whose entries are marked as encrypted
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        File.WriteAllText(assets, File.ReadAllText(assets).Replace("\"type\":\"package\"", "\"type\":\"package\",\"dependencies\":{\"\":\"1.0.0\"}", StringComparison.Ordinal));
        var publish = Directory.CreateDirectory(Path.Join(fixture.Root, "publish")).FullName;
        File.WriteAllBytes(Path.Join(publish, "App.dll"), PackageFixture.Binary("app"));
        File.WriteAllText(Path.Join(publish, "App.deps.json"), """{"targets":{"t":{"/1.0.0":{}}},"libraries":{"/1.0.0":{"type":"package"}}}""");
        var encrypted = Path.Join(fixture.Root, "encrypted.1.0.0.nupkg");
        File.Copy(package, encrypted);
        Packaging.HostileArchive.MarkEncrypted(encrypted);

        // Act
        var assetsError = Assert.Throws<SbomException>(() => SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Timestamp = Timestamp,
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
        }));
        var folder = SbomGenerator.Generate(new SbomGenerationOptions { PayloadDirectory = publish, SubjectName = "App", SubjectVersion = "1.0.0", Timestamp = Timestamp });
        var archive = Record.Exception(() => SbomGenerator.Generate(new SbomGenerationOptions { PackagePath = encrypted, Timestamp = Timestamp }));

        // Assert
        Assert.Contains(assetsError.Diagnostics, d => d.Code == "SBM3001");
        Assert.Contains(folder.Diagnostics, d => d.Code == "SBM3019");
#if NET11_0_OR_GREATER
        Assert.Contains(Assert.IsType<SbomException>(archive).Diagnostics, d => d.Code == "SBM3007");
#else
        Assert.Null(archive);
#endif
    }
}
