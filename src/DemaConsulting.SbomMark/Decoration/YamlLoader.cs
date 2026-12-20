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
using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     Reads YAML text, which may come from an untrusted author, into SbomMark's own tree of scalars, mappings and
///     sequences (<see cref="YamlNode"/>) within fixed bounds, as an ordinary failure for every input it cannot read
///     safely.
/// </summary>
/// <remarks>
///     <para>
///         This is the only code of the library that references SharpYaml (an architecture rule), so every YAML read
///         goes through the limits stated here and no SharpYaml type leaves this class: callers see the tree of
///         <see cref="YamlNode"/>, the <see cref="YamlProblem"/> list and the <see cref="YamlFailure"/> only. A text
///         that cannot be read is returned as a failure, never thrown, so callers turn it into their own diagnostic.
///     </para>
///     <para>
///         The limits are fixed constants, not the defaults of the library, so they survive a change of those
///         defaults. <see cref="MaxNestingDepth"/> bounds the nesting of mappings and sequences: a deeper document
///         would overflow the stack, which ends the process and cannot be caught. <see cref="MaxAliasExpansion"/>
///         bounds the nodes that aliases may expand to (an alias bomb). The unbounded model loader of SharpYaml
///         (<c>YamlStream.Load</c>) is never used.
///     </para>
///     <para>
///         The text is parsed as a string, never as a <see cref="Stream"/>: the stream overloads of SharpYaml decode
///         strictly and throw for an undecodable byte, while the callers of this class read files with a decoder that
///         turns an invalid byte into U+FFFD. SharpYaml counts lines and columns from zero; this class converts them
///         to the 1-based positions of SbomMark's messages in exactly one place (<see cref="ToPosition"/>).
///     </para>
///     <para>
///         Two entry points serve the two kinds of file. <see cref="ReadStrict"/> reads a decoration file under the
///         strict profile of decision D3 from the parsing events: it reports every anchor, alias, tag, merge key,
///         complex key, repeated key and later document with its position and never expands an alias, which is
///         stronger than any expansion limit (decision D71). <see cref="Load"/> reads a license policy file, which may
///         use anchors and aliases, with the bounded deserializer (<c>YamlSerializer.Deserialize&lt;YamlElement&gt;</c>)
///         after an events pass over the whole text, and refuses a repeated key, a complex key and a tag outside the
///         YAML 1.2 Core schema. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class YamlLoader
{
    /// <summary>
    ///     The fixed nesting limit, in levels of mappings and sequences.
    /// </summary>
    /// <remarks>
    ///     A document nested deeper fails with its position. Raising the limit far enough lets a hostile document of a
    ///     few thousand levels overflow the stack of the process.
    /// </remarks>
    internal const int MaxNestingDepth = 64;

    /// <summary>
    ///     The fixed limit on the number of nodes that the aliases of a license policy document may expand to.
    /// </summary>
    internal const int MaxAliasExpansion = 100_000;

    /// <summary>
    ///     The longest key, alias or tag text (in characters) that a new message of this class echoes.
    /// </summary>
    internal const int MaxEchoLength = 64;

    /// <summary>
    ///     The tags that a license policy may write: the seven tags of the YAML 1.2 Core schema and the non-specific
    ///     tag <c>!</c>.
    /// </summary>
    private static readonly string[] CoreTags =
    [
        "tag:yaml.org,2002:str",
        "tag:yaml.org,2002:int",
        "tag:yaml.org,2002:float",
        "tag:yaml.org,2002:bool",
        "tag:yaml.org,2002:null",
        "tag:yaml.org,2002:seq",
        "tag:yaml.org,2002:map",
        "!",
    ];

    /// <summary>
    ///     Reads text under the strict profile of decision D3 (decoration files).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Every event of the stream is read, including those of later documents, so a syntax error, the nesting
    ///         limit or a character that YAML 1.2 does not allow anywhere in the text fails the read. The tree is built
    ///         from the first document only. Every scalar is a string, whatever its style; <see cref="YamlScalarNode.IsPlain"/>
    ///         records whether it was written without quotes or a block indicator.
    ///     </para>
    ///     <para>
    ///         A construct outside the profile does not stop the read: it is reported as a <see cref="YamlProblem"/>
    ///         with its position, in document order. An anchor, an alias, a tag, a complex key, a merge key
    ///         (<c>&lt;&lt;</c>), a repeated key and a second document are reported. An alias becomes an empty
    ///         placeholder scalar and is never expanded. A complex, merge or repeated key is left out of its mapping.
    ///     </para>
    /// </remarks>
    /// <param name="text">The YAML or JSON text.</param>
    /// <returns>
    ///     The tree of the first document and the problems. The root is null for an empty or comment-only text; a
    ///     document that holds only a marker (<c>---</c>) is an empty plain scalar. When the text is not valid YAML
    ///     1.2, holds a character outside the YAML character set (a NUL or another control character), or is nested
    ///     deeper than <see cref="MaxNestingDepth"/> levels, the result has no root and no problems, and
    ///     <see cref="YamlStrictDocument.Failure"/> holds the reason and the 1-based position.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    internal static YamlStrictDocument ReadStrict(string text)
    {
        // Validate input before parsing
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            using var reader = new StringReader(text);
            return new StrictReader(CreateParser(reader)).Read();
        }
        catch (YamlException ex)
        {
            return new YamlStrictDocument(null, [], ToFailure(ex));
        }
    }

    /// <summary>
    ///     Reads the first document of a text with bounded alias expansion (license policy files).
    /// </summary>
    /// <remarks>
    ///     The whole text is first parsed to events: a syntax error, the nesting limit or a character that YAML 1.2
    ///     does not allow in any document fails the load, and so does an alias whose anchor is not defined earlier in
    ///     its document. The documents are counted so that the caller can refuse a second one. The first document is
    ///     then read by the bounded deserializer and converted to SbomMark's tree. Every scalar is a string, whatever
    ///     its style; a key with no value is an empty plain scalar. A node produced from an alias is a copy that keeps
    ///     the position of its anchor.
    /// </remarks>
    /// <param name="text">The YAML or JSON text.</param>
    /// <returns>
    ///     The tree of the first document (null when the text holds no document) and the number of documents. When the
    ///     text is not valid YAML 1.2, holds a character outside the YAML character set, is nested deeper than
    ///     <see cref="MaxNestingDepth"/> levels, expands aliases beyond <see cref="MaxAliasExpansion"/> nodes, uses an
    ///     alias before or without its anchor, or when the first document has a key that is not a scalar, repeats a
    ///     key within one mapping, or writes a tag outside the YAML 1.2 Core schema, the result has no root and
    ///     <see cref="YamlLoadedDocument.Failure"/> holds the reason and the 1-based position.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    internal static YamlLoadedDocument Load(string text)
    {
        // Validate input before parsing
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            // Parse the whole stream to events: a defect in any document fails the load
            var documents = CheckEvents(text);
            if (documents == 0)
            {
                return new YamlLoadedDocument(null, 0, null);
            }

            // Read the first document with the bounded deserializer and convert it to SbomMark's tree
            var element = YamlSerializer.Deserialize<YamlElement>(text, CreateOptions());
            return new YamlLoadedDocument(element == null ? null : Convert(element), documents, null);
        }
        catch (YamlException ex)
        {
            return new YamlLoadedDocument(null, 0, ToFailure(ex));
        }
    }

    /// <summary>
    ///     Creates the event parser that every read uses, with the fixed nesting limit.
    /// </summary>
    /// <param name="reader">The reader of the text.</param>
    /// <returns>The parser.</returns>
    private static IParser CreateParser(TextReader reader) => Parser.CreateParser(reader, MaxNestingDepth);

    /// <summary>
    ///     Creates the deserializer options of <see cref="Load"/>: the YAML 1.2 Core schema and the fixed limits.
    /// </summary>
    /// <remarks>
    ///     A fresh options object reports zero for both limits, which means the default of the library, so the
    ///     limits are always stated here.
    /// </remarks>
    /// <returns>A new options object.</returns>
    private static YamlSerializerOptions CreateOptions() =>
        new()
        {
            MaxDepth = MaxNestingDepth,
            MaxAliasExpansion = MaxAliasExpansion,
            Schema = YamlSchemaKind.Core,
        };

    /// <summary>
    ///     Converts a zero-based SharpYaml mark to the 1-based line and column of SbomMark's messages.
    /// </summary>
    /// <remarks>
    ///     This is the only place where a position is converted.
    /// </remarks>
    /// <param name="mark">The mark.</param>
    /// <returns>The line and column, both counting from one.</returns>
    private static (int Line, int Column) ToPosition(Mark mark) => (mark.Line + 1, mark.Column + 1);

    /// <summary>
    ///     Sets the 1-based position of a node from a mark.
    /// </summary>
    /// <typeparam name="T">The type of the node.</typeparam>
    /// <param name="node">The node.</param>
    /// <param name="mark">The zero-based mark where the node starts.</param>
    /// <returns>The node.</returns>
    private static T At<T>(T node, Mark mark)
        where T : YamlNode
    {
        (node.Line, node.Column) = ToPosition(mark);
        return node;
    }

    /// <summary>
    ///     Turns a SharpYaml failure into the failure of this class, so that callers never handle a SharpYaml type.
    /// </summary>
    /// <param name="exception">The SharpYaml failure.</param>
    /// <returns>The reason (the message when there is no reason) and the 1-based position.</returns>
    private static YamlFailure ToFailure(YamlException exception)
    {
        var reason = string.IsNullOrEmpty(exception.Reason) ? exception.Message : exception.Reason;
        var (line, column) = ToPosition(exception.Start);
        return new YamlFailure(line, column, reason);
    }

    /// <summary>
    ///     Creates a failure of <see cref="Load"/> at the position of a node.
    /// </summary>
    /// <param name="mark">The zero-based mark of the node.</param>
    /// <param name="reason">What is wrong.</param>
    /// <returns>The exception to throw; <see cref="Load"/> turns it into a failure like one of the library.</returns>
    private static YamlException Fail(Mark mark, string reason) => new(mark, mark, reason);

    /// <summary>
    ///     Cuts a text that a message echoes to <see cref="MaxEchoLength"/> characters.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, or its first characters followed by <c>...</c> when it is longer than the cap.</returns>
    private static string Shorten(string text) =>
        text.Length > MaxEchoLength ? string.Concat(text.AsSpan(0, MaxEchoLength), "...") : text;

    /// <summary>
    ///     Parses the whole text to events, counting the documents and checking that every alias names an anchor that
    ///     its document defined earlier.
    /// </summary>
    /// <remarks>
    ///     The deserializer reads only the first document and ignores the rest, even a malformed one, so this pass
    ///     keeps a defect in a later document a failure of the load. Anchors belong to one document. No tree is built
    ///     and no alias is expanded here.
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <returns>The number of documents.</returns>
    /// <exception cref="YamlException">Thrown for a defect of the text.</exception>
    private static int CheckEvents(string text)
    {
        using var reader = new StringReader(text);
        var parser = CreateParser(reader);
        var anchors = new HashSet<string>(StringComparer.Ordinal);
        var documents = 0;
        while (parser.MoveNext())
        {
            switch (parser.Current)
            {
                case DocumentStart:
                    anchors.Clear();
                    documents++;
                    break;

                case AnchorAlias alias when !anchors.Contains(alias.Value):
                    throw Fail(alias.Start, $"the alias '*{Shorten(alias.Value)}' has no anchor before it");

                case NodeEvent { Anchor: { Length: > 0 } anchor }:
                    anchors.Add(anchor);
                    break;

                default:
                    break;
            }
        }

        return documents;
    }

    /// <summary>
    ///     Converts a node of the deserialized tree to SbomMark's tree.
    /// </summary>
    /// <remarks>
    ///     The recursion is bounded: the deserializer refuses a tree nested deeper than <see cref="MaxNestingDepth"/>
    ///     levels, aliases included, and one that expands to more than <see cref="MaxAliasExpansion"/> nodes.
    /// </remarks>
    /// <param name="element">The node.</param>
    /// <returns>The converted node.</returns>
    /// <exception cref="YamlException">
    ///     Thrown for a tag outside the Core schema, a key that is not a scalar, or a repeated key.
    /// </exception>
    private static YamlNode Convert(YamlElement element)
    {
        switch (element)
        {
            case YamlValue value:
                CheckTag(value.Tag, value.Scalar.Start);
                return At(
                    new YamlScalarNode { Value = value.Value ?? string.Empty, IsPlain = value.Scalar.Style == ScalarStyle.Plain },
                    value.Scalar.Start);

            case YamlSequence sequence:
                CheckTag(sequence.Tag, sequence.SequenceStart.Start);
                var items = At(new YamlSequenceNode(), sequence.SequenceStart.Start);
                foreach (var item in sequence)
                {
                    items.Items.Add(Convert(item));
                }

                return items;

            case YamlMapping mapping:
                CheckTag(mapping.Tag, mapping.MappingStart.Start);
                return ConvertMapping(mapping);

            default:
                throw new InvalidOperationException("Unexpected YAML node " + element.GetType().Name + ".");
        }
    }

    /// <summary>
    ///     Converts a mapping, refusing a key that is not a scalar and a repeated key.
    /// </summary>
    /// <remarks>
    ///     Keys are compared by their text with an ordinal comparison, whatever their style, so <c>a</c> and
    ///     <c>'a'</c> repeat each other. The mapping is read by enumeration only: SharpYaml accepts a repeated key and
    ///     then throws for every keyed lookup of the mapping.
    /// </remarks>
    /// <param name="mapping">The mapping.</param>
    /// <returns>The converted mapping.</returns>
    /// <exception cref="YamlException">Thrown for a key that is not a scalar, a repeated key, or an unknown tag.</exception>
    private static YamlMappingNode ConvertMapping(YamlMapping mapping)
    {
        var start = mapping.MappingStart.Start;
        var result = At(new YamlMappingNode(), start);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, value) in mapping)
        {
            if (key is not YamlValue)
            {
                throw Fail(key == null ? start : StartOf(key), "a complex mapping key is not allowed");
            }

            var keyNode = (YamlScalarNode)Convert(key);
            if (!seen.Add(keyNode.Value))
            {
                throw Fail(StartOf(key), $"the key '{Shorten(keyNode.Value)}' is a duplicate");
            }

            // A key with no value is an empty plain scalar at the position of the key
            var valueNode = value == null
                ? new YamlScalarNode { IsPlain = true, Line = keyNode.Line, Column = keyNode.Column }
                : Convert(value);
            result.Entries.Add(new KeyValuePair<YamlScalarNode, YamlNode>(keyNode, valueNode));
        }

        return result;
    }

    /// <summary>
    ///     Refuses a tag outside the YAML 1.2 Core schema.
    /// </summary>
    /// <param name="tag">The tag of the node; null or empty when it has none.</param>
    /// <param name="mark">The zero-based mark of the node.</param>
    /// <exception cref="YamlException">Thrown for a tag that is not allowed.</exception>
    private static void CheckTag(string? tag, Mark mark)
    {
        if (!string.IsNullOrEmpty(tag) && !CoreTags.Contains(tag, StringComparer.Ordinal))
        {
            throw Fail(mark, $"the tag '{Shorten(tag)}' is not allowed");
        }
    }

    /// <summary>
    ///     Gets the zero-based mark where a node of the deserialized tree starts.
    /// </summary>
    /// <param name="element">The node.</param>
    /// <returns>The start mark; the default mark for a node of an unknown kind.</returns>
    private static Mark StartOf(YamlElement element) =>
        element switch
        {
            YamlValue value => value.Scalar.Start,
            YamlMapping mapping => mapping.MappingStart.Start,
            YamlSequence sequence => sequence.SequenceStart.Start,
            _ => default,
        };

    /// <summary>
    ///     Builds the tree of the first document from the parsing events under the strict profile.
    /// </summary>
    /// <remarks>
    ///     The parser is read forward one event at a time and no event is kept after it was used. The recursion is
    ///     bounded by the nesting limit of the parser.
    /// </remarks>
    /// <param name="parser">The event parser, before its first event.</param>
    private sealed class StrictReader(IParser parser)
    {
        /// <summary>
        ///     The problems found so far, in document order.
        /// </summary>
        private readonly List<YamlProblem> _problems = [];

        /// <summary>
        ///     Reads the stream.
        /// </summary>
        /// <returns>The tree of the first document and the problems.</returns>
        /// <exception cref="YamlException">Thrown for a defect of the text.</exception>
        public YamlStrictDocument Read()
        {
            // The stream start, then the first document start or the end of an empty stream
            parser.MoveNext();
            parser.MoveNext();
            if (parser.Current is not DocumentStart)
            {
                Drain();
                return new YamlStrictDocument(null, _problems, null);
            }

            // An explicit empty document ("---" alone) is read as an empty plain scalar
            parser.MoveNext();
            YamlNode root = parser.Current is DocumentEnd empty
                ? At(new YamlScalarNode { IsPlain = true }, empty.Start)
                : BuildNode();

            // After the end of the first document, a second document start is a problem
            parser.MoveNext();
            if (parser.Current is DocumentStart extra)
            {
                Add(extra.Start, "a second YAML document is not allowed");
            }

            // Read the rest of the stream, so that a defect anywhere fails the read
            Drain();
            return new YamlStrictDocument(root, _problems, null);
        }

        /// <summary>
        ///     Reads the remaining events without building anything.
        /// </summary>
        private void Drain()
        {
            while (parser.MoveNext())
            {
                // Each event is only checked by the parser
            }
        }

        /// <summary>
        ///     Adds a problem at a mark.
        /// </summary>
        /// <param name="mark">The zero-based mark.</param>
        /// <param name="detail">The detail text.</param>
        private void Add(Mark mark, string detail)
        {
            var (line, column) = ToPosition(mark);
            _problems.Add(new YamlProblem(line, column, detail));
        }

        /// <summary>
        ///     Builds the node that starts at the current event and leaves the parser after it.
        /// </summary>
        /// <returns>The node.</returns>
        private YamlNode BuildNode()
        {
            switch (parser.Current)
            {
                case Scalar scalar:
                    CheckProperties(scalar);
                    var node = At(
                        new YamlScalarNode { Value = scalar.Value, IsPlain = scalar.Style == ScalarStyle.Plain },
                        scalar.Start);
                    parser.MoveNext();
                    return node;

                case MappingStart mappingStart:
                    CheckProperties(mappingStart);
                    var mapping = At(new YamlMappingNode(), mappingStart.Start);
                    parser.MoveNext();
                    return BuildMapping(mapping);

                case SequenceStart sequenceStart:
                    CheckProperties(sequenceStart);
                    var sequence = At(new YamlSequenceNode(), sequenceStart.Start);
                    parser.MoveNext();
                    while (parser.Current is not SequenceEnd)
                    {
                        sequence.Items.Add(BuildNode());
                    }

                    parser.MoveNext();
                    return sequence;

                case AnchorAlias alias:
                    // The alias is reported and replaced by an empty placeholder; it is never expanded
                    Add(alias.Start, "an alias is not allowed");
                    var placeholder = At(new YamlScalarNode(), alias.Start);
                    parser.MoveNext();
                    return placeholder;

                default:
                    throw new InvalidOperationException("Unexpected YAML event " + parser.Current?.GetType().Name + ".");
            }
        }

        /// <summary>
        ///     Builds the entries of a mapping whose start event was consumed, leaving out complex, merge and repeated
        ///     keys (each reported).
        /// </summary>
        /// <param name="mapping">The mapping node, with its position.</param>
        /// <returns>The mapping node.</returns>
        private YamlMappingNode BuildMapping(YamlMappingNode mapping)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (parser.Current is not MappingEnd)
            {
                var key = BuildNode();
                var value = BuildNode();
                if (key is not YamlScalarNode scalarKey)
                {
                    _problems.Add(new YamlProblem(key.Line, key.Column, "a complex mapping key is not allowed"));
                }
                else if (scalarKey.IsPlain && scalarKey.Value == "<<")
                {
                    _problems.Add(new YamlProblem(key.Line, key.Column, "a merge key (<<) is not allowed"));
                }
                else if (!seen.Add(scalarKey.Value))
                {
                    _problems.Add(new YamlProblem(key.Line, key.Column, $"the key '{scalarKey.Value}' is a duplicate"));
                }
                else
                {
                    mapping.Entries.Add(new KeyValuePair<YamlScalarNode, YamlNode>(scalarKey, value));
                }
            }

            parser.MoveNext();
            return mapping;
        }

        /// <summary>
        ///     Reports an anchor or a tag on a node.
        /// </summary>
        /// <param name="node">The node event.</param>
        private void CheckProperties(NodeEvent node)
        {
            if (!string.IsNullOrEmpty(node.Anchor))
            {
                Add(node.Start, "an anchor is not allowed");
            }

            if (!string.IsNullOrEmpty(node.Tag))
            {
                Add(node.Start, "a tag is not allowed");
            }
        }
    }
}

