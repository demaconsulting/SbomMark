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
///     A conformance finding for one component that a waiver of the caller accepts (issue 101): the finding is reported as
///     waived, with the reason, instead of counting as a warning or an error.
/// </summary>
/// <remarks>
///     <para>
///         A waived finding is not a <see cref="SbomDiagnostic"/>: a diagnostic has one fixed severity per code and every
///         consumer counts it, while a waived finding must not count. It is listed apart, in
///         <see cref="SbomProfileResult.Waived"/> and <see cref="SbomCheckResult.Waived"/>, ordered by rule code and then
///         by component name, so that an accepted gap is visible to a reviewer and never silent.
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class SbomWaivedFinding
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomWaivedFinding"/> class.
    /// </summary>
    /// <param name="code">The code of the waived rule.</param>
    /// <param name="severity">The severity that the finding would have had.</param>
    /// <param name="message">The title of the rule in the diagnostic catalog.</param>
    /// <param name="clause">The clause of the specification behind the rule, or null.</param>
    /// <param name="component">The name of the component.</param>
    /// <param name="reason">The reason of the waiver.</param>
    /// <param name="reviewedBy">The reviewer, or null.</param>
    /// <param name="until">The expiry date as <c>yyyy-MM-dd</c>, or null.</param>
    internal SbomWaivedFinding(
        string code,
        SbomSeverity severity,
        string message,
        string? clause,
        string component,
        string reason,
        string? reviewedBy,
        string? until)
    {
        Code = code;
        Severity = severity;
        Message = message;
        Clause = clause;
        Component = component;
        Reason = reason;
        ReviewedBy = reviewedBy;
        Until = until;
    }

    /// <summary>
    ///     Gets the code of the waived rule, for example <c>SBM7001</c>.
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Gets the severity that the finding would have had without the waiver.
    /// </summary>
    public SbomSeverity Severity { get; }

    /// <summary>
    ///     Gets the title of the rule, as the diagnostic catalog has it.
    /// </summary>
    public string Message { get; }

    /// <summary>
    ///     Gets the clause of the specification behind the rule, or null when it has none.
    /// </summary>
    public string? Clause { get; }

    /// <summary>
    ///     Gets the name of the component that the waiver accepts the finding for (its key when it has no name).
    /// </summary>
    public string Component { get; }

    /// <summary>
    ///     Gets the reason of the waiver, on one line.
    /// </summary>
    public string Reason { get; }

    /// <summary>
    ///     Gets the person or team that reviewed the waiver, or null when none is recorded.
    /// </summary>
    public string? ReviewedBy { get; }

    /// <summary>
    ///     Gets the last day on which the waiver holds, as <c>yyyy-MM-dd</c>, or null for a waiver that does not expire.
    /// </summary>
    public string? Until { get; }
}
