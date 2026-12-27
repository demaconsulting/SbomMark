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

using System.Text.RegularExpressions;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The standard detector <c>project-assets</c> (decision D31): the restore graph of the bound
///     <c>project.assets.json</c> files with the project references of the packaged project (decisions D20 and D28).
/// </summary>
/// <remarks>
///     It builds the graph nodes with the package metadata of the trusted package folders; the engine classifies them
///     (decision D6) and turns them into components. Every node records this detector as its provenance. Stateless.
/// </remarks>
internal sealed partial class AssetsDetector : IDetector
{
    /// <inheritdoc />
    public string Name => GenerationProperties.ProjectAssetsDetector;

    /// <inheritdoc />
    public void Detect(DetectionState state)
    {
        var options = state.Options;
        var trusted = PackageFolderTrust.TrustedFolders(options.PackageFolders);
        var reportedFolders = new HashSet<string>(PackageFolderTrust.PathComparer);
        foreach (var binding in options.Assets.Where(b => b.TargetFrameworks.Count > 0 || state.InferTargetFramework))
        {
            DetectBinding(state, binding, trusted, reportedFolders);
        }
    }

    /// <summary>
    ///     Adds the targets of one assets file binding to the graph.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="binding">The binding of the assets file.</param>
    /// <param name="trusted">The package folders of the NuGet configuration that may be read.</param>
    /// <param name="reportedFolders">The package folders of assets files that were refused and reported already.</param>
    private void DetectBinding(
        DetectionState state,
        SbomAssetsBinding binding,
        IReadOnlyList<string> trusted,
        HashSet<string> reportedFolders)
    {
        var options = state.Options;
        var diagnostics = state.Diagnostics;
        var file = AssetsFile.Read(binding.Path, diagnostics);
        if (file == null)
        {
            return;
        }

        var frameworks = FrameworksOf(binding, file, diagnostics);
        if (frameworks == null)
        {
            return;
        }

        state.FirstAssets ??= binding.Bundled ? null : file;
        if (file.ProjectName is { Length: > 0 } projectName && !binding.Bundled)
        {
            state.OwnNames.Add(projectName);
        }

        // Only the package folders of the NuGet configuration are read; the others of the file are refused (SBM3021)
        var folders = PackageFolderTrust.Select(
            file.PackageFolders,
            trusted,
            options.TrustAssetsPackageFolders,
            reportedFolders,
            diagnostics);

        foreach (var framework in frameworks)
        {
            var entries = file.FindTarget(framework, binding.RuntimeIdentifier);
            if (entries == null)
            {
                diagnostics.Add("SBM3002", binding.Path + " (no target " + framework +
                                                                       (string.IsNullOrEmpty(binding.RuntimeIdentifier) ? string.Empty : "/" + binding.RuntimeIdentifier) + ")");
                continue;
            }

            Ingest(state, new BoundTarget(file, binding.Path, framework, entries), folders, binding.Bundled ? file.ProjectName : null);
        }
    }

    /// <summary>
    ///     Gets the target frameworks to read for a binding.
    /// </summary>
    /// <param name="binding">The binding of the assets file.</param>
    /// <param name="file">The assets file.</param>
    /// <param name="diagnostics">Receives SBM3002 when the binding names no framework and the file has no single one.</param>
    /// <returns>The frameworks, or null when none can be chosen.</returns>
    /// <remarks>
    ///     A folder or an installer has no package whose frameworks name the binding (decision D45): a file with one
    ///     target needs none, so that the property of a WiX project is just the file.
    /// </remarks>
    private static IReadOnlyList<string>? FrameworksOf(SbomAssetsBinding binding, AssetsFile file, DiagnosticList diagnostics)
    {
        if (binding.TargetFrameworks.Count > 0)
        {
            return binding.TargetFrameworks;
        }

        var single = file.SingleFramework(binding.RuntimeIdentifier);
        if (single == null)
        {
            diagnostics.Add("SBM3002", binding.Path + " (no target framework is named and the file does not have exactly one" +
                                                                   (string.IsNullOrEmpty(binding.RuntimeIdentifier) ? string.Empty : " for " + binding.RuntimeIdentifier) + ")");
            return null;
        }

        return [single];
    }

