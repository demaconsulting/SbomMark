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
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Conformance;
using DemaConsulting.SbomMark.Tests.Corpus;
using NJsonSchema;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Unit tests of the <c>waivers</c> list of a decoration (issue 101): the parsing and validation of the file, its
///     embedded JSON Schema, and the application to a model by the <see cref="DecorationEngine"/> class.
/// </summary>
public class DecorationWaiverTests
{
    /// <summary>
    ///     The first line of every test decoration.
    /// </summary>
    private const string Header = "schema: sbommark-decoration/1\n";

    /// <summary>
    ///     Reads a decoration text.
    /// </summary>
    /// <param name="text">The text after the schema line.</param>
    /// <param name="variables">The caller's variables, or null.</param>
    /// <returns>The data.</returns>
    private static DecorationData Read(string text, IReadOnlyDictionary<string, string>? variables = null) =>
        DecorationFileReader.Read(Header + text, "test.yaml", variables);

    /// <summary>
    ///     Reads a text that must fail.
    /// </summary>
    /// <param name="text">The text after the schema line.</param>
    /// <returns>The diagnostics.</returns>
    private static IReadOnlyList<SbomDiagnostic> Fail(string text) =>
        Assert.Throws<SbomException>(() => Read(text)).Diagnostics;

    /// <summary>
    ///     Proves that a waiver with every key is read, the date as the text of the file (strict YAML: no date type).
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_WaiverAllKeys_ReadAsWritten()
    {
        // Act: an unquoted date and a reason with a variable
        var data = Read(
            "components:\n  - id: sys\n    name: Sys\nwaivers:\n" +
            "  - rule: SBM7001\n    component: sys\n    reason: ${why}\n    reviewed-by: build-team\n    until: 2027-06-30\n",
            new Dictionary<string, string> { ["why"] = "system library" });

        // Assert
        var waiver = Assert.Single(data.Waivers);
        Assert.Equal("SBM7001", waiver.Rule);
        Assert.Equal(new DecorationRef(false, "sys", null), waiver.Component);
        Assert.Equal("system library", waiver.Reason);
        Assert.Equal("build-team", waiver.ReviewedBy);
        Assert.Equal(new DateOnly(2027, 6, 30), waiver.Until);
    }

    /// <summary>
    ///     Proves that the optional keys are optional, and that the three reference forms are read.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_WaiverMinimalAndReferenceForms_Accepted()
    {
        // Act
        var data = Read(
            "components:\n  - id: sys\n    name: Sys\nwaivers:\n" +
            "  - { rule: SBM7001, component: subject, reason: one }\n" +
            "  - { rule: SBM7001, component: sys, reason: two }\n" +
            "  - { rule: SBM7101, component: \"purl:pkg:nuget/Some.Package@1.0.0\", reason: three }\n");

        // Assert
        Assert.Equal(3, data.Waivers.Count);
        Assert.All(data.Waivers, w => { Assert.Null(w.ReviewedBy); Assert.Null(w.Until); });
        Assert.True(data.Waivers[0].Component.Subject);
        Assert.Equal("sys", data.Waivers[1].Component.Id);
        Assert.Equal("pkg:nuget/Some.Package@1.0.0", data.Waivers[2].Component.Purl);
    }

