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

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of a repository that packs several projects that reference each other (decision D28), shaped
///     like a tool repository: an internal library that is never published, a published library with a third-party
///     dependency, and a tool that bundles both.
/// </summary>
public class MultiProjectTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     Proves that the tool package records the internal library as a first-party component without a NuGet
    ///     identity, the published library under its package identity and the third-party package that it brings, each
    ///     with the binary that ships.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ToolShaped_BundledProjectsAreRecordedByKind()
    {
        // Arrange and act: pack the tool, which bundles the other two projects
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", FixedTimestamp).Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Tool.*.nupkg"));
        Assert.Equal("application", SbomJson.Text(SbomJson.Subject(cyclonedx), "type"));

        var core = SbomJson.Find(cyclonedx, "Sample.Core");
        Assert.NotNull(core);
        Assert.Equal("pkg:generic/Sample.Core@2.0.0", SbomJson.Text(core.Value, "purl"));
        Assert.Equal("required", SbomJson.Text(core.Value, "scope"));
        Assert.Contains("Sample.Core.dll", core.Value.GetProperty("components")[0].GetProperty("name").GetString(), StringComparison.Ordinal);

        var library = SbomJson.Find(cyclonedx, "Sample.Lib");
        Assert.NotNull(library);
        Assert.Equal("pkg:nuget/Sample.Lib@2.0.0", SbomJson.Text(library.Value, "purl"));
        Assert.Contains("Newtonsoft.Json", SbomJson.Components(cyclonedx).Select(c => SbomJson.Text(c, "name")));
    }

    /// <summary>
    ///     Proves that every binary in the tool package is recorded in the SBOM, under the component that brought it
    ///     or under the subject, and that generation reported no binary that it could not attribute (SBM3016).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ToolShaped_EveryShippedDllMapsToAComponent()
    {
        // Arrange and act
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var result = workspace.Pack("Sample.Tool/Sample.Tool.csproj", FixedTimestamp).Succeeded();

        // Assert: every dll of the package is a file of the SBOM, under a component or the subject
        var package = workspace.OnlyPackage("Sample.Tool.*.nupkg");
        var dlls = PackageTestHarness.EntryNames(package).Where(name => name.EndsWith(".dll", StringComparison.Ordinal)).ToList();
        Assert.True(dlls.Count >= 10, $"Expected the tool, its libraries and their packages, found {dlls.Count} dlls.");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var files = SbomJson.FileNames(cyclonedx);
        Assert.All(dlls, dll => Assert.Contains(dll, files));
        Assert.DoesNotContain("SBM3016", result.Output, StringComparison.Ordinal);

        // Assert: the dlls of the bundled projects and of the third-party package are under their own components
        foreach (var (component, dll) in new[]
                 {
                     ("Sample.Core", "tools/net10.0/any/Sample.Core.dll"),
                     ("Sample.Lib", "tools/net10.0/any/Sample.Lib.dll"),
                     ("Newtonsoft.Json", "tools/net10.0/any/Newtonsoft.Json.dll")
                 })
        {
            var owner = SbomJson.Find(cyclonedx, component)!.Value;
            Assert.Contains(owner.GetProperty("components").EnumerateArray(), file => SbomJson.Text(file, "name") == dll);
        }
    }

    /// <summary>
    ///     Proves that the published library that the tool bundles carries the license of its own project (Apache-2.0),
    ///     in the SBOM of the tool (MIT) and in its own SBOM, and that the internal library that is never published keeps
    ///     the license of the tool (decision D68).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ToolShaped_BundledPublishedSiblingCarriesItsOwnLicense()
    {
        // Arrange: pack the published library and the tool
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        workspace.Pack("Sample.Lib/Sample.Lib.csproj", FixedTimestamp).Succeeded();
        var result = workspace.Pack("Sample.Tool/Sample.Tool.csproj", FixedTimestamp).Succeeded();

        // Act
        using var libraryDocument = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Lib.*.nupkg"));
        using var toolDocument = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Tool.*.nupkg"));

        // Assert: the tool is MIT, the bundled published library Apache-2.0 as in its own SBOM, the internal library MIT
        Assert.Contains("MIT", SbomJson.Subject(toolDocument).GetProperty("licenses").ToString(), StringComparison.Ordinal);
        var bundled = SbomJson.Find(toolDocument, "Sample.Lib")!.Value.GetProperty("licenses").ToString();
        Assert.Contains("Apache-2.0", bundled, StringComparison.Ordinal);
        Assert.DoesNotContain("MIT", bundled, StringComparison.Ordinal);
        Assert.Contains("Apache-2.0", SbomJson.Subject(libraryDocument).GetProperty("licenses").ToString(), StringComparison.Ordinal);
        var internalLibrary = SbomJson.Find(toolDocument, "Sample.Core")!.Value.GetProperty("licenses").ToString();
        Assert.Contains("MIT", internalLibrary, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3004", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the sibling packages of one release agree: the published library has the same identity in its
    ///     own SBOM and in the SBOM of the tool that bundles it, and the third-party package has the same identity in
    ///     both.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ToolShaped_SiblingSbomsShareIdentities()
    {
        // Arrange: pack the published library and the tool of one release
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        workspace.Pack("Sample.Lib/Sample.Lib.csproj", FixedTimestamp).Succeeded();
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", FixedTimestamp).Succeeded();

        // Act
        using var libraryDocument = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Lib.*.nupkg"));
        using var toolDocument = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Tool.*.nupkg"));

        // Assert: the identity of the library in the tool SBOM is the identity of the subject of its own SBOM
        var subject = SbomJson.Subject(libraryDocument);
        var bundled = SbomJson.Find(toolDocument, "Sample.Lib")!.Value;
        Assert.Equal(SbomJson.Text(subject, "purl"), SbomJson.Text(bundled, "purl"));
        Assert.Equal(SbomJson.Text(subject, "bom-ref"), SbomJson.Text(bundled, "bom-ref"));

        // Assert: each SBOM repeats the third-party package, with the same identity
        var fromLibrary = SbomJson.Find(libraryDocument, "Newtonsoft.Json")!.Value;
        var fromTool = SbomJson.Find(toolDocument, "Newtonsoft.Json")!.Value;
        Assert.Equal(SbomJson.Text(fromLibrary, "purl"), SbomJson.Text(fromTool, "purl"));
    }

    /// <summary>
    ///     Proves that a project whose <c>AssemblyName</c> differs from its package id and project name, and a bundled
    ///     project whose <c>AssemblyName</c> differs from its project name, give no SBM3016: the binaries are
    ///     attributed with the assembly names that the build and the restore data report.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ToolShaped_CustomAssemblyNames_NoUnattributedBinaries()
    {
        // Arrange and act: pack the tool with a custom assembly name for itself and for the internal library
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var result = workspace.Pack(
            "Sample.Tool/Sample.Tool.csproj",
            FixedTimestamp,
            "-p:SampleToolAssemblyName=Sample.Cli",
            "-p:SampleCoreAssemblyName=Sample.Engine").Succeeded();

        // Assert: the binaries carry the custom names, and none was reported as unattributed
        var package = workspace.OnlyPackage("Sample.Tool.*.nupkg");
        var names = PackageTestHarness.EntryNames(package).ToList();
        Assert.Contains("tools/net10.0/any/Sample.Cli.dll", names);
        Assert.Contains("tools/net10.0/any/Sample.Engine.dll", names);
        Assert.DoesNotContain("SBM3016", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a solution pack builds and packs the projects in parallel (<c>-m</c>, the default of a developer
    ///     build and of CI) and finishes: every packable project gets its package and its embedded
    ///     SBOMs, and the tool, which bundles the library, records the library by its package identity. The run is
    ///     bounded in time, so a hang in the parallel pack fails the test instead of stalling the suite (decision D62).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SolutionInParallel_CompletesWithEveryPackageEmbedded()
    {
        // Arrange and act: pack the solution with several build nodes, within a time limit
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var result = workspace.Pack("Sample.slnx", FixedTimestamp, "-m:4").Succeeded();

        // Assert: both packable projects have their package and SBOMs; the internal library has none
        foreach (var id in new[] { "Sample.Lib", "Sample.Tool" })
        {
            var package = workspace.OnlyPackage($"{id}.*.nupkg");
            using var cyclonedx = PackageTestHarness.CycloneDx(package);
            Assert.Equal(id, SbomJson.Text(SbomJson.Subject(cyclonedx), "name"));
            Assert.Contains(SbomJson.SpdxEntry, PackageTestHarness.EntryNames(package));
        }

        Assert.Empty(workspace.Packages("Sample.Core.*.nupkg"));
        using var tool = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Tool.*.nupkg"));
        Assert.Equal("pkg:nuget/Sample.Lib@2.0.0", SbomJson.Text(SbomJson.Find(tool, "Sample.Lib")!.Value, "purl"));
        Assert.DoesNotContain("SBM3016", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the task host (<c>SbomMarkTaskHost</c>, decision D47) lets the next build replace the task
    ///     assembly while MSBuild keeps its worker nodes: a parallel solution pack runs with node reuse and loads the task
    ///     assembly from a copy in the workspace, the copy is then replaced (which fails where a kept node holds the file),
    ///     and a second pack with a changed input regenerates the SBOMs from the replaced assembly.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_TaskHostWithNodeReuse_NextBuildReplacesTaskAssembly()
    {
        // Arrange: a copy of the task assembly of the package under test, which the project loads through SbomMarkTaskAssembly
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var package = PackageTestHarness.FindPackage(PackageTestHarness.ResolvePackagesDir())!;
        var copy = workspace.PathOf("task/DemaConsulting.SbomMark.MSBuild.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.WriteAllBytes(copy, PackageTestHarness.EntryBytes(package, "tasks/netstandard2.0/DemaConsulting.SbomMark.MSBuild.dll"));
        string[] Arguments(string supplier) =>
        [
            "pack", "Sample.slnx", "--configuration", "Release", "--output", workspace.PackageFolder, "-m:4", FixedTimestamp,
            "-p:SbomMarkTaskHost=true", $"-p:SbomMarkTaskAssembly={copy}", $"-p:SbomMarkSupplier={supplier}"
        ];

        // Act: pack with node reuse, replace the assembly, pack again with a changed supplier
        FixtureWorkspace.Dotnet(workspace.Root, new Dictionary<string, string?>(), Arguments("First Corp"), nodeReuse: true).Succeeded();
        var first = PackageTestHarness.EntryText(workspace.OnlyPackage("Sample.Lib.*.nupkg"), SbomJson.CycloneDxEntry);
        File.WriteAllBytes(copy, PackageTestHarness.EntryBytes(package, "tasks/netstandard2.0/DemaConsulting.SbomMark.MSBuild.dll"));
        File.SetLastWriteTimeUtc(copy, DateTime.UtcNow.AddMinutes(1));
        FixtureWorkspace.Dotnet(workspace.Root, new Dictionary<string, string?>(), Arguments("Second Corp"), nodeReuse: true).Succeeded();

        // Assert: no lock failure, and the second pack ran the task again
        Assert.Contains("First Corp", first, StringComparison.Ordinal);
        var second = PackageTestHarness.EntryText(workspace.OnlyPackage("Sample.Lib.*.nupkg"), SbomJson.CycloneDxEntry);
        Assert.Contains("Second Corp", second, StringComparison.Ordinal);
        Assert.DoesNotContain("First Corp", second, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the tool package still has the files that the SDK packs, so that SbomMark changes nothing but
    ///     the manifest entries.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ToolShaped_PayloadIsThatOfThePack()
    {
        // Arrange and act
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", FixedTimestamp).Succeeded();

        // Assert
        var package = workspace.OnlyPackage("Sample.Tool.*.nupkg");
        using var archive = ZipFile.OpenRead(package);
        Assert.NotNull(archive.GetEntry("tools/net10.0/any/DotnetToolSettings.xml"));
        Assert.NotNull(archive.GetEntry("tools/net10.0/any/Sample.Tool.dll"));
    }
}
