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


using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using DemaConsulting.SbomMark.Model;
using ModelComponent = DemaConsulting.SbomMark.Model.Component;
using ModelLifecyclePhase = DemaConsulting.SbomMark.Model.LifecyclePhase;
using ModelRelationship = DemaConsulting.SbomMark.Model.Relationship;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Reads SPDX 2.2 and 2.3 JSON into the neutral model.
/// </summary>
/// <remarks>
///     <para>
///         The version is probed in the raw JSON by the <see cref="FormatDetector"/>; the document is then deserialized
///         into SbomMark's own SPDX JSON types (<see cref="SpdxJsonDocument"/>, decision D29), which read SPDX 2.2 and
///         2.3 alike, and mapped per the Formats design. The
///         described elements are the union of <c>documentDescribes</c>, <c>DESCRIBES</c> and <c>DESCRIBED_BY</c>;
///         <c>hasFiles</c>, <c>CONTAINS</c> and <c>CONTAINED_BY</c> read as contains; the dependency relationship
///         types map onto the runtime, development and build scopes (decision D6), with the scope of the
///         <c>DEPENDS_ON</c> relationships to a component that does not ship from its comment line
///         <c>sbommark:dependencyScope</c> (decision D70); and <c>DEPENDS_ON NONE</c> and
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
    ///     The relationship type of a dependency.
    /// </summary>
    private const string DependsOn = "DEPENDS_ON";

    /// <summary>
    ///     The read type description of the document, which refuses a null element in every array that the SPDX types
    ///     define (decision D73).
    /// </summary>
    private static readonly JsonTypeInfo<SpdxJsonDocument> ReadType = ModeledArrays.ReadTypeInfo<SpdxJsonDocument>(SpdxJsonContext.Default);

    /// <summary>
    ///     Reads a detected SPDX document.
    /// </summary>
    /// <param name="detected">The detected format (SPDX 2.2 or 2.3) and the JSON text. Must not be null.</param>
    /// <param name="diagnostics">The list that receives the load diagnostics. Must not be null.</param>
    /// <returns>The loaded model (not yet canonicalized).</returns>
    /// <exception cref="JsonException">
    ///     Thrown when the JSON does not match the SPDX JSON types (a value of the wrong kind, an enumerated value outside
    ///     the specification, or a null element in an array that the SPDX types define).
    /// </exception>
    public static SbomModel Read(DetectedFormat detected, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var document = JsonSerializer.Deserialize(detected.Json, ReadType) ?? throw new JsonException();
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
        KeepDocument(document, model);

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
        model.CountUnmapped(FormatText.Annotations, document.Annotations?.Count ?? 0);
        model.CountUnmapped("snippets", document.Snippets?.Count ?? 0);
        model.CountUnmapped("external document references", document.ExternalDocumentRefs?.Count ?? 0);
        model.CountUnmapped("reviews", document.Revieweds?.Count ?? 0);
        model.CountUnmapped("document comment", string.IsNullOrWhiteSpace(document.Comment) ? 0 : 1);
        context.KeepRelationships();
        return model;
    }

    /// <summary>
    ///     Reads the creation information: timestamp, creators and comment.
    /// </summary>
    /// <param name="creation">The creation information, or null.</param>
    /// <param name="model">The model.</param>
    private static void ReadCreationInfo(SpdxJsonCreationInfo? creation, SbomModel model)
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
        ReadCreationComment(creation.Comment, model);
    }

    /// <summary>
    ///     Reads the creation comment: the lifecycle and context lines that the SPDX writer emits, and the rest as the
    ///     comment.
    /// </summary>
    /// <param name="comment">The creation comment, or null.</param>
    /// <param name="model">The model.</param>
    private static void ReadCreationComment(string? comment, SbomModel model)
    {
        var rest = new List<string>();
        foreach (var line in (comment ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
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
    /// <remarks>
    ///     An entry that SbomMark wrote for the text of a listed license has one of two shapes (decisions D77 and D84).
    ///     The entry named by the identifier and the hash of its text is the text of the packages that name it in a
    ///     comment line; it is stored under its own name and linked to nobody here. It is recognized only when the hash
    ///     matches the text, so a foreign entry that merely looks like one stays a foreign entry. The entry named by the
    ///     identifier alone is the shape of SbomMark 0.4.0, a text for the whole identifier that says nothing about the
    ///     component it belongs to: it is stored under the identifier, given to no component, and counted as data
    ///     without a component, so that a save as CycloneDX, where the text is on a component, reports it.
    /// </remarks>
    /// <param name="license">The entry.</param>
    /// <param name="model">The model.</param>
    private static void ReadExtractedLicense(SpdxJsonExtractedLicense license, SbomModel model)
    {
        if (license.LicenseId is not { Length: > 0 } id)
        {
            return;
        }

        var listed = false;
        var unattributed = false;
        if (id.StartsWith(FormatText.ListedLicenseTextPrefix, StringComparison.Ordinal))
        {
            if (SbomModel.TryGetListedTextId(id, out var listedId))
            {
                listed = license.ExtractedText != null &&
                         string.Equals(id, SbomModel.LicenseTextEntryId(listedId, license.ExtractedText), StringComparison.Ordinal);
            }
            else if (LicenseExpression.TryParse(id[FormatText.ListedLicenseTextPrefix.Length..], out var expression, out _) &&
                     expression!.IsSingleListedId)
            {
                id = expression.ToString();
                listed = true;
                unattributed = true;
            }
        }

        if (model.ExtractedLicenses.ContainsKey(id))
        {
            return;
        }

        var extracted = new ExtractedLicense
        {
            Id = id,
            Name = listed || license.Name == NoAssertion ? null : license.Name,
            Text = license.ExtractedText,
        };
        extracted.SeeAlso.AddRange(license.SeeAlsos ?? []);
        extracted.Extensions = KeepMembers(license.Extensions, null);
        model.ExtractedLicenses[id] = extracted;
        if (unattributed)
        {
            model.CountUnmapped(FormatText.UnattributedLicenseTexts);
        }
    }

    /// <summary>
    ///     Keeps the members that the types do not declare, with their raw JSON, in a bag.
    /// </summary>
    /// <param name="extensions">The members, or null.</param>
    /// <param name="bag">The bag to add to, or null to create one when there are members.</param>
    /// <returns>The bag, or null when it has no member.</returns>
    private static ExtensionBag? KeepMembers(Dictionary<string, JsonElement>? extensions, ExtensionBag? bag)
    {
        foreach (var member in extensions ?? [])
        {
            bag ??= new ExtensionBag(FormatFamily.Spdx);
            bag.Set(member.Key, BagJson.Compact(member.Value));
        }

        return bag;
    }

    /// <summary>
    ///     Keeps the document-level data that the model has no field for in the document bag (decision D21).
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="model">The model.</param>
    private static void KeepDocument(SpdxJsonDocument document, SbomModel model)
    {
        var bag = new ExtensionBag(FormatFamily.Spdx);
        KeepList(bag, FormatText.Annotations, document.Annotations);
        KeepList(bag, "externalDocumentRefs", document.ExternalDocumentRefs);
        KeepList(bag, "revieweds", document.Revieweds);
        KeepList(bag, "snippets", document.Snippets);
        if (!string.IsNullOrWhiteSpace(document.Comment))
        {
            bag.Set("comment", BagJson.String(document.Comment));
        }

        // The creators that are neither a tool nor an actor with a known prefix, and the extra creation members
        var creators = (document.CreationInfo?.Creators ?? [])
            .Where(c => !c.StartsWith("Tool:", StringComparison.Ordinal) && ParseActor(c) == null)
            .ToList();
        if (creators.Count > 0)
        {
            bag.Set("creationInfo/creators", BagJson.Strings(creators));
        }

        foreach (var member in document.CreationInfo?.Extensions ?? [])
        {
            bag.Set("creationInfo/" + member.Key, BagJson.Compact(member.Value));
        }

        KeepMembers(document.Extensions, bag);
        if (!bag.IsEmpty)
        {
            model.Extensions = bag;
        }
    }

    /// <summary>
    ///     Keeps a list of raw sections in a bag when it is not empty.
    /// </summary>
    /// <param name="bag">The bag.</param>
    /// <param name="name">The member name.</param>
    /// <param name="items">The items, or null.</param>
    private static void KeepList(ExtensionBag bag, string name, List<JsonElement>? items)
    {
        if (items is { Count: > 0 })
        {
            bag.Set(name, BagJson.Array(items));
        }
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
        if (rest.EndsWith(')') && open >= 0)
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
        Enum.GetValues<ModelLifecyclePhase>()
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
        private readonly HashSet<string> _knownEmpty = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The components that have <c>DEPENDS_ON NOASSERTION</c>.
        /// </summary>
        private readonly HashSet<string> _noAssertion = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The scope that the comment line <c>sbommark:dependencyScope</c> gives the <c>DEPENDS_ON</c> relationships
        ///     that reach a component that does not ship (decision D70).
        /// </summary>
        private readonly Dictionary<string, DependencyScope> _commentScopes = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The package file lists, applied once every file is known.
        /// </summary>
        private readonly List<(string Package, List<string> Files)> _hasFiles = [];

        /// <summary>
        ///     The relationships that the model cannot hold, with the element keys of the model, restored by a save in
        ///     the SPDX family (decision D21).
        /// </summary>
        private readonly List<SpdxJsonRelationship> _residual = [];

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
        public void ReadFile(SpdxJsonFile source)
        {
            var name = source.FileName ?? string.Empty;
            var path = (name.StartsWith("./", StringComparison.Ordinal) ? name.Substring(2) : name).TrimStart('/');
            var key = _keys.Allocate(source.SpdxId, "file:" + path);
            var file = new FileEntry
            {
                Key = key,
                Path = path,
                Copyright = source.CopyrightText is NoAssertion ? null : source.CopyrightText,
                ConcludedLicense = FormatText.ReadLicense(source.LicenseConcluded, key, _diagnostics),
            };
            _model.Files[key] = file;
            var unmappedChecksums = ReadChecksums(source.Checksums, file.Hashes);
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
            file.Extensions = KeepFile(source, unmappedChecksums);
        }

        /// <summary>
        ///     Reads a package as a component.
        /// </summary>
        /// <param name="source">The SPDX package.</param>
        public void ReadPackage(SpdxJsonPackage source)
        {
            var key = _keys.Allocate(
                source.SpdxId,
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

            // The waiver annotations are the properties of the component, and the other annotations stay in the package
            // for the unmapped count and the extension bag (issue 101)
            WaiverAnnotations.Extract(source, component, _diagnostics);

            if (ParseActor(source.Originator) is { } originator)
            {
                component.Originators.Add(originator);
            }

            if (source.DownloadLocation is not (null or NoAssertion or None))
            {
                component.Distribution = new DistributionRef { Url = source.DownloadLocation };
            }

            var unmappedChecksums = ReadChecksums(source.Checksums, component.Hashes);
            var unmappedRefs = ReadExternalRefs(source.ExternalRefs, component);
            var otherComment = ReadComment(source.Comment, component);
            var otherLicenseComments = ReadLicenseComments(source.LicenseComments, component);
            if (source.HasFiles is { Count: > 0 } files)
            {
                _hasFiles.Add((key, files));
            }

            // Package data that the model has no field for
            _model.CountUnmapped(FormatText.Annotations, source.Annotations?.Count ?? 0);
            _model.CountUnmapped(
                "license information from files",
                (source.LicenseInfoFromFiles ?? []).Count(l => l is not (NoAssertion or None)));
            var details = (string.IsNullOrWhiteSpace(source.Summary) ? 0 : 1) +
                          (string.IsNullOrWhiteSpace(source.SourceInfo) ? 0 : 1) +
                          Present(source.BuiltDate) +
                          Present(source.ReleaseDate) +
                          Present(source.ValidUntilDate);
            _model.CountUnmapped("package details", details);
            component.Extensions = KeepPackage(source, unmappedChecksums, unmappedRefs, otherComment, otherLicenseComments);
        }

        /// <summary>
        ///     Keeps a raw value in a bag when it is present and not JSON null.
        /// </summary>
        /// <param name="bag">The bag.</param>
        /// <param name="name">The member name.</param>
        /// <param name="value">The value, or null.</param>
        private static void KeepValue(ExtensionBag bag, string name, JsonElement? value)
        {
            if (Present(value) == 1)
            {
                bag.Set(name, BagJson.Compact(value!.Value));
            }
        }

        /// <summary>
        ///     Keeps a string in a bag when it is not empty.
        /// </summary>
        /// <param name="bag">The bag.</param>
        /// <param name="name">The member name.</param>
        /// <param name="text">The text, or null.</param>
        private static void KeepText(ExtensionBag bag, string name, string? text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                bag.Set(name, BagJson.String(text));
            }
        }

        /// <summary>
        ///     Keeps a list of strings in a bag when it is not empty.
        /// </summary>
        /// <param name="bag">The bag.</param>
        /// <param name="name">The member name.</param>
        /// <param name="items">The strings, or null.</param>
        private static void KeepTexts(ExtensionBag bag, string name, List<string>? items)
        {
            if (items is { Count: > 0 })
            {
                bag.Set(name, BagJson.Strings(items));
            }
        }

        /// <summary>
        ///     Keeps the data of a file that the model has no field for (decision D21).
        /// </summary>
        /// <param name="source">The SPDX file.</param>
        /// <param name="checksums">The checksums that the model did not take.</param>
        /// <returns>The bag, or null when nothing is kept.</returns>
        private static ExtensionBag? KeepFile(SpdxJsonFile source, List<SpdxJsonChecksum> checksums)
        {
            var bag = new ExtensionBag(FormatFamily.Spdx);
            KeepList(bag, FormatText.Annotations, source.Annotations);
            KeepText(bag, "comment", source.Comment);
            KeepTexts(bag, "fileContributors", source.FileContributors);
            KeepTexts(bag, "attributionTexts", source.AttributionTexts);
            KeepTexts(bag, "licenseInfoInFiles", source.LicenseInfoInFiles);
            KeepText(bag, "noticeText", source.NoticeText);
            KeepText(bag, "licenseComments", source.LicenseComments);
            if (checksums.Count > 0)
            {
                bag.Set("checksums", BagJson.Serialize(checksums, SpdxJsonContext.Default.ListSpdxJsonChecksum));
            }

            return KeepMembers(source.Extensions, bag) is { IsEmpty: false } kept ? kept : null;
        }

        /// <summary>
        ///     Keeps the data of a package that the model has no field for (decision D21).
        /// </summary>
        /// <param name="source">The SPDX package.</param>
        /// <param name="checksums">The checksums that the model did not take.</param>
        /// <param name="references">The external references that the model did not take.</param>
        /// <param name="comment">The comment lines that are no property, or null.</param>
        /// <param name="licenseComments">The license comment lines that are no provenance, or null.</param>
        /// <returns>The bag, or null when nothing is kept.</returns>
        private static ExtensionBag? KeepPackage(
            SpdxJsonPackage source,
            List<SpdxJsonChecksum> checksums,
            List<SpdxJsonExternalRef> references,
            string? comment,
            string? licenseComments)
        {
            var bag = new ExtensionBag(FormatFamily.Spdx);
            KeepList(bag, FormatText.Annotations, source.Annotations);
            KeepValue(bag, "builtDate", source.BuiltDate);
            KeepValue(bag, "releaseDate", source.ReleaseDate);
            KeepValue(bag, "validUntilDate", source.ValidUntilDate);
            KeepTexts(bag, "licenseInfoFromFiles", source.LicenseInfoFromFiles);
            KeepTexts(bag, "attributionTexts", source.AttributionTexts);
            KeepText(bag, "summary", source.Summary);
            KeepText(bag, "sourceInfo", source.SourceInfo);
            KeepText(bag, "comment", comment);
            KeepText(bag, "licenseComments", licenseComments);

            // NONE has a meaning of its own that the model cannot hold: there is no download location or home page
            if (source.DownloadLocation == None)
            {
                bag.Set("downloadLocation", BagJson.String(None));
            }

            if (source.Homepage == None)
            {
                bag.Set("homepage", BagJson.String(None));
            }

            if (checksums.Count > 0)
            {
                bag.Set("checksums", BagJson.Serialize(checksums, SpdxJsonContext.Default.ListSpdxJsonChecksum));
            }

            if (references.Count > 0)
            {
                bag.Set("externalRefs", BagJson.Serialize(references, SpdxJsonContext.Default.ListSpdxJsonExternalRef));
            }

            return KeepMembers(source.Extensions, bag) is { IsEmpty: false } kept ? kept : null;
        }

        /// <summary>
        ///     Keeps the relationships that the model cannot hold in the document bag.
        /// </summary>
        public void KeepRelationships()
        {
            if (_residual.Count == 0)
            {
                return;
            }

            _model.Extensions ??= new ExtensionBag(FormatFamily.Spdx);
            _model.Extensions.Set(
                "relationships",
                BagJson.Serialize(_residual, SpdxJsonContext.Default.ListSpdxJsonRelationship));
        }

        /// <summary>
        ///     Maps an element reference of a relationship that the model cannot hold: the document, NONE, NOASSERTION
        ///     and references into other documents stay as written, an element of this document becomes its key.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <returns>The reference to keep.</returns>
        private string? KeptReference(string? reference)
        {
            if (reference is null or DocumentId or None or NoAssertion ||
                reference.StartsWith("DocumentRef-", StringComparison.Ordinal))
            {
                return reference;
            }

            return _keys.TryResolve(reference, out var key) ? key : reference;
        }

        /// <summary>
        ///     Keeps a relationship that the model cannot hold, to be restored by a save in the SPDX family.
        /// </summary>
        /// <param name="relationship">The relationship.</param>
        private void KeepRelationship(SpdxJsonRelationship relationship) =>
            _residual.Add(new SpdxJsonRelationship
            {
                SpdxElementId = KeptReference(relationship.SpdxElementId),
                Comment = relationship.Comment,
                RelationshipType = relationship.RelationshipType,
                RelatedSpdxElement = KeptReference(relationship.RelatedSpdxElement),
                Extensions = relationship.Extensions,
            });

        /// <summary>
        ///     Adds a described element by SPDXID.
        /// </summary>
        /// <param name="reference">The SPDXID.</param>
        public void AddDescribed(string? reference)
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
        public void ReadRelationship(SpdxJsonRelationship relationship)
        {
            var from = relationship.SpdxElementId;
            var to = relationship.RelatedSpdxElement;
            var type = relationship.RelationshipType;

            // Relationships with the document: only DESCRIBES and DESCRIBED_BY are mapped
            if (from == DocumentId || to == DocumentId)
            {
                ReadDocumentRelationship(relationship);
                return;
            }

            // NONE and NOASSERTION targets of DEPENDS_ON are completeness statements (decision D20)
            if (to is None or NoAssertion)
            {
                ReadCompletenessStatement(relationship);
                return;
            }

            // Elements of other documents are not in the model
            if (IsExternalDocumentReference(from) || IsExternalDocumentReference(to))
            {
                _model.CountUnmapped("external document relationships");
                KeepRelationship(relationship);
                return;
            }

            if (!SpdxRelationshipTypes.Map(type, out var kind, out var scope, out var reversed))
            {
                _model.CountUnmapped(FormatText.RelationshipTypes);
                KeepRelationship(relationship);
                return;
            }

            if (!TryResolve(from, out var fromKey) || !TryResolve(to, out var toKey))
            {
                return;
            }

            var source = reversed ? toKey : fromKey;
            var target = reversed ? fromKey : toKey;
            var sourceType = type == SpdxRelationshipTypes.DefaultType(kind, scope) ? null : type;
            if (!AddEdge(source, kind, scope, target, relationship.Comment, sourceType))
            {
                KeepRelationship(relationship);
            }
            else if (SpdxRelationshipTypes.LinkageOf(type) is { } linkage && _model.Components.TryGetValue(target, out var linked))
            {
                // A link is a runtime dependency that states how it is linked (decision D39)
                linked.Properties.TryAdd(Generation.GenerationProperties.Linkage, linkage);
            }
        }

        /// <summary>
        ///     Reads a relationship with the document: only DESCRIBES and DESCRIBED_BY are mapped.
        /// </summary>
        /// <param name="relationship">The relationship, which names the document as one of its elements.</param>
        private void ReadDocumentRelationship(SpdxJsonRelationship relationship)
        {
            var from = relationship.SpdxElementId;
            var to = relationship.RelatedSpdxElement;
            var type = relationship.RelationshipType;
            if (type == "DESCRIBES" && from == DocumentId)
            {
                AddDescribed(to);
            }
            else if (type == "DESCRIBED_BY" && to == DocumentId)
            {
                AddDescribed(from);
            }
            else
            {
                _model.CountUnmapped(FormatText.RelationshipTypes);
                KeepRelationship(relationship);
            }
        }

        /// <summary>
        ///     Reads a relationship whose target is NONE or NOASSERTION: for DEPENDS_ON a completeness statement
        ///     (decision D20), otherwise an unmapped relationship.
        /// </summary>
        /// <param name="relationship">The relationship.</param>
        private void ReadCompletenessStatement(SpdxJsonRelationship relationship)
        {
            var from = relationship.SpdxElementId;
            var to = relationship.RelatedSpdxElement;
            var type = relationship.RelationshipType;
            if (type == DependsOn && TryResolve(from, out var subject))
            {
                (to == None ? _knownEmpty : _noAssertion).Add(subject);
            }
            else if (type != DependsOn)
            {
                _model.CountUnmapped(FormatText.RelationshipTypes);
                KeepRelationship(relationship);
            }
        }

        /// <summary>
        ///     Checks whether an SPDXID names an element of another document.
        /// </summary>
        /// <param name="reference">The SPDXID, or null.</param>
        /// <returns>True for a <c>DocumentRef-</c> identifier.</returns>
        private static bool IsExternalDocumentReference(string? reference) =>
            reference?.StartsWith("DocumentRef-", StringComparison.Ordinal) ?? false;

        /// <summary>
        ///     Applies the file lists, the describes default and the completeness statements.
        /// </summary>
        /// <param name="singlePackage">True when the document has exactly one package and no files.</param>
        public void Finish(bool singlePackage)
        {
            foreach (var (package, files) in _hasFiles)
            {
                foreach (var fileKey in files
                             .Select(file => TryResolve(file, out var resolved) ? resolved : null)
                             .OfType<string>())
                {
                    AddEdge(package, RelationshipKind.Contains, null, fileKey, null, null);
                }
            }

            // A document with a single package describes it, as the SPDX validator assumes
            if (_model.DescribedKeys.Count == 0 && singlePackage)
            {
                _model.DescribedKeys.Add(_model.Components.Keys.First());
            }

            ApplyCommentScopes();
            // DEPENDS_ON NONE is known-empty and DEPENDS_ON NOASSERTION is the explicit statement of known unknowns
            // (SPDX clause 11.1): incomplete, whether or not the component has other dependencies. Omitting both says
            // nothing about whether more relationships exist, so a component without a statement stays Unknown, with
            // or without listed dependencies, and in every document: completeness is never overstated
            foreach (var component in _model.Components.Values)
            {
                if (_knownEmpty.Contains(component.Key))
                {
                    component.DependencyCompleteness = Completeness.Complete;
                }
                else if (_noAssertion.Contains(component.Key))
                {
                    component.DependencyCompleteness = Completeness.Incomplete;
                }
            }
        }

        /// <summary>
        ///     Gives the plain <c>DEPENDS_ON</c> relationships that reach a component with the comment line
        ///     <c>sbommark:dependencyScope</c> the scope of that line (decision D70).
        /// </summary>
        /// <remarks>
        ///     The writer relates a component that does not ship to its own dependencies with <c>DEPENDS_ON</c> and
        ///     names the scope of a dependency that only such components reach in its comment, so the scope comes back
        ///     to the relationships. A relationship with another source type (a link, <c>DEPENDENCY_OF</c>) states its
        ///     own meaning and is left alone.
        /// </remarks>
        private void ApplyCommentScopes()
        {
            for (var i = 0; i < _model.Relationships.Count; i++)
            {
                var r = _model.Relationships[i];
                if (r.Kind == RelationshipKind.DependsOn && r.Scope == DependencyScope.Runtime && r.SourceType == null &&
                    _commentScopes.TryGetValue(r.To, out var scope))
                {
                    _model.Relationships[i] = r with { Scope = scope };
                }
            }
        }

        /// <summary>
        ///     Adds an edge, checking the model invariants: depends-on and derived-from never touch a file, and contains
        ///     starts at a component.
        /// </summary>
        /// <param name="from">The source key.</param>
        /// <param name="kind">The kind.</param>
        /// <param name="scope">The scope.</param>
        /// <param name="to">The target key.</param>
        /// <param name="comment">The comment, or null.</param>
        /// <param name="sourceType">The source relationship type when it differs from the derived one, or null.</param>
        /// <returns>True when the edge was added; false when the invariants reject it.</returns>
        private bool AddEdge(
            string from,
            RelationshipKind kind,
            DependencyScope? scope,
            string to,
            string? comment,
            string? sourceType)
        {
            var fileSource = _model.Files.ContainsKey(from);
            if (fileSource || (kind != RelationshipKind.Contains && _model.Files.ContainsKey(to)))
            {
                _model.CountUnmapped("file relationships");
                return false;
            }

            _model.Relationships.Add(new ModelRelationship(from, kind, scope, to, ModelOrdering.Clean(comment), sourceType));
            return true;
        }

        /// <summary>
        ///     Reads the purl and CPE references; others are counted.
        /// </summary>
        /// <param name="references">The references, or null.</param>
        /// <param name="component">The component.</param>
        /// <returns>The references that the model has no field for.</returns>
        private List<SpdxJsonExternalRef> ReadExternalRefs(List<SpdxJsonExternalRef>? references, ModelComponent component)
        {
            var unmapped = new List<SpdxJsonExternalRef>();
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
                    unmapped.Add(reference);
                }
            }

            return unmapped;
        }

        /// <summary>
        ///     Reads the <c>name=value</c> lines that the SPDX writer emits into the package comment.
        /// </summary>
        /// <param name="comment">The comment, or null.</param>
        /// <param name="component">The component.</param>
        /// <returns>The lines that are no property, joined with LF, or null when there are none.</returns>
        private string? ReadComment(string? comment, ModelComponent component)
        {
            var other = 0;
            var rest = new List<string>();
            foreach (var line in (comment ?? string.Empty).Replace("\r\n", "\n").Split('\n').Where(l => l.Trim().Length > 0))
            {
                var equals = line.IndexOf('=');
                var name = equals > 0 ? line.Substring(0, equals) : string.Empty;
                var value = equals > 0 ? line.Substring(equals + 1) : string.Empty;
                if (!PropertyNames.KnownPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)) ||
                    WaiverProperties.IsWaiverProperty(name))
                {
                    // A waiver line is no recorded waiver outside a REVIEW annotation; it stays an unmapped comment line
                    other++;
                    rest.Add(line);
                    continue;
                }

                // The scope of a component that does not ship belongs to the relationships that reach it (decision D70)
                if (name == PropertyNames.DependencyScope && value is "build" or "development")
                {
                    _commentScopes[component.Key] = value == "build" ? DependencyScope.Build : DependencyScope.Development;
                    continue;
                }

                ApplyCommentProperty(name, value, component);
            }

            _model.CountUnmapped("package comments", other > 0 ? 1 : 0);
            return rest.Count > 0 ? string.Join("\n", rest) : null;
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
                    component.Supplier.Source = FormatText.ParseSupplierSource(value);
                    break;
                case PropertyNames.SourceRepository:
                    component.SourceRepository = value;
                    break;
                case PropertyNames.Kind:
                    component.Kind = Enum.GetValues<ComponentKind>()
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
                    component.Properties[name] = Generation.GenerationProperties.NormalizeLoadedValue(name, value);
                    break;
            }
        }

        /// <summary>
        ///     Reads the license comments: the provenance line of a concluded license (decision D23).
        /// </summary>
        /// <param name="comments">The license comments, or null.</param>
        /// <param name="component">The component.</param>
        /// <returns>The lines other than the provenance line and its sentence, joined with LF, or null.</returns>
        private string? ReadLicenseComments(string? comments, ModelComponent component)
        {
            const string marker = PropertyNames.LicenseProvenance + "=";
            var lines = (comments ?? string.Empty).Replace("\r\n", "\n").Split('\n');
            var line = lines.FirstOrDefault(l => l.StartsWith(marker, StringComparison.Ordinal));
            if (component.ConcludedLicense.IsExpression)
            {
                component.ConcludedProvenance =
                    FormatText.ParseProvenance(line?.Substring(marker.Length)) ?? LicenseProvenance.Source;
            }

            if (line == null && !string.IsNullOrWhiteSpace(comments))
            {
                _model.CountUnmapped("license comments");
            }

            // The writer regenerates the provenance sentence and line; everything else is kept
            var other = lines.Where(l => !l.StartsWith(marker, StringComparison.Ordinal) &&
                                         !(line != null && l.StartsWith(SpdxWriter.ProvenanceSentencePrefix, StringComparison.Ordinal)))
                .ToList();
            return other.Exists(l => l.Trim().Length > 0) ? string.Join("\n", other) : null;
        }

        /// <summary>
        ///     Reads checksums; algorithms outside the neutral set and invalid values are counted.
        /// </summary>
        /// <param name="checksums">The checksums, or null.</param>
        /// <param name="target">The model hashes.</param>
        /// <returns>The checksums of algorithms outside the neutral set.</returns>
        private List<SpdxJsonChecksum> ReadChecksums(List<SpdxJsonChecksum>? checksums, ContentHashes target)
        {
            var unmapped = new List<SpdxJsonChecksum>();
            foreach (var checksum in checksums ?? [])
            {
                var algorithm = MapAlgorithm(checksum.Algorithm);
                if (algorithm == null)
                {
                    _model.CountUnmapped(FormatText.HashAlgorithms);
                    unmapped.Add(checksum);
                }
                else if (!target.TryAdd(algorithm.Value, checksum.ChecksumValue))
                {
                    _model.CountUnmapped("invalid hashes");
                    _model.UnrestoredCategories.Add("invalid hashes");
                }
            }

            return unmapped;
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
        ///     Counts a value that SbomMark only counts: present when it holds a value other than JSON null.
        /// </summary>
        /// <param name="value">The value as raw JSON, or null when absent.</param>
        /// <returns>1 when the value is present; otherwise 0.</returns>
        private static int Present(JsonElement? value) =>
            value is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } ? 1 : 0;

        /// <summary>
        ///     Maps a primary package purpose to a kind.
        /// </summary>
        /// <param name="purpose">The purpose, or null.</param>
        /// <returns>The kind; a missing purpose reads as a library.</returns>
        private static ComponentKind MapPurpose(string? purpose) => purpose switch
        {
            null or "LIBRARY" => ComponentKind.Library,
            "APPLICATION" => ComponentKind.Application,
            "FRAMEWORK" => ComponentKind.Framework,
            "CONTAINER" => ComponentKind.Container,
            "OPERATING_SYSTEM" => ComponentKind.OperatingSystem,
            "DEVICE" => ComponentKind.Device,
            "FIRMWARE" => ComponentKind.Firmware,
            "ARCHIVE" => ComponentKind.Archive,
            "FILE" => ComponentKind.File,
            _ => ComponentKind.Other,
        };

        /// <summary>
        ///     Maps an SPDX file type to a file kind.
        /// </summary>
        /// <param name="type">The file type.</param>
        /// <returns>The kind.</returns>
        private static FileKind MapFileType(string type) => type switch
        {
            "BINARY" => FileKind.Binary,
            "SOURCE" => FileKind.Source,
            "TEXT" => FileKind.Text,
            "ARCHIVE" => FileKind.Archive,
            "DOCUMENTATION" => FileKind.Documentation,
            "IMAGE" => FileKind.Image,
            "APPLICATION" => FileKind.Application,
            _ => FileKind.Other,
        };

        /// <summary>
        ///     Maps an SPDX checksum algorithm to a neutral one.
        /// </summary>
        /// <param name="algorithm">The SPDX algorithm.</param>
        /// <returns>The neutral algorithm, or null for SHA224, MD2, MD4, MD6 and ADLER32.</returns>
        private static HashAlgorithmId? MapAlgorithm(string? algorithm) => algorithm switch
        {
            "MD5" => HashAlgorithmId.Md5,
            "SHA1" => HashAlgorithmId.Sha1,
            "SHA256" => HashAlgorithmId.Sha256,
            "SHA384" => HashAlgorithmId.Sha384,
            "SHA512" => HashAlgorithmId.Sha512,
            "SHA3-256" => HashAlgorithmId.Sha3_256,
            "SHA3-384" => HashAlgorithmId.Sha3_384,
            "SHA3-512" => HashAlgorithmId.Sha3_512,
            "BLAKE2b-256" => HashAlgorithmId.Blake2b256,
            "BLAKE2b-384" => HashAlgorithmId.Blake2b384,
            "BLAKE2b-512" => HashAlgorithmId.Blake2b512,
            "BLAKE3" => HashAlgorithmId.Blake3,
            _ => null,
        };
    }
}
