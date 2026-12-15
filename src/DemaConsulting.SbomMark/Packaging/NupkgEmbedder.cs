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

using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace DemaConsulting.SbomMark.Packaging;

/// <summary>
///     Embeds SBOMs and notices into a NuGet package atomically (decisions D1, D7, D19 and D25).
/// </summary>
/// <remarks>
///     The package is locked exclusively, copied to <c>{package}.sbommark-{pid}.tmp</c> in its own directory, changed
///     in the copy and replaced by the copy. The original is untouched and the temporary file is deleted on any
///     failure or cancellation. Stateless and thread-safe.
/// </remarks>
internal static class NupkgEmbedder
{
    /// <summary>
    ///     The package path of the embedded CycloneDX 1.6 SBOM.
    /// </summary>
    internal const string CycloneDxPath = "_manifest/cyclonedx_1.6/manifest.cdx.json";

    /// <summary>
    ///     The package path of the embedded SPDX 2.3 SBOM.
    /// </summary>
    internal const string SpdxPath = "_manifest/spdx_2.3/manifest.spdx.json";

    /// <summary>
    ///     The package path of the embedded third-party notices.
    /// </summary>
    internal const string NoticesPath = "_manifest/notices/THIRD-PARTY-NOTICES.md";

    /// <summary>
    ///     The folder of a package that holds the embedded documents.
    /// </summary>
    private const string ManifestFolder = "_manifest/";

    /// <summary>
    ///     The name of the entry that holds the signature of a signed package.
    /// </summary>
    private const string SignatureEntry = ".signature.p7s";

    /// <summary>
    ///     The earliest time of a zip entry (the DOS epoch).
    /// </summary>
    private static readonly DateTime MinimumEntryTime = new(1980, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

    /// <summary>
    ///     The latest time of a zip entry at two-second resolution (the DOS range).
    /// </summary>
    private static readonly DateTime MaximumEntryTime = new(2107, 12, 31, 23, 59, 58, DateTimeKind.Unspecified);

    /// <summary>
    ///     The UTF-8 encoding without a byte order mark.
    /// </summary>
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>
    ///     Embeds the documents into a package.
    /// </summary>
    /// <param name="packagePath">The package path.</param>
    /// <param name="document">The document to embed.</param>
    /// <param name="options">The embed options.</param>
    /// <param name="beforeReplace">A seam for tests: called after the copy is complete and before it replaces the package.</param>
    /// <returns>The diagnostics of the writers and of the embedding.</returns>
    /// <exception cref="ArgumentException">Thrown when the path or the options are invalid or the list of formats is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the list of formats holds a value that is not a defined <see cref="SbomFormat"/>.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    /// <exception cref="SbomException">Thrown with an error diagnostic when the package cannot be embedded into.</exception>
    public static IReadOnlyList<SbomDiagnostic> Embed(
        string packagePath,
        SbomDocument document,
        SbomEmbedOptions options,
        Action? beforeReplace = null)
    {
        if (string.IsNullOrWhiteSpace(packagePath))
        {
            throw new ArgumentException("The package path is empty.", nameof(packagePath));
        }

        var fileName = Path.GetFileName(packagePath);
        if (fileName.EndsWith(".snupkg", StringComparison.OrdinalIgnoreCase) ||
            fileName.EndsWith(".symbols.nupkg", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("A symbol package is never modified.", nameof(packagePath));
        }

        if (options.Formats.Count == 0)
        {
            throw new ArgumentException("At least one format is required.", nameof(options));
        }

        // Reject an undefined value before the package is touched; it would otherwise embed nothing for it
        if (options.Formats.Any(f => !Enum.IsDefined(f)))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                options.Formats.First(f => !Enum.IsDefined(f)),
                "The format is not a defined SbomFormat value.");
        }

        var fullPath = Path.GetFullPath(packagePath);
        if (!File.Exists(fullPath))
        {
            throw DiagnosticCatalog.Exception("SBM3007", fullPath, null, null);
        }

        // Write every document to memory first, so that a failing writer never touches the package
        var cancellationToken = options.CancellationToken;
        var diagnostics = new List<SbomDiagnostic>();
        var entries = CreateEntries(document, options, diagnostics);
        cancellationToken.ThrowIfCancellationRequested();

        var findings = new DiagnosticList();
        var temporaryPath = fullPath + ".sbommark-" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + ".tmp";
        using (var lockStream = OpenLocked(fullPath))
        {
            try
            {
                RemoveStaleTemporaryFiles(fullPath, findings);
                var entryTime = Inspect(lockStream, findings);
                CreateModifiedCopy(lockStream, temporaryPath, entries, entryTime);
                beforeReplace?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();
                File.Replace(temporaryPath, fullPath, null);
            }
            catch (InvalidDataException ex)
            {
                throw DiagnosticCatalog.Exception("SBM3007", fullPath + " (" + ex.Message + ")", null, ex);
            }
            finally
            {
                DeleteQuietly(temporaryPath);
            }
        }

        diagnostics.AddRange(findings.ToList());
        return diagnostics;
    }

