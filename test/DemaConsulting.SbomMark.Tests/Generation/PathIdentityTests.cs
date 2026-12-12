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

using System.Runtime.InteropServices;
using System.Text;
using DemaConsulting.SbomMark.Generation;
using static DemaConsulting.SbomMark.Tests.Generation.LinkSupport;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <c>PathIdentity</c> and of its uses: the containment of the packages folder of a
///     <c>packages.config</c> file in its repository, and the comparison of the package folders of the trust boundary
///     by physical identity. The link tests skip where the platform cannot create the link (continuous integration fails
///     instead of skipping).
/// </summary>
public class PathIdentityTests
{
    /// <summary>
    ///     Proves that a folder below the boundary is contained, that the boundary itself is, and that a sibling whose
    ///     name starts with the same text and a parent are not.
    /// </summary>
    [Fact]
    public void PathIdentity_IsContained_PlainFolders_ByPath()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var boundary = Directory.CreateDirectory(Path.Join(fixture.Root, "repo")).FullName;
        var inside = Directory.CreateDirectory(Path.Join(boundary, "a", "b")).FullName;
        var sibling = Directory.CreateDirectory(Path.Join(fixture.Root, "repo-other")).FullName;

        // Act / Assert
        Assert.True(PathIdentity.IsContained(inside, boundary));
        Assert.True(PathIdentity.IsContained(Path.Join(boundary, "not", "yet"), boundary));
        Assert.True(PathIdentity.IsContained(boundary, boundary));
        Assert.False(PathIdentity.IsContained(sibling, boundary));
        Assert.False(PathIdentity.IsContained(fixture.Root, boundary));
        Assert.False(PathIdentity.IsContained(Path.Join(boundary, "..", "repo-other"), boundary));
    }

    /// <summary>
    ///     Proves that a link below the boundary that leads out of it is not contained, whether the link is the folder
    ///     itself or a folder on the way to it.
    /// </summary>
    [Fact]
    public void PathIdentity_IsContained_LinkLeadsOut_NotContained()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var boundary = Directory.CreateDirectory(Path.Join(fixture.Root, "repo")).FullName;
        var outside = Directory.CreateDirectory(Path.Join(fixture.Root, "outside")).FullName;
        Directory.CreateDirectory(Path.Join(outside, "packages"));
        var link = Path.Join(boundary, "link");
        RequireFolderLink(link, outside);

        // Act / Assert
        Assert.False(PathIdentity.IsContained(link, boundary));
        Assert.False(PathIdentity.IsContained(Path.Join(link, "packages"), boundary));
    }

    /// <summary>
    ///     Proves that two spellings of one folder are the same folder, and that a missing folder below an existing one
    ///     is compared by its path.
    /// </summary>
    [Fact]
    public void PathIdentity_Same_SpellingsOfOneFolder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var folder = Directory.CreateDirectory(Path.Join(fixture.Root, "one")).FullName;

        // Act / Assert
        Assert.True(PathIdentity.Same(folder, Path.Join(fixture.Root, "two", "..", "one")));
        Assert.True(PathIdentity.Same(folder + Path.DirectorySeparatorChar, folder));
        Assert.True(PathIdentity.Same(Path.Join(folder, "missing"), Path.Join(fixture.Root, "one", "missing")));
        Assert.False(PathIdentity.Same(folder, Path.Join(folder, "missing")));
    }

#if NET10_0_OR_GREATER
    /// <summary>
    ///     Proves that a link, and a folder below a link, is the same folder as its target where links can be resolved,
    ///     and that the trust boundary takes it as the trusted folder (the alias of <c>/var</c> and <c>/private/var</c>
    ///     of macOS, a junction of Windows).
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Select_LinkAliasOfTrustedFolder_IsTrusted()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var alias = Path.Join(fixture.Root, "alias");
        RequireFolderLink(alias, fixture.Packages);
        var trusted = PackageFolderTrust.TrustedFolders([fixture.Packages]);
        var diagnostics = new DiagnosticList();

        // Act
        var selected = PackageFolderTrust.Select([alias, Path.Join(alias, ".")], trusted, false, [], diagnostics);

        // Assert: the folder that is read is the trusted one, and nothing is reported
        Assert.Equal([trusted[0], trusted[0]], selected);
        Assert.True(PathIdentity.Same(alias, fixture.Packages));
        Assert.Empty(diagnostics.ToList());
    }

    /// <summary>
    ///     Proves that a link to a folder that is not trusted is not trusted either.
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Select_LinkToUntrustedFolder_Refused()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var elsewhere = Directory.CreateDirectory(Path.Join(fixture.Root, "elsewhere")).FullName;
        var alias = Path.Join(fixture.Root, "alias");
        RequireFolderLink(alias, elsewhere);
        var diagnostics = new DiagnosticList();

        // Act
        var selected = PackageFolderTrust.Select([alias], PackageFolderTrust.TrustedFolders([fixture.Packages]), false, [], diagnostics);

        // Assert
        Assert.Empty(selected);
        Assert.Equal(["SBM3021"], diagnostics.ToList().Select(d => d.Code));
    }
