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


using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     The property names and values that the readers and writers exchange through CycloneDX properties and SPDX
///     comment lines.
/// </summary>
/// <remarks>
///     The <c>bsi:component:*</c> names and values are the literals of the BSI TR-03183-2 CycloneDX property
///     taxonomy; the <c>sbommark:*</c> names carry SbomMark data that the formats have no field for. Keeping the
///     literals in one place makes writer and reader agree.
/// </remarks>
internal static class PropertyNames
{
    /// <summary>BSI: the file name of the deployable form.</summary>
    public const string BsiFilename = "bsi:component:filename";

    /// <summary>BSI: executable or not (<c>executable</c>, <c>non-executable</c>).</summary>
    public const string BsiExecutable = "bsi:component:executable";

    /// <summary>BSI: archive or not (<c>archive</c>, <c>no archive</c>).</summary>
    public const string BsiArchive = "bsi:component:archive";

    /// <summary>BSI: structured or not (<c>structured</c>, <c>unstructured</c>).</summary>
    public const string BsiStructured = "bsi:component:structured";

    /// <summary>BSI: the effective (distribution) license, which SbomMark derives from the concluded license.</summary>
    public const string BsiEffectiveLicense = "bsi:component:effectiveLicense";

    /// <summary>The spelling of the effective license property that earlier versions of SbomMark wrote; it is read and ignored.</summary>
    public const string BsiEffectiveLicenseEarlier = "bsi:component:effectiveLicence";

    /// <summary>BSI value: executable.</summary>
    public const string Executable = "executable";

    /// <summary>BSI value: not executable.</summary>
    public const string NonExecutable = "non-executable";

    /// <summary>BSI value: archive.</summary>
    public const string Archive = "archive";

    /// <summary>BSI value: not an archive.</summary>
    public const string NoArchive = "no archive";

    /// <summary>BSI value: structured.</summary>
    public const string Structured = "structured";

    /// <summary>BSI value: unstructured.</summary>
    public const string Unstructured = "unstructured";

    /// <summary>SbomMark: the model kind when the CycloneDX type differs (<c>archive</c>, <c>other</c>).</summary>
    public const string Kind = "sbommark:kind";

    /// <summary>
    ///     SbomMark: <c>inferred</c> when the supplier was inferred (decision D11), <c>embedded-sbom</c> when it came from
    ///     the SBOM that a dependency carries (decision D63), <c>decoration</c> when a decoration file set it (decision
    ///     D65).
    /// </summary>
    public const string SupplierSource = "sbommark:supplierSource";

    /// <summary>SbomMark: <c>person</c> when the supplier is a person.</summary>
    public const string SupplierKind = "sbommark:supplierKind";

    /// <summary>SbomMark: the key of a container of a top-level component (decision D14 round-trip hint).</summary>
    public const string ContainedBy = "sbommark:containedBy";

    /// <summary>
    ///     SbomMark: the key of a component that the component is derived from; the edge is also a dependency entry so
    ///     that CycloneDX tools see the component (decision D59).
    /// </summary>
    public const string DerivedFrom = "sbommark:derivedFrom";

    /// <summary>
    ///     SbomMark: the comments of the relationships that start at the component, as a JSON array of objects with the
    ///     members <c>kind</c>, <c>to</c> and <c>comment</c>; a CycloneDX dependency has no comment field (decision
    ///     D59).
    /// </summary>
    public const string RelationshipComments = "sbommark:relationshipComments";

    /// <summary>SbomMark: <c>build</c> or <c>development</c> for an excluded component.</summary>
    public const string DependencyScope = "sbommark:dependencyScope";

    /// <summary>SbomMark: <c>container</c> when a file version is its container's version.</summary>
    public const string VersionSource = "sbommark:versionSource";

    /// <summary>SbomMark: the basis of a concluded license (decision D23).</summary>
    public const string LicenseProvenance = "sbommark:licenseProvenance";

