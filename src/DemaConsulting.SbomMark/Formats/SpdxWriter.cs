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
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Writes the neutral model as SPDX 2.3 JSON, natively through SbomMark's own SPDX JSON types.
/// </summary>
/// <remarks>
///     <para>
///         The writer builds SbomMark's own SPDX 2.3 JSON types (<see cref="SpdxJsonDocument"/>, decision D29) from the
///         neutral model and serializes them with <see cref="SpdxJsonContext"/>; it never converts a CycloneDX document. The
///         output satisfies the semantic rules that the official SPDX validator checks: a SHA-1 on every file,
///         <c>filesAnalyzed</c> true only with files, a verification code only with files, creators, DESCRIBES
///         relationships, prefixed suppliers, whole-second timestamps, and an extracted-licensing entry for every
///         <c>LicenseRef-</c>. Dependency scopes map to <c>DEPENDS_ON</c>, <c>DEV_DEPENDENCY_OF</c> and
///         <c>BUILD_TOOL_OF</c> (decision D6), where a dependency of a component that does not ship is
///         <c>DEPENDS_ON</c> with its scope in the package comment (decision D70), and completeness to
///         <c>DEPENDS_ON NONE</c> and <c>DEPENDS_ON NOASSERTION</c> (decision D20).
///     </para>
///     <para>
///         The model must be canonical; the writer emits in model order, so identical models give identical text.
///         Stateless and thread-safe; the model is only read.
///     </para>
/// </remarks>
internal static class SpdxWriter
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
    ///     The SPDX value <c>OTHER</c> of the purpose and file type enumerations.
    /// </summary>
    private const string Other = "OTHER";

    /// <summary>
    ///     The relationship type of a dependency.
    /// </summary>
    private const string DependsOn = "DEPENDS_ON";

    /// <summary>
    ///     The state that the package writes consult and extend: the file lists and the scope comment lines.
    /// </summary>
    /// <param name="DroppedFiles">The keys of the files that could not be written.</param>
    /// <param name="Analyzed">The keys of the packages written with <c>filesAnalyzed: true</c>, extended in place.</param>
    /// <param name="ScopeLines">
    ///     The value of the comment line <c>sbommark:dependencyScope</c> of each component whose scope no relationship
    ///     type carries (decision D70).
    /// </param>
    private readonly record struct PackageState(
        HashSet<string> DroppedFiles,
        HashSet<string> Analyzed,
        Dictionary<string, string> ScopeLines);

    /// <summary>
    ///     The start of every sentence of the license comment that records the provenance of a concluded license.
    /// </summary>
    internal const string ProvenanceSentencePrefix = "Concluded license ";

    /// <summary>
    ///     Writes a model as SPDX 2.3 JSON text.
    /// </summary>
    /// <param name="model">The canonical model. Must not be null.</param>
    /// <param name="identity">The identity whose namespace is written. Must not be null.</param>
    /// <param name="diagnostics">The list that receives one warning per kind of dropped data. Must not be null.</param>
    /// <returns>The JSON text as the serializer writes it (normalize it with <see cref="JsonOutput"/>).</returns>
    public static string Write(SbomModel model, SbomIdentity identity, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(diagnostics);

        // A save in the family of the source restores the extension bags (decision D21)
        var restore = model.Origin == ModelOrigin.Loaded && model.SourceFormat?.Family == FormatFamily.Spdx;
        var ids = AssignIds(model);
        var usedRefs = new SortedSet<string>(StringComparer.Ordinal);

        // Files: a file without SHA-1 cannot be written (SBM2011), and its containers lose filesAnalyzed (SBM2012)
        var droppedFiles = new HashSet<string>(StringComparer.Ordinal);
        var files = new List<SpdxJsonFile>();
        foreach (var file in model.Files.Values)
        {
            if (file.Hashes[HashAlgorithmId.Sha1] == null)
            {
                droppedFiles.Add(file.Key);
                diagnostics.Add("SBM2011", null, 1, file.Path);
                continue;
            }

            files.Add(WriteFile(file, ids[file.Key], usedRefs, restore));
        }

        // The components that do not ship decide which relationships are tool relationships (decision D70)
        var buildOnly = BuildOnlyComponents(model);

        // Packages, with their file lists, verification codes and the scopes that no relationship carries
        var analyzed = new HashSet<string>(StringComparer.Ordinal);
        var packageState = new PackageState(droppedFiles, analyzed, CollectScopeLines(model, buildOnly));
        var packages = model.Components.Values
            .Select(c => WritePackage(model, c, ids, packageState, usedRefs, diagnostics, restore))
            .ToList();

        var document = new SpdxJsonDocument
        {
            SpdxId = DocumentId,
            SpdxVersion = "SPDX-2.3",
            DataLicense = "CC0-1.0",
            Name = DocumentName(model),
            DocumentNamespace = identity.SpdxNamespace,
            CreationInfo = WriteCreationInfo(model, restore),
            Packages = packages.Count > 0 ? packages : null,
            Files = files.Count > 0 ? files : null,
            Relationships = WriteRelationships(model, ids, droppedFiles, analyzed, buildOnly, restore, diagnostics),
        };

        var extracted = WriteExtractedLicenses(model, usedRefs, restore);
        document.HasExtractedLicensingInfos = extracted.Count > 0 ? extracted : null;
        if (restore)
        {
            ApplyDocumentBag(document, model.Extensions);
        }

        FormatText.ReportUnmapped(model, diagnostics, restore);
        return JsonSerializer.Serialize(document, SpdxJsonContext.Default.SpdxJsonDocument);
    }

    /// <summary>
    ///     Assigns a unique SPDXID to every component and file.
    /// </summary>
    /// <remarks>
    ///     Keys of a loaded SPDX document are kept verbatim (decision D21). Other keys get a deterministic id from
    ///     the element name and the first eight hexadecimal digits of the SHA-256 of the key, so the same component
    ///     has the same SPDXID in sibling SBOMs (decision D28). Collisions get a numeric suffix (decision D27).
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <returns>The SPDXID of each key.</returns>
    internal static Dictionary<string, string> AssignIds(SbomModel model)
    {
        var verbatim = model.Origin == ModelOrigin.Loaded && model.SourceFormat?.Family == FormatFamily.Spdx;
        var used = new HashSet<string>(StringComparer.Ordinal) { DocumentId };
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var component in model.Components.Values)
        {
            var version = component.Version == null ? string.Empty : "-" + Sanitize(component.Version);
            var derived = $"SPDXRef-Package-{Sanitize(component.Name)}{version}-{Hash8(component.Key)}";
            ids[component.Key] = Unique(verbatim && IsSpdxId(component.Key) ? component.Key : derived, used);
        }

        foreach (var file in model.Files.Values)
        {
            var derived = $"SPDXRef-File-{Sanitize(CycloneDxWriter.LeafName(file.Path))}-{Hash8(file.Key)}";
            ids[file.Key] = Unique(verbatim && IsSpdxId(file.Key) ? file.Key : derived, used);
        }

        return ids;

        // Append -2, -3, ... until the id is unused
        static string Unique(string id, HashSet<string> used)
        {
            var candidate = id;
            var n = 1;
            while (!used.Add(candidate))
            {
                n++;
                candidate = id + "-" + n.ToString(CultureInfo.InvariantCulture);
            }

            return candidate;
        }
    }

    /// <summary>
    ///     Writes the creation information: timestamp, creators, comment and license list version.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="restore">True when the extension bag of the document is restored.</param>
    /// <returns>The creation information.</returns>
    private static SpdxJsonCreationInfo WriteCreationInfo(SbomModel model, bool restore)
    {
        var creation = model.Creation;
        var creators = creation.Organizations.Select(Actor)
            .Concat(creation.Persons.Select(Actor))
            .Concat(creation.Tools.Select(t => "Tool: " + (t.Version == null ? t.Name : t.Name + "-" + t.Version)))
            .ToList();
        var bag = restore ? model.Extensions : null;
        if (bag != null && bag.Members.TryGetValue("creationInfo/creators", out var otherCreators))
        {
            creators.AddRange(BagJson.ReadStrings(otherCreators));
        }

        // SPDX requires a creator; SbomMark wrote the file, so it is named when the model has none
        if (creators.Count == 0)
        {
            creators.Add("Tool: SbomMark");
        }

        // Lifecycle, context and comment share the one comment field (the CISA generation context)
        var comment = new List<string>();
        if (creation.Lifecycle is { } phase)
        {
            comment.Add("Lifecycle: " + PhaseText(phase));
        }

        if (creation.Context != null)
        {
            comment.Add("Context: " + creation.Context);
        }

        if (creation.Comment != null)
        {
            comment.Add(creation.Comment);
        }

        // SPDX requires a creation time; a model without one (a loaded CycloneDX document) gets the Unix epoch, so
        // the output stays deterministic
        var created = model.Timestamp is { } timestamp
            ? CycloneDxWriter.WholeSecondsUtc(timestamp)
            : DateTimeOffset.FromUnixTimeSeconds(0).UtcDateTime;
        var listVersion = SpdxLicenseList.Version.Split('.');
        var info = new SpdxJsonCreationInfo
        {
            Created = created,
            Creators = creators,
            Comment = comment.Count > 0 ? string.Join("\n", comment) : null,
            LicenseListVersion = listVersion.Length >= 2 ? listVersion[0] + "." + listVersion[1] : null,
        };
        const string prefix = "creationInfo/";
        info.Extensions = BagJson.Merge(
            (bag?.Members ?? []).Where(m => m.Key.StartsWith(prefix, StringComparison.Ordinal) && m.Key != prefix + "creators")
                .Select(m => new KeyValuePair<string, string>(m.Key.Substring(prefix.Length), m.Value)),
            null);
        return info;
    }

    /// <summary>
    ///     Writes one file.
    /// </summary>
    /// <param name="file">The file (with a SHA-1).</param>
    /// <param name="id">The SPDXID.</param>
    /// <param name="usedRefs">The license references used, extended in place.</param>
    /// <param name="restore">True when the extension bag of the file is restored.</param>
    /// <returns>The SPDX file.</returns>
    private static SpdxJsonFile WriteFile(FileEntry file, string id, SortedSet<string> usedRefs, bool restore)
    {
        CollectRefs(file.ConcludedLicense, usedRefs);
        var result = new SpdxJsonFile
        {
            SpdxId = id,
            FileName = "./" + file.Path,
            Checksums = WriteChecksums(file.Hashes),
            FileTypes = file.Kinds.Count > 0 ? file.Kinds.Select(MapFileKind).ToList() : null,
            LicenseConcluded = file.ConcludedLicense.ToString(),
            CopyrightText = file.Copyright ?? NoAssertion,
        };
        if (restore && file.Extensions != null)
        {
            ApplyFileBag(result, file.Extensions);
        }

        return result;
    }

    /// <summary>
    ///     Restores the extension bag of a file into its SPDX object (decision D21).
    /// </summary>
    /// <param name="target">The SPDX file being written.</param>
    /// <param name="bag">The bag.</param>
    private static void ApplyFileBag(SpdxJsonFile target, ExtensionBag bag)
    {
        var members = new List<KeyValuePair<string, string>>();
        foreach (var member in bag.Members)
        {
            switch (member.Key)
            {
                case FormatText.Annotations:
                    target.Annotations = BagJson.Element(member.Value).EnumerateArray().ToList();
                    break;
                case "comment":
                    target.Comment = BagJson.ReadString(member.Value);
                    break;
                case "fileContributors":
                    target.FileContributors = BagJson.ReadStrings(member.Value);
                    break;
                case "attributionTexts":
                    target.AttributionTexts = BagJson.ReadStrings(member.Value);
                    break;
                case "licenseInfoInFiles":
                    target.LicenseInfoInFiles = BagJson.ReadStrings(member.Value);
                    break;
                case "noticeText":
                    target.NoticeText = BagJson.ReadString(member.Value);
                    break;
                case "licenseComments":
                    target.LicenseComments = BagJson.ReadString(member.Value);
                    break;
                case "checksums":
                    target.Checksums = (target.Checksums ?? [])
                        .Concat(BagJson.Deserialize(member.Value, SpdxJsonContext.Default.ListSpdxJsonChecksum) ?? [])
                        .ToList();
                    break;
                default:
                    members.Add(member);
                    break;
            }
        }

        target.Extensions = BagJson.Merge(members, target.Extensions);
    }

    /// <summary>
    ///     Writes one package.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <param name="ids">The SPDXIDs.</param>
    /// <param name="packageState">
    ///     The files that could not be written, the packages written with files analyzed, and the scope comment lines.
    /// </param>
    /// <param name="usedRefs">The license references used, extended in place.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <param name="restore">True when the extension bag of the package is restored.</param>
    /// <returns>The SPDX package.</returns>
    private static SpdxJsonPackage WritePackage(
        SbomModel model,
        Model.Component component,
        Dictionary<string, string> ids,
        PackageState packageState,
        SortedSet<string> usedRefs,
        DiagnosticList diagnostics,
        bool restore)
    {
        var droppedFiles = packageState.DroppedFiles;
        var analyzed = packageState.Analyzed;
        var comment = new SortedSet<string>(StringComparer.Ordinal);
        var package = new SpdxJsonPackage
        {
            SpdxId = ids[component.Key],
            Name = component.Name,
            VersionInfo = component.Version,
            Supplier = component.Supplier == null ? NoAssertion : Actor(component.Supplier),
            Originator = Originator(component, diagnostics),
            Checksums = WriteChecksums(component.Hashes),
            Homepage = UrlOrComment(component.Homepage, "sbommark:homepage", comment),
            DownloadLocation = UrlOrComment(component.Distribution?.Url, "sbommark:distribution", comment) ?? NoAssertion,
            Description = component.Description,
            CopyrightText = component.Copyright ?? NoAssertion,
            PackageFileName = component.FileName,
            LicenseDeclared = component.DeclaredLicense.ToString(),
            LicenseConcluded = component.ConcludedLicense.ToString(),
            LicenseComments = ProvenanceComment(component),
            ExternalRefs = WriteExternalRefs(component),
            PrimaryPackagePurpose = MapPurpose(component, comment, diagnostics),
            AttributionTexts = component.NoticeText == null ? null : [component.NoticeText],
        };
        CollectRefs(component.DeclaredLicense, usedRefs);
        CollectRefs(component.ConcludedLicense, usedRefs);

        // The contained files: all written gives filesAnalyzed true with a verification code (decision D5 rules)
        var fileKeys = model.Relationships
            .Where(r => r.Kind == RelationshipKind.Contains && r.From == component.Key && model.Files.ContainsKey(r.To))
            .Select(r => r.To)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (fileKeys.Count > 0 && !fileKeys.Exists(droppedFiles.Contains))
        {
            analyzed.Add(component.Key);
            package.FilesAnalyzed = true;
            package.HasFiles = fileKeys.Select(k => ids[k]).OrderBy(i => i, StringComparer.Ordinal).ToList();
            package.PackageVerificationCode = new SpdxJsonVerificationCode
            {
                PackageVerificationCodeValue = VerificationCode(fileKeys.Select(k => model.Files[k].Hashes[HashAlgorithmId.Sha1]!)),
            };
        }
        else
        {
            package.FilesAnalyzed = false;
            diagnostics.Add("SBM2012", null, fileKeys.Count > 0 ? 1 : 0, component.Key);
        }

        // Data without an SPDX field goes to sorted name=value comment lines
        AddClassification(comment, component.Classification);
        if (component.Supplier != null && FormatText.SupplierSourceText(component.Supplier.Source) is { } supplierSource)
        {
            comment.Add(PropertyNames.SupplierSource + "=" + supplierSource);
        }

        if (component.SourceRepository != null)
        {
            comment.Add(PropertyNames.SourceRepository + "=" + component.SourceRepository);
        }

        // A text that no longer applies to the license of the component is not named (decision D84)
        foreach (var property in component.Properties.Where(p => !Model.WaiverProperties.IsWaiverProperty(p.Key) &&
                                                                 (p.Key != SbomModel.LicenseTextProperty || model.GetLicenseTextEntryId(component) != null)))
        {
            comment.Add(property.Key + "=" + property.Value);
        }

        // The scope of a component that only components that do not ship reach, which no relationship type carries
        // because their relationships to it are DEPENDS_ON (decision D70)
        if (packageState.ScopeLines.TryGetValue(component.Key, out var scope))
        {
            comment.Add(PropertyNames.DependencyScope + "=" + scope);
        }

        if (restore && component.Extensions != null)
        {
            ApplyPackageBag(package, component, component.Extensions, comment);
        }

        // The waivers are annotations of the package; the restored annotations come first (issue 101)
        WaiverAnnotations.Append(package, component, model.Timestamp);

        package.Comment = comment.Count > 0 ? string.Join("\n", comment) : null;
        return package;
    }

    /// <summary>
    ///     Restores the extension bag of a package into its SPDX object (decision D21).
    /// </summary>
    /// <remarks>
    ///     The comment lines join the written comment lines, and the license comment lines follow the provenance
    ///     comment. The original attribution texts are written again when the model's notice text is still their
    ///     join. A download location or home page of NONE is restored while the model has none.
    /// </remarks>
    /// <param name="target">The SPDX package being written.</param>
    /// <param name="component">The component.</param>
    /// <param name="bag">The bag.</param>
    /// <param name="comment">The comment lines, extended in place.</param>
    private static void ApplyPackageBag(
        SpdxJsonPackage target,
        Model.Component component,
        ExtensionBag bag,
        SortedSet<string> comment)
    {
        var members = new List<KeyValuePair<string, string>>();
        foreach (var member in bag.Members)
        {
            switch (member.Key)
            {
                case FormatText.Annotations:
                    target.Annotations = BagJson.Element(member.Value).EnumerateArray().ToList();
                    break;
                case "builtDate":
                    target.BuiltDate = BagJson.Element(member.Value);
                    break;
                case "releaseDate":
                    target.ReleaseDate = BagJson.Element(member.Value);
                    break;
                case "validUntilDate":
                    target.ValidUntilDate = BagJson.Element(member.Value);
                    break;
                case "licenseInfoFromFiles":
                    // SPDX allows the license information from files only for a package whose files were analyzed
                    if (target.FilesAnalyzed == true)
                    {
                        target.LicenseInfoFromFiles = BagJson.ReadStrings(member.Value);
                    }

                    break;
                case "attributionTexts":
                    RestoreAttributionTexts(target, component, member.Value);
                    break;
                case "summary":
                    target.Summary = BagJson.ReadString(member.Value);
                    break;
                case "sourceInfo":
                    target.SourceInfo = BagJson.ReadString(member.Value);
                    break;
                case "comment":
                    AddCommentLines(comment, member.Value);
                    break;
                case "licenseComments":
                    target.LicenseComments = target.LicenseComments == null
                        ? BagJson.ReadString(member.Value)
                        : target.LicenseComments + "\n" + BagJson.ReadString(member.Value);
                    break;
                case "downloadLocation" when target.DownloadLocation == NoAssertion:
                    target.DownloadLocation = BagJson.ReadString(member.Value);
                    break;
                case "homepage" when target.Homepage == null:
                    target.Homepage = BagJson.ReadString(member.Value);
                    break;
                case "downloadLocation" or "homepage":
                    break;
                case "checksums":
                    target.Checksums = (target.Checksums ?? [])
                        .Concat(BagJson.Deserialize(member.Value, SpdxJsonContext.Default.ListSpdxJsonChecksum) ?? [])
                        .ToList();
                    break;
                case "externalRefs":
                    target.ExternalRefs = (target.ExternalRefs ?? [])
                        .Concat(BagJson.Deserialize(member.Value, SpdxJsonContext.Default.ListSpdxJsonExternalRef) ?? [])
                        .ToList();
                    break;
                default:
                    members.Add(member);
                    break;
            }
        }

        target.Extensions = BagJson.Merge(members, target.Extensions);
    }

    /// <summary>
    ///     Restores the original attribution texts when the model's notice text is still their join.
    /// </summary>
    /// <param name="target">The SPDX package being written.</param>
    /// <param name="component">The component.</param>
    /// <param name="value">The kept JSON array of the attribution texts.</param>
    private static void RestoreAttributionTexts(SpdxJsonPackage target, Model.Component component, string value)
    {
        var texts = BagJson.ReadStrings(value);
        if (component.NoticeText != null && string.Equals(string.Join("\n\n", texts), component.NoticeText, StringComparison.Ordinal))
        {
            target.AttributionTexts = texts;
        }
    }

    /// <summary>
    ///     Adds the lines of a kept comment to the comment lines.
    /// </summary>
    /// <param name="comment">The comment lines, extended in place.</param>
    /// <param name="value">The kept JSON string of the comment.</param>
    private static void AddCommentLines(SortedSet<string> comment, string value)
    {
        foreach (var line in (BagJson.ReadString(value) ?? string.Empty).Split('\n'))
        {
            comment.Add(line);
        }
    }

    /// <summary>
    ///     Restores the document-level members of the document bag into the document (decision D21).
    /// </summary>
    /// <param name="document">The document being written.</param>
    /// <param name="bag">The bag, or null.</param>
    private static void ApplyDocumentBag(SpdxJsonDocument document, ExtensionBag? bag)
    {
        if (bag == null)
        {
            return;
        }

        var members = new List<KeyValuePair<string, string>>();
        foreach (var member in bag.Members.Where(m => !m.Key.StartsWith("creationInfo/", StringComparison.Ordinal) && m.Key != "relationships"))
        {
            switch (member.Key)
            {
                case FormatText.Annotations:
                    document.Annotations = BagJson.Element(member.Value).EnumerateArray().ToList();
                    break;
                case "externalDocumentRefs":
                    document.ExternalDocumentRefs = BagJson.Element(member.Value).EnumerateArray().ToList();
                    break;
                case "revieweds":
                    document.Revieweds = BagJson.Element(member.Value).EnumerateArray().ToList();
                    break;
                case "snippets":
                    document.Snippets = BagJson.Element(member.Value).EnumerateArray().ToList();
                    break;
                case "comment":
                    document.Comment = BagJson.ReadString(member.Value);
                    break;
                default:
                    members.Add(member);
                    break;
            }
        }

        document.Extensions = BagJson.Merge(members, document.Extensions);
    }

    /// <summary>
    ///     Writes the relationships: DESCRIBES, contains, depends-on by scope, the completeness statements and, for a
    ///     save in the family of the source, the restored relationships.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="ids">The SPDXIDs.</param>
    /// <param name="droppedFiles">The files that could not be written.</param>
    /// <param name="analyzed">The packages written with <c>filesAnalyzed: true</c>.</param>
    /// <param name="buildOnly">The components that do not ship (<see cref="BuildOnlyComponents"/>).</param>
    /// <param name="restore">True when the extension bags are restored.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The relationships.</returns>
    private static List<SpdxJsonRelationship> WriteRelationships(
        SbomModel model,
        Dictionary<string, string> ids,
        HashSet<string> droppedFiles,
        HashSet<string> analyzed,
        HashSet<string> buildOnly,
        bool restore,
        DiagnosticList diagnostics)
    {
        // DESCRIBES only: documentDescribes is deprecated in the 2.3 schema
        var result = model.DescribedKeys
            .Where(k => !droppedFiles.Contains(k))
            .Select(k => Edge(DocumentId, "DESCRIBES", ids[k], null))
            .ToList();

        // The components that a written relationship states a dependency of; a tool relationship states none
        var dependents = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in model.Relationships)
        {
            // Files are related only to packages that list them (filesAnalyzed true)
            if (r.Kind == RelationshipKind.Contains &&
                model.Files.ContainsKey(r.To) && !(analyzed.Contains(r.From) && !droppedFiles.Contains(r.To)))
            {
                continue;
            }

            var type = ResolveRelationshipType(model, r, buildOnly, restore, out var reversed);
            result.Add(reversed ? Edge(ids[r.To], type, ids[r.From], r.Comment) : Edge(ids[r.From], type, ids[r.To], r.Comment));
            if (r.Kind == RelationshipKind.DependsOn &&
                SpdxRelationshipTypes.Map(type, out _, out var writtenScope, out _) && writtenScope == DependencyScope.Runtime)
            {
                dependents.Add(r.From);
            }
        }

        AddCompletenessStatements(result, model, ids, dependents);

        if (restore && model.Extensions != null && model.Extensions.Members.TryGetValue("relationships", out var residual))
        {
            AddRestoredRelationships(result, residual, ids, droppedFiles, diagnostics);
        }

        return result;
    }

    /// <summary>
    ///     Resolves the SPDX relationship type of an edge and whether it is written from the target's side.
    /// </summary>
    /// <remarks>
    ///     The type of a loaded relationship is kept while it still describes the edge (decision D21); otherwise
    ///     development and build dependencies are written from the dependency's side (decision D6). The linkage
    ///     property of the target is the single source of the type of a runtime dependency (decision D36): a
    ///     decoration is applied after the load and changes only that property, so a loaded STATIC_LINK or
    ///     DYNAMIC_LINK type is never restored over it, and a link type that the property no longer states is
    ///     written as a plain dependency. <c>BUILD_TOOL_OF</c> and <c>DEV_DEPENDENCY_OF</c> say that the dependency
    ///     is used to build or develop the dependent, which is true only of a dependent that ships; a dependency of a
    ///     component that does not ship (a build tool, a test framework) is what that component needs to run, so it
    ///     is written as <c>DEPENDS_ON</c>, and its scope goes to the comment of the dependency (decision D70). This
    ///     rule comes first, so a loaded tool type such as <c>DEV_TOOL_OF</c> is restored only while its dependent
    ///     ships.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="r">The relationship.</param>
    /// <param name="buildOnly">The components that do not ship (<see cref="BuildOnlyComponents"/>).</param>
    /// <param name="restore">True when the extension bags are restored.</param>
    /// <param name="reversed">True when the edge is written from the target to the source.</param>
    /// <returns>The SPDX relationship type.</returns>
    private static string ResolveRelationshipType(
        SbomModel model,
        Relationship r,
        HashSet<string> buildOnly,
        bool restore,
        out bool reversed)
    {
        // A tool relationship needs a dependent that ships, whatever type a loaded document gave the edge (decision D70)
        var scoped = r.Kind == RelationshipKind.DependsOn && r.Scope is DependencyScope.Development or DependencyScope.Build;
        if (scoped && buildOnly.Contains(r.From))
        {
            reversed = false;
            return DependsOn;
        }

        var linkage = LinkageOf(model, r);
        var linkType = SpdxRelationshipTypes.DefaultType(r.Kind, r.Scope, linkage);
        if (restore && r.SourceType != null && !SpdxRelationshipTypes.IsLink(r.SourceType) &&
            !SpdxRelationshipTypes.IsLink(linkType) && SpdxRelationshipTypes.Describes(r.SourceType, r.Kind, r.Scope, out reversed))
        {
            return r.SourceType;
        }

        reversed = scoped;
        return linkType;
    }

    /// <summary>
    ///     Gets the components that do not ship: some relationship reaches them, and every relationship that reaches
    ///     them is a build or development dependency.
    /// </summary>
    /// <remarks>
    ///     This is the rule by which the CycloneDX writer marks a component <c>scope: excluded</c> (a contains or
    ///     derived-from relationship ships its target), so both formats agree on what is a tool relationship. A
    ///     component that no relationship reaches (the subject, a root) ships. A relationship of a component to itself
    ///     is ignored.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <returns>The keys of the components that do not ship.</returns>
    private static HashSet<string> BuildOnlyComponents(SbomModel model)
    {
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var ships = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in model.Relationships.Where(r => r.From != r.To && model.Components.ContainsKey(r.To)))
        {
            reached.Add(r.To);
            if (r.Kind != RelationshipKind.DependsOn || r.Scope is not (DependencyScope.Build or DependencyScope.Development))
            {
                ships.Add(r.To);
            }
        }

        reached.ExceptWith(ships);
        return reached;
    }

    /// <summary>
    ///     Gets the scope comment line of each component whose scope no relationship type carries.
    /// </summary>
    /// <remarks>
    ///     A build or development dependency of a component that does not ship is written as <c>DEPENDS_ON</c>
    ///     (decision D70), so its target gets the line <c>sbommark:dependencyScope</c> with <c>build</c> or
    ///     <c>development</c>, the property that CycloneDX writes on an excluded component, and the reader gives the
    ///     scope back to those relationships. Only a target that does not ship gets the line, because the reader
    ///     applies it to every <c>DEPENDS_ON</c> that reaches the target. Build wins over development, as in CycloneDX.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="buildOnly">The components that do not ship (<see cref="BuildOnlyComponents"/>).</param>
    /// <returns>The value of the line for each component key that needs one.</returns>
    private static Dictionary<string, string> CollectScopeLines(SbomModel model, HashSet<string> buildOnly) =>
        model.Relationships
            .Where(r =>
                r.Kind == RelationshipKind.DependsOn &&
                r.Scope is DependencyScope.Build or DependencyScope.Development &&
                buildOnly.Contains(r.From) && buildOnly.Contains(r.To))
            .GroupBy(r => r.To, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => g.Any(r => r.Scope == DependencyScope.Build) ? "build" : "development",
                StringComparer.Ordinal);

    /// <summary>
    ///     Adds the completeness statements: known-empty is DEPENDS_ON NONE, incomplete is DEPENDS_ON NOASSERTION
    ///     (decision D20); unknown dependencies get no statement.
    /// </summary>
    /// <remarks>
    ///     Known-empty means that no written relationship states a dependency of the component: a component whose
    ///     dependencies are complete and that only build tools and development dependencies reach through
    ///     <c>BUILD_TOOL_OF</c> and <c>DEV_DEPENDENCY_OF</c> depends on nothing at run time, so it gets
    ///     <c>DEPENDS_ON NONE</c>, as CycloneDX states its complete dependencies in a composition (decision D70).
    ///     Without it an SPDX consumer could not tell "no dependencies" from "not known". <c>DEPENDS_ON NOASSERTION</c>
    ///     is the explicit SPDX statement of known unknowns, which is the <c>incomplete</c> composition of CycloneDX;
    ///     a component whose dependencies are unknown says nothing, so that nothing stated stays nothing stated
    ///     (GitHub issue #97).
    /// </remarks>
    /// <param name="result">The relationships, extended in place.</param>
    /// <param name="model">The model.</param>
    /// <param name="ids">The SPDXIDs.</param>
    /// <param name="dependents">The components that a written relationship states a dependency of.</param>
    private static void AddCompletenessStatements(
        List<SpdxJsonRelationship> result,
        SbomModel model,
        Dictionary<string, string> ids,
        HashSet<string> dependents)
    {
        foreach (var component in model.Components.Values)
        {
            if (component.DependencyCompleteness == Completeness.Complete && !dependents.Contains(component.Key))
            {
                result.Add(Edge(ids[component.Key], DependsOn, None, null));
            }
            else if (component.DependencyCompleteness == Completeness.Incomplete)
            {
                result.Add(Edge(ids[component.Key], DependsOn, NoAssertion, null));
            }
        }
    }

    /// <summary>
    ///     Gets the linkage of the component that a runtime dependency edge points at (decision D36), which decides
    ///     whether the edge is written as <c>STATIC_LINK</c> or <c>DYNAMIC_LINK</c>.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="relationship">The relationship.</param>
    /// <returns>The value of <c>sbommark:linkage</c> of the target, or null for any other edge or value.</returns>
    private static string? LinkageOf(SbomModel model, Relationship relationship) =>
        relationship.Kind == RelationshipKind.DependsOn &&
        relationship.Scope is null or DependencyScope.Runtime &&
        model.Components.TryGetValue(relationship.To, out var target) &&
        target.Properties.TryGetValue(Generation.GenerationProperties.Linkage, out var linkage)
            ? linkage
            : null;

    /// <summary>
    ///     Adds the relationships that the model could not hold, mapping their element keys to SPDXIDs and dropping
    ///     the ones whose element is gone (SBM2016).
    /// </summary>
    /// <param name="result">The relationships, extended in place.</param>
    /// <param name="residual">The JSON array of the restored relationships, with element keys.</param>
    /// <param name="ids">The SPDXIDs.</param>
    /// <param name="droppedFiles">The files that could not be written.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    private static void AddRestoredRelationships(
        List<SpdxJsonRelationship> result,
        string residual,
        Dictionary<string, string> ids,
        HashSet<string> droppedFiles,
        DiagnosticList diagnostics)
    {
        foreach (var relationship in BagJson.Deserialize(residual, SpdxJsonContext.Default.ListSpdxJsonRelationship) ?? [])
        {
            var from = Resolve(relationship.SpdxElementId);
            var to = Resolve(relationship.RelatedSpdxElement);
            if (from == null || to == null)
            {
                diagnostics.Add("SBM2016", null, 1, relationship.SpdxElementId + " " + relationship.RelationshipType + " " + relationship.RelatedSpdxElement);
                continue;
            }

            relationship.SpdxElementId = from;
            relationship.RelatedSpdxElement = to;
            result.Add(relationship);
        }

        // An element of this document is an SPDXID, anything else stays as it was
        string? Resolve(string? reference)
        {
            if (reference is null or DocumentId or None or NoAssertion ||
                reference.StartsWith("DocumentRef-", StringComparison.Ordinal))
            {
                return reference;
            }

            return ids.TryGetValue(reference, out var id) && !droppedFiles.Contains(reference) ? id : null;
        }
    }
    /// <summary>
    ///     Writes the extracted-licensing entries of the license references that the document uses.
    /// </summary>
    /// <remarks>
    ///     Every <c>LicenseRef-</c> needs an entry with the license text. A reference whose source provided no text
    ///     gets an entry that says so, because the validator rejects a document with an undefined reference.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="usedRefs">The license references used.</param>
    /// <param name="restore">True when the extension bags of the licenses are restored.</param>
    /// <returns>The entries.</returns>
    private static List<SpdxJsonExtractedLicense> WriteExtractedLicenses(SbomModel model, SortedSet<string> usedRefs, bool restore)
    {
        var entries = usedRefs.Select(id =>
        {
            model.ExtractedLicenses.TryGetValue(id, out var license);
            var name = license?.Name ?? id.Substring(LicenseExpression.LicenseRefPrefix.Length);
            return new SpdxJsonExtractedLicense
            {
                LicenseId = id,
                Name = name,
                ExtractedText = license?.Text ??
                                $"The source document provides no text for the license '{name}'.",
                SeeAlsos = license == null || license.SeeAlso.Count == 0 ? null : license.SeeAlso.ToList(),
                Extensions = restore && license?.Extensions != null ? BagJson.Merge(license.Extensions.Members, null) : null,
            };
        }).ToList();

        // The text of a listed license identifier has no place in SPDX 2.3 (the license is on the license list), so it
        // is carried as an entry that no license expression refers to. The entry of a text that a component has is named
        // by the identifier and the hash of the text, and the package of the component names it in a comment line
        // (sbommark:licenseText), so the text belongs to that component alone and identical texts share one entry
        // (decision D84). A text counts only while it applies: the hash is the hash of the text and the license of the
        // component is still the identifier (SbomModel.GetLicenseText). The entry of the old shape, named by the
        // identifier alone, is written as it was read, because it belongs to no component (decisions D77 and D84)
        var owned = model.Components.Values
            .Select(model.GetLicenseTextEntryId)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Where(id => !usedRefs.Contains(id))
            .Select(id =>
            {
                SbomModel.TryGetListedTextId(id, out var listedId);
                return new SpdxJsonExtractedLicense { LicenseId = id, Name = listedId, ExtractedText = model.ExtractedLicenses[id].Text };
            });
        var listed = model.ExtractedLicenses.Values
            .Where(l => !l.Id.StartsWith(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal) &&
                        !string.IsNullOrWhiteSpace(l.Text) &&
                        l.Id.All(c => c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '-'))
            .Select(l => new SpdxJsonExtractedLicense
            {
                LicenseId = FormatText.ListedLicenseTextPrefix + l.Id,
                Name = l.Id,
                ExtractedText = l.Text,
            });
        return [.. entries.Concat(owned).Concat(listed).OrderBy(e => e.LicenseId, StringComparer.Ordinal)];
    }

    /// <summary>
    ///     Gets the originator: the first originator, else the manufacturer; extra originators are reported.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The SPDX originator, or null.</returns>
    private static string? Originator(Model.Component component, DiagnosticList diagnostics)
    {
        diagnostics.Add("SBM2010", null, component.Originators.Count - 1, component.Key);
        if (component.Originators.Count > 0)
        {
            return Actor(component.Originators[0]);
        }

        return component.Manufacturer == null ? null : Actor(component.Manufacturer);
    }

    /// <summary>
    ///     Writes the license comment that records the basis of a concluded license (decisions D5 and D23).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The comment, or null when no conclusion was made.</returns>
    private static string? ProvenanceComment(Model.Component component)
    {
        if (component.ConcludedProvenance is not { } provenance)
        {
            return null;
        }

        var sentence = provenance switch
        {
            LicenseProvenance.Decoration => "Concluded license set by a decoration file.",
            LicenseProvenance.UrlTable => "Concluded license mapped from the license URL by the SbomMark license table.",
            LicenseProvenance.FirstParty => "Concluded license of a first-party component, licensed by the SBOM author.",
            LicenseProvenance.DeclaredCopy =>
                "Concluded license copied from the declared license in the package metadata by SbomMark; " +
                "not independently reviewed.",
            LicenseProvenance.Reviewed => "Concluded license reviewed by the SBOM creator" +
                                          (component.Properties.TryGetValue(Generation.GenerationProperties.LicenseReason, out var reason) && reason.Length > 0
                                              ? ": " + reason
                                              : "."),
            _ => "Concluded license taken from the source document.",
        };
        return sentence + "\n" + PropertyNames.LicenseProvenance + "=" + FormatText.Provenance(provenance);
    }

    /// <summary>
    ///     Writes the purl and CPE references.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The references, or null when there are none.</returns>
    private static List<SpdxJsonExternalRef>? WriteExternalRefs(Model.Component component)
    {
        var references = new List<SpdxJsonExternalRef>();
        if (component.Purl != null)
        {
            references.Add(new SpdxJsonExternalRef
            {
                ReferenceCategory = "PACKAGE-MANAGER",
                ReferenceType = "purl",
                ReferenceLocator = component.Purl,
            });
        }

        if (component.Cpe != null)
        {
            references.Add(new SpdxJsonExternalRef
            {
                ReferenceCategory = "SECURITY",
                ReferenceType = component.Cpe.StartsWith("cpe:2.3:", StringComparison.Ordinal) ? "cpe23Type" : "cpe22Type",
                ReferenceLocator = component.Cpe,
            });
        }

        return references.Count > 0 ? references : null;
    }

    /// <summary>
    ///     Maps a component kind to a primary package purpose; kinds without a purpose become OTHER (SBM2018, and
    ///     SBM2019 for data).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="comment">The comment lines, which record the original kind.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The purpose in its specification spelling.</returns>
    private static string MapPurpose(
        Model.Component component,
        SortedSet<string> comment,
        DiagnosticList diagnostics)
    {
        switch (component.Kind)
        {
            case ComponentKind.Application: return "APPLICATION";
            case ComponentKind.Library: return "LIBRARY";
            case ComponentKind.Framework: return "FRAMEWORK";
            case ComponentKind.Container: return "CONTAINER";
            case ComponentKind.OperatingSystem: return "OPERATING_SYSTEM";
            case ComponentKind.Device: return "DEVICE";
            case ComponentKind.Firmware: return "FIRMWARE";
            case ComponentKind.Archive: return "ARCHIVE";
            case ComponentKind.File: return "FILE";
            case ComponentKind.Other: return Other;
            case ComponentKind.Data:
                // SPDX 2.3 has no data purpose: OTHER, with the kind in the comment so that a reader restores it. The
                // loss is inherent in the format and the kind survives, so it is information, not a warning (SBM2019)
                diagnostics.Add("SBM2019", null, 1, component.Key);
                comment.Add(PropertyNames.Kind + "=" + KindText(component.Kind));
                return Other;
            default:
                // CycloneDX-only kinds: OTHER, with the original kind in the comment
                diagnostics.Add("SBM2018", null, 1, component.Key);
                comment.Add(PropertyNames.Kind + "=" + KindText(component.Kind));
                return Other;
        }
    }

    /// <summary>
    ///     Gets the property text of a CycloneDX-only kind.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The CycloneDX type name.</returns>
    internal static string KindText(ComponentKind kind) => kind switch
    {
        ComponentKind.DeviceDriver => "device-driver",
        ComponentKind.Platform => "platform",
        ComponentKind.MachineLearningModel => "machine-learning-model",
        ComponentKind.Data => "data",
        ComponentKind.CryptographicAsset => "cryptographic-asset",
        _ => kind.ToString().ToLowerInvariant(),
    };

    /// <summary>
    ///     Adds the BSI classification lines.
    /// </summary>
    /// <param name="comment">The comment lines.</param>
    /// <param name="classification">The classification.</param>
    private static void AddClassification(SortedSet<string> comment, BsiClass classification)
    {
        if (classification.Executable is { } executable)
        {
            comment.Add(PropertyNames.BsiExecutable + "=" + (executable ? PropertyNames.Executable : PropertyNames.NonExecutable));
        }

        if (classification.Archive is { } archive)
        {
            comment.Add(PropertyNames.BsiArchive + "=" + (archive ? PropertyNames.Archive : PropertyNames.NoArchive));
        }

        if (classification.Structured is { } structured)
        {
            comment.Add(PropertyNames.BsiStructured + "=" + (structured ? PropertyNames.Structured : PropertyNames.Unstructured));
        }
    }

    /// <summary>
    ///     Returns an absolute web address, or records a value that is not one as a comment line.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="name">The comment line name for a value that is not an address.</param>
    /// <param name="comment">The comment lines.</param>
    /// <returns>The address, or null.</returns>
    private static string? UrlOrComment(string? value, string name, SortedSet<string> comment)
    {
        if (value == null)
        {
            return null;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return value;
        }

        comment.Add(name + "=" + value);
        return null;
    }

    /// <summary>
    ///     Formats a party as an SPDX actor: <c>Organization: name (email)</c> or <c>Person: name (email)</c>.
    /// </summary>
    /// <param name="party">The party.</param>
    /// <returns>The actor text.</returns>
    internal static string Actor(Party party)
    {
        var prefix = party.Kind == PartyKind.Person ? "Person: " : "Organization: ";
        return party.Email == null ? prefix + party.Name : prefix + party.Name + " (" + party.Email + ")";
    }

    /// <summary>
    ///     Collects the license references of a value.
    /// </summary>
    /// <param name="value">The license value.</param>
    /// <param name="usedRefs">The set to extend.</param>
    private static void CollectRefs(LicenseValue value, SortedSet<string> usedRefs)
    {
        foreach (var reference in value.Expression?.GetLicenseRefs() ?? [])
        {
            usedRefs.Add(reference);
        }
    }

    /// <summary>
    ///     Maps the hashes of a collection to checksums.
    /// </summary>
    /// <param name="hashes">The hashes.</param>
    /// <returns>The checksums, or null when there are none.</returns>
    private static List<SpdxJsonChecksum>? WriteChecksums(ContentHashes hashes) =>
        hashes.Count == 0
            ? null
            : hashes.Select(h => new SpdxJsonChecksum { Algorithm = MapAlgorithm(h.Key), ChecksumValue = h.Value }).ToList();

    /// <summary>
    ///     Maps a neutral hash algorithm (every neutral algorithm exists in SPDX 2.3).
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>The SPDX algorithm in its specification spelling.</returns>
    private static string MapAlgorithm(HashAlgorithmId algorithm) => algorithm switch
    {
        HashAlgorithmId.Md5 => "MD5",
        HashAlgorithmId.Sha1 => "SHA1",
        HashAlgorithmId.Sha256 => "SHA256",
        HashAlgorithmId.Sha384 => "SHA384",
        HashAlgorithmId.Sha512 => "SHA512",
        HashAlgorithmId.Sha3_256 => "SHA3-256",
        HashAlgorithmId.Sha3_384 => "SHA3-384",
        HashAlgorithmId.Sha3_512 => "SHA3-512",
        HashAlgorithmId.Blake2b256 => "BLAKE2b-256",
        HashAlgorithmId.Blake2b384 => "BLAKE2b-384",
        HashAlgorithmId.Blake2b512 => "BLAKE2b-512",
        _ => "BLAKE3",
    };

    /// <summary>
    ///     Maps a file kind to an SPDX file type.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The file type in its specification spelling.</returns>
    private static string MapFileKind(FileKind kind) => kind switch
    {
        FileKind.Binary => "BINARY",
        FileKind.Source => "SOURCE",
        FileKind.Text => "TEXT",
        FileKind.Archive => "ARCHIVE",
        FileKind.Documentation => "DOCUMENTATION",
        FileKind.Image => "IMAGE",
        FileKind.Application => "APPLICATION",
        _ => Other,
    };

    /// <summary>
    ///     Gets the text of a lifecycle phase.
    /// </summary>
    /// <param name="phase">The phase.</param>
    /// <returns>The CycloneDX phase name.</returns>
    internal static string PhaseText(Model.LifecyclePhase phase) => phase switch
    {
        Model.LifecyclePhase.PreBuild => "pre-build",
        Model.LifecyclePhase.PostBuild => "post-build",
        _ => phase.ToString().ToLowerInvariant(),
    };

    /// <summary>
    ///     Gets the document name: the model name, else the subject name and version.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The name.</returns>
    private static string DocumentName(SbomModel model)
    {
        if (model.Name != null)
        {
            return model.Name;
        }

        var subject = model.Subject;
        return subject == null ? "SBOM" : (subject.Name + " " + subject.Version).Trim();
    }

    /// <summary>
    ///     Computes the SPDX package verification code: the SHA-1 of the sorted, concatenated file SHA-1 values.
    /// </summary>
    /// <param name="sha1Values">The SHA-1 values of the package files.</param>
    /// <returns>The lowercase hexadecimal verification code.</returns>
    internal static string VerificationCode(IEnumerable<string> sha1Values)
    {
        var text = string.Concat(sha1Values.OrderBy(v => v, StringComparer.Ordinal));
#pragma warning disable CA5350, S4790 // SPDX 2.3 clause 7.9 defines the verification code with SHA-1; not used for security
        return ContentHashes.ToHex(CryptographicOperations.HashData(HashAlgorithmName.SHA1, Encoding.ASCII.GetBytes(text)));
#pragma warning restore CA5350, S4790
    }

    /// <summary>
    ///     Gets the first eight hexadecimal digits of the SHA-256 of a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>Eight lowercase hexadecimal digits.</returns>
    private static string Hash8(string key)
    {
        return ContentHashes.ToHex(CryptographicOperations.HashData(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(key))).Substring(0, 8);
    }

    /// <summary>
    ///     Replaces every character that an SPDXID cannot contain by '-'.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>Letters, digits, '.' and '-' only.</returns>
    private static string Sanitize(string text) =>
        new(text.Select(c => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '-' ? c : '-').ToArray());

    /// <summary>
    ///     Checks whether text is a valid SPDXID (<c>SPDXRef-</c> followed by letters, digits, '.' and '-').
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True when valid.</returns>
    internal static bool IsSpdxId(string text) =>
        text.StartsWith("SPDXRef-", StringComparison.Ordinal) && text.Length > 8 &&
        string.Equals(text, Sanitize(text), StringComparison.Ordinal);

    /// <summary>
    ///     Creates a relationship.
    /// </summary>
    /// <param name="from">The source SPDXID.</param>
    /// <param name="type">The relationship type.</param>
    /// <param name="to">The target SPDXID, NONE or NOASSERTION.</param>
    /// <param name="comment">The comment, or null.</param>
    /// <returns>The relationship.</returns>
    private static SpdxJsonRelationship Edge(string from, string type, string to, string? comment) =>
        new() { SpdxElementId = from, RelationshipType = type, RelatedSpdxElement = to, Comment = comment };
}