#endif

    /// <summary>
    ///     Proves that an 8.3 short name of a folder is the same folder as its long name (Windows).
    /// </summary>
    [Fact]
    public void PackageFolderTrust_Select_ShortNameOfTrustedFolder_IsTrusted()
    {
        // Arrange
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Short names exist on Windows only.");
        }

        using var fixture = new PackageFixture();
        var longFolder = Directory.CreateDirectory(Path.Join(fixture.Packages, "A Rather Long Folder Name")).FullName;
        var shortFolder = ShortPath(longFolder);
        if (string.Equals(shortFolder, longFolder, StringComparison.OrdinalIgnoreCase))
        {
            Assert.Skip("This volume does not create short names.");
        }

        var trusted = PackageFolderTrust.TrustedFolders([longFolder]);
        var diagnostics = new DiagnosticList();

        // Act
        var selected = PackageFolderTrust.Select([shortFolder], trusted, false, [], diagnostics);

        // Assert
        Assert.Single(selected);
        Assert.True(PathIdentity.Same(shortFolder, longFolder));
        Assert.Empty(diagnostics.ToList());
    }

    /// <summary>
    ///     Proves that a <c>packages</c> folder that is a link out of the repository is refused with SBM3021, although
    ///     its path lies inside the repository, and that the search goes on to the next candidate.
    /// </summary>
    [Fact]
    public void PackagesFolderLocator_Locate_PackagesFolderIsLinkOutOfRepository_RefusedWithSbm3021()
    {
        // Arrange: repo/.git, repo/firmware/iar with packages -> outside, and a real repo/firmware/packages
        using var fixture = new PackageFixture();
        var project = Directory.CreateDirectory(Path.Join(fixture.Root, "repo", "firmware", "iar")).FullName;
        Directory.CreateDirectory(Path.Join(fixture.Root, "repo", ".git"));
        var outside = Directory.CreateDirectory(Path.Join(fixture.Root, "outside")).FullName;
        RequireFolderLink(Path.Join(project, "packages"), outside);
        var parentPackages = Directory.CreateDirectory(Path.Join(fixture.Root, "repo", "firmware", "packages")).FullName;
        var diagnostics = new DiagnosticList();

        // Act
        var found = PackagesFolderLocator.Locate(Path.Join(project, "packages.config"), null, diagnostics);

        // Assert
        Assert.Equal(parentPackages, found);
        Assert.Equal(["SBM3021", "SBM3040"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Proves that a repository that is reached through a link, and whose packages folder is below a link that
    ///     leaves it, is refused: the folder named by <c>repositoryPath</c> goes through a link to the outside.
    /// </summary>
    [Fact]
    public void PackagesFolderLocator_Locate_RepositoryPathThroughLinkOut_Refused()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var project = Directory.CreateDirectory(Path.Join(fixture.Root, "repo", "firmware", "iar")).FullName;
        Directory.CreateDirectory(Path.Join(fixture.Root, "repo", ".git"));
        var outside = Directory.CreateDirectory(Path.Join(fixture.Root, "outside")).FullName;
        Directory.CreateDirectory(Path.Join(outside, "restored"));
        RequireFolderLink(Path.Join(fixture.Root, "repo", "shared"), outside);
        File.WriteAllText(
            Path.Join(project, "nuget.config"),
            "<configuration><config><add key=\"repositoryPath\" value=\"../../shared/restored\" /></config></configuration>");
        var diagnostics = new DiagnosticList();

        // Act
        var found = PackagesFolderLocator.Locate(Path.Join(project, "packages.config"), null, diagnostics);

        // Assert
        Assert.Null(found);
        Assert.Equal(["SBM3021"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Proves that a file that is read from a stream is bounded by the bytes that the stream delivers, not by the
    ///     length that it states: a stream that holds more than the limit is refused, one at the limit is read.
    /// </summary>
    [Fact]
    public void BoundedReader_ReadBytes_LimitIsEnforcedOnDeliveredBytes()
    {
        // Arrange: a stream that claims to be small and delivers a lot, like a file that grows after a size check
        using var growing = new GrowingStream(1000);
        using var exact = new MemoryStream(new byte[100]);
        using var over = new MemoryStream(new byte[101]);

        // Act / Assert
        Assert.Null(BoundedReader.ReadBytes(growing, 100));
        Assert.Equal(101, growing.Delivered);
        Assert.Equal(100, BoundedReader.ReadBytes(exact, 100)!.Length);
        Assert.Null(BoundedReader.ReadBytes(over, 100));
        Assert.Throws<InvalidDataException>(() => BoundedReader.ReadStream(new MemoryStream(new byte[101]), 100));
    }

    /// <summary>
    ///     Gets the 8.3 short path of an existing path (Windows).
    /// </summary>
    /// <param name="path">The long path.</param>
    /// <returns>The short path, or the path itself when none could be made.</returns>
    private static string ShortPath(string path)
    {
        var buffer = new StringBuilder(520);
        var length = GetShortPathName(path, buffer, buffer.Capacity);
        return length == 0 || length > buffer.Capacity ? path : buffer.ToString();
    }

    /// <summary>
    ///     Converts a long path to a short one (Windows only).
    /// </summary>
    /// <param name="longPath">The path.</param>
    /// <param name="shortPath">Receives the short path.</param>
    /// <param name="bufferLength">The capacity of the buffer.</param>
    /// <returns>The length, or 0 on failure.</returns>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetShortPathNameW")]
    private static extern uint GetShortPathName(string longPath, StringBuilder shortPath, int bufferLength);

    /// <summary>
    ///     A stream that states a length of zero and delivers a given number of bytes.
    /// </summary>
    /// <param name="total">The number of bytes that the stream can deliver.</param>
    private sealed class GrowingStream(int total) : Stream
    {
        /// <summary>
        ///     The number of bytes delivered so far.
        /// </summary>
        public int Delivered { get; private set; }

        /// <inheritdoc />
        public override bool CanRead => true;

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override long Length => 0;

        /// <inheritdoc />
        public override long Position
        {
            get => Delivered;
            set => throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = Math.Min(count, total - Delivered);
            Array.Clear(buffer, offset, n);
            Delivered += n;
            return n;
        }

        /// <inheritdoc />
        public override void Flush()
        {
        }

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
