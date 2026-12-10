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


namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     Puts a model into canonical form: trimmed values, unique NuGet components, canonical purls and a canonical
///     order.
/// </summary>
/// <remarks>
///     <para>
///         Byte-identical output on every operating system needs an order that depends neither on the input order nor
///         on the machine culture, so every comparison is ordinal. The method runs before identity derivation and
///         writing; it is idempotent, so running it twice changes nothing.
///     </para>
///     <para>
///         Stateless and thread-safe; it mutates only the model passed in.
///     </para>
/// </remarks>
internal static class ModelOrdering
{
    /// <summary>
    ///     Gets the ordinal comparer of relationships: (From, Kind, Scope, To, Comment, SourceType).
    /// </summary>
    public static IComparer<Relationship> RelationshipComparer { get; } = Comparer<Relationship>.Create((a, b) =>
    {
        var result = string.CompareOrdinal(a.From, b.From);
        if (result == 0)
        {
            result = a.Kind.CompareTo(b.Kind);
        }

        if (result == 0)
        {
            result = Nullable.Compare(a.Scope, b.Scope);
        }

        if (result == 0)
        {
            result = string.CompareOrdinal(a.To, b.To);
        }

        if (result == 0)
        {
            result = string.CompareOrdinal(a.Comment, b.Comment);
        }

        // The source type is part of the record's identity, so it must take part in the order too
        return result == 0 ? string.CompareOrdinal(a.SourceType, b.SourceType) : result;
    });

    /// <summary>
    ///     Canonicalizes a model in place.
    /// </summary>
    /// <param name="model">The model. Must not be null.</param>
    public static void Canonicalize(SbomModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        // Normalize the values first, so the identity checks below compare clean data
        TrimDocument(model);
        foreach (var component in model.Components.Values)
        {
            TrimComponent(component);
        }

        foreach (var file in model.Files.Values)
        {
            file.Copyright = Clean(file.Copyright);
        }

        // Collapse NuGet case variants into one component and redirect their references (decision D27)
        Deduplicate(model);

        // Order the relationships and remove exact duplicates (same edge and comment)
        var ordered = model.Relationships.Distinct().OrderBy(r => r, RelationshipComparer).ToList();
        model.Relationships.Clear();
        model.Relationships.AddRange(ordered);

        // Keep the subject first and drop repeated described keys
        var described = model.DescribedKeys.Distinct(StringComparer.Ordinal).ToList();
        model.DescribedKeys.Clear();
        model.DescribedKeys.AddRange(described);
    }

    /// <summary>
    ///     Merges components whose NuGet purls differ only in letter case.
    /// </summary>
    /// <remarks>
    ///     Within a group of variants the component with the ordinal-smallest key survives, and every relationship
    ///     and described key that names another variant is redirected to it.
    /// </remarks>
    /// <param name="model">The model.</param>
    internal static void Deduplicate(SbomModel model)
    {
        // Group the components by the identity key of their NuGet purl
        var groups = model.Components.Values
            .Select(c => (Component: c, Purl: PackageUrl.TryParse(c.Purl, out var purl) ? purl : null))
            .Where(x => x.Purl != null && string.Equals(x.Purl.Type, "nuget", StringComparison.Ordinal))
            .GroupBy(x => x.Purl!.Key, StringComparer.Ordinal)
            .Where(g => g.Count() > 1);

        var redirects = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var keys = group.Select(x => x.Component.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
            foreach (var duplicate in keys.Skip(1))
            {
                redirects[duplicate] = keys[0];
                model.Components.Remove(duplicate);
            }
        }

        if (redirects.Count == 0)
        {
            return;
        }

        // Redirect the references; edges that become self-references are dropped
        string Map(string key) => redirects.TryGetValue(key, out var target) ? target : key;
        var relationships = model.Relationships
            .Select(r => r with { From = Map(r.From), To = Map(r.To) })
            .Where(r => !string.Equals(r.From, r.To, StringComparison.Ordinal))
            .ToList();
        model.Relationships.Clear();
        model.Relationships.AddRange(relationships);

        var described = model.DescribedKeys.Select(Map).ToList();
        model.DescribedKeys.Clear();
        model.DescribedKeys.AddRange(described);
    }

