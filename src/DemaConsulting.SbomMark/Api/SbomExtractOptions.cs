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
///     The options of <see cref="NupkgSbom.Extract(string, string, IReadOnlyList{SbomFormat}, SbomExtractOptions)"/>.
/// </summary>
/// <remarks>
///     The defaults keep the namespace base of the embedded SPDX document, as
///     <see cref="NupkgSbom.Extract(string, string, IReadOnlyList{SbomFormat})"/> does. The members are <c>init</c>-only.
/// </remarks>
public sealed class SbomExtractOptions
{
    /// <summary>
    ///     Gets the namespace base of the extracted SPDX document, for example the address of the release assets, or
    ///     null (the default) for the namespace base of the embedded document. It wins over the base of the embedded
    ///     document; an empty or blank value is the same as null, and surrounding white space is removed. It must be an
    ///     absolute http or https URI without a query or a fragment, as for
    ///     <see cref="SbomGenerationOptions.NamespaceBase"/>;
    ///     <see cref="NupkgSbom.Extract(string, string, IReadOnlyList{SbomFormat}, SbomExtractOptions)"/> throws
    ///     SBM3011 otherwise, before the package is read, also when only CycloneDX is requested. It does not change a
    ///     CycloneDX file.
    /// </summary>
    public string? NamespaceBase { get; init; }
}
