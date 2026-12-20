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
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Packaging;

/// <summary>
///     An SBOM that was read from the manifest folder of a package.
/// </summary>
/// <param name="EntryName">The package path of the entry.</param>
/// <param name="Document">The loaded document.</param>
internal sealed record EmbeddedSbom(string EntryName, SbomDocument Document);

/// <summary>
///     Reads the SBOMs that a package embeds and checks the payload of the package against them (decision D19).
/// </summary>
/// <remarks>
///     The package is opened read-only and is never modified, so a signed package can be verified. Stateless and
///     thread-safe.
/// </remarks>
internal static class NupkgVerifier
{
    /// <summary>
    ///     The folder of a package that holds the embedded documents.
    /// </summary>
    private const string ManifestFolder = "_manifest/";

    /// <summary>
    ///     The largest SBOM that is read from the manifest folder of a package, in bytes: the limit of an SBOM that a
    ///     dependency package carries (16 MiB). A small package can hold an entry that expands to gigabytes, so the read
    ///     stops one byte after the limit.
    /// </summary>
    internal const long MaxSbomBytes = EmbeddedSbomDetector.MaxBytes;

    /// <summary>
    ///     The most bytes that are read from all the SBOMs of one package together: the two SBOMs that SbomMark embeds
    ///     (32 MiB). A package can hold many other SBOMs, each just under <see cref="MaxSbomBytes"/>, so the total is
    ///     bounded too.
    /// </summary>
    internal const long MaxTotalSbomBytes = 2 * MaxSbomBytes;

    /// <summary>
    ///     The most SBOMs that are read from one package (32), the number of files that the search of a dependency
    ///     package examines. Every SBOM that is read is also loaded, so many small entries are bounded too.
    /// </summary>
    internal const int MaxSbomEntries = EmbeddedSbomDetector.MaxDiscoveredFiles;

    /// <summary>
    ///     The hash algorithms that the payload reader computes, which are the only ones that can be compared.
    /// </summary>
    private static readonly HashAlgorithmId[] ComparableAlgorithms =
        [HashAlgorithmId.Sha1, HashAlgorithmId.Sha256, HashAlgorithmId.Sha512];

    /// <summary>
    ///     Reads the SBOM that a package embeds.
    /// </summary>
    /// <param name="packagePath">The package path.</param>
    /// <returns>The CycloneDX SBOM, else the SPDX SBOM, else another SBOM of the manifest folder; null when there is none.</returns>
    /// <exception cref="SbomException">Thrown with SBM3007 when the package is missing or not a readable zip archive, an SBOM entry is larger than <see cref="MaxSbomBytes"/>, or the package has more than <see cref="MaxSbomEntries"/> SBOMs to read or more than <see cref="MaxTotalSbomBytes"/> of them; or with SBM1002 to SBM1004 when the SBOM is invalid.</exception>
    public static SbomDocument? ReadEmbedded(string packagePath)
    {
        var sboms = ReadAll(RequireFile(packagePath));
        return sboms.Count == 0 ? null : sboms[0].Document;
    }

    /// <summary>
    ///     Verifies the payload of a package against the SBOMs that it embeds.
    /// </summary>
    /// <param name="packagePath">The package path.</param>
    /// <returns>The findings SBM6001 to SBM6005, the payload findings SBM3008 and SBM3012; empty when the SBOMs describe the package.</returns>
    /// <exception cref="SbomException">Thrown with SBM3007 when the package is missing or not a readable zip archive, an SBOM entry is larger than <see cref="MaxSbomBytes"/>, or the package has more than <see cref="MaxSbomEntries"/> SBOMs to read or more than <see cref="MaxTotalSbomBytes"/> of them; or with SBM1002 to SBM1004 when an embedded SBOM is invalid.</exception>
    public static IReadOnlyList<SbomDiagnostic> Verify(string packagePath)
    {
        var fullPath = RequireFile(packagePath);
        var sboms = ReadAll(fullPath);
        var findings = new DiagnosticList();
        if (sboms.Count == 0)
        {
            findings.Add("SBM6001", Path.GetFileName(fullPath));
            return findings.ToList();
        }

        var payload = ReadPayload(fullPath, findings);

        // A file that every embedded SBOM gets wrong is one finding, not one per SBOM
        var differences = new SortedSet<(string Code, string Path)>(
            Comparer<(string Code, string Path)>.Create((a, b) =>
            {
                var byCode = string.CompareOrdinal(a.Code, b.Code);
                return byCode != 0 ? byCode : string.CompareOrdinal(a.Path, b.Path);
            }));
        foreach (var sbom in sboms)
        {
            differences.UnionWith(Compare(payload, sbom.Document));
        }

        foreach (var (code, path) in differences)
        {
            findings.Add(code, null, 1, path);
        }

        // The two owned SBOMs describe one package, so they must list the same files
        var cyclone = sboms.FirstOrDefault(s => IsEntry(s.EntryName, NupkgEmbedder.CycloneDxPath));
        var spdx = sboms.FirstOrDefault(s => IsEntry(s.EntryName, NupkgEmbedder.SpdxPath));
        if (cyclone != null && spdx != null)
        {
            CompareDocuments(cyclone.Document, spdx.Document, findings);
        }

        return findings.ToList();
    }

