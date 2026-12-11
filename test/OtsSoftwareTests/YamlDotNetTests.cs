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


using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the YamlDotNet features that the decoration reader uses: the parsing events with
///     source marks, and the anchors, aliases, tags, scalar styles and duplicate keys that the strict profile rejects.
/// </summary>
public class YamlDotNetTests
{
    /// <summary>
    ///     Reads every parsing event of a text.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>The events in order.</returns>
    private static List<ParsingEvent> Events(string text)
    {
        using var reader = new StringReader(text);
        var parser = new Parser(reader);
        var events = new List<ParsingEvent>();
        while (parser.MoveNext())
        {
            events.Add(parser.Current!);
        }

        return events;
    }

    /// <summary>
    ///     Proves that the parser exposes scalars with their line and column marks and their style, so that untyped
    ///     scalars stay text and errors can name a position.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parser_Scalars_ExposeMarksAndStyle()
    {
        // Act: parse a plain, a quoted and a block scalar on known lines
        var scalars = Events("a: 1.10\nb: \"1.10\"\nc: |\n  text\n").OfType<Scalar>().ToList();

        // Assert: the values are text, the styles differ, and the marks are the 1-based positions
        Assert.Equal(new[] { "a", "1.10", "b", "1.10", "c", "text\n" }, scalars.Select(s => s.Value).ToArray());
        Assert.Equal(ScalarStyle.Plain, scalars[1].Style);
        Assert.Equal(ScalarStyle.DoubleQuoted, scalars[3].Style);
        Assert.Equal(ScalarStyle.Literal, scalars[5].Style);
        Assert.Equal((1L, 4L), (scalars[1].Start.Line, scalars[1].Start.Column));
        Assert.Equal((2L, 4L), (scalars[3].Start.Line, scalars[3].Start.Column));
    }

    /// <summary>
    ///     Proves that anchors, aliases and tags are exposed as events and properties, and that a duplicate key is
    ///     visible as two scalar events (nothing is hidden by a typed deserializer).
    /// </summary>
    [Fact]
    public void YamlDotNet_Parser_AnchorsTagsAndDuplicateKeys_Exposed()
    {
        // Act: parse an anchor with an alias, a tag, a merge key and a duplicate key
        var events = Events("a: &x [1]\nb: *x\nc: !!str 5\n<<: {d: 1}\ne: 1\ne: 2\n");

        // Assert: the anchor, the alias, the tag, the merge key and both duplicate keys are all visible
        Assert.Contains(events.OfType<SequenceStart>(), s => !s.Anchor.IsEmpty);
        Assert.Single(events.OfType<AnchorAlias>());
        Assert.Contains(events.OfType<Scalar>(), s => !s.Tag.IsEmpty && s.Value == "5");
        Assert.Contains(events.OfType<Scalar>(), s => s.Value == "<<");
        Assert.Equal(2, events.OfType<Scalar>().Count(s => s.Value == "e"));
    }

    /// <summary>
    ///     Proves that several documents are visible as several document events, that JSON parses as YAML, and that a
    ///     syntax error throws with the position.
    /// </summary>
    [Fact]
    public void YamlDotNet_Parser_DocumentsJsonAndErrors_Reported()
    {
        // Act / Assert: two documents
        Assert.Equal(2, Events("a: 1\n---\nb: 2\n").OfType<DocumentStart>().Count());

        // Act / Assert: JSON is parsed as flow mappings
        var json = Events("{\"a\": [true, \"x\"]}").OfType<Scalar>().Select(s => s.Value).ToArray();
        Assert.Equal(new[] { "a", "true", "x" }, json);

        // Act / Assert: a syntax error carries its position
        var error = Assert.ThrowsAny<YamlException>(() => Events("a: [1,\n"));
        Assert.True(error.Start.Line >= 1);
    }
}
