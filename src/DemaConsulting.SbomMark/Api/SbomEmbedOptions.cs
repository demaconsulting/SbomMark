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

namespace DemaConsulting.SbomMark;

/// <summary>
///     The options of <see cref="NupkgSbom.Embed"/>.
/// </summary>
/// <remarks>
///     The defaults embed both SBOM formats and no notices. The members are <c>init</c>-only.
/// </remarks>
public sealed class SbomEmbedOptions
{
    /// <summary>
    ///     Gets the formats to embed. The default is CycloneDX and SPDX; the list must not be empty.
    /// </summary>
    public IReadOnlyList<SbomFormat> Formats { get; init; } = [SbomFormat.CycloneDx, SbomFormat.Spdx];

    /// <summary>
    ///     Gets the token that cancels the embedding before the package is replaced. A cancelled embedding leaves the
    ///     package intact and removes its temporary file.
    /// </summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>
    ///     Gets the options of the third-party notices to embed as <c>_manifest/notices/THIRD-PARTY-NOTICES.md</c>
    ///     (decision D25), or null to embed no notices.
    /// </summary>
    public SbomNoticesOptions? Notices { get; init; }
}
