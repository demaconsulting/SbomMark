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

using DemaConsulting.SbomMark.Decoration;

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for decoration variable files: parses the input as a variable file and, when it parses, uses the
///     variables in a fixed decoration that is applied to a fixed SBOM.
/// </summary>
/// <remarks>
///     The variable file reader parses the JSON text (a flat object or a VersionMark capture) and checks the names and
///     values; <see cref="SbomDecoration.LoadVariables"/> reads the file through it after a bounded read. The
///     variables then replace the <c>${name}</c> references of a fixed decoration, so a hostile value reaches the
///     validation and the application of the decoration. Handled by design: an <see cref="SbomException"/> with
///     SBM4010 from the variable file, and SBM4001 to SBM4010 from the decoration that uses the values.
/// </remarks>
internal static class VariablesTarget
{
    /// <summary>
    ///     The fixed decoration whose values come from the variables.
    /// </summary>
    private const string Decoration =
        """
        schema: sbommark-decoration/1
        variables:
          version: 0.0.0
          vendor: Default
          license: MIT
        components:
          - name: Fuzz.Vendored
            version: ${version}
            supplier: { organization: "${vendor}" }
            license: ${license}
            relationship: { type: contains, from: subject }
        overrides:
          - match: { name: Fuzz.Dep }
            supplier: { organization: "${vendor}" }
        """;

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the variable file, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        SbomDecoration decoration;
        try
        {
            var variables = VariableFileReader.Parse(TargetSupport.Decode(data), "vars.json");
            decoration = SbomDecoration.Parse(Decoration, "fuzz.yaml", variables);
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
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
