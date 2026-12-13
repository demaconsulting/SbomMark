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

using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The standard detector <c>nuspec</c> (decision D34): the dependencies that the nuspec of the package declares,
///     for a package that has no restore evidence (a package that was packed by hand).
/// </summary>
/// <remarks>
///     <para>
///         Each declared package id, once, becomes a direct dependency of the subject. A version range is resolved to
///         the lowest version that the trusted package folders hold and that the range allows (NuGet resolves a range
///         to its lowest applicable version), so that the package folder, its metadata and the SBOM that it carries
///         (decision D32) can be found. A dependency that no trusted folder holds is reported (SBM3003) and stays the
///         component without a version that the engine adds for a declared dependency that nothing satisfies.
///     </para>
///     <para>
///         A nuspec lists what its author declared, not what the package holds, so the dependencies that this detector
///         finds have unknown completeness, and one information diagnostic (SBM3035) says that the dependencies come
///         from the nuspec alone. A package that an assets file already lists is left to the restore graph. Only the
///         trusted package folders are read, through the confined reads (decision D12). Stateless.
///     </para>
/// </remarks>
internal sealed class NuspecDetector : IDetector
{
    /// <summary>
    ///     The separator of the package-relative paths that the assets file and the package cache use.
    /// </summary>
    private const char Slash = '/';

    /// <inheritdoc />
    public string Name => GenerationProperties.NuspecDetector;

    /// <inheritdoc />
    public void Detect(DetectionState state)
    {
        var nuspec = state.Nuspec ?? throw new InvalidOperationException("The detector reads the nuspec of the subject.");
        var folders = PackageFolderTrust.TrustedFolders(state.Options.PackageFolders);
        foreach (var dependency in nuspec.Dependencies)
        {
            // The restore graph knows the package with an exact version
            if (state.Nodes.Values.Any(n => !n.IsProject && string.Equals(n.Id, dependency.Id, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            AddDeclaredDependency(state, folders, dependency);
        }

        if (state.FirstAssets == null && !state.Ran.Contains(GenerationProperties.PackagesConfigDetector))
        {
            state.Diagnostics.Add("SBM3035", nuspec.Id);
        }
    }

    /// <summary>
    ///     Adds a declared dependency as a direct dependency, or reports it when no trusted folder holds an applicable
    ///     version.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="folders">The trusted package folders, in order.</param>
    /// <param name="dependency">The declared dependency.</param>
    private void AddDeclaredDependency(DetectionState state, IReadOnlyList<string> folders, NuspecDependency dependency)
    {
        var lowest = LowestPresent(folders, dependency.Id, dependency.Range, state.Access);
        var metadata = lowest == null ? null : ReadMetadata(state, dependency.Id, lowest.Value);
        if (lowest == null || metadata == null)
        {
            state.Diagnostics.Add(
                "SBM3003",
                dependency.Id + (dependency.Range?.Trim() is { Length: > 0 } range ? " " + range : string.Empty));
            return;
        }

        var version = NuGetVersion.Normalize(lowest.Value.Directory);
        var id = metadata.Nuspec is { Id.Length: > 0 } declared && string.Equals(declared.Id, dependency.Id, StringComparison.OrdinalIgnoreCase)
            ? declared.Id
            : dependency.Id;
        var key = id.ToLowerInvariant() + "/" + version.ToLowerInvariant();
        if (!state.Nodes.TryGetValue(key, out var node))
        {
            node = new DependencyNode
            {
                Key = key,
                Id = id,
                Version = version,
                Library = new AssetsLibrary(
                    id,
                    lowest.Value.Directory,
                    false,
                    ReadPackageHash(state, metadata, id, lowest.Value.Directory),
                    FolderPath(id, lowest.Value.Directory),
                    []),
                Metadata = metadata,
                DependencyCompleteness = Completeness.Unknown,
            };
            state.Nodes[key] = node;
        }

        node.Direct = true;
        node.Detectors.Add(Name);
    }

    /// <summary>
    ///     Finds the lowest version of a package that the package folders hold and the range allows.
    /// </summary>
    /// <param name="folders">The trusted package folders, in order.</param>
    /// <param name="id">The package id.</param>
    /// <param name="range">The version range text, or null for any version.</param>
    /// <param name="access">The report of the run that records a folder read with reduced guarantees.</param>
    /// <returns>The folder and the name of the version folder, or null when no folder holds an applicable version.</returns>
    /// <remarks>
    ///     The version folders of a package folder are named by the normalized, lowercase version. When two folders hold
    ///     the same version the first folder wins. An id that is not a NuGet package id (it holds a character other than
    ///     a letter, a digit, <c>.</c>, <c>_</c> or <c>-</c>) is never looked up, because it would name a path.
    /// </remarks>
    internal static (string Folder, string Directory)? LowestPresent(
        IReadOnlyList<string> folders,
        string id,
        string? range,
        FileAccessReport? access = null)
    {
        if (id.Length == 0 || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
        {
            return null;
        }

        (string Folder, string Directory)? best = null;
        NuGetVersion? bestVersion = null;
        foreach (var folder in folders)
        {
            foreach (var (directory, version) in ConfinedFiles.ListDirectories(folder, id.ToLowerInvariant(), access)
                         .Select(name => (Directory: name, Version: NuGetVersion.TryParse(name, out var parsed) ? parsed : null))
                         .Where(candidate => candidate.Version != null && NuGetVersion.Satisfies(range, candidate.Version))
                         .Select(candidate => (candidate.Directory, Version: candidate.Version!)))
            {
                if (bestVersion == null || version.CompareTo(bestVersion) < 0)
                {
                    best = (folder, directory);
                    bestVersion = version;
                }
            }
        }

        return best;
    }

    /// <summary>
    ///     Gets the path of a version folder below the package cache folder.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="directory">The name of the version folder.</param>
    /// <returns>The lowercase id and the version folder, separated by a slash.</returns>
    private static string FolderPath(string id, string directory) => id.ToLowerInvariant() + Slash + directory;

    /// <summary>
    ///     Reads the metadata of a package folder that was found.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="id">The package id.</param>
    /// <param name="location">The trusted folder and the name of the version folder.</param>
    /// <returns>The metadata, or null when the folder cannot be read.</returns>
    private static PackageMetadata? ReadMetadata(DetectionState state, string id, (string Folder, string Directory) location) =>
        PackageMetadataResolver.Resolve(
            [location.Folder],
            new AssetsLibrary(id, location.Directory, false, null, FolderPath(id, location.Directory), []),
            state.Access);

    /// <summary>
    ///     Reads the hash that NuGet keeps next to an extracted package.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="metadata">The metadata of the package folder.</param>
    /// <param name="id">The package id.</param>
    /// <param name="directory">The name of the version folder.</param>
    /// <returns>The base64 SHA-512 of the package file, or null when there is none.</returns>
    private static string? ReadPackageHash(DetectionState state, PackageMetadata metadata, string id, string directory) =>
        PackageMetadataResolver.ReadFileText(metadata.Folder, id.ToLowerInvariant() + "." + directory + ".nupkg.sha512", state.Access)?.Trim() is { Length: > 0 } text
            ? text
            : null;
}
