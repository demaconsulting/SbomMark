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
}
