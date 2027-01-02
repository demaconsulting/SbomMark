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


using System.Text.Json;
using DemaConsulting.SbomMark.Formats;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;
using static DemaConsulting.SbomMark.Tests.Formats.FormatsTestSupport;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Unit tests for the <see cref="CycloneDxReader"/> class.
/// </summary>
public class CycloneDxReaderTests
{
    /// <summary>
    ///     Proves that the legacy tools array of CycloneDX 1.4 and the deprecated manufacture and author text are
    ///     mapped.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_Version14LegacyTools_MapsTools()
    {
        // Act: read the CycloneDX 1.4 fixture
        var (model, _) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "hand-made-14.cdx.json")), "1.4");

        // Assert: the legacy tool, the subject's manufacturer and the originator from the author text
        var tool = Assert.Single(model.Creation.Tools);
        Assert.Equal(("legacy-generator", "2.1.0", "Legacy Vendor"), (tool.Name, tool.Version, tool.Vendor));
        Assert.Equal("Legacy Manufacturing Inc.", model.Subject!.Manufacturer!.Name);
        Assert.Equal("https://legacy.example.com", model.Subject.Manufacturer.Url);
        Assert.Equal("Legacy Authors", Assert.Single(model.Subject.Originators).Name);
        Assert.Equal(new DateTimeOffset(2025, 3, 4, 5, 6, 7, TimeSpan.Zero), model.Timestamp);
        Assert.Equal("urn:uuid:0d6ab3e6-5b3a-4d8e-9a43-0c2d9b4f1a14", model.SourceIdentity!.SerialNumber);
        Assert.Equal(3, model.SourceIdentity.CycloneDxVersion);
    }

    /// <summary>
    ///     Proves that file components nested in the subject become files contained by the subject.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_NestedFiles_ContainedBySubject()
    {
        // Act: read the CycloneDX 1.5 fixture
        var (model, _) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "hand-made-15.cdx.json")), "1.5");

        // Assert: the nested file is a file of the subject with its hash
        var file = Assert.Single(model.Files.Values);
        Assert.Equal("lib/net10.0/Modern.Lib.dll", file.Path);
        Assert.Equal("a9993e364706816aba3e25717850c26c9cd0d89d", file.Hashes[HashAlgorithmId.Sha1]);
        Assert.Contains(model.Relationships, r => r.Kind == RelationshipKind.Contains && r.From == model.Subject!.Key && r.To == file.Key);
    }

    /// <summary>
    ///     Proves that a dependency on a component with the containedBy hint of an assembly container reads as
    ///     contains plus runtime depends-on, and that an excluded component with the build scope reads as a build
    ///     dependency.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_AssemblyAndExcludedScope_ContainsAndBuild()
    {
        // Act: read the CycloneDX 1.5 fixture
        var (model, _) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "hand-made-15.cdx.json")), "1.5");
        const string subject = "pkg:nuget/Modern.Lib@2.0.0";

        // Assert: contains and runtime for the bundled component, build for the excluded one
        Assert.Contains(new Relationship(subject, RelationshipKind.Contains, null, "pkg:nuget/Bundled.Dep@1.0.0"), model.Relationships);
        Assert.Contains(new Relationship(subject, RelationshipKind.DependsOn, DependencyScope.Runtime, "pkg:nuget/Bundled.Dep@1.0.0"), model.Relationships);
        Assert.Contains(new Relationship(subject, RelationshipKind.DependsOn, DependencyScope.Build, "pkg:nuget/Build.Tool@3.0.0"), model.Relationships);
    }

    /// <summary>
    ///     Proves that compositions set the content and dependency completeness, and unlisted elements stay unknown.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_Compositions_SetCompleteness()
    {
        // Act: read the CycloneDX 1.5 fixture
        var (model, _) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "hand-made-15.cdx.json")), "1.5");

        // Assert: the subject's content and the bundled component's dependencies are complete
        Assert.Equal(Completeness.Complete, model.Subject!.ContentCompleteness);
        Assert.Equal(Completeness.Unknown, model.Subject.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, model.Components["pkg:nuget/Bundled.Dep@1.0.0"].DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that the relationship comments and the derived-from edge that the CycloneDX writer keeps in component
    ///     properties come back as the same relationships, and that the data kind survives (decision D59).
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_WriterOutputWithCommentsAndDerivedFrom_RestoresRelationships()
    {
        // Arrange: a subject that contains a data component, which is derived from another data component
        var source = CorpusModels.Minimal("1.0.0");
        var derived = CorpusModels.AddPackage(source, "Contoso.Lexicon.Data", "1.0.0", "Someone");
        var origin = CorpusModels.AddPackage(source, "Contoso.Wordlist", "2024.1", "Someone");
        derived.Kind = ComponentKind.Data;
        origin.Kind = ComponentKind.Data;
        var subject = source.Subject!.Key;
        source.Relationships.Add(new Relationship(subject, RelationshipKind.Contains, null, derived.Key, "Embedded resource"));
        source.Relationships.Add(new Relationship(derived.Key, RelationshipKind.DerivedFrom, null, origin.Key, "Adapted, \"compiled\"\nsecond line"));

        // Act: write and read it back
        var written = WriteCycloneDx(source);
        var (model, diagnostics) = ReadCycloneDx(written.Root.GetRawText());

        // Assert: the edges with their comments, the kinds, and no relationship read as a plain dependency
        Assert.Contains(new Relationship(subject, RelationshipKind.Contains, null, derived.Key, "Embedded resource"), model.Relationships);
        Assert.Contains(
            new Relationship(derived.Key, RelationshipKind.DerivedFrom, null, origin.Key, "Adapted, \"compiled\"\nsecond line"),
            model.Relationships);
        Assert.DoesNotContain(model.Relationships, r => r.Kind == RelationshipKind.DependsOn && r.From == derived.Key);
        Assert.Equal([ComponentKind.Data, ComponentKind.Data], new[] { derived.Key, origin.Key }.Select(k => model.Components[k].Kind));
        Assert.DoesNotContain(diagnostics, d => d.Severity >= SbomSeverity.Warning);
        Assert.Empty(model.UnmappedCounts);
        Assert.DoesNotContain(model.Components.Values, c => c.Properties.Keys.Any(k => k.StartsWith("sbommark:relationship", StringComparison.Ordinal) || k == "sbommark:derivedFrom"));
    }

    /// <summary>
    ///     Proves that a relationship-comments property that is not the array the writer writes, or that names a
    ///     relationship the document does not have, is counted as unmapped data and not silently dropped.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_MalformedOrOrphanRelationshipComments_CountedUnmapped()
    {
        // Arrange: the subject has one malformed property, and a component has a comment for an edge that is not there
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","metadata":{"component":{"type":"application","bom-ref":"a","name":"A",
            "properties":[{"name":"sbommark:relationshipComments","value":"not json"}]}},
            "components":[{"type":"library","bom-ref":"b","name":"B",
            "properties":[{"name":"sbommark:relationshipComments","value":"[{\"kind\":\"contains\",\"to\":\"a\",\"comment\":\"x\"}]"}]}]}
            """;

        // Act
        var (model, _) = ReadCycloneDx(json);

        // Assert: both are counted, and no relationship was invented
        Assert.Equal(1, model.UnmappedCounts["malformed relationship comments"]);
        Assert.Equal(1, model.UnmappedCounts["relationship comments"]);
        Assert.Empty(model.Relationships);
    }

    /// <summary>
    ///     Proves that a dependency entry that hints explain is not read as a further dependency when the same pair has both
    ///     a contains and a derived-from relationship: the round trip gives exactly the two relationships with their
    ///     comments (decision D60), and the single-hint cases keep their established reading (derived-from alone gives
    ///     exactly the edge, contains alone gives the edge and the runtime dependency of decision D14).
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_HintedPair_ExplainedEntryAddsNoDependsOn()
    {
        // Arrange: three pairs from one container: contains and derived-from, derived-from only, contains only
        var source = CorpusModels.Minimal("1.0.0");
        var container = CorpusModels.AddPackage(source, "Contoso.Container", "1.0.0", "Contoso");
        var both = CorpusModels.AddPackage(source, "Contoso.Both", "1.0.0", "Contoso");
        var derivedOnly = CorpusModels.AddPackage(source, "Contoso.DerivedOnly", "1.0.0", "Contoso");
        var containsOnly = CorpusModels.AddPackage(source, "Contoso.ContainsOnly", "1.0.0", "Contoso");
        source.Relationships.Add(new Relationship(source.Subject!.Key, RelationshipKind.Contains, null, container.Key));
        source.Relationships.Add(new Relationship(container.Key, RelationshipKind.Contains, null, both.Key, "Included"));
        source.Relationships.Add(new Relationship(container.Key, RelationshipKind.DerivedFrom, null, both.Key, "Adapted"));
        source.Relationships.Add(new Relationship(container.Key, RelationshipKind.DerivedFrom, null, derivedOnly.Key, "Origin"));
        source.Relationships.Add(new Relationship(container.Key, RelationshipKind.Contains, null, containsOnly.Key));

        // Act: write and read back
        var (model, _) = ReadCycloneDx(WriteCycloneDx(source).Root.GetRawText());
        List<Relationship> From(string to) => model.Relationships.Where(r => r.From == container.Key && r.To == to).ToList();

        // Assert: both hints explain the entry, so no dependency is added; the single hints read as before
        Assert.Equal(
            [
                new Relationship(container.Key, RelationshipKind.Contains, null, both.Key, "Included"),
                new Relationship(container.Key, RelationshipKind.DerivedFrom, null, both.Key, "Adapted"),
            ],
            From(both.Key).OrderBy(r => r.Kind));
        Assert.Equal(
            [new Relationship(container.Key, RelationshipKind.DerivedFrom, null, derivedOnly.Key, "Origin")],
            From(derivedOnly.Key));
        Assert.Equal(
            [RelationshipKind.Contains, RelationshipKind.DependsOn],
            From(containsOnly.Key).Select(r => r.Kind).Order());
    }

    /// <summary>
    ///     Proves that a named license with a text becomes a license reference with an extracted license, and that a
    ///     lowercase listed id is canonicalized.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_NamedLicenseWithText_LicenseRefWithText()
    {
        // Act: read the CycloneDX 1.4 fixture
        var (model, _) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "hand-made-14.cdx.json")), "1.4");

        // Assert: the reference and its text, and the canonical id
        Assert.Equal("LicenseRef-Custom-Legacy-License", model.Components["lib-14"].DeclaredLicense.ToString());
        var extracted = model.ExtractedLicenses["LicenseRef-Custom-Legacy-License"];
        Assert.Equal("Custom Legacy License", extracted.Name);
        Assert.Equal("You may use this library in legacy applications.", extracted.Text);
        Assert.Equal("Apache-2.0", model.Subject!.DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that a listed license identifier with an attached plain text keeps the text for the notices (decision
    ///     D77), also when it is base64 encoded, and that a text of another content type, and a listed license without
    ///     a text, add nothing.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ListedLicenseWithPlainText_KeptUnderTheIdentifier()
    {
        // Arrange: four listed licenses: plain text, a html text, a base64 plain text, and no text
        var encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Encoded license text"));
        var json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","components":[
              {"type":"library","bom-ref":"a","name":"A","licenses":[{"license":{"id":"MIT","text":{"content":"Plain license text"}}}]},
              {"type":"library","bom-ref":"b","name":"B","licenses":[{"license":{"id":"Apache-2.0","text":{"contentType":"text/html","content":"<p>html</p>"}}}]},
              {"type":"library","bom-ref":"c","name":"C","licenses":[{"license":{"id":"BSD-3-Clause","text":{"contentType":"text/plain","encoding":"base64","content":"__ENCODED__"}}}]},
              {"type":"library","bom-ref":"d","name":"D","licenses":[{"license":{"id":"ISC"}}]}]}
            """.Replace("__ENCODED__", encoded, StringComparison.Ordinal);

        // Act
        var (model, _) = ReadCycloneDx(json);

        // Assert: only the plain texts are kept, each by the component that carries it, in its own entry
        Assert.Equal("Plain license text", model.GetLicenseText(model.Components["a"], "MIT"));
        Assert.Equal("Encoded license text", model.GetLicenseText(model.Components["c"], "BSD-3-Clause"));
        Assert.Null(model.GetLicenseText(model.Components["b"], "Apache-2.0"));
        Assert.Null(model.GetLicenseText(model.Components["d"], "ISC"));
        Assert.Equal(
            [SbomModel.LicenseTextEntryId("BSD-3-Clause", "Encoded license text"), SbomModel.LicenseTextEntryId("MIT", "Plain license text")],
            model.ExtractedLicenses.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("MIT", model.Components["a"].DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that two components with the same listed license identifier and different plain texts each keep their
    ///     own text, that a component that carries none has none, and that a foreign <c>sbommark:licenseText</c>
    ///     property of a document is not taken for the link of a text.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_SameListedLicenseOnSeveralComponents_EachKeepsItsOwnText()
    {
        // Arrange: two MIT components with different texts, one without, and one with a foreign property
        var json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","components":[
              {"type":"library","bom-ref":"a","name":"A","licenses":[{"license":{"id":"MIT","text":{"content":"Text of A"}}}]},
              {"type":"library","bom-ref":"b","name":"B","licenses":[{"license":{"id":"MIT","text":{"content":"Text of B"}}}]},
              {"type":"library","bom-ref":"c","name":"C","licenses":[{"license":{"id":"MIT"}}]},
              {"type":"library","bom-ref":"d","name":"D","licenses":[{"license":{"id":"MIT"}}],
               "properties":[{"name":"sbommark:licenseText","value":"LicenseRef-sbommark-text-MIT-0123456789ab"}]}]}
            """;

        // Act
        var (model, _) = ReadCycloneDx(json);

        // Assert: each component has its own text or none
        Assert.Equal("Text of A", model.GetLicenseText(model.Components["a"], "MIT"));
        Assert.Equal("Text of B", model.GetLicenseText(model.Components["b"], "MIT"));
        Assert.Null(model.GetLicenseText(model.Components["c"], "MIT"));
        Assert.Null(model.GetLicenseText(model.Components["d"], "MIT"));
        Assert.Equal(2, model.ExtractedLicenses.Count);
        Assert.False(model.Components["d"].Properties.ContainsKey("sbommark:licenseText"));
    }

    /// <summary>
    ///     Proves that concluded licenses keep their provenance and a loaded conclusion without one gets the source
    ///     provenance.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ConcludedLicense_ProvenanceRecorded()
    {
        // Arrange: a concluded license object with a provenance and a concluded expression without one
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","components":[
              {"type":"library","bom-ref":"a","name":"A","licenses":[{"license":{"id":"MIT","acknowledgement":"concluded",
                "properties":[{"name":"sbommark:licenseProvenance","value":"declared-copy"}]}}]},
              {"type":"library","bom-ref":"b","name":"B","licenses":[{"expression":"MIT OR Apache-2.0","acknowledgement":"concluded"}]}]}
            """;

        // Act: read the document
        var (model, _) = ReadCycloneDx(json);

        // Assert: the provenances
        Assert.Equal(LicenseProvenance.DeclaredCopy, model.Components["a"].ConcludedProvenance);
        Assert.Equal(LicenseProvenance.Source, model.Components["b"].ConcludedProvenance);
        Assert.Equal("MIT OR Apache-2.0", model.Components["b"].ConcludedLicense.ToString());
    }

    /// <summary>
    ///     Proves that several license objects of one acknowledgement are read as the AND of their identifiers, in order
    ///     and separately for the declared and the concluded side (decision D56).
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_SeveralLicenseObjectsPerAcknowledgement_JoinedWithAnd()
    {
        // Arrange: one declared object, and three concluded objects, one of them a license reference
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","components":[
              {"type":"library","bom-ref":"a","name":"A","licenses":[
                {"license":{"id":"Apache-2.0","acknowledgement":"declared"}},
                {"license":{"id":"Apache-2.0","acknowledgement":"concluded"}},
                {"license":{"id":"BSD-3-Clause","acknowledgement":"concluded"}},
                {"license":{"name":"LicenseRef-Contoso","acknowledgement":"concluded","text":{"content":"Contoso terms."}}}]}]}
            """;

        // Act: read the document
        var (model, _) = ReadCycloneDx(json);

        // Assert: the sides are the AND of their objects, none is a choice or only the first
        var component = model.Components["a"];
        Assert.Equal("Apache-2.0", component.DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0 AND BSD-3-Clause AND LicenseRef-Contoso", component.ConcludedLicense.ToString());
        Assert.Equal("Contoso terms.", model.ExtractedLicenses["LicenseRef-Contoso"].Text);
    }

    /// <summary>
    ///     Proves that a dependency on a missing element is dropped with SBM1101.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_DanglingDependency_WarnsSbm1101()
    {
        // Act: read the CycloneDX 1.5 fixture, which depends on a missing package
        var (model, diagnostics) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "hand-made-15.cdx.json")), "1.5");

        // Assert: the warning names the reference, and no edge leads to it
        Assert.Single(diagnostics, d => d.Code == "SBM1101" && d.Message.Contains("pkg:nuget/Missing@9.9.9"));
        Assert.DoesNotContain(model.Relationships, r => r.To.Contains("Missing"));
    }

    /// <summary>
    ///     Proves that a repeated bom-ref is renamed with a deterministic suffix and reported as SBM1102.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_DuplicateBomRef_WarnsSbm1102Renamed()
    {
        // Arrange: two components with the same bom-ref
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","components":[
              {"type":"library","bom-ref":"dup","name":"First"},{"type":"library","bom-ref":"dup","name":"Second"}]}
            """;

        // Act: read the document
        var (model, diagnostics) = ReadCycloneDx(json);

        // Assert: both components exist under unique keys, with the warning
        Assert.Equal("First", model.Components["dup"].Name);
        Assert.Equal("Second", model.Components["dup#2"].Name);
        Assert.Single(diagnostics, d => d.Code == "SBM1102" && d.Message.Contains("dup"));
    }

    /// <summary>
    ///     Proves that an invalid license expression becomes NOASSERTION with SBM1104.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_InvalidLicense_WarnsSbm1104NoAssertion()
    {
        // Act: read the CycloneDX 1.4 fixture, which has an invalid expression
        var (model, diagnostics) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "hand-made-14.cdx.json")), "1.4");

        // Assert: NOASSERTION and the warning
        Assert.Equal(LicenseValueKind.NoAssertion, model.Components["bad-license-14"].DeclaredLicense.Kind);
        Assert.Single(diagnostics, d => d.Code == "SBM1104" && d.Message.Contains("bad-license-14"));
    }

    /// <summary>
    ///     Proves that services, which the model has no field for, are counted as unmapped data.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_Services_CountedUnmapped()
    {
        // Act: read the CycloneDX 1.5 fixture, which has one service
        var (model, _) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "hand-made-15.cdx.json")), "1.5");

        // Assert: the service is counted
        Assert.Equal(1, model.UnmappedCounts["services"]);
    }

    /// <summary>
    ///     Proves that the BSI and SbomMark properties written by the CycloneDX writer are read back into fields.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_BsiAndSbomMarkProperties_RestoreFields()
    {
        // Arrange: a component with the properties
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","components":[
              {"type":"library","bom-ref":"a","name":"A","supplier":{"name":"S"},"properties":[
                {"name":"bsi:component:filename","value":"a.1.0.nupkg"},
                {"name":"bsi:component:executable","value":"non-executable"},
                {"name":"bsi:component:archive","value":"archive"},
                {"name":"bsi:component:structured","value":"structured"},
                {"name":"sbommark:kind","value":"archive"},
                {"name":"sbommark:supplierSource","value":"inferred"},
                {"name":"sbommark:noticeText","value":"NOTICE"},
                {"name":"custom:property","value":"kept"}]}]}
            """;

        // Act: read the document
        var component = ReadCycloneDx(json).Model.Components["a"];

        // Assert: the fields and the read-through property
        Assert.Equal("a.1.0.nupkg", component.FileName);
        Assert.Equal((false, true, true), (component.Classification.Executable, component.Classification.Archive, component.Classification.Structured));
        Assert.Equal(ComponentKind.Archive, component.Kind);
        Assert.Equal(ValueSource.Inferred, component.Supplier!.Source);
        Assert.Equal("NOTICE", component.NoticeText);
        Assert.Equal("kept", component.Properties["custom:property"]);
    }

    /// <summary>
    ///     Proves that the metadata tools are read both as the legacy array of CycloneDX 1.4 and as the object of
    ///     CycloneDX 1.5 and later, and that tool services are counted as unmapped data.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ToolsArrayAndObject_BothMapped()
    {
        // Arrange: a 1.4 document with the legacy array and a 1.6 document with the object form and a service
        const string legacy = """
            {"bomFormat":"CycloneDX","specVersion":"1.4","metadata":{"tools":[
              {"vendor":"Array Vendor","name":"array-tool","version":"1.0"}]}}
            """;
        const string modern = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","metadata":{"tools":{
              "components":[{"type":"application","name":"object-tool","version":"2.0","manufacturer":{"name":"Object Maker"}}],
              "services":[{"name":"tool-service"}]}}}
            """;

        // Act: read both documents
        var (fromArray, _) = ReadCycloneDx(legacy, "1.4");
        var (fromObject, _) = ReadCycloneDx(modern);

        // Assert: both tool shapes are mapped and the service is counted
        var arrayTool = Assert.Single(fromArray.Creation.Tools);
        Assert.Equal(("array-tool", "1.0", "Array Vendor"), (arrayTool.Name, arrayTool.Version, arrayTool.Vendor));
        var objectTool = Assert.Single(fromObject.Creation.Tools);
        Assert.Equal(("object-tool", "2.0", "Object Maker"), (objectTool.Name, objectTool.Version, objectTool.Vendor));
        Assert.Equal(1, fromObject.UnmappedCounts["tool services"]);
    }

    /// <summary>
    ///     Proves that metadata tools that are neither an array nor an object do not match the format.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ToolsOfWrongShape_ThrowsJsonException()
    {
        // Arrange: tools given as a string
        const string json = """{"bomFormat":"CycloneDX","specVersion":"1.6","metadata":{"tools":"a tool"}}""";

        // Act / Assert: the document does not match the format
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => ReadCycloneDx(json));
    }

    /// <summary>
    ///     Proves that a timestamp with an offset and fractional seconds is read as UTC in whole seconds.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_TimestampWithOffset_UtcWholeSeconds()
    {
        // Arrange: a timestamp two hours ahead of UTC with milliseconds
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","metadata":{"timestamp":"2025-01-02T03:04:05.678+02:00"}}
            """;

        // Act: read the document
        var (model, _) = ReadCycloneDx(json);

        // Assert: the timestamp is UTC in whole seconds
        Assert.Equal(new DateTimeOffset(2025, 1, 2, 1, 4, 5, TimeSpan.Zero), model.Timestamp);
    }

    /// <summary>
    ///     Proves that a timestamp that is not a date and time fails the read with a JSON error, which the document API
    ///     reports as not an SBOM (SBM1003) instead of an internal error.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_InvalidTimestamp_ThrowsJsonException()
    {
        // Arrange: a timestamp that is not a date
        const string json = """{"bomFormat":"CycloneDX","specVersion":"1.6","metadata":{"timestamp":"not a date"}}""";

        // Act / Assert: the read fails as a value of the wrong type
        Assert.ThrowsAny<JsonException>(() => ReadCycloneDx(json));
    }

    /// <summary>
    ///     Proves that enumerated values are read in any letter case and with a hyphen or an underscore, and that a
    ///     component without a type reads as a library.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_EnumeratedValuesAnyCase_Mapped()
    {
        // Arrange: enumerated values in unusual letter case and separators
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6",
             "metadata":{"lifecycles":[{"phase":"Post_Build"}]},
             "components":[
               {"type":"OPERATING-SYSTEM","bom-ref":"os","name":"OS","scope":"EXCLUDED",
                "hashes":[{"alg":"sha-256","content":"9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08"},
                          {"alg":"SHA3_512","content":"9ece086e9bac491fac5c1d1046ca11d737b92a2b2ebd93f005d7b710110c0a678288166e7fbe796883a4f2e9b3ca9f484f521d0ce464345cc1aec96779149c14"},
                          {"alg":"Streebog-256","content":"00"}],
                "externalReferences":[{"type":"VCS","url":"https://example.com/os.git"},{"type":"Build_Meta","url":"https://example.com/meta"}],
                "licenses":[{"license":{"id":"MIT","acknowledgement":"CONCLUDED"}}]},
               {"bom-ref":"untyped","name":"Untyped"}],
             "compositions":[{"aggregate":"COMPLETE","assemblies":["os"]},
                             {"aggregate":"incomplete_first_party_only","dependencies":["os"]},
                             {"aggregate":"Not_Specified","assemblies":["untyped"]}]}
            """;

        // Act: read the document
        var (model, _) = ReadCycloneDx(json);

        // Assert: every value is mapped as its specification spelling would be
        var os = model.Components["os"];
        Assert.Equal(SbomMark.Model.LifecyclePhase.PostBuild, model.Creation.Lifecycle);
        Assert.Equal(ComponentKind.OperatingSystem, os.Kind);
        Assert.Equal("9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08", os.Hashes[HashAlgorithmId.Sha256]);
        Assert.NotNull(os.Hashes[HashAlgorithmId.Sha3_512]);
        Assert.Equal(1, model.UnmappedCounts["hash algorithms"]);
        Assert.Equal("https://example.com/os.git", os.SourceRepository);
        Assert.Equal(1, model.UnmappedCounts["external references"]);
        Assert.Equal("MIT", os.ConcludedLicense.ToString());
        Assert.Equal(Completeness.Complete, os.ContentCompleteness);
        Assert.Equal(Completeness.Incomplete, os.DependencyCompleteness);
        Assert.Equal(ComponentKind.Library, model.Components["untyped"].Kind);
        Assert.Equal(Completeness.Unknown, model.Components["untyped"].ContentCompleteness);
    }

    /// <summary>
    ///     Proves that an enumerated value outside the specification does not match the format.
    /// </summary>
    /// <param name="member">The JSON of a component member with the invalid value.</param>
    [Theory]
    [InlineData("\"type\":\"gadget\"")]
    [InlineData("\"scope\":\"sometimes\"")]
    [InlineData("\"hashes\":[{\"alg\":\"SHA-999\",\"content\":\"00\"}]")]
    [InlineData("\"externalReferences\":[{\"type\":\"homepage\",\"url\":\"https://example.com\"}]")]
    [InlineData("\"licenses\":[{\"license\":{\"id\":\"MIT\",\"acknowledgement\":\"assumed\"}}]")]
    public void CycloneDxReader_Read_UnknownEnumeratedValue_ThrowsJsonException(string member)
    {
        // Arrange: a component with the invalid value
        var json = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"components\":[{\"name\":\"A\"," + member + "}]}";

        // Act / Assert: the document does not match the format
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => ReadCycloneDx(json));
    }

    /// <summary>
    ///     Proves that an unknown composition aggregate and an unknown lifecycle phase do not match the format.
    /// </summary>
    /// <param name="member">The JSON of a document member with the invalid value.</param>
    [Theory]
    [InlineData("\"compositions\":[{\"aggregate\":\"partial\"}]")]
    [InlineData("\"metadata\":{\"lifecycles\":[{\"phase\":\"never\"}]}")]
    public void CycloneDxReader_Read_UnknownDocumentEnumeratedValue_ThrowsJsonException(string member)
    {
        // Arrange: a document with the invalid value
        var json = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\"," + member + "}";

        // Act / Assert: the document does not match the format
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => ReadCycloneDx(json));
    }

    /// <summary>
    ///     Proves that members that the reader does not know are ignored without a diagnostic.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_UnknownMembers_IgnoredWithoutDiagnostic()
    {
        // Arrange: unknown members at the top level, in the metadata and in a nested component
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","x-top":{"a":[1,2]},
             "metadata":{"x-meta":"m","component":{"type":"library","bom-ref":"s","name":"S","x-component":true,
               "components":[{"type":"library","bom-ref":"n","name":"N","x-nested":null}]}}}
            """;

        // Act: read the document
        var (model, diagnostics) = ReadCycloneDx(json);

        // Assert: the components are read and nothing is reported or counted
        Assert.Equal(["n", "s"], model.Components.Keys);
        Assert.Empty(diagnostics);
        Assert.Empty(model.UnmappedCounts);
    }

    /// <summary>
    ///     Proves that counted sections given as JSON null are not counted as unmapped data.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_NullSections_NotCounted()
    {
        // Arrange: null document and component sections
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","services":null,"declarations":null,"signature":null,
             "components":[{"type":"library","bom-ref":"a","name":"A","swid":null,"pedigree":null,"data":null}]}
            """;

        // Act: read the document
        var (model, _) = ReadCycloneDx(json);

        // Assert: nothing is counted
        Assert.Empty(model.UnmappedCounts);
    }

    /// <summary>
    ///     Proves that the reader keeps the data that the model has no field for in the extension bags: the sections
    ///     of the document, the members of a component, and the properties and external references that the model did
    ///     not take.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_UnmappedData_KeptInExtensionBags()
    {
        // Arrange: a document with a service, a signature, an unknown member and a component with a pedigree
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","version":1,"x-tool":{"a":1},
             "signature":{"algorithm":"ES256","value":"v"},
             "services":[{"name":"s"}],
             "components":[{"type":"library","bom-ref":"a","name":"A","pedigree":{"notes":"n"},
               "properties":[{"name":"p","value":"1"},{"name":"p","value":"2"}],
               "externalReferences":[{"type":"issue-tracker","url":"https://example.com/i"}]}]}
            """;

        // Act: read the document
        var (model, _) = ReadCycloneDx(json);

        // Assert: the document bag holds the sections and the unknown member, the component bag its own data
        Assert.NotNull(model.Extensions);
        Assert.Equal(FormatFamily.CycloneDx, model.Extensions.Family);
        Assert.Equal(["services", "signature", "x-tool"], model.Extensions.Members.Keys);
        var bag = Assert.IsType<ExtensionBag>(model.Components["a"].Extensions);
        Assert.Equal(["externalReferences", "pedigree", "properties"], bag.Members.Keys);
        Assert.Contains("\"2\"", bag.Members["properties"], StringComparison.Ordinal);
        Assert.Empty(model.UnrestoredCategories);
    }

    /// <summary>
    ///     Proves that a null element in an array that the CycloneDX types define fails the read with a JSON error,
    ///     which the load reports as not an SBOM (SBM1003): an array of objects, of strings, of opaque elements, the
    ///     legacy tools array, and the tool components.
    /// </summary>
    /// <param name="json">The document with a null element in a defined array.</param>
    [Theory]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"components\":[null]}")]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"components\":[{\"type\":\"library\",\"bom-ref\":\"a\",\"name\":\"a\",\"hashes\":[null]}]}")]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"dependencies\":[{\"ref\":\"a\",\"dependsOn\":[null]}]}")]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"services\":[null]}")]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"metadata\":{\"tools\":[null]}}")]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"metadata\":{\"tools\":{\"components\":[null]}}}")]
    public void CycloneDxReader_Read_NullArrayElement_ThrowsJsonException(string json)
    {
        // Act / Assert: the read fails with a JSON error
        Assert.ThrowsAny<JsonException>(() => ReadCycloneDx(json));
    }

    /// <summary>
    ///     Proves that a null element of an array in a member that the CycloneDX types do not define is kept in the
    ///     extension bag, at the document level and in a component.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ExtensionArrayWithNull_KeptInBag()
    {
        // Arrange: an unknown document member and an unknown component member, each holding a null element
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","version":1,"x-top":[null],
             "components":[{"type":"library","bom-ref":"a","name":"A","x-foo":[null,1]}]}
            """;

        // Act
        var (model, _) = ReadCycloneDx(json);

        // Assert: both members are kept with their null elements
        Assert.Equal("[null]", model.Extensions!.Members["x-top"]);
        Assert.Equal("[null,1]", model.Components["a"].Extensions!.Members["x-foo"]);
    }

    /// <summary>
    ///     Proves that data that exists only in CycloneDX 1.7 is counted and left out of the bags, while the rest of a
    ///     1.7 document is kept.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_Version17_Counts17OnlyData()
    {
        // Act: read the 1.7 fixture
        var (model, _) = ReadCycloneDx(File.ReadAllText(Fixture("Foreign", "dotnet-cyclonedx-17.cdx.json")), "1.7");

        // Assert: seven 1.7-only items are counted and unrestored; the pedigree and the other members are kept
        Assert.Equal(7, model.UnmappedCounts[FormatText.Cdx17Data]);
        Assert.Contains(FormatText.Cdx17Data, model.UnrestoredCategories);
        Assert.Contains(FormatText.HashAlgorithms, model.UnrestoredCategories);
        var core = model.Components["pkg:nuget/Example.Core@1.4.0"].Extensions!;
        Assert.Contains("pedigree", core.Members.Keys);
        Assert.DoesNotContain("isExternal", core.Members.Keys);
        Assert.DoesNotContain("citation", core.Members["externalReferences"], StringComparison.Ordinal);
        Assert.DoesNotContain("citations", model.Extensions!.Members.Keys);
        Assert.DoesNotContain("patentAssertions", model.Extensions.Members["services"], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Gets a small CycloneDX 1.6 document for the license and scope tests.
    /// </summary>
    /// <param name="components">The JSON of the members of <c>components</c>.</param>
    /// <param name="dependencies">The JSON of the members of <c>dependencies</c>.</param>
    /// <param name="subject">Whether the metadata has a subject component.</param>
    /// <returns>The document text.</returns>
    private static string SmallDocument(string components, string dependencies = "", bool subject = true) =>
        "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1," +
        "\"metadata\":{\"timestamp\":\"2025-01-01T00:00:00Z\"" +
        (subject ? ",\"component\":{\"type\":\"application\",\"bom-ref\":\"app\",\"name\":\"App\",\"version\":\"1.0.0\"}" : string.Empty) +
        "},\"components\":[" + components + "],\"dependencies\":[" + dependencies + "]}";

    /// <summary>
    ///     Gets a library component with the given members.
    /// </summary>
    /// <param name="id">The <c>bom-ref</c> and name.</param>
    /// <param name="members">More JSON members, with a leading comma, or empty.</param>
    /// <returns>The component JSON.</returns>
    private static string Library(string id, string members = "") =>
        "{\"type\":\"library\",\"bom-ref\":\"" + id + "\",\"name\":\"" + id + "\",\"version\":\"1.0.0\"" + members + "}";

    /// <summary>
    ///     Proves that a licenses array that mixes a license object with an expression, which CycloneDX 1.6 forbids,
    ///     is reported as SBM1107 and read whole, so that the declared and the concluded license are both kept.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_MixedLicenseForms_WarnsSbm1107AndKeepsEveryEntry()
    {
        // Arrange: a declared MIT object next to a concluded OR expression
        var json = SmallDocument(Library("mixed",
            ",\"licenses\":[{\"license\":{\"id\":\"MIT\",\"acknowledgement\":\"declared\"}}," +
            "{\"expression\":\"Apache-2.0 OR BSD-3-Clause\",\"acknowledgement\":\"concluded\"}]"));

        // Act
        var (model, diagnostics) = ReadCycloneDx(json);

        // Assert: one warning naming the component, and neither license is dropped
        var warning = Assert.Single(diagnostics, d => d.Code == "SBM1107");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("mixed", warning.Message, StringComparison.Ordinal);
        Assert.Equal("MIT", model.Components["mixed"].DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0 OR BSD-3-Clause", model.Components["mixed"].ConcludedLicense.ToString());
    }

    /// <summary>
    ///     Proves that several expressions in one licenses array are reported as SBM1107 and joined with AND.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_SeveralExpressions_WarnsSbm1107AndJoinsWithAnd()
    {
        // Arrange: two expressions of the same acknowledgement
        var json = SmallDocument(Library("two", ",\"licenses\":[{\"expression\":\"MIT\"},{\"expression\":\"Apache-2.0\"}]"));

        // Act
        var (model, diagnostics) = ReadCycloneDx(json);

        // Assert
        Assert.Single(diagnostics, d => d.Code == "SBM1107");
        Assert.Equal("MIT AND Apache-2.0", model.Components["two"].DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that the valid license forms (objects only, one expression, one object) give no SBM1107.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ValidLicenseForms_NoSbm1107()
    {
        // Arrange: two license objects, one expression and one object
        var json = SmallDocument(string.Join(",",
            Library("objects", ",\"licenses\":[{\"license\":{\"id\":\"MIT\"}},{\"license\":{\"id\":\"Apache-2.0\"}}]"),
            Library("expression", ",\"licenses\":[{\"expression\":\"MIT OR Apache-2.0\"}]"),
            Library("single", ",\"licenses\":[{\"license\":{\"id\":\"MIT\"}}]")));

        // Act
        var (model, diagnostics) = ReadCycloneDx(json);

        // Assert: no diagnostic, and the licenses read as before
        Assert.DoesNotContain(diagnostics, d => d.Code == "SBM1107");
        Assert.Equal("MIT AND Apache-2.0", model.Components["objects"].DeclaredLicense.ToString());
        Assert.Equal("MIT OR Apache-2.0", model.Components["expression"].DeclaredLicense.ToString());
        Assert.Equal("MIT", model.Components["single"].DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that a file component with more than one license entry is reported when it mixes forms, and that the
    ///     entries after the first, which a file cannot hold, are counted instead of being dropped silently.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_FileWithSeveralLicenses_ReportedAndCounted()
    {
        // Arrange: a file with a license object and an expression, and one with two objects
        var json = SmallDocument(
            "{\"type\":\"file\",\"bom-ref\":\"f1\",\"name\":\"a.dll\",\"licenses\":[{\"license\":{\"id\":\"MIT\"}},{\"expression\":\"Apache-2.0\"}]}," +
            "{\"type\":\"file\",\"bom-ref\":\"f2\",\"name\":\"b.dll\",\"licenses\":[{\"license\":{\"id\":\"MIT\"}},{\"license\":{\"id\":\"Apache-2.0\"}}]}");

        // Act
        var (model, diagnostics) = ReadCycloneDx(json);

        // Assert: one SBM1107 for the mixed file, and two entries counted and unrestored
        Assert.Single(diagnostics, d => d.Code == "SBM1107");
        Assert.Equal("MIT", model.Files["f1"].ConcludedLicense.ToString());
        Assert.Equal(2, model.UnmappedCounts["additional file licenses"]);
        Assert.Contains("additional file licenses", model.UnrestoredCategories);
    }

    /// <summary>
    ///     Proves that one licenses entry that holds both a license object and an expression, which CycloneDX 1.6
    ///     forbids, is reported as SBM1107 and keeps both licenses instead of dropping the object.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_LicenseAndExpressionInOneEntry_WarnsSbm1107KeepsBoth()
    {
        // Arrange: a component and a file whose single entry holds an object and an expression
        var json = SmallDocument(string.Join(",",
            Library("both", ",\"licenses\":[{\"license\":{\"id\":\"MIT\",\"acknowledgement\":\"declared\"}," +
                            "\"expression\":\"Apache-2.0 OR BSD-3-Clause\",\"acknowledgement\":\"concluded\"}]"),
            "{\"type\":\"file\",\"bom-ref\":\"f\",\"name\":\"a.dll\",\"licenses\":[{\"license\":{\"id\":\"MIT\"},\"expression\":\"Apache-2.0\"}]}"));

        // Act
        var (model, diagnostics) = ReadCycloneDx(json);

        // Assert: one warning each, the component keeps the object and the expression, and the file keeps the
        // expression and counts the object it has no place for
        var warning = Assert.Single(diagnostics, d => d.Code == "SBM1107");
        Assert.Contains("2 occurrence", warning.Message, StringComparison.Ordinal);
        Assert.Equal("MIT", model.Components["both"].DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0 OR BSD-3-Clause", model.Components["both"].ConcludedLicense.ToString());
        Assert.Equal("Apache-2.0", model.Files["f"].ConcludedLicense.ToString());
        Assert.Equal(1, model.UnmappedCounts["additional file licenses"]);
    }

    /// <summary>
    ///     Proves that a file component marked <c>scope: excluded</c>, at top level or nested, is counted as
    ///     unsupported component scope (a file has no relationship that could carry it) and adds no relationship.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ExcludedFile_CountedUnmapped()
    {
        // Arrange: a top-level excluded file, and an excluded file nested in a library
        var json = SmallDocument(string.Join(",",
            "{\"type\":\"file\",\"bom-ref\":\"top\",\"name\":\"top.dll\",\"scope\":\"excluded\"}",
            Library("lib", ",\"components\":[{\"type\":\"file\",\"bom-ref\":\"nested\",\"name\":\"n.dll\",\"scope\":\"excluded\"}]")));

        // Act
        var (model, _) = ReadCycloneDx(json);

        // Assert: both are counted and unrestored, and the only depends-on relationships are none
        Assert.Equal(2, model.UnmappedCounts["component scope"]);
        Assert.Contains("component scope", model.UnrestoredCategories);
        Assert.DoesNotContain(model.Relationships, r => r.Kind == RelationshipKind.DependsOn);
    }

    /// <summary>
    ///     Proves that a component with <c>scope: excluded</c> that no dependency entry reaches gets a build
    ///     depends-on relationship from the subject, and a development one with the SbomMark scope property.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ExcludedWithoutDependencyEntry_BuildRelationshipFromSubject()
    {
        // Arrange: two excluded components, one with the development property, and no dependencies
        var json = SmallDocument(string.Join(",",
            Library("tool", ",\"scope\":\"excluded\""),
            Library("tester", ",\"scope\":\"excluded\",\"properties\":[{\"name\":\"sbommark:dependencyScope\",\"value\":\"development\"}]")));

        // Act
        var (model, diagnostics) = ReadCycloneDx(json);

        // Assert: one relationship each, with the scope, and nothing unmapped
        Assert.Contains(new Relationship("app", RelationshipKind.DependsOn, DependencyScope.Build, "tool"), model.Relationships);
        Assert.Contains(new Relationship("app", RelationshipKind.DependsOn, DependencyScope.Development, "tester"), model.Relationships);
        Assert.Equal(2, model.Relationships.Count);
        Assert.False(model.UnmappedCounts.ContainsKey("component scope"));
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that no relationship is added for components that a dependency entry already reaches, for the
    ///     other scopes (<c>required</c>, <c>optional</c> and none).
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ScopeOtherCases_NoRelationshipAdded()
    {
        // Arrange: an excluded component that an entry reaches, and required, optional and unscoped ones
        var json = SmallDocument(string.Join(",",
            Library("reached", ",\"scope\":\"excluded\""),
            Library("required", ",\"scope\":\"required\""),
            Library("optional", ",\"scope\":\"optional\""),
            Library("plain")),
            "{\"ref\":\"app\",\"dependsOn\":[\"reached\"]}");

        // Act
        var (model, _) = ReadCycloneDx(json);

        // Assert: only the relationship of the dependency entry, with the build scope
        var relationship = Assert.Single(model.Relationships);
        Assert.Equal(new Relationship("app", RelationshipKind.DependsOn, DependencyScope.Build, "reached"), relationship);
    }

    /// <summary>
    ///     Proves that an excluded component that a contained-component relationship reaches, or that is in a document
    ///     without a subject, is counted as unmapped data instead of being dropped silently.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ExcludedWithoutPlaceForScope_CountedUnmapped()
    {
        // Arrange: an excluded component nested in a library, and an excluded one in a document without a subject
        var nested = SmallDocument(Library("outer", ",\"components\":[" + Library("inner", ",\"scope\":\"excluded\"") + "]"));
        var noSubject = SmallDocument(Library("tool", ",\"scope\":\"excluded\""), subject: false);

        // Act
        var (nestedModel, _) = ReadCycloneDx(nested);
        var (noSubjectModel, _) = ReadCycloneDx(noSubject);

        // Assert: counted and unrestored, with no depends-on relationship
        Assert.Equal(1, nestedModel.UnmappedCounts["component scope"]);
        Assert.Contains("component scope", nestedModel.UnrestoredCategories);
        Assert.DoesNotContain(nestedModel.Relationships, r => r.Kind == RelationshipKind.DependsOn);
        Assert.Equal(1, noSubjectModel.UnmappedCounts["component scope"]);
        Assert.Empty(noSubjectModel.Relationships);
    }

    /// <summary>
    ///     Proves that a component with many thousands of licenses reads as one conjunction that is written and read
    ///     again with every license, without overflowing the stack.
    /// </summary>
    [Fact]
    public void CycloneDxReader_Read_ManyLicenses_ReadsWholeConjunction()
    {
        // Arrange: one component with 20,000 license entries
        var licenses = string.Join(",", Enumerable.Range(0, 20000).Select(_ => "{\"license\":{\"id\":\"MIT\"}}"));
        var json = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"components\":[{\"type\":\"library\",\"bom-ref\":\"a\",\"name\":\"a\",\"version\":\"1\",\"licenses\":[" + licenses + "]}]}";

        // Act
        var (model, _) = ReadCycloneDx(json);
        var component = model.Components.Values.Single(c => c.Name == "a");
        var license = component.DeclaredLicense.IsExpression ? component.DeclaredLicense : component.ConcludedLicense;

        // Assert: one conjunction of every license, which renders without overflowing the stack
        Assert.Equal(string.Join(" AND ", Enumerable.Repeat("MIT", 20000)), license.Expression!.ToString());
    }
}
