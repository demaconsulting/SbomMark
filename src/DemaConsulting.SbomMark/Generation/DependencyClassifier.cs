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

using System.Security.Cryptography;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     What a project reference of the packaged project becomes in the SBOM (decision D28).
/// </summary>
internal enum ProjectRole
{
    /// <summary>The node is a package, not a project.</summary>
    None,

    /// <summary>A packable project that NuGet turns into a package dependency.</summary>
    Packable,

    /// <summary>A bundled project that is published as a package in the same release (its real identity).</summary>
    BundledPublished,

    /// <summary>A bundled project that is internal and never published (a first-party component).</summary>
    BundledInternal,

    /// <summary>A project that no payload file belongs to; it is not listed.</summary>
    Unlisted,
}

/// <summary>
///     A package or project of the restore graph, with the classification that the evidence gives it.
/// </summary>
/// <remarks>
///     Created by the generation engine from the assets files and completed by
///     <see cref="DependencyClassifier"/>. Mutable while the run builds it; never shared between runs.
/// </remarks>
internal sealed class DependencyNode
{
    /// <summary>
    ///     Gets or sets the node key: the lowercase id and normalized version.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the package id or project name.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the normalized version.
    /// </summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the library of the assets file.
    /// </summary>
    public AssetsLibrary Library { get; set; } = null!;

    /// <summary>
    ///     Gets whether the node is a project reference.
    /// </summary>
    public bool IsProject => Library.IsProject;

    /// <summary>
    ///     Gets or sets whether the library has content files that are compiled into the consumer.
    /// </summary>
    public bool CompilesContent { get; set; }

