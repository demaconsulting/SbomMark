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
///     A targeted, recorded conformance waiver that a caller states in the generation options: one rule, for one
///     component, with the reason, and optionally the reviewer and an expiry date (issue 101).
/// </summary>
/// <remarks>
///     <para>
///         A waiver accepts a conformance finding that cannot be avoided (for example the supplier of a system library
///         that no one can identify) without lowering the bar for anything else: it names exactly one rule
///         (<see cref="Rule"/>) and exactly one component (<see cref="Component"/>); there are no wildcards, no lists and
///         no global waivers. A waived finding is not hidden: <see cref="SbomProfileResult.Waived"/> lists it with the
///         reason, it does not count toward a conformance gate, and the waiver is recorded in the SBOM (CycloneDX
///         component properties, an SPDX package annotation) as evidence for a reader. A later
///         <see cref="SbomDocument.CheckDetailed"/> shows that record and never applies it, because whoever produced an
///         SBOM could have written it; it applies a waiver only when its caller gives it again in
///         <see cref="SbomCheckOptions.Waivers"/> (or in a decoration), and then agrees with the generation run. A waiver
///         that matches no finding is stale (SBM7312), and one whose
///         <see cref="Until"/> date has passed is expired (SBM7313): the finding is reported again.
///     </para>
///     <para>
///         Only component-level rules of the conformance profiles can be waived. A rule about the document as a whole
///         (the author, the timestamp, the format) names no component, and the findings of the license policy have the
///         <c>exceptions</c> of the policy file. The same waivers can be written in a decoration file, in its
///         <c>waivers</c> list (see <see cref="SbomDecoration"/>).
///     </para>
///     <para>
///         The expiry is compared with the creation time of the SBOM (its UTC date, the <c>until</c> day included), never
///         with the wall clock: the same inputs and timestamp give the same result on every machine and day.
///     </para>
/// </remarks>
/// <example>
///     Waive the missing supplier of a packaged native library, until the end of June 2027.
///     <code language="csharp">
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = "bin/Release/Contoso.Widgets.1.0.0.nupkg",
///     Waivers =
///     [
///         new SbomWaiver
///         {
///             Rule = "SBM7001",
///             Component = "Native.Core",
///             Reason = "System library; the supplier cannot be identified.",
///             ReviewedBy = "build-team",
///             Until = "2027-06-30",
///         },
///     ],
/// });
/// </code>
/// </example>
public sealed class SbomWaiver
{
    /// <summary>
    ///     Gets the code of the waived rule, for example <c>SBM7001</c>. It must be a component-level rule of a
    ///     conformance profile (SBM70xx, SBM71xx or SBM72xx); anything else is the error SBM4009.
    /// </summary>
    public string Rule { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the component that the waiver is for: <c>subject</c>, a package URL written as <c>purl:pkg:...</c>, the
    ///     local id of a decoration component, or the name of a component when exactly one component has it (letter case
    ///     is ignored; this is the package id of a NuGet package). No match is the error SBM4005, and a name that several
    ///     components share the error SBM4009: name one of them with its package URL.
    /// </summary>
    public string Component { get; init; } = string.Empty;

    /// <summary>
    ///     Gets why the finding is accepted. Line breaks, other control characters and runs of white space become one
    ///     space, so a reason of nothing but those is a missing reason (SBM4009).
    /// </summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the person or team that reviewed the waiver, or null. It is recorded with the waiver; a blank value is the
    ///     error SBM4009.
    /// </summary>
    public string? ReviewedBy { get; init; }

    /// <summary>
    ///     Gets the last day on which the waiver holds, as <c>yyyy-MM-dd</c>, or null for a waiver that does not expire.
    ///     The day is compared by the UTC date of the creation time of the SBOM and is included. A text that is not a real
    ///     date in that form is the error SBM4009.
    /// </summary>
    public string? Until { get; init; }
}
