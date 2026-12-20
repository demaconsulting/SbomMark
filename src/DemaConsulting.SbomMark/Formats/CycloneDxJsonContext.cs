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
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     The System.Text.Json source-generated serialization context of SbomMark's own CycloneDX JSON types.
/// </summary>
/// <remarks>
///     <para>
///         The options produce the CycloneDX JSON text that SbomMark writes: two-space indentation, camel-case
///         property names (explicit names for <c>bom-ref</c>), members with a null value omitted, and the default
///         JavaScript encoder, which escapes non-ASCII characters and the HTML-sensitive characters
///         <c>+ &lt; &gt; &amp; ' "</c> as upper-case <c>\uXXXX</c>. Reading is strict JSON (no comments, no trailing
///         commas) and matches property names case-sensitively; members that the types do not declare are kept in
///         their <c>Extensions</c>.
///     </para>
///     <para>
///         Source generation keeps the serializer free of reflection, so the same code runs on every target framework.
///         <see cref="Default"/> is immutable and
///         thread-safe.
///     </para>
/// </remarks>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CdxBom))]
[JsonSerializable(typeof(CdxTools))]
[JsonSerializable(typeof(List<CdxLegacyTool>))]
[JsonSerializable(typeof(CdxOrganizationalEntity))]
[JsonSerializable(typeof(List<CdxComponent>))]
[JsonSerializable(typeof(List<CdxProperty>))]
[JsonSerializable(typeof(List<CdxExternalReference>))]
[JsonSerializable(typeof(List<CdxLicenseChoice>))]
[JsonSerializable(typeof(List<CdxLifecycle>))]
[JsonSerializable(typeof(List<CdxComposition>))]
[JsonSerializable(typeof(List<CdxDependency>))]
internal sealed partial class CycloneDxJsonContext : JsonSerializerContext
{
}

/// <summary>
///     Reads and writes the metadata timestamp of CycloneDX.
/// </summary>
/// <remarks>
///     Reading parses any date and time text with the invariant culture (an ISO 8601 offset is applied) and stores the
///     result as UTC; a time without an offset is taken as UTC. Writing writes the UTC time in whole seconds as
///     <c>yyyy-MM-ddTHH:mm:ssZ</c>. Stateless and thread-safe.
/// </remarks>
internal sealed class CdxTimestampConverter : JsonConverter<DateTime?>
{
    /// <inheritdoc/>
    /// <exception cref="JsonException">Thrown when the token is neither a string nor null, or the text is not a date and time.</exception>
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException();
        }

        // Parse with the invariant culture; a time with an offset is local after parsing, one without is unspecified.
        // A text that is not a date and time is a value of the wrong type, which the load reports as not an SBOM
        if (!DateTime.TryParse(reader.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            throw new JsonException("The timestamp is not a date and time.");
        }

        return time.Kind switch
        {
            DateTimeKind.Local => time.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(time, DateTimeKind.Utc),
            _ => time,
        };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value is not { } time)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(time.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
    }
}

/// <summary>
///     Reads the metadata tools in either shape and writes the object shape.
/// </summary>
/// <remarks>
///     CycloneDX 1.4 writes the tools as an array of tool objects, which is read into
///     <see cref="CdxTools.LegacyTools"/>; CycloneDX 1.5 and later write an object with <c>components</c> and
///     <c>services</c>. Any other token does not match the format. Reading uses the caller's options, so the read type
///     descriptions of the reader apply inside the tools, and a null legacy tool is refused like a null element of
///     any array that the types define (decision D73). Writing writes the object shape with the members that are set.
///     Stateless and thread-safe.
/// </remarks>
internal sealed class CdxToolsConverter : JsonConverter<CdxTools>
{
    /// <inheritdoc/>
    /// <exception cref="JsonException">
    ///     Thrown when the token is neither an array nor an object, or the legacy array has a null element.
    /// </exception>
    public override CdxTools? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.StartArray:
                var legacy = (List<CdxLegacyTool>?)JsonSerializer.Deserialize(ref reader, options.GetTypeInfo(typeof(List<CdxLegacyTool>)));
                ModeledArrays.RequireNoNullElement(legacy, "tools");
                return new CdxTools { LegacyTools = legacy };
            case JsonTokenType.StartObject:
                return (CdxTools?)JsonSerializer.Deserialize(ref reader, options.GetTypeInfo(typeof(CdxTools)));
            default:
                throw new JsonException();
        }
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, CdxTools value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, CycloneDxJsonContext.Default.CdxTools);
}

