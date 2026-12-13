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
///     The standard detector <c>packages-config</c> (decision D35): the packages that the named <c>packages.config</c>
///     files list, with the dependencies that their nuspec files declare, for a package, a folder or an installer
///     (decision D33).
/// </summary>
/// <remarks>
///     <para>
///         The file is a flat list of what a project asked for, and the restore also installed the dependencies of those
///         packages. The detector therefore reads the nuspec file of each package from the folder of the restored
///         packages and walks its dependencies into that folder, including packages that are installed but not listed;
///         a dependency that is not installed is a component without a version (SBM3003) and unknown completeness.
///         The folder of a package is <c>{id}.{version}</c>, then <c>{id}</c> (what <c>nuget install -x</c> leaves; accepted
///         only when its nuspec has the listed version, else SBM3037), then a case-insensitive match of either name.
///     </para>
///     <para>
///         If any entry of a file has <c>userInstalled="true"</c> those entries are direct, otherwise every entry is
///         direct. A direct entry that is not a development dependency flows to the consumers like a package that a
///         nuspec declares; a development dependency (the entry or the nuspec says so) is development unless the payload
///         shows that it ships. The nuspec dependency group is the exact target framework of the entry, else the
///         dependencies outside any group, else all groups together (SBM3038, completeness unknown). The nodes are
///         the nodes of the restore graph: the engine classifies them (decision D6) and the detector of embedded SBOMs
///         merges the SBOMs that the package folders carry, which <c>nuget install</c> and a <c>packages.config</c>
///         restore extract with every other file of the package.
///     </para>
///     <para>
///         Only the folder of the packages is read, through the confined reads (decision D12), and the list of files of a
///         package is capped. Stateless.
///     </para>
/// </remarks>
/// <param name="maxFiles">
///     The largest number of files that is listed for one package, at every level of the package folder; tests lower
///     it, the detector of the engines uses <see cref="MaxFiles"/>.
/// </param>
internal sealed class PackagesConfigDetector(int maxFiles = PackagesConfigDetector.MaxFiles) : IDetector
{
    /// <summary>
    ///     The largest number of files that is listed for one package.
    /// </summary>
    internal const int MaxFiles = 50_000;

    /// <summary>
    ///     The deepest level of sub-folders that is listed in a package.
    /// </summary>
    internal const int MaxDepth = 32;

    /// <summary>
    ///     The largest number of entries (files and folders) that the listing of one package looks at.
    /// </summary>
    internal const int MaxVisited = 200_000;

    /// <inheritdoc />
    public string Name => GenerationProperties.PackagesConfigDetector;

    /// <inheritdoc />
    public void Detect(DetectionState state)
    {
        var run = new Run(state, Name, maxFiles);

        // The list is evidence only when every named file was read and no entry of it had to be skipped; every file is
        // read, in order, before the result is looked at
        var reads = state.Options.PackagesConfigs.Select(GenerationEngine.Clean).OfType<string>()
            .Distinct(PackageFolderTrust.PathComparer)
            .Select(run.AddFile)
            .ToList();

        run.Walk();
        state.ListEvidenceComplete = reads.Count > 0 && reads.TrueForAll(read => read) && !run.EntriesSkipped;
    }

