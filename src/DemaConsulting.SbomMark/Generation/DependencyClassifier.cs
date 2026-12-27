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
    public SortedSet<string> AssemblyNames { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     Gets the other names that identify a bundled project besides <see cref="Id"/>: its project file name and its
    ///     assembly name, which differ from the package id that the restore data records as the project name. A
    ///     published-project setting can name the project by any of them.
    /// </summary>
    public SortedSet<string> Aliases { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     Gets the target frameworks of the bindings that use the node.
    /// </summary>
    public SortedSet<string> Frameworks { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     Gets the names of the detectors that found the node.
    /// </summary>
    public SortedSet<string> Detectors { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets the keys of the nodes that this node depends on.
    /// </summary>
    public SortedSet<string> Children { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets or sets whether the packaged project references the node directly.
    /// </summary>
    public bool Direct { get; set; }

    /// <summary>
    ///     Gets or sets whether a framework of the restore data lists the package as a direct dependency that the SDK
    ///     adds (<c>autoReferenced</c>, decision D75).
    /// </summary>
    public bool AutoReferenced { get; set; }

    /// <summary>
    ///     Gets or sets whether a framework of the restore data lists the package as a direct dependency that the
    ///     project references itself (a <c>PackageReference</c>, not <c>autoReferenced</c>, decision D75).
    /// </summary>
    public bool ExplicitReference { get; set; }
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
///     Which build-only packages stay in the SBOM: all of them when the caller asks for build dependencies, else only the
///     packages that a decoration names, so that the decoration can reclassify them.
/// </summary>
/// <param name="IncludeBuildDependencies">True to record every build-only package.</param>
/// <param name="KeepBuildOnly">
///     A predicate for the build-only packages that stay in the SBOM although <paramref name="IncludeBuildDependencies"/>
///     is false (the packages that a decoration names), or null for none.
/// </param>
internal sealed record BuildOnlyPolicy(bool IncludeBuildDependencies, Func<DependencyNode, bool>? KeepBuildOnly = null)
{
    /// <summary>
    ///     Checks whether a build-only package stays in the SBOM.
    /// </summary>
    /// <param name="node">The package node.</param>
    /// <returns>True when the package is recorded.</returns>
    public bool Keeps(DependencyNode node) => IncludeBuildDependencies || KeepBuildOnly?.Invoke(node) == true;
}

/// <summary>
///     Which packages the caller leaves out of the SBOM when they do not ship (decision D75).
/// </summary>
/// <param name="Ids">The package ids that are named, compared without regard to letter case.</param>
/// <param name="ExcludeImplicit">True to leave out the packages that only the SDK adds (the implicit framework packages).</param>
internal sealed record ExclusionPolicy(ISet<string> Ids, bool ExcludeImplicit)
{
    /// <summary>
    ///     Gets the policy that leaves nothing out.
    /// </summary>
    public static ExclusionPolicy None { get; } = new(new HashSet<string>(StringComparer.OrdinalIgnoreCase), false);

    /// <summary>
    ///     Checks whether the list names a package.
    /// </summary>
    /// <param name="node">The package node.</param>
    /// <returns>True when the id of the node is named.</returns>
    public bool Names(DependencyNode node) => Ids.Contains(node.Id, StringComparer.OrdinalIgnoreCase);
}

/// <summary>
///     Classifies every dependency of the packaged project from evidence (decision D6) and attributes the payload
///     files to the dependencies that contain them.
/// </summary>
/// <remarks>
///     The evidence order is: a package that the nuspec declares flows to consumers (runtime); a package with a file
///     that is byte-identical to a payload file is bundled (runtime, and the payload file moves to it, unless the
///     package is a development dependency, which owns no file; decision D48); a package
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
    /// <param name="policy">Which build-only packages stay in the SBOM.</param>
    /// <param name="diagnostics">The diagnostics that receive SBM3013 and SBM3052.</param>
    /// <param name="access">The report of the run that records a folder read with reduced guarantees, or null.</param>
    /// <param name="exclusions">Which packages the caller leaves out when they do not ship, or null for none (decision D75).</param>
    public static void Classify(
        SortedDictionary<string, DependencyNode> nodes,
        PayloadContent payload,
        ISet<string> declaredIds,
        ISet<string> publishedProjects,
        BuildOnlyPolicy policy,
        DiagnosticList diagnostics,
        FileAccessReport? access = null,
        ExclusionPolicy? exclusions = null)
    {
        exclusions ??= ExclusionPolicy.None;
        var declared = DeclaredReach(nodes, declaredIds);
        ClaimPayloadFiles(nodes, payload, declared, access);

        var implicitOnly = exclusions.ExcludeImplicit ? ImplicitOnly(nodes) : [];
        var excluded = new List<string>();
        var keptNamed = new List<string>();
        var inferred = new List<string>();
        foreach (var node in nodes.Values)
        {
            if (node.IsProject)
            {
                node.Role = RoleOf(node, declaredIds, publishedProjects);
                node.Included = node.Role != ProjectRole.Unlisted;
            }
            else
            {
                ClassifyPackage(node, declared, policy, exclusions, implicitOnly, excluded, keptNamed, inferred);
            }
        }

        foreach (var id in excluded.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(i => i, StringComparer.OrdinalIgnoreCase))
        {
            diagnostics.Add("SBM3013", id);
        }

        // A named package that ships stays, because shipped content must not vanish from the SBOM (decision D75)
        foreach (var id in keptNamed.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(i => i, StringComparer.OrdinalIgnoreCase))
        {
            diagnostics.Add("SBM3052", id);
        }

        // One summary of the linkage that no build or person declared (decision D36)
        foreach (var id in inferred.OrderBy(i => i, StringComparer.OrdinalIgnoreCase))
        {
            diagnostics.Add("SBM3039", null, 1, id);
        }
    }

    /// <summary>
    ///     Classifies one package: it ships (runtime) when the nuspec reaches it, the payload holds a file of it or it
    ///     compiles content files; every other package is build-only.
    /// </summary>
    /// <param name="node">The package node.</param>
    /// <param name="declared">The keys of the nodes that the nuspec reaches.</param>
    /// <param name="policy">Which build-only packages stay in the SBOM.</param>
    /// <param name="exclusions">Which packages the caller leaves out when they do not ship.</param>
    /// <param name="implicitOnly">The keys of the packages that only the SDK adds; empty unless the caller asks.</param>
    /// <param name="excluded">Receives the id of a build-only package that is left out.</param>
    /// <param name="keptNamed">Receives the id of a package that the exclusion list names and that ships.</param>
    /// <param name="inferred">Receives the id of a package whose linkage was inferred.</param>
    private static void ClassifyPackage(
        DependencyNode node,
        HashSet<string> declared,
        BuildOnlyPolicy policy,
        ExclusionPolicy exclusions,
        HashSet<string> implicitOnly,
        List<string> excluded,
        List<string> keptNamed,
        List<string> inferred)
    {
        node.Embedded = node.CompilesContent;
        if (declared.Contains(node.Key) || node.Files.Count > 0 || node.Embedded)
        {
            node.Scope = DependencyScope.Runtime;
            if (exclusions.Names(node))
            {
                keptNamed.Add(node.Id);
            }

            InferLinkage(node, inferred);
            return;
        }

        // A package that its own evidence marks as a development dependency is development, whatever it holds
        node.Scope = node.DevelopmentDependency || !IsBuildTool(node) ? DependencyScope.Development : DependencyScope.Build;

        // A package that the caller names, or that only the SDK adds when the caller asks, is left out; the exclusion
        // outranks a decoration that names the package (decision D75). Otherwise a package that a decoration names stays
        // in the SBOM, so that the decoration can reclassify it
        node.Included = !exclusions.Names(node) && !implicitOnly.Contains(node.Key) && policy.Keeps(node);
        if (!node.Included)
        {
            excluded.Add(node.Id);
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

        return publishedProjects.Contains(node.Id) || node.Aliases.Any(publishedProjects.Contains)
            ? ProjectRole.BundledPublished
            : ProjectRole.BundledInternal;
    }

    /// <summary>
    ///     Finds the nodes that flow to consumers: the declared direct dependencies and everything they depend on.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="declaredIds">The ids that the nuspec declares.</param>
    /// <returns>The keys of the nodes that flow.</returns>
    private static HashSet<string> DeclaredReach(SortedDictionary<string, DependencyNode> nodes, ISet<string> declaredIds) =>
        Reach(nodes, nodes.Values
            .Where(n => n.Direct && (n.ShipsByDeclaration || declaredIds.Contains(n.Id)))
            .Select(n => n.Key));

    /// <summary>
    ///     Finds the nodes that are reached from some roots: the roots and everything they depend on.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="roots">The keys of the roots.</param>
    /// <returns>The keys of the roots and of everything below them.</returns>
    private static HashSet<string> Reach(SortedDictionary<string, DependencyNode> nodes, IEnumerable<string> roots)
    {
        var reach = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(roots);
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
    ///     Finds the packages that only the SDK adds (decision D75): the closure of the implicit framework packages that
    ///     no reference of the project also names, minus everything that the other direct packages and projects reach.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <returns>The keys of the nodes that the implicit packages alone bring.</returns>
    private static HashSet<string> ImplicitOnly(SortedDictionary<string, DependencyNode> nodes)
    {
        var roots = nodes.Values
            .Where(n => !n.IsProject && n.AutoReferenced && !n.ExplicitReference)
            .Select(n => n.Key)
            .ToHashSet(StringComparer.Ordinal);
        var implicitReach = Reach(nodes, roots);
        implicitReach.ExceptWith(Reach(nodes, nodes.Values
            .Where(n => (n.Direct || n.ExplicitReference) && !roots.Contains(n.Key))
            .Select(n => n.Key)));
        return implicitReach;
    }

    /// <summary>
    ///     Assigns each payload file to the package or project that contains it: a package file is matched by its
    ///     SHA-256, and a project's assembly by its file name.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="declared">The keys of the nodes that the nuspec reaches.</param>
    /// <param name="access">The report of the run that records a folder read with reduced guarantees, or null.</param>
    private static void ClaimPayloadFiles(
        SortedDictionary<string, DependencyNode> nodes,
        PayloadContent payload,
        HashSet<string> declared,
        FileAccessReport? access)
    {
        var byLeaf = payload.Entries
            .GroupBy(e => LeafOf(e.Path), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        ClaimProjectFiles(nodes, payload, byLeaf, claimed);

        var candidates = FindOwnerCandidates(nodes, byLeaf, claimed, access);
        if (candidates.Count == 0)
        {
            return;
        }

        AssignPackageFiles(nodes, payload, candidates, declared, claimed);
    }

    /// <summary>
    ///     Assigns the payload binaries of the assemblies of each project to the project, with the files that describe
    ///     them.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="byLeaf">The payload entries by file name.</param>
    /// <param name="claimed">The payload paths that are claimed; receives the paths that the projects claim.</param>
    /// <remarks>
    ///     A project's assemblies are payload binaries with the same file name, and the files that describe them sit next
    ///     to them: the dependency manifest, the runtime configuration and the documentation file. A satellite assembly
    ///     is a <c>{name}.resources.dll</c> in a culture folder directly below a folder that holds the assembly
    ///     (decision D67).
    /// </remarks>
    private static void ClaimProjectFiles(
        SortedDictionary<string, DependencyNode> nodes,
        PayloadContent payload,
        Dictionary<string, List<PayloadEntry>> byLeaf,
        HashSet<string> claimed)
    {
        var byPath = new Dictionary<string, PayloadEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in payload.Entries)
        {
            byPath.TryAdd(entry.Path, entry);
        }

        foreach (var node in nodes.Values.Where(n => n.IsProject))
        {
            foreach (var name in node.AssemblyNames.Where(byLeaf.ContainsKey))
            {
                // The folders of the copies of the assembly that this project claims; a satellite is only valid below one
                var mainFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var path in byLeaf[name].Where(e => e.Content.IsBinary && claimed.Add(e.Path)).Select(e => e.Path).ToList())
                {
                    node.Files.Add(path);
                    mainFolders.Add(FolderOf(path));
                    node.Files.AddRange(SiblingDescriptions(path)
                        .Where(byPath.ContainsKey)
                        .Select(sibling => byPath[sibling].Path)
                        .Where(sibling => claimed.Add(sibling)));
                }

                // The satellite assemblies of the project (the resources of a culture) are its own outputs too, but only
                // in a culture folder directly below a folder that holds the assembly (decision D67); a file of that name
                // anywhere else is not a satellite of this project. They are never the hash of the project
                var stem = Path.GetFileNameWithoutExtension(name);
                if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && byLeaf.TryGetValue(stem + ".resources.dll", out var satellites))
                {
                    node.Files.AddRange(satellites
                        .Where(e => e.Content.IsBinary && IsSatelliteOf(e.Path, mainFolders) && claimed.Add(e.Path))
                        .Select(e => e.Path));
                }
            }
        }
    }

    /// <summary>
    ///     Tells whether a payload path is in a culture folder directly below one of the folders of an assembly.
    /// </summary>
    /// <param name="path">The payload path of the candidate satellite file.</param>
    /// <param name="mainFolders">The folders (with the trailing separator, empty at the root) of the assembly.</param>
    /// <returns>True when the file sits in a single culture-named folder whose parent is one of the folders.</returns>
    /// <remarks>
    ///     A file at the root, beside the assembly, in an unrelated folder or deeper than one folder is not a satellite.
    ///     A folder that looks like a culture name but is not one passes the check; the file name and the parent folder
    ///     still tie it to the assembly.
    /// </remarks>
    private static bool IsSatelliteOf(string path, HashSet<string> mainFolders)
    {
        // The file must sit in a folder, which must itself sit below the folder of the assembly
        var leafStart = path.LastIndexOfAny(['/', '\\']);
        if (leafStart < 0)
        {
            return false;
        }

        var cultureFolder = path.Substring(0, leafStart);
        var cultureStart = cultureFolder.LastIndexOfAny(['/', '\\']) + 1;
        var culture = cultureFolder.Substring(cultureStart);
        var parent = cultureFolder.Substring(0, cultureStart);
        return IsCultureName(culture) && mainFolders.Contains(parent);
    }

    /// <summary>
    ///     Tells whether a folder name has the form of a culture name (such as <c>de</c>, <c>fr-CA</c> or <c>zh-Hans</c>).
    /// </summary>
    /// <param name="segment">The folder name.</param>
    /// <returns>True for a language of two or three letters followed by parts of two to eight letters or digits.</returns>
    /// <remarks>
    ///     A plain syntax check, not a lookup in the culture data of the operating system, so the result of a run is
    ///     the same on every machine (reproducible SBOMs).
    /// </remarks>
    private static bool IsCultureName(string segment)
    {
        var parts = segment.Split('-');
        if (parts[0].Length is < 2 or > 3 || !parts[0].All(char.IsAsciiLetter))
        {
            return false;
        }

        return parts.Skip(1).All(p => p.Length is >= 2 and <= 8 && p.All(char.IsAsciiLetterOrDigit));
    }

    /// <summary>
    ///     Finds the packages that could own a payload file: those with a file that is byte-identical to it (decision D48).
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="byLeaf">The payload entries by file name.</param>
    /// <param name="claimed">The payload paths that a project claimed already.</param>
    /// <param name="access">The report of the run that records a folder read with reduced guarantees, or null.</param>
    /// <returns>The candidates, each with the package-relative path of its file, by payload path.</returns>
    private static Dictionary<string, List<(DependencyNode Node, string File)>> FindOwnerCandidates(
        SortedDictionary<string, DependencyNode> nodes,
        Dictionary<string, List<PayloadEntry>> byLeaf,
        HashSet<string> claimed,
        FileAccessReport? access)
    {
        var candidates = new Dictionary<string, List<(DependencyNode Node, string File)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in nodes.Values.Where(n => !n.IsProject && n.Metadata != null))
        {
            foreach (var file in node.Library.Files)
            {
                if (!byLeaf.TryGetValue(LeafOf(file), out var sameName))
                {
                    continue;
                }

                var hash = Sha256OfFile(node.Metadata!.Folder, file, access);
                foreach (var path in sameName.Where(e => hash != null && hash == e.Hashes[HashAlgorithmId.Sha256] &&
                                                         !IsRootDocument(e) && !claimed.Contains(e.Path)).Select(e => e.Path))
                {
                    if (!candidates.TryGetValue(path, out var list))
                    {
                        candidates[path] = list = [];
                    }

                    list.Add((node, file));
                }
            }
        }

        return candidates;
    }

    /// <summary>
    ///     Gives each payload file with candidates to the package that owns it.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="candidates">The candidates by payload path.</param>
    /// <param name="declared">The keys of the nodes that the nuspec reaches.</param>
    /// <param name="claimed">The payload paths that are claimed; receives the paths that the packages claim.</param>
    /// <remarks>
    ///     Binaries first: they have the evidence of the path and of the graph; a file beside an owned binary follows
    ///     its owner, and any other file is the owner's only when the path of the package says so.
    /// </remarks>
    private static void AssignPackageFiles(
        SortedDictionary<string, DependencyNode> nodes,
        PayloadContent payload,
        Dictionary<string, List<(DependencyNode Node, string File)>> candidates,
        HashSet<string> declared,
        HashSet<string> claimed)
    {
        var distance = DistanceFromSubject(nodes);
        var folderOwners = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var binaryPass in new[] { true, false })
        {
            foreach (var entry in payload.Entries.Where(e => candidates.ContainsKey(e.Path) &&
                                                            (e.Content.IsBinary || e.Content.StaticLibrary) == binaryPass))
            {
                var owners = binaryPass ? null : folderOwners.GetValueOrDefault(FolderOf(entry.Path)) ?? [];
                if (ChooseOwner(entry, candidates[entry.Path], owners, declared, distance) is not { } chosen)
                {
                    continue;
                }

                claimed.Add(entry.Path);
                chosen.Node.Files.Add(entry.Path);
                chosen.Node.MatchedFiles.Add(chosen.File);
                if (binaryPass)
                {
                    RecordBinaryOwner(folderOwners, FolderOf(entry.Path), chosen.Node.Key);
                }
            }
        }
    }

    /// <summary>
    ///     Records that a package owns a binary in a payload folder.
    /// </summary>
    /// <param name="folderOwners">The keys of the packages that own a binary, by payload folder.</param>
    /// <param name="folder">The payload folder.</param>
    /// <param name="ownerKey">The key of the package.</param>
    private static void RecordBinaryOwner(Dictionary<string, HashSet<string>> folderOwners, string folder, string ownerKey)
    {
        if (!folderOwners.TryGetValue(folder, out var set))
        {
            folderOwners[folder] = set = [with(StringComparer.Ordinal)];
        }

        set.Add(ownerKey);
    }

    /// <summary>
    ///     Chooses the package that owns a payload file among the packages that hold a byte-identical file (decision
    ///     D48): a package that is a development dependency never owns a file; a file that is not a binary belongs
    ///     to a package only when the path of the package file is the path of the payload file or the package owns a
    ///     binary in the same payload folder (a documentation file or a symbol file beside its assembly); among the
    ///     rest the package whose path is the path of the payload file wins (the file of one runtime identifier
    ///     belongs to the package of that identifier), then a package that the nuspec declares, then the package
    ///     nearest to the subject in the dependency graph, then the node key.
    /// </summary>
    /// <param name="entry">The payload file.</param>
    /// <param name="candidates">The packages with a byte-identical file, each with the package-relative path.</param>
    /// <param name="siblingOwners">The keys of the packages that own a binary in the folder of the file, or null for a binary.</param>
    /// <param name="declared">The keys of the nodes that the nuspec reaches.</param>
    /// <param name="distance">The distance of each node from the subject.</param>
    /// <returns>The owner and its matching package file, or null when no package owns the file.</returns>
    private static (DependencyNode Node, string File)? ChooseOwner(
        PayloadEntry entry,
        List<(DependencyNode Node, string File)> candidates,
        HashSet<string>? siblingOwners,
        HashSet<string> declared,
        Dictionary<string, int> distance)
    {
        var viable = candidates.Where(c => !IsDevelopmentOnly(c.Node)).ToList();
        if (siblingOwners != null)
        {
            viable = viable.Where(c => siblingOwners.Contains(c.Node.Key) || PathMatches(entry.Path, c.File)).ToList();
        }

        if (viable.Any(c => PathMatches(entry.Path, c.File)))
        {
            viable = viable.Where(c => PathMatches(entry.Path, c.File)).ToList();
        }

        return viable.Count == 0
            ? null
            : viable
                .OrderBy(c => declared.Contains(c.Node.Key) ? 0 : 1)
                .ThenBy(c => distance.GetValueOrDefault(c.Node.Key, int.MaxValue))
                .ThenBy(c => c.Node.Key, StringComparer.Ordinal)
                .ThenBy(c => PathMatches(entry.Path, c.File) ? 0 : 1)
                .ThenBy(c => c.File, StringComparer.Ordinal)
                .First();
    }

    /// <summary>
    ///     Checks whether a package is a development dependency: its own nuspec (or the evidence that found it) marks it
    ///     as one, so what it carries is a tool of the build and none of it is shipped by the packaged project.
    /// </summary>
    /// <param name="node">The package node.</param>
    /// <returns>True for a development dependency.</returns>
    private static bool IsDevelopmentOnly(DependencyNode node) =>
        node.DevelopmentDependency || node.Metadata?.Nuspec?.DevelopmentDependency == true;

    /// <summary>
    ///     Checks whether a payload path ends with the path of a package file, at a folder boundary and without regard
    ///     to case, so <c>tools/net10.0/runtimes/osx-x64/native/a.dylib</c> is the file
    ///     <c>runtimes/osx-x64/native/a.dylib</c> of a package.
    /// </summary>
    /// <param name="payloadPath">The payload path.</param>
    /// <param name="packagePath">The package-relative path.</param>
    /// <returns>True when the payload path is, or ends with a separator and, the package path.</returns>
    private static bool PathMatches(string payloadPath, string packagePath)
    {
        var payloadText = payloadPath.Replace('\\', '/');
        var packageText = packagePath.Replace('\\', '/').TrimStart('/');
        return packageText.Length > 0 &&
               payloadText.EndsWith(packageText, StringComparison.OrdinalIgnoreCase) &&
               (payloadText.Length == packageText.Length || payloadText[payloadText.Length - packageText.Length - 1] == '/');
    }

    /// <summary>
    ///     Gets the folder of a payload path, without the file name.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The folder, empty at the root.</returns>
    private static string FolderOf(string path) => path.Substring(0, path.Length - LeafOf(path).Length);

    /// <summary>
    ///     Computes how far every node is from the packaged project in the dependency graph: the direct dependencies
    ///     are at distance 0.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <returns>The distance by node key; a node that no direct dependency reaches has none.</returns>
    private static Dictionary<string, int> DistanceFromSubject(SortedDictionary<string, DependencyNode> nodes)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        foreach (var key in nodes.Values.Where(n => n.Direct).Select(n => n.Key))
        {
            result[key] = 0;
            queue.Enqueue(key);
        }

        while (queue.Count > 0)
        {
            var key = queue.Dequeue();
            foreach (var child in nodes[key].Children.Where(c => nodes.ContainsKey(c) && !result.ContainsKey(c)))
            {
                result[child] = result[key] + 1;
                queue.Enqueue(child);
            }
        }

        return result;
    }

    /// <summary>
    ///     Gets the paths of the files that describe a project's assembly and sit next to it: the dependency manifest
    ///     (<c>.deps.json</c>), the runtime configuration (<c>.runtimeconfig.json</c> and <c>.runtimeconfig.dev.json</c>),
    ///     the documentation file (<c>.xml</c>), the symbol file (<c>.pdb</c>) and the configuration file of the assembly
    ///     (<c>.dll.config</c>, <c>.exe.config</c>), named after the assembly.
    /// </summary>
    /// <param name="assemblyPath">The payload path of the assembly or its apphost.</param>
    /// <returns>The candidate paths, which may not exist in the payload.</returns>
    /// <remarks>
    ///     Every output of a project is named after its assembly, so the exact stem plus a known suffix is the rule: a
    ///     match of the stem alone would take the outputs of a sibling whose name starts with the same text
    ///     (<c>Contoso.Docs</c> and <c>Contoso.Docs.Tool</c>).
    /// </remarks>
    private static IEnumerable<string> SiblingDescriptions(string assemblyPath)
    {
        var leaf = LeafOf(assemblyPath);
        var stem = HasExtension(leaf, ".dll", ".exe") ? leaf.Substring(0, leaf.LastIndexOf('.')) : leaf;
        var folder = assemblyPath.Substring(0, assemblyPath.Length - leaf.Length);
        foreach (var suffix in new[] { ".deps.json", ".runtimeconfig.json", ".runtimeconfig.dev.json", ".xml", ".pdb", ".dll.config", ".exe.config" })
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
    internal static string LeafOf(string path) => path.Substring(path.LastIndexOfAny(['/', '\\']) + 1);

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
