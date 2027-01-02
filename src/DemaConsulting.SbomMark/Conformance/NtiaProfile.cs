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


using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Conformance;

/// <summary>
///     The NTIA 2021 minimum elements profile (<c>ntia-2021</c>): SBOM codes SBM7001 to SBM7008.
/// </summary>
/// <remarks>
///     <para>
///         The rules follow "The Minimum Elements For a Software Bill of Materials" (NTIA, July 2021): the seven data
///         fields (supplier name, component name, version, other unique identifiers, dependency relationship, author
///         of SBOM data, timestamp) and the known unknowns of the dependency relationship. Files carry the version
///         and supplier of their container, so only components are examined.
///     </para>
///     <para>
///         Interpretations (the model keeps an absent completeness statement and an <c>unknown</c> one as the same
///         state): the dependency-relationship rule (SBM7005) flags a component that no relationship includes, except
///         the subject; the known-unknowns rule (SBM7008) flags a component that lists no dependency and does not
///         state that its dependencies are complete (known empty) or incomplete. The component rules examine the
///         components that ship only: a component outside the scope of delivery (the delivered roots reach it, but by
///         no runtime or contains path, for example a build tool and what only that tool depends on) is skipped by the
///         rule engine, because the minimum elements describe the software that is delivered and the maker of a build
///         tool that an SBOM of another tool lists is not known (decisions D48 and D54; the strict option of the
///         engine examines it as well). Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class NtiaProfile
{
    /// <summary>
    ///     Gets the rules of the profile, in code order.
    /// </summary>
    public static IReadOnlyList<ConformanceRule> Rules { get; } =
    [
        ConformanceRule.ForComponents(
            "SBM7001",
            "NTIA 2021, Data Fields: Supplier Name",
            (_, component) => component.Supplier == null || RuleText.IsBlank(component.Supplier.Name)),
        ConformanceRule.ForComponents(
            "SBM7002",
            "NTIA 2021, Data Fields: Component Name",
            (_, component) => RuleText.IsBlank(component.Name)),
        ConformanceRule.ForComponents(
            "SBM7003",
            "NTIA 2021, Data Fields: Version of the Component",
            (_, component) => RuleText.IsBlank(component.Version)),
        ConformanceRule.ForComponents(
            "SBM7004",
            "NTIA 2021, Data Fields: Other Unique Identifiers",
            (_, component) => RuleText.IsBlank(component.Purl) && RuleText.IsBlank(component.Cpe)),
        ConformanceRule.ForComponents(
            "SBM7005",
            "NTIA 2021, Data Fields: Dependency Relationship",
            (model, component) => !ReferenceEquals(component, model.Subject) && !IsIncluded(model, component)),
        ConformanceRule.ForDocument(
            "SBM7006",
            "NTIA 2021, Data Fields: Author of SBOM Data",
            model => model.Creation.Organizations.Count == 0 && model.Creation.Persons.Count == 0 ? string.Empty : null),
        ConformanceRule.ForDocument(
            "SBM7007",
            "NTIA 2021, Data Fields: Timestamp",
            model => model.Timestamp == null ? string.Empty : null),
        ConformanceRule.ForComponents(
            "SBM7008",
            "NTIA 2021, Data Fields: Dependency Relationship (known unknowns)",
            (model, component) => component.DependencyCompleteness == Completeness.Unknown &&
                                  !model.Relationships.Any(r => r.From == component.Key && StatesDependency(model, r))),
    ];

    /// <summary>
    ///     Checks whether a relationship states a dependency of its source: a depends-on relationship, or a contains
    ///     relationship to a component (a file is no dependency).
    /// </summary>
    /// <remarks>
    ///     CycloneDX has no containment between the components of a document (it lists what a component contains in
    ///     <c>dependsOn</c>), so a loaded CycloneDX file holds a depends-on relationship where the same SBOM in SPDX
    ///     holds <c>CONTAINS</c>. Both state what the component includes, so both count (GitHub issue #97).
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="relationship">The relationship.</param>
    /// <returns>True when the relationship states a dependency of its source.</returns>
    private static bool StatesDependency(SbomModel model, Relationship relationship) =>
        relationship.Kind == RelationshipKind.DependsOn ||
        (relationship.Kind == RelationshipKind.Contains && model.Components.ContainsKey(relationship.To));

    /// <summary>
    ///     Checks whether any relationship includes a component, as a dependency or as contained content.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>True when a relationship from another element reaches the component.</returns>
    private static bool IsIncluded(SbomModel model, Component component) =>
        model.Relationships.Any(r => r.To == component.Key && r.From != component.Key);
}