    /// <summary>
    ///     Selects the nuspec dependencies that apply to the target framework of a <c>packages.config</c> entry.
    /// </summary>
    /// <param name="nuspec">The nuspec of the package.</param>
    /// <param name="framework">The <c>targetFramework</c> of the entry, or null.</param>
    /// <returns>The dependencies, each id once, and whether the groups were combined because none matched.</returns>
    /// <remarks>
    ///     The groups whose framework names equal the framework of the entry (after the normalization of
    ///     <see cref="AssetsFile.NormalizeFramework"/>, which makes <c>native</c>, <c>native0.0</c> and
    ///     <c>native,Version=v0.0</c> one name) win; else the dependencies outside any group; else all groups. A single
    ///     group is used as it is for an entry without a framework. No compatibility table is applied: a group is never
    ///     picked for a framework that it does not name, and an edge that no group has is never invented.
    /// </remarks>
    internal static (IReadOnlyList<NuspecDependency> Dependencies, bool Combined) SelectDependencies(NuspecInfo nuspec, string? framework)
    {
        var groups = nuspec.DependencyGroups;
        if (groups.Count == 0)
        {
            return ([], false);
        }

        if (framework != null)
        {
            var wanted = AssetsFile.NormalizeFramework(framework);
            var exact = groups.Where(g => g.TargetFramework != null &&
                                          string.Equals(AssetsFile.NormalizeFramework(g.TargetFramework), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count > 0)
            {
                return (Union(exact), false);
            }
        }

        var ungrouped = groups.Where(g => g.TargetFramework == null).ToList();
        if (ungrouped.Count > 0)
        {
            return (Union(ungrouped), false);
        }

        return framework == null && groups.Count == 1 ? (Union(groups), false) : (Union(groups), true);
    }

    /// <summary>
    ///     Combines the dependencies of groups, each package id once (the first range wins).
    /// </summary>
    /// <param name="groups">The groups.</param>
    /// <returns>The dependencies.</returns>
    private static List<NuspecDependency> Union(IEnumerable<NuspecDependencyGroup> groups)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return [.. groups.SelectMany(g => g.Dependencies).Where(d => seen.Add(d.Id))];
    }

    /// <summary>
    ///     The state of one run of the detector: the nodes it created, by package id, and the folder of each.
    /// </summary>
    /// <param name="state">The state of the generation run.</param>
    /// <param name="detector">The name of the detector.</param>
    /// <param name="maxFiles">The largest number of files that is listed for one package.</param>
    private sealed class Run(DetectionState state, string detector, int maxFiles)
    {
        /// <summary>
        ///     Gets whether an entry of a file that was read had to be skipped.
        /// </summary>
        public bool EntriesSkipped { get; private set; }

        /// <summary>
        ///     The nodes by package id (listed first, then walked), without regard to case.
        /// </summary>
        private readonly Dictionary<string, DependencyNode> _byId = [with(StringComparer.OrdinalIgnoreCase)];

        /// <summary>
        ///     The folder of the packages and the framework that each node that the detector read belongs to, by node key.
        /// </summary>
        private readonly Dictionary<string, (string? Folder, List<string?> Frameworks)> _origin = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The keys of the nodes that were put in the queue, so that each is read once.
        /// </summary>
        private readonly HashSet<string> _queued = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The nodes that the detector created and whose dependencies are still to be read, in order.
        /// </summary>
        private readonly Queue<DependencyNode> _queue = new();

        /// <summary>
        ///     The names of the folders inside a folder of packages, by folder.
        /// </summary>
        private readonly Dictionary<string, IReadOnlyList<string>> _folderNames = [with(PackageFolderTrust.PathComparer)];

        /// <summary>
        ///     The keys of the nodes that this run created.
        /// </summary>
        private readonly HashSet<string> _created = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The keys of the nodes that an entry of a file has been seen for.
        /// </summary>
        private readonly HashSet<string> _listed = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     Reads one file and records its entries as nodes.
        /// </summary>
        /// <param name="path">The path of the <c>packages.config</c> file.</param>
        /// <returns>True when the file was read.</returns>
        public bool AddFile(string path)
        {
            var file = PackagesConfigFile.Read(path, state.Diagnostics);
            if (file == null)
            {
                return false;
            }

            EntriesSkipped |= file.SkippedEntries > 0;

            var folder = PackagesFolderLocator.Locate(path, state.Options.PackagesDirectory, state.Diagnostics);
            if (folder == null && file.Entries.Count > 0 && GenerationEngine.Clean(state.Options.PackagesDirectory) == null)
            {
                state.Diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, path + " (no folder of packages was found; name it with the packages directory option)");
            }

            // Direct: the entries that a person installed, else every entry of the file (decision D35)
            var anyInstalled = file.Entries.Any(e => e.UserInstalled);
            foreach (var entry in file.Entries)
            {
                AddEntry(entry, folder, !anyInstalled || entry.UserInstalled);
            }

            return true;
        }

