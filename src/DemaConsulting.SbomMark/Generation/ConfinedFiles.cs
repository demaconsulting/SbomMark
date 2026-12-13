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
using DemaConsulting.FileScope;
#endif

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     A package folder below the trusted package cache folder: the boundary of every read is the cache folder, and the
///     path below it is the part that came from the untrusted assets file.
/// </summary>
/// <param name="Root">The trusted root folder (the package cache folder).</param>
/// <param name="Relative">The normalized path of the package folder below the root, or <c>.</c> for the root itself.</param>
internal readonly record struct PackageFolder(string Root, string Relative)
{
    /// <summary>
    ///     Gets the full path of the package folder.
    /// </summary>
    public string FullPath => System.IO.Path.GetFullPath(System.IO.Path.Join(System.IO.Path.GetFullPath(Root), Relative));

    /// <summary>
    ///     Gets a folder that is its own root, for a package folder that has no cache folder above it.
    /// </summary>
    /// <param name="directory">The folder.</param>
    /// <returns>The package folder.</returns>
    public static PackageFolder Of(string directory) => new(directory, ".");
}

/// <summary>
///     The limits that bound the walk of a package folder (<see cref="ConfinedFiles.FindFiles"/>), so that a hostile package
///     cannot force a full scan.
/// </summary>
/// <param name="MaxDepth">The deepest level of sub-folders that is searched (0 is the folder itself).</param>
/// <param name="MaxFiles">The largest number of files that is returned.</param>
/// <param name="MaxVisited">The largest number of entries (files and folders) that the walk looks at.</param>
internal readonly record struct WalkLimits(int MaxDepth, int MaxFiles, int MaxVisited);

/// <summary>
///     Reads the files of a package folder whose names come from untrusted data (decision D12): the package path and
///     the file names of the assets file, the nuspec, the license file and the notice file.
/// </summary>
/// <remarks>
///     Every call first applies the lexical check of <see cref="PackageMetadataResolver.ConfinedPath"/> against the
///     package folder. On <c>net10.0</c> and <c>net11.0</c> the read then goes through a read-only FileScope
///     <c>Scope</c> in the <c>within</c> mode that is rooted at the trusted package cache folder and not at the package
///     folder, whose path came from the untrusted assets file: a link is followed only when its final target lies
///     inside the cache folder, a hard linked file and a mount crossing are refused, and the decision is made on the
///     opened file and not on the path text, so replacing the package folder with a link after it was checked cannot
///     move the boundary. On <c>netstandard2.0</c> the lexical check applies and every link (a reparse point: a
///     symbolic link or a junction, file or folder) on the way, in a listing or at the file, is refused or skipped,
///     because a followed link could leave the cache folder.
///     A root that is refused only because its file system is not classified as local is opened again with the
///     reduced-guarantees option and recorded in the <see cref="FileAccessReport"/> (SBM3018); a link, an escape or a
///     hard link stays refused. A refusal is reported like a missing file (null, false or an empty list), so the
///     callers' existing diagnostics
///     apply: SBM3003 when the package folder is refused, SBM3016 when a file cannot be attributed, SBM3015 when a
///     license file text is not found and SBM3010 when the license is not declared. Stateless and thread-safe.
/// </remarks>
internal static class ConfinedFiles
{
    /// <summary>
    ///     Checks whether a folder inside a root exists and is allowed.
    /// </summary>
    /// <param name="root">The root folder.</param>
    /// <param name="relativePath">The untrusted path of the folder, relative to the root.</param>
    /// <param name="report">The report that records a folder read with reduced guarantees, or null.</param>
    /// <returns>True when the folder exists inside the root and no confinement rule refuses it.</returns>
    public static bool DirectoryExists(string root, string relativePath, FileAccessReport? report = null)
    {
        var relative = Relative(root, relativePath);
        if (relative == null)
        {
            return false;
        }

#if NET10_0_OR_GREATER
        using var scope = OpenScope(root, report);
        return scope != null &&
               scope.TryGetInfo(relative, out var info, out _) &&
               info.Kind == EntryKind.Folder;
#else
        return Directory.Exists(System.IO.Path.Join(root, relative)) &&
               !PathIdentity.HasLinkBelow(System.IO.Path.Join(root, relative), root);
#endif
    }

