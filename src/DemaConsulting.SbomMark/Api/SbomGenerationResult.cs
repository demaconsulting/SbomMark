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
///     The result of <see cref="SbomGenerator.Generate"/>: the generated document and the diagnostics of the run.
/// </summary>
/// <remarks>
///     Immutable and thread-safe. The diagnostics are warnings and information; errors are thrown as an
///     <see cref="SbomException"/> instead.
/// </remarks>
public sealed class SbomGenerationResult
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomGenerationResult"/> class.
    /// </summary>
    /// <param name="document">The generated document.</param>
    /// <param name="diagnostics">The diagnostics of the run.</param>
    internal SbomGenerationResult(SbomDocument document, IReadOnlyList<SbomDiagnostic> diagnostics)
    {
        Document = document;
        Diagnostics = diagnostics;
    }

    /// <summary>
    ///     Gets the generated document.
    /// </summary>
    public SbomDocument Document { get; }

    /// <summary>
    ///     Gets the warnings and information diagnostics of the run, ordered by code.
    /// </summary>
    public IReadOnlyList<SbomDiagnostic> Diagnostics { get; }
}
