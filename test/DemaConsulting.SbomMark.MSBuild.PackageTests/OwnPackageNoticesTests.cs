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
///     Package tests of the third-party notices of the packages of SbomMark itself (decision D25): the notices that
///     are generated from the package's own SBOM cover every redistributed component.
/// </summary>
/// <remarks>
///     The tests work on a copy of the packed MSBuild package and run the tool that the package bundles, so the
///     released packages are not changed here; embedding SbomMark's own SBOMs into them is the dogfooding of a later
///     pull request. The restore data of the MSBuild project is the dependency graph of the package.
/// </remarks>
public class OwnPackageNoticesTests
{
    /// <summary>
    ///     Proves that the notices generated from the SBOM of the package cover every shipped third-party component of
    ///     that SBOM, with no version in them.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Package_NoticesCoverOwnSbomComponents()
    {
        // Arrange and act: embed the SBOMs and the notices into a copy of the package
        using var copy = EmbedIntoCopy(out var package);

        // Assert: every shipped component that its supplier did not write itself is named in the notices
        var notices = PackageTestHarness.EntryText(package, SbomJson.NoticesEntry);
        Assert.StartsWith("# ", notices, StringComparison.Ordinal);
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var subjectSupplier = SbomJson.Subject(cyclonedx).GetProperty("supplier").GetProperty("name").GetString();
        var thirdParty = SbomJson.Components(cyclonedx)
            .Where(c => SbomJson.Text(c, "scope") != "excluded" &&
                        SbomJson.Text(c, "purl") != null &&
                        c.GetProperty("supplier").GetProperty("name").GetString() != subjectSupplier)
            .ToList();
        Assert.All(thirdParty, component =>
        {
            Assert.Contains(SbomJson.Text(component, "name")!, notices, StringComparison.Ordinal);
            Assert.DoesNotContain(SbomJson.Text(component, "version")!, notices, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     Proves that the notices of the package are the notices that the report command generates from the SBOM
    ///     embedded in the same package, so that a changed dependency cannot leave stale notices behind.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Package_EmbeddedNotices_GeneratedFromPackageSbom()
    {
        // Arrange: a copy with the embedded SBOMs and notices
        using var copy = EmbedIntoCopy(out var package);

        // Act: generate the notices again from the embedded SBOM of the copy
        var generated = FixtureWorkspace.Dotnet(
            copy.Root,
            new Dictionary<string, string?>(),
            [Path.Join(copy.Root, "tool", "DemaConsulting.SbomMark.Tool.dll"), "report", package, "--notices"]).Succeeded();

        // Assert
        Assert.Equal(PackageTestHarness.EntryText(package, SbomJson.NoticesEntry), generated.Output.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Copies the package under test, extracts its tool and runs the tool on the copy to embed the SBOMs and the
    ///     notices.
    /// </summary>
    /// <param name="package">Receives the path of the copy.</param>
    /// <returns>The workspace that holds the copy and the tool; dispose it to delete them.</returns>
    private static FixtureWorkspace EmbedIntoCopy(out string package)
    {
        var original = PackageTestHarness.FindPackage(PackageTestHarness.SkipIfPackageAbsent())!;
        var assets = FindAssetsFile();
        var workspace = new FixtureWorkspace(Path.Join(Path.GetTempPath(), $"sbommark-own-{Guid.NewGuid():N}"));
        Directory.CreateDirectory(workspace.Root);
        package = Path.Join(workspace.Root, Path.GetFileName(original));
        File.Copy(original, package);
        using (var archive = ZipFile.OpenRead(original))
        {
            foreach (var entry in archive.Entries.Where(e => e.FullName.StartsWith("tools/net10.0/", StringComparison.Ordinal) && e.Name.Length > 0))
            {
                var target = Path.Join(workspace.Root, "tool", entry.FullName["tools/net10.0/".Length..]);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target);
            }
        }

        FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            [
                Path.Join(workspace.Root, "tool", "DemaConsulting.SbomMark.Tool.dll"), "generate", "--nupkg", package,
                "--assets", $"{assets};tfm=netstandard2.0", "--embed", "--embed-notices",
                "--timestamp", "2026-01-02T03:04:05Z"
            ]).Succeeded();
        return workspace;
    }

    /// <summary>
    ///     Finds the restore data of the MSBuild project, which is the dependency graph of the package.
    /// </summary>
    /// <returns>The path of <c>project.assets.json</c>.</returns>
    private static string FindAssetsFile()
    {
        for (var directory = new DirectoryInfo(PackageTestHarness.TestBinDirectory); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Join(directory.FullName, "SbomMark.slnx")))
            {
                var assets = Path.Join(directory.FullName, "src", "DemaConsulting.SbomMark.MSBuild", "obj", "project.assets.json");
                if (File.Exists(assets))
                {
                    return assets;
                }

                break;
            }
        }

        Assert.Skip("The restore data of the MSBuild project is not available; build the solution first.");
        return string.Empty;
    }
}
