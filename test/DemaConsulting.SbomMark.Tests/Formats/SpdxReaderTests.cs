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
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;
using static DemaConsulting.SbomMark.Tests.Formats.FormatsTestSupport;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Unit tests for the <see cref="SpdxReader"/> class.
/// </summary>
public class SpdxReaderTests
{
    /// <summary>
    ///     Proves that the described elements are the union of documentDescribes, DESCRIBES and DESCRIBED_BY.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DocumentDescribesAndDescribes_Union()
    {
        // Arrange: three packages described in the three ways, one of them twice
        var json = SpdxDocument(
            SpdxPackage("A") + "," + SpdxPackage("B") + "," + SpdxPackage("C"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "B") + "," + SpdxRelationship("C", "DESCRIBED_BY", "DOCUMENT") + "," +
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A"),
            extra: "\"documentDescribes\":[\"SPDXRef-A\"],");

        // Act: read the document
        var (model, _) = ReadSpdx(json);
        ModelOrdering.Canonicalize(model);

        // Assert: the union, with documentDescribes first
        Assert.Equal(["SPDXRef-A", "SPDXRef-B", "SPDXRef-C"], model.DescribedKeys);
    }

    /// <summary>
    ///     Proves the package and file mapping: actors, purl, checksums, file list, file types and the creators.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_PackagesAndFiles_Mapped()
    {
        // Act: read the annotated fixture
        var (model, _) = ReadSpdx(File.ReadAllText(Fixture("Foreign", "spdx-annotated-23.spdx.json")));

        // Assert: the creators, the packages and the file
        Assert.Equal(("Example Org", "sbom@example.com"), (model.Creation.Organizations[0].Name, model.Creation.Organizations[0].Email));
        Assert.Equal("John Smith", model.Creation.Persons[0].Name);
        Assert.Equal(("example-tool", "1.0.0"), (model.Creation.Tools[0].Name, model.Creation.Tools[0].Version));
        var runtime = model.Components["SPDXRef-Package-runtime"];
        Assert.Equal(PartyKind.Person, runtime.Supplier!.Kind);
        Assert.Equal("pkg:nuget/Example.Runtime@2.0.0", runtime.Purl);
        Assert.Equal("https://example.com/runtime-2.0.0.nupkg", runtime.Distribution!.Url);
        Assert.Equal(ComponentKind.Application, model.Components["SPDXRef-Package-app"].Kind);
        var file = model.Files["SPDXRef-File-app"];
        Assert.Equal("bin/Example.App.dll", file.Path);
        Assert.Contains(FileKind.Binary, file.Kinds);
        Assert.Contains(new Relationship("SPDXRef-Package-app", RelationshipKind.Contains, null, "SPDXRef-File-app"), model.Relationships);
        Assert.Equal("The Example Runtime may be redistributed with applications.", model.ExtractedLicenses["LicenseRef-Runtime"].Text);
    }

