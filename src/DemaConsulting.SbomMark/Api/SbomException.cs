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
///     The exception thrown when an SbomMark operation cannot produce a result.
/// </summary>
/// <remarks>
///     The exception carries the coded findings that explain the failure (at least one, with error severity), so
///     callers report the same codes whether an operation fails or returns diagnostics. The message is the formatted
///     first diagnostic only, so read <see cref="Diagnostics"/> to see every error (for example a generation with
///     no package and no assets file reports both SBM3001 and SBM3007); they are ordered by code.
/// </remarks>
/// <example>
///     Catch the failure of an operation and report its codes.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// try
/// {
///     var document = SbomDocument.Load("missing.json");
/// }
/// catch (SbomException ex)
/// {
///     foreach (var diagnostic in ex.Diagnostics)
///     {
///         Console.Error.WriteLine(diagnostic); // for example SBM1001 for a file that does not exist
///     }
/// }
/// </code>
/// </example>
public sealed class SbomException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomException"/> class without diagnostics.
    /// </summary>
    /// <remarks>
    ///     Provided for the standard exception pattern; SbomMark itself always supplies diagnostics.
    /// </remarks>
    public SbomException()
        : this("An SbomMark operation failed.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomException"/> class with a message and no diagnostics.
    /// </summary>
    /// <param name="message">The message.</param>
    public SbomException(string message)
        : base(message)
    {
        Diagnostics = [];
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomException"/> class with a message, an inner exception and
    ///     no diagnostics.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public SbomException(string message, Exception innerException)
        : base(message, innerException)
    {
        Diagnostics = [];
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomException"/> class with diagnostics.
    /// </summary>
    /// <param name="diagnostics">The diagnostics; must contain at least one.</param>
    /// <param name="innerException">The exception that caused this one, or null.</param>
    internal SbomException(IReadOnlyList<SbomDiagnostic> diagnostics, Exception? innerException)
        : base(diagnostics.Count > 0 ? diagnostics[0].ToString() : "An SbomMark operation failed.", innerException)
    {
        Diagnostics = diagnostics;
    }

    /// <summary>
    ///     Gets the diagnostics that explain the failure; empty only when a caller created the exception.
    /// </summary>
    public IReadOnlyList<SbomDiagnostic> Diagnostics { get; }
}