    /// <summary>
    ///     Adds one bound target to the graph.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="target">The bound target.</param>
    /// <param name="packageFolders">The package folders of the file that may be read.</param>
    /// <param name="bundledProject">
    ///     The name of the project that the file belongs to when the package bundles that project's output (the file
    ///     is bound with <see cref="SbomAssetsBinding.Bundled"/>), else null.
    /// </param>
    private void Ingest(
        DetectionState state,
        BoundTarget target,
        IReadOnlyList<string> packageFolders,
        string? bundledProject)
    {
        var subjectId = state.SubjectId;
        var usable = target.Entries.Where(e => !string.Equals(e.Name, subjectId, StringComparison.OrdinalIgnoreCase)).ToList();
        var byName = new Dictionary<string, AssetsTargetEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in usable)
        {
            byName.TryAdd(entry.Name, entry);
        }

        var referenced = new HashSet<string>(usable.SelectMany(e => e.Dependencies.Keys), StringComparer.OrdinalIgnoreCase);
        var directPackages = target.File.DirectPackages(target.Framework);
        var implicitPackages = target.File.ImplicitPackages(target.Framework);
        var directProjects = target.File.DirectProjects(target.Framework);
        var noDirectInfo = directPackages.Count == 0 && directProjects.Count == 0;

        foreach (var entry in usable)
        {
            var node = GetOrCreateNode(state, target.File, packageFolders, entry);
            RecordEntry(state, node, entry, target.Framework, byName);

            // A direct package is either added by the SDK or referenced by the project itself; the classifier leaves
            // out only what the SDK adds and no reference of the project needs (decision D75)
            if (!entry.IsProject && directPackages.Contains(entry.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (implicitPackages.Contains(entry.Name, StringComparer.OrdinalIgnoreCase))
                {
                    node.AutoReferenced = true;
                }
                else
                {
                    node.ExplicitReference = true;
                }
            }

            // The packaged project references a package directly when its framework lists it, and a project when its
            // restore data does or when nothing else depends on it; the graph of a bundled project hangs beneath that
            // project instead, which the packaged project contains
            var isRoot = !referenced.Contains(entry.Name);
            node.Direct |= bundledProject == null && IsDirectForSubject(entry, directPackages, directProjects, isRoot, noDirectInfo);
        }

        if (bundledProject != null && !string.Equals(bundledProject, subjectId, StringComparison.OrdinalIgnoreCase))
        {
            AddBundledProject(state, target with { Entries = usable }, bundledProject, directPackages, directProjects);
        }
    }

