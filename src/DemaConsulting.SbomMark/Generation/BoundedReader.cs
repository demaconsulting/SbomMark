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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Reads the content of an open stream up to a size limit, so that a file that grows or lies about its size
///     cannot force an unbounded allocation.
/// </summary>
/// <remarks>
///     The limit is enforced on the bytes that the opened stream delivers (one byte more than the limit is read) and
///     never on a size that was looked at before the file was opened, which a concurrent writer could change.
///     Stateless and thread-safe.
/// </remarks>
internal static class BoundedReader
{
    /// <summary>
    ///     Reads a stream to its end.
    /// </summary>
    /// <param name="stream">The open stream.</param>
    /// <param name="maxBytes">The largest accepted size, in bytes.</param>
    /// <returns>The content, or null when the stream holds more than <paramref name="maxBytes"/> bytes.</returns>
    public static byte[]? ReadBytes(Stream stream, long maxBytes)
    {
        using var buffer = new MemoryStream();
        var block = new byte[81920];
        int read;
        while ((read = stream.Read(block, 0, (int)Math.Min(block.Length, maxBytes + 1 - buffer.Length))) > 0)
        {
            buffer.Write(block, 0, read);
            if (buffer.Length > maxBytes)
            {
                return null;
            }
        }

        return buffer.ToArray();
    }

    /// <summary>
    ///     Exposes a stream through a limit: reading more than the limit throws.
    /// </summary>
    /// <param name="stream">The open stream.</param>
    /// <param name="maxBytes">The largest accepted size, in bytes.</param>
    /// <returns>The content as a readable stream positioned at its start.</returns>
    /// <exception cref="InvalidDataException">Thrown when the stream holds more than <paramref name="maxBytes"/> bytes.</exception>
    public static MemoryStream ReadStream(Stream stream, long maxBytes) =>
        new(ReadBytes(stream, maxBytes) ?? throw new InvalidDataException("the content is larger than " + maxBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes"), false);
}