/// <summary>
///     The component types of the CycloneDX 1.6 schema (<c>component.type</c>).
/// </summary>
/// <remarks>
///     Read in any letter case, with a hyphen or an underscore. Stateless and thread-safe.
/// </remarks>
internal sealed class CdxComponentTypeConverter() : EnumeratedStringConverter(Values, true)
{
    /// <summary>
    ///     The component types in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
    [
        "application", "framework", "library", "container", "platform", "operating-system", "device",
        "device-driver", "firmware", "file", "machine-learning-model", "data", "cryptographic-asset",
    ];
}

/// <summary>
///     The component scopes of the CycloneDX 1.6 schema (<c>component.scope</c>).
/// </summary>
/// <remarks>
///     Read in any letter case. Stateless and thread-safe.
/// </remarks>
internal sealed class CdxScopeConverter() : EnumeratedStringConverter(Values, true)
{
    /// <summary>
    ///     The scopes in their specification spelling.
    /// </summary>
    public static readonly string[] Values = ["required", "optional", "excluded"];
}

/// <summary>
///     The hash algorithms of the CycloneDX 1.6 schema (<c>hash-alg</c>), plus the Streebog algorithms of CycloneDX
///     1.7, which the readers count as unsupported.
/// </summary>
/// <remarks>
///     Read in any letter case, with a hyphen or an underscore. Stateless and thread-safe.
/// </remarks>
internal sealed class CdxHashAlgorithmConverter() : EnumeratedStringConverter(Values, true)
{
    /// <summary>
    ///     The hash algorithms in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
    [
        "MD5", "SHA-1", "SHA-256", "SHA-384", "SHA-512", "SHA3-256", "SHA3-384", "SHA3-512", "BLAKE2b-256",
        "BLAKE2b-384", "BLAKE2b-512", "BLAKE3", "Streebog-256", "Streebog-512",
    ];
}

/// <summary>
///     The external reference types of the CycloneDX 1.6 schema (<c>externalReference.type</c>), plus the patent and
///     citation types of CycloneDX 1.7, which the readers count as unmapped.
/// </summary>
/// <remarks>
///     Read in any letter case, with a hyphen or an underscore. Stateless and thread-safe.
/// </remarks>
internal sealed class CdxExternalReferenceTypeConverter() : EnumeratedStringConverter(Values, true)
{
    /// <summary>
    ///     The external reference types in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
    [
        "vcs", "issue-tracker", "website", "advisories", "bom", "mailing-list", "social", "chat", "documentation",
        "support", "source-distribution", "distribution", "distribution-intake", "license", "build-meta",
        "build-system", "release-notes", "security-contact", "model-card", "log", "configuration", "evidence",
        "formulation", "attestation", "threat-model", "adversary-model", "risk-assessment", "vulnerability-assertion",
        "exploitability-statement", "pentest-report", "static-analysis-report", "dynamic-analysis-report",
        "runtime-analysis-report", "component-analysis-report", "maturity-report", "certification-report",
        "codified-infrastructure", "quality-metrics", "poam", "electronic-signature", "digital-signature", "rfc-9116",
        "patent", "patent-family", "patent-assertion", "citation", "other",
    ];
}

/// <summary>
///     The composition aggregates of the CycloneDX 1.6 schema (<c>aggregateType</c>).
/// </summary>
/// <remarks>
///     Read in any letter case; the specification spells them with underscores, and a hyphen is not accepted.
///     Stateless and thread-safe.
/// </remarks>
internal sealed class CdxAggregateConverter() : EnumeratedStringConverter(Values, false)
{
    /// <summary>
    ///     The aggregates in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
    [
        "complete", "incomplete", "incomplete_first_party_only", "incomplete_first_party_proprietary_only",
        "incomplete_first_party_opensource_only", "incomplete_third_party_only",
        "incomplete_third_party_proprietary_only", "incomplete_third_party_opensource_only", "unknown",
        "not_specified",
    ];
}

/// <summary>
///     The lifecycle phases of the CycloneDX 1.6 schema (<c>metadata.lifecycles[].phase</c>).
/// </summary>
/// <remarks>
///     Read in any letter case, with a hyphen or an underscore. Stateless and thread-safe.
/// </remarks>
internal sealed class CdxLifecyclePhaseConverter() : EnumeratedStringConverter(Values, true)
{
    /// <summary>
    ///     The phases in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
        ["design", "pre-build", "build", "post-build", "operations", "discovery", "decommission"];
}

/// <summary>
///     The license acknowledgement values of the CycloneDX 1.6 schema (<c>licenseAcknowledgementEnumeration</c>).
/// </summary>
/// <remarks>
///     Read in any letter case. Stateless and thread-safe.
/// </remarks>
internal sealed class CdxAcknowledgementConverter() : EnumeratedStringConverter(Values, true)
{
    /// <summary>
    ///     The acknowledgement values in their specification spelling.
    /// </summary>
    public static readonly string[] Values = ["declared", "concluded"];
}
