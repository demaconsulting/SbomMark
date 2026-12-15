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

using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Reporting;

/// <summary>
///     The questions that the reports ask of the dependency graph of a model: which components are direct, which
///     ship, which are first-party and which are redistributed (decisions D6, D23 and D25).
/// </summary>
/// <remarks>
///     Derived from the relationships of the model, so it also works for SBOMs from other tools. Immutable after
///     construction; the model is only read.
/// </remarks>
internal sealed class ReportGraph
{
    /// <summary>
    ///     The components that are redistributed: contained by another component, the origin of a derived-from edge, or
    ///     containing files, or compiled in.
    /// </summary>
    private readonly HashSet<string> _redistributed = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     The keys of the direct dependencies of the subject.
    /// </summary>
    private readonly HashSet<string> _direct = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     The scopes of the edges that reach each component.
    /// </summary>
    private readonly Dictionary<string, List<DependencyScope?>> _incoming = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     The name of the SBOM author organization, or null.
    /// </summary>
    private readonly string? _authorOrganization;

    /// <summary>
    ///     The key of the subject, or null.
    /// </summary>
    private readonly string? _subjectKey;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ReportGraph"/> class.
    /// </summary>
    /// <param name="model">The model.</param>
    public ReportGraph(SbomModel model)
    {
        _subjectKey = model.Subject?.Key;
        _authorOrganization = model.Creation.Organizations.FirstOrDefault()?.Name;
        Components = model.Components.Values.Where(c => c.Key != _subjectKey).ToList();

        var components = model.Components;
        foreach (var relationship in model.Relationships.Where(r => components.ContainsKey(r.To)))
        {
            if (!_incoming.TryGetValue(relationship.To, out var scopes))
            {
                scopes = [];
                _incoming[relationship.To] = scopes;
            }

            // A contains edge ships its target, and so does a derived-from edge: the adapted data ships as the origin
            // of its derivative and keeps its own attribution (decision D59)
            var ships = relationship.Kind is RelationshipKind.Contains or RelationshipKind.DerivedFrom;
            scopes.Add(ships ? DependencyScope.Runtime : relationship.Scope);
            if (ships)
            {
                _redistributed.Add(relationship.To);
            }
        }

        foreach (var relationship in model.Relationships.Where(r =>
                     r.Kind == RelationshipKind.Contains && model.Files.ContainsKey(r.To) && components.ContainsKey(r.From)))
        {
            _redistributed.Add(relationship.From);
        }

        foreach (var component in Components.Where(c => c.Properties.TryGetValue(GenerationProperties.Linkage, out var linkage) &&
                                                         linkage == GenerationProperties.EmbeddedSource))
        {
            _redistributed.Add(component.Key);
        }

        // The subject itself contains files, which does not make it a redistributed component
        if (_subjectKey != null)
        {
            _redistributed.Remove(_subjectKey);
        }

        ComputeDirect(model);
    }

    /// <summary>
    ///     Gets the components other than the subject.
    /// </summary>
    public IReadOnlyList<Component> Components { get; }

    /// <summary>
    ///     Checks whether a component is a direct dependency of the subject.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>True when the subject depends on or contains it, directly or through first-party components.</returns>
    public bool IsDirect(Component component) => _direct.Contains(component.Key);

    /// <summary>
    ///     Checks whether a component is build-only: every edge that reaches it is a build or development edge.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>True when the component does not ship.</returns>
    public bool IsBuildOnly(Component component) =>
        _incoming.TryGetValue(component.Key, out var scopes) &&
        scopes.Count > 0 &&
        scopes.All(s => s is DependencyScope.Build or DependencyScope.Development);

    /// <summary>
    ///     Checks whether a component is first-party: built from source in this build, concluded as first-party, or
    ///     supplied by the SBOM author organization (decision D23).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>True for a first-party component.</returns>
    public bool IsFirstParty(Component component) =>
        (component.Properties.TryGetValue(GenerationProperties.Provenance, out var provenance) &&
         provenance == GenerationProperties.BuiltFromSource) ||
        component.ConcludedProvenance == LicenseProvenance.FirstParty ||
        (_authorOrganization != null && component.Supplier != null &&
         string.Equals(component.Supplier.Name, _authorOrganization, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Checks whether the package redistributes a component: it contains the component, or the component
    ///     contains files of the payload, or the component is compiled in.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>True for a redistributed component.</returns>
    public bool IsRedistributed(Component component) => _redistributed.Contains(component.Key);

    /// <summary>
    ///     Computes the direct dependencies: the targets of the subject's edges, looking through first-party
    ///     components, whose own dependencies were chosen by the same people. Without a subject every component is
    ///     direct.
    /// </summary>
    /// <param name="model">The model.</param>
    private void ComputeDirect(SbomModel model)
    {
        if (_subjectKey == null)
        {
            foreach (var component in Components)
            {
                _direct.Add(component.Key);
            }

            return;
        }

        var queue = new Queue<string>(new[] { _subjectKey });
        var visited = new HashSet<string>(StringComparer.Ordinal) { _subjectKey };
        while (queue.Count > 0)
        {
            var from = queue.Dequeue();
            foreach (var target in model.Relationships.Where(r => r.From == from && model.Components.ContainsKey(r.To))
                         .Select(r => r.To))
            {
                _direct.Add(target);
                if (visited.Add(target) && IsFirstParty(model.Components[target]))
                {
                    queue.Enqueue(target);
                }
            }
        }
    }
}
