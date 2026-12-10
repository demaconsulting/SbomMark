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
///     Moves SBOMs into NuGet packages (the Packaging subsystem).
/// </summary>
/// <remarks>
///     Stateless and thread-safe; concurrent calls for the same package fail with SBM5009 instead of corrupting it.
/// </remarks>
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
}
