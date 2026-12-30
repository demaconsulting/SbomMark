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

#if NET10_0_OR_GREATER
using System.Reflection;
using System.Text;
using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the SharpYaml behaviors that the core library relies on to read decoration files and
///     license policy files, which may come from untrusted authors.
/// </summary>
/// <remarks>
///     The core library reads YAML only through its YamlLoader unit: the parsing events (with a nesting limit) for the
///     strict decoration profile and the whole-text pass, and the bounded deserializer for license policies. These
///     tests pin, directly against the library, the behaviors that SbomMark's own tests cannot show on their own: the
///     fixed limits, the lenient places that SbomMark guards itself (repeated keys, unknown tags, later documents,
///     merge keys) and the zero-based marks. They use only the public API of the package with explicit limits, and
///     never the unbounded model loader, so that a SharpYaml upgrade that changes one of them fails here first.
///     SharpYaml is used by the core library only, which targets <c>net10.0</c> and <c>net11.0</c>, so this class
///     compiles to nothing on <c>net481</c>.
/// </remarks>
public class SharpYamlTests
{
    /// <summary>
    ///     The nesting limit of the core library, written out so that the tests do not depend on the library default.
    /// </summary>
    private const int MaxDepth = 64;

    /// <summary>
    ///     The options of the license policy reader: the Core schema and the fixed limits.
    /// </summary>
    private static readonly YamlSerializerOptions Options = new()
    {
        MaxDepth = MaxDepth,
        MaxAliasExpansion = 100_000,
        Schema = YamlSchemaKind.Core,
    };

    /// <summary>
    ///     Reads every parsing event of a text with the nesting limit of the core library.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>The events in order.</returns>
    private static List<ParsingEvent> Events(string text)
    {
        using var reader = new StringReader(text);
        var parser = Parser.CreateParser(reader, MaxDepth);
        var events = new List<ParsingEvent>();
        while (parser.MoveNext())
        {
            events.Add(parser.Current!);
        }

        return events;
    }

