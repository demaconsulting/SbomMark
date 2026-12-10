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

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Reads one serialization of an SBOM format family into the neutral model.
/// </summary>
/// <remarks>
///     A reader adapter is the extension point for reading a new serialization (decision D29): a new serialization is
///     one adapter over the same neutral model plus one entry in <see cref="FormatRegistry"/>. Implementations are
///     stateless and thread-safe.
/// </remarks>
internal interface IFormatReader
{
    /// <summary>
    ///     Gets the format family that the reader reads.
    /// </summary>
    FormatFamily Family { get; }

    /// <summary>
    ///     Gets the format versions that the reader accepts, as the documents declare them (for example <c>1.5</c>).
    /// </summary>
    IReadOnlyList<string> Versions { get; }

    /// <summary>
    ///     Reads a detected document of one of the accepted versions.
    /// </summary>
    /// <param name="detected">The detected format and the JSON text. Must not be null.</param>
    /// <param name="diagnostics">The list that receives the load diagnostics. Must not be null.</param>
    /// <returns>The loaded model (not yet canonicalized).</returns>
    /// <exception cref="System.Text.Json.JsonException">Thrown when the content does not match the format.</exception>
    SbomModel Read(DetectedFormat detected, DiagnosticList diagnostics);
}

/// <summary>
///     Writes the neutral model as one serialization of an SBOM format.
/// </summary>
/// <remarks>
///     A writer adapter is the extension point for writing a new serialization (decision D29); a caller selects it by
///     the public <see cref="SbomFormat"/> value. Implementations are stateless and thread-safe.
/// </remarks>
internal interface IFormatWriter
{
    /// <summary>
    ///     Gets the public format value that selects the writer.
    /// </summary>
    SbomFormat Format { get; }

    /// <summary>
    ///     Gets the format family and version that the writer writes.
    /// </summary>
    FormatId Output { get; }

    /// <summary>
    ///     Writes a canonical model.
    /// </summary>
    /// <param name="model">The canonical model. Must not be null.</param>
    /// <param name="identity">The identity to write. Must not be null.</param>
    /// <param name="diagnostics">The list that receives one warning per kind of dropped data. Must not be null.</param>
    /// <returns>The JSON text (normalize it with <see cref="JsonOutput"/>).</returns>
    string Write(SbomModel model, SbomIdentity identity, DiagnosticList diagnostics);
}

/// <summary>
///     The registry of the format adapters: which reader reads a detected format, and which writer writes a public
///     format value.
/// </summary>
/// <remarks>
///     <para>
///         The registry is the single place that lists the supported serializations: CycloneDX JSON (reading 1.4 to
///         1.7, writing 1.6) and SPDX JSON (reading 2.2 and 2.3, writing 2.3). The format detector asks it whether a
///         detected version is supported, and the document API dispatches loads and saves through it, so adding a
///         serialization (for example CycloneDX XML or SPDX 3.0.1 JSON-LD) adds one adapter and one entry here
///         without changing the callers (decision D29).
///     </para>
///     <para>
///         The adapter lists are fixed when the type is initialized and never change; the registry is thread-safe.
///     </para>
/// </remarks>
internal static class FormatRegistry
{
    /// <summary>
    ///     The reader adapters.
    /// </summary>
    private static readonly IFormatReader[] Readers = [CycloneDxJsonFormat.Instance, SpdxJsonFormat.Instance];

    /// <summary>
    ///     The writer adapters.
    /// </summary>
    private static readonly IFormatWriter[] Writers = [CycloneDxJsonFormat.Instance, SpdxJsonFormat.Instance];

    /// <summary>
    ///     Finds the reader of a detected format.
    /// </summary>
    /// <param name="format">The detected family and version. Must not be null.</param>
    /// <returns>The reader that accepts the family and version, or null when the format is not supported.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="format"/> is null.</exception>
    public static IFormatReader? FindReader(FormatId format)
    {
        ArgumentNullException.ThrowIfNull(format);
        return Array.Find(Readers, r => r.Family == format.Family && r.Versions.Contains(format.Version, StringComparer.Ordinal));
    }

