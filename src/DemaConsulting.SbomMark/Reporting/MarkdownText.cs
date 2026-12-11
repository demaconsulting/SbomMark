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

namespace DemaConsulting.SbomMark.Reporting;

/// <summary>
///     Turns untrusted text (SBOM metadata, package metadata, file names, titles) into Markdown that renders as that
///     text and can do nothing else: no headings, lists, links, images, raw HTML, entities or table breaks.
/// </summary>
/// <remarks>
///     <para>
///         This file is also compiled into the command-line tool (a linked source file), because the tool uses only the
///         public API of the core library, so it must not depend on anything else of the core.
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class MarkdownText
{
    /// <summary>
    ///     The characters that are backslash-escaped in running text. Together with the word-start rules in
    ///     <see cref="Inline" /> they leave no way to start any Markdown or HTML construct.
    /// </summary>
    private const string Escaped = "\\`*_[]<>|&~@";

    /// <summary>
    ///     Renders untrusted text as inline Markdown: on one line, with Markdown and HTML metacharacters escaped.
    /// </summary>
    /// <param name="value">The text, or null.</param>
    /// <returns>
    ///     The escaped text; empty when the text is null or blank. Every run of whitespace and control characters
    ///     (including line breaks) becomes one space, so the result can never start a new line.
    /// </returns>
    /// <remarks>
    ///     Words that would start a block when they begin a line (a wrapped continuation line, for example) are
    ///     neutralized: a leading <c>#</c>, a word made only of <c>-</c>, <c>+</c> or <c>=</c> (a list marker, a
    ///     thematic break or a setext underline), and <c>1.</c> or <c>1)</c> (an ordered list marker). Bare
    ///     <c>://</c> and <c>www.</c> are broken so that renderers do not auto-link the text.
    /// </remarks>
    public static string Inline(string? value)
    {
        if (value is null || value.Length == 0)
        {
            return string.Empty;
        }

        var result = new StringBuilder(value.Length + 8);
        var word = new StringBuilder();
        var pendingSpace = false;
        foreach (var character in value)
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                FlushWord(result, word, ref pendingSpace);
                pendingSpace = result.Length > 0;
                continue;
            }

            word.Append(character);
        }

        FlushWord(result, word, ref pendingSpace);
        return result.ToString();
    }

    /// <summary>
    ///     Renders untrusted text as a code span that the text cannot terminate.
    /// </summary>
    /// <param name="value">The text, or null.</param>
    /// <param name="inTableCell">Whether the span is inside a table cell, where a pipe must be escaped.</param>
    /// <returns>
    ///     The code span; a dash when the text is null or blank. The delimiter is longer than any run of backticks in the
    ///     text (the CommonMark rule), and the text is padded with a space when it starts or ends with a backtick.
    /// </returns>
    public static string CodeSpan(string? value, bool inTableCell = false)
    {
        var text = Collapse(value);
        if (text.Length == 0)
        {
            return "-";
        }

        if (inTableCell)
        {
            text = text.Replace("|", "\\|");
        }

        var longest = 0;
        var run = 0;
        foreach (var character in text)
        {
            run = character == '`' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        var fence = new string('`', longest + 1);
        var pad = text[0] == '`' || text[text.Length - 1] == '`' ? " " : string.Empty;
        return fence + pad + text + pad + fence;
    }

    /// <summary>
    ///     Renders a heading line.
    /// </summary>
    /// <param name="depth">The depth, which is limited to 1 to 6.</param>
    /// <param name="title">The untrusted heading text.</param>
    /// <returns>The heading line, ending with a line feed.</returns>
    public static string Heading(int depth, string? title) =>
        new string('#', Math.Min(Math.Max(depth, 1), 6)) + " " + Inline(title) + "\n";

    /// <summary>
    ///     Renders an untrusted URL as an autolink when it is a safe web address, and otherwise as plain text.
    /// </summary>
    /// <param name="url">The URL, or null.</param>
    /// <returns>
    ///     <c>&lt;url&gt;</c> for an absolute <c>http</c> or <c>https</c> URL without whitespace or control characters
    ///     (in its normalized, percent-encoded form); otherwise the escaped text, so that no <c>javascript:</c>,
    ///     <c>data:</c>, <c>file:</c> or relative link can be produced.
    /// </returns>
    public static string Autolink(string? url)
    {
        var text = url?.Trim();
        if (text is { Length: > 0 } &&
            !text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) &&
            Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            uri.Host.Length > 0)
        {
            return "<" + uri.AbsoluteUri + ">";
        }

        return Inline(url);
    }

    /// <summary>
    ///     Collapses whitespace and control characters, including line breaks, to single spaces.
    /// </summary>
    /// <param name="value">The text, or null.</param>
    /// <returns>The text on one line, trimmed.</returns>
    private static string Collapse(string? value)
    {
        if (value is null || value.Length == 0)
        {
            return string.Empty;
        }

        var result = new StringBuilder(value.Length);
        var pendingSpace = false;
        foreach (var character in value)
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                pendingSpace = result.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                result.Append(' ');
                pendingSpace = false;
            }

            result.Append(character);
        }

        return result.ToString();
    }

    /// <summary>
    ///     Escapes one word and appends it to the result.
    /// </summary>
    /// <param name="result">The output.</param>
    /// <param name="word">The word; it is cleared.</param>
    /// <param name="pendingSpace">Whether a space separates the word from the previous one; it is cleared.</param>
    private static void FlushWord(StringBuilder result, StringBuilder word, ref bool pendingSpace)
    {
        if (word.Length == 0)
        {
            return;
        }

        if (pendingSpace)
        {
            result.Append(' ');
            pendingSpace = false;
        }

        var text = word.ToString();
        word.Clear();

        // Word-start rules: what would start a block when the word begins a line
        var prefix = text[0] == '#' || IsMarkerWord(text) ? "\\" : string.Empty;
        var orderedMarker = IsOrderedMarker(text);

        result.Append(prefix);
        for (var i = 0; i < text.Length; i++)
        {
            var character = text[i];
            if (Escaped.IndexOf(character) >= 0 || NeedsEscape(text, i, orderedMarker))
            {
                result.Append('\\');
            }

            result.Append(character);
        }
    }

    /// <summary>
    ///     Tests whether a character that is not one of the always-escaped characters needs a backslash.
    /// </summary>
    /// <param name="text">The word.</param>
    /// <param name="index">The index of the character.</param>
    /// <param name="orderedMarker">Whether the word is an ordered-list marker, whose last character is escaped.</param>
    /// <returns>True for the delimiter of an ordered-list marker, the second slash of <c>://</c> and the dot of <c>www.</c>.</returns>
    /// <remarks>
    ///     Escaping <c>://</c> and <c>www.</c> keeps renderers from auto-linking the text. <c>www.</c> counts wherever it
    ///     is not the tail of a longer word, so <c>(www.example.com)</c> and <c>see,www.example.com</c> are broken too.
    /// </remarks>
    private static bool NeedsEscape(string text, int index, bool orderedMarker) =>
        (orderedMarker && index == text.Length - 1) || IsSecondSlashOfScheme(text, index) || IsDotOfWww(text, index);

    /// <summary>
    ///     Tests whether the character is the slash of <c>://</c> that follows the colon.
    /// </summary>
    /// <param name="text">The word.</param>
    /// <param name="index">The index of the character.</param>
    /// <returns>True when the character is a slash that follows a colon and is followed by a slash.</returns>
    private static bool IsSecondSlashOfScheme(string text, int index) =>
        text[index] == '/' && index >= 1 && text[index - 1] == ':' && index + 1 < text.Length && text[index + 1] == '/';

    /// <summary>
    ///     Tests whether the character is the dot of <c>www.</c> that is not the tail of a longer word.
    /// </summary>
    /// <param name="text">The word.</param>
    /// <param name="index">The index of the character.</param>
    /// <returns>True when the character is a dot that follows <c>www</c> at the start or after a non-alphanumeric character.</returns>
    private static bool IsDotOfWww(string text, int index) =>
        text[index] == '.' && index >= 3 &&
        string.Compare(text, index - 3, "www", 0, 3, StringComparison.OrdinalIgnoreCase) == 0 &&
        (index == 3 || !char.IsLetterOrDigit(text[index - 4]));

    /// <summary>
    ///     Tests for a word that is a list marker, a thematic break or a setext underline when it starts a line.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>True when the word consists only of <c>-</c>, <c>+</c> and <c>=</c>.</returns>
    private static bool IsMarkerWord(string word) => word.All(c => c is '-' or '+' or '=');

    /// <summary>
    ///     Tests for an ordered-list marker such as <c>1.</c> or <c>12)</c>.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>True when the word is one to nine digits and then a dot or a parenthesis.</returns>
    private static bool IsOrderedMarker(string word) =>
        word.Length is >= 2 and <= 10 &&
        word[word.Length - 1] is '.' or ')' &&
        word.Take(word.Length - 1).All(c => c is >= '0' and <= '9');
}
