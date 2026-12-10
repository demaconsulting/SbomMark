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

#if NET10_0_OR_GREATER
using System.Diagnostics;
using DemaConsulting.FileScope;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the FileScope features that the core library uses to confine the reads of untrusted
///     package paths (decision D12): a read-only scope in the <c>within</c> link mode, which reads a file and lists a
///     folder inside its root and refuses a symbolic link, a junction or a hard link that leads outside it. FileScope
///     is on <c>net10.0</c> and <c>net11.0</c> only, so this class compiles to nothing on <c>net481</c>. The link tests
///     skip on a developer machine that cannot create the link and fail in continuous integration.
/// </summary>
public class FileScopeTests
{
    /// <summary>
    ///     Proves that a scope reads a file below its root, lists the files of a folder, reports the kind of an entry,
    ///     and does not open a file that does not exist or a path that leaves the root.
    /// </summary>
    [Fact]
    public void FileScope_Scope_FilesInsideRoot_ReadListedAndOutsideNotOpened()
    {
        // Arrange: a root with a nested file, and a file beside the root
        using var workspace = new Workspace();
        workspace.Write("root/docs/LICENSE.txt", "MIT text");
        workspace.Write("secret.txt", "secret");
        using var scope = OpenScope(Path.Combine(workspace.Path, "root"));

        // Act: read the nested file, list the folder, and ask for a missing file and a path outside the root
        var read = scope.TryOpenRead("docs/LICENSE.txt", out var file, out _);
        string? text = null;
        if (read)
        {
            using (file)
            {
                using var reader = new StreamReader(file!.Stream);
                text = reader.ReadToEnd();
            }
        }

        var listed = scope.TryList("docs", out var listing, out _);
        var info = scope.TryGetInfo("docs", out var folderInfo, out _);
        var missing = scope.TryOpenRead("docs/missing.txt", out var none, out _);
        none?.Dispose();
        var outside = scope.TryOpenRead("../secret.txt", out var escaped, out _);
        escaped?.Dispose();

        // Assert: the nested file was read, the folder was listed, and nothing outside or missing was opened
        Assert.True(read);
        Assert.Equal("MIT text", text);
        Assert.True(listed);
        Assert.Equal(["LICENSE.txt"], listing!.Where(e => e.Kind == EntryKind.File).Select(e => e.Name).ToArray());
        Assert.True(info);
        Assert.Equal(EntryKind.Folder, folderInfo!.Kind);
        Assert.False(missing);
        Assert.False(outside);
    }

    /// <summary>
    ///     Proves that a symbolic link to a file outside the root is refused, and that a symbolic link whose target
    ///     stays inside the root is followed.
    /// </summary>
    [Fact]
    public void FileScope_Scope_SymbolicLinks_OutsideRefusedInsideFollowed()
    {
        // Arrange: a root with a real file, a link to it, and a link to a file beside the root
        using var workspace = new Workspace();
        workspace.Write("root/real.txt", "inside");
        workspace.Write("secret.txt", "secret");
        RequireSymbolicLink(Path.Combine(workspace.Path, "root", "inner.txt"), Path.Combine(workspace.Path, "root", "real.txt"), false);
        RequireSymbolicLink(Path.Combine(workspace.Path, "root", "outer.txt"), Path.Combine(workspace.Path, "secret.txt"), false);
        using var scope = OpenScope(Path.Combine(workspace.Path, "root"));

        // Act and assert: the inner link is read, the outer link is refused
        Assert.Equal("inside", ReadText(scope, "inner.txt"));
        Assert.Null(ReadText(scope, "outer.txt"));
    }

    /// <summary>
    ///     Proves that a link to a folder outside the root (a junction on Windows, a symbolic link elsewhere) is not
    ///     entered.
    /// </summary>
    [Fact]
    public void FileScope_Scope_FolderLinkOutsideRoot_NotEntered()
    {
        // Arrange: a folder beside the root with a file, and a link to it inside the root
        using var workspace = new Workspace();
        workspace.Write("outside/a.txt", "secret");
        Directory.CreateDirectory(Path.Combine(workspace.Path, "root"));
        RequireFolderLink(Path.Combine(workspace.Path, "root", "linked"), Path.Combine(workspace.Path, "outside"));
        using var scope = OpenScope(Path.Combine(workspace.Path, "root"));

        // Act and assert: the file behind the link is not read
        Assert.Null(ReadText(scope, "linked/a.txt"));
    }

    /// <summary>
    ///     Proves that a hard link to a file outside the root is refused, because a hard link makes the outside file
    ///     appear inside the root.
    /// </summary>
    [Fact]
    public void FileScope_Scope_HardLinkToOutsideFile_Refused()
    {
        // Arrange: a file beside the root and a hard link to it inside the root
        using var workspace = new Workspace();
        workspace.Write("secret.txt", "secret");
        Directory.CreateDirectory(Path.Combine(workspace.Path, "root"));
        RequireHardLink(Path.Combine(workspace.Path, "root", "LICENSE.txt"), Path.Combine(workspace.Path, "secret.txt"));
        using var scope = OpenScope(Path.Combine(workspace.Path, "root"));

        // Act and assert: the hard-linked file is not read
        Assert.Null(ReadText(scope, "LICENSE.txt"));
    }

