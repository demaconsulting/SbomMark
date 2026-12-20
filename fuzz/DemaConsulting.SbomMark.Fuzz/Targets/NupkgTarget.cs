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
using System.Text.Json;

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for the package operations: reads, verifies, extracts and embeds the SBOMs of the input as a
///     <c>.nupkg</c>.
/// </summary>
/// <remarks>
///     <para>
///         The input is written to a scratch file <c>fuzz.1.0.0.nupkg</c> and given to every <see cref="NupkgSbom"/>
///         operation: <see cref="NupkgSbom.ReadEmbedded"/>, both <see cref="NupkgSbom.Verify(string)"/> overloads (the
///         second against a fixed SBOM), both <c>Extract</c> overloads of both formats, and <see cref="NupkgSbom.Embed"/>
///         of a fixed SBOM into a copy. The package reader, the zip archive, the payload reader (hashes, content
///         classification, nuspec) and the readers of the embedded SBOMs are all reached. Handled by design: an
///         <see cref="SbomException"/> with SBM3007 (not a readable archive), SBM1002 to SBM1004 (an invalid embedded
///         SBOM), SBM6001 (no embedded SBOM to extract), SBM3011 (an invalid namespace base of the extraction options)
///         and SBM5007 (a signed package cannot be embedded into); the returned findings SBM6001 to SBM6005, SBM3008
///         and SBM3012.
///     </para>
///     <para>
///         The extraction runs three times (decision D72): with the overload without options, with default
///         <see cref="SbomExtractOptions"/>, and with a namespace base taken from the input, the text after the last
///         NUL byte of its final <see cref="NamespaceBaseWindow"/> bytes (where the zip comment of a package is), or a
///         fixed valid base when that text is empty. The invariants: the default options give the outcome and the
///         bytes of the overload without options; a blank base does too; a base that is invalid by the documented
///         rule (checked independently by <see cref="IsValidNamespaceBase"/>) is exactly SBM3011 with no file
///         written, and a valid one is never refused with SBM3011; a valid base gives the outcome of the default
///         extraction, the same CycloneDX bytes, and an SPDX namespace under the trimmed base.
///     </para>
/// </remarks>
internal static class NupkgTarget
{
    /// <summary>
    ///     The number of final input bytes in which the namespace base of the extraction is looked for: the end of
    ///     central directory record of a zip archive and a short comment.
    /// </summary>
    internal const int NamespaceBaseWindow = 512;

    /// <summary>
    ///     The namespace base of the extraction when the input carries none.
    /// </summary>
    internal const string FixedNamespaceBase = "https://example.com/releases/1.0.0";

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

        // Extract both formats without options; every extracted file must load
        var output = scratch.Folder("out");
        var plain = Extract(() => NupkgSbom.Extract(package, output, Formats));
        ReadBack(output);

        // Default options extract as the overload without options does, to the byte
        var defaults = scratch.Folder("out-default");
        RequireSame(plain, output, Extract(() => NupkgSbom.Extract(package, defaults, Formats, new SbomExtractOptions())), defaults, "default options");

        // A namespace base from the input: blank is not set, invalid is exactly SBM3011, valid moves only the SPDX namespace
        var namespaceBase = NamespaceBaseOf(data);
        var based = scratch.Folder("out-base");
        var outcome = Extract(() => NupkgSbom.Extract(package, based, Formats, new SbomExtractOptions { NamespaceBase = namespaceBase }));
        var trimmed = namespaceBase.Trim();
        if (trimmed.Length == 0)
        {
            RequireSame(plain, output, outcome, based, "a blank namespace base");
        }
        else if (!IsValidNamespaceBase(trimmed))
        {
            if (outcome.Failure != "SBM3011")
            {
                throw new FuzzCrashException($"The extraction under the invalid namespace base {trimmed} gave {outcome}, not SBM3011.");
            }

            if (Directory.EnumerateFileSystemEntries(based).Any())
            {
                throw new FuzzCrashException("The extraction refused the namespace base with SBM3011 but wrote a file.");
            }
        }
        else if (outcome.Failure == "SBM3011")
        {
            throw new FuzzCrashException($"The extraction refused the valid namespace base {trimmed} with SBM3011.");
        }
        else
        {
            RequireBased(plain, output, outcome, based, trimmed.TrimEnd('/'));
        }

