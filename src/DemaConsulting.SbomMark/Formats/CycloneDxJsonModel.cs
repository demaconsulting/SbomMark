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

// SbomMark's own data types of CycloneDX JSON (decision D29), authored from the CycloneDX 1.6 JSON schema
// bom-1.6.schema.json of CycloneDX/specification commit 55343ba19dee1785acf1ce9191540d5fd7b590db. CycloneDX 1.4 and 1.5
// documents read through the same types (the legacy tools array, the deprecated metadata.manufacture and component
// author). Only the members that the CycloneDX reader reads or the CycloneDX writer writes are typed; every other member
// is kept, with its raw JSON, in the Extensions of the type that holds it. The declaration order of the properties is
// the JSON output order, and the golden files pin it; the types have no base classes, so no inherited member changes
// the order. Enumerated values are strings in their canonical specification spelling (see CycloneDxJsonContext.cs).

/// <summary>
///     A CycloneDX BOM document (the root object of the schema).
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. Sections that SbomMark only counts (services,
///     vulnerabilities, annotations, formulation, declarations, definitions, citations, signature) are kept as raw
///     JSON elements, so their content is not validated beyond being JSON. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxBom
{
    /// <summary>
    ///     Gets or sets the format name; always <c>CycloneDX</c> when written. Read values are ignored (the format
    ///     detector has already checked it).
    /// </summary>
    public string BomFormat { get; set; } = "CycloneDX";

    /// <summary>
    ///     Gets or sets the specification version, for example <c>1.6</c>.
    /// </summary>
    public string? SpecVersion { get; set; }

    /// <summary>
    ///     Gets or sets the serial number (<c>urn:uuid:...</c>), or null.
    /// </summary>
    public string? SerialNumber { get; set; }

    /// <summary>
    ///     Gets or sets the version of the BOM, or null. A JSON value that is not an integer does not match the format.
    /// </summary>
    public int? Version { get; set; }

    /// <summary>
    ///     Gets or sets the metadata, or null.
    /// </summary>
    public CdxMetadata? Metadata { get; set; }

    /// <summary>
    ///     Gets or sets the top-level components, or null.
    /// </summary>
    public List<CdxComponent>? Components { get; set; }

    /// <summary>
    ///     Gets or sets the services as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Services { get; set; }

    /// <summary>
    ///     Gets or sets the document external references (counted only), or null.
    /// </summary>
    public List<CdxExternalReference>? ExternalReferences { get; set; }

    /// <summary>
    ///     Gets or sets the dependency graph, or null.
    /// </summary>
    public List<CdxDependency>? Dependencies { get; set; }

    /// <summary>
    ///     Gets or sets the compositions (completeness statements), or null.
    /// </summary>
    public List<CdxComposition>? Compositions { get; set; }

    /// <summary>
    ///     Gets or sets the vulnerabilities as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Vulnerabilities { get; set; }

    /// <summary>
    ///     Gets or sets the annotations as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Annotations { get; set; }

    /// <summary>
    ///     Gets or sets the document properties (counted only), or null.
    /// </summary>
    public List<CdxProperty>? Properties { get; set; }

    /// <summary>
    ///     Gets or sets the formulation as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Formulation { get; set; }

    /// <summary>
    ///     Gets or sets the declarations as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? Declarations { get; set; }

    /// <summary>
    ///     Gets or sets the definitions as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? Definitions { get; set; }

    /// <summary>
    ///     Gets or sets the citations as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Citations { get; set; }

    /// <summary>
    ///     Gets or sets the enveloped signature as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? Signature { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null when there are none.
    ///     The writers never set it; the round trip of decision D21 uses it.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     The metadata of a CycloneDX BOM.
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxMetadata
{
    /// <summary>
    ///     Gets or sets the creation time, or null. Read with any offset and stored as UTC; written as
    ///     <c>yyyy-MM-ddTHH:mm:ssZ</c>.
    /// </summary>
    [JsonConverter(typeof(CdxTimestampConverter))]
    public DateTime? Timestamp { get; set; }

    /// <summary>
    ///     Gets or sets the lifecycles, or null.
    /// </summary>
    public List<CdxLifecycle>? Lifecycles { get; set; }

    /// <summary>
    ///     Gets or sets the tools: the legacy array of CycloneDX 1.4 or the object of 1.5 and later, or null.
    /// </summary>
    [JsonConverter(typeof(CdxToolsConverter))]
    public CdxTools? Tools { get; set; }

    /// <summary>
    ///     Gets or sets the persons that authored the BOM, or null.
    /// </summary>
    public List<CdxOrganizationalContact>? Authors { get; set; }

    /// <summary>
    ///     Gets or sets the component the BOM describes (the subject), or null.
    /// </summary>
    public CdxComponent? Component { get; set; }

    /// <summary>
    ///     Gets or sets the organization that created the BOM (CycloneDX 1.6), or null.
    /// </summary>
    public CdxOrganizationalEntity? Manufacturer { get; set; }

    /// <summary>
    ///     Gets or sets the deprecated manufacture of CycloneDX 1.4 and 1.5 (the subject's manufacturer), or null.
    /// </summary>
    public CdxOrganizationalEntity? Manufacture { get; set; }

    /// <summary>
    ///     Gets or sets the supplier of the subject, or null.
    /// </summary>
    public CdxOrganizationalEntity? Supplier { get; set; }

    /// <summary>
    ///     Gets or sets the licenses of the BOM itself (counted only), or null.
    /// </summary>
    public List<CdxLicenseChoice>? Licenses { get; set; }

    /// <summary>
    ///     Gets or sets the metadata properties, or null.
    /// </summary>
    public List<CdxProperty>? Properties { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     The tools of the metadata: the 1.5 and later object form, or the legacy 1.4 array read into
///     <see cref="LegacyTools"/>.
/// </summary>
/// <remarks>
///     Property order is the output order; only the object form is written. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxTools
{
    /// <summary>
    ///     Gets or sets the tool components, or null.
    /// </summary>
    public List<CdxComponent>? Components { get; set; }

    /// <summary>
    ///     Gets or sets the tool services as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Services { get; set; }

    /// <summary>
    ///     Gets or sets the tools of the legacy array of CycloneDX 1.4, or null. Never written.
    /// </summary>
    [JsonIgnore]
    public List<CdxLegacyTool>? LegacyTools { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     A tool of the legacy CycloneDX 1.4 tools array.
/// </summary>
/// <remarks>
///     Read only. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxLegacyTool
{
    /// <summary>
    ///     Gets or sets the vendor, or null.
    /// </summary>
    public string? Vendor { get; set; }

    /// <summary>
    ///     Gets or sets the name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the version, or null.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    ///     Gets or sets the hashes of the tool, or null.
    /// </summary>
    public List<CdxHash>? Hashes { get; set; }

    /// <summary>
    ///     Gets or sets the external references of the tool, or null.
    /// </summary>
    public List<CdxExternalReference>? ExternalReferences { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     A lifecycle of the metadata: a predefined phase, or a custom named lifecycle.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxLifecycle
{
    /// <summary>
    ///     Gets or sets the predefined phase (for example <c>post-build</c>), or null for a custom lifecycle.
    /// </summary>
    [JsonConverter(typeof(CdxLifecyclePhaseConverter))]
    public string? Phase { get; set; }

    /// <summary>
    ///     Gets or sets the name of a custom lifecycle, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the description of a custom lifecycle, or null.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     A CycloneDX component (also used for the tool components and for files, which are components of type
///     <c>file</c>).
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. Sections that SbomMark only counts (swid,
///     pedigree, evidence, release notes, model card, data, crypto properties, signature) are kept as raw JSON
///     elements. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxComponent
{
    /// <summary>
    ///     Gets or sets the component type (for example <c>library</c>), or null when the source omits it.
    /// </summary>
    [JsonConverter(typeof(CdxComponentTypeConverter))]
    public string? Type { get; set; }

    /// <summary>
    ///     Gets or sets the reference of the component within the BOM, or null.
    /// </summary>
    [JsonPropertyName("bom-ref")]
    public string? BomRef { get; set; }

    /// <summary>
    ///     Gets or sets the supplier, or null.
    /// </summary>
    public CdxOrganizationalEntity? Supplier { get; set; }

    /// <summary>
    ///     Gets or sets the manufacturer (CycloneDX 1.6), or null.
    /// </summary>
    public CdxOrganizationalEntity? Manufacturer { get; set; }

    /// <summary>
    ///     Gets or sets the authors (CycloneDX 1.6), or null.
    /// </summary>
    public List<CdxOrganizationalContact>? Authors { get; set; }

    /// <summary>
    ///     Gets or sets the deprecated author text of CycloneDX 1.4 and 1.5, or null.
    /// </summary>
    public string? Author { get; set; }

    /// <summary>
    ///     Gets or sets the publisher, or null.
    /// </summary>
    public string? Publisher { get; set; }

    /// <summary>
    ///     Gets or sets the group (namespace) of the component, or null.
    /// </summary>
    public string? Group { get; set; }

    /// <summary>
    ///     Gets or sets the name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the version, or null.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    ///     Gets or sets the description, or null.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    ///     Gets or sets the scope (<c>required</c>, <c>optional</c> or <c>excluded</c>), or null.
    /// </summary>
    [JsonConverter(typeof(CdxScopeConverter))]
    public string? Scope { get; set; }

    /// <summary>
    ///     Gets or sets the hashes, or null.
    /// </summary>
    public List<CdxHash>? Hashes { get; set; }

    /// <summary>
    ///     Gets or sets the license entries, or null.
    /// </summary>
    public List<CdxLicenseChoice>? Licenses { get; set; }

    /// <summary>
    ///     Gets or sets the copyright text, or null.
    /// </summary>
    public string? Copyright { get; set; }

    /// <summary>
    ///     Gets or sets the CPE, or null.
    /// </summary>
    public string? Cpe { get; set; }

    /// <summary>
    ///     Gets or sets the package URL, or null.
    /// </summary>
    public string? Purl { get; set; }

    /// <summary>
    ///     Gets or sets the SWID tag as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? Swid { get; set; }

    /// <summary>
    ///     Gets or sets the pedigree as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? Pedigree { get; set; }

    /// <summary>
    ///     Gets or sets the external references, or null.
    /// </summary>
    public List<CdxExternalReference>? ExternalReferences { get; set; }

    /// <summary>
    ///     Gets or sets the properties, or null.
    /// </summary>
    public List<CdxProperty>? Properties { get; set; }

    /// <summary>
    ///     Gets or sets the nested components, or null.
    /// </summary>
    public List<CdxComponent>? Components { get; set; }

    /// <summary>
    ///     Gets or sets the evidence as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? Evidence { get; set; }

    /// <summary>
    ///     Gets or sets the release notes as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? ReleaseNotes { get; set; }

    /// <summary>
    ///     Gets or sets the model card as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? ModelCard { get; set; }

    /// <summary>
    ///     Gets or sets the data entries as raw JSON (counted only), or null.
    /// </summary>
    public List<JsonElement>? Data { get; set; }

    /// <summary>
    ///     Gets or sets the cryptographic properties as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? CryptoProperties { get; set; }

    /// <summary>
    ///     Gets or sets the enveloped signature as raw JSON (counted only), or null.
    /// </summary>
    public JsonElement? Signature { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An organizational entity: a supplier, manufacturer or BOM creator.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxOrganizationalEntity
{
    /// <summary>
    ///     Gets or sets the name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the web addresses, or null. The schema defines an array.
    /// </summary>
    public List<string>? Url { get; set; }

    /// <summary>
    ///     Gets or sets the contacts, or null.
    /// </summary>
    public List<CdxOrganizationalContact>? Contact { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An organizational contact: a person or a contact point with a name and email address.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxOrganizationalContact
{
    /// <summary>
    ///     Gets or sets the name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the email address, or null.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     A hash of a component, file, tool or external reference.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxHash
{
    /// <summary>
    ///     Gets or sets the algorithm (for example <c>SHA-256</c>), or null when the source omits it.
    /// </summary>
    [JsonConverter(typeof(CdxHashAlgorithmConverter))]
    public string? Alg { get; set; }

    /// <summary>
    ///     Gets or sets the hexadecimal value, or null.
    /// </summary>
    public string? Content { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     A license entry: either a license object or an SPDX license expression.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxLicenseChoice
{
    /// <summary>
    ///     Gets or sets the license object, or null.
    /// </summary>
    public CdxLicense? License { get; set; }

    /// <summary>
    ///     Gets or sets the SPDX license expression, or null.
    /// </summary>
    public string? Expression { get; set; }

    /// <summary>
    ///     Gets or sets the acknowledgement of an expression (<c>declared</c> or <c>concluded</c>), or null.
    /// </summary>
    [JsonConverter(typeof(CdxAcknowledgementConverter))]
    public string? Acknowledgement { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     A license object: an SPDX license id or a named license, with an optional text.
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxLicense
{
    /// <summary>
    ///     Gets or sets the SPDX license id, or null.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    ///     Gets or sets the license name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the license text, or null.
    /// </summary>
    public CdxAttachedText? Text { get; set; }

    /// <summary>
    ///     Gets or sets the license properties, or null.
    /// </summary>
    public List<CdxProperty>? Properties { get; set; }

    /// <summary>
    ///     Gets or sets the acknowledgement (<c>declared</c> or <c>concluded</c>), or null.
    /// </summary>
    [JsonConverter(typeof(CdxAcknowledgementConverter))]
    public string? Acknowledgement { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An attached text, such as a license text.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxAttachedText
{
    /// <summary>
    ///     Gets or sets the content type; <c>text/plain</c> when the source omits it.
    /// </summary>
    public string? ContentType { get; set; } = "text/plain";

    /// <summary>
    ///     Gets or sets the encoding of the content (<c>base64</c>), or null for plain text.
    /// </summary>
    public string? Encoding { get; set; }

    /// <summary>
    ///     Gets or sets the content, or null.
    /// </summary>
    public string? Content { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An external reference of a component or of the BOM.
/// </summary>
/// <remarks>
///     Property order is the output order; the golden files pin it. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxExternalReference
{
    /// <summary>
    ///     Gets or sets the address, or null.
    /// </summary>
    public string? Url { get; set; }

    /// <summary>
    ///     Gets or sets the reference type (for example <c>vcs</c>), or null when the source omits it.
    /// </summary>
    [JsonConverter(typeof(CdxExternalReferenceTypeConverter))]
    public string? Type { get; set; }

    /// <summary>
    ///     Gets or sets the comment, or null.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    ///     Gets or sets the hashes of the referenced resource, or null.
    /// </summary>
    public List<CdxHash>? Hashes { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     A name-value property.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxProperty
{
    /// <summary>
    ///     Gets or sets the name, or null.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the value, or null.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     An entry of the dependency graph: an element and the elements it depends on.
/// </summary>
/// <remarks>
///     Property order is the output order: <c>ref</c>, then <c>dependsOn</c> only when set. Not thread-safe for
///     concurrent mutation.
/// </remarks>
internal sealed class CdxDependency
{
    /// <summary>
    ///     Gets or sets the reference of the element, or null.
    /// </summary>
    public string? Ref { get; set; }

    /// <summary>
    ///     Gets or sets the references of the elements it depends on, or null.
    /// </summary>
    public List<string>? DependsOn { get; set; }

    /// <summary>
    ///     Gets or sets the references of the elements it provides (counted only), or null.
    /// </summary>
    public List<string>? Provides { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>
///     A composition: a completeness statement about assemblies, dependencies or vulnerabilities.
/// </summary>
/// <remarks>
///     Property order is the output order. Not thread-safe for concurrent mutation.
/// </remarks>
internal sealed class CdxComposition
{
    /// <summary>
    ///     Gets or sets the aggregate (for example <c>complete</c>), or null when the source omits it.
    /// </summary>
    [JsonConverter(typeof(CdxAggregateConverter))]
    public string? Aggregate { get; set; }

    /// <summary>
    ///     Gets or sets the references of the assemblies, or null.
    /// </summary>
    public List<string>? Assemblies { get; set; }

    /// <summary>
    ///     Gets or sets the references of the elements whose dependencies the statement is about, or null.
    /// </summary>
    public List<string>? Dependencies { get; set; }

    /// <summary>
    ///     Gets or sets the references of the vulnerabilities (counted only), or null.
    /// </summary>
    public List<string>? Vulnerabilities { get; set; }

    /// <summary>
    ///     Gets or sets the members that this type does not declare, with their raw JSON, or null.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}
