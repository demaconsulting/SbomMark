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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Decodes the bytes of a UTF-8 text input, skipping a leading byte order mark.
/// </summary>
/// <remarks>
///     <para>
///         A tool may write a UTF-8 file with a byte order mark (<c>EF BB BF</c>; VersionMark 2.1.1 does so for its
///         capture), and a decoder that does not skip it gives a text that starts with U+FEFF, which a JSON parser
///         refuses. The readers that decode bytes themselves take their text from here, so that every input accepts the
///         mark in the same way: one mark at the very start is skipped, and nothing else is changed. Bytes that are not
///         valid UTF-8 become U+FFFD, as with <see cref="UTF8Encoding"/>, and the parser that follows decides what to
///         do with them. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class Utf8Text
{
    /// <summary>
    ///     Gets the UTF-8 byte order mark.
    /// </summary>
    private static ReadOnlySpan<byte> ByteOrderMark => [0xEF, 0xBB, 0xBF];

    /// <summary>
    ///     Gets the length of the byte order mark at the start of a content.
    /// </summary>
    /// <param name="content">The bytes of the file.</param>
    /// <returns>3 when the content starts with the UTF-8 byte order mark; otherwise 0.</returns>
    public static int ByteOrderMarkLength(ReadOnlySpan<byte> content) => content.StartsWith(ByteOrderMark) ? ByteOrderMark.Length : 0;

    /// <summary>
    ///     Decodes a content as UTF-8, without a leading byte order mark.
    /// </summary>
    /// <param name="content">The bytes of the file.</param>
    /// <returns>The text; an invalid byte sequence is a replacement character and a leading byte order mark is skipped.</returns>
    public static string Decode(ReadOnlySpan<byte> content) =>
        new UTF8Encoding(false).GetString(content[ByteOrderMarkLength(content)..]);
}