        /// <summary>
        ///     Reads the nuspec of every package that was recorded and walks its dependencies into the folder of the
        ///     packages.
        /// </summary>
        public void Walk()
        {
            while (_queue.Count > 0)
            {
                ReadDependencies(_queue.Dequeue());
            }
        }

        /// <summary>
        ///     Records one entry of a file as a node.
        /// </summary>
        /// <param name="entry">The entry.</param>
        /// <param name="folder">The folder of the packages, or null.</param>
        /// <param name="direct">Whether the entry is a direct dependency.</param>
        private void AddEntry(PackagesConfigEntry entry, string? folder, bool direct)
        {
            var version = NuGetVersion.Normalize(entry.Version);
            var key = NodeKey(entry.Id, version);
            if (!state.Nodes.TryGetValue(key, out var existing))
            {
                var node = Create(entry.Id, entry.Version, version, folder == null ? null : FindFolder(folder, entry.Id, entry.Version, version), listed: true);
                state.Nodes[key] = node;
                _created.Add(key);
                existing = node;
            }

            // The dependencies of the package are read whichever detector made the node, and for every framework that
            // an entry lists it for
            if (!_origin.TryGetValue(key, out var origin))
            {
                origin = (folder, []);
                _origin[key] = origin;
            }

            if (!origin.Frameworks.Contains(entry.TargetFramework))
            {
                origin.Frameworks.Add(entry.TargetFramework);
            }

            if (_queued.Add(key))
            {
                _queue.Enqueue(existing);
            }

            existing.Detectors.Add(detector);
            existing.Direct |= direct;
            if (_created.Contains(key))
            {
                // The package is a development dependency when the entry or its nuspec says so; with several entries
                // it ships when one of them says that it ships
                var development = entry.DevelopmentDependency || existing.Metadata?.Nuspec?.DevelopmentDependency == true;
                if (_listed.Add(key))
                {
                    existing.DevelopmentDependency = development;
                    existing.ShipsByDeclaration = direct && !development;
                }
                else
                {
                    existing.DevelopmentDependency &= development;
                    existing.ShipsByDeclaration |= direct && !development;
                }
            }

            if (entry.TargetFramework != null)
            {
                existing.Frameworks.Add(AssetsFile.NormalizeFramework(entry.TargetFramework));
            }

            _byId.TryAdd(entry.Id, existing);
        }

        /// <summary>
        ///     Creates the node of a package from its folder: the metadata, the files and the hash of the retained
        ///     package.
        /// </summary>
        /// <param name="id">The package id.</param>
        /// <param name="versionText">The version text.</param>
        /// <param name="version">The normalized version.</param>
        /// <param name="found">The metadata of the package folder, or null when the package folder is not there.</param>
        /// <param name="listed">True for an entry of a file, false for a package that was only found by a dependency.</param>
        /// <returns>The node; without metadata when the package folder is not there.</returns>
        private DependencyNode Create(string id, string versionText, string version, PackageMetadata? found, bool listed)
        {
            var node = new DependencyNode { Key = NodeKey(id, version), Id = id, Version = version };
            if (found == null)
            {
                node.Library = new AssetsLibrary(id, versionText, false, null, null, []);
                node.DependencyCompleteness = Completeness.Unknown;
                if (listed)
                {
                    state.Diagnostics.Add("SBM3003", id + " " + versionText);
                }

                return node;
            }

            node.Metadata = found;
            var files = ListFiles(found.Folder, id, out var truncated);
            node.Library = new AssetsLibrary(id, versionText, false, HashOfRetainedPackage(found.Folder), found.Folder.Relative.Replace('\\', '/'), files);
            if (truncated)
            {
                // A cut-off listing is not the whole payload, so what the package shows is not the whole truth
                node.DependencyCompleteness = Completeness.Unknown;
            }

            return node;
        }

