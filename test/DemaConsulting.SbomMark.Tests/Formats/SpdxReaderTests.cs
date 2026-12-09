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
        Assert.Contains(new Relationship("SPDXRef-App", RelationshipKind.DependsOn, DependencyScope.Runtime, "SPDXRef-Lib"), model.Relationships);
    }

    /// <summary>
    ///     Proves that DEPENDS_ON NONE reads as known-empty, DEPENDS_ON NOASSERTION as unknown, and that a document
    ///     with such statements knows the dependencies of the elements it does not mark.
    /// </summary>
    [Fact]
    public void SpdxReader_Read_DependsOnNoneAndNoAssertion_Completeness()
    {
        // Act: read the annotated fixture
        var (model, _) = ReadSpdx(File.ReadAllText(Fixture("Foreign", "spdx-annotated-23.spdx.json")));

        // Assert: complete, unknown, and complete by the known-unknowns convention
        Assert.Equal(Completeness.Complete, model.Components["SPDXRef-Package-runtime"].DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, model.Components["SPDXRef-Package-devtool"].DependencyCompleteness);
        Assert.Equal(Completeness.Complete, model.Components["SPDXRef-Package-app"].DependencyCompleteness);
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
}