    /// <summary>
    ///     Writes the documents and the notices to memory.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The embed options.</param>
    /// <param name="diagnostics">Receives the diagnostics of the writers.</param>
    /// <returns>The entry names and contents in the fixed order CycloneDX, SPDX, notices.</returns>
    private static List<(string Name, byte[] Content)> CreateEntries(
        SbomDocument document,
        SbomEmbedOptions options,
        List<SbomDiagnostic> diagnostics)
    {
        var entries = new List<(string, byte[])>();
        foreach (var (format, name) in new[] { (SbomFormat.CycloneDx, CycloneDxPath), (SbomFormat.Spdx, SpdxPath) })
        {
            if (!options.Formats.Contains(format))
            {
                continue;
            }

            using var buffer = new MemoryStream();
            diagnostics.AddRange(document.Save(buffer, format));
            entries.Add((name, buffer.ToArray()));
        }

        if (options.Notices != null)
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
            document.WriteThirdPartyNotices(writer, options.Notices);
            entries.Add((NoticesPath, Utf8NoBom.GetBytes(writer.ToString())));
        }

        return entries;
    }

    /// <summary>
    ///     Opens the package so that no other process can read, write or hold it, for as long as the stream is open.
    /// </summary>
    /// <param name="fullPath">The package path.</param>
    /// <returns>The stream, which also serves as the source of the copy.</returns>
    /// <exception cref="SbomException">Thrown with SBM5009 when another process holds the package.</exception>
    /// <remarks>
    ///     On Windows the share mode lets the package be replaced while it is held, which excludes every other reader
    ///     and writer; elsewhere the exclusive share mode takes an advisory lock, and the replacement is a rename.
    /// </remarks>
    private static FileStream OpenLocked(string fullPath)
    {
        var share = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? FileShare.Delete : FileShare.None;
        try
        {
            return new FileStream(fullPath, FileMode.Open, FileAccess.Read, share);
        }
        catch (Exception ex) when (ex is IOException and not (FileNotFoundException or DirectoryNotFoundException))
        {
            throw DiagnosticCatalog.Exception("SBM5009", fullPath, null, ex);
        }
    }

    /// <summary>
    ///     Removes the temporary files that an earlier, killed run left behind.
    /// </summary>
    /// <param name="fullPath">The package path.</param>
    /// <param name="findings">Receives SBM5010 for each removed file.</param>
    /// <remarks>
    ///     A temporary file that is older than the package belongs to no live run, because a live run creates its
    ///     file after the package was last written.
    /// </remarks>
    private static void RemoveStaleTemporaryFiles(string fullPath, DiagnosticList findings)
    {
        var directory = Path.GetDirectoryName(fullPath)!;
        var packageTime = File.GetLastWriteTimeUtc(fullPath);
        foreach (var path in Directory.EnumerateFiles(directory, Path.GetFileName(fullPath) + ".sbommark-*.tmp")
                     .Where(p => File.GetLastWriteTimeUtc(p) < packageTime)
                     .ToList())
        {
            DeleteQuietly(path);
            if (!File.Exists(path))
            {
                findings.Add("SBM5010", Path.GetFileName(path));
            }
        }
    }

    /// <summary>
    ///     Checks the package and finds the time of its new entries.
    /// </summary>
    /// <param name="packageStream">The locked package stream.</param>
    /// <param name="findings">Receives SBM5006 for foreign <c>_manifest/</c> entries.</param>
    /// <returns>The time of the new entries.</returns>
    /// <exception cref="SbomException">Thrown with SBM5007 when the package is signed.</exception>
    private static DateTime Inspect(FileStream packageStream, DiagnosticList findings)
    {
        using var archive = new ZipArchive(packageStream, ZipArchiveMode.Read, leaveOpen: true);
        var foreign = 0;
        string? example = null;
        DateTime? nuspecTime = null;
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName;
            if (string.Equals(name, SignatureEntry, StringComparison.OrdinalIgnoreCase))
            {
                throw DiagnosticCatalog.Exception("SBM5007", null, null, null);
            }

            if (nuspecTime == null && !name.Contains('/') && name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))
            {
                nuspecTime = entry.LastWriteTime.DateTime;
            }

            if (name.StartsWith(ManifestFolder, StringComparison.OrdinalIgnoreCase) && !name.EndsWith('/') && !IsOwned(name))
            {
                foreign++;
                example ??= name;
            }
        }

        findings.Add("SBM5006", "foreign entries", foreign, example);
        packageStream.Position = 0;
        return ClampEntryTime(nuspecTime ?? MinimumEntryTime);
    }

    /// <summary>
    ///     Determines whether an entry name is one of the owned entries.
    /// </summary>
    /// <param name="name">The entry name.</param>
    /// <returns><see langword="true"/> for an owned name.</returns>
    private static bool IsOwned(string name) =>
        string.Equals(name, CycloneDxPath, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, SpdxPath, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, NoticesPath, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Clamps a time to the DOS range at two-second resolution, as NuGet's own zip stamp does.
    /// </summary>
    /// <param name="time">The time of the nuspec entry.</param>
    /// <returns>The time for the new entries.</returns>
    private static DateTime ClampEntryTime(DateTime time)
    {
        if (time < MinimumEntryTime)
        {
            return MinimumEntryTime;
        }

        if (time > MaximumEntryTime)
        {
            return MaximumEntryTime;
        }

        return new DateTime(
            time.Year, time.Month, time.Day, time.Hour, time.Minute, time.Second - (time.Second % 2), DateTimeKind.Unspecified);
    }

    /// <summary>
    ///     Copies the package to the temporary file and replaces the owned entries in the copy.
    /// </summary>
    /// <param name="source">The locked package stream, positioned at its start.</param>
    /// <param name="temporaryPath">The path of the temporary file.</param>
    /// <param name="entries">The entries to embed.</param>
    /// <param name="entryTime">The time of the new entries.</param>
    /// <remarks>
    ///     The entries that are not replaced keep their compressed bytes, because the archive copies an entry that was
    ///     never opened as it is. The new entries follow the existing ones in a fixed order.
    /// </remarks>
    private static void CreateModifiedCopy(
        FileStream source,
        string temporaryPath,
        List<(string Name, byte[] Content)> entries,
        DateTime entryTime)
    {
        using var target = new FileStream(temporaryPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        source.CopyTo(target);
        target.Position = 0;
        using (var archive = new ZipArchive(target, ZipArchiveMode.Update, leaveOpen: true))
        {
            // Remove every owned entry first, so that a format or the notices that are no longer requested do not
            // remain in the package from an earlier run
            foreach (var old in archive.Entries.Where(e => IsOwned(e.FullName)).ToList())
            {
                old.Delete();
            }

            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
                entry.LastWriteTime = new DateTimeOffset(entryTime, TimeSpan.Zero);
                using var stream = entry.Open();
                stream.Write(content, 0, content.Length);
            }
        }

        target.Flush(true);
    }

    /// <summary>
    ///     Deletes a file and ignores a failure.
    /// </summary>
    /// <param name="path">The path.</param>
    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A file that cannot be deleted is left for the next run
        }
    }
}
