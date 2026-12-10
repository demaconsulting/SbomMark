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
///     Unit tests of <c>ConfinedFiles</c>, which reads the files of a package folder whose names come from untrusted
///     data. The lexical tests run on every target framework. The link tests run on <c>net10.0</c> and <c>net11.0</c>,
///     where FileScope confines the reads, and are skipped where the platform cannot create the link (a symbolic link
///     needs a privilege on Windows).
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
        var directory = Path.Combine(fixture.Packages, "inside", "1.0.0");

        // Act / Assert
        Assert.Equal("MIT text\n", PackageMetadataResolver.ReadFileText(directory, "docs/LICENSE.txt"));
        Assert.Equal("MIT text\n", PackageMetadataResolver.ReadFileText(directory, "docs\\LICENSE.txt"));
        Assert.Null(PackageMetadataResolver.ReadFileText(directory, "docs/missing.txt"));
        Assert.Null(PackageMetadataResolver.ReadFileText(directory, "../../../secret.txt"));
        Assert.True(ConfinedFiles.DirectoryExists(fixture.Packages, "inside/1.0.0"));
        Assert.False(ConfinedFiles.DirectoryExists(fixture.Packages, "inside/9.9.9"));
        Assert.False(ConfinedFiles.DirectoryExists(Path.Combine(fixture.Packages, "absent"), "inside/1.0.0"));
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
        var directory = Path.Combine(fixture.Packages, "inside", "1.0.0");

        // Act
        var names = ConfinedFiles.ListFiles(directory);

        // Assert
        Assert.Equal([".nupkg.metadata", "inside.nuspec"], names);
        Assert.Empty(ConfinedFiles.ListFiles(Path.Combine(fixture.Packages, "absent")));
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
        var directory = Path.Combine(fixture.Packages, "inside", "1.0.0");
        RequireSymbolicLink(Path.Combine(directory, "link.txt"), Path.Combine(directory, "real.txt"), false);

        // Act / Assert
        Assert.Equal("inside", PackageMetadataResolver.ReadFileText(directory, "link.txt"));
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
        var secret = Path.Combine(fixture.Root, "secret.txt");
        File.WriteAllText(secret, "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Combine(fixture.Packages, "evil", "1.0.0");
        RequireSymbolicLink(Path.Combine(directory, "LICENSE.txt"), secret, false);
        RequireSymbolicLink(Path.Combine(directory, "NOTICE"), secret, false);

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(directory, "LICENSE.txt"));
        Assert.Null(PackageMetadataResolver.ReadNoticeText(directory));
        Assert.Contains("NOTICE", ConfinedFiles.ListFiles(directory));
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
        var outside = Path.Combine(fixture.Root, "outside");
        Directory.CreateDirectory(Path.Combine(outside, "1.0.0"));
        File.WriteAllText(Path.Combine(outside, "1.0.0", "a.txt"), "secret");
        File.WriteAllText(Path.Combine(outside, "1.0.0", "outside.nuspec"), PackageFixture.Nuspec("Outside", "1.0.0", "<authors>Evil</authors>"));
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Combine(fixture.Packages, "evil", "1.0.0");
        RequireSymbolicLink(Path.Combine(directory, "linked"), Path.Combine(outside, "1.0.0"), true);
        RequireSymbolicLink(Path.Combine(fixture.Packages, "outside"), outside, true);
        var library = new AssetsLibrary("Outside", "1.0.0", false, null, "outside/1.0.0", []);

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(directory, "linked/a.txt"));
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
        var outside = Path.Combine(fixture.Root, "outside.nuspec");
        File.WriteAllText(outside, PackageFixture.Nuspec("Evil", "1.0.0", "<authors>Evil</authors>"));
        fixture.AddCachedPackage("Evil", "1.0.0", "<authors>Good</authors>");
        var directory = Path.Combine(fixture.Packages, "evil", "1.0.0");
        File.Delete(Path.Combine(directory, "evil.nuspec"));
        RequireSymbolicLink(Path.Combine(directory, "evil.nuspec"), outside, false);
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
        var secret = Path.Combine(fixture.Root, "secret.txt");
        File.WriteAllText(secret, "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Combine(fixture.Packages, "evil", "1.0.0");
        RequireHardLink(Path.Combine(directory, "LICENSE.txt"), secret);
        RequireHardLink(Path.Combine(directory, "NOTICE.txt"), secret);

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(directory, "LICENSE.txt"));
        Assert.Null(PackageMetadataResolver.ReadNoticeText(directory));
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
            Assert.Skip("The platform cannot create a symbolic link here: " + ex.Message);
        }
    }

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
                Assert.Skip("The platform cannot create a hard link here.");
            }
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Assert.Skip("The hard-link tool is not available: " + ex.Message);
        }
    }
#endif
}
