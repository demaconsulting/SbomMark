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


using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Generation;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Unit tests for the <see cref="PackageTextFiles"/> class.
/// </summary>
public class PackageTextFilesTests
{
    /// <summary>
    ///     Creates a model that lists payload files with the SHA-256 of the given content.
    /// </summary>
    /// <param name="files">The package-relative paths and the content that the document records.</param>
    /// <returns>The model.</returns>
    internal static SbomModel ModelOf(params (string Path, byte[] Content)[] files)
    {
        var model = new SbomModel();
        foreach (var (path, content) in files)
        {
            var entry = new FileEntry { Key = "file:" + path, Path = path };
            entry.Hashes.Add(HashAlgorithmId.Sha256, ContentHashes.ToHex(SHA256.HashData(content)));
            model.Files[entry.Key] = entry;
        }

        return model;
    }

    /// <summary>
    ///     Writes a package that holds files and returns a source over it.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="files">The files of the package.</param>
    /// <returns>The source.</returns>
    private static PackageTextFiles PackageOf(PackageFixture fixture, IDictionary<string, byte[]> files) =>
        PackageTextFiles.Create(
            fixture.WriteNupkg("demo.1.0.0.nupkg", PackageFixture.Nuspec("Demo", "1.0.0"), files, "demo.nuspec"),
            null)!;

    /// <summary>
    ///     Reads a file that must be usable.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="model">The model.</param>
    /// <param name="path">The path.</param>
    /// <returns>The text.</returns>
    private static string Read(PackageTextFiles source, SbomModel model, string path)
    {
        Assert.True(source.TryReadText(model, path, out var text, out var problem), problem);
        Assert.Null(problem);
        return text;
    }

    /// <summary>
    ///     Reads a file that must not be usable.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="model">The model.</param>
    /// <param name="path">The path.</param>
    /// <returns>The reason.</returns>
    private static string Refuse(PackageTextFiles source, SbomModel model, string path)
    {
        Assert.False(source.TryReadText(model, path, out var text, out var problem));
        Assert.Equal(string.Empty, text);
        return Assert.IsType<string>(problem);
    }

    /// <summary>
    ///     Proves that a plain text file is read from a package and from a payload folder with the same result:
    ///     UTF-8 with a byte order mark and CRLF line ends gives LF text without the mark and without surrounding blank
    ///     lines.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TryReadText_PlainTextFromPackageAndFolder_SameLfText()
    {
        // Arrange: a UTF-8 file with a BOM, CRLF and a non-ASCII character, in a package and in a folder
        var content = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("\r\nCopyright \u00a9 2024 Example\r\nsecond line\r\n\r\n")).ToArray();
        var model = ModelOf(("docs/COPYRIGHT.txt", content));
        using var fixture = new PackageFixture();
        var folder = Path.Join(fixture.Root, "payload");
        Directory.CreateDirectory(Path.Join(folder, "docs"));
        File.WriteAllBytes(Path.Join(folder, "docs", "COPYRIGHT.txt"), content);

        // Act
        var fromPackage = Read(PackageOf(fixture, new Dictionary<string, byte[]> { ["docs/COPYRIGHT.txt"] = content }), model, "docs/COPYRIGHT.txt");
        var fromFolder = Read(PackageTextFiles.Create(null, folder)!, model, "docs/COPYRIGHT.txt");

