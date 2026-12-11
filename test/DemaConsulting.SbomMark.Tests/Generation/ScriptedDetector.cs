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

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     A detector plugin whose result and name the test chooses, and which records the contexts that it was given.
/// </summary>
/// <param name="name">The name of the detector.</param>
/// <param name="detect">The function that produces the result, or null for an empty detection.</param>
public sealed class ScriptedDetector(string name, Func<SbomDetectionContext, SbomDetection>? detect = null) : ISbomDetector
{
    /// <summary>
    ///     Gets the contexts that the detector was called with.
    /// </summary>
    public List<SbomDetectionContext> Contexts { get; } = [];

    /// <inheritdoc />
    public string Name => name;

    /// <inheritdoc />
    public SbomDetection Detect(SbomDetectionContext context)
    {
        Contexts.Add(context);
        return detect?.Invoke(context) ?? new SbomDetection();
    }

    /// <summary>
    ///     Creates a detector that returns fixed components.
    /// </summary>
    /// <param name="name">The name of the detector.</param>
    /// <param name="components">The components.</param>
    /// <returns>The detector.</returns>
    public static ScriptedDetector Returning(string name, params SbomDetectedComponent[] components) =>
        new(name, _ => new SbomDetection { Components = components });
}
