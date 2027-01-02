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

using System.Text;
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Reporting;

/// <summary>
///     Renders the neutral model as the Markdown dependency report and as the version-free third-party notices
///     (decision D25).
/// </summary>
/// <remarks>
///     <para>
///         Both documents are deterministic: rows are sorted by name and then version in ordinal order, groups by
///         their key, line endings are LF, and nothing depends on the clock or the culture. Whether a component is
///         direct comes from the dependency graph: the components that the subject depends on or contains, looking
///         through first-party components. Whether it ships comes from the scopes of the edges that reach it.
///     </para>
///     <para>
///         Stateless and thread-safe; the model is only read.
///     </para>
/// </remarks>
internal static class MarkdownReporter
{
    /// <summary>
    ///     The title of the dependency report when the caller gives none.
    /// </summary>
    private const string DefaultReportTitle = "Dependency Report";

    /// <summary>
    ///     The title of the notices when the caller gives none.
    /// </summary>
    private const string DefaultNoticesTitle = "Third-Party Notices";

    /// <summary>
    ///     The maximum number of component names listed in the unknown-completeness note.
    /// </summary>
    private const int MaxListedNames = 10;

    /// <summary>
    ///     The address of the license pages of the SPDX license list; it is a fixed, well-known address and not a
    ///     configuration value.
    /// </summary>
#pragma warning disable S1075 // a fixed public address, by design
    private const string SpdxLicenseUrlPrefix = "https://spdx.org/licenses/";
#pragma warning restore S1075

    /// <summary>
    ///     Renders the dependency report.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="writer">The writer that receives the Markdown.</param>
    /// <param name="options">The report options.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the heading depth is not 1 to 6.</exception>
    public static void WriteDependencyReport(SbomModel model, TextWriter writer, SbomReportOptions options)
    {
        var depth = CheckDepth(options.Depth);
        var graph = new ReportGraph(model);
        var subject = model.Subject;
        var scoped = graph.Components
            .Where(c => options.Dependencies == SbomReportDependencies.All || graph.IsDirect(c))
            .Where(c => !options.ThirdPartyOnly || !graph.IsFirstParty(c))
            .ToList();
        var shipped = scoped.Where(c => !graph.IsBuildOnly(c)).ToList();
        var buildOnly = scoped.Where(graph.IsBuildOnly).ToList();

        var text = new StringBuilder();
        text.Append(Heading(depth, options.Title ?? DefaultReportTitle)).Append('\n');

        // The summary states what the lists hold and which components have unknown dependencies
        var which = options.Dependencies == SbomReportDependencies.All ? "direct and transitive" : "direct";
        var summary = subject == null
            ? $"This report lists the {which} components of the SBOM: {Count(shipped.Count, "shipped")}"
            : $"This report lists the {which} dependencies of {MarkdownText.Inline(subject.Name)}{VersionSuffix(subject.Version)}: {Count(shipped.Count, "shipped")}";
        summary += options.IncludeBuildDependencies
            ? $" and {Count(buildOnly.Count, "build-time or development-only")}."
            : ".";
        text.Append(Wrap(summary, string.Empty)).Append('\n');
        var unknown = scoped.Where(c => c.DependencyCompleteness == Completeness.Unknown).Select(c => c.Name)
            .Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (unknown.Count > 0)
        {
            var listed = string.Join(", ", unknown.Take(MaxListedNames).Select(MarkdownText.Inline));
            var note = "The dependencies of " + listed +
                       (unknown.Count > MaxListedNames ? $" and {unknown.Count - MaxListedNames} more" : string.Empty) +
                       (unknown.Count == 1 ? " is unknown." : " are unknown.");
            text.Append('\n').Append(Wrap(note, string.Empty)).Append('\n');
        }

        WriteSection(text, depth + 1, "Shipped Components", shipped, options.GroupBy, string.Empty, "No shipped dependencies are listed.", options.IncludePurl);
        if (options.IncludeBuildDependencies)
        {
            WriteSection(
                text,
                depth + 1,
                "Build-Time and Development Dependencies",
                buildOnly,
                options.GroupBy,
                " (build-time)",
                "No build-time or development-only dependencies are listed.",
                options.IncludePurl);
        }

        writer.Write(Finish(text));
    }

