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
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the <c>ContentSniffer</c> class.
/// </summary>
public class ContentSnifferTests
{
    /// <summary>
    ///     Proves that the magic numbers classify executables and archives, and the extension refines the structure.
    /// </summary>
    [Fact]
    public void ContentSniffer_Sniff_MagicNumbers_ClassifyByContent()
    {
        // Act
        var pe = Sniff("a.dll", [0x4D, 0x5A, 0, 0]);
        var elf = Sniff("libx.so", [0x7F, 0x45, 0x4C, 0x46]);
        var script = Sniff("run", [0x23, 0x21, 0x2F]);
        var zip = Sniff("x.zip", [0x50, 0x4B, 3, 4]);
        var nupkg = Sniff("x.nupkg", [0x50, 0x4B, 3, 4]);
        var java = Sniff("X.class", [0xCA, 0xFE, 0xBA, 0xBE]);
        var text = Sniff("README.md", [0x23, 0x20]);

        // Assert
        Assert.True(pe.IsBinary);
        Assert.True(elf.IsBinary);
        Assert.True(script.Executable && !script.IsBinary);
        Assert.True(zip.Archive && !zip.Structured);
        Assert.True(nupkg.Archive && nupkg.Structured);
        Assert.False(java.Executable);
        Assert.False(text.Executable);
        Assert.Equal(FileKind.Documentation, text.Kind);
    }

    /// <summary>
    ///     Classifies a file by magic bytes.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <param name="head">The first bytes.</param>
    /// <returns>The classification.</returns>
    private static ContentClass Sniff(string name, byte[] head) => ContentSniffer.Sniff(name, head, head.Length);
}
