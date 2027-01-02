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
///         A component rule that fails for the components that the detector <c>embedded-sbom</c> alone produced (the
///         components that only the SBOM of a dependency package describes) is evaluated a second time over those
///         components and reported apart, as SBM7308, SBM7309 or one SBM7310, by <see cref="SbomUpstreamConformance"/>;
///         the first evaluation skips them, so the findings about the project's own components keep their rule codes
///         (decision D69).
///     </para>
///     <para>
///         A component-level finding for a component for which the caller supplied a valid waiver of the rule (issue 101)
///         is not reported: the component leaves the finding, so the count of affected components is the active ones, and
///         the waived finding is listed in <see cref="RuleEvaluation.ProfileFindings.Waived"/>. A waiver that has expired
///         leaves the finding in place and adds SBM7313; a supplied waiver of an evaluated rule that met no finding is
///         SBM7312. Both are ordinary warnings. The expiry is compared with the UTC date of the creation time of the
///         model, never with the wall clock. The waivers that the model records as properties are never applied: they are
///         the statement of whoever produced the SBOM, and are only listed in
///         <see cref="RuleEvaluation.RecordedWaivers"/>.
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
    ///     The number of source SBOMs that an upstream finding names; the others are counted.
    /// </summary>
    private const int MaxSources = 3;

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
    /// <param name="upstream">
    ///     What the findings do that only an upstream SBOM causes (decision D69): SBM7308 warnings (the default),
    ///     SBM7309 errors, or one SBM7310 information.
    /// </param>
    /// <param name="waivers">The waivers that the caller supplied, or null for none (issue 101).</param>
    /// <returns>
    ///     One diagnostic per failed rule, and SBM7307 when components were skipped, ordered by code; empty when every
    ///     rule passes and nothing was skipped. A component rule that fails for the components that an upstream SBOM
    ///     alone describes gives its finding for those components apart, under the code of <paramref name="upstream"/>.
    /// </returns>
    /// <exception cref="SbomException">Thrown with SBM7306 when a profile is not known.</exception>
    public static IReadOnlyList<SbomDiagnostic> Evaluate(
        SbomModel model,
        IEnumerable<string> profiles,
        int maxExamples,
        bool includeExcluded = false,
        SbomUpstreamConformance upstream = SbomUpstreamConformance.Warn,
        IReadOnlyList<AppliedWaiver>? waivers = null) =>
        EvaluateDetailed(model, profiles, maxExamples, includeExcluded, upstream, waivers).All;

    /// <summary>
    ///     Evaluates profiles over a model and keeps the findings of each profile apart.
    /// </summary>
    /// <param name="model">The model; it is not modified.</param>
    /// <param name="profiles">The profile names, which <see cref="NormalizeProfiles"/> accepts.</param>
    /// <param name="maxExamples">The maximum number of element names in one diagnostic.</param>
    /// <param name="includeExcluded">See <see cref="Evaluate"/>.</param>
    /// <param name="upstream">See <see cref="Evaluate"/>.</param>
    /// <param name="waivers">
    ///     The waivers that the caller supplied, resolved to components, or null for none; the waivers that the model
    ///     records are never applied.
    /// </param>
    /// <returns>
    ///     The findings of each profile in the order of the normalized names, the notes that belong to no profile, and
    ///     all of them in the order that <see cref="Evaluate"/> returns.
    /// </returns>
    /// <remarks>
    ///     A finding about components that only an upstream SBOM describes (SBM7308, SBM7309) belongs to the profile of
    ///     the rule that failed. SBM7307 and SBM7310 are notes. The diagnostics are the same objects in every list.
    /// </remarks>
    /// <exception cref="SbomException">Thrown with SBM7306 when a profile is not known.</exception>
    public static RuleEvaluation EvaluateDetailed(
        SbomModel model,
        IEnumerable<string> profiles,
        int maxExamples,
        bool includeExcluded = false,
        SbomUpstreamConformance upstream = SbomUpstreamConformance.Warn,
        IReadOnlyList<AppliedWaiver>? waivers = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(profiles);
        var supplied = waivers ?? [];

        // The scope of delivery is computed once and applies to every component-level rule of every profile
        var skipKeys = includeExcluded ? new HashSet<string>(StringComparer.Ordinal) : RuleText.NotShipped(model);

        // The components that only an upstream SBOM describes are evaluated apart: the first pass skips them, the second
        // skips everything else (decision D69). The decoration or the detector that completes a component has already
        // done so in the model, and the component is then no longer upstream-only
        var upstreamKeys = RuleText.UpstreamOnly(model);
        var firstPartySkip = upstreamKeys.Count == 0 ? skipKeys : skipKeys.Concat(upstreamKeys).ToHashSet(StringComparer.Ordinal);
        var upstreamSkip = model.Components.Keys.Where(key => !upstreamKeys.Contains(key)).Concat(skipKeys).ToHashSet(StringComparer.Ordinal);
        // Each diagnostic with the profile it belongs to (null for a note), in the order that Evaluate has always returned
        // them before the sort by code
        var entries = new List<(string? Profile, SbomDiagnostic Diagnostic)>();
        var upstreamFindings = new List<(string Profile, ConformanceRule Rule, IReadOnlyList<string> Failures)>();
        var ledger = new WaiverLedger(WaiverEngine.AsOf(model), supplied);
        var componentRules = false;
        var names = NormalizeProfiles(profiles);
        foreach (var profile in names)
        {
            foreach (var rule in RulesOf(profile, model))
            {
                componentRules |= rule.ComponentLevel;
                var failures = rule.ComponentLevel
                    ? ledger.Screen(profile, rule, rule.FailingComponents(model, firstPartySkip), entries)
                    : rule.Evaluate(model, firstPartySkip);
                if (failures.Count > 0)
                {
                    entries.Add((profile, Aggregate(rule.Code, rule.Clause, rule.DocumentLevel, failures, maxExamples)));
                }

                if (rule.ComponentLevel && upstreamKeys.Count > 0 &&
                    ledger.Screen(profile, rule, rule.FailingComponents(model, upstreamSkip), entries) is { Count: > 0 } found)
                {
                    upstreamFindings.Add((profile, rule, found));
                }
            }
        }

        entries.AddRange(ReportUpstream(model, upstreamFindings, upstreamKeys, upstream, maxExamples));
        entries.AddRange(ledger.ReportStale(model, skipKeys));

        // Make the skip visible: one information with the count and the first names (decision D54)
        if (componentRules && skipKeys.Count > 0)
        {
            entries.Add((null, DescribeSkipped(model, skipKeys)));
        }

        // The sort is stable, so that the order within a code is the order of the evaluation
        var ordered = entries.OrderBy(e => e.Diagnostic.Code, StringComparer.Ordinal).ToList();
        return new RuleEvaluation(
            [.. names.Select(name => new RuleEvaluation.ProfileFindings(
                name,
                [.. ordered.Where(e => e.Profile == name).Select(e => e.Diagnostic)],
                ledger.WaivedOf(name)))],
            [.. ordered.Where(e => e.Profile == null).Select(e => e.Diagnostic)],
            [.. ordered.Select(e => e.Diagnostic)],
            WaiverEngine.Recorded(model, supplied));
    }

    /// <summary>
    ///     Keeps track of the waivers that the caller supplied while the rules of the profiles are evaluated (issue 101):
    ///     which findings they accept, which of them have expired, and which match nothing.
    /// </summary>
    /// <remarks>
    ///     One instance serves one evaluation. The waivers come from the caller and never from the properties of the
    ///     components, so a waiver that a loaded SBOM records changes nothing. Not thread-safe.
    /// </remarks>
    /// <param name="asOf">The UTC date of the creation time of the SBOM, or null when it has none.</param>
    /// <param name="supplied">The waivers that the caller supplied.</param>
    private sealed class WaiverLedger(DateOnly? asOf, IReadOnlyList<AppliedWaiver> supplied)
    {
        /// <summary>
        ///     The waived findings with the profile of their rule.
        /// </summary>
        private readonly List<(string Profile, SbomWaivedFinding Finding)> _waived = [];

        /// <summary>
        ///     The component and rule of every waiver that met a finding, valid or expired.
        /// </summary>
        private readonly HashSet<(string Key, string Rule)> _met = [];

        /// <summary>
        ///     The profile of every component-level rule that the evaluation ran.
        /// </summary>
        private readonly Dictionary<string, string> _evaluated = new(StringComparer.Ordinal);

        /// <summary>
        ///     Applies the recorded waivers to the components that fail a rule.
        /// </summary>
        /// <param name="profile">The profile of the rule.</param>
        /// <param name="rule">The component-level rule.</param>
        /// <param name="failing">The components that fail the rule.</param>
        /// <param name="entries">Receives an SBM7313 warning for each waiver that has expired.</param>
        /// <returns>The names of the components whose finding stays; a waived component is not among them.</returns>
        public List<string> Screen(
            string profile,
            ConformanceRule rule,
            IReadOnlyList<Component> failing,
            List<(string? Profile, SbomDiagnostic Diagnostic)> entries)
        {
            _evaluated[rule.Code] = profile;
            var split = WaiverEngine.Split(rule, failing, asOf, supplied);
            foreach (var match in split.Waived)
            {
                _met.Add((match.Component.Key, rule.Code));
                _waived.Add((profile, WaiverEngine.ToFinding(rule, match)));
            }

            foreach (var match in split.Expired)
            {
                _met.Add((match.Component.Key, rule.Code));
                entries.Add((profile, WaiverEngine.Expired(match, rule.Clause, asOf)));
            }

            return [.. split.Active.Select(ConformanceRule.Describe)];
        }

        /// <summary>
        ///     Creates the SBM7312 warning of every supplied waiver that matched no finding of a rule that was evaluated.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <param name="skipKeys">The keys of the components that the component rules did not examine.</param>
        /// <returns>
        ///     The warnings with the profile of the rule. A waiver of a rule that no evaluated profile ran is not
        ///     considered, so that one decoration can serve several profiles without noise.
        /// </returns>
        public IEnumerable<(string? Profile, SbomDiagnostic Diagnostic)> ReportStale(SbomModel model, IReadOnlySet<string> skipKeys)
        {
            foreach (var applied in supplied.OrderBy(a => a.Key, StringComparer.Ordinal).ThenBy(a => a.Waiver.Rule, StringComparer.Ordinal))
            {
                var waiver = applied.Waiver;
                if (_evaluated.TryGetValue(waiver.Rule, out var profile) &&
                    !_met.Contains((applied.Key, waiver.Rule)) &&
                    model.Components.TryGetValue(applied.Key, out var component))
                {
                    yield return (profile, WaiverEngine.Stale(
                        component,
                        waiver,
                        WaiverEngine.RuleOf(waiver.Rule)?.Clause,
                        skipKeys.Contains(component.Key)));
                }
            }
        }

        /// <summary>
        ///     Gets the waived findings of a profile.
        /// </summary>
        /// <param name="profile">The profile name.</param>
        /// <returns>The findings, ordered by code and then by component name.</returns>
        public IReadOnlyList<SbomWaivedFinding> WaivedOf(string profile) =>
            [.. _waived.Where(w => w.Profile == profile)
                .Select(w => w.Finding)
                .OrderBy(w => w.Code, StringComparer.Ordinal)
                .ThenBy(w => w.Component, StringComparer.Ordinal)];
    }

    /// <summary>
    ///     Evaluates the profiles of the generation options over a generated model: the hook that the generation
    ///     pipeline calls once the model is complete.
    /// </summary>
    /// <param name="model">The model; it is not modified.</param>
    /// <param name="profiles">The profile names; an empty list means no conformance check.</param>
    /// <param name="includeExcluded">True to evaluate the components that do not ship as well.</param>
    /// <param name="upstream">What the findings do that only an upstream SBOM causes (decision D69).</param>
    /// <param name="waivers">The waivers that the generation applied (its decorations and options), or null for none.</param>
    /// <returns>One warning per failed rule, with the count and up to five example names.</returns>
    /// <exception cref="SbomException">Thrown with SBM7306 when a profile is not known.</exception>
    public static IReadOnlyList<SbomDiagnostic> EvaluateForGeneration(
        SbomModel model,
        IEnumerable<string> profiles,
        bool includeExcluded = false,
        SbomUpstreamConformance upstream = SbomUpstreamConformance.Warn,
        IReadOnlyList<AppliedWaiver>? waivers = null) =>
        Evaluate(model, profiles, GenerationExamples, includeExcluded, upstream, waivers);

    /// <summary>
    ///     Evaluates the profiles of the generation options like <see cref="EvaluateForGeneration"/> and keeps the findings
    ///     of each profile apart.
    /// </summary>
    /// <param name="model">The model; it is not modified.</param>
    /// <param name="profiles">The profile names; an empty list means no conformance check.</param>
    /// <param name="includeExcluded">True to evaluate the components that do not ship as well.</param>
    /// <param name="upstream">What the findings do that only an upstream SBOM causes (decision D69).</param>
    /// <param name="waivers">The waivers that the generation applied (its decorations and options), or null for none.</param>
    /// <returns>The findings per profile, the notes and all diagnostics.</returns>
    /// <exception cref="SbomException">Thrown with SBM7306 when a profile is not known.</exception>
    public static RuleEvaluation EvaluateForGenerationDetailed(
        SbomModel model,
        IEnumerable<string> profiles,
        bool includeExcluded = false,
        SbomUpstreamConformance upstream = SbomUpstreamConformance.Warn,
        IReadOnlyList<AppliedWaiver>? waivers = null) =>
        EvaluateDetailed(model, profiles, GenerationExamples, includeExcluded, upstream, waivers);

    /// <summary>
    ///     Creates the diagnostics for the findings that only an upstream SBOM causes: one SBM7308 warning or SBM7309
    ///     error for each failed rule, or one SBM7310 information for all of them (decision D69).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="findings">The failed rules, each with its profile and the names of the failing upstream-only components.</param>
    /// <param name="upstreamKeys">The keys of the upstream-only components.</param>
    /// <param name="upstream">What to do with the findings.</param>
    /// <param name="maxExamples">The maximum number of component names in one diagnostic.</param>
    /// <returns>
    ///     The diagnostics, each with the profile of its rule; the SBM7310 information belongs to no profile (its profile
    ///     is null). Empty when there are no findings.
    /// </returns>
    private static IEnumerable<(string? Profile, SbomDiagnostic Diagnostic)> ReportUpstream(
        SbomModel model,
        List<(string Profile, ConformanceRule Rule, IReadOnlyList<string> Failures)> findings,
        IReadOnlySet<string> upstreamKeys,
        SbomUpstreamConformance upstream,
        int maxExamples)
    {
        if (findings.Count == 0)
        {
            yield break;
        }

        if (upstream == SbomUpstreamConformance.Ignore)
        {
            // Nothing is dropped without a trace: one information with the number of findings and the rules
            var count = findings.Sum(f => f.Failures.Count);
            var rules = string.Join(", ", findings.Select(f => f.Rule.Code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
            yield return (null, DiagnosticCatalog.Create(
                "SBM7310",
                string.Format(CultureInfo.InvariantCulture, "{0} finding(s) of {1} were not reported", count, rules),
                null,
                null));
            yield break;
        }

        // The SBOMs that the components come from, sorted, for the attribution of the findings
        var code = upstream == SbomUpstreamConformance.Error ? "SBM7309" : "SBM7308";
        foreach (var (profile, rule, failures) in findings)
        {
            var failing = new HashSet<string>(failures, StringComparer.Ordinal);
            var sources = model.Components.Values
                .Where(c => upstreamKeys.Contains(c.Key) && failing.Contains(ConformanceRule.Describe(c)))
                .SelectMany(RuleText.UpstreamSources)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();
            var listed = string.Join("; ", sources.Take(MaxSources));
            var detail = string.Format(
                CultureInfo.InvariantCulture,
                "{0} ({1}): {2}; upstream: {3}{4}",
                rule.Code,
                DiagnosticCatalog.TitleOf(rule.Code),
                Describe(failures, maxExamples),
                listed,
                sources.Count > MaxSources ? string.Format(CultureInfo.InvariantCulture, "; and {0} more", sources.Count - MaxSources) : string.Empty);
            yield return (profile, DiagnosticCatalog.Create(code, detail, null, rule.Clause));
        }
    }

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
        return DiagnosticCatalog.Create(code, Describe(failures, maxExamples), null, clause);
    }

    /// <summary>
    ///     Describes the failures of a component rule: their number and the names of the elements, each once, in order of
    ///     first occurrence.
    /// </summary>
    /// <param name="failures">The names of the failing elements.</param>
    /// <param name="maxExamples">The maximum number of element names to list.</param>
    /// <returns>The text, for example <c>3 affected (a, b, and 1 more)</c>.</returns>
    private static string Describe(IReadOnlyList<string> failures, int maxExamples)
    {
        var names = failures.Distinct(StringComparer.Ordinal).ToList();
        var listed = names.Take(maxExamples).ToList();
        var more = names.Count - listed.Count;
        var examples = string.Join(", ", listed) + (more > 0 ? string.Format(CultureInfo.InvariantCulture, ", and {0} more", more) : string.Empty);
        return string.Format(CultureInfo.InvariantCulture, "{0} affected ({1})", failures.Count, examples);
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
