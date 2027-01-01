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

using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for the schema validation of the tool: validates the input as a CycloneDX or SPDX document against
///     the embedded official JSON schema of its format and version.
/// </summary>
/// <remarks>
///     <see cref="SbomValidator.Validate(Stream)"/> of the tool (the harness sees its internals) detects the format
///     from the content, applies the schema with NJsonSchema (which parses with Newtonsoft.Json, a different parser
///     from the one of the readers) and reports the violations as a result; it never throws for a document. The target
///     checks what the result promises: it is valid exactly when it has no finding, a valid result names its format and
///     version, the list of violations is capped and the count is at least as large as the list. A document that is
///     valid also loads without an internal error (it may still be refused with SBM1002 to SBM1004, because the
///     parsers differ). Handled by design: the findings of the result, and an <see cref="SbomException"/> with a coded
///     error of the load. This target is compiled into the tool tests (it needs the tool), not into the core library
///     tests.
/// </remarks>
internal static class SchemaTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the document.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        SbomValidationResult result;
        try
        {
            using var stream = new MemoryStream(data.ToArray(), false);
            result = SbomValidator.Validate(stream);
        }
        catch (SchemaValidationException ex)
        {
            // A validation never throws for a document; SBM8004 and SBM9001 are defects
            throw new FuzzCrashException("The validation threw for a document: " + ex.Message, ex);
        }

        CheckResult(result);

        // A document that the schema accepts must not make the readers fail internally
        if (result.IsValid)
        {
            try
            {
                using var stream = new MemoryStream(data.ToArray(), false);
                _ = SbomDocument.Load(stream);
            }
            catch (SbomException ex)
            {
                TargetSupport.ThrowIfDefect(ex);
            }
        }
    }

    /// <summary>
    ///     Checks the promises of a validation result.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <exception cref="FuzzCrashException">Thrown when a promise does not hold.</exception>
    private static void CheckResult(SbomValidationResult result)
    {
        var violations = result.Findings.Count(f => f.Code == "SBM8001");
        if (result.IsValid != (result.Findings.Count == 0))
        {
            throw new FuzzCrashException("IsValid disagrees with the findings");
        }

        if (result.IsValid && (result.Format == null || result.FormatVersion == null))
        {
            throw new FuzzCrashException("A valid result does not name its format and version");
        }

        if (violations > SbomValidator.MaxReportedViolations || result.ViolationCount < violations)
        {
            throw new FuzzCrashException("The violation list is not capped or the count is smaller than the list");
        }

        if (violations > 0 && result.Format == null)
        {
            throw new FuzzCrashException("A schema violation without a detected format");
        }
    }
}
