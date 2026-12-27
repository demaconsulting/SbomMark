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

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of a project that only packs a nuspec, the way a repackaged tool with a native component is packed:
///     the implicit framework packages of the SDK are not part of what the package ships.
/// </summary>
public class NativeToolTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix, so that the embedded bytes do not depend on the clock.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     A source file that every language version of a <c>netstandard2.0</c> project compiles.
    /// </summary>
    private const string SourceFile = "namespace Sample { internal sealed class Source { } }\n";

    /// <summary>
    ///     The implicit framework packages of a <c>netstandard2.0</c> project: <c>NETStandard.Library</c>, and
    ///     <c>Microsoft.NETCore.Platforms</c> beneath it.
    /// </summary>
    private static readonly string[] ImplicitPackages = ["NETStandard.Library", "Microsoft.NETCore.Platforms"];

    /// <summary>
    ///     Proves that a project with a <c>NuspecFile</c> and no source file gets an SBOM without the implicit framework
    ///     packages, with no workaround property, and that the build does not warn about an empty assembly.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_CodelessNuspecProject_OmitsImplicitFrameworkPackages()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("NativeTool");

        // Act
        var result = workspace.Pack("SampleNativeTool.csproj", FixedTimestamp).Succeeded();

        // Assert: neither implicit package is listed, the build tool that the project references itself still is, and the
        // pack output has none of the warnings that the workaround of an empty assembly caused
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg"));
        var names = ComponentNames(cyclonedx);
        foreach (var implicitPackage in ImplicitPackages)
        {
            Assert.DoesNotContain(implicitPackage, names);
        }

        Assert.Contains("DemaConsulting.SbomMark.MSBuild", names);
        Assert.DoesNotContain("CS2008", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("CS8021", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same project with a source file keeps the implicit framework packages: only a project without
    ///     code is treated as a pack-only project, so the SBOM of an existing project does not change.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NuspecProjectWithSource_KeepsImplicitPackages()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        File.WriteAllText(workspace.PathOf("Source.cs"), SourceFile);

        // Act
        workspace.Pack("SampleNativeTool.csproj", FixedTimestamp).Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg"));
        var names = ComponentNames(cyclonedx);
        foreach (var implicitPackage in ImplicitPackages)
        {
            Assert.Contains(implicitPackage, names);
        }
    }

    /// <summary>
    ///     Proves that <c>SbomMarkExcludeImplicitPackages</c> set to <c>false</c> keeps the implicit packages of a
    ///     project without code, and set to <c>true</c> leaves them out of a project with code.
    /// </summary>
    [Theory]
    [InlineData("false", false, true)]
    [InlineData("true", true, false)]
    public void SbomMarkMsbuild_Pack_ExcludeImplicitPackagesProperty_OverridesTheDetection(string value, bool withSource, bool expectedListed)
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        if (withSource)
        {
            File.WriteAllText(workspace.PathOf("Source.cs"), SourceFile);
        }

        // Act
        workspace.Pack("SampleNativeTool.csproj", FixedTimestamp, $"-p:SbomMarkExcludeImplicitPackages={value}").Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg"));
        Assert.Equal(expectedListed, ComponentNames(cyclonedx).Contains("NETStandard.Library"));
    }

    /// <summary>
    ///     Proves that the <c>SbomMarkExcludePackage</c> items leave the named packages out of the SBOM of a project that
    ///     has code, and that a name that no package has is ignored.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ExcludePackageItem_LeavesNamedPackagesOut()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        File.WriteAllText(workspace.PathOf("Source.cs"), SourceFile);
        File.WriteAllText(
            workspace.PathOf("Directory.Build.props"),
            """
            <Project>
              <ItemGroup>
                <SbomMarkExcludePackage Include="NETStandard.Library;Microsoft.NETCore.Platforms" />
                <SbomMarkExcludePackage Include="No.Such.Package" />
              </ItemGroup>
            </Project>
            """);

        // Act
        workspace.Pack("SampleNativeTool.csproj", FixedTimestamp).Succeeded();

        // Assert: the named packages are gone, the package that the project references stays
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg"));
        var names = ComponentNames(cyclonedx);
        foreach (var implicitPackage in ImplicitPackages)
        {
            Assert.DoesNotContain(implicitPackage, names);
        }

        Assert.Contains("DemaConsulting.SbomMark.MSBuild", names);
    }

    /// <summary>
    ///     Proves that a multi-targeting project, which packs in the outer build, is detected the same way: without code
    ///     it leaves the implicit framework packages out, with code it keeps them.
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void SbomMarkMsbuild_Pack_MultiTargetNuspecProject_DetectsCodeInTheOuterBuild(bool withSource, bool expectedListed)
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        var project = workspace.PathOf("SampleNativeTool.csproj");
        File.WriteAllText(
            project,
            File.ReadAllText(project).Replace(
                "<TargetFramework>netstandard2.0</TargetFramework>",
                "<TargetFrameworks>netstandard2.0;net10.0</TargetFrameworks>",
                StringComparison.Ordinal));
        if (withSource)
        {
            File.WriteAllText(workspace.PathOf("Source.cs"), SourceFile);
        }

        // Act
        workspace.Pack("SampleNativeTool.csproj", FixedTimestamp).Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg"));
        Assert.Equal(expectedListed, ComponentNames(cyclonedx).Contains("NETStandard.Library"));
    }

    /// <summary>
    ///     Proves decision D76: a nuspec that declares the <c>DotnetTool</c> package type makes the packed package an
    ///     application without any property of the project: CycloneDX type <c>application</c>, SPDX
    ///     <c>primaryPackagePurpose</c> <c>APPLICATION</c>, no property that records the inference, no <c>--kind</c> in the
    ///     settings, and no NTIA finding on the pack output.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NuspecDotnetTool_SubjectIsApplicationWithoutProperty()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("NativeTool");

        // Act
        var result = workspace.Pack("SampleNativeTool.csproj", FixedTimestamp, "-p:SbomMarkConformance=ntia-2021").Succeeded();

        // Assert: the subject is an application in both formats
        var package = workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        Assert.Equal("application", SbomJson.Text(SbomJson.Subject(cyclonedx), "type"));
        Assert.Equal("APPLICATION", SpdxPurpose(package));

        // Assert: the project set no kind, so the tool was not given one, and the SBOM records no inference
        var settings = File.ReadAllLines(Assert.Single(Directory.GetFiles(workspace.PathOf("obj"), "settings.rsp", SearchOption.AllDirectories)));
        Assert.DoesNotContain(settings, line => line == "--kind");
        Assert.DoesNotContain("DotnetTool", SbomJson.Subject(cyclonedx).GetRawText(), StringComparison.Ordinal);

        // Assert: the application subject has no NTIA 2021 finding
        Assert.DoesNotContain("SBM70", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a kind that the project sets wins over the package type of the nuspec.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NuspecDotnetToolWithExplicitKind_ExplicitWins()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("NativeTool");

        // Act
        workspace.Pack("SampleNativeTool.csproj", FixedTimestamp, "-p:SbomMarkSubjectKind=library").Succeeded();

        // Assert
        var package = workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        Assert.Equal("library", SbomJson.Text(SbomJson.Subject(cyclonedx), "type"));
        Assert.Equal("LIBRARY", SpdxPurpose(package));
    }

    /// <summary>
    ///     Proves that a nuspec without the <c>DotnetTool</c> package type leaves the subject a library.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NuspecWithoutDotnetTool_SubjectStaysLibrary()
    {
        // Arrange: the same project and nuspec without the package type
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        var nuspec = workspace.PathOf("SampleNativeTool.nuspec");
        File.WriteAllText(
            nuspec,
            File.ReadAllText(nuspec).Replace("<packageType name=\"DotnetTool\" />", "<packageType name=\"Dependency\" />", StringComparison.Ordinal));

        // Act
        workspace.Pack("SampleNativeTool.csproj", FixedTimestamp).Succeeded();

        // Assert
        var package = workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        Assert.Equal("library", SbomJson.Text(SbomJson.Subject(cyclonedx), "type"));
        Assert.Equal("LIBRARY", SpdxPurpose(package));
    }

    /// <summary>
    ///     Proves that the pack target no longer passes the library fallback as a kind, so the SBOM of an ordinary library
    ///     project does not change (a library), and that a project that is a tool or an executable still passes
    ///     <c>application</c>.
    /// </summary>
    [Theory]
    [InlineData("Direct", "SampleLib.csproj", "SampleLib.*.nupkg", "library")]
    [InlineData("Tool", "SampleTool.csproj", "SampleTool.*.nupkg", "application")]
    public void SbomMarkMsbuild_Pack_KindOfOrdinaryProjects_Unchanged(string fixture, string project, string package, string expected)
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare(fixture);

        // Act
        workspace.Pack(project, FixedTimestamp).Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage(package));
        Assert.Equal(expected, SbomJson.Text(SbomJson.Subject(cyclonedx), "type"));
        var settings = File.ReadAllLines(Assert.Single(Directory.GetFiles(workspace.PathOf("obj"), "settings.rsp", SearchOption.AllDirectories)));
        Assert.Equal(expected == "application", settings.Contains("--kind"));
    }

    /// <summary>
    ///     Proves the acceptance of the hash file: the component that the decoration declares with
    ///     <c>hashes.sha512-file</c> carries the SHA-256 and SHA-512 that an independent computation of the file gives,
    ///     in both formats, and the file, which lies outside the package, is not embedded.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_DecorationHashFile_MatchesCiHashes()
    {
        // Arrange: the upstream archive is a binary file next to the project, outside the files of the nuspec
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        var download = workspace.PathOf(Path.Join("downloads", "native-core-3.9-windows-x86_64.zip"));
        File.WriteAllBytes(download, [.. Enumerable.Range(0, 200000).Select(i => (byte)((i * 7) ^ (i >> 5)))]);

        // Act
        var result = workspace.Pack("SampleNativeTool.csproj", FixedTimestamp, "-p:SbomMarkConformance=ntia-2021").Succeeded();

        // Assert: both formats carry the hashes that CI would compute independently
        var package = workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg");
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(download)));
        var sha512 = Convert.ToHexStringLower(SHA512.HashData(File.ReadAllBytes(download)));
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var core = SbomJson.Find(cyclonedx, "Native Core") ?? throw new InvalidOperationException("The SBOM has no Native Core component.");
        var hashes = core.GetProperty("hashes").EnumerateArray().ToDictionary(h => SbomJson.Text(h, "alg")!, h => SbomJson.Text(h, "content")!);
        Assert.Equal(sha256, hashes["SHA-256"]);
        Assert.Equal(sha512, hashes["SHA-512"]);
        Assert.Equal(2, hashes.Count);
        using var spdx = System.Text.Json.JsonDocument.Parse(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry));
        var spdxCore = spdx.RootElement.GetProperty("packages").EnumerateArray().First(p => SbomJson.Text(p, "name") == "Native Core");
        var checksums = spdxCore.GetProperty("checksums").EnumerateArray().ToDictionary(c => SbomJson.Text(c, "algorithm")!, c => SbomJson.Text(c, "checksumValue")!);
        Assert.Equal(sha256, checksums["SHA256"]);
        Assert.Equal(sha512, checksums["SHA512"]);

        // Assert: the file was read and not embedded, and the native binary is accounted for by the decoration
        Assert.DoesNotContain(PackageTestHarness.EntryNames(package), name => name.Contains("downloads", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
        Assert.True(File.Exists(download));
        Assert.DoesNotContain("SBM3016", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM4011", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM70", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a decoration that names a download that does not exist fails the pack with SBM4011, which names
    ///     the path, and that no package is produced.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_DecorationHashFileMissing_FailsWithSbm4011()
    {
        // Arrange: the download is gone
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        File.Delete(workspace.PathOf(Path.Join("downloads", "native-core-3.9-windows-x86_64.zip")));

        // Act
        var result = workspace.Pack("SampleNativeTool.csproj", FixedTimestamp);

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("SBM4011", result.Output, StringComparison.Ordinal);
        Assert.Contains("native-core-3.9-windows-x86_64.zip", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an empty entry of the <c>SbomMarkDecorationVariables</c> property is skipped, so the default of the
    ///     decoration file applies, that a value that the property has wins, and that an item with an empty value passes
    ///     the empty value.
    /// </summary>
    /// <param name="channelArgument">The argument that sets the channel property, or null to leave it unset.</param>
    /// <param name="expected">The text that the description of the component must have.</param>
    [Theory]
    [InlineData(null, "The bundled native program (stable channel)")]
    [InlineData("-p:NativeChannel=beta", "The bundled native program (beta channel)")]
    public void SbomMarkMsbuild_Pack_EmptyDecorationVariable_UsesYamlDefault(string? channelArgument, string expected)
    {
        // Arrange: the project passes channel= when its property is not set
        using var workspace = PackageTestHarness.Prepare("NativeTool");

        // Act
        workspace.Pack("SampleNativeTool.csproj", [FixedTimestamp, .. channelArgument == null ? Array.Empty<string>() : [channelArgument]]).Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg"));
        var core = SbomJson.Find(cyclonedx, "Native Core") ?? throw new InvalidOperationException("The SBOM has no Native Core component.");
        Assert.Equal(expected, SbomJson.Text(core, "description"));
    }

    /// <summary>
    ///     Proves that an <c>SbomMarkDecorationVariable</c> item with an empty value still passes the empty value, which is
    ///     the documented way to set a variable to the empty string.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_EmptyDecorationVariableItem_PassesEmptyValue()
    {
        // Arrange: the item sets the channel to the empty string
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        File.WriteAllText(
            workspace.PathOf("Directory.Build.props"),
            """
            <Project>
              <ItemGroup>
                <SbomMarkDecorationVariable Include="channel" Value="" />
              </ItemGroup>
            </Project>
            """);

        // Act
        workspace.Pack("SampleNativeTool.csproj", FixedTimestamp).Succeeded();

        // Assert: the empty value replaced the default
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg"));
        var core = SbomJson.Find(cyclonedx, "Native Core") ?? throw new InvalidOperationException("The SBOM has no Native Core component.");
        Assert.Equal("The bundled native program ( channel)", SbomJson.Text(core, "description"));
    }

    /// <summary>
    ///     Proves that the packed tool verifies the package of the realistic native tool against its embedded SBOM, and that
    ///     the native binary is accounted for by the decoration (no SBM3016).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NativeToolWithHashFile_VerifyPasses()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("NativeTool");
        var result = workspace.Pack("SampleNativeTool.csproj", FixedTimestamp).Succeeded();
        var package = workspace.OnlyPackage("Sample.NativeTool.1.2.3.nupkg");
        var tool = Path.Join(
            PackageTestHarness.SharedPackageCache,
            PackageTestHarness.PackageId.ToLowerInvariant(),
            PackageTestHarness.PackageVersion,
            "tools",
            "net10.0",
            "DemaConsulting.SbomMark.Tool.dll");
        Assert.True(File.Exists(tool), $"The tool of the package under test is not at {tool}");

        // Act: run the packed tool, as a consumer of the package would
        var verify = FixtureWorkspace.Dotnet(workspace.Root, new Dictionary<string, string?>(), [tool, "verify", package]);

        // Assert
        Assert.True(verify.ExitCode == 0, $"verify failed (exit {verify.ExitCode}).\n{verify.Output}");
        Assert.DoesNotContain("SBM3016", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Reads the primary package purpose of the subject from the embedded SPDX SBOM of a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns>The purpose of the package that is named like the subject.</returns>
    private static string? SpdxPurpose(string package)
    {
        using var spdx = System.Text.Json.JsonDocument.Parse(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry));
        var subject = spdx.RootElement.GetProperty("packages").EnumerateArray().First(p => SbomJson.Text(p, "name") == "Sample.NativeTool");
        return SbomJson.Text(subject, "primaryPackagePurpose");
    }

    /// <summary>
    ///     Lists the names of the components of an SBOM other than the subject.
    /// </summary>
    /// <param name="cyclonedx">The CycloneDX document.</param>
    /// <returns>The component names.</returns>
    private static HashSet<string> ComponentNames(System.Text.Json.JsonDocument cyclonedx) =>
        [.. SbomJson.Components(cyclonedx).Select(c => SbomJson.Text(c, "name") ?? string.Empty)];
}