    /// <summary>
    ///     Reads a file of a package folder with a reader that runs while the file is open.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="folder">The package folder below its trusted package cache folder.</param>
    /// <param name="relativePath">The untrusted path of the file, relative to the package folder.</param>
    /// <param name="read">The reader, which receives the open stream.</param>
    /// <param name="report">The report that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The result of the reader, or null when the file is missing, outside the folder or refused.</returns>
    public static T? ReadFile<T>(PackageFolder folder, string relativePath, Func<Stream, T> read, FileAccessReport? report = null)
        where T : class?
    {
        var relative = Relative(folder, relativePath);
        if (relative == null)
        {
            return null;
        }

#if NET10_0_OR_GREATER
        using var scope = OpenScope(folder.Root, report);
        if (scope == null || !scope.TryOpenRead(relative, out var file, out _))
        {
            return null;
        }

        using (file)
        {
            return read(file.Stream);
        }
#else
        // Only the lexical check protects here, so a link (a reparse point) is refused instead of followed: a file or
        // a folder on the way that is a symbolic link or a junction could lead out of the cache folder
        var path = System.IO.Path.Join(System.IO.Path.GetFullPath(folder.Root), relative);
        if (!File.Exists(path) || PathIdentity.HasLinkBelow(path, folder.Root))
        {
            return null;
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return read(stream);
#endif
    }

    /// <summary>
    ///     Lists the names of the files directly inside a package folder, in ordinal order.
    /// </summary>
    /// <param name="folder">The package folder below its trusted package cache folder.</param>
    /// <param name="report">The report that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The file names; empty when the folder cannot be listed.</returns>
    /// <remarks>
    ///     A link is listed as a file: reading it is decided by <see cref="ReadFile{T}"/>, which refuses a link whose
    ///     target lies outside the cache folder.
    /// </remarks>
    public static IReadOnlyList<string> ListFiles(PackageFolder folder, FileAccessReport? report = null)
    {
#if NET10_0_OR_GREATER
        using var scope = OpenScope(folder.Root, report);
        if (scope == null || !scope.TryList(folder.Relative, out var listing, out _))
        {
            return [];
        }

        return listing
            .Where(entry => entry.Kind is EntryKind.File or EntryKind.Link)
            .Select(entry => entry.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
#else
        var directory = folder.FullPath;
        return !Directory.Exists(directory) || PathIdentity.HasLinkBelow(directory, folder.Root)
            ? []
            : new DirectoryInfo(directory)
                .EnumerateFiles()
                .Where(info => (info.Attributes & FileAttributes.ReparsePoint) == 0)
                .Select(info => info.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
#endif
    }

    /// <summary>
    ///     Lists the names of the folders directly inside a package folder, in ordinal order.
    /// </summary>
    /// <param name="folder">The package folder below its trusted package cache folder (the root itself is <see cref="PackageFolder.Of"/>).</param>
    /// <param name="report">The report that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The folder names; empty when the folder cannot be listed.</returns>
    /// <remarks>
    ///     A link to a folder is not listed as a folder: the walk of a package never follows one.
    /// </remarks>
    public static IReadOnlyList<string> ListSubfolders(PackageFolder folder, FileAccessReport? report = null)
    {
#if NET10_0_OR_GREATER
        using var scope = OpenScope(folder.Root, report);
        if (scope == null || !scope.TryList(folder.Relative, out var listing, out _))
        {
            return [];
        }

        return listing
            .Where(entry => entry.Kind == EntryKind.Folder)
            .Select(entry => entry.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
#else
        var directory = folder.FullPath;
        return !Directory.Exists(directory) || PathIdentity.HasLinkBelow(directory, folder.Root)
            ? []
            : new DirectoryInfo(directory)
                .EnumerateDirectories()
                .Where(info => (info.Attributes & FileAttributes.ReparsePoint) == 0)
                .Select(info => info.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
#endif
    }

    /// <summary>
    ///     Lists the names of the folders directly inside a folder of a root, in ordinal order.
    /// </summary>
    /// <param name="root">The root folder.</param>
    /// <param name="relativePath">The untrusted path of the folder, relative to the root.</param>
    /// <param name="report">The report that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The folder names; empty when the folder is missing, outside the root or refused.</returns>
    public static IReadOnlyList<string> ListDirectories(string root, string relativePath, FileAccessReport? report = null)
    {
        var relative = Relative(root, relativePath);
        if (relative == null)
        {
            return [];
        }

#if NET10_0_OR_GREATER
        using var scope = OpenScope(root, report);
        if (scope == null || !scope.TryList(relative, out var listing, out _))
        {
            return [];
        }

        return listing
            .Where(entry => entry.Kind == EntryKind.Folder)
            .Select(entry => entry.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
#else
        var directory = System.IO.Path.Join(System.IO.Path.GetFullPath(root), relative);
        return !Directory.Exists(directory) || PathIdentity.HasLinkBelow(directory, root)
            ? []
            : new DirectoryInfo(directory)
                .EnumerateDirectories()
                .Where(info => (info.Attributes & FileAttributes.ReparsePoint) == 0)
                .Select(info => info.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
#endif
    }

    /// <summary>
    ///     Finds the files below a folder of a package folder, recursively, whose names a predicate accepts.
    /// </summary>
    /// <param name="folder">The package folder below its trusted package cache folder.</param>
    /// <param name="relativeDirectory">
    ///     The path of the folder to search, relative to the package folder; <c>.</c> or an empty text searches the
    ///     package folder itself.
    /// </param>
    /// <param name="accept">Accepts a file name.</param>
    /// <param name="limits">The depth, the number of files and the number of entries that bound the walk.</param>
    /// <param name="truncated">
    ///     Receives true when a limit cut the search short: more folder levels, more matching files or more entries than
    ///     the limits allow.
    /// </param>
    /// <param name="report">The report that records a folder read with reduced guarantees, or null.</param>
    /// <returns>
    ///     The package-relative paths with <c>/</c> separators, in ordinal order; empty when the folder is missing,
    ///     outside the package folder or refused.
    /// </returns>
    /// <remarks>
    ///     The walk itself is bounded: it stops as soon as <see cref="WalkLimits.MaxFiles"/> matches are found, the depth is
    ///     exceeded or <see cref="WalkLimits.MaxVisited"/> entries were looked at, so a hostile package cannot force a full
    ///     scan. On <c>net10.0</c> and <c>net11.0</c> a link is listed as a file, and reading it is decided by
    ///     <see cref="ReadFile{T}"/>; a link to a folder is not followed. On <c>netstandard2.0</c> every link (a
    ///     reparse point: a symbolic link or a junction) is skipped, file or folder, because only the lexical check
    ///     applies there and a followed link could leave the package folder.
    /// </remarks>
    public static IReadOnlyList<string> FindFiles(
        PackageFolder folder,
        string relativeDirectory,
        Func<string, bool> accept,
        WalkLimits limits,
        out bool truncated,
        FileAccessReport? report = null)
    {
        truncated = false;
        var wholeFolder = relativeDirectory is "." or "";
        var start = wholeFolder ? folder.Relative : Relative(folder, relativeDirectory);
        if (start == null)
        {
            return [];
        }

        var prefix = wholeFolder ? string.Empty : relativeDirectory.Replace('\\', '/').Trim('/');
#if NET10_0_OR_GREATER
        using var scope = OpenScope(folder.Root, report);
        if (scope == null)
        {
            return [];
        }

        return Walk(
            (location, limit) => scope.TryList(location, out var listing, out _)
                ? listing
                    .Where(entry => entry.Kind is EntryKind.Folder or EntryKind.File or EntryKind.Link)
                    .Take(limit)
                    .Select(entry => (entry.Name, entry.Kind == EntryKind.Folder))
                    .ToList()
                : [],
            start,
            prefix,
            accept,
            limits,
            out truncated);
#else
        var directory = System.IO.Path.Join(System.IO.Path.GetFullPath(folder.Root), start);
        if (!Directory.Exists(directory) || PathIdentity.HasLinkBelow(directory, folder.Root))
        {
            return [];
        }

        return Walk(
            (location, limit) =>
            {
                try
                {
                    return new DirectoryInfo(location)
                        .EnumerateFileSystemInfos()
                        .Take(limit)
                        .Where(info => (info.Attributes & FileAttributes.ReparsePoint) == 0)
                        .Select(info => (info.Name, info is DirectoryInfo))
                        .ToList();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    return [];
                }
            },
            directory,
            prefix,
            accept,
            limits,
            out truncated);
#endif
    }

    /// <summary>
    ///     Walks a folder tree depth first in ordinal order within the limits of <see cref="FindFiles"/>.
    /// </summary>
    /// <param name="list">Lists the entries (name, is folder) of a location, at most the given number of them.</param>
    /// <param name="start">The location to start at.</param>
    /// <param name="prefix">The package-relative path of the start.</param>
    /// <param name="accept">Accepts a file name.</param>
    /// <param name="limits">The depth, the number of files and the number of entries that bound the walk.</param>
    /// <param name="truncated">Receives true when a limit cut the walk short.</param>
    /// <returns>The package-relative paths of the matches in ordinal order.</returns>
    private static List<string> Walk(
        Func<string, int, IReadOnlyList<(string Name, bool IsFolder)>> list,
        string start,
        string prefix,
        Func<string, bool> accept,
        WalkLimits limits,
        out bool truncated)
    {
        var walk = new TreeWalk(list, accept, limits);
        var found = walk.Run(start, prefix);
        truncated = walk.Truncated;
        return found;
    }

    /// <summary>
    ///     The state of one bounded walk of a folder tree: the matches found, the entries looked at and whether a limit
    ///     cut the walk short.
    /// </summary>
    /// <param name="list">Lists the entries (name, is folder) of a location, at most the given number of them.</param>
    /// <param name="accept">Accepts a file name.</param>
    /// <param name="limits">The depth, the number of files and the number of entries that bound the walk.</param>
    private sealed class TreeWalk(
        Func<string, int, IReadOnlyList<(string Name, bool IsFolder)>> list,
        Func<string, bool> accept,
        WalkLimits limits)
    {
        /// <summary>
        ///     The package-relative paths of the matches.
        /// </summary>
        private readonly List<string> _found = [];

        /// <summary>
        ///     The number of entries that were looked at.
        /// </summary>
        private int _visited;

        /// <summary>
        ///     Whether the number of files or of entries cut the walk short.
        /// </summary>
        private bool _cut;

        /// <summary>
        ///     Whether a folder below the depth limit was left unsearched.
        /// </summary>
        private bool _deeper;

        /// <summary>
        ///     Gets whether a limit cut the walk short.
        /// </summary>
        public bool Truncated => _cut || _deeper;

        /// <summary>
        ///     Walks the tree.
        /// </summary>
        /// <param name="start">The location to start at.</param>
        /// <param name="prefix">The package-relative path of the start.</param>
        /// <returns>The package-relative paths of the matches in ordinal order.</returns>
        public List<string> Run(string start, string prefix)
        {
            Descend(start, prefix, 0);
            _found.Sort(StringComparer.Ordinal);
            return _found;
        }

        /// <summary>
        ///     Walks one folder, then the folders below it.
        /// </summary>
        /// <param name="location">The location of the folder.</param>
        /// <param name="packageRelative">The package-relative path of the folder.</param>
        /// <param name="depth">The level of the folder below the start.</param>
        private void Descend(string location, string packageRelative, int depth)
        {
            // One entry more than the budget shows that the folder is larger than the walk may look at
            var entries = list(location, limits.MaxVisited - _visited + 1);
            foreach (var (name, isFolder) in entries.OrderBy(entry => entry.Name, StringComparer.Ordinal))
            {
                if (_cut)
                {
                    return;
                }

                if (++_visited > limits.MaxVisited)
                {
                    _cut = true;
                    return;
                }

                var relative = packageRelative.Length == 0 ? name : packageRelative + "/" + name;
                if (isFolder)
                {
                    VisitFolder(System.IO.Path.Join(location, name), relative, depth);
                }
                else if (accept(name))
                {
                    AddMatch(relative);
                }
            }
        }

        /// <summary>
        ///     Walks a folder below the current one when the depth limit allows it.
        /// </summary>
        /// <param name="location">The location of the folder.</param>
        /// <param name="packageRelative">The package-relative path of the folder.</param>
        /// <param name="depth">The level of the folder that holds it.</param>
        private void VisitFolder(string location, string packageRelative, int depth)
        {
            if (depth < limits.MaxDepth)
            {
                Descend(location, packageRelative, depth + 1);
            }
            else
            {
                // A folder below the depth limit is not searched, but its siblings are
                _deeper = true;
            }
        }

        /// <summary>
        ///     Records a match, or cuts the walk short when the number of files is reached.
        /// </summary>
        /// <param name="packageRelative">The package-relative path of the file.</param>
        private void AddMatch(string packageRelative)
        {
            if (_found.Count >= limits.MaxFiles)
            {
                _cut = true;
                return;
            }

            _found.Add(packageRelative);
        }
    }
    /// <summary>
    ///     Applies the lexical check against the package folder and gives the normalized path relative to the cache
    ///     folder that the scope is rooted at.
    /// </summary>
    /// <param name="folder">The package folder below its trusted package cache folder.</param>
    /// <param name="relativePath">The untrusted path, relative to the package folder.</param>
    /// <returns>The normalized path relative to the cache folder, or null when the path escapes the package folder.</returns>
    private static string? Relative(PackageFolder folder, string relativePath)
    {
        var full = PackageMetadataResolver.ConfinedPath(folder.FullPath, relativePath);
        return full == null ? null : System.IO.Path.GetRelativePath(System.IO.Path.GetFullPath(folder.Root), full);
    }

    /// <summary>
    ///     Applies the lexical check and gives the normalized path relative to the root.
    /// </summary>
    /// <param name="root">The root folder.</param>
    /// <param name="relativePath">The untrusted relative path.</param>
    /// <returns>The normalized relative path, or null when the path escapes the root.</returns>
    private static string? Relative(string root, string relativePath)
    {
        var full = PackageMetadataResolver.ConfinedPath(root, relativePath);
        return full == null ? null : System.IO.Path.GetRelativePath(System.IO.Path.GetFullPath(root), full);
    }
#if NET10_0_OR_GREATER
    /// <summary>
    ///     Opens the read-only scope over a root folder in the <c>within</c> mode.
    /// </summary>
    /// <param name="root">The root folder.</param>
    /// <param name="report">The report that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The scope, or null when the root cannot be used: it does not exist or a rule refuses it.</returns>
    /// <remarks>
    ///     A root that is refused only because its file system is not classified as local is opened again with the
    ///     reduced-guarantees option (still <c>within</c> and read-only) and recorded in the report (SBM3018).
    /// </remarks>
    private static Scope? OpenScope(string root, FileAccessReport? report)
    {
        var options = new ScopeOptions
        {
            BaseDirectory = System.IO.Path.GetFullPath(root),
            Roots = ["."],
            LinkMode = LinkMode.Within,
            ReadOnly = true,
        };
        var create = ScopeFactory.Value ?? Scope.Create;
        try
        {
            return create(options);
        }
        catch (PathAccessException ex) when (ex.Fault == PathFault.NetworkRefused)
        {
            // The folder is refused only because its file system is not classified as local (a network share, FUSE or
            // the overlay file system of a container): read it with reduced guarantees and report it, instead of
            // degrading the SBOM. The links, escapes and hard links stay refused in the reduced scope.
            try
            {
                var scope = create(options with { AcceptReducedGuarantees = true });
                report?.Add(root);
                return scope;
            }
            catch (PathException)
            {
                return null;
            }
            catch (PathAccessException)
            {
                return null;
            }
        }
        catch (PathException)
        {
            return null;
        }
        catch (PathAccessException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Gets the test seam that replaces the creation of a scope for the current asynchronous flow, so that a test
    ///     can force the refusal of a root by its file system classification, which no real folder of a test machine
    ///     can do. Null in production.
    /// </summary>
    internal static AsyncLocal<Func<ScopeOptions, Scope>?> ScopeFactory { get; } = new();
#endif
}