/// <summary>
///     The result of <see cref="YamlLoader.ReadStrict"/>: the tree of the first document and the constructs outside
///     the strict profile, or the failure of a text that cannot be read.
/// </summary>
/// <param name="root">The root node, or null for an empty or comment-only text or a failure.</param>
/// <param name="problems">The problems in document order.</param>
/// <param name="failure">The failure, or null when the text was read.</param>
internal sealed class YamlStrictDocument(YamlNode? root, IReadOnlyList<YamlProblem> problems, YamlFailure? failure)
{
    /// <summary>
    ///     Gets the root node of the first document, or null when the text holds no document or was not read.
    /// </summary>
    public YamlNode? Root { get; } = root;

    /// <summary>
    ///     Gets the constructs outside the strict profile, with their 1-based positions, in document order.
    /// </summary>
    public IReadOnlyList<YamlProblem> Problems { get; } = problems;

    /// <summary>
    ///     Gets the reason and position why the text could not be read, or null when it was read.
    /// </summary>
    public YamlFailure? Failure { get; } = failure;
}

/// <summary>
///     The result of <see cref="YamlLoader.Load"/>: the tree of the first document and the number of documents, or
///     the failure of a text that cannot be read.
/// </summary>
/// <param name="root">The root node, or null when the text holds no document or was not read.</param>
/// <param name="documentCount">The number of documents in the text (zero for a failure).</param>
/// <param name="failure">The failure, or null when the text was read.</param>
internal sealed class YamlLoadedDocument(YamlNode? root, int documentCount, YamlFailure? failure)
{
    /// <summary>
    ///     Gets the root node of the first document, or null when the text holds no document or was not read.
    /// </summary>
    public YamlNode? Root { get; } = root;

