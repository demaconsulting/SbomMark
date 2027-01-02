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
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Conformance;

/// <summary>
///     A waiver that the caller supplied, resolved to the component that it excuses: the only kind of waiver that the
///     evaluation of the rules applies.
/// </summary>
/// <param name="Key">The key of the component.</param>
/// <param name="Waiver">The waiver.</param>
internal sealed record AppliedWaiver(string Key, WaiverRecord Waiver);

/// <summary>
///     A waiver that excuses a failing component, with the component.
/// </summary>
/// <param name="Component">The component that the waiver is for.</param>
/// <param name="Waiver">The waiver.</param>
internal sealed record WaiverMatch(Component Component, WaiverRecord Waiver);

/// <summary>
///     The failing components of one rule after the waivers of the caller were applied.
/// </summary>
/// <param name="Active">The components whose finding stays, in the order of the model (expired waivers included).</param>
/// <param name="Waived">The components whose finding a valid waiver accepts.</param>
/// <param name="Expired">The components with a waiver that has expired, so that their finding is reported again.</param>
internal sealed record WaiverSplit(
    IReadOnlyList<Component> Active,
    IReadOnlyList<WaiverMatch> Waived,
    IReadOnlyList<WaiverMatch> Expired);

/// <summary>
///     Decides which waivers are valid and what they excuse (issue 101): the waivable rules, the validation and the
///     resolution of waivers that the caller states, the recording of a waiver on a component, and the evaluation of the
///     caller's waivers against the failing components of a rule.
/// </summary>
/// <remarks>
///     <para>
///         A waiver has two separate lives. The waivers that the caller states (the generation options and decorations of
///         <c>generate</c>, the waivers and decorations of <c>check</c>) are <em>applied</em>: they are validated, resolved
///         to components and evaluated, so they change findings. A waiver is also <em>recorded</em> on the component it
///         excuses as properties (see <see cref="WaiverProperties"/>), so that the SBOM that generation writes carries
///         it, and so that a loaded SBOM shows what its producer stated. Evaluation reads the applied waivers only and
///         never a recorded one, because a record in an SBOM is the statement of whoever produced it, not a decision of
///         the party that checks it: a foreign SBOM must not be able to excuse its own gaps. Generation applies exactly
///         the waivers that it records, and a check applies the waivers that its caller supplies, so a check that is
///         given the decoration and options of a generation agrees with it.
///     </para>
///     <para>
///         Only the component-level rules of the conformance profiles are waivable. A rule about the document as a whole
///         names no component, and the license policy has its own <c>exceptions</c>. A waiver is valid until the UTC date
///         of the creation time of the SBOM passes its <c>until</c> date (the day itself is included); the wall clock is
///         never read, so the result is a function of the SBOM alone. An SBOM without a creation time cannot show that a
///         waiver with an <c>until</c> date is current, so that waiver counts as expired.
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class WaiverEngine
{
    /// <summary>
    ///     The code of the warning for a waiver that matches no finding.
    /// </summary>
    public const string StaleCode = "SBM7312";

    /// <summary>
    ///     The code of the warning for a waiver that has expired.
    /// </summary>
    public const string ExpiredCode = "SBM7313";

    /// <summary>
    ///     The name of the subject reference, as in a decoration relationship.
    /// </summary>
    private const string SubjectReference = "subject";

    /// <summary>
    ///     The prefix of a package URL reference, as in a decoration relationship.
    /// </summary>
    private const string PurlPrefix = "purl:";

    /// <summary>
    ///     The codes of the license policy findings, which have the <c>exceptions</c> of the policy file instead.
    /// </summary>
    private static readonly string[] PolicyCodes = ["SBM7301", "SBM7302", "SBM7303", "SBM7304"];

    /// <summary>
    ///     The component-level rules of every profile by code, with the name of their profile.
    /// </summary>
    private static readonly Dictionary<string, (string Profile, ConformanceRule Rule)> Waivable = BuildWaivable();

    /// <summary>
    ///     The codes of the rules about the document as a whole.
    /// </summary>
    private static readonly HashSet<string> DocumentRules =
        NtiaProfile.Rules.Concat(CisaProfile.Rules).Concat(BsiProfile.Rules)
            .Where(rule => rule.DocumentLevel)
            .Select(rule => rule.Code)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the codes of the waivable rules, in code order.
    /// </summary>
    public static IReadOnlyList<string> WaivableCodes { get; } = [.. Waivable.Keys.Order(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets the name of the profile that a waivable rule belongs to.
    /// </summary>
    /// <param name="code">The rule code.</param>
    /// <returns>The profile name, or null when the code is not a waivable rule.</returns>
    public static string? ProfileOf(string code) => Waivable.TryGetValue(code, out var entry) ? entry.Profile : null;

    /// <summary>
    ///     Checks a rule code that a waiver names.
    /// </summary>
    /// <param name="rule">The code, or null.</param>
    /// <returns>Null when the rule can be waived, otherwise the problem in words (for the SBM4009 message).</returns>
    public static string? CheckRule(string? rule)
    {
        if (!WaiverProperties.IsRuleCode(rule))
        {
            return $"'{rule}' is not a rule code (SBM and four digits, for example SBM7001)";
        }

        if (Waivable.ContainsKey(rule!))
        {
            return null;
        }

        if (DocumentRules.Contains(rule!))
        {
            return $"{rule} is a rule about the document as a whole and names no component, so it cannot be waived";
        }

        if (PolicyCodes.Contains(rule, StringComparer.Ordinal))
        {
            return $"{rule} is a license policy finding; the license policy file has its own exceptions";
        }

        return $"{rule} is not a component-level conformance rule; the waivable rules are {string.Join(", ", WaivableCodes)}";
    }

    /// <summary>
    ///     Gets the UTC date of the creation time of an SBOM, the date that every waiver expiry is compared with.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The date, or null when the SBOM has no creation time.</returns>
    public static DateOnly? AsOf(SbomModel model) =>
        model.Timestamp is { } timestamp ? DateOnly.FromDateTime(timestamp.UtcDateTime) : null;

    /// <summary>
    ///     Validates the waivers that the caller states in the options, before anything is generated or checked.
    /// </summary>
    /// <param name="waivers">The waivers; null elements are reported.</param>
    /// <param name="owner">The name of the options type, for the locations of the diagnostics.</param>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4009 for a missing rule, component or reason, a rule that cannot be waived, a blank reviewer or
    ///     an expiry that is not a date, and with SBM4006 for two waivers of one rule and component; every problem is
    ///     reported.
    /// </exception>
    public static void ValidateOptions(IReadOnlyList<SbomWaiver?> waivers, string owner = "SbomGenerationOptions")
    {
        var errors = new List<SbomDiagnostic>();
        var seen = new HashSet<(string Rule, string Component)>();
        for (var index = 0; index < waivers.Count; index++)
        {
            var where = $"{owner}.Waivers[{index}]";
            if (waivers[index] is not { } waiver)
            {
                errors.Add(DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, "the waiver is null", where));
                continue;
            }

            if (string.IsNullOrWhiteSpace(waiver.Rule))
            {
                errors.Add(DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, "the waiver has no rule", where));
            }
            else if (CheckRule(waiver.Rule) is { } problem)
            {
                errors.Add(DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, problem, where));
            }

            if (string.IsNullOrWhiteSpace(waiver.Component))
            {
                errors.Add(DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, "the waiver names no component", where));
            }

            if (WaiverProperties.OneLine(waiver.Reason ?? string.Empty).Length == 0)
            {
                errors.Add(DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, "the waiver has no reason", where));
            }

            if (waiver.ReviewedBy != null && WaiverProperties.OneLine(waiver.ReviewedBy).Length == 0)
            {
                errors.Add(DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, "the reviewer of the waiver is blank", where));
            }

            if (waiver.Until != null && !WaiverProperties.TryParseDate(waiver.Until, out _))
            {
                errors.Add(DiagnosticCatalog.Create(
                    DiagnosticCatalog.InvalidDecorationValue,
                    $"the expiry '{waiver.Until}' is not a date of the form yyyy-MM-dd",
                    where));
            }

            if (!seen.Add((waiver.Rule?.Trim() ?? string.Empty, (waiver.Component?.Trim() ?? string.Empty).ToUpperInvariant())))
            {
                errors.Add(DiagnosticCatalog.Create(
                    "SBM4006",
                    $"the waiver repeats {waiver.Rule} for '{waiver.Component}'; a rule is waived once for a component",
                    where));
            }
        }

        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }
    }

    /// <summary>
    ///     Records the validated waivers of the generation options on the components that they name.
    /// </summary>
    /// <param name="model">The model; it is changed only when every waiver can be applied.</param>
    /// <param name="waivers">The waivers, which <see cref="ValidateOptions"/> accepted.</param>
    /// <returns>The waivers in the form that the evaluation of the rules applies.</returns>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4005 when a component is not found, SBM4009 when a name is shared by several components, and
    ///     SBM4006 when a component already has a waiver of the rule (from a decoration, or from another option); the
    ///     model is unchanged then.
    /// </exception>
    public static IReadOnlyList<AppliedWaiver> ApplyOptions(SbomModel model, IReadOnlyList<SbomWaiver> waivers)
    {
        var errors = new List<SbomDiagnostic>();
        var planned = new List<AppliedWaiver>();
        for (var index = 0; index < waivers.Count; index++)
        {
            var where = $"SbomGenerationOptions.Waivers[{index}]";
            if (PlanOption(model, waivers[index], where, errors) is not { } applied)
            {
                continue;
            }

            if (planned.Exists(p => p.Key == applied.Key && p.Waiver.Rule == applied.Waiver.Rule) ||
                Conflicts(model, applied.Key, applied.Waiver))
            {
                errors.Add(DiagnosticCatalog.Create(
                    "SBM4006",
                    $"{applied.Waiver.Rule} is already waived for '{ConformanceRule.Describe(model.Components[applied.Key])}'",
                    where));
                continue;
            }

            planned.Add(applied);
        }

        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }

        foreach (var applied in planned)
        {
            WaiverProperties.Write(model.Components[applied.Key], applied.Waiver);
        }

        return planned;
    }

    /// <summary>
    ///     Resolves the waivers that a caller supplies to a check against the components of a loaded model, without
    ///     recording anything.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Only the <c>waivers</c> list of a decoration is used; its components, overrides and relationships are not
    ///         applied by a check. A decoration waiver names <c>subject</c>, a <c>purl:</c> reference, or the local id of a
    ///         decoration component; in a loaded SBOM that id is found in the property <see cref="DecorationEngine.IdProperty"/>
    ///         that generation recorded on the component the decoration added, so the id of a component that the SBOM does
    ///         not record is SBM4005. The waivers of the options use the forms of <see cref="SbomWaiver.Component"/>.
    ///     </para>
    ///     <para>
    ///         The same rule for the same component may be supplied twice only when the two waivers are identical and come
    ///         from different sources (two decorations, or a decoration and the options), which is what makes a check
    ///         accept the decorations and options of a generation; anything else is SBM4006.
    ///     </para>
    /// </remarks>
    /// <param name="model">The loaded model; it is not changed.</param>
    /// <param name="waivers">The waivers of the options, which <see cref="ValidateOptions"/> accepted.</param>
    /// <param name="decorations">The validated decorations with their source names, in order.</param>
    /// <returns>The waivers in the form that the evaluation of the rules applies.</returns>
    /// <exception cref="SbomException">Thrown with SBM4005, SBM4006 or SBM4009 when a waiver cannot be resolved; every problem is reported.</exception>
    public static IReadOnlyList<AppliedWaiver> Supplied(
        SbomModel model,
        IReadOnlyList<SbomWaiver> waivers,
        IReadOnlyList<(DecorationData Data, string SourceName)> decorations)
    {
        var errors = new List<SbomDiagnostic>();
        var result = new List<(AppliedWaiver Applied, string Source)>();

        void Add(AppliedWaiver? applied, string source, string where)
        {
            if (applied == null)
            {
                return;
            }

            var earlier = result.Find(r => r.Applied.Key == applied.Key && r.Applied.Waiver.Rule == applied.Waiver.Rule);
            if (earlier.Applied == null)
            {
                result.Add((applied, source));
            }
            else if (earlier.Source == source || earlier.Applied.Waiver != applied.Waiver)
            {
                errors.Add(DiagnosticCatalog.Create(
                    "SBM4006",
                    $"{applied.Waiver.Rule} is already waived for '{ConformanceRule.Describe(model.Components[applied.Key])}'",
                    where));
            }
        }

        foreach (var (data, sourceName) in decorations)
        {
            foreach (var waiver in data.Waivers)
            {
                Add(PlanDecoration(model, waiver, sourceName, errors), sourceName, sourceName);
            }
        }

        for (var index = 0; index < waivers.Count; index++)
        {
            var where = $"SbomCheckOptions.Waivers[{index}]";
            Add(PlanOption(model, waivers[index], where, errors), "options", where);
        }

        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }

        return [.. result.Select(r => r.Applied)];
    }

    /// <summary>
    ///     Resolves one waiver of the options to a component.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="waiver">The waiver, which <see cref="ValidateOptions"/> accepted.</param>
    /// <param name="where">The location, for the diagnostics.</param>
    /// <param name="errors">Receives SBM4005 or SBM4009 when the component cannot be resolved.</param>
    /// <returns>The waiver and the key of its component, or null when an error was added.</returns>
    private static AppliedWaiver? PlanOption(SbomModel model, SbomWaiver waiver, string where, List<SbomDiagnostic> errors)
    {
        var component = ResolveOption(model, waiver.Component.Trim(), where, errors);
        if (component == null)
        {
            return null;
        }

        var reviewedBy = waiver.ReviewedBy == null ? null : WaiverProperties.OneLine(waiver.ReviewedBy);
        DateOnly? until = waiver.Until == null ? null : ParseDate(waiver.Until);
        return new AppliedWaiver(
            component.Key,
            new WaiverRecord(waiver.Rule.Trim(), WaiverProperties.OneLine(waiver.Reason), reviewedBy, until));
    }

    /// <summary>
    ///     Resolves one waiver of a decoration to a component of a loaded model.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="waiver">The waiver, which the decoration reader validated.</param>
    /// <param name="sourceName">The name of the decoration, for the diagnostics.</param>
    /// <param name="errors">Receives SBM4005 or SBM4009 when the component cannot be resolved.</param>
    /// <returns>The waiver and the key of its component, or null when an error was added.</returns>
    private static AppliedWaiver? PlanDecoration(SbomModel model, DecorationWaiver waiver, string sourceName, List<SbomDiagnostic> errors)
    {
        var reference = waiver.Component;
        Component? found = null;
        if (reference.Subject)
        {
            found = model.Subject;
            if (found == null)
            {
                errors.Add(DiagnosticCatalog.Create("SBM4005", "'subject' is used but the document has no subject", sourceName));
            }
        }
        else if (reference.Purl != null)
        {
            var (key, candidates) = FindByPurl(model.Components.Values.Select(c => (c.Key, c.Purl)), reference.Purl);
            found = key == null ? null : model.Components[key];
            if (found == null)
            {
                errors.Add(candidates.Count > 0
                    ? DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, AmbiguousPurl(reference.ToString(), candidates), sourceName)
                    : DiagnosticCatalog.Create("SBM4005", $"'{reference}' matches no component of the document", sourceName));
            }
        }
        else
        {
            found = model.Components.Values.FirstOrDefault(c =>
                c.Properties.TryGetValue(DecorationEngine.IdProperty, out var id) && string.Equals(id, reference.Id, StringComparison.Ordinal));
            if (found == null)
            {
                errors.Add(DiagnosticCatalog.Create(
                    "SBM4005",
                    $"'{reference}' matches no component of the document (a decoration id is found in the property {DecorationEngine.IdProperty})",
                    sourceName));
            }
        }

        return found == null ? null : new AppliedWaiver(found.Key, new WaiverRecord(waiver.Rule, waiver.Reason, waiver.ReviewedBy, waiver.Until));
    }

    /// <summary>
    ///     Checks whether recording a waiver would clash with a waiver that the component already records.
    /// </summary>
    /// <remarks>
    ///     Recording the same waiver again is not a clash, so that applying a decoration twice (or to an SBOM that an
    ///     earlier run of it wrote) changes nothing. A waiver of the same rule with another reason, reviewer or expiry is
    ///     a clash: two sources state different things about one rule and one component.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="key">The key of the component.</param>
    /// <param name="waiver">The waiver to record.</param>
    /// <returns>True when the component records another waiver of the rule.</returns>
    public static bool Conflicts(SbomModel model, string key, WaiverRecord waiver) =>
        model.Components.TryGetValue(key, out var component) && Conflicts(component, waiver);

    /// <summary>
    ///     Checks whether recording a waiver would clash with a waiver that the component already records.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="waiver">The waiver to record.</param>
    /// <returns>True when the component records another waiver of the rule.</returns>
    private static bool Conflicts(Component component, WaiverRecord waiver) =>
        component.Properties.ContainsKey(WaiverProperties.ReasonName(waiver.Rule)) &&
        !WaiverProperties.Read(component).Any(w => w == waiver);

    /// <summary>
    ///     Records a waiver on a component.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="key">The key of the component.</param>
    /// <param name="waiver">The waiver, whose texts are already on one line.</param>
    public static void Attach(SbomModel model, string key, WaiverRecord waiver) =>
        WaiverProperties.Write(model.Components[key], waiver);

    /// <summary>
    ///     Splits the failing components of a rule by the waivers that the caller supplied.
    /// </summary>
    /// <remarks>
    ///     Only the supplied waivers are looked at. A waiver that the SBOM records on the component is not: it is the
    ///     statement of whoever produced the SBOM (see <see cref="Recorded"/>).
    /// </remarks>
    /// <param name="rule">The component-level rule.</param>
    /// <param name="failing">The components that fail the rule.</param>
    /// <param name="asOf">The date of the creation of the SBOM, or null when it has none.</param>
    /// <param name="supplied">The waivers that the caller supplied, at most one for a rule and a component.</param>
    /// <returns>The components whose finding stays, the waived ones and those whose waiver has expired.</returns>
    public static WaiverSplit Split(
        ConformanceRule rule,
        IReadOnlyList<Component> failing,
        DateOnly? asOf,
        IReadOnlyList<AppliedWaiver> supplied)
    {
        var active = new List<Component>();
        var waived = new List<WaiverMatch>();
        var expired = new List<WaiverMatch>();
        foreach (var component in failing)
        {
            // A waiver is looked up by rule code and component; the caller supplies at most one for the pair
            var waiver = supplied.FirstOrDefault(s => s.Key == component.Key && s.Waiver.Rule == rule.Code)?.Waiver;
            if (waiver == null)
            {
                active.Add(component);
            }
            else if (waiver.Until == null || (asOf != null && asOf <= waiver.Until))
            {
                waived.Add(new WaiverMatch(component, waiver));
            }
            else
            {
                // The finding returns and the expired waiver is reported once
                active.Add(component);
                expired.Add(new WaiverMatch(component, waiver));
            }
        }

        return new WaiverSplit(active, waived, expired);
    }

    /// <summary>
    ///     Lists the waivers that the model records and that the caller did not supply.
    /// </summary>
    /// <remarks>
    ///     A record is the statement of whoever produced the SBOM, so it is shown and never applied. A record for which
    ///     the caller supplied a waiver of the same rule for the same component is not listed: the caller's waiver is the
    ///     one that applies, and it appears as waived.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="supplied">The waivers that the caller supplied.</param>
    /// <returns>The recorded waivers, ordered by rule code and then by component name.</returns>
    public static IReadOnlyList<SbomRecordedWaiver> Recorded(SbomModel model, IReadOnlyList<AppliedWaiver> supplied) =>
        [.. model.Components.Values
            .SelectMany(component => WaiverProperties.Read(component).Select(waiver => (Component: component, Waiver: waiver)))
            .Where(r => !supplied.Any(s => s.Key == r.Component.Key && s.Waiver.Rule == r.Waiver.Rule))
            .Select(r => new SbomRecordedWaiver(
                r.Waiver.Rule,
                ConformanceRule.Describe(r.Component),
                r.Waiver.Reason,
                r.Waiver.ReviewedBy,
                r.Waiver.Until is { } until ? WaiverProperties.FormatDate(until) : null))
            .OrderBy(r => r.Rule, StringComparer.Ordinal)
            .ThenBy(r => r.Component, StringComparer.Ordinal)];

    /// <summary>
    ///     Creates the SBM7313 warning for a waiver that has expired.
    /// </summary>
    /// <param name="match">The expired waiver.</param>
    /// <param name="clause">The clause of the rule, or null.</param>
    /// <param name="asOf">The date of the creation of the SBOM, or null when it has none.</param>
    /// <returns>The warning.</returns>
    public static SbomDiagnostic Expired(WaiverMatch match, string? clause, DateOnly? asOf)
    {
        var until = WaiverProperties.FormatDate(match.Waiver.Until!.Value);
        var who = ConformanceRule.Describe(match.Component);
        var detail = asOf == null
            ? $"{match.Waiver.Rule} for '{who}' has an expiry ({until}) but the SBOM has no timestamp to compare it with; the finding is reported again"
            : $"{match.Waiver.Rule} for '{who}' expired on {until} (SBOM created {WaiverProperties.FormatDate(asOf.Value)}); the finding is reported again";
        return DiagnosticCatalog.Create(ExpiredCode, detail, null, clause);
    }

    /// <summary>
    ///     Creates the SBM7312 warning for a waiver that matches no finding.
    /// </summary>
    /// <param name="component">The component that records the waiver.</param>
    /// <param name="waiver">The waiver.</param>
    /// <param name="clause">The clause of the rule, or null.</param>
    /// <param name="notEvaluated">True when the component is not evaluated because it does not ship.</param>
    /// <returns>The warning.</returns>
    public static SbomDiagnostic Stale(Component component, WaiverRecord waiver, string? clause, bool notEvaluated)
    {
        var review = waiver.ReviewedBy == null ? string.Empty : $"reviewed-by {waiver.ReviewedBy}; ";
        var why = notEvaluated
            ? "the component is not evaluated (it does not ship, see SBM7307)"
            : "no finding to waive";
        var detail = string.Format(
            CultureInfo.InvariantCulture,
            "{0} for '{1}': {2} ({3}reason: {4})",
            waiver.Rule,
            ConformanceRule.Describe(component),
            why,
            review,
            waiver.Reason);
        return DiagnosticCatalog.Create(StaleCode, detail, null, clause);
    }

    /// <summary>
    ///     Creates the waived finding of a component.
    /// </summary>
    /// <param name="rule">The waived rule.</param>
    /// <param name="match">The component and its waiver.</param>
    /// <returns>The waived finding.</returns>
    public static SbomWaivedFinding ToFinding(ConformanceRule rule, WaiverMatch match) =>
        new(
            rule.Code,
            DiagnosticCatalog.SeverityOf(rule.Code),
            DiagnosticCatalog.TitleOf(rule.Code),
            rule.Clause,
            ConformanceRule.Describe(match.Component),
            match.Waiver.Reason,
            match.Waiver.ReviewedBy,
            match.Waiver.Until is { } until ? WaiverProperties.FormatDate(until) : null);

    /// <summary>
    ///     Finds the rule of a waivable code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The rule, or null when the code is not a waivable rule.</returns>
    public static ConformanceRule? RuleOf(string code) => Waivable.TryGetValue(code, out var entry) ? entry.Rule : null;

    /// <summary>
    ///     Resolves the component text of a waiver that the caller states.
    /// </summary>
    /// <remarks>
    ///     The order is <c>subject</c>; <c>purl:</c> and a package URL; the local id of a decoration component; the
    ///     name of the component when exactly one component has it, ignoring letter case (for a NuGet package its id).
    ///     No wildcard exists: a text names one component or the waiver is an error.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="text">The component text, trimmed.</param>
    /// <param name="where">The location, for the diagnostics.</param>
    /// <param name="errors">Receives SBM4005 when nothing matches and SBM4009 when several components match.</param>
    /// <returns>The component, or null when an error was added.</returns>
    private static Component? ResolveOption(SbomModel model, string text, string where, List<SbomDiagnostic> errors)
    {
        Component? found;
        if (string.Equals(text, SubjectReference, StringComparison.Ordinal))
        {
            found = model.Subject;
            if (found == null)
            {
                errors.Add(DiagnosticCatalog.Create("SBM4005", "'subject' is used but the document has no subject", where));
            }

            return found;
        }

        if (text.StartsWith(PurlPrefix, StringComparison.Ordinal))
        {
            var purl = text.Substring(PurlPrefix.Length);
            if (!PackageUrl.TryParse(purl, out _))
            {
                errors.Add(DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, $"'{purl}' is not a valid package URL", where));
                return null;
            }

            var (key, candidates) = FindByPurl(model.Components.Values.Select(c => (c.Key, c.Purl)), purl);
            if (key != null)
            {
                return model.Components[key];
            }

            errors.Add(candidates.Count > 0
                ? DiagnosticCatalog.Create(DiagnosticCatalog.InvalidDecorationValue, AmbiguousPurl(text, candidates), where)
                : DiagnosticCatalog.Create("SBM4005", $"'{text}' matches no component of the document", where));
            return null;
        }

        // The id that a decoration gave to a component it added
        found = model.Components.Values.FirstOrDefault(c =>
            c.Properties.TryGetValue(DecorationEngine.IdProperty, out var id) && string.Equals(id, text, StringComparison.Ordinal));
        if (found != null)
        {
            return found;
        }

        var named = model.Components.Values.Where(c => string.Equals(c.Name, text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (named.Count == 1)
        {
            return named[0];
        }

        errors.Add(named.Count == 0
            ? DiagnosticCatalog.Create("SBM4005", $"'{text}' matches no component of the document", where)
            : DiagnosticCatalog.Create(
                DiagnosticCatalog.InvalidDecorationValue,
                $"'{text}' names {named.Count} components ({string.Join(", ", named.Select(Candidate).Order(StringComparer.Ordinal))}); " +
                "name one of them with its full purl: reference, including the qualifiers and the subpath",
                where));
        return null;
    }

    /// <summary>
    ///     Finds the element that a <c>purl:</c> reference of a waiver names.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The reference is compared as a whole: the canonical package URL that <see cref="PackageUrl"/> produces (the
    ///         type, namespace and name in the case that the type prescribes, the version, the qualifiers sorted by key and
    ///         the subpath), so two components that differ only in a qualifier or in the subpath are two components. A
    ///         full reference that matches exactly one element names it, whatever else shares its name and version.
    ///     </para>
    ///     <para>
    ///         A reference that states neither qualifiers nor a subpath may leave them out: it then names the element with
    ///         that base identity, but only when there is exactly one. When several elements share the base identity the
    ///         reference is ambiguous and names none of them, because a waiver applied to the first one that is found
    ///         could excuse the wrong component. A reference that states a qualifier or a subpath is never matched by the
    ///         base identity alone.
    ///     </para>
    /// </remarks>
    /// <param name="elements">The elements with their keys and package URL texts; a null or invalid purl matches nothing.</param>
    /// <param name="reference">The package URL of the reference, which parses.</param>
    /// <returns>
    ///     The key of the element that the reference names, or null with the package URL texts of the candidates when the
    ///     reference is ambiguous (empty when it matches nothing).
    /// </returns>
    public static (string? Key, IReadOnlyList<string> Candidates) FindByPurl(
        IEnumerable<(string Key, string? Purl)> elements,
        string reference)
    {
        var wanted = PackageUrl.Parse(reference);
        var parsed = new List<(string Key, string Text, PackageUrl Purl)>();
        foreach (var (key, text) in elements)
        {
            if (text != null && PackageUrl.TryParse(text, out var purl) && parsed.TrueForAll(p => p.Key != key))
            {
                parsed.Add((key, text, purl!));
            }
        }

        var exact = parsed.Where(p => string.Equals(p.Purl.Key, wanted.Key, StringComparison.Ordinal)).ToList();
        if (exact.Count == 1)
        {
            return (exact[0].Key, []);
        }

        var matches = exact;
        if (matches.Count == 0 && wanted.Qualifiers.Count == 0 && wanted.Subpath.Count == 0)
        {
            matches = [.. parsed.Where(p => PackageUrl.SameIdentity(p.Text, reference))];
            if (matches.Count == 1)
            {
                return (matches[0].Key, []);
            }
        }

        return (null, [.. matches.Select(m => m.Text).Order(StringComparer.Ordinal)]);
    }

    /// <summary>
    ///     Creates the text of the error for a <c>purl:</c> reference that several components match.
    /// </summary>
    /// <param name="reference">The reference as the caller wrote it.</param>
    /// <param name="candidates">The package URLs of the components that match.</param>
    /// <returns>The text, which names the candidates and the way out.</returns>
    public static string AmbiguousPurl(string reference, IReadOnlyList<string> candidates) =>
        $"'{reference}' matches {candidates.Count} components ({string.Join(", ", candidates)}); " +
        "use the full package URL with its qualifiers and subpath, or the decoration id of the component";

    /// <summary>
    ///     Describes a component as a candidate of an ambiguous reference.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>Its package URL, or its description when it has none.</returns>
    private static string Candidate(Component component) => component.Purl ?? ConformanceRule.Describe(component);

    /// <summary>
    ///     Parses a date that <see cref="ValidateOptions"/> already accepted.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The date.</returns>
    private static DateOnly ParseDate(string text) =>
        WaiverProperties.TryParseDate(text, out var date) ? date : throw new ArgumentException("not a date", nameof(text));

    /// <summary>
    ///     Builds the table of the waivable rules.
    /// </summary>
    /// <returns>The component-level rules of every profile by code, with the profile name.</returns>
    private static Dictionary<string, (string Profile, ConformanceRule Rule)> BuildWaivable()
    {
        var table = new Dictionary<string, (string Profile, ConformanceRule Rule)>(StringComparer.Ordinal);
        foreach (var (profile, rules) in new[]
                 {
                     (RuleEngine.Ntia2021, NtiaProfile.Rules),
                     (RuleEngine.Cisa2025, CisaProfile.Rules),
                     (RuleEngine.BsiTr03183, BsiProfile.Rules),
                 })
        {
            foreach (var rule in rules.Where(r => r.ComponentLevel))
            {
                table[rule.Code] = (profile, rule);
            }
        }

        return table;
    }
}
