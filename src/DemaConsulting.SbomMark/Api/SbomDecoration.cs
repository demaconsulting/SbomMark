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


using DemaConsulting.SbomMark.Decoration;

namespace DemaConsulting.SbomMark;

/// <summary>
///     A parsed and validated decoration file: the data that cannot be derived from the build inputs, such as bundled
///     third-party tools, corrected suppliers and licenses, and extra relationships.
/// </summary>
/// <remarks>
///     <para>
///         The file is YAML 1.2 (JSON is accepted) under a strict profile: every scalar is a string,
///         and duplicate keys, anchors and aliases, tags, merge keys, complex keys and several documents are rejected.
///         It declares <c>schema: sbommark-decoration/1</c>. Variables written as <c>${name}</c> are substituted
///         inside the parsed scalar values only, so a variable can never change the structure of the file.
///     </para>
///     <para>
///         A decoration is applied with <see cref="SbomDocument.Apply(SbomDecoration)"/>, or passed to the generator
///         in <see cref="SbomGenerationOptions.Decoration"/>. Instances are immutable and
///         thread-safe; the same decoration can be applied to several documents.
///     </para>
/// </remarks>
/// <example>
///     Load a decoration with a variable value and apply it to a loaded document.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var decoration = SbomDecoration.Load(
///     "sbommark.decoration.yaml",
///     new Dictionary&lt;string, string&gt; { ["version"] = "1.2.3" });
///
/// var document = SbomDocument.Load("bom.cdx.json");
/// var warnings = document.Apply(decoration); // SBM4007 and SBM4008 are warnings
/// document.Save("bom.decorated.cdx.json", SbomFormat.CycloneDx);
/// </code>
/// </example>
public sealed class SbomDecoration
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomDecoration"/> class.
    /// </summary>
    /// <param name="data">The validated content.</param>
    /// <param name="sourceName">The file name or other name of the source, for diagnostics.</param>
    internal SbomDecoration(DecorationData data, string sourceName)
    {
        Data = data;
        SourceName = sourceName;
    }

    /// <summary>
    ///     Gets the schema version that the file declared (currently always 1).
    /// </summary>
    public int SchemaVersion => Data.SchemaVersion;

    /// <summary>
    ///     Gets the validated content, for the decoration engine.
    /// </summary>
    internal DecorationData Data { get; }

    /// <summary>
    ///     Gets the name of the source, for diagnostics.
    /// </summary>
    internal string SourceName { get; }

    /// <summary>
    ///     Loads a decoration file.
    /// </summary>
    /// <param name="path">The path of the decoration file.</param>
    /// <returns>The decoration.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4001 when the file does not exist or is not valid YAML, SBM4002 for an unsupported schema
    ///     version, SBM4003 for an unknown key or a forbidden YAML construct, SBM4004 for an undefined variable, SBM4005
    ///     for an unknown reference, SBM4006 for a duplicate, and SBM4009 for an invalid value (all with the file, line
    ///     and column where known).
    /// </exception>
    public static SbomDecoration Load(string path) => Load(path, null);

    /// <summary>
    ///     Loads a decoration file with values for its variables.
    /// </summary>
    /// <param name="path">The path of the decoration file.</param>
    /// <param name="variables">
    ///     The values of the <c>${name}</c> variables, which take precedence over the defaults in the file's own
    ///     <c>variables</c> section; or null.
    /// </param>
    /// <returns>The decoration.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="SbomException">Thrown as for <see cref="Load(string)"/>.</exception>
    public static SbomDecoration Load(string path, IReadOnlyDictionary<string, string>? variables)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!File.Exists(path))
        {
            throw DiagnosticCatalog.Exception("SBM4001", "the file was not found", path, null);
        }

        return Parse(File.ReadAllText(path), path, variables);
    }

    /// <summary>
    ///     Parses decoration text.
    /// </summary>
    /// <param name="content">The YAML or JSON text.</param>
    /// <param name="sourceName">The name of the source for diagnostics, for example the file name.</param>
    /// <param name="variables">
    ///     The values of the <c>${name}</c> variables, which take precedence over the defaults in the file's own
    ///     <c>variables</c> section; or null.
    /// </param>
    /// <returns>The decoration.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="content"/> or <paramref name="sourceName"/> is null.
    /// </exception>
    /// <exception cref="SbomException">Thrown as for <see cref="Load(string)"/>, except that SBM4001 reports invalid YAML only.</exception>
    public static SbomDecoration Parse(string content, string sourceName, IReadOnlyDictionary<string, string>? variables)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(sourceName);
        try
        {
            return new SbomDecoration(DecorationFileReader.Read(content, sourceName, variables), sourceName);
        }
        catch (Exception ex) when (ex is not SbomException)
        {
            throw DiagnosticCatalog.Exception("SBM9001", ex.Message, sourceName, ex);
        }
    }
}
