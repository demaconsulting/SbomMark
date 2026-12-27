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
using System.Text;

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     Reads a decoration file under the strict YAML profile of decision D3.
/// </summary>
/// <remarks>
///     <para>
///         The reader gets its own tree of strings, mappings and sequences from <see cref="YamlLoader.ReadStrict"/>,
///         which reads the parsing events (never a typed deserializer, which would hide them) and reports anchors,
///         aliases, tags, merge keys, complex keys, duplicate keys and several documents with their positions, never
///         expands an alias, refuses text nested deeper than <see cref="YamlLoader.MaxNestingDepth"/> levels or
///         holding a character that YAML 1.2 does not allow, and keeps every scalar a string. Variables are
///         substituted inside the parsed scalar values, never in keys or structure. The validated tree becomes a
///         <see cref="DecorationData"/> through <see cref="DecorationValidator"/>.
///     </para>
///     <para>
///         Stateless and thread-safe. The reader does not reference the YAML library itself; only
///         <see cref="YamlLoader"/> does (an architecture rule).
///     </para>
/// </remarks>
internal static class DecorationFileReader
{
    /// <summary>
    ///     The only schema identifier that this version reads.
    /// </summary>
    public const string SchemaId = "sbommark-decoration/1";

    /// <summary>
    ///     The prefix of every schema identifier.
    /// </summary>
    private const string SchemaPrefix = "sbommark-decoration/";

    /// <summary>
    ///     Reads and validates decoration text.
    /// </summary>
    /// <param name="content">The YAML or JSON text.</param>
    /// <param name="sourceName">The name of the source, for diagnostics.</param>
    /// <param name="suppliedVariables">The caller's variable values, which override the file's defaults, or null.</param>
    /// <param name="baseDirectory">
    ///     The folder that a relative <c>sha512-file</c> path is resolved against (the folder of the decoration file), or
    ///     null for the current folder.
    /// </param>
    /// <returns>The validated content.</returns>
    /// <exception cref="SbomException">Thrown with the error diagnostics SBM4001 to SBM4006 and SBM4009.</exception>
    public static DecorationData Read(
        string content,
        string sourceName,
        IReadOnlyDictionary<string, string>? suppliedVariables,
        string? baseDirectory = null)
    {
        var errors = new DecorationErrors(sourceName);

        // Parse the events and build the tree; any forbidden construct is reported with its position
        var root = BuildTree(content, errors);
        errors.ThrowIfAny();
        if (root is YamlScalarNode { IsPlain: true, Value.Length: 0 })
        {
            // An explicit empty document ("---" alone) is read as an empty plain scalar
            throw errors.Single(DiagnosticCatalog.DecorationFileUnreadable, root, "the document is empty");
        }

        if (root is not YamlMappingNode map)
        {
            throw errors.Single(DiagnosticCatalog.InvalidDecorationValue, root, "the file must contain a mapping at its top level");
        }

        CheckSchema(map, errors);

        // Substitute the variables inside the scalar values of everything except the variables section itself
        var variables = CollectVariables(map, suppliedVariables, errors);
        errors.ThrowIfAny();
        foreach (var entry in map.Entries.Where(e => e.Key.Value != "variables"))
        {
            Substitute(entry.Value, variables, errors);
        }

        errors.ThrowIfAny();
        var data = new DecorationValidator(errors, baseDirectory).Validate(map);
        errors.ThrowIfAny();
        return data;
    }

