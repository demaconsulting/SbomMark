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
///     The reviewed license conclusion of one package: the distribution (concluded) license that a person decided after
///     reviewing the package, with the reason (decision D54).
/// </summary>
/// <remarks>
///     <para>
///         The conclusion is applied to the NuGet components of the generated SBOM whose package id equals
///         <see cref="PackageId"/> (letter case is ignored). When <see cref="Version"/> is set, only the components inside
///         that version or version range are concluded (a conclusion for a more specific version wins over one for a range,
///         and that over one without a version); a package whose components are all outside it is left alone and the
///         stale conclusion is the warning SBM3046. A package that is not in the dependency graph is the warning SBM3047. A
///         conclusion without a package id or reason, with a license that is not an SPDX license expression (or that is a
///         <c>LicenseRef-</c>, which needs license text; use a decoration for that), with a version that is neither a version
///         nor a version range, with a declared license that is not an SPDX license expression, that repeats the package id
///         and version of another conclusion, or whose version range overlaps that of another conclusion of the package is
///         the error SBM3048.
///     </para>
///     <para>
///         A reviewed conclusion is applied even when it differs from the declared license; the <see cref="Reason"/>
///         explains why. The component records the provenance <c>review</c>, the reason and, when <see cref="Declared"/>
///         is set, the declared license that was reviewed. A reviewed conclusion
///         replaces the conclusion of a license URL table and of <see cref="SbomGenerationOptions.ConcludeFromDeclared"/>,
///         and a decoration that sets <c>concluded-license</c> replaces it.
///     </para>
///     <para>
///         <b>A bare version means exactly that version.</b> This differs from NuGet, where <c>1.2.3</c> in a version
///         range means "1.2.3 or higher". A major-version range such as <c>[18.0.0, 19.0.0)</c> keeps a review valid across
///         the routine updates of a package, because licenses usually change with a major version; a minor version can be
///         relicensed too, which <see cref="Declared"/> guards against.
///     </para>
/// </remarks>
/// <example>
///     Conclude the license of a dependency after reviewing it, for every 2.x version, as long as the package still
///     declares the license that was reviewed.
///     <code language="csharp">
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = "bin/Release/Contoso.Widgets.1.0.0.nupkg",
///     LicenseConclusions =
///     [
///         new SbomLicenseConclusion
///         {
///             PackageId = "Example.Library",
///             Version = "[2.0.0, 3.0.0)",
///             Declared = "MIT",
///             License = "MIT",
///             Reason = "Reviewed the license file of the package; it is the MIT license.",
///         },
///     ],
/// });
/// </code>
/// </example>
public sealed class SbomLicenseConclusion
{
    /// <summary>
    ///     Gets the package id, compared ignoring letter case.
    /// </summary>
    public string PackageId { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the version or version range that was reviewed, or null or empty for every version of the package. A bare
    ///     version (<c>2.1.0</c>) is exactly that version, compared as a NuGet version (<c>16.3.0</c> equals
    ///     <c>16.3.0.0</c>); a NuGet version range (<c>[1.0.0, 2.0.0)</c>, <c>[1.0,)</c>, <c>(,2.0]</c>, <c>[1.2.3]</c>) is
    ///     every version inside it, with pre-releases ordered as NuGet orders them. Anything else is the error SBM3048.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    ///     Gets the SPDX license expression that the package declared when it was reviewed, or null or white space for no
    ///     guard. When it is set, the conclusion is applied to a component only if the declared license of that component
    ///     is the same expression (letter case of the identifiers and operators, white space and redundant parentheses
    ///     are ignored; the order of the operands is not); otherwise it is not applied and the warning SBM3049 reports
    ///     "declared license changed since review". A package that declares no license expression is a change too. Independent
    ///     of <see cref="License"/>: a review may conclude <c>Apache-2.0 AND BSD-3-Clause</c> for a package that declares
    ///     <c>Apache-2.0</c>. An invalid expression is the error SBM3048.
    /// </summary>
    public string? Declared { get; init; }

    /// <summary>
    ///     Gets the concluded license: an SPDX license expression such as <c>MIT</c> or <c>Apache-2.0 OR MIT</c>.
    /// </summary>
    public string License { get; init; } = string.Empty;

    /// <summary>
    ///     Gets why the license was concluded (what was reviewed). Line breaks, other control characters and runs of white
    ///     space become one space, so a reason of nothing but those is a missing reason (SBM3048).
    /// </summary>
    public string Reason { get; init; } = string.Empty;
}
