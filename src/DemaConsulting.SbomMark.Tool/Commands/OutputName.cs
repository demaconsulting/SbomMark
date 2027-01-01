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
using DemaConsulting.SbomMark.Tool.Utilities;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The pattern of <c>--output-name</c>: the file name of the SBOMs that <c>generate</c> writes into the output
///     folder, made of literal text and the fields <c>{subject}</c>, <c>{version}</c>, <c>{rid}</c> and
///     <c>{format}</c> (decision D79).
/// </summary>
/// <remarks>
///     The pattern is checked before any work is done, with each field standing for a harmless text: its fields must be
///     known and closed, a name without <c>{format}</c> can name only one file, and the name must be a file name, which
///     is a structural test of the name and never a comparison of path text: it is not empty, has no path separator
///     (<c>/</c> or <c>\</c>, on every platform), is not exactly <c>.</c> or <c>..</c> (a name such as
///     <c>a..b.json</c> is a file name), has no character that a file name cannot hold and is not rooted. The expansion
///     is checked again, because the values of the fields come from the input. That the file lands inside the output
///     folder is then decided by the identity of the folders, not by text (<see cref="CheckInside"/>): the parent
///     folder of the file, and of the target of a link at the file's place, must be the output folder itself.
///     Immutable and thread-safe.
/// </remarks>
internal sealed class OutputName
{
    /// <summary>
    ///     The name of the option as the user types it.
    /// </summary>
    private const string OptionName = "--output-name";

    /// <summary>
    ///     The end of a message about a pattern that has a wrong field.
    /// </summary>
    private const string ValidFields = "the fields are {subject}, {version}, {rid} and {format}";

    /// <summary>
    ///     The fields that a pattern may use, in the order that the messages list them.
    /// </summary>
    private static readonly string[] FieldNames = ["subject", "version", "rid", "format"];

    /// <summary>
    ///     The characters that a file name cannot hold: those of the platform, both separators and NUL.
    /// </summary>
    private static readonly char[] InvalidCharacters = [.. Path.GetInvalidFileNameChars(), '/', '\\', '\0'];

    /// <summary>
    ///     The parts of the pattern: a literal text, or the name of a field when the flag is set.
    /// </summary>
    private readonly List<(string Text, bool IsField)> _parts;

    /// <summary>
    ///     Initializes a new instance of the <see cref="OutputName"/> class.
    /// </summary>
    /// <param name="pattern">The text of the pattern.</param>
    /// <param name="parts">The parts of the pattern.</param>
    private OutputName(string pattern, List<(string Text, bool IsField)> parts)
    {
        Pattern = pattern;
        _parts = parts;
    }

    /// <summary>
    ///     Gets the text of the pattern as it was given.
    /// </summary>
    public string Pattern { get; }

    /// <summary>
    ///     Gets a value that tells whether the pattern has the field <c>{format}</c>.
    /// </summary>
    public bool UsesFormat => UsesField("format");

    /// <summary>
    ///     Gets a value that tells whether the pattern has the field <c>{rid}</c>.
    /// </summary>
    public bool UsesRuntime => UsesField("rid");

    /// <summary>
    ///     Parses and checks the pattern of <c>--output-name</c>.
    /// </summary>
    /// <param name="pattern">The value of the option.</param>
    /// <param name="formatCount">The number of formats that are written.</param>
    /// <param name="runtimeIdentifier">The runtime identifier of the run, or null when none is known.</param>
    /// <returns>The pattern.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the pattern is not a file name, has an unknown, unclosed or stray field, names one file for several
    ///     formats, or uses <c>{rid}</c> when no runtime identifier is known.
    /// </exception>
    public static OutputName Parse(string pattern, int formatCount, string? runtimeIdentifier)
    {
        var name = new OutputName(pattern, Tokenize(pattern));

        // The structure of the name is checked with a harmless text for each field
        CheckFileName(name.Expand(static _ => "x"), pattern, null);
        if (formatCount > 1 && !name.UsesFormat)
        {
            throw new ArgumentException(
                $"{OptionName} without {{format}} names one file; give --format cyclonedx or --format spdx, or put {{format}} in the name");
        }

        if (name.UsesRuntime && string.IsNullOrWhiteSpace(runtimeIdentifier))
        {
            throw new ArgumentException($"{OptionName} uses {{rid}} but no runtime identifier is known; give --runtime");
        }

        return name;
    }