    /// <summary>
    ///     Proves that a scope that accepts reduced guarantees (for a file system that cannot be classified as local)
    ///     still refuses a hard link that leads outside the root: only the file-system guarantees are relaxed.
    /// </summary>
    [Fact]
    public void FileScope_Scope_ReducedGuarantees_HardLinkOutsideStillRefused()
    {
        // Arrange: a file beside the root, a hard link to it inside the root, and a real file
        using var workspace = new Workspace();
        workspace.Write("secret.txt", "secret");
        workspace.Write("root/real.txt", "inside");
        RequireHardLink(Path.Combine(workspace.Path, "root", "hard.txt"), Path.Combine(workspace.Path, "secret.txt"));
        using var scope = OpenScope(Path.Combine(workspace.Path, "root"), acceptReducedGuarantees: true);

        // Act and assert: the real file is read, and the hard link is refused
        Assert.Equal("inside", ReadText(scope, "real.txt"));
        Assert.Null(ReadText(scope, "hard.txt"));
    }

    /// <summary>
    ///     Opens a read-only scope over a root folder in the <c>within</c> link mode, the way the core library does.
    /// </summary>
    /// <param name="root">The root folder.</param>
    /// <param name="acceptReducedGuarantees">True to accept a file system that is not classified as local.</param>
    /// <returns>The scope.</returns>
    private static Scope OpenScope(string root, bool acceptReducedGuarantees = false) =>
        Scope.Create(new ScopeOptions
        {
            BaseDirectory = root,
            Roots = ["."],
            LinkMode = LinkMode.Within,
            ReadOnly = true,
            AcceptReducedGuarantees = acceptReducedGuarantees,
        });

    /// <summary>
    ///     Reads the text of a file through a scope.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="relative">The path of the file below the root of the scope.</param>
    /// <returns>The text, or null when the scope refuses or does not find the file.</returns>
    private static string? ReadText(Scope scope, string relative)
    {
        if (!scope.TryOpenRead(relative, out var file, out _))
        {
            return null;
        }

        using (file)
        {
            using var reader = new StreamReader(file.Stream);
            return reader.ReadToEnd();
        }
    }

    /// <summary>
    ///     A temporary folder that is deleted with the test.
    /// </summary>
    private sealed class Workspace : IDisposable
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="Workspace"/> class with a new empty folder.
        /// </summary>
        public Workspace()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ots-filescope-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        /// <summary>
        ///     Gets the full path of the folder.
        /// </summary>
        public string Path { get; }

        /// <summary>
        ///     Writes a text file below the folder, creating the folders on the way.
        /// </summary>
        /// <param name="relative">The path of the file below the folder, with forward slashes.</param>
        /// <param name="text">The text.</param>
        public void Write(string relative, string text)
        {
            var full = System.IO.Path.Combine(Path, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }

        /// <summary>
        ///     Deletes the folder; a link inside it is removed, not followed.
        /// </summary>
        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, true);
            }
            catch (IOException)
            {
                // A leftover temporary folder does not fail a test
            }
            catch (UnauthorizedAccessException)
            {
                // A leftover temporary folder does not fail a test
            }
        }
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

        RunTool("cmd.exe", ["/c", "mklink", "/J", link, target], () => Directory.Exists(link), "a junction");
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
    ///     Creates a hard link with the platform tool, or skips the test where that is not possible.
    /// </summary>
    /// <param name="link">The path of the new name.</param>
    /// <param name="existing">The existing file.</param>
    private static void RequireHardLink(string link, string existing)
    {
        // mklink takes the new name first, ln takes the existing file first
        if (OperatingSystem.IsWindows())
        {
            RunTool("cmd.exe", ["/c", "mklink", "/H", link, existing], () => File.Exists(link), "a hard link");
        }
        else
        {
            RunTool("ln", [existing, link], () => File.Exists(link), "a hard link");
        }
    }

    /// <summary>
    ///     Runs a platform tool that creates a link, and skips the test when it fails.
    /// </summary>
    /// <param name="tool">The tool.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="created">Tests whether the link exists afterwards.</param>
    /// <param name="what">What the tool creates, for the message.</param>
    private static void RunTool(string tool, string[] arguments, Func<bool> created, string what)
    {
        var start = new ProcessStartInfo(tool)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(start);
            process?.WaitForExit();
            if (process == null || process.ExitCode != 0 || !created())
            {
                SkipOrFail("The platform cannot create " + what + " here.");
            }
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            SkipOrFail("The link tool is not available: " + ex.Message);
        }
    }

    /// <summary>
    ///     Skips a link test on a developer machine that cannot create the link, and fails it in continuous
    ///     integration, so that the confinement evidence cannot be skipped silently where links must work.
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
}
#endif