    /// <summary>SbomMark: the text of the component's NOTICE file (decision D25).</summary>
    public const string NoticeText = "sbommark:noticeText";

    /// <summary>SbomMark: the generation context of the document (CISA 2025).</summary>
    public const string GenerationContext = "sbommark:generationContext";

    /// <summary>SbomMark: the source repository of an SPDX package (SPDX has no field for it).</summary>
    public const string SourceRepository = "sbommark:sourceRepository";

    /// <summary>
    ///     The prefixes of properties that SbomMark interprets or writes as SPDX comment lines.
    /// </summary>
    public static readonly string[] KnownPrefixes = ["sbommark:", "bsi:"];
}

/// <summary>
///     Text conversions and reporting that both writers and both readers share.
/// </summary>
internal static class FormatText
{
    /// <summary>
    ///     The unmapped-data category of relationship types that the model cannot represent (reported as SBM2001).
    /// </summary>
    public const string RelationshipTypes = "relationship types";

    /// <summary>
    ///     The unmapped-data category of hash algorithms outside the neutral set (reported as SBM2009).
    /// </summary>
    public const string HashAlgorithms = "hash algorithms";

    /// <summary>
    ///     The unmapped-data category of data that exists only in CycloneDX 1.7 and cannot be written as 1.6
    ///     (reported as SBM2006, decision D24).
    /// </summary>
    public const string Cdx17Data = "CycloneDX 1.7 only data";

    /// <summary>
    ///     The unmapped-data category (and the name of the kept member) of the signature of a CycloneDX document.
    /// </summary>
    public const string Signature = "signature";

    /// <summary>
    ///     The unmapped-data category (and the name of the kept member) of the annotations of an SPDX document or element.
    /// </summary>
    public const string Annotations = "annotations";

    /// <summary>
    ///     The prefix of the <c>LicenseRef-</c> identifier under which SPDX carries the text of a listed license
    ///     identifier: SPDX 2.3 has no place for the text of a license that is on the license list, so the text is an
    ///     extracted-licensing entry named <c>LicenseRef-sbommark-text-</c>, the identifier and the hash of the text
    ///     (decisions D77 and D84); SbomMark 0.4.0 named the entry by the identifier alone.
    /// </summary>
    public const string ListedLicenseTextPrefix = Model.SbomModel.LicenseTextEntryPrefix;

    /// <summary>
    ///     The unmapped-data category of the text of a listed license that an SPDX document of SbomMark 0.4.0 carries for
    ///     a whole identifier, without saying which component it belongs to: it has no place in CycloneDX, where the text
    ///     is on the license of a component.
    /// </summary>
    public const string UnattributedLicenseTexts = "license texts without a component";

    /// <summary>
    ///     Gets the value of the property <c>sbommark:supplierSource</c> for the source of a supplier.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <returns>
    ///     <c>inferred</c>, <c>embedded-sbom</c> or <c>decoration</c>; null for the other sources, which are not written
    ///     (decisions D11, D63 and D65).
    /// </returns>
    public static string? SupplierSourceText(Model.ValueSource source) => source switch
    {
        Model.ValueSource.Inferred => "inferred",
        Model.ValueSource.EmbeddedSbom => "embedded-sbom",
        Model.ValueSource.Decorated => "decoration",
        _ => null,
    };

    /// <summary>
    ///     Parses the value of the property <c>sbommark:supplierSource</c>.
    /// </summary>
    /// <param name="text">The value.</param>
    /// <returns>The source; <see cref="Model.ValueSource.Declared"/> for a value that is not known.</returns>
    public static Model.ValueSource ParseSupplierSource(string? text) => text switch
    {
        "inferred" => Model.ValueSource.Inferred,
        "embedded-sbom" => Model.ValueSource.EmbeddedSbom,
        "decoration" => Model.ValueSource.Decorated,
        _ => Model.ValueSource.Declared,
    };

