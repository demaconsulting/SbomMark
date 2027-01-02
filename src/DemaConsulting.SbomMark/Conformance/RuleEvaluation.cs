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

namespace DemaConsulting.SbomMark.Conformance;

/// <summary>
///     The result of <see cref="RuleEngine.EvaluateDetailed"/>: the findings of each profile, the notes that belong to no
///     profile, and all of them in the order that <see cref="RuleEngine.Evaluate"/> returns.
/// </summary>
/// <param name="Profiles">The findings of each profile, in the order of the normalized profile names.</param>
/// <param name="Notes">The information that belongs to no profile (SBM7307, SBM7310), ordered by code.</param>
/// <param name="All">
///     Every diagnostic, ordered by code; the same objects as in the other lists. The findings that waivers accept are
///     not diagnostics and are not in it; the warnings about stale (SBM7312) and expired (SBM7313) waivers are.
/// </param>
/// <param name="RecordedWaivers">
///     The waivers that the model records and that the caller did not supply, ordered by rule code and then by component
///     name. They are shown and never applied.
/// </param>
internal sealed record RuleEvaluation(
    IReadOnlyList<RuleEvaluation.ProfileFindings> Profiles,
    IReadOnlyList<SbomDiagnostic> Notes,
    IReadOnlyList<SbomDiagnostic> All,
    IReadOnlyList<SbomRecordedWaiver> RecordedWaivers)
{
    /// <summary>
    ///     The findings of one profile.
    /// </summary>
    /// <param name="Profile">The normalized profile name.</param>
    /// <param name="Findings">The findings, ordered by code; empty when the profile passes.</param>
    /// <param name="Waived">The findings that supplied waivers accept, ordered by code and then by component name.</param>
    internal sealed record ProfileFindings(
        string Profile,
        IReadOnlyList<SbomDiagnostic> Findings,
        IReadOnlyList<SbomWaivedFinding> Waived);

    /// <summary>
    ///     Gets the waived findings of every profile, ordered by code and then by component name.
    /// </summary>
    public IReadOnlyList<SbomWaivedFinding> AllWaived() =>
        [.. Profiles.SelectMany(p => p.Waived)
            .OrderBy(w => w.Code, StringComparer.Ordinal)
            .ThenBy(w => w.Component, StringComparer.Ordinal)];
}
