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

using System.Xml;
using System.Xml.Linq;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Finds the folder that holds the packages that a <c>packages.config</c> file lists, and decides whether it may be
///     read (decision D35).
/// </summary>
/// <remarks>
///     <para>
///         The order is: the folder that the caller names (trusted because it is named); the <c>repositoryPath</c> of the
///         nearest <c>nuget.config</c> at or above the file; the <c>packages</c> folder of the nearest folder that holds a
///         solution (<c>*.sln</c> or <c>*.slnx</c>); the <c>packages</c> folder beside the file; and the <c>packages</c>
///         folder beside its folder. The first candidate that exists wins, and the choice is reported (SBM3040).
///     </para>
///     <para>
///         A candidate that was not named is trusted only inside the repository of the file: the nearest ancestor that
///         holds a <c>.git</c> entry, else the nearest ancestor that holds a solution, else the parent of the folder of the
///         file. A <c>nuget.config</c> is read only from the folders of the file up to that boundary, and only for its
///         <c>repositoryPath</c> value, as data: a candidate outside the boundary is refused with SBM3021 and the search
///         goes on. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PackagesFolderLocator
{
    /// <summary>
    ///     The largest <c>nuget.config</c> that is read, in bytes.
    /// </summary>
    private const long MaxConfigBytes = 1024 * 1024;

    /// <summary>
    ///     Finds the folder of the packages of a file.
    /// </summary>
    /// <param name="packagesConfig">The path of the <c>packages.config</c> file.</param>
    /// <param name="named">The folder that the caller names, or null to find it.</param>
    /// <param name="diagnostics">Receives SBM3021 for a candidate outside the repository, SBM3036 for a named folder that does not exist and SBM3040 for the folder that is used.</param>
    /// <returns>The full path of the folder, or null when there is none.</returns>
    public static string? Locate(string packagesConfig, string? named, DiagnosticList diagnostics)
    {
        if (GenerationEngine.Clean(named) is { } explicitFolder)
        {
            var full = Path.GetFullPath(explicitFolder);
            if (Directory.Exists(full))
            {
                diagnostics.Add("SBM3040", full + " (named)");
                return full;
            }

            diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, explicitFolder + " (the packages folder does not exist)");
            return null;
        }

        var file = Path.GetFullPath(packagesConfig);
        var folder = Path.GetDirectoryName(file) ?? Path.GetPathRoot(file) ?? file;
        var boundary = Boundary(folder);
        var candidates = new List<(string? Path, string How)>
        {
            (RepositoryPath(folder, boundary), "the repositoryPath of nuget.config"),
            (Join(AncestorWith(folder, boundary, IsSolutionFolder), "packages"), "the packages folder of the solution"),
            (Join(folder, "packages"), "the packages folder beside the file"),
            (Join(Path.GetDirectoryName(folder), "packages"), "the packages folder beside its folder"),
        };
        foreach (var (candidate, how) in candidates.Where(c => c.Path != null))
        {
            // Physical containment: a link or junction below the repository that leads out of it is refused as well
            if (!PathIdentity.IsContained(candidate!, boundary))
            {
                diagnostics.Add("SBM3021", candidate + " (outside the repository of " + packagesConfig + ")");
                continue;
            }

            if (Directory.Exists(candidate))
            {
                diagnostics.Add("SBM3040", candidate + " (" + how + ")");
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    ///     Gets the repository boundary of a folder.
    /// </summary>
    /// <param name="folder">The full path of the folder of the file.</param>
    /// <returns>The nearest ancestor with a <c>.git</c> entry, else the nearest with a solution, else the parent of the folder (or the folder at a root).</returns>
    internal static string Boundary(string folder) =>
        AncestorWith(folder, null, d => Directory.Exists(Path.Join(d, ".git")) || File.Exists(Path.Join(d, ".git"))) ??
        AncestorWith(folder, null, IsSolutionFolder) ??
        Path.GetDirectoryName(folder) ?? folder;

    /// <summary>
    ///     Checks whether a path is the boundary or lies below it.
    /// </summary>
    /// <param name="path">The full path.</param>
    /// <param name="boundary">The full path of the boundary.</param>
    /// <returns>True when the path is inside.</returns>
    internal static bool IsInside(string path, string boundary)
    {
        var root = boundary.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var candidate = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(candidate, root, PackageFolderTrust.PathComparison) ||
               candidate.StartsWith(root + Path.DirectorySeparatorChar, PackageFolderTrust.PathComparison);
    }

    /// <summary>
    ///     Finds the nearest folder, starting at a folder and going up, that a test accepts.
    /// </summary>
    /// <param name="start">The folder to start at.</param>
    /// <param name="limit">The highest folder that is looked at (inclusive), or null for the root of the drive.</param>
    /// <param name="accept">The test of a folder.</param>
    /// <returns>The folder, or null.</returns>
    private static string? AncestorWith(string start, string? limit, Func<string, bool> accept)
    {
        for (var current = start; current != null; current = Path.GetDirectoryName(current))
        {
            if (limit != null && !IsInside(current, limit))
            {
                return null;
            }

            if (accept(current))
            {
                return current;
            }
        }

        return null;
    }

    /// <summary>
    ///     Checks whether a folder holds a solution file.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>True when it holds a <c>*.sln</c> or <c>*.slnx</c> file.</returns>
    private static bool IsSolutionFolder(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder, "*.sln").Any() || Directory.EnumerateFiles(folder, "*.slnx").Any();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Combines an optional folder with a name.
    /// </summary>
    /// <param name="folder">The folder, or null.</param>
    /// <param name="name">The name.</param>
    /// <returns>The path, or null when there is no folder.</returns>
    private static string? Join(string? folder, string name) => folder == null ? null : Path.Join(folder, name);

    /// <summary>
    ///     Reads the <c>repositoryPath</c> of the nearest <c>nuget.config</c> that sets it.
    /// </summary>
    /// <param name="folder">The folder of the <c>packages.config</c> file.</param>
    /// <param name="boundary">The repository boundary: no folder above it is looked at.</param>
    /// <returns>The full path that the value names, or null when no configuration sets one that can be used.</returns>
    private static string? RepositoryPath(string folder, string boundary)
    {
        for (var current = folder; current != null && IsInside(current, boundary); current = Path.GetDirectoryName(current))
        {
            foreach (var config in ConfigFiles(current))
            {
                if (ReadRepositoryPath(config) is not { } value)
                {
                    continue;
                }

                return ResolveRepositoryValue(current, value);
            }
        }

        return null;
    }

    /// <summary>
    ///     Resolves the value of <c>repositoryPath</c> to a full path.
    /// </summary>
    /// <param name="folder">The folder of the <c>nuget.config</c> file that sets the value, which a relative value is based on.</param>
    /// <param name="value">The value.</param>
    /// <returns>The full path, or null when the value is cleared, uses macros or environment variables, or is not a path.</returns>
    private static string? ResolveRepositoryValue(string folder, string value)
    {
        // Macros and environment variables are not expanded: such a value is not used
        if (value.Length == 0 || value.IndexOfAny(['$', '%', '~']) >= 0)
        {
            return null;
        }

        try
        {
            return Path.IsPathRooted(value) ? Path.GetFullPath(value) : Path.GetFullPath(Path.Join(folder, value));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Lists the <c>nuget.config</c> files of a folder; the name is matched without regard to case.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The paths in ordinal order.</returns>
    private static List<string> ConfigFiles(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder)
                .Where(path => string.Equals(Path.GetFileName(path), "nuget.config", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    ///     Reads the value of <c>repositoryPath</c> from a <c>nuget.config</c> file.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The value (empty when the key is cleared), or null when the file does not set it or cannot be read.</returns>
    private static string? ReadRepositoryPath(string path)
    {
        try
        {
            // The limit is enforced on the opened stream: a file that grows after a size check cannot defeat it
            byte[]? bytes;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                bytes = BoundedReader.ReadBytes(stream, MaxConfigBytes);
            }

            if (bytes == null)
            {
                return null;
            }

            using var reader = XmlReader.Create(new MemoryStream(bytes, false), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var document = XDocument.Load(reader);
            var setting = document.Root?.Elements().Where(e => e.Name.LocalName == "config")
                .SelectMany(e => e.Elements())
                .LastOrDefault(e => e.Name.LocalName == "add" &&
                                    string.Equals((string?)e.Attribute("key"), "repositoryPath", StringComparison.OrdinalIgnoreCase));
            return setting == null ? null : ((string?)setting.Attribute("value"))?.Trim() ?? string.Empty;
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
