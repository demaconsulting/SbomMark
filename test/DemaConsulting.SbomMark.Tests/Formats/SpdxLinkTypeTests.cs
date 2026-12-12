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
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;
using static DemaConsulting.SbomMark.Tests.Formats.FormatsTestSupport;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Tests of the link relationships of SPDX and the linkage property in both formats (decisions D36 and D39): the
///     writer turns a runtime dependency on a component with the linkage <c>static</c> or <c>dynamic</c> into
///     <c>STATIC_LINK</c> or <c>DYNAMIC_LINK</c>, the reader maps both back to a runtime dependency with the linkage, and
///     CycloneDX writes <c>dependsOn</c> and the property.
/// </summary>
public class SpdxLinkTypeTests
{
    /// <summary>
    ///     Proves that the writer emits STATIC_LINK and DYNAMIC_LINK for runtime dependencies on a component with that
    ///     linkage, and DEPENDS_ON for embedded source, for a component without linkage and for a development
    ///     dependency; CycloneDX keeps <c>dependsOn</c> and writes the property.
    /// </summary>
    [Fact]
    public void SpdxLinkType_Write_LinkageDecidesTheRelationshipType()
    {
        // Arrange
        var model = CorpusModels.Minimal("1.0.0");
        var subject = model.Subject!;
        var staticLib = Add(model, "Contoso.Static", "static");
        var dynamicLib = Add(model, "Contoso.Dynamic", "dynamic");
        var headers = Add(model, "Contoso.Headers", "embedded-source");
        var plain = Add(model, "Contoso.Plain", null);
        var tool = Add(model, "Contoso.Tool", "static");
        foreach (var component in new[] { staticLib, dynamicLib, headers, plain })
        {
            model.Relationships.Add(new Relationship(subject.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, component.Key));
        }

        model.Relationships.Add(new Relationship(subject.Key, RelationshipKind.DependsOn, DependencyScope.Build, tool.Key));

        // Act
        var spdx = WriteSpdx(model).Root;
        string? Id(string name) => Text(SpdxPackage(spdx, name), "SPDXID");

        // Assert
        Assert.Single(SpdxRelationships(spdx, Id("Demo.Minimal"), "STATIC_LINK", Id("Contoso.Static")));
        Assert.Single(SpdxRelationships(spdx, Id("Demo.Minimal"), "DYNAMIC_LINK", Id("Contoso.Dynamic")));
        Assert.Single(SpdxRelationships(spdx, Id("Demo.Minimal"), "DEPENDS_ON", Id("Contoso.Headers")));
        Assert.Single(SpdxRelationships(spdx, Id("Demo.Minimal"), "DEPENDS_ON", Id("Contoso.Plain")));

        // A build tool is written from the tool's side whatever its linkage is
        Assert.Single(SpdxRelationships(spdx, Id("Contoso.Tool"), "BUILD_TOOL_OF", Id("Demo.Minimal")));
        Assert.Empty(SpdxRelationships(spdx, null, "STATIC_LINK", Id("Contoso.Tool")));
    }

    /// <summary>
    ///     Proves that CycloneDX writes the dependency and the linkage properties of a component.
    /// </summary>
    [Fact]
    public void SpdxLinkType_WriteCycloneDx_DependsOnAndLinkageProperties()
    {
        // Arrange
        var model = CorpusModels.Minimal("1.0.0");
        var subject = model.Subject!;
        var library = Add(model, "Contoso.Static", "static");
        library.Properties["sbommark:linkageBasis"] = "package-content";
        model.Relationships.Add(new Relationship(subject.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, library.Key));

        // Act
        var (root, _) = WriteCycloneDx(model);
        var component = AllCdxComponents(root).First(c => Text(c, "name") == "Contoso.Static");

        // Assert
        Assert.Equal(["static"], Properties(component, "sbommark:linkage"));
        Assert.Equal(["package-content"], Properties(component, "sbommark:linkageBasis"));
        var dependency = Array(root, "dependencies").Single(d => Text(d, "ref") == Text(root.GetProperty("metadata").GetProperty("component"), "bom-ref"));
        Assert.Contains(Array(dependency, "dependsOn").Select(d => d.GetString()), r => r == Text(component, "bom-ref"));
    }

    /// <summary>
    ///     Proves that the reader maps STATIC_LINK and DYNAMIC_LINK to a runtime dependency with the linkage of the
    ///     target, that no relationship is counted as dropped, and that a same-format save writes the link types again.
    /// </summary>
    [Fact]
    public void SpdxLinkType_Read_StaticAndDynamicLink_RuntimeDependencyWithLinkage()
    {
        // Arrange
        var json = SpdxDocument(
            SpdxPackage("App") + "," + SpdxPackage("Lib") + "," + SpdxPackage("Shared"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "App") + "," +
            SpdxRelationship("App", "STATIC_LINK", "Lib") + "," +
            SpdxRelationship("App", "DYNAMIC_LINK", "Shared"));

        // Act
        var (model, diagnostics) = ReadSpdx(json);

        // Assert
        Assert.Contains(model.Relationships, r => r.From == "SPDXRef-App" && r.Kind == RelationshipKind.DependsOn && r.Scope == DependencyScope.Runtime && r.To == "SPDXRef-Lib");
        Assert.Contains(model.Relationships, r => r.From == "SPDXRef-App" && r.Kind == RelationshipKind.DependsOn && r.Scope == DependencyScope.Runtime && r.To == "SPDXRef-Shared");
        Assert.Equal("static", model.Components["SPDXRef-Lib"].Properties["sbommark:linkage"]);
        Assert.Equal("dynamic", model.Components["SPDXRef-Shared"].Properties["sbommark:linkage"]);
        Assert.False(model.UnmappedCounts.ContainsKey(FormatText.RelationshipTypes));
        Assert.DoesNotContain(diagnostics, d => d.Code == "SBM1101");

        // The link types survive a save
        var written = WriteSpdx(model).Root;
        Assert.Single(SpdxRelationships(written, null, "STATIC_LINK", null));
        Assert.Single(SpdxRelationships(written, null, "DYNAMIC_LINK", null));
    }

