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

using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <see cref="SingleFileBundle"/>: the marker of a .NET single-file bundle in a host executable.
/// </summary>
public class SingleFileBundleTests
{
    /// <summary>
    ///     Gets the bytes of a host executable: a PE header, filler, the offset of the bundle header, the signature and a
    ///     tail.
    /// </summary>
    /// <param name="offset">The offset of the bundle header; 0 is a host that was never bundled.</param>
    /// <param name="fillerLength">The number of filler bytes before the offset.</param>
    /// <returns>The bytes.</returns>
    internal static byte[] Host(long offset, int fillerLength = 1000) =>
    [
        0x4D, 0x5A, 0x90, 0x00,
        .. new byte[fillerLength],
        .. BitConverter.GetBytes(offset),
        .. SingleFileBundle.Signature,
        .. new byte[500],
    ];

    /// <summary>
    ///     Proves that a host with a header offset is a bundle and a host without one is not.
    /// </summary>
    [Fact]
    public void SingleFileBundle_IsBundle_OffsetOfHeader_DecidesBundle()
    {
        using var bundle = new MemoryStream(Host(78623));
        using var apphost = new MemoryStream(Host(0));

        Assert.True(SingleFileBundle.IsBundle(bundle));
        Assert.False(SingleFileBundle.IsBundle(apphost));
    }

    /// <summary>
    ///     Proves that a file without the signature, and one that ends inside it, are not bundles.
    /// </summary>
    [Fact]
    public void SingleFileBundle_IsBundle_NoOrPartialSignature_NotBundle()
    {
        var truncated = Host(78623).Take(4 + 1000 + 8 + 20).ToArray();
        using var plain = new MemoryStream(PackageFixture.Binary("plain"));
        using var cut = new MemoryStream(truncated);
        using var empty = new MemoryStream();

        Assert.False(SingleFileBundle.IsBundle(plain));
        Assert.False(SingleFileBundle.IsBundle(cut));
        Assert.False(SingleFileBundle.IsBundle(empty));
    }

    /// <summary>
    ///     Proves that the signature is found wherever it falls against the borders of the chunks that the scan reads, with
    ///     the offset before it.
    /// </summary>
    /// <param name="fillerLength">The filler that places the offset and the signature.</param>
    [Theory]
    [InlineData(81920 - 4 - 8)]
    [InlineData(81920 - 4 - 8 - 1)]
    [InlineData(81920 - 4 - 8 - 20)]
    [InlineData(81920 - 4 - 8 - 31)]
    [InlineData(81920 - 4 - 8 - 32)]
    [InlineData(81920 - 4 - 4)]
    [InlineData(2 * 81920 + 3)]
    public void SingleFileBundle_IsBundle_SignatureAtChunkBorder_Found(int fillerLength)
    {
        using var bundle = new MemoryStream(Host(4096, fillerLength));
        using var apphost = new MemoryStream(Host(0, fillerLength));

        Assert.True(SingleFileBundle.IsBundle(bundle));
        Assert.False(SingleFileBundle.IsBundle(apphost));
    }
}
