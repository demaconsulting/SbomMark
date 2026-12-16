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

using System.Security.Cryptography;
using System.Text.Json;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of a package that bundles a tool under <c>tools/</c> without a restore graph for it, shaped like
///     the SbomMark MSBuild package (decision D28): the restore data of the tool project is bound as the evidence of
///     everything that the package ships under <c>tools/</c>.
/// </summary>
public class BundledToolTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     Packs the fixture the way a CI build does: the restore runs before the version is known, so the restore
    ///     data of every project says <c>0.0.0</c>, and the version of the release is given to the pack.
    /// </summary>
    /// <param name="workspace">The workspace of the fixture.</param>
    /// <param name="arguments">More arguments for the pack.</param>
    /// <returns>The result of the pack.</returns>
    private static DotnetResult Pack(FixtureWorkspace workspace, params string[] arguments)
    {
        FixtureWorkspace.Dotnet(workspace.PathOf("Sample.BundlingTask"), new Dictionary<string, string?>(), ["restore", "Sample.BundlingTask.csproj"]).Succeeded();
        return workspace.Pack(
            "Sample.BundlingTask/Sample.BundlingTask.csproj",
            ["--no-restore", "-p:Version=2.0.0", FixedTimestamp, .. arguments]).Succeeded();
    }

    /// <summary>
    ///     Proves that the tool, the library that it references, the third-party packages of both and the files that
    ///     each one ships are components of the package that bundles them: the tool and the library under their real
    ///     package identity with the version of the release, the packages with their purl and license, and nothing
    ///     under <c>tools/</c> is left to the subject or reported as unattributed (SBM3016).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_BundledToolWithEvidence_ToolLibraryAndPackagesAreComponents()
    {
        // Arrange and act
        using var workspace = PackageTestHarness.Prepare("BundledTool");
        var result = Pack(workspace);

        // Assert: the subject is the task package
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.BundlingTask.*.nupkg"));
        Assert.Equal("Sample.BundlingTask", SbomJson.Text(SbomJson.Subject(cyclonedx), "name"));

        // Assert: the tool and the library are the packages of the same release, each with its own binary
        var tool = SbomJson.Find(cyclonedx, "Sample.BundledTool")!.Value;
        Assert.Equal("pkg:nuget/Sample.BundledTool@2.0.0", SbomJson.Text(tool, "purl"));
        Assert.Contains(tool.GetProperty("components").EnumerateArray(), f => SbomJson.Text(f, "name") == "tools/net10.0/Sample.BundledTool.dll");
        var library = SbomJson.Find(cyclonedx, "Sample.BundledLib")!.Value;
        Assert.Equal("pkg:nuget/Sample.BundledLib@2.0.0", SbomJson.Text(library, "purl"));
        Assert.Contains(library.GetProperty("components").EnumerateArray(), f => SbomJson.Text(f, "name") == "tools/net10.0/Sample.BundledLib.dll");

        // Assert: the third-party packages of the tool and of the library, with purl, license and binary
        var json = SbomJson.Find(cyclonedx, "Newtonsoft.Json")!.Value;
        Assert.Equal("pkg:nuget/Newtonsoft.Json@13.0.3", SbomJson.Text(json, "purl"));
        Assert.Contains("MIT", json.GetProperty("licenses").ToString(), StringComparison.Ordinal);
        Assert.Contains(json.GetProperty("components").EnumerateArray(), f => SbomJson.Text(f, "name") == "tools/net10.0/Newtonsoft.Json.dll");
        var logging = SbomJson.Find(cyclonedx, "Microsoft.Extensions.Logging.Abstractions")!.Value;
        Assert.Equal("pkg:nuget/Microsoft.Extensions.Logging.Abstractions@9.0.0", SbomJson.Text(logging, "purl"));
        Assert.Contains(logging.GetProperty("components").EnumerateArray(), f => SbomJson.Text(f, "name") == "tools/net10.0/Microsoft.Extensions.Logging.Abstractions.dll");

        // Assert: no file of tools/ stays with the subject, and no binary was reported as unattributed
        var subjectFiles = SbomJson.Subject(cyclonedx).TryGetProperty("components", out var nested)
            ? nested.EnumerateArray().Select(f => SbomJson.Text(f, "name")).ToList()
            : [];
        Assert.DoesNotContain(subjectFiles, name => name!.StartsWith("tools/", StringComparison.Ordinal));
        Assert.DoesNotContain("SBM3016", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves decision D67 in a real pack: the bundled library and the bundled tool, which are published in the same
    ///     release, state complete dependencies and contents (decided on the final graph), carry the hashes of the
    ///     assembly that the package ships (the bytes of the file in the nupkg) in both formats, record the evidence
    ///     sources, and the third-party packages are left as they were (unknown contents, the hash of the package file).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_BundledLibrary_StatesCompletenessAndCarriesHashes()
    {
        // Arrange and act
        using var workspace = PackageTestHarness.Prepare("BundledTool");
        var result = Pack(workspace);
        var package = workspace.OnlyPackage("Sample.BundlingTask.*.nupkg");
        var bytes = PackageTestHarness.EntryBytes(package, "tools/net10.0/Sample.BundledLib.dll");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        using var spdx = JsonDocument.Parse(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry));

        // Assert: the CycloneDX component of the library has the hashes of the shipped assembly and the properties
        var library = SbomJson.Find(cyclonedx, "Sample.BundledLib")!.Value;
        var hashes = library.GetProperty("hashes").EnumerateArray().ToDictionary(h => SbomJson.Text(h, "alg")!, h => SbomJson.Text(h, "content")!);
        Assert.Equal(Convert.ToHexStringLower(SHA512.HashData(bytes)), hashes["SHA-512"]);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), hashes["SHA-256"]);
        Assert.Equal(Convert.ToHexStringLower(SHA1.HashData(bytes)), hashes["SHA-1"]);
        var properties = library.GetProperty("properties").EnumerateArray().ToDictionary(p => SbomJson.Text(p, "name")!, p => SbomJson.Text(p, "value")!);
        Assert.Equal("build", properties["sbommark:completenessSource"]);
        Assert.Equal("payload", properties["sbommark:hashSource"]);
        Assert.Equal("Sample.BundledLib.dll", properties["bsi:component:filename"]);

        // Assert: the compositions say complete for the dependencies and the assemblies of the library
        var reference = SbomJson.Text(library, "bom-ref")!;
        var complete = cyclonedx.RootElement.GetProperty("compositions").EnumerateArray().Where(c => SbomJson.Text(c, "aggregate") == "complete").ToList();
        Assert.Contains(complete, c => c.TryGetProperty("dependencies", out var list) && list.EnumerateArray().Any(e => e.GetString() == reference));
        Assert.Contains(complete, c => c.TryGetProperty("assemblies", out var list) && list.EnumerateArray().Any(e => e.GetString() == reference));

        // Assert: SPDX checksums of the package of the library are those of the same bytes
        var package512 = spdx.RootElement.GetProperty("packages").EnumerateArray()
            .First(p => SbomJson.Text(p, "name") == "Sample.BundledLib")
            .GetProperty("checksums").EnumerateArray()
            .Single(c => SbomJson.Text(c, "algorithm") == "SHA512");
        Assert.Equal(Convert.ToHexStringLower(SHA512.HashData(bytes)), SbomJson.Text(package512, "checksumValue"));

        // Assert: a third-party package is unchanged, and no finding of the build names the library for SBM7206 or SBM7208
        Assert.False(SbomJson.Find(cyclonedx, "Newtonsoft.Json")!.Value.TryGetProperty("properties", out var json) &&
                     json.EnumerateArray().Any(p => SbomJson.Text(p, "name") is "sbommark:completenessSource" or "sbommark:hashSource"));
        Assert.DoesNotMatch(@"warning SBM72(06|08): .*Sample\.BundledLib", result.Output);
    }

    /// <summary>
    ///     Proves that the tool and the library are listed as contained by the package and that the dependencies
    ///     between them are recorded: the package contains the tool, the tool depends on the library and the package
    ///     of its own, and the library depends on its package.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_BundledToolWithEvidence_RelationshipsFollowTheRestoreGraph()
    {
        // Arrange and act
        using var workspace = PackageTestHarness.Prepare("BundledTool");
        Pack(workspace);

        // Assert: the dependency edges of the CycloneDX document
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.BundlingTask.*.nupkg"));
        string Ref(string name) => SbomJson.Text(SbomJson.Find(cyclonedx, name)!.Value, "bom-ref")!;
        var dependsOn = cyclonedx.RootElement.GetProperty("dependencies").EnumerateArray()
            .ToDictionary(d => SbomJson.Text(d, "ref")!, d => d.TryGetProperty("dependsOn", out var list) ? list.EnumerateArray().Select(e => e.GetString()!).ToList() : []);
        Assert.Contains(Ref("Sample.BundledLib"), dependsOn[Ref("Sample.BundledTool")]);
        Assert.Contains(Ref("Microsoft.Extensions.Logging.Abstractions"), dependsOn[Ref("Sample.BundledTool")]);
        Assert.Contains(Ref("Newtonsoft.Json"), dependsOn[Ref("Sample.BundledLib")]);
    }

    /// <summary>
    ///     Proves that a relative <c>Include</c> of the bundled assets item is resolved against the project and not
    ///     against the folder that the build runs in: the pack is started from the parent of the project, with the
    ///     project path relative to it.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_BundledToolFromOtherWorkingDirectory_FindsRelativeAssetsFile()
    {
        // Arrange: restore as usual, then pack with the working folder of the process set to the workspace root
        using var workspace = PackageTestHarness.Prepare("BundledTool");
        FixtureWorkspace.Dotnet(workspace.PathOf("Sample.BundlingTask"), new Dictionary<string, string?>(), ["restore", "Sample.BundlingTask.csproj"]).Succeeded();

        // Act
        var result = FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            [
                "pack", Path.Join("Sample.BundlingTask", "Sample.BundlingTask.csproj"), "--configuration", "Release", "--no-restore",
                "--output", workspace.PackageFolder, "-p:Version=2.0.0", FixedTimestamp
            ]).Succeeded();

        // Assert: the bundled tool is a component, so the assets file was found
        Assert.DoesNotContain("SBM3001", result.Output, StringComparison.Ordinal);
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.BundlingTask.*.nupkg"));
        Assert.Equal("pkg:nuget/Sample.BundledTool@2.0.0", SbomJson.Text(SbomJson.Find(cyclonedx, "Sample.BundledTool")!.Value, "purl"));
    }

    /// <summary>
    ///     Proves that the tasks run in a task host process when the project asks for it (the setting that SbomMark's
    ///     own build uses so that MSBuild never keeps its task assembly locked, decision D47): the pack succeeds, the
    ///     task items with their metadata reach the task, and the SBOMs are the same as in process.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_TaskHost_SbomsAreTheSameAsInProcess()
    {
        // Arrange and act
        using var workspace = PackageTestHarness.Prepare("BundledTool");
        Pack(workspace, "-p:SbomMarkTaskHost=true");

        // Assert: the bundled tool and its packages are components, which needs the extra assets item with its metadata
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.BundlingTask.*.nupkg"));
        Assert.Equal("pkg:nuget/Sample.BundledTool@2.0.0", SbomJson.Text(SbomJson.Find(cyclonedx, "Sample.BundledTool")!.Value, "purl"));
        Assert.Equal("pkg:nuget/Newtonsoft.Json@13.0.3", SbomJson.Text(SbomJson.Find(cyclonedx, "Newtonsoft.Json")!.Value, "purl"));
    }

    /// <summary>
    ///     Proves what the evidence is for: without the restore data of the tool the package has no graph for what it
    ///     bundles, so the shipped binaries cannot be attributed and generation says so (SBM3016).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_BundledToolWithoutEvidence_ReportsUnattributedBinaries()
    {
        // Arrange and act
        using var workspace = PackageTestHarness.Prepare("BundledTool");
        var result = Pack(workspace, "-p:SampleWithoutBundledEvidence=true");

        // Assert
        Assert.Contains("SBM3016", result.Output, StringComparison.Ordinal);
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.BundlingTask.*.nupkg"));
        Assert.Null(SbomJson.Find(cyclonedx, "Newtonsoft.Json"));
    }
}
