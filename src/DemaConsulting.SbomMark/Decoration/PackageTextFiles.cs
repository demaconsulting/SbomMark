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


using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     Reads the text files of a package (or of the payload folder of a folder SBOM) that a decoration takes a license
///     text or a copyright from.
/// </summary>
/// <remarks>
///     <para>
///         A file is used only when the document lists it as a payload file, and only when the bytes that are read
///         have the SHA-256 that the document records for it (decision D77): the text that reaches the SBOM is the text
///         of the hashed file, even when the package changes between the two reads. At most
///         <see cref="MaxBytes"/> bytes are read. A file whose first non-blank bytes are <c>{\rtf</c> is converted by
///         <see cref="RtfText"/>, whatever its name; any other file is UTF-8 text (a byte order mark is honored; a
///         byte that is not UTF-8 becomes U+FFFD, as in every other file read of SbomMark), and
///         one that holds a NUL byte is not text. The line ends of the result are LF.
///     </para>
///     <para>
///         The operations return a message instead of throwing for a file that cannot be used, so the engine reports
///         every such file as SBM4012. Instances are immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class PackageTextFiles
{
    /// <summary>
    ///     The largest file that is read, in bytes.
    /// </summary>
    public const long MaxBytes = PayloadReader.MaxTextBytes;

    /// <summary>
    ///     The longest copyright text that is taken from a file, in characters: a whole license text is not a copyright.
    /// </summary>
    public const int MaxCopyrightLength = 16 * 1024;

    private readonly string? _packagePath;
    private readonly string? _directory;

    /// <summary>
    ///     Initializes a source over a package file or a payload folder.
    /// </summary>
    /// <param name="packagePath">The path of the <c>.nupkg</c>, or null.</param>
    /// <param name="directory">The payload folder, or null.</param>
    private PackageTextFiles(string? packagePath, string? directory)
    {
        _packagePath = packagePath;
        _directory = directory;
    }

    /// <summary>
    ///     Creates the source of a generation run: the payload folder when there is one, else the package.
    /// </summary>
    /// <param name="packagePath">The path of the <c>.nupkg</c>, or null.</param>
    /// <param name="payloadDirectory">The payload folder, or null.</param>
    /// <returns>The source, or null when the run has neither.</returns>
    public static PackageTextFiles? Create(string? packagePath, string? payloadDirectory)
    {
        if (!string.IsNullOrWhiteSpace(payloadDirectory))
        {
            return new PackageTextFiles(null, payloadDirectory);
        }

        return string.IsNullOrWhiteSpace(packagePath) ? null : new PackageTextFiles(packagePath, null);
    }

    /// <summary>
    ///     Reads the text of a file of the package.
    /// </summary>
    /// <param name="model">The model, which lists the payload files and their hashes.</param>
    /// <param name="path">The package-relative path with <c>/</c> separators.</param>
    /// <param name="text">The text with LF line ends, or empty on failure.</param>
    /// <param name="problem">Why the file cannot be used, or null.</param>
    /// <returns>True when the text was read.</returns>
    public bool TryReadText(SbomModel model, string path, out string text, out string? problem)
    {
        text = string.Empty;
        var entry = model.Files.TryGetValue("file:" + path, out var byKey)
            ? byKey
            : model.Files.Values.FirstOrDefault(f => string.Equals(f.Path, path, StringComparison.Ordinal));
        if (entry == null)
        {
            problem = "it is not a file of the package";
            return false;
        }

        var expected = entry.Hashes[HashAlgorithmId.Sha256];
        if (expected == null)
        {
            problem = "the document records no SHA-256 for it";
            return false;
        }

        byte[]? bytes;
        try
        {
            bytes = ReadBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or
                                       InvalidDataException or ArgumentException)
        {
            problem = "it cannot be read: " + ex.Message;
            return false;
        }

        if (bytes == null)
        {
            problem = $"it is larger than {MaxBytes / (1024 * 1024)} MiB";
            return false;
        }

        if (!string.Equals(ContentHashes.ToHex(SHA256.HashData(bytes)), expected, StringComparison.OrdinalIgnoreCase))
        {
            problem = "its content differs from the SHA-256 that the document records for it (the package changed while it was read)";
            return false;
        }

        return TryDecode(bytes, out text, out problem);
    }

    /// <summary>
    ///     Decodes the bytes of a text file: RTF is converted, anything else is UTF-8.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="text">The text with LF line ends and no surrounding blank lines, or empty on failure.</param>
    /// <param name="problem">Why the bytes are not usable text, or null.</param>
    /// <returns>True when the text was decoded and is not empty.</returns>
    public static bool TryDecode(byte[] bytes, out string text, out string? problem)
    {
        if (RtfText.IsRtf(bytes))
        {
            if (!RtfText.TryConvert(bytes, out text, out var rtfProblem))
            {
                problem = "it is RTF that cannot be read: " + rtfProblem;
                return false;
            }
        }
        else
        {
            if (Array.IndexOf(bytes, (byte)0) >= 0)
            {
                text = string.Empty;
                problem = "it is not a text file (it holds a NUL byte)";
                return false;
            }

            using var reader = new StreamReader(new MemoryStream(bytes, false), new UTF8Encoding(false), true);
            text = reader.ReadToEnd().Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        }

        if (text.Trim().Length == 0)
        {
            text = string.Empty;
            problem = "it holds no text";
            return false;
        }

        problem = null;
        return true;
    }

    /// <summary>
    ///     Selects the copyright from the text of a file: the first line that matches a pattern, a numbered line, or the
    ///     whole text.
    /// </summary>
    /// <param name="text">The text with LF line ends.</param>
    /// <param name="pattern">The pattern that a line (without its surrounding blanks) must match, or null.</param>
    /// <param name="line">The number of the line, from 1, or null.</param>
    /// <param name="copyright">The copyright, trimmed, or empty on failure.</param>
    /// <param name="problem">Why no copyright can be taken, or null.</param>
    /// <returns>True when a copyright was selected.</returns>
    public static bool TrySelectCopyright(string text, Regex? pattern, int? line, out string copyright, out string? problem)
    {
        copyright = string.Empty;
        string selected;
        if (line != null)
        {
            var lines = text.Split('\n');
            if (line.Value < 1 || line.Value > lines.Length)
            {
                problem = $"it has {lines.Length} lines, so line {line.Value} does not exist";
                return false;
            }

            selected = lines[line.Value - 1].Trim();
            if (selected.Length == 0)
            {
                problem = $"its line {line.Value} is blank";
                return false;
            }
        }
        else if (pattern != null)
        {
            try
            {
                selected = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && pattern.IsMatch(l)) ?? string.Empty;
            }
            catch (RegexMatchTimeoutException)
            {
                problem = $"matching the pattern '{pattern}' took too long";
                return false;
            }

            if (selected.Length == 0)
            {
                problem = $"no line matches the pattern '{pattern}'";
                return false;
            }
        }
        else
        {
            selected = text.Trim();
        }

        if (selected.Length > MaxCopyrightLength)
        {
            problem = $"the copyright text is longer than {MaxCopyrightLength} characters; name the line with copyright-pattern or copyright-line";
            return false;
        }

        copyright = selected;
        problem = null;
        return true;
    }

    /// <summary>
    ///     Reads the bytes of a file of the package or the folder.
    /// </summary>
    /// <param name="path">The package-relative path.</param>
    /// <returns>The bytes, or null when the file is larger than the limit.</returns>
    /// <exception cref="FileNotFoundException">Thrown when the package or the folder does not hold the file.</exception>
    private byte[]? ReadBytes(string path)
    {
        if (_directory != null)
        {
            var root = Path.GetFullPath(_directory);
            var full = Path.GetFullPath(Path.Join(root, path));
            if (!full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new FileNotFoundException("the path leaves the payload folder", path);
            }

            using var file = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return BoundedReader.ReadBytes(file, MaxBytes);
        }

        using var package = File.OpenRead(_packagePath!);
        using var archive = new ZipArchive(package, ZipArchiveMode.Read);
        var entry = archive.Entries.FirstOrDefault(e => string.Equals(e.FullName, path, StringComparison.Ordinal));
        if (entry == null)
        {
            throw new FileNotFoundException("the package has no such entry", path);
        }

        using var stream = entry.Open();
        return BoundedReader.ReadBytes(stream, MaxBytes);
    }
}
