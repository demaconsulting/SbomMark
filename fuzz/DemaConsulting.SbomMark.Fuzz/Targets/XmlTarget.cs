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

using System.Xml;
using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for the XML files of NuGet: reads the input as a nuspec and as a <c>packages.config</c> file.
/// </summary>
/// <remarks>
///     The nuspec reader reads the nuspec of every package and of every restored dependency (with DTD processing
///     prohibited and a bounded read); handled by design: an <see cref="XmlException"/>, which every caller treats as
///     a missing or malformed nuspec. The <c>packages.config</c> reader reads the file of a classic project and
///     reports a file that it cannot use as a diagnostic with a null result; it must not throw.
/// </remarks>
internal static class XmlTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the XML file.</param>
    /// <exception cref="FuzzCrashException">Thrown when the reader reported an internal error.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        // The nuspec, from memory as the readers of a package and of a package folder open it
        try
        {
            using var stream = new MemoryStream(data.ToArray(), false);
            var nuspec = NuspecInfo.Parse(stream);
            _ = nuspec.Dependencies.Count(dependency => dependency.FlowsToConsumer);
            _ = NuspecInfo.NormalizeAuthors(nuspec.Authors);
        }
        catch (XmlException)
        {
            // A malformed nuspec is refused by design
        }

        // The packages.config file, from a file as the detector reads it
        using var scratch = new FuzzScratch();
        var diagnostics = new DiagnosticList();
        _ = PackagesConfigFile.Read(scratch.Write("packages.config", data), diagnostics);
        TargetSupport.ThrowIfInternalError(diagnostics.ToList(), "PackagesConfigFile.Read");
    }
}
