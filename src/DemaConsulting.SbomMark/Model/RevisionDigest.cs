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

namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     Computes the revision digest of a model: the SHA-256 of the canonical JSON of its content (decision D21).
/// </summary>
/// <remarks>
///     <para>
///         The digest changes whenever any content changes, including the extension data that the model does not
///         interpret, and it does not change when only the identity changes. It therefore decides whether a loaded
///         document was modified (<see cref="SbomModel.LoadDigest"/>) and, with the source namespace, derives the SPDX
///         namespace of a revision (see <see cref="SbomIdentity"/>).
///     </para>
///     <para>
///         The canonical projection lists every neutral field of the model and the members of the extension bags;
///         it leaves out the identity fields (the origin, the source format and identity, the generated identity
///         inputs) and the diagnostic counters. The projection is serialized as RFC 8785 (JCS) JSON: members sorted by
///         their UTF-16 code units, no insignificant whitespace, minimal string escapes, and numbers as the ECMAScript
///         <c>Number</c> serialization of the double they denote. Members without a value and empty
///         collections are left out. The model must be canonical (see <see cref="ModelOrdering"/>). Stateless and
///         thread-safe.
///     </para>
/// </remarks>
internal static class RevisionDigest
{
    /// <summary>
    ///     The name of the member that holds the extension data of the model and of its elements in the projection.
    /// </summary>
    private const string ExtensionsMember = "extensions";

    /// <summary>
    ///     Computes the revision digest of a canonical model.
    /// </summary>
    /// <param name="model">The model. Must not be null.</param>
    /// <returns>The lowercase hexadecimal SHA-256 of the canonical JSON.</returns>
    public static string Compute(SbomModel model)
    {
        var bytes = Encoding.UTF8.GetBytes(CanonicalJson(model));
        return ContentHashes.ToHex(CryptographicOperations.HashData(HashAlgorithmName.SHA256, bytes));
    }

    /// <summary>
    ///     Creates the canonical JSON (RFC 8785) of the projection of a model.
    /// </summary>
    /// <param name="model">The model. Must not be null.</param>
    /// <returns>The JSON text.</returns>
    public static string CanonicalJson(SbomModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var builder = new StringBuilder();
        WriteValue(builder, Project(model));
        return builder.ToString();
    }

