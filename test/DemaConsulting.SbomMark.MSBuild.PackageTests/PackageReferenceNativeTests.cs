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

using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of the hook for a Visual C++ style project that uses <c>PackageReference</c> (decision D45): a stub
///     with the shape of such a project imports the props and targets of the extracted extension, a <c>Build</c> target
///     that copies a prebuilt binary stands in for the compiler, and the restore result is a hand-written
///     <c>project.assets.json</c> with the target <c>native,Version=v0.0</c> that a native restore writes. The tests need
///     no C++ toolchain; they prove the hook, not the behavior of Visual Studio.
/// </summary>
public class PackageReferenceNativeTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix, so that the SBOM bytes do not depend on the clock.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     The folder of the SBOMs of the stub, which is the <c>sbommark</c> folder of its intermediate folder.
    /// </summary>
    private const string SidecarFolder = "obj/x64/Release/sbommark/";

    /// <summary>
    ///     Proves that building the stub binds the assets file of the project without a packages.config: the packages of
    ///     the native restore graph are components with the linkage that their content shows, the development dependency
    ///     is build-time, and no assets file is a user error.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_PackageReference_ListsRestoreGraph()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act
        var result = Build(workspace, FixedTimestamp).Succeeded();

        // Assert: the SBOM exists and the assets file was bound without an error
        var cyclonedxPath = workspace.PathOf(SidecarFolder + "Native.1.2.3.cdx.json");
        Assert.True(File.Exists(cyclonedxPath), "The CycloneDX SBOM is in the intermediate folder");
        Assert.DoesNotContain("SBM3001", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3002", result.Output, StringComparison.Ordinal);

        // Assert: the packages of the graph are components, the platform package is linked statically, and the headers are
        // compiled into the output
        using var cyclonedx = JsonDocument.Parse(File.ReadAllBytes(cyclonedxPath));
        var platform = SbomJson.Find(cyclonedx, "Contoso.Platform.windows")!.Value;
        var headers = SbomJson.Find(cyclonedx, "Contoso.Platform.headers")!.Value;
        Assert.Equal("required", SbomJson.Text(platform, "scope"));
        Assert.Equal("static", Property(platform, "sbommark:linkage"));
        Assert.Equal("embedded-source", Property(headers, "sbommark:linkage"));
        Assert.Contains("project-assets", Property(platform, "sbommark:detector") ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("excluded", SbomJson.Text(SbomJson.Find(cyclonedx, "Contoso.Build.Tool")!.Value, "scope"));
        Assert.Contains("Native.exe", SbomJson.FileNames(cyclonedx));
        var dependency = cyclonedx.RootElement.GetProperty("dependencies").EnumerateArray().Single(d => SbomJson.Text(d, "ref") == SbomJson.Text(platform, "bom-ref"));
        Assert.Contains(SbomJson.Text(headers, "bom-ref"), dependency.GetProperty("dependsOn").EnumerateArray().Select(d => d.GetString()));
    }

    /// <summary>
    ///     Proves that <c>SbomMarkProjectAssets</c> set to false turns the automatic use of the assets file off, which
    ///     leaves the project without evidence and so without an SBOM, and that a project that has a
    ///     <c>packages.config</c> does not bind the assets file by itself.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_PackageReference_OptOutOrPackagesConfig_NoAssets()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act and assert: the switch leaves the build output alone
        Build(workspace, "-p:SbomMarkProjectAssets=false").Succeeded();
        Assert.True(File.Exists(workspace.PathOf("bin/x64/Release/Native.exe")));
        Assert.False(Directory.Exists(workspace.PathOf(SidecarFolder)), "SbomMarkProjectAssets=false");

        // Act and assert: a packages.config makes the project a packages.config project, whose SBOM lists its packages
        File.WriteAllText(
            workspace.PathOf("packages.config"),
            "<packages><package id=\"Contoso.Platform.headers\" version=\"1.1.0\" targetFramework=\"native\" /></packages>");
        Build(workspace, FixedTimestamp, "-v:n").Succeeded();
        using var cyclonedx = JsonDocument.Parse(File.ReadAllBytes(workspace.PathOf(SidecarFolder + "Native.1.2.3.cdx.json")));
        Assert.DoesNotContain("project-assets", Property(SbomJson.Find(cyclonedx, "Contoso.Platform.headers")!.Value, "sbommark:detector") ?? string.Empty, StringComparison.Ordinal);
        Assert.Null(SbomJson.Find(cyclonedx, "Contoso.Platform.windows"));

        // Act and assert: a packages.config that SbomMarkPackagesConfig names elsewhere is evidence too, so the assets
        // file is not bound by itself then either
        File.Delete(workspace.PathOf("packages.config"));
        Directory.CreateDirectory(workspace.PathOf("elsewhere"));
        File.WriteAllText(
            workspace.PathOf("elsewhere/packages.config"),
            "<packages><package id=\"Contoso.Platform.headers\" version=\"1.1.0\" targetFramework=\"native\" /></packages>");
        Build(workspace, FixedTimestamp, "-p:SbomMarkPackagesConfig=elsewhere/packages.config", "-v:n").Succeeded();
        using var named = JsonDocument.Parse(File.ReadAllBytes(workspace.PathOf(SidecarFolder + "Native.1.2.3.cdx.json")));
        Assert.Null(SbomJson.Find(named, "Contoso.Platform.windows"));
        Assert.NotNull(SbomJson.Find(named, "Contoso.Platform.headers"));
    }

    /// <summary>
    ///     Proves that the assets file is an input of the incremental build: a second build with unchanged inputs is
    ///     skipped, and a changed assets file regenerates the SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_PackageReference_AssetsChanged_Regenerates()
    {
        // Arrange
        using var workspace = PrepareStub();
        Build(workspace, FixedTimestamp).Succeeded();

        // Act and assert: unchanged inputs skip the hook
        var second = Build(workspace, FixedTimestamp, "-v:n").Succeeded();
        Assert.Contains("Skipping target \"SbomMarkGeneratePackagesConfig\"", second.Output, StringComparison.Ordinal);

        // Act and assert: a changed assets file regenerates
        File.AppendAllText(workspace.PathOf("obj/project.assets.json"), "\n");
        var changed = Build(workspace, FixedTimestamp, "-v:n").Succeeded();
        Assert.DoesNotContain("Skipping target \"SbomMarkGeneratePackagesConfig\"", changed.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Reads a property of a CycloneDX component.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value, or null when the component has no such property.</returns>
    private static string? Property(JsonElement component, string name) =>
        component.TryGetProperty("properties", out var properties)
            ? properties.EnumerateArray().Where(p => SbomJson.Text(p, "name") == name).Select(p => SbomJson.Text(p, "value")).FirstOrDefault()
            : null;

    /// <summary>
    ///     Builds the stub with <c>dotnet msbuild</c>, as a <c>vcxproj</c> is built with MSBuild.
    /// </summary>
    /// <param name="workspace">The workspace that holds the stub.</param>
    /// <param name="arguments">More arguments, for example <c>-p:Name=Value</c>.</param>
    /// <returns>The result of the build.</returns>
    private static DotnetResult Build(FixtureWorkspace workspace, params string[] arguments) =>
        FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            ["msbuild", "Native.vcxproj", "-t:Build", "-nodeReuse:false", "-p:NuGetPackageFolders=" + PackageFolder(workspace), .. arguments]);

    /// <summary>
    ///     Gets the global packages folder of the stub as the text that the assets file and the build properties share.
    ///     The package folders of the assets file are compared as text with those of the build, so both come from this one
    ///     string: a temporary folder can be spelled through a link (<c>/var</c> and <c>/private/var</c> on macOS), and a
    ///     path of the project directory that MSBuild resolves may differ from the one that the test wrote.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>The folder, with a trailing separator.</returns>
    private static string PackageFolder(FixtureWorkspace workspace) => workspace.PathOf("gpf") + Path.DirectorySeparatorChar;

    /// <summary>
    ///     Prepares the stub as a restore of <c>PackageReference</c> leaves it: the packed extension extracted into
    ///     <c>ext</c>, the native packages in a global packages folder, the assets file, and the prebuilt output.
    /// </summary>
    /// <returns>The workspace.</returns>
    private static FixtureWorkspace PrepareStub()
    {
        var workspace = PackageTestHarness.Prepare("PackageReferenceNative");
        try
        {
            var package = PackageTestHarness.FindPackage(PackageTestHarness.ResolvePackagesDir())!;
            var extension = workspace.PathOf("ext");
            ZipFile.ExtractToDirectory(package, extension);
            foreach (var file in Directory.GetFiles(extension, "*", SearchOption.AllDirectories))
            {
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
            }

            // The packages in the layout of the global packages folder (lowercase id and version folders)
            var folder = workspace.PathOf("gpf");
            WritePackage(folder, "Contoso.Platform.windows", "1.1.0", false, "lib/native/lib/Release/platform.lib", Encoding.ASCII.GetBytes("!<arch>\nplatform"));
            WritePackage(folder, "Contoso.Platform.headers", "1.1.0", false, "include/platform.h", Encoding.ASCII.GetBytes("#pragma once"));
            WritePackage(folder, "Contoso.Build.Tool", "1.0.0", true, "build/native/Contoso.Build.Tool.targets", Encoding.ASCII.GetBytes("<Project />"));

            // The restore result of a native project: the only target is native,Version=v0.0
            Directory.CreateDirectory(workspace.PathOf("obj"));
            File.WriteAllText(workspace.PathOf("obj/project.assets.json"), AssetsJson(PackageFolder(workspace)));

            // The prebuilt output that the Build target of the stub copies
            Directory.CreateDirectory(workspace.PathOf("Prebuilt"));
            File.WriteAllBytes(workspace.PathOf("Prebuilt/Native.exe"), [0x4D, 0x5A, 0x90, 0x00, 0x03]);
            return workspace;
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Writes the project.assets.json that a native restore writes for the packages of the stub.
    /// </summary>
    /// <param name="packageFolder">The global packages folder, with a trailing separator.</param>
    /// <returns>The JSON text.</returns>
    private static string AssetsJson(string packageFolder) =>
        $$"""
        {
          "version": 3,
          "targets": {
            "native,Version=v0.0": {
              "Contoso.Platform.windows/1.1.0": { "type": "package", "dependencies": { "Contoso.Platform.headers": "1.1.0" } },
              "Contoso.Platform.headers/1.1.0": { "type": "package" },
              "Contoso.Build.Tool/1.0.0": { "type": "package" }
            }
          },
          "libraries": {
            "Contoso.Platform.windows/1.1.0": { "type": "package", "sha512": "AAAA", "path": "contoso.platform.windows/1.1.0", "files": [ "lib/native/lib/Release/platform.lib" ] },
            "Contoso.Platform.headers/1.1.0": { "type": "package", "sha512": "BBBB", "path": "contoso.platform.headers/1.1.0", "files": [ "include/platform.h" ] },
            "Contoso.Build.Tool/1.0.0": { "type": "package", "sha512": "CCCC", "path": "contoso.build.tool/1.0.0", "files": [ "build/native/Contoso.Build.Tool.targets" ] }
          },
          "projectFileDependencyGroups": { "native,Version=v0.0": [ "Contoso.Platform.windows >= 1.1.0", "Contoso.Build.Tool >= 1.0.0" ] },
          "packageFolders": { {{JsonSerializer.Serialize(packageFolder)}}: {} },
          "project": {
            "version": "1.0.0",
            "restore": { "projectName": "Native" },
            "frameworks": {
              "native,Version=v0.0": {
                "dependencies": {
                  "Contoso.Platform.windows": { "target": "Package", "version": "[1.1.0, )" },
                  "Contoso.Build.Tool": { "target": "Package", "version": "[1.0.0, )", "suppressParent": "All" }
                }
              }
            }
          }
        }
        """;

    /// <summary>
    ///     Writes one native package into the global packages folder.
    /// </summary>
    /// <param name="folder">The global packages folder.</param>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="development">Whether the package is a development dependency.</param>
    /// <param name="file">The package-relative path of the file.</param>
    /// <param name="content">The content of the file.</param>
    private static void WritePackage(string folder, string id, string version, bool development, string file, byte[] content)
    {
        var directory = Path.Join(folder, id.ToLowerInvariant(), version);
        var path = Path.Join(directory, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        File.WriteAllText(
            Path.Join(directory, id.ToLowerInvariant() + ".nuspec"),
            $"<package><metadata><id>{id}</id><version>{version}</version><authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>" +
            (development ? "<developmentDependency>true</developmentDependency>" : string.Empty) +
            "</metadata></package>");
        File.WriteAllText(Path.Join(directory, ".nupkg.metadata"), "{\"version\":2,\"contentHash\":\"x\",\"source\":\"https://api.nuget.org/v3/index.json\"}");
    }
}
