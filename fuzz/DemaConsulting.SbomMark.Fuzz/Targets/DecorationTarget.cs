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

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for decoration files: parses the input as a decoration and, when it parses, applies it to a fixed
///     SBOM and runs every operation that reads the decorated document.
/// </summary>
/// <remarks>
///     <see cref="SbomDecoration.Parse"/> reads the YAML (or JSON) text through the bounded YAML loader, checks it
///     against the decoration schema, resolves the variables (two fixed values are supplied) and validates every
///     value. <see cref="SbomDocument.Apply"/> then runs the decoration engine, including its glob matching, on a
///     fixed document, except that a decoration that names a file to hash (<c>hashes.sha512-file</c>) is only parsed:
///     the application would open a path of the input. Handled by design: an <see cref="SbomException"/> with SBM4001 to SBM4010 from the parse, and
///     SBM4005, SBM4006, SBM4009 and SBM4012 (a license text or copyright file, which a document has no package to read) from the application.
/// </remarks>
internal static class DecorationTarget
{
    /// <summary>
    ///     The values of the variables that the caller supplies, as the tool's <c>--var</c> option would.
    /// </summary>
    private static readonly Dictionary<string, string> Variables = new(StringComparer.Ordinal)
    {
        ["version"] = "1.2.3",
        ["vendor"] = "Fuzz Vendor"
    };

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the decoration text, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        SbomDecoration decoration;
        try
        {
            decoration = SbomDecoration.Parse(TargetSupport.Decode(data), "fuzz.yaml", Variables);
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
            return;
        }

        // A decoration that names a file to hash (hashes.sha512-file) reads a path of the fuzz input when it is applied:
        // the parse and validation of that key were exercised above, but the fuzzer must not open arbitrary paths
        if (decoration.Data.Components.Any(c => c.HashFile != null))
        {
            return;
        }

        var document = TargetSupport.LoadFixed(FixedInputs.SbomJson);
        try
        {
            TargetSupport.ThrowIfInternalError(document.Apply(decoration), "Apply");
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
            return;
        }

        TargetSupport.Exercise(document);
    }
}
