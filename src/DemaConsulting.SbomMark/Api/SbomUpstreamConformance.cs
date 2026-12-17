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
///     What a conformance rule that fails only for components that the SBOM of a dependency package describes (the
///     upstream data-quality findings) does: the gate of decision D69.
/// </summary>
/// <remarks>
///     A component is described by an upstream SBOM alone when the detector <c>embedded-sbom</c> is the only detector
///     that produced it. The data of such a component is as good as the upstream SBOM made it, and a consumer cannot
///     change that, so the findings about it are reported apart (SBM7308, SBM7309 and SBM7310) and follow this setting;
///     the findings about the components of the project itself keep their rule codes and the strict gate. A
///     decoration, or another detector, that fills the gap resolves the finding in every mode.
/// </remarks>
public enum SbomUpstreamConformance
{
    /// <summary>
    ///     The findings are warnings (SBM7308), one for each failed rule, and they do not fail the check of the tool. This
    ///     is the default.
    /// </summary>
    Warn = 0,

    /// <summary>
    ///     The findings are errors (SBM7309): the check, the generation of the tool and the pack fail.
    /// </summary>
    Error = 1,

    /// <summary>
    ///     The findings are not reported, and one information (SBM7310) gives their number and the codes of the rules.
    /// </summary>
    Ignore = 2,
}
