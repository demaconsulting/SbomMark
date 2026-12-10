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
using System.Text.Json.Serialization;

namespace DemaConsulting.SbomMark.Formats;

// SbomMark's own data types of SPDX JSON (decision D29), authored from the SPDX 2.3 JSON schema
// schemas/spdx-schema.json of spdx/spdx-spec tag v2.3. SPDX 2.2 documents read through the same types. Only the members
// that the SPDX reader reads or the SPDX writer writes are typed; every other member is kept, with its raw JSON, in the
// Extensions of the type that holds it. The declaration order of the properties is the JSON output order, and the
// golden files pin it; the types have no base classes, so no inherited member changes the order. Enumerated values are
// strings in their canonical specification spelling (see SpdxJsonContext.cs).

/// <summary>
///     An SPDX document (the root object of the schema).
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. The writer sets <see cref="SpdxVersion"/> to
///     <c>SPDX-2.3</c> and <see cref="DataLicense"/> to <c>CC0-1.0</c>. Sections that SbomMark only counts (external
///     document references, annotations, reviews, snippets) are kept as raw JSON elements. Not thread-safe for
///     concurrent mutation.
/// </remarks>
internal sealed class SpdxJsonDocument
{
    /// <summary>
    ///     Gets or sets the SPDXID of the document (<c>SPDXRef-DOCUMENT</c>), or null.
    /// </summary>
    [JsonPropertyName("SPDXID")]
    public string? SpdxId { get; set; }

    /// <summary>
    ///     Gets or sets the SPDX version text (for example <c>SPDX-2.3</c>), or null.
    /// </summary>
    public string? SpdxVersion { get; set; }

    /// <summary>
    ///     Gets or sets the creation information, or null.
    /// </summary>
    public SpdxJsonCreationInfo? CreationInfo { get; set; }

    /// <summary>
    ///     Gets or sets the document name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the data license of the document (<c>CC0-1.0</c>), or null.
    /// </summary>
    public string? DataLicense { get; set; }

    /// <summary>
    ///     Gets or sets the document comment, or null.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    ///     Gets or sets the external document references as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? ExternalDocumentRefs { get; set; }

    /// <summary>
    ///     Gets or sets the extracted licensing information, or null.
    /// </summary>
    public List<SpdxJsonExtractedLicense>? HasExtractedLicensingInfos { get; set; }

    /// <summary>
    ///     Gets or sets the document annotations as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Annotations { get; set; }

    /// <summary>
    ///     Gets or sets the deprecated reviews of SPDX 2.2 as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Revieweds { get; set; }

    /// <summary>
    ///     Gets or sets the SPDXIDs of the described elements (deprecated in SPDX 2.3; read only), or null.
    /// </summary>
    public List<string>? DocumentDescribes { get; set; }

    /// <summary>
    ///     Gets or sets the document namespace, or null.
    /// </summary>
    public string? DocumentNamespace { get; set; }

    /// <summary>
    ///     Gets or sets the packages, or null.
    /// </summary>
    public List<SpdxJsonPackage>? Packages { get; set; }

    /// <summary>
    ///     Gets or sets the files, or null.
    /// </summary>
    public List<SpdxJsonFile>? Files { get; set; }

    /// <summary>
    ///     Gets or sets the snippets as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Snippets { get; set; }

