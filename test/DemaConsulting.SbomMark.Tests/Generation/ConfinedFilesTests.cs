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
#if NET10_0_OR_GREATER
using DemaConsulting.FileScope;
#endif
using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <c>ConfinedFiles</c>, which reads the files of a package folder whose names come from untrusted
///     data. The lexical tests run on every target framework. The link tests run on <c>net10.0</c> and <c>net11.0</c>,
///     where FileScope confines the reads, and are skipped on a developer machine that cannot create the link (a
///     symbolic link needs a privilege on Windows); in continuous integration they fail instead of skipping.
/// </summary>
public class ConfinedFilesTests
{
    /// <summary>
    ///     Proves that a legitimate nested file is read with its text and that a missing file is null.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_LegitimateFile_ReadsText()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Inside", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["docs/LICENSE.txt"] = PackageFixture.Text("MIT text\r\n") });
        var directory = Path.Join(fixture.Packages, "inside", "1.0.0");

        // Act / Assert
        Assert.Equal("MIT text\n", PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "docs/LICENSE.txt"));
        Assert.Equal("MIT text\n", PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "docs\\LICENSE.txt"));
        Assert.Null(PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "docs/missing.txt"));
        Assert.Null(PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "../../../secret.txt"));
        Assert.True(ConfinedFiles.DirectoryExists(fixture.Packages, "inside/1.0.0"));
        Assert.False(ConfinedFiles.DirectoryExists(fixture.Packages, "inside/9.9.9"));
        Assert.False(ConfinedFiles.DirectoryExists(Path.Join(fixture.Packages, "absent"), "inside/1.0.0"));
    }

    /// <summary>
    ///     Proves that the files at the folder root are listed in ordinal order and that a folder is not a file.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ListFiles_FolderWithFilesAndFolder_ListsFilesInOrdinalOrder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Inside", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["lib/a.dll"] = PackageFixture.Binary("a") });
        var directory = Path.Join(fixture.Packages, "inside", "1.0.0");

        // Act
        var names = ConfinedFiles.ListFiles(PackageFolder.Of(directory));

        // Assert
        Assert.Equal([".nupkg.metadata", "inside.nuspec"], names);
        Assert.Empty(ConfinedFiles.ListFiles(PackageFolder.Of(Path.Join(fixture.Packages, "absent"))));
    }

    /// <summary>
    ///     Proves that the folders directly inside a folder of a root are listed in ordinal order, that files are not
    ///     listed, and that a missing folder, a path that escapes the root and a rooted path give nothing.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ListDirectories_VersionFolders_ListedInOrdinalOrder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Inside", "2.0.0", string.Empty);
        fixture.AddCachedPackage("Inside", "1.0.0", string.Empty);
        File.WriteAllText(Path.Join(fixture.Packages, "inside", "stray.txt"), "x");

        // Act / Assert
        Assert.Equal(["1.0.0", "2.0.0"], ConfinedFiles.ListDirectories(fixture.Packages, "inside"));
        Assert.Empty(ConfinedFiles.ListDirectories(fixture.Packages, "absent"));
        Assert.Empty(ConfinedFiles.ListDirectories(fixture.Packages, "../packages"));
        Assert.Empty(ConfinedFiles.ListDirectories(fixture.Packages, Path.Join(fixture.Root, "packages")));
    }

    /// <summary>
    ///     Proves that the files below a folder are found recursively by a predicate, in ordinal order, as package-relative
    ///     paths with forward slashes, limited by depth and by count.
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
        static bool Accept(string name) => name.EndsWith(".spdx.json", StringComparison.Ordinal);

        // Act
        var all = ConfinedFiles.FindFiles(folder, "_manifest", Accept, 4, 10);
        var shallow = ConfinedFiles.FindFiles(folder, "_manifest", Accept, 1, 10);
        var counted = ConfinedFiles.FindFiles(folder, "_manifest", Accept, 4, 2);

        // Assert
        Assert.Equal(["_manifest/a/deep/er/three.spdx.json", "_manifest/a/one.spdx.json", "_manifest/b/two.spdx.json"], all);
        Assert.Equal(["_manifest/a/one.spdx.json", "_manifest/b/two.spdx.json"], shallow);
        Assert.Equal(2, counted.Count);
        Assert.Empty(ConfinedFiles.FindFiles(folder, "absent", Accept, 4, 10));
        Assert.Empty(ConfinedFiles.FindFiles(folder, "../x", Accept, 4, 10));
    }

