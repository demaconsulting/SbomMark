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

using DemaConsulting.SbomMark.Packaging;

namespace DemaConsulting.SbomMark;

/// <summary>
///     Moves SBOMs into NuGet packages and reads, verifies and extracts them.
/// </summary>
/// <remarks>
///     Stateless and thread-safe; concurrent calls for the same package fail with SBM5009 instead of corrupting it.
///     Use <see cref="Embed"/> after packing to put the SBOMs of a package (and optionally its third-party notices)
///     inside it, <see cref="ReadEmbedded"/> to read them back, <see cref="Verify(string)"/> to check that they still
///     describe the package payload, and
///     <see cref="Extract(string, string, IReadOnlyList{SbomFormat}, SbomExtractOptions)"/> to write sidecar SBOMs
///     that carry the hash of the final package. Failures that stop an operation throw an
///     <see cref="SbomException"/>; findings that do not stop it are returned as <see cref="SbomDiagnostic"/> lists,
///     and <see cref="Verify(string)"/> returns its findings
///     (SBM6001 to SBM6005) with error severity instead of throwing. Packages that a repository has signed (most
///     packages downloaded from nuget.org) cannot be embedded into (SBM5007): embed before signing, or test on a copy
///     without the <c>.signature.p7s</c> entry. Reading, verifying and extracting work on signed packages.
/// </remarks>
/// <example>
///     Embed the SBOMs of a package, verify them, and write sidecar files next to the package.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var package = "bin/Release/MyLib.1.0.0.nupkg";
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = package,
///     Assets = [new SbomAssetsBinding { Path = "obj/project.assets.json", TargetFrameworks = ["net10.0"] }],
/// });
///
/// NupkgSbom.Embed(package, result.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });
///
/// var findings = NupkgSbom.Verify(package); // empty when the embedded SBOMs describe the package
/// var embedded = NupkgSbom.ReadEmbedded(package); // an SbomDocument, or null when the package embeds none
///
/// NupkgSbom.Extract(package, "artifacts", [SbomFormat.CycloneDx, SbomFormat.Spdx]);
/// </code>
/// </example>
public static class NupkgSbom
{
    /// <summary>
    ///     Embeds the SBOMs of a package, and optionally its third-party notices, into the package itself.
    /// </summary>
    /// <param name="packagePath">The path of the <c>.nupkg</c> package. A symbol package is refused.</param>
    /// <param name="document">The document to embed.</param>
    /// <param name="options">The formats to embed, the notices options and the cancellation token.</param>
    /// <returns>
    ///     The diagnostics of the writers and of the embedding: SBM5006 when foreign <c>_manifest/</c> entries were
    ///     kept and SBM5010 when a stale temporary file was removed.
    /// </returns>
    /// <remarks>
    ///     The owned entries are <c>_manifest/cyclonedx_1.6/manifest.cdx.json</c>,
    ///     <c>_manifest/spdx_2.3/manifest.spdx.json</c> and, when notices are embedded,
    ///     <c>_manifest/notices/THIRD-PARTY-NOTICES.md</c>; they replace the previous entries of the same names and
    ///     every other entry is kept as it is. The package is replaced atomically through a temporary file in its own
    ///     directory, under an exclusive lock, so a failure or a cancellation leaves the original package intact and
    ///     removes the temporary file. The new entries carry the time of the nuspec entry, so identical inputs give
    ///     identical package bytes.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the path is empty, names a symbol package, or the list of formats is empty.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the list of formats holds a value that is not a defined <see cref="SbomFormat"/>. The package is
    ///     not touched then.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when the token of the options is cancelled.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM3007 when the package is missing or is not a zip archive, SBM5007 when it is signed, SBM5009
    ///     when another process holds it, or SBM9001 on an internal error.
    /// </exception>
    public static IReadOnlyList<SbomDiagnostic> Embed(
        string packagePath,
        SbomDocument document,
        SbomEmbedOptions options)
    {
        ArgumentNullException.ThrowIfNull(packagePath);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        return NupkgEmbedder.Embed(packagePath, document, options);
    }