/// <summary>
///     Text helpers shared by the rules.
/// </summary>
internal static class RuleText
{
    /// <summary>
    ///     Checks whether a text is null, empty or white space.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True when the text has no content.</returns>
    public static bool IsBlank(string? text) => string.IsNullOrWhiteSpace(text);

    /// <summary>
    ///     Checks whether a party has an email address or a URL.
    /// </summary>
    /// <param name="party">The party, or null.</param>
    /// <returns>True when the party has a contact an SBOM consumer can use.</returns>
    public static bool HasContact(Party? party) =>
        party != null && (!IsBlank(party.Email) || !IsBlank(party.Url));

    /// <summary>
    ///     Gets the keys of the components that only the SBOM of a dependency package describes (decision D69): the
    ///     detector <c>embedded-sbom</c> is the only detector that produced them, and they name their source SBOM. A
    ///     component that another detector also produced (the restore graph, a nuspec, an input SBOM), or that has no
    ///     detector (a decoration, a loaded document that does not record one), has evidence of its own.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The keys; empty when no component is described by an upstream SBOM alone.</returns>
    public static IReadOnlySet<string> UpstreamOnly(SbomModel model) =>
        model.Components.Values
            .Where(component =>
                component.Properties.TryGetValue(Generation.GenerationProperties.Detector, out var detectors) &&
                detectors.Split(',').All(d => d == Generation.GenerationProperties.EmbeddedSbomDetector) &&
                component.Properties.ContainsKey(Generation.GenerationProperties.SourceSbom))
            .Select(component => component.Key)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the attribution of a component to its source SBOMs: the package URL of the dependency and the path of the
    ///     document, one entry for each source (<c>sbommark:sourceSbom</c>).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The entries, <c>purl path</c>, in order of the property.</returns>
    public static IEnumerable<string> UpstreamSources(Component component)
    {
        if (!component.Properties.TryGetValue(Generation.GenerationProperties.SourceSbom, out var entries))
        {
            yield break;
        }

        foreach (var fields in entries.Split(["; "], StringSplitOptions.RemoveEmptyEntries)
                     .Select(Generation.EmbeddedSbomMerger.ParseSourceEntry))
        {
            yield return fields.Length >= 3 ? fields[0] + " " + fields[2] : fields[0];
        }
    }

    /// <summary>
    ///     Gets the keys of the components that do not ship (decisions D48 and D54), computed in one pass. Skipping
    ///     requires positive evidence: a component does not ship when the delivered roots reach it through some
    ///     path, but through no runtime path. The roots are the described components (the subject first) and every
    ///     component that no relationship reaches (so that a flat document without relationships skips nothing).
    ///     A runtime path starts at a root and follows the depends-on relationships whose scope is runtime or
    ///     unscoped, and the contains relationships, from the dependent to the dependency and from the container to
    ///     the contained (the readers normalize the direction of every SPDX relationship type that way), through
    ///     components that ship only. Any path follows every relationship, whatever its kind or scope, from every
    ///     component that it reaches, including one that does not ship. A component that a build or development
    ///     relationship reaches, or that only a component that does not ship reaches (a runtime dependency of a build
    ///     tool, or what a build tool contains), is therefore not shipped; one that any runtime path reaches ships,
    ///     whatever other paths reach it. A component that no root reaches at all (for example a cycle that nothing
    ///     reaches) has no such evidence and is evaluated. Terminates on cycles.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The keys of the components that do not ship; empty when every component ships.</returns>
    public static IReadOnlySet<string> NotShipped(SbomModel model)
    {
        // Index every edge, and the edges that carry delivery, and note the components that any relationship reaches
        var allEdges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var runtimeEdges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var reachedByRelationship = new HashSet<string>(StringComparer.Ordinal);
        foreach (var relationship in model.Relationships.Where(r => r.From != r.To))
        {
            reachedByRelationship.Add(relationship.To);
            AddEdge(allEdges, relationship.From, relationship.To);
            if (relationship.Kind != RelationshipKind.DependsOn ||
                relationship.Scope is not (DependencyScope.Build or DependencyScope.Development))
            {
                AddEdge(runtimeEdges, relationship.From, relationship.To);
            }
        }

        // The roots: the described components and the components that nothing reaches
        var roots = model.Components.Keys.Where(key => !reachedByRelationship.Contains(key))
            .Concat(model.DescribedKeys.Where(model.Components.ContainsKey))
            .ToList();

        // A component ships when a runtime path reaches it; it is reached when any path does
        var shipped = Reach(roots, runtimeEdges);
        var reached = Reach(roots, allEdges);

        // Not shipped: reached through some path, but through no runtime path
        return new HashSet<string>(
            reached.Where(key => model.Components.ContainsKey(key) && !shipped.Contains(key)),
            StringComparer.Ordinal);
    }

