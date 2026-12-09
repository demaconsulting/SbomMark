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
using DemaConsulting.SbomMark.Formats;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Unit tests for the <see cref="JsonOutput"/> class.
/// </summary>
public class JsonOutputTests
{
    /// <summary>
    ///     Proves that CRLF and lone CR line endings become LF.
    /// </summary>
    [Fact]
    public void JsonOutput_Normalize_CrLf_BecomesLf()
    {
        // Act: normalize text with Windows and old Mac line endings
        var bytes = JsonOutput.Normalize("{\r\n  \"a\": 1,\r  \"b\": 2\r\n}\r\n");

        // Assert: LF only
        Assert.Equal("{\n  \"a\": 1,\n  \"b\": 2\n}\n", Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain((byte)'\r', bytes);
    }

    /// <summary>
    ///     Proves that the text ends with exactly one newline.
    /// </summary>
    [Fact]
    public void JsonOutput_Normalize_NoTrailingNewline_AddsOne()
    {
        // Act: normalize text without and with several trailing newlines
        var none = Encoding.UTF8.GetString(JsonOutput.Normalize("{}"));
        var several = Encoding.UTF8.GetString(JsonOutput.Normalize("{}\n\n\n"));

        // Assert: one final newline in both
        Assert.Equal("{}\n", none);
        Assert.Equal("{}\n", several);
    }

    /// <summary>
    ///     Proves that the output is UTF-8 without a byte order mark, and that writing to a stream leaves it open.
    /// </summary>
    [Fact]
    public void JsonOutput_Normalize_Output_HasNoBom()
    {
        // Arrange: a stream to write to
        using var stream = new MemoryStream();

        // Act: write non-ASCII text
        JsonOutput.Write("{\"name\":\"Zürich\"}", stream);

        // Assert: UTF-8 bytes without a byte order mark, and the stream is still usable
        var bytes = stream.ToArray();
        Assert.Equal((byte)'{', bytes[0]);
        Assert.Equal("{\"name\":\"Zürich\"}\n", new UTF8Encoding(false).GetString(bytes));
        Assert.True(stream.CanWrite);
    }
}