    /// <summary>
    ///     Reads the SBOM that a package embeds.
    /// </summary>
    /// <param name="packagePath">The path of the <c>.nupkg</c> package.</param>
    /// <returns>
    ///     The CycloneDX SBOM of the package, else its SPDX SBOM, else another SBOM of its <c>_manifest/</c> folder; null
    ///     when the package embeds none.
    /// </returns>
    /// <remarks>The package is only read, so a signed package works.</remarks>
    /// <exception cref="ArgumentNullException">Thrown when the path is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the path is empty.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM3007 when the package is missing or is not a readable zip archive, or its embedded SBOM is
    ///     larger than 16 MiB, or the SBOMs to read are more than 32 files or 32 MiB in total, or with SBM1002 to
    ///     SBM1004 when the embedded SBOM is invalid.
    /// </exception>
    public static SbomDocument? ReadEmbedded(string packagePath)
    {
        ArgumentNullException.ThrowIfNull(packagePath);
        return NupkgVerifier.ReadEmbedded(packagePath);
    }

    /// <summary>
    ///     Checks that the SBOMs of a package still describe its payload.
    /// </summary>
    /// <param name="packagePath">The path of the <c>.nupkg</c> package.</param>
    /// <returns>
    ///     The findings: SBM6001 when the package embeds no SBOM, SBM6002 for a file whose hash differs, SBM6003 for a
    ///     payload file that the SBOM does not list, SBM6004 for a listed file that the package does not contain, and
    ///     SBM6005 when the embedded CycloneDX and SPDX SBOMs disagree; each aggregates its files. The payload findings
    ///     SBM3008 and SBM3012 can appear too. An empty list means that the SBOMs describe the package.
    /// </returns>
    /// <remarks>
    ///     The payload is every entry except the OPC parts, the signature and <c>_manifest/**</c>. The package is only
    ///     read, so a signed package works.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the path is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the path is empty.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM3007 when the package is missing or is not a readable zip archive, or an embedded SBOM is
    ///     larger than 16 MiB, or the SBOMs to read are more than 32 files or 32 MiB in total, or with SBM1002 to
    ///     SBM1004 when an embedded SBOM is invalid.
    /// </exception>
    public static IReadOnlyList<SbomDiagnostic> Verify(string packagePath)
    {
        ArgumentNullException.ThrowIfNull(packagePath);
        return NupkgVerifier.Verify(packagePath);
    }

    /// <summary>
    ///     Checks that an SBOM that the caller supplies describes the payload of a package.
    /// </summary>
    /// <param name="packagePath">The path of the <c>.nupkg</c> package.</param>
    /// <param name="document">The SBOM to check the payload against, for example a sidecar file.</param>
    /// <returns>The findings SBM6002 to SBM6004, as for <see cref="Verify(string)"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the path is empty.</exception>
    /// <exception cref="SbomException">Thrown with SBM3007 when the package is missing or is not a readable zip archive.</exception>
    public static IReadOnlyList<SbomDiagnostic> Verify(string packagePath, SbomDocument document)
    {
        ArgumentNullException.ThrowIfNull(packagePath);
        ArgumentNullException.ThrowIfNull(document);
        return NupkgVerifier.Verify(packagePath, document);
    }

