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
using System.Text.Json;
using DemaConsulting.SbomMark.Conformance;
using DemaConsulting.SbomMark.Formats;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Subsystem tests of the Formats subsystem: detection, the two readers, the two writers and the byte
///     normalization working together on models and documents.
/// </summary>
public class FormatsSubsystemTests
{
    /// <summary>
    ///     The identifiers of the packages of the large SPDX sample.
    /// </summary>
    private static readonly string[] SamplePackageIds = ["App", "Tool", "Lib", "Test", "Inner"];

    /// <summary>
    ///     Proves that the core library does not use or depend on NJsonSchema and the libraries it brings (an
    ///     architecture rule of the NJsonSchema design, decision D81: the schema validation is a unit of the tool), so
    ///     the core package and the MSBuild extension that depends on it stay free of that dependency tree. The test
    ///     project itself references NJsonSchema (the official schemas are applied to what the writers write), so the
    ///     assemblies are loadable and the check is on the compiled code and the references of the library.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_NJsonSchema_NotReferencedByTheCoreLibrary()
    {
        // Arrange: the library assembly and the assemblies of the NJsonSchema dependency tree
        var library = typeof(SbomDocument).Assembly;
        string[] assemblies = ["NJsonSchema", "NJsonSchema.Annotations", "Newtonsoft.Json", "Namotion.Reflection"];

        // Act: the referenced assemblies and the types that use one of the assemblies
        var referenced = library.GetReferencedAssemblies().Select(name => name.Name).ToList();
        var users = library.GetTypes()
            .Where(type => assemblies.Any(assembly => AssemblyUsage.Uses(type, assembly)))
            .Select(type => type.FullName)
            .ToList();

        // Assert: none of them is referenced or used
        Assert.DoesNotContain(referenced, name => assemblies.Contains(name, StringComparer.Ordinal));
        Assert.Empty(users);
    }

    /// <summary>
    ///     Proves that files are nested under their container in CycloneDX.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteCycloneDx_FullPackage_NestsFilesUnderContainer()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.CycloneDx).Root;

