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
///     Unit tests of <see cref="PackagesFolderLocator"/> (decision D35): the order in which the folder of the packages
///     of a <c>packages.config</c> file is found, and the trust boundary of the repository.
/// </summary>
public class PackagesFolderLocatorTests
{
    /// <summary>
    ///     Proves that a folder that the caller names wins, whatever else exists, and that one that does not exist is
    ///     reported and not replaced by a discovered one.
    /// </summary>
    [Fact]
    public void PackagesFolderLocator_Locate_NamedFolder_WinsAndMissingIsReported()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var project = Layout(fixture, withGit: true);
        Directory.CreateDirectory(Path.Join(project, "packages"));
        var named = Directory.CreateDirectory(Path.Join(fixture.Root, "named")).FullName;
        var diagnostics = new DiagnosticList();

        // Act
        var found = PackagesFolderLocator.Locate(Config(project), named, diagnostics);
        var missing = PackagesFolderLocator.Locate(Config(project), Path.Join(fixture.Root, "nowhere"), diagnostics);

        // Assert
        Assert.Equal(named, found);
        Assert.Null(missing);
        Assert.Equal(["SBM3036", "SBM3040"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Proves the discovery order: the <c>repositoryPath</c> of the nearest <c>nuget.config</c> (its name matched
    ///     without regard to case), then the <c>packages</c> folder of the solution, then the folder beside the file,
    ///     then the folder beside its folder.
    /// </summary>
    [Fact]
    public void PackagesFolderLocator_Locate_DiscoveryOrder()
    {
        // Arrange: a repository with a solution at its root, and a candidate at every level
        using var fixture = new PackageFixture();
        var project = Layout(fixture, withGit: true);
        var firmware = Path.GetDirectoryName(project)!;
        var repository = Path.GetDirectoryName(firmware)!;
        File.WriteAllText(Path.Join(repository, "App.sln"), string.Empty);
        var configured = Directory.CreateDirectory(Path.Join(repository, "restored")).FullName;
        var solutionPackages = Directory.CreateDirectory(Path.Join(repository, "packages")).FullName;
        var besidePackages = Directory.CreateDirectory(Path.Join(project, "packages")).FullName;
        var parentPackages = Directory.CreateDirectory(Path.Join(firmware, "packages")).FullName;
        var config = Path.Join(repository, "NuGet.Config");
        File.WriteAllText(config, "<configuration><config><add key=\"repositoryPath\" value=\"restored\" /></config></configuration>");

        // Act and assert, removing the best candidate each time
        Assert.Equal(configured, Locate(project));
        File.Delete(config);
        Assert.Equal(solutionPackages, Locate(project));
        Directory.Delete(solutionPackages);
        Assert.Equal(besidePackages, Locate(project));
        Directory.Delete(besidePackages);
        Assert.Equal(parentPackages, Locate(project));
        Directory.Delete(parentPackages);
        Assert.Null(Locate(project));
    }

    /// <summary>
    ///     Proves that the nearest <c>nuget.config</c> that sets <c>repositoryPath</c> wins, a value with a macro is not
    ///     used, and the files above the repository are not looked at.
    /// </summary>
    [Fact]
    public void PackagesFolderLocator_Locate_NuGetConfig_NearestWinsMacrosAndOutsideIgnored()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var project = Layout(fixture, withGit: true);
        var near = Directory.CreateDirectory(Path.Join(project, "near")).FullName;
        Directory.CreateDirectory(Path.Join(Path.GetDirectoryName(project)!, "far"));
        File.WriteAllText(Path.Join(project, "nuget.config"), "<configuration><config><add key=\"repositoryPath\" value=\"near\" /></config></configuration>");
        File.WriteAllText(Path.Join(Path.GetDirectoryName(project)!, "nuget.config"), "<configuration><config><add key=\"repositoryPath\" value=\"far\" /></config></configuration>");

        // Act and assert: the nearest file wins
        Assert.Equal(near, Locate(project));

        // A macro is not expanded: the value is not used and the search does not go on to a farther file for it
        File.WriteAllText(Path.Join(project, "nuget.config"), "<configuration><config><add key=\"repositoryPath\" value=\"$(SolutionDir)packages\" /></config></configuration>");
        Directory.CreateDirectory(Path.Join(project, "packages"));
        Assert.Equal(Path.Join(project, "packages"), Locate(project));
    }

    /// <summary>
    ///     Proves that a candidate outside the repository is refused with SBM3021 and the search goes on.
    /// </summary>
    [Fact]
    public void PackagesFolderLocator_Locate_CandidateOutsideRepository_RefusedWithSbm3021()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var project = Layout(fixture, withGit: true);
        var outside = Directory.CreateDirectory(Path.Join(fixture.Root, "outside")).FullName;
        File.WriteAllText(
            Path.Join(project, "nuget.config"),
            "<configuration><config><add key=\"repositoryPath\" value=\"" + outside.Replace("\\", "/") + "\" /></config></configuration>");
        var beside = Directory.CreateDirectory(Path.Join(project, "packages")).FullName;
        var diagnostics = new DiagnosticList();

        // Act
        var found = PackagesFolderLocator.Locate(Config(project), null, diagnostics);

        // Assert
        Assert.Equal(beside, found);
        Assert.Equal(["SBM3021", "SBM3040"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Proves the repository boundary: the nearest folder with a <c>.git</c> entry, else the nearest with a solution.
    /// </summary>
    [Fact]
    public void PackagesFolderLocator_Boundary_GitThenSolution()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var project = Layout(fixture, withGit: false);
        var solution = Path.GetDirectoryName(project)!;
        var repository = Path.GetDirectoryName(solution)!;
        File.WriteAllText(Path.Join(solution, "App.slnx"), string.Empty);

        // Act and assert
        Assert.Equal(solution, PackagesFolderLocator.Boundary(project));
        Directory.CreateDirectory(Path.Join(repository, ".git"));
        Assert.Equal(repository, PackagesFolderLocator.Boundary(project));
        Assert.True(PackagesFolderLocator.IsInside(Path.Join(repository, "a", "b"), repository));
        Assert.True(PackagesFolderLocator.IsInside(repository + Path.DirectorySeparatorChar, repository));
        Assert.False(PackagesFolderLocator.IsInside(repository + "-other", repository));
        Assert.False(PackagesFolderLocator.IsInside(Path.GetDirectoryName(repository)!, repository));
    }

    /// <summary>
    ///     Creates <c>repo/firmware/iar</c>, optionally with a <c>.git</c> folder in <c>repo</c>.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="withGit">Whether the repository has a <c>.git</c> folder.</param>
    /// <returns>The project folder.</returns>
    private static string Layout(PackageFixture fixture, bool withGit)
    {
        var project = Directory.CreateDirectory(Path.Join(fixture.Root, "repo", "firmware", "iar")).FullName;
        if (withGit)
        {
            Directory.CreateDirectory(Path.Join(fixture.Root, "repo", ".git"));
        }

        return project;
    }

    /// <summary>
    ///     Gets the path of the <c>packages.config</c> of a project folder (the file need not exist).
    /// </summary>
    /// <param name="project">The project folder.</param>
    /// <returns>The path.</returns>
    private static string Config(string project) => Path.Join(project, "packages.config");

    /// <summary>
    ///     Locates the packages folder of a project without a named folder.
    /// </summary>
    /// <param name="project">The project folder.</param>
    /// <returns>The folder, or null.</returns>
    private static string? Locate(string project) => PackagesFolderLocator.Locate(Config(project), null, new DiagnosticList());
}
