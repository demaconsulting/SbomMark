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
///     Reads the files of a package folder whose names come from untrusted data (decision D12): the package path and
///     the file names of the assets file, the nuspec, the license file and the notice file.
/// </summary>
/// <remarks>
///     Every call first applies the lexical check of <see cref="PackageMetadataResolver.ConfinedPath"/>. On
///     <c>net10.0</c> and <c>net11.0</c> the read then goes through a read-only FileScope <c>Scope</c> rooted at the
///     folder in the <c>within</c> mode: a link is followed only when its final target lies inside the folder, a hard
///     linked file, a mount crossing and a folder that is not on a local file system are refused, and the decision is
///     made on the opened file and not on the path text. On <c>netstandard2.0</c> only the lexical check applies.
///     A refusal is reported like a missing file (null, false or an empty list), so the callers' existing diagnostics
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
    /// <returns>True when the folder exists inside the root and no confinement rule refuses it.</returns>
    public static bool DirectoryExists(string root, string relativePath)
    {
        var relative = Relative(root, relativePath);
        if (relative == null)
        {
            return false;
        }

#if NET10_0_OR_GREATER
        using var scope = OpenScope(root);
        return scope != null &&
               scope.TryGetInfo(relative, out var info, out _) &&
               info.Kind == EntryKind.Folder;
#else
        return Directory.Exists(System.IO.Path.Combine(root, relative));
#endif
    }

    /// <summary>
    ///     Reads a file inside a root with a reader that runs while the file is open.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="root">The root folder.</param>
    /// <param name="relativePath">The untrusted path of the file, relative to the root.</param>
    /// <param name="read">The reader, which receives the open stream.</param>
    /// <returns>The result of the reader, or null when the file is missing, outside the root or refused.</returns>
    public static T? ReadFile<T>(string root, string relativePath, Func<Stream, T> read)
        where T : class
    {
        var relative = Relative(root, relativePath);
        if (relative == null)
        {
            return null;
        }

#if NET10_0_OR_GREATER
        using var scope = OpenScope(root);
        if (scope == null || !scope.TryOpenRead(relative, out var file, out _))
        {
            return null;
        }

        using (file)
        {
            return read(file.Stream);
        }
#else
        var path = System.IO.Path.Combine(root, relative);
        if (!File.Exists(path))
        {
            return null;
        }

        using var stream = File.OpenRead(path);
        return read(stream);
#endif
    }

    /// <summary>
    ///     Lists the names of the files directly inside a folder, in ordinal order.
    /// </summary>
    /// <param name="directory">The folder, which an earlier confined check accepted as the root.</param>
    /// <returns>The file names; empty when the folder cannot be listed.</returns>
    /// <remarks>
    ///     A link is listed as a file: reading it is decided by <see cref="ReadFile{T}"/>, which refuses a link whose
    ///     target lies outside the folder.
    /// </remarks>
    public static IReadOnlyList<string> ListFiles(string directory)
    {
#if NET10_0_OR_GREATER
        using var scope = OpenScope(directory);
        if (scope == null || !scope.TryList(".", out var listing, out _))
        {
            return [];
        }

        return listing
            .Where(entry => entry.Kind is EntryKind.File or EntryKind.Link)
            .Select(entry => entry.Name)
            .ToList();
#else
        return !Directory.Exists(directory)
            ? []
            : Directory.EnumerateFiles(directory)
                .Select(System.IO.Path.GetFileName)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
#endif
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
    /// <returns>The scope, or null when the root cannot be used: it does not exist or is not on a local file system.</returns>
    private static Scope? OpenScope(string root)
    {
        try
        {
            return Scope.Create(new ScopeOptions
            {
                BaseDirectory = System.IO.Path.GetFullPath(root),
                Roots = ["."],
                LinkMode = LinkMode.Within,
                ReadOnly = true,
            });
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
#endif
}
