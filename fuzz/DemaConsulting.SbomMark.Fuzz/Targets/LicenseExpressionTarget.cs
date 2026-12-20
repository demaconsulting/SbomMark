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

using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for SPDX license expressions: parses the input and, when it parses, renders it and parses the
///     rendering again.
/// </summary>
/// <remarks>
///     The license expression parser is reached from every license that SbomMark reads: CycloneDX expressions, SPDX
///     license fields, nuspec expressions, decorations, policies and reviewed conclusions. <c>TryParse</c> must never
///     throw; a text that is not an expression is refused with <c>false</c> by design. The rendering of a parsed
///     expression is what the writers emit, so it must parse again to the same rendering.
/// </remarks>
internal static class LicenseExpressionTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the expression, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">Thrown when the rendering of a parsed expression does not parse to itself.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        if (!LicenseExpression.TryParse(TargetSupport.Decode(data), out var expression, out _) || expression == null)
        {
            return;
        }

        // The rendering is what the writers emit; it must parse again to the same rendering
        var rendered = expression.ToString();
        _ = expression.GetLicenseRefs().Count();
        if (!LicenseExpression.TryParse(rendered, out var again, out var error) || again == null)
        {
            throw new FuzzCrashException($"The rendering '{rendered}' of a parsed expression does not parse: {error}");
        }

        if (!string.Equals(again.ToString(), rendered, StringComparison.Ordinal))
        {
            throw new FuzzCrashException($"The rendering '{rendered}' parses to the different rendering '{again}'");
        }
    }
}
