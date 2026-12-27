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

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Ready-made package fixtures that reproduce the fleet shapes that generation must handle, and helpers to
///     inspect the generated model.
/// </summary>
internal static class GenerationScenarios
{
    /// <summary>
    ///     The fixed timestamp of the scenarios.
    /// </summary>
    public const string Timestamp = "2026-01-02T03:04:05Z";

    /// <summary>
    ///     The MIT license text of the file-license scenario.
    /// </summary>
    public const string LicenseFileText = "Fixture License\n\nUse it freely.\n";

    /// <summary>
    ///     Creates the options of a scenario with the fixed timestamp.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <param name="assets">The assets file path.</param>
    /// <param name="frameworks">The target frameworks of the binding.</param>
    /// <returns>The options.</returns>
    public static SbomGenerationOptions Options(string package, string assets, params string[] frameworks) =>
        new()
        {
            PackagePath = package,

            // The fixture keeps its package folder next to the assets file; it stands for the NuGet configuration
            PackageFolders = [Path.Join(Path.GetDirectoryName(Path.GetFullPath(assets))!, "packages")],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = frameworks.Length == 0 ? ["net10.0"] : frameworks }],
            Timestamp = Timestamp,
        };

    /// <summary>
    ///     The tool package that bundles project references, shaped like ApiMark.Tool: an internal project that is
    ///     bundled together with the packages that it brings (Antlr4, FileSystemGlobbing and Mono.Cecil), plus a
    ///     source-only package and two build tools. The nuspec declares no dependency.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="coreVersion">The version that the restore recorded for the internal project (an unset project version is <c>0.0.0</c>).</param>
    /// <returns>The package path and the assets path.</returns>
    public static (string Package, string Assets) ToolBundlingProjectReferences(PackageFixture fixture, string coreVersion = "1.2.3")
    {
        const string mit = "<license type=\"expression\">MIT</license><authors>Fixture Authors</authors><projectUrl>https://example.org/fixture</projectUrl>";
        fixture.AddCachedPackage("Antlr4.Runtime.Standard", "4.13.1", "<authors>Sam Harwell</authors><license type=\"expression\">BSD-3-Clause</license><projectUrl>https://github.com/antlr/antlr4</projectUrl>", new Dictionary<string, byte[]> { ["lib/netstandard2.0/Antlr4.Runtime.Standard.dll"] = PackageFixture.Binary("antlr") });
        fixture.AddCachedPackage("Microsoft.Extensions.FileSystemGlobbing", "9.0.0", "<authors>Microsoft</authors><license type=\"expression\">MIT</license>", new Dictionary<string, byte[]> { ["lib/net9.0/Microsoft.Extensions.FileSystemGlobbing.dll"] = PackageFixture.Binary("globbing") });
        fixture.AddCachedPackage("Mono.Cecil", "0.11.6", "<authors>Jb Evain</authors><license type=\"expression\">MIT</license>", new Dictionary<string, byte[]> { ["lib/netstandard2.0/Mono.Cecil.dll"] = PackageFixture.Binary("cecil") });
        fixture.AddCachedPackage("Polyfill", "11.4.5", mit, new Dictionary<string, byte[]> { ["contentFiles/cs/any/Poly.cs"] = PackageFixture.Text("// source") });
        fixture.AddCachedPackage("Microsoft.SourceLink.GitHub", "10.0.100", mit, new Dictionary<string, byte[]> { ["build/Microsoft.SourceLink.GitHub.props"] = PackageFixture.Text("<Project />") });
        fixture.AddCachedPackage("SonarAnalyzer.CSharp", "10.0.0", mit, new Dictionary<string, byte[]> { ["analyzers/dotnet/cs/SonarAnalyzer.dll"] = PackageFixture.Binary("sonar") });

        var assets = fixture.Assets("DemaConsulting.Fixture.Tool")
            .Project(
                "Fixture.Core",
                coreVersion,
                ["Fixture.Core.dll"],
                new Dictionary<string, string>
                {
                    ["Antlr4.Runtime.Standard"] = "4.13.1",
                    ["Microsoft.Extensions.FileSystemGlobbing"] = "9.0.0",
                    ["Mono.Cecil"] = "0.11.6",
                })
            .Package("Antlr4.Runtime.Standard", "4.13.1", ["lib/netstandard2.0/Antlr4.Runtime.Standard.dll"])
            .Package("Microsoft.Extensions.FileSystemGlobbing", "9.0.0", ["lib/net9.0/Microsoft.Extensions.FileSystemGlobbing.dll"])
            .Package("Mono.Cecil", "0.11.6", ["lib/netstandard2.0/Mono.Cecil.dll"])
            .Package("Polyfill", "11.4.5", ["contentFiles/cs/any/Poly.cs"], direct: true, suppress: true, compiles: true)
            .Package("Microsoft.SourceLink.GitHub", "10.0.100", ["build/Microsoft.SourceLink.GitHub.props"], direct: true, suppress: true)
            .Package("SonarAnalyzer.CSharp", "10.0.0", ["analyzers/dotnet/cs/SonarAnalyzer.dll"], direct: true, suppress: true)
            .Write();

        var package = fixture.WriteNupkg(
            "demaconsulting.fixture.tool.1.2.3.nupkg",
            PackageFixture.Nuspec(
                "DemaConsulting.Fixture.Tool",
                "1.2.3",
                "<authors>DEMA Consulting</authors><description>A tool</description><license type=\"expression\">MIT</license>" +
                "<projectUrl>https://github.com/demaconsulting/Fixture</projectUrl><repository type=\"git\" url=\"https://github.com/demaconsulting/Fixture\" />"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/DotnetToolSettings.xml"] = PackageFixture.Text("<DotNetCliTool />"),
                ["tools/net10.0/any/DemaConsulting.Fixture.Tool.dll"] = PackageFixture.Binary("tool"),
                ["tools/net10.0/any/Fixture.Core.dll"] = PackageFixture.Binary("core"),
                ["tools/net10.0/any/Antlr4.Runtime.Standard.dll"] = PackageFixture.Binary("antlr"),
                ["tools/net10.0/any/Microsoft.Extensions.FileSystemGlobbing.dll"] = PackageFixture.Binary("globbing"),
                ["tools/net10.0/any/Mono.Cecil.dll"] = PackageFixture.Binary("cecil"),
                ["README.md"] = PackageFixture.Text("# Fixture"),
            },
            "DemaConsulting.Fixture.Tool.nuspec");
        return (package, assets);
    }

    /// <summary>
    ///     The package that bundles a tool under <c>tools/</c>, shaped like the SbomMark MSBuild package: the package has
    ///     no restore graph for the tool, the restore data of the tool project is the second assets file. The tool
    ///     references an internal library, which brings one package; the restore of every project recorded the unset
    ///     version <c>0.0.0</c>, while the package is 3.4.5.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The package path, the assets path of the packaged project and the assets path of the bundled tool.</returns>
    public static (string Package, string OwnAssets, string ToolAssets) PackageBundlingATool(PackageFixture fixture)
    {
        fixture.AddCachedPackage(
            "Antlr4.Runtime.Standard",
            "4.13.1",
            "<authors>Sam Harwell</authors><license type=\"expression\">BSD-3-Clause</license><projectUrl>https://github.com/antlr/antlr4</projectUrl>",
            new Dictionary<string, byte[]> { ["lib/netstandard2.0/Antlr4.Runtime.Standard.dll"] = PackageFixture.Binary("antlr") });

        var ownAssets = fixture.Assets("Fixture.Build").ProjectVersion("0.0.0").Write("own.assets.json");
        var toolAssets = fixture.Assets("Fixture.Tool")
            .ProjectVersion("0.0.0")
            .Project("Fixture.Core", "0.0.0", ["Fixture.Core.dll"], new Dictionary<string, string> { ["Antlr4.Runtime.Standard"] = "4.13.1" })
            .Package("Antlr4.Runtime.Standard", "4.13.1", ["lib/netstandard2.0/Antlr4.Runtime.Standard.dll"])
            .Write("tool.assets.json");

        var package = fixture.WriteNupkg(
            "fixture.build.3.4.5.nupkg",
            PackageFixture.Nuspec("Fixture.Build", "3.4.5", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["build/Fixture.Build.targets"] = PackageFixture.Text("<Project />"),
                ["tasks/netstandard2.0/Fixture.Build.dll"] = PackageFixture.Binary("task"),
                ["tools/net10.0/Fixture.Tool.dll"] = PackageFixture.Binary("tool"),
                ["tools/net10.0/Fixture.Tool.exe"] = PackageFixture.Binary("tool-exe"),
                ["tools/net10.0/Fixture.Tool.deps.json"] = PackageFixture.Text("{}"),
                ["tools/net10.0/Fixture.Tool.runtimeconfig.json"] = PackageFixture.Text("{}"),
                ["tools/net10.0/Fixture.Core.xml"] = PackageFixture.Text("<doc />"),
                ["tools/net10.0/Fixture.Core.dll"] = PackageFixture.Binary("core"),
                ["tools/net10.0/Antlr4.Runtime.Standard.dll"] = PackageFixture.Binary("antlr"),
            },
            "Fixture.Build.nuspec");
        return (package, ownAssets, toolAssets);
    }

    /// <summary>
    ///     The package with native binaries next to the managed assemblies, shaped like Speech.Cli: ONNX Runtime and
    ///     PortAudio, bundled into a tool package that declares no dependency.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The package path and the assets path.</returns>
    public static (string Package, string Assets) NativeBinaries(PackageFixture fixture)
    {
        var onnx = new Dictionary<string, byte[]>
        {
            ["lib/net8.0/Microsoft.ML.OnnxRuntime.dll"] = PackageFixture.Binary("onnx-managed"),
            ["runtimes/win-x64/native/onnxruntime.dll"] = PackageFixture.Binary("onnx-win"),
            ["runtimes/linux-x64/native/libonnxruntime.so"] = PackageFixture.ElfBinary("onnx-linux"),
        };
        var portAudio = new Dictionary<string, byte[]>
        {
            ["lib/net8.0/PortAudioSharp.dll"] = PackageFixture.Binary("portaudio-managed"),
            ["runtimes/win-x64/native/portaudio.dll"] = PackageFixture.Binary("portaudio-win"),
        };
        fixture.AddCachedPackage("Microsoft.ML.OnnxRuntime", "1.20.0", "<authors>Microsoft</authors><license type=\"expression\">MIT</license>", onnx);
        fixture.AddCachedPackage("PortAudioSharp2", "1.0.4", "<authors>Fangjun Kuang</authors><license type=\"expression\">MIT</license>", portAudio);

        var assets = fixture.Assets("DemaConsulting.Fixture.Speech")
            .Package("Microsoft.ML.OnnxRuntime", "1.20.0", [.. onnx.Keys], direct: true, suppress: true)
            .Package("PortAudioSharp2", "1.0.4", [.. portAudio.Keys], direct: true, suppress: true)
            .Write();

        var payload = new Dictionary<string, byte[]>
        {
            ["tools/net10.0/any/DotnetToolSettings.xml"] = PackageFixture.Text("<DotNetCliTool />"),
            ["tools/net10.0/any/DemaConsulting.Fixture.Speech.dll"] = PackageFixture.Binary("speech"),
        };
        foreach (var pair in onnx.Concat(portAudio))
        {
            payload[string.Concat("tools/net10.0/any/", pair.Key.AsSpan(pair.Key.StartsWith("lib/", StringComparison.Ordinal) ? "lib/net8.0/".Length : 0))] = pair.Value;
        }

        var package = fixture.WriteNupkg(
            "demaconsulting.fixture.speech.2.0.0.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Speech", "2.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            payload,
            "DemaConsulting.Fixture.Speech.nuspec");
        return (package, assets);
    }

    /// <summary>
    ///     A library whose nuspec declares a dependency (with a transitive dependency of its own), and which also has
    ///     an analyzer package that is build-only.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The package path and the assets path.</returns>
    public static (string Package, string Assets) DeclaredDependencies(PackageFixture fixture)
    {
        fixture.AddCachedPackage(
            "Declared.Pkg",
            "1.0.0",
            "<authors>Declared Authors</authors><license type=\"expression\">Apache-2.0</license><projectUrl>https://example.org/declared</projectUrl><copyright>Copyright Declared</copyright>",
            new Dictionary<string, byte[]> { ["lib/net10.0/Declared.Pkg.dll"] = PackageFixture.Binary("declared") });
        fixture.AddCachedPackage("Declared.Transitive", "2.0.0", "<authors>Transitive Authors</authors><license type=\"expression\">MIT</license>");
        fixture.AddCachedPackage("Analyzer.Pkg", "3.0.0", "<authors>Analyzer Authors</authors><license type=\"expression\">MIT</license>", new Dictionary<string, byte[]> { ["analyzers/dotnet/cs/Analyzer.Pkg.dll"] = PackageFixture.Binary("analyzer") });

        var assets = fixture.Assets("Fixture.Lib")
            .Package("Declared.Pkg", "1.0.0", ["lib/net10.0/Declared.Pkg.dll"], new Dictionary<string, string> { ["Declared.Transitive"] = "2.0.0" }, direct: true)
            .Package("Declared.Transitive", "2.0.0", ["lib/net10.0/Declared.Transitive.dll"])
            .Package("Analyzer.Pkg", "3.0.0", ["analyzers/dotnet/cs/Analyzer.Pkg.dll"], direct: true, suppress: true)
            .Write();

        var package = fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec(
                "Fixture.Lib",
                "1.0.0",
                "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license><projectUrl>https://example.org/lib</projectUrl>",
                new Dictionary<string, string> { ["Declared.Pkg"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");
        return (package, assets);
    }

    /// <summary>
    ///     Creates a pack-only project: a package without managed code of its own whose restore graph holds what the
    ///     SDK adds to a <c>netstandard2.0</c> project (<c>NETStandard.Library</c> and, beneath it,
    ///     <c>Microsoft.NETCore.Platforms</c>) and a build tool that the project references itself.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="platformsAlsoNeededByTool">True when the build tool depends on <c>Microsoft.NETCore.Platforms</c> too.</param>
    /// <returns>The package path and the assets path; the assets file has the target <c>netstandard2.0</c>.</returns>
    public static (string Package, string Assets) PackOnlyProject(PackageFixture fixture, bool platformsAlsoNeededByTool = false)
    {
        const string metadata = "<authors>Microsoft</authors><license type=\"expression\">MIT</license>";
        fixture.AddCachedPackage("NETStandard.Library", "2.0.3", metadata);
        fixture.AddCachedPackage("Microsoft.NETCore.Platforms", "1.1.0", metadata);
        fixture.AddCachedPackage("Fixture.BuildTool", "1.0.0", "<authors>Fixture</authors><license type=\"expression\">MIT</license>");
        var assets = fixture.Assets("Fixture.Native", "netstandard2.0")
            .Package("NETStandard.Library", "2.0.3", dependencies: new Dictionary<string, string> { ["Microsoft.NETCore.Platforms"] = "1.1.0" }, direct: true, autoReferenced: true)
            .Package("Microsoft.NETCore.Platforms", "1.1.0")
            .Package(
                "Fixture.BuildTool",
                "1.0.0",
                dependencies: platformsAlsoNeededByTool ? new Dictionary<string, string> { ["Microsoft.NETCore.Platforms"] = "1.1.0" } : null,
                direct: true,
                suppress: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.native.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Native", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]> { ["tools/readme.txt"] = PackageFixture.Text("native tool") },
            "Fixture.Native.nuspec");
        return (package, assets);
    }

    /// <summary>
    ///     Gets the model of a generated document.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The model.</returns>
    public static SbomModel ModelOf(SbomGenerationResult result) => result.Document.Model;

    /// <summary>
    ///     Gets the subject of a model, which a generated model always has.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The subject.</returns>
    public static Component SubjectOf(SbomModel model) =>
        model.Subject ?? throw new InvalidOperationException("The model has no subject.");

    /// <summary>
    ///     Finds the only component with a name.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="name">The name.</param>
    /// <returns>The component.</returns>
    public static Component Find(SbomModel model, string name) => model.Components.Values.Single(c => c.Name == name);

    /// <summary>
    ///     Checks whether a component contains a payload file.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="container">The container.</param>
    /// <param name="path">The package-relative path.</param>
    /// <returns>True when the container has a contains edge to the file.</returns>
    public static bool ContainsFile(SbomModel model, Component container, string path) =>
        model.Relationships.Any(r => r.From == container.Key && r.Kind == RelationshipKind.Contains && r.To == "file:" + path);

    /// <summary>
    ///     Gets the scopes of the depends-on edges that reach a component.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>The scopes.</returns>
    public static List<DependencyScope?> Scopes(SbomModel model, Component component) =>
        model.Relationships.Where(r => r.To == component.Key && r.Kind == RelationshipKind.DependsOn).Select(r => r.Scope).Distinct().ToList();
}
