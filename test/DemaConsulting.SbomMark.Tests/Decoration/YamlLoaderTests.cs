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
using DemaConsulting.SbomMark.Decoration;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Unit tests for the <see cref="YamlLoader"/> class: the strict read of decoration files, the bounded load of
///     license policy files, the fixed limits, the 1-based positions and the failures.
/// </summary>
public class YamlLoaderTests
{
    /// <summary>
    ///     Builds a document whose aliases expand to far more nodes than the fixed bound (nine aliases per level, six
    ///     levels: more than half a million nodes from a few hundred bytes).
    /// </summary>
    /// <returns>The text of the document.</returns>
    internal static string AliasBomb()
    {
        var text = new StringBuilder("l0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            var items = string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9));
            text.Append($"l{level}: &l{level} [{items}]\n");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Builds flow sequences nested to a depth.
    /// </summary>
    /// <param name="depth">The number of levels.</param>
    /// <returns>The text.</returns>
    internal static string Nested(int depth) => new string('[', depth) + new string(']', depth);

    /// <summary>
    ///     Reads a text strictly and asserts that it was read.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The result.</returns>
    private static YamlStrictDocument ReadStrict(string text)
    {
        var document = YamlLoader.ReadStrict(text);
        Assert.Null(document.Failure);
        return document;
    }

    /// <summary>
    ///     Reads a text strictly and returns its failure.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The failure.</returns>
    private static YamlFailure StrictFailure(string text)
    {
        var document = YamlLoader.ReadStrict(text);
        Assert.Null(document.Root);
        Assert.Empty(document.Problems);
        return Assert.NotNull(document.Failure);
    }

    /// <summary>
    ///     Loads a text and returns its failure.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The failure.</returns>
    private static YamlFailure LoadFailure(string text)
    {
        var document = YamlLoader.Load(text);
        Assert.Null(document.Root);
        return Assert.NotNull(document.Failure);
    }

    /// <summary>
    ///     Proves that the strict read keeps every scalar as the text written, records the plain style, and gives
    ///     every node its 1-based position.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_Scalars_TextStyleAndOneBasedPositions()
    {
        // Act: a plain version, a quoted version, a YAML 1.1 boolean word, a block scalar and a nested sequence
        var root = Assert.IsType<YamlMappingNode>(
            ReadStrict("a: 1.10\nb: \"1.10\"\nc: yes\nd: |\n  text\ne:\n  - x\n").Root);

        // Assert: the texts and styles
        var values = root.Entries.Select(e => e.Value).ToList();
        var a = Assert.IsType<YamlScalarNode>(values[0]);
        var b = Assert.IsType<YamlScalarNode>(values[1]);
        var c = Assert.IsType<YamlScalarNode>(values[2]);
        var d = Assert.IsType<YamlScalarNode>(values[3]);
        var e = Assert.IsType<YamlSequenceNode>(values[4]);
        Assert.Equal(("1.10", true), (a.Value, a.IsPlain));
        Assert.Equal(("1.10", false), (b.Value, b.IsPlain));
        Assert.Equal(("yes", true), (c.Value, c.IsPlain));
        Assert.Equal(("text\n", false), (d.Value, d.IsPlain));

        // Assert: the 1-based positions of the root, a key, a value and the sequence item
        Assert.Equal((1, 1), (root.Line, root.Column));
        Assert.Equal((2, 1), (root.Entries[1].Key.Line, root.Entries[1].Key.Column));
        Assert.Equal((2, 4), (b.Line, b.Column));
        Assert.Equal((7, 5), (e.Items[0].Line, e.Items[0].Column));
    }

    /// <summary>
    ///     Proves that the strict read reports an anchor, an alias, a tag, a merge key, a complex key and a repeated
    ///     key with their positions, in document order, and leaves the rejected keys out of the mapping.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_ForbiddenConstructs_ReportedWithPositions()
    {
        // Act: one of each construct, on its own line
        var document = ReadStrict("a: &x [1]\nb: *x\nc: !!str 5\n<<: {d: 1}\n? [k]\n: v\nc: again\n");

        // Assert: each problem with its position and its detail, in document order
        Assert.Equal(
            [
                new YamlProblem(1, 4, "an anchor is not allowed"),
                new YamlProblem(2, 4, "an alias is not allowed"),
                new YamlProblem(3, 4, "a tag is not allowed"),
                new YamlProblem(4, 1, "a merge key (<<) is not allowed"),
                new YamlProblem(5, 3, "a complex mapping key is not allowed"),
                new YamlProblem(7, 1, "the key 'c' is a duplicate"),
            ],
            document.Problems.ToArray());

        // Assert: the merge, complex and repeated keys are left out; the alias is an empty placeholder
        var root = Assert.IsType<YamlMappingNode>(document.Root);
        Assert.Equal(["a", "b", "c"], root.Entries.Select(e => e.Key.Value).ToArray());
        Assert.Equal(string.Empty, Assert.IsType<YamlScalarNode>(root.Find("b")).Value);
        Assert.Equal("5", Assert.IsType<YamlScalarNode>(root.Find("c")).Value);
    }

    /// <summary>
    ///     Proves that the strict read reports every anchor and alias of an alias bomb and never expands an alias: the
    ///     tree has one placeholder per alias written.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_AliasBomb_ReportedWithoutExpansion()
    {
        // Act: read the alias bomb
        var document = ReadStrict(AliasBomb());

        // Assert: 7 anchors and 54 aliases are reported, and the last level holds nine empty placeholders
        Assert.Equal(7, document.Problems.Count(p => p.Detail == "an anchor is not allowed"));
        Assert.Equal(54, document.Problems.Count(p => p.Detail == "an alias is not allowed"));
        var root = Assert.IsType<YamlMappingNode>(document.Root);
        var last = Assert.IsType<YamlSequenceNode>(root.Find("l6"));
        Assert.Equal(9, last.Items.Count);
        Assert.All(last.Items, item => Assert.Equal(string.Empty, Assert.IsType<YamlScalarNode>(item).Value));
    }

    /// <summary>
    ///     Proves that a second document is reported at its marker while the tree is the first document, and that a
    ///     syntax error in the second document fails the read.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_SecondDocument_Reported()
    {
        // Act: two valid documents, and a valid first document with a malformed second one
        var document = ReadStrict("a: 1\n---\nb: 2\n");
        var failure = StrictFailure("a: 1\n---\nb: [unclosed\n");

        // Assert: the problem at the marker, the first document as the tree, and the failure in the second document
        Assert.Equal(new YamlProblem(2, 1, "a second YAML document is not allowed"), Assert.Single(document.Problems));
        Assert.Equal("a", Assert.Single(Assert.IsType<YamlMappingNode>(document.Root).Entries).Key.Value);
        Assert.Equal(4, failure.Line);
    }

    /// <summary>
    ///     Proves that an empty or comment-only text has no root and that a document with only a marker is an empty
    ///     plain scalar.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_EmptyCommentOnlyAndMarkerOnly_NoRootOrEmptyScalar()
    {
        // Act: an empty text, a comment and a marker
        var empty = ReadStrict(string.Empty);
        var comment = ReadStrict("# nothing\n");
        var marker = ReadStrict("---\n");

        // Assert: no root twice, then an empty plain scalar
        Assert.Null(empty.Root);
        Assert.Null(comment.Root);
        var scalar = Assert.IsType<YamlScalarNode>(marker.Root);
        Assert.Equal((string.Empty, true), (scalar.Value, scalar.IsPlain));
    }

    /// <summary>
    ///     Proves that JSON, with tabs between its tokens, is read as YAML flow style: quoted keys and values are not
    ///     plain, and the words true and 1.0 are plain text.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_Json_ReadAsFlowStyle()
    {
        // Act: a JSON object with a tab before each member
        var root = Assert.IsType<YamlMappingNode>(
            ReadStrict("{\n\t\"name\": \"A\",\n\t\"items\": [true,\t1.0]\n}").Root);

        // Assert: the quoted value and the plain words
        var name = Assert.IsType<YamlScalarNode>(root.Find("name"));
        var items = Assert.IsType<YamlSequenceNode>(root.Find("items"));
        Assert.Equal(("A", false), (name.Value, name.IsPlain));
        Assert.Equal(["true", "1.0"], items.Items.Select(i => ((YamlScalarNode)i).Value).ToArray());
        Assert.All(items.Items, i => Assert.True(((YamlScalarNode)i).IsPlain));
    }

    /// <summary>
    ///     Proves that the bounded load reads one document into the same tree as the strict read, with 1-based positions.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_OrdinaryDocument_ReturnsTree()
    {
        // Act: a policy-shaped document
        var document = YamlLoader.Load("schema: x\nallow: [MIT, 'Apache-2.0']\nempty:\n");

        // Assert: one document, the scalars as text with their styles and positions
        Assert.Null(document.Failure);
        Assert.Equal(1, document.DocumentCount);
        var root = Assert.IsType<YamlMappingNode>(document.Root);
        var allow = Assert.IsType<YamlSequenceNode>(root.Find("allow"));
        var quoted = Assert.IsType<YamlScalarNode>(allow.Items[1]);
        var empty = Assert.IsType<YamlScalarNode>(root.Find("empty"));
        Assert.Equal("x", Assert.IsType<YamlScalarNode>(root.Find("schema")).Value);
        Assert.Equal(("Apache-2.0", false), (quoted.Value, quoted.IsPlain));
        Assert.Equal((2, 14), (quoted.Line, quoted.Column));
        Assert.Equal((string.Empty, true), (empty.Value, empty.IsPlain));
    }

    /// <summary>
    ///     Proves that the bounded load expands aliases within the bound into copies of their anchors.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AliasesWithinBound_Expanded()
    {
        // Act: a list anchored once and used twice more
        var document = YamlLoader.Load("a: &list [MIT, BSD-3-Clause]\nb: *list\nc: [*list]\n");

        // Assert: both aliases read as the list
        var root = Assert.IsType<YamlMappingNode>(document.Root);
        var b = Assert.IsType<YamlSequenceNode>(root.Find("b"));
        var c = Assert.IsType<YamlSequenceNode>(Assert.Single(Assert.IsType<YamlSequenceNode>(root.Find("c")).Items));
        Assert.Equal(["MIT", "BSD-3-Clause"], b.Items.Select(i => ((YamlScalarNode)i).Value).ToArray());
        Assert.Equal(2, c.Items.Count);
    }

    /// <summary>
    ///     Proves that an alias bomb fails the bounded load with a reason that names the limit.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AliasExpansionBomb_Fails()
    {
        // Act: load the alias bomb
        var failure = LoadFailure(AliasBomb());

        // Assert: the limit is named
        Assert.Contains("100000", failure.Reason, StringComparison.Ordinal);
        Assert.True(failure.Line >= 1);
    }

    /// <summary>
    ///     Proves that a repeated key fails the bounded load at the repeated key, in any nested mapping and whatever
    ///     the style of the key.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_DuplicateKey_FailsAtSecondKey()
    {
        // Act: a repeated top-level key, and a repeated key in a nested mapping written once quoted
        var top = LoadFailure("allow: [MIT]\ndeny: []\nallow: [MIT]\n");
        var nested = LoadFailure("exceptions:\n  - match: x\n    'match': y\n");

        // Assert: the reason and the position of the second key
        Assert.Equal(new YamlFailure(3, 1, "the key 'allow' is a duplicate"), top);
        Assert.Equal(new YamlFailure(3, 5, "the key 'match' is a duplicate"), nested);
    }

    /// <summary>
    ///     Proves that a key that is not a scalar fails the bounded load at the key.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_ComplexKey_Fails()
    {
        // Act: a sequence as a key
        var failure = LoadFailure("? [k]\n: v\n");

        // Assert: the reason and the position of the key
        Assert.Equal(new YamlFailure(1, 3, "a complex mapping key is not allowed"), failure);
    }

    /// <summary>
    ///     Proves that a tag outside the YAML 1.2 Core schema fails the bounded load at the node, while the Core
    ///     schema tags and the non-specific tag are accepted.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_UnknownTag_FailsAndCoreTagsAccepted()
    {
        // Act: the seven Core schema tags and the non-specific tag, a custom tag, a verbatim tag and !!binary
        var core = YamlLoader.Load(
            "a: !!str x\nb: !!int 1\nc: !!float 1.5\nd: !!bool true\ne: !!null ~\nf: !!seq []\ng: !!map {}\nh: ! x\n");
        var custom = LoadFailure("a: [x, !custom y]\n");
        var verbatim = LoadFailure("a: !<tag:example.com,2000:t> {y: 1}\n");
        var binary = LoadFailure("a: !!binary aGk=\n");

        // Assert: the Core document loads as text, and each other tag fails at its node
        Assert.Null(core.Failure);
        Assert.Equal("1", Assert.IsType<YamlScalarNode>(Assert.IsType<YamlMappingNode>(core.Root).Find("b")).Value);
        Assert.Equal(new YamlFailure(1, 8, "the tag '!custom' is not allowed"), custom);
        Assert.Equal(new YamlFailure(1, 4, "the tag 'tag:example.com,2000:t' is not allowed"), verbatim);
        Assert.Equal("the tag 'tag:yaml.org,2002:binary' is not allowed", binary.Reason);
    }

    /// <summary>
    ///     Proves that an alias without an anchor, or before its anchor, fails the bounded load at the alias, also in
    ///     a later document, where the anchors of the first document are not visible.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_UnknownOrForwardAlias_Fails()
    {
        // Act: an unknown alias, a forward alias, and an alias in a second document to an anchor of the first
        var unknown = LoadFailure("a: *nope\n");
        var forward = LoadFailure("a: *x\nb: &x 1\n");
        var later = LoadFailure("a: &x 1\n---\nb: *x\n");

        // Assert: each at the alias
        Assert.Equal(new YamlFailure(1, 4, "the alias '*nope' has no anchor before it"), unknown);
        Assert.Equal((1, 4), (forward.Line, forward.Column));
        Assert.Equal((3, 4), (later.Line, later.Column));
    }

    /// <summary>
    ///     Proves that the bounded load counts the documents and returns the first one.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_MultipleDocuments_CountedAndFirstReturned()
    {
        // Act: three documents, and an empty text
        var three = YamlLoader.Load("a: 1\n---\nb: 2\n---\nc: 3\n");
        var none = YamlLoader.Load("# nothing\n");

        // Assert: the count and the first document; no document and no root for the empty text
        Assert.Equal(3, three.DocumentCount);
        Assert.Equal("a", Assert.Single(Assert.IsType<YamlMappingNode>(three.Root).Entries).Key.Value);
        Assert.Equal((0, null, null), (none.DocumentCount, none.Root, none.Failure));
    }

    /// <summary>
    ///     Proves that a malformed later document fails the bounded load, although the deserializer reads only the
    ///     first document.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_MalformedLaterDocument_Fails()
    {
        // Act: a valid first document and a malformed second one
        var failure = LoadFailure("a: 1\n---\nb: [unclosed\n");

        // Assert: the failure is in the second document
        Assert.Equal(4, failure.Line);
        Assert.False(string.IsNullOrEmpty(failure.Reason));
    }

    /// <summary>
    ///     Proves that the fixed limits are 64 levels of nesting and 100,000 alias-expanded nodes.
    /// </summary>
    [Fact]
    public void YamlLoader_Limits_AreSixtyFourAndOneHundredThousand()
    {
        // Act / Assert: the documented limits
        Assert.Equal(64, YamlLoader.MaxNestingDepth);
        Assert.Equal(100_000, YamlLoader.MaxAliasExpansion);
    }

    /// <summary>
    ///     Proves that 64 levels of nesting are read, in flow and in block style.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_NestingAtLimit_Loads()
    {
        // Arrange: 64 levels of block mappings, two spaces deeper per level
        var block = string.Concat(Enumerable.Range(0, 63).Select(i => new string(' ', i * 2) + "k:\n")) +
                    new string(' ', 126) + "k: v\n";

        // Act: 64 flow sequences and the block mappings
        var flow = ReadStrict(Nested(64));
        var blocks = ReadStrict(block);

        // Assert: both have a root
        Assert.IsType<YamlSequenceNode>(flow.Root);
        Assert.IsType<YamlMappingNode>(blocks.Root);
    }

    /// <summary>
    ///     Proves that the 65th level of nesting fails the strict read at its 1-based position with a reason that
    ///     names the limit.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_NestingBeyondLimit_FailsWithPosition()
    {
        // Act: 65 flow sequences
        var failure = StrictFailure(Nested(65));

        // Assert: the 65th bracket, and the limit named
        Assert.Equal((1, 65), (failure.Line, failure.Column));
        Assert.Contains("maximum nesting depth of 64", failure.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the 65th level of nesting fails the bounded load at its 1-based position.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_NestingBeyondLimit_FailsWithPosition()
    {
        // Act: a key whose value is 64 flow sequences (65 levels with the mapping)
        var failure = LoadFailure("allow: " + Nested(64) + "\n");

        // Assert: the 64th bracket, and the limit named
        Assert.Equal((1, 71), (failure.Line, failure.Column));
        Assert.Contains("maximum nesting depth of 64", failure.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a text nested a hundred thousand levels fails both reads without overflowing the stack (an
    ///     overflow would end the test process, not fail this test).
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_NestingOneHundredThousand_FailsWithoutStackOverflow()
    {
        // Arrange: flow and block nesting
        var flow = Nested(100_000);
        var block = string.Concat(Enumerable.Repeat("- ", 100_000)) + "x";

        // Act / Assert: every read fails with the limit
        Assert.Contains("64", StrictFailure(flow).Reason, StringComparison.Ordinal);
        Assert.Contains("64", StrictFailure(block).Reason, StringComparison.Ordinal);
        Assert.Contains("64", LoadFailure(flow).Reason, StringComparison.Ordinal);
        Assert.Contains("64", LoadFailure(block).Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a syntax error fails the strict read with the reason of the parser and the 1-based position.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_SyntaxError_ReasonAndOneBasedPosition()
    {
        // Act: a flow sequence that is not closed
        var failure = StrictFailure("schema: [unclosed\n");

        // Assert: the reason of the parser at the first column of the second line
        Assert.Equal(new YamlFailure(2, 1, "While parsing a flow sequence, did not find expected ',' or ']'."), failure);
    }

    /// <summary>
    ///     Proves that a NUL or another control character outside the YAML character set fails both reads at its
    ///     1-based position.
    /// </summary>
    /// <param name="text">The text with the character.</param>
    /// <param name="column">The column of the character.</param>
    [Theory]
    [InlineData("a: b\0c\n", 5)]
    [InlineData("a: b\u0001c\n", 5)]
    [InlineData("a: \"b\u0007c\"\n", 6)]
    [InlineData("a: b\u007Fc\n", 5)]
    public void YamlLoader_ReadStrict_ControlCharacter_Fails(string text, int column)
    {
        // Act: read the text strictly and with the bounded load
        var strict = StrictFailure(text);
        var loaded = LoadFailure(text);

        // Assert: both at the character
        Assert.Equal((1, column), (strict.Line, strict.Column));
        Assert.Equal((1, column), (loaded.Line, loaded.Column));
    }

    /// <summary>
    ///     Proves that the replacement character U+FFFD, which a decoder writes for a byte that is not UTF-8, is read
    ///     as text by both reads.
    /// </summary>
    [Fact]
    public void YamlLoader_ReadStrict_ReplacementCharacter_Loads()
    {
        // Arrange: a value with the replacement character
        var replacement = char.ConvertFromUtf32(0xFFFD);
        var text = "a: b" + replacement + "c\n";

        // Act: read it both ways
        var strict = Assert.IsType<YamlMappingNode>(ReadStrict(text).Root);
        var loaded = Assert.IsType<YamlMappingNode>(YamlLoader.Load(text).Root);

        // Assert: the value keeps the character
        Assert.Equal("b" + replacement + "c", Assert.IsType<YamlScalarNode>(strict.Find("a")).Value);
        Assert.Equal("b" + replacement + "c", Assert.IsType<YamlScalarNode>(loaded.Find("a")).Value);
    }

    /// <summary>
    ///     Proves that the message of a failure is the reason followed by the 1-based line and column.
    /// </summary>
    [Fact]
    public void YamlLoader_Failure_Message_HasReasonLineAndColumn()
    {
        // Act: a repeated key on the third line
        var failure = LoadFailure("a: 1\nb: 2\na: 3\n");

        // Assert: the message
        Assert.Equal("the key 'a' is a duplicate (line 3, column 1)", failure.Message);
    }

    /// <summary>
    ///     Proves that both entry points reject null text.
    /// </summary>
    [Fact]
    public void YamlLoader_NullText_ThrowsArgumentNullException()
    {
        // Act / Assert: null text
        Assert.Throws<ArgumentNullException>(() => YamlLoader.ReadStrict(null!));
        Assert.Throws<ArgumentNullException>(() => YamlLoader.Load(null!));
    }
}
