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
///     The findings of one conformance profile for a generated SBOM, as <see cref="SbomGenerationResult.Conformance"/>
///     lists them.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Findings"/> holds the diagnostics of the rules of the profile (one per failed rule, see
///         <see cref="SbomDiagnostic"/>) and the findings about components that only the SBOM of a dependency package
///         describes (SBM7308 and SBM7309), which are attributed to the profile whose rule failed. They are the same
///         objects that <see cref="SbomGenerationResult.Diagnostics"/> holds.
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class SbomProfileResult
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomProfileResult"/> class.
    /// </summary>
    /// <param name="profile">The profile name.</param>
    /// <param name="findings">The findings of the profile.</param>
    /// <param name="waived">The findings that the waivers of the caller accept.</param>
    internal SbomProfileResult(string profile, IReadOnlyList<SbomDiagnostic> findings, IReadOnlyList<SbomWaivedFinding> waived)
    {
        Profile = profile;
        Findings = findings;
        Waived = waived;
        Errors = findings.Count(f => f.Severity == SbomSeverity.Error);
        Warnings = findings.Count(f => f.Severity == SbomSeverity.Warning);
    }

    /// <summary>
    ///     Gets the name of the profile in canonical form, for example <c>bsi-tr-03183-2</c>.
    /// </summary>
    public string Profile { get; }

    /// <summary>
    ///     Gets the findings of the profile, ordered by code; empty when the profile passes. A finding for a component
    ///     that a waiver of the caller accepts is not among them (see <see cref="Waived"/>); the warnings SBM7312 (a waiver that
    ///     matches no finding) and SBM7313 (a waiver that has expired) are.
    /// </summary>
    public IReadOnlyList<SbomDiagnostic> Findings { get; }

    /// <summary>
    ///     Gets the findings that the waivers of the caller accept, ordered by rule code and then by component name; empty when no
    ///     waiver applies. They are listed so that an accepted gap stays visible, and they are not counted in
    ///     <see cref="Errors"/> and <see cref="Warnings"/>.
    /// </summary>
    public IReadOnlyList<SbomWaivedFinding> Waived { get; }

    /// <summary>
    ///     Gets the number of findings of error severity (SBM7309 when the upstream conformance setting is
    ///     <see cref="SbomUpstreamConformance.Error"/>).
    /// </summary>
    public int Errors { get; }

    /// <summary>
    ///     Gets the number of findings of warning severity, the upstream data-quality warnings (SBM7308) included.
    /// </summary>
    public int Warnings { get; }
}