    /// <summary>
    ///     Gets the text of a license provenance (decision D23).
    /// </summary>
    /// <param name="provenance">The provenance.</param>
    /// <returns><c>decoration</c>, <c>url-table</c>, <c>first-party</c>, <c>declared-copy</c>, <c>review</c> or <c>source</c>.</returns>
    public static string Provenance(Model.LicenseProvenance provenance) => provenance switch
    {
        Model.LicenseProvenance.Decoration => "decoration",
        Model.LicenseProvenance.UrlTable => "url-table",
        Model.LicenseProvenance.FirstParty => "first-party",
        Model.LicenseProvenance.DeclaredCopy => "declared-copy",
        Model.LicenseProvenance.Reviewed => "review",
        _ => "source",
    };

    /// <summary>
    ///     Parses the text of a license provenance.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <returns>The provenance, or null when the text is not one of the provenance values.</returns>
    public static Model.LicenseProvenance? ParseProvenance(string? text) => text switch
    {
        "decoration" => Model.LicenseProvenance.Decoration,
        "url-table" => Model.LicenseProvenance.UrlTable,
        "first-party" => Model.LicenseProvenance.FirstParty,
        "declared-copy" => Model.LicenseProvenance.DeclaredCopy,
        "review" => Model.LicenseProvenance.Reviewed,
        "source" => Model.LicenseProvenance.Source,
        _ => null,
    };

    /// <summary>
    ///     Gets the text of a relationship kind in the <c>sbommark:relationshipComments</c> property.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns><c>contains</c>, <c>depends-on</c> or <c>derived-from</c>.</returns>
    public static string RelationshipKindText(Model.RelationshipKind kind) => kind switch
    {
        Model.RelationshipKind.Contains => "contains",
        Model.RelationshipKind.DerivedFrom => "derived-from",
        _ => "depends-on",
    };

    /// <summary>
    ///     Parses the text of a relationship kind.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <returns>The kind, or null when the text is none of the kind values.</returns>
    public static Model.RelationshipKind? ParseRelationshipKind(string? text) => text switch
    {
        "contains" => Model.RelationshipKind.Contains,
        "depends-on" => Model.RelationshipKind.DependsOn,
        "derived-from" => Model.RelationshipKind.DerivedFrom,
        _ => null,
    };

    /// <summary>
    ///     Reports the unmapped source data of a model, one diagnostic per non-empty category with its count.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A save in the family of the source restores the data of the extension bags (decision D21), so it reports
    ///         only the categories in <see cref="Model.SbomModel.UnrestoredCategories"/>; a save in the other family
    ///         restores nothing and reports every category.
    ///     </para>
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="diagnostics">The list to add the findings to.</param>
    /// <param name="sameFamily">True when the target is the family of the source.</param>
    public static void ReportUnmapped(Model.SbomModel model, DiagnosticList diagnostics, bool sameFamily)
    {
        foreach (var category in model.UnmappedCounts)
        {
            if (sameFamily && !model.UnrestoredCategories.Contains(category.Key))
            {
                continue;
            }

            var code = category.Key switch
            {
                RelationshipTypes => "SBM2001",
                HashAlgorithms => "SBM2009",
                _ => "SBM2006",
            };
            diagnostics.Add(code, category.Key, category.Value, null);
        }
    }
    /// <summary>
    ///     Parses a license value of a loaded document; an invalid expression becomes NOASSERTION with SBM1104.
    /// </summary>
    /// <param name="text">The license text, or null (NOASSERTION).</param>
    /// <param name="location">The element that carries the license, for the diagnostic.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The license value.</returns>
    public static Model.LicenseValue ReadLicense(string? text, string location, DiagnosticList diagnostics)
    {
        if (text is null || text.Trim().Length == 0)
        {
            return Model.LicenseValue.NoAssertion;
        }

        if (Model.LicenseValue.TryParse(text, out var value, out _))
        {
            return value;
        }

        diagnostics.Add("SBM1104", location);
        return Model.LicenseValue.NoAssertion;
    }