        /// <summary>
        ///     Finds the folder of a listed package and reads its metadata.
        /// </summary>
        /// <param name="folder">The folder of the packages.</param>
        /// <param name="id">The package id.</param>
        /// <param name="versionText">The listed version text.</param>
        /// <param name="version">The normalized listed version.</param>
        /// <returns>The metadata, or null when no folder holds the listed package.</returns>
        private PackageMetadata? FindFolder(string folder, string id, string versionText, string version)
        {
            var names = Names(folder);
            foreach (var wanted in new[] { id + "." + versionText, id + "." + version })
            {
                if (Match(names, wanted) is { } versioned && Metadata(folder, id, versionText, versioned) is { } metadata)
                {
                    return metadata;
                }
            }

            if (Match(names, id) is { } plain)
            {
                var metadata = Metadata(folder, id, versionText, plain);
                if (metadata?.Nuspec is { Version.Length: > 0 } nuspec &&
                    string.Equals(NuGetVersion.Normalize(nuspec.Version), version, StringComparison.OrdinalIgnoreCase))
                {
                    return metadata;
                }

                if (metadata != null)
                {
                    state.Diagnostics.Add("SBM3037", id + " (the folder " + plain + " holds " + (metadata.Nuspec?.Version ?? "an unknown version") + ", the file lists " + versionText + ")");
                }
            }

            return null;
        }

        /// <summary>
        ///     Reads the dependencies of a node from its nuspec and records the edges.
        /// </summary>
        /// <param name="node">The node.</param>
        private void ReadDependencies(DependencyNode node)
        {
            var (folder, frameworks) = _origin[node.Key];
            if (node.Metadata?.Nuspec is not { } nuspec)
            {
                // A node that another detector made keeps what that detector said about its dependencies
                if (_created.Contains(node.Key))
                {
                    node.DependencyCompleteness = Completeness.Unknown;
                }

                return;
            }

            // The dependencies of every framework that an entry lists, each package id once (the first range wins)
            var dependencies = new List<NuspecDependency>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var combined = false;
            foreach (var framework in frameworks)
            {
                var (selected, together) = SelectDependencies(nuspec, framework);
                combined |= together;
                dependencies.AddRange(selected.Where(d => seen.Add(d.Id)));
            }

            var complete = !combined;
            if (combined)
            {
                state.Diagnostics.Add("SBM3038", node.Id);
            }

            foreach (var dependency in dependencies.Where(d => PackagesConfigFile.IsPackageId(d.Id)))
            {
                var child = ResolveChild(node, folder, frameworks, dependency, ref complete);
                node.Children.Add(child.Key);
            }

            if (!complete)
            {
                node.DependencyCompleteness = Completeness.Unknown;
            }
        }

        /// <summary>
        ///     Resolves a dependency of a node to a node: one that is recorded already, an installed package, or an
        ///     unresolved one.
        /// </summary>
        /// <param name="node">The dependent node.</param>
        /// <param name="folder">The folder of the packages of the dependent, or null.</param>
        /// <param name="frameworks">The frameworks of the dependent's entries, which its dependencies inherit.</param>
        /// <param name="dependency">The dependency.</param>
        /// <param name="complete">Set to false when the dependency is unresolved and was not recorded before.</param>
        /// <returns>The node of the dependency.</returns>
        private DependencyNode ResolveChild(DependencyNode node, string? folder, List<string?> frameworks, NuspecDependency dependency, ref bool complete)
        {
            if (_byId.TryGetValue(dependency.Id, out var child))
            {
                if (NuGetVersion.TryParse(child.Version, out var present) && !NuGetVersion.Satisfies(dependency.Range, present))
                {
                    state.Diagnostics.Add("SBM3014", dependency.Id + " " + child.Version + " (" + node.Id + " needs " + dependency.Range + ")");
                }

                return child;
            }

            child = FindInstalled(folder, frameworks, dependency);
            if (child == null)
            {
                child = Unresolved(dependency);
                complete = false;
            }

            return child;
        }