    /// <summary>
    ///     Renders the third-party notices.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="writer">The writer that receives the Markdown.</param>
    /// <param name="options">The notices options.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the heading depth is not 1 to 6.</exception>
    public static void WriteThirdPartyNotices(SbomModel model, TextWriter writer, SbomNoticesOptions options)
    {
        var depth = CheckDepth(options.Depth);
        var graph = new ReportGraph(model);
        var redistributed = graph.Components.Where(graph.IsRedistributed).Where(c => !graph.IsFirstParty(c))
            .OrderBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.Key, StringComparer.Ordinal).ToList();

        var text = new StringBuilder();
        text.Append(Heading(depth, options.Title ?? DefaultNoticesTitle)).Append('\n');
        if (redistributed.Count == 0)
        {
            text.Append("This package does not redistribute any third-party components.\n");
            writer.Write(Finish(text));
            return;
        }

        text.Append("This package redistributes the third-party components listed below. The exact versions are in\n");
        text.Append("the SBOMs embedded in the package (`_manifest/`).\n\n");

        // One entry per component, by name, without a version
        text.Append(Heading(depth + 1, "Components")).Append('\n');
        foreach (var component in redistributed)
        {
            var item = "- **" + MarkdownText.Inline(component.Name) + "**: " + MarkdownText.Inline(LicenseText(component));
            if (component.Copyright is { } copyright && copyright.Trim().Length > 0)
            {
                item += ". " + MarkdownText.Inline(copyright);
            }

            text.Append(Wrap(item, "  ")).Append('\n');
        }

