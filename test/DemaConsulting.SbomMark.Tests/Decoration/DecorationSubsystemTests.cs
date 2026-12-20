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


using System.Reflection;
using System.Text.Json;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using NJsonSchema;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Subsystem tests of the Decoration subsystem: the reader and the engine together, through
///     <see cref="SbomDecoration"/> and <see cref="SbomDocument.Apply(SbomDecoration)"/>.
/// </summary>
public class DecorationSubsystemTests
{
    /// <summary>
    ///     The first line of every test decoration.
    /// </summary>
    private const string Header = "schema: sbommark-decoration/1\n";

    /// <summary>
    ///     Parses and applies a decoration to a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="text">The decoration text after the schema line.</param>
    /// <returns>The warnings.</returns>
    private static IReadOnlyList<SbomDiagnostic> Apply(SbomDocument document, string text) =>
        document.Apply(SbomDecoration.Parse(Header + text, "test.yaml", null));

    /// <summary>
    ///     Creates a document of a small package.
    /// </summary>
    /// <returns>The document.</returns>
    private static SbomDocument Package() => Document(DecorationEngineTests.Package());

    /// <summary>
    ///     Proves the add-component operation: values, supplier, manufacturer and completeness.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_AddComponent_ValuesAndCompleteness()
    {
        // Act: add a component with a supplier, a manufacturer and a completeness statement
        var document = Package();
        Apply(document, """
            components:
              - id: t
                name: Tool
                version: "1"
                purl: pkg:generic/tool@1
                supplier: { organization: Acme, email: info@acme.example }
                manufacturer: { organization: Acme Labs }
                dependencies-complete: true
            """);

        // Assert: the component is in the view and the model
        var info = Assert.Single(document.Components, c => c.Name == "Tool");
        Assert.Equal("Acme", info.Supplier);
        Assert.Equal(Completeness.Complete, document.Model.Components[info.Purl!].DependencyCompleteness);
        Assert.Equal("Acme Labs", document.Model.Components[info.Purl!].Manufacturer!.Name);
    }

    /// <summary>
    ///     Proves the supplier operation: set, replace and declare unknown.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_Supplier_SetReplaceUnknown()
    {
        // Arrange: two packages with suppliers
        var model = DecorationEngineTests.Package();
        CorpusModels.AddPackage(model, "One.Package", "1.0.0", "Old One");
        CorpusModels.AddPackage(model, "Two.Package", "1.0.0", "Old Two");
        var document = Document(model);

        // Act: replace one supplier, declare the other unknown
        Apply(document, """
            overrides:
              - { match: { name: One.Package }, supplier: { organization: New One } }
              - { match: { name: Two.Package }, supplier: unknown }
            """);

        // Assert: the view shows the new supplier and no supplier
        Assert.Equal("New One", Assert.Single(document.Components, c => c.Name == "One.Package").Supplier);
        Assert.Null(Assert.Single(document.Components, c => c.Name == "Two.Package").Supplier);
    }

    /// <summary>
    ///     Proves that a supplier that a decoration sets is kept as given, even when it contains commas: only the
    ///     supplier that is inferred from the nuspec authors is normalized (decision D66).
    /// </summary>
    [Fact]
    public void DecorationSubsystem_Supplier_WithCommas_KeptAsGiven()
    {
        // Arrange: a package with an inferred supplier
        var model = DecorationEngineTests.Package();
        CorpusModels.AddPackage(model, "Comma.Package", "1.0.0", "Old, Authors");
        var document = Document(model);

        // Act: override the supplier with a text that holds commas without spaces
        Apply(document, """
            overrides:
              - { match: { name: Comma.Package }, supplier: { organization: "Contoso,Inc.,Ltd" } }
            """);

        // Assert: the text is exactly as given
        Assert.Equal("Contoso,Inc.,Ltd", Assert.Single(document.Components, c => c.Name == "Comma.Package").Supplier);
    }

