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
using CycloneDX.Spdx.Models.v2_3;
using CycloneDX.Spdx.Serialization;
using DemaConsulting.SbomMark.Model;
using SpdxCreationInfo = CycloneDX.Spdx.Models.v2_3.CreationInfo;
using SpdxFile = CycloneDX.Spdx.Models.v2_3.File;
using SpdxPackage = CycloneDX.Spdx.Models.v2_3.Package;
using SpdxRelationship = CycloneDX.Spdx.Models.v2_3.Relationship;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Writes the neutral model as SPDX 2.3 JSON, natively through the CycloneDX.Spdx model.
/// </summary>
/// <remarks>
///     <para>
///         The writer builds the library's SPDX 2.3 object model (<c>CycloneDX.Spdx.Models.v2_3</c>) from the neutral
///         model and serializes it with the library's JSON serializer; it never converts a CycloneDX document. The
///         output satisfies the semantic rules that the official SPDX validator checks: a SHA-1 on every file,
///         <c>filesAnalyzed</c> true only with files, a verification code only with files, creators, DESCRIBES
///         relationships, prefixed suppliers, whole-second timestamps, and an extracted-licensing entry for every
///         <c>LicenseRef-</c>. Dependency scopes map to <c>DEPENDS_ON</c>, <c>DEV_DEPENDENCY_OF</c> and
///         <c>BUILD_TOOL_OF</c> (decision D6), and completeness to <c>DEPENDS_ON NONE</c> and
///         <c>DEPENDS_ON NOASSERTION</c> (decision D20).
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
    ///     Writes a model as SPDX 2.3 JSON text.
    /// </summary>
    /// <param name="model">The canonical model. Must not be null.</param>
    /// <param name="identity">The identity whose namespace is written. Must not be null.</param>
    /// <param name="diagnostics">The list that receives one warning per kind of dropped data. Must not be null.</param>
    /// <returns>The JSON text as the library writes it (normalize it with <see cref="JsonOutput"/>).</returns>
    public static string Write(SbomModel model, SbomIdentity identity, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var ids = AssignIds(model);
        var usedRefs = new SortedSet<string>(StringComparer.Ordinal);

        // Files: a file without SHA-1 cannot be written (SBM2011), and its containers lose filesAnalyzed (SBM2012)
        var droppedFiles = new HashSet<string>(StringComparer.Ordinal);
        var files = new List<SpdxFile>();
        foreach (var file in model.Files.Values)
        {
            if (file.Hashes[HashAlgorithmId.Sha1] == null)
            {
                droppedFiles.Add(file.Key);
                diagnostics.Add("SBM2011", null, 1, file.Path);
                continue;
            }

            files.Add(WriteFile(file, ids[file.Key], usedRefs));
        }

        // Packages, with their file lists and verification codes
        var analyzed = new HashSet<string>(StringComparer.Ordinal);
        var packages = model.Components.Values
            .Select(c => WritePackage(model, c, ids, droppedFiles, analyzed, usedRefs, diagnostics))
            .ToList();

        var document = new SpdxDocument
        {
            SPDXID = DocumentId,
            Name = DocumentName(model),
            DocumentNamespace = identity.SpdxNamespace,
            CreationInfo = WriteCreationInfo(model),
            Packages = packages.Count > 0 ? packages : null,
            Files = files.Count > 0 ? files : null,
            Relationships = WriteRelationships(model, ids, droppedFiles, analyzed),
        };

        var extracted = WriteExtractedLicenses(model, usedRefs);
        document.HasExtractedLicensingInfos = extracted.Count > 0 ? extracted : null;

        FormatText.ReportUnmapped(model, diagnostics);
        return JsonSerializer.Serialize(document);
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
    /// <returns>The creation information.</returns>
    private static SpdxCreationInfo WriteCreationInfo(SbomModel model)
    {
        var creation = model.Creation;
        var creators = creation.Organizations.Select(Actor)
            .Concat(creation.Persons.Select(Actor))
            .Concat(creation.Tools.Select(t => "Tool: " + (t.Version == null ? t.Name : t.Name + "-" + t.Version)))
            .ToList();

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
        return new SpdxCreationInfo
        {
            Created = created,
            Creators = creators,
            Comment = comment.Count > 0 ? string.Join("\n", comment) : null,
            LicenseListVersion = listVersion.Length >= 2 ? listVersion[0] + "." + listVersion[1] : null,
        };
    }

    /// <summary>
    ///     Writes one file.
    /// </summary>
    /// <param name="file">The file (with a SHA-1).</param>
    /// <param name="id">The SPDXID.</param>
    /// <param name="usedRefs">The license references used, extended in place.</param>
    /// <returns>The SPDX file.</returns>
    private static SpdxFile WriteFile(FileEntry file, string id, SortedSet<string> usedRefs)
    {
        CollectRefs(file.ConcludedLicense, usedRefs);
        return new SpdxFile
        {
            SPDXID = id,
            FileName = "./" + file.Path,
            Checksums = WriteChecksums(file.Hashes),
            FileTypes = file.Kinds.Count > 0 ? file.Kinds.Select(MapFileKind).ToList() : null,
            LicenseConcluded = file.ConcludedLicense.ToString(),
            CopyrightText = file.Copyright ?? NoAssertion,
        };
    }

    /// <summary>
    ///     Writes one package.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <param name="ids">The SPDXIDs.</param>
    /// <param name="droppedFiles">The files that could not be written.</param>
    /// <param name="analyzed">The packages written with <c>filesAnalyzed: true</c>, extended in place.</param>
    /// <param name="usedRefs">The license references used, extended in place.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The SPDX package.</returns>
    private static SpdxPackage WritePackage(
        SbomModel model,
        Model.Component component,
        Dictionary<string, string> ids,
        HashSet<string> droppedFiles,
        HashSet<string> analyzed,
        SortedSet<string> usedRefs,
        DiagnosticList diagnostics)
    {
        var comment = new SortedSet<string>(StringComparer.Ordinal);
        var package = new SpdxPackage
        {
            SPDXID = ids[component.Key],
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
            package.PackageVerificationCode = new PackageVerificationCode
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
        if (component.Supplier?.Source == ValueSource.Inferred)
        {
            comment.Add(PropertyNames.SupplierSource + "=inferred");
        }

        if (component.SourceRepository != null)
        {
            comment.Add(PropertyNames.SourceRepository + "=" + component.SourceRepository);
        }

        foreach (var property in component.Properties)
        {
            comment.Add(property.Key + "=" + property.Value);
        }

        package.Comment = comment.Count > 0 ? string.Join("\n", comment) : null;
        return package;
    }

    /// <summary>
    ///     Writes the relationships: DESCRIBES, contains, depends-on by scope, and the completeness statements.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="ids">The SPDXIDs.</param>
    /// <param name="droppedFiles">The files that could not be written.</param>
    /// <param name="analyzed">The packages written with <c>filesAnalyzed: true</c>.</param>
    /// <returns>The relationships.</returns>
    private static List<SpdxRelationship> WriteRelationships(
        SbomModel model,
        Dictionary<string, string> ids,
        HashSet<string> droppedFiles,
        HashSet<string> analyzed)
    {
        // DESCRIBES only: documentDescribes is deprecated in the 2.3 schema
        var result = model.DescribedKeys
            .Where(k => !droppedFiles.Contains(k))
            .Select(k => Edge(DocumentId, RelationshipType.DESCRIBES, ids[k], null))
            .ToList();

        foreach (var r in model.Relationships)
        {
            if (r.Kind == RelationshipKind.Contains)
            {
                // Files are related only to packages that list them (filesAnalyzed true)
                if (!model.Files.ContainsKey(r.To) || (analyzed.Contains(r.From) && !droppedFiles.Contains(r.To)))
                {
                    result.Add(Edge(ids[r.From], RelationshipType.CONTAINS, ids[r.To], r.Comment));
                }

                continue;
            }

            // Development and build dependencies are written from the dependency's side (decision D6)
            result.Add(r.Scope switch
            {
                DependencyScope.Development => Edge(ids[r.To], RelationshipType.DEV_DEPENDENCY_OF, ids[r.From], r.Comment),
                DependencyScope.Build => Edge(ids[r.To], RelationshipType.BUILD_TOOL_OF, ids[r.From], r.Comment),
                _ => Edge(ids[r.From], RelationshipType.DEPENDS_ON, ids[r.To], r.Comment),
            });
        }

        // Completeness (decision D20): known-empty is DEPENDS_ON NONE, unknown or incomplete is DEPENDS_ON NOASSERTION
        foreach (var component in model.Components.Values)
        {
            var hasDependencies = model.Relationships.Exists(r =>
                r.Kind == RelationshipKind.DependsOn && r.From == component.Key);
            if (component.DependencyCompleteness == Completeness.Complete && !hasDependencies)
            {
                result.Add(Edge(ids[component.Key], RelationshipType.DEPENDS_ON, None, null));
            }
            else if (component.DependencyCompleteness != Completeness.Complete)
            {
                result.Add(Edge(ids[component.Key], RelationshipType.DEPENDS_ON, NoAssertion, null));
            }
        }

        return result;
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
    /// <returns>The entries.</returns>
    private static List<ExtractedLicensingInfo> WriteExtractedLicenses(SbomModel model, SortedSet<string> usedRefs) =>
        usedRefs.Select(id =>
        {
            model.ExtractedLicenses.TryGetValue(id, out var license);
            var name = license?.Name ?? id.Substring(LicenseExpression.LicenseRefPrefix.Length);
            return new ExtractedLicensingInfo
            {
                LicenseId = id,
                Name = name,
                ExtractedText = license?.Text ??
                                $"The source document provides no text for the license '{name}'.",
                SeeAlsos = license == null || license.SeeAlso.Count == 0 ? null : license.SeeAlso.ToList(),
            };
        }).ToList();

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
            _ => "Concluded license taken from the source document.",
        };
        return sentence + "\n" + PropertyNames.LicenseProvenance + "=" + FormatText.Provenance(provenance);
    }

    /// <summary>
    ///     Writes the purl and CPE references.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The references, or null when there are none.</returns>
    private static List<ExternalRef>? WriteExternalRefs(Model.Component component)
    {
        var references = new List<ExternalRef>();
        if (component.Purl != null)
        {
            references.Add(new ExternalRef
            {
                ReferenceCategory = ExternalRefCategory.PACKAGE_MANAGER,
                ReferenceType = "purl",
                ReferenceLocator = component.Purl,
            });
        }

        if (component.Cpe != null)
        {
            references.Add(new ExternalRef
            {
                ReferenceCategory = ExternalRefCategory.SECURITY,
                ReferenceType = component.Cpe.StartsWith("cpe:2.3:", StringComparison.Ordinal) ? "cpe23Type" : "cpe22Type",
                ReferenceLocator = component.Cpe,
            });
        }

        return references.Count > 0 ? references : null;
    }

    /// <summary>
    ///     Maps a component kind to a primary package purpose; kinds without a purpose become OTHER (SBM2018).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="comment">The comment lines, which record the original kind.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The purpose.</returns>
    private static PrimaryPackagePurposeType MapPurpose(
        Model.Component component,
        SortedSet<string> comment,
        DiagnosticList diagnostics)
    {
        switch (component.Kind)
        {
            case ComponentKind.Application: return PrimaryPackagePurposeType.APPLICATION;
            case ComponentKind.Library: return PrimaryPackagePurposeType.LIBRARY;
            case ComponentKind.Framework: return PrimaryPackagePurposeType.FRAMEWORK;
            case ComponentKind.Container: return PrimaryPackagePurposeType.CONTAINER;
            case ComponentKind.OperatingSystem: return PrimaryPackagePurposeType.OPERATING_SYSTEM;
            case ComponentKind.Device: return PrimaryPackagePurposeType.DEVICE;
            case ComponentKind.Firmware: return PrimaryPackagePurposeType.FIRMWARE;
            case ComponentKind.Archive: return PrimaryPackagePurposeType.ARCHIVE;
            case ComponentKind.File: return PrimaryPackagePurposeType.FILE;
            case ComponentKind.Other: return PrimaryPackagePurposeType.OTHER;
            default:
                // CycloneDX-only kinds: OTHER, with the original kind in the comment
                diagnostics.Add("SBM2018", null, 1, component.Key);
                comment.Add(PropertyNames.Kind + "=" + KindText(component.Kind));
                return PrimaryPackagePurposeType.OTHER;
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
    private static List<Checksum>? WriteChecksums(ContentHashes hashes) =>
        hashes.Count == 0
            ? null
            : hashes.Select(h => new Checksum { Algorithm = MapAlgorithm(h.Key), ChecksumValue = h.Value }).ToList();

    /// <summary>
    ///     Maps a neutral hash algorithm (every neutral algorithm exists in SPDX 2.3).
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>The SPDX algorithm.</returns>
    private static ChecksumAlgorithm MapAlgorithm(HashAlgorithmId algorithm) => algorithm switch
    {
        HashAlgorithmId.Md5 => ChecksumAlgorithm.MD5,
        HashAlgorithmId.Sha1 => ChecksumAlgorithm.SHA1,
        HashAlgorithmId.Sha256 => ChecksumAlgorithm.SHA256,
        HashAlgorithmId.Sha384 => ChecksumAlgorithm.SHA384,
        HashAlgorithmId.Sha512 => ChecksumAlgorithm.SHA512,
        HashAlgorithmId.Sha3_256 => ChecksumAlgorithm.SHA3_256,
        HashAlgorithmId.Sha3_384 => ChecksumAlgorithm.SHA3_384,
        HashAlgorithmId.Sha3_512 => ChecksumAlgorithm.SHA3_512,
        HashAlgorithmId.Blake2b256 => ChecksumAlgorithm.BLAKE2b_256,
        HashAlgorithmId.Blake2b384 => ChecksumAlgorithm.BLAKE2b_384,
        HashAlgorithmId.Blake2b512 => ChecksumAlgorithm.BLAKE2b_512,
        _ => ChecksumAlgorithm.BLAKE3,
    };

    /// <summary>
    ///     Maps a file kind to an SPDX file type.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The file type.</returns>
    private static FileType MapFileKind(FileKind kind) => kind switch
    {
        FileKind.Binary => FileType.BINARY,
        FileKind.Source => FileType.SOURCE,
        FileKind.Text => FileType.TEXT,
        FileKind.Archive => FileType.ARCHIVE,
        FileKind.Documentation => FileType.DOCUMENTATION,
        FileKind.Image => FileType.IMAGE,
        FileKind.Application => FileType.APPLICATION,
        _ => FileType.OTHER,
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
        using var sha1 = SHA1.Create();
        return ContentHashes.ToHex(sha1.ComputeHash(Encoding.ASCII.GetBytes(text)));
#pragma warning restore CA5350, S4790
    }

    /// <summary>
    ///     Gets the first eight hexadecimal digits of the SHA-256 of a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>Eight lowercase hexadecimal digits.</returns>
    private static string Hash8(string key)
    {
        using var sha256 = SHA256.Create();
        return ContentHashes.ToHex(sha256.ComputeHash(Encoding.UTF8.GetBytes(key))).Substring(0, 8);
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
    private static SpdxRelationship Edge(string from, RelationshipType type, string to, string? comment) =>
        new() { SpdxElementId = from, RelationshipType = type, RelatedSpdxElement = to, Comment = comment };
}
