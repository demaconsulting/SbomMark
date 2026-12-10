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

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Normalizes the JSON text of both writers to deterministic bytes.
/// </summary>
/// <remarks>
///     System.Text.Json writes indented JSON with <see cref="Environment.NewLine"/>, which is CRLF on Windows
///     (experiment E8), so identical models would give different bytes on different operating systems. The
///     normalization makes every line end in LF, ends the text with exactly one newline, and encodes it as UTF-8 without
///     a byte order mark. The serializer's default escaping is kept. Stateless and thread-safe.
/// </remarks>
internal static class JsonOutput
{
    /// <summary>
    ///     The UTF-8 encoding without a byte order mark.
    /// </summary>
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>
    ///     Normalizes JSON text to deterministic bytes.
    /// </summary>
    /// <param name="json">The JSON text of a writer. Must not be null.</param>
    /// <returns>The UTF-8 bytes with LF line endings and one final newline, without a byte order mark.</returns>
    public static byte[] Normalize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        // Unify the line endings first, then replace any trailing newlines by exactly one
        var text = json.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n') + "\n";
        return Utf8NoBom.GetBytes(text);
    }

    /// <summary>
    ///     Writes normalized JSON text to a stream.
    /// </summary>
    /// <remarks>
    ///     The stream is written at its current position, flushed, and left open for the caller.
    /// </remarks>
    /// <param name="json">The JSON text. Must not be null.</param>
    /// <param name="stream">The writable stream. Must not be null.</param>
    public static void Write(string json, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var bytes = Normalize(json);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }
}