    /// <summary>
    ///     Gets the graph node of an entry of the target, and creates it with the metadata of its package folder when
    ///     no earlier target recorded it.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="file">The assets file.</param>
    /// <param name="packageFolders">The package folders of the file that may be read.</param>
    /// <param name="entry">The entry of the target.</param>
    /// <returns>The node, which is recorded in the graph.</returns>
    private static DependencyNode GetOrCreateNode(
        DetectionState state,
        AssetsFile file,
        IReadOnlyList<string> packageFolders,
        AssetsTargetEntry entry)
    {
        var key = NodeKey(entry.Name, entry.Version);
        if (state.Nodes.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var library = file.Libraries.TryGetValue(entry.Name + "/" + entry.Version, out var found)
            ? found
            : new AssetsLibrary(entry.Name, entry.Version, entry.IsProject, null, null, []);
        var node = new DependencyNode
        {
            Key = key,
            Id = entry.Name,
            Version = NuGetVersion.Normalize(entry.Version),
            Library = library,
        };
        if (!entry.IsProject)
        {
            node.Metadata = ResolveMetadata(state, packageFolders, library, entry.Name);
        }

        state.Nodes[key] = node;
        return node;
    }

    /// <summary>
    ///     Reads the metadata of the package folder of a library, and reports SBM3003 when the entry or the folder is
    ///     not usable.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="packageFolders">The package folders of the file that may be read.</param>
    /// <param name="library">The library of the entry.</param>
    /// <param name="name">The package id of the entry, for the report.</param>
    /// <returns>The metadata, or null when there is none to use.</returns>
    private static PackageMetadata? ResolveMetadata(
        DetectionState state,
        IReadOnlyList<string> packageFolders,
        AssetsLibrary library,
        string name)
    {
        if (!IsSafeEntry(library))
        {
            // The id, version and path come from the assets file, which is untrusted: a name that is not a package id
            // and version, or a path that is not exactly the folder of that package, could make the run read and
            // attribute another package folder
            state.Diagnostics.Add("SBM3003", name + " (the id, version or path in the assets file is not valid)");
            return null;
        }

        var metadata = PackageMetadataResolver.Resolve(packageFolders, library, state.Access);
        if (metadata == null)
        {
            state.Diagnostics.Add("SBM3003", name);
            return null;
        }

        if (!NuspecMatches(metadata.Nuspec, library))
        {
            state.Diagnostics.Add("SBM3003", name + " (the nuspec of the package folder names another package or version)");
            return null;
        }

        return metadata;
    }

    /// <summary>
    ///     Records what one entry of the target adds to its node: the detector, the framework, the assemblies, the
    ///     names of the project's own assemblies and the children.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="node">The node of the entry.</param>
    /// <param name="entry">The entry of the target.</param>
    /// <param name="framework">The target framework.</param>
    /// <param name="byName">The entries of the target by name.</param>
    private void RecordEntry(
        DetectionState state,
        DependencyNode node,
        AssetsTargetEntry entry,
        string framework,
        Dictionary<string, AssetsTargetEntry> byName)
    {
        node.Detectors.Add(Name);
        node.CompilesContent |= entry.CompilesContent;
        node.Frameworks.Add(framework);
        foreach (var assembly in entry.AssemblyFiles)
        {
            var assemblyFile = assembly.Substring(assembly.LastIndexOfAny(['/', '\\']) + 1);
            node.AssemblyNames.Add(assemblyFile);

            // A bundled project reference names its real output assemblies in its restore entry, so a custom
            // AssemblyName of the referenced project is its own binary too
            if (entry.IsProject)
            {
                state.OwnNames.Add(Path.GetFileNameWithoutExtension(assemblyFile));
            }
        }

        if (entry.IsProject)
        {
            state.OwnNames.Add(entry.Name);
        }

        foreach (var child in entry.Dependencies.Keys
                     .Select(dependencyId => byName.TryGetValue(dependencyId, out var found) ? found : null)
                     .OfType<AssetsTargetEntry>())
        {
            node.Children.Add(NodeKey(child.Name, child.Version));
        }
    }

    /// <summary>
    ///     Checks whether the packaged project references an entry of the restore graph directly: a project when its
    ///     restore data names it or nothing else depends on it, a package when its framework lists it or, without any
    ///     direct information, when nothing else depends on it.
    /// </summary>
    /// <param name="entry">The entry of the target.</param>
    /// <param name="directPackages">The packages that the framework lists.</param>
    /// <param name="directProjects">The projects that the restore data names.</param>
    /// <param name="isRoot">True when no other entry depends on the entry.</param>
    /// <param name="noDirectInfo">True when the file has no direct packages and no direct projects.</param>
    /// <returns>True when the entry is a direct dependency of the packaged project.</returns>
    private static bool IsDirectForSubject(
        AssetsTargetEntry entry,
        IReadOnlyList<string> directPackages,
        IReadOnlyList<string> directProjects,
        bool isRoot,
        bool noDirectInfo)
    {
        if (entry.IsProject)
        {
            return directProjects.Contains(entry.Name, StringComparer.OrdinalIgnoreCase) || isRoot;
        }

        return directPackages.Contains(entry.Name, StringComparer.OrdinalIgnoreCase) || (noDirectInfo && isRoot);
    }

    /// <summary>
    ///     Adds the project that a package bundles as a project node (decision D28): the packaged project contains it,
    ///     it owns the assemblies of its own name, and the direct dependencies of its restore graph hang beneath it.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="target">The bound target of the bundled project, with the entries without the subject.</param>
    /// <param name="name">The project name.</param>
    /// <param name="directPackages">The packages that the project references directly.</param>
    /// <param name="directProjects">The projects that the project references directly.</param>
    /// <remarks>
    ///     The restore graph does not list the project that it belongs to, so the node is created here. Its version is
    ///     the one that the restore recorded; a published project takes the version of the build when that is the
    ///     default <c>0.0.0</c> (see <see cref="SbomGenerationOptions.PublishedProjects"/>). The assemblies that it owns
    ///     are <c>name.dll</c>, <c>name.exe</c> and the apphost without an extension.
    /// </remarks>
    private void AddBundledProject(
        DetectionState state,
        BoundTarget target,
        string name,
        IReadOnlyList<string> directPackages,
        IReadOnlyList<string> directProjects)
    {
        var file = target.File;
        var version = file.ProjectVersion is { Length: > 0 } text && NuGetVersion.TryParse(text, out _) ? text : "0.0.0";
        var key = NodeKey(name, version);
        if (!state.Nodes.TryGetValue(key, out var node))
        {
            node = new DependencyNode
            {
                Key = key,
                Id = name,
                Version = NuGetVersion.Normalize(version),
                Library = new AssetsLibrary(name, version, true, null, null, []),
            };
            state.Nodes[key] = node;
        }

        node.Detectors.Add(Name);
        node.Frameworks.Add(target.Framework);
        node.Direct = true;
        foreach (var own in BundledProjectNames(file, target.AssetsPath, name))
        {
            node.Aliases.Add(own);
            node.AssemblyNames.Add(own + ".dll");
            node.AssemblyNames.Add(own + ".exe");
            node.AssemblyNames.Add(own);
        }

        foreach (var entry in target.Entries.Where(e => e.IsProject
                     ? directProjects.Contains(e.Name, StringComparer.OrdinalIgnoreCase)
                     : directPackages.Contains(e.Name, StringComparer.OrdinalIgnoreCase)))
        {
            node.Children.Add(NodeKey(entry.Name, entry.Version));
        }
    }

    /// <summary>
    ///     Gets the names under which a bundled project ships its own assemblies: the project name of the restore data,
    ///     the name of its project file and its <c>AssemblyName</c>. The restore data names a packable project by its
    ///     package id, which is not the assembly name (a project <c>Contoso.Tool.csproj</c> with the package id
    ///     <c>Contoso.Platform.Tool</c> builds <c>Contoso.Tool.dll</c>).
    /// </summary>
    /// <param name="file">The assets file of the bundled project.</param>
    /// <param name="assetsPath">The path of the assets file, or null.</param>
    /// <param name="name">The project name of the restore data.</param>
    /// <returns>The distinct names, the project name first.</returns>
    /// <remarks>
    ///     The assets file is untrusted, so the project file is not found through its recorded path: it is the file of that
    ///     name in the folder above the <c>obj</c> folder of the assets file, which is where the restore wrote it. Only a
    ///     plain <c>AssemblyName</c> element of a file of at most 1 MiB is read, and a name that is not a plain file name
    ///     is ignored.
    /// </remarks>
    private static List<string> BundledProjectNames(AssetsFile file, string? assetsPath, string name)
    {
        var names = new List<string> { name };
        var projectPath = file.ProjectPath;
        if (projectPath == null || projectPath.Trim().Length == 0)
        {
            return names;
        }

        var projectFile = projectPath.Substring(projectPath.LastIndexOfAny(['/', '\\']) + 1);
        var stem = Path.GetFileNameWithoutExtension(projectFile);
        if (IsPlainName(stem) && !names.Contains(stem, StringComparer.OrdinalIgnoreCase))
        {
            names.Add(stem);
        }

        var declared = AssemblyNameOfProject(assetsPath, projectFile);
        if (declared != null && !names.Contains(declared, StringComparer.OrdinalIgnoreCase))
        {
            names.Add(declared);
        }

        return names;
    }

    /// <summary>
    ///     Reads the plain <c>AssemblyName</c> element of the project file of a bundled project.
    /// </summary>
    /// <param name="assetsPath">The path of the assets file, or null.</param>
    /// <param name="projectFile">The file name of the project file.</param>
    /// <returns>The name, or null when the project file is not found, too large, has none or an unusable one.</returns>
    private static string? AssemblyNameOfProject(string? assetsPath, string projectFile)
    {
        try
        {
            var objFolder = assetsPath == null ? null : Path.GetDirectoryName(Path.GetFullPath(assetsPath));
            var projectFolder = objFolder == null ? null : Path.GetDirectoryName(objFolder);
            if (projectFolder == null || !IsPlainName(projectFile) || !File.Exists(Path.Join(projectFolder, projectFile)))
            {
                return null;
            }

            var info = new FileInfo(Path.Join(projectFolder, projectFile));
            if (info.Length > 1024 * 1024)
            {
                return null;
            }

            var match = AssemblyNamePattern().Match(File.ReadAllText(info.FullName));
            return match.Success && IsPlainName(match.Groups[1].Value) ? match.Groups[1].Value : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or RegexMatchTimeoutException)
        {
            // The project file is only a second source of the name; the file name already gave one
            return null;
        }
    }

    /// <summary>
    ///     Gets the expression that finds the assembly name in a project file (source generated).
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(@"<AssemblyName>\s*([^<>\s]+)\s*</AssemblyName>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AssemblyNamePattern();

    /// <summary>
    ///     Checks that a text is a plain file name: letters, digits, dots, underscores, plus signs and hyphens.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True when the text is not empty and has no other character.</returns>
    private static bool IsPlainName(string text) =>
        text.Length is > 0 and <= 200 && text.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' or '+');

    /// <summary>
    ///     Checks the id, the version and the path of a package library of the untrusted assets file.
    /// </summary>
    /// <param name="library">The library.</param>
    /// <returns>
    ///     True when the name is a package id, the version is a package version and the path, when there is one, is
    ///     exactly <c>id/version</c> (without regard to case), so it cannot name another folder: it is not rooted, has
    ///     no <c>..</c> segment, no separator other than the one, and no invalid character.
    /// </returns>
    internal static bool IsSafeEntry(AssetsLibrary library)
    {
        if (!PackagesConfigFile.IsPackageId(library.Name) ||
            !NuGetVersion.TryParse(library.Version, out _) ||
            !library.Version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '+'))
        {
            return false;
        }

        if (library.Path == null)
        {
            return true;
        }

        var parts = library.Path.Split('/');
        return parts.Length == 2 &&
               string.Equals(parts[0], library.Name, StringComparison.OrdinalIgnoreCase) &&
               parts[1].All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '+') &&
               NuGetVersion.TryParse(parts[1], out _) &&
               string.Equals(NuGetVersion.Normalize(parts[1]), NuGetVersion.Normalize(library.Version), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Checks that the nuspec of a resolved package folder, when it names an id or a version, names the package.
    /// </summary>
    /// <param name="nuspec">The nuspec, or null.</param>
    /// <param name="library">The library of the assets file.</param>
    /// <returns>False when the nuspec names another package or another version.</returns>
    private static bool NuspecMatches(NuspecInfo? nuspec, AssetsLibrary library) =>
        nuspec == null || (NamesPackage(nuspec.Id, library.Name) && NamesVersion(nuspec.Version, library.Version));

    /// <summary>
    ///     Checks the id that a nuspec names: an absent id matches, any other must equal the id of the library.
    /// </summary>
    /// <param name="nuspecId">The id of the nuspec, or empty.</param>
    /// <param name="libraryName">The id of the library.</param>
    /// <returns>True when the nuspec names no id or the same id (without regard to case).</returns>
    private static bool NamesPackage(string nuspecId, string libraryName) =>
        nuspecId.Length == 0 || string.Equals(nuspecId, libraryName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Checks the version that a nuspec names: an absent version matches; a version that is not a package version
    ///     never matches (a decoy folder cannot pass with a garbage version), and any other must equal the version of
    ///     the library once both are normalized.
    /// </summary>
    /// <param name="nuspecVersion">The version of the nuspec, or empty.</param>
    /// <param name="libraryVersion">The version of the library.</param>
    /// <returns>True when the nuspec names no version or the same version.</returns>
    private static bool NamesVersion(string nuspecVersion, string libraryVersion)
    {
        if (nuspecVersion.Length == 0)
        {
            return true;
        }

        return NuGetVersion.TryParse(nuspecVersion, out _) &&
               string.Equals(NuGetVersion.Normalize(nuspecVersion), NuGetVersion.Normalize(libraryVersion), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Gets the key of a graph node.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="version">The version text.</param>
    /// <returns>The lowercase id and normalized version.</returns>
    private static string NodeKey(string id, string version) =>
        id.ToLowerInvariant() + "/" + NuGetVersion.Normalize(version).ToLowerInvariant();

    /// <summary>
    ///     One target of an assets file that is bound to the run.
    /// </summary>
    /// <param name="File">The assets file.</param>
    /// <param name="AssetsPath">The path of the assets file, from which a bundled project's own project file is found.</param>
    /// <param name="Framework">The target framework.</param>
    /// <param name="Entries">The entries of the target.</param>
    private sealed record BoundTarget(
        AssetsFile File,
        string? AssetsPath,
        string Framework,
        IReadOnlyList<AssetsTargetEntry> Entries);
}