    /// <summary>
    ///     Builds a document whose aliases expand to far more nodes than the fixed bound (nine aliases per level, six
    ///     levels: more than half a million nodes from a few hundred bytes).
    /// </summary>
    /// <returns>The text of the document.</returns>
    private static string AliasFanOut()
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
    ///     Proves that the assembly is the SharpYaml package, whatever its version: the behavior that SbomMark relies
    ///     on is proved by the other tests of this class, which fail when a release changes it.
    /// </summary>
    [Fact]
    public void SharpYaml_Assembly_IsTheExpectedPackage()
    {
        // Arrange: the assembly of the library
        var assembly = typeof(YamlSerializer).Assembly;

        // Act: read its name and its informational version
        var name = assembly.GetName().Name;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        // Assert: the package is SharpYaml, and it reports a version
        Assert.Equal("SharpYaml", name);
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Proves that the parser exposes each scalar with its text, its style and its zero-based mark, so that every
    ///     scalar can stay a string and a message can name a position.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_Scalars_ExposeTextStyleAndZeroBasedMarks()
    {
        // Act: parse a plain, a quoted and a block scalar on known lines
        var scalars = Events("a: 1.10\nb: \"1.10\"\nc: |\n  text\n").OfType<Scalar>().ToList();

        // Assert: the values are text, the styles differ, and the marks count from zero
        Assert.Equal(["a", "1.10", "b", "1.10", "c", "text\n"], scalars.Select(s => s.Value).ToArray());
        Assert.Equal(ScalarStyle.Plain, scalars[1].Style);
        Assert.Equal(ScalarStyle.DoubleQuoted, scalars[3].Style);
        Assert.Equal(ScalarStyle.Literal, scalars[5].Style);
        Assert.Equal((0, 3), (scalars[1].Start.Line, scalars[1].Start.Column));
        Assert.Equal((1, 3), (scalars[3].Start.Line, scalars[3].Start.Column));
    }

    /// <summary>
    ///     Proves that anchors, aliases and tags are exposed on the events, that a merge key is an ordinary scalar, and
    ///     that a repeated key is visible as two scalar events, so that the strict profile can report each of them.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_AnchorsAliasesTagsAndDuplicateKeys_Exposed()
    {
        // Act: parse an anchor with an alias, a tag, a merge key and a repeated key
        var events = Events("a: &x [1]\nb: *x\nc: !!str 5\n<<: {d: 1}\ne: 1\ne: 2\n");

        // Assert: the anchor, the alias (with its name), the resolved tag, the merge key and both keys are visible
        Assert.Equal("x", Assert.Single(events.OfType<SequenceStart>()).Anchor);
        Assert.Equal("x", Assert.Single(events.OfType<AnchorAlias>()).Value);
        Assert.Contains(events.OfType<Scalar>(), s => s.Tag == "tag:yaml.org,2002:str" && s.Value == "5");
        Assert.Contains(events.OfType<Scalar>(), s => s.Value == "<<" && s.Style == ScalarStyle.Plain);
        Assert.Equal(2, events.OfType<Scalar>().Count(s => s.Value == "e"));
        Assert.All(events.OfType<Scalar>().Where(s => s.Value == "e"), s => Assert.True(string.IsNullOrEmpty(s.Tag)));
    }

    /// <summary>
    ///     Proves that every document of a stream is visible as a document event, that JSON (with tabs between tokens)
    ///     parses as YAML, and that a syntax error throws a <see cref="YamlException"/> with a reason and a
    ///     zero-based position.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_DocumentsJsonAndErrors_Reported()
    {
        // Act: two documents, a JSON text and a flow sequence that is not closed
        var documents = Events("a: 1\n---\nb: 2\n").OfType<DocumentStart>().ToList();
        var json = Events("{\n\t\"a\": [true,\t\"x\"]\n}").OfType<Scalar>().ToList();
        var error = Assert.ThrowsAny<YamlException>(() => Events("schema: [unclosed\n"));

        // Assert: both documents with their marks, the JSON scalars with their styles, and the error position
        Assert.Equal([(0, 0), (1, 0)], documents.Select(d => (d.Start.Line, d.Start.Column)).ToArray());
        Assert.Equal(["a", "true", "x"], json.Select(s => s.Value).ToArray());
        Assert.Equal(ScalarStyle.DoubleQuoted, json[0].Style);
        Assert.Equal(ScalarStyle.Plain, json[1].Style);
        Assert.False(string.IsNullOrEmpty(error.Reason));
        Assert.Equal((1, 0), (error.Start.Line, error.Start.Column));
    }

    /// <summary>
    ///     Proves that the parser keeps <c>yes</c>, <c>no</c>, <c>on</c>, <c>off</c>, <c>010</c> and <c>1.10</c> as the
    ///     plain text written, so that no value of a decoration or a policy is typed by the library.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_YesNoOnOffAndVersion_StayPlainText()
    {
        // Act: parse the words that YAML 1.1 read as booleans, a number with a leading zero and a version
        var values = Events("[yes, no, on, off, 010, 1.10]").OfType<Scalar>().ToList();

        // Assert: the text as written, in the plain style
        Assert.Equal(["yes", "no", "on", "off", "010", "1.10"], values.Select(s => s.Value).ToArray());
        Assert.All(values, s => Assert.Equal(ScalarStyle.Plain, s.Style));
    }

    /// <summary>
    ///     Proves that a NUL or another control character outside the YAML character set throws a
    ///     <see cref="YamlException"/> at its position, plain or quoted, while the replacement character U+FFFD loads.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_ControlCharacter_ThrowsYamlException()
    {
        // Act: a NUL, a control character in a plain and in a quoted scalar, and the replacement character
        var nul = Assert.ThrowsAny<YamlException>(() => Events("a: b\0c\n"));
        var plain = Assert.ThrowsAny<YamlException>(() => Events("a: b\u0001c\n"));
        var quoted = Assert.ThrowsAny<YamlException>(() => Events("a: \"b\u0001c\"\n"));
        var replacementCharacter = char.ConvertFromUtf32(0xFFFD);
        var replacement = Events("a: b" + replacementCharacter + "c\n").OfType<Scalar>().Last();

        // Assert: each failure is at the character (zero-based), and the replacement character is text
        Assert.Equal((0, 4), (nul.Start.Line, nul.Start.Column));
        Assert.Equal((0, 4), (plain.Start.Line, plain.Start.Column));
        Assert.Equal((0, 5), (quoted.Start.Line, quoted.Start.Column));
        Assert.Contains("character", plain.Reason, StringComparison.Ordinal);
        Assert.Equal("b" + replacementCharacter + "c", replacement.Value);
    }

    /// <summary>
    ///     Proves that a document is read into a node tree of mappings, sequences and scalars, whose positions count
    ///     from zero.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NodeTree_HasScalarSequenceMappingAndZeroBasedMarks()
    {
        // Act: read a mapping that holds a mapping that holds a sequence
        var root = YamlSerializer.Deserialize<YamlElement>("allow:\n  list: [MIT]\n", Options);

        // Assert: the key is at line 0 and column 0, the inner sequence at line 1 and column 8
        var mapping = Assert.IsType<YamlMapping>(root);
        var (key, value) = mapping[0];
        var inner = Assert.IsType<YamlMapping>(value);
        var list = Assert.IsType<YamlSequence>(inner[0].Value);
        var keyMark = Assert.IsType<YamlValue>(key).Scalar.Start;
        Assert.Equal("allow", ((YamlValue)key).Value);
        Assert.Equal((0, 0), (keyMark.Line, keyMark.Column));
        Assert.Equal((1, 8), (list.SequenceStart.Start.Line, list.SequenceStart.Start.Column));
        Assert.Equal("MIT", Assert.IsType<YamlValue>(Assert.Single(list)).Value);
    }

    /// <summary>
    ///     Proves that a key with no value loads as an empty plain scalar, a quoted empty string as an empty scalar of
    ///     another style, and <c>~</c> as its text, so that every policy value can be read as text.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_KeyWithNoValue_IsEmptyPlainScalar()
    {
        // Act: a bare key, a quoted empty string and a tilde
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("a:\nb: ''\nc: ~\n", Options));
        var bare = Assert.IsType<YamlValue>(root[0].Value);
        var quoted = Assert.IsType<YamlValue>(root[1].Value);
        var tilde = Assert.IsType<YamlValue>(root[2].Value);

        // Assert: the texts and styles
        Assert.Equal(string.Empty, bare.Value);
        Assert.Equal(ScalarStyle.Plain, bare.Scalar.Style);
        Assert.Equal(string.Empty, quoted.Value);
        Assert.NotEqual(ScalarStyle.Plain, quoted.Scalar.Style);
        Assert.Equal("~", tilde.Value);
    }