    /// <summary>
    ///     Gets the number of documents in the text, so that a caller can refuse more than one.
    /// </summary>
    public int DocumentCount { get; } = documentCount;

    /// <summary>
    ///     Gets the reason and position why the text could not be read, or null when it was read.
    /// </summary>
    public YamlFailure? Failure { get; } = failure;
}

/// <summary>
///     A construct outside the strict profile, at its 1-based position.
/// </summary>
/// <param name="Line">The line (1-based).</param>
/// <param name="Column">The column (1-based).</param>
/// <param name="Detail">The detail text of the diagnostic, for example "an anchor is not allowed".</param>
internal readonly record struct YamlProblem(int Line, int Column, string Detail);

/// <summary>
///     Why a YAML text could not be read, at the 1-based position of the problem.
/// </summary>
/// <remarks>
///     It holds only SbomMark's own data, so that no SharpYaml type reaches the callers of the loader.
/// </remarks>
/// <param name="Line">The line (1-based).</param>
/// <param name="Column">The column (1-based).</param>
/// <param name="Reason">What is wrong, without the position.</param>
internal readonly record struct YamlFailure(int Line, int Column, string Reason)
{
    /// <summary>
    ///     Gets the reason followed by the position, for a message that has no separate location:
    ///     <c>{reason} (line L, column C)</c>.
    /// </summary>
    public string Message => string.Create(CultureInfo.InvariantCulture, $"{Reason} (line {Line}, column {Column})");
}
