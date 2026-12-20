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
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     The format of an input document, detected from its content.
/// </summary>
/// <param name="Format">The format family and version.</param>
/// <param name="Json">The decoded JSON text, without a byte order mark.</param>
internal sealed record DetectedFormat(FormatId Format, string Json);

/// <summary>
///     Detects the format family and version of an SBOM from its JSON content, never from a file name.
/// </summary>
/// <remarks>
///     <para>
///         SBOM files are routinely misnamed, so the decision rests on the content (decision D24): a CycloneDX
///         document has <c>bomFormat</c> and <c>specVersion</c>, an SPDX 2.x document has <c>spdxVersion</c>, and an
///         SPDX 3 document is JSON-LD with <c>@context</c> or <c>@graph</c>. The version is read from the raw JSON, so
///         that one set of data types per family serves every supported version.
///     </para>
///     <para>
///         A detected format is supported when <see cref="FormatRegistry"/> has a reader for it: CycloneDX 1.4, 1.5 and
///         1.6 and 1.7; SPDX 2.2 and 2.3. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class FormatDetector
{
    /// <summary>
    ///     Detects the format of a document.
    /// </summary>
    /// <param name="content">The raw bytes of the document (UTF-8, with or without a byte order mark).</param>
    /// <returns>The detected format and the decoded JSON text.</returns>
    /// <exception cref="SbomException">
    ///     Thrown with SBM1002 when the content is not JSON or a string escapes a surrogate without its pair, SBM1003
    ///     when it is JSON but not an SBOM (including an array with a null element), and SBM1004 when it is an SBOM of
    ///     an unsupported format or version (the message names the detected format and version).
    /// </exception>
    public static DetectedFormat Detect(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        // Decode the text after an optional UTF-8 byte order mark; the JSON parser rejects anything that is not JSON
        var offset = content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF ? 3 : 0;
        var json = new UTF8Encoding(false, false).GetString(content, offset, content.Length - offset);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = false });
        }
        catch (JsonException ex)
        {
            throw DiagnosticCatalog.Exception("SBM1002", ex.Message, null, ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw DiagnosticCatalog.Exception("SBM1003", "the JSON root is not an object", null, null);
            }

            RequireReadableValues(json);
            return new DetectedFormat(DetectFamily(root), json);
        }
    }

    /// <summary>
    ///     Checks the values that JSON allows but that no SBOM format does and the readers cannot represent: an escaped
    ///     surrogate without its pair in a string or a name, and a null element of an array.
    /// </summary>
    /// <remarks>
    ///     JSON permits any <c>\uXXXX</c> escape, but a lone surrogate is not text, so .NET cannot read such a string;
    ///     and no array of the CycloneDX or SPDX schemas admits a null element. Both are refused here, once, so that
    ///     every reader can rely on readable strings and on arrays without null elements. The check reads the text
    ///     token by token without recursion; the parse before it has already bounded the nesting.
    /// </remarks>
    /// <param name="json">The JSON text, already parsed successfully.</param>
    /// <exception cref="SbomException">
    ///     Thrown with SBM1002 for a string with an unpaired surrogate escape, and SBM1003 for a null array element.
    /// </exception>
    private static void RequireReadableValues(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        var inArray = new Stack<bool>();
        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartArray:
                    inArray.Push(true);
                    break;
                case JsonTokenType.StartObject:
                    inArray.Push(false);
                    break;
                case JsonTokenType.EndArray:
                case JsonTokenType.EndObject:
                    inArray.Pop();
                    break;
                case JsonTokenType.Null when inArray.Count > 0 && inArray.Peek():
                    throw DiagnosticCatalog.Exception(
                        "SBM1003",
                        "an array has a null element (at byte " + reader.TokenStartIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")",
                        null,
                        null);
                case JsonTokenType.String or JsonTokenType.PropertyName when reader.ValueIsEscaped:
                    RequireText(ref reader);
                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Checks that an escaped string or name decodes to text.
    /// </summary>
    /// <param name="reader">The reader positioned on the string or name.</param>
    /// <exception cref="SbomException">Thrown with SBM1002 when the escapes hold a surrogate without its pair.</exception>
    private static void RequireText(ref Utf8JsonReader reader)
    {
        try
        {
            _ = reader.GetString();
        }
        catch (InvalidOperationException ex)
        {
            // The only failure of GetString on a string token: an escape that is not valid UTF-16
            throw DiagnosticCatalog.Exception("SBM1002", ex.Message, null, ex);
        }
    }

    /// <summary>
    ///     Decides the family and version from the root object.
    /// </summary>
    /// <param name="root">The JSON root object.</param>
    /// <returns>The format.</returns>
    /// <exception cref="SbomException">Thrown with SBM1003 or SBM1004.</exception>
    private static FormatId DetectFamily(JsonElement root)
    {
        // CycloneDX: bomFormat "CycloneDX" with a specVersion
        if (root.TryGetProperty("bomFormat", out var bomFormat) &&
            bomFormat.ValueKind == JsonValueKind.String &&
            string.Equals(bomFormat.GetString(), "CycloneDX", StringComparison.Ordinal))
        {
            var version = StringProperty(root, "specVersion") ?? "unknown";
            return Supported(new FormatId(FormatFamily.CycloneDx, version), "CycloneDX " + version);
        }

        // SPDX 2.x: spdxVersion "SPDX-x.y"
        if (StringProperty(root, "spdxVersion") is { } spdxVersion)
        {
            const string prefix = "SPDX-";
            var version = spdxVersion.StartsWith(prefix, StringComparison.Ordinal)
                ? spdxVersion.Substring(prefix.Length)
                : spdxVersion;
            return Supported(new FormatId(FormatFamily.Spdx, version), "SPDX " + version);
        }

        // SPDX 3: JSON-LD with an SPDX context
        if (root.TryGetProperty("@context", out var context) || root.TryGetProperty("@graph", out _))
        {
            throw Unsupported("SPDX " + Spdx3Version(context));
        }

        throw DiagnosticCatalog.Exception("SBM1003", "it has neither bomFormat nor spdxVersion", null, null);
    }

    /// <summary>
    ///     Extracts the SPDX 3 version from a JSON-LD context address such as
    ///     <c>https://spdx.org/rdf/3.0.1/spdx-context.jsonld</c>.
    /// </summary>
    /// <param name="context">The context element (string or array), or the default element when absent.</param>
    /// <returns>The version, or <c>3</c> when it cannot be determined.</returns>
    private static string Spdx3Version(JsonElement context)
    {
        var text = context.ValueKind switch
        {
            JsonValueKind.String => context.GetString(),
            JsonValueKind.Array => string.Join(" ", context.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.String)
                .Select(e => e.GetString())),
            _ => null,
        } ?? string.Empty;

        // The version is the path segment after "/rdf/"
        const string marker = "/rdf/";
        var start = text.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
        {
            return "3";
        }

        start += marker.Length;
        var end = text.IndexOf('/', start);
        return end > start ? text.Substring(start, end - start) : "3";
    }

    /// <summary>
    ///     Gets a string property of an object.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null when absent or not a string.</returns>
    private static string? StringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>
    ///     Returns a detected format when the registry has a reader for it.
    /// </summary>
    /// <param name="format">The detected family and version.</param>
    /// <param name="detected">The text of the format and version for the diagnostic, for example <c>CycloneDX 1.3</c>.</param>
    /// <returns>The format.</returns>
    /// <exception cref="SbomException">Thrown with SBM1004 when no reader accepts the format.</exception>
    private static FormatId Supported(FormatId format, string detected) =>
        FormatRegistry.FindReader(format) is null ? throw Unsupported(detected) : format;

    /// <summary>
    ///     Creates the SBM1004 exception for an unsupported format or version.
    /// </summary>
    /// <param name="detected">The detected format and version, for example <c>CycloneDX 1.3</c>.</param>
    /// <returns>The exception.</returns>
    private static SbomException Unsupported(string detected) =>
        DiagnosticCatalog.Exception("SBM1004", detected, null, null);
}
