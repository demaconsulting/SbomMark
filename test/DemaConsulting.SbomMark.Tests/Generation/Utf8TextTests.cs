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

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <c>Utf8Text</c>, the decoder of the UTF-8 text inputs that skips a leading byte order mark
///     (issue 96).
/// </summary>
public class Utf8TextTests
{
    /// <summary>
    ///     Proves that a leading byte order mark is skipped, exactly one of them, and that text without one, a partial
    ///     mark and a mark that is not at the start are left as they are.
    /// </summary>
    [Fact]
    public void Utf8Text_Decode_LeadingByteOrderMark_SkippedOnce()
    {
        // Arrange
        byte[] mark = [0xEF, 0xBB, 0xBF];
        var json = "{\"a\":\"\u00e9\"}"u8.ToArray();

        // Act
        var plain = Utf8Text.Decode(json);
        var marked = Utf8Text.Decode([.. mark, .. json]);
        var twice = Utf8Text.Decode([.. mark, .. mark, .. json]);
        var partial = Utf8Text.Decode([0xEF, 0xBB, .. json]);
        var inside = Utf8Text.Decode([.. json, .. mark]);

        // Assert: one mark is skipped; a second one is text (U+FEFF), and the others are not marks at all
        Assert.Equal("{\"a\":\"\u00e9\"}", plain);
        Assert.Equal(plain, marked);
        Assert.Equal("\uFEFF" + plain, twice);
        Assert.StartsWith("\uFFFD", partial, StringComparison.Ordinal);
        Assert.Equal(plain + "\uFEFF", inside);
    }

    /// <summary>
    ///     Proves the length of the byte order mark for the inputs that the helper is given, and that an empty content
    ///     is text without a mark.
    /// </summary>
    [Fact]
    public void Utf8Text_ByteOrderMarkLength_MarkedPartialAndEmpty()
    {
        // Act / Assert
        Assert.Equal(3, Utf8Text.ByteOrderMarkLength([0xEF, 0xBB, 0xBF]));
        Assert.Equal(3, Utf8Text.ByteOrderMarkLength([0xEF, 0xBB, 0xBF, (byte)'{']));
        Assert.Equal(0, Utf8Text.ByteOrderMarkLength([0xEF, 0xBB]));
        Assert.Equal(0, Utf8Text.ByteOrderMarkLength([0xFF, 0xFE, 0x00]));
        Assert.Equal(0, Utf8Text.ByteOrderMarkLength([]));
        Assert.Equal(string.Empty, Utf8Text.Decode([]));
        Assert.Equal(string.Empty, Utf8Text.Decode(new UTF8Encoding(true).GetPreamble()));
    }
}
