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
///     The root of the internal neutral SBOM model.
/// </summary>
/// <remarks>
///     <para>
///         Both formats are read into this model and written from it, so the two output files of one document carry
///         the same content and no format is converted into the other. The model is mutable while it is built,
///         and <see cref="ModelOrdering.Canonicalize"/> puts it in canonical order before identity derivation and
///         writing.
///     </para>
///     <para>
///         Not thread-safe. The model references no third-party library (an architecture rule).
///     </para>
/// </remarks>
internal sealed class SbomModel
{
    /// <summary>
    ///     Gets or sets the origin state (decision D21).
    /// </summary>
    public ModelOrigin Origin { get; set; } = ModelOrigin.Generated;

    /// <summary>
    ///     Gets or sets whether a loaded model is the SBOM that a package embeds, read from that package (decision
    ///     D48): the subject cannot carry the hash of the package that holds the document.
    /// </summary>
    public bool EmbeddedInPackage { get; set; }

    /// <summary>
    ///     Gets or sets the source format of a loaded model, or null for a generated model.
    /// </summary>
    public FormatId? SourceFormat { get; set; }

    /// <summary>
    ///     Gets or sets the source identity of a loaded model, or null for a generated model.
    /// </summary>
    public SourceIdentity? SourceIdentity { get; set; }

    /// <summary>
    ///     Gets or sets the artifact type of a generated model, which is part of its identity (decision D8).
    /// </summary>
    public ArtifactType? ArtifactType { get; set; }

    /// <summary>
    ///     Gets or sets the base address of the SPDX document namespace of a generated model, or the base under which a
    ///     revision of a loaded model is written (the extraction sets it, decision D72); null for the default.
    /// </summary>
    public string? NamespaceBase { get; set; }

    /// <summary>
    ///     Gets or sets whether a generated model uses random identifiers instead of the derived ones (decision D8).
    /// </summary>
    public bool RandomIdentity { get; set; }

    /// <summary>
    ///     Gets or sets the document name, or null to use the subject name and version.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the creation timestamp (UTC, whole seconds), or null when unknown.
    /// </summary>
    public DateTimeOffset? Timestamp { get; set; }

    /// <summary>
    ///     Gets the creation information.
    /// </summary>
    public CreationInfo Creation { get; } = new();

    /// <summary>
    ///     Gets the keys of the elements that the document describes; the subject comes first.
    /// </summary>
    public List<string> DescribedKeys { get; } = [];

