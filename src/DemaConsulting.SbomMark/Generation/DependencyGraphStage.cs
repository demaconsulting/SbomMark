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

using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The stage that both engines share (decision D33): it turns the graph that the detectors built and the payload
///     view of the subject (the entries of a package, a folder or an installer image) into the components,
///     relationships and files of the model, after one classification (decision D6).
/// </summary>
/// <remarks>
///     <para>
///         The package engine and the folder engine each read their own subject and run their own detectors; this stage
///         holds everything that does not depend on the kind of the subject: the classification of the graph nodes, the
///         components of packages, projects and unmatched dependencies, the payload files with their owners, the
///         relationships, the attribution of binaries (SBM3016), the merge of the detectors that run after the
///         classification and the combination of the plugin detections.
///     </para>
///     <para>
///         One instance serves one run and is not thread-safe. It never uses the network.
///     </para>
/// </remarks>
/// <param name="options">The options of the run.</param>
/// <param name="diagnostics">The diagnostics of the run.</param>
/// <param name="model">The model that the run builds.</param>
/// <param name="nodes">The graph by node key, which the detectors filled.</param>
/// <param name="access">The package folders that the run read with reduced file-access guarantees.</param>
/// <param name="licenses">The license resolver of the run.</param>
/// <param name="ownNames">The names of the subject's own assemblies, without regard to case.</param>
internal sealed class DependencyGraphStage(
    SbomGenerationOptions options,
    DiagnosticList diagnostics,
    SbomModel model,
    SortedDictionary<string, DependencyNode> nodes,
    FileAccessReport access,
    LicenseResolver licenses,
    HashSet<string> ownNames)
{
    /// <summary>
    ///     The start of the package URL of a NuGet package.
    /// </summary>
    private const string NuGetPurlPrefix = "pkg:nuget/";

    /// <summary>
    ///     The components by node key.
    /// </summary>
    private readonly Dictionary<string, Component> _components = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     The payload binaries that nothing attributed (SBM3016), in payload order; the caller reports them after the
    ///     decoration, which can still attribute some (decision D48).
    /// </summary>
    private readonly List<string> _unattributed = [];

    /// <summary>
    ///     The licenses that no rule resolved, by component; the caller reports them after the decoration, when the
    ///     final scope of each component is known (decision D50).
    /// </summary>
    private readonly List<UnresolvedLicense> _unresolvedLicenses = [];

    /// <summary>
    ///     The relationships already added, to keep each edge once.
    /// </summary>
    private readonly HashSet<string> _edges = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     The payload of the subject.
    /// </summary>
    private PayloadContent _payload = new();

    /// <summary>
    ///     The projects that are published in the same release, by id, each with the version that its entry names, or
    ///     null when the entry names none.
    /// </summary>
    private Dictionary<string, string?> _published = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     The subject component.
    /// </summary>
    private Component _subject = new();

    /// <summary>
    ///     Gets the components of the recorded graph nodes by node key; filled by <see cref="Build"/>.
    /// </summary>
    public IReadOnlyDictionary<string, Component> Components => _components;

    /// <summary>
    ///     Gets the payload binaries that no component accounts for, which the caller reports as SBM3016 once the
    ///     decoration has been applied; filled by <see cref="Build"/>.
    /// </summary>
    public IReadOnlyList<string> UnattributedBinaries => _unattributed;

    /// <summary>
    ///     Gets the licenses that could not be resolved, which the caller reports as SBM3004 or SBM3045 once the
    ///     decoration has been applied; filled by <see cref="Build"/>.
    /// </summary>
    public IReadOnlyList<UnresolvedLicense> UnresolvedLicenses => _unresolvedLicenses;

    /// <summary>
    ///     Records a component whose license no rule resolved, for the report that follows the decoration (decision D51).
    /// </summary>
    /// <param name="componentKey">The key of the component.</param>
    /// <param name="packageId">The package id or name, for the message.</param>
    public void AddUnresolvedLicense(string componentKey, string packageId) =>
        _unresolvedLicenses.Add(new UnresolvedLicense(componentKey, packageId));

    /// <summary>
    ///     Classifies the graph nodes against the payload (decision D6).
    /// </summary>
    /// <param name="payload">The payload view of the subject.</param>
    /// <param name="declaredIds">The package ids that the subject declares as dependencies.</param>
    public void Classify(PayloadContent payload, ISet<string> declaredIds)
    {
        _payload = payload;
        _published = ParsePublishedProjects(options.PublishedProjects, diagnostics);
        var decorations = options.GetAllDecorations();
        DependencyClassifier.Classify(
            nodes,
            payload,
            declaredIds,
            new HashSet<string>(_published.Keys, StringComparer.OrdinalIgnoreCase),
            new BuildOnlyPolicy(
                options.IncludeBuildDependencies,
                decorations.Count == 0
                    ? null
                    : node => decorations.Any(d => DecorationEngine.Names(d.Data, node.Id, node.Version))),
            diagnostics,
            access,
            new ExclusionPolicy(
                options.ExcludedPackages
                    .Select(id => id.Trim())
                    .Where(id => id.Length > 0)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase),
                options.ExcludeImplicitPackages));
    }

    /// <summary>
    ///     Creates the components of the classified graph, the files of the payload and the relationships, and
    ///     attributes the binaries of the payload.
    /// </summary>
    /// <param name="subject">The subject component, which is already in the model.</param>
    /// <param name="unmatched">The declared dependencies that no node satisfies; each becomes a component without a version.</param>
    /// <param name="fileOwners">
    ///     The components that own payload files by other evidence than the graph (the <c>*.deps.json</c> files of a
    ///     folder), by payload path, or null; a file that a graph node claims belongs to that node.
    /// </param>
    /// <param name="reportStaticLibraries">
    ///     True to report a static library outside the <c>lib/</c> folder like a binary (a package); a folder keeps its
    ///     static libraries as plain files, because they are ordinary products of a build.
    /// </param>
    public void Build(
        Component subject,
        IReadOnlyList<NuspecDependency> unmatched,
        IReadOnlyDictionary<string, Component>? fileOwners,
        bool reportStaticLibraries)
    {
        _subject = subject;
        foreach (var node in nodes.Values.Where(n => n.Included))
        {
            _components[node.Key] = CreateComponent(node);
        }

        var unmatchedComponents = unmatched.Select(CreateUnmatchedComponent).ToList();
        AddRelationships(unmatchedComponents, fileOwners);
        AttributeBinaries(fileOwners, reportStaticLibraries);

        // The bundled projects of this build state what the build knows about them, to be decided on the final graph
        // (decision D67)
        foreach (var node in nodes.Values.Where(n => n.Included && n.Role is ProjectRole.BundledInternal or ProjectRole.BundledPublished))
        {
            RecordBuiltStatements(_components[node.Key]);
        }
    }

    /// <summary>
    ///     Runs the detectors that merge into the model, once the dependencies are classified and their components and
    ///     relationships exist (decision D32).
    /// </summary>
    /// <param name="detectors">The detectors that run after the classification.</param>
    /// <param name="state">The state of the run.</param>
    public void RunPostClassificationDetectors(IEnumerable<IPostClassificationDetector> detectors, DetectionState state)
    {
        state.Model = model;
        state.NodeComponents = _components;
        state.AddEdge = AddEdge;
        foreach (var detector in detectors)
        {
            detector.Detect(state);
        }
    }

    /// <summary>
    ///     Joins the components of the plugin detectors to the model; the components of the standard detectors win
    ///     (decision D31).
    /// </summary>
    /// <param name="state">The state of the run, which holds the detections.</param>
    public void CombinePlugins(DetectionState state) =>
        DetectorCombiner.Combine(
            model,
            _subject,
            state.Detections,
            diagnostics,
            (from, to) => AddEdge(from, RelationshipKind.DependsOn, DependencyScope.Runtime, to));

    /// <summary>
    ///     Adds a relationship once.
    /// </summary>
    /// <param name="from">The source key.</param>
    /// <param name="kind">The relationship kind.</param>
    /// <param name="scope">The dependency scope, or null for contains.</param>
    /// <param name="to">The target key.</param>
    public void AddEdge(string from, RelationshipKind kind, DependencyScope? scope, string to)
    {
        if (from != to && _edges.Add(from + "|" + kind + "|" + to))
        {
            model.Relationships.Add(new Relationship(from, kind, scope, to));
        }
    }

    /// <summary>
    ///     Reports the components that have no resolvable version (SBM3017).
    /// </summary>
    public void ReportUnresolvedVersions()
    {
        foreach (var component in model.Components.Values.Where(c => c.Version == null &&
                                                                      !c.Properties.ContainsKey(GenerationProperties.VersionRange)))
        {
            diagnostics.Add("SBM3017", component.Name);
        }
    }

    /// <summary>
    ///     Creates the component of a graph node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The component.</returns>
    private Component CreateComponent(DependencyNode node)
    {
        Component component;
        if (node.IsProject)
        {
            component = CreateProjectComponent(node);
        }
        else if (node.Unresolved)
        {
            component = CreateUnresolvedComponent(node);
        }
        else
        {
            component = CreatePackageComponent(node);
        }
        component.DependencyCompleteness = node.DependencyCompleteness ?? Completeness.Complete;
        if (node.Frameworks.Count > 0)
        {
            component.Properties[GenerationProperties.TargetFrameworks] = string.Join(",", node.Frameworks);
        }

        // The provenance (decision D31): every detector that found the node
        if (node.Detectors.Count > 0)
        {
            component.Properties[GenerationProperties.Detector] = string.Join(",", node.Detectors);
        }

        model.Components[component.Key] = component;
        return component;
    }

    /// <summary>
    ///     Creates the component of a restored package from its package folder.
    /// </summary>
    /// <param name="node">The package node.</param>
    /// <returns>The component.</returns>
    private Component CreatePackageComponent(DependencyNode node)
    {
        var nuspec = node.Metadata?.Nuspec;
        var purlText = NuGetPurlPrefix + Uri.EscapeDataString(node.Id) + "@" + Uri.EscapeDataString(node.Version);
        // The feed is a qualifier only when it is a web address that is not nuget.org: a local folder, a file URI or a
        // UNC share would write a path of the build machine into a shipped SBOM, and credentials of a feed never belong
        // in it (decision D48)
        if (node.Metadata is { IsNuGetOrg: false, Source: { } source } && PublicFeedUrl(source) is { } feed)
        {
            purlText += "?repository_url=" + Uri.EscapeDataString(feed);
        }

        var purl = PackageUrl.Parse(purlText);
        var component = new Component
        {
            Key = purl.Key,
            Name = node.Id,
            Version = node.Version,
            Purl = purl.ToString(),
            FileName = PackageMetadataResolver.PackageFileName(node.Id, node.Version),
            Description = nuspec?.Description,
            Copyright = nuspec?.Copyright,
            Homepage = nuspec?.ProjectUrl,
            SourceRepository = nuspec?.RepositoryUrl,
        };
        component.Classification.Executable = false;
        component.Classification.Archive = true;
        component.Classification.Structured = true;

        // The supplier is inferred from the authors as a comma-and-space list (decisions D11 and D66)
        if (NuspecInfo.NormalizeAuthors(nuspec?.Authors) is { } authors)
        {
            component.Supplier = new Party { Name = authors, Source = ValueSource.Inferred };
            component.Manufacturer = new Party
            {
                Name = authors,
                Url = nuspec!.ProjectUrl ?? nuspec.RepositoryUrl,
                Source = ValueSource.Inferred,
            };
        }

        // The SHA-512 of the package file is the deployable hash (BSI)
        if (GenerationEngine.HexOfBase64(node.Library.Sha512) is { } sha512)
        {
            component.Hashes.TryAdd(HashAlgorithmId.Sha512, sha512);
            if (node.Metadata is { IsNuGetOrg: true })
            {
                component.Distribution = new DistributionRef { Url = PackageMetadataResolver.DistributionUrl(node.Id, node.Version) };
                component.Distribution.Hashes.TryAdd(HashAlgorithmId.Sha512, sha512);
            }
        }

        if (node.Metadata != null)
        {
            var directory = node.Metadata.Folder;
            var license = licenses.Resolve(
                nuspec,
                node.Id,
                path => PackageMetadataResolver.ReadFileText(directory, path, access),
                options.ConcludeFromDeclared,
                reportUnresolved: false);
            if (license.Unresolved)
            {
                // Reported after the decoration, by the final scope of the component (decision D50)
                _unresolvedLicenses.Add(new UnresolvedLicense(component.Key, node.Id));
            }

            component.DeclaredLicense = license.Declared;
            component.ConcludedLicense = license.Concluded;
            component.ConcludedProvenance = license.Provenance;

            // The notices of the code that the package redistributes (decision D25)
            if (node.Files.Count > 0 || node.Embedded || node.Linkage != null)
            {
                component.NoticeText = PackageMetadataResolver.ReadNoticeText(directory, access);
            }
        }

        if (node.Linkage != null)
        {
            component.Properties[GenerationProperties.Linkage] = node.Linkage;
            if (node.LinkageBasis != null)
            {
                component.Properties[GenerationProperties.LinkageBasis] = node.LinkageBasis;
            }
        }

        return component;
    }

    /// <summary>
    ///     Creates the component of a dependency that no package folder holds: no version, the range that the
    ///     dependent declared, and unknown completeness.
    /// </summary>
    /// <param name="node">The unresolved node.</param>
    /// <returns>The component.</returns>
    private static Component CreateUnresolvedComponent(DependencyNode node)
    {
        var purl = PackageUrl.Parse(NuGetPurlPrefix + Uri.EscapeDataString(node.Id));
        var component = new Component
        {
            Key = purl.Key,
            Name = node.Id,
            Purl = purl.ToString(),
        };
        if (node.UnresolvedRange is { } range && range.Trim().Length > 0)
        {
            component.Properties[GenerationProperties.VersionRange] = range;
        }

        return component;
    }

    /// <summary>
    ///     Creates the component of a project reference (decisions D28 and D68).
    /// </summary>
    /// <param name="node">The project node.</param>
    /// <returns>The first-party component; the license is the one of the project, see <see cref="SetProjectLicense"/>.</returns>
    private Component CreateProjectComponent(DependencyNode node)
    {
        var internalProject = node.Role == ProjectRole.BundledInternal;
        var version = internalProject ? _subject.Version : PublishedProjectVersion(node);
        var component = new Component
        {
            Name = node.Id,
            Version = version,
            Supplier = Clone(_subject.Supplier),
            Manufacturer = Clone(_subject.Manufacturer),
            SourceRepository = _subject.SourceRepository,
            Homepage = _subject.Homepage,
        };
        component.Properties[GenerationProperties.Provenance] = GenerationProperties.BuiltFromSource;
        if (internalProject)
        {
            // An internal project is not a published package, so it gets no NuGet purl; the generic purl of its name and
            // the release version gives it the unique identity that the minimum elements require (decision D51)
            var generic = PackageUrl.Parse("pkg:generic/" + Uri.EscapeDataString(node.Id) +
                                           (version == null ? string.Empty : "@" + Uri.EscapeDataString(version)));
            component.Key = generic.Key;
            component.Purl = generic.ToString();
        }
        else
        {
            var purl = PackageUrl.Parse(NuGetPurlPrefix + Uri.EscapeDataString(node.Id) +
                                        (version == null ? string.Empty : "@" + Uri.EscapeDataString(NuGetVersion.Normalize(version))));
            component.Key = purl.Key;
            component.Purl = purl.ToString();
            component.Version = version == null ? null : NuGetVersion.Normalize(version);

            // A published project is a package of this release: it is described like one until its own assembly is
            // the deployable form that ships (below)
            if (component.Version != null)
            {
                component.FileName = PackageMetadataResolver.PackageFileName(node.Id, component.Version);
                component.Classification.Executable = false;
                component.Classification.Archive = true;
                component.Classification.Structured = true;
            }
        }

        SetProjectLicense(component, node, internalProject);

        // The project ships in this package, so the assembly that it ships is its deployable form, whether the project is
        // published elsewhere or not (decisions D51 and D67)
        if (node.Role is ProjectRole.BundledInternal or ProjectRole.BundledPublished)
        {
            AddBinaryHashes(component, node);
        }

        return component;
    }

    /// <summary>
    ///     Gives the component of a project reference its license (decisions D28 and D68). A project that ships inside the
    ///     subject and is published nowhere else is part of the subject, so it has the license of the subject unless the
    ///     caller states one for it. A project that is published in the same release (a package that the subject depends
    ///     on, or a project that the subject bundles and the build publishes) is a package of its own with a license of
    ///     its own, which can differ from the one of the subject: the caller states it, and with no statement the license
    ///     is NOASSERTION and reported (SBM3004 or SBM3045 by the final scope), never the license of the subject. The
    ///     concluded license of such a project is its own too: the conclusion that its own decoration states (the entry
    ///     of the caller carries the decorations) is carried with the provenance of a decoration and the property
    ///     <see cref="GenerationProperties.ConcludedSource"/>, and the reviewed conclusions and the decorations of the
    ///     subject replace it.
    /// </summary>
    /// <param name="component">The component of the project; its key is set.</param>
    /// <param name="node">The project node.</param>
    /// <param name="internalProject">True for a project that is published nowhere else.</param>
    private void SetProjectLicense(Component component, DependencyNode node, bool internalProject)
    {
        var entry = LicenseResolver.FindProjectLicense(options.ProjectLicenses, node.Aliases.Prepend(node.Id));
        if (internalProject && entry == null)
        {
            component.DeclaredLicense = _subject.DeclaredLicense;
            component.ConcludedLicense = _subject.ConcludedLicense;
            component.ConcludedProvenance = _subject.ConcludedProvenance;
            return;
        }

        var license = licenses.ResolveProject(node.Id, entry, component.Version, component.Purl);
        if (license.Unresolved)
        {
            // Reported after the decoration, by the final scope of the component (decision D50)
            _unresolvedLicenses.Add(new UnresolvedLicense(component.Key, node.Id));
        }

        component.DeclaredLicense = license.Declared;
        component.ConcludedLicense = license.Concluded;
        component.ConcludedProvenance = license.Provenance;
        if (license.CarriedConclusion)
        {
            // The conclusion is the project's own; the reviewed conclusions and the decorations of the subject replace it
            // and remove the marker
            component.Properties[GenerationProperties.ConcludedSource] = GenerationProperties.ConcludedFromSiblingDecoration;
        }
    }

    /// <summary>
    ///     Gives a project component the hashes of its binary (decisions D51 and D67): the hashes of the one <c>.dll</c>
    ///     that the project owns in the payload, or of the identical copies of it (one per target framework folder). A
    ///     project that ships different assemblies (one per target framework) has no single hash, so its binaries keep
    ///     their hashes as files only. Only the assembly of the project counts, by its exact file name: the satellite
    ///     assemblies, the documentation and the symbols are not its deployable form.
    /// </summary>
    /// <param name="component">The component of the project.</param>
    /// <param name="node">The project node, whose payload files have been claimed.</param>
    private void AddBinaryHashes(Component component, DependencyNode node)
    {
        var binaries = _payload.Entries
            .Where(e => e.Content.IsBinary && e.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                        node.AssemblyNames.Contains(DependencyClassifier.LeafOf(e.Path)) &&
                        node.Files.Contains(e.Path, StringComparer.OrdinalIgnoreCase))
            .ToList();

        // One binary, or the same binary under several target frameworks of the package (a tool that rolls forward
        // copies the one assembly of a library into each framework folder), has one hash
        if (binaries.Count > 0 &&
            binaries.Select(b => b.Hashes[HashAlgorithmId.Sha512] ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1)
        {
            CarryAssemblyHashes(component, binaries[0].Path, binaries[0].Hashes, binaries[0].Content);
        }
    }

    /// <summary>
    ///     Gives a project component the hashes of the payload entry of its assembly, and describes the component as that
    ///     assembly, so that the file name and the hash describe the same bytes (decision D67): the name of the file and
    ///     the classification that the file entry has, with the payload as the source of the hashes.
    /// </summary>
    /// <param name="component">The component of the project.</param>
    /// <param name="path">The payload path of the assembly.</param>
    /// <param name="hashes">The hashes of the payload entry (every algorithm that it has).</param>
    /// <param name="content">The content classification of the payload entry.</param>
    internal static void CarryAssemblyHashes(Component component, string path, ContentHashes hashes, ContentClass content)
    {
        component.Hashes.AddMissing(hashes);
        component.FileName = DependencyClassifier.LeafOf(path);
        component.Classification.Executable = content.Executable;
        component.Classification.Archive = content.Archive;
        component.Classification.Structured = content.Structured;
        component.Properties[GenerationProperties.HashSource] = GenerationProperties.HashFromPayload;
    }

    /// <summary>
    ///     Records the completeness statements that the build makes about a bundled project of this build, to be decided on
    ///     the final graph (decision D67): the dependencies are complete on the basis of the restore graph (the project
    ///     component starts as complete when the graph is the evidence), and the contents on the basis of the payload, where
    ///     every file belongs to an owner and every binary that nobody owns is reported. The statements are not applied
    ///     here, because a plugin, a later detector or a decoration can still add something to the project; they are
    ///     decided by <see cref="EmbeddedSbomMerger.ApplyCarried"/>, the one decision of D63.
    /// </summary>
    /// <param name="component">The component of a first-party project, with its relationships and files.</param>
    /// <remarks>
    ///     Nothing is recorded for a component that is not a project of the build, that owns no payload file (it ships
    ///     nothing in this package), or that has a statement already. A component whose dependencies are unknown
    ///     (a <c>packages.config</c> flow) records no statement about them.
    /// </remarks>
    internal void RecordBuiltStatements(Component component)
    {
        if (component.Carried != null ||
            !component.Properties.TryGetValue(GenerationProperties.Provenance, out var provenance) ||
            provenance != GenerationProperties.BuiltFromSource)
        {
            return;
        }

        var owned = model.Relationships.Where(r => r.From == component.Key && r.Kind == RelationshipKind.Contains).Select(r => r.To).ToHashSet(StringComparer.Ordinal);
        if (owned.Count == 0)
        {
            return;
        }

        var dependencies = component.DependencyCompleteness;
        component.Carried = new CarriedCompleteness(
            dependencies,
            model.Relationships
                .Where(r => r.From == component.Key && r.Kind == RelationshipKind.DependsOn && model.Components.ContainsKey(r.To))
                .Select(r => r.To)
                .ToHashSet(StringComparer.Ordinal),
            Completeness.Complete,
            owned,
            CountsFiles: true,
            FromBuild: true);
        component.DependencyCompleteness = Completeness.Unknown;
    }

    /// <summary>
    ///     Gets the version of a published or packable project (decision D28): the version that an entry of
    ///     <see cref="SbomGenerationOptions.PublishedProjects"/> names, else the version of the restore data unless it is
    ///     the <c>0.0.0</c> that an unset project version has, else the version that the nuspec of the package declares
    ///     for the project (a packable sibling, decision D48), else, for a project that is published in the same
    ///     release, the version of the subject, because the projects of a release are built with one version and
    ///     a restore that ran before that version was set recorded the default.
    /// </summary>
    /// <param name="node">The project node.</param>
    /// <returns>The version, or null when it cannot be resolved.</returns>
    private string? PublishedProjectVersion(DependencyNode node)
    {
        var listed = _published.TryGetValue(node.Id, out var named);
        if (!listed && node.Aliases.FirstOrDefault(_published.ContainsKey) is { } alias)
        {
            listed = true;
            named = _published[alias];
        }

        if (named != null)
        {
            return named;
        }

        return ResolvedProjectVersion(node.Version) ?? NuspecVersionOf(node.Id) ?? (listed ? _subject.Version : null);
    }

    /// <summary>
    ///     Gets the version that the nuspec of the package declares for a dependency (a packable sibling project): the
    ///     lower bound of its range. The package of the release is packed with the release version, while the restore
    ///     that ran before it recorded the <c>0.0.0</c> of an unset project version.
    /// </summary>
    /// <param name="id">The package id of the dependency.</param>
    /// <returns>The version, or null when the nuspec declares none for the id or its range has no inclusive lower bound.</returns>
    private string? NuspecVersionOf(string id) =>
        _payload.Nuspec?.Dependencies
            .Where(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase))
            .Select(d => NuGetVersion.MinimumOf(d.Range))
            .FirstOrDefault(v => v != null && ResolvedProjectVersion(v) != null);

    /// <summary>
    ///     Splits the entries of <see cref="SbomGenerationOptions.PublishedProjects"/> into ids and optional versions.
    /// </summary>
    /// <param name="entries">The entries, each <c>id</c> or <c>id=version</c>.</param>
    /// <param name="diagnostics">Receives SBM3044 for an entry with no id or with a version that is not a package version.</param>
    /// <returns>The version by id, null when the entry names none.</returns>
    internal static Dictionary<string, string?> ParsePublishedProjects(IEnumerable<string> entries, DiagnosticList diagnostics)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries.Select(e => e.Trim()).Where(e => e.Length > 0))
        {
            var split = entry.IndexOf('=');
            var id = (split < 0 ? entry : entry.Substring(0, split)).Trim();
            var version = split < 0 ? null : entry.Substring(split + 1).Trim();
            if (id.Length == 0 || (version != null && !NuGetVersion.TryParse(version, out _)))
            {
                diagnostics.Add("SBM3044", entry);
                continue;
            }

            result[id] = version;
        }

        return result;
    }

    /// <summary>
    ///     Gets the version of a published or packable project, which is unresolved when it is the 0.0.0 that an
    ///     unset project version has (decision D28).
    /// </summary>
    /// <param name="text">The version text of the assets file.</param>
    /// <returns>The version, or null when it cannot be resolved.</returns>
    private static string? ResolvedProjectVersion(string text) =>
        NuGetVersion.TryParse(text, out var parsed) && parsed.ToNormalizedString() != "0.0.0" ? text : null;

    /// <summary>
    ///     Creates the component of a nuspec dependency that the restore graph does not satisfy.
    /// </summary>
    /// <param name="dependency">The dependency.</param>
    /// <returns>The component, with unknown completeness and its version range.</returns>
    private Component CreateUnmatchedComponent(NuspecDependency dependency)
    {
        var purl = PackageUrl.Parse(NuGetPurlPrefix + Uri.EscapeDataString(dependency.Id));
        var component = new Component
        {
            Key = purl.Key,
            Name = dependency.Id,
            Purl = purl.ToString(),
            DependencyCompleteness = Completeness.Unknown,
        };
        if (dependency.Range is { } range && range.Trim().Length > 0)
        {
            component.Properties[GenerationProperties.VersionRange] = range;
        }

        model.Components[component.Key] = component;
        return component;
    }

    /// <summary>
    ///     Adds the payload files and the contains and depends-on relationships.
    /// </summary>
    /// <param name="unmatched">The components of the unmatched declared dependencies.</param>
    /// <param name="fileOwners">The owners of payload files that other evidence than the graph gave, or null.</param>
    private void AddRelationships(List<Component> unmatched, IReadOnlyDictionary<string, Component>? fileOwners)
    {
        AddPayloadFiles(BuildFileOwners(fileOwners));
        AddSubjectRelationships(unmatched);
        AddNodeDependencies();

        // A recorded component that nothing reaches (its only parents were left out) hangs off the subject
        var reached = new HashSet<string>(model.Relationships.Select(r => r.To), StringComparer.Ordinal);
        foreach (var node in nodes.Values.Where(n => n.Included && !reached.Contains(_components[n.Key].Key)))
        {
            LinkFromSubject(node);
        }
    }

    /// <summary>
    ///     Maps each payload file to the component that contains it.
    /// </summary>
    /// <param name="fileOwners">The owners of payload files that other evidence than the graph gave, or null.</param>
    /// <returns>The owners by file path; the files of the included dependencies override the given owners.</returns>
    private Dictionary<string, Component> BuildFileOwners(IReadOnlyDictionary<string, Component>? fileOwners)
    {
        var owner = new Dictionary<string, Component>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in fileOwners ?? new Dictionary<string, Component>())
        {
            owner[pair.Key] = pair.Value;
        }

        foreach (var node in nodes.Values.Where(n => n.Included))
        {
            foreach (var path in node.Files)
            {
                owner[path] = _components[node.Key];
            }
        }

        return owner;
    }

    /// <summary>
    ///     Records the payload files and the contains relationship from the owner of each to the file.
    /// </summary>
    /// <param name="owner">The owners by file path; a file without an owner belongs to the subject.</param>
    private void AddPayloadFiles(Dictionary<string, Component> owner)
    {
        foreach (var entry in _payload.Entries)
        {
            var file = new FileEntry { Key = "file:" + entry.Path, Path = entry.Path };
            file.Hashes.AddMissing(entry.Hashes);
            file.Classification.Executable = entry.Content.Executable;
            file.Classification.Archive = entry.Content.Archive;
            file.Classification.Structured = entry.Content.Structured;
            model.Files[file.Key] = file;
            var container = owner.TryGetValue(entry.Path, out var found) ? found : _subject;
            AddEdge(container.Key, RelationshipKind.Contains, null, file.Key);
        }
    }

    /// <summary>
    ///     Adds the relationships from the subject to its direct dependencies, contained projects, and unmatched
    ///     declared dependencies.
    /// </summary>
    /// <param name="unmatched">The components of the unmatched declared dependencies.</param>
    private void AddSubjectRelationships(List<Component> unmatched)
    {
        // The subject's direct dependencies, looking through projects that are not listed
        var direct = new List<DependencyNode>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in nodes.Values.Where(n => n.Direct))
        {
            CollectDirect(node, direct, visited);
        }

        foreach (var node in direct)
        {
            LinkFromSubject(node);
        }

        foreach (var node in nodes.Values.Where(n => n.Included && n.IsProject && n.Role != ProjectRole.Packable))
        {
            AddEdge(_subject.Key, RelationshipKind.Contains, null, _components[node.Key].Key);
        }

        foreach (var component in unmatched)
        {
            AddEdge(_subject.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, component.Key);
        }
    }

    /// <summary>
    ///     Adds the depends-on relationships between the recorded components.
    /// </summary>
    private void AddNodeDependencies()
    {
        foreach (var node in nodes.Values.Where(n => n.Included))
        {
            foreach (var child in ExpandChildren(node))
            {
                AddEdge(_components[node.Key].Key, RelationshipKind.DependsOn, child.Scope, _components[child.Key].Key);
            }
        }
    }

    /// <summary>
    ///     Adds a node to the direct dependencies, or its children when it is a project that is not listed.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="direct">The direct dependencies.</param>
    /// <param name="visited">The keys already visited.</param>
    private void CollectDirect(DependencyNode node, List<DependencyNode> direct, HashSet<string> visited)
    {
        if (!visited.Add(node.Key))
        {
            return;
        }

        if (node.Included)
        {
            direct.Add(node);
            return;
        }

        foreach (var child in node.Children.Select(k => nodes[k]))
        {
            CollectDirect(child, direct, visited);
        }
    }

    /// <summary>
    ///     Gets the recorded dependencies of a node, looking through projects and excluded packages that are not
    ///     listed.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The recorded children.</returns>
    private List<DependencyNode> ExpandChildren(DependencyNode node)
    {
        var result = new List<DependencyNode>();
        var visited = new HashSet<string>(StringComparer.Ordinal) { node.Key };
        foreach (var child in node.Children.Select(k => nodes[k]))
        {
            if (child.Included)
            {
                result.Add(child);
            }
            else if (child.IsProject)
            {
                CollectDirect(child, result, visited);
            }
        }

        return result;
    }

    /// <summary>
    ///     Links a node from the subject: a bundled project is contained, anything else is a dependency with the
    ///     scope that the evidence gave it.
    /// </summary>
    /// <param name="node">The node.</param>
    private void LinkFromSubject(DependencyNode node)
    {
        var component = _components[node.Key];
        if (node.IsProject && node.Role != ProjectRole.Packable)
        {
            AddEdge(_subject.Key, RelationshipKind.Contains, null, component.Key);
        }
        else
        {
            AddEdge(_subject.Key, RelationshipKind.DependsOn, node.Scope, component.Key);
        }
    }

    /// <summary>
    ///     Maps every binary of the payload to a component (decision D6): the dependency that contains it, or the
    ///     subject when it is an assembly of the packaged project; any other binary is reported (SBM3016). A static
    ///     library (decision D39) belongs to the subject like any payload file when it lies in the <c>lib/</c> folder of
    ///     a package, where the packaged project keeps what it builds; one elsewhere is reported like a binary unless
    ///     it is named like an assembly of the project.
    /// </summary>
    /// <param name="fileOwners">The owners of payload files that other evidence than the graph gave, or null.</param>
    /// <param name="reportStaticLibraries">True to report a static library outside the <c>lib/</c> folder.</param>
    private void AttributeBinaries(IReadOnlyDictionary<string, Component>? fileOwners, bool reportStaticLibraries)
    {
        var claimed = new HashSet<string>(
            nodes.Values.Where(n => n.Included).SelectMany(n => n.Files),
            StringComparer.OrdinalIgnoreCase);
        claimed.UnionWith(fileOwners?.Keys ?? []);
        foreach (var entry in _payload.Entries.Where(e =>
                     (e.Content.IsBinary || (reportStaticLibraries && e.Content.StaticLibrary)) && !claimed.Contains(e.Path)))
        {
            var path = entry.Path;
            if (entry.Content.StaticLibrary && path.StartsWith("lib/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var stem = Path.GetFileNameWithoutExtension(path);
            if (stem.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
            {
                stem = stem.Substring(0, stem.Length - ".resources".Length);
            }

            if (!ownNames.Contains(stem))
            {
                _unattributed.Add(path);
            }
        }
    }

    /// <summary>
    ///     Gets the feed address that may appear in a package URL.
    /// </summary>
    /// <param name="source">The source of the package, from the metadata of the package folder.</param>
    /// <returns>
    ///     The address without credentials, query and fragment when it is an <c>https</c> address that is not
    ///     nuget.org (a nuget.org host is the default source, whatever the scheme); null for anything else (a plain
    ///     <c>http</c> address, a folder path, a file URI, a share).
    /// </returns>
    internal static string? PublicFeedUrl(string source)
    {
        if (!Uri.TryCreate(source.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            uri.Host.Length == 0 ||
            string.Equals(uri.Host, "nuget.org", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith(".nuget.org", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return new UriBuilder(uri) { UserName = string.Empty, Password = string.Empty, Query = string.Empty, Fragment = string.Empty }.Uri.AbsoluteUri;
    }

    /// <summary>
    ///     Copies a party.
    /// </summary>
    /// <param name="party">The party, or null.</param>
    /// <returns>The copy, or null.</returns>
    private static Party? Clone(Party? party) => party == null
        ? null
        : new Party { Kind = party.Kind, Name = party.Name, Email = party.Email, Url = party.Url, Source = party.Source };
}
