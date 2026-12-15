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

using System.Text.RegularExpressions;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of whether the extension flows to the consumers of the package that references it. The extension
///     is a development dependency, but only a reference with <c>PrivateAssets="all"</c> keeps it out of the dependencies
///     of the consumer's package: <c>dotnet add package</c> writes that attribute, and a reference written by hand has
///     to carry it.
/// </summary>
public class ReferenceFlowTests
{
    /// <summary>
    ///     The reference of the sample project that the tests rewrite, as the fixture writes it.
    /// </summary>
    private const string FixtureReference = "<PackageReference Include=\"DemaConsulting.SbomMark.MSBuild\" Version=\"0.0.0\" PrivateAssets=\"all\" />";

    /// <summary>
    ///     Proves that a hand-written reference without <c>PrivateAssets</c> makes the extension a dependency of the
    ///     package that is packed, so that every consumer of that package restores it: the documented reason for writing
    ///     the attribute.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_OrdinaryPackageReference_ExtensionFlowsAsDependency()
    {
        // Arrange: the sample project with an ordinary reference
        using var workspace = PackageTestHarness.Prepare("Direct");
        ReplaceReference(workspace, $"<PackageReference Include=\"{PackageTestHarness.PackageId}\" Version=\"{PackageTestHarness.PackageVersion}\" />");

        // Act
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: the nuspec of the package lists the extension as a dependency
        var nuspec = PackageTestHarness.EntryText(workspace.OnlyPackage("SampleLib.*.nupkg"), "SampleLib.nuspec");
        Assert.Matches($"<dependency id=\"{Regex.Escape(PackageTestHarness.PackageId)}\"", nuspec);
    }

    /// <summary>
    ///     Proves that a reference with <c>PrivateAssets="all"</c> keeps the extension out of the dependencies of the
    ///     package that is packed.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_PrivateAssetsReference_ExtensionDoesNotFlow()
    {
        // Arrange and act: the sample project as the fixture writes it
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert
        var nuspec = PackageTestHarness.EntryText(workspace.OnlyPackage("SampleLib.*.nupkg"), "SampleLib.nuspec");
        Assert.DoesNotContain(PackageTestHarness.PackageId, nuspec, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>dotnet add package</c> writes the reference with <c>PrivateAssets</c> set to <c>all</c>, because
    ///     the package is a development dependency, and that the project then packs without the extension as a dependency.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_AddPackage_WritesPrivateAssets_ExtensionDoesNotFlow()
    {
        // Arrange: the sample project without a reference
        using var workspace = PackageTestHarness.Prepare("Direct");
        ReplaceReference(workspace, string.Empty);

        // Act: add the package from the package folder, then pack
        FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            ["add", "SampleLib.csproj", "package", PackageTestHarness.PackageId, "--version", PackageTestHarness.PackageVersion]).Succeeded();
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: the written reference keeps the assets private, and the package does not depend on the extension
        var project = File.ReadAllText(workspace.PathOf("SampleLib.csproj"));
        Assert.Matches(@"PrivateAssets(=""|>)all", project);
        var nuspec = PackageTestHarness.EntryText(workspace.OnlyPackage("SampleLib.*.nupkg"), "SampleLib.nuspec");
        Assert.DoesNotContain(PackageTestHarness.PackageId, nuspec, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Replaces the reference of the sample project in the workspace.
    /// </summary>
    /// <param name="workspace">The workspace of the <c>Direct</c> fixture.</param>
    /// <param name="reference">The new reference, or empty for none.</param>
    private static void ReplaceReference(FixtureWorkspace workspace, string reference)
    {
        var project = workspace.PathOf("SampleLib.csproj");
        var text = File.ReadAllText(project);
        var current = FixtureReference.Replace("0.0.0", PackageTestHarness.PackageVersion, StringComparison.Ordinal);
        Assert.Contains(current, text, StringComparison.Ordinal);
        File.WriteAllText(project, text.Replace(current, reference, StringComparison.Ordinal));
    }
}
