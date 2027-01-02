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
///     One rule of a conformance profile: a diagnostic code, the clause of the specification behind it, and the
///     function that finds the elements that fail it.
/// </summary>
/// <remarks>
///     A rule examines a model and returns the names of the failing elements, so the engine can aggregate them into
///     one diagnostic per rule. A rule about the document as a whole (the SBOM creator, the timestamp, the format)
///     returns at most one entry, which is empty or a short detail. The code's severity and title come from the
///     diagnostic catalog. Instances are immutable and thread-safe.
/// </remarks>
internal sealed class ConformanceRule
{
    /// <summary>
    ///     The function that finds the failures.
    /// </summary>
    private readonly Func<SbomModel, IReadOnlySet<string>, IReadOnlyList<string>> _evaluate;

    /// <summary>
    ///     The predicate of a component-level rule, which <see cref="FailingComponents"/> applies; null for a rule about
    ///     the document as a whole.
    /// </summary>
    private readonly Func<SbomModel, Component, bool>? _fails;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ConformanceRule"/> class.
    /// </summary>
    /// <param name="code">The catalog code of the rule.</param>
    /// <param name="clause">The clause of the specification behind the rule.</param>
    /// <param name="documentLevel">Whether the rule is about the document as a whole.</param>
    /// <param name="evaluate">
    ///     The function that returns the names of the failing elements, given the model and the keys of the components
    ///     that it must not examine.
    /// </param>
    public ConformanceRule(
        string code,
        string clause,
        bool documentLevel,
        Func<SbomModel, IReadOnlySet<string>, IReadOnlyList<string>> evaluate)
    {
        Code = code;
        Clause = clause;
        DocumentLevel = documentLevel;
        _evaluate = evaluate;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ConformanceRule"/> class for a rule over the components.
    /// </summary>
    /// <param name="code">The catalog code of the rule.</param>
    /// <param name="clause">The clause of the specification behind the rule.</param>
    /// <param name="fails">The predicate that is true for a failing component; it also receives the model.</param>
    private ConformanceRule(string code, string clause, Func<SbomModel, Component, bool> fails)
    {
        Code = code;
        Clause = clause;
        DocumentLevel = false;
        _fails = fails;
        _evaluate = (model, skipKeys) => FailingComponents(model, skipKeys).Select(Describe).ToList();
    }

    /// <summary>
    ///     Gets the catalog code of the rule.
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Gets the clause of the specification behind the rule.
    /// </summary>
    public string Clause { get; }

    /// <summary>
    ///     Gets whether the rule is about the document as a whole instead of its components.
    /// </summary>
    public bool DocumentLevel { get; }

    /// <summary>
    ///     Gets whether the rule examines the components of the model one by one, so that the scope of delivery
    ///     applies to it (decision D54); false for a rule about the document as a whole.
    /// </summary>
    public bool ComponentLevel => !DocumentLevel;

    /// <summary>
    ///     Evaluates the rule over a model.
    /// </summary>
    /// <param name="model">The model; it is not modified.</param>
    /// <param name="skipKeys">
    ///     The keys of the components that a component-level rule does not examine, because they do not ship (BSI
    ///     TR-03183-2 5.1 and 8.1.11: the guideline describes the scope of delivery); a document-level rule ignores
    ///     them. May be empty.
    /// </param>
    /// <returns>The names of the failing elements; empty when the rule passes.</returns>
    public IReadOnlyList<string> Evaluate(SbomModel model, IReadOnlySet<string> skipKeys) => _evaluate(model, skipKeys);

    /// <summary>
    ///     Creates a rule over the components of a model.
    /// </summary>
    /// <param name="code">The catalog code.</param>
    /// <param name="clause">The clause of the specification.</param>
    /// <param name="fails">The predicate that is true for a failing component; it also receives the model.</param>
    /// <returns>The rule.</returns>
    public static ConformanceRule ForComponents(string code, string clause, Func<SbomModel, Component, bool> fails) =>
        new(code, clause, fails);

    /// <summary>
    ///     Finds the components that fail a component-level rule.
    /// </summary>
    /// <param name="model">The model; it is not modified.</param>
    /// <param name="skipKeys">The keys of the components that the rule does not examine; may be empty.</param>
    /// <returns>
    ///     The failing components in the order of the model, the same ones whose names <see cref="Evaluate"/> returns;
    ///     empty when the rule passes, and always empty for a document-level rule. A waiver names a component, so the
    ///     engine needs the components and not their names.
    /// </returns>
    public IReadOnlyList<Component> FailingComponents(SbomModel model, IReadOnlySet<string> skipKeys) =>
        _fails == null
            ? []
            : model.Components.Values.Where(component => !skipKeys.Contains(component.Key) && _fails(model, component)).ToList();

    /// <summary>
    ///     Creates a rule about the document as a whole.
    /// </summary>
    /// <param name="code">The catalog code.</param>
    /// <param name="clause">The clause of the specification.</param>
    /// <param name="detail">
    ///     The function that returns null when the document passes, and otherwise the detail to report (possibly empty).
    /// </param>
    /// <returns>The rule.</returns>
    public static ConformanceRule ForDocument(string code, string clause, Func<SbomModel, string?> detail) =>
        new(code, clause, true, (model, _) => detail(model) is { } text ? [text] : []);

    /// <summary>
    ///     Gets the name that identifies a component in a finding: its name, or its key when it has no name.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The name.</returns>
    internal static string Describe(Component component) =>
        string.IsNullOrWhiteSpace(component.Name) ? component.Key : component.Name;
}
