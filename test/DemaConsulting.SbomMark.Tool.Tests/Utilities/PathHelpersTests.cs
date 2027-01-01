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

using DemaConsulting.SbomMark.Tool.Tests.Commands;
using DemaConsulting.SbomMark.Tool.Utilities;

namespace DemaConsulting.SbomMark.Tool.Tests;

/// <summary>
///     Tests for the PathHelpers class.
/// </summary>
[Collection("Sequential")]
public class PathHelpersTests
{
    /// <summary>
    ///     Test that SafePathCombine correctly combines valid paths.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_ValidPaths_CombinesCorrectly()
    {
        // Arrange: setup valid base path and relative path for combining
        var basePath = "/home/user/project";
        var relativePath = "subfolder/file.txt";

        // Act: execute the operation being tested
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert: verify expected behavior
        Assert.Equal(Path.Join(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentException for path traversal with double dots.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_PathTraversalWithDoubleDots_ThrowsArgumentException()
    {
        // Arrange: setup base path and dangerous path traversal using double dots
        var basePath = "/home/user/project";
        var relativePath = "../etc/passwd";

        // Act & Assert: attempt path traversal and verify ArgumentException is thrown with expected message
        var exception = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(basePath, relativePath));
        Assert.Contains("Invalid path component", exception.Message);
    }

    /// <summary>
    ///     Test that SafePathCombine accepts a relative path with a <c>..</c> segment when the resolved path stays
    ///     under the base, and still rejects one that resolves outside it.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_DoubleDotsStayingInBase_Accepted()
    {
        // Arrange: a base path and a path that goes down and back up inside it
        var basePath = "/home/user/project";

        // Act: combine the in-base path
        var result = PathHelpers.SafePathCombine(basePath, "sub/../file.txt");

        // Assert: the combined path is returned, and the escaping variant is still rejected
        Assert.Equal(Path.Join(basePath, "sub/../file.txt"), result);
        Assert.Throws<ArgumentException>(() => PathHelpers.SafePathCombine(basePath, "sub/../../file.txt"));
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentException for path with double dots in middle.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_DoubleDotsInMiddle_ThrowsArgumentException()
    {
        // Arrange: setup base path and path with double dots in middle for traversal attempt
        var basePath = "/home/user/project";
        var relativePath = "subfolder/../../../etc/passwd";

        // Act & Assert: attempt path traversal in middle and verify ArgumentException is thrown
        var exception = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(basePath, relativePath));
        Assert.Contains("Invalid path component", exception.Message);
    }

    /// <summary>
    ///     Test that SafePathCombine accepts a relative path whose double-dot segments stay inside the base folder.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_DoubleDotsStayingInsideBase_Accepted()
    {
        // Arrange: a path that goes down and up again, ending inside the base
        var basePath = Path.GetFullPath(Path.Join(Path.GetTempPath(), "base-folder"));

        // Act
        var result = PathHelpers.SafePathCombine(basePath, "sub/../file.txt");

        // Assert: the result resolves to the file below the base
        Assert.Equal(Path.Join(basePath, "file.txt"), Path.GetFullPath(result));
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentException for a sibling folder that shares the base name prefix.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_SiblingWithSharedPrefix_ThrowsArgumentException()
    {
        // Arrange: setup base path and a traversal into a sibling whose name starts with the base name
        var basePath = "/home/user/project";
        var relativePath = "../project2/file.txt";

        // Act & Assert: the sibling is outside the base directory and must be rejected
        var exception = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(basePath, relativePath));
        Assert.Contains("Invalid path component", exception.Message);
    }

    /// <summary>
    ///     Test that SafePathCombine uses an ordinal comparison, rejecting a case variant of the base folder name.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_BaseNameInOtherCase_ThrowsArgumentException()
    {
        // Arrange: a path that leaves the base and re-enters a folder whose name differs from the base only in case
        var basePath = "/home/user/project";
        var relativePath = "../PROJECT/file.txt";

        // Act & Assert: the case variant may be a different folder on a case-sensitive volume, so it is rejected
        var exception = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(basePath, relativePath));
        Assert.Contains("Invalid path component", exception.Message);
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentException for absolute paths.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_AbsolutePath_ThrowsArgumentException()
    {
        // Arrange & Act & Assert: test Unix absolute path rejection
        var unixBasePath = "/home/user/project";
        var unixRelativePath = "/etc/passwd";
        var unixException = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(unixBasePath, unixRelativePath));
        Assert.Contains("Invalid path component", unixException.Message);

        // Arrange & Act & Assert: test Windows absolute path rejection (only on Windows)
        if (OperatingSystem.IsWindows())
        {
            var windowsBasePath = "C:\\Users\\project";
            var windowsRelativePath = "C:\\Windows\\System32\\file.txt";
            var windowsException = Assert.Throws<ArgumentException>(() =>
                PathHelpers.SafePathCombine(windowsBasePath, windowsRelativePath));
            Assert.Contains("Invalid path component", windowsException.Message);
        }
    }

    /// <summary>
    ///     Test that SafePathCombine correctly handles current directory reference.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_CurrentDirectoryReference_CombinesCorrectly()
    {
        // Arrange: setup base path and current directory reference for testing
        var basePath = "/home/user/project";
        var relativePath = "./subfolder/file.txt";

        // Act: execute the operation being tested
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert: verify expected behavior
        Assert.Equal(Path.Join(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine correctly handles nested paths.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_NestedPaths_CombinesCorrectly()
    {
        // Arrange: setup base path and deeply nested relative path
        var basePath = "/home/user/project";
        var relativePath = "level1/level2/level3/file.txt";

        // Act: execute the operation being tested
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert: verify expected behavior
        Assert.Equal(Path.Join(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine correctly handles empty relative path.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_EmptyRelativePath_ReturnsBasePath()
    {
        // Arrange: setup base path and empty relative path for testing edge case
        var basePath = "/home/user/project";
        var relativePath = "";

        // Act: execute the operation being tested
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert: verify expected behavior
        Assert.Equal(Path.Join(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine correctly handles paths with segments beginning with double dots (not traversal).
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_DotDotPrefixedName_CombinesCorrectly()
    {
        // Arrange: setup base path and directory name starting with double dots (not traversal)
        var basePath = "/home/user/project";
        var relativePath = "..data/file.txt";

        // Act: execute the operation being tested
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert: verify expected behavior
        Assert.Equal(Path.Join(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentNullException when basePath is null.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_NullBasePath_ThrowsArgumentNullException()
    {
        // Arrange & Act & Assert: null basePath throws ArgumentNullException
        Assert.Throws<ArgumentNullException>(() =>
            PathHelpers.SafePathCombine(null!, "file.txt"));
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentNullException when relativePath is null.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_NullRelativePath_ThrowsArgumentNullException()
    {
        // Arrange & Act & Assert: null relativePath throws ArgumentNullException
        Assert.Throws<ArgumentNullException>(() =>
            PathHelpers.SafePathCombine("/home/user", null!));
    }

    /// <summary>
    ///     Test that CreateParentDirectory creates every missing folder of an output file path.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_MissingFolder_CreatesFolder()
    {
        // Arrange: a file path two folder levels below a folder that does not exist
        var rootDir = Path.Join(Path.GetTempPath(), $"path_helpers_test_{Guid.NewGuid()}");
        var filePath = Path.Join(rootDir, "sub", "output.log");
        try
        {
            // Act: create the folder of the file
            PathHelpers.CreateParentDirectory(filePath);

            // Assert: the folder exists and the file itself was not created
            Assert.True(Directory.Exists(Path.Join(rootDir, "sub")));
            Assert.False(File.Exists(filePath));
        }
        finally
        {
            if (Directory.Exists(rootDir))
            {
                Directory.Delete(rootDir, true);
            }
        }
    }

    /// <summary>
    ///     Test that CreateParentDirectory leaves an existing folder and its files as they are.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_ExistingFolder_KeepsContents()
    {
        // Arrange: an existing folder that already holds a file
        var rootDir = Path.Join(Path.GetTempPath(), $"path_helpers_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(rootDir);
        var existingFile = Path.Join(rootDir, "existing.txt");
        File.WriteAllText(existingFile, "keep");
        try
        {
            // Act: ask for the folder of a new file in the same folder
            PathHelpers.CreateParentDirectory(Path.Join(rootDir, "output.log"));

            // Assert: the existing file is unchanged
            Assert.Equal("keep", File.ReadAllText(existingFile));
        }
        finally
        {
            Directory.Delete(rootDir, true);
        }
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws IOException when a file has the name of the folder.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_FolderIsFile_ThrowsIOException()
    {
        // Arrange: a file that stands where the folder of the output file must be
        var blockingFile = Path.Join(Path.GetTempPath(), $"path_helpers_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            // Act & Assert: the folder cannot be created
            Assert.ThrowsAny<IOException>(() =>
                PathHelpers.CreateParentDirectory(Path.Join(blockingFile, "output.log")));
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws ArgumentNullException when filePath is null.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_NullPath_ThrowsArgumentNullException()
    {
        // Arrange & Act & Assert: null filePath throws ArgumentNullException
        Assert.Throws<ArgumentNullException>(() => PathHelpers.CreateParentDirectory(null!));
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws ArgumentException when filePath is empty or blank.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_EmptyPath_ThrowsArgumentException()
    {
        // Arrange & Act & Assert: an empty or blank path names no file and is rejected
        Assert.Throws<ArgumentException>(() => PathHelpers.CreateParentDirectory(""));
        Assert.Throws<ArgumentException>(() => PathHelpers.CreateParentDirectory("   "));
    }

    /// <summary>
    ///     Test that IsFileInFolder says yes for a file of the folder and no for a file of another folder, including a
    ///     name that climbs out of the folder, and that it leaves no marker file in the folder.
    /// </summary>
    [Fact]
    public void PathHelpers_IsFileInFolder_FileOfFolderOrElsewhere_DecidedByIdentity()
    {
        // Arrange: a folder and a sibling folder
        using var folder = new TestFolder();
        var inside = folder.Combine("inside");
        var sibling = folder.Combine("sibling");
        Directory.CreateDirectory(inside);
        Directory.CreateDirectory(sibling);

        // Act
        var ofFolder = PathHelpers.IsFileInFolder(inside, Path.Join(inside, "a..b.json"));
        var ofSibling = PathHelpers.IsFileInFolder(inside, Path.Join(sibling, "a.json"));
        var climbing = PathHelpers.IsFileInFolder(inside, Path.Join(inside, "..", "a.json"));
        var ofFolderItself = PathHelpers.IsFileInFolder(inside, Path.Join(inside, "."));

        // Assert: only the file of the folder is in it, and the folder holds no marker
        Assert.True(ofFolder);
        Assert.False(ofSibling);
        Assert.False(climbing);
        Assert.False(ofFolderItself);
        Assert.Empty(Directory.GetFileSystemEntries(inside));
    }

    /// <summary>
    ///     Test that IsFileInFolder follows the links: a link to a folder is that folder, a link to a file of the folder
    ///     is in it, and a link to a file of another folder is not.
    /// </summary>
    [Fact]
    public void PathHelpers_IsFileInFolder_Links_FollowedToTheirTargets()
    {
        // Arrange: a folder with a file, a link to that file, a link to a file outside, and a link to the folder
        using var folder = new TestFolder();
        var inside = folder.Combine("inside");
        var outside = folder.Combine("outside");
        Directory.CreateDirectory(inside);
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Join(inside, "real.json"), "x");
        File.WriteAllText(Path.Join(outside, "other.json"), "x");
        GenerateCommandOutputNameTests.RequireSymbolicLink(Path.Join(inside, "in.json"), Path.Join(inside, "real.json"));
        GenerateCommandOutputNameTests.RequireSymbolicLink(Path.Join(inside, "out.json"), Path.Join(outside, "other.json"));
        var alias = folder.Combine("alias");
        GenerateCommandOutputNameTests.RequireSymbolicLink(alias, inside, true);

        // Act
        var toInside = PathHelpers.IsFileInFolder(inside, Path.Join(inside, "in.json"));
        var toOutside = PathHelpers.IsFileInFolder(inside, Path.Join(inside, "out.json"));
        var aliasOfFolder = PathHelpers.IsFileInFolder(inside, Path.Join(alias, "new.json"));
        var folderOfAlias = PathHelpers.IsFileInFolder(alias, Path.Join(inside, "in.json"));

        // Assert
        Assert.True(toInside);
        Assert.False(toOutside);
        Assert.True(aliasOfFolder);
        Assert.True(folderOfAlias);
    }
}


