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


namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     Identifies the format family and version of a loaded document.
/// </summary>
/// <remarks>
///     Immutable and thread-safe. The version is the text that the document declares (for example <c>1.5</c> for
///     CycloneDX or <c>2.2</c> for SPDX), so the API can report it without mapping.
/// </remarks>
/// <param name="Family">The format family.</param>
/// <param name="Version">The format version without the family prefix, for example <c>1.6</c> or <c>2.3</c>.</param>
internal sealed record FormatId(FormatFamily Family, string Version);

/// <summary>
///     The identity of a loaded document, kept so that a save in the same family can keep it (decision D21).
/// </summary>
/// <remarks>
///     CycloneDX documents carry a serial number and a version; SPDX documents carry a namespace. Fields of the other
///     family stay null.
/// </remarks>
internal sealed class SourceIdentity
{
    /// <summary>
    ///     Gets or sets the CycloneDX <c>serialNumber</c> of the source, or null when absent or not CycloneDX.
    /// </summary>
    public string? SerialNumber { get; set; }

    /// <summary>
    ///     Gets or sets the CycloneDX <c>version</c> of the source, or null when absent or not CycloneDX.
    /// </summary>
    public int? CycloneDxVersion { get; set; }

    /// <summary>
    ///     Gets or sets the SPDX <c>documentNamespace</c> of the source, or null when absent or not SPDX.
    /// </summary>
    public string? SpdxNamespace { get; set; }
}
