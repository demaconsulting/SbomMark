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
using static DemaConsulting.SbomMark.Tests.Generation.EmbeddedSbomScenarios;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Subsystem tests of the ownership of payload files (decision D48): the shapes that the pre-beta pilots of the
///     fleet reproduced, with invented names. A file that is byte-identical in a development dependency and in a
///     runtime package is the runtime package's; the file of one runtime identifier belongs to the package of that
///     identifier; a bundled project owns its own assemblies; a sibling project takes the version of the nuspec; and a
///     local feed never reaches a package URL.
/// </summary>
public class PayloadOwnershipTests
{
    /// <summary>
    ///     The bytes of the icon that the subject and the build extension share.
    /// </summary>
    private static byte[] Icon => PackageFixture.Text("icon");

    /// <summary>
    ///     The nuspec metadata of the build extension: a development dependency that declares one dependency.
    /// </summary>
    private const string ExtensionMetadata =
        "<authors>Vendor Inc</authors><license type=\"expression\">MIT</license><developmentDependency>true</developmentDependency>" +
        "<dependencies><group targetFramework=\"net10.0\"><dependency id=\"Vendor.Core\" version=\"1.0.0\" /></group></dependencies>";

    /// <summary>
    ///     Gets the files of the build extension: its own assembly, the copy of the runtime assembly, the icon and a
    ///     native library that its SBOM lists as a bundled component.
    /// </summary>
    private static Dictionary<string, byte[]> ExtensionFiles => new()
    {
        ["lib/net10.0/Vendor.Lib.dll"] = VendorDll,
        ["tools/net10.0/any/Vendor.Results.dll"] = PackageFixture.Binary("results"),
        ["docs/Icon.png"] = Icon,
        ["runtimes/win-x64/native/zlib1.dll"] = ZlibDll,
    };

