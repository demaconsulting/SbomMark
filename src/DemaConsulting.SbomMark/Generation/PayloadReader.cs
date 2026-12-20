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
using System.Text;
using System.Xml;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     A payload file of a package: its path, hashes and content classification.
/// </summary>
/// <param name="Path">The package-relative path with <c>/</c> separators.</param>
/// <param name="Hashes">The SHA-1, SHA-256 and SHA-512 hashes of the content.</param>
/// <param name="Content">The content classification.</param>
internal sealed record PayloadEntry(string Path, ContentHashes Hashes, ContentClass Content);

/// <summary>
///     What the payload reader found in a package file.
/// </summary>
internal sealed class PayloadContent
{
    /// <summary>
    ///     Gets the payload files in archive order.
    /// </summary>
    public List<PayloadEntry> Entries { get; } = [];

    /// <summary>
    ///     Gets or sets the parsed nuspec, or null when the package has none or it is not well-formed.
    /// </summary>
    public NuspecInfo? Nuspec { get; set; }

    /// <summary>
    ///     Gets or sets the text of the license file that the nuspec names, or null.
    /// </summary>
    public string? LicenseFileText { get; set; }
}

/// <summary>
///     Reads the payload of a <c>.nupkg</c>: enumerates the entries, applies the exclusion list and the path safety
///     rules (decision D12), hashes each file and classifies its content.
/// </summary>
/// <remarks>
///     Stateless and thread-safe. The package file is opened read-only and is never modified.
/// </remarks>
internal static class PayloadReader
{
    /// <summary>
    ///     Reads a package file.
    /// </summary>
    /// <param name="packagePath">The path of an existing <c>.nupkg</c>.</param>
    /// <param name="diagnostics">The diagnostics that receive SBM3008, SBM3012 and the nuspec findings.</param>
    /// <returns>The payload, the nuspec and the license file text.</returns>
    /// <exception cref="InvalidDataException">Thrown when the file is not a zip archive.</exception>
    /// <exception cref="NotSupportedException">Thrown when an entry uses an encryption or compression method that cannot be read.</exception>
    /// <exception cref="EndOfStreamException">Thrown when the data of an entry ends early.</exception>
    public static PayloadContent Read(string packagePath, DiagnosticList diagnostics)
    {
        var result = new PayloadContent();
        using var file = File.OpenRead(packagePath);
        using var archive = new ZipArchive(file, ZipArchiveMode.Read);

        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var entriesByPath = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName;
            if (name.EndsWith('/') || IsExcluded(name))
            {
                continue;
            }

            if (!IsSafe(name))
            {
                diagnostics.Add("SBM3012", name);
                continue;
            }

            if (seen.TryGetValue(name, out var existing))
            {
                diagnostics.Add("SBM3012", existing + " / " + name);
                continue;
            }

            seen[name] = name;
            entriesByPath[name] = entry;
            result.Entries.Add(new PayloadEntry(name, HashOf(entry), Classify(entry)));
        }

        // The nuspec is the root-level .nuspec entry; the license file it names is read from the same archive
        var nuspecEntry = entriesByPath.Values.FirstOrDefault(e =>
            e.FullName.IndexOf('/') < 0 && e.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        if (nuspecEntry != null)
        {
            try
            {
                using var stream = nuspecEntry.Open();
                result.Nuspec = NuspecInfo.Parse(stream);
            }
            catch (XmlException)
            {
                // A malformed nuspec is treated as missing: the caller reports it as a missing identity
                result.Nuspec = null;
            }
        }

        if (result.Nuspec is { LicenseType: "file", License: { } licensePath } &&
            entriesByPath.TryGetValue(licensePath.Replace('\\', '/').TrimStart('/'), out var licenseEntry))
        {
            using var stream = licenseEntry.Open();
            result.LicenseFileText = ReadText(stream);
        }

        if (result.Entries.Count <= 1)
        {
            diagnostics.Add("SBM3008", packagePath);
        }

        return result;
    }

    /// <summary>
    ///     The largest text file (license or notice) that is read, in bytes.
    /// </summary>
    internal const long MaxTextBytes = 4L * 1024 * 1024;

    /// <summary>
    ///     Tells whether an exception of the zip reader means that the archive cannot be read.
    /// </summary>
    /// <remarks>
    ///     A damaged or hostile archive makes the zip reader throw more than <see cref="InvalidDataException"/>: an
    ///     entry with an encryption or compression method that .NET does not support throws
    ///     <see cref="NotSupportedException"/>, and an entry whose data ends early throws
    ///     <see cref="EndOfStreamException"/>. Every reader of a package reports all three as an unreadable archive.
    /// </remarks>
    /// <param name="exception">The exception.</param>
    /// <returns>True when the exception reports an archive that cannot be read.</returns>
    internal static bool IsUnreadableArchive(Exception exception) =>
        exception is InvalidDataException or NotSupportedException or EndOfStreamException;

    /// <summary>
    ///     Reads a text stream as UTF-8 (a byte order mark is honored) and normalizes the line endings to LF.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <returns>The text with LF line endings, or null when the stream holds more than <see cref="MaxTextBytes"/> bytes.</returns>
    internal static string? ReadText(Stream stream)
    {
        var bytes = BoundedReader.ReadBytes(stream, MaxTextBytes);
        if (bytes == null)
        {
            return null;
        }

        using var reader = new StreamReader(new MemoryStream(bytes, false), new UTF8Encoding(false), true);
        return reader.ReadToEnd().Replace("\r\n", "\n").Replace('\r', '\n');
    }

    /// <summary>
    ///     Checks the exclusion list of decision D12, compared without regard to case.
    /// </summary>
    /// <param name="name">The entry name.</param>
    /// <returns>True when the entry is packer bookkeeping and not payload.</returns>
    internal static bool IsExcluded(string name) =>
        string.Equals(name, "[Content_Types].xml", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, ".signature.p7s", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("_rels/", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("package/", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("_manifest/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Checks the path safety rules of decision D12.
    /// </summary>
    /// <param name="name">The entry name.</param>
    /// <returns>False for rooted paths, drive letters, <c>..</c> segments and control characters.</returns>
    private static bool IsSafe(string name)
    {
        if (name.Length == 0 || name[0] is '/' or '\\' || name.Any(c => c < ' ') ||
            (name.Length >= 2 && name[1] == ':' && char.IsLetter(name[0])))
        {
            return false;
        }

        return !name.Replace('\\', '/').Split('/').Any(segment => segment == "..");
    }

    /// <summary>
    ///     Hashes an entry in one streaming pass.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The SHA-1, SHA-256 and SHA-512 hashes.</returns>
    private static ContentHashes HashOf(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        return ContentHashes.ComputeFileHashes(stream);
    }

    /// <summary>
    ///     Classifies an entry from its first bytes.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The classification.</returns>
    private static ContentClass Classify(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        var head = new byte[ContentSniffer.HeadLength];
        var length = 0;
        int read;
        while (length < head.Length && (read = stream.Read(head, length, head.Length - length)) > 0)
        {
            length += read;
        }

        return ContentSniffer.Sniff(entry.FullName, head, length);
    }
}
