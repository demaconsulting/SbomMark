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
    ///     Lists the names of the components of an SBOM other than the subject.
    /// </summary>
    /// <param name="cyclonedx">The CycloneDX document.</param>
    /// <returns>The component names.</returns>
    private static HashSet<string> ComponentNames(System.Text.Json.JsonDocument cyclonedx) =>
        [.. SbomJson.Components(cyclonedx).Select(c => SbomJson.Text(c, "name") ?? string.Empty)];
}
