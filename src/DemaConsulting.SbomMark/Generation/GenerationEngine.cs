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
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Runs the generation pipeline for one package: inputs, payload, the detectors, package metadata, licenses, subject
///     and creation information; the graph-to-model half is the <see cref="DependencyGraphStage"/> that the folder
///     engine shares.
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
    private readonly SortedDictionary<string, DependencyNode> _nodes = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     The names of the project's own assemblies, in lowercase.
    /// </summary>
    private readonly HashSet<string> _ownNames = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     The license resolver of the run.
    /// </summary>
    private readonly LicenseResolver _licenses;

    /// <summary>
    ///     The package folders that the run read with reduced file-access guarantees (SBM3018).
    /// </summary>
    private readonly FileAccessReport _access = new();

    /// <summary>
    ///     The stage that turns the graph into the components and relationships of the model.
    /// </summary>
    private readonly DependencyGraphStage _stage;

    /// <summary>
    ///     The payload of the package.
    /// </summary>
    private PayloadContent _payload = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="GenerationEngine"/> class.
    /// </summary>
    /// <param name="options">The options.</param>
    private GenerationEngine(SbomGenerationOptions options)
    {
        _options = options;
        _licenses = new LicenseResolver(_model, _diagnostics);
        _stage = new DependencyGraphStage(options, _diagnostics, _model, _nodes, _access, _licenses, _ownNames);
    }

    /// <summary>
    ///     Generates the model of a package.
    /// </summary>
    /// <param name="options">The generation options.</param>
    /// <returns>The model, the warnings and information of the run, the payload binaries that nothing attributed (SBM3016, reported after the decoration), and the unresolved licenses (SBM3004 or SBM3045, reported after the decoration).</returns>
    /// <exception cref="ArgumentException">Thrown when the subject kind is not known.</exception>
    /// <exception cref="SbomException">Thrown with the error diagnostics when an input is missing or invalid.</exception>
    public static (SbomModel Model, IReadOnlyList<SbomDiagnostic> Diagnostics, IReadOnlyList<string> Unattributed, IReadOnlyList<UnresolvedLicense> UnresolvedLicenses) Run(SbomGenerationOptions options)
    {
        var engine = new GenerationEngine(options);
        engine.Execute();
        return (engine._model, engine._diagnostics.ToList(), engine._stage.UnattributedBinaries, engine._stage.UnresolvedLicenses);
    }

    /// <summary>
    ///     Runs the pipeline.
    /// </summary>
    private void Execute()
    {
        // An explicit kind is validated first (an unknown kind fails before any input is read); without one the kind
        // follows the package type of the nuspec, which is known after the payload is read (decision D76)
        var explicitKind = string.IsNullOrWhiteSpace(_options.SubjectKind) ? (ComponentKind?)null : ParseKind(_options.SubjectKind);
        var detectors = DetectorSelection.Select(_options, _diagnostics);
        var restoreGraph = detectors.Any(d => d is AssetsDetector);
        var timestamp = ValidateInputs(restoreGraph);

        // The SBOMs of the packages are read for the packages that a detector of the dependencies found
        if (detectors.Any(d => d is EmbeddedSbomDetector) && !detectors.Any(d => d is AssetsDetector or PackagesConfigDetector or NuspecDetector))
        {
            _diagnostics.Add("SBM3025", GenerationProperties.EmbeddedSbomDetector + ": it reads the SBOMs of the packages that " +
                                        GenerationProperties.ProjectAssetsDetector + ", " + GenerationProperties.PackagesConfigDetector + " or " +
                                        GenerationProperties.NuspecDetector + " finds, so name one of them too");
        }

        ThrowIfErrors();

        // Payload
        _payload = ReadPayload();
        ThrowIfErrors();
        var nuspec = _payload.Nuspec!;
        CrossCheckIdentity(nuspec);
        var kind = explicitKind ?? (nuspec.IsDotnetTool ? ComponentKind.Application : ComponentKind.Library);

        // Detectors: the restore graph and package metadata, and the evidence of the plugins (decision D31); the
        // detectors that merge into the model run after the classification
        var state = RunDetectors(detectors.Where(d => d is not IPostClassificationDetector).ToList(), nuspec);
        ThrowIfErrors();
        var assets = state.FirstAssets;
        var declaredIds = new HashSet<string>(nuspec.Dependencies.Select(d => d.Id), StringComparer.OrdinalIgnoreCase);
        var unmatched = CrossCheckNuspec(nuspec, restoreGraph);
        _stage.Classify(_payload, declaredIds);

        // The dependencies of the subject are complete when the restore graph lists them, or when a package list does
        // and every package of it could be read (decision D35)
        var complete = restoreGraph || (GraphIsComplete(state) && unmatched.Count == 0);

        // Subject, creation information, components and relationships
        var subject = CreateSubject(nuspec, kind, assets, complete);
        _model.Components[subject.Key] = subject;
        _model.DescribedKeys.Add(subject.Key);
        CreateCreationInfo(nuspec, subject, timestamp);
        _stage.Build(subject, unmatched, null, true);

        // The SBOMs that the dependencies carry are merged beneath them (decision D32)
        _stage.RunPostClassificationDetectors(detectors.OfType<IPostClassificationDetector>(), state);

        // The components of the plugins join the model; the components of the standard detectors win (decision D31)
        _stage.CombinePlugins(state);

        // An input SBOM that cannot be used is an error, not a fallback: the caller named it as evidence
        ThrowIfErrors();
        _model.ArtifactType = ArtifactType.Nupkg;
        _model.NamespaceBase = Clean(_options.NamespaceBase);
        _model.RandomIdentity = _options.RandomIdentity;
        _model.Timestamp = timestamp;
        _stage.ReportUnresolvedVersions();
        _access.Report(_diagnostics);
    }

    /// <summary>
    ///     Checks whether the packages list is the evidence of the dependencies of the subject and every recorded
    ///     package could be read: the <c>packages-config</c> detector read its files without a skipped entry and no
    ///     recorded node has unknown completeness. A node that the options leave out of the output is still a package
    ///     whose dependencies are not known, so it counts.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <returns>True when the dependencies of the subject are complete.</returns>
    private bool GraphIsComplete(DetectionState state) =>
        state.ListEvidenceComplete == true &&
        !_nodes.Values.Any(n => n.Role != ProjectRole.Unlisted && n.DependencyCompleteness == Completeness.Unknown);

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
        if (Enum.TryParse(normalized, true, out ComponentKind kind) && Enum.IsDefined<ComponentKind>(kind))
        {
            return kind;
        }

        throw new ArgumentException($"The subject kind '{text}' is not known.", nameof(text));
    }

    /// <summary>
    ///     Runs the detectors in order and returns the state that they filled.
    /// </summary>
    /// <param name="detectors">The detectors of the run.</param>
    /// <param name="nuspec">The nuspec of the package.</param>
    /// <returns>The state with the restore graph and the detections of the plugins.</returns>
    private DetectionState RunDetectors(IReadOnlyList<IDetector> detectors, NuspecInfo nuspec)
    {
        // The assemblies of the packaged project are its own: the package id, and the names that the build reports
        // (a custom AssemblyName)
        _ownNames.Add(nuspec.Id);
        foreach (var assemblyName in _options.AssemblyNames.Select(Clean).OfType<string>())
        {
            _ownNames.Add(assemblyName);
        }

        var state = new DetectionState(
            _options,
            _diagnostics,
            _access,
            _nodes,
            _ownNames,
            new SubjectIdentity(nuspec.Id, NuGetVersion.Normalize(nuspec.Version), SubjectPackageUrl(nuspec).ToString()))
        {
            Nuspec = nuspec,
        };
        foreach (var detector in detectors)
        {
            detector.Detect(state);
            state.Ran.Add(detector.Name);
        }

        return state;
    }

    /// <summary>
    ///     Gets the package URL of the subject.
    /// </summary>
    /// <param name="nuspec">The nuspec of the package.</param>
    /// <returns>The canonical package URL.</returns>
    private static PackageUrl SubjectPackageUrl(NuspecInfo nuspec) =>
        PackageUrl.Parse("pkg:nuget/" + Uri.EscapeDataString(nuspec.Id) + "@" + Uri.EscapeDataString(NuGetVersion.Normalize(nuspec.Version)));

    /// <summary>
    ///     Validates the inputs that do not need a file, and resolves the timestamp.
    /// </summary>
    /// <param name="restoreGraph">True when the restore graph detector runs, which needs a bound assets file.</param>
    /// <returns>The timestamp of the SBOM.</returns>
    private DateTimeOffset ValidateInputs(bool restoreGraph)
    {
        if (string.IsNullOrWhiteSpace(_options.PackagePath) || !File.Exists(_options.PackagePath))
        {
            _diagnostics.Add("SBM3007", _options.PackagePath ?? "(no package path)");
        }

        if (Clean(_options.NamespaceBase) is { } namespaceBase && !IsValidNamespaceBase(namespaceBase))
        {
            _diagnostics.Add("SBM3011", _options.NamespaceBase);
        }

        if (restoreGraph && _options.Assets.Count == 0)
        {
            _diagnostics.Add(DiagnosticCatalog.InvalidAssetsFile, "no assets file is bound");
        }

        if (restoreGraph)
        {
            foreach (var binding in _options.Assets.Where(b => b.TargetFrameworks.Count == 0))
            {
                _diagnostics.Add("SBM3002", binding.Path + " (no target framework)");
            }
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
    ///     Checks a home page of the subject: an absolute http or https URL.
    /// </summary>
    /// <param name="text">The URL.</param>
    /// <returns>True when the URL is valid.</returns>
    internal static bool IsValidHomePage(string text) =>
        Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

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
        catch (Exception ex) when (PayloadReader.IsUnreadableArchive(ex))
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
    ///     Compares the nuspec dependencies with the dependencies that the detectors found (SBM3014).
    /// </summary>
    /// <param name="nuspec">The nuspec of the package.</param>
    /// <param name="restoreGraph">
    ///     True when the restore graph ran: only then does a dependency that the graph does not satisfy mean a stale
    ///     restore or a handwritten nuspec (SBM3014); without a graph the <c>nuspec</c> detector reports what it did not
    ///     find (SBM3003).
    /// </param>
    /// <returns>The nuspec dependencies that no direct dependency of the graph satisfies.</returns>
    private List<NuspecDependency> CrossCheckNuspec(NuspecInfo nuspec, bool restoreGraph)
    {
        var unmatched = new List<NuspecDependency>();
        foreach (var dependency in nuspec.Dependencies)
        {
            var present = _nodes.Values.Where(n => n.Direct && string.Equals(n.Id, dependency.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            var satisfied = present.Any(n => !NuGetVersion.TryParse(n.Version, out var version) ||
                                             (n.IsProject && version.ToNormalizedString() == "0.0.0") ||
                                             NuGetVersion.Satisfies(dependency.Range, version));
            if (!satisfied)
            {
                // A direct dependency of the wrong version is a mismatch but is already recorded; one that is
                // missing altogether is recorded here with unknown completeness
                if (present.Count == 0)
                {
                    unmatched.Add(dependency);
                }

                if (restoreGraph)
                {
                    _diagnostics.Add("SBM3014", dependency.Id);
                }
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
    /// <param name="restoreGraph">True when the restore graph ran; without it the dependencies of the subject are unknown.</param>
    /// <returns>The subject.</returns>
    private Component CreateSubject(NuspecInfo nuspec, ComponentKind kind, AssetsFile? assets, bool restoreGraph)
    {
        var version = NuGetVersion.Normalize(nuspec.Version);
        var purl = SubjectPackageUrl(nuspec);
        var supplierName = Clean(_options.Supplier) ?? NuspecInfo.NormalizeAuthors(nuspec.Authors);
        var url = Clean(_options.ManufacturerUrl) ?? nuspec.ProjectUrl ?? nuspec.RepositoryUrl;

        // A supplier that only repeats the package id or the project name of the assets file is not a real supplier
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
            DependencyCompleteness = restoreGraph ? Completeness.Complete : Completeness.Unknown,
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
        var license = _licenses.Resolve(nuspec, nuspec.Id, _ => _payload.LicenseFileText, false, reportUnresolved: false);
        if (license.Unresolved)
        {
            // Reported with the other components after the decoration, which can state the license (decision D51)
            _stage.AddUnresolvedLicense(subject.Key, nuspec.Id);
        }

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
    /// <param name="subject">The subject component.</param>
    /// <param name="timestamp">The timestamp.</param>
    private void CreateCreationInfo(NuspecInfo nuspec, Component subject, DateTimeOffset timestamp)
    {
        var author = Clean(_options.Author) ?? subject.Supplier?.Name;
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
        _model.Creation.Context = "Generated during dotnet pack from the produced package " + subject.FileName;
        _model.Timestamp = timestamp;
    }

    /// <summary>
    ///     Decodes a base64 hash to lowercase hex.
    /// </summary>
    /// <param name="base64">The base64 text, or null.</param>
    /// <returns>The hex text, or null when the text is missing, not base64, or not 64 bytes long.</returns>
    internal static string? HexOfBase64(string? base64)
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
}