    /// <summary>
    ///     Verifies the payload of a package against an SBOM that the caller supplies.
    /// </summary>
    /// <param name="packagePath">The package path.</param>
    /// <param name="document">The SBOM to check the payload against.</param>
    /// <returns>The findings SBM6002 to SBM6004, and the payload findings SBM3008 and SBM3012.</returns>
    /// <exception cref="SbomException">Thrown with SBM3007 when the package is missing or not a readable zip archive.</exception>
    public static IReadOnlyList<SbomDiagnostic> Verify(string packagePath, SbomDocument document)
    {
        var fullPath = RequireFile(packagePath);
        var findings = new DiagnosticList();
        foreach (var (code, path) in Compare(ReadPayload(fullPath, findings), document))
        {
            findings.Add(code, null, 1, path);
        }

        return findings.ToList();
    }

    /// <summary>
    ///     Reads every SBOM that the verification or the extraction uses.
    /// </summary>
    /// <remarks>
    ///     The entries are selected by name before any is read, so an SBOM that is not used is never read: the owned
    ///     CycloneDX and SPDX entries when the package has either, else the other SBOMs of the manifest folder. At most
    ///     <see cref="MaxSbomEntries"/> entries are read, each for at most <see cref="MaxSbomBytes"/> and together for at
    ///     most <see cref="MaxTotalSbomBytes"/>, checked on the bytes that the entries deliver. Every entry is read before
    ///     any is loaded, so a damaged archive is reported before an invalid SBOM.
    /// </remarks>
    /// <param name="fullPath">The full path of an existing package.</param>
    /// <returns>
    ///     The owned CycloneDX and SPDX SBOMs, in that order; when the package has neither, the files that the globs
    ///     <c>_manifest/**/*.cdx.json</c> and <c>_manifest/**/*.spdx.json</c> find, CycloneDX first, in ordinal order.
    /// </returns>
    /// <exception cref="SbomException">
    ///     Thrown with SBM3007 when the package is not a readable zip archive, an SBOM entry is larger than
    ///     <see cref="MaxSbomBytes"/>, or the package has more than <see cref="MaxSbomEntries"/> SBOMs to read or more
    ///     than <see cref="MaxTotalSbomBytes"/> of them; or with SBM1002 to SBM1004 when an SBOM is invalid.
    /// </exception>
    internal static IReadOnlyList<EmbeddedSbom> ReadAll(string fullPath)
    {
        var contents = new List<(string Name, byte[] Content)>();
        try
        {
            using var archive = ZipFile.OpenRead(fullPath);
            var selected = SelectEntries(archive);
            if (selected.Count > MaxSbomEntries)
            {
                throw DiagnosticCatalog.Exception(
                    "SBM3007",
                    fullPath + " (the package has more than " + MaxSbomEntries.ToString(CultureInfo.InvariantCulture) +
                    " SBOMs in " + ManifestFolder + ")",
                    null,
                    null);
            }

            long total = 0;
            foreach (var entry in selected)
            {
                // The sizes are checked on the bytes that the entry delivers, never on the size its header claims
                var limit = Math.Min(MaxSbomBytes, MaxTotalSbomBytes - total);
                using var stream = entry.Open();
                var content = BoundedReader.ReadBytes(stream, limit) ??
                              throw DiagnosticCatalog.Exception(
                                  "SBM3007",
                                  fullPath + (limit == MaxSbomBytes
                                      ? " (the entry " + entry.FullName + " is larger than the limit of " + WholeMiB(MaxSbomBytes) + " MiB for an SBOM)"
                                      : " (the SBOMs of the package are larger than the limit of " + WholeMiB(MaxTotalSbomBytes) + " MiB in total)"),
                                  null,
                                  null);
                total += content.Length;
                contents.Add((entry.FullName, content));
            }
        }
        catch (Exception ex) when (PayloadReader.IsUnreadableArchive(ex))
        {
            throw DiagnosticCatalog.Exception("SBM3007", fullPath + " (" + ex.Message + ")", null, ex);
        }

        return [.. contents.Select(c => new EmbeddedSbom(c.Name, LoadEntry(c.Name, c.Content)))];
    }

