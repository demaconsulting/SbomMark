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
///     Fuzz target for the SBOM readers: loads the input as an SBOM and, when it loads, runs every operation that
///     reads a document.
/// </summary>
/// <remarks>
///     <see cref="SbomDocument.Load(Stream)"/> detects the format from the content (CycloneDX 1.4 to 1.7, SPDX 2.2
///     and 2.3) and reads it with the reader of the format. A document that loads is written in both formats, each
///     output is read back, and the dependency report, the third-party notices and the conformance check run over it
///     (<see cref="TargetSupport.Exercise"/>). The <c>cyclonedx</c> and <c>spdx</c> targets share this code and differ
///     in their corpus and dictionary only. Handled by design: an <see cref="SbomException"/> with SBM1002 (not
///     JSON), SBM1003 (not an SBOM) or SBM1004 (unsupported format or version).
/// </remarks>
internal static class SbomTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the SBOM.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        SbomDocument document;
        try
        {
            using var stream = new MemoryStream(data.ToArray(), false);
            document = SbomDocument.Load(stream);
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
            return;
        }

        TargetSupport.Exercise(document);
    }
}