    /// <summary>
    ///     Converts a loaded time to a UTC timestamp in whole seconds.
    /// </summary>
    /// <param name="time">The time; an unspecified kind is taken as UTC.</param>
    /// <returns>The timestamp.</returns>
    public static DateTimeOffset WholeSeconds(DateTime time)
    {
        var utc = time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : DateTime.SpecifyKind(time, DateTimeKind.Utc);
        var ticks = utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond);
        return new DateTimeOffset(ticks, TimeSpan.Zero);
    }
}
/// <summary>
///     The SPDX relationship types that the neutral model represents, and their mapping onto kinds and scopes
///     (decision D6).
/// </summary>
/// <remarks>
///     Several SPDX types map onto one kind and scope, so the reader keeps the source type of an edge whose type
///     differs from the one that the writer derives (<see cref="Model.Relationship.SourceType"/>), and a same-family
///     save writes it again (decision D21). Stateless and thread-safe.
/// </remarks>
internal static class SpdxRelationshipTypes
{
    /// <summary>
    ///     The relationship type of a dependency.
    /// </summary>
    public const string DependsOn = "DEPENDS_ON";

    /// <summary>
    ///     The relationship type of a dependency on a library that is linked into the binary.
    /// </summary>
    public const string StaticLink = "STATIC_LINK";

    /// <summary>
    ///     The relationship type of a dependency on a shared library.
    /// </summary>
    public const string DynamicLink = "DYNAMIC_LINK";

    /// <summary>
    ///     The relationship type of a component that was derived from another one (decision D59).
    /// </summary>
    public const string DescendantOf = "DESCENDANT_OF";

    /// <summary>
    ///     Gets the linkage that a relationship type states (decision D36).
    /// </summary>
    /// <param name="type">The SPDX type.</param>
    /// <returns><c>static</c> for <c>STATIC_LINK</c>, <c>dynamic</c> for <c>DYNAMIC_LINK</c>, else null.</returns>
    public static string? LinkageOf(string? type) => type switch
    {
        StaticLink => Generation.GenerationProperties.StaticLinkage,
        DynamicLink => Generation.GenerationProperties.DynamicLinkage,
        _ => null,
    };

    /// <summary>
    ///     Checks whether a relationship type states a linkage.
    /// </summary>
    /// <param name="type">The SPDX type.</param>
    /// <returns>True for <c>STATIC_LINK</c> and <c>DYNAMIC_LINK</c>.</returns>
    public static bool IsLink(string? type) => LinkageOf(type) != null;