    /// <summary>
    ///     Selects the SBOM entries of a package that are read, by name only.
    /// </summary>
    /// <param name="archive">The open package.</param>
    /// <returns>
    ///     The first entry of the owned CycloneDX SBOM and of the owned SPDX SBOM, in that order, when the package has
    ///     either; else every other <c>.cdx.json</c> and <c>.spdx.json</c> entry of the manifest folder, CycloneDX first,
    ///     in ordinal order.
    /// </returns>
    private static List<ZipArchiveEntry> SelectEntries(ZipArchive archive)
    {
        var candidates = archive.Entries.Where(e =>
                e.FullName.StartsWith(ManifestFolder, StringComparison.OrdinalIgnoreCase) &&
                (e.FullName.EndsWith(".cdx.json", StringComparison.OrdinalIgnoreCase) ||
                 e.FullName.EndsWith(".spdx.json", StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var owned = new[] { NupkgEmbedder.CycloneDxPath, NupkgEmbedder.SpdxPath }
            .Select(path => candidates.FirstOrDefault(e => IsEntry(e.FullName, path)))
            .OfType<ZipArchiveEntry>()
            .ToList();
        return owned.Count > 0
            ? owned
            : [.. candidates
                .OrderBy(e => e.FullName.EndsWith(".cdx.json", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(e => e.FullName, StringComparer.Ordinal)];
    }

    /// <summary>
    ///     Gets a size in whole MiB as text.
    /// </summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>The size in MiB.</returns>
    private static string WholeMiB(long bytes) => (bytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture);
    /// <summary>
    ///     Checks that a package exists and gets its full path.
    /// </summary>
    /// <param name="packagePath">The package path.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="ArgumentException">Thrown when the path is empty.</exception>
    /// <exception cref="SbomException">Thrown with SBM3007 when the package does not exist.</exception>
    internal static string RequireFile(string packagePath)
    {
        if (string.IsNullOrWhiteSpace(packagePath))
        {
            throw new ArgumentException("The package path is empty.", nameof(packagePath));
        }

        var fullPath = Path.GetFullPath(packagePath);
        return File.Exists(fullPath) ? fullPath : throw DiagnosticCatalog.Exception("SBM3007", fullPath, null, null);
    }

    /// <summary>
    ///     Loads an embedded SBOM and names the entry when it is invalid.
    /// </summary>
    /// <param name="name">The entry name.</param>
    /// <param name="content">The entry content.</param>
    /// <returns>The document.</returns>
    /// <exception cref="SbomException">Thrown when the content is not a valid SBOM.</exception>
    private static SbomDocument LoadEntry(string name, byte[] content)
    {
        try
        {
            using var stream = new MemoryStream(content);
            var document = SbomDocument.Load(stream);

            // The subject of an SBOM that the package holds cannot carry the hash of that package (decision D48)
            document.Model.EmbeddedInPackage = true;
            return document;
        }
        catch (SbomException ex)
        {
            throw new SbomException(
                [.. ex.Diagnostics.Select(d => new SbomDiagnostic(d.Code, d.Severity, d.Message, name, d.Clause))],
                ex);
        }
    }

    /// <summary>
    ///     Reads the payload of a package.
    /// </summary>
    /// <param name="fullPath">The full path of the package.</param>
    /// <param name="findings">Receives the payload findings.</param>
    /// <returns>The payload files by path.</returns>
    /// <exception cref="SbomException">Thrown with SBM3007 when the package is not a readable zip archive.</exception>
    private static Dictionary<string, PayloadEntry> ReadPayload(string fullPath, DiagnosticList findings)
    {
        PayloadContent content;
        try
        {
            content = PayloadReader.Read(fullPath, findings);
        }
        catch (Exception ex) when (PayloadReader.IsUnreadableArchive(ex))
        {
            throw DiagnosticCatalog.Exception("SBM3007", fullPath + " (" + ex.Message + ")", null, ex);
        }

        return content.Entries.ToDictionary(e => e.Path, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Compares the payload with the files of one SBOM.
    /// </summary>
    /// <param name="payload">The payload files by path.</param>
    /// <param name="document">The SBOM.</param>
    /// <returns>The code and the path of each difference, in path order.</returns>
    private static List<(string Code, string Path)> Compare(Dictionary<string, PayloadEntry> payload, SbomDocument document)
    {
        var differences = new List<(string Code, string Path)>();
        var listed = FilesOf(document);
        foreach (var path in payload.Keys.OrderBy(p => p, StringComparer.Ordinal))
        {
            if (!listed.TryGetValue(path, out var hashes))
            {
                differences.Add(("SBM6003", path));
            }
            else if (!Matches(payload[path].Hashes, hashes))
            {
                differences.Add(("SBM6002", path));
            }
        }

        differences.AddRange(listed.Keys
            .Where(p => !payload.ContainsKey(p))
            .OrderBy(p => p, StringComparer.Ordinal)
            .Select(p => ("SBM6004", p)));
        return differences;
    }

    /// <summary>
    ///     Compares the CycloneDX and the SPDX SBOM of one package with each other.
    /// </summary>
    /// <param name="cyclone">The CycloneDX SBOM.</param>
    /// <param name="spdx">The SPDX SBOM.</param>
    /// <param name="findings">Receives SBM6005 for each difference.</param>
    private static void CompareDocuments(SbomDocument cyclone, SbomDocument spdx, DiagnosticList findings)
    {
        if (!string.Equals(cyclone.Subject?.Name, spdx.Subject?.Name, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(cyclone.Subject?.Version, spdx.Subject?.Version, StringComparison.OrdinalIgnoreCase))
        {
            findings.Add("SBM6005", "subject", 1, (cyclone.Subject?.Name ?? "?") + " " + cyclone.Subject?.Version +
                                                  " and " + (spdx.Subject?.Name ?? "?") + " " + spdx.Subject?.Version);
        }

        var first = FilesOf(cyclone);
        var second = FilesOf(spdx);
        foreach (var path in first.Keys.Concat(second.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            first.TryGetValue(path, out var firstHashes);
            second.TryGetValue(path, out var secondHashes);
            if (HashesDiffer(firstHashes, secondHashes))
            {
                findings.Add("SBM6005", "files", 1, path);
            }
        }
    }

    /// <summary>
    ///     Checks whether the two SBOMs disagree about a payload file: only one of them lists it, or both list it with
    ///     different hashes.
    /// </summary>
    /// <param name="first">The hashes of the file in the first SBOM, or null when it does not list the file.</param>
    /// <param name="second">The hashes of the file in the second SBOM, or null when it does not list the file.</param>
    /// <returns>True when the SBOMs disagree.</returns>
    private static bool HashesDiffer(ContentHashes? first, ContentHashes? second) =>
        first is null || second is null ? !(first is null && second is null) : !Matches(first, second);

    /// <summary>
    ///     Gets the payload files that an SBOM lists.
    /// </summary>
    /// <param name="document">The SBOM.</param>
    /// <returns>The hashes by normalized path; bookkeeping entries that are never payload are left out.</returns>
    private static Dictionary<string, ContentHashes> FilesOf(SbomDocument document)
    {
        var result = new Dictionary<string, ContentHashes>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in document.Model.Files.Values)
        {
            var path = file.Path.Replace('\\', '/');
            while (path.StartsWith("./", StringComparison.Ordinal))
            {
                path = path.Substring(2);
            }

            path = path.TrimStart('/');
            if (path.Length > 0 && !PayloadReader.IsExcluded(path) && !result.ContainsKey(path))
            {
                result[path] = file.Hashes;
            }
        }

        return result;
    }

    /// <summary>
    ///     Compares two hash sets over the algorithms that both hold.
    /// </summary>
    /// <param name="left">The first hash set.</param>
    /// <param name="right">The second hash set.</param>
    /// <returns>True when they share an algorithm and every shared algorithm agrees.</returns>
    private static bool Matches(ContentHashes left, ContentHashes right)
    {
        var compared = 0;
        foreach (var (a, b) in ComparableAlgorithms
                     .Select(algorithm => (A: left[algorithm], B: right[algorithm]))
                     .Where(pair => pair.A is not null && pair.B is not null))
        {
            compared++;
            if (!string.Equals(a, b, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return compared > 0;
    }

    /// <summary>
    ///     Compares an entry name with a path without regard to case.
    /// </summary>
    /// <param name="name">The entry name.</param>
    /// <param name="path">The path.</param>
    /// <returns>True when they are the same.</returns>
    private static bool IsEntry(string name, string path) => string.Equals(name, path, StringComparison.OrdinalIgnoreCase);
}