    /// <summary>
    ///     Gets the assembly file names of a project reference.
    /// </summary>
    public SortedSet<string> AssemblyNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Gets the target frameworks of the bindings that use the node.
    /// </summary>
    public SortedSet<string> Frameworks { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Gets the names of the detectors that found the node.
    /// </summary>
    public SortedSet<string> Detectors { get; } = new(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the keys of the nodes that this node depends on.
    /// </summary>
    public SortedSet<string> Children { get; } = new(StringComparer.Ordinal);

    /// <summary>
    ///     Gets or sets whether the packaged project references the node directly.
    /// </summary>
    public bool Direct { get; set; }

    /// <summary>
    ///     Gets or sets the completeness of the dependencies of the node that the evidence that found it supports, or
    ///     null for complete (a restore graph lists every dependency of a package).
    /// </summary>
    public Completeness? DependencyCompleteness { get; set; }

    /// <summary>
    ///     Gets or sets the metadata from the package folder, or null for a project or a missing package.
    /// </summary>
    public PackageMetadata? Metadata { get; set; }

    /// <summary>
    ///     Gets or sets the role of a project reference.
    /// </summary>
    public ProjectRole Role { get; set; }

    /// <summary>
    ///     Gets or sets the scope that the evidence gives the node.
    /// </summary>
    public DependencyScope Scope { get; set; } = DependencyScope.Runtime;

    /// <summary>
    ///     Gets or sets whether the node is compiled into the payload as source (decision D6).
    /// </summary>
    public bool Embedded { get; set; }

    /// <summary>
    ///     Gets the payload files that belong to the node.
    /// </summary>
    public List<string> Files { get; } = [];

    /// <summary>
    ///     Gets or sets whether the node is recorded in the SBOM.
    /// </summary>
    public bool Included { get; set; } = true;
}

/// <summary>
///     Classifies every dependency of the packaged project from evidence (decision D6) and attributes the payload
///     files to the dependencies that contain them.
/// </summary>
/// <remarks>
///     The evidence order is: a package that the nuspec declares flows to consumers (runtime); a package with a file
///     that is byte-identical to a payload file is bundled (runtime, and the payload file moves to it); a package
///     with content files that are compiled in is embedded source (runtime); every other package is build-only
///     (build scope when it brings build or analyzer assets, otherwise development scope). Project references are
///     classified by decision D28. Stateless and thread-safe.
/// </remarks>
internal static class DependencyClassifier
{
    /// <summary>
    ///     Classifies the nodes.
    /// </summary>
    /// <param name="nodes">The nodes by key; their scope, role, files and inclusion are set.</param>
    /// <param name="payload">The payload of the package.</param>
    /// <param name="declaredIds">The package ids that the nuspec declares as dependencies.</param>
    /// <param name="publishedProjects">The package ids published in the same release.</param>
    /// <param name="includeBuildDependencies">True to record build-only packages.</param>
    /// <param name="diagnostics">The diagnostics that receive SBM3013.</param>
    /// <param name="keepBuildOnly">
    ///     A predicate for the build-only packages that stay in the SBOM although <paramref name="includeBuildDependencies"/>
    ///     is false (the packages that a decoration names), or null for none.
    /// </param>
    /// <param name="access">The report of the run that records a folder read with reduced guarantees, or null.</param>
    public static void Classify(
        SortedDictionary<string, DependencyNode> nodes,
        PayloadContent payload,
        ISet<string> declaredIds,
        ISet<string> publishedProjects,
        bool includeBuildDependencies,
        DiagnosticList diagnostics,
        Func<DependencyNode, bool>? keepBuildOnly = null,
        FileAccessReport? access = null)
    {
        var declared = DeclaredReach(nodes, declaredIds);
        ClaimPayloadFiles(nodes, payload, access);

        var excluded = new List<string>();
        foreach (var node in nodes.Values)
        {
            if (node.IsProject)
            {
                node.Role = RoleOf(node, declaredIds, publishedProjects);
                node.Included = node.Role != ProjectRole.Unlisted;
                continue;
            }

            node.Embedded = node.CompilesContent;
            if (declared.Contains(node.Key) || node.Files.Count > 0 || node.Embedded)
            {
                node.Scope = DependencyScope.Runtime;
            }
            else
            {
                node.Scope = IsBuildTool(node) ? DependencyScope.Build : DependencyScope.Development;

                // A package that a decoration names stays in the SBOM, so that the decoration can reclassify it
                node.Included = includeBuildDependencies || keepBuildOnly?.Invoke(node) == true;
                if (!node.Included)
                {
                    excluded.Add(node.Id);
                }
            }
        }

        foreach (var id in excluded.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(i => i, StringComparer.OrdinalIgnoreCase))
        {
            diagnostics.Add("SBM3013", id);
        }
    }

    /// <summary>
    ///     Decides what a project reference becomes (decision D28).
    /// </summary>
    /// <param name="node">The project node, whose payload files have been claimed.</param>
    /// <param name="declaredIds">The package ids that the nuspec declares.</param>
    /// <param name="publishedProjects">The package ids published in the same release.</param>
    /// <returns>The role.</returns>
    private static ProjectRole RoleOf(DependencyNode node, ISet<string> declaredIds, ISet<string> publishedProjects)
    {
        if (declaredIds.Contains(node.Id))
        {
            return ProjectRole.Packable;
        }

        if (node.Files.Count == 0)
        {
            return ProjectRole.Unlisted;
        }

        return publishedProjects.Contains(node.Id) ? ProjectRole.BundledPublished : ProjectRole.BundledInternal;
    }

    /// <summary>
    ///     Finds the nodes that flow to consumers: the declared direct dependencies and everything they depend on.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="declaredIds">The ids that the nuspec declares.</param>
    /// <returns>The keys of the nodes that flow.</returns>
    private static HashSet<string> DeclaredReach(SortedDictionary<string, DependencyNode> nodes, ISet<string> declaredIds)
    {
        var reach = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(nodes.Values.Where(n => n.Direct && declaredIds.Contains(n.Id)).Select(n => n.Key));
        while (queue.Count > 0)
        {
            var key = queue.Dequeue();
            if (!reach.Add(key))
            {
                continue;
            }

            foreach (var child in nodes[key].Children)
            {
                queue.Enqueue(child);
            }
        }

        return reach;
    }

    /// <summary>
    ///     Assigns each payload file to the package or project that contains it: a package file is matched by its
    ///     SHA-256, and a project's assembly by its file name.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="access">The report of the run that records a folder read with reduced guarantees, or null.</param>
    private static void ClaimPayloadFiles(SortedDictionary<string, DependencyNode> nodes, PayloadContent payload, FileAccessReport? access)
    {
        var byLeaf = payload.Entries
            .GroupBy(e => LeafOf(e.Path), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var node in nodes.Values)
        {
            if (node.IsProject)
            {
                // A project's assemblies are payload binaries with the same file name
                foreach (var name in node.AssemblyNames.Where(byLeaf.ContainsKey))
                {
                    foreach (var entry in byLeaf[name].Where(e => e.Content.IsBinary && claimed.Add(e.Path)))
                    {
                        node.Files.Add(entry.Path);
                    }
                }

                continue;
            }

            if (node.Metadata == null)
            {
                continue;
            }

            foreach (var file in node.Library.Files)
            {
                if (!byLeaf.TryGetValue(LeafOf(file), out var candidates))
                {
                    continue;
                }

                var hash = Sha256OfFile(node.Metadata.Folder, file, access);
                foreach (var entry in candidates.Where(e => hash != null && hash == e.Hashes[HashAlgorithmId.Sha256] &&
                                                            claimed.Add(e.Path)))
                {
                    node.Files.Add(entry.Path);
                }
            }
        }
    }

    /// <summary>
    ///     Checks whether a build-only package is a build tool or analyzer rather than a development-only library.
    /// </summary>
    /// <param name="node">The package node.</param>
    /// <returns>True when the package brings build, analyzer or tool assets.</returns>
    private static bool IsBuildTool(DependencyNode node) =>
        node.Library.Files.Any(f => f.StartsWith("build/", StringComparison.OrdinalIgnoreCase) ||
                                    f.StartsWith("buildTransitive/", StringComparison.OrdinalIgnoreCase) ||
                                    f.StartsWith("analyzers/", StringComparison.OrdinalIgnoreCase) ||
                                    f.StartsWith("tools/", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Gets the file name of a path with <c>/</c> or <c>\</c> separators.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The last segment.</returns>
    private static string LeafOf(string path) => path.Substring(path.LastIndexOfAny(['/', '\\']) + 1);

    /// <summary>
    ///     Computes the SHA-256 of a file of a package folder.
    /// </summary>
    /// <param name="directory">The package folder below its trusted package cache folder.</param>
    /// <param name="relativePath">The package-relative path.</param>
    /// <param name="access">The report of the run that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The lowercase hex hash, or null when the file does not exist.</returns>
    private static string? Sha256OfFile(PackageFolder directory, string relativePath, FileAccessReport? access)
    {
        // The file name comes from the untrusted assets file: it must stay inside the package folder
        return ConfinedFiles.ReadFile(directory, relativePath, stream =>
        {
            using var sha = SHA256.Create();
            return ContentHashes.ToHex(sha.ComputeHash(stream));
        }, access);
    }
}