    /// <summary>
    ///     Maps a relationship type onto a kind and scope.
    /// </summary>
    /// <param name="type">The SPDX type.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="scope">The scope (depends-on only).</param>
    /// <param name="reversed">True when the related element is the source of the neutral edge.</param>
    /// <returns>False for types that the model cannot represent.</returns>
    public static bool Map(
        string? type,
        out Model.RelationshipKind kind,
        out Model.DependencyScope? scope,
        out bool reversed)
    {
        kind = Model.RelationshipKind.DependsOn;
        scope = Model.DependencyScope.Runtime;
        reversed = true;
        switch (type)
        {
            case "CONTAINS":
                kind = Model.RelationshipKind.Contains;
                scope = null;
                reversed = false;
                return true;
            case "CONTAINED_BY":
                kind = Model.RelationshipKind.Contains;
                scope = null;
                return true;
            case DependsOn:
                reversed = false;
                return true;
            case StaticLink:
            case DynamicLink:
                // A link is a runtime dependency with a linkage (decision D39); the reader records the linkage
                reversed = false;
                return true;
            case "DEPENDENCY_OF":
            case "RUNTIME_DEPENDENCY_OF":
            case "BUILD_DEPENDENCY_OF":
                // A build dependency is a Maven compile scope, which ships (SPDX clause 11)
                return true;
            case "DEV_DEPENDENCY_OF":
            case "TEST_DEPENDENCY_OF":
            case "DEV_TOOL_OF":
            case "TEST_TOOL_OF":
                scope = Model.DependencyScope.Development;
                return true;
            case "BUILD_TOOL_OF":
                scope = Model.DependencyScope.Build;
                return true;
            case DescendantOf:
                // A is a descendant of B: A was derived from B (decision D59)
                kind = Model.RelationshipKind.DerivedFrom;
                scope = null;
                reversed = false;
                return true;
            case "ANCESTOR_OF":
                kind = Model.RelationshipKind.DerivedFrom;
                scope = null;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    ///     Gets the type that the writer derives from a kind, a scope and the linkage of the target.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="scope">The scope.</param>
    /// <param name="linkage">The <c>sbommark:linkage</c> of the target (decision D36), or null; it turns a runtime dependency into a link.</param>
    /// <returns>The type.</returns>
    public static string DefaultType(Model.RelationshipKind kind, Model.DependencyScope? scope, string? linkage = null)
    {
        if (kind == Model.RelationshipKind.Contains)
        {
            return "CONTAINS";
        }

        if (kind == Model.RelationshipKind.DerivedFrom)
        {
            return DescendantOf;
        }

        return scope switch
        {
            Model.DependencyScope.Development => "DEV_DEPENDENCY_OF",
            Model.DependencyScope.Build => "BUILD_TOOL_OF",
            _ => linkage switch
            {
                Generation.GenerationProperties.StaticLinkage => StaticLink,
                Generation.GenerationProperties.DynamicLinkage => DynamicLink,
                _ => DependsOn,
            },
        };
    }

    /// <summary>
    ///     Checks whether a source type still describes an edge: it maps onto the same kind and scope.
    /// </summary>
    /// <param name="type">The source type.</param>
    /// <param name="kind">The kind of the edge.</param>
    /// <param name="scope">The scope of the edge.</param>
    /// <param name="reversed">True when the source type names the edge from the target's side.</param>
    /// <returns>True when the type can be written for the edge.</returns>
    public static bool Describes(string type, Model.RelationshipKind kind, Model.DependencyScope? scope, out bool reversed)
    {
        reversed = false;
        return Map(type, out var mappedKind, out var mappedScope, out reversed) && mappedKind == kind && mappedScope == scope;
    }
}
/// <summary>
///     Allocates unique element keys while a reader builds a model, reporting duplicate references (decision D27).
/// </summary>
/// <remarks>
///     Loaded keys are the source references verbatim (decision D21). A later element that repeats a reference is
///     renamed with a deterministic suffix and reported as SBM1102; references to the repeated value resolve to the
///     first element. Not thread-safe: one instance serves one read.
/// </remarks>
/// <param name="diagnostics">The list that receives SBM1102.</param>
/// <param name="separator">The text between a duplicate reference and its number, chosen to stay valid in the
///     source format.</param>
internal sealed class KeyAllocator(DiagnosticList diagnostics, string separator)
{
    /// <summary>
    ///     The keys handed out so far.
    /// </summary>
    private readonly HashSet<string> _used = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     The key of the first element of each source reference.
    /// </summary>
    private readonly Dictionary<string, string> _byReference = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Allocates the key of an element.
    /// </summary>
    /// <param name="reference">The source reference, or null when the element has none.</param>
    /// <param name="fallback">The key to use when the element has no reference.</param>
    /// <returns>The unique key.</returns>
    public string Allocate(string? reference, string fallback)
    {
        var wanted = reference is { Length: > 0 } given ? given : fallback;
        var key = wanted;
        var n = 1;
        while (!_used.Add(key))
        {
            n++;
            key = wanted + separator + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // Report a repeated source reference; elements without a reference are not duplicates
        if (reference is { Length: > 0 } source)
        {
            if (_byReference.ContainsKey(source))
            {
                diagnostics.Add("SBM1102", source);
            }
            else
            {
                _byReference[source] = key;
            }
        }

        return key;
    }

    /// <summary>
    ///     Resolves a source reference to the key of its first element.
    /// </summary>
    /// <param name="reference">The source reference.</param>
    /// <param name="key">The key when found; otherwise null.</param>
    /// <returns>True when the reference names an element.</returns>
    public bool TryResolve(string? reference, out string? key)
    {
        key = null;
        return reference != null && _byReference.TryGetValue(reference, out key);
    }
}

/// <summary>
///     Reads and writes a JSON string whose value is one of the enumerated values of a format specification, keeping
///     the value as its canonical specification spelling.
/// </summary>
/// <remarks>
///     <para>
///         The format models keep enumerated values as strings, so the writers emit exactly the specification text and
///         the readers map one canonical spelling. A read value matches a specification value ignoring the letter case
///         and, when the specification allows both spellings, treating a hyphen and an underscore as equal; the
///         canonical spelling is returned. A value outside the specification, or a JSON token that is not a string,
///         does not match the format and throws a <see cref="JsonException"/> without a message, so that the
///         serializer adds the JSON path and position (the document API reports it as SBM1003). A JSON null is left to
///         the serializer, which reads it as an absent value. Writing writes the value unchanged.
///     </para>
///     <para>
///         Each enumeration has a small sealed subclass with a parameterless constructor, so that a
///         <see cref="JsonConverterAttribute"/> can name it and the source generator can create it. Instances are
///         immutable and thread-safe.
///     </para>
/// </remarks>
internal abstract class EnumeratedStringConverter : JsonConverter<string>
{
    /// <summary>
    ///     The canonical values by their normalized spelling.
    /// </summary>
    private readonly Dictionary<string, string> _canonical;

    /// <summary>
    ///     Whether a hyphen and an underscore are treated as equal.
    /// </summary>
    private readonly bool _hyphenEqualsUnderscore;

    /// <summary>
    ///     Initializes a new instance of the <see cref="EnumeratedStringConverter"/> class.
    /// </summary>
    /// <param name="values">The canonical values of the enumeration, as the specification spells them.</param>
    /// <param name="hyphenEqualsUnderscore">True to read a hyphen and an underscore as the same character.</param>
    protected EnumeratedStringConverter(IEnumerable<string> values, bool hyphenEqualsUnderscore)
    {
        _hyphenEqualsUnderscore = hyphenEqualsUnderscore;
        _canonical = values.ToDictionary(Normalize, v => v, StringComparer.Ordinal);
    }

    /// <summary>
    ///     Gets the canonical spelling of a value.
    /// </summary>
    /// <param name="value">The value as read.</param>
    /// <param name="canonical">The canonical spelling when the value is one of the enumerated values.</param>
    /// <returns>True when the value is one of the enumerated values.</returns>
    public bool TryCanonicalize(string value, out string canonical)
    {
        if (_canonical.TryGetValue(Normalize(value), out var found))
        {
            canonical = found;
            return true;
        }

        canonical = string.Empty;
        return false;
    }

    /// <inheritdoc/>
    /// <exception cref="JsonException">Thrown when the token is not a string or not an enumerated value.</exception>
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && TryCanonicalize(reader.GetString()!, out var canonical)
            ? canonical
            : throw new JsonException();

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);

    /// <summary>
    ///     Normalizes a spelling for comparison: invariant upper case, and underscores for hyphens when they are equal.
    /// </summary>
    /// <param name="value">The spelling.</param>
    /// <returns>The normalized spelling.</returns>
    private string Normalize(string value)
    {
        var upper = value.ToUpperInvariant();
        return _hyphenEqualsUnderscore ? upper.Replace('-', '_') : upper;
    }
}

/// <summary>
///     Reads and writes a JSON array of enumerated values with an <see cref="EnumeratedStringConverter"/> for the
///     elements.
/// </summary>
/// <remarks>
///     A converter attribute on a list property applies to the list, so this class applies the element converter to
///     every element. A token that is not an array, or an element that the element converter rejects (including a
///     JSON null element), throws a <see cref="JsonException"/>. Instances are immutable and thread-safe.
/// </remarks>
/// <param name="element">The converter of the elements.</param>
internal abstract class EnumeratedStringListConverter(EnumeratedStringConverter element) : JsonConverter<List<string>>
{
    /// <inheritdoc/>
    /// <exception cref="JsonException">Thrown when the token is not an array or an element is not valid.</exception>
    public override List<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException();
        }

        // Read the elements up to the end of the array; each element must be an enumerated value
        var values = new List<string>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            values.Add(element.Read(ref reader, typeof(string), options));
        }