    /// <summary>
    ///     Gets or sets the relationships, or null.
    /// </summary>
    public List<SpdxJsonRelationship>? Relationships { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null when there are none.
    ///     The writers never set it; the round trip of decision D21 uses it.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     The creation information of an SPDX document.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class SpdxJsonCreationInfo
{
    /// <summary>
    ///     Gets or sets the creation comment, or null.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    ///     Gets or sets the creation time; the default value when the source omits it. Read as ISO 8601 (a time with an
    ///     offset becomes local time, a time with <c>Z</c> UTC) and written as ISO 8601 (<c>yyyy-MM-ddTHH:mm:ssZ</c> for
    ///     a UTC time in whole seconds). A JSON null does not match the format.
    /// </summary>
    public DateTime Created { get; set; }

    /// <summary>
    ///     Gets or sets the creators (<c>Organization:</c>, <c>Person:</c> or <c>Tool:</c> lines), or null.
    /// </summary>
    public List<string>? Creators { get; set; }

    /// <summary>
    ///     Gets or sets the version of the SPDX License List, or null.
    /// </summary>
    public string? LicenseListVersion { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An SPDX package.
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. The annotations and the built, release and valid
///     until dates are counted only and kept as raw JSON elements. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class SpdxJsonPackage
{
    /// <summary>
    ///     Gets or sets the SPDXID, or null.
    /// </summary>
    [JsonPropertyName("SPDXID")]
    public string? SpdxId { get; set; }

    /// <summary>
    ///     Gets or sets the annotations as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Annotations { get; set; }

    /// <summary>
    ///     Gets or sets the attribution texts, or null.
    /// </summary>
    public List<string>? AttributionTexts { get; set; }

    /// <summary>
    ///     Gets or sets the built date as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? BuiltDate { get; set; }

    /// <summary>
    ///     Gets or sets the checksums, or null.
    /// </summary>
    public List<SpdxJsonChecksum>? Checksums { get; set; }

    /// <summary>
    ///     Gets or sets the package comment, or null.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    ///     Gets or sets the copyright text, or null.
    /// </summary>
    public string? CopyrightText { get; set; }

    /// <summary>
    ///     Gets or sets the description, or null.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    ///     Gets or sets the download location, or null.
    /// </summary>
    public string? DownloadLocation { get; set; }

    /// <summary>
    ///     Gets or sets the external references, or null.
    /// </summary>
    public List<SpdxJsonExternalRef>? ExternalRefs { get; set; }

    /// <summary>
    ///     Gets or sets whether the files of the package were analyzed, or null.
    /// </summary>
    public bool? FilesAnalyzed { get; set; }

    /// <summary>
    ///     Gets or sets the home page, or null.
    /// </summary>
    public string? Homepage { get; set; }

    /// <summary>
    ///     Gets or sets the license comments, or null.
    /// </summary>
    public string? LicenseComments { get; set; }

    /// <summary>
    ///     Gets or sets the concluded license, or null.
    /// </summary>
    public string? LicenseConcluded { get; set; }

    /// <summary>
    ///     Gets or sets the declared license, or null.
    /// </summary>
    public string? LicenseDeclared { get; set; }

    /// <summary>
    ///     Gets or sets the license information from the files (counted only), or null.
    /// </summary>
    public List<string>? LicenseInfoFromFiles { get; set; }

    /// <summary>
    ///     Gets or sets the name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the originator, or null.
    /// </summary>
    public string? Originator { get; set; }

    /// <summary>
    ///     Gets or sets the package file name, or null.
    /// </summary>
    public string? PackageFileName { get; set; }

    /// <summary>
    ///     Gets or sets the package verification code, or null.
    /// </summary>
    public SpdxJsonVerificationCode? PackageVerificationCode { get; set; }

    /// <summary>
    ///     Gets or sets the primary package purpose (for example <c>LIBRARY</c>), or null.
    /// </summary>
    [JsonConverter(typeof(SpdxPurposeConverter))]
    public string? PrimaryPackagePurpose { get; set; }

    /// <summary>
    ///     Gets or sets the SPDXIDs of the files of the package, or null.
    /// </summary>
    public List<string>? HasFiles { get; set; }

    /// <summary>
    ///     Gets or sets the release date as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? ReleaseDate { get; set; }

    /// <summary>
    ///     Gets or sets the source information, or null.
    /// </summary>
    public string? SourceInfo { get; set; }

    /// <summary>
    ///     Gets or sets the summary, or null.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    ///     Gets or sets the supplier, or null.
    /// </summary>
    public string? Supplier { get; set; }

    /// <summary>
    ///     Gets or sets the valid until date as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? ValidUntilDate { get; set; }

    /// <summary>
    ///     Gets or sets the version, or null.
    /// </summary>
    public string? VersionInfo { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An SPDX file.
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. The deprecated <c>artifactOfs</c> and
///     <c>fileDependencies</c> of SPDX 2.2 are kept in <see cref="Extensions"/>. Not thread-safe for concurrent
///     mutation.
/// </remarks>
internal sealed class SpdxJsonFile
{
    /// <summary>
    ///     Gets or sets the SPDXID, or null.
    /// </summary>
    [JsonPropertyName("SPDXID")]
    public string? SpdxId { get; set; }

    /// <summary>
    ///     Gets or sets the annotations as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Annotations { get; set; }

    /// <summary>
    ///     Gets or sets the checksums, or null.
    /// </summary>
    public List<SpdxJsonChecksum>? Checksums { get; set; }

    /// <summary>
    ///     Gets or sets the file comment, or null.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    ///     Gets or sets the copyright text, or null.
    /// </summary>
    public string? CopyrightText { get; set; }

    /// <summary>
    ///     Gets or sets the file contributors (counted only), or null.
    /// </summary>
    public List<string>? FileContributors { get; set; }

    /// <summary>
    ///     Gets or sets the file name (<c>./path</c>), or null.
    /// </summary>
    public string? FileName { get; set; }

    /// <summary>
    ///     Gets or sets the file types (for example <c>BINARY</c>), or null.
    /// </summary>
    [JsonConverter(typeof(SpdxFileTypeListConverter))]
    public List<string>? FileTypes { get; set; }

    /// <summary>
    ///     Gets or sets the attribution texts (counted only), or null.
    /// </summary>
    public List<string>? AttributionTexts { get; set; }

    /// <summary>
    ///     Gets or sets the license comments (counted only), or null.
    /// </summary>
    public string? LicenseComments { get; set; }

    /// <summary>
    ///     Gets or sets the concluded license, or null.
    /// </summary>
    public string? LicenseConcluded { get; set; }

    /// <summary>
    ///     Gets or sets the license information in the file (counted only), or null.
    /// </summary>
    public List<string>? LicenseInfoInFiles { get; set; }

    /// <summary>
    ///     Gets or sets the notice text (counted only), or null.
    /// </summary>
    public string? NoticeText { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An SPDX relationship.
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class SpdxJsonRelationship
{
    /// <summary>
    ///     Gets or sets the SPDXID of the source element, or null.
    /// </summary>
    public string? SpdxElementId { get; set; }

    /// <summary>
    ///     Gets or sets the comment, or null.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    ///     Gets or sets the relationship type (for example <c>DEPENDS_ON</c>), or null when the source omits it.
    /// </summary>
    [JsonConverter(typeof(SpdxRelationshipTypeConverter))]
    public string? RelationshipType { get; set; }

    /// <summary>
    ///     Gets or sets the SPDXID of the related element, or <c>NONE</c> or <c>NOASSERTION</c>, or null.
    /// </summary>
    public string? RelatedSpdxElement { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An SPDX checksum.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class SpdxJsonChecksum
{
    /// <summary>
    ///     Gets or sets the algorithm (for example <c>SHA256</c> or <c>SHA3-256</c>), or null when the source omits it.
    /// </summary>
    [JsonConverter(typeof(SpdxChecksumAlgorithmConverter))]
    public string? Algorithm { get; set; }

    /// <summary>
    ///     Gets or sets the hexadecimal value, or null.
    /// </summary>
    public string? ChecksumValue { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An SPDX external reference of a package.
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class SpdxJsonExternalRef
{
    /// <summary>
    ///     Gets or sets the comment, or null.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    ///     Gets or sets the category (for example <c>PACKAGE-MANAGER</c>), or null when the source omits it.
    /// </summary>
    [JsonConverter(typeof(SpdxReferenceCategoryConverter))]
    public string? ReferenceCategory { get; set; }

    /// <summary>
    ///     Gets or sets the locator (for example a package URL), or null.
    /// </summary>
    public string? ReferenceLocator { get; set; }

    /// <summary>
    ///     Gets or sets the reference type (for example <c>purl</c>), or null.
    /// </summary>
    public string? ReferenceType { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     The verification code of an SPDX package.
/// </summary>
/// <remarks>
///     Written only; the excluded files are kept in <see cref="Extensions"/>. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class SpdxJsonVerificationCode
{
    /// <summary>
    ///     Gets or sets the verification code value, or null.
    /// </summary>
    public string? PackageVerificationCodeValue { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An extracted licensing entry: the text of a <c>LicenseRef-</c> license.
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class SpdxJsonExtractedLicense
{
    /// <summary>
    ///     Gets or sets the license reference (<c>LicenseRef-...</c>), or null.
    /// </summary>
    public string? LicenseId { get; set; }

    /// <summary>
    ///     Gets or sets the license text, or null.
    /// </summary>
    public string? ExtractedText { get; set; }

    /// <summary>
    ///     Gets or sets the license name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the web addresses of the license, or null.
    /// </summary>
    public List<string>? SeeAlsos { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}
