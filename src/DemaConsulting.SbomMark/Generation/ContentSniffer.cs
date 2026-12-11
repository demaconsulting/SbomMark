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

using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The classification of a file by its content: the BSI executable, archive and structured properties and the
///     content kind.
/// </summary>
/// <param name="Executable">True for a native or managed executable image or a script with an interpreter line.</param>
/// <param name="Archive">True for a container format such as zip, gzip, tar, cab or an MSI.</param>
/// <param name="Structured">True for an archive with a defined manifest (<c>.nupkg</c>, <c>.msi</c>, <c>.jar</c>, OPC).</param>
/// <param name="Kind">The content kind of the file.</param>
/// <param name="StaticLibrary">True for a static library (an <c>!&lt;arch&gt;</c> archive: a COFF <c>.lib</c> or a Unix <c>.a</c>).</param>
internal sealed record ContentClass(bool Executable, bool Archive, bool Structured, FileKind Kind, bool StaticLibrary = false)
{
    /// <summary>
    ///     Gets whether the file is a binary image (a PE, ELF or Mach-O file), as opposed to a script.
    /// </summary>
    public bool IsBinary => Executable && Kind == FileKind.Binary;
}

/// <summary>
///     Classifies a file as executable, archive or structured from its first bytes (decision D22).
/// </summary>
/// <remarks>
///     Offline and deterministic: a fixed magic number table decides, and the file extension only refines the
///     structured flag and the content kind. Stateless and thread-safe.
/// </remarks>
internal static class ContentSniffer
{
    /// <summary>
    ///     The number of leading bytes that the sniffer needs (the tar magic ends at offset 262).
    /// </summary>
    public const int HeadLength = 512;

    /// <summary>
    ///     The extensions of archives that have a defined manifest.
    /// </summary>
    private static readonly string[] StructuredExtensions =
        [".nupkg", ".snupkg", ".msi", ".msix", ".jar", ".vsix", ".docx", ".xlsx", ".pptx"];

    /// <summary>
    ///     The extensions of source files.
    /// </summary>
    private static readonly string[] SourceExtensions =
        [".cs", ".vb", ".fs", ".c", ".cc", ".cpp", ".h", ".hpp", ".js", ".ts", ".py", ".ps1", ".sh", ".java", ".go"];

    /// <summary>
    ///     The extensions of text files.
    /// </summary>
    private static readonly string[] TextExtensions =
        [".txt", ".json", ".xml", ".props", ".targets", ".nuspec", ".config", ".yaml", ".yml", ".csproj", ".resx"];

    /// <summary>
    ///     The extensions of documentation files.
    /// </summary>
    private static readonly string[] DocumentationExtensions = [".md", ".rst", ".pdf", ".html", ".htm"];

    /// <summary>
    ///     The extensions of image files.
    /// </summary>
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".svg", ".ico", ".bmp"];

    /// <summary>
    ///     Classifies a file.
    /// </summary>
    /// <param name="path">The path or name of the file, used for its extension.</param>
    /// <param name="head">The first bytes of the file (at most <see cref="HeadLength"/> are used).</param>
    /// <param name="length">The number of valid bytes in <paramref name="head"/>.</param>
    /// <returns>The classification.</returns>
    public static ContentClass Sniff(string path, byte[] head, int length)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();

        // Executable images: PE, ELF, Mach-O (and the universal binary magic, unless it is a Java class file)
        if (StartsWith(head, length, 0x4D, 0x5A) ||
            StartsWith(head, length, 0x7F, 0x45, 0x4C, 0x46) ||
            StartsWith(head, length, 0xFE, 0xED, 0xFA, 0xCE) ||
            StartsWith(head, length, 0xFE, 0xED, 0xFA, 0xCF) ||
            StartsWith(head, length, 0xCE, 0xFA, 0xED, 0xFE) ||
            StartsWith(head, length, 0xCF, 0xFA, 0xED, 0xFE) ||
            (StartsWith(head, length, 0xCA, 0xFE, 0xBA, 0xBE) && extension != ".class"))
        {
            return new ContentClass(true, false, false, FileKind.Binary);
        }

        // A static library: an `!<arch>` archive of object files (a COFF .lib, a Unix .a). It is code that a linker
        // takes into an image, so it is a binary file type, but it is neither an executable nor an archive that can be
        // unpacked (decision D39). Other ar archives (a .deb, for example) are not libraries.
        if ((extension is ".lib" or ".a") && StartsWith(head, length, 0x21, 0x3C, 0x61, 0x72, 0x63, 0x68, 0x3E, 0x0A))
        {
            return new ContentClass(false, false, false, FileKind.Binary, true);
        }

        // A script with an interpreter line
        if (StartsWith(head, length, 0x23, 0x21))
        {
            return new ContentClass(true, false, false, FileKind.Application);
        }

        if (IsArchive(head, length))
        {
            return new ContentClass(false, true, Array.IndexOf(StructuredExtensions, extension) >= 0, FileKind.Archive);
        }

        return new ContentClass(false, false, false, KindByExtension(extension));
    }

    /// <summary>
    ///     Checks the archive magic numbers: zip, gzip, tar, cab, compound file (MSI), 7-Zip and RAR.
    /// </summary>
    /// <param name="head">The first bytes.</param>
    /// <param name="length">The number of valid bytes.</param>
    /// <returns>True when the bytes start an archive.</returns>
    private static bool IsArchive(byte[] head, int length) =>
        StartsWith(head, length, 0x50, 0x4B, 0x03, 0x04) ||
        StartsWith(head, length, 0x50, 0x4B, 0x05, 0x06) ||
        StartsWith(head, length, 0x1F, 0x8B) ||
        StartsWith(head, length, 0x4D, 0x53, 0x43, 0x46) ||
        StartsWith(head, length, 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1) ||
        StartsWith(head, length, 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C) ||
        StartsWith(head, length, 0x52, 0x61, 0x72, 0x21) ||
        (length >= 262 && head[257] == 'u' && head[258] == 's' && head[259] == 't' && head[260] == 'a' &&
         head[261] == 'r');

    /// <summary>
    ///     Gets the content kind of a non-executable, non-archive file from its extension.
    /// </summary>
    /// <param name="extension">The lowercase extension with its dot.</param>
    /// <returns>The kind.</returns>
    private static FileKind KindByExtension(string extension)
    {
        if (Array.IndexOf(SourceExtensions, extension) >= 0)
        {
            return FileKind.Source;
        }

        if (Array.IndexOf(DocumentationExtensions, extension) >= 0)
        {
            return FileKind.Documentation;
        }

        if (Array.IndexOf(ImageExtensions, extension) >= 0)
        {
            return FileKind.Image;
        }

        return Array.IndexOf(TextExtensions, extension) >= 0 ? FileKind.Text : FileKind.Other;
    }

    /// <summary>
    ///     Checks whether the valid bytes start with a magic number.
    /// </summary>
    /// <param name="head">The bytes.</param>
    /// <param name="length">The number of valid bytes.</param>
    /// <param name="magic">The magic number.</param>
    /// <returns>True when the bytes start with the magic number.</returns>
    private static bool StartsWith(byte[] head, int length, params byte[] magic)
    {
        if (length < magic.Length)
        {
            return false;
        }

        for (var i = 0; i < magic.Length; i++)
        {
            if (head[i] != magic[i])
            {
                return false;
            }
        }

        return true;
    }
}
