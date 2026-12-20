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
///     Fuzz target for package URLs: parses the input and, when it parses, renders it, computes its identity key, and
///     parses the rendering again.
/// </summary>
/// <remarks>
///     The purl parser canonicalizes every package URL that SbomMark reads from an SBOM, so the identity of a
///     component depends on it. <c>TryParse</c> must never throw; a text that is not a purl is refused with
///     <c>false</c> by design. The canonical rendering is what the writers emit, so it must parse again to the same
///     rendering and the same key.
/// </remarks>
internal static class PackageUrlTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the purl, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">Thrown when the canonical rendering does not parse to itself.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        if (!PackageUrl.TryParse(TargetSupport.Decode(data), out var purl) || purl == null)
        {
            return;
        }

        // The canonical rendering is what the writers emit; it must parse again to the same rendering and key
        var rendered = purl.ToString();
        var key = purl.Key;
        if (!PackageUrl.TryParse(rendered, out var again) || again == null)
        {
            throw new FuzzCrashException($"The canonical rendering '{rendered}' of a parsed purl does not parse");
        }

        if (!string.Equals(again.ToString(), rendered, StringComparison.Ordinal) ||
            !string.Equals(again.Key, key, StringComparison.Ordinal))
        {
            throw new FuzzCrashException($"The canonical rendering '{rendered}' parses to the different purl '{again}' (key '{again.Key}', expected '{key}')");
        }
    }
}
