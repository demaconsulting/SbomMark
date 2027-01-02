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
///     The conformance findings of a generated SBOM, grouped by profile: <see cref="SbomGenerationResult.Conformance"/>.
/// </summary>
/// <remarks>
///     <para>
///         The summary groups the conformance diagnostics that <see cref="SbomGenerationResult.Diagnostics"/> holds, and
///         adds nothing to them: <see cref="Profiles"/> has one entry for each profile of
///         <see cref="SbomGenerationOptions.ConformanceProfiles"/>, in the order given, and <see cref="Notes"/> the
///         information that belongs to no single profile (SBM7307, the components that do not ship and were not
///         evaluated, and SBM7310, the upstream findings that were not reported).
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class SbomConformanceSummary
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomConformanceSummary"/> class.
    /// </summary>
    /// <param name="profiles">The result of each profile.</param>
    /// <param name="notes">The information that belongs to no profile.</param>
    /// <param name="recordedWaivers">The waivers that the SBOM records and that no caller applied.</param>
    internal SbomConformanceSummary(
        IReadOnlyList<SbomProfileResult> profiles,
        IReadOnlyList<SbomDiagnostic> notes,
        IReadOnlyList<SbomRecordedWaiver> recordedWaivers)
    {
        Profiles = profiles;
        Notes = notes;
        RecordedWaivers = recordedWaivers;
    }

    /// <summary>
    ///     Gets the result of each evaluated profile, in the order of <see cref="SbomGenerationOptions.ConformanceProfiles"/>;
    ///     empty when no profile was evaluated.
    /// </summary>
    public IReadOnlyList<SbomProfileResult> Profiles { get; }

    /// <summary>
    ///     Gets the information diagnostics that belong to no single profile, ordered by code.
    /// </summary>
    public IReadOnlyList<SbomDiagnostic> Notes { get; }

    /// <summary>
    ///     Gets the waivers that the generated SBOM records and that the run did not apply, ordered by rule code and then
    ///     by component name. A generation run records exactly the waivers that it applies (its decorations and options)
    ///     and imports no waiver from an input SBOM or a dependency, so the list is empty; it is there so that a
    ///     consumer reads the result of a generation and of <see cref="SbomCheckResult.RecordedWaivers"/> alike.
    /// </summary>
    public IReadOnlyList<SbomRecordedWaiver> RecordedWaivers { get; }
}
