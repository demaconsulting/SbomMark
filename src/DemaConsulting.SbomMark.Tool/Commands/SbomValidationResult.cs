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

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     One finding of a validation: an error with an SBM code.
/// </summary>
/// <remarks>
///     The tool cannot create a <see cref="SbomDiagnostic"/> (the public API of the core library has no constructor
///     for it), so a finding carries the code, the message and the location itself; the command prints it as
///     <c>error {code}: {message}</c>, with the location in parentheses when it has one.
/// </remarks>
/// <param name="Code">The code, such as <c>SBM8001</c>.</param>
/// <param name="Message">The message.</param>
/// <param name="Location">The file path, or null when the document came from a stream or the finding has no file.</param>
internal sealed record ValidationFinding(string Code, string Message, string? Location);

/// <summary>
///     The result of <see cref="SbomValidator"/>: whether a document conforms to the official JSON schema of its
///     format and version, and the findings when it does not.
/// </summary>
/// <remarks>
///     Immutable and thread-safe. A document that does not conform is a result, not an exception: test
///     <see cref="IsValid"/>. The findings are errors (SBM1002 to SBM1004 when the content is not a supported SBOM,
///     SBM8001 for each schema violation, SBM8002 and SBM8003 for a document that cannot be validated).
/// </remarks>
internal sealed class SbomValidationResult
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomValidationResult"/> class.
    /// </summary>
    /// <param name="format">The detected format family, or null when the content was not recognized.</param>
    /// <param name="formatVersion">The detected format version, or null when the content was not recognized.</param>
    /// <param name="findings">The findings.</param>
    /// <param name="violationCount">The total number of schema violations.</param>
    public SbomValidationResult(
        SbomFormat? format,
        string? formatVersion,
        IReadOnlyList<ValidationFinding> findings,
        int violationCount)
    {
        Format = format;
        FormatVersion = formatVersion;
        Findings = findings;
        ViolationCount = violationCount;
        IsValid = findings.Count == 0;
    }

    /// <summary>
    ///     Gets the detected format family, or null when the content is not a CycloneDX or SPDX document of a
    ///     supported version.
    /// </summary>
    public SbomFormat? Format { get; }

    /// <summary>
    ///     Gets the detected format version as the document declares it (for example <c>1.6</c> or <c>2.3</c>), or null
    ///     when <see cref="Format"/> is null.
    /// </summary>
    public string? FormatVersion { get; }

    /// <summary>
    ///     Gets a value indicating whether the document conforms to the schema of its format and version.
    /// </summary>
    public bool IsValid { get; }

    /// <summary>
    ///     Gets the findings: empty when the document is valid; otherwise errors, ordered as the schema engine
    ///     reports them, with at most <see cref="SbomValidator.MaxReportedViolations"/> schema violations (SBM8001).
    /// </summary>
    public IReadOnlyList<ValidationFinding> Findings { get; }

    /// <summary>
    ///     Gets the total number of schema violations (SBM8001) that the document has, which can exceed the number of
    ///     findings that <see cref="Findings"/> holds.
    /// </summary>
    public int ViolationCount { get; }
}
