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

using System.Reflection;

namespace DemaConsulting.SbomMark;

/// <summary>
///     The public source of the informational version of the core library. The MSBuild task and the command-line tool
///     report it, and the generation engines record it as the tool version of the creation information of an SBOM.
/// </summary>
/// <remarks>
///     It gives the package, the analyzers and the callers one stable public member to build against.
/// </remarks>
public static class SbomMarkLibrary
{
    /// <summary>
    ///     Gets the informational version of the SbomMark core library.
    /// </summary>
    /// <value>
    ///     The <see cref="AssemblyInformationalVersionAttribute"/> of the core library assembly, or the
    ///     assembly version when the attribute is absent.
    /// </value>
    public static string Version { get; } = ReadVersion();

    /// <summary>
    ///     Reads the version of the core library assembly.
    /// </summary>
    /// <returns>The informational version, or the assembly version when it is absent.</returns>
    private static string ReadVersion()
    {
        var assembly = typeof(SbomMarkLibrary).Assembly;
        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
               ?? assembly.GetName().Version?.ToString()
               ?? "0.0.0";
    }
}
