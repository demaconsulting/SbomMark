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
using System.Text;
using System.Text.Json;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     Validates a CycloneDX or SPDX JSON document against the official JSON schema of its format and version, without
///     network access.
/// </summary>
/// <remarks>
///     <para>
///         The schemas are the unmodified official files of CycloneDX 1.4, 1.5, 1.6 and 1.7 and of SPDX 2.2 and 2.3 (the
///         versions that SbomMark reads; <see cref="SchemaVersions"/> lists them), embedded in the tool and applied by
///         <see cref="SchemaValidator"/>. The format and version are detected from the content, never from a file name,
///         by the same rules as the core library (its detector is internal, and the tool uses only the public API, so
///         the few rules are repeated here): a CycloneDX document has <c>bomFormat</c> and <c>specVersion</c>, an SPDX
///         2.x document has <c>spdxVersion</c>, and an SPDX 3 document is JSON-LD. The content that is not JSON is
///         SBM1002, JSON that is not an SBOM is SBM1003, and an SBOM of a version without a schema (for example
///         CycloneDX 1.3 or SPDX 3) is SBM1004, the codes that every SbomMark operation reports for those refusals.
///         Validation answers whether a document conforms to the schema; it is not a check of conformance profiles (see
///         <see cref="SbomDocument.Check"/>).
///     </para>
///     <para>
///         A file or stream of more than 16 MiB is not validated (SBM8002). A document that does not conform is a result
///         with <see cref="SbomValidationResult.IsValid"/> false, never an exception; only a file that does not exist
///         (<see cref="FileNotFoundException"/>), a schema resource that is missing (SBM8004) and an internal error
///         (SBM9001) throw. Stateless and thread-safe; the schemas are parsed once per process on first use.
///     </para>
/// </remarks>
internal static class SbomValidator
{
    /// <summary>
    ///     The largest number of schema violations that a result lists as findings; a document can violate a schema
    ///     thousands of times, and the first violations are enough to fix the producer.
    /// </summary>
    internal const int MaxReportedViolations = 100;

    /// <summary>
    ///     The largest document that is validated, in bytes (16 MiB, the limit of every SBOM that SbomMark reads).
    /// </summary>
    private const long MaxBytes = 16L * 1024 * 1024;

    /// <summary>
    ///     The prefix of the version of an SPDX 2.x document, as in <c>SPDX-2.3</c>.
    /// </summary>
    private const string SpdxPrefix = "SPDX-";

    /// <summary>
    ///     Gets the formats and versions that have an embedded schema, in order: <c>CycloneDX 1.4</c>,
    ///     <c>CycloneDX 1.5</c>, <c>CycloneDX 1.6</c>, <c>CycloneDX 1.7</c>, <c>SPDX 2.2</c> and <c>SPDX 2.3</c>.
    /// </summary>
    public static IReadOnlyList<string> SchemaVersions => SchemaValidator.Versions;

