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
///     A conformance waiver that a loaded SBOM records and that no caller applied (issue 101): it is shown, with its rule,
///     component, reason, reviewer and expiry date, and it changes no finding.
/// </summary>
/// <remarks>
///     <para>
///         A waiver is recorded in an SBOM by whoever produced it (CycloneDX component properties, an SPDX package
///         annotation), so the record is a statement of that producer, not a decision of the party that checks the SBOM.
///         <see cref="SbomDocument.CheckDetailed"/> therefore never applies it: the finding stays active, counts for a
///         gate and cannot become stale or expired. Only the waivers that the caller supplies
///         (<see cref="SbomCheckOptions.Waivers"/> and <see cref="SbomCheckOptions.Decorations"/>) are applied. A recorded
///         waiver for which the caller supplied a waiver of the same rule for the same component is not listed, because
///         the caller's waiver is the one that applies and it is listed as waived.
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class SbomRecordedWaiver
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomRecordedWaiver"/> class.
    /// </summary>
    /// <param name="rule">The code of the rule that the record names.</param>
    /// <param name="component">The name of the component that records the waiver.</param>
    /// <param name="reason">The recorded reason.</param>
    /// <param name="reviewedBy">The recorded reviewer, or null.</param>
    /// <param name="until">The recorded expiry date as <c>yyyy-MM-dd</c>, or null.</param>
    internal SbomRecordedWaiver(string rule, string component, string reason, string? reviewedBy, string? until)
    {
        Rule = rule;
        Component = component;
        Reason = reason;
        ReviewedBy = reviewedBy;
        Until = until;
    }

    /// <summary>
    ///     Gets the code of the rule that the record names, for example <c>SBM7001</c>.
    /// </summary>
    public string Rule { get; }

    /// <summary>
    ///     Gets the name of the component that records the waiver (its key when it has no name).
    /// </summary>
    public string Component { get; }

    /// <summary>
    ///     Gets the recorded reason, on one line.
    /// </summary>
    public string Reason { get; }

    /// <summary>
    ///     Gets the recorded reviewer, or null when the record has none.
    /// </summary>
    public string? ReviewedBy { get; }

    /// <summary>
    ///     Gets the recorded last day of the waiver, as <c>yyyy-MM-dd</c>, or null when the record has none. The date is
    ///     shown as it is recorded; it is compared with nothing.
    /// </summary>
    public string? Until { get; }
}
