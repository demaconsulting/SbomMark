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
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Testing;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the HelpCards features that the tool uses: answering the help command from Markdown
///     help cards, and reporting defects in cards and differences between the stated and the actual results of their
///     command examples to the tests of a tool. The tests use a small catalog of in-memory cards, so that they do not
///     depend on the cards of the tool. HelpCards is a library of the tool, which is on <c>net10.0</c> and
///     <c>net11.0</c>, so this class compiles to nothing on <c>net481</c>.
/// </summary>
public class HelpCardsTests
{
    /// <summary>
    ///     The cards of the demo tool: the source card and one card with a command example.
    /// </summary>
    private static readonly Dictionary<string, string> Cards = new()
    {
        ["_source.md"] =
            "---\nname: demo\nschema: 2\ntitle: Demo\nsummary: Built-in help of the demo tool.\n---\n" +
            "{{tool}} is a demo tool.\n",
        ["hello.md"] =
            "---\ntitle: Say hello\nsummary: Greets the user.\ntags:\n  - tutorial\norder: 1\nexamples:\n" +
            "  - name: greet\n    kind: command\n    language: shell\n    description: Greet.\n" +
            "    content: '{{tool}} hello'\n    exit: 0\n    expect: 'hello'\n---\n" +
            "`{{tool}} hello` greets the user. [[#greet]] shows the call.\n",
    };

    /// <summary>
    ///     Proves that the command-line helper answers the help verb with the topic index and a topic with its card,
    ///     with the tool name in place of the token.
    /// </summary>
    [Fact]
    public void HelpCards_HelpCli_InMemoryCards_AnswersHelpVerbAndTopic()
    {
        // Arrange: a helper over the in-memory cards, writing to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var cli = HelpCli.Create(Options(output, error));

        // Act: run the help verb and the topic
        var indexAnswered = cli.TryRun(["help"], out var indexExit);
        var indexText = output.ToString();
        output.GetStringBuilder().Clear();
        var topicAnswered = cli.TryRun(["help", "hello"], out var topicExit);
        var topicText = output.ToString();
        var otherAnswered = cli.TryRun(["generate"], out _);

        // Assert: the index lists the topic, the topic prints its card with the token expanded, and a command that
        // is not help is left to the tool
        Assert.True(indexAnswered);
        Assert.Equal(0, indexExit);
        Assert.Contains("hello", indexText, StringComparison.Ordinal);
        Assert.True(topicAnswered);
        Assert.Equal(0, topicExit);
        Assert.Contains("demo hello", topicText, StringComparison.Ordinal);
        Assert.DoesNotContain("{{tool}}", topicText, StringComparison.Ordinal);
        Assert.False(otherAnswered);
        Assert.Equal(string.Empty, error.ToString());
    }

    /// <summary>
    ///     Proves that the validator passes well-formed cards and reports a defect, here a link to an example that the
    ///     card does not have.
    /// </summary>
    [Fact]
    public void HelpCards_HelpCardValidator_WellFormedAndDefectiveCards_ReportsTheDefect()
    {
        // Arrange: the well-formed cards, and the same cards with a link to an example that does not exist
        var wellFormed = HelpSource.FromFiles(Cards, "demo");
        var defectiveCards = new Dictionary<string, string>(Cards)
        {
            ["hello.md"] = Cards["hello.md"].Replace("[[#greet]]", "[[#absent]]", StringComparison.Ordinal),
        };
        var defective = HelpSource.FromFiles(defectiveCards, "demo");
        var options = new HelpValidationOptions { WarningsAreErrors = true };

        // Act: validate both
        var clean = HelpCardValidator.Validate(wellFormed, options);
        var problems = HelpCardValidator.Validate(defective, options);

        // Assert: the well-formed cards pass, the defective cards report a problem, and the assertion throws
        Assert.Empty(clean);
        Assert.NotEmpty(problems);
        HelpCardValidator.AssertValid(wellFormed, options);
        Assert.ThrowsAny<Exception>(() => HelpCardValidator.AssertValid(defective, options));
    }

    /// <summary>
    ///     Proves that the example runner runs the command examples of the cards and reports an example whose actual
    ///     result differs from the stated one, and passes when the results agree.
    /// </summary>
    [Fact]
    public void HelpCards_HelpExampleRunner_StatedAndActualResults_ReportsDifferences()
    {
        // Arrange: the catalog of the in-memory cards
        var catalog = HelpCatalog.Create(Options(null, null).GetCatalogConfiguration());

        // Act: run the examples against a tool that agrees with the card, then one that does not
        var agreeing = HelpExampleRunner.Run(catalog, _ => new HelpExampleOutcome(0, "hello, world"));
        var differing = HelpExampleRunner.Run(catalog, _ => new HelpExampleOutcome(1, "something else"));

        // Assert: the example ran in both runs, the agreeing run succeeds and the differing run fails
        Assert.Equal(1, agreeing.CommandsRun);
        agreeing.AssertSucceeded();
        Assert.Equal(1, differing.CommandsRun);
        Assert.ThrowsAny<Exception>(() => differing.AssertSucceeded());
    }

    /// <summary>
    ///     Creates the options of a helper over the in-memory cards.
    /// </summary>
    /// <param name="output">The writer for output, or null for the console.</param>
    /// <param name="error">The writer for errors, or null for the console.</param>
    /// <returns>The options.</returns>
    private static HelpCliOptions Options(TextWriter? output, TextWriter? error) =>
        new()
        {
            ToolName = "demo",
            Version = "1.2.3",
            ConfigureCatalog = (builder, _) => builder.AddSource(HelpSource.FromFiles(Cards, "demo")),
            Output = output,
            Error = error,
        };
}
#endif