    /// <summary>
    ///     Writes JSON text in its canonical form (RFC 8785).
    /// </summary>
    /// <param name="json">The JSON text. Must be valid JSON.</param>
    /// <returns>The canonical text.</returns>
    /// <exception cref="JsonException">Thrown when the text is not valid JSON.</exception>
    public static string Canonicalize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var builder = new StringBuilder();
        WriteValue(builder, FromElement(document.RootElement));
        return builder.ToString();
    }

    /// <summary>
    ///     Formats a JSON number as RFC 8785 prescribes: the ECMAScript <c>Number</c> serialization of the IEEE 754
    ///     double that the text denotes.
    /// </summary>
    /// <remarks>
    ///     The digits are the shortest that read back as the same double, and the layout is that of ECMAScript
    ///     (<c>Number::toString</c>): positional notation for exponents from -6 to 20, exponential notation otherwise.
    ///     A text that is not a finite double (beyond the range of a double) is laid out from its decimal digits, so
    ///     the result stays deterministic.
    /// </remarks>
    /// <param name="text">The number as JSON writes it.</param>
    /// <returns>The canonical number text.</returns>
    internal static string FormatNumber(string text)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            !double.IsInfinity(value) && !double.IsNaN(value))
        {
            return value.Equals(0d) ? "0" : FormatDouble(value);
        }

        return FormatDecimalText(text);
    }

    /// <summary>
    ///     Formats a finite, non-zero double with the shortest digits that read back as the same double.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The canonical number text.</returns>
    private static string FormatDouble(double value)
    {
        // The smallest precision whose correctly rounded digits read back as the same double
        var candidate = string.Empty;
        for (var precision = 1; precision <= 17; precision++)
        {
            candidate = value.ToString("E" + (precision - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            // A candidate beyond the range of a double does not parse on .NET Framework and is not the value
            if (double.TryParse(candidate, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) &&
                BitConverter.DoubleToInt64Bits(parsed) == BitConverter.DoubleToInt64Bits(value))
            {
                break;
            }
        }

        // "-d.dddE+xxx": the digits without the sign and point, and the decimal exponent n of 0.DIGITS x 10^n
        var negative = candidate.StartsWith('-');
        var e = candidate.IndexOf('E');
        var digits = candidate.Substring(negative ? 1 : 0, e - (negative ? 1 : 0)).Replace(".", string.Empty).TrimEnd('0');
        var n = int.Parse(candidate.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) + 1;
        return Layout(digits, n, negative);
    }

    /// <summary>
    ///     Formats a number that a double cannot hold from its decimal digits and exponent.
    /// </summary>
    /// <param name="text">The number as JSON writes it.</param>
    /// <returns>The canonical number text.</returns>
    private static string FormatDecimalText(string text)
    {
        var negative = text.StartsWith('-');
        var body = negative ? text.Substring(1) : text;
        var exponent = 0;
        var e = body.IndexOfAny(['e', 'E']);
        if (e >= 0)
        {
            exponent = int.Parse(body.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            body = body.Substring(0, e);
        }

        // The value is 0.DIGITS x 10^n, with the leading and trailing zeros removed
        var dot = body.IndexOf('.');
        var integer = dot < 0 ? body : body.Substring(0, dot);
        var digits = integer + (dot < 0 ? string.Empty : body.Substring(dot + 1));
        var n = integer.Length + exponent;
        var trimmed = digits.TrimStart('0');
        n -= digits.Length - trimmed.Length;
        return Layout(trimmed.TrimEnd('0'), n, negative);
    }

    /// <summary>
    ///     Lays out the digits of the value 0.DIGITS x 10^n as ECMAScript <c>Number::toString</c> does.
    /// </summary>
    /// <param name="digits">The significant digits, without leading or trailing zeros; empty for zero.</param>
    /// <param name="n">The decimal exponent of 0.DIGITS x 10^n.</param>
    /// <param name="negative">True for a negative number.</param>
    /// <returns>The number text.</returns>
    private static string Layout(string digits, int n, bool negative)
    {
        if (digits.Length == 0)
        {
            return "0";
        }

        var k = digits.Length;
        string result;
        if (k <= n && n <= 21)
        {
            result = digits + new string('0', n - k);
        }
        else if (0 < n && n <= 21)
        {
            result = string.Concat(digits.AsSpan(0, n), ".", digits.AsSpan(n));
        }
        else if (-6 < n && n <= 0)
        {
            result = "0." + new string('0', -n) + digits;
        }
        else
        {
            var power = n - 1;
            var sign = power < 0 ? "-" : "+";
            var mantissa = k == 1 ? digits : string.Concat(digits.AsSpan(0, 1), ".", digits.AsSpan(1));
            result = mantissa + "e" + sign + Math.Abs(power).ToString(CultureInfo.InvariantCulture);
        }

        return negative ? "-" + result : result;
    }
    /// <summary>
    ///     Builds the canonical projection of a model.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The projection tree.</returns>
    private static SortedDictionary<string, object?> Project(SbomModel model)
    {
        var creation = model.Creation;
        var root = Obj();
        Put(root, "name", model.Name);
        Put(root, "timestamp", model.Timestamp?.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture));
        Put(root, "creation", Obj(
            ("organizations", List(creation.Organizations.Select(ProjectParty))),
            ("persons", List(creation.Persons.Select(ProjectParty))),
            ("tools", List(creation.Tools.Select(t => Obj(("name", t.Name), ("version", t.Version), ("vendor", t.Vendor))))),
            ("lifecycle", creation.Lifecycle?.ToString()),
            ("context", creation.Context),
            ("comment", creation.Comment)));
        Put(root, "described", List(model.DescribedKeys));
        Put(root, "components", Map(model.Components.Select(c => Entry(c.Key, ProjectComponent(c.Value)))));
        Put(root, "files", Map(model.Files.Select(f => Entry(f.Key, ProjectFile(f.Value)))));
        Put(root, "relationships", List(model.Relationships.Select(r => Obj(
            ("from", r.From),
            ("kind", r.Kind.ToString()),
            ("scope", r.Scope?.ToString()),
            ("to", r.To),
            ("comment", r.Comment),
            ("sourceType", r.SourceType)))));
        Put(root, "extractedLicenses", Map(model.ExtractedLicenses.Select(l => Entry(l.Key, Obj(
            ("name", l.Value.Name),
            ("text", l.Value.Text),
            ("seeAlso", List(l.Value.SeeAlso)),
            (ExtensionsMember, ProjectBag(l.Value.Extensions)))))));
        Put(root, ExtensionsMember, ProjectBag(model.Extensions));
        return root;
    }

    /// <summary>
    ///     Projects a component.
    /// </summary>
    /// <param name="c">The component.</param>
    /// <returns>The projection.</returns>
    private static SortedDictionary<string, object?> ProjectComponent(Component c) => Obj(
        ("kind", c.Kind.ToString()),
        ("group", c.Group),
        ("name", c.Name),
        ("version", c.Version),
        ("supplier", c.Supplier == null ? null : ProjectParty(c.Supplier)),
        ("manufacturer", c.Manufacturer == null ? null : ProjectParty(c.Manufacturer)),
        ("originators", List(c.Originators.Select(ProjectParty))),
        ("purl", c.Purl),
        ("cpe", c.Cpe),
        ("hashes", ProjectHashes(c.Hashes)),
        ("distribution", c.Distribution == null
            ? null
            : Obj(("url", c.Distribution.Url), ("hashes", ProjectHashes(c.Distribution.Hashes)))),
        ("sourceRepository", c.SourceRepository),
        ("homepage", c.Homepage),
        ("description", c.Description),
        ("copyright", c.Copyright),
        ("noticeText", c.NoticeText),
        ("fileName", c.FileName),
        ("classification", ProjectClassification(c.Classification)),
        ("declaredLicense", c.DeclaredLicense.ToString()),
        ("concludedLicense", c.ConcludedLicense.ToString()),
        ("concludedProvenance", c.ConcludedProvenance?.ToString()),
        ("dependencyCompleteness", c.DependencyCompleteness.ToString()),
        ("contentCompleteness", c.ContentCompleteness.ToString()),
        ("properties", Map(c.Properties.Select(p => Entry(p.Key, p.Value)))),
        (ExtensionsMember, ProjectBag(c.Extensions)));

    /// <summary>
    ///     Projects a file.
    /// </summary>
    /// <param name="f">The file.</param>
    /// <returns>The projection.</returns>
    private static SortedDictionary<string, object?> ProjectFile(FileEntry f) => Obj(
        ("path", f.Path),
        ("hashes", ProjectHashes(f.Hashes)),
        ("kinds", List(f.Kinds.Select(k => k.ToString()))),
        ("classification", ProjectClassification(f.Classification)),
        ("concludedLicense", f.ConcludedLicense.ToString()),
        ("copyright", f.Copyright),
        (ExtensionsMember, ProjectBag(f.Extensions)));

    /// <summary>
    ///     Projects a party.
    /// </summary>
    /// <param name="p">The party.</param>
    /// <returns>The projection.</returns>
    private static SortedDictionary<string, object?> ProjectParty(Party p) => Obj(
        ("kind", p.Kind.ToString()),
        ("name", p.Name),
        ("email", p.Email),
        ("url", p.Url),
        ("source", p.Source.ToString()));

    /// <summary>
    ///     Projects a BSI classification.
    /// </summary>
    /// <param name="b">The classification.</param>
    /// <returns>The projection.</returns>
    private static SortedDictionary<string, object?> ProjectClassification(BsiClass b) =>
        Obj(("executable", b.Executable), ("archive", b.Archive), ("structured", b.Structured));

    /// <summary>
    ///     Projects content hashes by algorithm.
    /// </summary>
    /// <param name="hashes">The hashes.</param>
    /// <returns>The projection.</returns>
    private static SortedDictionary<string, object?>? ProjectHashes(ContentHashes hashes) =>
        Map(hashes.Select(h => Entry(h.Key.ToString(), h.Value)));

    /// <summary>
    ///     Projects an extension bag: its members parsed from their JSON text.
    /// </summary>
    /// <param name="bag">The bag, or null.</param>
    /// <returns>The projection, or null when there is no member.</returns>
    private static SortedDictionary<string, object?>? ProjectBag(ExtensionBag? bag) =>
        bag == null || bag.IsEmpty
            ? null
            : Map(bag.Members.Select(m =>
            {
                using var document = JsonDocument.Parse(m.Value);
                return (m.Key, FromElement(document.RootElement));
            }));

    /// <summary>
    ///     Converts a parsed JSON value to a projection tree; a number becomes a <see cref="Number"/>.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The tree.</returns>
    private static object? FromElement(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => Map(element.EnumerateObject().Select(p => (p.Name, FromElement(p.Value)))),
        JsonValueKind.Array => element.EnumerateArray().Select(FromElement).ToList(),
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => new Number(element.GetRawText()),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    /// <summary>
    ///     Creates an object node from pairs; a null value and an empty collection leave the member out.
    /// </summary>
    /// <param name="pairs">The member names and values.</param>
    /// <returns>The object node.</returns>
    private static SortedDictionary<string, object?> Obj(params (string Name, object? Value)[] pairs)
    {
        var node = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (name, value) in pairs)
        {
            Put(node, name, value);
        }

        return node;
    }

    /// <summary>
    ///     Creates one member of a map, typed as an object value so that the pairs of a map share one type.
    /// </summary>
    /// <param name="name">The member name.</param>
    /// <param name="value">The member value.</param>
    /// <returns>The pair.</returns>
    private static (string Name, object? Value) Entry(string name, object? value) => (name, value);

    /// <summary>
    ///     Creates an object node from a sequence of pairs; an empty node is returned as null.
    /// </summary>
    /// <param name="pairs">The pairs.</param>
    /// <returns>The node, or null when it has no member.</returns>
    private static SortedDictionary<string, object?>? Map(IEnumerable<(string Name, object? Value)> pairs)
    {
        var node = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (name, value) in pairs)
        {
            node[name] = value;
        }

        return node.Count == 0 ? null : node;
    }

    /// <summary>
    ///     Creates an array node; an empty array is returned as null.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The node, or null when it has no item.</returns>
    private static List<object?>? List(IEnumerable<object?> items)
    {
        var list = items.ToList();
        return list.Count == 0 ? null : list;
    }

    /// <summary>
    ///     Creates an array node of strings.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The node, or null when it has no item.</returns>
    private static List<object?>? List(IEnumerable<string> items) => List(items.Cast<object?>());

    /// <summary>
    ///     Adds a member unless its value is null or an empty collection.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="name">The member name.</param>
    /// <param name="value">The value.</param>
    private static void Put(SortedDictionary<string, object?> node, string name, object? value)
    {
        if (value is null or SortedDictionary<string, object?> { Count: 0 })
        {
            return;
        }

        node[name] = value;
    }

    /// <summary>
    ///     Writes a tree value as canonical JSON.
    /// </summary>
    /// <param name="builder">The output.</param>
    /// <param name="value">The value: an object node, a list, a string, a boolean or a number.</param>
    private static void WriteValue(StringBuilder builder, object? value)
    {
        switch (value)
        {
            case null:
                builder.Append("null");
                break;
            case string text:
                WriteString(builder, text);
                break;
            case bool flag:
                builder.Append(flag ? "true" : "false");
                break;
            case Number number:
                builder.Append(FormatNumber(number.Text));
                break;
            case SortedDictionary<string, object?> node:
                builder.Append('{');
                var first = true;
                foreach (var member in node)
                {
                    if (!first)
                    {
                        builder.Append(',');
                    }

                    first = false;
                    WriteString(builder, member.Key);
                    builder.Append(':');
                    WriteValue(builder, member.Value);
                }

                builder.Append('}');
                break;
            case List<object?> list:
                builder.Append('[');
                for (var i = 0; i < list.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(',');
                    }

                    WriteValue(builder, list[i]);
                }

                builder.Append(']');
                break;
            default:
                throw new InvalidOperationException("The projection holds a value of an unsupported type.");
        }
    }

    /// <summary>
    ///     Writes a string with the minimal escapes of RFC 8785: quotation mark, reverse solidus and control
    ///     characters.
    /// </summary>
    /// <param name="builder">The output.</param>
    /// <param name="text">The text.</param>
    private static void WriteString(StringBuilder builder, string text)
    {
        builder.Append('"');
        foreach (var c in text)
        {
            switch (c)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\f':
                    builder.Append("\\f");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                default:
                    if (c < 0x20)
                    {
                        builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        builder.Append('"');
    }

    /// <summary>
    ///     A JSON number kept as its decimal text.
    /// </summary>
    /// <param name="Text">The text as the source wrote it.</param>
    private sealed record Number(string Text);
}