    /// <summary>
    ///     Validates an SBOM file.
    /// </summary>
    /// <param name="path">The path of a CycloneDX or SPDX JSON file.</param>
    /// <returns>The result; <see cref="SbomValidationResult.IsValid"/> is false when the document does not conform.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist (an empty path or a folder counts as not existing).</exception>
    /// <exception cref="SchemaValidationException">Thrown with SBM8004 when an embedded schema is missing, and SBM9001 on an internal error.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the file may not be read.</exception>
    public static SbomValidationResult Validate(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"SBOM file '{path}' was not found", path);
        }

        return ValidateContent(ReadFile(path), path);
    }

    /// <summary>
    ///     Validates an SBOM from a stream.
    /// </summary>
    /// <remarks>
    ///     The stream is read from its current position to its end, at most 16 MiB, and is not closed.
    /// </remarks>
    /// <param name="stream">The readable stream.</param>
    /// <returns>The result; <see cref="SbomValidationResult.IsValid"/> is false when the document does not conform.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="SchemaValidationException">Thrown with SBM8004 when an embedded schema is missing, and SBM9001 on an internal error.</exception>
    public static SbomValidationResult Validate(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return ValidateContent(ReadBounded(stream), null);
    }

    /// <summary>
    ///     Reads an SBOM file, at most 16 MiB, so that a caller can read every input once, before any result is reported,
    ///     and validate (and load) from the same bytes.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The content, or null when the file holds more than the limit (it is then SBM8002 in <see cref="ValidateContent"/>).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be read (<see cref="FileNotFoundException"/> when it is gone).</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the file may not be read.</exception>
    public static byte[]? ReadFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        using var stream = File.OpenRead(path);
        return ReadBounded(stream);
    }

    /// <summary>
    ///     Reads a stream to its end, at most <see cref="MaxBytes"/>.
    /// </summary>
    /// <remarks>
    ///     The limit is enforced on the bytes that the opened stream delivers (one byte more than the limit is read) and
    ///     never on a size that was looked at before the file was opened, which a concurrent writer could change.
    /// </remarks>
    /// <param name="stream">The open stream.</param>
    /// <returns>The content, or null when the stream holds more than the limit.</returns>
    private static byte[]? ReadBounded(Stream stream)
    {
        using var buffer = new MemoryStream();
        var block = new byte[81920];
        int read;
        while ((read = stream.Read(block, 0, (int)Math.Min(block.Length, MaxBytes + 1 - buffer.Length))) > 0)
        {
            buffer.Write(block, 0, read);
            if (buffer.Length > MaxBytes)
            {
                return null;
            }
        }

        return buffer.ToArray();
    }

    /// <summary>
    ///     Validates the content of a document.
    /// </summary>
    /// <param name="content">The content, or null when it is larger than the limit.</param>
    /// <param name="location">The file path for the findings, or null for a stream.</param>
    /// <returns>The result.</returns>
    /// <exception cref="SchemaValidationException">Thrown with SBM8004 or SBM9001.</exception>
    public static SbomValidationResult ValidateContent(byte[]? content, string? location)
    {
        if (content == null)
        {
            var size = "it is larger than " + (MaxBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) + " MiB";
            return Invalid(null, null, [new ValidationFinding("SBM8002", SchemaValidationException.Describe("SBM8002", size), location)]);
        }

        SbomFormat? family = null;
        string? version = null;
        try
        {
            var json = DecodeUtf8(content);
            var refusal = Detect(json, location, out var detectedFamily, out var detectedVersion);
            if (refusal != null)
            {
                return Invalid(null, null, [refusal]);
            }

            family = detectedFamily;
            version = detectedVersion;
            var violations = SchemaValidator.Validate(detectedFamily, detectedVersion, json);
            var findings = violations
                .Take(MaxReportedViolations)
                .Select(v => new ValidationFinding("SBM8001", SchemaValidationException.Describe("SBM8001", Describe(v)), null))
                .ToList();
            return new SbomValidationResult(family, version, findings, violations.Count);
        }
        catch (SchemaValidationException ex) when (ex.Code is "SBM8002" or "SBM8003")
        {
            // The content is not a document that the schemas cover; say so with the code of the failure
            return Invalid(family, version, [new ValidationFinding(ex.Code, ex.Message, null)]);
        }
        catch (Exception ex) when (ex is not SchemaValidationException)
        {
            // The base exception names the cause of a failure that a type initializer wraps, for example the assembly of
            // the schema engine that a bundled copy of the tool does not have (the MSBuild package leaves it out)
            throw new SchemaValidationException("SBM9001", ex.GetBaseException().Message, ex);
        }
    }

    /// <summary>
    ///     Decides whether the content is JSON, an SBOM and of a version that has a schema, and reads the format
    ///     family and the declared version.
    /// </summary>
    /// <remarks>
    ///     The rules are those of the detector of the core library (decision D24), which is internal: the text must
    ///     parse as JSON (SBM1002; a string that escapes a surrogate without its pair is refused as well, because no
    ///     SBOM reader can represent it), the root must be an object (SBM1003), and the object must have
    ///     <c>bomFormat</c> <c>CycloneDX</c> with a <c>specVersion</c>, <c>spdxVersion</c>, or be SPDX 3 JSON-LD
    ///     (<c>@context</c> or <c>@graph</c>), which has no schema here (SBM1004), like every version that is not in
    ///     <see cref="SchemaVersions"/>. Anything else is not an SBOM (SBM1003). The finding of SBM1004 carries the file
    ///     as its location and names the versions that are validated.
    /// </remarks>
    /// <param name="json">The JSON text.</param>
    /// <param name="location">The file path for the finding, or null for a stream.</param>
    /// <param name="family">The detected family when the content is accepted.</param>
    /// <param name="version">The detected version when the content is accepted.</param>
    /// <returns>The finding of the refusal, or null when the content is accepted.</returns>
    private static ValidationFinding? Detect(string json, string? location, out SbomFormat family, out string version)
    {
        family = SbomFormat.CycloneDx;
        version = string.Empty;

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            return Refusal("SBM1002", ex.Message, null);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Refusal("SBM1003", "the JSON root is not an object", null);
            }

            var unreadable = FindUnreadableString(json);
            if (unreadable != null)
            {
                return Refusal("SBM1002", unreadable, null);
            }

            string detected;
            if (StringProperty(root, "bomFormat") == "CycloneDX")
            {
                family = SbomFormat.CycloneDx;
                version = StringProperty(root, "specVersion") ?? "unknown";
                detected = "CycloneDX " + version;
            }
            else if (StringProperty(root, "spdxVersion") is { } spdxVersion)
            {
                family = SbomFormat.Spdx;
                version = spdxVersion.StartsWith(SpdxPrefix, StringComparison.Ordinal) ? spdxVersion[SpdxPrefix.Length..] : spdxVersion;
                detected = "SPDX " + version;
            }
            else if (root.TryGetProperty("@context", out var context) || root.TryGetProperty("@graph", out _))
            {
                return Unsupported("SPDX " + Spdx3Version(context), location);
            }
            else
            {
                return Refusal("SBM1003", "it has neither bomFormat nor spdxVersion", null);
            }

            return SchemaVersions.Contains(detected, StringComparer.Ordinal) ? null : Unsupported(detected, location);
        }
    }

    /// <summary>
    ///     Finds a string or a name that escapes a surrogate without its pair, which JSON allows but no SBOM format does
    ///     and the readers cannot represent.
    /// </summary>
    /// <param name="json">The JSON text, already parsed successfully.</param>
    /// <returns>The message of the problem, or null when every escaped string decodes to text.</returns>
    private static string? FindUnreadableString(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        while (reader.Read())
        {
            if (reader.TokenType is JsonTokenType.String or JsonTokenType.PropertyName && reader.ValueIsEscaped)
            {
                try
                {
                    _ = reader.GetString();
                }
                catch (InvalidOperationException ex)
                {
                    // The only failure of GetString on a string token: an escape that is not valid UTF-16
                    return ex.Message;
                }
            }
        }

        return null;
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
    ///     Creates the finding of a content that is not a document that the schemas cover.
    /// </summary>
    /// <param name="code">The code (SBM1002 or SBM1003).</param>
    /// <param name="detail">The detail after the title of the code.</param>
    /// <param name="location">The file path, or null.</param>
    /// <returns>The finding.</returns>
    private static ValidationFinding Refusal(string code, string detail, string? location) =>
        new(code, SchemaValidationException.Describe(code, detail), location);

    /// <summary>
    ///     Creates the finding of an SBOM of a format or version that has no schema, which names the versions that are
    ///     validated.
    /// </summary>
    /// <param name="detected">The detected format and version, for example <c>CycloneDX 1.3</c>.</param>
    /// <param name="location">The file path, or null.</param>
    /// <returns>The SBM1004 finding.</returns>
    private static ValidationFinding Unsupported(string detected, string? location) =>
        Refusal("SBM1004", detected + "; the schemas are embedded for " + string.Join(", ", SchemaVersions), location);

    /// <summary>
    ///     Decodes the content as UTF-8 text, without a leading byte order mark (which a JSON parser refuses).
    /// </summary>
    /// <param name="content">The content.</param>
    /// <returns>The text; an invalid byte sequence becomes a replacement character and the parser decides what follows.</returns>
    private static string DecodeUtf8(byte[] content) =>
        new UTF8Encoding(false).GetString(content.AsSpan(content.AsSpan().StartsWith<byte>([0xEF, 0xBB, 0xBF]) ? 3 : 0));

    /// <summary>
    ///     Gets a string property of an object.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null when absent or not a string.</returns>
    private static string? StringProperty(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>
    ///     Creates the result of a document that cannot be validated.
    /// </summary>
    /// <param name="format">The detected format, or null.</param>
    /// <param name="version">The detected version, or null.</param>
    /// <param name="findings">The findings.</param>
    /// <returns>The result.</returns>
    private static SbomValidationResult Invalid(SbomFormat? format, string? version, IReadOnlyList<ValidationFinding> findings) =>
        new(format, version, findings, 0);

    /// <summary>
    ///     Describes a schema violation for the message of SBM8001.
    /// </summary>
    /// <param name="violation">The violation.</param>
    /// <returns>The location, the kind and the line.</returns>
    private static string Describe(SchemaViolation violation) =>
        violation.Line > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}: {1} (line {2})", violation.Path, violation.Kind, violation.Line)
            : violation.Path + ": " + violation.Kind;
}
