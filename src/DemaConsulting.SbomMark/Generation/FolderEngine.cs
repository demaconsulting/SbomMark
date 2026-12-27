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
///     Builds the neutral model of a folder of files, such as a publish folder or the image of an installer: every file is
///     hashed, the components come from the <c>*.deps.json</c> files of the folder and from the detectors (the packages
///     that a named <c>packages.config</c> lists and the restore graph of a named <c>project.assets.json</c>, decision
///     D45), and the shared <see cref="DependencyGraphStage"/> turns them into the model.
/// </summary>
/// <remarks>
///     One instance serves one run and is not thread-safe. The engine never uses the network and reads only the folder
///     that it is given. Links in the folder are neither followed nor listed (SBM3020). The model that it returns is
///     complete but not yet canonicalized: the document that wraps it puts it in canonical order.
/// </remarks>
internal sealed class FolderEngine
{
    /// <summary>
    ///     The options of the run.
    /// </summary>
    private readonly SbomGenerationOptions _options;

    /// <summary>
    ///     The diagnostics of the run.
    /// </summary>
    private readonly DiagnosticList _diagnostics = new();

    /// <summary>
    ///     The model that the run builds.
    /// </summary>
    private readonly SbomModel _model = new();

    /// <summary>
    ///     The graph by node key, which the detectors fill.
    /// </summary>
    private readonly SortedDictionary<string, DependencyNode> _nodes = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     The package folders that the run read with reduced file-access guarantees (SBM3018).
    /// </summary>
    private readonly FileAccessReport _access = new();

    /// <summary>
    ///     The stage that turns the graph and the files into the components and relationships of the model.
    /// </summary>
    private readonly DependencyGraphStage _stage;

    /// <summary>
    ///     The names of the assemblies of the folder's own projects, without regard to case.
    /// </summary>
    private readonly HashSet<string> _ownNames = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     The component that owns each claimed file, by folder-relative path.
    /// </summary>
    private readonly Dictionary<string, Component> _owners = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     The files of the folder.
    /// </summary>
    private readonly List<(string Path, ContentHashes Hashes, ContentClass Content)> _files = [];

    /// <summary>
    ///     The folder-relative paths of the single-file bundles of the folder.
    /// </summary>
    private readonly List<string> _bundles = [];

    /// <summary>
    ///     The ids of the packages that the deps files list as direct dependencies of an application.
    /// </summary>
    private readonly HashSet<string> _declaredIds = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     The subject component.
    /// </summary>
    private Component _subject = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="FolderEngine"/> class.
    /// </summary>
    /// <param name="options">The options.</param>
    private FolderEngine(SbomGenerationOptions options)
    {
        _options = options;
        _stage = new DependencyGraphStage(options, _diagnostics, _model, _nodes, _access, new LicenseResolver(_model, _diagnostics), _ownNames);
    }

    /// <summary>
    ///     Generates the model of a folder.
    /// </summary>
    /// <param name="options">The generation options, with <see cref="SbomGenerationOptions.PayloadDirectory"/> set.</param>
    /// <returns>The model, the warnings of the run, the payload binaries that nothing attributed (SBM3016, reported after the decoration), and the unresolved licenses (SBM3004 or SBM3045, reported after the decoration).</returns>
    /// <exception cref="ArgumentException">Thrown when the subject kind or the installer evidence is not known.</exception>
    /// <exception cref="SbomException">Thrown with the error diagnostics when an input is missing or invalid.</exception>
    public static (SbomModel Model, IReadOnlyList<SbomDiagnostic> Diagnostics, IReadOnlyList<string> Unattributed, IReadOnlyList<UnresolvedLicense> UnresolvedLicenses) Run(SbomGenerationOptions options)
    {
        var engine = new FolderEngine(options);
        engine.Execute();
        return (engine._model, engine._diagnostics.ToList(), engine._stage.UnattributedBinaries, engine._stage.UnresolvedLicenses);
    }

