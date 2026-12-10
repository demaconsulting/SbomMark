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
///     Package-level tests that consume the packed <c>DemaConsulting.SbomMark.MSBuild</c> package from a real
///     <c>dotnet pack</c> of a sample project: the package layout, the pack hook and the switch that turns it off.
/// </summary>
/// <remarks>
///     These tests exercise the package as a consumer gets it: NuGet restores it, imports its props and targets (from
///     <c>build/</c> for a direct reference, <c>buildMultiTargeting/</c> for the outer build of a multi-targeting
///     project and <c>buildTransitive/</c> through a project reference), loads the task from
///     <c>tasks/netstandard2.0/</c> and runs the tool from <c>tools/net10.0/</c>. They are the only tests that catch a
///     wrong path inside the package. The package must be packed first; see <see cref="PackageTestHarness"/>.
/// </remarks>
public class PackageIntegrationTests
{
    /// <summary>
    ///     Proves that packing a project that references the package runs the SbomMark task after the package is
    ///     produced and embeds the SBOMs into it.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_NuGetPackage_PackProject_RunsSbomMarkTask()
    {
        // Arrange: a copy of the sample project that references the package under test
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: pack the sample project
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: the package that the pack wrote holds both SBOMs, which only the task writes
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        var entries = PackageTestHarness.EntryNames(package);
        Assert.Contains(SbomJson.CycloneDxEntry, entries);
        Assert.Contains(SbomJson.SpdxEntry, entries);
    }

    /// <summary>
    ///     Proves that setting <c>SbomMarkEnabled</c> to <c>false</c> keeps the SbomMark task from running.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_NuGetPackage_SbomMarkDisabled_SkipsSbomMarkTask()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: pack the sample project with SbomMark turned off
        var result = workspace.Pack("SampleLib.csproj", "-p:SbomMarkEnabled=false").Succeeded();

        // Assert: the package has no manifest and the log has no SbomMark diagnostic
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        Assert.DoesNotContain(PackageTestHarness.EntryNames(package), name => name.StartsWith("_manifest/", StringComparison.Ordinal));
        Assert.DoesNotContain("SBM", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a project that gets the package only through a project reference imports the package's
    ///     buildTransitive props and targets, which embed the SBOMs when the project is packed.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_NuGetPackage_TransitiveConsumer_RunsSbomMarkTask()
    {
        // Arrange: SampleApp references SampleLib, which references the package under test
        using var workspace = PackageTestHarness.Prepare("Transitive");

        // Act: pack SampleApp
        workspace.Pack("SampleApp/SampleApp.csproj").Succeeded();

        // Assert: NuGet imported the buildTransitive targets, and the package of SampleApp holds the SBOMs
        var nugetTargets = File.ReadAllText(workspace.PathOf("SampleApp/obj/SampleApp.csproj.nuget.g.targets"));
        Assert.Contains("buildTransitive", nugetTargets);
        Assert.Contains("DemaConsulting.SbomMark.MSBuild.targets", nugetTargets);
        var package = workspace.OnlyPackage("SampleApp.*.nupkg");
        Assert.Contains(SbomJson.CycloneDxEntry, PackageTestHarness.EntryNames(package));
    }

    /// <summary>
    ///     Proves that the package has the final layout: props and targets for direct, multi-targeting and transitive
    ///     consumers, the shared files, the task assembly, the bundled tool, and no <c>lib/</c> folder.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Package_LayoutEntries_AreThoseOfTheFinalLayout()
    {
        // Arrange
        var package = PackageTestHarness.FindPackage(PackageTestHarness.SkipIfPackageAbsent())!;

        // Act
        var entries = PackageTestHarness.EntryNames(package);

        // Assert
        foreach (var folder in new[] { "build", "buildMultiTargeting", "buildTransitive", "buildCommon" })
        {
            Assert.Contains($"{folder}/DemaConsulting.SbomMark.MSBuild.targets", entries);
            Assert.Contains($"{folder}/DemaConsulting.SbomMark.MSBuild.props", entries);
        }

        Assert.Contains("tasks/netstandard2.0/DemaConsulting.SbomMark.MSBuild.dll", entries);
        Assert.Contains("tools/net10.0/DemaConsulting.SbomMark.Tool.dll", entries);
        Assert.Contains("tools/net10.0/DemaConsulting.SbomMark.dll", entries);
        Assert.Contains("tools/net10.0/DemaConsulting.SbomMark.Tool.runtimeconfig.json", entries);
        Assert.DoesNotContain(entries, name => name.StartsWith("lib/", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, name => name.StartsWith("tools/netstandard2.0/", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, name => name.EndsWith(".pdb", StringComparison.Ordinal));
    }
}
