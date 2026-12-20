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
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Packaging;

/// <summary>
///     Writes the SBOMs of a final package as standalone files that carry the hash of the package (decision D19).
/// </summary>
/// <remarks>
///     The package is read and never modified, so a signed package works. The extracted document is a revision of the
///     embedded one (decision D21): a CycloneDX document keeps its serial number and increments its version, and an
///     SPDX document gets a new namespace under the namespace base of the embedded document, or under the base that the
///     caller gives (decision D72), so the sidecar stays in the address space that the publisher chose. Stateless and
///     thread-safe.
/// </remarks>
internal static class NupkgExtractor
{
    /// <summary>
    ///     The size of the buffer that streams the package through the hash.
    /// </summary>
    private const int BufferSize = 81920;

    /// <summary>
    ///     Gets the file name of the sidecar of a package in a format.
    /// </summary>
    /// <param name="packagePath">The package path.</param>
    /// <param name="format">The format.</param>
    /// <returns>The package file name without its extension, followed by <c>.cdx.json</c> or <c>.spdx.json</c>.</returns>
    public static string SidecarName(string packagePath, SbomFormat format) =>
        Path.GetFileNameWithoutExtension(packagePath) + (format == SbomFormat.CycloneDx ? ".cdx.json" : ".spdx.json");

    /// <summary>
    ///     Extracts the embedded SBOMs of a package.
    /// </summary>
    /// <param name="packagePath">The package path.</param>
    /// <param name="outputDirectory">The folder that receives the files; it is created when it does not exist.</param>
    /// <param name="formats">The formats to write; not empty.</param>
    /// <param name="options">
    ///     The extraction options. <see cref="SbomExtractOptions.NamespaceBase"/> is the namespace base of the extracted
    ///     SPDX document, which wins over the base of the embedded document (decision D72); null, empty or blank for the
    ///     base of the embedded document. Surrounding white space is removed. It must be an absolute http or https URI
    ///     without a query or a fragment, the rule of the generate command; it does not affect a CycloneDX document, but
    ///     it is checked also when only CycloneDX is requested.
    /// </param>
    /// <returns>The diagnostics of the writers.</returns>
    /// <exception cref="ArgumentException">Thrown when the path or the folder is empty or the format list is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the format list holds a value that is not defined.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM3011 when the namespace base is invalid (checked before the package is read), with SBM3007 when
    ///     the package is missing or not a readable zip archive, an embedded SBOM is larger than 16 MiB or the SBOMs to
    ///     read are more than 32 files or 32 MiB in total, with SBM6001 when it embeds no SBOM of a requested format, and
    ///     with SBM1002 to SBM1004 when an embedded SBOM is invalid. No file is written then.
    /// </exception>
    public static IReadOnlyList<SbomDiagnostic> Extract(
        string packagePath,
        string outputDirectory,
        IReadOnlyList<SbomFormat> formats,
        SbomExtractOptions options)
    {
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            throw new ArgumentException("The output directory is empty.", nameof(outputDirectory));
        }

        if (formats.Count == 0)
        {
            throw new ArgumentException("At least one format is required.", nameof(formats));
        }

        // Reject an undefined value, which would otherwise be reported as a missing SBOM
        if (formats.Any(f => !Enum.IsDefined(f)))
        {
            throw new ArgumentOutOfRangeException(
                nameof(formats),
                formats.First(f => !Enum.IsDefined(f)),
                "The format is not a defined SbomFormat value.");
        }

        // Check the caller's base by the rule of the generate command before the package is read, so nothing is written
        var explicitBase = GenerationEngine.Clean(options.NamespaceBase);
        if (explicitBase != null && !GenerationEngine.IsValidNamespaceBase(explicitBase))
        {
            throw DiagnosticCatalog.Exception("SBM3011", options.NamespaceBase, null, null);
        }

        var fullPath = NupkgVerifier.RequireFile(packagePath);
        var sboms = NupkgVerifier.ReadAll(fullPath);

