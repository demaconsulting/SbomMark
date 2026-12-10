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
        var cdx = JsonDocument.Parse(Save(document, SbomFormat.CycloneDx).Bytes).RootElement;
        var component = AllCdxComponents(cdx).First(c => Text(c, "name") == "Lic.Package");
        Assert.Contains("decoration", component.GetRawText(), StringComparison.Ordinal);
        var spdx = JsonDocument.Parse(Save(document, SbomFormat.Spdx).Bytes).RootElement;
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
        var buildOnly = AllCdxComponents(JsonDocument.Parse(Save(document, SbomFormat.CycloneDx).Bytes).RootElement)
            .First(c => Text(c, "name") == "Gen.Source");
        Assert.Equal("excluded", Text(buildOnly, "scope"));

        // Act: promote it
        Assert.Empty(Apply(document, "overrides:\n  - { match: { purl: 'pkg:nuget/Gen.Source@1.0.0' }, scope: runtime }\n"));

        // Assert: shipped now
        var shipped = AllCdxComponents(JsonDocument.Parse(Save(document, SbomFormat.CycloneDx).Bytes).RootElement)
            .First(c => Text(c, "name") == "Gen.Source");
        Assert.Equal("required", Text(shipped, "scope"));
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
              "overrides": [ { "match": { "name": "Microsoft.*" }, "supplier": "unknown", "scope": "runtime" } ],
              "relationships": [ { "from": "subject", "type": "depends-on", "scope": "build", "to": "pandoc" } ]
            }
            """;

        // Assert: the valid document passes, and the same document is read by the reader
        Assert.Empty(schema.Validate(valid));
        Assert.Single(ReadDecoration(valid).Components);

        // Assert: the negative controls fail
        Assert.NotEmpty(schema.Validate(valid.Replace("\"version\": \"1.10\"", "\"color\": \"red\"")));
        Assert.NotEmpty(schema.Validate(valid.Replace("sbommark-decoration/1", "sbommark-decoration/2")));
        Assert.NotEmpty(schema.Validate(valid.Replace("\"dependencies-complete\": false", "\"dependencies-complete\": \"no\"")));
    }

    /// <summary>
    ///     Reads decoration text through the decoration reader.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The data.</returns>
    private static SbomMark.Decoration.DecorationData ReadDecoration(string text) =>
        SbomMark.Decoration.DecorationFileReader.Read(text, "schema.json", null);

    /// <summary>
    ///     Proves that only the Decoration subsystem references YamlDotNet (an architecture rule of the YamlDotNet
    ///     design).
    /// </summary>
    [Fact]
    public void DecorationSubsystem_YamlDotNet_ReferencedOnlyByDecoration()
    {
        // Arrange: the source folder of the core library, found above the test output
        var folder = AppContext.BaseDirectory;
        while (folder != null && !File.Exists(Path.Combine(folder, "src", "DemaConsulting.SbomMark", "DemaConsulting.SbomMark.csproj")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        Assert.NotNull(folder);
        var source = Path.Combine(folder, "src", "DemaConsulting.SbomMark");

        // Act: find the files that mention the library
        var users = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
            .Where(f => File.ReadAllText(f).Contains("YamlDotNet"))
            .Select(f => f.Substring(source.Length + 1).Replace('\\', '/'))
            .ToList();

        // Assert: only the decoration reader does
        Assert.All(users, u => Assert.StartsWith("Decoration/", u));
        Assert.NotEmpty(users);
    }
}
