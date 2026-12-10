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

namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     A parsed package URL (purl) with per-type canonicalization (decision D27).
/// </summary>
/// <remarks>
///     <para>
///         The parser follows the purl specification: <c>pkg:type/namespace/name@version?qualifiers#subpath</c>,
///         with percent-decoding of each part. <see cref="ToString"/> renders the canonical form: the type in
///         lowercase, the namespace and name of <c>github</c> and <c>bitbucket</c> purls in lowercase, the name of
///         <c>pypi</c> purls normalized, qualifier keys in lowercase and sorted, and every part percent-encoded the
///         same way. NuGet ids keep their case in the purl, because NuGet displays them, but <see cref="Key"/>
///         lowercases them so that case variants of one package collapse to one component.
///     </para>
///     <para>
///         Instances are immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class PackageUrl
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PackageUrl"/> class with canonicalized parts.
    /// </summary>
    /// <param name="type">The lowercase type.</param>
    /// <param name="namespaceSegments">The decoded namespace segments.</param>
    /// <param name="name">The decoded name.</param>
    /// <param name="version">The decoded version, or null.</param>
    /// <param name="qualifiers">The decoded qualifiers with lowercase keys.</param>
    /// <param name="subpath">The decoded subpath segments.</param>
    private PackageUrl(
        string type,
        IReadOnlyList<string> namespaceSegments,
        string name,
        string? version,
        SortedDictionary<string, string> qualifiers,
        IReadOnlyList<string> subpath)
    {
        Type = type;
        Namespace = namespaceSegments;
        Name = name;
        Version = version;
        Qualifiers = qualifiers;
        Subpath = subpath;
    }

    /// <summary>
    ///     Gets the lowercase package type, for example <c>nuget</c>.
    /// </summary>
    public string Type { get; }

    /// <summary>
    ///     Gets the decoded namespace segments (empty when there is no namespace).
    /// </summary>
    public IReadOnlyList<string> Namespace { get; }

    /// <summary>
    ///     Gets the decoded package name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the decoded version, or null.
    /// </summary>
    public string? Version { get; }

    /// <summary>
    ///     Gets the decoded qualifiers, keyed by lowercase name in ordinal order.
    /// </summary>
    public IReadOnlyDictionary<string, string> Qualifiers { get; }

    /// <summary>
    ///     Gets the decoded subpath segments (empty when there is no subpath).
    /// </summary>
    public IReadOnlyList<string> Subpath { get; }

    /// <summary>
    ///     Gets the identity key of the package: the canonical purl, with a NuGet name and version in lowercase.
    /// </summary>
    /// <remarks>
    ///     NuGet ids and release labels compare case-insensitively, and NuGet versions compare by their normalized form
    ///     (leading zeros removed, a zero fourth part and the build metadata dropped, at least three parts), so the key
    ///     collapses these variants.
    /// </remarks>
    public string Key => string.Equals(Type, "nuget", StringComparison.Ordinal)
        ? Render(Namespace, Name.ToLowerInvariant(), NormalizeNuGetVersion(Version))
        : ToString();

    /// <summary>
    ///     Normalizes a NuGet version the way NuGet does for identity comparison, in lowercase.
    /// </summary>
    /// <param name="version">The version text, or null.</param>
    /// <returns>The normalized lowercase version; text that is not a NuGet version is only lowercased.</returns>
    private static string? NormalizeNuGetVersion(string? version)
    {
        if (version == null)
        {
            return null;
        }

        var text = version.Trim().ToLowerInvariant();

        // Build metadata does not take part in NuGet version identity
        var plus = text.IndexOf('+');
        var withoutMetadata = plus >= 0 ? text.Substring(0, plus) : text;
        var dash = withoutMetadata.IndexOf('-');
        var numbers = dash >= 0 ? withoutMetadata.Substring(0, dash) : withoutMetadata;
        var release = dash >= 0 ? withoutMetadata.Substring(dash) : string.Empty;

        var parts = numbers.Split('.');
        if (parts.Length is < 1 or > 4 ||
            parts.Any(p => p.Length == 0 || p.Any(c => c is < '0' or > '9')))
        {
            return text;
        }

        // Remove leading zeros and pad to three parts; a fourth part is kept only when it is not zero
        var normalized = parts.Select(p => p.TrimStart('0')).Select(p => p.Length == 0 ? "0" : p).ToList();
        while (normalized.Count < 3)
        {
            normalized.Add("0");
        }

        if (normalized.Count == 4 && normalized[3] == "0")
        {
            normalized.RemoveAt(3);
        }

        return string.Join(".", normalized) + release;
    }

    /// <summary>
    ///     Parses and canonicalizes a package URL.
    /// </summary>
    /// <param name="text">The purl text.</param>
    /// <returns>The parsed purl.</returns>
    /// <exception cref="FormatException">Thrown when the text is not a valid purl.</exception>
    public static PackageUrl Parse(string text) =>
        TryParse(text, out var purl) ? purl! : throw new FormatException($"'{text}' is not a valid package URL.");

    /// <summary>
    ///     Tries to parse and canonicalize a package URL.
    /// </summary>
    /// <param name="text">The purl text; null fails.</param>
    /// <param name="purl">The parsed purl when successful; otherwise null.</param>
    /// <returns>True when the text is a valid purl.</returns>
    public static bool TryParse(string? text, out PackageUrl? purl)
    {
        purl = null;
        var remainder = text?.Trim() ?? string.Empty;

        // Split off the subpath and the qualifiers from the right, as the specification prescribes
        var subpath = SplitRight(ref remainder, '#')
            ?.Split('/').Where(s => s.Length > 0 && s != "." && s != "..").Select(Decode).ToList() ?? [];
        var qualifierText = SplitRight(ref remainder, '?');

        // The scheme is "pkg" in any case; slashes after the scheme are ignored
        var colon = remainder.IndexOf(':');
        if (colon < 0 || !string.Equals(remainder.Substring(0, colon), "pkg", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        remainder = remainder.Substring(colon + 1).TrimStart('/');

        // The type runs to the first slash and must be a valid type name
        var slash = remainder.IndexOf('/');
        if (slash <= 0)
        {
            return false;
        }

        var type = remainder.Substring(0, slash).ToLowerInvariant();
        if (!IsValidType(type))
        {
            return false;
        }

        remainder = remainder.Substring(slash + 1).TrimEnd('/');

        // The version follows the last '@'; the name is the last segment; the rest is the namespace
        var version = SplitRight(ref remainder, '@');
        var segments = remainder.Split('/').Where(s => s.Length > 0).Select(Decode).ToList();
        if (segments.Count == 0 || (version != null && version.Length == 0))
        {
            return false;
        }

        var name = segments[segments.Count - 1];
        var namespaceSegments = segments.Take(segments.Count - 1).ToList();
        if (!TryParseQualifiers(qualifierText, out var qualifiers))
        {
            return false;
        }

        // Apply the per-type canonicalization rules
        CanonicalizeForType(type, namespaceSegments, ref name);
        purl = new PackageUrl(
            type,
            namespaceSegments,
            name,
            version == null ? null : Decode(version),
            qualifiers,
            subpath);
        return true;
    }

    /// <summary>
    ///     Gets the canonical purl text.
    /// </summary>
    /// <returns>The canonical purl.</returns>
    public override string ToString() => Render(Namespace, Name, Version);

    /// <summary>
    ///     Renders the purl with the given namespace, name and version and this purl's other parts.
    /// </summary>
    /// <param name="namespaceSegments">The namespace segments.</param>
    /// <param name="name">The name.</param>
    /// <param name="version">The version, or null.</param>
    /// <returns>The purl text.</returns>
    private string Render(IReadOnlyList<string> namespaceSegments, string name, string? version)
    {
        var text = new StringBuilder("pkg:").Append(Type).Append('/');
        foreach (var segment in namespaceSegments)
        {
            text.Append(Encode(segment)).Append('/');
        }

        text.Append(Encode(name));
        if (version != null)
        {
            text.Append('@').Append(Encode(version));
        }

        if (Qualifiers.Count > 0)
        {
            text.Append('?').Append(string.Join("&", Qualifiers.Select(q => q.Key + "=" + Encode(q.Value))));
        }

        if (Subpath.Count > 0)
        {
            text.Append('#').Append(string.Join("/", Subpath.Select(Encode)));
        }

        return text.ToString();
    }

    /// <summary>
    ///     Applies the canonicalization rules of a purl type.
    /// </summary>
    /// <param name="type">The lowercase type.</param>
    /// <param name="namespaceSegments">The namespace segments, changed in place.</param>
    /// <param name="name">The name, changed in place.</param>
    private static void CanonicalizeForType(string type, List<string> namespaceSegments, ref string name)
    {
        switch (type)
        {
            case "github":
            case "bitbucket":
                // Repository hosts are case-insensitive: namespace and name are lowercase
                for (var i = 0; i < namespaceSegments.Count; i++)
                {
                    namespaceSegments[i] = namespaceSegments[i].ToLowerInvariant();
                }

                name = name.ToLowerInvariant();
                break;
            case "pypi":
                // PyPI names are lowercase with '-' instead of '_'
                name = name.ToLowerInvariant().Replace('_', '-');
                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Parses the qualifier text into decoded pairs with lowercase keys.
    /// </summary>
    /// <param name="text">The qualifier text, or null.</param>
    /// <param name="qualifiers">The qualifiers; empty values are dropped as the specification prescribes.</param>
    /// <returns>False when a key is invalid or repeated.</returns>
    private static bool TryParseQualifiers(string? text, out SortedDictionary<string, string> qualifiers)
    {
        qualifiers = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (text is null || text.Length == 0)
        {
            return true;
        }

        foreach (var pair in text.Split('&').Where(p => p.Length > 0))
        {
            var equals = pair.IndexOf('=');
            if (equals <= 0)
            {
                return false;
            }

            var key = pair.Substring(0, equals).ToLowerInvariant();
            var value = Decode(pair.Substring(equals + 1));
            if (!key.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '-' or '_') ||
                qualifiers.ContainsKey(key))
            {
                return false;
            }

            if (value.Length > 0)
            {
                qualifiers[key] = value;
            }
        }

        return true;
    }

    /// <summary>
    ///     Removes the text after the last occurrence of a separator.
    /// </summary>
    /// <param name="text">The text, shortened in place.</param>
    /// <param name="separator">The separator.</param>
    /// <returns>The text after the separator, or null when the separator is absent.</returns>
    private static string? SplitRight(ref string text, char separator)
    {
        var index = text.LastIndexOf(separator);
        if (index < 0)
        {
            return null;
        }

        var tail = text.Substring(index + 1);
        text = text.Substring(0, index);
        return tail;
    }

    /// <summary>
    ///     Checks a purl type: ASCII letters, digits, '.', '+' and '-', not starting with a digit.
    /// </summary>
    /// <param name="type">The lowercase type.</param>
    /// <returns>True when valid.</returns>
    private static bool IsValidType(string type) =>
        type.Length > 0 && !char.IsDigit(type[0]) &&
        type.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '+' or '-');

    /// <summary>
    ///     Percent-decodes one part.
    /// </summary>
    /// <param name="part">The encoded part.</param>
    /// <returns>The decoded part; malformed escapes are kept literally.</returns>
    private static string Decode(string part) => Uri.UnescapeDataString(part);

    /// <summary>
    ///     Percent-encodes one part, keeping unreserved characters and ':' as the specification allows.
    /// </summary>
    /// <param name="part">The decoded part.</param>
    /// <returns>The encoded part with uppercase hexadecimal escapes.</returns>
    private static string Encode(string part)
    {
        var text = new StringBuilder();
        foreach (var b in Encoding.UTF8.GetBytes(part))
        {
            var c = (char)b;
            if (c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '-' or '_' or '~' or ':')
            {
                text.Append(c);
            }
            else
            {
                text.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        return text.ToString();
    }
}