        /// <summary>
        ///     Finds a dependency among the installed packages: the folders <c>{id}.{version}</c> and <c>{id}</c>, at the
        ///     lowest version that the range allows.
        /// </summary>
        /// <param name="folder">The folder of the packages of the dependent, or null.</param>
        /// <param name="frameworks">The frameworks of the dependent's entries, which its dependencies inherit.</param>
        /// <param name="dependency">The dependency.</param>
        /// <returns>The node, or null when no folder holds an applicable version.</returns>
        private DependencyNode? FindInstalled(string? folder, List<string?> frameworks, NuspecDependency dependency)
        {
            if (folder == null)
            {
                return null;
            }

            (string Name, NuGetVersion Version, PackageMetadata? Metadata)? best = null;
            foreach (var name in Names(folder))
            {
                var version = CandidateVersion(folder, dependency, name, out var metadata);
                if (version != null && NuGetVersion.Satisfies(dependency.Range, version) && (best == null || version.CompareTo(best.Value.Version) < 0))
                {
                    best = (name, version, metadata);
                }
            }

            if (best == null)
            {
                return null;
            }

            var text = best.Value.Version.ToNormalizedString();
            var key = NodeKey(dependency.Id, text);
            if (!state.Nodes.TryGetValue(key, out var node))
            {
                var metadata = best.Value.Metadata ?? Metadata(folder, dependency.Id, text, best.Value.Name);
                node = Create(dependency.Id, text, text, metadata, listed: false);
                node.DevelopmentDependency = node.Metadata?.Nuspec?.DevelopmentDependency == true;
                state.Nodes[key] = node;
                _created.Add(key);
                _origin[key] = (folder, [.. frameworks]);
                _queued.Add(key);
                _queue.Enqueue(node);
            }

            node.Detectors.Add(detector);
            _byId.TryAdd(dependency.Id, node);
            return node;
        }

        /// <summary>
        ///     Gets the version that a folder of packages holds for a dependency: the version in the name of the
        ///     <c>{id}.{version}</c> folder, or the version that the nuspec of the <c>{id}</c> folder declares.
        /// </summary>
        /// <param name="folder">The folder of the packages.</param>
        /// <param name="dependency">The dependency.</param>
        /// <param name="name">The name of a subfolder.</param>
        /// <param name="metadata">Receives the metadata of the <c>{id}</c> folder that was read, else null.</param>
        /// <returns>The version, or null when the subfolder is not a folder of the dependency or has no usable version.</returns>
        private NuGetVersion? CandidateVersion(string folder, NuspecDependency dependency, string name, out PackageMetadata? metadata)
        {
            metadata = null;
            if (string.Equals(name, dependency.Id, StringComparison.OrdinalIgnoreCase))
            {
                metadata = Metadata(folder, dependency.Id, string.Empty, name);
                return metadata?.Nuspec is { Version.Length: > 0 } nuspec && NuGetVersion.TryParse(nuspec.Version, out var declared)
                    ? declared
                    : null;
            }

            return name.Length > dependency.Id.Length + 1 &&
                   name.StartsWith(dependency.Id + ".", StringComparison.OrdinalIgnoreCase) &&
                   NuGetVersion.TryParse(name.Substring(dependency.Id.Length + 1), out var parsed)
                ? parsed
                : null;
        }

        /// <summary>
        ///     Creates the node of a dependency that no folder holds: no version, the range, unknown completeness.
        /// </summary>
        /// <param name="dependency">The dependency.</param>
        /// <returns>The node.</returns>
        private DependencyNode Unresolved(NuspecDependency dependency)
        {
            var key = dependency.Id.ToLowerInvariant() + "/";
            if (!state.Nodes.TryGetValue(key, out var node))
            {
                node = new DependencyNode
                {
                    Key = key,
                    Id = dependency.Id,
                    Library = new AssetsLibrary(dependency.Id, string.Empty, false, null, null, []),
                    Unresolved = true,
                    UnresolvedRange = dependency.Range,
                    DependencyCompleteness = Completeness.Unknown,
                };
                node.Detectors.Add(detector);
                state.Nodes[key] = node;
                state.Diagnostics.Add("SBM3003", dependency.Id + (dependency.Range?.Trim() is { Length: > 0 } range ? " " + range : string.Empty));
            }

            _byId.TryAdd(dependency.Id, node);
            return node;
        }

