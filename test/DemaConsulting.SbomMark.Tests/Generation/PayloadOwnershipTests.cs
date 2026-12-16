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

        // The project ships in this package, so it states what the build knows and describes the assembly it ships (D67)
        AssertStatesBuildEvidence(core, "Contoso.Docs.Core.dll", "core");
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
        AssertStatesBuildEvidence(core, "Contoso.Docs.Core.dll", "core");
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

        // The completeness is stated all the same, so the library is not an SBM7206 finding; it has no hash to source
        Assert.Equal(Completeness.Complete, core.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, core.ContentCompleteness);
        Assert.False(core.Properties.ContainsKey("sbommark:hashSource"));
        Assert.Equal("build", core.Properties["sbommark:completenessSource"]);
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
    ///     Proves decision D67: a library that the package bundles and that is published in the same release states
    ///     what the build knows about it, so it is no longer a finding of the BSI profile: its dependencies and its
    ///     contents are complete (decided on the final graph, with the evidence source recorded), and it carries every
    ///     hash of the assembly that ships (SHA-1, SHA-256 and SHA-512 of the bytes in the payload) under the file name of
    ///     that assembly, so that SBM7206 and SBM7208 no longer name it.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledPublishedLibrary_StatesCompletenessAndCarriesAssemblyHashes()
    {
        // Arrange and act: the library is published in the same release, so it has the identity of a package
        using var fixture = new PackageFixture();
        var result = GenerateBundlingATool(fixture, published: true);
        var core = Find(ModelOf(result), "Contoso.Docs.Core");

        // Assert: the identity is the published package, the evidence is the build and the payload
        Assert.Equal("pkg:nuget/Contoso.Docs.Core@1.0.0-pilot", core.Purl);
        AssertStatesBuildEvidence(core, "Contoso.Docs.Core.dll", "core");
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM7206" or "SBM7208" && d.Message.Contains("Contoso.Docs.Core", StringComparison.Ordinal));
        Assert.Empty(ModelOf(result).Validate());
    }

    /// <summary>
    ///     Proves that the hash of a bundled library is that of its assembly only: the documentation, the symbols and the
    ///     satellite assemblies (in culture folders next to the assembly, with and without a region) belong to the library
    ///     (so its contents stay complete and the subject does not own them), but they are not its deployable form.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledLibraryWithDocsSymbolsAndSatellite_HashesTheAssemblyOnly()
    {
        // Arrange: satellite assemblies of the library in culture folders
        using var fixture = new PackageFixture();
        var result = GenerateBundlingATool(
            fixture,
            published: true,
            extraFiles: new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/de/Contoso.Docs.Core.resources.dll"] = PackageFixture.Binary("core-de"),
                ["tools/net10.0/any/fr-CA/Contoso.Docs.Core.resources.dll"] = PackageFixture.Binary("core-fr-ca"),
            });
        var model = ModelOf(result);
        var core = Find(model, "Contoso.Docs.Core");

        // Assert: every file of the library is its own, none is the subject's, and the hash is that of the assembly
        foreach (var file in new[] { "dll", "xml", "pdb" })
        {
            Assert.True(ContainsFile(model, core, "tools/net10.0/any/Contoso.Docs.Core." + file), file);
        }

        foreach (var satellite in new[] { "de", "fr-CA" })
        {
            var path = $"tools/net10.0/any/{satellite}/Contoso.Docs.Core.resources.dll";
            Assert.True(ContainsFile(model, core, path), path);
            Assert.False(ContainsFile(model, SubjectOf(model), path), path);
        }

        AssertStatesBuildEvidence(core, "Contoso.Docs.Core.dll", "core");
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that a file named like a satellite assembly of a bundled library is the library's only in a culture
    ///     folder directly below the folder of its assembly: at the root, in an unrelated folder, beside the assembly, too
    ///     deep or in a folder that is not a culture it is not the library's (it stays with the subject, decision D67).
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledLibrarySatelliteOutsideCultureFolder_IsNotClaimedByTheProject()
    {
        // Arrange: files named like the satellite of the library, none of them in a culture folder of its assembly
        var strays = new[]
        {
            "Contoso.Docs.Core.resources.dll",
            "other/de/Contoso.Docs.Core.resources.dll",
            "tools/net10.0/any/Contoso.Docs.Core.resources.dll",
            "tools/net10.0/any/de/extra/Contoso.Docs.Core.resources.dll",
            "tools/net10.0/any/net10.0/Contoso.Docs.Core.resources.dll",
        };
        using var fixture = new PackageFixture();
        var result = GenerateBundlingATool(
            fixture,
            published: true,
            extraFiles: strays.Select((p, i) => (p, i)).ToDictionary(x => x.p, x => PackageFixture.Binary("stray-" + x.i)));
        var model = ModelOf(result);
        var core = Find(model, "Contoso.Docs.Core");

        // Assert: the library does not own any of them, the subject does (a payload file that nobody owns is the subject's)
        foreach (var path in strays)
        {
            Assert.False(ContainsFile(model, core, path), path);
            Assert.True(ContainsFile(model, SubjectOf(model), path), path);
        }

        AssertStatesBuildEvidence(core, "Contoso.Docs.Core.dll", "core");
    }

    /// <summary>
    ///     Proves that a project reference that ships nothing in the package (a build-only reference) is not a component
    ///     and gets no statement and no property, and that a packable sibling, which is a NuGet dependency, is left as it
    ///     was: only a project of the build that the package ships is decided (decision D67).
    /// </summary>
    [Fact]
    public void PayloadOwnership_ProjectReferencesThatDoNotShip_AreUnaffected()
    {
        // Arrange: Contoso.Pdf bundles nothing; Contoso.Build.Only has no payload file; Contoso.Core is a packable sibling
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("Contoso.Pdf")
            .ProjectVersion("0.0.0")
            .Project("Contoso.Core", "0.0.0", ["Contoso.Core.dll"])
            .Project("Contoso.Build.Only", "0.0.0", ["Contoso.Build.Only.dll"])
            .Write();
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
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert: the build-only reference is not there; the packable sibling has no hash, statement or property
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Contoso.Build.Only");
        var sibling = Find(model, "Contoso.Core");
        Assert.Equal("pkg:nuget/Contoso.Core@1.0.0-pilot.1", sibling.Purl);
        Assert.Empty(sibling.Hashes);
        Assert.Equal(Completeness.Unknown, sibling.ContentCompleteness);
        Assert.DoesNotContain(model.Components.Values, c => c.Properties.ContainsKey("sbommark:completenessSource") || c.Properties.ContainsKey("sbommark:hashSource"));
    }

    /// <summary>
    ///     Proves that a third-party package that the package bundles is decided as it was: its contents stay unknown (the
    ///     package is not the build's own), it has the SHA-512 of its package file only, and it is still a finding of
    ///     SBM7206 (decision D67 changes the projects of the build only).
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledThirdPartyPackage_StaysUnchanged()
    {
        // Arrange and act: the fixture of the tool that bundles a project and three packages
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);
        var cecil = Find(model, "Mono.Cecil");

        // Assert
        Assert.Equal(Completeness.Unknown, cecil.ContentCompleteness);
        Assert.Equal("mono.cecil.0.11.6.nupkg", cecil.FileName);
        Assert.False(cecil.Properties.ContainsKey("sbommark:completenessSource"));
        Assert.False(cecil.Properties.ContainsKey("sbommark:hashSource"));
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM7206" && d.Message.Contains("Mono.Cecil", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM7206" && d.Message.Contains("Fixture.Core", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves decision D63 for the statements of the build (decision D67): a decoration that adds a dependency to the
    ///     bundled library, or moves a file into it, takes back the <c>complete</c> that the build stated for the list
    ///     that the decoration grew (the other list keeps its statement); a decoration that states the completeness
    ///     itself wins, in both directions, with no evidence source of the build.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledLibrary_DecorationChangesTheGraph_ClaimIsRevalidated()
    {
        // Arrange: the decorations name the library by its generic purl
        const string header = "schema: sbommark-decoration/1\n";
        const string library = "purl:pkg:generic/Contoso.Docs.Core@1.0.0-pilot";
        var addsDependency = SbomDecoration.Parse(
            header + "components:\n  - id: extra\n    name: Extra Part\n    version: \"1.0\"\n" +
            "relationships:\n  - { from: \"" + library + "\", type: depends-on, to: extra }\n",
            "extra.yaml",
            null);
        var movesFile = SbomDecoration.Parse(
            header + "overrides:\n  - match: { name: Contoso.Docs.Core }\n    files: [ \"tools/net10.0/any/Stray.bin\" ]\n",
            "move.yaml",
            null);
        var statesIncomplete = SbomDecoration.Parse(
            header + "overrides:\n  - match: { name: Contoso.Docs.Core }\n    dependencies-complete: false\n",
            "incomplete.yaml",
            null);
        var statesComplete = SbomDecoration.Parse(
            header + "components:\n  - id: extra\n    name: Extra Part\n    version: \"1.0\"\n" +
            "relationships:\n  - { from: \"" + library + "\", type: depends-on, to: extra }\n" +
            "overrides:\n  - match: { name: Contoso.Docs.Core }\n    dependencies-complete: true\n",
            "complete.yaml",
            null);
        var stray = new Dictionary<string, byte[]> { ["tools/net10.0/any/Stray.bin"] = PackageFixture.Text("not a binary") };
        Component Run(SbomDecoration decoration)
        {
            using var fixture = new PackageFixture();
            return Find(ModelOf(GenerateBundlingATool(fixture, published: false, extraFiles: stray, decoration: decoration)), "Contoso.Docs.Core");
        }

        // Act and assert: a dependency that the decoration adds drops the claim about the dependencies only
        var dependency = Run(addsDependency);
        Assert.Equal(Completeness.Unknown, dependency.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, dependency.ContentCompleteness);
        Assert.Equal("build", dependency.Properties["sbommark:completenessSource"]);

        // A file that the decoration moves into the library drops the claim about the contents only
        var moved = Run(movesFile);
        Assert.Equal(Completeness.Complete, moved.DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, moved.ContentCompleteness);

        // A decoration that states the completeness wins, whichever way it states it
        var incomplete = Run(statesIncomplete);
        Assert.Equal(Completeness.Incomplete, incomplete.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, incomplete.ContentCompleteness);
        var complete = Run(statesComplete);
        Assert.Equal(Completeness.Complete, complete.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, complete.ContentCompleteness);
    }

    /// <summary>
    ///     Proves that a plugin that adds a dependency to the bundled library after the classification takes back the
    ///     claim about the dependencies: the statement is decided on the final graph (decision D67), not when the
    ///     library is created.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledLibrary_PluginAddsDependency_NoDependencyClaim()
    {
        // Arrange: a plugin that reports the library with a dependency on a component of its own
        using var fixture = new PackageFixture();
        var plugin = ScriptedDetector.Returning(
            "vendor-list",
            new SbomDetectedComponent { Purl = "pkg:generic/Contoso.Docs.Core@1.0.0-pilot", DependsOn = ["pkg:generic/helper@2.0"] },
            new SbomDetectedComponent { Purl = "pkg:generic/helper@2.0", Direct = false });

        // Act
        var core = Find(ModelOf(GenerateBundlingATool(fixture, published: false, plugin: plugin)), "Contoso.Docs.Core");

        // Assert: the dependencies are not claimed, the contents are
        Assert.Equal(Completeness.Unknown, core.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, core.ContentCompleteness);
        Assert.Equal("project-assets,vendor-list", core.Properties["sbommark:detector"]);
    }

    /// <summary>
    ///     Proves that the hashes and the statements of a bundled library are written in both formats: the CycloneDX
    ///     hashes, properties and compositions, and the SPDX package checksums and comment lines, and that a document that
    ///     is read back keeps them.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledLibrary_BothFormatsCarryHashesAndStatements()
    {
        // Arrange and act
        using var fixture = new PackageFixture();
        var result = GenerateBundlingATool(fixture, published: true);
        var core = Find(ModelOf(result), "Contoso.Docs.Core");
        var (cdx, _) = Corpus.TestSupport.SaveJson(result.Document.Model, SbomFormat.CycloneDx);
        var (spdx, _) = Corpus.TestSupport.SaveJson(result.Document.Model, SbomFormat.Spdx);
        var bytes = PackageFixture.Binary("core");
        var expected = new Dictionary<string, string>
        {
            ["SHA-1"] = Convert.ToHexStringLower(System.Security.Cryptography.SHA1.HashData(bytes)),
            ["SHA-256"] = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)),
            ["SHA-512"] = Convert.ToHexStringLower(System.Security.Cryptography.SHA512.HashData(bytes)),
        };

        // Assert: CycloneDX hashes, properties and the complete compositions
        var component = Corpus.TestSupport.AllCdxComponents(cdx).First(c => Corpus.TestSupport.Text(c, "name") == "Contoso.Docs.Core");
        Assert.Equal(
            expected,
            Corpus.TestSupport.Array(component, "hashes").ToDictionary(h => Corpus.TestSupport.Text(h, "alg")!, h => Corpus.TestSupport.Text(h, "content")!));
        Assert.Equal(["build"], Corpus.TestSupport.Properties(component, "sbommark:completenessSource"));
        Assert.Equal(["payload"], Corpus.TestSupport.Properties(component, "sbommark:hashSource"));
        var complete = Corpus.TestSupport.Array(cdx, "compositions")
            .Where(c => Corpus.TestSupport.Text(c, "aggregate") == "complete")
            .ToList();
        Assert.Contains(complete, c => c.TryGetProperty("assemblies", out var a) && a.EnumerateArray().Any(x => x.GetString() == core.Key));
        Assert.Contains(complete, c => c.TryGetProperty("dependencies", out var d) && d.EnumerateArray().Any(x => x.GetString() == core.Key));

        // Assert: SPDX checksums, the file name and the comment lines
        var package = Corpus.TestSupport.SpdxPackage(spdx, "Contoso.Docs.Core");
        Assert.Equal(
            expected.ToDictionary(p => p.Key.Replace("-", string.Empty), p => p.Value),
            Corpus.TestSupport.Array(package, "checksums").ToDictionary(c => Corpus.TestSupport.Text(c, "algorithm")!, c => Corpus.TestSupport.Text(c, "checksumValue")!));
        Assert.Equal("Contoso.Docs.Core.dll", Corpus.TestSupport.Text(package, "packageFileName"));
        var lines = Corpus.TestSupport.Text(package, "comment")!.Split('\n');
        Assert.Contains("sbommark:completenessSource=build", lines);
        Assert.Contains("sbommark:hashSource=payload", lines);

        // Assert: a document that is read back keeps the properties and the hashes
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            var reloaded = Find(Corpus.TestSupport.Load(Corpus.TestSupport.Save(result.Document, format).Bytes).Model, "Contoso.Docs.Core");
            Assert.Equal("build", reloaded.Properties["sbommark:completenessSource"]);
            Assert.Equal("payload", reloaded.Properties["sbommark:hashSource"]);
            Assert.Equal(core.Hashes[HashAlgorithmId.Sha512], reloaded.Hashes[HashAlgorithmId.Sha512]);
        }
    }

    /// <summary>
    ///     Proves the documented difference between generation and <c>check</c> (decisions D51, D53 and D67): the
    ///     generated model of a bundled published library is exempt from SBM7213 by its provenance, a loaded document is
    ///     not trusted for a property, so the check of the written SBOM counts the library for SBM7213 (a hash and no
    ///     distribution URI), but no longer for SBM7206 and SBM7208.
    /// </summary>
    [Fact]
    public void PayloadOwnership_BundledPublishedLibrary_LoadedDocumentReportsOnlySbm7213()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var result = GenerateBundlingATool(fixture, published: true);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM7213" && d.Message.Contains("Contoso.Docs.Core", StringComparison.Ordinal));

        // Act: the check of the SBOM that was written
        var loaded = Corpus.TestSupport.Load(Corpus.TestSupport.Save(result.Document, SbomFormat.CycloneDx).Bytes);
        var findings = DemaConsulting.SbomMark.Conformance.RuleEngine.Evaluate(loaded.Model, ["bsi-tr-03183-2"], 50, includeExcluded: true);

        // Assert
        Assert.Contains(findings, d => d.Code == "SBM7213" && d.Message.Contains("Contoso.Docs.Core", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, d => d.Code is "SBM7206" or "SBM7208" && d.Message.Contains("Contoso.Docs.Core", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Asserts what the build states about a bundled library (decision D67): complete dependencies and contents with
    ///     the build as the evidence source, and the three hashes of the shipped assembly with the payload as the source,
    ///     under the file name and classification of that assembly.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="fileName">The file name of the assembly.</param>
    /// <param name="content">The content that the fixture gave the assembly.</param>
    private static void AssertStatesBuildEvidence(Component component, string fileName, string content)
    {
        var bytes = PackageFixture.Binary(content);
        Assert.Equal(Completeness.Complete, component.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, component.ContentCompleteness);
        Assert.Equal("build", component.Properties["sbommark:completenessSource"]);
        Assert.Equal("payload", component.Properties["sbommark:hashSource"]);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA1.HashData(bytes)), component.Hashes[HashAlgorithmId.Sha1]);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), component.Hashes[HashAlgorithmId.Sha256]);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA512.HashData(bytes)), component.Hashes[HashAlgorithmId.Sha512]);
        Assert.Equal(fileName, component.FileName);
        Assert.Equal((true, false, false), (component.Classification.Executable, component.Classification.Archive, component.Classification.Structured));
        Assert.Equal("built-from-source", component.Properties["sbommark:provenance"]);
    }

    /// <summary>
    ///     Generates the SBOM of the task package that bundles a tool and a library, bound as the MSBuild hook binds it.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="published">True to publish the library in the same release.</param>
    /// <param name="secondFramework">True to ship the tool and the library again in the folder of <c>net11.0</c>.</param>
    /// <param name="extraFiles">Files to add to the package.</param>
    /// <param name="decoration">A decoration, or null.</param>
    /// <param name="plugin">A plugin detector, or null.</param>
    /// <returns>The result.</returns>
    private static SbomGenerationResult GenerateBundlingATool(
        PackageFixture fixture,
        bool published,
        bool secondFramework = false,
        Dictionary<string, byte[]>? extraFiles = null,
        SbomDecoration? decoration = null,
        ISbomDetector? plugin = null)
    {
        var (package, ownAssets, toolAssets) = PackageBundlingAToolNamedByPackageId(fixture, "Contoso.Docs.Tool", secondFramework: secondFramework, extraFiles: extraFiles);
        return SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            PublishedProjects = published ? ["Contoso.Docs.Core"] : [],
            Decoration = decoration,
            DetectorPlugins = plugin == null ? [] : [plugin],
            ConformanceProfiles = ["bsi-tr-03183-2"],
            Timestamp = Timestamp,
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
    /// <param name="extraFiles">Further files of the package, by path, or null.</param>
    /// <returns>The package, the assets file of the package and the assets file of the tool.</returns>
    private static (string Package, string OwnAssets, string ToolAssets) PackageBundlingAToolNamedByPackageId(
        PackageFixture fixture,
        string assemblyName,
        bool writeProjectFile = false,
        bool secondFramework = false,
        bool differentCopies = false,
        Dictionary<string, byte[]>? extraFiles = null)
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

        foreach (var (path, content) in extraFiles ?? [])
        {
            files[path] = content;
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