        // Assert: the bundled component's file is nested in it, the subject's files in the metadata component
        var bundled = CdxComponent(root, "pkg:nuget/bundled.tool@2.0.0");
        Assert.Equal(["tools/bundled/bundled-tool.exe"], Array(bundled, "components").Select(c => Text(c, "name")));
        Assert.Equal(3, Array(root.GetProperty("metadata").GetProperty("component"), "components").Count());
    }

    /// <summary>
    ///     Proves that a bundled component stays at top level with its container's dependency and assembly composition.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteCycloneDx_BundledComponent_TopLevelWithAssembly()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.CycloneDx).Root;

        // Assert: top level, dependency and assembly
        Assert.Contains(Array(root, "components"), c => Text(c, "bom-ref") == "pkg:nuget/bundled.tool@2.0.0");
        Assert.Contains(
            Array(Array(root, "dependencies").Single(d => Text(d, "ref") == "pkg:nuget/demaconsulting.sample@1.2.3"), "dependsOn"),
            d => d.GetString() == "pkg:nuget/bundled.tool@2.0.0");
        Assert.Contains(Array(root, "compositions"), c => Array(c, "assemblies").Any(a => a.GetString() == "pkg:nuget/demaconsulting.sample@1.2.3"));
    }

    /// <summary>
    ///     Proves that licenses carry acknowledgments, and that the concluded license is kept under the
    ///     one-expression rule.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteCycloneDx_Licenses_AcknowledgedWithConcludedPreferred()
    {
        // Act: write the model with two compound licenses
        var (root, diagnostics) = Write(CorpusModels.EveryDropKind(), FormatFamily.CycloneDx);
        var subject = root.GetProperty("metadata").GetProperty("component");

        // Assert: one expression, the concluded one, with SBM2003
        var license = Array(subject, "licenses").Single();
        Assert.Equal("MIT AND Apache-2.0", Text(license, "expression"));
        Assert.Equal("concluded", Text(license, "acknowledgement"));
        Assert.Contains(diagnostics, d => d.Code == "SBM2003");
    }

    /// <summary>
    ///     Proves that completeness is written as compositions.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteCycloneDx_Completeness_Compositions()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.CycloneDx).Root;

        // Assert: complete, incomplete and unknown groups
        var aggregates = Array(root, "compositions").Select(c => Text(c, "aggregate")).Distinct().ToList();
        Assert.Equal(["complete", "incomplete", "unknown"], aggregates);
    }

    /// <summary>
    ///     Proves that the BSI properties use the literals of the BSI CycloneDX property taxonomy.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteCycloneDx_BsiProperties_TaxonomyLiterals()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.CycloneDx).Root;

        // Assert: every BSI value is one of the taxonomy literals
        var values = AllCdxComponents(root).SelectMany(c => Array(c, "properties"))
            .Where(p => Text(p, "name")!.StartsWith("bsi:", StringComparison.Ordinal))
            .GroupBy(p => Text(p, "name")!)
            .ToDictionary(g => g.Key, g => g.Select(p => Text(p, "value")).Distinct().ToList());
        Assert.All(values["bsi:component:executable"], v => Assert.True(v is "executable" or "non-executable"));
        Assert.All(values["bsi:component:archive"], v => Assert.True(v is "archive" or "no archive"));
        Assert.All(values["bsi:component:structured"], v => Assert.True(v is "structured" or "unstructured"));
        Assert.Contains("bsi:component:filename", values.Keys);
        Assert.Contains("bsi:component:effectiveLicense", values.Keys);
    }

    /// <summary>
    ///     Proves that SPDX describes the subject with DESCRIBES and not with documentDescribes.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_Describes_NoDocumentDescribes()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.Spdx).Root;

        // Assert: DESCRIBES only
        Assert.Single(SpdxRelationships(root, "SPDXRef-DOCUMENT", "DESCRIBES", null));
        Assert.False(root.TryGetProperty("documentDescribes", out _));
    }

    /// <summary>
    ///     Proves that the scopes map to SPDX relationship types and read back to the same scopes.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_Scopes_MapToRelationshipTypes()
    {
        // Act: write the full package and read it back
        var (root, _) = Write(CorpusModels.FullPackage(), FormatFamily.Spdx);
        var model = Read(root);

        // Assert: the types and the scopes after the round trip
        Assert.NotEmpty(SpdxRelationships(root, null, "DEV_DEPENDENCY_OF", null));
        Assert.NotEmpty(SpdxRelationships(root, null, "BUILD_TOOL_OF", null));
        Assert.Equal(
            [DependencyScope.Runtime, DependencyScope.Development, DependencyScope.Build],
            model.Relationships.Where(r => r.From == model.Subject!.Key && r.Kind == RelationshipKind.DependsOn)
                .Select(r => r.Scope!.Value).Distinct().OrderBy(s => s));
    }

    /// <summary>
    ///     Proves that known-empty dependencies are written as NONE and incomplete ones as NOASSERTION.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_Completeness_NoneAndNoAssertion()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.Spdx).Root;

        // Assert: both statements are present
        Assert.NotEmpty(SpdxRelationships(root, null, "DEPENDS_ON", "NONE"));
        Assert.NotEmpty(SpdxRelationships(root, null, "DEPENDS_ON", "NOASSERTION"));
    }

    /// <summary>
    ///     Proves that the file name of the deployable form is the SPDX packageFileName.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_FileName_PackageFileName()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.Spdx).Root;

        // Assert: the package file name
        Assert.Equal("yamldotnet.16.3.0.nupkg", Text(SpdxPackage(root, "YamlDotNet"), "packageFileName"));
    }

    /// <summary>
    ///     Proves that the extracted text of a license reference is the actual license text.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_LicenseRef_ExtractedTextIsActualText()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.Spdx).Root;

        // Assert: the text of the model's extracted license
        Assert.Equal(
            "Permission is granted to redistribute Bundled.Tool unchanged.",
            Text(Array(root, "hasExtractedLicensingInfos").Single(), "extractedText"));
    }

    /// <summary>
    ///     Proves that the text of a listed license identifier belongs to the component that has it and survives both
    ///     formats, in both directions and written again: components with the same identifier and different texts keep
    ///     their own, components with an identical text still share it, and a component without a text does not get one
    ///     (decisions D77 and D84).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_RoundTrip_ListedLicenseText_EachComponentKeepsItsOwnInBothFormats()
    {
        // Arrange: the full package with four components under the identifier of its subject: two texts, one of them shared
        var model = CorpusModels.FullPackage();
        var id = model.Subject!.DeclaredLicense.ToString();
        var texts = new Dictionary<string, string?>
        {
            ["First.Library"] = "Text of the first author.",
            ["Second.Library"] = "Text of the second author.",
            ["Third.Library"] = "Text of the first author.",
            ["Fourth.Library"] = null,
        };
        foreach (var (name, text) in texts)
        {
            var component = CorpusModels.AddPackage(model, name, "1.0.0", name + " Supplier");
            component.DeclaredLicense = LicenseValue.Parse(id);
            if (text != null)
            {
                model.SetLicenseText(component, id, text);
            }
        }

        // Act: CycloneDX to SPDX to CycloneDX, and SPDX to CycloneDX to SPDX, each time saved and loaded again
        static SbomDocument Again(SbomDocument document, SbomFormat format) => Load(Save(document, format).Bytes);
        var cyclone = Again(Document(model), SbomFormat.CycloneDx);
        var spdx = Again(Document(model), SbomFormat.Spdx);
        var viaSpdx = Again(Again(cyclone, SbomFormat.Spdx), SbomFormat.CycloneDx);
        var viaCyclone = Again(Again(spdx, SbomFormat.CycloneDx), SbomFormat.Spdx);

        // Assert: every loaded document gives each component its own text or none
        foreach (var loaded in new[] { cyclone, spdx, viaSpdx, viaCyclone })
        {
            foreach (var (name, text) in texts)
            {
                var component = loaded.Model.Components.Values.Single(c => c.Name == name);
                Assert.Equal(text, loaded.Model.GetLicenseText(component, id));
            }

            Assert.Null(loaded.Model.GetLicenseText(loaded.Model.Subject!, id));
            Assert.Equal(2, loaded.Model.ExtractedLicenses.Keys.Count(k => k.StartsWith("LicenseRef-sbommark-text-", StringComparison.Ordinal)));
        }

        // Assert: the SPDX text has one entry per distinct text, named by the identifier and the hash
        var spdxText = System.Text.Encoding.UTF8.GetString(Save(viaCyclone, SbomFormat.Spdx).Bytes);
        Assert.Contains(SbomModel.LicenseTextEntryId(id, "Text of the first author."), spdxText, StringComparison.Ordinal);
        Assert.Contains(SbomModel.LicenseTextEntryId(id, "Text of the second author."), spdxText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the reading of a document of SbomMark 0.4.0, whose SPDX text of a listed license is one entry for the
    ///     whole identifier without a link to a component: no component is given the text, a save as SPDX writes the
    ///     entry again as it was, and a save as CycloneDX attaches it to no license and reports it as SBM2006 instead of
    ///     losing it silently.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_RoundTrip_OldShapeListedLicenseText_AttributedToNoComponentAndReported()
    {
        // Arrange: a model that holds a text under the bare identifier, saved as SPDX as SbomMark 0.4.0 did
        var model = CorpusModels.FullPackage();
        var id = model.Subject!.DeclaredLicense.ToString();
        model.ExtractedLicenses[id] = new ExtractedLicense { Id = id, Text = "Copyright (c) Somebody, a text for the identifier." };
        var loaded = Load(Save(Document(model), SbomFormat.Spdx).Bytes);

        // Act
        var spdxAgain = System.Text.Encoding.UTF8.GetString(Save(loaded, SbomFormat.Spdx).Bytes);
        var (cycloneBytes, diagnostics) = Save(loaded, SbomFormat.CycloneDx);

        // Assert: the text is under the identifier in the model and belongs to no component
        Assert.Equal("Copyright (c) Somebody, a text for the identifier.", loaded.Model.ExtractedLicenses[id].Text);
        Assert.All(loaded.Model.Components.Values, c => Assert.Null(loaded.Model.GetLicenseText(c, id)));

        // Assert: SPDX has the entry of the old name again, and CycloneDX has the text nowhere but reports it
        Assert.Contains("LicenseRef-sbommark-text-" + id + "\"", spdxAgain, StringComparison.Ordinal);
        Assert.DoesNotContain("Copyright (c) Somebody", System.Text.Encoding.UTF8.GetString(cycloneBytes), StringComparison.Ordinal);
        Assert.Contains(diagnostics, d => d.Code == "SBM2006" && d.Message.Contains("license texts without a component", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that packages without files are not analyzed and have no verification code.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_PackageWithoutFiles_NoVerificationCode()
    {
        // Act: write the full package
        var root = Write(CorpusModels.FullPackage(), FormatFamily.Spdx).Root;

        // Assert: every package without files
        foreach (var package in Array(root, "packages").Where(p => !Array(p, "hasFiles").Any()))
        {
            Assert.False(package.GetProperty("filesAnalyzed").GetBoolean());
            Assert.False(package.TryGetProperty("packageVerificationCode", out _));
        }
    }

    /// <summary>
    ///     Proves that every written file has a SHA-1 checksum.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_EveryFile_HasSha1()
    {
        foreach (var (name, build) in CorpusModels.Cases)
        {
            // Act: write the corpus model
            var root = Write(build(), FormatFamily.Spdx).Root;

            // Assert: every file has SHA-1
            Assert.All(Array(root, "files"), f => Assert.Contains(Array(f, "checksums"), c => Text(c, "algorithm") == "SHA1"));
            Assert.NotNull(name);
        }
    }

    /// <summary>
    ///     Proves that suppliers are prefixed actors and timestamps whole seconds, the formats the validator accepts.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_SupplierAndTimestamp_ValidatorFormats()
    {
        // Arrange: a person supplier and a timestamp with a fraction
        var model = CorpusModels.FullPackage();
        model.Subject!.Supplier = new Party { Kind = PartyKind.Person, Name = "Jane Doe", Email = "jane@example.com" };
        model.Timestamp = CorpusModels.Timestamp.AddTicks(1234567);

        // Act: write the model
        var root = Write(model, FormatFamily.Spdx).Root;

        // Assert: the actor and the timestamp formats
        Assert.Equal("Person: Jane Doe (jane@example.com)", Text(SpdxPackage(root, "DemaConsulting.Sample"), "supplier"));
        Assert.Equal("2026-12-01T12:00:00Z", Text(root.GetProperty("creationInfo"), "created"));
    }

    /// <summary>
    ///     Proves that a dependency on a component with the containedBy hint of an assembly reads as contains.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ReadCycloneDx_AssemblyComposition_MappedToContains()
    {
        // Act: write the full package as CycloneDX and read it back
        var model = Read(Write(CorpusModels.FullPackage(), FormatFamily.CycloneDx).Root);

        // Assert: the bundled component is contained by the subject
        Assert.Contains(
            new Relationship("pkg:nuget/demaconsulting.sample@1.2.3", RelationshipKind.Contains, null, "pkg:nuget/bundled.tool@2.0.0"),
            model.Relationships);
    }

    /// <summary>
    ///     Proves that the legacy tools and the deprecated manufacture of CycloneDX 1.4 are read.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ReadCycloneDx_LegacyToolsAndManufacture_Mapped()
    {
        // Act: detect and read the CycloneDX 1.4 fixture
        var model = Read(File.ReadAllBytes(Fixture("Foreign", "hand-made-14.cdx.json")));

        // Assert: the tool and the manufacturer
        Assert.Equal("legacy-generator", Assert.Single(model.Creation.Tools).Name);
        Assert.Equal("Legacy Manufacturing Inc.", model.Subject!.Manufacturer!.Name);
        Assert.Equal(new FormatId(FormatFamily.CycloneDx, "1.4"), model.SourceFormat);
    }

    /// <summary>
    ///     Proves that DEPENDS_ON NONE reads as a known-empty dependency set.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ReadSpdx_DependsOnNone_KnownEmpty()
    {
        // Act: detect and read the annotated SPDX fixture
        var model = Read(File.ReadAllBytes(Fixture("Foreign", "spdx-annotated-23.spdx.json")));

        // Assert: complete without dependencies
        var runtime = model.Components["SPDXRef-Package-runtime"];
        Assert.Equal(Completeness.Complete, runtime.DependencyCompleteness);
        Assert.DoesNotContain(model.Relationships, r => r.From == runtime.Key && r.Kind == RelationshipKind.DependsOn);
    }

    /// <summary>
    ///     Proves that BUILD_TOOL_OF reads as the build scope.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ReadSpdx_BuildToolOf_BuildScope()
    {
        // Act: detect and read the annotated SPDX fixture
        var model = Read(File.ReadAllBytes(Fixture("Foreign", "spdx-annotated-23.spdx.json")));

        // Assert: the build dependency
        Assert.Contains(
            new Relationship("SPDXRef-Package-app", RelationshipKind.DependsOn, DependencyScope.Build, "SPDXRef-Package-build-tool"),
            model.Relationships);
    }

    /// <summary>
    ///     Proves that the output of both writers is UTF-8 without a byte order mark with LF line endings and one
    ///     final newline, whatever the operating system.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_Write_OnAnyOs_LfOnlyNoBom()
    {
        // Act: write the full package in each format
        foreach (var bytes in new[] { FormatFamily.CycloneDx, FormatFamily.Spdx }
                     .Select(family => WriteBytes(CorpusModels.FullPackage(), family).Bytes))
        {

            // Assert: no carriage return, no byte order mark, one final newline
            Assert.DoesNotContain((byte)'\r', bytes);
            Assert.Equal((byte)'{', bytes[0]);
            Assert.Equal((byte)'\n', bytes[bytes.Length - 1]);
            Assert.NotEqual((byte)'\n', bytes[bytes.Length - 2]);
        }
    }

    /// <summary>
    ///     Proves that data components, a derived-from relationship and relationship comments survive CycloneDX to SPDX
    ///     to CycloneDX through the public save and load, and that SPDX reports only the information SBM2019 for them
    ///     (decisions D59 and D60).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_RoundTrip_DataDerivedFromAndComments_SurviveBothFormats()
    {
        // Arrange: a subject that contains embedded data, which was derived from an upstream data component
        var model = CorpusModels.Minimal("1.0.0");
        var lexicon = CorpusModels.AddPackage(model, "Contoso.Lexicon.Data", "1.0.0", "Contoso");
        var wordlist = CorpusModels.AddPackage(model, "Contoso.Wordlist", "2024", "Contoso Research");
        lexicon.Kind = ComponentKind.Data;
        wordlist.Kind = ComponentKind.Data;
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, lexicon.Key, "Embedded resource"));
        model.Relationships.Add(new Relationship(lexicon.Key, RelationshipKind.DerivedFrom, null, wordlist.Key, "Adapted"));

        // Act: save as CycloneDX, load, save as SPDX, load, save as CycloneDX, load
        var firstCycloneDx = Save(Document(model), SbomFormat.CycloneDx);
        var spdx = Save(Load(firstCycloneDx.Bytes), SbomFormat.Spdx);
        var secondCycloneDx = Save(Load(spdx.Bytes), SbomFormat.CycloneDx);

        // Assert: no warning anywhere, only the SPDX information, and the same facts in every stage by name
        Assert.DoesNotContain(firstCycloneDx.Diagnostics.Concat(spdx.Diagnostics).Concat(secondCycloneDx.Diagnostics), d => d.Severity >= SbomSeverity.Warning);
        Assert.Equal("SBM2019", Assert.Single(spdx.Diagnostics).Code);
        string[] expected =
        [
            "Contoso.Lexicon.Data|DerivedFrom|Contoso.Wordlist|Adapted",
            "Demo.Minimal|Contains|Contoso.Lexicon.Data|Embedded resource",
        ];
        foreach (var loaded in new[] { firstCycloneDx.Bytes, spdx.Bytes, secondCycloneDx.Bytes }.Select(bytes => Load(bytes).Model))
        {
            var facts = loaded.Relationships
                .Where(r => r.Kind != RelationshipKind.DependsOn)
                .Select(r => string.Join('|', loaded.Components[r.From].Name, r.Kind, loaded.Components[r.To].Name, r.Comment))
                .Order(StringComparer.Ordinal);
            Assert.Equal(expected, facts);
            Assert.All(loaded.Components.Values.Where(c => c.Name.StartsWith("Contoso.", StringComparison.Ordinal)), c => Assert.Equal(ComponentKind.Data, c.Kind));
        }
    }

    /// <summary>
    ///     Proves that each kind of dropped data gives exactly one warning with its count, in both formats.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_Save_EveryDropKind_OneWarningPerKindWithCount()
    {
        // Act: write the every-drop model in both formats
        var cdx = Write(CorpusModels.EveryDropKind(), FormatFamily.CycloneDx).Diagnostics;
        var spdx = Write(CorpusModels.EveryDropKind(), FormatFamily.Spdx).Diagnostics;

        // Assert: the codes of each writer, once per kind, each with a count
        Assert.Equal(
            ["SBM2001", "SBM2003", "SBM2004", "SBM2005", "SBM2006", "SBM2007", "SBM2008", "SBM2009", "SBM2013", "SBM2014", "SBM2015"],
            Codes(cdx).Distinct());
        Assert.Equal(["SBM2001", "SBM2006", "SBM2009", "SBM2010", "SBM2011", "SBM2012", "SBM2018"], Codes(spdx).Distinct());
        Assert.All(cdx.Concat(spdx), d => Assert.Contains("occurrence(s)", d.Message, StringComparison.Ordinal));
        Assert.Equal(cdx.Count, cdx.Select(d => d.Message).Distinct().Count());
    }

    /// <summary>
    ///     Proves that a repeated bom-ref in an input document is reported as SBM1102.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ReadCycloneDx_DuplicateBomRef_WarnsSbm1102()
    {
        // Arrange: a CycloneDX document with a repeated bom-ref
        var bytes = Encoding.UTF8.GetBytes(
            "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"components\":[" +
            "{\"type\":\"library\",\"bom-ref\":\"x\",\"name\":\"A\"},{\"type\":\"library\",\"bom-ref\":\"x\",\"name\":\"B\"}]}");

        // Act: detect and read it
        var diagnostics = new DiagnosticList();
        var model = CycloneDxReader.Read(FormatDetector.Detect(bytes), diagnostics);

        // Assert: both components with unique keys and the warning
        Assert.Equal(2, model.Components.Count);
        Assert.Contains(diagnostics.ToList(), d => d.Code == "SBM1102");
    }

    /// <summary>
    ///     Proves that the writers emit unique references: SPDXIDs of colliding names are unique, and the bom-refs and
    ///     SPDXIDs of a document have no duplicate.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_WriteSpdx_CollidingIds_MadeUnique()
    {
        // Arrange: two components whose names and versions sanitize to the same text
        var model = CorpusModels.Minimal("1.0.0");
        model.Components["k1"] = new SbomMark.Model.Component { Key = "k1", Name = "A B", Version = "1" };
        model.Components["k2"] = new SbomMark.Model.Component { Key = "k2", Name = "A-B", Version = "1" };

        // Act: write both formats
        var spdx = Write(model, FormatFamily.Spdx).Root;
        var cdx = Write(model, FormatFamily.CycloneDx).Root;

        // Assert: unique SPDXIDs and bom-refs
        var ids = Array(spdx, "packages").Select(p => Text(p, "SPDXID")).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        var refs = AllCdxComponents(cdx).Select(c => Text(c, "bom-ref")).ToList();
        Assert.Equal(refs.Count, refs.Distinct().Count());
    }

    /// <summary>
    ///     Proves that every readable version is dispatched through the format registry: each foreign fixture is
    ///     detected, read by the registry's reader of its version, written by the registry's writer of its family, and
    ///     the output is detected as the writer's version and read back with the same components.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_Registry_EveryReadableVersion_RoundTripsThroughWriter()
    {
        foreach (var fixture in IntegrationTests.ForeignFixtures)
        {
            // Arrange: detect the fixture and find its reader
            var detected = FormatDetector.Detect(File.ReadAllBytes(Fixture("Foreign", fixture)));
            var reader = FormatRegistry.FindReader(detected.Format);
            Assert.NotNull(reader);

            // Act: read, write with the writer of the same family, detect and read the output again
            var model = reader.Read(detected, new DiagnosticList());
            ModelOrdering.Canonicalize(model);
            var writer = FormatRegistry.GetWriter(detected.Format.Family == FormatFamily.CycloneDx ? SbomFormat.CycloneDx : SbomFormat.Spdx);
            var json = writer.Write(model, SbomIdentity.ForLoaded(model, writer.Output, RevisionDigest.Compute(model)), new DiagnosticList());
            var redetected = FormatDetector.Detect(JsonOutput.Normalize(json));
            var reloaded = FormatRegistry.FindReader(redetected.Format)!.Read(redetected, new DiagnosticList());

            // Assert: the written version is the writer's, and the components come back
            Assert.Equal(writer.Output, redetected.Format);
            Assert.Equal(model.Components.Count, reloaded.Components.Count);
        }
    }

    /// <summary>
    ///     Creates a model whose package has a reviewed license conclusion with its reason (decision D54).
    /// </summary>
    /// <returns>The model.</returns>
    private static SbomModel ReviewedModel()
    {
        var model = CorpusModels.FullPackage();
        var package = CorpusModels.AddPackage(model, "Example.Library", "2.1.0", "Example Supplier");
        CorpusModels.Depend(model, model.Subject!.Key, package.Key, DependencyScope.Runtime);
        package.DeclaredLicense = LicenseValue.Parse("Apache-2.0");
        package.ConcludedLicense = LicenseValue.Parse("MIT");
        package.ConcludedProvenance = LicenseProvenance.Reviewed;
        package.Properties["sbommark:licenseReason"] = "Reviewed the license file; it is the MIT license.";
        return model;
    }

    /// <summary>
    ///     Creates a model whose package has a reviewed AND conclusion that differs from its declared license
    ///     (decision D56).
    /// </summary>
    /// <param name="declared">The declared license expression.</param>
    /// <param name="concluded">The concluded license expression.</param>
    /// <returns>The model.</returns>
    private static SbomModel AndConclusionModel(string declared = "Apache-2.0", string concluded = "Apache-2.0 AND BSD-3-Clause")
    {
        var model = CorpusModels.FullPackage();
        var package = CorpusModels.AddPackage(model, "Example.Library", "2.1.0", "Example Supplier");
        CorpusModels.Depend(model, model.Subject!.Key, package.Key, DependencyScope.Runtime);
        package.DeclaredLicense = LicenseValue.Parse(declared);
        package.ConcludedLicense = LicenseValue.Parse(concluded);
        package.ConcludedProvenance = LicenseProvenance.Reviewed;
        package.Properties["sbommark:licenseReason"] = "Reviewed the license files; both apply.";
        return model;
    }

    /// <summary>
    ///     Proves that an AND conclusion written as license objects is read back as the AND of the concluded objects and
    ///     the declared license, with the provenance and reason, and is written again without a change (decision D56).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_CycloneDxRoundTrip_AndConclusion_ReconstructsConcludedAndDeclared()
    {
        // Arrange / Act: write, read back and write again
        var (root, diagnostics) = Write(AndConclusionModel(), FormatFamily.CycloneDx);
        var reloaded = Read(root);
        var (again, _) = FormatsTestSupport.WriteCycloneDx(reloaded);

        // Assert: the license objects and no SBM2003
        Assert.DoesNotContain(diagnostics, d => d.Code == "SBM2003");
        Assert.Equal(3, Array(CdxComponent(root, "pkg:nuget/example.library@2.1.0"), "licenses").Count());

        // Assert: both expressions and the provenance come back exactly
        var component = reloaded.Components["pkg:nuget/example.library@2.1.0"];
        Assert.Equal(("Apache-2.0", "Apache-2.0 AND BSD-3-Clause", LicenseProvenance.Reviewed), (component.DeclaredLicense.ToString(), component.ConcludedLicense.ToString(), component.ConcludedProvenance!.Value));
        Assert.Equal("Reviewed the license files; both apply.", component.Properties["sbommark:licenseReason"]);

        // Assert: written again unchanged
        Assert.Equal(
            CdxComponent(root, "pkg:nuget/example.library@2.1.0").GetRawText().ReplaceLineEndings("\n"),
            CdxComponent(again, "pkg:nuget/example.library@2.1.0").GetRawText().ReplaceLineEndings("\n"));
    }

    /// <summary>
    ///     Proves that a declared conjunction and a concluded conjunction with a license reference are each read back as
    ///     the AND of their objects, with the text of the reference (decision D56).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_CycloneDxRoundTrip_AndDeclaredAndConcluded_ReconstructsBothWithLicenseRefText()
    {
        // Arrange: both sides are conjunctions
        var model = AndConclusionModel("MIT AND Apache-2.0", "MIT AND Apache-2.0 AND LicenseRef-Contoso");
        model.ExtractedLicenses["LicenseRef-Contoso"] = new ExtractedLicense { Id = "LicenseRef-Contoso", Text = "Contoso terms." };

        // Act: write and read back
        var reloaded = Read(Write(model, FormatFamily.CycloneDx).Root);

        // Assert: both expressions and the text
        var component = reloaded.Components["pkg:nuget/example.library@2.1.0"];
        Assert.Equal(("MIT AND Apache-2.0", "MIT AND Apache-2.0 AND LicenseRef-Contoso"), (component.DeclaredLicense.ToString(), component.ConcludedLicense.ToString()));
        Assert.Equal("Contoso terms.", reloaded.ExtractedLicenses["LicenseRef-Contoso"].Text);
    }

    /// <summary>
    ///     Proves that the BSI profile finds the original license of a component with an AND conclusion after the
    ///     document is written and read back: no SBM7214 (decision D56).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_CycloneDxRoundTrip_AndConclusion_BsiOriginalLicensePresent()
    {
        // Arrange / Act: write, read back and evaluate the BSI profile on the loaded document
        var reloaded = Read(Write(AndConclusionModel(), FormatFamily.CycloneDx).Root);
        var findings = RuleEngine.EvaluateForGeneration(reloaded, ["bsi-tr-03183-2"]);

        // Assert: the component has its declared license, so SBM7214 does not name it
        Assert.DoesNotContain(findings, d => d.Code == "SBM7214" && d.Message.Contains("Example.Library", StringComparison.Ordinal));
        Assert.Equal("Apache-2.0", reloaded.Components["pkg:nuget/example.library@2.1.0"].DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that a reviewed conclusion is written to CycloneDX, read back with the provenance and the reason, and
    ///     written again without a change (a round trip keeps it).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_CycloneDxRoundTrip_ReviewedConclusion_KeepsReviewProvenanceAndReason()
    {
        // Arrange / Act: write, read back and write again
        var (root, _) = Write(ReviewedModel(), FormatFamily.CycloneDx);
        var reloaded = Read(root);
        var (again, _) = FormatsTestSupport.WriteCycloneDx(reloaded);

        // Assert: acknowledged as concluded with the review provenance, and the reason property
        var written = CdxComponent(root, "pkg:nuget/example.library@2.1.0");
        Assert.Contains(Array(written, "licenses").Select(l => l.GetProperty("license")), l => Text(l, "acknowledgement") == "concluded");
        Assert.Contains(
            "review",
            Array(written, "licenses").SelectMany(l => Properties(l.GetProperty("license"), "sbommark:licenseProvenance")));
        Assert.Equal(["Reviewed the license file; it is the MIT license."], Properties(written, "sbommark:licenseReason"));

        // Assert: read back
        var component = reloaded.Components["pkg:nuget/example.library@2.1.0"];
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (component.ConcludedLicense.ToString(), component.ConcludedProvenance!.Value));
        Assert.Equal("Reviewed the license file; it is the MIT license.", component.Properties["sbommark:licenseReason"]);

        // Assert: written again unchanged
        Assert.Equal(
            CdxComponent(root, "pkg:nuget/example.library@2.1.0").GetRawText().ReplaceLineEndings("\n"),
            CdxComponent(again, "pkg:nuget/example.library@2.1.0").GetRawText().ReplaceLineEndings("\n"));
    }

    /// <summary>
    ///     Proves that a reviewed conclusion is written to SPDX as the concluded license with the reviewed sentence, the
    ///     reason and the provenance line, read back with the provenance and the reason (the sentence is regenerated, not
    ///     kept as a comment), and written again without a change.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_SpdxRoundTrip_ReviewedConclusion_KeepsReviewProvenanceAndReason()
    {
        // Arrange / Act: write, read back and write again
        var (root, _) = Write(ReviewedModel(), FormatFamily.Spdx);
        var reloaded = Read(root);
        var (again, _) = FormatsTestSupport.WriteSpdx(reloaded);

        // Assert: the concluded license and its comments
        var written = SpdxPackage(root, "Example.Library");
        Assert.Equal("MIT", Text(written, "licenseConcluded"));
        Assert.Equal("Apache-2.0", Text(written, "licenseDeclared"));
        var comments = Text(written, "licenseComments")!;
        Assert.Contains("Concluded license reviewed by the SBOM creator: Reviewed the license file; it is the MIT license.", comments, StringComparison.Ordinal);
        Assert.Contains("sbommark:licenseProvenance=review", comments, StringComparison.Ordinal);
        Assert.Contains("sbommark:licenseReason=Reviewed the license file; it is the MIT license.", Text(written, "comment"), StringComparison.Ordinal);

        // Assert: read back
        var component = reloaded.Components.Values.Single(c => c.Name == "Example.Library");
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (component.ConcludedLicense.ToString(), component.ConcludedProvenance!.Value));
        Assert.Equal("Reviewed the license file; it is the MIT license.", component.Properties["sbommark:licenseReason"]);

        // Assert: written again unchanged
        Assert.Equal(written.GetRawText().ReplaceLineEndings("\n"), SpdxPackage(again, "Example.Library").GetRawText().ReplaceLineEndings("\n"));
    }

    /// <summary>
    ///     Proves that a multi-line reason in a loaded CycloneDX document (line breaks, tabs, control characters and
    ///     Unicode line separators) is one line in the model, so that the SPDX license comments and package comment and
    ///     the CycloneDX property written from it read back as the same single-line reason (decision D54).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_CycloneDxToSpdx_MultiLineReason_ReadsBackNormalizedInBothFormats()
    {
        // Arrange: a CycloneDX document whose reason property holds line breaks and control characters
        const string expected = "Reviewed the license file; it is the MIT license.";
        var (bytes, _) = WriteBytes(ReviewedModel(), FormatFamily.CycloneDx);
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Contains(expected, text, StringComparison.Ordinal);
        var multiLine = Encoding.UTF8.GetBytes(text.Replace(
            expected,
            "  Reviewed the license file;\\r\\n\\r\\n it is\\tthe\\u0007MIT\\u2028license.\\n ",
            StringComparison.Ordinal));

        // Act: read it, then write both formats from the model and read each back
        var loaded = Read(multiLine);
        var (spdx, _) = FormatsTestSupport.WriteSpdx(loaded);
        var (cdx, _) = FormatsTestSupport.WriteCycloneDx(loaded);
        var fromSpdx = Read(spdx).Components.Values.Single(c => c.Name == "Example.Library");
        var fromCdx = Read(cdx).Components.Values.Single(c => c.Name == "Example.Library");

        // Assert: one line in the model, in the SPDX comments and in both reads
        Assert.Equal(expected, loaded.Components["pkg:nuget/example.library@2.1.0"].Properties["sbommark:licenseReason"]);
        var package = SpdxPackage(spdx, "Example.Library");
        var comments = Text(package, "licenseComments")!.Split('\n');
        Assert.Equal(["Concluded license reviewed by the SBOM creator: " + expected, "sbommark:licenseProvenance=review"], comments);
        Assert.Contains("sbommark:licenseReason=" + expected, Text(package, "comment"), StringComparison.Ordinal);
        Assert.Equal(expected, fromSpdx.Properties["sbommark:licenseReason"]);
        Assert.Equal(expected, fromCdx.Properties["sbommark:licenseReason"]);
    }

    /// <summary>
    ///     Proves that a reason in a loaded SPDX document that holds a Unicode line separator and a control character
    ///     is one line in the model (decision D54).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_SpdxRead_ReasonWithSeparatorsAndControlCharacters_NormalizedToOneLine()
    {
        // Arrange: an SPDX document whose package comment line holds the reason with line separators
        var (bytes, _) = WriteBytes(ReviewedModel(), FormatFamily.Spdx);
        var text = Encoding.UTF8.GetString(bytes);
        const string marker = "sbommark:licenseReason=Reviewed the license file; it is the MIT license.";
        Assert.Contains(marker, text, StringComparison.Ordinal);
        var edited = Encoding.UTF8.GetBytes(text.Replace(
            marker,
            "sbommark:licenseReason=Reviewed the\\u2028license\\u0007file; it is the MIT license. ",
            StringComparison.Ordinal));

        // Act
        var component = Read(edited).Components.Values.Single(c => c.Name == "Example.Library");

        // Assert
        Assert.Equal("Reviewed the license file; it is the MIT license.", component.Properties["sbommark:licenseReason"]);
    }

    /// <summary>
    ///     Writes a model through the subsystem: canonical order, generated identity, writer and normalization.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="family">The family.</param>
    /// <returns>The bytes and the diagnostics.</returns>
    private static (byte[] Bytes, IReadOnlyList<SbomDiagnostic> Diagnostics) WriteBytes(SbomModel model, FormatFamily family)
    {
        ModelOrdering.Canonicalize(model);
        var identity = SbomIdentity.ForGenerated(model);
        var diagnostics = new DiagnosticList();
        var json = family == FormatFamily.CycloneDx
            ? CycloneDxWriter.Write(model, identity, diagnostics)
            : SpdxWriter.Write(model, identity, diagnostics);
        return (JsonOutput.Normalize(json), diagnostics.ToList());
    }

    /// <summary>
    ///     Writes a model through the subsystem and parses the output.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="family">The family.</param>
    /// <returns>The parsed output and the diagnostics.</returns>
    private static (JsonElement Root, IReadOnlyList<SbomDiagnostic> Diagnostics) Write(SbomModel model, FormatFamily family)
    {
        var (bytes, diagnostics) = WriteBytes(model, family);
        return (JsonDocument.Parse(bytes).RootElement.Clone(), diagnostics);
    }

    /// <summary>
    ///     Detects and reads a document through the subsystem.
    /// </summary>
    /// <param name="bytes">The document bytes.</param>
    /// <returns>The canonical model.</returns>
    private static SbomModel Read(byte[] bytes)
    {
        var detected = FormatDetector.Detect(bytes);
        var diagnostics = new DiagnosticList();
        var model = detected.Format.Family == FormatFamily.CycloneDx
            ? CycloneDxReader.Read(detected, diagnostics)
            : SpdxReader.Read(detected, diagnostics);
        ModelOrdering.Canonicalize(model);
        return model;
    }

    /// <summary>
    ///     Reads a written document back through the subsystem.
    /// </summary>
    /// <param name="root">The parsed document.</param>
    /// <returns>The canonical model.</returns>
    private static SbomModel Read(JsonElement root) => Read(Encoding.UTF8.GetBytes(root.GetRawText()));

    /// <summary>
    ///     Proves that the relationship types that map onto one scope are written again as they were read, and that an
    ///     edited relationship falls back to the derived type.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_SpdxRoundTrip_BuildToolOf_Preserved()
    {
        // Arrange: relationships of several types that share the runtime and the build scope
        var json = FormatsTestSupport.SpdxDocument(
            string.Join(",", SamplePackageIds.Select(id => FormatsTestSupport.SpdxPackage(id))),
            string.Join(
                ",",
                FormatsTestSupport.SpdxRelationship("SPDXRef-DOCUMENT", "DESCRIBES", "App"),
                FormatsTestSupport.SpdxRelationship("Tool", "BUILD_TOOL_OF", "App"),
                FormatsTestSupport.SpdxRelationship("Lib", "BUILD_DEPENDENCY_OF", "App"),
                FormatsTestSupport.SpdxRelationship("Test", "TEST_DEPENDENCY_OF", "App"),
                FormatsTestSupport.SpdxRelationship("Inner", "CONTAINED_BY", "App")));
        var (model, _) = FormatsTestSupport.ReadSpdx(json);

        // Act: write it in the same family
        var (root, diagnostics) = FormatsTestSupport.WriteSpdx(model);

        // Assert: every source type is kept with its direction, and nothing is reported
        Assert.Single(SpdxRelationships(root, "SPDXRef-Tool", "BUILD_TOOL_OF", "SPDXRef-App"));
        Assert.Single(SpdxRelationships(root, "SPDXRef-Lib", "BUILD_DEPENDENCY_OF", "SPDXRef-App"));
        Assert.Single(SpdxRelationships(root, "SPDXRef-Test", "TEST_DEPENDENCY_OF", "SPDXRef-App"));
        Assert.Single(SpdxRelationships(root, "SPDXRef-Inner", "CONTAINED_BY", "SPDXRef-App"));
        Assert.DoesNotContain(diagnostics, d => d.Code == "SBM2001");

        // Act: change the scope of the build dependency and write again
        var index = model.Relationships.FindIndex(r => r.SourceType == "BUILD_DEPENDENCY_OF");
        model.Relationships[index] = model.Relationships[index] with { Scope = DependencyScope.Development };
        var (edited, _) = FormatsTestSupport.WriteSpdx(model);

        // Assert: the source type no longer describes the edge, so the derived type is written
        Assert.DoesNotContain(SpdxRelationships(edited, "SPDXRef-Lib", "BUILD_DEPENDENCY_OF", null), _ => true);
        Assert.Single(SpdxRelationships(edited, "SPDXRef-Lib", "DEV_DEPENDENCY_OF", "SPDXRef-App"));
    }

    /// <summary>
    ///     Proves that an SPDX 2.2 source is saved as SPDX 2.3 with a new namespace and an information diagnostic.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_SaveSpdx22_WritesSpdx23NewNamespace()
    {
        // Arrange: the SPDX 2.2 manifest
        var document = SbomDocument.Load(Fixture("Foreign", "microsoft-reqstream.spdx.json"));
        var sourceNamespace = Text(JsonElement.Parse(File.ReadAllText(Fixture("Foreign", "microsoft-reqstream.spdx.json"))), "documentNamespace");

        // Act: save it as SPDX
        var (bytes, diagnostics) = Save(document, SbomFormat.Spdx);
        var root = JsonElement.Parse(bytes);

        // Assert: SPDX 2.3 with a new namespace and SBM1103
        Assert.Equal("SPDX-2.3", Text(root, "spdxVersion"));
        Assert.NotEqual(sourceNamespace, Text(root, "documentNamespace"));
        Assert.Contains(diagnostics, d => d.Code == "SBM1103" && d.Severity == SbomSeverity.Info);
    }

    /// <summary>
    ///     Proves that a CycloneDX 1.7 source is saved as 1.6 with the information diagnostic and a warning that
    ///     counts the data that exists only in 1.7.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_SaveCycloneDx17_Writes16WithWarnings()
    {
        // Arrange: the 1.7 document, read through the registry
        var detected = FormatDetector.Detect(File.ReadAllBytes(Fixture("Foreign", "dotnet-cyclonedx-17.cdx.json")));
        Assert.Equal("1.7", detected.Format.Version);
        var document = SbomDocument.Load(Fixture("Foreign", "dotnet-cyclonedx-17.cdx.json"));

        // Act: save it as CycloneDX
        var (bytes, diagnostics) = Save(document, SbomFormat.CycloneDx);

        // Assert: version 1.6, SBM1106, and SBM2006 with the number of 1.7-only items
        Assert.Equal("1.6", Text(JsonElement.Parse(bytes), "specVersion"));
        Assert.Contains(diagnostics, d => d.Code == "SBM1106");
        var warning = Assert.Single(diagnostics, d => d.Code == "SBM2006");
        Assert.Contains("CycloneDX 1.7 only data (7 occurrence(s))", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a save in the other family restores nothing and reports every unmapped category, while a save in
    ///     the source family reports only the data that is kept nowhere.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_Save_OtherFamily_ReportsWhatSameFamilyRestores()
    {
        // Arrange: a CycloneDX document with a service
        var document = SbomDocument.Load(Fixture("Foreign", "hand-made-15.cdx.json"));

        // Act: save it in both families
        var sameFamily = Save(document, SbomFormat.CycloneDx).Diagnostics;
        var otherFamily = Save(document, SbomFormat.Spdx).Diagnostics;

        // Assert: the other family reports the services, the same family does not
        Assert.DoesNotContain(sameFamily, d => d.Code == "SBM2006");
        Assert.Contains(otherFamily, d => d.Code == "SBM2006" && d.Message.Contains("services"));
    }

    /// <summary>
    ///     Proves that a relationship that the model cannot hold is restored with its original type, and is dropped
    ///     with SBM2016 once the element it refers to is gone.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_SpdxRoundTrip_RestoredRelationshipOfRemovedElement_Sbm2016()
    {
        // Arrange: a GENERATED_FROM relationship between two packages
        var json = FormatsTestSupport.SpdxDocument(
            FormatsTestSupport.SpdxPackage("App") + "," + FormatsTestSupport.SpdxPackage("Source"),
            FormatsTestSupport.SpdxRelationship("SPDXRef-DOCUMENT", "DESCRIBES", "App") + "," +
            FormatsTestSupport.SpdxRelationship("App", "GENERATED_FROM", "Source"));
        var (model, _) = FormatsTestSupport.ReadSpdx(json);

        // Act: write it unchanged, then without the source package
        var (kept, keptDiagnostics) = FormatsTestSupport.WriteSpdx(model);
        model.Components.Remove("SPDXRef-Source");
        var (dropped, droppedDiagnostics) = FormatsTestSupport.WriteSpdx(model);

        // Assert: restored while both elements exist, dropped with a warning afterwards
        Assert.Single(SpdxRelationships(kept, "SPDXRef-App", "GENERATED_FROM", "SPDXRef-Source"));
        Assert.DoesNotContain(keptDiagnostics, d => d.Code == "SBM2016");
        Assert.DoesNotContain(SpdxRelationships(dropped, "SPDXRef-App", "GENERATED_FROM", null), _ => true);
        Assert.Contains(droppedDiagnostics, d => d.Code == "SBM2016" && d.Severity == SbomSeverity.Warning);
    }

    /// <summary>
    ///     Proves that a CycloneDX component marked <c>scope: excluded</c> that no dependency entry reaches is kept
    ///     as a build relationship from the subject, and is written again as <c>scope: excluded</c> with a dependency
    ///     entry in CycloneDX and as <c>BUILD_TOOL_OF</c> in SPDX, which has no scope on a component.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ReadCycloneDx_ExcludedWithoutDependencyEntry_WrittenInBothFormats()
    {
        // Arrange: a foreign document with an excluded build tool and no dependencies
        var source = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1," +
                     "\"metadata\":{\"timestamp\":\"2025-01-01T00:00:00Z\",\"component\":{\"type\":\"application\"," +
                     "\"bom-ref\":\"app\",\"name\":\"App\",\"version\":\"1.0.0\"}}," +
                     "\"components\":[{\"type\":\"library\",\"bom-ref\":\"tool\",\"name\":\"Tool\",\"version\":\"2.0.0\"," +
                     "\"scope\":\"excluded\"}]}";

        // Act: read it and write both formats
        var (model, _) = FormatsTestSupport.ReadCycloneDx(source);
        var (cyclone, _) = FormatsTestSupport.WriteCycloneDx(model);
        var (spdx, _) = FormatsTestSupport.WriteSpdx(model);

        // Assert: the model has the build relationship; CycloneDX says excluded again and lists the dependency; SPDX
        // names the tool as a build tool of the application
        Assert.Contains(new Relationship("app", RelationshipKind.DependsOn, DependencyScope.Build, "tool"), model.Relationships);
        var tool = cyclone.GetProperty("components").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Tool");
        Assert.Equal("excluded", tool.GetProperty("scope").GetString());
        var entry = cyclone.GetProperty("dependencies").EnumerateArray().Single(d => d.GetProperty("ref").GetString() == "app");
        Assert.Equal(["tool"], entry.GetProperty("dependsOn").EnumerateArray().Select(e => e.GetString()).ToArray());
        Assert.Single(SpdxRelationships(spdx, null, "BUILD_TOOL_OF", null));
    }

    /// <summary>
    ///     Proves that a CycloneDX component whose <c>licenses</c> mix a declared license object with a concluded
    ///     expression is reported when it is loaded (SBM1107), keeps both licenses in the model, is written to SPDX
    ///     with both, and is written to CycloneDX in a valid form with the one-expression warning SBM2003.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ReadCycloneDx_MixedLicenseForms_ReportedAndNeverSilentlyChanged()
    {
        // Arrange: a document from another tool with a declared MIT object and a concluded OR expression
        var source = Encoding.UTF8.GetBytes(
            "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1," +
            "\"metadata\":{\"timestamp\":\"2025-01-01T00:00:00Z\",\"component\":{\"type\":\"application\",\"bom-ref\":\"app\"," +
            "\"name\":\"App\",\"version\":\"1.0.0\"}},\"components\":[{\"type\":\"library\",\"bom-ref\":\"lib\",\"name\":\"Lib\"," +
            "\"version\":\"1.0.0\",\"licenses\":[{\"license\":{\"id\":\"MIT\",\"acknowledgement\":\"declared\"}}," +
            "{\"expression\":\"Apache-2.0 OR BSD-3-Clause\",\"acknowledgement\":\"concluded\"}]}]," +
            "\"dependencies\":[{\"ref\":\"app\",\"dependsOn\":[\"lib\"]}]}");

        // Act: load, and save in both formats
        var document = Load(source);
        var (cyclone, cycloneDiagnostics) = Save(document, SbomFormat.CycloneDx);
        var (spdx, _) = Save(document, SbomFormat.Spdx);

        // Assert: the load warning, the whole information in SPDX, and a valid CycloneDX form with SBM2003
        Assert.Single(document.LoadDiagnostics, d => d.Code == "SBM1107" && d.Severity == SbomSeverity.Warning);
        using var spdxJson = JsonDocument.Parse(spdx);
        var package = spdxJson.RootElement.GetProperty("packages").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "Lib");
        Assert.Equal("MIT", package.GetProperty("licenseDeclared").GetString());
        Assert.Equal("Apache-2.0 OR BSD-3-Clause", package.GetProperty("licenseConcluded").GetString());
        Assert.Contains(cycloneDiagnostics, d => d.Code == "SBM2003");
        using var cycloneJson = JsonDocument.Parse(cyclone);
        var licenses = cycloneJson.RootElement.GetProperty("components").EnumerateArray()
            .Single(c => c.GetProperty("name").GetString() == "Lib").GetProperty("licenses").EnumerateArray().ToList();
        Assert.Equal("Apache-2.0 OR BSD-3-Clause", Assert.Single(licenses).GetProperty("expression").GetString());
    }

    /// <summary>
    ///     Proves that the formats refuse the values that no SBOM format admits instead of failing unexpectedly: an
    ///     escaped surrogate without its pair (SBM1002), and an array that the format defines with a null element and a
    ///     CycloneDX timestamp that is not a date and time (JSON errors of the readers, which the load reports as
    ///     SBM1003).
    /// </summary>
    [Fact]
    public void FormatsSubsystem_Read_UnreadableValues_Refused()
    {
        // Arrange
        var surrogate = Encoding.UTF8.GetBytes("{\"spdxVersion\":\"SPDX-2.3\",\"packages\":[{\"name\":\"\\uDFFF\"}]}");
        var nullElement = Encoding.UTF8.GetBytes("{\"spdxVersion\":\"SPDX-2.3\",\"packages\":[null]}");
        var timestamp = Encoding.UTF8.GetBytes("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"metadata\":{\"timestamp\":\"tomorrow\"}}");

        // Act
        var surrogateCode = Assert.Throws<SbomException>(() => FormatDetector.Detect(surrogate)).Diagnostics[0].Code;
        var detectedNull = FormatDetector.Detect(nullElement);
        var detectedTimestamp = FormatDetector.Detect(timestamp);

        // Assert
        Assert.Equal("SBM1002", surrogateCode);
        Assert.ThrowsAny<JsonException>(() => FormatRegistry.FindReader(detectedNull.Format)!.Read(detectedNull, new DiagnosticList()));
        Assert.ThrowsAny<JsonException>(() => FormatRegistry.FindReader(detectedTimestamp.Format)!.Read(detectedTimestamp, new DiagnosticList()));
    }

    /// <summary>
    ///     Proves that a null element of an array in a member that the format does not define is kept and written back
    ///     by the writer of the same family, at the document level and in a component, and that the output loads again.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ExtensionArrayWithNull_RoundTrips()
    {
        // Arrange: a CycloneDX and an SPDX document, each with a document member and a component member holding a null
        var sources = new[]
        {
            (Json: "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"x-top\":[null]," +
                "\"components\":[{\"type\":\"library\",\"bom-ref\":\"a\",\"name\":\"A\",\"version\":\"1\",\"x-foo\":[null,1]}]}",
                Format: SbomFormat.CycloneDx, Items: "components"),
            (Json: FormatsTestSupport.SpdxDocument(FormatsTestSupport.SpdxPackage("App", ",\"x-foo\":[null,1]"), string.Empty, extra: "\"x-top\":[null],"),
                Format: SbomFormat.Spdx, Items: "packages"),
        };

        foreach (var (json, format, items) in sources)
        {
            // Act: detect, read, write with the writer of the same family, and load the output again
            var detected = FormatDetector.Detect(Encoding.UTF8.GetBytes(json));
            var model = FormatRegistry.FindReader(detected.Format)!.Read(detected, new DiagnosticList());
            ModelOrdering.Canonicalize(model);
            var writer = FormatRegistry.GetWriter(format);
            var output = writer.Write(model, SbomIdentity.ForLoaded(model, writer.Output, RevisionDigest.Compute(model)), new DiagnosticList());
            var redetected = FormatDetector.Detect(JsonOutput.Normalize(output));
            var reloaded = FormatRegistry.FindReader(redetected.Format)!.Read(redetected, new DiagnosticList());

            // Assert: both members are written back with their null elements, and the output loads
            using var written = JsonDocument.Parse(JsonOutput.Normalize(output));
            Assert.Equal(JsonValueKind.Null, written.RootElement.GetProperty("x-top")[0].ValueKind);
            var item = Assert.Single(written.RootElement.GetProperty(items).EnumerateArray(), e => e.TryGetProperty("x-foo", out _));
            Assert.Equal(JsonValueKind.Null, item.GetProperty("x-foo")[0].ValueKind);
            Assert.Equal(1, item.GetProperty("x-foo")[1].GetInt32());
            Assert.Equal("[null]", reloaded.Extensions!.Members["x-top"]);
        }
    }

    /// <summary>
    ///     Proves that a CycloneDX component with many thousands of licenses is read as one conjunction and written in
    ///     both formats with every license.
    /// </summary>
    [Fact]
    public void FormatsSubsystem_ReadCycloneDx_ManyLicenses_WrittenWhole()
    {
        // Arrange
        var licenses = string.Join(",", Enumerable.Repeat("{\"license\":{\"id\":\"Apache-2.0\"}}", 20000));
        var json = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"components\":[{\"type\":\"library\",\"bom-ref\":\"a\",\"name\":\"a\",\"version\":\"1\",\"licenses\":[" + licenses + "]}]}";
        var expected = string.Join(" AND ", Enumerable.Repeat("Apache-2.0", 20000));

        // Act
        var document = Load(Encoding.UTF8.GetBytes(json));
        var spdx = Load(Save(document, SbomFormat.Spdx).Bytes);
        var cycloneDx = Load(Save(document, SbomFormat.CycloneDx).Bytes);

        // Assert: both outputs read back to the whole conjunction
        Assert.Equal(expected, document.Components.Single(c => c.Name == "a").License);
        Assert.Equal(expected, spdx.Components.Single(c => c.Name == "a").License);
        Assert.Equal(expected, cycloneDx.Components.Single(c => c.Name == "a").License);
    }
}
