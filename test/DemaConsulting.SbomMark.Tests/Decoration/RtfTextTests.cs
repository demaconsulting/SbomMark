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
using DemaConsulting.SbomMark.Decoration;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Unit tests for the <see cref="RtfText"/> class.
/// </summary>
public class RtfTextTests
{
    /// <summary>
    ///     A synthetic document with the structure and the control words of the <c>COPYING.rtf</c> that Pandoc ships: a
    ///     font table and a color table, paragraphs in groups with <c>\par</c>, <c>\line</c> breaks, a bold group, and
    ///     Unicode escapes with a fallback character. The text is a short invented sentence, not a license.
    /// </summary>
    internal const string PandocShaped =
        "{\\rtf1\\ansi\\deff0{\\fonttbl{\\f0 \\fswiss Helvetica;}{\\f1 \\fmodern Courier;}}\n" +
        "{\\colortbl;\\red255\\green0\\blue0;\\red0\\green0\\blue255;}\n" +
        "\\widowctrl\\hyphauto\n\n" +
        "{\\pard \\ql \\f0 \\fs24 \\sa180 \\li0 \\fi0 \\outlinelevel2 \\b \\fs30 EXAMPLE LICENSE\\par}\n" +
        "{\\pard \\ql \\f0 \\fs24 \\sa180 \\li0 \\fi0 Version 2, June 1991\\par}\n" +
        "{\\pard \\ql \\f0 \\fs24 \\sa180 \\li0 \\fi0 \\f1 \\fs24 Copyright (C) 1989, 1991 Example Foundation, Inc.\\line\n" +
        "<https://example.org/>\\line\n" +
        "\\line\n" +
        "Everyone may copy this text verbatim.\\par}\n" +
        "{\\pard \\ql \\f0 \\fs24 \\sa180 \\li0 \\fi0 {\\b 0.} The author\\u8217's terms apply \\u8211-and nothing else.\\par}\n" +
        "}";

    /// <summary>
    ///     The text that <see cref="PandocShaped"/> converts to.
    /// </summary>
    internal const string PandocShapedText =
        "EXAMPLE LICENSE\n" +
        "Version 2, June 1991\n" +
        "Copyright (C) 1989, 1991 Example Foundation, Inc.\n" +
        "<https://example.org/>\n" +
        "\n" +
        "Everyone may copy this text verbatim.\n" +
        "0. The author\u2019s terms apply \u2013and nothing else.";

    /// <summary>
    ///     Converts RTF text that must be accepted.
    /// </summary>
    /// <param name="rtf">The RTF text.</param>
    /// <returns>The plain text.</returns>
    private static string Strip(string rtf)
    {
        Assert.True(RtfText.TryConvert(rtf, out var text, out var problem), problem);
        return text;
    }

    /// <summary>
    ///     Converts RTF text that must be rejected.
    /// </summary>
    /// <param name="rtf">The RTF text.</param>
    /// <returns>The reason.</returns>
    private static string Reject(string rtf)
    {
        Assert.False(RtfText.TryConvert(rtf, out var text, out var problem));
        Assert.Equal(string.Empty, text);
        return Assert.IsType<string>(problem);
    }

