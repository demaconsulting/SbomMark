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

using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Tests of the restore graph of a folder or an installer (decision D45): the <c>project-assets</c> detector for a
///     publish folder, a single-file publish, and the output of a native project with <c>PackageReference</c>. The
///     fixtures are synthetic and have invented names.
/// </summary>
public class FolderAssetsTests
{
    /// <summary>
    ///     Proves that the restore graph of a publish folder adds the metadata of its packages to the components of the
    ///     deps file, replaces them by key without duplicates, and gives the dependencies of the packages.
    /// </summary>
    [Fact]
    public void FolderAssets_Generate_PublishFolderWithAssets_AddsRestoreGraph()
    {
        // Arrange: the deps file of the fixture lists the packages, the assets file and the package folder describe them
        using var folder = new FolderFixture();
        using var packages = new PackageFixture();
        packages.AddCachedPackage(
            "Newtonsoft.Json",
            "13.0.3",
            "<authors>Json Authors</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]> { ["lib/net6.0/Newtonsoft.Json.dll"] = PackageFixture.Binary("json") });
        packages.AddCachedPackage(
            "Native.Pkg",
            "2.0.0",
            "<authors>Native Authors</authors><license type=\"expression\">Zlib</license>",
            new Dictionary<string, byte[]> { ["runtimes/win/native/native.dll"] = PackageFixture.Binary("native") });
        var assets = packages.Assets("MyApp", "net10.0")
            .Package("Newtonsoft.Json", "13.0.3", ["lib/net6.0/Newtonsoft.Json.dll"], direct: true)
            .Project("Lib.Core", "1.2.3", ["Lib.Core.dll"], new Dictionary<string, string> { ["Native.Pkg"] = "2.0.0" })
            .Package("Native.Pkg", "2.0.0", ["runtimes/win/native/native.dll"])
            .Write();

        // Act
        var result = SbomGenerator.Generate(Options(folder.Folder, packages, new SbomAssetsBinding { Path = assets }));

        // Assert: no component is listed twice, and those of the graph carry the metadata of the package folder
        var model = ModelOf(result);
        Assert.Equal(["Lib.Core", "MyApp", "Native.Pkg", "Newtonsoft.Json"], model.Components.Values.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
        var json = Find(model, "Newtonsoft.Json");
        Assert.Equal("MIT", json.DeclaredLicense.ToString());
        Assert.Equal(GenerationProperties.ProjectAssetsDetector, json.Properties[GenerationProperties.Detector]);
        Assert.Equal("Zlib", Find(model, "Native.Pkg").DeclaredLicense.ToString());
        Assert.Equal([DependencyScope.Runtime], Scopes(model, json));

        // Assert: the files still belong to the packages that contribute them, and the edges are kept once
        Assert.True(ContainsFile(model, json, "Newtonsoft.Json.dll"));
        var library = Find(model, "Lib.Core");
        var native = Find(model, "Native.Pkg");
        Assert.Single(model.Relationships, r => r.From == library.Key && r.Kind == RelationshipKind.DependsOn && r.To == native.Key);
        Assert.Equal(Completeness.Complete, SubjectOf(model).DependencyCompleteness);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3028" or "SBM3003" or "SBM3043");
    }

    /// <summary>
    ///     Proves that a binding without a target framework needs the file to have exactly one target, and that a
    ///     runtime identifier chooses among the targets that have it.
    /// </summary>
    [Fact]
    public void FolderAssets_Generate_BindingWithoutFramework_NeedsOneTarget()
    {
        // Arrange
        using var folder = new FolderFixture();
        using var packages = new PackageFixture();
        packages.AddCachedPackage("Some.Pkg", "1.0.0", "<authors>A</authors>");
        var several = packages.Assets("MyApp", "net8.0", "net10.0").Package("Some.Pkg", "1.0.0", direct: true).Write("several.assets.json");
        var runtimes = packages.Assets("MyApp", "net10.0", "net10.0/win-x64").Package("Some.Pkg", "1.0.0", direct: true).Write("runtimes.assets.json");

        // Act
        var ambiguous = Assert.Throws<SbomException>(() =>
            SbomGenerator.Generate(Options(folder.Folder, packages, new SbomAssetsBinding { Path = several })));
        var named = SbomGenerator.Generate(Options(folder.Folder, packages, new SbomAssetsBinding { Path = several, TargetFrameworks = ["net10.0"] }));
        var byRuntime = SbomGenerator.Generate(Options(folder.Folder, packages, new SbomAssetsBinding { Path = runtimes, RuntimeIdentifier = "win-x64" }));
        var plain = SbomGenerator.Generate(Options(folder.Folder, packages, new SbomAssetsBinding { Path = runtimes }));

        // Assert
        Assert.Equal("SBM3002", Assert.Single(ambiguous.Diagnostics).Code);
        Assert.Contains("exactly one", ambiguous.Diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains(ModelOf(named).Components.Values, c => c.Name == "Some.Pkg");
        Assert.Contains(ModelOf(byRuntime).Components.Values, c => c.Name == "Some.Pkg");
        Assert.Contains(ModelOf(plain).Components.Values, c => c.Name == "Some.Pkg");
    }

    /// <summary>
    ///     Proves that a single-file publish, which has no deps file, gets the information SBM3043 without an assets file
    ///     and its packages with one, as runtime dependencies that the project references directly.
    /// </summary>
    [Fact]
    public void FolderAssets_Generate_SingleFilePublish_InformsAndListsPackagesWithAssets()
    {
        // Arrange: the folder holds the bundle and nothing else; the packages are not in it
        using var packages = new PackageFixture();
        var publish = WriteFolder(packages, ("MyApp.exe", SingleFileBundleTests.Host(78623)));
        packages.AddCachedPackage(
            "Json.Pkg",
            "13.0.3",
            "<authors>Json Authors</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]> { ["lib/net6.0/Json.Pkg.dll"] = PackageFixture.Binary("json") });
        packages.AddCachedPackage(
            "Analyzer.Pkg",
            "1.0.0",
            "<authors>Analyzer Authors</authors><developmentDependency>true</developmentDependency><license type=\"expression\">MIT</license>");
        var assets = packages.Assets("MyApp", "net10.0")
            .Package("Json.Pkg", "13.0.3", ["lib/net6.0/Json.Pkg.dll"], direct: true)
            .Package("Analyzer.Pkg", "1.0.0", ["analyzers/dotnet/cs/Analyzer.Pkg.dll"], direct: true, suppress: true)
            .Write();

        // Act
        var without = SbomGenerator.Generate(Options(publish, packages));
        var with = SbomGenerator.Generate(Options(publish, packages, new SbomAssetsBinding { Path = assets }));
        var excluded = SbomGenerator.Generate(Options(publish, packages, new SbomAssetsBinding { Path = assets }, includeBuild: false));

        // Assert: without the assets file the bundle is named and no package is listed
        var info = Assert.Single(without.Diagnostics, d => d.Code == "SBM3043");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("MyApp.exe", info.Message, StringComparison.Ordinal);
        Assert.Equal(["MyApp"], ModelOf(without).Components.Values.Select(c => c.Name));

        // Assert: with it the packages are listed as dependencies of the subject and the information is gone
        Assert.DoesNotContain(with.Diagnostics, d => d.Code == "SBM3043");
        var model = ModelOf(with);
        var json = Find(model, "Json.Pkg");
        Assert.Equal("MIT", json.DeclaredLicense.ToString());
        Assert.Equal([DependencyScope.Runtime], Scopes(model, json));
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.Kind == RelationshipKind.DependsOn && r.To == json.Key);
        Assert.NotEqual(DependencyScope.Runtime, Scopes(model, Find(model, "Analyzer.Pkg")).Single());

        // Assert: the packages of a development dependency are left out as they are for a package
        Assert.DoesNotContain(ModelOf(excluded).Components.Values, c => c.Name == "Analyzer.Pkg");
        Assert.Contains(excluded.Diagnostics, d => d.Code == "SBM3013");
    }

    /// <summary>
    ///     Proves that a host that was never bundled, and a library, do not give the information SBM3043.
    /// </summary>
    [Fact]
    public void FolderAssets_Generate_NoBundle_NoInformation()
    {
        using var packages = new PackageFixture();
        var publish = WriteFolder(
            packages,
            ("MyApp.exe", SingleFileBundleTests.Host(0)),
            ("Other.dll", SingleFileBundleTests.Host(78623)),
            ("MyApp.deps.json", PackageFixture.Text(FolderFixture.DepsJson)));

        var result = SbomGenerator.Generate(Options(publish, packages));

        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3043");
    }

    /// <summary>
    ///     Proves that the output of a native project with <c>PackageReference</c> gets the packages of its restore
    ///     graph, whether the native target is named or found, with the linkage inferred from their content, and that a
    ///     development dependency is classified as it is for a package.
    /// </summary>
    /// <param name="framework">The framework of the binding, or null for the only target of the file.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("native")]
    [InlineData("native,Version=v0.0")]
    public void FolderAssets_Generate_NativeProjectWithPackageReference_ListsNativePackages(string? framework)
    {
        // Arrange: the output of a native build (an executable and its symbols, no deps file), the package folder and the
        // restore graph of a project whose only target is the native one
        using var packages = new PackageFixture();
        var output = WriteFolder(
            packages,
            ("Contoso.App.exe", PackageFixture.Binary("native-app")),
            ("Contoso.App.pdb", PackageFixture.Text("symbols")));
        packages.AddCachedPackage(
            "Contoso.Platform.windows",
            "2.0.0-beta.9",
            "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]> { ["lib/native/lib/Release/Contoso.Platform.lib"] = NativePackageScenarios.StaticLibrary("platform") });
        NativePackageScenarios.AddHeadersPackage(packages, withSbom: false);
        packages.AddCachedPackage(
            "Contoso.Build.Tool",
            "1.0.0",
            "<authors>Contoso Ltd.</authors><developmentDependency>true</developmentDependency><license type=\"expression\">MIT</license>");
        var assets = packages.Assets("Contoso.App", "native,Version=v0.0")
            .Package(
                "Contoso.Platform.windows",
                "2.0.0-beta.9",
                ["lib/native/lib/Release/Contoso.Platform.lib"],
                new Dictionary<string, string> { [NativePackageScenarios.HeadersId] = "2.0.0-beta.9" },
                direct: true)
            .Package(NativePackageScenarios.HeadersId, "2.0.0-beta.9", ["include/contoso/platform.h"])
            .Package("Contoso.Build.Tool", "1.0.0", ["build/native/Contoso.Build.Tool.targets"], direct: true, suppress: true)
            .Write();
        var binding = new SbomAssetsBinding { Path = assets, TargetFrameworks = framework == null ? [] : [framework] };

        // Act
        var result = SbomGenerator.Generate(Options(output, packages, binding, subjectName: "Contoso.App"));
        var excluded = SbomGenerator.Generate(Options(output, packages, binding, subjectName: "Contoso.App", includeBuild: false));

        // Assert: the native packages are runtime dependencies with the linkage that their content shows
        var model = ModelOf(result);
        var windows = Find(model, "Contoso.Platform.windows");
        var headers = Find(model, NativePackageScenarios.HeadersId);
        Assert.Equal("MIT", windows.DeclaredLicense.ToString());
        Assert.Equal(GenerationProperties.StaticLinkage, windows.Properties[GenerationProperties.Linkage]);
        Assert.Equal(GenerationProperties.EmbeddedSource, headers.Properties[GenerationProperties.Linkage]);
        Assert.Equal([DependencyScope.Runtime], Scopes(model, windows));
        Assert.Contains(model.Relationships, r => r.From == windows.Key && r.Kind == RelationshipKind.DependsOn && r.To == headers.Key);
        Assert.Equal(framework ?? "native", windows.Properties[GenerationProperties.TargetFrameworks]);
        Assert.True(ContainsFile(model, SubjectOf(model), "Contoso.App.exe"));
        Assert.Equal(Completeness.Complete, SubjectOf(model).DependencyCompleteness);

        // Assert: the development dependency is not a runtime dependency, and is left out when the options say so
        Assert.NotEqual(DependencyScope.Runtime, Scopes(model, Find(model, "Contoso.Build.Tool")).Single());
        Assert.DoesNotContain(ModelOf(excluded).Components.Values, c => c.Name == "Contoso.Build.Tool");
    }

    /// <summary>
    ///     Proves that the detector <c>project-assets</c> that is named for a folder runs with an assets file and is
    ///     ignored with SBM3028 without one.
    /// </summary>
    [Fact]
    public void FolderAssets_Generate_NamedDetector_RunsWithAssetsAndWarnsWithout()
    {
        using var folder = new FolderFixture();
        using var packages = new PackageFixture();
        packages.AddCachedPackage("Some.Pkg", "1.0.0", "<authors>A</authors>");
        var assets = packages.Assets("MyApp", "net10.0").Package("Some.Pkg", "1.0.0", direct: true).Write();

        var with = SbomGenerator.Generate(Options(folder.Folder, packages, new SbomAssetsBinding { Path = assets }, detectors: ["project-assets"]));
        var without = SbomGenerator.Generate(Options(folder.Folder, packages, detectors: ["project-assets"]));

        Assert.DoesNotContain(with.Diagnostics, d => d.Code == "SBM3028");
        Assert.Contains(ModelOf(with).Components.Values, c => c.Name == "Some.Pkg");
        var warning = Assert.Single(without.Diagnostics, d => d.Code == "SBM3028");
        Assert.Contains("no assets file was named", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that one assets file with several target frameworks, which a tool wrapper that is released as a zip for
    ///     each framework has, gives the union of its targets for a folder: when the binding names the frameworks in one
    ///     list (<c>tfm=net8.0,net10.0</c>) and when the same file is bound once for each framework (the repeated
    ///     <c>--assets</c> option); naming one framework reads only that target.
    /// </summary>
    [Fact]
    public void FolderAssets_Generate_OneFileSeveralFrameworks_UnionOfTargets()
    {
        // Arrange: a folder without a deps file; one package is in both targets and one in each of them
        using var packages = new PackageFixture();
        var publish = WriteFolder(packages, ("DotnetToolWrapper.exe", PackageFixture.Binary("wrapper")));
        packages.AddCachedPackage("Shared.Pkg", "1.0.0", "<authors>A</authors><license type=\"expression\">MIT</license>");
        packages.AddCachedPackage("Only.Net8.Pkg", "2.0.0", "<authors>A</authors><license type=\"expression\">MIT</license>");
        packages.AddCachedPackage("Only.Net10.Pkg", "3.0.0", "<authors>A</authors><license type=\"expression\">MIT</license>");
        var assets = packages.Assets("DotnetToolWrapper", "net8.0", "net10.0")
            .Package("Shared.Pkg", "1.0.0", direct: true)
            .Package("Only.Net8.Pkg", "2.0.0", direct: true, frameworks: ["net8.0"])
            .Package("Only.Net10.Pkg", "3.0.0", direct: true, frameworks: ["net10.0"])
            .Write();

        // Act
        var list = SbomGenerator.Generate(WrapperOptions(publish, packages, new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net8.0", "net10.0"] }));
        var repeated = SbomGenerator.Generate(WrapperOptions(
            publish,
            packages,
            new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net8.0"] },
            new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }));
        var one = SbomGenerator.Generate(WrapperOptions(publish, packages, new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net8.0"] }));

        // Assert: both forms list the packages of both targets, once each, and report no problem
        string[] both = ["Only.Net10.Pkg", "Only.Net8.Pkg", "Shared.Pkg"];
        foreach (var result in new[] { list, repeated })
        {
            var model = ModelOf(result);
            Assert.Equal(both, PackageNames(model));
            Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3002" or "SBM3003" or "SBM3028");
        }

        // Assert: one framework reads its own target only
        Assert.Equal(["Only.Net8.Pkg", "Shared.Pkg"], PackageNames(ModelOf(one)));
    }

    /// <summary>
    ///     Gets the names of the packages of a model, without the subject, in ordinal order.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The names.</returns>
    private static string[] PackageNames(SbomModel model) =>
        [.. model.Components.Values.Where(c => c.Name.EndsWith(".Pkg", StringComparison.Ordinal)).Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal)];

    /// <summary>
    ///     Proves that an assets file that does not exist is the error SBM3001 for a folder, as it is for a package.
    /// </summary>
    [Fact]
    public void FolderAssets_Generate_MissingAssetsFile_ErrorSbm3001()
    {
        using var folder = new FolderFixture();
        using var packages = new PackageFixture();

        var error = Assert.Throws<SbomException>(() =>
            SbomGenerator.Generate(Options(folder.Folder, packages, new SbomAssetsBinding { Path = Path.Join(packages.Root, "missing.json") })));

        Assert.Equal("SBM3001", Assert.Single(error.Diagnostics).Code);
    }

    /// <summary>
    ///     Writes a folder of files into the root of a package fixture.
    /// </summary>
    /// <param name="fixture">The fixture, which deletes the folder.</param>
    /// <param name="files">The files by name.</param>
    /// <returns>The path of the folder.</returns>
    private static string WriteFolder(PackageFixture fixture, params (string Name, byte[] Content)[] files)
    {
        var folder = Path.Join(fixture.Root, "publish");
        Directory.CreateDirectory(folder);
        foreach (var (name, content) in files)
        {
            File.WriteAllBytes(Path.Join(folder, name), content);
        }

        return folder;
    }

    /// <summary>
    ///     Creates the options of a run for the folder of a tool wrapper with several assets bindings.
    /// </summary>
    /// <param name="folder">The folder to describe.</param>
    /// <param name="packages">The fixture whose package folder is read.</param>
    /// <param name="bindings">The assets bindings.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions WrapperOptions(string folder, PackageFixture packages, params SbomAssetsBinding[] bindings) =>
        new()
        {
            PayloadDirectory = folder,
            SubjectName = "DotnetToolWrapper",
            SubjectVersion = "1.0.0",
            Supplier = "DEMA Consulting",
            Timestamp = GenerationScenarios.Timestamp,
            Assets = bindings,
            PackageFolders = [packages.Packages],
        };

    /// <summary>
    ///     Creates the options of a folder run with the fixed timestamp.
    /// </summary>
    /// <param name="folder">The folder to describe.</param>
    /// <param name="packages">The fixture whose package folder is read.</param>
    /// <param name="binding">The assets file to bind, or null.</param>
    /// <param name="includeBuild">Whether build-only packages are recorded.</param>
    /// <param name="subjectName">The name of the subject.</param>
    /// <param name="detectors">The detectors to name, or null for the default.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions Options(
        string folder,
        PackageFixture packages,
        SbomAssetsBinding? binding = null,
        bool includeBuild = true,
        string subjectName = "MyApp",
        string[]? detectors = null) =>
        new()
        {
            PayloadDirectory = folder,
            SubjectName = subjectName,
            SubjectVersion = "1.2.3",
            Supplier = "Fixture Corp",
            Timestamp = GenerationScenarios.Timestamp,
            Assets = binding == null ? [] : [binding],
            PackageFolders = [packages.Packages],
            IncludeBuildDependencies = includeBuild,
            Detectors = detectors ?? [],
        };
}