        return values;
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var item in value)
        {
            writer.WriteStringValue(item);
        }

        writer.WriteEndArray();
    }
}

/// <summary>
///     The read type descriptions of the format readers, which refuse a null element in every array that the format
///     types define (decision D73).
/// </summary>
/// <remarks>
///     <para>
///         No array of the CycloneDX or SPDX schemas admits a null element, and the readers cannot represent one. The
///         read type descriptions wrap the setter of every list property of the source-generated metadata, so that a
///         list that holds a null reference or a JSON null element fails the read with a <see cref="JsonException"/>,
///         which the load reports as not an SBOM (SBM1003).
///     </para>
///     <para>
///         Members that the types do not define (the <c>[JsonExtensionData]</c> members) and opaque
///         <see cref="JsonElement"/> members are not checked: they keep their null elements in the extension bag and
///         are written back. Stateless and thread-safe; the type descriptions are created once per reader.
///     </para>
/// </remarks>
internal static class ModeledArrays
{
    /// <summary>
    ///     Creates the read type description of a root type of a serialization context, with the null element check
    ///     added to every list property of every type that it reaches.
    /// </summary>
    /// <typeparam name="T">The root type.</typeparam>
    /// <param name="context">The source-generated serialization context. Must not be null.</param>
    /// <returns>The type description, for reading only.</returns>
    public static JsonTypeInfo<T> ReadTypeInfo<T>(JsonSerializerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var options = new JsonSerializerOptions(context.Options)
        {
            TypeInfoResolver = context.WithAddedModifier(RefuseNullElements),
        };
        return (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));
    }

    /// <summary>
    ///     Checks that a list read from an array that the format types define has no null element.
    /// </summary>
    /// <param name="list">The list, or null when the member is absent or null.</param>
    /// <param name="name">The name of the member, for the message.</param>
    /// <exception cref="JsonException">Thrown when the list holds a null reference or a JSON null element.</exception>
    public static void RequireNoNullElement(System.Collections.IList? list, string name)
    {
        if (list is null)
        {
            return;
        }

        foreach (var item in list)
        {
            if (item is null or JsonElement { ValueKind: JsonValueKind.Null })
            {
                throw new JsonException("The array " + name + " has a null element.");
            }
        }
    }

    /// <summary>
    ///     Adds the null element check to the setter of every list property of an object type, except the extension
    ///     data.
    /// </summary>
    /// <param name="typeInfo">The type description that the resolver creates.</param>
    private static void RefuseNullElements(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        foreach (var property in typeInfo.Properties)
        {
            if (property.IsExtensionData ||
                property.Set is not { } set ||
                !typeof(System.Collections.IList).IsAssignableFrom(property.PropertyType))
            {
                continue;
            }

            var name = property.Name;
            property.Set = (target, value) =>
            {
                RequireNoNullElement(value as System.Collections.IList, name);
                set(target, value);
            };
        }
    }
}