    /// <summary>
    ///     Proves that a document with the structure of the Pandoc <c>COPYING.rtf</c> becomes its text: the tables are
    ///     dropped, paragraphs and line breaks are line feeds, the group of a bold word keeps its text, and the Unicode
    ///     escapes give their characters without the fallback characters.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_PandocShapedDocument_KeepsTheTextAndDropsTheTables()
    {
        // Act
        var text = Strip(PandocShaped);

        // Assert: the whole text, with the right line ends and no control words, tables or fallback characters
        Assert.Equal(PandocShapedText, text);
        Assert.DoesNotContain("Helvetica", text, StringComparison.Ordinal);
        Assert.DoesNotContain("255", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that plain text, the escaped specials, the typographic words and the tab, non-breaking space and
    ///     non-breaking hyphen symbols are converted, and that the space after a control word is not text.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_PlainTextAndEscapes_Converted()
    {
        // Act: one paragraph with every simple form
        var text = Strip("{\\rtf1 Plain \\\\ \\{x\\} a\\~b\\_c\\-d\\tab e \\emdash \\endash \\lquote \\rquote \\ldblquote \\rdblquote \\bullet \\par next}");

        // Assert
        Assert.Equal("Plain \\ {x} a b-cd\te \u2014\u2013\u2018\u2019\u201C\u201D\u2022\nnext", text);
    }

    /// <summary>
    ///     Proves that <c>\'hh</c> gives the Windows-1252 character, also in the range 0x80 to 0x9F, and that an invalid
    ///     hexadecimal escape is ignored.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_HexEscapes_Windows1252()
    {
        // Act: e acute, double quotation marks (0x93, 0x94), the euro sign (0x80), and an escape that is not hex
        var text = Strip("{\\rtf1 caf\\'e9 \\'93q\\'94 \\'80 \\'zz!}");

        // Assert
        Assert.Equal("caf\u00e9 \u201Cq\u201D \u20AC zz!", text);
    }

    /// <summary>
    ///     Proves that <c>\uN</c> gives the character and skips the fallback characters that <c>\ucN</c> announces: one
    ///     by default, none with <c>\uc0</c>, two with <c>\uc2</c>, a <c>\'hh</c> fallback counts as one, the count
    ///     is scoped to its group, a negative number is a 16-bit value, and a surrogate pair is joined.
    /// </summary>
    /// <param name="rtf">The document.</param>
    /// <param name="expected">The text.</param>
    [Theory]
    [InlineData("{\\rtf1 a\\u8217'b}", "a\u2019b")]
    [InlineData("{\\rtf1 \\uc0\\u8211 c}", "\u2013c")]
    [InlineData("{\\rtf1 \\uc2\\u8212xxd}", "\u2014d")]
    [InlineData("{\\rtf1 \\uc2{\\uc1\\u233\\'e9f}\\u233 ab}", "\u00e9f\u00e9")]
    [InlineData("{\\rtf1 \\u-10179?\\u-8704?g}", "\U0001F600g")]
    [InlineData("{\\rtf1 \\u233 \\u233?h}", "\u00e9\u00e9h")]
    public void RtfText_TryConvert_UnicodeEscapes_FallbackSkipped(string rtf, string expected)
    {
        // Act / Assert: the fallback of each escape is not part of the text
        Assert.Equal(expected, Strip(rtf));
    }

    /// <summary>
    ///     Proves that a lone surrogate from <c>\uN</c> is replaced, so that the text is valid UTF-16.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_LoneSurrogate_Replaced()
    {
        // Act: a high surrogate that no low surrogate follows
        var text = Strip("{\\rtf1 x\\u-10179?y}");

        // Assert
        Assert.Equal("x\uFFFDy", text);
    }

    /// <summary>
    ///     Proves that groups that hold no document text are skipped as a whole, with their nested groups: a
    ///     <c>\*</c> destination, the tables, the document information, a header, a picture whose binary data holds
    ///     braces, and a field instruction whose result stays.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_Destinations_Skipped()
    {
        // Act: the four bytes after \bin4 are braces, which would unbalance the groups if they were read
        var text = Strip(
            "{\\rtf1{\\*\\generator Hidden Writer 1.0;}{\\fonttbl{\\f0 Hidden Font;}}{\\stylesheet{\\s0 Hidden Style;}}" +
            "{\\info{\\title Hidden Title}{\\author Hidden Author}}{\\header Hidden Header}" +
            "A{\\pict\\wmetafile8\\bin4 {}}}}B {\\field{\\*\\fldinst HYPERLINK \"x\"}{\\fldrslt Shown}}}");

        // Assert
        Assert.Equal("AB Shown", text);
    }

    /// <summary>
    ///     Proves that the nesting limit is enforced without recursion: 64 levels are read and 65 are rejected, and a
    ///     hostile document of a million opening braces is rejected at once.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_DeepNesting_BoundedWithoutRecursion()
    {
        // Act / Assert: the limit is exact (the document group counts as one level)
        var inside = RtfText.MaxDepth - 1;
        Assert.Equal("deep", Strip("{\\rtf1" + new string('{', inside) + "deep" + new string('}', inside) + "}"));
        Assert.Contains("nested", Reject("{\\rtf1" + new string('{', inside + 1) + "deep" + new string('}', inside + 1) + "}"), StringComparison.Ordinal);

        // Act / Assert: hostile documents are rejected and the call returns
        Assert.Contains("nested", Reject("{\\rtf1" + new string('{', 1_000_000)), StringComparison.Ordinal);
        Assert.Contains("nested", Reject("{\\rtf1" + string.Concat(Enumerable.Repeat("{\\*\\x", 5000))), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that unbalanced and truncated documents are rejected with a message and never throw.
    /// </summary>
    /// <param name="rtf">The document.</param>
    /// <param name="expected">A part of the message.</param>
    [Theory]
    [InlineData("{\\rtf1 text", "ends inside a group")]
    [InlineData("{\\rtf1 text}}", "closing brace")]
    [InlineData("{\\rtf1 text\\", "backslash")]
    [InlineData("{\\rtf1 text \\u82", "ends inside a group")]
    [InlineData("{\\rtf1{\\fonttbl{\\f0 Font;}", "ends inside a group")]
    [InlineData("plain text without any group", "no group")]
    public void RtfText_TryConvert_UnbalancedOrTruncated_RejectedWithMessage(string rtf, string expected)
    {
        // Act / Assert
        Assert.Contains(expected, Reject(rtf), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that hostile control words are harmless: a huge parameter saturates, binary data that is longer than
    ///     the document swallows the rest and leaves the group open (rejected), and bytes above 0x7F and control
    ///     characters in the text do not fail.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_HostileControlWords_DoNotFail()
    {
        // Act / Assert: parameters beyond the range of an integer
        Assert.Equal("ab", Strip("{\\rtf1 a\\fs99999999999999999999999 b}"));
        Assert.StartsWith("a", Strip("{\\rtf1 a\\u99999999999999999999}"), StringComparison.Ordinal);
        Assert.Equal("ab", Strip("{\\rtf1 a\\-b\\ab123 \\*}"));

        // Act / Assert: a \bin length that exceeds the document skips to its end
        Assert.Contains("ends inside a group", Reject("{\\rtf1 a{\\pict\\bin999999999 xxxxxxxx}}"), StringComparison.Ordinal);

        // Act / Assert: raw bytes are read as Windows-1252, and control bytes are dropped
        var bytes = new List<byte>(Encoding.ASCII.GetBytes("{\\rtf1 a"));
        bytes.AddRange([0xE9, 0x01, 0x00, 0xFC, (byte)'}']);
        Assert.True(RtfText.TryConvert(bytes.ToArray(), out var text, out _));
        Assert.Equal("a\u00e9\u00fc", text);
    }

    /// <summary>
    ///     Proves that the text is never longer than the input, for a document that repeats escapes that each give a
    ///     character from a few bytes.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_Output_NeverLongerThanInput()
    {
        // Arrange: each of the symbols gives one character
        var rtf = "{\\rtf1 " + string.Concat(Enumerable.Repeat("\\~\\par\\u233 x", 10000)) + "}";

        // Act
        var accepted = RtfText.TryConvert(Encoding.ASCII.GetBytes(rtf), out var text, out _);

        // Assert
        Assert.True(accepted);
        Assert.True(text.Length <= rtf.Length);
    }

    /// <summary>
    ///     Proves that the signature check accepts a document that starts with <c>{\rtf</c> after white space or a byte
    ///     order mark, and nothing else.
    /// </summary>
    [Fact]
    public void RtfText_IsRtf_SignatureAfterWhiteSpaceOrBom_Accepted()
    {
        // Act / Assert
        Assert.True(RtfText.IsRtf("{\\rtf1 x}"u8));
        Assert.True(RtfText.IsRtf("\r\n  \t{\\rtf1"u8));
        Assert.True(RtfText.IsRtf(new byte[] { 0xEF, 0xBB, 0xBF }.Concat("{\\rtf"u8.ToArray()).ToArray()));
        Assert.False(RtfText.IsRtf("{\\rt"u8));
        Assert.False(RtfText.IsRtf("x {\\rtf1}"u8));
        Assert.False(RtfText.IsRtf("{\\RTF1}"u8));
        Assert.False(RtfText.IsRtf(""u8));
    }

    /// <summary>
    ///     Proves that a document that converts to nothing is accepted by the converter, which leaves the check for an
    ///     empty license to its caller, and that the text has no trailing blanks and no surrounding blank lines.
    /// </summary>
    [Fact]
    public void RtfText_TryConvert_EmptyAndBlankLines_Normalized()
    {
        // Act / Assert
        Assert.Equal(string.Empty, Strip("{\\rtf1{\\fonttbl{\\f0 F;}}}"));
        Assert.Equal("a\n\nb", Strip("{\\rtf1 a  \\par\\par b \\par}"));
    }
}
