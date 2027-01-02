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
///     A waiver that excuses a failing component, with the component.
/// </summary>
/// <param name="Component">The component that the waiver is recorded on.</param>
/// <param name="Waiver">The waiver.</param>
internal sealed record WaiverMatch(Component Component, WaiverRecord Waiver);

/// <summary>
///     The failing components of one rule after the recorded waivers were applied.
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
///     recorded waivers against the failing components of a rule.
/// </summary>
/// <remarks>
///     <para>
///         A waiver is recorded on the component it excuses as properties (see <see cref="WaiverProperties"/>), so the
///         evaluation reads waivers from the model only: a waiver of the run (decoration or option) and a waiver that a
///         loaded SBOM carries are treated alike, which is what makes <c>check</c> agree with <c>generate</c>.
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
    ///     Validates the waivers that the caller states in the generation options, before anything is generated.
    /// </summary>
    /// <param name="waivers">The waivers; null elements are reported.</param>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4009 for a missing rule, component or reason, a rule that cannot be waived, a blank reviewer or
    ///     an expiry that is not a date, and with SBM4006 for two waivers of one rule and component; every problem is
    ///     reported.
    /// </exception>
    public static void ValidateOptions(IReadOnlyList<SbomWaiver?> waivers)
    {
        var errors = new List<SbomDiagnostic>();
        var seen = new HashSet<(string Rule, string Component)>();
        for (var index = 0; index < waivers.Count; index++)
        {
            var where = $"SbomGenerationOptions.Waivers[{index}]";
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
    /// <exception cref="SbomException">
    ///     Thrown with SBM4005 when a component is not found, SBM4009 when a name is shared by several components, and
    ///     SBM4006 when a component already has a waiver of the rule (from a decoration, or from another option); the
    ///     model is unchanged then.
    /// </exception>
    public static void ApplyOptions(SbomModel model, IReadOnlyList<SbomWaiver> waivers)
    {
        var errors = new List<SbomDiagnostic>();
        var planned = new List<(Component Component, WaiverRecord Record)>();
        for (var index = 0; index < waivers.Count; index++)
        {
            var waiver = waivers[index];
            var where = $"SbomGenerationOptions.Waivers[{index}]";
            var component = ResolveOption(model, waiver.Component.Trim(), where, errors);
            if (component == null)
            {
                continue;
            }

            var record = new WaiverRecord(
                waiver.Rule.Trim(),
                WaiverProperties.OneLine(waiver.Reason),
                waiver.ReviewedBy == null ? null : WaiverProperties.OneLine(waiver.ReviewedBy),
                waiver.Until == null ? null : ParseDate(waiver.Until));
            if (planned.Exists(p => p.Component == component && p.Record.Rule == record.Rule) ||
                Conflicts(component, record))
            {
                errors.Add(DiagnosticCatalog.Create(
                    "SBM4006",
                    $"{record.Rule} is already waived for '{ConformanceRule.Describe(component)}'",
                    where));
                continue;
            }

            planned.Add((component, record));
        }

        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }

        foreach (var (component, record) in planned)
        {
            WaiverProperties.Write(component, record);
        }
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
    ///     Splits the failing components of a rule by the waivers that they record.
    /// </summary>
    /// <param name="rule">The component-level rule.</param>
    /// <param name="failing">The components that fail the rule.</param>
    /// <param name="asOf">The date of the creation of the SBOM, or null when it has none.</param>
    /// <returns>The components whose finding stays, the waived ones and those whose waiver has expired.</returns>
    public static WaiverSplit Split(ConformanceRule rule, IReadOnlyList<Component> failing, DateOnly? asOf)
    {
        var active = new List<Component>();
        var waived = new List<WaiverMatch>();
        var expired = new List<WaiverMatch>();
        foreach (var component in failing)
        {
            // A waiver is looked up by rule code; a component records at most one waiver of a rule
            var waiver = WaiverProperties.Read(component).FirstOrDefault(w => w.Rule == rule.Code);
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