/// <summary>
///     The JSON helpers of the extension bags: members are stored as compact JSON text and restored through the
///     format data types (decision D21).
/// </summary>
/// <remarks>
///     Stateless and thread-safe.
/// </remarks>
internal static class BagJson
{
    /// <summary>
    ///     Writes a JSON element as compact text.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The compact JSON text.</returns>
    public static string Compact(JsonElement element)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            element.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    ///     Serializes a value with a source-generated type description as compact JSON text.
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="typeInfo">The type description.</param>
    /// <returns>The compact JSON text.</returns>
    public static string Serialize<T>(T value, JsonTypeInfo<T> typeInfo) =>
        Compact(JsonSerializer.SerializeToElement(value, typeInfo));

    /// <summary>
    ///     Parses compact JSON text to an element that outlives the parse.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The element.</returns>
    public static JsonElement Element(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>
    ///     Deserializes compact JSON text with a source-generated type description.
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="json">The JSON text.</param>
    /// <param name="typeInfo">The type description.</param>
    /// <returns>The value.</returns>
    public static T? Deserialize<T>(string json, JsonTypeInfo<T> typeInfo) => JsonSerializer.Deserialize(json, typeInfo);

    /// <summary>
    ///     Writes JSON elements as a compact JSON array.
    /// </summary>
    /// <param name="items">The elements.</param>
    /// <returns>The JSON array text.</returns>
    public static string Array(IEnumerable<JsonElement> items) => "[" + string.Join(",", items.Select(Compact)) + "]";

    /// <summary>
    ///     Writes a string as a JSON string.
    /// </summary>
    /// <param name="text">The text; null is written as JSON null.</param>
    /// <returns>The JSON text.</returns>
    public static string String(string? text)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStringValue(text);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    ///     Writes strings as a JSON array of strings.
    /// </summary>
    /// <param name="items">The strings.</param>
    /// <returns>The JSON array text.</returns>
    public static string Strings(IEnumerable<string> items) =>
        new JsonArray(items.Select(s => (JsonNode?)JsonValue.Create(s)).ToArray()).ToJsonString();

    /// <summary>
    ///     Reads a JSON string.
    /// </summary>
    /// <param name="json">The JSON text of a string.</param>
    /// <returns>The string.</returns>
    public static string? ReadString(string json) => Element(json).GetString();

    /// <summary>
    ///     Reads a JSON array of strings.
    /// </summary>
    /// <param name="json">The JSON text of an array of strings.</param>
    /// <returns>The strings.</returns>
    public static List<string> ReadStrings(string json) =>
        Element(json).EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToList();

    /// <summary>
    ///     Removes members from a JSON object, or from every object of a JSON array.
    /// </summary>
    /// <param name="json">The JSON text of an object or an array.</param>
    /// <param name="members">The member names to remove.</param>
    /// <param name="removed">The number of members removed.</param>
    /// <returns>The compact JSON text without the members.</returns>
    public static string Strip(string json, string[] members, out int removed)
    {
        var count = 0;
        var node = JsonNode.Parse(json);
        IEnumerable<JsonObject> targets = node switch
        {
            JsonArray array => array.OfType<JsonObject>(),
            JsonObject single => new[] { single },
            _ => [],
        };
        foreach (var target in targets)
        {
            count += members.Count(target.Remove);
        }

        removed = count;
        return node?.ToJsonString() ?? json;
    }

    /// <summary>
    ///     Restores the members of a bag into the extension data of a format object.
    /// </summary>
    /// <param name="members">The bag members, restricted to the names the caller selects.</param>
    /// <param name="extensions">The extension data of the target, created when needed.</param>
    /// <returns>The extension data.</returns>
    public static Dictionary<string, JsonElement>? Merge(
        IEnumerable<KeyValuePair<string, string>> members,
        Dictionary<string, JsonElement>? extensions)
    {
        foreach (var member in members)
        {
            extensions ??= [with(StringComparer.Ordinal)];
            extensions[member.Key] = Element(member.Value);
        }

        return extensions;
    }
}
