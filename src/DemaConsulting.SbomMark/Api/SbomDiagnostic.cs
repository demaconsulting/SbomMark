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
///     A coded finding of an SbomMark operation.
/// </summary>
/// <remarks>
///     <para>
///         Operations that find non-fatal problems return their diagnostics; an <see cref="SbomException"/> carries
///         them when an operation cannot produce a result. The code is <c>SBM</c> plus four digits, grouped by area
///         (1xxx loading an SBOM, 2xxx format conversion on save, 3xxx generation inputs, 4xxx decoration, 5xxx
///         packaging, 6xxx package verification, 7xxx conformance and license policy, 9xxx internal errors), and
///         each code has one fixed severity, so callers can filter and escalate by code.
///     </para>
///     <para>
///         Instances are immutable and thread-safe. Callers cannot create diagnostics; they receive them.
///     </para>
/// </remarks>
/// <example>
///     Print the findings of a conformance check, and react to one code.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var document = SbomDocument.Load("bom.spdx.json");
/// var findings = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] });
///
/// foreach (var finding in findings)
/// {
///     if (finding.Severity >= SbomSeverity.Warning)
///     {
///         Console.WriteLine(finding.Code + " " + finding.Message);
///     }
/// }
///
/// var failed = findings.Any(f => f.Code == "SBM7001"); // react to one code
/// </code>
/// </example>
public sealed class SbomDiagnostic
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomDiagnostic"/> class.
    /// </summary>
    /// <param name="code">The code, for example <c>SBM2006</c>.</param>
    /// <param name="severity">The fixed severity of the code.</param>
    /// <param name="message">The human-readable message.</param>
    /// <param name="location">The file, element or other location, or null.</param>
    /// <param name="clause">The clause of the specification behind a conformance finding, or null.</param>
    internal SbomDiagnostic(string code, SbomSeverity severity, string message, string? location, string? clause = null)
    {
        Code = code;
        Severity = severity;
        Message = message;
        Location = location;
        Clause = clause;
    }

    /// <summary>
    ///     Gets the code: <c>SBM</c> followed by four digits.
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Gets the severity, which is fixed for each code.
    /// </summary>
    public SbomSeverity Severity { get; }

    /// <summary>
    ///     Gets the human-readable message, which names counts and examples where data was dropped.
    /// </summary>
    public string Message { get; }

    /// <summary>
    ///     Gets the file, element or other location the finding refers to, or null when it has none.
    /// </summary>
    public string? Location { get; }

    /// <summary>
    ///     Gets the clause of the specification behind a conformance finding (for example
    ///     <c>BSI TR-03183-2 v2.1.0, 5.2.2</c>), or null for any other diagnostic.
    /// </summary>
    public string? Clause { get; }

    /// <summary>
    ///     Formats the diagnostic as <c>CODE: message</c>, followed by the location when there is one.
    /// </summary>
    /// <returns>The formatted diagnostic.</returns>
    public override string ToString() =>
        Location == null ? $"{Code}: {Message}" : $"{Code}: {Message} ({Location})";
}