    /// <summary>
    ///     Proves that an extracted-licensing entry of the old shape (<c>LicenseRef-sbommark-text-</c> and the identifier,
    ///     which SbomMark 0.4.0 wrote for a whole identifier) is read under the identifier and is attributed to no
    ///     component, even though three packages use the identifier; that the text is counted as data without a
    ///     component, so that a save as CycloneDX reports it instead of giving it to a component; and that a foreign
    ///     entry, including one with the prefix and something that is not a listed identifier, keeps its own identifier.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_OldShapeListedLicenseText_ReadUnderTheIdentifierAndAttributedToNoComponent()
    {
        // Arrange: a 0.4.0 document: three MIT packages, the entry of the old shape, a foreign entry and an odd one
        var mit = ",\"licenseDeclared\":\"MIT\",\"licenseConcluded\":\"MIT\"";
        var json = SpdxDocument(
            SpdxPackage("A", mit) + "," + SpdxPackage("B", mit) + "," + SpdxPackage("C", mit),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A"),
            extra: """
                "hasExtractedLicensingInfos":[
                  {"licenseId":"LicenseRef-sbommark-text-MIT","name":"MIT","extractedText":"Copyright (c) Somebody, the MIT text"},
                  {"licenseId":"LicenseRef-Foreign","name":"Foreign License","extractedText":"Foreign text"},
                  {"licenseId":"LicenseRef-sbommark-text-","extractedText":"Odd"}],
                """);

        // Act
        var (model, _) = ReadSpdx(json);

        // Assert: the identifier has the text and no name; the others are as they were written
        Assert.Equal(["LicenseRef-Foreign", "LicenseRef-sbommark-text-", "MIT"], model.ExtractedLicenses.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Copyright (c) Somebody, the MIT text", model.ExtractedLicenses["MIT"].Text);
        Assert.Null(model.ExtractedLicenses["MIT"].Name);
        Assert.Equal("Foreign License", model.ExtractedLicenses["LicenseRef-Foreign"].Name);

        // Assert: no component has the text, and the text is counted as data without a component
        Assert.All(model.Components.Values, c => Assert.Null(model.GetLicenseText(c, "MIT")));
        Assert.All(model.Components.Values, c => Assert.False(c.Properties.ContainsKey("sbommark:licenseText")));
        Assert.Equal(1, model.UnmappedCounts["license texts without a component"]);
    }

    /// <summary>
    ///     Proves that an extracted-licensing entry of the new shape (the identifier and the hash of the text) that a
    ///     package names in its comment is the text of that package only, read under its own entry name, and that an
    ///     entry whose hash does not match its text is not taken for one, but kept as a foreign entry.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_ListedLicenseTextEntry_TextOfTheNamingPackageOnly()
    {
        // Arrange: A names the entry of its text, B has the same license and names none, and one entry has a wrong hash
        var entryId = SbomModel.LicenseTextEntryId("MIT", "Copyright (c) Alice, the MIT text");
        var wrong = "LicenseRef-sbommark-text-MIT-0123456789ab";
        var mit = ",\"licenseDeclared\":\"MIT\",\"licenseConcluded\":\"MIT\"";
        var json = SpdxDocument(
            SpdxPackage("A", mit + ",\"comment\":\"sbommark:licenseText=" + entryId + "\"") + "," + SpdxPackage("B", mit),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A"),
            extra: $$"""
                "hasExtractedLicensingInfos":[
                  {"licenseId":"{{entryId}}","name":"MIT","extractedText":"Copyright (c) Alice, the MIT text"},
                  {"licenseId":"{{wrong}}","name":"MIT","extractedText":"Some other text"}],
                """);

        // Act
        var (model, diagnostics) = ReadSpdx(json);

        // Assert: A has the text, B has none, and nothing was counted as unattributed
        Assert.Equal("Copyright (c) Alice, the MIT text", model.GetLicenseText(model.Components["SPDXRef-A"], "MIT"));
        Assert.Null(model.GetLicenseText(model.Components["SPDXRef-B"], "MIT"));
        Assert.False(model.UnmappedCounts.ContainsKey("license texts without a component"));
        Assert.DoesNotContain(diagnostics, d => d.Severity == SbomSeverity.Error);

        // Assert: the entry is under its own name without the name of the license, and the mismatch is a foreign entry
        Assert.Equal([wrong, entryId], model.ExtractedLicenses.Keys.Order(StringComparer.Ordinal));
        Assert.Null(model.ExtractedLicenses[entryId].Name);
        Assert.False(model.ExtractedLicenses.ContainsKey("MIT"));
    }

    /// <summary>
    ///     Proves that DEV_DEPENDENCY_OF reads as a development dependency of the related element.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DevDependencyOf_DevelopmentScope()
    {
        // Act: read the annotated fixture
        var (model, _) = ReadSpdx(File.ReadAllText(Fixture("Foreign", "spdx-annotated-23.spdx.json")));

        // Assert: the app depends on the dev tool with the development scope
        Assert.Contains(
            new Relationship("SPDXRef-Package-app", RelationshipKind.DependsOn, DependencyScope.Development, "SPDXRef-Package-devtool"),
            model.Relationships);
    }

    /// <summary>
    ///     Proves that BUILD_TOOL_OF reads as a build dependency, BUILD_DEPENDENCY_OF as a runtime dependency, and
    ///     relationship comments are kept.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_BuildToolOfAndBuildDependencyOf_Scopes()
    {
        // Arrange: a build tool, a build dependency and a commented DEPENDS_ON
        var json = SpdxDocument(
            SpdxPackage("App") + "," + SpdxPackage("Tool") + "," + SpdxPackage("Lib"),
            SpdxRelationship("Tool", "BUILD_TOOL_OF", "App") + "," + SpdxRelationship("Lib", "BUILD_DEPENDENCY_OF", "App"));

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: build and runtime scopes
        Assert.Contains(new Relationship("SPDXRef-App", RelationshipKind.DependsOn, DependencyScope.Build, "SPDXRef-Tool"), model.Relationships);
        Assert.Contains(new Relationship("SPDXRef-App", RelationshipKind.DependsOn, DependencyScope.Runtime, "SPDXRef-Lib", null, "BUILD_DEPENDENCY_OF"), model.Relationships);
    }

    /// <summary>
    ///     Proves that the comment line sbommark:dependencyScope of a package gives the DEPENDS_ON relationships that
    ///     reach it its scope, leaves a link alone, and is not kept as a property (decision D70).
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DependencyScopeComment_ScopesDependsOn()
    {
        // Arrange: a tool that builds the application and needs a library, whose comment names the build scope
        var json = SpdxDocument(
            SpdxPackage("App") + "," + SpdxPackage("Tool") + "," +
            SpdxPackage("Lib", ",\"comment\":\"sbommark:dependencyScope=build\"") + "," +
            SpdxPackage("Native", ",\"comment\":\"sbommark:dependencyScope=development\""),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "App") + "," +
            SpdxRelationship("Tool", "BUILD_TOOL_OF", "App") + "," +
            SpdxRelationship("Tool", "DEPENDS_ON", "Lib") + "," +
            SpdxRelationship("Tool", "STATIC_LINK", "Native"));

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: the dependency of the tool is a build edge, the link keeps its runtime scope, and no property remains
        Assert.Contains(new Relationship("SPDXRef-Tool", RelationshipKind.DependsOn, DependencyScope.Build, "SPDXRef-Lib"), model.Relationships);
        Assert.Contains(model.Relationships, r => r.From == "SPDXRef-Tool" && r.To == "SPDXRef-Native" && r.Scope == DependencyScope.Runtime);
        Assert.False(model.Components["SPDXRef-Lib"].Properties.ContainsKey("sbommark:dependencyScope"));
        Assert.Null(model.Components["SPDXRef-Lib"].Extensions?.Members.GetValueOrDefault("comment"));
    }