    /// <summary>
    ///     Trims the document-level values and orders the creators by name.
    /// </summary>
    /// <remarks>
    ///     The first organization is the SBOM creator (the CycloneDX metadata manufacturer, the BSI SBOM creator), a
    ///     designation and not an order, so it stays first and only the other organizations are ordered.
    /// </remarks>
    /// <param name="model">The model.</param>
    private static void TrimDocument(SbomModel model)
    {
        model.Name = Clean(model.Name);
        var creation = model.Creation;
        creation.Context = Clean(creation.Context);
        creation.Comment = Clean(creation.Comment);
        SortParties(creation.Organizations, keepFirst: true);
        SortParties(creation.Persons, keepFirst: false);

        // Tools by name, then version
        foreach (var tool in creation.Tools)
        {
            tool.Name = tool.Name.Trim();
            tool.Version = Clean(tool.Version);
            tool.Vendor = Clean(tool.Vendor);
        }

        var tools = creation.Tools
            .Where(t => t.Name.Length > 0)
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ThenBy(t => t.Version, StringComparer.Ordinal)
            .ToList();
        creation.Tools.Clear();
        creation.Tools.AddRange(tools);
    }

    /// <summary>
    ///     Trims the values of a component, removes empty properties and canonicalizes its purl.
    /// </summary>
    /// <param name="component">The component.</param>
    private static void TrimComponent(Component component)
    {
        component.Name = component.Name.Trim();
        component.Group = Clean(component.Group);
        component.Version = Clean(component.Version);
        component.Cpe = Clean(component.Cpe);
        component.SourceRepository = Clean(component.SourceRepository);
        component.Homepage = Clean(component.Homepage);
        component.Description = Clean(component.Description);
        component.Copyright = Clean(component.Copyright);
        component.NoticeText = Clean(component.NoticeText);
        component.FileName = Clean(component.FileName);
        component.Supplier = CleanParty(component.Supplier);
        component.Manufacturer = CleanParty(component.Manufacturer);
        if (component.Distribution != null)
        {
            component.Distribution.Url = Clean(component.Distribution.Url);
        }

        // Canonicalize a valid purl (decision D27); an invalid purl is kept as written by its source
        component.Purl = Clean(component.Purl);
        if (PackageUrl.TryParse(component.Purl, out var purl))
        {
            component.Purl = purl!.ToString();
        }

        // Originators keep their order (the first is the primary one) but lose empty entries
        var originators = component.Originators.Select(CleanParty).Where(p => p != null).Select(p => p!).ToList();
        component.Originators.Clear();
        component.Originators.AddRange(originators);

        foreach (var key in component.Properties.Where(p => string.IsNullOrWhiteSpace(p.Value)).Select(p => p.Key).ToList())
        {
            component.Properties.Remove(key);
        }
    }

    /// <summary>
    ///     Trims the parties of a list, removes unnamed ones and orders the rest by name.
    /// </summary>
    /// <param name="parties">The list, changed in place.</param>
    /// <param name="keepFirst">
    ///     True to keep the first named party in front (a designated primary party) and order only the others.
    /// </param>
    private static void SortParties(List<Party> parties, bool keepFirst)
    {
        // Clean the parties and drop the unnamed ones, keeping the input order for now
        var cleaned = parties
            .Select(CleanParty)
            .Where(p => p != null)
            .Select(p => p!)
            .ToList();

        // Order the parties after the kept primary by name, then email
        var skip = keepFirst ? 1 : 0;
        var ordered = cleaned
            .Take(skip)
            .Concat(cleaned
                .Skip(skip)
                .OrderBy(p => p.Name, StringComparer.Ordinal)
                .ThenBy(p => p.Email, StringComparer.Ordinal))
            .ToList();
        parties.Clear();
        parties.AddRange(ordered);
    }

    /// <summary>
    ///     Trims the values of a party.
    /// </summary>
    /// <param name="party">The party, or null.</param>
    /// <returns>The party, or null when it is null or has no name.</returns>
    private static Party? CleanParty(Party? party)
    {
        if (party == null)
        {
            return null;
        }

        party.Name = party.Name.Trim();
        party.Email = Clean(party.Email);
        party.Url = Clean(party.Url);
        return party.Name.Length == 0 ? null : party;
    }

    /// <summary>
    ///     Trims a value and turns an empty value into null.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The trimmed value, or null when it is null or blank.</returns>
    internal static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
