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

using System.Text;

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Helpers shared by the fuzz targets: the defect checks, the decoding of the input, and the exercise of a loaded
///     document.
/// </summary>
internal static class TargetSupport
{
    /// <summary>
    ///     The code of the internal error, which the safety nets of the public API report for an unexpected failure.
    /// </summary>
    internal const string InternalErrorCode = "SBM9001";

    /// <summary>
    ///     The conformance profiles that the exercise of a document checks: every profile that SbomMark knows.
    /// </summary>
    private static readonly string[] AllProfiles = ["ntia-2021", "cisa-2025", "bsi-tr-03183-2"];

    /// <summary>
    ///     The formats that the exercise of a document writes.
    /// </summary>
    private static readonly SbomFormat[] AllFormats = [SbomFormat.CycloneDx, SbomFormat.Spdx];

    /// <summary>
    ///     Decodes fuzz bytes as UTF-8 text, replacing invalid sequences, so every input is some text.
    /// </summary>
    /// <param name="data">The bytes to decode.</param>
    /// <returns>The decoded text.</returns>
    internal static string Decode(ReadOnlySpan<byte> data) => Encoding.UTF8.GetString(data);

    /// <summary>
    ///     Tells whether an exception is resource exhaustion, which ends a replay instead of being reported per input:
    ///     continuing under memory or stack pressure would hide it.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>True for <see cref="OutOfMemoryException"/> and <see cref="InsufficientExecutionStackException"/>.</returns>
    internal static bool IsResourceFatal(Exception exception) =>
        exception is OutOfMemoryException or InsufficientExecutionStackException;

    /// <summary>
    ///     Accepts a coded refusal of SbomMark as the handled outcome of an input, and reports a contained surprise.
    /// </summary>
    /// <remarks>
    ///     An <see cref="SbomException"/> with coded diagnostics is the documented failure of every public operation
    ///     for an input it cannot use. Only the internal error SBM9001, which the safety nets raise for an exception
    ///     that SbomMark did not expect, and an exception without diagnostics, which SbomMark never raises, are
    ///     defects.
    /// </remarks>
    /// <param name="exception">The exception that the code under test threw.</param>
    /// <exception cref="FuzzCrashException">Thrown when the exception reports an internal error or carries no diagnostic.</exception>
    internal static void ThrowIfDefect(SbomException exception)
    {
        if (exception.Diagnostics.Count == 0 ||
            exception.Diagnostics.Any(d => string.Equals(d.Code, InternalErrorCode, StringComparison.Ordinal)))
        {
            throw new FuzzCrashException("SbomMark contained an unexpected failure: " + exception.Message, exception);
        }
    }

    /// <summary>
    ///     Reports a returned list of diagnostics that contains the internal error.
    /// </summary>
    /// <param name="diagnostics">The returned diagnostics.</param>
    /// <param name="operation">The name of the operation, for the message.</param>
    /// <exception cref="FuzzCrashException">Thrown when a diagnostic reports an internal error.</exception>
    internal static void ThrowIfInternalError(IEnumerable<SbomDiagnostic> diagnostics, string operation)
    {
        var internalError = diagnostics.FirstOrDefault(d => string.Equals(d.Code, InternalErrorCode, StringComparison.Ordinal));
        if (internalError != null)
        {
            throw new FuzzCrashException(operation + " returned an internal error: " + internalError);
        }
    }

    /// <summary>
    ///     Loads a fixed SBOM of the harness through the public load path.
    /// </summary>
    /// <remarks>
    ///     The fixed inputs are constants of the harness, so they are loaded by the same path as every user input: a
    ///     fixed input that SbomMark refuses fails the replay tests at once instead of silently fuzzing less.
    /// </remarks>
    /// <param name="json">The SBOM text.</param>
    /// <returns>The loaded document.</returns>
    internal static SbomDocument LoadFixed(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json), false);
        return SbomDocument.Load(stream);
    }

    /// <summary>
    ///     Runs every operation of the public API that reads a document: the writers of both formats, a read back of
    ///     each output, the dependency report, the third-party notices, and the check against every profile.
    /// </summary>
    /// <remarks>
    ///     Every document that SbomMark loaded or generated must be writable in both formats, and every document that
    ///     SbomMark wrote must load again: a failure of either is a defect, never a property of the input.
    /// </remarks>
    /// <param name="document">The document, loaded or generated from a fuzz input.</param>
    /// <exception cref="FuzzCrashException">Thrown when an output cannot be read back or an operation reports an internal error.</exception>
    internal static void Exercise(SbomDocument document)
    {
        ThrowIfInternalError(document.LoadDiagnostics, "Load");

        // Write both formats and read each output back
        foreach (var format in AllFormats)
        {
            using var buffer = new MemoryStream();
            ThrowIfInternalError(document.Save(buffer, format), "Save");
            buffer.Position = 0;
            try
            {
                ThrowIfInternalError(SbomDocument.Load(buffer).LoadDiagnostics, "Load of the saved output");
            }
            catch (SbomException ex)
            {
                throw new FuzzCrashException($"The {format} output that SbomMark wrote could not be read back: {ex.Message}", ex);
            }
        }

        // The Markdown outputs and the conformance check read every component, license and relationship
        document.WriteDependencyReport(
            TextWriter.Null,
            new SbomReportOptions { Dependencies = SbomReportDependencies.All, IncludeBuildDependencies = true, IncludePurl = true });
        document.WriteThirdPartyNotices(TextWriter.Null, new SbomNoticesOptions());
        ThrowIfInternalError(document.Check(new SbomCheckOptions { Profiles = AllProfiles, IncludeExcluded = true }), "Check");
    }

    /// <summary>
    ///     Runs a generation and, when it produces a document, every operation that reads the document.
    /// </summary>
    /// <remarks>
    ///     The options of a target are fixed and valid, so an <see cref="ArgumentException"/>, which
    ///     <see cref="SbomGenerator.Generate"/> documents for invalid options only, is a defect like any other
    ///     exception that is not an <see cref="SbomException"/>.
    /// </remarks>
    /// <param name="options">The generation options.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Generate(SbomGenerationOptions options)
    {
        SbomGenerationResult result;
        try
        {
            result = SbomGenerator.Generate(options);
        }
        catch (SbomException ex)
        {
            ThrowIfDefect(ex);
            return;
        }

        ThrowIfInternalError(result.Diagnostics, "Generate");
        Exercise(result.Document);
    }
}
