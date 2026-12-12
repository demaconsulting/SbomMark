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

using System.Text.Json;
using System.Xml;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The metadata of one restored package, read from its folder.
/// </summary>
/// <param name="Directory">The package folder (<c>{packages}/{id}/{version}</c>).</param>
/// <param name="Nuspec">The parsed nuspec of the package, or null when it is missing or malformed.</param>
/// <param name="Source">The feed that the package came from (the <c>.nupkg.metadata</c> source), or null.</param>
internal sealed record PackageMetadata(string Directory, NuspecInfo? Nuspec, string? Source)
{
    /// <summary>
    ///     The package folder as a path below the trusted package cache folder.
    /// </summary>
    private readonly PackageFolder? _folder;

    /// <summary>
    ///     Gets the package folder as a path below the trusted package cache folder. Every later read of a file of the
    ///     package goes through the cache folder, so that the boundary is the cache and not a path that came from the
    ///     untrusted assets file. Defaults to the package folder as a root of its own.
    /// </summary>
    public PackageFolder Folder
    {
        get => _folder ?? PackageFolder.Of(Directory);
        init => _folder = value;
    }

    /// <summary>
    ///     Gets whether the package came from nuget.org: the source is an https address whose host is exactly
    ///     <c>api.nuget.org</c> or <c>www.nuget.org</c>, so mirrors and lookalike hosts are not.
    /// </summary>
    public bool IsNuGetOrg =>
        Uri.TryCreate(Source, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        (string.Equals(uri.Host, "api.nuget.org", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(uri.Host, "www.nuget.org", StringComparison.OrdinalIgnoreCase));
}

/// <summary>
///     Reads the metadata of restored packages from the local package folders and derives the distribution URL and
///     the file name (decisions D11 and D27). Never uses the network.
/// </summary>
/// <remarks>
///     Stateless and thread-safe. A package that is not in any of the folders resolves to null.
/// </remarks>
internal static class PackageMetadataResolver
{
    /// <summary>
    ///     Resolves the metadata of a package library.
    /// </summary>
    /// <param name="packageFolders">The package folders named in the assets file.</param>
    /// <param name="library">The package library.</param>
    /// <param name="report">The report of the run that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The metadata, or null when no package folder holds the package.</returns>
    public static PackageMetadata? Resolve(IReadOnlyList<string> packageFolders, AssetsLibrary library, FileAccessReport? report = null)
    {
        var relative = library.Path ?? (library.Name.ToLowerInvariant() + "/" + library.Version.ToLowerInvariant());
        foreach (var folder in packageFolders)
        {
            // The package path comes from the untrusted assets file: it must stay inside the package folder
            var directory = ConfinedPath(folder, relative);
            if (directory == null || !ConfinedFiles.DirectoryExists(folder, relative, report))
            {
                continue;
            }

            var location = new PackageFolder(folder, System.IO.Path.GetRelativePath(System.IO.Path.GetFullPath(folder), directory));
            return new PackageMetadata(directory, ReadNuspec(location, library.Name, report), ReadSource(location, report))
            {
                Folder = location,
            };
        }

        return null;
    }

    /// <summary>
    ///     Gets the distribution URL of a nuget.org package.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The normalized version.</param>
    /// <returns>The flat-container URL of the package file.</returns>
    public static string DistributionUrl(string id, string version)
    {
        var lowerId = id.ToLowerInvariant();
        var lowerVersion = version.ToLowerInvariant();
        return $"https://api.nuget.org/v3-flatcontainer/{lowerId}/{lowerVersion}/{lowerId}.{lowerVersion}.nupkg";
    }

    /// <summary>
    ///     Gets the file name of a package.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The normalized version.</param>
    /// <returns><c>{lower id}.{lower version}.nupkg</c>.</returns>
    public static string PackageFileName(string id, string version) =>
        id.ToLowerInvariant() + "." + version.ToLowerInvariant() + ".nupkg";

    /// <summary>
    ///     Combines a root folder with a relative path that comes from untrusted data (decision D12): the path may
    ///     not be rooted, may not contain control characters, and after normalization must lie strictly inside the
    ///     root.
    /// </summary>
    /// <param name="root">The root folder.</param>
    /// <param name="relativePath">The relative path with <c>/</c> or <c>\</c> separators.</param>
    /// <returns>The full path, or null when the path escapes the root.</returns>
    internal static string? ConfinedPath(string root, string relativePath)
    {
        if (relativePath.Length == 0 || relativePath.Any(c => c < ' ') || relativePath[0] is '/' or '\\' ||
            (relativePath.Length >= 2 && relativePath[1] == ':') || System.IO.Path.IsPathRooted(relativePath))
        {
            return null;
        }

        // Path.Join is safe here: a rooted relative path was rejected above, so nothing can replace the root
        var separator = System.IO.Path.DirectorySeparatorChar;
        var fullRoot = System.IO.Path.GetFullPath(root).TrimEnd(separator) + separator;
        var full = System.IO.Path.GetFullPath(System.IO.Path.Join(fullRoot, relativePath.Replace('\\', '/').Replace('/', separator)));
        return full.StartsWith(fullRoot, PackageFolderTrust.PathComparison) && full.Length > fullRoot.Length ? full : null;
    }

    /// <summary>
    ///     Reads the text of a file of the package folder.
    /// </summary>
    /// <param name="directory">The package folder below its trusted package cache folder.</param>
    /// <param name="relativePath">The package-relative path.</param>
    /// <param name="report">The report of the run that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The text with LF line endings, or null when the file is missing or outside the folder.</returns>
    public static string? ReadFileText(PackageFolder directory, string relativePath, FileAccessReport? report = null)
    {
        return ConfinedFiles.ReadFile(directory, relativePath, PayloadReader.ReadText, report);
    }

    /// <summary>
    ///     Reads the upstream NOTICE file of a package folder (decision D25).
    /// </summary>
    /// <param name="directory">The package folder below its trusted package cache folder.</param>
    /// <param name="report">The report of the run that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The text of the first file at the folder root whose name starts with <c>NOTICE</c>, or null.</returns>
    public static string? ReadNoticeText(PackageFolder directory, FileAccessReport? report = null)
    {
        var notice = ConfinedFiles.ListFiles(directory, report)
            .FirstOrDefault(name => name.StartsWith("NOTICE", StringComparison.OrdinalIgnoreCase));
        if (notice == null)
        {
            return null;
        }

        var text = ConfinedFiles.ReadFile(directory, notice, PayloadReader.ReadText, report)?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>
    ///     Reads the nuspec of a package folder.
    /// </summary>
    /// <param name="directory">The package folder below its trusted package cache folder.</param>
    /// <param name="id">The package id.</param>
    /// <param name="report">The report of the run that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The nuspec, or null when it is missing or malformed.</returns>
    private static NuspecInfo? ReadNuspec(PackageFolder directory, string id, FileAccessReport? report)
    {
        try
        {
            var nuspec = ConfinedFiles.ReadFile(directory, id.ToLowerInvariant() + ".nuspec", NuspecInfo.Parse, report);
            if (nuspec != null)
            {
                return nuspec;
            }

            var fallback = ConfinedFiles.ListFiles(directory, report)
                .FirstOrDefault(name => name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
            return fallback == null ? null : ConfinedFiles.ReadFile(directory, fallback, NuspecInfo.Parse, report);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Reads the source feed from <c>.nupkg.metadata</c>.
    /// </summary>
    /// <param name="directory">The package folder below its trusted package cache folder.</param>
    /// <param name="report">The report of the run that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The source, or null when the file is missing or has none.</returns>
    private static string? ReadSource(PackageFolder directory, FileAccessReport? report)
    {
        try
        {
            return ConfinedFiles.ReadFile(directory, ".nupkg.metadata", stream =>
            {
                // Bounded like every other file of the package folder; a larger file is treated as having no source
                var bytes = BoundedReader.ReadBytes(stream, PayloadReader.MaxTextBytes);
                if (bytes == null)
                {
                    return string.Empty;
                }

                using var document = JsonDocument.Parse(bytes);
                return document.RootElement.TryGetProperty("source", out var source) && source.ValueKind == JsonValueKind.String
                    ? source.GetString() ?? string.Empty
                    : string.Empty;
            }, report) is { Length: > 0 } text ? text : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
