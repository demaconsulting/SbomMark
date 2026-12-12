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
    ///     Gets or sets whether the evidence that found the node says that it ships: an entry of a package list that is
    ///     not a development dependency flows like a package that the nuspec declares (decision D35).
    /// </summary>
    public bool ShipsByDeclaration { get; set; }

    /// <summary>
    ///     Gets or sets whether the package is marked as a development dependency by the evidence that found it (the
    ///     package list or the nuspec of the package); only payload evidence or a dependent that ships overrides it.
    /// </summary>
    public bool DevelopmentDependency { get; set; }

    /// <summary>
    ///     Gets or sets the version range of a dependency that no package folder holds (the node has no version and
    ///     no package folder), or null for a node that is a package or a project of the graph.
    /// </summary>
    public string? UnresolvedRange { get; set; }

    /// <summary>
    ///     Gets or sets whether the node stands for a dependency that no package folder holds: a component without a
    ///     version, with its range.
    /// </summary>
    public bool Unresolved { get; set; }

    /// <summary>
    ///     Gets or sets the linkage of the package (decision D36): <c>static</c>, <c>dynamic</c> or
    ///     <c>embedded-source</c>, or null when nothing says how it is used.
    /// </summary>
    public string? Linkage { get; set; }

    /// <summary>
    ///     Gets or sets how the <see cref="Linkage"/> is known (<c>payload</c> or <c>package-content</c>), or null when
    ///     the build declares it (a package that compiles content files).
    /// </summary>
    public string? LinkageBasis { get; set; }

    /// <summary>
    ///     Gets the package-relative paths of the package files that match a payload file by hash.
    /// </summary>
    public List<string> MatchedFiles { get; } = [];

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
        var inferred = new List<string>();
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
                InferLinkage(node, inferred);
            }
            else
            {
                // A package that its own evidence marks as a development dependency is development, whatever it holds
                node.Scope = node.DevelopmentDependency || !IsBuildTool(node) ? DependencyScope.Development : DependencyScope.Build;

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

        // One summary of the linkage that no build or person declared (decision D36)
        foreach (var id in inferred.OrderBy(i => i, StringComparer.OrdinalIgnoreCase))
        {
            diagnostics.Add("SBM3039", null, 1, id);
        }
    }

    /// <summary>
    ///     Sets how a package that ships is used (decision D36): a package that compiles content files is embedded
    ///     source, which the build declares; otherwise the payload and then the content of the package decide.
    /// </summary>
    /// <param name="node">The package node, which ships and whose payload files have been claimed.</param>
    /// <param name="inferred">Receives the id of a package whose linkage was inferred.</param>
    /// <remarks>
    ///     A shared library of a native folder (<c>lib/native</c>, <c>native</c>, <c>build/native</c> or
    ///     <c>runtimes/{rid}/native</c>) that matches a payload file is <c>dynamic</c> with the basis <c>payload</c>. Without
    ///     a payload match, a static library (<c>.lib</c> or <c>.a</c>) below <c>lib/native</c> is <c>static</c> and a
    ///     package that holds headers and nothing that is compiled is <c>embedded-source</c>, both with the basis
    ///     <c>package-content</c>. A managed assembly that is copied to the payload gets no linkage: it is loaded by the
    ///     runtime, which is what a dependency is.
    /// </remarks>
    private static void InferLinkage(DependencyNode node, List<string> inferred)
    {
        if (node.IsProject)
        {
            return;
        }

        if (node.Embedded)
        {
            node.Linkage = GenerationProperties.EmbeddedSource;
            return;
        }

        if (node.Files.Count > 0)
        {
            if (node.MatchedFiles.Any(f => IsSharedLibrary(f) && IsNativeFolder(f)))
            {
                node.Linkage = GenerationProperties.DynamicLinkage;
                node.LinkageBasis = GenerationProperties.BasisPayload;
                inferred.Add(node.Id);
            }

            return;
        }

        if (node.Library.Files.Any(f => IsStaticLibrary(f) && f.StartsWith("lib/native/", StringComparison.OrdinalIgnoreCase)))
        {
            node.Linkage = GenerationProperties.StaticLinkage;
        }
        else if (node.Library.Files.Any(IsHeader) && !node.Library.Files.Any(IsCompiled))
        {
            node.Embedded = true;
            node.Linkage = GenerationProperties.EmbeddedSource;
        }
        else
        {
            return;
        }

        node.LinkageBasis = GenerationProperties.BasisPackageContent;
        inferred.Add(node.Id);
    }

    /// <summary>
    ///     Checks whether a package file is a static library.
    /// </summary>
    /// <param name="path">The package-relative path.</param>
    /// <returns>True for <c>.lib</c> and <c>.a</c>.</returns>
    private static bool IsStaticLibrary(string path) => HasExtension(path, ".lib", ".a");

    /// <summary>
    ///     Checks whether a package file is a shared library.
    /// </summary>
    /// <param name="path">The package-relative path.</param>
    /// <returns>True for <c>.dll</c>, <c>.so</c> and <c>.dylib</c>.</returns>
    private static bool IsSharedLibrary(string path) => HasExtension(path, ".dll", ".so", ".dylib");

    /// <summary>
    ///     Checks whether a package file is a C or C++ header.
    /// </summary>
    /// <param name="path">The package-relative path.</param>
    /// <returns>True for the usual header extensions.</returns>
    private static bool IsHeader(string path) => HasExtension(path, ".h", ".hpp", ".hh", ".hxx", ".inl", ".ipp");

    /// <summary>
    ///     Checks whether a package file is compiled code: a library, an object or an executable.
    /// </summary>
    /// <param name="path">The package-relative path.</param>
    /// <returns>True when the file is compiled code.</returns>
    private static bool IsCompiled(string path) => HasExtension(path, ".lib", ".a", ".dll", ".so", ".dylib", ".exe", ".obj", ".o");

    /// <summary>
    ///     Checks whether a package file lies in a folder of native code.
    /// </summary>
    /// <param name="path">The package-relative path with <c>/</c> or <c>\</c> separators.</param>
    /// <returns>True below <c>lib/native</c>, <c>native</c>, <c>build/native</c> or <c>runtimes/{rid}/native</c>.</returns>
    private static bool IsNativeFolder(string path)
    {
        var text = path.Replace('\\', '/');
        return text.StartsWith("lib/native/", StringComparison.OrdinalIgnoreCase) ||
               text.StartsWith("native/", StringComparison.OrdinalIgnoreCase) ||
               text.StartsWith("build/native/", StringComparison.OrdinalIgnoreCase) ||
               (text.StartsWith("runtimes/", StringComparison.OrdinalIgnoreCase) &&
                text.IndexOf("/native/", StringComparison.OrdinalIgnoreCase) > 0);
    }

    /// <summary>
    ///     Checks the extension of a path.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="extensions">The extensions with their dot.</param>
    /// <returns>True when the path ends with one of them, without regard to case.</returns>
    private static bool HasExtension(string path, params string[] extensions) =>
        extensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));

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
        var queue = new Queue<string>(nodes.Values
            .Where(n => n.Direct && (n.ShipsByDeclaration || declaredIds.Contains(n.Id)))
            .Select(n => n.Key));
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
        var byPath = new Dictionary<string, PayloadEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in payload.Entries)
        {
            byPath.TryAdd(entry.Path, entry);
        }
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var node in nodes.Values)
        {
            if (node.IsProject)
            {
                // A project's assemblies are payload binaries with the same file name, and the files that describe them
                // sit next to them: the dependency manifest, the runtime configuration and the documentation file
                foreach (var name in node.AssemblyNames.Where(byLeaf.ContainsKey))
                {
                    foreach (var path in byLeaf[name].Where(e => e.Content.IsBinary && claimed.Add(e.Path)).Select(e => e.Path).ToList())
                    {
                        node.Files.Add(path);
                        node.Files.AddRange(SiblingDescriptions(path)
                            .Where(byPath.ContainsKey)
                            .Select(sibling => byPath[sibling].Path)
                            .Where(sibling => claimed.Add(sibling)));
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
                                                            !IsRootDocument(e) && claimed.Add(e.Path)))
                {
                    node.Files.Add(entry.Path);
                    node.MatchedFiles.Add(file);
                }
            }
        }
    }

    /// <summary>
    ///     Gets the paths of the files that describe a project's assembly and sit next to it: the dependency manifest
    ///     (<c>.deps.json</c>), the runtime configuration (<c>.runtimeconfig.json</c>) and the documentation file
    ///     (<c>.xml</c>), named after the assembly.
    /// </summary>
    /// <param name="assemblyPath">The payload path of the assembly or its apphost.</param>
    /// <returns>The candidate paths, which may not exist in the payload.</returns>
    private static IEnumerable<string> SiblingDescriptions(string assemblyPath)
    {
        var leaf = LeafOf(assemblyPath);
        var stem = HasExtension(leaf, ".dll", ".exe") ? leaf.Substring(0, leaf.LastIndexOf('.')) : leaf;
        var folder = assemblyPath.Substring(0, assemblyPath.Length - leaf.Length);
        foreach (var suffix in new[] { ".deps.json", ".runtimeconfig.json", ".xml" })
        {
            yield return folder + stem + suffix;
        }
    }

    /// <summary>
    ///     Checks whether a payload entry is a file at the root of the payload that is not a binary: the icon, readme or
    ///     notices of the subject, which can be byte-identical to a file of a dependency (two packages of one vendor
    ///     share their icon) without being part of it.
    /// </summary>
    /// <param name="entry">The payload entry.</param>
    /// <returns>True for a non-binary file without a folder.</returns>
    private static bool IsRootDocument(PayloadEntry entry) =>
        !entry.Content.IsBinary && entry.Path.IndexOfAny(['/', '\\']) < 0;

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
