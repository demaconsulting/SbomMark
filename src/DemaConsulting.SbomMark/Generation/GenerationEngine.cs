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

using System.Globalization;
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Runs the generation pipeline for one package: inputs, payload, restore graph, package metadata, licenses,
///     classification, subject, creation information and relationships.
/// </summary>
/// <remarks>
///     One instance serves one run and is not thread-safe. The engine never uses the network. The model that it
///     returns is complete but not yet canonicalized: the document that wraps it puts it in canonical order.
/// </remarks>
internal sealed class GenerationEngine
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
    ///     The restore graph by node key.
    /// </summary>
    private readonly SortedDictionary<string, DependencyNode> _nodes = new(StringComparer.Ordinal);

    /// <summary>
    ///     The components by node key.
    /// </summary>
    private readonly Dictionary<string, Component> _components = new(StringComparer.Ordinal);

    /// <summary>
    ///     The relationships already added, to keep each edge once.
    /// </summary>
    private readonly HashSet<string> _edges = new(StringComparer.Ordinal);

    /// <summary>
    ///     The names of the project's own assemblies, in lowercase.
    /// </summary>
    private readonly HashSet<string> _ownNames = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     The license resolver of the run.
    /// </summary>
    private readonly LicenseResolver _licenses;

    /// <summary>
    ///     The package folders that the run read with reduced file-access guarantees (SBM3018).
    /// </summary>
    private readonly FileAccessReport _access = new();

    /// <summary>
    ///     The payload of the package.
    /// </summary>
    private PayloadContent _payload = new();

    /// <summary>
    ///     The subject component.
    /// </summary>
    private Component _subject = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="GenerationEngine"/> class.
    /// </summary>
    /// <param name="options">The options.</param>
    private GenerationEngine(SbomGenerationOptions options)
    {
        _options = options;
        _licenses = new LicenseResolver(_model, _diagnostics);
    }

    /// <summary>
    ///     Generates the model of a package.
    /// </summary>
    /// <param name="options">The generation options.</param>
    /// <returns>The model and the warnings and information of the run.</returns>
    /// <exception cref="ArgumentException">Thrown when the subject kind is not known.</exception>
    /// <exception cref="SbomException">Thrown with the error diagnostics when an input is missing or invalid.</exception>
    public static (SbomModel Model, IReadOnlyList<SbomDiagnostic> Diagnostics) Run(SbomGenerationOptions options)
    {
        var engine = new GenerationEngine(options);
        engine.Execute();
        return (engine._model, engine._diagnostics.ToList());
    }

    /// <summary>
    ///     Runs the pipeline.
    /// </summary>
    private void Execute()
    {
        var kind = ParseKind(_options.SubjectKind);
        var timestamp = ValidateInputs();
        ThrowIfErrors();

        // Payload
        _payload = ReadPayload();
        ThrowIfErrors();
        var nuspec = _payload.Nuspec!;
        CrossCheckIdentity(nuspec);

        // Restore graph and package metadata
        var assets = ReadAssets();
        ThrowIfErrors();
        var declaredIds = new HashSet<string>(nuspec.Dependencies.Select(d => d.Id), StringComparer.OrdinalIgnoreCase);
        var unmatched = CrossCheckNuspec(nuspec);
        DependencyClassifier.Classify(
            _nodes,
            _payload,
            declaredIds,
            new HashSet<string>(_options.PublishedProjects, StringComparer.OrdinalIgnoreCase),
            _options.IncludeBuildDependencies,
            _diagnostics,
            _options.Decoration == null
                ? null
                : node => DecorationEngine.Names(_options.Decoration.Data, node.Id, node.Version),
            _access);

        // Subject, creation information, components and relationships
        _subject = CreateSubject(nuspec, kind, assets);
        _model.Components[_subject.Key] = _subject;
        _model.DescribedKeys.Add(_subject.Key);
        CreateCreationInfo(nuspec, timestamp);
        foreach (var node in _nodes.Values.Where(n => n.Included))
        {
            _components[node.Key] = CreateComponent(node);
        }

        var unmatchedComponents = unmatched.Select(CreateUnmatchedComponent).ToList();
        AddRelationships(unmatchedComponents);
        AttributeBinaries();
        _model.ArtifactType = ArtifactType.Nupkg;
        _model.NamespaceBase = Clean(_options.NamespaceBase);
        _model.RandomIdentity = _options.RandomIdentity;
        _model.Timestamp = timestamp;
        ReportUnresolvedVersions();
        _access.Report(_diagnostics);
    }

    /// <summary>
    ///     Compares the expected identity of the caller with the identity of the nuspec.
    /// </summary>
    /// <param name="nuspec">The nuspec of the package, which is authoritative (decision D10).</param>
    /// <remarks>
    ///     A value that differs gives SBM5003, naming both values; the nuspec value is used either way.
    /// </remarks>
    private void CrossCheckIdentity(NuspecInfo nuspec)
    {
        if (Clean(_options.ExpectedName) is { } name &&
            !string.Equals(name, nuspec.Id, StringComparison.OrdinalIgnoreCase))
        {
            _diagnostics.Add("SBM5003", "name", 1, "'" + name + "' differs from the nuspec id '" + nuspec.Id + "'");
        }

        if (Clean(_options.ExpectedVersion) is { } version &&
            !string.Equals(version, nuspec.Version, StringComparison.OrdinalIgnoreCase))
        {
            _diagnostics.Add("SBM5003", "version", 1, "'" + version + "' differs from the nuspec version '" + nuspec.Version + "'");
        }
    }

    /// <summary>
    ///     Parses the subject kind.
    /// </summary>
    /// <param name="text">The kind text, or null for a library.</param>
    /// <returns>The component kind.</returns>
    /// <exception cref="ArgumentException">Thrown when the kind is not known.</exception>
    internal static ComponentKind ParseKind(string? text)
    {
        if (text is null || text.Trim().Length == 0)
        {
            return ComponentKind.Library;
        }

        var normalized = text.Replace("-", string.Empty).Replace("_", string.Empty);
        if (Enum.TryParse(normalized, true, out ComponentKind kind) && Enum.IsDefined(typeof(ComponentKind), kind))
        {
            return kind;
        }

        throw new ArgumentException($"The subject kind '{text}' is not known.", nameof(text));
    }

    /// <summary>
    ///     Validates the inputs that do not need a file, and resolves the timestamp.
    /// </summary>
    /// <returns>The timestamp of the SBOM.</returns>
    private DateTimeOffset ValidateInputs()
    {
        if (string.IsNullOrWhiteSpace(_options.PackagePath) || !File.Exists(_options.PackagePath))
        {
            _diagnostics.Add("SBM3007", _options.PackagePath ?? "(no package path)");
        }

        if (Clean(_options.NamespaceBase) is { } namespaceBase && !IsValidNamespaceBase(namespaceBase))
        {
            _diagnostics.Add("SBM3011", _options.NamespaceBase);
        }

        if (_options.Assets.Count == 0)
        {
            _diagnostics.Add("SBM3001", "no assets file is bound");
        }

        foreach (var binding in _options.Assets.Where(b => b.TargetFrameworks.Count == 0))
        {
            _diagnostics.Add("SBM3002", binding.Path + " (no target framework)");
        }

        return ResolveTimestamp(_options, _diagnostics);
    }

    /// <summary>
    ///     Checks a namespace base: an absolute http or https URI without a query or a fragment.
    /// </summary>
    /// <param name="text">The base.</param>
    /// <returns>True when the base is valid.</returns>
    internal static bool IsValidNamespaceBase(string text) =>
        Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
        text.IndexOf('?') < 0 &&
        text.IndexOf('#') < 0;

    /// <summary>
    ///     Chooses the timestamp by the precedence of decision D7.
    /// </summary>
    /// <param name="options">The generation options.</param>
    /// <param name="diagnostics">Receives SBM3009 when a value is invalid.</param>
    /// <returns>The timestamp, in whole seconds UTC.</returns>
    internal static DateTimeOffset ResolveTimestamp(SbomGenerationOptions options, DiagnosticList diagnostics)
    {
        string? text = null;
        var source = string.Empty;
        if (!string.IsNullOrWhiteSpace(options.Timestamp))
        {
            text = options.Timestamp;
            source = "Timestamp";
        }
        else if (!string.IsNullOrWhiteSpace(options.DeterministicTimestamp) &&
                 !bool.TryParse(options.DeterministicTimestamp, out _))
        {
            text = options.DeterministicTimestamp;
            source = "DeterministicTimestamp";
        }
        else if (Environment.GetEnvironmentVariable("SOURCE_DATE_EPOCH") is { Length: > 0 } epoch)
        {
            text = epoch;
            source = "SOURCE_DATE_EPOCH";
        }

        if (text == null)
        {
            return Truncate(DateTimeOffset.UtcNow);
        }

        text = text.Trim();
        if (text.All(char.IsDigit))
        {
            if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) &&
                seconds is >= 0 and <= 9999999999)
            {
                return DateTimeOffset.FromUnixTimeSeconds(seconds);
            }
        }
        else if (DateTimeOffset.TryParse(
                     text,
                     CultureInfo.InvariantCulture,
                     DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                     out var parsed))
        {
            return Truncate(parsed);
        }

        diagnostics.Add("SBM3009", source + " '" + text + "'");
        return DateTimeOffset.FromUnixTimeSeconds(0);
    }

    /// <summary>
    ///     Truncates a time to whole seconds in UTC.
    /// </summary>
    /// <param name="value">The time.</param>
    /// <returns>The truncated time.</returns>
    private static DateTimeOffset Truncate(DateTimeOffset value) =>
        new(value.UtcTicks - (value.UtcTicks % TimeSpan.TicksPerSecond), TimeSpan.Zero);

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
    ///     Reads the package payload and checks that it carries an identity.
    /// </summary>
    /// <returns>The payload.</returns>
    private PayloadContent ReadPayload()
    {
        PayloadContent payload;
        try
        {
            payload = PayloadReader.Read(_options.PackagePath!, _diagnostics);
        }
        catch (InvalidDataException ex)
        {
            _diagnostics.Add("SBM3007", _options.PackagePath + " (" + ex.Message + ")");
            return new PayloadContent();
        }

        if (payload.Nuspec is not { Id.Length: > 0, Version.Length: > 0 })
        {
            _diagnostics.Add("SBM3007", _options.PackagePath + " (the package has no nuspec with an id and a version)");
        }

        return payload;
    }

    /// <summary>
    ///     Reads the bound assets files and builds the union graph over the bindings.
    /// </summary>
    /// <returns>The first assets file, for the project name.</returns>
    private AssetsFile? ReadAssets()
    {
        AssetsFile? first = null;
        var subjectId = _payload.Nuspec!.Id;
        _ownNames.Add(subjectId);

        // The assembly names that the build reports for the packaged project (a custom AssemblyName) are its own
        foreach (var assemblyName in _options.AssemblyNames.Select(Clean).OfType<string>())
        {
            _ownNames.Add(assemblyName);
        }

        var trusted = PackageFolderTrust.TrustedFolders(_options.PackageFolders);
        var reportedFolders = new HashSet<string>(PackageFolderTrust.PathComparer);
        foreach (var binding in _options.Assets.Where(b => b.TargetFrameworks.Count > 0))
        {
            var file = AssetsFile.Read(binding.Path, _diagnostics);
            if (file == null)
            {
                continue;
            }

            first ??= file;
            if (file.ProjectName is { Length: > 0 } projectName)
            {
                _ownNames.Add(projectName);
            }

            // Only the package folders of the NuGet configuration are read; the others of the file are refused (SBM3021)
            var folders = PackageFolderTrust.Select(
                file.PackageFolders,
                trusted,
                _options.TrustAssetsPackageFolders,
                reportedFolders,
                _diagnostics);

            foreach (var framework in binding.TargetFrameworks)
            {
                var target = file.FindTarget(framework, binding.RuntimeIdentifier);
                if (target == null)
                {
                    _diagnostics.Add("SBM3002", binding.Path + " (no target " + framework +
                                                (string.IsNullOrEmpty(binding.RuntimeIdentifier) ? string.Empty : "/" + binding.RuntimeIdentifier) + ")");
                    continue;
                }

                Ingest(file, folders, framework, target, subjectId);
            }
        }

        return first;
    }

    /// <summary>
    ///     Adds one bound target to the graph.
    /// </summary>
    /// <param name="file">The assets file.</param>
    /// <param name="packageFolders">The package folders of the file that may be read.</param>
    /// <param name="framework">The target framework.</param>
    /// <param name="entries">The entries of the target.</param>
    /// <param name="subjectId">The package id of the subject, whose own entry is skipped.</param>
    private void Ingest(AssetsFile file, IReadOnlyList<string> packageFolders, string framework, IReadOnlyList<AssetsTargetEntry> entries, string subjectId)
    {
        var usable = entries.Where(e => !string.Equals(e.Name, subjectId, StringComparison.OrdinalIgnoreCase)).ToList();
        var byName = new Dictionary<string, AssetsTargetEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in usable)
        {
            byName.TryAdd(entry.Name, entry);
        }

        var referenced = new HashSet<string>(usable.SelectMany(e => e.Dependencies.Keys), StringComparer.OrdinalIgnoreCase);
        var directPackages = file.DirectPackages(framework);
        var directProjects = file.DirectProjects(framework);
        var noDirectInfo = directPackages.Count == 0 && directProjects.Count == 0;

        foreach (var entry in usable)
        {
            var key = NodeKey(entry.Name, entry.Version);
            if (!_nodes.TryGetValue(key, out var node))
            {
                var library = file.Libraries.TryGetValue(entry.Name + "/" + entry.Version, out var found)
                    ? found
                    : new AssetsLibrary(entry.Name, entry.Version, entry.IsProject, null, null, []);
                node = new DependencyNode
                {
                    Key = key,
                    Id = entry.Name,
                    Version = NuGetVersion.Normalize(entry.Version),
                    Library = library,
                };
                if (!entry.IsProject)
                {
                    node.Metadata = PackageMetadataResolver.Resolve(packageFolders, library, _access);
                    if (node.Metadata == null)
                    {
                        _diagnostics.Add("SBM3003", entry.Name);
                    }
                }

                _nodes[key] = node;
            }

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
                    _ownNames.Add(Path.GetFileNameWithoutExtension(assemblyFile));
                }
            }

            if (entry.IsProject)
            {
                _ownNames.Add(entry.Name);
            }

            foreach (var child in entry.Dependencies.Keys
                         .Select(dependencyId => byName.TryGetValue(dependencyId, out var found) ? found : null)
                         .OfType<AssetsTargetEntry>())
            {
                node.Children.Add(NodeKey(child.Name, child.Version));
            }

            // The packaged project references a package directly when its framework lists it, and a project when its
            // restore data does or when nothing else depends on it
            var isRoot = !referenced.Contains(entry.Name);
            node.Direct |= entry.IsProject
                ? directProjects.Contains(entry.Name, StringComparer.OrdinalIgnoreCase) || isRoot
                : directPackages.Contains(entry.Name, StringComparer.OrdinalIgnoreCase) || (noDirectInfo && isRoot);
        }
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
    ///     Compares the nuspec dependencies with the restore graph (SBM3014).
    /// </summary>
    /// <param name="nuspec">The nuspec of the package.</param>
    /// <returns>The nuspec dependencies that no direct dependency of the graph satisfies.</returns>
    private List<NuspecDependency> CrossCheckNuspec(NuspecInfo nuspec)
    {
        var unmatched = new List<NuspecDependency>();
        foreach (var dependency in nuspec.Dependencies)
        {
            var present = _nodes.Values.Where(n => n.Direct && string.Equals(n.Id, dependency.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            var satisfied = present.Any(n => !NuGetVersion.TryParse(n.Version, out var version) ||
                                             NuGetVersion.Satisfies(dependency.Range, version));
            if (!satisfied)
            {
                // A direct dependency of the wrong version is a mismatch but is already recorded; one that is
                // missing altogether is recorded here with unknown completeness
                if (present.Count == 0)
                {
                    unmatched.Add(dependency);
                }

                _diagnostics.Add("SBM3014", dependency.Id);
            }
        }

        return unmatched;
    }

    /// <summary>
    ///     Creates the subject component.
    /// </summary>
    /// <param name="nuspec">The nuspec of the package.</param>
    /// <param name="kind">The subject kind.</param>
    /// <param name="assets">The first assets file, for the project name.</param>
    /// <returns>The subject.</returns>
    private Component CreateSubject(NuspecInfo nuspec, ComponentKind kind, AssetsFile? assets)
    {
        var version = NuGetVersion.Normalize(nuspec.Version);
        var purl = PackageUrl.Parse("pkg:nuget/" + Uri.EscapeDataString(nuspec.Id) + "@" + Uri.EscapeDataString(version));
        var supplierName = Clean(_options.Supplier) ?? nuspec.Authors;
        var url = Clean(_options.ManufacturerUrl) ?? nuspec.ProjectUrl ?? nuspec.RepositoryUrl;

        // A supplier that only repeats the assembly name or the package id is not a real supplier
        if (supplierName == null ||
            string.Equals(supplierName, nuspec.Id, StringComparison.OrdinalIgnoreCase) ||
            (assets?.ProjectName != null && string.Equals(supplierName, assets.ProjectName, StringComparison.OrdinalIgnoreCase)))
        {
            _diagnostics.Add("SBM3006", nuspec.Id);
        }

        var subject = new Component
        {
            Key = purl.Key,
            Kind = kind,
            Name = nuspec.Id,
            Version = version,
            Purl = purl.ToString(),
            Description = nuspec.Description,
            Copyright = nuspec.Copyright,
            Homepage = nuspec.ProjectUrl,
            SourceRepository = nuspec.RepositoryUrl,
            FileName = Path.GetFileName(_options.PackagePath!),
            DependencyCompleteness = Completeness.Complete,
            ContentCompleteness = Completeness.Complete,
        };
        if (supplierName != null)
        {
            subject.Supplier = new Party
            {
                Name = supplierName,
                Source = Clean(_options.Supplier) != null ? ValueSource.Caller : ValueSource.Declared,
            };
            subject.Manufacturer = new Party { Name = supplierName, Url = url, Source = subject.Supplier.Source };
        }

        subject.Classification.Executable = false;
        subject.Classification.Archive = true;
        subject.Classification.Structured = true;

        // First-party: the creator is the licensor, so the concluded license is the declared one (decision D23)
        var license = _licenses.Resolve(nuspec, nuspec.Id, _ => _payload.LicenseFileText, false);
        subject.DeclaredLicense = license.Declared;
        subject.ConcludedLicense = license.Concluded;
        subject.ConcludedProvenance = license.Provenance;
        if (license.Declared.IsExpression)
        {
            subject.ConcludedLicense = license.Declared;
            subject.ConcludedProvenance = LicenseProvenance.FirstParty;
        }
        else
        {
            _diagnostics.Add("SBM3010", nuspec.Id);
        }

        return subject;
    }

    /// <summary>
    ///     Fills the creation information (decision D22).
    /// </summary>
    /// <param name="nuspec">The nuspec of the package.</param>
    /// <param name="timestamp">The timestamp.</param>
    private void CreateCreationInfo(NuspecInfo nuspec, DateTimeOffset timestamp)
    {
        var author = Clean(_options.Author) ?? _subject.Supplier?.Name;
        if (author != null)
        {
            _model.Creation.Organizations.Add(new Party
            {
                Name = author,
                Url = Clean(_options.AuthorUrl) ?? nuspec.ProjectUrl ?? nuspec.RepositoryUrl,
                Email = Clean(_options.AuthorEmail),
                Source = Clean(_options.Author) != null ? ValueSource.Caller : ValueSource.Declared,
            });
        }

        _model.Creation.Tools.Add(new ToolInfo { Name = "SbomMark", Version = SbomMarkLibrary.Version, Vendor = "DEMA Consulting" });
        _model.Creation.Lifecycle = LifecyclePhase.Build;
        _model.Creation.Context = "Generated during dotnet pack from the produced package " + _subject.FileName;
        _model.Timestamp = timestamp;
    }

    /// <summary>
    ///     Creates the component of a graph node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The component.</returns>
    private Component CreateComponent(DependencyNode node)
    {
        var component = node.IsProject ? CreateProjectComponent(node) : CreatePackageComponent(node);
        component.DependencyCompleteness = Completeness.Complete;
        if (node.Frameworks.Count > 0)
        {
            component.Properties[GenerationProperties.TargetFrameworks] = string.Join(",", node.Frameworks);
        }

        _model.Components[component.Key] = component;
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
        var purlText = "pkg:nuget/" + Uri.EscapeDataString(node.Id) + "@" + Uri.EscapeDataString(node.Version);
        if (node.Metadata is { IsNuGetOrg: false, Source: { } source })
        {
            purlText += "?repository_url=" + Uri.EscapeDataString(source);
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

        // The supplier is inferred from the authors (decision D11)
        if (nuspec?.Authors is { } authors)
        {
            component.Supplier = new Party { Name = authors, Source = ValueSource.Inferred };
            component.Manufacturer = new Party
            {
                Name = authors,
                Url = nuspec.ProjectUrl ?? nuspec.RepositoryUrl,
                Source = ValueSource.Inferred,
            };
        }

        // The SHA-512 of the package file is the deployable hash (BSI)
        if (HexOfBase64(node.Library.Sha512) is { } sha512)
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
            var license = _licenses.Resolve(
                nuspec,
                node.Id,
                path => PackageMetadataResolver.ReadFileText(directory, path, _access),
                _options.ConcludeFromDeclared);
            component.DeclaredLicense = license.Declared;
            component.ConcludedLicense = license.Concluded;
            component.ConcludedProvenance = license.Provenance;

            // The notices of the code that the package redistributes (decision D25)
            if (node.Files.Count > 0 || node.Embedded)
            {
                component.NoticeText = PackageMetadataResolver.ReadNoticeText(directory, _access);
            }
        }

        if (node.Embedded)
        {
            component.Properties[GenerationProperties.Linkage] = GenerationProperties.EmbeddedSource;
        }

        return component;
    }

    /// <summary>
    ///     Creates the component of a project reference (decision D28).
    /// </summary>
    /// <param name="node">The project node.</param>
    /// <returns>The first-party component.</returns>
    private Component CreateProjectComponent(DependencyNode node)
    {
        var internalProject = node.Role == ProjectRole.BundledInternal;
        var version = internalProject ? _subject.Version : ResolvedProjectVersion(node.Version);
        var component = new Component
        {
            Name = node.Id,
            Version = version,
            Supplier = Clone(_subject.Supplier),
            Manufacturer = Clone(_subject.Manufacturer),
            SourceRepository = _subject.SourceRepository,
            Homepage = _subject.Homepage,
            DeclaredLicense = _subject.DeclaredLicense,
            ConcludedLicense = _subject.ConcludedLicense,
            ConcludedProvenance = _subject.ConcludedProvenance,
        };
        component.Properties[GenerationProperties.Provenance] = GenerationProperties.BuiltFromSource;
        if (internalProject)
        {
            // An internal project has no package identity, so it gets no NuGet purl
            component.Key = "component:" + node.Id + "@" + version;
        }
        else
        {
            var purl = PackageUrl.Parse("pkg:nuget/" + Uri.EscapeDataString(node.Id) +
                                        (version == null ? string.Empty : "@" + Uri.EscapeDataString(NuGetVersion.Normalize(version))));
            component.Key = purl.Key;
            component.Purl = purl.ToString();
            component.Version = version == null ? null : NuGetVersion.Normalize(version);
        }

        return component;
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
        var purl = PackageUrl.Parse("pkg:nuget/" + Uri.EscapeDataString(dependency.Id));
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

        _model.Components[component.Key] = component;
        return component;
    }

    /// <summary>
    ///     Adds the payload files and the contains and depends-on relationships.
    /// </summary>
    /// <param name="unmatched">The components of the unmatched nuspec dependencies.</param>
    private void AddRelationships(List<Component> unmatched)
    {
        // Payload files: each belongs to the dependency that contains it, else to the subject
        var owner = new Dictionary<string, Component>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in _nodes.Values.Where(n => n.Included))
        {
            foreach (var path in node.Files)
            {
                owner[path] = _components[node.Key];
            }
        }

        foreach (var entry in _payload.Entries)
        {
            var file = new FileEntry { Key = "file:" + entry.Path, Path = entry.Path };
            file.Hashes.AddMissing(entry.Hashes);
            file.Classification.Executable = entry.Content.Executable;
            file.Classification.Archive = entry.Content.Archive;
            file.Classification.Structured = entry.Content.Structured;
            _model.Files[file.Key] = file;
            var container = owner.TryGetValue(entry.Path, out var found) ? found : _subject;
            AddEdge(container.Key, RelationshipKind.Contains, null, file.Key);
        }

        // The subject's direct dependencies, looking through projects that are not listed
        var direct = new List<DependencyNode>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in _nodes.Values.Where(n => n.Direct))
        {
            CollectDirect(node, direct, visited);
        }

        foreach (var node in direct)
        {
            LinkFromSubject(node);
        }

        foreach (var node in _nodes.Values.Where(n => n.Included && n.IsProject && n.Role != ProjectRole.Packable))
        {
            AddEdge(_subject.Key, RelationshipKind.Contains, null, _components[node.Key].Key);
        }

        foreach (var component in unmatched)
        {
            AddEdge(_subject.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, component.Key);
        }

        // Dependencies between the recorded components
        foreach (var node in _nodes.Values.Where(n => n.Included))
        {
            foreach (var child in ExpandChildren(node))
            {
                AddEdge(_components[node.Key].Key, RelationshipKind.DependsOn, child.Scope, _components[child.Key].Key);
            }
        }

        // A recorded component that nothing reaches (its only parents were left out) hangs off the subject
        var reached = new HashSet<string>(_model.Relationships.Select(r => r.To), StringComparer.Ordinal);
        foreach (var node in _nodes.Values.Where(n => n.Included && !reached.Contains(_components[n.Key].Key)))
        {
            LinkFromSubject(node);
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

        foreach (var child in node.Children.Select(k => _nodes[k]))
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
    private IEnumerable<DependencyNode> ExpandChildren(DependencyNode node)
    {
        var result = new List<DependencyNode>();
        var visited = new HashSet<string>(StringComparer.Ordinal) { node.Key };
        foreach (var child in node.Children.Select(k => _nodes[k]))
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
    ///     Adds a relationship once.
    /// </summary>
    /// <param name="from">The source key.</param>
    /// <param name="kind">The relationship kind.</param>
    /// <param name="scope">The dependency scope, or null for contains.</param>
    /// <param name="to">The target key.</param>
    private void AddEdge(string from, RelationshipKind kind, DependencyScope? scope, string to)
    {
        if (from != to && _edges.Add(from + "|" + kind + "|" + to))
        {
            _model.Relationships.Add(new Relationship(from, kind, scope, to));
        }
    }

    /// <summary>
    ///     Maps every binary of the payload to a component (decision D6): the dependency that contains it, or the
    ///     subject when it is an assembly of the packaged project; any other binary is reported (SBM3016).
    /// </summary>
    private void AttributeBinaries()
    {
        var claimed = new HashSet<string>(
            _nodes.Values.Where(n => n.Included).SelectMany(n => n.Files),
            StringComparer.OrdinalIgnoreCase);
        foreach (var path in _payload.Entries.Where(e => e.Content.IsBinary && !claimed.Contains(e.Path)).Select(e => e.Path))
        {
            var stem = Path.GetFileNameWithoutExtension(path);
            if (stem.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
            {
                stem = stem.Substring(0, stem.Length - ".resources".Length);
            }

            if (!_ownNames.Contains(stem))
            {
                _diagnostics.Add("SBM3016", path);
            }
        }
    }

    /// <summary>
    ///     Reports the components that have no resolvable version (SBM3017).
    /// </summary>
    private void ReportUnresolvedVersions()
    {
        foreach (var component in _model.Components.Values.Where(c => c.Version == null &&
                                                                       !c.Properties.ContainsKey(GenerationProperties.VersionRange)))
        {
            _diagnostics.Add("SBM3017", component.Name);
        }
    }

    /// <summary>
    ///     Decodes a base64 hash to lowercase hex.
    /// </summary>
    /// <param name="base64">The base64 text, or null.</param>
    /// <returns>The hex text, or null when the text is missing, not base64, or not 64 bytes long.</returns>
    private static string? HexOfBase64(string? base64)
    {
        if (base64 is null || base64.Trim().Length == 0)
        {
            return null;
        }

        try
        {
            // A SHA-512 value is exactly 64 bytes; any other length is malformed data and is not recorded as SHA-512
            var bytes = Convert.FromBase64String(base64);
            return bytes.Length == 64 ? ContentHashes.ToHex(bytes) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Trims a caller value and turns an empty one into null.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The trimmed value, or null.</returns>
    internal static string? Clean(string? value) => value?.Trim() is { Length: > 0 } trimmed ? trimmed : null;

    /// <summary>
    ///     Copies a party.
    /// </summary>
    /// <param name="party">The party, or null.</param>
    /// <returns>The copy, or null.</returns>
    private static Party? Clone(Party? party) => party == null
        ? null
        : new Party { Kind = party.Kind, Name = party.Name, Email = party.Email, Url = party.Url, Source = party.Source };
}
