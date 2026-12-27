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
    ///     Gets the licenses that are not on the SPDX License List, by <c>LicenseRef-</c> id, and the texts of listed
    ///     licenses that a decoration took from files of the package, by SPDX identifier (decision D77).
    /// </summary>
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