        // Assert
        Assert.Equal("Copyright \u00a9 2024 Example\nsecond line", fromPackage);
        Assert.Equal(fromPackage, fromFolder);
    }

    /// <summary>
    ///     Proves that RTF is recognized by its signature, whatever the name of the file: a <c>.txt</c> file that holds
    ///     RTF is stripped, and a <c>.rtf</c> file that holds plain text is read as plain text.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TryReadText_RtfDetectedBySignatureNotName()
    {
        // Arrange
        var rtf = Encoding.ASCII.GetBytes(RtfTextTests.PandocShaped);
        var plain = Encoding.UTF8.GetBytes("Plain {\\rtf not at the start}");
        var model = ModelOf(("docs/COPYING.txt", rtf), ("docs/COPYING.rtf", plain));
        using var fixture = new PackageFixture();
        var source = PackageOf(fixture, new Dictionary<string, byte[]> { ["docs/COPYING.txt"] = rtf, ["docs/COPYING.rtf"] = plain });

        // Act / Assert
        Assert.Equal(RtfTextTests.PandocShapedText, Read(source, model, "docs/COPYING.txt"));
        Assert.Equal("Plain {\\rtf not at the start}", Read(source, model, "docs/COPYING.rtf"));
    }

    /// <summary>
    ///     Proves that a path that the document does not list is refused, whatever the package holds: a file of the
    ///     package that the document leaves out (the packaging bookkeeping), a path with a parent segment, and the
    ///     same path in another case.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TryReadText_PathNotListedByTheDocument_Refused()
    {
        // Arrange: the package holds more files than the document lists
        var model = ModelOf(("docs/COPYING.txt", Encoding.UTF8.GetBytes("license")));
        using var fixture = new PackageFixture();
        var source = PackageOf(fixture, new Dictionary<string, byte[]>
        {
            ["docs/COPYING.txt"] = Encoding.UTF8.GetBytes("license"),
            ["docs/OTHER.txt"] = Encoding.UTF8.GetBytes("other"),
        });

        // Act / Assert
        Assert.Contains("not a file of the package", Refuse(source, model, "docs/OTHER.txt"), StringComparison.Ordinal);
        Assert.Contains("not a file of the package", Refuse(source, model, "_manifest/spdx_2.3/manifest.spdx.json"), StringComparison.Ordinal);
        Assert.Contains("not a file of the package", Refuse(source, model, "docs/../docs/COPYING.txt"), StringComparison.Ordinal);
        Assert.Contains("not a file of the package", Refuse(source, model, "DOCS/COPYING.txt"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file that the document lists but the package does not hold, and a listed path that leaves
    ///     the payload folder, are refused with a message and no exception.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TryReadText_ListedButMissingOrOutsideTheFolder_Refused()
    {
        // Arrange: the document lists a file that the package lacks and a parent path that a folder must not follow
        var content = Encoding.UTF8.GetBytes("license");
        var model = ModelOf(("docs/GONE.txt", content), ("../outside.txt", content));
        using var fixture = new PackageFixture();
        var package = PackageOf(fixture, new Dictionary<string, byte[]> { ["docs/OTHER.txt"] = content });
        var folder = Path.Join(fixture.Root, "payload");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Join(fixture.Root, "outside.txt"), content);

        // Act / Assert
        Assert.Contains("cannot be read", Refuse(package, model, "docs/GONE.txt"), StringComparison.Ordinal);
        var source = PackageTextFiles.Create(null, folder)!;
        Assert.Contains("cannot be read", Refuse(source, model, "docs/GONE.txt"), StringComparison.Ordinal);
        Assert.Contains("cannot be read", Refuse(source, model, "../outside.txt"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the bytes that are read must have the SHA-256 that the document records: a file that changed
    ///     after it was hashed is refused, and so is a document that records no SHA-256.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TryReadText_ContentDiffersFromRecordedHash_Refused()
    {
        // Arrange: the document recorded the first text, and the package now holds another
        var model = ModelOf(("docs/COPYING.txt", Encoding.UTF8.GetBytes("the text that was hashed")));
        using var fixture = new PackageFixture();
        var source = PackageOf(fixture, new Dictionary<string, byte[]> { ["docs/COPYING.txt"] = Encoding.UTF8.GetBytes("a text that changed") });

        // Act / Assert
        Assert.Contains("differs from the SHA-256", Refuse(source, model, "docs/COPYING.txt"), StringComparison.Ordinal);
        var withoutHash = new SbomModel();
        withoutHash.Files["file:docs/COPYING.txt"] = new FileEntry { Key = "file:docs/COPYING.txt", Path = "docs/COPYING.txt" };
        Assert.Contains("no SHA-256", Refuse(source, withoutHash, "docs/COPYING.txt"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the limits: a file larger than 4 MiB, a binary file (a NUL byte), RTF that cannot be read, and a file
    ///     without text are each refused with a message that says why.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TryReadText_TooLargeBinaryBrokenRtfOrEmpty_Refused()
    {
        // Arrange
        var large = new byte[(int)PackageTextFiles.MaxBytes + 1];
        Array.Fill(large, (byte)'a');
        var binary = Encoding.UTF8.GetBytes("text\0text");
        var broken = Encoding.ASCII.GetBytes("{\\rtf1 {unbalanced");
        var blank = Encoding.UTF8.GetBytes(" \r\n\t\r\n");
        var tables = Encoding.ASCII.GetBytes("{\\rtf1{\\fonttbl{\\f0 F;}}}");
        var model = ModelOf(("large.txt", large), ("binary.txt", binary), ("broken.rtf", broken), ("blank.txt", blank), ("tables.rtf", tables));
        using var fixture = new PackageFixture();
        var source = PackageOf(fixture, new Dictionary<string, byte[]>
        {
            ["large.txt"] = large,
            ["binary.txt"] = binary,
            ["broken.rtf"] = broken,
            ["blank.txt"] = blank,
            ["tables.rtf"] = tables,
        });

        // Act / Assert
        Assert.Contains("larger than 4 MiB", Refuse(source, model, "large.txt"), StringComparison.Ordinal);
        Assert.Contains("NUL", Refuse(source, model, "binary.txt"), StringComparison.Ordinal);
        Assert.Contains("RTF that cannot be read", Refuse(source, model, "broken.rtf"), StringComparison.Ordinal);
        Assert.Contains("no text", Refuse(source, model, "blank.txt"), StringComparison.Ordinal);
        Assert.Contains("no text", Refuse(source, model, "tables.rtf"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a byte that is not UTF-8 does not make a file unreadable: it decodes to the replacement character,
    ///     as in every other file read of SbomMark, and never throws.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TryDecode_InvalidUtf8Byte_ReadAsReplacementCharacter()
    {
        // Arrange: a Latin-1 copyright sign (0xA9) is not valid UTF-8
        byte[] bytes = [(byte)'C', (byte)'o', (byte)'p', (byte)'y', (byte)' ', 0xA9, (byte)' ', (byte)'A'];

        // Act
        var decoded = PackageTextFiles.TryDecode(bytes, out var text, out var problem);

        // Assert
        Assert.True(decoded);
        Assert.Null(problem);
        Assert.Equal("Copy \uFFFD A", text);
    }

    /// <summary>
    ///     Proves that the source is the payload folder when there is one, the package otherwise, and none when the run
    ///     has neither.
    /// </summary>
    [Fact]
    public void PackageTextFiles_Create_FolderPreferredThenPackageThenNone()
    {
        // Act / Assert
        Assert.NotNull(PackageTextFiles.Create("a.nupkg", null));
        Assert.NotNull(PackageTextFiles.Create(null, "folder"));
        Assert.NotNull(PackageTextFiles.Create("a.nupkg", "folder"));
        Assert.Null(PackageTextFiles.Create(null, null));
        Assert.Null(PackageTextFiles.Create(" ", string.Empty));
    }

    /// <summary>
    ///     Proves that the copyright is the first line that matches the pattern, trimmed, whatever the blanks around it.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TrySelectCopyright_Pattern_FirstMatchingLineTrimmed()
    {
        // Arrange: the Pandoc layout, with an indented second match that must not win
        const string text = "Pandoc\n  Copyright (C) 2006-2024 John Example <jgm at example dot org>  \nCopyright (C) 1999 Other\n";
        var pattern = new Regex("^Copyright", RegexOptions.NonBacktracking);

        // Act
        var found = PackageTextFiles.TrySelectCopyright(text, pattern, null, out var copyright, out var problem);

        // Assert: the pattern is matched against the trimmed line
        Assert.True(found, problem);
        Assert.Equal("Copyright (C) 2006-2024 John Example <jgm at example dot org>", copyright);
    }

    /// <summary>
    ///     Proves that a line number selects that line, and that a line that does not exist or is blank is refused.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TrySelectCopyright_LineNumber_SelectedOrRefused()
    {
        // Arrange
        const string text = "first\nCopyright 2024 Example\n\nlast";

        // Act / Assert
        Assert.True(PackageTextFiles.TrySelectCopyright(text, null, 2, out var copyright, out _));
        Assert.Equal("Copyright 2024 Example", copyright);
        Assert.False(PackageTextFiles.TrySelectCopyright(text, null, 3, out var blank, out var blankProblem));
        Assert.Equal(string.Empty, blank);
        Assert.Contains("blank", blankProblem, StringComparison.Ordinal);
        Assert.False(PackageTextFiles.TrySelectCopyright(text, null, 5, out _, out var range));
        Assert.Contains("4 lines", range, StringComparison.Ordinal);
        Assert.False(PackageTextFiles.TrySelectCopyright(text, null, 0, out _, out _));
    }

    /// <summary>
    ///     Proves that a pattern without a match is refused, and that without a pattern or a line the whole text is the
    ///     copyright, up to the length limit.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TrySelectCopyright_NoMatchWholeFileAndLengthLimit()
    {
        // Arrange
        const string text = "Copyright 2024 Example\nAll rights reserved.";

        // Act / Assert: no line matches
        Assert.False(PackageTextFiles.TrySelectCopyright(text, new Regex("^Licensed", RegexOptions.NonBacktracking), null, out _, out var problem));
        Assert.Contains("no line matches", problem, StringComparison.Ordinal);

        // Act / Assert: the whole file, and a file that is too long to be a copyright
        Assert.True(PackageTextFiles.TrySelectCopyright(text, null, null, out var whole, out _));
        Assert.Equal(text, whole);
        Assert.False(PackageTextFiles.TrySelectCopyright(new string('x', PackageTextFiles.MaxCopyrightLength + 1), null, null, out _, out var tooLong));
        Assert.Contains("copyright-pattern", tooLong, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a pattern that a hostile text cannot slow down is matched in linear time: a long line against a
    ///     pattern that would explode a backtracking engine.
    /// </summary>
    [Fact]
    public void PackageTextFiles_TrySelectCopyright_HostilePattern_ReturnsQuickly()
    {
        // Arrange: a nested quantifier against a long line that nearly matches
        var text = new string('a', 100_000) + "!";
        var pattern = new Regex("^(a+)+$", RegexOptions.NonBacktracking);

        // Act
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var found = PackageTextFiles.TrySelectCopyright(text, pattern, null, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Contains("no line matches", problem, StringComparison.Ordinal);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
    }
}