    /// <summary>
    ///     Gets the file extension that the SBOMs of a format have: <c>cdx.json</c> or <c>spdx.json</c>.
    /// </summary>
    /// <param name="format">The format.</param>
    /// <returns>The extension without the dot.</returns>
    public static string Extension(SbomFormat format) => format == SbomFormat.CycloneDx ? "cdx.json" : "spdx.json";

    /// <summary>
    ///     Makes the file name of one SBOM.
    /// </summary>
    /// <param name="subject">The name of the subject.</param>
    /// <param name="version">The version of the subject, or null.</param>
    /// <param name="runtimeIdentifier">The runtime identifier of the run, or null.</param>
    /// <param name="format">The format of the file.</param>
    /// <returns>The file name, a name inside the output folder.</returns>
    /// <exception cref="ArgumentException">Thrown when a value is missing or the expansion is not a file name.</exception>
    public string Expand(string subject, string? version, string? runtimeIdentifier, SbomFormat format)
    {
        var name = Expand(field => field switch
        {
            "subject" => Sanitize(subject),
            "version" => Sanitize(version ?? string.Empty),
            "rid" => Sanitize(runtimeIdentifier ?? string.Empty),
            _ => Extension(format)
        });

        if (UsesField("version") && string.IsNullOrWhiteSpace(version))
        {
            throw new ArgumentException($"{OptionName} uses {{version}} but the subject has no version");
        }

        CheckFileName(name, Pattern, name);
        return name;
    }

    /// <summary>
    ///     Checks that a file of the plan would be written inside the output folder, by the identity of the folders.
    /// </summary>
    /// <param name="folder">The output folder, which must exist.</param>
    /// <param name="file">The path of the file: the output folder joined with the checked name.</param>
    /// <exception cref="ArgumentException">
    ///     Thrown when the parent folder of the file, or of the target of the link that is at the file's place, is not the
    ///     output folder by the identity of the folders: a name that the file system reads as another place, or a link
    ///     that leads out of the folder.
    /// </exception>
    /// <remarks>
    ///     The decision is made by <see cref="PathHelpers.IsFileInFolder"/> on the file system and compares no path text.
    /// </remarks>
    public static void CheckInside(string folder, string file)
    {
        if (!PathHelpers.IsFileInFolder(folder, file))
        {
            throw new ArgumentException(
                $"{OptionName} gives the file '{file}', which would be written outside the output folder '{folder}': " +
                "it is a link that leads out of the folder or a name that the file system reads as another place");
        }
    }

    /// <summary>
    ///     Splits a pattern into literal text and fields.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <returns>The parts.</returns>
    /// <exception cref="ArgumentException">Thrown when a field is unknown or unclosed, or a <c>}</c> stands alone.</exception>
    private static List<(string Text, bool IsField)> Tokenize(string pattern)
    {
        var parts = new List<(string Text, bool IsField)>();
        var literal = new StringBuilder();
        var position = 0;
        while (position < pattern.Length)
        {
            var brace = pattern.IndexOfAny(['{', '}'], position);
            if (brace < 0)
            {
                literal.Append(pattern, position, pattern.Length - position);
                break;
            }

            literal.Append(pattern, position, brace - position);
            if (pattern[brace] == '}')
            {
                throw new ArgumentException($"{OptionName} '{pattern}' has a '}}' without a '{{'; {ValidFields}");
            }

            var end = pattern.IndexOf('}', brace);
            if (end < 0)
            {
                throw new ArgumentException($"{OptionName} '{pattern}' has a '{{' without a '}}'; {ValidFields}");
            }

            var field = pattern[(brace + 1)..end];
            var known = FieldNames.FirstOrDefault(name => name.Equals(field, StringComparison.OrdinalIgnoreCase));
            if (known == null)
            {
                throw new ArgumentException($"{OptionName} '{pattern}' has the unknown field '{{{field}}}'; {ValidFields}");
            }

            if (literal.Length > 0)
            {
                parts.Add((literal.ToString(), false));
                literal.Clear();
            }

            parts.Add((known, true));
            position = end + 1;
        }

        if (literal.Length > 0)
        {
            parts.Add((literal.ToString(), false));
        }

        return parts;
    }

