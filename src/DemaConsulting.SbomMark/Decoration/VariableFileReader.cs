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

using System.Globalization;
using System.Text.Json;
using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     Reads the variables of a decoration from a JSON file (decision D37): a flat object of names to strings, or a
///     VersionMark capture.
/// </summary>
/// <remarks>
///     <para>
///         A capture is the file that <c>versionmark --capture</c> writes: an object with the string <c>JobId</c> and the
///         object <c>Versions</c>, which maps a tool name to its version. When the top-level object has a member
///         <c>Versions</c> whose value is an object, the members of that object are the variables; every other member
///         (the <c>JobId</c>) is ignored. Any other top-level object is a flat map, and every member must be a string.
///         The names follow the rule of the <c>variables</c> section of a decoration: letters, digits, <c>.</c>,
///         <c>_</c> and <c>-</c>; a value must be a string. The file is read from a file of at most
///         <see cref="MaxBytes"/> and never resolves anything. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class VariableFileReader
{
    /// <summary>
    ///     The largest file that is read, in bytes.
    /// </summary>
    internal const long MaxBytes = 1024 * 1024;

    /// <summary>
    ///     The name of the member of a VersionMark capture that holds the versions.
    /// </summary>
    private const string VersionsMember = "Versions";

    /// <summary>
    ///     Reads a variable file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The variables by name.</returns>
    /// <exception cref="SbomException">Thrown with SBM4010 when the file is missing, too large, not valid JSON or not of one of the two shapes.</exception>
    public static IReadOnlyDictionary<string, string> Read(string path)
    {
        string text;
        try
        {
            if (!File.Exists(path))
            {
                throw DiagnosticCatalog.Exception(DiagnosticCatalog.InvalidVariableFile, "the file was not found", path, null);
            }

            // Read at most one byte more than the limit, so that a file that grows after it was opened cannot exhaust
            // memory, and decode only what was read
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var bytes = ReadBounded(stream, MaxBytes + 1);
            if (bytes.Length > MaxBytes)
            {
                throw DiagnosticCatalog.Exception(
                    DiagnosticCatalog.InvalidVariableFile,
                    "the file is larger than " + (MaxBytes / 1024).ToString(CultureInfo.InvariantCulture) + " KiB",
                    path,
                    null);
            }

            text = Utf8Text.Decode(bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InvalidVariableFile, ex.Message, path, ex);
        }
        return Parse(text, path);
    }

    /// <summary>
    ///     Reads at most a number of bytes from a stream.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="limit">The largest number of bytes to read.</param>
    /// <returns>The bytes that were read; as many as the limit when the stream holds at least that many.</returns>
    private static byte[] ReadBounded(Stream stream, long limit)
    {
        using var buffer = new MemoryStream();
        var block = new byte[8192];
        int read;
        while (buffer.Length < limit && (read = stream.Read(block, 0, (int)Math.Min(block.Length, limit - buffer.Length))) > 0)
        {
            buffer.Write(block, 0, read);
        }

        return buffer.ToArray();
    }

    /// <summary>
    ///     Parses the text of a variable file.
    /// </summary>
    /// <param name="text">The JSON text.</param>
    /// <param name="source">The name of the source, for messages.</param>
    /// <returns>The variables by name.</returns>
    /// <exception cref="SbomException">Thrown with SBM4010 when the text is not valid or not of one of the two shapes.</exception>
    internal static IReadOnlyDictionary<string, string> Parse(string text, string source)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text);
        }
        catch (JsonException ex)
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InvalidVariableFile, "not valid JSON: " + FirstLine(ex.Message), source, ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw DiagnosticCatalog.Exception(DiagnosticCatalog.InvalidVariableFile, "the top level must be an object", source, null);
            }

            var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
            try
            {
                // A member Versions that is an object makes the file a VersionMark capture
                var members = root;
                var capture = false;
                foreach (var member in root.EnumerateObject().Where(m =>
                             string.Equals(m.Name, VersionsMember, StringComparison.Ordinal) && m.Value.ValueKind == JsonValueKind.Object))
                {
                    members = member.Value;
                    capture = true;
                }

                foreach (var member in members.EnumerateObject())
                {
                    AddVariable(result, member, capture, source);
                }
            }
            catch (InvalidOperationException ex)
            {
                // Reading a name or a value fails only when its escapes hold a surrogate without its pair, which is not text
                throw DiagnosticCatalog.Exception(
                    DiagnosticCatalog.InvalidVariableFile,
                    "a name or a value is not valid text: " + FirstLine(ex.Message),
                    source,
                    ex);
            }

            return result;
        }
    }

    /// <summary>
    ///     Checks one member of the variables object and adds it as a variable.
    /// </summary>
    /// <param name="result">The variables read so far, which receive the member.</param>
    /// <param name="member">The member.</param>
    /// <param name="capture">True when the member is a version of a VersionMark capture, for the message.</param>
    /// <param name="source">The name of the source, for messages.</param>
    /// <exception cref="SbomException">Thrown with SBM4010 for an invalid name, a value that is not a string, or a repeated name.</exception>
    /// <exception cref="InvalidOperationException">Thrown by the JSON reader when the name or the value is not valid UTF-16 text.</exception>
    private static void AddVariable(SortedDictionary<string, string> result, JsonProperty member, bool capture, string source)
    {
        if (!DecorationFileReader.IsVariableName(member.Name))
        {
            throw DiagnosticCatalog.Exception(
                DiagnosticCatalog.InvalidVariableFile,
                "'" + member.Name + "' is not a valid variable name (letters, digits, '.', '_' and '-')",
                source,
                null);
        }

        if (member.Value.ValueKind != JsonValueKind.String)
        {
            throw DiagnosticCatalog.Exception(
                DiagnosticCatalog.InvalidVariableFile,
                "the value of '" + member.Name + "' must be a string" + (capture ? " (a version)" : string.Empty),
                source,
                null);
        }

        if (result.ContainsKey(member.Name))
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InvalidVariableFile, "'" + member.Name + "' appears twice", source, null);
        }

        result[member.Name] = member.Value.GetString()!;
    }

    /// <summary>
    ///     Gets the first line of a message.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The first line, trimmed.</returns>
    private static string FirstLine(string message)
    {
        var end = message.IndexOfAny(['\r', '\n']);
        return (end < 0 ? message : message[..end]).Trim();
    }
}
