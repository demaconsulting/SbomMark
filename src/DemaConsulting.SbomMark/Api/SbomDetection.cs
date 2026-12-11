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
///     The result of one <see cref="ISbomDetector"/>: the components and dependency edges that it found, and its
///     warnings.
/// </summary>
public sealed class SbomDetection
{
    /// <summary>
    ///     Gets the components that the detector found. Each is identified by its package URL; a component that is
    ///     listed twice is added once, the first entry winning.
    /// </summary>
    public IReadOnlyList<SbomDetectedComponent> Components { get; init; } = [];

    /// <summary>
    ///     Gets the warnings of the detector, for example that its evidence was not found. Each becomes the warning
    ///     SBM3025 of the run, naming the detector.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