#if NET10_0_OR_GREATER
    /// <summary>
    ///     Proves that a symbolic link whose target stays inside the package folder is followed, as before.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_SymbolicLinkInsideFolder_ReadsTarget()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Inside", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["real.txt"] = PackageFixture.Text("inside") });
        var directory = Path.Join(fixture.Packages, "inside", "1.0.0");
        RequireSymbolicLink(Path.Join(directory, "link.txt"), Path.Join(directory, "real.txt"), false);

        // Act / Assert
        Assert.Equal("inside", PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "link.txt"));
    }

    /// <summary>
    ///     Proves that a file symbolic link that points outside the package folder is refused for the license file and
    ///     the notice file.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_FileSymbolicLinkEscapesFolder_Refused()
    {
        // Arrange: the secret lies beside the package cache; every name in the package folder links to it
        using var fixture = new PackageFixture();
        var secret = Path.Join(fixture.Root, "secret.txt");
        File.WriteAllText(secret, "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        RequireSymbolicLink(Path.Join(directory, "LICENSE.txt"), secret, false);
        RequireSymbolicLink(Path.Join(directory, "NOTICE"), secret, false);

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "LICENSE.txt"));
        Assert.Null(PackageMetadataResolver.ReadNoticeText(PackageFolder.Of(directory)));
        Assert.Contains("NOTICE", ConfinedFiles.ListFiles(PackageFolder.Of(directory)));
    }

    /// <summary>
    ///     Proves that a folder symbolic link that points outside the package folder is not entered, and that a package
    ///     folder that is such a link is not found.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_FolderSymbolicLinkEscapesFolder_Refused()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var outside = Path.Join(fixture.Root, "outside");
        Directory.CreateDirectory(Path.Join(outside, "1.0.0"));
        File.WriteAllText(Path.Join(outside, "1.0.0", "a.txt"), "secret");
        File.WriteAllText(Path.Join(outside, "1.0.0", "outside.nuspec"), PackageFixture.Nuspec("Outside", "1.0.0", "<authors>Evil</authors>"));
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        RequireSymbolicLink(Path.Join(directory, "linked"), Path.Join(outside, "1.0.0"), true);
        RequireSymbolicLink(Path.Join(fixture.Packages, "outside"), outside, true);
        var library = new AssetsLibrary("Outside", "1.0.0", false, null, "outside/1.0.0", []);

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "linked/a.txt"));
        Assert.False(ConfinedFiles.DirectoryExists(directory, "linked"));
        Assert.False(ConfinedFiles.DirectoryExists(fixture.Packages, "outside/1.0.0"));
        Assert.Null(PackageMetadataResolver.Resolve([fixture.Packages], library));
    }

    /// <summary>
    ///     Proves that a nuspec that is a symbolic link to a file outside the package folder is not read: the package is
    ///     found, but it has no nuspec.
    /// </summary>
    [Fact]
    public void PackageMetadataResolver_Resolve_NuspecSymbolicLinkEscapesFolder_NuspecNotRead()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var outside = Path.Join(fixture.Root, "outside.nuspec");
        File.WriteAllText(outside, PackageFixture.Nuspec("Evil", "1.0.0", "<authors>Evil</authors>"));
        fixture.AddCachedPackage("Evil", "1.0.0", "<authors>Good</authors>");
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        File.Delete(Path.Join(directory, "evil.nuspec"));
        RequireSymbolicLink(Path.Join(directory, "evil.nuspec"), outside, false);
        var library = new AssetsLibrary("Evil", "1.0.0", false, null, "evil/1.0.0", []);

        // Act
        var metadata = PackageMetadataResolver.Resolve([fixture.Packages], library);

        // Assert
        Assert.NotNull(metadata);
        Assert.Null(metadata.Nuspec);
    }

    /// <summary>
    ///     Proves that a hard link to a file outside the package folder is refused, because a hard link makes the
    ///     outside file appear inside.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_HardLinkToOutsideFile_Refused()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var secret = Path.Join(fixture.Root, "secret.txt");
        File.WriteAllText(secret, "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        RequireHardLink(Path.Join(directory, "LICENSE.txt"), secret);
        RequireHardLink(Path.Join(directory, "NOTICE.txt"), secret);

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "LICENSE.txt"));
        Assert.Null(PackageMetadataResolver.ReadNoticeText(PackageFolder.Of(directory)));
    }

    /// <summary>
    ///     Proves that a package folder that is replaced by a link to an outside folder after it was resolved is not
    ///     read: the boundary is the package cache folder, not the path that the untrusted assets file gave.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_PackageFolderReplacedByLinkAfterResolve_Refused()
    {
        // Arrange: the package resolves, and its files read normally
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Evil", "1.0.0", "<authors>Evil</authors>", new Dictionary<string, byte[]> { ["LICENSE.txt"] = PackageFixture.Text("inside") });
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        var metadata = PackageMetadataResolver.Resolve([fixture.Packages], new AssetsLibrary("Evil", "1.0.0", false, null, "evil/1.0.0", []));
        Assert.NotNull(metadata);
        Assert.Equal("inside", PackageMetadataResolver.ReadFileText(metadata.Folder, "LICENSE.txt"));

        // Act: the folder is swapped for a link to a folder outside the cache, as in a race between the checks
        var outside = Path.Join(fixture.Root, "outside");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Join(outside, "LICENSE.txt"), "secret");
        File.WriteAllText(Path.Join(outside, "NOTICE"), "secret");
        Directory.Delete(directory, true);
        RequireFolderLink(directory, outside);

        // Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(metadata.Folder, "LICENSE.txt"));
        Assert.Null(PackageMetadataResolver.ReadNoticeText(metadata.Folder));
        Assert.Empty(ConfinedFiles.ListFiles(metadata.Folder));
    }

    /// <summary>
    ///     Proves that a Windows junction inside the package folder that points outside it is not entered. A junction
    ///     is a reparse point of its own kind, and needs no privilege to create.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_FolderJunctionEscapesFolder_Refused()
    {
        // Arrange
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Junctions exist on Windows only.");
        }

        using var fixture = new PackageFixture();
        var outside = Path.Join(fixture.Root, "outside");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Join(outside, "a.txt"), "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["real/b.txt"] = PackageFixture.Text("inside") });
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        RequireFolderLink(Path.Join(directory, "linked"), outside);
        Directory.CreateDirectory(Path.Join(directory, "real"));
        RequireFolderLink(Path.Join(directory, "inner"), Path.Join(directory, "real"));

        // Act / Assert: the junction to the outside is refused, and a junction that stays inside is followed
        Assert.Null(PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "linked/a.txt"));
        Assert.False(ConfinedFiles.DirectoryExists(directory, "linked"));
        Assert.Equal("inside", PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "inner/b.txt"));
    }

    /// <summary>
    ///     Proves that a package file that is a hard link to a file outside the package folder does not attribute the
    ///     payload file with the same bytes to the package, and that the payload file is reported (SBM3016).
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_PackageFileIsHardLinkToOutsideFile_NotAttributed()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var outside = Path.Join(fixture.Root, "outside.dll");
        File.WriteAllBytes(outside, PackageFixture.Binary("outside"));
        fixture.AddCachedPackage("Evil.Pkg", "1.0.0", "<authors>Evil</authors><license type=\"expression\">MIT</license>");
        var folder = Path.Join(fixture.Packages, "evil.pkg", "1.0.0", "lib", "net10.0");
        Directory.CreateDirectory(folder);
        RequireHardLink(Path.Join(folder, "outside.dll"), outside);

        // Act / Assert
        AssertNotAttributed(fixture);
    }

    /// <summary>
    ///     Proves that a package file that is a symbolic link to a file outside the package folder does not attribute
    ///     the payload file with the same bytes to the package, and that the payload file is reported (SBM3016).
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_PackageFileIsSymbolicLinkToOutsideFile_NotAttributed()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var outside = Path.Join(fixture.Root, "outside.dll");
        File.WriteAllBytes(outside, PackageFixture.Binary("outside"));
        fixture.AddCachedPackage("Evil.Pkg", "1.0.0", "<authors>Evil</authors><license type=\"expression\">MIT</license>");
        var folder = Path.Join(fixture.Packages, "evil.pkg", "1.0.0", "lib", "net10.0");
        Directory.CreateDirectory(folder);
        RequireSymbolicLink(Path.Join(folder, "outside.dll"), outside, false);

        // Act / Assert
        AssertNotAttributed(fixture);
    }

    /// <summary>
    ///     Generates a package whose payload file has the same bytes as the file that a link in the package folder
    ///     leads to, and checks that the file is not attributed to the dependency.
    /// </summary>
    /// <param name="fixture">The fixture whose package cache holds the linked package file.</param>
    private static void AssertNotAttributed(PackageFixture fixture)
    {
        var assets = fixture.Assets("Fixture.Evil")
            .Package("Evil.Pkg", "1.0.0", ["lib/net10.0/outside.dll"], direct: true, suppress: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.evil.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Evil", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/outside.dll"] = PackageFixture.Binary("outside") },
            "Fixture.Evil.nuspec");

        var result = SbomGenerator.Generate(GenerationScenarios.Options(package, assets));
        var model = GenerationScenarios.ModelOf(result);

        Assert.False(GenerationScenarios.ContainsFile(model, GenerationScenarios.Find(model, "Evil.Pkg"), "lib/net10.0/outside.dll"));
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that a folder refused only by its file system classification is read with reduced guarantees and
    ///     reported, and that the report becomes one information diagnostic.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_RootRefusedByClassification_ReadsReducedAndReports()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Inside", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["real.txt"] = PackageFixture.Text("inside") });
        var directory = Path.Join(fixture.Packages, "inside", "1.0.0");
        var report = new FileAccessReport();
        var diagnostics = new DiagnosticList();

        // Act
        string? text;
        using (ForceClassificationRefusal())
        {
            text = PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "real.txt", report);
        }

        report.Report(diagnostics);

        // Assert
        Assert.Equal("inside", text);
        var diagnostic = Assert.Single(diagnostics.ToList());
        Assert.Equal("SBM3018", diagnostic.Code);
        Assert.Equal(SbomSeverity.Info, diagnostic.Severity);
        Assert.Contains(directory, diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a hard link to an outside file is still refused in the reduced scope: the retry accepts the file
    ///     system classification and nothing else.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_RootRefusedByClassificationAndHardLink_StillRefused()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var secret = Path.Join(fixture.Root, "secret.txt");
        File.WriteAllText(secret, "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        RequireHardLink(Path.Join(directory, "LICENSE.txt"), secret);

        // Act
        string? text;
        using (ForceClassificationRefusal())
        {
            text = PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "LICENSE.txt", new FileAccessReport());
        }

        // Assert
        Assert.Null(text);
    }

    /// <summary>
    ///     Proves that a symbolic link out of the folder is still refused in the reduced scope.
    /// </summary>
    [Fact]
    public void ConfinedFiles_ReadFile_RootRefusedByClassificationAndSymbolicLink_StillRefused()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var secret = Path.Join(fixture.Root, "secret.txt");
        File.WriteAllText(secret, "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        RequireSymbolicLink(Path.Join(directory, "LICENSE.txt"), secret, false);

        // Act
        string? text;
        using (ForceClassificationRefusal())
        {
            text = PackageMetadataResolver.ReadFileText(PackageFolder.Of(directory), "LICENSE.txt", new FileAccessReport());
        }

        // Assert
        Assert.Null(text);
    }

    /// <summary>
    ///     Proves that generation from a package cache that FileScope does not classify as local stays complete: the
    ///     package resolves, its payload file is attributed, and one SBM3018 information diagnostic is reported.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_PackageCacheNotClassifiedLocal_CompleteWithOneInformation()
    {
        // Arrange
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "Good.Pkg",
            "1.0.0",
            "<authors>Good</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]> { ["lib/net10.0/good.dll"] = PackageFixture.Binary("good") });
        var assets = fixture.Assets("Fixture.Cache")
            .Package("Good.Pkg", "1.0.0", ["lib/net10.0/good.dll"], direct: true, suppress: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.cache.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Cache", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/good.dll"] = PackageFixture.Binary("good") },
            "Fixture.Cache.nuspec");

        // Act
        SbomGenerationResult result;
        using (ForceClassificationRefusal())
        {
            result = SbomGenerator.Generate(GenerationScenarios.Options(package, assets));
        }

        // Assert
        var model = GenerationScenarios.ModelOf(result);
        var good = GenerationScenarios.Find(model, "Good.Pkg");
        Assert.True(GenerationScenarios.ContainsFile(model, good, "lib/net10.0/good.dll"));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3003" or "SBM3016");
        var information = Assert.Single(result.Diagnostics, d => d.Code == "SBM3018");
        Assert.Equal(SbomSeverity.Info, information.Severity);
    }

    /// <summary>
    ///     Makes every scope creation of the current test refuse a root with <c>NetworkRefused</c> unless reduced
    ///     guarantees are accepted, which is what FileScope does for a file system that it cannot classify as local.
    ///     No real folder of a test machine can be on such a file system, so this is the seam of the classification.
    /// </summary>
    /// <returns>The scope of the override; dispose it to restore the creation of real scopes.</returns>
    private static IDisposable ForceClassificationRefusal()
    {
        ConfinedFiles.ScopeFactory.Value = options => options.AcceptReducedGuarantees
            ? Scope.Create(options)
            : throw new PathAccessException(PathFault.NetworkRefused, options.BaseDirectory);
        return new Reset();
    }

    /// <summary>
    ///     Restores the creation of real scopes when disposed.
    /// </summary>
    private sealed class Reset : IDisposable
    {
        /// <inheritdoc />
        public void Dispose() => ConfinedFiles.ScopeFactory.Value = null;
    }

    /// <summary>
    ///     Creates a link to a folder (a junction on Windows, which needs no privilege, a symbolic link elsewhere), or
    ///     skips the test where the platform does not allow one.
    /// </summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">The folder that the link points to.</param>
    private static void RequireFolderLink(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            RequireSymbolicLink(link, target, true);
            return;
        }

        var start = new ProcessStartInfo("cmd.exe")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (var argument in new[] { "/c", "mklink", "/J", link, target })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start);
        process?.WaitForExit();
        if (process == null || process.ExitCode != 0 || !Directory.Exists(link))
        {
            SkipOrFail("The platform cannot create a junction here.");
        }
    }

    /// <summary>
    ///     Creates a symbolic link, or skips the test where the platform or its privileges do not allow one.
    /// </summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">The path that the link points to.</param>
    /// <param name="isFolder">True for a link to a folder.</param>
    private static void RequireSymbolicLink(string link, string target, bool isFolder)
    {
        try
        {
            if (isFolder)
            {
                Directory.CreateSymbolicLink(link, target);
            }
            else
            {
                File.CreateSymbolicLink(link, target);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            SkipOrFail("The platform cannot create a symbolic link here: " + ex.Message);
        }
    }

    /// <summary>
    ///     Skips a link test on a developer machine that cannot create the link (a Windows account without the symbolic
    ///     link privilege), and fails it in continuous integration, so that the confinement evidence cannot be skipped
    ///     silently where links must work.
    /// </summary>
    /// <param name="reason">The reason that the link could not be created.</param>
    /// <exception cref="InvalidOperationException">Thrown in continuous integration.</exception>
    private static void SkipOrFail(string reason)
    {
        if (IsContinuousIntegration("GITHUB_ACTIONS") || IsContinuousIntegration("CI"))
        {
            throw new InvalidOperationException("A link test cannot run in continuous integration: " + reason);
        }

        Assert.Skip(reason);
    }

    /// <summary>
    ///     Tests whether a continuous integration variable is set to a value other than empty, <c>false</c> or <c>0</c>.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>True when the variable marks a continuous integration run.</returns>
    private static bool IsContinuousIntegration(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value &&
        !value.Equals("false", StringComparison.OrdinalIgnoreCase) &&
        value != "0";

    /// <summary>
    ///     Creates a hard link with the platform tool, or skips the test where that is not possible.
    /// </summary>
    /// <param name="link">The path of the new name.</param>
    /// <param name="existing">The existing file.</param>
    private static void RequireHardLink(string link, string existing)
    {
        var windows = OperatingSystem.IsWindows();
        var start = new ProcessStartInfo(windows ? "cmd.exe" : "ln")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        if (windows)
        {
            start.ArgumentList.Add("/c");
            start.ArgumentList.Add("mklink");
            start.ArgumentList.Add("/H");
        }

        // mklink takes the new name first, ln takes the existing file first
        start.ArgumentList.Add(windows ? link : existing);
        start.ArgumentList.Add(windows ? existing : link);
        try
        {
            using var process = Process.Start(start);
            process?.WaitForExit();
            if (process == null || process.ExitCode != 0 || !File.Exists(link))
            {
                SkipOrFail("The platform cannot create a hard link here.");
            }
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            SkipOrFail("The hard-link tool is not available: " + ex.Message);
        }
    }
#endif
}