        text.Append('\n');
        WriteLicenseTexts(text, depth + 1, model, redistributed);
        WriteUpstreamNotices(text, depth + 1, redistributed);
        writer.Write(Finish(text));
    }

    /// <summary>
    ///     Renders untrusted text as a fenced code block that the text cannot terminate: the fence is longer than any
    ///     run of backticks in the text (the CommonMark rule), and at least three backticks.
    /// </summary>
    /// <param name="content">The text of the block.</param>
    /// <returns>The block, ending with a line feed.</returns>
    internal static string Fenced(string content)
    {
        // The output is LF-only: CRLF and bare CR in the untrusted text become LF
        content = content.Replace("\r\n", "\n").Replace('\r', '\n');
        var longest = 0;
        var run = 0;
        foreach (var character in content)
        {
            run = character == '`' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        var fence = new string('`', Math.Max(3, longest + 1));
        return fence + "text\n" + content + "\n" + fence + "\n";
    }

    /// <summary>
    ///     Wraps a paragraph at 120 columns on spaces; continuation lines start with the given indent.
    /// </summary>
    /// <param name="text">The paragraph on one line.</param>
    /// <param name="indent">The indent of the continuation lines.</param>
    /// <returns>The wrapped paragraph without a trailing line feed.</returns>
    private static string Wrap(string text, string indent)
    {
        const int width = 120;
        var result = new StringBuilder();
        var line = new StringBuilder();
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > width)
            {
                result.Append(line).Append('\n');
                line.Clear().Append(indent);
            }

            line.Append(line.Length > 0 && line.ToString() != indent ? " " : string.Empty).Append(word);
        }

        return result.Append(line).ToString();
    }

    /// <summary>
    ///     Ends a document with exactly one line feed.
    /// </summary>
    /// <param name="text">The document text.</param>
    /// <returns>The text without trailing line feeds, then one line feed.</returns>
    private static string Finish(StringBuilder text) => text.ToString().TrimEnd('\n') + "\n";

    /// <summary>
    ///     Checks the heading depth.
    /// </summary>
    /// <param name="depth">The depth.</param>
    /// <returns>The depth.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the depth is not 1 to 6.</exception>
    private static int CheckDepth(int depth) =>
        depth is >= 1 and <= 6
            ? depth
            : throw new ArgumentOutOfRangeException(nameof(depth), depth, "The heading depth must be 1 to 6.");

    /// <summary>
    ///     Renders a heading line; a depth above 6 is rendered at 6.
    /// </summary>
    /// <param name="depth">The depth.</param>
    /// <param name="title">The heading text.</param>
    /// <returns>The heading line followed by a blank line.</returns>
    private static string Heading(int depth, string title) => MarkdownText.Heading(depth, title);

    /// <summary>
    ///     Renders a count with its noun.
    /// </summary>
    /// <param name="count">The count.</param>
    /// <param name="adjective">The adjective that describes the components.</param>
    /// <returns>For example <c>1 shipped component</c> or <c>3 shipped components</c>.</returns>
    private static string Count(int count, string adjective) => count + " " + adjective + (count == 1 ? " component" : " components");

    /// <summary>
    ///     Renders a version for the summary.
    /// </summary>
    /// <param name="version">The version, or null.</param>
    /// <returns>A space and the version, or an empty string.</returns>
    private static string VersionSuffix(string? version) => string.IsNullOrEmpty(version) ? string.Empty : " " + MarkdownText.Inline(version);

    /// <summary>
    ///     Writes one section of the dependency report.
    /// </summary>
    /// <param name="text">The output.</param>
    /// <param name="depth">The heading depth of the section.</param>
    /// <param name="title">The section title.</param>
    /// <param name="components">The components of the section.</param>
    /// <param name="grouping">The grouping.</param>
    /// <param name="groupSuffix">The suffix of the group headings, which keeps them unique across sections.</param>
    /// <param name="emptyText">The text for an empty section.</param>
    /// <param name="includePurl">True to add the Purl column to the tables.</param>
    private static void WriteSection(
        StringBuilder text,
        int depth,
        string title,
        List<Component> components,
        SbomReportGrouping grouping,
        string groupSuffix,
        string emptyText,
        bool includePurl)
    {
        text.Append('\n').Append(Heading(depth, title)).Append('\n');
        if (components.Count == 0)
        {
            text.Append(emptyText).Append('\n');
            return;
        }

        if (grouping == SbomReportGrouping.None)
        {
            WriteTable(text, components, includePurl, SbomReportGrouping.None);
            return;
        }

        var groups = components
            .GroupBy(c => grouping == SbomReportGrouping.License ? LicenseText(c) : c.Supplier?.Name ?? "(no supplier)",
                StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal);
        foreach (var group in groups)
        {
            text.Append(Heading(depth + 1, group.Key + groupSuffix)).Append('\n');
            WriteTable(text, group.ToList(), includePurl, grouping);
            text.Append('\n');
        }

        // The groups end with a blank line already
        text.Length -= 1;
    }

    /// <summary>
    ///     Writes a table of components.
    /// </summary>
    /// <param name="text">The output.</param>
    /// <param name="components">The components, which are sorted here.</param>
    /// <param name="includePurl">True to add the Purl column.</param>
    /// <param name="grouping">The grouping of the section; the column of the grouped-by field is left out (decision D66).</param>
    private static void WriteTable(StringBuilder text, List<Component> components, bool includePurl, SbomReportGrouping grouping)
    {
        // One column list drives the header, the separator, and the cells, so they cannot disagree
        var columns = new List<(string Header, Func<Component, string> Cell)>
        {
            ("Name", c => Cell(c.Name)),
            ("Version", c => Cell(c.Version)),
        };
        if (grouping != SbomReportGrouping.License)
        {
            columns.Add(("License", c => Cell(LicenseText(c))));
        }

        if (grouping != SbomReportGrouping.Supplier)
        {
            columns.Add(("Supplier", c => Cell(c.Supplier?.Name)));
        }

        if (includePurl)
        {
            columns.Add(("Purl", c => MarkdownText.CodeSpan(c.Purl?.ToString(), inTableCell: true)));
        }

        text.Append("| ").Append(string.Join(" | ", columns.Select(c => c.Header))).Append(" |\n");
        text.Append("| ").Append(string.Join(" | ", columns.Select(_ => "---"))).Append(" |\n");
        foreach (var component in components
                     .OrderBy(c => c.Name, StringComparer.Ordinal)
                     .ThenBy(c => c.Version, StringComparer.Ordinal)
                     .ThenBy(c => c.Key, StringComparer.Ordinal))
        {
            text.Append("| ").Append(string.Join(" | ", columns.Select(c => c.Cell(component)))).Append(" |\n");
        }
    }

    /// <summary>
    ///     Writes the license texts of the notices: each distinct text once, with the components that use it.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The components of one license identifier are grouped by the text that they use: the text that a component
    ///         has of its own for a listed license, or the text of the license (the extracted text of a
    ///         <c>LicenseRef-</c>, the standard text of a listed license, or the link to the license list) for the
    ///         others. Components with an identical text are one group, so each distinct text is printed once
    ///         (decision D84).
    ///     </para>
    ///     <para>
    ///         The text of the old shape (an entry under the bare identifier, which SbomMark 0.4.0 wrote for a whole
    ///         identifier) says nothing about the component it belongs to, so it is never given to one: it is printed
    ///         once under its identifier as not attributed to a component, and the components that use the
    ///         identifier keep the text of the license.
    ///     </para>
    ///     <para>
    ///         The heading is the identifier when it has one group, so a document without per-component texts reads as
    ///         it always did; with several groups it adds the component names, or the note for the old text. The groups
    ///         are ordered by their first component name in ordinal order, the old text last.
    ///     </para>
    /// </remarks>
    /// <param name="text">The output.</param>
    /// <param name="depth">The heading depth of the section.</param>
    /// <param name="model">The model, for the extracted license texts.</param>
    /// <param name="components">The redistributed components.</param>
    private static void WriteLicenseTexts(StringBuilder text, int depth, SbomModel model, List<Component> components)
    {
        // Identifier to the components that use it, over every license identifier and every exception identifier of
        // every expression: the exception of a WITH expression is part of the terms of the license (decision D25)
        var licenses = TextGroupsOf(model, components);
        var exceptions = UsersOf(components, exceptions: true);
        if (licenses.Count + exceptions.Count == 0)
        {
            return;
        }

        text.Append(Heading(depth, "License Texts")).Append('\n');
        foreach (var pair in licenses)
        {
            foreach (var group in pair.Value)
            {
                var title = pair.Key;
                if (pair.Value.Count > 1)
                {
                    title += group.Users.Count == 0
                        ? " (text not attributed to a component)"
                        : " (" + string.Join(", ", group.Users) + ")";
                }

                WriteTermText(text, depth + 1, title, pair.Key, group.Users, group.Body, "license");
            }
        }

        foreach (var pair in exceptions)
        {
            WriteTermText(text, depth + 1, pair.Key, pair.Key, pair.Value, StandardLicenseTexts.FindException(pair.Key), "license exception");
        }
    }

    /// <summary>
    ///     The components that use one text of a license in the notices.
    /// </summary>
    /// <param name="Users">The names of the components in ordinal order; empty for the text of the old shape.</param>
    /// <param name="Body">The text, or null when the notices link the license list instead.</param>
    private sealed record TextGroup(SortedSet<string> Users, string? Body);

    /// <summary>
    ///     Groups the components of each license identifier by the text that they use.
    /// </summary>
    /// <param name="model">The model, for the texts.</param>
    /// <param name="components">The redistributed components.</param>
    /// <returns>The identifiers in ordinal order, each with its groups in the order of the notices.</returns>
    private static SortedDictionary<string, List<TextGroup>> TextGroupsOf(SbomModel model, List<Component> components)
    {
        // Identifier to the group key to the users: the key is the entry that holds the text of a component, or the empty
        // key for the components that use the text of the license itself
        var grouped = new SortedDictionary<string, SortedDictionary<string, SortedSet<string>>>(StringComparer.Ordinal);
        foreach (var component in components)
        {
            foreach (var id in TermIds(component, exceptions: false))
            {
                var key = !id.StartsWith(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal) &&
                          model.GetLicenseText(component, id) != null
                    ? component.Properties[SbomModel.LicenseTextProperty]
                    : string.Empty;
                if (!grouped.TryGetValue(id, out var byKey))
                {
                    byKey = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
                    grouped[id] = byKey;
                }

                if (!byKey.TryGetValue(key, out var names))
                {
                    names = [with(StringComparer.Ordinal)];
                    byKey[key] = names;
                }

                names.Add(component.Name);
            }
        }

        var result = new SortedDictionary<string, List<TextGroup>>(StringComparer.Ordinal);
        foreach (var (id, byKey) in grouped)
        {
            // The groups in order of their first user, then of their key, so that the order does not depend on the hash
            var groups = new List<TextGroup>();
            foreach (var (key, names) in byKey.OrderBy(p => p.Value.Min, StringComparer.Ordinal).ThenBy(p => p.Key, StringComparer.Ordinal))
            {
                string? body;
                if (key.Length > 0)
                {
                    body = model.ExtractedLicenses[key].Text!.Trim();
                }
                else if (id.StartsWith(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal) &&
                         model.ExtractedLicenses.TryGetValue(id, out var extracted) &&
                         extracted.Text?.Trim() is { Length: > 0 } packageText)
                {
                    body = packageText;
                }
                else
                {
                    body = StandardLicenseTexts.Find(id);
                }

                groups.Add(new TextGroup(names, body));
            }

            // The text of the old shape goes last, attributed to nobody
            if (!id.StartsWith(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal) &&
                model.ExtractedLicenses.TryGetValue(id, out var unattributed) &&
                unattributed.Text?.Trim() is { Length: > 0 } unattributedText)
            {
                groups.Add(new TextGroup([with(StringComparer.Ordinal)], unattributedText));
            }

            result[id] = groups;
        }

        return result;
    }

    /// <summary>
    ///     Writes the subsection of one license or exception of the notices: the text (or a link to the SPDX License
    ///     List page when the library has none) and the components that use it.
    /// </summary>
    /// <param name="text">The output.</param>
    /// <param name="depth">The heading depth of the subsection.</param>
    /// <param name="title">The heading of the subsection.</param>
    /// <param name="id">The identifier, for the link to the license list page.</param>
    /// <param name="users">The names of the components that use it; none for a text that belongs to no component.</param>
    /// <param name="body">The text, or null when there is none.</param>
    /// <param name="kind">What the identifier names, for the sentence that links the page.</param>
    private static void WriteTermText(StringBuilder text, int depth, string title, string id, SortedSet<string> users, string? body, string kind)
    {
        text.Append(Heading(depth, title)).Append('\n');
        if (body != null)
        {
            text.Append(Fenced(body)).Append('\n');
        }
        else
        {
            text.Append("The text of this ").Append(kind).Append(" is at ")
                .Append(MarkdownText.Autolink(SpdxLicenseUrlPrefix + id + ".html"))
                .Append(".\n\n");
        }

        if (users.Count > 0)
        {
            text.Append("Used by: ").Append(string.Join(", ", users.Select(MarkdownText.Inline))).Append(".\n\n");
        }
    }

    /// <summary>
    ///     Maps each license identifier, or each exception identifier, of the components to the names of the components
    ///     that use it.
    /// </summary>
    /// <param name="components">The redistributed components.</param>
    /// <param name="exceptions">True for the exceptions of <c>WITH</c> expressions, false for the licenses.</param>
    /// <returns>The identifiers in ordinal order, each with the component names in ordinal order.</returns>
    private static SortedDictionary<string, SortedSet<string>> UsersOf(List<Component> components, bool exceptions)
    {
        var users = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var component in components)
        {
            foreach (var id in TermIds(component, exceptions))
            {
                if (!users.TryGetValue(id, out var names))
                {
                    names = [with(StringComparer.Ordinal)];
                    users[id] = names;
                }

                names.Add(component.Name);
            }
        }

        return users;
    }

    /// <summary>
    ///     Writes the upstream NOTICE texts of the components that have one.
    /// </summary>
    /// <param name="text">The output.</param>
    /// <param name="depth">The heading depth of the section.</param>
    /// <param name="components">The redistributed components.</param>
    private static void WriteUpstreamNotices(StringBuilder text, int depth, List<Component> components)
    {
        var withNotice = components.Where(c => !string.IsNullOrWhiteSpace(c.NoticeText)).ToList();
        if (withNotice.Count == 0)
        {
            return;
        }

        text.Append(Heading(depth, "Upstream Notices")).Append('\n');
        foreach (var component in withNotice)
        {
            text.Append(Heading(depth + 1, component.Name)).Append('\n');
            text.Append(Fenced(component.NoticeText!.Trim())).Append('\n');
        }
    }

    /// <summary>
    ///     Gets the license text of a component for display: the concluded expression where one was concluded, else
    ///     the declared license.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The license expression, or NOASSERTION.</returns>
    private static string LicenseText(Component component) =>
        (component.ConcludedLicense.IsExpression ? component.ConcludedLicense : component.DeclaredLicense).ToString();

    /// <summary>
    ///     Lists the license identifiers, or the exception identifiers, of a component's expression, without operators.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="exceptions">True for the identifiers that follow <c>WITH</c>, false for the license identifiers.</param>
    /// <returns>The distinct identifiers in order.</returns>
    private static IEnumerable<string> TermIds(Component component, bool exceptions)
    {
        var license = component.ConcludedLicense.IsExpression ? component.ConcludedLicense : component.DeclaredLicense;
        if (!license.IsExpression)
        {
            yield break;
        }

        var tokens = license.ToString().Replace("(", " ").Replace(")", " ")
            .Split([' '], StringSplitOptions.RemoveEmptyEntries);
        var skipNext = false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            if (skipNext)
            {
                skipNext = false;
                if (exceptions && seen.Add(token))
                {
                    yield return token;
                }
            }
            else if (token == "WITH")
            {
                skipNext = true;
            }
            else if (!exceptions && token is not ("AND" or "OR") && seen.Add(token.TrimEnd('+')))
            {
                yield return token.TrimEnd('+');
            }
        }
    }

    /// <summary>
    ///     Renders a table cell: escaped, on one line, with a dash for a missing value.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The cell text.</returns>
    private static string Cell(string? value) => MarkdownText.Inline(value) is { Length: > 0 } text ? text : "-";
}