    /// <summary>
    ///     Proves that a tag is accepted by the deserializer and exposed on the node, with the spelling of the YAML 1.2
    ///     Core schema tags that SbomMark allows, which is why the license policy reader rejects other tags itself.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_CustomTag_IsAcceptedAndExposedOnTheNode()
    {
        // Act: the seven Core schema tags, the non-specific tag, a custom tag, a verbatim tag and an untagged value
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>(
            "a: !!str x\nb: !!int 1\nc: !!float 1.5\nd: !!bool true\ne: !!null ~\nf: !!seq []\ng: !!map {}\n" +
            "h: ! x\ni: !custom x\nj: !<tag:example.com,2000:t> {y: 1}\nk: plain\n",
            Options));
        var tags = root.Select(pair => pair.Value!.Tag).ToArray();

        // Assert: the tags as the parser resolved them; an untagged node has no tag text
        Assert.Equal(
            [
                "tag:yaml.org,2002:str", "tag:yaml.org,2002:int", "tag:yaml.org,2002:float", "tag:yaml.org,2002:bool",
                "tag:yaml.org,2002:null", "tag:yaml.org,2002:seq", "tag:yaml.org,2002:map", "!", "!custom",
                "tag:example.com,2000:t",
            ],
            tags.Take(10).ToArray());
        Assert.True(string.IsNullOrEmpty(tags[10]));
    }

    /// <summary>
    ///     Proves that a merge key is an ordinary key and is not expanded, so that a policy never merges mappings.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_MergeKey_IsAnOrdinaryKey()
    {
        // Act: a mapping with a merge key that names an aliased mapping
        var root = Assert.IsType<YamlMapping>(
            YamlSerializer.Deserialize<YamlElement>("base: &b {x: 1}\nd:\n  <<: *b\n", Options));
        var d = Assert.IsType<YamlMapping>(root[1].Value);

        // Assert: one key named <<, whose value is a copy of the aliased mapping
        Assert.Single(d);
        Assert.Equal("<<", Assert.IsType<YamlValue>(d[0].Key).Value);
        Assert.IsType<YamlMapping>(d[0].Value);
    }

    /// <summary>
    ///     Proves that a mapping that holds a key twice loads, and that a keyed lookup of such a mapping throws
    ///     <see cref="ArgumentException"/>, which is why SbomMark detects a repeated key itself and reads a mapping
    ///     only by enumeration.
    /// </summary>
    [Fact]
    public void SharpYaml_YamlMapping_DuplicateKey_LoadsButLookupThrowsArgumentException()
    {
        // Act: a mapping with the key a twice
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("a: 1\nb: 2\na: 3\n", Options));

        // Assert: three entries, and a lookup of any key (even a missing one) throws
        Assert.Equal(3, root.Count);
        Assert.Throws<ArgumentException>(() => root.ContainsKey("missing"));
    }

    /// <summary>
    ///     Proves that the deserializer reads the first document only and ignores a later one even when it is
    ///     malformed, which is why SbomMark parses the whole text to events first and counts the documents.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_MalformedSecondDocument_IsIgnored()
    {
        // Act: a valid first document and a malformed second one
        var root = YamlSerializer.Deserialize<YamlElement>("a: 1\n---\nb: [unclosed\n", Options);

        // Assert: the first document is returned and no error is raised
        Assert.Single(Assert.IsType<YamlMapping>(root));
    }

    /// <summary>
    ///     Proves that the alias expansion limit bounds a document whose aliases fan out, so that it fails as a
    ///     <see cref="YamlException"/> instead of expanding without end.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_AliasFanOut_IsBoundedByMaxAliasExpansion()
    {
        // Act: read the alias bomb with the bounded options
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(AliasFanOut(), Options));

        // Assert: the reason names the limit
        Assert.Contains("100000", failure.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the deserializer refuses a document nested beyond 64 levels with a <see cref="YamlException"/>
    ///     that names the limit, and that 64 levels still load.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NestingBeyondSixtyFour_ThrowsYamlException()
    {
        // Act: 64 and 65 nested flow sequences
        var loaded = YamlSerializer.Deserialize<YamlElement>(new string('[', 64) + new string(']', 64), Options);
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(new string('[', 65) + new string(']', 65), Options));

        // Assert: 64 levels load, and the 65th level fails at its position
        Assert.NotNull(loaded);
        Assert.Contains("maximum nesting depth of 64", failure.Reason, StringComparison.Ordinal);
        Assert.Equal((0, 64), (failure.Start.Line, failure.Start.Column));
    }

    /// <summary>
    ///     Proves that the deserializer refuses a document nested a hundred thousand levels with a
    ///     <see cref="YamlException"/> and does not overflow the stack, so that the nesting limit protects the process.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NestingOneHundredThousand_FailsWithoutStackOverflow()
    {
        // Act / Assert: flow and block nesting both fail (a stack overflow would end the test process, not fail this test)
        Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(new string('[', 100_000) + new string(']', 100_000), Options));
        Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(string.Concat(Enumerable.Repeat("- ", 100_000)) + "x", Options));
    }

    /// <summary>
    ///     Proves that the event parser created with a nesting limit of 64 refuses the 65th level with a
    ///     <see cref="YamlException"/> at its position, flow and block, and reads 64 levels.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_NestingBeyondSixtyFour_ThrowsYamlException()
    {
        // Arrange: 65 levels of block mappings, two spaces deeper per level
        var block = string.Concat(Enumerable.Range(0, 65).Select(i => new string(' ', i * 2) + "k:\n")) +
                    new string(' ', 130) + "v\n";

        // Act: 64 and 65 nested flow sequences, and the block mappings
        var loaded = Events(new string('[', 64) + new string(']', 64));
        var flow = Assert.ThrowsAny<YamlException>(() => Events(new string('[', 65) + new string(']', 65)));
        var blocks = Assert.ThrowsAny<YamlException>(() => Events(block));

        // Assert: 64 levels give 64 sequence starts; the failures name the limit at the level that exceeds it
        Assert.Equal(64, loaded.OfType<SequenceStart>().Count());
        Assert.Contains("maximum nesting depth of 64", flow.Reason, StringComparison.Ordinal);
        Assert.Equal((0, 64), (flow.Start.Line, flow.Start.Column));
        Assert.Equal(64, blocks.Start.Line);
    }

    /// <summary>
    ///     Proves that the event parser refuses a text nested a hundred thousand levels with a
    ///     <see cref="YamlException"/> and does not overflow the stack.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_NestingOneHundredThousand_FailsWithoutStackOverflow()
    {
        // Act / Assert: flow and block nesting both fail (a stack overflow would end the test process, not fail this test)
        Assert.ThrowsAny<YamlException>(() => Events(new string('[', 100_000) + new string(']', 100_000)));
        Assert.ThrowsAny<YamlException>(() => Events(string.Concat(Enumerable.Repeat("- ", 100_000)) + "x"));
    }

    /// <summary>
    ///     Proves that the stream overload decodes strictly and throws for a byte that is not UTF-8, which is why
    ///     SbomMark decodes files itself (an invalid byte becomes U+FFFD) and passes text to the library.
    /// </summary>
    [Fact]
    public void SharpYaml_DeserializeStream_InvalidUtf8_ThrowsDecoderFallbackException()
    {
        // Arrange: the bytes of "a: " followed by 0xFF and a line feed
        byte[] bytes = [0x61, 0x3A, 0x20, 0xFF, 0x0A];
        using var stream = new MemoryStream(bytes);

        // Act / Assert: the stream is refused, and the same bytes decoded by SbomMark's route load as U+FFFD
        Assert.Throws<DecoderFallbackException>(() => YamlSerializer.Deserialize<YamlElement>(stream, Options));
        var decoded = YamlSerializer.Deserialize<YamlElement>(Encoding.UTF8.GetString(bytes), Options);
        var value = Assert.IsType<YamlValue>(Assert.IsType<YamlMapping>(decoded)[0].Value);
        Assert.Equal(char.ConvertFromUtf32(0xFFFD), value.Value);
    }
}
#endif
