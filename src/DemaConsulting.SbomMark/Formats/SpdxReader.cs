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


using CycloneDX.Spdx.Models.v2_3;
using CycloneDX.Spdx.Serialization;
using DemaConsulting.SbomMark.Model;
using ModelComponent = DemaConsulting.SbomMark.Model.Component;
using ModelLifecyclePhase = DemaConsulting.SbomMark.Model.LifecyclePhase;
using ModelRelationship = DemaConsulting.SbomMark.Model.Relationship;
using SpdxCreationInfo = CycloneDX.Spdx.Models.v2_3.CreationInfo;
using SpdxFile = CycloneDX.Spdx.Models.v2_3.File;
using SpdxPackage = CycloneDX.Spdx.Models.v2_3.Package;
using SpdxRelationship = CycloneDX.Spdx.Models.v2_3.Relationship;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Reads SPDX 2.2 and 2.3 JSON into the neutral model.
/// </summary>
/// <remarks>
///     <para>
///         The version is probed in the raw JSON by the <see cref="FormatDetector"/>, because the library model is
///         fixed at 2.3; the document is then deserialized with CycloneDX.Spdx and mapped per the Formats design. The
///         described elements are the union of <c>documentDescribes</c>, <c>DESCRIBES</c> and <c>DESCRIBED_BY</c>;
///         <c>hasFiles</c>, <c>CONTAINS</c> and <c>CONTAINED_BY</c> read as contains; the dependency relationship
///         types map onto the runtime, development and build scopes (decision D6); and <c>DEPENDS_ON NONE</c> and
///         <c>DEPENDS_ON NOASSERTION</c> read as completeness (decision D20).
///     </para>
///     <para>
///         Data the model has no field for (annotations, snippets, external document references, reviews, other
///         relationship types, unsupported hash algorithms and similar) is counted per category in
///         <see cref="SbomModel.UnmappedCounts"/>. Dangling references are dropped (SBM1101), duplicate SPDXIDs are
///         renamed (SBM1102), and invalid license expressions become NOASSERTION (SBM1104). Stateless and
///         thread-safe.
///     </para>
/// </remarks>
internal static class SpdxReader
{
    /// <summary>
    ///     The SPDXID of the document.
    /// </summary>
    private const string DocumentId = "SPDXRef-DOCUMENT";

    /// <summary>
    ///     The SPDX keyword for "no determination was made".
    /// </summary>
    private const string NoAssertion = "NOASSERTION";

    /// <summary>
    ///     The SPDX keyword for "there is none".
    /// </summary>
    private const string None = "NONE";

    /// <summary>
    ///     Reads a detected SPDX document.
    /// </summary>
    /// <param name="detected">The detected format (SPDX 2.2 or 2.3) and the JSON text. Must not be null.</param>
    /// <param name="diagnostics">The list that receives the load diagnostics. Must not be null.</param>
    /// <returns>The loaded model (not yet canonicalized).</returns>
    /// <exception cref="System.Text.Json.JsonException">Thrown when the JSON does not match the SPDX model.</exception>
    public static SbomModel Read(DetectedFormat detected, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var document = JsonSerializer.Deserialize(detected.Json);
        var model = new SbomModel
        {
            Origin = ModelOrigin.Loaded,
            SourceFormat = detected.Format,
            SourceIdentity = new SourceIdentity { SpdxNamespace = document.DocumentNamespace },
            Name = document.Name,
        };
        var context = new ReadContext(model, diagnostics);

        ReadCreationInfo(document.CreationInfo, model);
        foreach (var license in document.HasExtractedLicensingInfos ?? [])
        {
            ReadExtractedLicense(license, model);
        }

        // Files first, so that the packages' file lists resolve
        foreach (var file in document.Files ?? [])
        {
            context.ReadFile(file);
        }

        foreach (var package in document.Packages ?? [])
        {
            context.ReadPackage(package);
        }

        // The described elements, then the other relationships and the completeness statements
        foreach (var described in document.DocumentDescribes ?? [])
        {
            context.AddDescribed(described);
        }

        foreach (var relationship in document.Relationships ?? [])
        {
            context.ReadRelationship(relationship);
        }

        context.Finish(document.Packages?.Count == 1 && (document.Files?.Count ?? 0) == 0);

        // Document-level data that the model has no field for
        model.CountUnmapped("annotations", document.Annotations?.Count ?? 0);
        model.CountUnmapped("snippets", document.Snippets?.Count ?? 0);
        model.CountUnmapped("external document references", document.ExternalDocumentRefs?.Count ?? 0);
#pragma warning disable CS0618 // The deprecated reviews of SPDX 2.2 sources are counted on purpose
        model.CountUnmapped("reviews", document.Revieweds?.Count ?? 0);
#pragma warning restore CS0618
        model.CountUnmapped("document comment", string.IsNullOrWhiteSpace(document.Comment) ? 0 : 1);
        return model;
    }

