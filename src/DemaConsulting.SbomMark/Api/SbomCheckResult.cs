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
///     The result of <see cref="SbomDocument.CheckDetailed"/>: the findings of <see cref="SbomDocument.Check"/>, the
///     findings that the caller's waivers accept, and the waivers that the SBOM records without the caller applying them
///     (issue 101).
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Findings"/> is exactly what <see cref="SbomDocument.Check"/> returns: the active findings, ordered by
///         code, including the warnings SBM7312 (a stale waiver) and SBM7313 (an expired waiver) about the waivers that the
///         caller supplied. <see cref="Waived"/> lists the findings that those waivers accept, which are not in
///         <see cref="Findings"/> and so cannot fail a gate. <see cref="RecordedWaivers"/> lists what the SBOM itself
///         records; that changes no finding.
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class SbomCheckResult
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomCheckResult"/> class.
    /// </summary>
    /// <param name="findings">The active findings.</param>
    /// <param name="waived">The waived findings.</param>
    /// <param name="recordedWaivers">The waivers that the SBOM records and that the caller did not apply.</param>
    internal SbomCheckResult(
        IReadOnlyList<SbomDiagnostic> findings,
        IReadOnlyList<SbomWaivedFinding> waived,
        IReadOnlyList<SbomRecordedWaiver> recordedWaivers)
    {
        Findings = findings;
        Waived = waived;
        RecordedWaivers = recordedWaivers;
    }

    /// <summary>
    ///     Gets the active findings, ordered by code; empty when the document passes everything and nothing was skipped.
    /// </summary>
    public IReadOnlyList<SbomDiagnostic> Findings { get; }

    /// <summary>
    ///     Gets the findings that the waivers of the caller accept (<see cref="SbomCheckOptions.Waivers"/> and
    ///     <see cref="SbomCheckOptions.Decorations"/>), ordered by rule code and then by component name; empty when no
    ///     waiver applies.
    /// </summary>
    public IReadOnlyList<SbomWaivedFinding> Waived { get; }

    /// <summary>
    ///     Gets the waivers that the SBOM records (CycloneDX component properties, SPDX package annotations) and that the
    ///     caller did not apply, ordered by rule code and then by component name; empty when the SBOM records none. A
    ///     recorded waiver is the statement of whoever produced the SBOM: it is listed here and applied to nothing, so the
    ///     finding it names stays in <see cref="Findings"/>. A recorded waiver for which the caller supplied a waiver of
    ///     the same rule for the same component is not listed; the caller's waiver is in <see cref="Waived"/>.
    /// </summary>
    public IReadOnlyList<SbomRecordedWaiver> RecordedWaivers { get; }
}
