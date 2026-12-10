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
///     The <c>verify</c> command: checks that the SBOMs of a package still describe its payload.
/// </summary>
/// <remarks>
///     A thin caller of <see cref="NupkgSbom.Verify(string)"/>: it prints one line per finding and exits with 1 when
///     there is an error finding, which every discrepancy is. With <c>--sbom</c> the payload is checked against that
///     SBOM file instead of the embedded SBOMs. Stateless and thread-safe.
/// </remarks>
internal static class VerifyCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    internal const string Name = "verify";

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context that holds the options and receives the output.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the package is not given exactly once.</exception>
    public static void Run(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count != 1)
        {
            throw new ArgumentException("verify requires one input: a .nupkg package");
        }

        var package = context.Arguments[0];
        var sbomFile = context.GetOption("--sbom");
        IReadOnlyList<SbomDiagnostic> findings;
        try
        {
            findings = sbomFile == null
                ? NupkgSbom.Verify(package)
                : NupkgSbom.Verify(package, SbomDocument.Load(sbomFile));
        }
        catch (SbomException ex)
        {
            context.WriteFailure(ex);
            return;
        }

        // The findings are diagnostics: errors go to standard error, as for every command
        foreach (var finding in findings)
        {
            context.WriteDiagnostic(finding);
        }

        if (!findings.Any(f => f.Severity == SbomSeverity.Error))
        {
            context.WriteLine($"{Path.GetFileName(package)} matches {(sbomFile == null ? "its embedded SBOM" : Path.GetFileName(sbomFile))}.");
        }
    }
}
