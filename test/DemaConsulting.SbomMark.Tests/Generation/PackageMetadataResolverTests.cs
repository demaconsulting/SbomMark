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

using System.Text;
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the <c>PackageMetadataResolver</c> class and its <c>NuspecInfo</c> helper.
/// </summary>
public class PackageMetadataResolverTests
{
    /// <summary>
    ///     Proves that the package metadata resolver finds a package in the folders, reads its source, and derives
    ///     the distribution URL and file name; a missing package resolves to null.
    /// </summary>
    [Fact]
    public void PackageMetadataResolver_Resolve_CachedPackage_ReadsNuspecAndSource()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Some.Pkg", "1.2.3", "<authors>Someone</authors>", source: "https://feed.example.org/index.json");
        var library = new AssetsLibrary("Some.Pkg", "1.2.3", false, null, "some.pkg/1.2.3", []);

        // Act
        var found = PackageMetadataResolver.Resolve([fixture.Packages], library);
        var missing = PackageMetadataResolver.Resolve([fixture.Packages], library with { Path = "other/1.0.0" });

        // Assert
        Assert.NotNull(found);
        Assert.Equal("Someone", found.Nuspec?.Authors);
        Assert.False(found.IsNuGetOrg);
        Assert.Null(missing);
        Assert.Equal("some.pkg.1.2.3.nupkg", PackageMetadataResolver.PackageFileName("Some.Pkg", "1.2.3"));
        Assert.Equal("https://api.nuget.org/v3-flatcontainer/some.pkg/1.2.3/some.pkg.1.2.3.nupkg", PackageMetadataResolver.DistributionUrl("Some.Pkg", "1.2.3"));
    }

    /// <summary>
    ///     Proves that a license file path that leaves the package folder is not read.
    /// </summary>
    [Fact]
    public void PackageMetadataResolver_ReadFileText_PathOutsideFolder_ReturnsNull()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Some.Pkg", "1.0.0", string.Empty);
        File.WriteAllText(Path.Join(fixture.Packages, "secret.txt"), "secret");
        var directory = Path.Join(fixture.Packages, "some.pkg", "1.0.0");

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "../../secret.txt"));
    }

    /// <summary>
    ///     Proves that a package path from the assets file that is absolute or escapes the package folder resolves to
    ///     no package, so nothing outside the package cache is read.
    /// </summary>
    [Fact]
    public void PackageMetadataResolver_Resolve_PathEscapesPackageFolder_NotFound()
    {
        // Arrange: a folder with a nuspec next to the package cache, and one inside it
        using var fixture = new PackageFixture();
        var outside = Path.Join(fixture.Root, "outside", "1.0.0");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Join(outside, "outside.nuspec"), PackageFixture.Nuspec("Outside", "1.0.0", "<authors>Evil</authors>"));
        fixture.AddCachedPackage("Inside", "1.0.0", "<authors>Good</authors>");
        static AssetsLibrary Library(string path) => new("Inside", "1.0.0", false, null, path, []);

        // Act / Assert
        Assert.NotNull(PackageMetadataResolver.Resolve([fixture.Packages], Library("inside/1.0.0")));
        Assert.Null(PackageMetadataResolver.Resolve([fixture.Packages], Library("../outside/1.0.0")));
        Assert.Null(PackageMetadataResolver.Resolve([fixture.Packages], Library("..\\outside\\1.0.0")));
        Assert.Null(PackageMetadataResolver.Resolve([fixture.Packages], Library("inside/../../outside/1.0.0")));
        Assert.Null(PackageMetadataResolver.Resolve([fixture.Packages], Library(outside)));
        Assert.Null(PackageMetadataResolver.Resolve([fixture.Packages], Library("/outside/1.0.0")));
        Assert.Null(PackageMetadataResolver.Resolve([fixture.Packages], Library(".")));
    }

    /// <summary>
    ///     Proves the path confinement rules: rooted paths, drive letters, escapes after normalization and control
    ///     characters are rejected, and nested relative paths are accepted.
    /// </summary>
    [Fact]
    public void PackageMetadataResolver_ConfinedPath_RejectsEscapesAndRootedPaths()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act / Assert
        Assert.NotNull(PackageMetadataResolver.ConfinedPath(fixture.Root, "lib/net10.0/a.dll"));
        Assert.NotNull(PackageMetadataResolver.ConfinedPath(fixture.Root, "a/../b.dll"));
        foreach (var bad in new[] { "../x", "a/../../x", "..\\x", "/x", "\\x", "C:\\x", "c:x", "", "a\0b", "." })
        {
            Assert.Null(PackageMetadataResolver.ConfinedPath(fixture.Root, bad));
        }
    }

    /// <summary>
    ///     Proves that only the nuget.org service hosts are classified as nuget.org: a mirror or a lookalike host,
    ///     a plain http address and no source are not.
    /// </summary>
    [Fact]
    public void PackageMetadataResolver_IsNuGetOrg_ExactHostOnly()
    {
        // Act / Assert
        static PackageMetadata Metadata(string? source) => new("dir", null, source);
        Assert.True(Metadata("https://api.nuget.org/v3/index.json").IsNuGetOrg);
        Assert.True(Metadata("https://www.nuget.org/api/v2").IsNuGetOrg);
        Assert.True(Metadata("https://API.NuGet.org/v3/index.json").IsNuGetOrg);
        Assert.False(Metadata("https://mirror.example/nuget.org-proxy").IsNuGetOrg);
        Assert.False(Metadata("https://nuget.org.evil.example/v3/index.json").IsNuGetOrg);
        Assert.False(Metadata("https://evilnuget.org/v3/index.json").IsNuGetOrg);
        Assert.False(Metadata("http://api.nuget.org/v3/index.json").IsNuGetOrg);
        Assert.False(Metadata("not a uri nuget.org").IsNuGetOrg);
        Assert.False(Metadata(null).IsNuGetOrg);
    }

    /// <summary>
    ///     Proves that comma-separated authors become a list of names joined by a comma and a space: with no space after
    ///     the commas, with extra white space, with empty names and with a list that is already normalized.
    /// </summary>
    /// <param name="authors">The authors text as a nuspec holds it.</param>
    /// <param name="expected">The normalized text.</param>
    [Theory]
    [InlineData("Contoso,Alexander Rose,graphql-dotnet", "Contoso, Alexander Rose, graphql-dotnet")]
    [InlineData("  A ,  B  ,   C  ", "A, B, C")]
    [InlineData("A,B,", "A, B")]
    [InlineData(",A,,B", "A, B")]
    [InlineData("A, B", "A, B")]
    public void NuspecInfo_NormalizeAuthors_CommaSeparated_JoinedWithCommaSpace(string authors, string expected)
    {
        // Act / Assert
        Assert.Equal(expected, NuspecInfo.NormalizeAuthors(authors));
    }

    /// <summary>
    ///     Proves that a single author is returned as trimmed, with its inner spaces and punctuation kept.
    /// </summary>
    /// <param name="authors">The authors text.</param>
    /// <param name="expected">The expected text.</param>
    [Theory]
    [InlineData("Polyfill", "Polyfill")]
    [InlineData("John Q. Public", "John Q. Public")]
    [InlineData("  Contoso  ", "Contoso")]
    [InlineData("A;B", "A;B")]
    public void NuspecInfo_NormalizeAuthors_SingleAuthor_Unchanged(string authors, string expected)
    {
        // Act / Assert
        Assert.Equal(expected, NuspecInfo.NormalizeAuthors(authors));
    }

    /// <summary>
    ///     Proves that no authors text, and a text without a name, give no supplier.
    /// </summary>
    /// <param name="authors">The authors text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(",,")]
    [InlineData(" , ")]
    public void NuspecInfo_NormalizeAuthors_NoNames_ReturnsNull(string? authors)
    {
        // Act / Assert
        Assert.Null(NuspecInfo.NormalizeAuthors(authors));
    }

    /// <summary>
    ///     Proves that the normalized text is plain ASCII with an ordinary space: no zero-width, non-breaking or byte
    ///     order mark characters are added.
    /// </summary>
    [Fact]
    public void NuspecInfo_NormalizeAuthors_Result_HasNoInvisibleCharacters()
    {
        // Act
        var result = NuspecInfo.NormalizeAuthors("Contoso,Alexander Rose,graphql-dotnet");

        // Assert
        Assert.NotNull(result);
        Assert.All(result, c => Assert.True(c < 128));
        foreach (var invisible in new[] { '\u200B', '\u200C', '\u200D', '\u2060', '\u00A0', Convert.ToChar(65279) })
        {
            Assert.DoesNotContain(invisible, result);
        }
    }

    /// <summary>
    ///     Proves decision D69: the <c>include</c> and <c>exclude</c> of a nuspec dependency decide whether a compile,
    ///     runtime or native asset flows to the consumer. The NuGet default <c>exclude="Build,Analyzers"</c> is no
    ///     evidence of a build-only dependency; the evidence is that none of the three asset types is left.
    /// </summary>
    [Theory]
    [InlineData(null, null, true)]
    [InlineData(null, "Build,Analyzers", true)]
    [InlineData(null, "Compile", true)]
    [InlineData(null, "Compile,Runtime", true)]
    [InlineData(null, "Compile,Runtime,Native", false)]
    [InlineData(null, "compile;runtime;native", false)]
    [InlineData(null, "All", false)]
    [InlineData("All", null, true)]
    [InlineData("All", "Runtime", true)]
    [InlineData("Build,Analyzers", null, false)]
    [InlineData("Build,Analyzers,Runtime", null, true)]
    [InlineData("None", null, false)]
    [InlineData("Runtime", "Runtime", false)]
    public void NuspecInfo_Parse_IncludeAndExclude_FlowsToConsumerFollowsTheAssetTypes(string? include, string? exclude, bool flows)
    {
        // Arrange
        var attributes = (include == null ? string.Empty : $" include=\"{include}\"") + (exclude == null ? string.Empty : $" exclude=\"{exclude}\"");
        var xml = "<package><metadata><id>A</id><version>1.0.0</version><dependencies><group targetFramework=\"net10.0\">" +
                  $"<dependency id=\"B\" version=\"1.0.0\"{attributes} /></group></dependencies></metadata></package>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        // Act
        var nuspec = NuspecInfo.Parse(stream);

        // Assert: the attributes are read on the flat list and on the group
        var flat = Assert.Single(nuspec.Dependencies);
        Assert.Equal(include, flat.Include);
        Assert.Equal(exclude, flat.Exclude);
        Assert.Equal(flows, flat.FlowsToConsumer);
        Assert.Equal(flows, nuspec.DependencyGroups.Single().Dependencies.Single().FlowsToConsumer);
    }

    /// <summary>
    ///     Proves that a package that two groups list is a dependency that flows when any group says so: the flat list
    ///     keeps the first range, and the evidence of a group in which the assets flow.
    /// </summary>
    [Fact]
    public void NuspecInfo_Parse_PackageInTwoGroups_FlowsWhenAnyGroupSaysSo()
    {
        // Arrange
        const string xml = "<package><metadata><id>A</id><version>1.0.0</version><dependencies>" +
                           "<group targetFramework=\"net8.0\"><dependency id=\"B\" version=\"1.0.0\" exclude=\"All\" /></group>" +
                           "<group targetFramework=\"net10.0\"><dependency id=\"B\" version=\"2.0.0\" /></group>" +
                           "</dependencies></metadata></package>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        // Act
        var nuspec = NuspecInfo.Parse(stream);

        // Assert
        var flat = Assert.Single(nuspec.Dependencies);
        Assert.Equal("1.0.0", flat.Range);
        Assert.True(flat.FlowsToConsumer);
    }

    /// <summary>
    ///     Proves that the package types of a nuspec are read as trimmed names, each once without regard to case in file
    ///     order, that a nuspec without package types or with an empty entry has none, and that only the
    ///     <c>DotnetTool</c> package type, in any letter case, makes the package a tool.
    /// </summary>
    /// <param name="packageTypes">The <c>packageTypes</c> element as XML text, or an empty string for none.</param>
    /// <param name="expected">The expected names.</param>
    /// <param name="isTool">Whether the package is a .NET tool.</param>
    [Theory]
    [InlineData("", new string[0], false)]
    [InlineData("<packageTypes />", new string[0], false)]
    [InlineData("<packageTypes><packageType name=\"DotnetTool\" /></packageTypes>", new[] { "DotnetTool" }, true)]
    [InlineData("<packageTypes><packageType name=\" dotnetTool \" /></packageTypes>", new[] { "dotnetTool" }, true)]
    [InlineData("<packageTypes><packageType name=\"Template\" /><packageType name=\"DotnetTool\" version=\"1.0\" /><packageType name=\"TEMPLATE\" /></packageTypes>", new[] { "Template", "DotnetTool" }, true)]
    [InlineData("<packageTypes><packageType name=\"Template\" /><packageType /><packageType name=\"  \" /></packageTypes>", new[] { "Template" }, false)]
    [InlineData("<packageTypes><packageType name=\"MSBuildSdk\" /></packageTypes>", new[] { "MSBuildSdk" }, false)]
    public void NuspecInfo_Parse_PackageTypes_ReadsNames(string packageTypes, string[] expected, bool isTool)
    {
        // Arrange
        var xml = $"<package><metadata><id>A</id><version>1.0.0</version>{packageTypes}</metadata></package>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        // Act
        var nuspec = NuspecInfo.Parse(stream);

        // Assert
        Assert.Equal(expected, nuspec.PackageTypes);
        Assert.Equal(isTool, nuspec.IsDotnetTool);
    }
}
