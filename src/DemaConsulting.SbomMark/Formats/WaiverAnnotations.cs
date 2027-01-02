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
///         annotator or the date, so the round trip is exact.
///     </para>
///     <para>
///         The reader separates the waiver annotations from the others before the annotations are counted as unmapped
///         data and kept in the extension bag, so foreign annotations are counted, kept and restored exactly as before;
///         the writer appends the waiver annotations after the restored ones. A waiver line in a package comment is
///         still read as a property. Stateless and thread-safe.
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
    ///     Moves the waiver annotations of a package into the properties of its component.
    /// </summary>
    /// <param name="source">
    ///     The SPDX package; the waiver annotations are removed from its annotations (the list becomes null when none is
    ///     left), so that the other annotations are counted and kept as before.
    /// </param>
    /// <param name="component">The component that receives the waiver properties.</param>
    public static void Extract(SpdxJsonPackage source, Component component)
    {
        if (source.Annotations is not { Count: > 0 } annotations)
        {
            return;
        }

        var others = new List<JsonElement>();
        foreach (var annotation in annotations)
        {
            if (CommentOf(annotation) is { } comment && comment.StartsWith(WaiverProperties.Prefix, StringComparison.Ordinal))
            {
                ReadLines(comment, component);
            }
            else
            {
                others.Add(annotation);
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
            var lines = waiver.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value);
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
    ///     Gets the comment of an annotation.
    /// </summary>
    /// <param name="annotation">The annotation element.</param>
    /// <returns>The comment, or null when the element is not an object with a string comment.</returns>
    private static string? CommentOf(JsonElement annotation) =>
        annotation.ValueKind == JsonValueKind.Object &&
        annotation.TryGetProperty("comment", out var comment) &&
        comment.ValueKind == JsonValueKind.String
            ? comment.GetString()
            : null;

    /// <summary>
    ///     Reads the <c>name=value</c> lines of a waiver comment into the properties of a component.
    /// </summary>
    /// <param name="comment">The comment.</param>
    /// <param name="component">The component.</param>
    private static void ReadLines(string comment, Component component)
    {
        foreach (var line in comment.Replace("\r\n", "\n").Split('\n'))
        {
            var equals = line.IndexOf('=');
            if (equals > 0 && WaiverProperties.IsWaiverProperty(line.Substring(0, equals)))
            {
                component.Properties[line.Substring(0, equals)] = line.Substring(equals + 1);
            }
        }
    }
}