    /// <summary>
    ///     Writes the embedded SBOMs of a final package as standalone files that carry the hash of the package.
    /// </summary>
    /// <param name="packagePath">The path of the <c>.nupkg</c> package.</param>
    /// <param name="outputDirectory">The folder that receives the files; it is created when it does not exist.</param>
    /// <param name="formats">The formats to write; the list must not be empty.</param>
    /// <returns>The diagnostics of the writers.</returns>
    /// <remarks>
    ///     <para>
    ///         The files are named like the package, with the extension <c>.cdx.json</c> or <c>.spdx.json</c>. Each
    ///         holds the SHA-512 of the package as the hash of the subject (the BSI deployable-component hash) and is a
    ///         revision of the embedded SBOM: a CycloneDX document keeps its serial number and increments its version,
    ///         and an SPDX document gets a new namespace under the namespace base of the embedded document (the
    ///         embedded namespace without its last path segment, or <c>https://spdx.org/spdxdocs</c> when that is not
    ///         an absolute http or https URI without a query or a fragment).
    ///     </para>
    ///     <para>
    ///         The package is only read, so a signed package works: extract after signing. A caller that needs another
    ///         namespace base for the SPDX file sets <see cref="SbomExtractOptions.NamespaceBase"/> and uses
    ///         <see cref="Extract(string, string, IReadOnlyList{SbomFormat}, SbomExtractOptions)"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the path or the folder is empty or the list of formats is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the list of formats holds a value that is not a defined <see cref="SbomFormat"/>.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM3007 when the package is missing or is not a readable zip archive, or an embedded SBOM is
    ///     larger than 16 MiB, or the SBOMs to read are more than 32 files or 32 MiB in total, with SBM6001 when it embeds
    ///     no SBOM of a requested format, or with SBM1002 to SBM1004 when an embedded SBOM is invalid. No file is written
    ///     then.
    /// </exception>
    public static IReadOnlyList<SbomDiagnostic> Extract(
        string packagePath,
        string outputDirectory,
        IReadOnlyList<SbomFormat> formats) =>
        Extract(packagePath, outputDirectory, formats, new SbomExtractOptions());

    /// <summary>
    ///     Writes the embedded SBOMs of a final package as standalone files that carry the hash of the package, with the
    ///     SPDX file under a namespace base that the caller chooses.
    /// </summary>
    /// <param name="packagePath">The path of the <c>.nupkg</c> package.</param>
    /// <param name="outputDirectory">The folder that receives the files; it is created when it does not exist.</param>
    /// <param name="formats">The formats to write; the list must not be empty.</param>
    /// <param name="options">
    ///     The options of the extraction: the namespace base of the SPDX file
    ///     (<see cref="SbomExtractOptions.NamespaceBase"/>). Default options extract as
    ///     <see cref="Extract(string, string, IReadOnlyList{SbomFormat})"/> does.
    /// </param>
    /// <returns>The diagnostics of the writers.</returns>
    /// <remarks>
    ///     <para>
    ///         The files are named like the package, with the extension <c>.cdx.json</c> or <c>.spdx.json</c>. Each
    ///         holds the SHA-512 of the package as the hash of the subject and is a revision of the embedded SBOM: a
    ///         CycloneDX document keeps its serial number and increments its version, and an SPDX document gets a new
    ///         namespace under <see cref="SbomExtractOptions.NamespaceBase"/>, or under the base of the embedded
    ///         document when it is not given. The same package and base give the same bytes.
    ///     </para>
    ///     <para>The package is only read, so a signed package works: extract after signing. Stateless and thread-safe.</para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the path or the folder is empty or the list of formats is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the list of formats holds a value that is not a defined <see cref="SbomFormat"/>.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM3011 when the namespace base of the options is invalid (before the package is read), with
    ///     SBM3007 when the package is missing or is not a readable zip archive, or an embedded SBOM is larger than
    ///     16 MiB, or the SBOMs to read are more than 32 files or 32 MiB in total, with SBM6001 when it embeds no SBOM of
    ///     a requested format, or with SBM1002 to SBM1004 when an embedded SBOM is invalid. No file is written then.
    /// </exception>
    public static IReadOnlyList<SbomDiagnostic> Extract(
        string packagePath,
        string outputDirectory,
        IReadOnlyList<SbomFormat> formats,
        SbomExtractOptions options)
    {
        ArgumentNullException.ThrowIfNull(packagePath);
        ArgumentNullException.ThrowIfNull(outputDirectory);
        ArgumentNullException.ThrowIfNull(formats);
        ArgumentNullException.ThrowIfNull(options);
        return NupkgExtractor.Extract(packagePath, outputDirectory, formats, options);
    }
}