    /// <summary>
    ///     Proves that DEPENDS_ON NONE reads as known-empty, DEPENDS_ON NOASSERTION as incomplete (the explicit statement
    ///     of known unknowns), and that an element without a statement stays unknown, with or without listed
    ///     dependencies, even in a document that states completeness for other elements (SPDX clause 11.1; GitHub
    ///     issue #97).
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DependsOnNoneAndNoAssertion_Completeness()
    {
        // Act: read the annotated fixture
        var (model, _) = ReadSpdx(File.ReadAllText(Fixture("Foreign", "spdx-annotated-23.spdx.json")));

        // Assert: complete, incomplete, and unknown without any statement, whether or not dependencies are listed
        Assert.Equal(Completeness.Complete, model.Components["SPDXRef-Package-runtime"].DependencyCompleteness);
        Assert.Equal(Completeness.Incomplete, model.Components["SPDXRef-Package-devtool"].DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, model.Components["SPDXRef-Package-app"].DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, model.Components["SPDXRef-Package-build-tool"].DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that DEPENDS_ON NONE of a component that a build tool builds reads as complete dependencies, and that
    ///     the build relationship is kept (GitHub issue #63).
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DependsOnNoneWithBuildTool_CompleteWithBuildEdge()
    {
        // Arrange: an application without runtime dependencies, built by a tool
        var json = SpdxDocument(
            SpdxPackage("App") + "," + SpdxPackage("Tool"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "App") + "," +
            SpdxRelationship("Tool", "BUILD_TOOL_OF", "App") + "," +
            SpdxRelationship("App", "DEPENDS_ON", "NONE") + "," +
            SpdxRelationship("Tool", "DEPENDS_ON", "NOASSERTION"));

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: the application is complete and keeps its build tool; the tool is incomplete
        Assert.Equal(Completeness.Complete, model.Components["SPDXRef-App"].DependencyCompleteness);
        Assert.Contains(new Relationship("SPDXRef-App", RelationshipKind.DependsOn, DependencyScope.Build, "SPDXRef-Tool"), model.Relationships);
        Assert.Equal(Completeness.Incomplete, model.Components["SPDXRef-Tool"].DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that DEPENDS_ON NOASSERTION is incomplete dependencies whether or not the component has other
    ///     dependencies, and that a component without a statement stays unknown in a document that states completeness
    ///     for other components, with or without listed dependencies (GitHub issue #97).
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DependsOnNoAssertion_IncompleteWithOrWithoutDependencies()
    {
        // Arrange: a component with only the statement, one with the statement and a dependency, a leaf without a
        // statement, and a leaf that states NONE
        var json = SpdxDocument(
            SpdxPackage("App") + "," + SpdxPackage("Bare") + "," + SpdxPackage("Mixed") + "," + SpdxPackage("Silent") + "," +
            SpdxPackage("Leaf"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "App") + "," +
            SpdxRelationship("App", "DEPENDS_ON", "Bare") + "," +
            SpdxRelationship("App", "DEPENDS_ON", "Mixed") + "," +
            SpdxRelationship("App", "DEPENDS_ON", "Silent") + "," +
            SpdxRelationship("Mixed", "DEPENDS_ON", "Leaf") + "," +
            SpdxRelationship("Bare", "DEPENDS_ON", "NOASSERTION") + "," +
            SpdxRelationship("Mixed", "DEPENDS_ON", "NOASSERTION") + "," +
            SpdxRelationship("Leaf", "DEPENDS_ON", "NONE"));

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: the statement is incomplete either way, NONE is complete, and both unmarked components are unknown
        Assert.Equal(Completeness.Incomplete, model.Components["SPDXRef-Bare"].DependencyCompleteness);
        Assert.Equal(Completeness.Incomplete, model.Components["SPDXRef-Mixed"].DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, model.Components["SPDXRef-App"].DependencyCompleteness);
        Assert.Equal(Completeness.Complete, model.Components["SPDXRef-Leaf"].DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, model.Components["SPDXRef-Silent"].DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that a document without completeness statements leaves every element unknown.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_NoStatements_UnknownCompleteness()
    {
        // Act: read the Microsoft manifest, which states no completeness
        var (model, _) = ReadSpdx(File.ReadAllText(Fixture("Foreign", "microsoft-reqstream.spdx.json")), "2.2");

        // Assert: every component is unknown
        Assert.All(model.Components.Values, c => Assert.Equal(Completeness.Unknown, c.DependencyCompleteness));
    }

    /// <summary>
    ///     Proves that a repeated SPDXID is renamed and reported as SBM1102.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DuplicateSpdxId_WarnsSbm1102()
    {
        // Arrange: two packages with the same SPDXID
        var json = SpdxDocument(SpdxPackage("A") + "," + SpdxPackage("A"), SpdxRelationship("DOCUMENT", "DESCRIBES", "A"));

        // Act: read the document
        var (model, diagnostics) = ReadSpdx(json);

        // Assert: both packages under unique, valid SPDXIDs, with the warning
        Assert.True(model.Components.ContainsKey("SPDXRef-A"));
        Assert.True(model.Components.ContainsKey("SPDXRef-A-2"));
        Assert.Single(diagnostics, d => d.Code == "SBM1102");
    }

    /// <summary>
    ///     Proves that a relationship to a missing element is dropped with SBM1101.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DanglingRelationship_WarnsSbm1101()
    {
        // Act: read the annotated fixture, which depends on a missing package
        var (model, diagnostics) = ReadSpdx(File.ReadAllText(Fixture("Foreign", "spdx-annotated-23.spdx.json")));

        // Assert: the warning and no edge
        Assert.Single(diagnostics, d => d.Code == "SBM1101" && d.Message.Contains("SPDXRef-Package-missing"));
        Assert.DoesNotContain(model.Relationships, r => r.To == "SPDXRef-Package-missing");
    }

    /// <summary>
    ///     Proves that annotations, unsupported checksum algorithms and other relationship types are counted as
    ///     unmapped data.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_Annotations_CountedUnmapped()
    {
        // Act: read the annotated fixture
        var (model, _) = ReadSpdx(File.ReadAllText(Fixture("Foreign", "spdx-annotated-23.spdx.json")));

        // Assert: the counted categories
        Assert.Equal(2, model.UnmappedCounts["annotations"]);
        Assert.Equal(1, model.UnmappedCounts[FormatText.HashAlgorithms]);
        Assert.Equal(1, model.UnmappedCounts[FormatText.RelationshipTypes]);
    }

    /// <summary>
    ///     Proves that the comment lines and the provenance comment written by the SPDX writer are read back into
    ///     fields.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_WriterComments_RestoreFields()
    {
        // Arrange: a package with the writer's comment lines and provenance line
        var json = SpdxDocument(
            SpdxPackage(
                "A",
                ",\"supplier\":\"Organization: S\",\"licenseConcluded\":\"MIT\",\"licenseComments\":\"Concluded license copied." +
                "\\nsbommark:licenseProvenance=declared-copy\",\"comment\":\"bsi:component:executable=executable\\n" +
                "sbommark:kind=platform\\nsbommark:sourceRepository=https://example.com/a.git\\n" +
                "sbommark:supplierSource=inferred\\nsbommark:custom=value\""),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A"));

        // Act: read the document
        var component = ReadSpdx(json).Model.Components["SPDXRef-A"];

        // Assert: the restored fields
        Assert.True(component.Classification.Executable);
        Assert.Equal(ComponentKind.Platform, component.Kind);
        Assert.Equal("https://example.com/a.git", component.SourceRepository);
        Assert.Equal(ValueSource.Inferred, component.Supplier!.Source);
        Assert.Equal(LicenseProvenance.DeclaredCopy, component.ConcludedProvenance);
        Assert.Equal("value", component.Properties["sbommark:custom"]);
    }

    /// <summary>
    ///     Proves that the kind line that the SPDX writer emits for a data component is read back as the data kind, so
    ///     an SPDX document keeps the kind that its OTHER purpose cannot say (decision D59).
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DataKindComment_RestoresDataKind()
    {
        // Arrange: a package with purpose OTHER and the data kind line
        var json = SpdxDocument(
            SpdxPackage("A", ",\"primaryPackagePurpose\":\"OTHER\",\"comment\":\"sbommark:kind=data\""),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A"));

        // Act
        var component = ReadSpdx(json).Model.Components["SPDXRef-A"];

        // Assert
        Assert.Equal(ComponentKind.Data, component.Kind);
    }

    /// <summary>
    ///     Proves that DESCENDANT_OF reads as derived-from from the descendant to the ancestor, ANCESTOR_OF reads the
    ///     same edge from the other side, the relationship comment is kept, and the reader keeps no relationship as
    ///     unmapped (decision D59).
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DescendantOfAndAncestorOf_DerivedFrom()
    {
        // Arrange: a descendant with a comment, and an ancestor statement of the other direction
        var json = SpdxDocument(
            SpdxPackage("A") + "," + SpdxPackage("B") + "," + SpdxPackage("C") + "," + SpdxPackage("D"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A") + "," +
            "{\"spdxElementId\":\"SPDXRef-A\",\"relationshipType\":\"DESCENDANT_OF\",\"relatedSpdxElement\":\"SPDXRef-B\",\"comment\":\"Adapted\"}," +
            SpdxRelationship("D", "ANCESTOR_OF", "C"));

        // Act
        var (model, _) = ReadSpdx(json);

        // Assert: both edges run from the derived component to its origin
        Assert.Contains(new Relationship("SPDXRef-A", RelationshipKind.DerivedFrom, null, "SPDXRef-B", "Adapted"), model.Relationships);
        Assert.Contains(new Relationship("SPDXRef-C", RelationshipKind.DerivedFrom, null, "SPDXRef-D", null, "ANCESTOR_OF"), model.Relationships);
        Assert.DoesNotContain(model.UnmappedCounts.Keys, k => k == FormatText.RelationshipTypes);
    }

    /// <summary>
    ///     Proves that the external reference category is accepted with a hyphen or an underscore.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_ReferenceCategoryHyphenOrUnderscore_Accepted()
    {
        // Arrange: one purl reference spelled with an underscore and one with a hyphen
        var json = SpdxDocument(
            SpdxPackage("A", ",\"externalRefs\":[{\"referenceCategory\":\"PACKAGE_MANAGER\",\"referenceType\":\"purl\",\"referenceLocator\":\"pkg:nuget/A@1.0\"}]") +
            "," +
            SpdxPackage("B", ",\"externalRefs\":[{\"referenceCategory\":\"PACKAGE-MANAGER\",\"referenceType\":\"purl\",\"referenceLocator\":\"pkg:nuget/B@1.0\"}]"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A"));

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: both purls are read
        Assert.Equal("pkg:nuget/A@1.0", model.Components["SPDXRef-A"].Purl);
        Assert.Equal("pkg:nuget/B@1.0", model.Components["SPDXRef-B"].Purl);
    }

    /// <summary>
    ///     Proves that checksum algorithms are read in any letter case and with a hyphen or an underscore.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_ChecksumAlgorithmSpellings_Mapped()
    {
        // Arrange: algorithms in the specification spelling, in lowercase and with an underscore
        var json = SpdxDocument(
            SpdxPackage(
                "A",
                ",\"checksums\":[" +
                "{\"algorithm\":\"SHA3-256\",\"checksumValue\":\"36f028580bb02cc8272a9a020f4200e346e276ae664e45ee80745574e2f5ab80\"}," +
                "{\"algorithm\":\"sha256\",\"checksumValue\":\"9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08\"}," +
                "{\"algorithm\":\"BLAKE2b_256\",\"checksumValue\":\"928b20366943e2afd11ebc0eae2e53a93bf177a4fcf35bcc64d503704e65e202\"}," +
                "{\"algorithm\":\"ADLER32\",\"checksumValue\":\"045d01c1\"}]"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A"));

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: the neutral algorithms are mapped and ADLER32 is counted
        var hashes = model.Components["SPDXRef-A"].Hashes;
        Assert.NotNull(hashes[HashAlgorithmId.Sha3_256]);
        Assert.NotNull(hashes[HashAlgorithmId.Sha256]);
        Assert.NotNull(hashes[HashAlgorithmId.Blake2b256]);
        Assert.Equal(1, model.UnmappedCounts[FormatText.HashAlgorithms]);
    }

    /// <summary>
    ///     Proves that a creation time with an offset is read as UTC in whole seconds.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_CreatedWithOffset_UtcWholeSeconds()
    {
        // Arrange: a creation time two hours ahead of UTC with milliseconds
        var json = SpdxDocument(SpdxPackage("A"), SpdxRelationship("DOCUMENT", "DESCRIBES", "A"))
            .Replace("2025-01-01T00:00:00Z", "2025-01-02T03:04:05.678+02:00");

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: the timestamp is UTC in whole seconds
        Assert.Equal(new DateTimeOffset(2025, 1, 2, 1, 4, 5, TimeSpan.Zero), model.Timestamp);
    }

    /// <summary>
    ///     Proves that enumerated values are read in any letter case.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_EnumeratedValuesAnyCase_Mapped()
    {
        // Arrange: a lowercase purpose, file type and relationship type
        var json = SpdxDocument(
            SpdxPackage("A", ",\"primaryPackagePurpose\":\"application\"") + "," + SpdxPackage("B"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A") + "," + SpdxRelationship("A", "depends_on", "B"),
            "{\"SPDXID\":\"SPDXRef-F\",\"fileName\":\"./f.bin\",\"fileTypes\":[\"binary\"]," +
            "\"checksums\":[{\"algorithm\":\"SHA1\",\"checksumValue\":\"a9993e364706816aba3e25717850c26c9cd0d89d\"}]}");

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: the values are mapped as their specification spelling would be
        Assert.Equal(ComponentKind.Application, model.Components["SPDXRef-A"].Kind);
        Assert.Contains(FileKind.Binary, model.Files["SPDXRef-F"].Kinds);
        Assert.Contains(new Relationship("SPDXRef-A", RelationshipKind.DependsOn, DependencyScope.Runtime, "SPDXRef-B"), model.Relationships);
    }

    /// <summary>
    ///     Proves that an enumerated value outside the specification does not match the format.
    /// </summary>
    /// <param name="packageMember">The JSON of a package member with the invalid value, or empty.</param>
    /// <param name="relationshipType">The relationship type of the DESCRIBES relationship.</param>
    [Theory]
    [InlineData(",\"primaryPackagePurpose\":\"GADGET\"", "DESCRIBES")]
    [InlineData(",\"checksums\":[{\"algorithm\":\"SHA999\",\"checksumValue\":\"00\"}]", "DESCRIBES")]
    [InlineData(",\"externalRefs\":[{\"referenceCategory\":\"ELSEWHERE\",\"referenceType\":\"purl\",\"referenceLocator\":\"x\"}]", "DESCRIBES")]
    [InlineData("", "DESCRIBES_SOMETHING")]
    public void SpdxReader_Read_UnknownEnumeratedValue_ThrowsJsonException(string packageMember, string relationshipType)
    {
        // Arrange: a document with the invalid value
        var json = SpdxDocument(SpdxPackage("A", packageMember), SpdxRelationship("DOCUMENT", relationshipType, "A"));

        // Act / Assert: the document does not match the format
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => ReadSpdx(json));
    }

    /// <summary>
    ///     Proves that an unknown file type does not match the format.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_UnknownFileType_ThrowsJsonException()
    {
        // Arrange: a file with an invalid file type
        var json = SpdxDocument(
            SpdxPackage("A"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "A"),
            "{\"SPDXID\":\"SPDXRef-F\",\"fileName\":\"./f.bin\",\"fileTypes\":[\"HOLOGRAM\"]}");

        // Act / Assert: the document does not match the format
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => ReadSpdx(json));
    }

    /// <summary>
    ///     Proves that the reviews of an SPDX 2.2 document are counted as unmapped data.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_Spdx22Reviews_CountedUnmapped()
    {
        // Arrange: an SPDX 2.2 document with one review
        var json = SpdxDocument(
                SpdxPackage("A"),
                SpdxRelationship("DOCUMENT", "DESCRIBES", "A"),
                extra: "\"revieweds\":[{\"reviewDate\":\"2020-01-01T00:00:00Z\",\"reviewer\":\"Person: R\"}],")
            .Replace("SPDX-2.3", "SPDX-2.2");

        // Act: read the document as SPDX 2.2
        var (model, _) = ReadSpdx(json, "2.2");

        // Assert: the review is counted
        Assert.Equal(1, model.UnmappedCounts["reviews"]);
    }

    /// <summary>
    ///     Proves that members that the reader does not know are ignored without a diagnostic.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_UnknownMembers_IgnoredWithoutDiagnostic()
    {
        // Arrange: unknown members at the top level, in the creation information and in a package
        var json = SpdxDocument(
                SpdxPackage("A", ",\"x-package\":{\"deep\":[1]}"),
                SpdxRelationship("DOCUMENT", "DESCRIBES", "A"),
                extra: "\"x-top\":\"t\",")
            .Replace("\"creators\":", "\"x-creation\":null,\"creators\":");

        // Act: read the document
        var (model, diagnostics) = ReadSpdx(json);

        // Assert: the package is read and nothing is reported or counted
        Assert.Equal(["SPDXRef-A"], model.Components.Keys);
        Assert.Empty(diagnostics);
        Assert.Empty(model.UnmappedCounts);
    }

    /// <summary>
    ///     Proves that the reader keeps the data that the model has no field for in the extension bags: package and
    ///     file members, the relationships it cannot hold (with element keys), and the document sections.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_UnmappedData_KeptInExtensionBags()
    {
        // Arrange: a package with a summary, a checksum of an unsupported algorithm and a free comment line; a
        // GENERATED_FROM relationship; and a document comment
        var json = SpdxDocument(
            SpdxPackage(
                "App",
                ",\"summary\":\"S\",\"comment\":\"free text\",\"checksums\":[{\"algorithm\":\"SHA224\",\"checksumValue\":\"abc\"}]") +
            "," + SpdxPackage("Source"),
            SpdxRelationship("App", "GENERATED_FROM", "Source"),
            extra: "\"comment\":\"doc note\",");

        // Act: read the document
        var (model, _) = ReadSpdx(json);

        // Assert: the package bag, the document bag and the relationship with element keys
        var package = Assert.IsType<ExtensionBag>(model.Components["SPDXRef-App"].Extensions);
        Assert.Equal(["checksums", "comment", "summary"], package.Members.Keys);
        Assert.Equal("\"free text\"", package.Members["comment"]);
        Assert.Equal(["comment", "relationships"], model.Extensions!.Members.Keys);
        Assert.Contains("GENERATED_FROM", model.Extensions.Members["relationships"], StringComparison.Ordinal);
        Assert.Empty(model.UnrestoredCategories);
    }

    /// <summary>
    ///     Proves that a null element in an array that the SPDX types define fails the read with a JSON error, which
    ///     the load reports as not an SBOM (SBM1003): the packages, the creators, the snippets and the checksums of a
    ///     package.
    /// </summary>
    /// <param name="json">The document with a null element in a defined array.</param>
    [Theory]
    [InlineData("{\"spdxVersion\":\"SPDX-2.3\",\"packages\":[null]}")]
    [InlineData("{\"spdxVersion\":\"SPDX-2.3\",\"creationInfo\":{\"created\":\"2025-01-01T00:00:00Z\",\"creators\":[null]}}")]
    [InlineData("{\"spdxVersion\":\"SPDX-2.3\",\"snippets\":[null]}")]
    [InlineData("{\"spdxVersion\":\"SPDX-2.3\",\"packages\":[{\"SPDXID\":\"SPDXRef-A\",\"name\":\"A\",\"checksums\":[null]}]}")]
    public void SpdxReader_Read_NullArrayElement_ThrowsJsonException(string json)
    {
        // Act / Assert: the read fails with a JSON error
        Assert.ThrowsAny<JsonException>(() => ReadSpdx(json));
    }

    /// <summary>
    ///     Proves that a null element of an array in a member that the SPDX types do not define is kept in the
    ///     extension bag, at the document level and in a package.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_ExtensionArrayWithNull_KeptInBag()
    {
        // Arrange: an unknown document member and an unknown package member, each holding a null element
        var json = SpdxDocument(SpdxPackage("App", ",\"x-foo\":[null,1]"), string.Empty, extra: "\"x-top\":[null],");

        // Act
        var (model, _) = ReadSpdx(json);

        // Assert: both members are kept with their null elements
        Assert.Equal("[null]", model.Extensions!.Members["x-top"]);
        Assert.Equal("[null,1]", model.Components["SPDXRef-App"].Extensions!.Members["x-foo"]);
    }
}