    /// <summary>
    ///     Proves the license operation: declared and concluded licenses are overridden and the concluded one records
    ///     the provenance decoration in both formats.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_Licenses_ConcludedRecordsDecorationProvenance()
    {
        // Arrange: a package without licenses
        var model = DecorationEngineTests.Package();
        CorpusModels.AddPackage(model, "Lic.Package", "1.0.0", "Lic");
        var document = Document(model);

        // Act: override both licenses
        Apply(document, "overrides:\n  - { match: { name: Lic.Package }, license: Apache-2.0, concluded-license: Apache-2.0 }\n");

        // Assert: the provenance is the decoration, in CycloneDX and in SPDX
        var package = document.Model.Components["pkg:nuget/lic.package@1.0.0"];
        Assert.Equal(("Apache-2.0", LicenseProvenance.Decoration), (package.ConcludedLicense.ToString(), package.ConcludedProvenance!.Value));
        var cdx = JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes);
        var component = AllCdxComponents(cdx).First(c => Text(c, "name") == "Lic.Package");
        Assert.Contains("decoration", component.GetRawText(), StringComparison.Ordinal);
        var spdx = JsonElement.Parse(Save(document, SbomFormat.Spdx).Bytes);
        Assert.Contains("decoration", Text(SpdxPackage(spdx, "Lic.Package"), "licenseComments"), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves the relationship operation: a relationship is added and reaches the view.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_Relationship_AddedToView()
    {
        // Arrange: a package and a tool, with no relationship between them
        var model = DecorationEngineTests.Package();
        CorpusModels.AddPackage(model, "Lib.Package", "1.0.0", "Lib");
        var document = Document(model);

        // Act: the subject depends on the package
        Apply(document, "relationships:\n  - { from: subject, type: depends-on, to: 'purl:pkg:nuget/Lib.Package@1.0.0' }\n");

        // Assert: the subject's dependencies list it
        Assert.Contains(document.Subject!.DependsOn, c => c.Name == "Lib.Package");
    }

    /// <summary>
    ///     Proves that a decoration that cannot be applied is rejected and leaves the document unchanged.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_CollidingDecoration_RejectedDocumentUnchanged()
    {
        // Arrange: a document with a package, and its bytes before the decoration
        var model = DecorationEngineTests.Package();
        CorpusModels.AddPackage(model, "Taken.Package", "1.0.0", "Taken");
        var document = Document(model);
        var before = Save(document, SbomFormat.Spdx).Bytes;

        // Act: a decoration that adds an extra component and a colliding one
        var exception = Assert.Throws<SbomException>(() => Apply(
            document,
            "components:\n  - id: extra\n    name: Extra\n  - id: taken\n    name: Taken\n    purl: pkg:nuget/Taken.Package@1.0.0\n"));

        // Assert: SBM4006, no component was added, and the saved bytes are the same
        Assert.Equal("SBM4006", Assert.Single(exception.Diagnostics).Code);
        Assert.DoesNotContain(document.Components, c => c.Name == "Extra");
        Assert.Equal(before, Save(document, SbomFormat.Spdx).Bytes);
    }

    /// <summary>
    ///     Proves that the version 1.10 stays a string through the whole subsystem.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_VersionScalar110_StaysString()
    {
        // Act: add a component with the version 1.10
        var document = Package();
        Apply(document, "components:\n  - id: a\n    name: A\n    version: 1.10\n");

        // Assert: the version is 1.10, not 1.1
        Assert.Equal("1.10", Assert.Single(document.Components, c => c.Name == "A").Version);
    }

    /// <summary>
    ///     Proves that a duplicate key is rejected with its position.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_DuplicateKey_Rejected()
    {
        // Act: parse a file with the key schema twice
        var exception = Assert.Throws<SbomException>(() => SbomDecoration.Parse(
            Header + "schema: sbommark-decoration/1\n",
            "dup.yaml",
            null));

        // Assert: SBM4003 with file and line
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM4003", diagnostic.Code);
        Assert.Equal("dup.yaml(2,1)", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that a decoration file nested deeper than 64 levels is rejected by the subsystem with SBM4001 at the
    ///     level that exceeds the limit, so that a hostile file cannot overflow the stack.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_NestingBeyondLimit_RejectedSbm4001WithPosition()
    {
        // Act: parse a file whose components value is 64 nested flow sequences (65 levels with the top level)
        var exception = Assert.Throws<SbomException>(() => SbomDecoration.Parse(
            Header + "components: " + YamlLoaderTests.Nested(64) + "\n",
            "deep.yaml",
            null));

        // Assert: SBM4001 at the 64th bracket
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM4001", diagnostic.Code);
        Assert.Equal("deep.yaml(2,76)", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that an alias bomb in a decoration file is rejected by the subsystem with SBM4003 for each anchor and
    ///     alias with its position, without expanding an alias.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_AliasBomb_RejectedSbm4003WithoutExpansion()
    {
        // Act: parse a file that is an alias bomb
        var exception = Assert.Throws<SbomException>(() => SbomDecoration.Parse(
            Header + YamlLoaderTests.AliasBomb(),
            "bomb.yaml",
            null));

        // Assert: one SBM4003 per anchor (7) and alias (54), each with its position
        Assert.Equal(61, exception.Diagnostics.Count);
        Assert.All(exception.Diagnostics, d => Assert.Equal("SBM4003", d.Code));
        Assert.All(exception.Diagnostics, d => Assert.StartsWith("bomb.yaml(", d.Location));
        Assert.Equal(54, exception.Diagnostics.Count(d => d.Message.Contains("an alias is not allowed", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that a variable value with YAML syntax is not read as structure.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_VariableWithYamlSyntax_NotInterpretedAsStructure()
    {
        // Arrange: a value that would add a component and an anchor if it were YAML
        var variables = new Dictionary<string, string> { ["v"] = "1\n  - id: injected\n    name: &x Injected" };
        var decoration = SbomDecoration.Parse(Header + "components:\n  - id: a\n    name: A\n    version: ${v}\n", "v.yaml", variables);
        var document = Package();

        // Act: apply
        document.Apply(decoration);

        // Assert: one new component whose version is the literal text; no injected component
        Assert.DoesNotContain(document.Components, c => c.Name == "Injected");
        Assert.Equal("1\n  - id: injected\n    name: &x Injected", Assert.Single(document.Components, c => c.Name == "A").Version);
    }

    /// <summary>
    ///     Proves that an undefined variable is rejected with SBM4004.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_UndefinedVariable_Rejected()
    {
        // Act / Assert: parse a file that uses a variable nobody defines
        var exception = Assert.Throws<SbomException>(() => SbomDecoration.Parse(
            Header + "components:\n  - id: a\n    name: ${missing}\n",
            "u.yaml",
            null));
        Assert.Equal("SBM4004", Assert.Single(exception.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that applying a decoration twice gives the same saved bytes as applying it once.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_ApplyTwice_SameAsOnce()
    {
        // Arrange: a decoration with a component, files, an override and a relationship
        var decoration = SbomDecoration.Parse(
            Header + """
            components:
              - id: tool
                name: Inner
                purl: pkg:github/doe/inner@2.0
                concluded-license: MIT
                files: [ "win-x64/**" ]
            overrides:
              - { match: { name: Demo.Tool }, supplier: { organization: Demo } }
            relationships:
              - { from: subject, type: depends-on, scope: build, to: tool, comment: c }
            """,
            "twice.yaml",
            null);
        var once = Package();
        var twice = Package();

        // Act: apply once and twice
        once.Apply(decoration);
        twice.Apply(decoration);
        var warnings = twice.Apply(decoration);

        // Assert: no warnings, and identical bytes in both formats
        Assert.Empty(warnings);
        Assert.Equal(Save(once, SbomFormat.CycloneDx).Bytes, Save(twice, SbomFormat.CycloneDx).Bytes);
        Assert.Equal(Save(once, SbomFormat.Spdx).Bytes, Save(twice, SbomFormat.Spdx).Bytes);
    }

    /// <summary>
    ///     Proves that a file pattern that matches nothing warns with SBM4008.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_FilePatternNoMatch_WarnsSbm4008()
    {
        // Act: a component whose pattern matches no file
        var warnings = Apply(Package(), "components:\n  - id: a\n    name: A\n    files: [ \"nothing/**\" ]\n");

        // Assert: one SBM4008 warning
        var warning = Assert.Single(warnings);
        Assert.Equal(("SBM4008", SbomSeverity.Warning), (warning.Code, warning.Severity));
    }

    /// <summary>
    ///     Proves that an override that matches nothing warns with SBM4007.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_OverrideNoMatch_WarnsSbm4007()
    {
        // Act: an override for a package that is not in the document
        var warnings = Apply(Package(), "overrides:\n  - { match: { name: Absent }, supplier: unknown }\n");

        // Assert: one SBM4007 warning
        Assert.Equal("SBM4007", Assert.Single(warnings).Code);
    }

    /// <summary>
    ///     Proves that a decoration promotes a build-only source generator to shipped: its CycloneDX scope changes
    ///     from excluded to required.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_PromoteBuildOnlySourceGenerator_Shipped()
    {
        // Arrange: a generator that is a build-only dependency
        var model = DecorationEngineTests.Package();
        var generator = CorpusModels.AddPackage(model, "Gen.Source", "1.0.0", "Gen");
        CorpusModels.Depend(model, model.Subject!.Key, generator.Key, DependencyScope.Build);
        var document = Document(model);
        var buildOnly = AllCdxComponents(JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes))
            .First(c => Text(c, "name") == "Gen.Source");
        Assert.Equal("excluded", Text(buildOnly, "scope"));

        // Act: promote it
        Assert.Empty(Apply(document, "overrides:\n  - { match: { purl: 'pkg:nuget/Gen.Source@1.0.0' }, scope: runtime }\n"));

        // Assert: shipped now
        var shipped = AllCdxComponents(JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes))
            .First(c => Text(c, "name") == "Gen.Source");
        Assert.Equal("required", Text(shipped, "scope"));
    }

    /// <summary>
    ///     Proves that an override <c>source</c> and <c>description</c> are written to both formats (CycloneDX
    ///     <c>vcs</c> and <c>source-distribution</c> references and the description; SPDX package description and the
    ///     <c>sbommark:sourceRepository</c> comment line) and read back.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_OverrideSourceAndDescription_WrittenToCycloneDxAndSpdx()
    {
        // Arrange: a source-only package without a repository or a description
        var model = DecorationEngineTests.Package();
        var polyfill = CorpusModels.AddPackage(model, "Polyfill", "9.1.0", "Polyfill");
        CorpusModels.Depend(model, model.Subject!.Key, polyfill.Key, DependencyScope.Runtime);
        var document = Document(model);
        const string Source = "https://github.com/contoso/Polyfill";

        // Act: apply the override with a folded description
        Assert.Empty(Apply(document, """
            overrides:
              - match: { name: Polyfill }
                supplier: { organization: Contoso Source Authors, url: "https://github.com/contoso" }
                source: https://github.com/contoso/Polyfill
                description: >
                  Source-only package that adds newer APIs
                  to older target frameworks.
            """));
        var expected = "Source-only package that adds newer APIs to older target frameworks.";

        // Assert: CycloneDX carries the description and both references
        var cdx = JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes);
        var component = AllCdxComponents(cdx).First(c => Text(c, "name") == "Polyfill");
        Assert.Equal(expected, Text(component, "description"));
        var references = Array(component, "externalReferences").ToList();
        Assert.Contains(references, r => Text(r, "type") == "vcs" && Text(r, "url") == Source);
        Assert.Contains(references, r => Text(r, "type") == "source-distribution" && Text(r, "url") == Source);

        // Assert: SPDX carries the description and the comment line
        var spdx = JsonElement.Parse(Save(document, SbomFormat.Spdx).Bytes);
        var package = SpdxPackage(spdx, "Polyfill");
        Assert.Equal(expected, Text(package, "description"));
        Assert.Contains("sbommark:sourceRepository=" + Source, Text(package, "comment"), StringComparison.Ordinal);

        // Assert: the overridden supplier is tagged as set by decoration in both formats (decision D65)
        Assert.Equal(["decoration"], Properties(component, "sbommark:supplierSource"));
        Assert.Contains("sbommark:supplierSource=decoration", Text(package, "comment")!.Split('\n'));

        // Assert: both documents load back with the values, and the supplier is still decorated
        var loadedPolyfills = new[] { SbomFormat.CycloneDx, SbomFormat.Spdx }
            .Select(format => Load(Save(document, format).Bytes).Model.Components.Values.Single(c => c.Name == "Polyfill"));
        foreach (var back in loadedPolyfills)
        {
            Assert.Equal(Source, back.SourceRepository);
            Assert.Equal(expected, back.Description);
            Assert.Equal(("Contoso Source Authors", ValueSource.Decorated), (back.Supplier!.Name, back.Supplier.Source));
        }
    }

    /// <summary>
    ///     Proves that a component that a decoration adds, and a manufacturer that an override sets, follow the supplier
    ///     rule: only the supplier gets <c>sbommark:supplierSource=decoration</c>, a component without a supplier gets no
    ///     such property, and a supplier that is not decorated keeps its own source.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_SupplierSource_AddedComponentAndManufacturerOnly_TaggedBySupplier()
    {
        // Arrange: a package that keeps its inferred supplier, and one whose override sets only the manufacturer
        var model = DecorationEngineTests.Package();
        var kept = CorpusModels.AddPackage(model, "Kept.Lib", "1.0.0", "Kept.Lib");
        kept.Supplier = new Party { Name = "Kept Authors", Source = ValueSource.Inferred };
        var maker = CorpusModels.AddPackage(model, "Maker.Lib", "1.0.0", "Maker.Lib");
        CorpusModels.Depend(model, model.Subject!.Key, kept.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, model.Subject.Key, maker.Key, DependencyScope.Runtime);
        var document = Document(model);

        // Act: add a component with a supplier, and override only the manufacturer of a package
        Assert.Empty(Apply(document, """
            components:
              - id: tool
                name: Inner Tool
                version: "2.0"
                kind: application
                supplier: { organization: Doe Inc }
                purl: pkg:github/Doe/Inner@2.0
            overrides:
              - match: { name: Maker.Lib }
                manufacturer: { organization: Maker Inc }
            """));

        // Assert: the added component is tagged, the kept supplier keeps inferred, and the manufacturer-only package has none
        var cdx = JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes);
        var components = AllCdxComponents(cdx).ToList();
        Assert.Equal(["decoration"], Properties(components.First(c => Text(c, "name") == "Inner Tool"), "sbommark:supplierSource"));
        Assert.Equal(["inferred"], Properties(components.First(c => Text(c, "name") == "Kept.Lib"), "sbommark:supplierSource"));
        Assert.Empty(Properties(components.First(c => Text(c, "name") == "Maker.Lib"), "sbommark:supplierSource"));
    }

    /// <summary>
    ///     Proves that the embedded JSON Schema accepts the JSON view of the PandocTool decoration and rejects an
    ///     unknown key, a wrong schema version and a boolean written as text.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DecorationSubsystem_EmbeddedJsonSchema_ValidatesDecorations()
    {
        // Arrange: the schema, and the JSON form of a decoration (the reader accepts JSON)
        var schema = await JsonSchema.FromJsonAsync(DecorationFileReaderTests.ReadEmbeddedSchema(), TestContext.Current.CancellationToken);
        const string valid = """
            {
              "schema": "sbommark-decoration/1",
              "variables": { "v": "1" },
              "components": [ {
                "id": "pandoc", "name": "Pandoc", "version": "1.10", "kind": "application",
                "supplier": { "person": "John MacFarlane", "url": "https://pandoc.org/" },
                "license": "GPL-2.0-or-later", "purl": "pkg:github/jgm/pandoc@1.10",
                "hashes": { "sha256": "0000000000000000000000000000000000000000000000000000000000000000" },
                "dependencies-complete": false, "files": [ "win-x64/**" ] } ],
              "overrides": [ { "match": { "name": "Microsoft.*" }, "supplier": "unknown", "scope": "runtime",
                "source": "https://github.com/dotnet/runtime", "description": "A description" } ],
              "relationships": [ { "from": "subject", "type": "depends-on", "scope": "build", "to": "pandoc" } ]
            }
            """;

        // Assert: the valid document passes, and the same document is read by the reader
        Assert.Empty(schema.Validate(valid));
        Assert.Single(ReadDecoration(valid).Components);
        Assert.Equal("https://github.com/dotnet/runtime", ReadDecoration(valid).Overrides[0].Source);

        // Assert: the negative controls fail
        Assert.NotEmpty(schema.Validate(valid.Replace("\"version\": \"1.10\"", "\"color\": \"red\"")));
        Assert.NotEmpty(schema.Validate(valid.Replace("sbommark-decoration/1", "sbommark-decoration/2")));
        Assert.NotEmpty(schema.Validate(valid.Replace("\"dependencies-complete\": false", "\"dependencies-complete\": \"no\"")));
        Assert.NotEmpty(schema.Validate(valid.Replace("https://github.com/dotnet/runtime", "ftp://example.com/runtime")));

        // Assert: a source without a host and a blank description fail the schema and the reader alike (review feedback)
        foreach (var noHost in new[] { "https:///repo", "git://", "http://:80/repo", "https://?query" })
        {
            var text = valid.Replace("https://github.com/dotnet/runtime", noHost);
            Assert.NotEmpty(schema.Validate(text));
            Assert.Throws<SbomException>(() => ReadDecoration(text));
        }

        foreach (var blank in new[] { "", " ", " \\t\\n " })
        {
            var text = valid.Replace("\"A description\"", "\"" + blank + "\"");
            Assert.NotEmpty(schema.Validate(text));
            Assert.Throws<SbomException>(() => ReadDecoration(text));
        }
    }

    /// <summary>
    ///     Reads decoration text through the decoration reader.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The data.</returns>
    private static SbomMark.Decoration.DecorationData ReadDecoration(string text) =>
        SbomMark.Decoration.DecorationFileReader.Read(text, "schema.json", null);

    /// <summary>
    ///     Proves that YAML is parsed in one place only: the YamlLoader unit of the Decoration subsystem is the only
    ///     code of the library that references SharpYaml (an architecture rule of the SharpYaml design), so no other
    ///     type uses a SharpYaml type in a signature, a field, a base type or a call in its compiled code, while the
    ///     loader does.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_SharpYaml_ReferencedOnlyByYamlLoader()
    {
        // Arrange: every type of the library assembly, with the loader (and its nested and compiler-generated types)
        // set apart
        const string yamlLoader = "DemaConsulting.SbomMark.Decoration.YamlLoader";
        var types = typeof(SbomDecoration).Assembly.GetTypes();
        static bool IsYamlLoader(Type type)
        {
            var name = type.FullName ?? string.Empty;
            return name == yamlLoader || name.StartsWith(yamlLoader + "+", StringComparison.Ordinal);
        }

        // Act: find the types that use SharpYaml
        var users = types.Where(UsesSharpYaml).ToList();

        // Assert: the loader does, and nothing else does
        Assert.Contains(users, IsYamlLoader);
        Assert.Empty(users.Where(t => !IsYamlLoader(t)).Select(t => t.FullName));
    }

    /// <summary>
    ///     Checks whether a type uses a SharpYaml type in its base type, interfaces, fields, signatures or the
    ///     member references of its compiled code.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>True when it does.</returns>
    private static bool UsesSharpYaml(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                 BindingFlags.Static | BindingFlags.DeclaredOnly;
        if (IsYaml(type.BaseType) || type.GetInterfaces().Any(IsYaml))
        {
            return true;
        }

        if (type.GetFields(all).Any(f => IsYaml(f.FieldType)) || type.GetProperties(all).Any(p => IsYaml(p.PropertyType)))
        {
            return true;
        }

        var methods = type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all));
        return methods.Any(m => m.GetParameters().Any(p => IsYaml(p.ParameterType)) ||
                                (m is MethodInfo info && IsYaml(info.ReturnType)) ||
                                CallsSharpYaml(m));
    }

    /// <summary>
    ///     Checks whether a type, or a type argument of it, comes from the SharpYaml assembly.
    /// </summary>
    /// <param name="type">The type, or null.</param>
    /// <returns>True when it does.</returns>
    private static bool IsYaml(Type? type) =>
        type != null && (IsYamlAssembly(type) || HasYamlElementType(type) || HasYamlTypeArgument(type));

    /// <summary>
    ///     Checks whether a type is declared in the SharpYaml assembly.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>True when it is.</returns>
    private static bool IsYamlAssembly(Type type) =>
        string.Equals(type.Assembly.GetName().Name, "SharpYaml", StringComparison.Ordinal);

    /// <summary>
    ///     Checks whether the element type of an array, pointer or reference type comes from SharpYaml.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>True when it has an element type from SharpYaml.</returns>
    private static bool HasYamlElementType(Type type) => type.HasElementType && IsYaml(type.GetElementType());

    /// <summary>
    ///     Checks whether a type argument of a generic type comes from SharpYaml.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>True when it has a type argument from SharpYaml.</returns>
    private static bool HasYamlTypeArgument(Type type) => type.IsGenericType && type.GetGenericArguments().Any(IsYaml);

    /// <summary>
    ///     Scans the IL of a method for member tokens (calls, object creation, field and type access) that resolve
    ///     to a SharpYaml member.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <returns>True when a token resolves to SharpYaml.</returns>
    private static bool CallsSharpYaml(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il == null)
        {
            return false;
        }

        // A metadata token follows an opcode that takes one, in four bytes, little endian, with the table in the last byte
        // (0x01 TypeRef, 0x02 TypeDef, 0x04 Field, 0x06 MethodDef, 0x0A MemberRef, 0x1B TypeSpec, 0x2B MethodSpec). The
        // opcode is checked too (the calls, object creation, casts, field access, boxing, array and type token opcodes,
        // and the opcodes that follow the 0xFE prefix), because bytes of other operands can look like a token and
        // resolve to a SharpYaml member by chance when the metadata changes
        var tables = new byte[] { 0x01, 0x02, 0x04, 0x06, 0x0A, 0x1B, 0x2B };
        var tokenOpcodes = new byte[] { 0x27, 0x28, 0x6F, 0x70, 0x71, 0x73, 0x74, 0x75, 0x79, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F, 0x80, 0x8C, 0x8D, 0x8F, 0xA3, 0xA4, 0xA5, 0xC2, 0xC6, 0xD0 };
        var prefixedTokenOpcodes = new byte[] { 0x06, 0x07, 0x15, 0x16, 0x1C };
        for (var i = 0; i + 4 < il.Length; i++)
        {
            var takesToken = tokenOpcodes.Contains(il[i]) || (i > 0 && il[i - 1] == 0xFE && prefixedTokenOpcodes.Contains(il[i]));
            if (!takesToken || !tables.Contains(il[i + 4]))
            {
                continue;
            }

            var token = BitConverter.ToInt32(il, i + 1);
            try
            {
                var member = method.Module.ResolveMember(token, method.DeclaringType?.GetGenericArguments(), null);
                if (member != null && (IsYaml(member.DeclaringType) || (member is Type resolved && IsYaml(resolved))))
                {
                    return true;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or BadImageFormatException or NotSupportedException)
            {
                // A byte pattern that is not a token
            }
        }

        return false;
    }

    /// <summary>
    ///     Proves that the Decoration subsystem combines a shared toolchain file and a product file in one generation: the
    ///     versions come from a variable file, the product file sees what the shared file added, and the declared linkage
    ///     is recorded and removed.
    /// </summary>
    [Fact]
    public void DecorationSubsystem_Generate_SharedToolchainAndProductFiles_Combined()
    {
        // Arrange
        using var fixture = new Generation.FolderFixture();
        var capture = Path.Join(fixture.Root, "versions.json");
        File.WriteAllText(capture, "{ \"JobId\": \"build\", \"Versions\": { \"arm\": \"9.60.2\" } }");
        var variables = SbomDecoration.LoadVariables(capture);
        var shared = SbomDecoration.Parse(
            Header + "components:\n  - id: arm\n    name: Example ARM Compiler\n    version: ${arm}\n    linkage: static\n" +
            "relationships:\n  - { from: subject, type: depends-on, to: arm, scope: build }\n",
            "shared.yaml",
            variables);
        var product = SbomDecoration.Parse(
            Header + "overrides:\n  - { match: { name: Example ARM Compiler }, supplier: { organization: Example Tools AB }, linkage: none }\n" +
            "  - { match: { name: Newtonsoft.Json }, linkage: dynamic }\n",
            "product.yaml",
            null);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.2.3",
            Supplier = "Contoso Ltd.",
            Timestamp = Generation.GenerationScenarios.Timestamp,
            Decorations = [shared, product],
        });
        var model = result.Document.Model;

        // Assert
        var compiler = model.Components.Values.Single(c => c.Name == "Example ARM Compiler");
        Assert.Equal("9.60.2", compiler.Version);
        Assert.Equal("Example Tools AB", compiler.Supplier?.Name);
        Assert.DoesNotContain("sbommark:linkage", compiler.Properties.Keys);
        var json = model.Components.Values.Single(c => c.Name == "Newtonsoft.Json");
        Assert.Equal("dynamic", json.Properties["sbommark:linkage"]);
        Assert.Equal("declared", json.Properties["sbommark:linkageBasis"]);
    }

    /// <summary>
    ///     Proves the hostile input handling of the decoration: a variable file whose name escapes a surrogate without
    ///     its pair is SBM4010, a pattern with too many wildcards to compile is SBM4009, and a pattern with many
    ///     wildcards is matched against a long component name without the match timing out (the override matches
    ///     nothing, SBM4007).
    /// </summary>
    [Fact]
    public void DecorationSubsystem_HostileInput_ReportedWithTheirCodes()
    {
        // Arrange: a variable file with an unpaired surrogate, and a package with a component of a long name
        var variables = Path.Join(Path.GetTempPath(), $"variables-{Guid.NewGuid():N}.json");
        File.WriteAllText(variables, "{ \"a\\uD800\": \"1\" }");
        var model = DecorationEngineTests.Package();
        CorpusModels.AddPackage(model, new string('a', 200), "1.0.0", "Supplier");
        var document = Document(model);
        try
        {
            // Act
            var exception = Assert.Throws<SbomException>(() => SbomDecoration.LoadVariables(variables));
            var complex = Assert.Throws<SbomException>(() => SbomDecoration.Parse(
                "schema: sbommark-decoration/1\noverrides:\n  - { match: { name: \"" + string.Concat(Enumerable.Repeat("*a", 1000)) + "\" }, supplier: { organization: X } }\n",
                "complex.yaml",
                null));
            var warnings = Apply(document, """
                overrides:
                  - { match: { name: "*a*a*a*a*a*a*a*a*a*a*a*a*a*a*b" }, supplier: { organization: Never } }
                """);

            // Assert
            Assert.Equal("SBM4010", Assert.Single(exception.Diagnostics).Code);
            Assert.Equal("SBM4009", Assert.Single(complex.Diagnostics).Code);
            Assert.Equal("SBM4007", Assert.Single(warnings).Code);
        }
        finally
        {
            File.Delete(variables);
        }
    }
}