    /// <summary>
    ///     Generates the SBOM that the build extension embeds: it lists a runtime dependency and a bundled native
    ///     library, as the SBOM of the extension of the pilots lists the SbomMark libraries.
    /// </summary>
    /// <param name="metadata">The nuspec metadata of the package.</param>
    /// <returns>The document.</returns>
    private static SbomDocument ExtensionSbom(string metadata)
    {
        using var vendor = new PackageFixture();
        vendor.AddCachedPackage("Vendor.Core", "1.0.0", "<authors>Core Authors</authors><license type=\"expression\">Apache-2.0</license>", new Dictionary<string, byte[]> { ["lib/net10.0/Vendor.Core.dll"] = PackageFixture.Binary("core") });
        vendor.AddCachedPackage("Native.Zlib", "1.3.1", "<authors>Zlib Authors</authors><license type=\"expression\">Zlib</license>", new Dictionary<string, byte[]> { ["runtimes/win-x64/native/zlib1.dll"] = ZlibDll });
        var assets = vendor.Assets("Vendor.Lib")
            .Package("Vendor.Core", "1.0.0", ["lib/net10.0/Vendor.Core.dll"], direct: true)
            .Package("Native.Zlib", "1.3.1", ["runtimes/win-x64/native/zlib1.dll"], direct: true, suppress: true)
            .Write();
        var package = vendor.WriteNupkg("vendor.lib.2.0.0.nupkg", PackageFixture.Nuspec("Vendor.Lib", "2.0.0", metadata), ExtensionFiles, "Vendor.Lib.nuspec");
        return SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [vendor.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConcludeFromDeclared = true,
        }).Document;
    }

    /// <summary>
    ///     Creates the tool package of the pilots that restore a build extension (a development dependency that
    ///     bundles the SbomMark tool, hence a byte-identical copy of one runtime assembly and of the icon) and the
    ///     runtime package of that assembly. The build extension sorts first and carries an SBOM of its own.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="development">True when the extension is marked as a development dependency.</param>
    /// <returns>The package path and the assets path.</returns>
    private static (string Package, string Assets) ToolWithBuildExtension(PackageFixture fixture, bool development = true)
    {
        var metadata = development ? ExtensionMetadata : ExtensionMetadata.Replace("<developmentDependency>true</developmentDependency>", string.Empty);
        fixture.AddCachedPackage("Vendor.Lib", "2.0.0", metadata, ExtensionFiles);
        Place(Path.Join(fixture.Packages, "vendor.lib", "2.0.0"), ExtensionSbom(metadata), SbomFormat.CycloneDx);
        fixture.AddCachedPackage(
            "Vendor.Results",
            "1.0.0",
            "<authors>Vendor Inc</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Vendor.Results.dll"] = PackageFixture.Binary("results"),
                ["images/Icon.png"] = Icon,
                ["docs/readme.md"] = PackageFixture.Text("readme"),
            });
        var assets = fixture.Assets("Contoso.Tool")
            .Package("Vendor.Lib", "2.0.0", ["lib/net10.0/Vendor.Lib.dll", "tools/net10.0/any/Vendor.Results.dll", "docs/Icon.png"], direct: true, suppress: true)
            .Package("Vendor.Results", "1.0.0", ["lib/net10.0/Vendor.Results.dll", "images/Icon.png", "docs/readme.md"], direct: true)
            .Write();
        var package = fixture.WriteNupkg(
            "contoso.tool.1.0.0.nupkg",
            PackageFixture.Nuspec("Contoso.Tool", "1.0.0", "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/Contoso.Tool.dll"] = PackageFixture.Binary("tool"),
                ["tools/net10.0/any/Vendor.Results.dll"] = PackageFixture.Binary("results"),
                ["docs/Icon.png"] = Icon,
                ["docs/readme.md"] = PackageFixture.Text("readme"),
            },
            "Contoso.Tool.nuspec");
        return (package, assets);
    }

    /// <summary>
    ///     Proves that a shipped assembly that is byte-identical to one inside a development dependency belongs to the
    ///     runtime package that brought it, and that the development dependency owns nothing and stays out of the
    ///     shipped scope (the build extension of the pilots with the same test assembly in both).
    /// </summary>
    [Fact]
    public void PayloadOwnership_BuildExtensionWithIdenticalAssembly_RuntimePackageOwnsIt()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolWithBuildExtension(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);

        // Assert: the runtime package owns the assembly and is shipped; the build extension is neither
        var results = Find(model, "Vendor.Results");
        var extension = Find(model, "Vendor.Lib");
        Assert.True(ContainsFile(model, results, "tools/net10.0/any/Vendor.Results.dll"));
        Assert.Equal([DependencyScope.Runtime], Scopes(model, results));
        Assert.DoesNotContain(DependencyScope.Runtime, Scopes(model, extension).Select(s => s ?? DependencyScope.Runtime));
        Assert.DoesNotContain(model.Relationships, r => r.From == extension.Key && r.Kind == RelationshipKind.Contains);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3016" or "SBM2008");
    }

    /// <summary>
    ///     Proves that the SBOM of a development dependency is not merged: none of the components that it lists is
    ///     recorded as shipped, while the same package without the development marking, which owns the file by its
    ///     path, is merged (the control that shows that the scenario reads the SBOM).
    /// </summary>
    [Fact]
    public void PayloadOwnership_BuildExtensionWithEmbeddedSbom_NotMerged()
    {
        // Arrange / Act
        using var development = new PackageFixture();
        var (developmentPackage, developmentAssets) = ToolWithBuildExtension(development);
        var model = ModelOf(SbomGenerator.Generate(Options(developmentPackage, developmentAssets)));
        using var runtime = new PackageFixture();
        var (runtimePackage, runtimeAssets) = ToolWithBuildExtension(runtime, development: false);
        var control = ModelOf(SbomGenerator.Generate(Options(runtimePackage, runtimeAssets)));

        // Assert: Native.Zlib only exists in the SBOM of the build extension
        Assert.DoesNotContain(model.Components.Values, c => c.Name is "Native.Zlib" or "Vendor.Core");
        Assert.DoesNotContain(model.Components.Values, c => c.Properties.ContainsKey("sbommark:sourceSbom"));
        Assert.Contains(control.Components.Values, c => c.Name == "Native.Zlib" && c.Properties.ContainsKey("sbommark:sourceSbom"));
    }

    /// <summary>
    ///     Proves that an icon that is byte-identical to one of a development dependency stays with the subject, and
    ///     that a non-binary file is a runtime package's only when the path of the package file is the payload path.
    /// </summary>
    [Fact]
    public void PayloadOwnership_IdenticalDocuments_StayWithSubjectUnlessThePathMatches()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolWithBuildExtension(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: docs/Icon.png is the subject's (the extension is development; the runtime package has it elsewhere),
        // docs/readme.md is the one of the runtime package at the same path
        Assert.True(ContainsFile(model, SubjectOf(model), "docs/Icon.png"));
        Assert.False(ContainsFile(model, Find(model, "Vendor.Results"), "docs/Icon.png"));
        Assert.True(ContainsFile(model, Find(model, "Vendor.Results"), "docs/readme.md"));
    }

    /// <summary>
    ///     Proves that two runtime-identifier packages that ship the same bytes each own the file below their own
    ///     identifier, whatever the order of their names (the native audio library of two macOS packages).
    /// </summary>
    [Fact]
    public void PayloadOwnership_RuntimeIdentifierPackagesWithIdenticalBytes_EachOwnsItsOwnPath()
    {
        // Arrange: the packages are identical in bytes and differ in the runtime identifier of the path
        using var fixture = new PackageFixture();
        var native = PackageFixture.Binary("audio-native");
        fixture.AddCachedPackage("Contoso.Audio", "1.0.0", "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>", new Dictionary<string, byte[]> { ["lib/net8.0/Contoso.Audio.dll"] = PackageFixture.Binary("audio") });
        foreach (var rid in new[] { "osx-arm64", "osx-x64" })
        {
            fixture.AddCachedPackage(
                "Contoso.Audio.runtime." + rid,
                "1.0.0",
                "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>",
                new Dictionary<string, byte[]> { [$"runtimes/{rid}/native/audio-native.dylib"] = native });
        }

        var assets = fixture.Assets("DemaConsulting.Contoso.Cli")
            .Package(
                "Contoso.Audio",
                "1.0.0",
                ["lib/net8.0/Contoso.Audio.dll"],
                new Dictionary<string, string> { ["Contoso.Audio.runtime.osx-arm64"] = "1.0.0", ["Contoso.Audio.runtime.osx-x64"] = "1.0.0" },
                direct: true,
                suppress: true)
            .Package("Contoso.Audio.runtime.osx-arm64", "1.0.0", ["runtimes/osx-arm64/native/audio-native.dylib"])
            .Package("Contoso.Audio.runtime.osx-x64", "1.0.0", ["runtimes/osx-x64/native/audio-native.dylib"])
            .Write();
        var package = fixture.WriteNupkg(
            "demaconsulting.contoso.cli.1.0.0.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Contoso.Cli", "1.0.0", "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/DemaConsulting.Contoso.Cli.dll"] = PackageFixture.Binary("cli"),
                ["tools/net10.0/any/Contoso.Audio.dll"] = PackageFixture.Binary("audio"),
                ["tools/net10.0/any/runtimes/osx-arm64/native/audio-native.dylib"] = native,
                ["tools/net10.0/any/runtimes/osx-x64/native/audio-native.dylib"] = native,
            },
            "DemaConsulting.Contoso.Cli.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);

        // Assert: each runtime package owns the file of its identifier, and both are shipped
        var arm = Find(model, "Contoso.Audio.runtime.osx-arm64");
        var intel = Find(model, "Contoso.Audio.runtime.osx-x64");
        Assert.True(ContainsFile(model, arm, "tools/net10.0/any/runtimes/osx-arm64/native/audio-native.dylib"));
        Assert.True(ContainsFile(model, intel, "tools/net10.0/any/runtimes/osx-x64/native/audio-native.dylib"));
        Assert.False(ContainsFile(model, arm, "tools/net10.0/any/runtimes/osx-x64/native/audio-native.dylib"));
        Assert.Equal([DependencyScope.Runtime], Scopes(model, intel));
        Assert.Equal("dynamic", intel.Properties["sbommark:linkage"]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that the project that a package bundles without referencing it (a task package that ships a tool)
    ///     owns its own assemblies and the files that describe them, under the identity of the published package,
    ///     together with the first-party libraries and the packages of its restore graph, with no published-project
    ///     setting that names the tool.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledProjectWithItsOwnAssemblies_OwnsThem()
    {
        // Arrange: the shape of a documentation task package that bundles its tool (project Contoso.Docs.Tool, package
        // id DemaConsulting.Contoso.Docs.Tool), which references two first-party libraries and a package
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Parser.Runtime", "4.13.1", "<authors>Parser Authors</authors><license type=\"expression\">BSD-3-Clause</license>", new Dictionary<string, byte[]> { ["lib/netstandard2.0/Parser.Runtime.dll"] = PackageFixture.Binary("parser") });
        var ownAssets = fixture.Assets("Contoso.Docs.MSBuild").ProjectVersion("0.0.0").Write("own.assets.json");
        var toolAssets = fixture.Assets("Contoso.Docs.Tool", "net10.0", "net11.0")
            .ProjectVersion("0.0.0")
            .Project("Contoso.Docs.Core", "0.0.0", ["Contoso.Docs.Core.dll"], new Dictionary<string, string> { ["Parser.Runtime"] = "4.13.1" })
            .Project("Contoso.Docs.Cpp", "0.0.0", ["Contoso.Docs.Cpp.dll"], new Dictionary<string, string>())
            .Package("Parser.Runtime", "4.13.1", ["lib/netstandard2.0/Parser.Runtime.dll"])
            .Write("tool.assets.json");
        var package = fixture.WriteNupkg(
            "demaconsulting.contoso.docs.msbuild.1.0.0-pilot.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Contoso.Docs.MSBuild", "1.0.0-pilot", "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["build/DemaConsulting.Contoso.Docs.MSBuild.targets"] = PackageFixture.Text("<Project />"),
                ["tasks/netstandard2.0/DemaConsulting.Contoso.Docs.MSBuild.dll"] = PackageFixture.Binary("task"),
                ["tools/net10.0/Contoso.Docs.Tool.dll"] = PackageFixture.Binary("tool"),
                ["tools/net10.0/Contoso.Docs.Tool.exe"] = PackageFixture.Binary("tool-exe"),
                ["tools/net10.0/Contoso.Docs.Tool.deps.json"] = PackageFixture.Text("{}"),
                ["tools/net10.0/Contoso.Docs.Tool.pdb"] = PackageFixture.Text("pdb"),
                ["tools/net10.0/Contoso.Docs.Tool.xml"] = PackageFixture.Text("<doc />"),
                ["tools/net10.0/Contoso.Docs.Core.dll"] = PackageFixture.Binary("core"),
                ["tools/net10.0/Contoso.Docs.Cpp.dll"] = PackageFixture.Binary("cpp"),
                ["tools/net10.0/Parser.Runtime.dll"] = PackageFixture.Binary("parser"),
            },
            "DemaConsulting.Contoso.Docs.MSBuild.nuspec");

        // Act: bound as the MSBuild hook binds it, with the names that the pilot tried for the tool
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            PublishedProjects = ["Contoso.Docs.Tool", "DemaConsulting.Contoso.Docs.Tool"],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert: the tool is a component that owns its assemblies, the exe and the manifests; nothing is the subject's
        var tool = Find(model, "Contoso.Docs.Tool");
        Assert.Equal("pkg:nuget/Contoso.Docs.Tool@1.0.0-pilot", tool.Purl);
        Assert.True(ContainsFile(model, tool, "tools/net10.0/Contoso.Docs.Tool.dll"));
        Assert.True(ContainsFile(model, tool, "tools/net10.0/Contoso.Docs.Tool.exe"));
        Assert.True(ContainsFile(model, tool, "tools/net10.0/Contoso.Docs.Tool.deps.json"));
        Assert.True(ContainsFile(model, Find(model, "Contoso.Docs.Core"), "tools/net10.0/Contoso.Docs.Core.dll"));
        Assert.True(ContainsFile(model, Find(model, "Contoso.Docs.Cpp"), "tools/net10.0/Contoso.Docs.Cpp.dll"));
        Assert.True(ContainsFile(model, Find(model, "Parser.Runtime"), "tools/net10.0/Parser.Runtime.dll"));
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.Kind == RelationshipKind.Contains && r.To == tool.Key);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3016" or "SBM3017");
    }

    /// <summary>
    ///     Proves the shape of a task package whose bundled tool is named by its package id in the restore data, while the
    ///     project file and the assemblies carry the shorter name (project <c>Contoso.Docs.Tool.csproj</c> with the package
    ///     id <c>DemaConsulting.Contoso.Docs.Tool</c> builds <c>Contoso.Docs.Tool.dll</c>): the tool still owns its
    ///     assemblies under <c>tools/net10.0/any</c>, the apphost, the manifest and the runtime configuration, and it is a
    ///     first-party component with the generic identity, the release version and the hash of its assembly.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledToolNamedByPackageId_OwnsItsAssembliesUnderItsFileName()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingAToolNamedByPackageId(fixture, "Contoso.Docs.Tool");

        // Act: bound as the MSBuild hook binds it, with no published-project setting
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert: nothing is unattributed, and the tool is a unique first-party component that contains its files
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3016" or "SBM3017");
        var tool = Find(model, "DemaConsulting.Contoso.Docs.Tool");
        Assert.Equal("pkg:generic/DemaConsulting.Contoso.Docs.Tool@1.0.0-pilot", tool.Purl);
        Assert.Equal("1.0.0-pilot", tool.Version);
        foreach (var file in new[] { "dll", "exe", "deps.json", "runtimeconfig.json", "xml", "pdb" })
        {
            Assert.True(ContainsFile(model, tool, "tools/net10.0/any/Contoso.Docs.Tool." + file), file);
        }

        // The first-party library that the tool bundles owns every output of its own stem, the symbols included
        var core = Find(model, "Contoso.Docs.Core");
        foreach (var file in new[] { "dll", "xml", "pdb" })
        {
            Assert.True(ContainsFile(model, core, "tools/net10.0/any/Contoso.Docs.Core." + file), file);
        }

        Assert.False(ContainsFile(model, SubjectOf(model), "tools/net10.0/any/Contoso.Docs.Core.pdb"));
        Assert.False(ContainsFile(model, SubjectOf(model), "tools/net10.0/any/Contoso.Docs.Tool.pdb"));

        Assert.NotNull(tool.Hashes[HashAlgorithmId.Sha512]);
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.Kind == RelationshipKind.Contains && r.To == tool.Key);
    }

    /// <summary>
    ///     Proves that the assembly name that the project file of the bundled tool sets (an <c>AssemblyName</c> that is
    ///     neither the package id nor the project file name) is found next to the <c>obj</c> folder of its assets file.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledToolWithCustomAssemblyName_IsFoundInItsProjectFile()
    {
        // Arrange: the project folder holds Contoso.Docs.Tool.csproj, which names the assembly Contoso.Docs.Cli
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingAToolNamedByPackageId(fixture, "Contoso.Docs.Cli", writeProjectFile: true);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3016" or "SBM3017");
        var tool = Find(model, "DemaConsulting.Contoso.Docs.Tool");
        Assert.True(ContainsFile(model, tool, "tools/net10.0/any/Contoso.Docs.Cli.dll"));
        Assert.True(ContainsFile(model, tool, "tools/net10.0/any/Contoso.Docs.Cli.exe"));
    }

    /// <summary>
    ///     Proves that a published-project setting names the bundled tool by its project file name as well as by its
    ///     package id, and gives it the package identity then.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledToolListedByProjectFileName_IsPublished()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingAToolNamedByPackageId(fixture, "Contoso.Docs.Tool");

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            PublishedProjects = ["Contoso.Docs.Tool"],
            Timestamp = Timestamp,
        });

        // Assert: the package id is the identity, with the version of the release
        Assert.Equal("pkg:nuget/DemaConsulting.Contoso.Docs.Tool@1.0.0-pilot", Find(ModelOf(result), "DemaConsulting.Contoso.Docs.Tool").Purl);
    }

    /// <summary>
    ///     Proves that a bundled first-party library that is not a published package still gets a unique generic identity
    ///     and the hash of its assembly, so that the minimum elements hold for it (decision D51).
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledInternalLibrary_HasGenericPurlAndHash()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingAToolNamedByPackageId(fixture, "Contoso.Docs.Tool");

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            Timestamp = Timestamp,
        });
        var core = Find(ModelOf(result), "Contoso.Docs.Core");

        // Assert: the generic purl of the name and the release version, and the SHA-512 of the assembly
        Assert.Equal("pkg:generic/Contoso.Docs.Core@1.0.0-pilot", core.Purl);
        Assert.Equal("1.0.0-pilot", core.Version);
        Assert.Equal(64, core.Hashes[HashAlgorithmId.Sha512]!.Length / 2);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");

        // The compiled project is not distributed on its own, so its hash does not ask for a distribution URI (SBM7213)
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM7213" && d.Message.Contains("Contoso.Docs.Core", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a bundled first-party library that the package ships in the folders of two target frameworks, as
    ///     the identical assembly, has the hash of that assembly, because the hash of a component is not ambiguous when
    ///     every copy is the same.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledInternalLibraryInTwoFrameworkFolders_HasHashOfIdenticalCopies()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingAToolNamedByPackageId(fixture, "Contoso.Docs.Tool", secondFramework: true);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            Timestamp = Timestamp,
        });

        // Assert
        var core = Find(ModelOf(result), "Contoso.Docs.Core");
        Assert.NotNull(core.Hashes[HashAlgorithmId.Sha512]);
    }

    /// <summary>
    ///     Proves that a bundled first-party library whose assemblies differ between the target framework folders has no
    ///     component hash, because no single hash describes it; SBM7208 stays for it.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledInternalLibraryWithDifferentFrameworkCopies_HasNoHash()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingAToolNamedByPackageId(
            fixture,
            "Contoso.Docs.Tool",
            secondFramework: true,
            differentCopies: true);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            Timestamp = Timestamp,
        });

        // Assert: no hash on the component, and the conformance finding names it
        var core = Find(ModelOf(result), "Contoso.Docs.Core");
        Assert.Null(core.Hashes[HashAlgorithmId.Sha512]);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM7208" && d.Message.Contains("Contoso.Docs.Core", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that every file entry carries the same hash set, whatever the number of copies of its content: the
    ///     identical assemblies of two target framework folders, their symbols and the files that nothing owns have the
    ///     SHA-1, SHA-256 and SHA-512 of their bytes, so that no copy is described more weakly than the first.
    /// </summary>
    [Fact]
    public void PayloadOwnership_IdenticalCopiesInFrameworkFolders_AllFilesHaveTheSameHashSet()
    {
        // Arrange: the library assembly and the tool assembly ship in the folders of two frameworks
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingAToolNamedByPackageId(fixture, "Contoso.Docs.Tool", secondFramework: true);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert: both copies exist, and every file has the three algorithms
        Assert.Contains(model.Files.Values, f => f.Path == "tools/net10.0/any/Contoso.Docs.Core.dll");
        Assert.Contains(model.Files.Values, f => f.Path == "tools/net11.0/any/Contoso.Docs.Core.dll");
        Assert.All(model.Files.Values, f =>
        {
            Assert.NotNull(f.Hashes[HashAlgorithmId.Sha1]);
            Assert.NotNull(f.Hashes[HashAlgorithmId.Sha256]);
            Assert.NotNull(f.Hashes[HashAlgorithmId.Sha512]);
        });
    }

    /// <summary>
    ///     Writes the package of a task package that bundles a tool the way the published layout of a .NET tool looks
    ///     (<c>tools/net10.0/any</c>: the assembly, the apphost, the manifest, the runtime configuration and the
    ///     documentation), where the restore data names the project by its package id.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="assemblyName">The assembly name of the tool.</param>
    /// <param name="writeProjectFile">True to write the project file of the tool, which sets the <c>AssemblyName</c>.</param>
    /// <param name="secondFramework">True to ship the tool and the library again in the folder of <c>net11.0</c>.</param>
    /// <param name="differentCopies">True to make the second copy of the library differ from the first (needs <paramref name="secondFramework"/>).</param>
    /// <returns>The package, the assets file of the package and the assets file of the tool.</returns>
    private static (string Package, string OwnAssets, string ToolAssets) PackageBundlingAToolNamedByPackageId(
        PackageFixture fixture,
        string assemblyName,
        bool writeProjectFile = false,
        bool secondFramework = false,
        bool differentCopies = false)
    {
        var ownAssets = fixture.Assets("DemaConsulting.Contoso.Docs.MSBuild").ProjectVersion("0.0.0").Write("own.assets.json");
        var projectFile = "Contoso.Docs.Tool.csproj";
        var toolAssets = fixture.Assets("DemaConsulting.Contoso.Docs.Tool", "net10.0", "net11.0")
            .ProjectVersion("0.0.0")
            .ProjectFile("/src/Contoso.Docs.Tool/" + projectFile)
            .Project("Contoso.Docs.Core", "0.0.0", ["Contoso.Docs.Core.dll"])
            .Write(writeProjectFile ? "tool/obj/project.assets.json" : "tool.assets.json");
        if (writeProjectFile)
        {
            File.WriteAllText(
                Path.Join(fixture.Root, "tool", projectFile),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><AssemblyName>" + assemblyName + "</AssemblyName></PropertyGroup></Project>");
        }

        var files = new Dictionary<string, byte[]>
        {
            ["build/DemaConsulting.Contoso.Docs.MSBuild.targets"] = PackageFixture.Text("<Project />"),
            ["tasks/netstandard2.0/DemaConsulting.Contoso.Docs.MSBuild.dll"] = PackageFixture.Binary("task"),
            ["tools/net10.0/any/" + assemblyName + ".dll"] = PackageFixture.Binary("tool"),
            ["tools/net10.0/any/" + assemblyName + ".exe"] = PackageFixture.Binary("tool-exe"),
            ["tools/net10.0/any/" + assemblyName + ".deps.json"] = PackageFixture.Text("{}"),
            ["tools/net10.0/any/" + assemblyName + ".runtimeconfig.json"] = PackageFixture.Text("{}"),
            ["tools/net10.0/any/" + assemblyName + ".xml"] = PackageFixture.Text("<doc />"),
            ["tools/net10.0/any/" + assemblyName + ".pdb"] = PackageFixture.Text("tool-pdb"),
            ["tools/net10.0/any/Contoso.Docs.Core.dll"] = PackageFixture.Binary("core"),
            ["tools/net10.0/any/Contoso.Docs.Core.pdb"] = PackageFixture.Text("core-pdb"),
            ["tools/net10.0/any/Contoso.Docs.Core.xml"] = PackageFixture.Text("<core-doc />"),
        };
        if (secondFramework)
        {
            // The same library assembly in the folder of a second target framework of the tool
            files["tools/net11.0/any/" + assemblyName + ".dll"] = PackageFixture.Binary("tool");
            files["tools/net11.0/any/Contoso.Docs.Core.dll"] = PackageFixture.Binary(differentCopies ? "core-net11" : "core");
        }

        var package = fixture.WriteNupkg(
            "demaconsulting.contoso.docs.msbuild.1.0.0-pilot.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Contoso.Docs.MSBuild", "1.0.0-pilot", "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>"),
            files,
            "DemaConsulting.Contoso.Docs.MSBuild.nuspec");
        return (package, ownAssets, toolAssets);
    }

    /// <summary>
    ///     Proves that a sibling project of the same release that the package references takes the version of the
    ///     dependency that its nuspec declares, with no published-project setting, and that the cross-check against the
    ///     nuspec (SBM3014) does not fire because the restore recorded the unset version (a restore that ran before the
    ///     release version was known).
    /// </summary>
    [Fact]
    public void PayloadOwnership_SiblingProjectWithUnsetRestoreVersion_TakesVersionOfNuspecDependency()
    {
        // Arrange: Contoso.Pdf references Contoso.Core; the restore says 0.0.0 and the pack used 1.0.0-pilot.1
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("Contoso.Pdf").ProjectVersion("0.0.0").Project("Contoso.Core", "0.0.0", ["Contoso.Core.dll"]).Write();
        var package = fixture.WriteNupkg(
            "contoso.pdf.1.0.0-pilot.1.nupkg",
            PackageFixture.Nuspec(
                "Contoso.Pdf",
                "1.0.0-pilot.1",
                "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>",
                new Dictionary<string, string> { ["Contoso.Core"] = "[1.0.0-pilot.1, )" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Contoso.Pdf.dll"] = PackageFixture.Binary("pdf") },
            "Contoso.Pdf.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);

        // Assert: the component has the release version and a purl, and nothing is reported as stale or version-less
        var core = Find(model, "Contoso.Core");
        Assert.Equal("1.0.0-pilot.1", core.Version);
        Assert.Equal("pkg:nuget/Contoso.Core@1.0.0-pilot.1", core.Purl);
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.Kind == RelationshipKind.DependsOn && r.To == core.Key);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3014" or "SBM3017" or "SBM7204");
    }

    /// <summary>
    ///     Proves that a sibling project whose restore recorded a real version that the nuspec range excludes is still
    ///     reported as a mismatch (SBM3014): only the unset version is excused.
    /// </summary>
    [Fact]
    public void PayloadOwnership_SiblingProjectWithRealVersionOutsideRange_StillWarns()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("Contoso.Pdf").Project("Contoso.Core", "0.5.0", ["Contoso.Core.dll"]).Write();
        var package = fixture.WriteNupkg(
            "contoso.pdf.1.0.0.nupkg",
            PackageFixture.Nuspec("Contoso.Pdf", "1.0.0", "<authors>Contoso Ltd.</authors>", new Dictionary<string, string> { ["Contoso.Core"] = "[1.0.0, )" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Contoso.Pdf.dll"] = PackageFixture.Binary("pdf") },
            "Contoso.Pdf.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3014");
    }

    /// <summary>
    ///     Proves that the feed of a package is a qualifier of its package URL only when it is a web address that is
    ///     not nuget.org: a folder, a file URI and a share would put a path of the build machine into the SBOM, and the
    ///     credentials and the query of a feed are removed.
    /// </summary>
    [Fact]
    public void PayloadOwnership_FeedOfPackage_OnlyWebFeedIsRepositoryUrl()
    {
        // Arrange: five packages that came from five kinds of source
        using var fixture = new PackageFixture();
        var sources = new Dictionary<string, string>
        {
            ["Feed.Local"] = Path.Join(Path.GetTempPath(), "local-feed"),
            ["Feed.FileUri"] = "file:///srv/feed",
            ["Feed.Share"] = @"\\build-server\share\feed",
            ["Feed.Web"] = "https://user:secret@feed.example.org/nuget/v3/index.json?token=abc#frag",
            ["Feed.Default"] = PackageFixture.NuGetOrg,
            ["Feed.NuGetHttp"] = "http://api.nuget.org/v3/index.json",
            ["Feed.PlainHttp"] = "http://feed.example.org/nuget/v3/index.json",
        };
        var builder = fixture.Assets("Contoso.Lib");
        foreach (var pair in sources)
        {
            fixture.AddCachedPackage(pair.Key, "1.0.0", "<authors>Vendor</authors><license type=\"expression\">MIT</license>", new Dictionary<string, byte[]> { [$"lib/net10.0/{pair.Key}.dll"] = PackageFixture.Binary(pair.Key) }, pair.Value);
            builder.Package(pair.Key, "1.0.0", [$"lib/net10.0/{pair.Key}.dll"], direct: true);
        }

        var assets = builder.Write();
        var package = fixture.WriteNupkg(
            "contoso.lib.1.0.0.nupkg",
            PackageFixture.Nuspec("Contoso.Lib", "1.0.0", "<authors>Contoso Ltd.</authors>", sources.Keys.ToDictionary(k => k, _ => "1.0.0")),
            new Dictionary<string, byte[]> { ["lib/net10.0/Contoso.Lib.dll"] = PackageFixture.Binary("lib") },
            "Contoso.Lib.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: only the web feed is named, without credentials, query and fragment
        Assert.Equal("pkg:nuget/Feed.Local@1.0.0", Find(model, "Feed.Local").Purl);
        Assert.Equal("pkg:nuget/Feed.FileUri@1.0.0", Find(model, "Feed.FileUri").Purl);
        Assert.Equal("pkg:nuget/Feed.Share@1.0.0", Find(model, "Feed.Share").Purl);
        Assert.Equal("pkg:nuget/Feed.Default@1.0.0", Find(model, "Feed.Default").Purl);
        Assert.Equal("pkg:nuget/Feed.NuGetHttp@1.0.0", Find(model, "Feed.NuGetHttp").Purl);
        Assert.Equal("pkg:nuget/Feed.PlainHttp@1.0.0", Find(model, "Feed.PlainHttp").Purl);
        var web = Find(model, "Feed.Web").Purl!;
        Assert.Contains("repository_url=https", web, StringComparison.Ordinal);
        Assert.Contains("feed.example.org", web, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", web, StringComparison.Ordinal);
        Assert.DoesNotContain("token", web, StringComparison.Ordinal);
        Assert.DoesNotContain("user", web, StringComparison.Ordinal);
        Assert.DoesNotContain(model.Components.Values, c => c.Key.Contains("local-feed", StringComparison.OrdinalIgnoreCase));
    }
}
