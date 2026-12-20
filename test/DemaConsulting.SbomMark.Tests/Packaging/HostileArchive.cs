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

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     Damages a package archive the way a hostile or corrupt package is damaged, for the tests of the hostile input
///     handling of the package readers.
/// </summary>
internal static class HostileArchive
{
    /// <summary>
    ///     The bit of the general purpose flag of a zip entry that marks it as encrypted.
    /// </summary>
    private const byte Encrypted = 0x01;

    /// <summary>
    ///     Marks every entry of an archive as encrypted, which the zip reader of .NET 11 refuses with
    ///     <see cref="NotSupportedException"/> when the entry is opened without a password (the reader of .NET 10
    ///     ignores the flag).
    /// </summary>
    /// <remarks>
    ///     The encryption bit of the general purpose flag is set in every local file header and every central directory header;
    ///     the archive stays a well-formed zip file whose entries are listed.
    /// </remarks>
    /// <param name="package">The path of the archive, which is changed in place.</param>
    public static void MarkEncrypted(string package)
    {
        var bytes = File.ReadAllBytes(package);
        for (var i = 0; i + 4 <= bytes.Length; i++)
        {
            if (bytes[i] != 0x50 || bytes[i + 1] != 0x4B)
            {
                continue;
            }

            // The flag follows the signature and the version (local header) or the two versions (central header)
            if (bytes[i + 2] == 0x03 && bytes[i + 3] == 0x04 && i + 6 < bytes.Length)
            {
                bytes[i + 6] |= Encrypted;
            }
            else if (bytes[i + 2] == 0x01 && bytes[i + 3] == 0x02 && i + 8 < bytes.Length)
            {
                bytes[i + 8] |= Encrypted;
            }
        }

        File.WriteAllBytes(package, bytes);
    }

    /// <summary>
    ///     Adds an entry of spaces to an archive: a few kilobytes in the archive that expand to the given size.
    /// </summary>
    /// <param name="package">The path of the archive.</param>
    /// <param name="name">The entry name.</param>
    /// <param name="size">The expanded size, in bytes.</param>
    public static void AddExpandingEntry(string package, string name, long size)
    {
        using var archive = ZipFile.Open(package, ZipArchiveMode.Update);
        using var stream = archive.CreateEntry(name, CompressionLevel.Optimal).Open();
        var block = new byte[81920];
        Array.Fill(block, (byte)' ');
        for (var written = 0L; written < size; written += block.Length)
        {
            stream.Write(block, 0, (int)Math.Min(block.Length, size - written));
        }
    }

    /// <summary>
    ///     Adds many small entries with the same text to an archive, opening it once.
    /// </summary>
    /// <param name="package">The path of the archive.</param>
    /// <param name="names">The entry names.</param>
    /// <param name="text">The text of every entry.</param>
    public static void AddEntries(string package, IEnumerable<string> names, string text)
    {
        using var archive = ZipFile.Open(package, ZipArchiveMode.Update);
        foreach (var name in names)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write(text);
        }
    }
}