    /// <summary>
    ///     Proves the validation errors of a waiver: the code and a fragment of the message, at a position of the file.
    /// </summary>
    /// <param name="waiver">The waiver entry, indented under <c>waivers:</c>.</param>
    /// <param name="code">The expected code.</param>
    /// <param name="fragment">A fragment of the message.</param>
    [Theory]
    [InlineData("rule: SBM7001\n    component: subject\n", "SBM4009", "waivers[0].reason is required")]
    [InlineData("rule: SBM7001\n    component: subject\n    reason: '   '\n", "SBM4009", "waivers[0].reason must be a non-empty string")]
    [InlineData("rule: SBM7001\n    component: subject\n    reason: \"\\u0001\"\n", "SBM4009", "waivers[0].reason must not be blank")]
    [InlineData("component: subject\n    reason: r\n", "SBM4009", "waivers[0].rule is required")]
    [InlineData("rule: SBM7001\n    reason: r\n", "SBM4009", "waivers[0].component is required")]
    [InlineData("rule: SBM9999\n    component: subject\n    reason: r\n", "SBM4009", "not a component-level conformance rule")]
    [InlineData("rule: sbm7001\n    component: subject\n    reason: r\n", "SBM4009", "is not a rule code")]
    [InlineData("rule: SBM7006\n    component: subject\n    reason: r\n", "SBM4009", "about the document as a whole")]
    [InlineData("rule: SBM7301\n    component: subject\n    reason: r\n", "SBM4009", "license policy")]
    [InlineData("rule: SBM7001\n    component: '*'\n    reason: r\n", "SBM4005", "neither 'subject', a component id of this file, nor a purl: reference")]
    [InlineData("rule: SBM7001\n    component: nope\n    reason: r\n", "SBM4005", "waivers[0].component 'nope'")]
    [InlineData("rule: SBM7001\n    component: subject\n    reason: r\n    until: 2027-02-30\n", "SBM4009", "is not a date of the form yyyy-MM-dd")]
    [InlineData("rule: SBM7001\n    component: subject\n    reason: r\n    until: 30.06.2027\n", "SBM4009", "is not a date of the form yyyy-MM-dd")]
    [InlineData("rule: SBM7001\n    component: subject\n    reason: r\n    reviewed-by: ' '\n", "SBM4009", "waivers[0].reviewed-by must be a non-empty string")]
    [InlineData("rule: SBM7001\n    component: subject\n    reason: r\n    color: red\n", "SBM4003", "unknown key 'color' in waivers[0]")]
    [InlineData("rule: SBM7001\n    component: subject\n    reason: r\n    expires: 2027-06-30\n", "SBM4003", "unknown key 'expires' in waivers[0]")]
    public void DecorationFileReader_Read_InvalidWaiver_ReportedAtItsPosition(string waiver, string code, string fragment)
    {
        // Act
        var diagnostic = Assert.Single(Fail("waivers:\n  - " + waiver));

        // Assert
        Assert.Equal(code, diagnostic.Code);
        Assert.Contains(fragment, diagnostic.Message, StringComparison.Ordinal);
        Assert.StartsWith("test.yaml(", diagnostic.Location, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the exact position of a waiver problem, the line and column of the offending value.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_MissingReason_PositionIsTheEntry()
    {
        // Act: the entry starts on line 3
        var diagnostic = Assert.Single(Fail("waivers:\n  - rule: SBM7001\n    component: subject\n"));

        // Assert
        Assert.Equal("test.yaml(3,5)", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that a rule waived twice for the same reference is SBM4006, and that the same rule for another reference
    ///     or another rule for the same reference is not a duplicate.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_DuplicateWaiver_Sbm4006()
    {
        // Act
        var diagnostic = Assert.Single(Fail(
            "waivers:\n  - { rule: SBM7001, component: subject, reason: a }\n  - { rule: SBM7001, component: subject, reason: b }\n"));
        var fine = Read(
            "waivers:\n  - { rule: SBM7001, component: subject, reason: a }\n  - { rule: SBM7002, component: subject, reason: b }\n" +
            "  - { rule: SBM7001, component: \"purl:pkg:nuget/X@1\", reason: c }\n");

        // Assert
        Assert.Equal("SBM4006", diagnostic.Code);
        Assert.Contains("repeats the waiver of SBM7001 for 'subject'", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(3, fine.Waivers.Count);
    }

    /// <summary>
    ///     Proves that waivers must be a list of mappings, and that an entry that is not a mapping is reported.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_WaiversNotAList_Sbm4009()
    {
        // Act
        var notAList = Assert.Single(Fail("waivers: SBM7001\n"));
        var notAMapping = Assert.Single(Fail("waivers:\n  - SBM7001\n"));

        // Assert
        Assert.Equal("SBM4009", notAList.Code);
        Assert.Contains("'waivers' must be a list", notAList.Message, StringComparison.Ordinal);
        Assert.Equal("SBM4009", notAMapping.Code);
        Assert.Contains("waivers[0] must be a mapping", notAMapping.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the strict YAML profile applies inside a waiver: an anchor, an alias and a tag are SBM4003.
    /// </summary>
    [Theory]
    [InlineData("waivers:\n  - { rule: SBM7001, component: subject, reason: &a text }\n")]
    [InlineData("waivers:\n  - { rule: SBM7001, component: subject, reason: *a }\n")]
    [InlineData("waivers:\n  - { rule: SBM7001, component: subject, reason: !!str text }\n")]
    public void DecorationFileReader_Read_WaiverWithAnchorAliasOrTag_Sbm4003(string text)
    {
        // Act
        var diagnostics = Fail(text);

        // Assert
        Assert.All(diagnostics, d => Assert.Equal("SBM4003", d.Code));
    }

    /// <summary>
    ///     Proves that the embedded JSON Schema and the validator accept and reject the same waivers, for every rule that a
    ///     JSON Schema can express.
    /// </summary>
    /// <param name="waiver">The waiver as a JSON object.</param>
    /// <param name="valid">Whether both accept it.</param>
    [Theory]
    [InlineData("""{ "rule": "SBM7001", "component": "subject", "reason": "r" }""", true)]
    [InlineData("""{ "rule": "SBM7001", "component": "purl:pkg:nuget/X@1", "reason": "r", "reviewed-by": "me", "until": "2027-06-30" }""", true)]
    [InlineData("""{ "rule": "SBM7001", "component": "subject" }""", false)]
    [InlineData("""{ "rule": "SBM7001", "reason": "r" }""", false)]
    [InlineData("""{ "component": "subject", "reason": "r" }""", false)]
    [InlineData("""{ "rule": "sbm7001", "component": "subject", "reason": "r" }""", false)]
    [InlineData("""{ "rule": "SBM70", "component": "subject", "reason": "r" }""", false)]
    [InlineData("""{ "rule": "SBM7001", "component": "subject", "reason": "   " }""", false)]
    [InlineData("""{ "rule": "SBM7001", "component": "subject", "reason": "r", "reviewed-by": " " }""", false)]
    [InlineData("""{ "rule": "SBM7001", "component": "subject", "reason": "r", "until": "2027-6-30" }""", false)]
    [InlineData("""{ "rule": "SBM7001", "component": "subject", "reason": "r", "until": "soon" }""", false)]
    [InlineData("""{ "rule": "SBM7001", "component": ["subject"], "reason": "r" }""", false)]
    [InlineData("""{ "rule": "SBM7001", "component": "subject", "reason": "r", "extra": "x" }""", false)]
    public async Task DecorationSubsystem_WaiverSchema_AgreesWithTheValidator(string waiver, bool valid)
    {
        // Arrange: the schema and the JSON form of a decoration with the waiver
        var schema = await JsonSchema.FromJsonAsync(DecorationFileReaderTests.ReadEmbeddedSchema(), TestContext.Current.CancellationToken);
        var json = "{ \"schema\": \"sbommark-decoration/1\", \"waivers\": [" + waiver + "] }";

        // Act
        var schemaErrors = schema.Validate(json);
        var readerAccepts = Accepts(json);

        // Assert: the same verdict
        Assert.Equal(valid, schemaErrors.Count == 0);
        Assert.Equal(valid, readerAccepts);
    }

    /// <summary>
    ///     Reads a decoration text and tells whether it was accepted.
    /// </summary>
    /// <param name="text">The whole text.</param>
    /// <returns>True when the reader accepts the text.</returns>
    private static bool Accepts(string text)
    {
        try
        {
            DecorationFileReader.Read(text, "test.json", null);
            return true;
        }
        catch (SbomException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Proves that applying waivers records them on the subject, on a component that the decoration adds and on a
    ///     component of the document by package URL, with the values on one line.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_Waivers_RecordedOnTheNamedComponents()
    {
        // Arrange: a package model, and a decoration that adds a component and waives three references
        var model = DecorationEngineTests.Package();
        var other = CorpusModels.AddPackage(model, "Other.Package", "1.0.0", "Acme");

        // Act
        DecorationEngineTests.Apply(model, """
            components:
              - id: sys
                name: System libraries
                version: "1.0"
            waivers:
              - { rule: SBM7001, component: subject, reason: "subject gap", reviewed-by: me, until: 2027-06-30 }
              - { rule: SBM7001, component: sys, reason: "added gap" }
              - { rule: SBM7101, component: "purl:pkg:nuget/other.package@1.0.0", reason: "other gap" }
            """);

        // Assert
        Assert.Equal(new WaiverRecord("SBM7001", "subject gap", "me", new DateOnly(2027, 6, 30)), Assert.Single(WaiverProperties.Read(model.Subject!)));
        var added = model.Components.Values.Single(c => c.Name == "System libraries");
        Assert.Equal("added gap", Assert.Single(WaiverProperties.Read(added)).Reason);
        Assert.Equal("SBM7101", Assert.Single(WaiverProperties.Read(other)).Rule);
    }

    /// <summary>
    ///     Adds a component whose package URL carries qualifiers, keyed by the key of the canonical purl.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="purl">The package URL text.</param>
    /// <returns>The component.</returns>
    private static SbomMark.Model.Component AddQualified(SbomModel model, string purl)
    {
        var parsed = PackageUrl.Parse(purl);
        var component = new SbomMark.Model.Component
        {
            Key = parsed.Key,
            Name = parsed.Name,
            Version = parsed.Version,
            Purl = purl,
            Supplier = new Party { Name = "Acme" },
        };
        model.Components[component.Key] = component;
        return component;
    }

    /// <summary>
    ///     Proves that a waiver whose package URL leaves out the qualifiers of several components is SBM4009 with the
    ///     candidates, that a full package URL names exactly one of them, and that a model is unchanged by the refusal.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_WaiverPurlAmbiguousOrFull_RefusedOrExact()
    {
        // Arrange: two components that differ in a qualifier
        var model = DecorationEngineTests.Package();
        var linux = AddQualified(model, "pkg:nuget/Qual.Package@1.0.0?os=linux");
        var windows = AddQualified(model, "pkg:nuget/Qual.Package@1.0.0?os=windows");

        // Act / Assert: the reference without the qualifier is refused and nothing is recorded
        var exception = Assert.Throws<SbomException>(() => DecorationEngineTests.Apply(model, """
            waivers:
              - { rule: SBM7001, component: "purl:pkg:nuget/Qual.Package@1.0.0", reason: which }
            """));
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM4009", diagnostic.Code);
        Assert.Contains("(pkg:nuget/Qual.Package@1.0.0?os=linux, pkg:nuget/Qual.Package@1.0.0?os=windows)", diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(WaiverProperties.Read(linux));
        Assert.Empty(WaiverProperties.Read(windows));

        // Act: the full package URL names one
        DecorationEngineTests.Apply(model, """
            waivers:
              - { rule: SBM7001, component: "purl:pkg:nuget/Qual.Package@1.0.0?os=windows", reason: exact }
            """);

        // Assert
        Assert.Empty(WaiverProperties.Read(linux));
        Assert.Equal("exact", Assert.Single(WaiverProperties.Read(windows)).Reason);
    }

    /// <summary>
    ///     Proves that a waiver whose package URL matches no component is SBM4005 when the decoration is applied, and that the
    ///     model is then unchanged (the components of the decoration are not added either).
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_WaiverOfUnknownPurl_Sbm4005AndNothingChanged()
    {
        // Arrange
        var model = DecorationEngineTests.Package();
        var before = model.Components.Count;

        // Act
        var exception = Assert.Throws<SbomException>(() => DecorationEngineTests.Apply(model, """
            components:
              - id: sys
                name: System libraries
            waivers:
              - { rule: SBM7001, component: sys, reason: fine }
              - { rule: SBM7001, component: "purl:pkg:nuget/missing@9.9.9", reason: gone }
            """));

        // Assert
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM4005", diagnostic.Code);
        Assert.Contains("purl:pkg:nuget/missing@9.9.9", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(before, model.Components.Count);
        Assert.Empty(WaiverProperties.Read(model.Subject!));
    }

    /// <summary>
    ///     Proves that two references that resolve to one component and one rule are SBM4006 when the decoration is applied,
    ///     that another decoration's different waiver clashes, and that applying the same decoration again changes nothing.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_WaiverTwice_Sbm4006UnlessTheSameDecorationAgain()
    {
        // Arrange: the subject is named by 'subject' and by its package URL
        var model = DecorationEngineTests.Package();
        const string Twice = """
            waivers:
              - { rule: SBM7001, component: subject, reason: a }
              - { rule: SBM7001, component: "purl:pkg:nuget/Demo.Tool@1.0.0", reason: a }
            """;
        const string Once = "waivers:\n  - { rule: SBM7001, component: subject, reason: a }\n";

        // Act / Assert: the two references are a duplicate, and nothing is recorded
        var duplicate = Assert.Throws<SbomException>(() => DecorationEngineTests.Apply(model, Twice));
        Assert.Equal("SBM4006", Assert.Single(duplicate.Diagnostics).Code);
        Assert.Empty(WaiverProperties.Read(model.Subject!));

        // Act / Assert: the same decoration twice is idempotent, a different reason is a clash
        DecorationEngineTests.Apply(model, Once);
        DecorationEngineTests.Apply(model, Once);
        Assert.Single(WaiverProperties.Read(model.Subject!));
        var clash = Assert.Throws<SbomException>(() => DecorationEngineTests.Apply(model, Once.Replace("reason: a", "reason: b", StringComparison.Ordinal)));
        Assert.Equal("SBM4006", Assert.Single(clash.Diagnostics).Code);
        Assert.Equal("a", Assert.Single(WaiverProperties.Read(model.Subject!)).Reason);
    }

    /// <summary>
    ///     Proves that the public entry point records a decoration's waiver without applying it:
    ///     <see cref="SbomDocument.Apply"/> of a parsed decoration makes <see cref="SbomDocument.CheckDetailed"/> list the
    ///     waiver as recorded and leave the finding, and the same decoration given to the check waives the finding.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_Apply_WaiverInTheDecoration_RecordedAndAppliedOnlyWhenGivenToCheck()
    {
        // Arrange: a document whose subject has no supplier
        var model = ConformanceFixtures.ConformantModel();
        model.Subject!.Supplier = null;
        var document = new SbomDocument(model, []);
        var decoration = SbomDecoration.Parse(
            Header + "waivers:\n  - { rule: SBM7001, component: subject, reason: \"no supplier\", reviewed-by: me }\n",
            "test.yaml",
            null);

        // Act
        var before = document.CheckDetailed(new SbomCheckOptions { Profiles = ["ntia-2021"] });
        var warnings = document.Apply(decoration);
        var after = document.CheckDetailed(new SbomCheckOptions { Profiles = ["ntia-2021"] });
        var given = document.CheckDetailed(new SbomCheckOptions { Profiles = ["ntia-2021"], Decorations = [decoration] });

        // Assert: the record is there after Apply and changes no finding
        Assert.Equal("SBM7001", Assert.Single(before.Findings).Code);
        Assert.Empty(warnings);
        Assert.Empty(before.RecordedWaivers);
        Assert.Equal("SBM7001", Assert.Single(after.Findings).Code);
        Assert.Empty(after.Waived);
        var recorded = Assert.Single(after.RecordedWaivers);
        Assert.Equal(("SBM7001", "Demo.Good", "no supplier", "me"), (recorded.Rule, recorded.Component, recorded.Reason, recorded.ReviewedBy));

        // Assert: the decoration that is given to the check applies it and the record is not listed twice
        Assert.Empty(given.Findings);
        var waived = Assert.Single(given.Waived);
        Assert.Equal(("SBM7001", "Demo.Good", "no supplier", "me"), (waived.Code, waived.Component, waived.Reason, waived.ReviewedBy));
        Assert.Empty(given.RecordedWaivers);
    }
}
