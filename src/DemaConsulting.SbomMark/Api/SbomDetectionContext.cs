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
///     What a detector is told about the run: the options of the generation and the identity of the package that is
///     described.
/// </summary>
/// <remarks>
///     The members are <c>init</c>-only, so that a detector can be tested with a context that the test builds.
/// </remarks>
public sealed class SbomDetectionContext
{
    /// <summary>
    ///     Gets the options of the generation run, which name the package, the bound assets files and the package
    ///     folders.
    /// </summary>
    public SbomGenerationOptions Options { get; init; } = new();

    /// <summary>
    ///     Gets the name of the package that is described (the id of its nuspec).
    /// </summary>
    public string SubjectName { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the normalized version of the package that is described.
    /// </summary>
    public string SubjectVersion { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the canonical package URL of the package that is described.
    /// </summary>
    public string SubjectPurl { get; init; } = string.Empty;
}
