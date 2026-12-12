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
///     Recognizes a .NET single-file bundle (<c>dotnet publish -p:PublishSingleFile=true</c>) by the marker that its
///     host executable carries (decision D45).
/// </summary>
/// <remarks>
///     The host of every apphost and single-file host holds a 32-byte signature that is preceded by an 8-byte offset of
///     the bundle header. A host that was never bundled has the offset 0; the bundler writes the position of the header
///     there. The bundle keeps its <c>*.deps.json</c> inside the executable, so a folder with a bundle has no
///     dependency manifest that the folder engine reads. Stateless and thread-safe; it reads a stream once, front to
///     back, and holds at most one buffer.
/// </remarks>
internal static class SingleFileBundle
{
    /// <summary>
    ///     The size of the offset that precedes the signature.
    /// </summary>
    private const int OffsetLength = 8;

    /// <summary>
    ///     The size of the buffer that the scan reads.
    /// </summary>
    private const int ChunkLength = 81920;

    /// <summary>
    ///     Gets the signature that follows the offset of the bundle header in the host executable.
    /// </summary>
    internal static readonly byte[] Signature =
    [
        0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38, 0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32,
        0x13, 0xf5, 0xb9, 0xe6, 0xef, 0xae, 0x33, 0x18, 0xee, 0x3b, 0x2d, 0xce, 0x24, 0xb3, 0x6a, 0xae,
    ];

    /// <summary>
    ///     Checks whether an executable is a single-file bundle.
    /// </summary>
    /// <param name="stream">The executable, positioned at its start.</param>
    /// <returns>True when the signature is present and the offset of the bundle header before it is not 0.</returns>
    public static bool IsBundle(Stream stream)
    {
        var keep = OffsetLength + Signature.Length - 1;
        var buffer = new byte[keep + ChunkLength];
        var carried = 0;
        int read;
        while ((read = stream.Read(buffer, carried, ChunkLength)) > 0)
        {
            var length = carried + read;
            var start = 0;
            int index;
            while ((index = Array.IndexOf(buffer, Signature[0], start, length - start)) >= 0)
            {
                if (index + Signature.Length > length)
                {
                    break;
                }

                if (Matches(buffer, index))
                {
                    // The offset is in the window unless the signature is in the first bytes of the file, where no
                    // host has it
                    return index >= OffsetLength && BitConverter.ToInt64(buffer, index - OffsetLength) != 0;
                }

                start = index + 1;
            }

            // Keep the tail, which can hold the offset and the start of a signature that the next chunk completes
            carried = Math.Min(keep, length);
            Buffer.BlockCopy(buffer, length - carried, buffer, 0, carried);
        }

        return false;
    }

    /// <summary>
    ///     Checks whether the signature starts at an index of the buffer.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="index">The index.</param>
    /// <returns>True when the bytes equal the signature.</returns>
    private static bool Matches(byte[] buffer, int index)
    {
        for (var i = 1; i < Signature.Length; i++)
        {
            if (buffer[index + i] != Signature[i])
            {
                return false;
            }
        }

        return true;
    }
}
