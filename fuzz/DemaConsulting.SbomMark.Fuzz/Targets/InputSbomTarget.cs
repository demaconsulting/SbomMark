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
///     Fuzz target for the SBOMs of other tools that the caller names: generates the SBOM of a fixed publish folder
///     with the input as an input SBOM whose root the folder contains.
/// </summary>
/// <remarks>
///     The input is written to a scratch file <c>upstream.json</c> and named with the role <c>contained</c>, so the
///     input SBOM detector reads it with the bounded SBOM readers and the embedded SBOM merger merges its components
///     and relationships into the generated document. Handled by design: an <see cref="SbomException"/> with any
///     code except SBM9001, for example SBM3041 (an input SBOM that cannot be read).
/// </remarks>
internal static class InputSbomTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the input SBOM.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        using var scratch = new FuzzScratch();
        scratch.Write("publish/Fuzz.App.dll", FixedInputs.Binary);
        scratch.Write("publish/vendor/vendor.dll", FixedInputs.Binary);
        var upstream = scratch.Write("upstream.json", data);
        TargetSupport.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = scratch.Folder("publish"),
            SubjectName = "Fuzz.App",
            SubjectVersion = "1.0.0",
            InputSboms = [new SbomInputSbom { Path = upstream, Role = "contained" }],
            Timestamp = FixedInputs.Timestamp,
            ConcludeFromDeclared = true
        });
    }
}
