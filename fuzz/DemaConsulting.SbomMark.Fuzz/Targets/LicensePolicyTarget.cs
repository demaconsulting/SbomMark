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

using DemaConsulting.SbomMark.Conformance;

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for license policy files: parses the input as a policy and, when it parses, evaluates it over the
///     components of a fixed SBOM.
/// </summary>
/// <remarks>
///     The policy reader parses the YAML text through the bounded YAML loader, checks the keys and the schema, parses
///     every allow and deny entry as a license expression, and compiles the exception patterns;
///     <see cref="SbomDocument.Check"/> reads a policy file through the same code. The evaluation walks the license
///     expression of every component of the fixed SBOM, which holds simple, compound, <c>WITH</c>,
///     <c>LicenseRef-</c> and missing licenses. Handled by design: an <see cref="SbomException"/> with SBM7305.
/// </remarks>
internal static class LicensePolicyTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the policy text, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        LicensePolicy policy;
        try
        {
            policy = LicensePolicy.Parse(TargetSupport.Decode(data), "policy.yaml");
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
            return;
        }

        var document = TargetSupport.LoadFixed(FixedInputs.SbomJson);
        TargetSupport.ThrowIfInternalError(policy.Evaluate(document.Model, 5), "Evaluate");
    }
}