    /// <summary>
    ///     Gets the components, by key in ordinal order.
    /// </summary>
    public SortedDictionary<string, Component> Components { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets the files, by key in ordinal order.
    /// </summary>
    public SortedDictionary<string, FileEntry> Files { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets the contains and depends-on relationships.
    /// </summary>
    public List<Relationship> Relationships { get; } = [];

    /// <summary>
    ///     Gets the licenses that are not on the SPDX License List, by <c>LicenseRef-</c> id, and the texts that a
    ///     decoration took from files of the package for components with a listed SPDX license (decisions D77 and D84).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         An entry has one of three shapes. A <c>LicenseRef-</c> id is a license that the expressions of the model
    ///         name. An id that is built by <see cref="LicenseTextEntryId"/> (<c>LicenseRef-sbommark-text-</c>, the listed
    ///         identifier and 12 hexadecimal digits of the hash of the text) is the text of a listed license that
    ///         belongs to the components whose <see cref="LicenseTextProperty"/> names the entry, and to no other
    ///         component with the same identifier (<see cref="SetLicenseText"/>, <see cref="GetLicenseText"/>).
    ///     </para>
    ///     <para>
    ///         An entry whose key is a listed SPDX identifier (<c>MIT</c>) is a text for the whole identifier, the shape
    ///         that SbomMark 0.4.0 wrote to SPDX. It cannot say which component the text belongs to, so no component
    ///         is given it: the notices print it once under its identifier as not attributed to a component.
    ///     </para>
    /// </remarks>
    public SortedDictionary<string, ExtractedLicense> ExtractedLicenses { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets the counts of source data that the model cannot represent, by category.
    /// </summary>
    /// <remarks>
    ///     The counting side of the extension bag (decision D21): readers count unmapped data per category, and the
    ///     writers report each non-empty category on a save in the other format family. In the same family only the
    ///     categories in <see cref="UnrestoredCategories"/> are reported, because the extension bags restore the rest.
    /// </remarks>
    public SortedDictionary<string, int> UnmappedCounts { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets or sets the document-level data of a loaded source that the model has no field for, or null (decision
    ///     D21).
    /// </summary>
    public ExtensionBag? Extensions { get; set; }

    /// <summary>
    ///     Gets the categories of <see cref="UnmappedCounts"/> whose data is kept nowhere, so that a save in the same
    ///     format family reports them too, while it reports no category whose data the extension bags restore.
    /// </summary>
    public SortedSet<string> UnrestoredCategories { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets or sets the revision digest of the model as it was loaded, or null for a generated model. A model is
    ///     modified when its current digest differs (decision D21).
    /// </summary>
    public string? LoadDigest { get; set; }

    /// <summary>
    ///     Gets the subject: the first described element when it is a component, or null.
    /// </summary>
    public Component? Subject =>
        DescribedKeys.Count > 0 && Components.TryGetValue(DescribedKeys[0], out var subject) ? subject : null;

    /// <summary>
    ///     Adds one or more occurrences of unmapped source data to a category.
    /// </summary>
    /// <param name="category">The category name, for example <c>services</c>.</param>
    /// <param name="count">The number of occurrences to add; values of zero or less are ignored.</param>
    public void CountUnmapped(string category, int count = 1)
    {
        if (count <= 0)
        {
            return;
        }

        UnmappedCounts[category] = UnmappedCounts.TryGetValue(category, out var existing) ? existing + count : count;
    }

    /// <summary>
    ///     Checks whether a key names a component or a file.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>True when the model holds an element with the key.</returns>
    public bool ContainsElement(string key) => Components.ContainsKey(key) || Files.ContainsKey(key);

    /// <summary>
    ///     The component property that names the extracted-licensing entry that is the license text of the component
    ///     (decision D84). SPDX carries it as a package comment line, CycloneDX carries the text itself on the license.
    /// </summary>
    public const string LicenseTextProperty = "sbommark:licenseText";

    /// <summary>
    ///     The start of the id of an entry that holds a license text: the text of a listed license of one or more
    ///     components (<see cref="LicenseTextEntryId"/>), and, followed by the bare identifier, the entry that SbomMark
    ///     0.4.0 wrote for a whole identifier.
    /// </summary>
    public const string LicenseTextEntryPrefix = "LicenseRef-sbommark-text-";

    /// <summary>
    ///     Creates the id of the entry that holds a license text of a listed license.
    /// </summary>
    /// <remarks>
    ///     The id is <c>LicenseRef-sbommark-text-{identifier}-{first 12 hex of the SHA-256 of the text}</c>, the
    ///     convention that the license files of packages use (<see cref="ContentHashes.TextDigest"/>): equal texts of
    ///     one identifier share an entry, different texts get different entries, and the identifier can be read back
    ///     from the id, so the model stores it nowhere else.
    /// </remarks>
    /// <param name="listedId">The listed SPDX identifier: one identifier of the SPDX License List, in any case; the entry
    /// id has its canonical spelling.</param>
    /// <param name="text">The text, as the model holds it.</param>
    /// <returns>The entry id.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="listedId"/> is not one listed identifier: an
    /// unknown identifier, a <c>LicenseRef-</c>, an or-later form or an expression.</exception>
    public static string LicenseTextEntryId(string listedId, string text)
    {
        ArgumentNullException.ThrowIfNull(listedId);
        ArgumentNullException.ThrowIfNull(text);
        if (!TryCanonicalListedId(listedId, out var canonical))
        {
            throw new ArgumentException("The identifier is not a single listed SPDX license identifier.", nameof(listedId));
        }

        return LicenseTextEntryPrefix + canonical + "-" + ContentHashes.TextDigest(text);
    }

    /// <summary>
    ///     Reads the listed identifier out of the id of an entry that holds the text of a listed license.
    /// </summary>
    /// <remarks>
    ///     Only the form of <see cref="LicenseTextEntryId"/> matches: the prefix, a single listed identifier, a hyphen
    ///     and 12 lowercase hexadecimal digits. The bare form of SbomMark 0.4.0 (<c>LicenseRef-sbommark-text-MIT</c>)
    ///     does not, and neither does any other id. The digits are not checked against a text here.
    /// </remarks>
    /// <param name="entryId">The entry id.</param>
    /// <param name="listedId">Receives the identifier, or an empty string.</param>
    /// <returns>True when the id has the form.</returns>
    public static bool TryGetListedTextId(string entryId, out string listedId)
    {
        listedId = string.Empty;
        if (!entryId.StartsWith(LicenseTextEntryPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        // The last 13 characters are a hyphen and the digits; the identifier is what lies between the prefix and them
        var rest = entryId[LicenseTextEntryPrefix.Length..];
        var dash = rest.Length - ContentHashes.TextDigestLength - 1;
        if (dash < 1 || rest[dash] != '-' ||
            !rest[(dash + 1)..].All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f')) ||
            !TryCanonicalListedId(rest[..dash], out var canonical) ||
            !string.Equals(canonical, rest[..dash], StringComparison.Ordinal))
        {
            return false;
        }

        listedId = rest[..dash];
        return true;
    }

    /// <summary>
    ///     Gives a component the text of its listed license (decision D84).
    /// </summary>
    /// <remarks>
    ///     A text belongs to the component that names it, not to every component with the same identifier, because the
    ///     text of MIT and BSD licenses carries the copyright line of one author. The entry is created when the model
    ///     has none for this identifier and text, and shared when it has, so components with an identical text share it.
    ///     A text that the component had before is released (<see cref="ReleaseLicenseText"/>).
    /// </remarks>
    /// <param name="component">The component; it need not be in <see cref="Components"/> yet.</param>
    /// <param name="listedId">The listed identifier that the text is the text of.</param>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="listedId"/> is not one listed identifier
    /// (<see cref="LicenseTextEntryId"/>); nothing is stored then.</exception>
    public void SetLicenseText(Component component, string listedId, string text)
    {
        ArgumentNullException.ThrowIfNull(component);
        var entryId = LicenseTextEntryId(listedId, text);
        if (!ExtractedLicenses.ContainsKey(entryId))
        {
            ExtractedLicenses[entryId] = new ExtractedLicense { Id = entryId, Text = text };
        }

        var previous = component.Properties.GetValueOrDefault(LicenseTextProperty);
        component.Properties[LicenseTextProperty] = entryId;
        if (previous != null && !string.Equals(previous, entryId, StringComparison.Ordinal))
        {
            RemoveUnreferencedEntry(previous);
        }
    }

    /// <summary>
    ///     Gets the text that a component has for a listed license identifier.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Only the entry that the component names counts, and only while it is the component's own: the hash in its
    ///         id must be the hash of its text (a foreign entry of the same shape stays foreign, as it does for the SPDX
    ///         reader), and the declared or the concluded license of the component must be the single listed identifier
    ///         (an override that replaced the license ended the text, though the property may still name it; a compound
    ///         expression carries no text, because CycloneDX cannot attach one to it). Every output asks this, so they
    ///         agree.
    ///     </para>
    ///     <para>
    ///         The text of the old shape, an entry under the bare identifier, is never returned: it does not say whose
    ///         it is.
    ///     </para>
    /// </remarks>
    /// <param name="component">The component.</param>
    /// <param name="listedId">The listed identifier; its case is canonicalized.</param>
    /// <returns>The text, or null when the component has none for this identifier.</returns>
    public string? GetLicenseText(Component component, string listedId)
    {
        ArgumentNullException.ThrowIfNull(component);
        return TryCanonicalListedId(listedId, out var canonical) &&
               component.Properties.TryGetValue(LicenseTextProperty, out var entryId) &&
               TryGetListedTextId(entryId, out var id) &&
               string.Equals(id, canonical, StringComparison.Ordinal) &&
               ExtractedLicenses.TryGetValue(entryId, out var entry) &&
               !string.IsNullOrWhiteSpace(entry.Text) &&
               string.Equals(entryId, LicenseTextEntryId(id, entry.Text), StringComparison.Ordinal) &&
               (IsSingleListedLicense(component.DeclaredLicense, id) || IsSingleListedLicense(component.ConcludedLicense, id))
            ? entry.Text
            : null;
    }

    /// <summary>
    ///     Gets the id of the entry that holds the text that a component has for its license, or null when it has none
    ///     (<see cref="GetLicenseText"/> decides).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The entry id, or null.</returns>
    public string? GetLicenseTextEntryId(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return component.Properties.TryGetValue(LicenseTextProperty, out var entryId) &&
               TryGetListedTextId(entryId, out var id) &&
               GetLicenseText(component, id) != null
            ? entryId
            : null;
    }

    /// <summary>
    ///     Drops the text of a component that its license no longer applies to: the property, and the entry unless
    ///     another component uses it.
    /// </summary>
    /// <remarks>
    ///     An override that replaces the license of a component makes the text it had for the old identifier stale. The
    ///     outputs never write a stale text (<see cref="GetLicenseText"/>); this keeps the model itself free of it.
    /// </remarks>
    /// <param name="component">The component, which is in <see cref="Components"/>.</param>
    public void DropStaleLicenseText(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (component.Properties.TryGetValue(LicenseTextProperty, out var entryId) && GetLicenseTextEntryId(component) == null)
        {
            component.Properties.Remove(LicenseTextProperty);
            RemoveUnreferencedEntry(entryId);
        }
    }

    /// <summary>
    ///     Checks whether a license value is exactly one listed SPDX identifier.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="listedId">The canonical identifier.</param>
    /// <returns>True when the value is that identifier alone.</returns>
    private static bool IsSingleListedLicense(LicenseValue value, string listedId) =>
        value.Expression is { IsSingleListedId: true } expression &&
        string.Equals(expression.ToString(), listedId, StringComparison.Ordinal);

    /// <summary>
    ///     Validates a single listed SPDX license identifier and gives its canonical spelling.
    /// </summary>
    /// <param name="listedId">The identifier as written.</param>
    /// <param name="canonical">Receives the canonical spelling, or an empty string.</param>
    /// <returns>True when the text is one identifier of the SPDX License List, and nothing else.</returns>
    private static bool TryCanonicalListedId(string listedId, out string canonical)
    {
        canonical = string.Empty;
        if (listedId.Length == 0 || !listedId.All(IsIdentifierCharacter) ||
            !LicenseExpression.TryParse(listedId, out var expression, out _) ||
            !expression!.IsSingleListedId)
        {
            return false;
        }

        canonical = expression.ToString();
        return true;
    }

    /// <summary>
    ///     Removes the entry of the text of a component that the model no longer holds, unless another component uses it.
    /// </summary>
    /// <remarks>
    ///     A decoration that is applied again replaces its components; this keeps the document from holding the old
    ///     text that no component has any more.
    /// </remarks>
    /// <param name="component">The component that was replaced or removed; it is no longer in <see cref="Components"/>.</param>
    public void ReleaseLicenseText(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (component.Properties.TryGetValue(LicenseTextProperty, out var entryId))
        {
            RemoveUnreferencedEntry(entryId);
        }
    }

    /// <summary>
    ///     Removes an entry of a license text when no component of the model names it.
    /// </summary>
    /// <param name="entryId">The entry id.</param>
    private void RemoveUnreferencedEntry(string entryId)
    {
        if (TryGetListedTextId(entryId, out _) &&
            !Components.Values.Any(c => c.Properties.TryGetValue(LicenseTextProperty, out var used) && string.Equals(used, entryId, StringComparison.Ordinal)))
        {
            ExtractedLicenses.Remove(entryId);
        }
    }

    /// <summary>
    ///     Checks whether a character may be in a listed SPDX license identifier.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for an ASCII letter or digit, a dot or a hyphen.</returns>
    private static bool IsIdentifierCharacter(char c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '-';

    /// <summary>
    ///     Checks the model invariants of the Model design.
    /// </summary>
    /// <remarks>
    ///     The writers rely on a valid model; the readers enforce the invariants while they build a model, so this
    ///     method is a check for callers that build models directly. It has no side effects.
    /// </remarks>
    /// <returns>One message per violated invariant; empty when the model is valid.</returns>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();

        // Keys are unique across components and files, and every reference resolves
        problems.AddRange(Files.Keys.Where(Components.ContainsKey)
            .Select(key => $"The key '{key}' names both a component and a file."));
        problems.AddRange(DescribedKeys.Where(key => !ContainsElement(key))
            .Select(key => $"The described key '{key}' does not resolve."));
        foreach (var relationship in Relationships)
        {
            if (!ContainsElement(relationship.From) || !ContainsElement(relationship.To))
            {
                problems.Add($"The relationship '{relationship.From}' to '{relationship.To}' does not resolve.");
            }
            else if (relationship.Kind != RelationshipKind.Contains &&
                     (Files.ContainsKey(relationship.From) || Files.ContainsKey(relationship.To)))
            {
                problems.Add($"The {KindText(relationship.Kind)} relationship '{relationship.From}' to '{relationship.To}' touches a file.");
            }
            else if (relationship.Kind == RelationshipKind.Contains && Files.ContainsKey(relationship.From))
            {
                problems.Add($"The contains relationship '{relationship.From}' to '{relationship.To}' starts at a file.");
            }
        }

        // A concluded license expression needs a recorded basis (decision D23)
        problems.AddRange(Components.Values
            .Where(component => component.ConcludedLicense.IsExpression && component.ConcludedProvenance == null)
            .Select(component => $"The component '{component.Key}' has a concluded license without a provenance."));
        return problems;
    }

    /// <summary>
    ///     Gets the text of a relationship kind for messages.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns><c>depends-on</c>, <c>derived-from</c> or <c>contains</c>.</returns>
    private static string KindText(RelationshipKind kind) => kind switch
    {
        RelationshipKind.DependsOn => "depends-on",
        RelationshipKind.DerivedFrom => "derived-from",
        _ => "contains",
    };
}
