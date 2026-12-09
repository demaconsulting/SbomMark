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
    public const string BsiEffectiveLicense = "bsi:component:effectiveLicence";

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

    /// <summary>SbomMark: <c>inferred</c> when the supplier was inferred (decision D11).</summary>
    public const string SupplierSource = "sbommark:supplierSource";

    /// <summary>SbomMark: <c>person</c> when the supplier is a person.</summary>
    public const string SupplierKind = "sbommark:supplierKind";

    /// <summary>SbomMark: the key of a container of a top-level component (decision D14 round-trip hint).</summary>
    public const string ContainedBy = "sbommark:containedBy";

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
    ///     Gets the text of a license provenance (decision D23).
    /// </summary>
    /// <param name="provenance">The provenance.</param>
    /// <returns><c>decoration</c>, <c>url-table</c>, <c>first-party</c>, <c>declared-copy</c> or <c>source</c>.</returns>
    public static string Provenance(Model.LicenseProvenance provenance) => provenance switch
    {
        Model.LicenseProvenance.Decoration => "decoration",
        Model.LicenseProvenance.UrlTable => "url-table",
        Model.LicenseProvenance.FirstParty => "first-party",
        Model.LicenseProvenance.DeclaredCopy => "declared-copy",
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
        "source" => Model.LicenseProvenance.Source,
        _ => null,
    };

    /// <summary>
    ///     Reports the unmapped source data of a model, one diagnostic per non-empty category with its count.
    /// </summary>
    /// <remarks>
    ///     Nothing of the unmapped data is restored yet (the extension bag arrives with decision D21), so every save
    ///     reports it, whatever the target family.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="diagnostics">The list to add the findings to.</param>
    public static void ReportUnmapped(Model.SbomModel model, DiagnosticList diagnostics)
    {
        foreach (var category in model.UnmappedCounts)
        {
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
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);

    /// <summary>
    ///     The key of the first element of each source reference.
    /// </summary>
    private readonly Dictionary<string, string> _byReference = new(StringComparer.Ordinal);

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