    /// <summary>
    ///     Proves that the linkage of the component is the single source of the written type of a runtime dependency
    ///     after a load, a decoration and a save: <c>linkage: none</c> turns a loaded STATIC_LINK into DEPENDS_ON, a
    ///     decoration that says <c>static</c> turns a loaded DYNAMIC_LINK into STATIC_LINK, a decoration that adds
    ///     a linkage turns a loaded RUNTIME_DEPENDENCY_OF into a link, and an edge that the decoration leaves alone
    ///     keeps its loaded type.
    /// </summary>
    [Fact]
    public void SpdxLinkType_LoadDecorateSave_DecorationLinkageWinsOverLoadedLinkType()
    {
        // Arrange: a loaded static link, a loaded dynamic link, a loaded runtime dependency in the other direction and
        // a loaded link that the decoration does not touch
        var json = SpdxDocument(
            SpdxPackage("App") + "," + SpdxPackage("Lib") + "," + SpdxPackage("Shared") + "," + SpdxPackage("Reverse") + "," + SpdxPackage("Kept"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "App") + "," +
            SpdxRelationship("App", "STATIC_LINK", "Lib") + "," +
            SpdxRelationship("App", "DYNAMIC_LINK", "Shared") + "," +
            SpdxRelationship("Reverse", "RUNTIME_DEPENDENCY_OF", "App") + "," +
            SpdxRelationship("App", "DYNAMIC_LINK", "Kept"));
        var (model, _) = ReadSpdx(json);

        // Act
        var warnings = Decoration.DecorationEngineTests.Apply(model, """
            overrides:
              - { match: { name: Lib }, linkage: none }
              - { match: { name: Shared }, linkage: static }
              - { match: { name: Reverse }, linkage: dynamic }
            """);
        var written = WriteSpdx(model).Root;

        // Assert
        Assert.Empty(warnings);
        Assert.Empty(SpdxRelationships(written, null, "STATIC_LINK", "SPDXRef-Lib"));
        Assert.Single(SpdxRelationships(written, "SPDXRef-App", "DEPENDS_ON", "SPDXRef-Lib"));
        Assert.Single(SpdxRelationships(written, "SPDXRef-App", "STATIC_LINK", "SPDXRef-Shared"));
        Assert.Empty(SpdxRelationships(written, null, "DYNAMIC_LINK", "SPDXRef-Shared"));
        Assert.Single(SpdxRelationships(written, "SPDXRef-App", "DYNAMIC_LINK", "SPDXRef-Reverse"));
        Assert.Empty(SpdxRelationships(written, null, "RUNTIME_DEPENDENCY_OF", null));
        Assert.Single(SpdxRelationships(written, "SPDXRef-App", "DYNAMIC_LINK", "SPDXRef-Kept"));
    }

    /// <summary>
    ///     Proves that a loaded link type that the linkage of the component no longer states is not written even when
    ///     the model is changed without a decoration, and that a loaded type of another kind is still restored.
    /// </summary>
    [Fact]
    public void SpdxLinkType_Write_StaleLoadedLinkTypeIsNotRestored_OtherTypesAre()
    {
        // Arrange
        var json = SpdxDocument(
            SpdxPackage("App") + "," + SpdxPackage("Lib") + "," + SpdxPackage("Dep"),
            SpdxRelationship("DOCUMENT", "DESCRIBES", "App") + "," +
            SpdxRelationship("App", "STATIC_LINK", "Lib") + "," +
            SpdxRelationship("Dep", "RUNTIME_DEPENDENCY_OF", "App"));
        var (model, _) = ReadSpdx(json);
        model.Components["SPDXRef-Lib"].Properties.Remove("sbommark:linkage");

        // Act
        var written = WriteSpdx(model).Root;

        // Assert
        Assert.Single(SpdxRelationships(written, "SPDXRef-App", "DEPENDS_ON", "SPDXRef-Lib"));
        Assert.Empty(SpdxRelationships(written, null, "STATIC_LINK", null));
        Assert.Single(SpdxRelationships(written, "SPDXRef-Dep", "RUNTIME_DEPENDENCY_OF", "SPDXRef-App"));
    }

    /// <summary>
    ///     Adds a package component with a linkage to a model.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="name">The package name.</param>
    /// <param name="linkage">The value of <c>sbommark:linkage</c>, or null for none.</param>
    /// <returns>The component.</returns>
    private static Component Add(SbomModel model, string name, string? linkage)
    {
        var component = new Component { Key = "pkg:nuget/" + name + "@1.0.0", Name = name, Version = "1.0.0", Purl = "pkg:nuget/" + name + "@1.0.0" };
        if (linkage != null)
        {
            component.Properties["sbommark:linkage"] = linkage;
        }

        model.Components[component.Key] = component;
        return component;
    }
}