    /// <summary>
    ///     Adds a directed edge to an adjacency index.
    /// </summary>
    /// <param name="edges">The adjacency index.</param>
    /// <param name="from">The key of the component the edge leaves.</param>
    /// <param name="to">The key of the component the edge reaches.</param>
    private static void AddEdge(Dictionary<string, List<string>> edges, string from, string to)
    {
        if (!edges.TryGetValue(from, out var targets))
        {
            edges[from] = targets = [];
        }

        targets.Add(to);
    }

    /// <summary>
    ///     Gets the keys reachable from the roots through the edges, the roots included.
    /// </summary>
    /// <param name="roots">The keys to start at.</param>
    /// <param name="edges">The adjacency index to follow.</param>
    /// <returns>The keys of the roots and of everything the edges reach from them.</returns>
    private static HashSet<string> Reach(IEnumerable<string> roots, Dictionary<string, List<string>> edges)
    {
        // Start at the roots
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>();
        foreach (var key in roots.Where(visited.Add))
        {
            pending.Push(key);
        }

        // Follow the edges; the visited set ends a cycle
        while (pending.Count > 0)
        {
            if (!edges.TryGetValue(pending.Pop(), out var targets))
            {
                continue;
            }

            foreach (var target in targets.Where(visited.Add))
            {
                pending.Push(target);
            }
        }

        return visited;
    }


    /// <summary>
    ///     Checks whether a component is content that was assembled into a file of another component and has no file of
    ///     its own (decision D59): a contains or derived-from edge reaches it from a component that carries a file or
    ///     is itself such content, and it has no file name, no hash and no contained file.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         BSI TR-03183-2 v2.1.0, 3.2.1: for components that comprise multiple components so that the original
    ///         components cannot be determined, the original components are listed, and information that is not
    ///         available because of the way a component is assembled has to be omitted even if it is a required data
    ///         field, for example the hash or the file name. An embedded resource and the data that it was adapted from
    ///         are such components. The evidence is structural and positive, as in decision D54: an edge from a
    ///         container that demonstrably has a file (a file name, a hash or contained files), and nothing that says
    ///         the component has a file of its own. A component that has a file name, a hash or contained files, or
    ///         that no such edge reaches, is not assembled content and is evaluated in full; so is a component whose
    ///         decoration states a <c>filename</c> or <c>hashes</c> (the strict path). The rules of the creator, the
    ///         licenses, the dependencies and the identifiers are not file-level and still apply.
    ///     </para>
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>True for content without a file of its own inside a component that has one.</returns>
    public static bool IsAssembledContent(SbomModel model, Component component) =>
        IsAssembledContentOnChain(model, component, new HashSet<string>(StringComparer.Ordinal));

    /// <summary>
    ///     Checks whether a component is assembled content, following the container chain without revisiting a
    ///     component.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <param name="visited">The keys on the chain so far, which ends a cycle.</param>
    /// <returns>True for assembled content.</returns>
    private static bool IsAssembledContentOnChain(SbomModel model, Component component, HashSet<string> visited)
    {
        if (HasOwnFile(model, component) || !visited.Add(component.Key))
        {
            return false;
        }

        return model.Relationships.Any(r =>
            r.To == component.Key &&
            r.Kind is RelationshipKind.Contains or RelationshipKind.DerivedFrom &&
            model.Components.TryGetValue(r.From, out var container) &&
            (HasOwnFile(model, container) || IsAssembledContentOnChain(model, container, visited)));
    }

    /// <summary>
    ///     Checks whether a component demonstrably has a file of its own: a file name, a hash of its deployable form or
    ///     a hash of itself, or contained files.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>True when any of these exists.</returns>
    private static bool HasOwnFile(SbomModel model, Component component) =>
        !IsBlank(component.FileName) ||
        component.Hashes.Count > 0 ||
        (component.Distribution?.Hashes.Count ?? 0) > 0 ||
        model.Relationships.Any(r => r.Kind == RelationshipKind.Contains && r.From == component.Key && model.Files.ContainsKey(r.To));

    /// <summary>
    ///     Checks whether a component is the subject of a document that cannot carry the hash of its own deployable
    ///     form: a generated document (the package does not exist yet) or an SBOM that is embedded in the package it
    ///     describes (a file cannot hold its own hash; <c>extract</c> writes sidecars that carry it).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>True for the subject of such a model.</returns>
    public static bool IsSubjectWithoutOwnHash(SbomModel model, Component component) =>
        ReferenceEquals(component, model.Subject) && (model.Origin == ModelOrigin.Generated || model.EmbeddedInPackage);
}