    /// <summary>
    ///     Gets the writer of a public format value.
    /// </summary>
    /// <param name="format">The format to write.</param>
    /// <returns>The writer.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="format"/> is not a defined value.</exception>
    public static IFormatWriter GetWriter(SbomFormat format) =>
        Array.Find(Writers, w => w.Format == format) ??
        throw new ArgumentOutOfRangeException(nameof(format), format, "The format is not a defined SbomFormat value.");
}

/// <summary>
///     The adapter of CycloneDX JSON: reads CycloneDX 1.4 to 1.7 with <see cref="CycloneDxReader"/> and writes
///     CycloneDX 1.6 with <see cref="CycloneDxWriter"/>.
/// </summary>
/// <remarks>
///     Stateless and thread-safe; use <see cref="Instance"/>.
/// </remarks>
internal sealed class CycloneDxJsonFormat : IFormatReader, IFormatWriter
{
    /// <summary>
    ///     The single instance.
    /// </summary>
    public static readonly CycloneDxJsonFormat Instance = new();

    /// <summary>
    ///     The CycloneDX versions that the reader accepts.
    /// </summary>
    private static readonly string[] ReadVersions = ["1.4", "1.5", "1.6", "1.7"];

    /// <summary>
    ///     Initializes a new instance of the <see cref="CycloneDxJsonFormat"/> class.
    /// </summary>
    private CycloneDxJsonFormat()
    {
    }

    /// <inheritdoc/>
    public FormatFamily Family => FormatFamily.CycloneDx;

    /// <inheritdoc/>
    public IReadOnlyList<string> Versions => ReadVersions;

    /// <inheritdoc/>
    public SbomFormat Format => SbomFormat.CycloneDx;

    /// <inheritdoc/>
    public FormatId Output { get; } = new(FormatFamily.CycloneDx, "1.6");

    /// <inheritdoc/>
    public SbomModel Read(DetectedFormat detected, DiagnosticList diagnostics) =>
        CycloneDxReader.Read(detected, diagnostics);

    /// <inheritdoc/>
    public string Write(SbomModel model, SbomIdentity identity, DiagnosticList diagnostics) =>
        CycloneDxWriter.Write(model, identity, diagnostics);
}

/// <summary>
///     The adapter of SPDX JSON: reads SPDX 2.2 and 2.3 with <see cref="SpdxReader"/> and writes SPDX 2.3 with
///     <see cref="SpdxWriter"/>.
/// </summary>
/// <remarks>
///     Stateless and thread-safe; use <see cref="Instance"/>.
/// </remarks>
internal sealed class SpdxJsonFormat : IFormatReader, IFormatWriter
{
    /// <summary>
    ///     The single instance.
    /// </summary>
    public static readonly SpdxJsonFormat Instance = new();

    /// <summary>
    ///     The SPDX versions that the reader accepts.
    /// </summary>
    private static readonly string[] ReadVersions = ["2.2", "2.3"];

    /// <summary>
    ///     Initializes a new instance of the <see cref="SpdxJsonFormat"/> class.
    /// </summary>
    private SpdxJsonFormat()
    {
    }

    /// <inheritdoc/>
    public FormatFamily Family => FormatFamily.Spdx;

    /// <inheritdoc/>
    public IReadOnlyList<string> Versions => ReadVersions;

    /// <inheritdoc/>
    public SbomFormat Format => SbomFormat.Spdx;

    /// <inheritdoc/>
    public FormatId Output { get; } = new(FormatFamily.Spdx, "2.3");

    /// <inheritdoc/>
    public SbomModel Read(DetectedFormat detected, DiagnosticList diagnostics) =>
        SpdxReader.Read(detected, diagnostics);

    /// <inheritdoc/>
    public string Write(SbomModel model, SbomIdentity identity, DiagnosticList diagnostics) =>
        SpdxWriter.Write(model, identity, diagnostics);
}
