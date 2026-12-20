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
///     Reports that a fuzz input exposed a defect in SbomMark even though the code under test did not let an
///     undocumented exception escape.
/// </summary>
/// <remarks>
///     The safety nets of the public API turn an unexpected failure into an <see cref="SbomException"/> with the
///     internal error SBM9001, which looks like an ordinary coded failure to a caller. That containment is right for a
///     user and wrong for the fuzzer, which must treat every contained surprise as a bug, so the targets turn it back
///     into this exception. A target also raises it when an invariant fails, for example when a document that
///     SbomMark wrote cannot be read back.
/// </remarks>
public sealed class FuzzCrashException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="FuzzCrashException"/> class.
    /// </summary>
    /// <param name="message">The description of the defect.</param>
    public FuzzCrashException(string message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="FuzzCrashException"/> class with the exception that SbomMark
    ///     contained.
    /// </summary>
    /// <param name="message">The description of the defect.</param>
    /// <param name="innerException">The contained exception, whose stack trace locates the defect.</param>
    public FuzzCrashException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
