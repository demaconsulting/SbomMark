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
///     The signature of a fuzz target: one function that feeds one input to one real SbomMark code path.
/// </summary>
/// <remarks>
///     A target returns normally when the input was handled, including when SbomMark refused the input with a coded
///     diagnostic by design. It throws when the input exposed a defect: any exception that SbomMark does not document
///     for the input, any <see cref="SbomException"/> that carries the internal error SBM9001, and any
///     <see cref="FuzzCrashException"/>. A target is stateless between calls (it may cache immutable fixed inputs) so
///     that an input reproduces the same result in the replay mode, in the libFuzzer mode, and in the replay tests.
/// </remarks>
/// <param name="data">The raw bytes of the input. Valid only for the duration of the call.</param>
internal delegate void FuzzTargetAction(ReadOnlySpan<byte> data);