    /// <summary>
    ///     Checks that a name is one file name, without looking at any other path.
    /// </summary>
    /// <param name="name">The name to check.</param>
    /// <param name="pattern">The text of the pattern, for the message.</param>
    /// <param name="expanded">The expanded name when the name is an expansion, or null for the pattern itself.</param>
    /// <exception cref="ArgumentException">Thrown when the name is empty, has a separator, is <c>.</c> or <c>..</c>, has a character that a file name cannot hold, or is rooted.</exception>
    private static void CheckFileName(string name, string pattern, string? expanded)
    {
        var problem = FindProblem(name);
        if (problem == null)
        {
            return;
        }

        throw new ArgumentException(expanded == null
            ? $"{OptionName} '{pattern}' {problem}"
            : $"{OptionName} '{pattern}' gives the file name '{expanded}', which {problem}");
    }

    /// <summary>
    ///     Finds what is wrong with a name that is meant to be one file name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The problem as the end of a sentence ("is empty" and so on), or null when the name is a file name.</returns>
    private static string? FindProblem(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "is empty; give a file name";
        }

        if (Path.IsPathRooted(name))
        {
            return "is a rooted path; give a file name (--output names the folder)";
        }

        if (name.Contains('/') || name.Contains('\\'))
        {
            return "has a path separator ('/' or '\\'); give a file name, not a path (--output names the folder)";
        }

        var position = name.AsSpan().IndexOfAny(InvalidCharacters);
        if (position >= 0)
        {
            return $"contains {Describe(name[position])}, which a file name cannot hold";
        }

        // The two names of the folder itself and of its parent; a name that only contains dots (a..b.json) is a file name
        return name is "." or ".." ? "is not a file name" : null;
    }

    /// <summary>
    ///     Describes a character for a message.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>The character in quotes, or its code point for a control character.</returns>
    private static string Describe(char c) =>
        char.IsControl(c) ? $"the control character U+{(int)c:X4}" : $"the character '{c}'";

    /// <summary>
    ///     Replaces what a file name cannot hold in a value that is put into the name.
    /// </summary>
    /// <param name="value">The value of a field.</param>
    /// <returns>The value with <c>_</c> for each separator and each character that a file name cannot hold.</returns>
    private static string Sanitize(string value) =>
        string.Concat(value.Trim().Select(c => Array.IndexOf(InvalidCharacters, c) >= 0 ? '_' : c));

    /// <summary>
    ///     Determines whether the pattern uses a field.
    /// </summary>
    /// <param name="field">The name of the field.</param>
    /// <returns><see langword="true"/> when the pattern has the field.</returns>
    private bool UsesField(string field) => _parts.Any(part => part.IsField && part.Text == field);

    /// <summary>
    ///     Builds the name, asking for the text of each field.
    /// </summary>
    /// <param name="valueOf">Gives the text of a field by its name.</param>
    /// <returns>The name.</returns>
    private string Expand(Func<string, string> valueOf) =>
        string.Concat(_parts.Select(part => part.IsField ? valueOf(part.Text) : part.Text));
}