    /// <summary>
    ///     Runs the pipeline.
    /// </summary>
    private void Execute()
    {
        if (!Enum.IsDefined<SbomInstallerEvidence>(_options.InstallerEvidence))
        {
            throw new ArgumentException($"Unknown installer evidence {(int)_options.InstallerEvidence}");
        }

        var kind = string.IsNullOrWhiteSpace(_options.SubjectKind)
            ? ComponentKind.Application
            : GenerationEngine.ParseKind(_options.SubjectKind);
        var (name, version, timestamp) = ValidateInputs();
        ThrowIfErrors();

        var root = new DirectoryInfo(_options.PayloadDirectory!);
        ReadFiles(root);
        ThrowIfErrors();
        if (_files.Count == 0)
        {
            _diagnostics.Add("SBM3008", root.Name);
        }

        _subject = CreateSubject(name!, version!, kind);
        ReportInstallerEvidence(name!);
        _model.Components[_subject.Key] = _subject;
        _model.DescribedKeys.Add(_subject.Key);
        _ownNames.Add(name!);

        // The assembly names that the caller reports for the folder's own binaries (a custom AssemblyName)
        foreach (var assemblyName in _options.AssemblyNames.Select(GenerationEngine.Clean).OfType<string>())
        {
            _ownNames.Add(assemblyName);
        }

        CreateCreationInfo(timestamp);
        var read = AddDependencies(root);

        // The detectors that name packages (decision D33): the packages that a named packages.config lists, and the
        // evidence of the plugins; the detectors that merge into the model run after the classification
        var detectors = DetectorSelection.Select(_options, _diagnostics, folder: true);
        var state = new DetectionState(_options, _diagnostics, _access, _nodes, _ownNames, new SubjectIdentity(name!, version!, _subject.Purl!))
        {
            InferTargetFramework = true,
        };
        foreach (var detector in detectors.Where(d => d is not IPostClassificationDetector))
        {
            detector.Detect(state);
            state.Ran.Add(detector.Name);
        }

        ThrowIfErrors();
        ReportBundles();
        if (!read)
        {
            MarkRestoreGraphDependencies();
        }

        var payload = new PayloadContent();
        payload.Entries.AddRange(_files.Select(f => new PayloadEntry(f.Path, f.Hashes, f.Content)));

        // The packages that the deps files list as the direct dependencies of the application ship with it, so they
        // are the declared dependencies of the folder for the restore graph
        _stage.Classify(payload, _declaredIds);
        _subject.DependencyCompleteness = DependencyCompletenessOf(read, state);
        _stage.Build(_subject, [], _owners, false);
        AddProjectHashes();
        _stage.RunPostClassificationDetectors(detectors.OfType<IPostClassificationDetector>(), state);
        _stage.CombinePlugins(state);

        // An input SBOM that cannot be used is an error, not a fallback: the caller named it as evidence
        ThrowIfErrors();
        _model.ArtifactType = _options.InstallerEvidence == SbomInstallerEvidence.None ? ArtifactType.Folder : ArtifactType.Msi;
        _model.NamespaceBase = GenerationEngine.Clean(_options.NamespaceBase);
        _model.RandomIdentity = _options.RandomIdentity;
        _model.Timestamp = timestamp;
        _stage.ReportUnresolvedVersions();
        _access.Report(_diagnostics);
    }

    /// <summary>
    ///     Reports the installer evidence of the folder when it is not the installed bytes of an MSI.
    /// </summary>
    /// <param name="name">The subject name.</param>
    private void ReportInstallerEvidence(string name)
    {
        if (_options.InstallerEvidence == SbomInstallerEvidence.FallbackFolder)
        {
            _diagnostics.Add("SBM3022", name);
        }
        else if (_options.InstallerEvidence == SbomInstallerEvidence.PayloadFolder)
        {
            _diagnostics.Add("SBM3023", name);
        }
    }