        // Embed a fixed SBOM into a copy, which rewrites the archive
        var copy = scratch.Write("copy/fuzz.1.0.0.nupkg", data);
        Handled(() => Returned(NupkgSbom.Embed(copy, TargetSupport.LoadFixed(FixedInputs.SbomJson), new SbomEmbedOptions())));
    }

    /// <summary>
    ///     Gets the namespace base of the extraction from the input: the text after the last NUL byte of its final
    ///     <see cref="NamespaceBaseWindow"/> bytes (the whole window when it has none), or
    ///     <see cref="FixedNamespaceBase"/> when that text is empty.
    /// </summary>
    /// <remarks>
    ///     The end of central directory record of a zip archive ends with the length of the archive comment, whose high
    ///     byte is NUL for a comment shorter than 256 bytes, so the base is the comment of a package; the package
    ///     seeds carry their bases there, and a mutation that appends text after the archive changes the base.
    /// </remarks>
    /// <param name="data">The bytes of the package.</param>
    /// <returns>The namespace base, as the caller of the extraction would give it.</returns>
    internal static string NamespaceBaseOf(ReadOnlySpan<byte> data)
    {
        var window = data[Math.Max(0, data.Length - NamespaceBaseWindow)..];
        var text = TargetSupport.Decode(window[(window.LastIndexOf((byte)0) + 1)..]);
        return text.Length == 0 ? FixedNamespaceBase : text;
    }

    /// <summary>
    ///     Decides, independently of SbomMark, whether a trimmed namespace base is valid by the documented rule of
    ///     <see cref="SbomExtractOptions.NamespaceBase"/>: an absolute http or https URI without a query or a fragment.
    /// </summary>
    /// <remarks>An unescaped <c>?</c> or <c>#</c> in an absolute http or https URI always starts a query or a fragment.</remarks>
    /// <param name="trimmed">The base, trimmed of surrounding white space and not empty.</param>
    /// <returns>True when the base is valid.</returns>
    internal static bool IsValidNamespaceBase(string trimmed) =>
        Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
        !trimmed.Contains('?') &&
        !trimmed.Contains('#');

    /// <summary>
    ///     Requires an extraction to give the outcome and the files of the extraction without options.
    /// </summary>
    /// <param name="expected">The outcome of the extraction without options.</param>
    /// <param name="expectedFolder">The folder of the extraction without options.</param>
    /// <param name="actual">The outcome of the extraction.</param>
    /// <param name="actualFolder">The folder of the extraction.</param>
    /// <param name="what">The options of the extraction, for the message.</param>
    /// <exception cref="FuzzCrashException">Thrown when the outcomes or the files differ.</exception>
    private static void RequireSame(ExtractOutcome expected, string expectedFolder, ExtractOutcome actual, string actualFolder, string what)
    {
        if (expected != actual)
        {
            throw new FuzzCrashException($"The extraction with {what} gave {actual}, but without options {expected}.");
        }

        foreach (var file in Directory.EnumerateFiles(expectedFolder))
        {
            var other = Path.Join(actualFolder, Path.GetFileName(file));
            if (!File.Exists(other) || !File.ReadAllBytes(file).AsSpan().SequenceEqual(File.ReadAllBytes(other)))
            {
                throw new FuzzCrashException($"The extraction with {what} wrote other bytes for {Path.GetFileName(file)}.");
            }
        }

        if (Directory.EnumerateFiles(actualFolder).Count() != Directory.EnumerateFiles(expectedFolder).Count())
        {
            throw new FuzzCrashException($"The extraction with {what} wrote other files than the extraction without options.");
        }
    }

    /// <summary>
    ///     Requires an extraction under a valid namespace base to give the outcome of the extraction without options,
    ///     the same CycloneDX file, and an SPDX file that loads and whose namespace is under the base.
    /// </summary>
    /// <param name="expected">The outcome of the extraction without options.</param>
    /// <param name="expectedFolder">The folder of the extraction without options.</param>
    /// <param name="actual">The outcome of the extraction.</param>
    /// <param name="actualFolder">The folder of the extraction.</param>
    /// <param name="namespaceBase">The namespace base, trimmed of white space and of trailing slashes.</param>
    /// <exception cref="FuzzCrashException">Thrown when an invariant fails.</exception>
    private static void RequireBased(ExtractOutcome expected, string expectedFolder, ExtractOutcome actual, string actualFolder, string namespaceBase)
    {
        if (expected != actual)
        {
            throw new FuzzCrashException($"The extraction under a namespace base gave {actual}, but without options {expected}.");
        }

        ReadBack(actualFolder);
        foreach (var file in Directory.EnumerateFiles(actualFolder))
        {
            var bytes = File.ReadAllBytes(file);
            if (file.EndsWith(".cdx.json", StringComparison.Ordinal))
            {
                if (!bytes.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Join(expectedFolder, Path.GetFileName(file)))))
                {
                    throw new FuzzCrashException("The namespace base changed the extracted CycloneDX file.");
                }

                continue;
            }

            using var json = JsonDocument.Parse(bytes);
            var documentNamespace = json.RootElement.GetProperty("documentNamespace").GetString() ?? string.Empty;
            if (!documentNamespace.StartsWith(namespaceBase + "/", StringComparison.Ordinal))
            {
                throw new FuzzCrashException($"The extracted SPDX namespace {documentNamespace} is not under the namespace base {namespaceBase}.");
            }
        }
    }

    /// <summary>
    ///     Requires every extracted file of a folder to load.
    /// </summary>
    /// <param name="folder">The folder of an extraction.</param>
    /// <exception cref="FuzzCrashException">Thrown when an extracted file cannot be read back.</exception>
    private static void ReadBack(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            try
            {
                TargetSupport.ThrowIfInternalError(SbomDocument.Load(file).LoadDiagnostics, "Load of an extracted file");
            }
            catch (SbomException ex)
            {
                throw new FuzzCrashException($"The extracted file {Path.GetFileName(file)} could not be read back: {ex.Message}", ex);
            }
        }
    }

    /// <summary>
    ///     Runs an extraction and records its outcome.
    /// </summary>
    /// <param name="extract">The extraction.</param>
    /// <returns>The codes that it returned, or the codes of its coded refusal.</returns>
    /// <exception cref="FuzzCrashException">Thrown when the extraction reports an internal error.</exception>
    private static ExtractOutcome Extract(Func<IReadOnlyList<SbomDiagnostic>> extract)
    {
        try
        {
            return new ExtractOutcome(Codes(Returned(extract())), null);
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
            return new ExtractOutcome(null, Codes(ex.Diagnostics));
        }
    }

    /// <summary>
    ///     Joins the codes of diagnostics in their order.
    /// </summary>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The codes, separated by commas.</returns>
    private static string Codes(IEnumerable<SbomDiagnostic> diagnostics)
    {
        var codes = new StringBuilder();
        foreach (var diagnostic in diagnostics)
        {
            codes.Append(codes.Length == 0 ? string.Empty : ",").Append(diagnostic.Code);
        }

        return codes.ToString();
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
    /// <param name="operation">The operation.</param>
    /// <exception cref="FuzzCrashException">Thrown when the refusal reports an internal error.</exception>
    private static void Handled(Action operation)
    {
        try
        {
            operation();
        }
        catch (SbomException ex)
        {
            TargetSupport.ThrowIfDefect(ex);
        }
    }

    /// <summary>
    ///     The outcome of an extraction.
    /// </summary>
    /// <param name="Completed">The codes of the returned diagnostics, or null when the extraction was refused.</param>
    /// <param name="Failure">The codes of the refusal, or null when the extraction completed.</param>
    private sealed record ExtractOutcome(string? Completed, string? Failure);
}
