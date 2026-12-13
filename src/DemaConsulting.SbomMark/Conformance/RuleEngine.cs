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
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Conformance;

/// <summary>
///     Evaluates conformance profiles over a model and aggregates the findings into one diagnostic per failed rule.
/// </summary>
/// <remarks>
///     <para>
///         The engine is shared by <see cref="SbomDocument.Check"/>, which lists every failing element, and the end of
///         the generation pipeline, which names up to <see cref="GenerationExamples"/> examples so that a rule that
///         fails for every component does not flood the build log (decision D22). The model is not modified.
///     </para>
///     <para>
///         The component-level rules of every profile examine the components that ship only (decision D54): a
///         component that does not ship (<see cref="RuleText.NotShipped"/>) is skipped, and one SBM7307 information
///         reports how many were skipped, unless the caller includes excluded components. The document-level rules are
///         not affected.
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class RuleEngine
{
    /// <summary>
    ///     The name of the NTIA 2021 profile.
    /// </summary>
    public const string Ntia2021 = "ntia-2021";

    /// <summary>
    ///     The name of the CISA 2025 draft profile.
    /// </summary>
    public const string Cisa2025 = "cisa-2025";

    /// <summary>
    ///     The name of the BSI TR-03183-2 v2.1.0 profile.
    /// </summary>
    public const string BsiTr03183 = "bsi-tr-03183-2";

    /// <summary>
    ///     The number of example elements that a generation-time diagnostic names.
    /// </summary>
    public const int GenerationExamples = 5;

    /// <summary>
    ///     Gets the names of the known profiles.
    /// </summary>
    public static IReadOnlyList<string> ProfileNames { get; } = [Ntia2021, Cisa2025, BsiTr03183];

    /// <summary>
    ///     Validates profile names and puts them in canonical form.
    /// </summary>
    /// <param name="profiles">The profile names, in any letter case.</param>
    /// <returns>The distinct lowercase names, in the order given.</returns>
    /// <exception cref="SbomException">Thrown with SBM7306 when a name is not a known profile.</exception>
    public static IReadOnlyList<string> NormalizeProfiles(IEnumerable<string> profiles)
    {
        var result = new List<string>();
        foreach (var profile in profiles)
        {
            var name = profile?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!ProfileNames.Contains(name, StringComparer.Ordinal))
            {
                throw DiagnosticCatalog.Exception(
                    "SBM7306",
                    $"'{profile}'; the known profiles are {string.Join(", ", ProfileNames)}",
                    null,
                    null);
            }

            if (!result.Contains(name, StringComparer.Ordinal))
            {
                result.Add(name);
            }
        }

        return result;
    }

    /// <summary>
    ///     Evaluates profiles over a model.
    /// </summary>
    /// <param name="model">The model; it is not modified.</param>
    /// <param name="profiles">The profile names, which <see cref="NormalizeProfiles"/> accepts.</param>
    /// <param name="maxExamples">The maximum number of element names in one diagnostic.</param>
    /// <param name="includeExcluded">
    ///     False (the default) to skip the components that do not ship in the component-level rules, and to report the
    ///     number skipped in one SBM7307 information; true to evaluate every listed component (decision D54).
    /// </param>
    /// <returns>
    ///     One diagnostic per failed rule, and SBM7307 when components were skipped, ordered by code; empty when every
    ///     rule passes and nothing was skipped.
    /// </returns>
    /// <exception cref="SbomException">Thrown with SBM7306 when a profile is not known.</exception>
    public static IReadOnlyList<SbomDiagnostic> Evaluate(
        SbomModel model,
        IEnumerable<string> profiles,
        int maxExamples,
        bool includeExcluded = false)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(profiles);

        // The scope of delivery is computed once and applies to every component-level rule of every profile
        var skipKeys = includeExcluded ? new HashSet<string>(StringComparer.Ordinal) : RuleText.NotShipped(model);
        var diagnostics = new List<SbomDiagnostic>();
        var componentRules = false;
        foreach (var profile in NormalizeProfiles(profiles))
        {
            foreach (var rule in RulesOf(profile, model))
            {
                componentRules |= rule.ComponentLevel;
                var failures = rule.Evaluate(model, skipKeys);
                if (failures.Count > 0)
                {
                    diagnostics.Add(Aggregate(rule.Code, rule.Clause, rule.DocumentLevel, failures, maxExamples));
                }
            }
        }

        // Make the skip visible: one information with the count and the first names (decision D54)
        if (componentRules && skipKeys.Count > 0)
        {
            diagnostics.Add(DescribeSkipped(model, skipKeys));
        }

        return diagnostics.OrderBy(d => d.Code, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    ///     Evaluates the profiles of the generation options over a generated model: the hook that the generation
    ///     pipeline calls once the model is complete.
    /// </summary>
    /// <param name="model">The model; it is not modified.</param>
    /// <param name="profiles">The profile names; an empty list means no conformance check.</param>
    /// <param name="includeExcluded">True to evaluate the components that do not ship as well.</param>
    /// <returns>One warning per failed rule, with the count and up to five example names.</returns>
    /// <exception cref="SbomException">Thrown with SBM7306 when a profile is not known.</exception>
    public static IReadOnlyList<SbomDiagnostic> EvaluateForGeneration(
        SbomModel model,
        IEnumerable<string> profiles,
        bool includeExcluded = false) =>
        Evaluate(model, profiles, GenerationExamples, includeExcluded);

    /// <summary>
    ///     Aggregates the failures of one rule or code into one diagnostic.
    /// </summary>
    /// <param name="code">The catalog code.</param>
    /// <param name="clause">The clause of the specification, or null.</param>
    /// <param name="documentLevel">Whether the failure is about the document as a whole.</param>
    /// <param name="failures">The names of the failing elements, or for a document-level failure its one detail.</param>
    /// <param name="maxExamples">The maximum number of element names to list.</param>
    /// <returns>The diagnostic.</returns>
    public static SbomDiagnostic Aggregate(
        string code,
        string? clause,
        bool documentLevel,
        IReadOnlyList<string> failures,
        int maxExamples)
    {
        if (documentLevel)
        {
            var detail = failures.Count > 0 && failures[0].Length > 0 ? failures[0] : null;
            return DiagnosticCatalog.Create(code, detail, null, clause);
        }

        // Count every failure but name each element once, in order of first occurrence
        var names = failures.Distinct(StringComparer.Ordinal).ToList();
        var listed = names.Take(maxExamples).ToList();
        var more = names.Count - listed.Count;
        var examples = string.Join(", ", listed) + (more > 0 ? string.Format(CultureInfo.InvariantCulture, ", and {0} more", more) : string.Empty);
        var text = string.Format(CultureInfo.InvariantCulture, "{0} affected ({1})", failures.Count, examples);
        return DiagnosticCatalog.Create(code, text, null, clause);
    }

    /// <summary>
    ///     Creates the SBM7307 information about the components that the component rules did not evaluate.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="skipKeys">The keys of the skipped components; not empty.</param>
    /// <returns>The information, with the count and up to <see cref="GenerationExamples"/> names.</returns>
    private static SbomDiagnostic DescribeSkipped(SbomModel model, IReadOnlySet<string> skipKeys)
    {
        var names = skipKeys
            .Select(key => ConformanceRule.Describe(model.Components[key]))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
        var listed = string.Join(", ", names.Take(GenerationExamples));
        var more = names.Count - GenerationExamples;
        var detail = string.Format(
            CultureInfo.InvariantCulture,
            "{0} skipped ({1}{2}); they are build or development dependencies that stay in the SBOM, and the option " +
            "to include excluded components evaluates them",
            skipKeys.Count,
            listed,
            more > 0 ? string.Format(CultureInfo.InvariantCulture, ", and {0} more", more) : string.Empty);
        return DiagnosticCatalog.Create("SBM7307", detail, null, null);
    }

    /// <summary>
    ///     Gets the rules of a profile that apply to a model.
    /// </summary>
    /// <param name="profile">The normalized profile name.</param>
    /// <param name="model">The model.</param>
    /// <returns>The rules.</returns>
    private static IReadOnlyList<ConformanceRule> RulesOf(string profile, SbomModel model) => profile switch
    {
        Ntia2021 => NtiaProfile.Rules,
        Cisa2025 => CisaProfile.Rules,
        _ => BsiProfile.RulesFor(model),
    };
}