    /// <summary>
    ///     Reports the single-file bundles that were found when no assets file stands in for their deps files.
    /// </summary>
    private void ReportBundles()
    {
        // A single-file bundle keeps its deps file inside the executable, where nothing reads it (decision D45)
        if (_bundles.Count > 0 && _options.Assets.Count == 0)
        {
            foreach (var bundle in _bundles)
            {
                _diagnostics.Add("SBM3043", null, 1, bundle);
            }
        }
    }

    /// <summary>
    ///     Marks the packages that the restore graph references directly as shipping, for a folder without a deps file.
    /// </summary>
    private void MarkRestoreGraphDependencies()
    {
        // A folder without a deps file (a single-file bundle, the output of a native project) has only the restore graph
        // to say what it ships, and its payload files cannot show it: a package that the project references directly and
        // does not mark as a development dependency ships, like an entry of a packages.config (decisions D35 and D45)
        foreach (var node in _nodes.Values.Where(n => !n.IsProject && n.Direct && n.Detectors.Contains(GenerationProperties.ProjectAssetsDetector)))
        {
            node.DevelopmentDependency = node.Metadata?.Nuspec?.DevelopmentDependency == true;
            node.ShipsByDeclaration = !node.DevelopmentDependency;
        }
    }

    /// <summary>
    ///     Decides whether the dependencies of the folder are complete.
    /// </summary>
    /// <param name="read">True when at least one deps file was read.</param>
    /// <param name="state">The detection state.</param>
    /// <returns>Complete when the evidence of the dependencies is complete; otherwise unknown.</returns>
    private Completeness DependencyCompletenessOf(bool read, DetectionState state)
    {
        // The dependencies are complete when a source of them was read (the deps files, the restore graph of an assets
        // file, or the packages that a list names), a list that was named was read whole, and every package could be
        // read; a package that the options leave out of the output still counts
        var listRan = state.Ran.Contains(GenerationProperties.PackagesConfigDetector);
        var listRead = state.ListEvidenceComplete == true;
        var graphRead = state.FirstAssets != null;
        var unknown = _nodes.Values.Any(n => n.Role != ProjectRole.Unlisted && n.DependencyCompleteness == Completeness.Unknown);
        return (read || listRead || graphRead) && (!listRan || listRead) && !unknown ? Completeness.Complete : Completeness.Unknown;
    }

    /// <summary>
    ///     Validates the inputs that the engine needs before it reads the folder.
    /// </summary>
    /// <returns>The subject name and version, and the timestamp.</returns>
    private (string? Name, string? Version, DateTimeOffset Timestamp) ValidateInputs()
    {
        if (!string.IsNullOrWhiteSpace(_options.PackagePath))
        {
            _diagnostics.Add("SBM3007", "set either PackagePath or PayloadDirectory, not both");
        }

        if (string.IsNullOrWhiteSpace(_options.PayloadDirectory) || !Directory.Exists(_options.PayloadDirectory))
        {
            _diagnostics.Add("SBM3007", _options.PayloadDirectory ?? "(no payload directory)");
        }

        var name = GenerationEngine.Clean(_options.SubjectName);
        var version = GenerationEngine.Clean(_options.SubjectVersion);
        if (name == null || version == null)
        {
            _diagnostics.Add("SBM3007", "a folder needs a subject name and a subject version");
        }

        if (GenerationEngine.Clean(_options.NamespaceBase) is { } namespaceBase &&
            !GenerationEngine.IsValidNamespaceBase(namespaceBase))
        {
            _diagnostics.Add("SBM3011", _options.NamespaceBase);
        }

        ValidateSubjectOptions();
        return (name, version == null ? null : NuGetVersion.Normalize(version),
            GenerationEngine.ResolveTimestamp(_options, _diagnostics));
    }

