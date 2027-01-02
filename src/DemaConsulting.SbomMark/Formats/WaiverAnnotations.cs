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
using System.Text.Json;
using System.Text.Json.Nodes;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Writes and reads the conformance waivers of a component as SPDX package annotations (issue 101).
/// </summary>
/// <remarks>
///     <para>
///         SPDX has no component property, and an annotation is the element that records who reviewed a package and when.
///         The writer therefore records each waiver as one <c>REVIEW</c> annotation of the package: the annotator is
///         <c>Person: &lt;reviewed-by&gt;</c> when a reviewer is recorded and <c>Tool: SbomMark</c> otherwise, the date is
///         the creation time of the SBOM, and the comment holds the <c>name=value</c> lines of the waiver, the same line
///         convention that the package comment uses for the other <c>sbommark:*</c> data (see
///         <see cref="WaiverProperties"/>). The reader takes the data from the comment lines only, never from the
///         annotator or the date, so the round trip is exact; it accepts an annotation as a recorded waiver only when the
///         annotation has the form that the writer emits (see <see cref="Extract"/>).
///     </para>
///     <para>
///         The reader separates the waiver annotations from the others before the annotations are counted as unmapped
///         data and kept in the extension bag, so foreign annotations are counted, kept and restored exactly as before;
///         the writer appends the waiver annotations after the restored ones. A waiver line in a package comment is not
///         a recorded waiver: it stays an unmapped comment line. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class WaiverAnnotations
{
    /// <summary>
    ///     The SPDX annotation type of a waiver.
    /// </summary>
    private const string AnnotationType = "REVIEW";

    /// <summary>
    ///     The annotator of a waiver that records no reviewer.
    /// </summary>
    private const string ToolAnnotator = "Tool: SbomMark";

    /// <summary>
    ///     The annotation date of a document that has no creation time.
    /// </summary>
    private const string UnknownDate = "1970-01-01T00:00:00Z";

    /// <summary>
    ///     The format of an SPDX annotation date.
    /// </summary>
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <summary>
    ///     The prefixes of an SPDX annotator.
    /// </summary>
    private static readonly string[] AnnotatorPrefixes = ["Tool:", "Person:", "Organization:"];

    /// <summary>
    ///     Moves the recorded waiver annotations of a package into the properties of its component.
    /// </summary>
    /// <remarks>
    ///     An annotation is a recorded waiver only when it has the form that the writer emits: the type <c>REVIEW</c>, an
    ///     annotator that is a <c>Tool:</c>, <c>Person:</c> or <c>Organization:</c> with a name, an annotation date in the
    ///     SPDX form <c>yyyy-MM-ddTHH:mm:ssZ</c>, and a comment that holds one complete waiver and nothing else: only
    ///     waiver lines of one rule, among them the reason line <c>sbommark:waiver:SBMnnnn=...</c> with a reason that is
    ///     not empty. Any other annotation, for example an <c>OTHER</c> annotation whose comment happens to start with the
    ///     waiver prefix, or a <c>REVIEW</c> annotation whose waiver is incomplete (no reason) or whose comment mixes
    ///     waiver lines with other lines, stays an ordinary foreign annotation: it is counted, kept and restored as before. A second annotation for a rule that the
    ///     component already records is ignored when it says the same and is a conflict (SBM1108) otherwise: the first
    ///     stays the recorded waiver, and the conflicting annotation is kept as a foreign one, so that nothing is lost.
    /// </remarks>
    /// <param name="source">
    ///     The SPDX package; the waiver annotations are removed from its annotations (the list becomes null when none is
    ///     left), so that the other annotations are counted and kept as before.
    /// </param>
    /// <param name="component">The component that receives the waiver properties.</param>
    /// <param name="diagnostics">Receives SBM1108 for each conflicting annotation.</param>
    public static void Extract(SpdxJsonPackage source, Component component, DiagnosticList diagnostics)
    {
        if (source.Annotations is not { Count: > 0 } annotations)
        {
            return;
        }

        var others = new List<JsonElement>();
        foreach (var annotation in annotations)
        {
            if (TryReadRecord(annotation) is not { } record)
            {
                others.Add(annotation);
                continue;
            }

            var conflicts = Conflicts(component, record);
            if (conflicts.Count == 0)
            {
                foreach (var (name, value) in record)
                {
                    component.Properties[name] = value;
                }
            }
            else
            {
                others.Add(annotation);
                foreach (var rule in conflicts)
                {
                    diagnostics.Add("SBM1108", component.Name + " " + rule);
                }
            }
        }

        source.Annotations = others.Count > 0 ? others : null;
    }

    /// <summary>
    ///     Appends one annotation per waiver of a component to an SPDX package.
    /// </summary>
    /// <param name="target">The SPDX package being written; its annotations are extended, or created when there are none.</param>
    /// <param name="component">The component, whose waiver properties are written.</param>
    /// <param name="created">The creation time of the SBOM, used as the date of the annotations, or null.</param>
    public static void Append(SpdxJsonPackage target, Component component, DateTimeOffset? created)
    {
        var waivers = component.Properties
            .Where(p => WaiverProperties.IsWaiverProperty(p.Key))
            .GroupBy(p => p.Key.Substring(WaiverProperties.Prefix.Length).Split(':')[0], StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();
        if (waivers.Count == 0)
        {
            return;
        }

        var date = created is { } time
            ? time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)
            : UnknownDate;
        target.Annotations ??= [];
        foreach (var waiver in waivers)
        {
            // A value from a hand-edited document can hold line breaks; each value goes onto its own single line, or it
            // would split the comment and start lines of its own
            var lines = waiver.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + WaiverProperties.OneLine(p.Value));
            var reviewer = component.Properties.TryGetValue(WaiverProperties.Prefix + waiver.Key + WaiverProperties.ReviewedBySuffix, out var who)
                ? WaiverProperties.OneLine(who)
                : string.Empty;
            var annotation = new JsonObject
            {
                ["annotationType"] = AnnotationType,
                ["annotator"] = reviewer.Length > 0 ? "Person: " + reviewer : ToolAnnotator,
                ["annotationDate"] = date,
                ["comment"] = string.Join("\n", lines),
            };
            target.Annotations.Add(BagJson.Element(annotation.ToJsonString()));
        }
    }

    /// <summary>
    ///     Gets a string member of an annotation.
    /// </summary>
    /// <param name="annotation">The annotation element.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The value, or null when the element is not an object with a string member of that name.</returns>
    private static string? StringOf(JsonElement annotation, string name) =>
        annotation.ValueKind == JsonValueKind.Object &&
        annotation.TryGetProperty(name, out var member) &&
        member.ValueKind == JsonValueKind.String
            ? member.GetString()
            : null;

    /// <summary>
    ///     Checks whether an annotator is an SPDX actor: <c>Tool:</c>, <c>Person:</c> or <c>Organization:</c> with a name.
    /// </summary>
    /// <param name="annotator">The annotator text, or null.</param>
    /// <returns>True for a valid annotator.</returns>
    private static bool IsAnnotator(string? annotator) =>
        annotator != null &&
        AnnotatorPrefixes.Any(prefix =>
            annotator.StartsWith(prefix, StringComparison.Ordinal) && annotator.Substring(prefix.Length).Trim().Length > 0);

    /// <summary>
    ///     Reads an annotation as a recorded waiver.
    /// </summary>
    /// <param name="annotation">The annotation element.</param>
    /// <returns>
    ///     The waiver properties of the comment, by name; null when the annotation is not of the recorded form (see
    ///     <see cref="Extract"/>) or its comment is not one complete waiver.
    /// </returns>
    private static SortedDictionary<string, string>? TryReadRecord(JsonElement annotation)
    {
        if (StringOf(annotation, "annotationType") != AnnotationType ||
            !IsAnnotator(StringOf(annotation, "annotator")) ||
            !DateTimeOffset.TryParseExact(
                StringOf(annotation, "annotationDate"),
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out _) ||
            StringOf(annotation, "comment") is not { } comment)
        {
            return null;
        }

        // Every line of the comment must be a waiver line; a line of any other kind makes the annotation foreign data
        var properties = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in comment.Replace("\r\n", "\n").Split('\n'))
        {
            var equals = line.IndexOf('=');
            if (equals <= 0 || !WaiverProperties.IsWaiverProperty(line.Substring(0, equals)))
            {
                return null;
            }

            properties[line.Substring(0, equals)] = line.Substring(equals + 1);
        }

        return IsCompleteWaiver(properties) ? properties : null;
    }

    /// <summary>
    ///     Checks that the properties of a comment are one complete waiver in the form that the writer emits.
    /// </summary>
    /// <param name="properties">The waiver properties of the comment, by name.</param>
    /// <returns>
    ///     True when all properties belong to one rule whose code is a rule code and whose reason property has a reason
    ///     that is not empty; false for an incomplete or invalid waiver, which is not a recorded waiver.
    /// </returns>
    private static bool IsCompleteWaiver(SortedDictionary<string, string> properties)
    {
        // The writer emits one annotation per rule, so all properties name the same rule
        var rules = properties.Keys.Select(RuleOf).Distinct(StringComparer.Ordinal).ToList();
        return rules.Count == 1 &&
               WaiverProperties.IsRuleCode(rules[0]) &&
               properties.TryGetValue(WaiverProperties.ReasonName(rules[0]), out var reason) &&
               WaiverProperties.OneLine(reason).Length > 0;
    }

    /// <summary>
    ///     Finds the rules for which a record says something else than the component already records.
    /// </summary>
    /// <param name="component">The component with the waivers read so far.</param>
    /// <param name="record">The properties of one annotation.</param>
    /// <returns>The codes of the conflicting rules; empty when the record is new or repeats what is recorded.</returns>
    private static List<string> Conflicts(Component component, SortedDictionary<string, string> record)
    {
        var rules = new List<string>();
        foreach (var rule in record.GroupBy(p => RuleOf(p.Key), StringComparer.Ordinal))
        {
            var recorded = component.Properties.Where(p => WaiverProperties.IsWaiverProperty(p.Key) && RuleOf(p.Key) == rule.Key).ToList();
            var same = recorded.Count == rule.Count() &&
                       rule.All(p => component.Properties.TryGetValue(p.Key, out var value) && value == p.Value);
            if (recorded.Count > 0 && !same)
            {
                rules.Add(rule.Key);
            }
        }

        return rules;
    }

    /// <summary>
    ///     Gets the rule code of a waiver property name.
    /// </summary>
    /// <param name="name">The property name, which starts with the waiver prefix.</param>
    /// <returns>The text between the prefix and the next colon.</returns>
    private static string RuleOf(string name) => name.Substring(WaiverProperties.Prefix.Length).Split(':')[0];
}
