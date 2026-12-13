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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Gives the physical identity of a folder path and decides containment on it, so that a link, a junction or an
///     alias of a folder cannot make a path that lies outside a boundary look as if it were inside, and two spellings
///     of one folder compare equal.
/// </summary>
/// <remarks>
///     <para>
///         Every existing segment of a path is resolved to its final target
///         (<c>FileSystemInfo.ResolveLinkTarget</c>, followed through chains and through the parents of a
///         target), and on Windows the result is expanded to its long, stored spelling (8.3 short names). The
///         comparison follows <see cref="PackageFolderTrust.PathComparison"/>. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PathIdentity
{
    /// <summary>
    ///     The largest number of links that one resolution follows, which stops a cycle of links.
    /// </summary>
    private const int MaxLinks = 40;

    /// <summary>
    ///     Gets the canonical form of a path: the full path with every link resolved and
    ///     the long spelling of every segment (Windows).
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The canonical full path without a trailing separator, or null when it cannot be established.</returns>
    public static string? Canonicalize(string path)
    {
        try
        {
            return Resolve(Trim(Path.GetFullPath(path)), 0);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Checks whether two paths name the same folder.
    /// </summary>
    /// <param name="a">The first path.</param>
    /// <param name="b">The second path.</param>
    /// <returns>True when their canonical forms are equal; false when they differ or one cannot be established.</returns>
    public static bool Same(string a, string b) =>
        Canonicalize(a) is { } first && Canonicalize(b) is { } second && string.Equals(first, second, PackageFolderTrust.PathComparison);

    /// <summary>
    ///     Checks whether a path is the boundary or lies below it by physical identity, not by its text.
    /// </summary>
    /// <param name="path">The full path.</param>
    /// <param name="boundary">The full path of the boundary.</param>
    /// <returns>
    ///     True when the path is inside: the resolved path must lie below the resolved boundary.
    /// </returns>
    public static bool IsContained(string path, string boundary)
    {
        if (!IsBelow(Trim(Path.GetFullPath(path)), Trim(Path.GetFullPath(boundary))))
        {
            return false;
        }

        return Canonicalize(path) is { } resolved && Canonicalize(boundary) is { } root && IsBelow(resolved, root);
    }

    /// <summary>
    ///     Checks whether a path is the boundary or lies below it, as text.
    /// </summary>
    /// <param name="path">The full path without a trailing separator.</param>
    /// <param name="boundary">The full path of the boundary without a trailing separator.</param>
    /// <returns>True when the path is inside.</returns>
    internal static bool IsBelow(string path, string boundary) =>
        string.Equals(path, boundary, PackageFolderTrust.PathComparison) ||
        path.StartsWith(
            boundary.EndsWith(Path.DirectorySeparatorChar) ? boundary : boundary + Path.DirectorySeparatorChar,
            PackageFolderTrust.PathComparison);

    /// <summary>
    ///     Removes a trailing separator, except of a root.
    /// </summary>
    /// <param name="full">The full path.</param>
    /// <returns>The path without a trailing separator.</returns>
    private static string Trim(string full) =>
        full.Length > (Path.GetPathRoot(full)?.Length ?? 0)
            ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : full;

    /// <summary>
    ///     Resolves the links of a full path, segment by segment.
    /// </summary>
    /// <param name="full">The full path without a trailing separator.</param>
    /// <param name="links">The number of links followed so far.</param>
    /// <returns>The resolved path, or null when a link cannot be resolved or there are too many.</returns>
    private static string? Resolve(string full, int links)
    {
        var root = Path.GetPathRoot(full) ?? string.Empty;
        var current = root;
        var segments = full.Substring(root.Length).Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < segments.Length; i++)
        {
            var next = Path.Join(current, segments[i]);
            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (info.LinkTarget == null)
            {
                if (!info.Exists)
                {
                    // Nothing below a missing segment can be a link
                    return Trim(Path.Join(new[] { LongName(current) }.Concat(segments.Skip(i)).ToArray()));
                }

                current = next;
                continue;
            }

            if (links >= MaxLinks || info.ResolveLinkTarget(true) is not { } target)
            {
                return null;
            }

            // The target can itself lie below links, and the rest of the path goes on from the real folder
            if (Resolve(Trim(Path.GetFullPath(target.FullName)), links + 1) is not { } resolved)
            {
                return null;
            }

            current = resolved;
        }

        return LongName(current);
    }

    /// <summary>
    ///     Gives the stored (long) spelling of an existing path on Windows, which turns an 8.3 short name into the long
    ///     one.
    /// </summary>
    /// <param name="path">The full path.</param>
    /// <returns>The long path; the path itself elsewhere, when it does not exist or when the call fails.</returns>
    private static string LongName(string path)
    {
        // Only a Windows path can hold a short name, and a short name always holds a tilde
        if (path.Length == 0 || path.IndexOf('~') < 0 || !NativeMethods.TryGetLongPath(path, out var longPath))
        {
            return path;
        }

        return Trim(longPath);
    }
}