    /// <summary>
    ///     Parses the text and builds the tree of the single document.
    /// </summary>
    /// <remarks>
    ///     A construct outside the strict profile is collected as SBM4003 at its position; the caller throws the
    ///     collected errors before it reads the tree.
    /// </remarks>
    /// <param name="content">The text.</param>
    /// <param name="errors">The error collector.</param>
    /// <returns>The root node.</returns>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4001 for text that is not valid YAML 1.2 (including the nesting limit and characters outside
    ///     the YAML character set), with the position, or for an empty file.
    /// </exception>
    private static YamlNode BuildTree(string content, DecorationErrors errors)
    {
        var document = YamlLoader.ReadStrict(content);
        if (document.Failure is { } failure)
        {
            throw errors.Single(DiagnosticCatalog.DecorationFileUnreadable, failure.Line, failure.Column, failure.Reason);
        }

        if (document.Root == null)
        {
            throw errors.Single(DiagnosticCatalog.DecorationFileUnreadable, 1, 1, "the file is empty");
        }

        foreach (var problem in document.Problems)
        {
            errors.Add(DiagnosticCatalog.DecorationUnknownKey, problem.Line, problem.Column, problem.Detail);
        }

        return document.Root;
    }

    /// <summary>
    ///     Checks the <c>schema</c> key.
    /// </summary>
    /// <param name="map">The root mapping.</param>
    /// <param name="errors">The error collector.</param>
    /// <exception cref="SbomException">Thrown with SBM4002 when the key is missing or names an unsupported version.</exception>
    private static void CheckSchema(YamlMappingNode map, DecorationErrors errors)
    {
        var node = map.Find("schema");
        if (node is not YamlScalarNode schema)
        {
            throw errors.Single("SBM4002", map, $"the file must declare 'schema: {SchemaId}'");
        }

        if (!string.Equals(schema.Value, SchemaId, StringComparison.Ordinal))
        {
            var detail = schema.Value.StartsWith(SchemaPrefix, StringComparison.Ordinal)
                ? $"schema version '{schema.Value.Substring(SchemaPrefix.Length)}' is not supported; this version reads {SchemaId}"
                : $"'{schema.Value}' is not a decoration schema; this version reads {SchemaId}";
            throw errors.Single("SBM4002", schema, detail);
        }
    }

