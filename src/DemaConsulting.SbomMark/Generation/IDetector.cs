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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     A detector inside the generation engine (decision D31): it reads one kind of evidence and records what it found
///     in the <see cref="DetectionState"/> of the run.
/// </summary>
/// <remarks>
///     The standard detectors and the adapter of the public <see cref="ISbomDetector"/> implement it. A detector reads
///     no network and reads package folders only through the trusted, confined reads. Not thread-safe; one run uses
///     it once.
/// </remarks>
internal interface IDetector
{
    /// <summary>
    ///     Gets the name of the detector, as <c>sbommark:detector</c> records it and the detector selection names it.
    /// </summary>
    string Name { get; }

    /// <summary>
    ///     Reads the evidence and records the result in the state.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    void Detect(DetectionState state);
}

/// <summary>
///     A detector that runs after the dependencies are classified and their components and relationships exist (decision
///     D32): it merges into the model of the run, through <see cref="DetectionState.Model"/>,
///     <see cref="DetectionState.NodeComponents"/> and <see cref="DetectionState.AddEdge"/>, and so sees which
///     dependencies the SBOM records and flow to consumers.
/// </summary>
internal interface IPostClassificationDetector : IDetector
{
}
