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
using System.Text;

namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     One conformance waiver that a component records: the rule it excuses, why, who reviewed it and until when.
/// </summary>
/// <param name="Rule">The code of the waived rule, for example <c>SBM7001</c>.</param>
/// <param name="Reason">Why the finding is accepted, on one line; never empty.</param>
/// <param name="ReviewedBy">The person or team that reviewed the waiver, on one line, or null.</param>
/// <param name="Until">The last day (UTC, inclusive) on which the waiver holds, or null for a waiver that does not expire.</param>
internal sealed record WaiverRecord(string Rule, string Reason, string? ReviewedBy, DateOnly? Until);

/// <summary>
///     The codec of conformance waivers as component properties (issue 101): a waiver is recorded on the component it
///     excuses, so that every format that carries component properties carries the waiver.
/// </summary>
/// <remarks>
///     <para>
///         For a rule code <c>SBMnnnn</c> a component holds up to three properties: <c>sbommark:waiver:SBMnnnn</c> (the
///         reason, required), <c>sbommark:waiver:SBMnnnn:reviewed-by</c> and <c>sbommark:waiver:SBMnnnn:until</c>
///         (an ISO date <c>yyyy-MM-dd</c>). Because they are ordinary properties, the model ordering, the revision
///         digest and the CycloneDX writer and reader handle them without special code; the SPDX writer moves them to
///         package annotations.
///     </para>
///     <para>
///         The codec lives in the model layer so that decoration, conformance and the format readers and writers share
///         one definition. Reading is tolerant: a set of properties that is not a valid waiver (an unparsable date, a
///         rule that is no code, an empty reason) is not a waiver, so an SBOM that was edited by hand cannot crash a
///         check, and the finding that the waiver would have excused is reported. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class WaiverProperties
{
    /// <summary>
    ///     The prefix of every waiver property name.
    /// </summary>
    public const string Prefix = "sbommark:waiver:";

    /// <summary>
    ///     The suffix of the property that records the reviewer.
    /// </summary>
    public const string ReviewedBySuffix = ":reviewed-by";

    /// <summary>
    ///     The suffix of the property that records the expiry date.
    /// </summary>
    public const string UntilSuffix = ":until";

    /// <summary>
    ///     The format of an expiry date.
    /// </summary>
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>
    ///     The length of a rule code: <c>SBM</c> and four digits.
    /// </summary>
    private const int RuleLength = 7;

    /// <summary>
    ///     Checks whether a property name belongs to a waiver.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True when the name starts with <see cref="Prefix"/>.</returns>
    public static bool IsWaiverProperty(string name) => name.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>
    ///     Checks whether a text has the shape of a rule code: <c>SBM</c> and four digits.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True for a text such as <c>SBM7001</c>; the code is not checked against the catalog.</returns>
    public static bool IsRuleCode(string? text) =>
        text is { Length: RuleLength } &&
        text.StartsWith("SBM", StringComparison.Ordinal) &&
        text.Skip(3).All(c => c is >= '0' and <= '9');

    /// <summary>
    ///     Puts a text on one line: every run of white space, line breaks and other control characters becomes one space,
    ///     and the text is trimmed. The result is empty when nothing else is left.
    /// </summary>
    /// <param name="text">The text, from a caller or a property of a loaded document.</param>
    /// <returns>The text on one line.</returns>
    /// <remarks>
    ///     A waiver value is written into line-based places (the SPDX annotation comment and package comment, the
    ///     console summary and a Markdown cell), so it must not be able to start a line of its own.
    /// </remarks>
    public static string OneLine(string text)
    {
        var result = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = result.Length > 0;
            }
            else
            {
                if (pendingSpace)
                {
                    result.Append(' ');
                    pendingSpace = false;
                }

                result.Append(c);
            }
        }

        return result.ToString();
    }

    /// <summary>
    ///     Parses an expiry date strictly.
    /// </summary>
    /// <param name="text">The text, expected as <c>yyyy-MM-dd</c>.</param>
    /// <param name="date">The date when successful.</param>
    /// <returns>True when the text is a real calendar date in exactly that form.</returns>
    public static bool TryParseDate(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>
    ///     Formats an expiry date.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <returns>The date as <c>yyyy-MM-dd</c>.</returns>
    public static string FormatDate(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    /// <summary>
    ///     Gets the name of the property that holds the reason of the waiver of a rule.
    /// </summary>
    /// <param name="rule">The rule code.</param>
    /// <returns>The property name.</returns>
    public static string ReasonName(string rule) => Prefix + rule;

    /// <summary>
    ///     Reads the waivers that a component records.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The waivers, ordered by rule code; a set of properties that is not a valid waiver is left out.</returns>
    public static IReadOnlyList<WaiverRecord> Read(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        var result = new List<WaiverRecord>();

        // The properties are sorted by name, so the waivers come out sorted by rule code
        foreach (var (name, value) in component.Properties.Where(p => IsWaiverProperty(p.Key)))
        {
            var rule = name.Substring(Prefix.Length);
            if (!IsRuleCode(rule))
            {
                continue;
            }

            var reason = OneLine(value);
            if (reason.Length == 0)
            {
                continue;
            }

            // A date that cannot be read makes the whole waiver invalid: failing safe keeps the finding
            DateOnly? until = null;
            if (component.Properties.TryGetValue(name + UntilSuffix, out var untilText))
            {
                if (!TryParseDate(untilText, out var date))
                {
                    continue;
                }

                until = date;
            }

            var reviewer = component.Properties.TryGetValue(name + ReviewedBySuffix, out var reviewedBy) ? OneLine(reviewedBy) : string.Empty;
            result.Add(new WaiverRecord(rule, reason, reviewer.Length == 0 ? null : reviewer, until));
        }

        return result;
    }

    /// <summary>
    ///     Records a waiver on a component, replacing the waiver of the same rule when there is one.
    /// </summary>
    /// <param name="component">The component; its properties are changed.</param>
    /// <param name="waiver">The waiver, whose reason and reviewer are already on one line.</param>
    public static void Write(Component component, WaiverRecord waiver)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(waiver);
        var name = ReasonName(waiver.Rule);
        component.Properties[name] = waiver.Reason;
        SetOrRemove(component, name + ReviewedBySuffix, waiver.ReviewedBy);
        SetOrRemove(component, name + UntilSuffix, waiver.Until is { } until ? FormatDate(until) : null);
    }

    /// <summary>
    ///     Sets a property, or removes it when the value is null.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value, or null to remove the property.</param>
    private static void SetOrRemove(Component component, string name, string? value)
    {
        if (value == null)
        {
            component.Properties.Remove(name);
        }
        else
        {
            component.Properties[name] = value;
        }
    }
}