    /// <summary>
    ///     Collects the variables: the file's defaults, overridden by the caller's values.
    /// </summary>
    /// <param name="map">The root mapping.</param>
    /// <param name="supplied">The caller's values, or null.</param>
    /// <param name="errors">The error collector.</param>
    /// <returns>The values by name.</returns>
    private static Dictionary<string, string> CollectVariables(
        YamlMappingNode map,
        IReadOnlyDictionary<string, string>? supplied,
        DecorationErrors errors)
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        switch (map.Find("variables"))
        {
            case null:
                break;
            case YamlMappingNode declared:
                foreach (var (key, value) in declared.Entries)
                {
                    if (!IsVariableName(key.Value))
                    {
                        errors.Add(DiagnosticCatalog.InvalidDecorationValue, key.Line, key.Column, $"'{key.Value}' is not a valid variable name");
                    }
                    else if (value is YamlScalarNode scalar)
                    {
                        variables[key.Value] = scalar.Value;
                    }
                    else
                    {
                        errors.Add(DiagnosticCatalog.InvalidDecorationValue, value.Line, value.Column, $"the variable '{key.Value}' must be a string");
                    }
                }

                break;
            case var other:
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, other.Line, other.Column, "'variables' must be a mapping");
                break;
        }

        if (supplied != null)
        {
            foreach (var pair in supplied)
            {
                variables[pair.Key] = pair.Value;
            }
        }

        return variables;
    }

    /// <summary>
    ///     Checks whether a text is a valid variable name: letters, digits, dot, underscore and hyphen.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True when valid.</returns>
    internal static bool IsVariableName(string name) =>
        name.Length > 0 && name.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '.' or '_' or '-');

    /// <summary>
    ///     Substitutes the variables inside the scalar values of a subtree.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="variables">The variable values.</param>
    /// <param name="errors">The error collector.</param>
    private static void Substitute(YamlNode node, Dictionary<string, string> variables, DecorationErrors errors)
    {
        switch (node)
        {
            case YamlScalarNode scalar:
                scalar.Value = SubstituteText(scalar, variables, errors);
                break;
            case YamlMappingNode mapping:
                foreach (var entry in mapping.Entries)
                {
                    Substitute(entry.Value, variables, errors);
                }

                break;
            case YamlSequenceNode sequence:
                foreach (var item in sequence.Items)
                {
                    Substitute(item, variables, errors);
                }

                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Substitutes the <c>${name}</c> references of one scalar; <c>$${</c> is the escape for a literal <c>${</c>.
    /// </summary>
    /// <param name="scalar">The scalar.</param>
    /// <param name="variables">The variable values.</param>
    /// <param name="errors">The error collector.</param>
    /// <returns>The new value.</returns>
    private static string SubstituteText(YamlScalarNode scalar, Dictionary<string, string> variables, DecorationErrors errors)
    {
        var text = scalar.Value;
        if (text.IndexOf('$') < 0)
        {
            return text;
        }

        var result = new StringBuilder();
        var i = 0;
        while (i < text.Length)
        {
            if (string.CompareOrdinal(text, i, "$${", 0, 3) == 0)
            {
                result.Append("${");
                i += 3;
            }
            else if (string.CompareOrdinal(text, i, "${", 0, 2) == 0)
            {
                var end = text.IndexOf('}', i + 2);
                if (end < 0)
                {
                    errors.Add(DiagnosticCatalog.InvalidDecorationValue, scalar.Line, scalar.Column, "a variable reference is not closed; write $${ for a literal ${");
                    return text;
                }

                var name = text.Substring(i + 2, end - i - 2);
                if (!variables.TryGetValue(name, out var value))
                {
                    errors.Add("SBM4004", scalar.Line, scalar.Column, $"the variable '{name}' is not defined");
                    return text;
                }

                result.Append(value);
                i = end + 1;
            }
            else
            {
                result.Append(text[i]);
                i++;
            }
        }

        return result.ToString();
    }
}

/// <summary>
///     Collects the errors of one decoration file with their source positions.
/// </summary>
/// <param name="sourceName">The name of the source.</param>
internal sealed class DecorationErrors(string sourceName)
{
    /// <summary>
    ///     The collected diagnostics.
    /// </summary>
    private readonly List<SbomDiagnostic> _diagnostics = [];

    /// <summary>
    ///     Gets whether an error was collected.
    /// </summary>
    public bool Any => _diagnostics.Count > 0;

    /// <summary>
    ///     Adds an error at a position.
    /// </summary>
    /// <param name="code">The code (an error code of the 4xxx range).</param>
    /// <param name="line">The line (1-based).</param>
    /// <param name="column">The column (1-based).</param>
    /// <param name="detail">The detail text.</param>
    public void Add(string code, int line, int column, string detail) =>
        _diagnostics.Add(DiagnosticCatalog.Create(
            code,
            detail,
            sourceName + "(" + line.ToString(CultureInfo.InvariantCulture) + "," +
            column.ToString(CultureInfo.InvariantCulture) + ")"));

    /// <summary>
    ///     Adds an error at a node.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="node">The node.</param>
    /// <param name="detail">The detail text.</param>
    public void Add(string code, YamlNode node, string detail) => Add(code, node.Line, node.Column, detail);

    /// <summary>
    ///     Creates the exception of a single error at a position.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    /// <param name="detail">The detail text.</param>
    /// <returns>The exception to throw.</returns>
    public SbomException Single(string code, int line, int column, string detail)
    {
        Add(code, line, column, detail);
        return Build();
    }

    /// <summary>
    ///     Creates the exception of a single error at a node.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="node">The node.</param>
    /// <param name="detail">The detail text.</param>
    /// <returns>The exception to throw.</returns>
    public SbomException Single(string code, YamlNode node, string detail) => Single(code, node.Line, node.Column, detail);

    /// <summary>
    ///     Throws an exception with every collected error, when there is one.
    /// </summary>
    /// <exception cref="SbomException">Thrown when an error was collected.</exception>
    public void ThrowIfAny()
    {
        if (Any)
        {
            throw Build();
        }
    }

    /// <summary>
    ///     Builds the exception with the collected errors.
    /// </summary>
    /// <returns>The exception.</returns>
    private SbomException Build() => new(_diagnostics.ToList(), null);
}
