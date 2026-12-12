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

using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <c>ConfinedFiles.ListSubfolders</c>, which lists the folders of a folder of packages (decision D35),
///     and of the dependency groups that <see cref="NuspecInfo"/> reads for the <c>packages-config</c> detector.
/// </summary>
public class ConfinedFilesSubfolderTests
{
    /// <summary>
    ///     Proves that the folders directly inside a folder are listed in ordinal order, without the files and without
    ///     the folders below them, and that a folder that does not exist lists nothing.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ListSubfolders_DirectFoldersOnly_OrdinalOrder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var root = Path.Join(fixture.Root, "installed");
        Directory.CreateDirectory(Path.Join(root, "b.pkg", "lib"));
        Directory.CreateDirectory(Path.Join(root, "A.pkg"));
        File.WriteAllText(Path.Join(root, "readme.txt"), "x");

        // Act
        var names = ConfinedFiles.ListSubfolders(PackageFolder.Of(root));
        var missing = ConfinedFiles.ListSubfolders(PackageFolder.Of(Path.Join(root, "absent")));

        // Assert
        Assert.Equal(["A.pkg", "b.pkg"], names);
        Assert.Empty(missing);
    }

    /// <summary>
    ///     Proves that the nuspec keeps its dependency groups in file order: a group per <c>group</c> element, an empty
    ///     group as an empty list, and the dependencies outside a group as one group without a framework, while the flat
    ///     list of the dependencies is unchanged.
    /// </summary>
    [Fact]
    public void NuspecInfo_Parse_DependencyGroups_KeptInFileOrder()
    {
        // Arrange
        var xml = "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata><id>X</id><version>1.0.0</version><dependencies>" +
                  "<group targetFramework=\"native0.0\"><dependency id=\"A\" version=\"[1.0.0, )\" /></group>" +
                  "<group targetFramework=\" \" />" +
                  "<group targetFramework=\"net48\"><dependency id=\"A\" /><dependency id=\"B\" version=\"2.0.0\" /></group>" +
                  "<dependency id=\"C\" version=\"3.0.0\" />" +
                  "</dependencies></metadata></package>";

        // Act
        using var stream = new MemoryStream(PackageFixture.Text(xml));
        var nuspec = NuspecInfo.Parse(stream);

        // Assert
        Assert.Equal(["native0.0", null, "net48", null], nuspec.DependencyGroups.Select(g => g.TargetFramework));
        Assert.Equal([1, 0, 2, 1], nuspec.DependencyGroups.Select(g => g.Dependencies.Count));
        Assert.Equal(["A", "B", "C"], nuspec.Dependencies.Select(d => d.Id));
        Assert.Equal("[1.0.0, )", nuspec.DependencyGroups[0].Dependencies[0].Range);
    }
}
