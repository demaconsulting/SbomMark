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

using DemaConsulting.SbomMark.Tool.Cli;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The <c>extract</c> command: writes the SBOMs of a final package as standalone files with the package hash.
/// </summary>
/// <remarks>
///     A thin caller of
///     <see cref="NupkgSbom.Extract(string, string, IReadOnlyList{SbomFormat}, SbomExtractOptions)"/>: it names the
///     files after the package, as the <c>generate</c> command does, and reports the files that were written. The
///     package is only read, so the command works on a signed package. <c>--namespace-base</c> sets the namespace base of
///     the SPDX file (<see cref="SbomExtractOptions.NamespaceBase"/>), with the name and the rule of
///     <c>generate --namespace-base</c>; without it the SPDX file keeps the base of the embedded document. Stateless and
///     thread-safe.
/// </remarks>
internal static class ExtractCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    internal const string Name = "extract";

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context that holds the options and receives the output.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the package is not given exactly once, <c>--output</c> is missing or <c>--format</c> is invalid.
    /// </exception>
    public static void Run(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count != 1)
        {
            throw new ArgumentException("extract requires one input: a .nupkg package");
        }

        var package = context.Arguments[0];
        var output = context.GetOption("--output") ?? throw new ArgumentException("extract requires --output <folder>");
        var formats = GenerateCommand.ParseFormats(context.GetOption("--format"));
        var namespaceBase = context.GetOption("--namespace-base");
        IReadOnlyList<SbomDiagnostic> diagnostics;
        try
        {
            // An invalid namespace base fails here with SBM3011, before the package is read
            diagnostics = NupkgSbom.Extract(package, output, formats, new SbomExtractOptions { NamespaceBase = namespaceBase });
        }
        catch (SbomException ex)
        {
            context.WriteFailure(ex);
            return;
        }

        foreach (var diagnostic in diagnostics)
        {
            context.WriteDiagnostic(diagnostic);
        }

        var baseName = Path.GetFileNameWithoutExtension(package);
        foreach (var format in formats)
        {
            context.WriteLine($"Wrote {Path.Join(output, baseName + (format == SbomFormat.CycloneDx ? ".cdx.json" : ".spdx.json"))}");
        }
    }
}
