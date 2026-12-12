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
///     Decides which of the package folders that an assets file names may be read (the trust boundary of the package
///     roots).
/// </summary>
/// <remarks>
///     <para>
///         The <c>packageFolders</c> of <c>project.assets.json</c> are data from the restore output, which a crafted or
///         tampered file can point at any local folder; every file read below such a root would then be attributed to a
///         package. Only a folder that the NuGet configuration of the build supplies is trusted: the folders that the
///         caller passes (MSBuild gives <c>NuGetPackageFolders</c>, which holds the global packages folder and the
///         configured fallback folders), the <c>NUGET_PACKAGES</c> environment variable, and the default global packages
///         folder of the user (<c>~/.nuget/packages</c>). A folder of the assets file is used only when it is the same
///         folder of the user (<c>~/.nuget/packages</c>). A folder of the assets file is used only when it is the same
///         folder as a trusted one (compared by its physical identity: a link, a junction, a short name or an alias
///         such as <c>/var</c> and <c>/private/var</c> is the same folder as its target; <c>netstandard2.0</c> cannot
///         resolve links and compares the full path with the long spelling), unless the caller opts in to trust the
///         assets file (SBM3021 otherwise).
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PackageFolderTrust
{
    /// <summary>
    ///     Gets the comparison of two folder paths: letter case is ignored only on Windows, whose file systems are
    ///     case-insensitive; elsewhere (Linux, and macOS where a volume can be case-sensitive) two paths that differ
    ///     only by case are different folders, so the check can refuse a folder but never trusts another one.
    /// </summary>
    internal static StringComparison PathComparison { get; } =
        System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows)
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

    /// <summary>
    ///     Gets the comparer that matches <see cref="PathComparison"/>.
    /// </summary>
    internal static StringComparer PathComparer { get; } =
        PathComparison == StringComparison.OrdinalIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>
    ///     Gets the trusted package folders of a run.
    /// </summary>
    /// <param name="configured">The folders that the caller passes from the NuGet configuration of the build.</param>
    /// <returns>The distinct full paths, without a trailing separator, in order of first appearance.</returns>
    public static IReadOnlyList<string> TrustedFolders(IEnumerable<string> configured)
    {
        var folders = new List<string>();
        var candidates = new List<string?>(configured) { Environment.GetEnvironmentVariable("NUGET_PACKAGES"), DefaultGlobalFolder() };
        // The query is lazy: a folder is added before the next candidate is tested, so duplicates are left out
        foreach (var folder in candidates
                     .Select(Normalize)
                     .OfType<string>()
                     .Where(folder => !folders.Exists(f => string.Equals(f, folder, PathComparison))))
        {
            folders.Add(folder);
        }

        return folders;
    }

    /// <summary>
    ///     Selects the folders of an assets file that may be read.
    /// </summary>
    /// <param name="assetsFolders">The <c>packageFolders</c> of the assets file.</param>
    /// <param name="trusted">The trusted folders from <see cref="TrustedFolders"/>.</param>
    /// <param name="trustAssets">Whether the caller trusts the folders of the assets file.</param>
    /// <param name="reported">The folders already reported in this run, so that each is reported once.</param>
    /// <param name="diagnostics">The diagnostics that receive SBM3021 for a folder that is refused.</param>
    /// <returns>The folders to read, in the order of the assets file; an untrusted folder is left out.</returns>
    public static List<string> Select(
        IEnumerable<string> assetsFolders,
        IReadOnlyList<string> trusted,
        bool trustAssets,
        HashSet<string> reported,
        DiagnosticList diagnostics)
    {
        var result = new List<string>();
        foreach (var folder in assetsFolders)
        {
            var normalized = Normalize(folder);
            if (normalized == null)
            {
                // A value that is not a usable path is never read, and is reported like any other untrusted folder
                if (!string.IsNullOrWhiteSpace(folder) && reported.Add(folder))
                {
                    diagnostics.Add("SBM3021", folder);
                }

                continue;
            }

            var match = trusted.FirstOrDefault(t => string.Equals(t, normalized, PathComparison));
            if (match != null)
            {
                // The path that the run reads is the one of the trusted configuration, not the one of the file
                result.Add(match);
            }
            else if (trustAssets)
            {
                result.Add(normalized);
            }
            else if (reported.Add(normalized))
            {
                diagnostics.Add("SBM3021", folder);
            }
        }

        return result;
    }

    /// <summary>
    ///     Gets the default global packages folder of the user.
    /// </summary>
    /// <returns>The <c>.nuget/packages</c> folder of the user profile, or null when there is no profile folder.</returns>
    private static string? DefaultGlobalFolder() =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is { Length: > 0 } profile
            ? Path.Join(profile, ".nuget", "packages")
            : null;

    /// <summary>
    ///     Normalizes a folder to its canonical full path without a trailing separator (see <see cref="PathIdentity"/>).
    /// </summary>
    /// <param name="folder">The folder, or null.</param>
    /// <returns>The canonical full path, or null when the folder is empty or not a valid path.</returns>
    private static string? Normalize(string? folder)
    {
        if (folder is null || folder.Trim().Length == 0)
        {
            return null;
        }

        try
        {
            var full = Path.GetFullPath(folder.Trim());
            var root = Path.GetPathRoot(full) ?? string.Empty;
            var lexical = full.Length > root.Length ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : full;

            // The physical identity, so that an alias of a folder (a link, a junction, a short name, /var and
            // /private/var) is the same folder as the folder itself; a path whose identity cannot be established is
            // compared as text, which can refuse a folder but never trusts another one
            return PathIdentity.Canonicalize(lexical) ?? lexical;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}