    /// <summary>
    ///     Reads the creation information: timestamp, creators and comment.
    /// </summary>
    /// <param name="creation">The creation information, or null.</param>
    /// <param name="model">The model.</param>
    private static void ReadCreationInfo(SpdxCreationInfo? creation, SbomModel model)
    {
        if (creation == null)
        {
            return;
        }

        model.Timestamp = creation.Created == default ? null : FormatText.WholeSeconds(creation.Created);
        foreach (var creator in creation.Creators ?? [])
        {
            const string toolPrefix = "Tool:";
            if (creator.StartsWith(toolPrefix, StringComparison.Ordinal))
            {
                model.Creation.Tools.Add(ParseTool(creator.Substring(toolPrefix.Length).Trim()));
            }
            else if (ParseActor(creator) is { } party)
            {
                (party.Kind == PartyKind.Person ? model.Creation.Persons : model.Creation.Organizations).Add(party);
            }
            else
            {
                model.CountUnmapped("creators");
            }
        }

        // The lifecycle and context lines that the SPDX writer emits; the rest is the comment
        var rest = new List<string>();
        foreach (var line in (creation.Comment ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
        {
            if (line.StartsWith("Lifecycle: ", StringComparison.Ordinal) &&
                ParsePhase(line.Substring("Lifecycle: ".Length)) is { } phase)
            {
                model.Creation.Lifecycle = phase;
            }
            else if (line.StartsWith("Context: ", StringComparison.Ordinal))
            {
                model.Creation.Context = line.Substring("Context: ".Length);
            }
            else
            {
                rest.Add(line);
            }
        }

        model.Creation.Comment = ModelOrdering.Clean(string.Join("\n", rest));
    }

    /// <summary>
    ///     Reads an extracted-licensing entry.
    /// </summary>
    /// <param name="license">The entry.</param>
    /// <param name="model">The model.</param>
    private static void ReadExtractedLicense(ExtractedLicensingInfo license, SbomModel model)
    {
        if (string.IsNullOrEmpty(license.LicenseId) || model.ExtractedLicenses.ContainsKey(license.LicenseId))
        {
            return;
        }

        var extracted = new ExtractedLicense
        {
            Id = license.LicenseId,
            Name = license.Name == NoAssertion ? null : license.Name,
            Text = license.ExtractedText,
        };
        extracted.SeeAlso.AddRange(license.SeeAlsos ?? []);
        model.ExtractedLicenses[license.LicenseId] = extracted;
    }

    /// <summary>
    ///     Parses an SPDX actor: <c>Organization: name (email)</c> or <c>Person: name (email)</c>.
    /// </summary>
    /// <param name="text">The actor text, or null.</param>
    /// <returns>The party, or null for NOASSERTION, an empty name or an unknown prefix.</returns>
    internal static Party? ParseActor(string? text)
    {
        PartyKind kind;
        string rest;
        if (text == null)
        {
            return null;
        }

        if (text.StartsWith("Organization:", StringComparison.Ordinal))
        {
            kind = PartyKind.Organization;
            rest = text.Substring("Organization:".Length);
        }
        else if (text.StartsWith("Person:", StringComparison.Ordinal))
        {
            kind = PartyKind.Person;
            rest = text.Substring("Person:".Length);
        }
        else
        {
            return null;
        }

        // An optional email in parentheses ends the actor
        rest = rest.Trim();
        string? email = null;
        var open = rest.LastIndexOf('(');
        if (rest.EndsWith(")", StringComparison.Ordinal) && open >= 0)
        {
            email = ModelOrdering.Clean(rest.Substring(open + 1, rest.Length - open - 2));
            rest = rest.Substring(0, open).Trim();
        }

        return rest.Length == 0 ? null : new Party { Kind = kind, Name = rest, Email = email };
    }

    /// <summary>
    ///     Parses a tool creator <c>name-version</c>: the version starts after the last '-' that a digit follows.
    /// </summary>
    /// <param name="text">The text after <c>Tool:</c>.</param>
    /// <returns>The tool.</returns>
    private static ToolInfo ParseTool(string text)
    {
        var dash = text.LastIndexOf('-');
        return dash > 0 && dash + 1 < text.Length && char.IsDigit(text[dash + 1])
            ? new ToolInfo { Name = text.Substring(0, dash), Version = text.Substring(dash + 1) }
            : new ToolInfo { Name = text };
    }

    /// <summary>
    ///     Parses a lifecycle phase name as the SPDX writer writes it.
    /// </summary>
    /// <param name="text">The phase name.</param>
    /// <returns>The phase, or null when unknown.</returns>
    private static ModelLifecyclePhase? ParsePhase(string text) =>
        Enum.GetValues(typeof(ModelLifecyclePhase)).Cast<ModelLifecyclePhase>()
            .Where(p => SpdxWriter.PhaseText(p) == text)
            .Select(p => (ModelLifecyclePhase?)p)
            .FirstOrDefault();

    /// <summary>
    ///     The state of one read: the model under construction, the key allocator and the completeness statements.
    /// </summary>
    private sealed class ReadContext
    {
        /// <summary>
        ///     The model under construction.
        /// </summary>
        private readonly SbomModel _model;

        /// <summary>
        ///     The diagnostics.
        /// </summary>
        private readonly DiagnosticList _diagnostics;

        /// <summary>
        ///     The key allocator; a duplicate SPDXID gets a numeric suffix that keeps it a valid SPDXID.
        /// </summary>
        private readonly KeyAllocator _keys;

        /// <summary>
        ///     The components that have <c>DEPENDS_ON NONE</c>.
        /// </summary>
        private readonly HashSet<string> _knownEmpty = new(StringComparer.Ordinal);

        /// <summary>
        ///     The components that have <c>DEPENDS_ON NOASSERTION</c>.
        /// </summary>
        private readonly HashSet<string> _noAssertion = new(StringComparer.Ordinal);

        /// <summary>
        ///     The package file lists, applied once every file is known.
        /// </summary>
        private readonly List<(string Package, List<string> Files)> _hasFiles = [];

        /// <summary>
        ///     Initializes a new instance of the <see cref="ReadContext"/> class.
        /// </summary>
        /// <param name="model">The model under construction.</param>
        /// <param name="diagnostics">The diagnostics.</param>
        public ReadContext(SbomModel model, DiagnosticList diagnostics)
        {
            _model = model;
            _diagnostics = diagnostics;
            _keys = new KeyAllocator(diagnostics, "-");
        }

        /// <summary>
        ///     Reads a file.
        /// </summary>
        /// <param name="source">The SPDX file.</param>
        public void ReadFile(SpdxFile source)
        {
            var name = source.FileName ?? string.Empty;
            var path = (name.StartsWith("./", StringComparison.Ordinal) ? name.Substring(2) : name).TrimStart('/');
            var key = _keys.Allocate(source.SPDXID, "file:" + path);
            var file = new FileEntry
            {
                Key = key,
                Path = path,
                Copyright = source.CopyrightText is NoAssertion ? null : source.CopyrightText,
                ConcludedLicense = FormatText.ReadLicense(source.LicenseConcluded, key, _diagnostics),
            };
            _model.Files[key] = file;
            ReadChecksums(source.Checksums, file.Hashes);
            foreach (var type in source.FileTypes ?? [])
            {
                file.Kinds.Add(MapFileType(type));
            }

            // File data that the model has no field for
            var details = (source.Annotations?.Count ?? 0) +
                          (source.FileContributors?.Count ?? 0) +
                          (source.AttributionTexts?.Count ?? 0) +
                          (source.LicenseInfoInFiles ?? []).Count(l => l is not (NoAssertion or None)) +
                          (string.IsNullOrWhiteSpace(source.Comment) ? 0 : 1) +
                          (string.IsNullOrWhiteSpace(source.NoticeText) ? 0 : 1) +
                          (string.IsNullOrWhiteSpace(source.LicenseComments) ? 0 : 1);
            _model.CountUnmapped("file details", details);
        }

        /// <summary>
        ///     Reads a package as a component.
        /// </summary>
        /// <param name="source">The SPDX package.</param>
        public void ReadPackage(SpdxPackage source)
        {
            var key = _keys.Allocate(
                source.SPDXID,
                "component:" + source.Name + (source.VersionInfo == null ? string.Empty : "@" + source.VersionInfo));
            var component = new ModelComponent
            {
                Key = key,
                Kind = MapPurpose(source.PrimaryPackagePurpose),
                Name = source.Name ?? string.Empty,
                Version = source.VersionInfo,
                Supplier = ParseActor(source.Supplier),
                Description = source.Description,
                Copyright = source.CopyrightText is NoAssertion ? null : source.CopyrightText,
                FileName = source.PackageFileName,
                Homepage = source.Homepage is NoAssertion or None ? null : source.Homepage,
                DeclaredLicense = FormatText.ReadLicense(source.LicenseDeclared, key, _diagnostics),
                ConcludedLicense = FormatText.ReadLicense(source.LicenseConcluded, key, _diagnostics),
                NoticeText = source.AttributionTexts is { Count: > 0 } texts ? string.Join("\n\n", texts) : null,
            };
            _model.Components[key] = component;

            if (ParseActor(source.Originator) is { } originator)
            {
                component.Originators.Add(originator);
            }

            if (source.DownloadLocation is not (null or NoAssertion or None))
            {
                component.Distribution = new DistributionRef { Url = source.DownloadLocation };
            }

            ReadChecksums(source.Checksums, component.Hashes);
            ReadExternalRefs(source.ExternalRefs, component);
            ReadComment(source.Comment, component);
            ReadLicenseComments(source.LicenseComments, component);
            if (source.HasFiles is { Count: > 0 } files)
            {
                _hasFiles.Add((key, files));
            }

            // Package data that the model has no field for
            _model.CountUnmapped("annotations", source.Annotations?.Count ?? 0);
            _model.CountUnmapped(
                "license information from files",
                (source.LicenseInfoFromFiles ?? []).Count(l => l is not (NoAssertion or None)));
            var details = (string.IsNullOrWhiteSpace(source.Summary) ? 0 : 1) +
                          (string.IsNullOrWhiteSpace(source.SourceInfo) ? 0 : 1) +
                          (source.BuiltDate == null ? 0 : 1) +
                          (source.ReleaseDate == null ? 0 : 1) +
                          (source.ValidUntilDate == null ? 0 : 1);
            _model.CountUnmapped("package details", details);
        }

        /// <summary>
        ///     Adds a described element by SPDXID.
        /// </summary>
        /// <param name="reference">The SPDXID.</param>
        public void AddDescribed(string reference)
        {
            if (TryResolve(reference, out var key))
            {
                _model.DescribedKeys.Add(key);
            }
        }

        /// <summary>
        ///     Reads one relationship onto the relationship set.
        /// </summary>
        /// <param name="relationship">The relationship.</param>
        public void ReadRelationship(SpdxRelationship relationship)
        {
            var from = relationship.SpdxElementId;
            var to = relationship.RelatedSpdxElement;
            var type = relationship.RelationshipType;

            // Relationships with the document: only DESCRIBES and DESCRIBED_BY are mapped
            if (from == DocumentId || to == DocumentId)
            {
                if (type == RelationshipType.DESCRIBES && from == DocumentId)
                {
                    AddDescribed(to);
                }
                else if (type == RelationshipType.DESCRIBED_BY && to == DocumentId)
                {
                    AddDescribed(from);
                }
                else
                {
                    _model.CountUnmapped(FormatText.RelationshipTypes);
                }

                return;
            }

            // NONE and NOASSERTION targets of DEPENDS_ON are completeness statements (decision D20)
            if (to is None or NoAssertion)
            {
                if (type == RelationshipType.DEPENDS_ON && TryResolve(from, out var subject))
                {
                    (to == None ? _knownEmpty : _noAssertion).Add(subject);
                }
                else if (type != RelationshipType.DEPENDS_ON)
                {
                    _model.CountUnmapped(FormatText.RelationshipTypes);
                }

                return;
            }

            // Elements of other documents are not in the model
            if (from.StartsWith("DocumentRef-", StringComparison.Ordinal) ||
                to.StartsWith("DocumentRef-", StringComparison.Ordinal))
            {
                _model.CountUnmapped("external document relationships");
                return;
            }

            if (!Map(type, out var kind, out var scope, out var reversed))
            {
                _model.CountUnmapped(FormatText.RelationshipTypes);
                return;
            }

            if (!TryResolve(from, out var fromKey) || !TryResolve(to, out var toKey))
            {
                return;
            }

            var source = reversed ? toKey : fromKey;
            var target = reversed ? fromKey : toKey;
            AddEdge(source, kind, scope, target, relationship.Comment);
        }

        /// <summary>
        ///     Applies the file lists, the describes default and the completeness statements.
        /// </summary>
        /// <param name="singlePackage">True when the document has exactly one package and no files.</param>
        public void Finish(bool singlePackage)
        {
            foreach (var (package, files) in _hasFiles)
            {
                foreach (var file in files)
                {
                    if (TryResolve(file, out var fileKey))
                    {
                        AddEdge(package, RelationshipKind.Contains, null, fileKey, null);
                    }
                }
            }

            // A document with a single package describes it, as the SPDX validator assumes
            if (_model.DescribedKeys.Count == 0 && singlePackage)
            {
                _model.DescribedKeys.Add(_model.Components.Keys.First());
            }

            // A document that states its known unknowns (SPDX clause 11.1) knows the dependencies of every element it
            // does not mark; a document without any statement says nothing about completeness
            var statesCompleteness = _knownEmpty.Count + _noAssertion.Count > 0;
            foreach (var component in _model.Components.Values)
            {
                var hasDependencies = _model.Relationships.Exists(r =>
                    r.Kind == RelationshipKind.DependsOn && r.From == component.Key);
                if (_knownEmpty.Contains(component.Key))
                {
                    component.DependencyCompleteness = Completeness.Complete;
                }
                else if (_noAssertion.Contains(component.Key))
                {
                    component.DependencyCompleteness = hasDependencies ? Completeness.Incomplete : Completeness.Unknown;
                }
                else if (statesCompleteness)
                {
                    component.DependencyCompleteness = Completeness.Complete;
                }
            }
        }

        /// <summary>
        ///     Adds an edge, checking the model invariants: depends-on never touches a file, and contains starts at a
        ///     component.
        /// </summary>
        /// <param name="from">The source key.</param>
        /// <param name="kind">The kind.</param>
        /// <param name="scope">The scope.</param>
        /// <param name="to">The target key.</param>
        /// <param name="comment">The comment, or null.</param>
        private void AddEdge(string from, RelationshipKind kind, DependencyScope? scope, string to, string? comment)
        {
            var fileSource = _model.Files.ContainsKey(from);
            if (fileSource || (kind == RelationshipKind.DependsOn && _model.Files.ContainsKey(to)))
            {
                _model.CountUnmapped("file relationships");
                return;
            }

            _model.Relationships.Add(new ModelRelationship(from, kind, scope, to, ModelOrdering.Clean(comment)));
        }

        /// <summary>
        ///     Maps a relationship type onto a kind and scope.
        /// </summary>
        /// <param name="type">The SPDX type.</param>
        /// <param name="kind">The kind.</param>
        /// <param name="scope">The scope (depends-on only).</param>
        /// <param name="reversed">True when the related element is the source of the neutral edge.</param>
        /// <returns>False for types that the model cannot represent.</returns>
        private static bool Map(RelationshipType type, out RelationshipKind kind, out DependencyScope? scope, out bool reversed)
        {
            kind = RelationshipKind.DependsOn;
            scope = DependencyScope.Runtime;
            reversed = true;
            switch (type)
            {
                case RelationshipType.CONTAINS:
                    kind = RelationshipKind.Contains;
                    scope = null;
                    reversed = false;
                    return true;
                case RelationshipType.CONTAINED_BY:
                    kind = RelationshipKind.Contains;
                    scope = null;
                    return true;
                case RelationshipType.DEPENDS_ON:
                    reversed = false;
                    return true;
                case RelationshipType.DEPENDENCY_OF:
                case RelationshipType.RUNTIME_DEPENDENCY_OF:
                case RelationshipType.BUILD_DEPENDENCY_OF:
                    // A build dependency is a Maven compile scope, which ships (SPDX clause 11)
                    return true;
                case RelationshipType.DEV_DEPENDENCY_OF:
                case RelationshipType.TEST_DEPENDENCY_OF:
                case RelationshipType.DEV_TOOL_OF:
                case RelationshipType.TEST_TOOL_OF:
                    scope = DependencyScope.Development;
                    return true;
                case RelationshipType.BUILD_TOOL_OF:
                    scope = DependencyScope.Build;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        ///     Reads the purl and CPE references; others are counted.
        /// </summary>
        /// <param name="references">The references, or null.</param>
        /// <param name="component">The component.</param>
        private void ReadExternalRefs(List<ExternalRef>? references, ModelComponent component)
        {
            foreach (var reference in references ?? [])
            {
                if (reference.ReferenceType == "purl" && component.Purl == null)
                {
                    component.Purl = reference.ReferenceLocator;
                }
                else if (reference.ReferenceType is "cpe23Type" or "cpe22Type" && component.Cpe == null)
                {
                    component.Cpe = reference.ReferenceLocator;
                }
                else
                {
                    _model.CountUnmapped("external references");
                }
            }
        }

        /// <summary>
        ///     Reads the <c>name=value</c> lines that the SPDX writer emits into the package comment.
        /// </summary>
        /// <param name="comment">The comment, or null.</param>
        /// <param name="component">The component.</param>
        private void ReadComment(string? comment, ModelComponent component)
        {
            var other = 0;
            foreach (var line in (comment ?? string.Empty).Replace("\r\n", "\n").Split('\n').Where(l => l.Trim().Length > 0))
            {
                var equals = line.IndexOf('=');
                var name = equals > 0 ? line.Substring(0, equals) : string.Empty;
                var value = equals > 0 ? line.Substring(equals + 1) : string.Empty;
                if (!PropertyNames.KnownPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)))
                {
                    other++;
                    continue;
                }

                ApplyCommentProperty(name, value, component);
            }

            _model.CountUnmapped("package comments", other > 0 ? 1 : 0);
        }

        /// <summary>
        ///     Applies one known comment property to a component.
        /// </summary>
        /// <param name="name">The property name.</param>
        /// <param name="value">The property value.</param>
        /// <param name="component">The component.</param>
        private static void ApplyCommentProperty(string name, string value, ModelComponent component)
        {
            switch (name)
            {
                case PropertyNames.BsiExecutable:
                    component.Classification.Executable = value == PropertyNames.Executable;
                    break;
                case PropertyNames.BsiArchive:
                    component.Classification.Archive = value == PropertyNames.Archive;
                    break;
                case PropertyNames.BsiStructured:
                    component.Classification.Structured = value == PropertyNames.Structured;
                    break;
                case PropertyNames.SupplierSource when component.Supplier != null:
                    component.Supplier.Source = value == "inferred" ? ValueSource.Inferred : ValueSource.Declared;
                    break;
                case PropertyNames.SourceRepository:
                    component.SourceRepository = value;
                    break;
                case PropertyNames.Kind:
                    component.Kind = Enum.GetValues(typeof(ComponentKind)).Cast<ComponentKind>()
                        .Where(k => SpdxWriter.KindText(k) == value)
                        .DefaultIfEmpty(component.Kind)
                        .First();
                    break;
                case "sbommark:homepage":
                    component.Homepage = value;
                    break;
                case "sbommark:distribution":
                    component.Distribution = new DistributionRef { Url = value };
                    break;
                default:
                    component.Properties[name] = value;
                    break;
            }
        }

        /// <summary>
        ///     Reads the license comments: the provenance line of a concluded license (decision D23).
        /// </summary>
        /// <param name="comments">The license comments, or null.</param>
        /// <param name="component">The component.</param>
        private void ReadLicenseComments(string? comments, ModelComponent component)
        {
            const string marker = PropertyNames.LicenseProvenance + "=";
            var line = (comments ?? string.Empty).Replace("\r\n", "\n").Split('\n')
                .FirstOrDefault(l => l.StartsWith(marker, StringComparison.Ordinal));
            if (component.ConcludedLicense.IsExpression)
            {
                component.ConcludedProvenance =
                    FormatText.ParseProvenance(line?.Substring(marker.Length)) ?? LicenseProvenance.Source;
            }

            if (line == null && !string.IsNullOrWhiteSpace(comments))
            {
                _model.CountUnmapped("license comments");
            }
        }

        /// <summary>
        ///     Reads checksums; algorithms outside the neutral set and invalid values are counted.
        /// </summary>
        /// <param name="checksums">The checksums, or null.</param>
        /// <param name="target">The model hashes.</param>
        private void ReadChecksums(List<Checksum>? checksums, ContentHashes target)
        {
            foreach (var checksum in checksums ?? [])
            {
                var algorithm = MapAlgorithm(checksum.Algorithm);
                if (algorithm == null)
                {
                    _model.CountUnmapped(FormatText.HashAlgorithms);
                }
                else if (!target.TryAdd(algorithm.Value, checksum.ChecksumValue))
                {
                    _model.CountUnmapped("invalid hashes");
                }
            }
        }

        /// <summary>
        ///     Resolves an SPDXID; a dangling one is reported (SBM1101).
        /// </summary>
        /// <param name="reference">The SPDXID.</param>
        /// <param name="key">The key when resolved.</param>
        /// <returns>True when resolved.</returns>
        private bool TryResolve(string? reference, out string key)
        {
            if (_keys.TryResolve(reference, out var found))
            {
                key = found!;
                return true;
            }

            _diagnostics.Add("SBM1101", reference);
            key = string.Empty;
            return false;
        }

        /// <summary>
        ///     Maps a primary package purpose to a kind.
        /// </summary>
        /// <param name="purpose">The purpose, or null.</param>
        /// <returns>The kind; a missing purpose reads as a library.</returns>
        private static ComponentKind MapPurpose(PrimaryPackagePurposeType? purpose) => purpose switch
        {
            null or PrimaryPackagePurposeType.LIBRARY => ComponentKind.Library,
            PrimaryPackagePurposeType.APPLICATION => ComponentKind.Application,
            PrimaryPackagePurposeType.FRAMEWORK => ComponentKind.Framework,
            PrimaryPackagePurposeType.CONTAINER => ComponentKind.Container,
            PrimaryPackagePurposeType.OPERATING_SYSTEM => ComponentKind.OperatingSystem,
            PrimaryPackagePurposeType.DEVICE => ComponentKind.Device,
            PrimaryPackagePurposeType.FIRMWARE => ComponentKind.Firmware,
            PrimaryPackagePurposeType.ARCHIVE => ComponentKind.Archive,
            PrimaryPackagePurposeType.FILE => ComponentKind.File,
            _ => ComponentKind.Other,
        };

        /// <summary>
        ///     Maps an SPDX file type to a file kind.
        /// </summary>
        /// <param name="type">The file type.</param>
        /// <returns>The kind.</returns>
        private static FileKind MapFileType(FileType type) => type switch
        {
            FileType.BINARY => FileKind.Binary,
            FileType.SOURCE => FileKind.Source,
            FileType.TEXT => FileKind.Text,
            FileType.ARCHIVE => FileKind.Archive,
            FileType.DOCUMENTATION => FileKind.Documentation,
            FileType.IMAGE => FileKind.Image,
            FileType.APPLICATION => FileKind.Application,
            _ => FileKind.Other,
        };

        /// <summary>
        ///     Maps an SPDX checksum algorithm to a neutral one.
        /// </summary>
        /// <param name="algorithm">The SPDX algorithm.</param>
        /// <returns>The neutral algorithm, or null for SHA224, MD2, MD4, MD6 and ADLER32.</returns>
        private static HashAlgorithmId? MapAlgorithm(ChecksumAlgorithm algorithm) => algorithm switch
        {
            ChecksumAlgorithm.MD5 => HashAlgorithmId.Md5,
            ChecksumAlgorithm.SHA1 => HashAlgorithmId.Sha1,
            ChecksumAlgorithm.SHA256 => HashAlgorithmId.Sha256,
            ChecksumAlgorithm.SHA384 => HashAlgorithmId.Sha384,
            ChecksumAlgorithm.SHA512 => HashAlgorithmId.Sha512,
            ChecksumAlgorithm.SHA3_256 => HashAlgorithmId.Sha3_256,
            ChecksumAlgorithm.SHA3_384 => HashAlgorithmId.Sha3_384,
            ChecksumAlgorithm.SHA3_512 => HashAlgorithmId.Sha3_512,
            ChecksumAlgorithm.BLAKE2b_256 => HashAlgorithmId.Blake2b256,
            ChecksumAlgorithm.BLAKE2b_384 => HashAlgorithmId.Blake2b384,
            ChecksumAlgorithm.BLAKE2b_512 => HashAlgorithmId.Blake2b512,
            ChecksumAlgorithm.BLAKE3 => HashAlgorithmId.Blake3,
            _ => null,
        };
    }
}
