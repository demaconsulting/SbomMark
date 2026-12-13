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

using System.Diagnostics;
using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <c>ConfinedFiles.FindFiles</c>, the bounded and confined recursive search that the embedded SBOM
///     detector uses (decision D40). The tests run on every target, so the walk of <c>netstandard2.0</c> (the
///     <c>net481</c> leg) is proved as well as the FileScope walk.
/// </summary>
public class ConfinedFilesWalkTests
{
    /// <summary>
    ///     Accepts the names of SPDX files.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>True for an SPDX file name.</returns>
    private static bool Accept(string name) => name.EndsWith(".spdx.json", StringComparison.Ordinal);

    /// <summary>
    ///     Proves that the files below a folder are found recursively by a predicate, in ordinal order, as package-relative
    ///     paths with forward slashes, and that a limit that cuts the search short is reported.
    /// </summary>
    [Fact]
    public void ConfinedFiles_FindFiles_RecursiveWithLimits_FindsMatchingFilesInOrder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "Inside",
            "1.0.0",
            string.Empty,
            new Dictionary<string, byte[]>
            {
                ["_manifest/b/two.spdx.json"] = PackageFixture.Text("{}"),
                ["_manifest/a/one.spdx.json"] = PackageFixture.Text("{}"),
                ["_manifest/a/deep/er/three.spdx.json"] = PackageFixture.Text("{}"),
                ["_manifest/a/note.txt"] = PackageFixture.Text("x"),
                ["other/four.spdx.json"] = PackageFixture.Text("{}"),
            });
        var folder = PackageFolder.Of(Path.Join(fixture.Packages, "inside", "1.0.0"));

        // Act
        var all = ConfinedFiles.FindFiles(folder, "_manifest", Accept, new WalkLimits(4, 10, 100), out var allCut);
        var shallow = ConfinedFiles.FindFiles(folder, "_manifest", Accept, new WalkLimits(1, 10, 100), out var shallowCut);
        var counted = ConfinedFiles.FindFiles(folder, "_manifest", Accept, new WalkLimits(4, 2, 100), out var countedCut);
        var exact = ConfinedFiles.FindFiles(folder, "_manifest", Accept, new WalkLimits(4, 3, 100), out var exactCut);
        var absent = ConfinedFiles.FindFiles(folder, "absent", Accept, new WalkLimits(4, 10, 100), out var absentCut);
        var escaping = ConfinedFiles.FindFiles(folder, "../x", Accept, new WalkLimits(4, 10, 100), out var escapingCut);

        // Assert
        Assert.Equal(["_manifest/a/deep/er/three.spdx.json", "_manifest/a/one.spdx.json", "_manifest/b/two.spdx.json"], all);
        Assert.False(allCut);
        Assert.Equal(["_manifest/a/one.spdx.json", "_manifest/b/two.spdx.json"], shallow);
        Assert.True(shallowCut);
        Assert.Equal(2, counted.Count);
        Assert.True(countedCut);
        Assert.Equal(3, exact.Count);
        Assert.False(exactCut);
        Assert.Empty(absent);
        Assert.Empty(escaping);
        Assert.False(absentCut || escapingCut);
    }

    /// <summary>
    ///     Proves that <c>.</c> (and an empty path) searches the package folder itself: the files at its root and below
    ///     are found as package-relative paths without a leading separator, the limits apply to the root files too, and
    ///     the folder is still confined.
    /// </summary>
    [Fact]
    public void ConfinedFiles_FindFiles_WholePackageFolder_RootFilesAndLimits()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "Inside",
            "1.0.0",
            string.Empty,
            new Dictionary<string, byte[]>
            {
                ["a.txt"] = PackageFixture.Text("a"),
                ["b.txt"] = PackageFixture.Text("b"),
                ["sub/c.txt"] = PackageFixture.Text("c"),
            });
        var folder = PackageFolder.Of(Path.Join(fixture.Packages, "inside", "1.0.0"));

        // Act
        var all = ConfinedFiles.FindFiles(folder, ".", _ => true, new WalkLimits(4, 100, 1000), out var allCut);
        var empty = ConfinedFiles.FindFiles(folder, string.Empty, name => name == "a.txt", new WalkLimits(4, 100, 1000), out _);
        var counted = ConfinedFiles.FindFiles(folder, ".", _ => true, new WalkLimits(4, 2, 1000), out var countedCut);

        // Assert: the nuspec and the metadata at the root are files of the folder too
        Assert.Contains("a.txt", all);
        Assert.Contains("b.txt", all);
        Assert.Contains("sub/c.txt", all);
        Assert.DoesNotContain(all, p => p.StartsWith('/'));
        Assert.False(allCut);
        Assert.Equal(["a.txt"], empty);
        Assert.Equal(2, counted.Count);
        Assert.True(countedCut);
    }

    /// <summary>
    ///     Proves that the walk itself is bounded: a folder with far more entries than the visit budget is not scanned, the
    ///     result is cut and reported, and so is a deep chain of folders.
    /// </summary>
    [Fact]
    public void ConfinedFiles_FindFiles_HostileTree_StopsAtTheBudget()
    {
        // Arrange: 300 files in one folder, and a chain of 20 nested folders
        using var fixture = new PackageFixture();
        var files = new Dictionary<string, byte[]>();
        for (var i = 0; i < 300; i++)
        {
            files["_manifest/wide/f" + i.ToString("D3", System.Globalization.CultureInfo.InvariantCulture) + ".spdx.json"] = PackageFixture.Text("{}");
        }

        files["_manifest/deep/" + string.Join("/", Enumerable.Repeat("d", 20)) + "/x.spdx.json"] = PackageFixture.Text("{}");
        fixture.AddCachedPackage("Inside", "1.0.0", string.Empty, files);
        var folder = PackageFolder.Of(Path.Join(fixture.Packages, "inside", "1.0.0"));

        // Act
        var budget = ConfinedFiles.FindFiles(folder, "_manifest", Accept, new WalkLimits(4, 1000, 50), out var budgetCut);
        var depth = ConfinedFiles.FindFiles(folder, "_manifest/deep", Accept, new WalkLimits(4, 1000, 1000), out var depthCut);

        // Assert: at most the budget of entries was looked at, so at most that many files were found
        Assert.True(budgetCut);
        Assert.True(budget.Count <= 50);
        Assert.True(depthCut);
        Assert.Empty(depth);
    }

    /// <summary>
    ///     Proves that a link to a folder below the searched folder is not followed on any target, so a link cannot make
    ///     the search list files outside the package folder. The test is skipped where the platform does not allow a link.
    /// </summary>
    [Fact]
    public void ConfinedFiles_FindFiles_FolderLinkBelowFolder_NotFollowed()
    {
        // Arrange: a file outside the package folder, reached through a link below _manifest
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "Inside",
            "1.0.0",
            string.Empty,
            new Dictionary<string, byte[]> { ["_manifest/own.spdx.json"] = PackageFixture.Text("{}") });
        var outside = Path.Join(fixture.Root, "outside");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Join(outside, "escape.spdx.json"), "{}");
        var directory = Path.Join(fixture.Packages, "inside", "1.0.0");
        CreateFolderLink(Path.Join(directory, "_manifest", "linked"), outside);

        // Act
        var found = ConfinedFiles.FindFiles(PackageFolder.Of(directory), "_manifest", Accept, new WalkLimits(4, 10, 100), out _);

        // Assert
        Assert.Equal(["_manifest/own.spdx.json"], found);
    }

    /// <summary>
    ///     Creates a link to a folder (a junction on Windows, which needs no privilege, a symbolic link elsewhere), or skips
    ///     the test where the platform does not allow one; in continuous integration a failure fails the test.
    /// </summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">The folder that the link points to.</param>
    private static void CreateFolderLink(string link, string target)
    {
        string? failure = null;
        try
        {
            if (Path.DirectorySeparatorChar == '\\')
            {
                var start = new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
                {
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                };
                using var process = Process.Start(start);
                process?.WaitForExit();
                failure = process == null || process.ExitCode != 0 || !Directory.Exists(link) ? "mklink /J failed" : null;
            }
            else
            {
#if NET10_0_OR_GREATER
                Directory.CreateSymbolicLink(link, target);
#else
                failure = "symbolic links are not created on this target";
#endif
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            failure = ex.Message;
        }

        if (failure == null)
        {
            return;
        }

        if (string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("A link test cannot run in continuous integration: " + failure);
        }

        Assert.Skip("The platform cannot create a link here: " + failure);
    }
}