    /// <summary>
    ///     Validates the subject license, package URL and home page that the caller gives (decision D74).
    /// </summary>
    private void ValidateSubjectOptions()
    {
        if (GenerationEngine.Clean(_options.SubjectLicense) is { } license &&
            !(LicenseValue.TryParse(license, out var value, out _) && value.IsExpression))
        {
            _diagnostics.Add("SBM3051", "SubjectLicense '" + license + "' is not an SPDX license expression");
        }

        if (GenerationEngine.Clean(_options.SubjectPurl) is { } purl && !PackageUrl.TryParse(purl, out _))
        {
            _diagnostics.Add("SBM3051", "SubjectPurl '" + purl + "' is not a package URL");
        }

        if (GenerationEngine.Clean(_options.SubjectUrl) is { } url && !GenerationEngine.IsValidHomePage(url))
        {
            _diagnostics.Add("SBM3051", "SubjectUrl '" + url + "' is not an absolute http or https URL");
        }
    }

    /// <summary>
    ///     Throws the error diagnostics collected so far, if any.
    /// </summary>
    /// <exception cref="SbomException">Thrown when an error diagnostic was added.</exception>
    private void ThrowIfErrors()
    {
        var errors = _diagnostics.ToList().Where(d => d.Severity == SbomSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }
    }

