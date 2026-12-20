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
///     Fuzz target for the package operations: reads, verifies, extracts and embeds the SBOMs of the input as a
///     <c>.nupkg</c>.
/// </summary>
/// <remarks>
///     The input is written to a scratch file <c>fuzz.1.0.0.nupkg</c> and given to every <see cref="NupkgSbom"/>
///     operation: <see cref="NupkgSbom.ReadEmbedded"/>, both <see cref="NupkgSbom.Verify(string)"/> overloads (the
///     second against a fixed SBOM), <see cref="NupkgSbom.Extract"/> of both formats, and <see cref="NupkgSbom.Embed"/>
///     of a fixed SBOM into a copy. The package reader, the zip archive, the payload reader (hashes, content
///     classification, nuspec) and the readers of the embedded SBOMs are all reached. Handled by design: an
///     <see cref="SbomException"/> with SBM3007 (not a readable archive), SBM1002 to SBM1004 (an invalid embedded
///     SBOM), SBM6001 (no embedded SBOM to extract) and SBM5007 (a signed package cannot be embedded into); the
///     returned findings SBM6001 to SBM6005, SBM3008 and SBM3012.
/// </remarks>
internal static class NupkgTarget
{
    /// <summary>
    ///     The formats that are extracted and embedded.
    /// </summary>
    private static readonly SbomFormat[] Formats = [SbomFormat.CycloneDx, SbomFormat.Spdx];

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the package.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        using var scratch = new FuzzScratch();
        var package = scratch.Write("fuzz.1.0.0.nupkg", data);

        // Read the embedded SBOM; a document that loads must be usable like any other
        try
        {
            if (NupkgSbom.ReadEmbedded(package) is { } embedded)
            {
                TargetSupport.Exercise(embedded);
            }
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
        }

        // Verify against the embedded SBOMs and against a fixed one
        Handled(() => Returned(NupkgSbom.Verify(package)));
        Handled(() => Returned(NupkgSbom.Verify(package, TargetSupport.LoadFixed(FixedInputs.SbomJson))));

        // Extract both formats; every extracted file must load
        var output = scratch.Folder("out");
        if (Handled(() => Returned(NupkgSbom.Extract(package, output, Formats))) != null)
        {
            foreach (var file in Directory.EnumerateFiles(output))
            {
                try
                {
                    SbomDocument.Load(file);
                }
                catch (SbomException ex)
                {
                    throw new FuzzCrashException($"The extracted file {Path.GetFileName(file)} could not be read back: {ex.Message}", ex);
                }
            }
        }

        // Embed a fixed SBOM into a copy, which rewrites the archive
        var copy = scratch.Write("copy/fuzz.1.0.0.nupkg", data);
        Handled(() => Returned(NupkgSbom.Embed(copy, TargetSupport.LoadFixed(FixedInputs.SbomJson), new SbomEmbedOptions())));
    }

    /// <summary>
    ///     Checks the diagnostics that an operation returned, and returns them.
    /// </summary>
    /// <param name="diagnostics">The returned diagnostics.</param>
    /// <returns>The same diagnostics.</returns>
    /// <exception cref="FuzzCrashException">Thrown when a diagnostic reports an internal error.</exception>
    private static IReadOnlyList<SbomDiagnostic> Returned(IReadOnlyList<SbomDiagnostic> diagnostics)
    {
        TargetSupport.ThrowIfInternalError(diagnostics, "A package operation");
        return diagnostics;
    }

    /// <summary>
    ///     Runs an operation and accepts a coded refusal as its handled outcome.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="operation">The operation.</param>
    /// <returns>The result, or the default when the operation refused the input.</returns>
    /// <exception cref="FuzzCrashException">Thrown when the refusal reports an internal error.</exception>
    private static T? Handled<T>(Func<T> operation)
        where T : class
    {
        try
        {
            return operation();
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
            return null;
        }
    }
}
