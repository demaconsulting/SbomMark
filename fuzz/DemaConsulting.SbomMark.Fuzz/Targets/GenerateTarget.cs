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
///     Fuzz target for the generation of a package SBOM: generates the SBOM of the input as a <c>.nupkg</c>.
/// </summary>
/// <remarks>
///     The input is written to a scratch file <c>fuzz.1.0.0.nupkg</c> and given to <see cref="SbomGenerator.Generate"/>
///     with no assets file, so the payload reader, the content sniffer, the nuspec reader, the nuspec dependency
///     detector, the metadata and license resolution, the dependency classification and the conformance profiles
///     all read data of the package. A generated document runs every operation that reads a document
///     (<see cref="TargetSupport.Exercise"/>). Handled by design: an <see cref="SbomException"/> with any code except
///     SBM9001, for example SBM3007 (not a readable archive) and SBM3009 (no identity).
/// </remarks>
internal static class GenerateTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the package.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        using var scratch = new FuzzScratch();
        var package = scratch.Write("fuzz.1.0.0.nupkg", data);
        TargetSupport.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = FixedInputs.Timestamp,
            ConcludeFromDeclared = true
        });
    }
}