    /// <summary>
    ///     Reads, hashes and classifies every file of the folder.
    /// </summary>
    /// <param name="root">The folder.</param>
    private void ReadFiles(DirectoryInfo root)
    {
        var found = new List<(string Path, string FullName)>();
        EnumerateFiles(root, string.Empty, found);

        // Names that differ only by case extract ambiguously on a case-insensitive file system
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, fullName) in found)
        {
            if (seen.TryGetValue(path, out var existing))
            {
                _diagnostics.Add("SBM3012", existing + " / " + path);
                continue;
            }

            seen[path] = path;
            using var stream = new FileStream(fullName, FileMode.Open, FileAccess.Read, FileShare.Read);
            var head = new byte[ContentSniffer.HeadLength];
            var length = 0;
            int read;
            while (length < head.Length && (read = stream.Read(head, length, head.Length - length)) > 0)
            {
                length += read;
            }

            stream.Position = 0;
            var hashes = ContentHashes.ComputeFileHashes(stream);
            var content = ContentSniffer.Sniff(path, head, length);
            _files.Add((path, hashes, content));

            // The host of a single-file bundle is an executable without an extension or with .exe; a library is never one
            var extension = Path.GetExtension(path);
            if (content.IsBinary && (extension.Length == 0 || extension.Equals(".exe", StringComparison.OrdinalIgnoreCase)))
            {
                stream.Position = 0;
                if (SingleFileBundle.IsBundle(stream))
                {
                    _bundles.Add(path);
                }
            }
        }
    }

    /// <summary>
    ///     Lists the files of a folder and its subfolders in ordinal order, leaving out links.
    /// </summary>
    /// <param name="directory">The folder.</param>
    /// <param name="prefix">The relative path of the folder, ending in <c>/</c>, or empty for the root.</param>
    /// <param name="files">Receives the relative path and the full name of each file.</param>
    private void EnumerateFiles(DirectoryInfo directory, string prefix, List<(string Path, string FullName)> files)
    {
        foreach (var entry in directory.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                _diagnostics.Add("SBM3020", prefix + entry.Name);
            }
            else if (entry is DirectoryInfo subdirectory)
            {
                EnumerateFiles(subdirectory, prefix + subdirectory.Name + "/", files);
            }
            else
            {
                files.Add((prefix + entry.Name, entry.FullName));
            }
        }
    }

    /// <summary>
    ///     Creates the subject component.
    /// </summary>
    /// <param name="name">The subject name.</param>
    /// <param name="version">The normalized subject version.</param>
    /// <param name="kind">The subject kind.</param>
    /// <returns>The subject.</returns>
    private Component CreateSubject(string name, string version, ComponentKind kind)
    {
        var purlText = GenerationEngine.Clean(_options.SubjectPurl);
        var purl = purlText != null
            ? PackageUrl.Parse(purlText)
            : PackageUrl.Parse("pkg:generic/" + Uri.EscapeDataString(name) + "@" + Uri.EscapeDataString(version));
        var supplier = GenerationEngine.Clean(_options.Supplier);
        var homepage = GenerationEngine.Clean(_options.SubjectUrl);
        var subject = new Component
        {
            Key = purl.Key,
            Kind = kind,
            Name = name,
            Version = version,
            Purl = purl.ToString(),
            Homepage = homepage,
            ContentCompleteness = Completeness.Complete,
        };
        if (supplier != null)
        {
            subject.Supplier = new Party { Name = supplier, Source = ValueSource.Caller };
            subject.Manufacturer = new Party
            {
                Name = supplier,
                Url = GenerationEngine.Clean(_options.ManufacturerUrl) ?? homepage,
                Source = ValueSource.Caller,
            };
        }
        else
        {
            _diagnostics.Add("SBM3006", name);
        }

        // A folder is neither an executable nor an archive
        subject.Classification.Executable = false;
        subject.Classification.Archive = false;
        subject.Classification.Structured = false;

        // The license of a folder is not derivable: the caller states it (first-party, so the concluded license is the
        // declared one as for a package, decision D23), or a decoration does
        if (GenerationEngine.Clean(_options.SubjectLicense) is { } license)
        {
            subject.DeclaredLicense = LicenseValue.Parse(license);
            subject.ConcludedLicense = subject.DeclaredLicense;
            subject.ConcludedProvenance = LicenseProvenance.FirstParty;
        }
        else
        {
            _diagnostics.Add("SBM3010", name);
        }

        return subject;
    }

    /// <summary>
    ///     Fills the creation information (decision D22).
    /// </summary>
    /// <param name="timestamp">The timestamp.</param>
    private void CreateCreationInfo(DateTimeOffset timestamp)
    {
        var author = GenerationEngine.Clean(_options.Author) ?? _subject.Supplier?.Name;
        if (author != null)
        {
            _model.Creation.Organizations.Add(new Party
            {
                Name = author,
                Url = GenerationEngine.Clean(_options.AuthorUrl) ?? GenerationEngine.Clean(_options.ManufacturerUrl) ?? GenerationEngine.Clean(_options.SubjectUrl),
                Email = GenerationEngine.Clean(_options.AuthorEmail),
                Source = GenerationEngine.Clean(_options.Author) != null ? ValueSource.Caller : ValueSource.Declared,
            });
        }

        _model.Creation.Tools.Add(new ToolInfo { Name = "SbomMark", Version = SbomMarkLibrary.Version, Vendor = "DEMA Consulting" });
        _model.Creation.Lifecycle = LifecyclePhase.Build;
        _model.Creation.Context = _options.InstallerEvidence switch
        {
            SbomInstallerEvidence.InstalledBytes => "Generated from the administrative install of the installer " +
                _subject.Name + " " + _subject.Version + "; the file hashes are those of the installed bytes",
            SbomInstallerEvidence.PayloadFolder => "Generated from the payload folder that is bound into the installer " +
                _subject.Name + " " + _subject.Version + "; the file hashes are those of the payload files, which the " +
                "installer is built to install unchanged",
            SbomInstallerEvidence.FallbackFolder => "Generated from the payload folder of the installer " +
                _subject.Name + " " + _subject.Version + "; the file hashes are those of the payload files, which " +
                "are not verified against the installed bytes (fallback evidence)",
            _ => "Generated from the folder " + _subject.Name + " " + _subject.Version
        };
        _model.Timestamp = timestamp;
    }

    /// <summary>
    ///     Reads the <c>*.deps.json</c> files of the folder and records their components and relationships.
    /// </summary>
    /// <param name="root">The folder.</param>
    /// <returns>True when at least one file was read.</returns>
    private bool AddDependencies(DirectoryInfo root)
    {
        var read = false;
        foreach (var (path, _, _) in _files.Where(f => f.Path.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase)))
        {
            var deps = DepsFile.Read(Path.Join(root.FullName, path.Replace('/', Path.DirectorySeparatorChar)));
            if (deps == null)
            {
                _diagnostics.Add("SBM3019", path);
                continue;
            }

            read = true;
            AddDeps(path, deps);
        }

        return read;
    }

    /// <summary>
    ///     Records the components and relationships of one <c>*.deps.json</c> file.
    /// </summary>
    /// <param name="path">The folder-relative path of the file.</param>
    /// <param name="deps">The parsed file.</param>
    private void AddDeps(string path, DepsFile deps)
    {
        var slash = path.LastIndexOf('/');
        var prefix = slash < 0 ? string.Empty : path.Substring(0, slash + 1);
        _ownNames.Add(deps.ApplicationName);
        foreach (var project in deps.ProjectNames)
        {
            _ownNames.Add(project);
        }

        // The entry of the application itself is the subject, not a component
        var application = deps.Entries.FirstOrDefault(e => IsProject(e) && IsApplication(e, deps));
        var components = AddDepsComponents(deps, application, prefix);
        AddDepsEdges(deps, application, components);

        // The direct dependencies are those of the application, or the libraries that nothing else depends on
        var directNames = application != null
            ? application.Dependencies
            : deps.Entries.Select(e => e.Library.Name)
                .Except(deps.Entries.SelectMany(e => e.Dependencies), StringComparer.OrdinalIgnoreCase)
                .ToList();
        AddDirectDependencies(application != null, directNames, components);
    }

    /// <summary>
    ///     Creates the components of the entries of one <c>*.deps.json</c> file and records which of them owns each file.
    /// </summary>
    /// <param name="deps">The parsed file.</param>
    /// <param name="application">The entry of the application itself, or null.</param>
    /// <param name="prefix">The folder-relative folder of the file, with a trailing slash, or empty.</param>
    /// <returns>The components, keyed by library name.</returns>
    private Dictionary<string, Component> AddDepsComponents(DepsFile deps, DepsEntry? application, string prefix)
    {
        var components = new Dictionary<string, Component>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in deps.Entries.Where(e => e != application && IsComponent(e)))
        {
            var component = ComponentOf(entry.Library);
            if (component.Key == _subject.Key)
            {
                continue;
            }

            components[entry.Library.Name] = component;
            foreach (var file in entry.Files.Select(f => prefix + f).Where(f => !_owners.ContainsKey(f)))
            {
                _owners[file] = component;
            }
        }

        return components;
    }

    /// <summary>
    ///     Records the runtime dependencies between the components of one <c>*.deps.json</c> file.
    /// </summary>
    /// <param name="deps">The parsed file.</param>
    /// <param name="application">The entry of the application itself, or null.</param>
    /// <param name="components">The components, keyed by library name.</param>
    private void AddDepsEdges(DepsFile deps, DepsEntry? application, Dictionary<string, Component> components)
    {
        foreach (var entry in deps.Entries.Where(e => components.ContainsKey(e.Library.Name) && e != application))
        {
            var from = components[entry.Library.Name];
            foreach (var dependency in entry.Dependencies.Where(components.ContainsKey))
            {
                _stage.AddEdge(from.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, components[dependency].Key);
            }
        }
    }

    /// <summary>
    ///     Records the direct dependencies of the subject: the first-party projects it contains and the packages it depends on.
    /// </summary>
    /// <param name="hasApplication">True when the deps file has an entry for the application itself.</param>
    /// <param name="directNames">The library names of the direct dependencies.</param>
    /// <param name="components">The components, keyed by library name.</param>
    private void AddDirectDependencies(bool hasApplication, IEnumerable<string> directNames, Dictionary<string, Component> components)
    {
        foreach (var component in directNames.Where(components.ContainsKey).Select(n => components[n]))
        {
            var firstParty = component.Properties.ContainsKey(GenerationProperties.Provenance);
            if (hasApplication && !firstParty)
            {
                _declaredIds.Add(component.Name);
            }
            _stage.AddEdge(
                _subject.Key,
                firstParty ? RelationshipKind.Contains : RelationshipKind.DependsOn,
                firstParty ? null : DependencyScope.Runtime,
                component.Key);
        }
    }

    /// <summary>
    ///     Gives each first-party project of the deps files the hashes of its assembly when it owns exactly one <c>.dll</c>,
    ///     as the projects of a package get them (decisions D51 and D67), and records the completeness statements that the
    ///     build makes about each project that owns files, to be decided on the final graph (decision D67).
    /// </summary>
    private void AddProjectHashes()
    {
        var owned = _owners
            .Where(o => o.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                        o.Value.Properties.ContainsKey(GenerationProperties.Provenance))
            .GroupBy(o => o.Value.Key, StringComparer.Ordinal);
        foreach (var group in owned.Where(g => g.Count() == 1))
        {
            var path = group.Single().Key;
            var file = _files.FirstOrDefault(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase));
            if (file.Hashes != null && _model.Components.TryGetValue(group.Key, out var component))
            {
                DependencyGraphStage.CarryAssemblyHashes(component, file.Path, file.Hashes, file.Content);
            }
        }

        foreach (var component in _owners.Values.Distinct().Where(c => c.Properties.ContainsKey(GenerationProperties.Provenance)))
        {
            _stage.RecordBuiltStatements(component);
        }
    }

    /// <summary>
    ///     Checks whether a library is a project.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>True for the type <c>project</c>.</returns>
    private static bool IsProject(DepsEntry entry) =>
        string.Equals(entry.Library.Type, "project", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Checks whether a library entry becomes a component: a package, a runtime pack or a project.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>True when it becomes a component.</returns>
    private static bool IsComponent(DepsEntry entry) =>
        IsProject(entry) ||
        string.Equals(entry.Library.Type, "package", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(entry.Library.Type, "runtimepack", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Checks whether a project entry is the application that the deps file belongs to.
    /// </summary>
    /// <param name="entry">The project entry.</param>
    /// <param name="deps">The deps file.</param>
    /// <returns>True when its name is the file name of the deps file or the subject name.</returns>
    private bool IsApplication(DepsEntry entry, DepsFile deps) =>
        string.Equals(entry.Library.Name, deps.ApplicationName, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(entry.Library.Name, _subject.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Gets the component of a library, creating it on first use.
    /// </summary>
    /// <param name="library">The library.</param>
    /// <returns>The component.</returns>
    private Component ComponentOf(DepsLibrary library)
    {
        var isProject = string.Equals(library.Type, "project", StringComparison.OrdinalIgnoreCase);
        var version = library.Version.Length == 0 ? null : NuGetVersion.Normalize(library.Version);
        string key;
        string purlText;
        if (isProject)
        {
            // A project of the folder has no package identity, so it gets no NuGet purl (decision D28); it gets the generic
            // purl of its name and the version of the folder (decision D51)
            version = _subject.Version;
            var generic = PackageUrl.Parse("pkg:generic/" + Uri.EscapeDataString(library.Name) +
                                           (version == null ? string.Empty : "@" + Uri.EscapeDataString(version)));
            key = generic.Key;
            purlText = generic.ToString();
        }
        else
        {
            var purl = PackageUrl.Parse("pkg:nuget/" + Uri.EscapeDataString(library.Name) +
                                        (version == null ? string.Empty : "@" + Uri.EscapeDataString(version)));
            key = purl.Key;
            purlText = purl.ToString();
        }

        if (_model.Components.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var component = new Component
        {
            Key = key,
            Name = library.Name,
            Version = version,
            Purl = purlText,
            DependencyCompleteness = Completeness.Complete,
        };
        if (isProject)
        {
            component.Supplier = Clone(_subject.Supplier);
            component.Manufacturer = Clone(_subject.Manufacturer);
            component.Properties[GenerationProperties.Provenance] = GenerationProperties.BuiltFromSource;
        }
        else
        {
            component.FileName = PackageMetadataResolver.PackageFileName(library.Name, version ?? string.Empty);
            component.Classification.Executable = false;
            component.Classification.Archive = true;
            component.Classification.Structured = true;

            // The SHA-512 of the package file is the deployable hash (BSI)
            component.Hashes.TryAdd(HashAlgorithmId.Sha512, library.Sha512);
        }

        _model.Components[key] = component;
        return component;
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