        // Check every requested format before anything is written
        var selected = new List<(SbomFormat Format, EmbeddedSbom Sbom)>();
        foreach (var format in formats.Distinct())
        {
            var sbom = sboms.FirstOrDefault(s => s.Document.Format == format) ??
                       throw DiagnosticCatalog.Exception(
                           "SBM6001",
                           "no " + (format == SbomFormat.CycloneDx ? "CycloneDX" : "SPDX") + " SBOM is embedded in " + Path.GetFileName(fullPath),
                           null,
                           null);
            selected.Add((format, sbom));
        }

        // Add the hash of the final package as the hash of the deployable component, which makes a revision
        var hash = ContentHashes.ToHex(HashOf(fullPath));
        foreach (var (format, sbom) in selected)
        {
            var model = sbom.Document.Model;
            var subject = model.Subject ??
                          throw DiagnosticCatalog.Exception("SBM1003", "the SBOM describes no component", sbom.EntryName, null);
            subject.Hashes.Add(HashAlgorithmId.Sha512, hash);

            // The SPDX revision gets its new namespace under the caller's base, else under the base of the embedded
            // document (decision D72); the base is not part of the revision digest, so the UUID does not depend on it
            if (format == SbomFormat.Spdx)
            {
                model.NamespaceBase = explicitBase ?? NamespaceBaseOf(model.SourceIdentity?.SpdxNamespace);
            }
        }

        Directory.CreateDirectory(outputDirectory);
        var diagnostics = new List<SbomDiagnostic>();
        foreach (var (format, sbom) in selected)
        {
            diagnostics.AddRange(sbom.Document.Save(Path.Join(outputDirectory, SidecarName(fullPath, format)), format));
        }

        return diagnostics;
    }

    /// <summary>
    ///     Recovers the namespace base of an SPDX document from its namespace (decision D72).
    /// </summary>
    /// <remarks>
    ///     The base is not stored in a document; SbomMark writes the namespace <c>{base}/{name}-{version}-{uuid}</c>
    ///     with the name and version escaped, so they hold no <c>/</c> and the namespace without its last path segment
    ///     is exactly the base of the build. For a namespace that another tool wrote, the result is the parent of the
    ///     document, so the revision stays next to it in the same address space. The rule is deterministic: it reads
    ///     only the text of the namespace. Pure and thread-safe.
    /// </remarks>
    /// <param name="documentNamespace">The namespace of the embedded SPDX document; null or blank when it has none.</param>
    /// <returns>
    ///     The namespace without its last path segment, after surrounding white space and trailing slashes are removed;
    ///     null, which selects the default base, when the namespace is missing, is not an absolute http or https URI,
    ///     has a query or a fragment, or has no path segment after the authority.
    /// </returns>
    internal static string? NamespaceBaseOf(string? documentNamespace)
    {
        // The namespace itself must be valid as a base: an absolute http or https URI without a query or a fragment
        var text = documentNamespace?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(text) || !GenerationEngine.IsValidNamespaceBase(text))
        {
            return null;
        }

        // Cut the last path segment; a namespace whose only slashes are those of the scheme has none to cut
        var authorityStart = text.IndexOf("://", StringComparison.Ordinal) + "://".Length;
        var lastSlash = text.LastIndexOf('/');
        if (lastSlash < authorityStart)
        {
            return null;
        }

        // The parent must still be a valid base, as the generate command requires of the base that it is given
        var candidate = text[..lastSlash].TrimEnd('/');
        return candidate.Length > authorityStart && GenerationEngine.IsValidNamespaceBase(candidate) ? candidate : null;
    }

    /// <summary>
    ///     Computes the SHA-512 hash of a file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The hash.</returns>
    private static byte[] HashOf(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize);
        using var sha512 = SHA512.Create();
        return sha512.ComputeHash(stream);
    }
}
