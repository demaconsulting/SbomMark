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

using DemaConsulting.SbomMark.Reporting;

namespace DemaConsulting.SbomMark.Tests.Reporting;

/// <summary>
///     Unit tests of <c>MarkdownText</c>, which turns untrusted SBOM and package metadata into Markdown that renders
///     as that text and nothing else.
/// </summary>
public class MarkdownTextTests
{
    /// <summary>
    ///     Proves that the Markdown and HTML metacharacters of untrusted text are escaped.
    /// </summary>
    [Theory]
    [InlineData("a|b", "a\\|b")]
    [InlineData("a`b", "a\\`b")]
    [InlineData("[x](y)", "\\[x\\](y)")]
    [InlineData("<script>alert(1)</script>", "\\<script\\>alert(1)\\</script\\>")]
    [InlineData("*bold* and _em_", "\\*bold\\* and \\_em\\_")]
    [InlineData("a\\b", "a\\\\b")]
    [InlineData("&lt;b&gt;", "\\&lt;b\\&gt;")]
    [InlineData("~~gone~~", "\\~\\~gone\\~\\~")]
    [InlineData("![img](x)", "!\\[img\\](x)")]
    public void MarkdownText_Inline_Metacharacters_AreEscaped(string input, string expected) =>
        Assert.Equal(expected, MarkdownText.Inline(input));

    /// <summary>
    ///     Proves that line breaks and other whitespace and control characters collapse to single spaces, so that
    ///     untrusted text can never start a new line.
    /// </summary>
    [Fact]
    public void MarkdownText_Inline_Newlines_CollapseToOneLine()
    {
        // Arrange and act: a text with every kind of line break, tabs and a control character
        var text = MarkdownText.Inline("  one\r\ntwo\nthree\rfour\u2028five\tsix\u0007seven  ");

        // Assert
        Assert.Equal("one two three four five six seven", text);
    }

    /// <summary>
    ///     Proves that null and blank text give an empty string.
    /// </summary>
    [Fact]
    public void MarkdownText_Inline_NullOrBlank_Empty()
    {
        Assert.Equal(string.Empty, MarkdownText.Inline(null));
        Assert.Equal(string.Empty, MarkdownText.Inline(" \r\n\t "));
    }

    /// <summary>
    ///     Proves that a word that would start a block when it begins a (wrapped) line is neutralized: a heading, a
    ///     list marker, a setext underline, a thematic break and an ordered-list marker.
    /// </summary>
    [Theory]
    [InlineData("# heading", "\\# heading")]
    [InlineData("a #b", "a \\#b")]
    [InlineData("x - y", "x \\- y")]
    [InlineData("x + y", "x \\+ y")]
    [InlineData("x --- y", "x \\--- y")]
    [InlineData("x === y", "x \\=== y")]
    [InlineData("x 1. y", "x 1\\. y")]
    [InlineData("x 12) y", "x 12\\) y")]
    public void MarkdownText_Inline_BlockStartWords_AreNeutralized(string input, string expected) =>
        Assert.Equal(expected, MarkdownText.Inline(input));

    /// <summary>
    ///     Proves that ordinary metadata is kept readable: versions, SPDX license expressions, names with dots and
    ///     dashes.
    /// </summary>
    [Theory]
    [InlineData("1.0.0-beta.1+build.5")]
    [InlineData("Apache-2.0 OR (MIT AND GPL-2.0+)")]
    [InlineData("Microsoft.Extensions.Logging")]
    [InlineData("(no supplier)")]
    public void MarkdownText_Inline_OrdinaryMetadata_Unchanged(string input) =>
        Assert.Equal(input, MarkdownText.Inline(input));

    /// <summary>
    ///     Proves that a bare web address is broken so that renderers do not auto-link it.
    /// </summary>
    [Fact]
    public void MarkdownText_Inline_BareUrl_NotAutolinked()
    {
        Assert.Equal("see https:\\//evil.example/x", MarkdownText.Inline("see https://evil.example/x"));
        Assert.Equal("www\\.evil.example", MarkdownText.Inline("www.evil.example"));
        Assert.Equal("(www\\.example.com)", MarkdownText.Inline("(www.example.com)"));
        Assert.Equal("see,www\\.example.com", MarkdownText.Inline("see,www.example.com"));
        Assert.Equal("a(https:\\//x.example)", MarkdownText.Inline("a(https://x.example)"));
        Assert.Equal("a" + "www.example.com", MarkdownText.Inline("a" + "www.example.com"));
    }

    /// <summary>
    ///     Proves that a code span cannot be terminated by backticks in the text: the delimiter is longer than any
    ///     run of backticks, and a text that starts or ends with a backtick is padded.
    /// </summary>
    [Theory]
    [InlineData("plain", "`plain`")]
    [InlineData("a`b", "``a`b``")]
    [InlineData("a``b", "```a``b```")]
    [InlineData("`edge`", "`` `edge` ``")]
    [InlineData("one\ntwo", "`one two`")]
    public void MarkdownText_CodeSpan_Backticks_CannotTerminate(string input, string expected) =>
        Assert.Equal(expected, MarkdownText.CodeSpan(input));

    /// <summary>
    ///     Proves that a code span in a table cell escapes a pipe, and that a missing value is a dash.
    /// </summary>
    [Fact]
    public void MarkdownText_CodeSpan_TableCellAndMissing()
    {
        Assert.Equal("`a\\|b`", MarkdownText.CodeSpan("a|b", inTableCell: true));
        Assert.Equal("`a|b`", MarkdownText.CodeSpan("a|b"));
        Assert.Equal("-", MarkdownText.CodeSpan(null));
        Assert.Equal("-", MarkdownText.CodeSpan("  "));
    }

    /// <summary>
    ///     Proves that only absolute http and https addresses become links, and that every other URL (a script, data
    ///     or file scheme, a relative address, an address with whitespace or markup) is rendered as inert text.
    /// </summary>
    [Theory]
    [InlineData("https://spdx.org/licenses/MIT.html", "<https://spdx.org/licenses/MIT.html>")]
    [InlineData("http://example.org/a?b=c", "<http://example.org/a?b=c>")]
    [InlineData("javascript:alert(1)", "javascript:alert(1)")]
    [InlineData("JAVASCRIPT:alert(1)", "JAVASCRIPT:alert(1)")]
    [InlineData("data:text/html;base64,AAAA", "data:text/html;base64,AAAA")]
    [InlineData("file:///etc/passwd", "file:\\///etc/passwd")]
    [InlineData("ftp://example.org/x", "ftp:\\//example.org/x")]
    [InlineData("//evil.example/x", "//evil.example/x")]
    [InlineData("relative/path.html", "relative/path.html")]
    [InlineData("https://example.org/a b", "https:\\//example.org/a b")]
    [InlineData("https://example.org/<img>", "<https://example.org/%3Cimg%3E>")]
    public void MarkdownText_Autolink_OnlyWebAddressesBecomeLinks(string url, string expected) =>
        Assert.Equal(expected, MarkdownText.Autolink(url));

    /// <summary>
    ///     Proves that a heading cannot be broken out of: the title is one escaped line and the depth is limited.
    /// </summary>
    [Fact]
    public void MarkdownText_Heading_UntrustedTitle_StaysOneHeading()
    {
        Assert.Equal("## Title \\# not a heading \\<b\\>\n", MarkdownText.Heading(2, "Title\n# not a heading <b>"));
        Assert.Equal("###### deep\n", MarkdownText.Heading(9, "deep"));
        Assert.Equal("# low\n", MarkdownText.Heading(0, "low"));
    }
}