        /// <summary>
        ///     Gets the names of the folders of a folder of packages, once.
        /// </summary>
        /// <param name="folder">The folder of the packages.</param>
        /// <returns>The names in ordinal order.</returns>
        private IReadOnlyList<string> Names(string folder)
        {
            if (!_folderNames.TryGetValue(folder, out var names))
            {
                names = ConfinedFiles.ListSubfolders(PackageFolder.Of(folder), state.Access);
                _folderNames[folder] = names;
            }

            return names;
        }

        /// <summary>
        ///     Finds a folder name, exactly and then without regard to case.
        /// </summary>
        /// <param name="names">The names.</param>
        /// <param name="wanted">The wanted name.</param>
        /// <returns>The name, or null.</returns>
        private static string? Match(IReadOnlyList<string> names, string wanted) =>
            names.FirstOrDefault(n => string.Equals(n, wanted, StringComparison.Ordinal)) ??
            names.FirstOrDefault(n => string.Equals(n, wanted, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        ///     Reads the metadata of a package folder.
        /// </summary>
        /// <param name="folder">The folder of the packages.</param>
        /// <param name="id">The package id.</param>
        /// <param name="versionText">The version text.</param>
        /// <param name="name">The name of the package folder.</param>
        /// <returns>The metadata, or null when the folder cannot be read.</returns>
        private PackageMetadata? Metadata(string folder, string id, string versionText, string name) =>
            PackageMetadataResolver.Resolve([folder], new AssetsLibrary(id, versionText, false, null, name, []), state.Access);

        /// <summary>
        ///     Lists the files of a package, leaving out what is not part of its content: the nuspec, the retained package
        ///     and the parts of the package format.
        /// </summary>
        /// <param name="folder">The package folder.</param>
        /// <param name="id">The package id, for the report.</param>
        /// <param name="truncated">Receives true when a limit cut the listing short.</param>
        /// <returns>The package-relative paths in ordinal order.</returns>
        private List<string> ListFiles(PackageFolder folder, string id, out bool truncated)
        {
            // One bounded walk of the whole package folder, so the limits hold at every level, the root included
            var files = ConfinedFiles.FindFiles(folder, ".", _ => true, new WalkLimits(MaxDepth, maxFiles, maxFiles * (MaxVisited / MaxFiles)), out truncated, state.Access)
                .Where(IsContent)
                .ToList();
            if (truncated)
            {
                state.Diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, id + " (the list of the files of the package was cut off at " + maxFiles + " files or " + MaxDepth + " folder levels)");
            }

            files.Sort(StringComparer.Ordinal);
            return files;
        }

        /// <summary>
        ///     Checks whether a path of a package is content: not the nuspec, the retained package or a part of the
        ///     package format.
        /// </summary>
        /// <param name="path">The package-relative path.</param>
        /// <returns>True for content.</returns>
        private static bool IsContent(string path)
        {
            if (path.StartsWith("_rels/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("package/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Only the files at the root can be the nuspec, the retained package or a part of the package format
            return path.Contains('/') ||
                   (!path.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase) &&
                    !path.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase) &&
                    !path.EndsWith(".nupkg.sha512", StringComparison.OrdinalIgnoreCase) &&
                    !path.EndsWith(".nupkg.metadata", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(path, "[Content_Types].xml", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        ///     Computes the SHA-512 of the package file that the restore keeps in the package folder.
        /// </summary>
        /// <param name="folder">The package folder.</param>
        /// <returns>The base64 hash, or null when the folder holds no package file.</returns>
        private string? HashOfRetainedPackage(PackageFolder folder)
        {
            var package = ConfinedFiles.ListFiles(folder, state.Access).FirstOrDefault(n => n.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase));
            return package == null
                ? null
                : ConfinedFiles.ReadFile(folder, package, stream =>
                {
                    using var sha = SHA512.Create();
                    return Convert.ToBase64String(sha.ComputeHash(stream));
                }, state.Access);
        }

        /// <summary>
        ///     Gets the key of a graph node.
        /// </summary>
        /// <param name="id">The id.</param>
        /// <param name="version">The normalized version.</param>
        /// <returns>The lowercase id and version.</returns>
        private static string NodeKey(string id, string version) => id.ToLowerInvariant() + "/" + version.ToLowerInvariant();
    }
}
