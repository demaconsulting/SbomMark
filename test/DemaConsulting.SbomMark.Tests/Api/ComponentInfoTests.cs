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


using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Unit tests for the <see cref="ComponentInfo"/> class.
/// </summary>
public class ComponentInfoTests
{
    /// <summary>
    ///     Proves that the view exposes the name, version, supplier, purl and CPE of the component.
    /// </summary>
    [Fact]
    public void ComponentInfo_Properties_LoadedComponent_MatchModel()
    {
        // Arrange: a component with every field
        var component = new Component
        {
            Key = "k",
            Name = "Name",
            Version = "1.0",
            Supplier = new Party { Name = "Supplier" },
            Purl = "pkg:nuget/Name@1.0",
            Cpe = "cpe:2.3:a:vendor:name:1.0:*:*:*:*:*:*:*",
        };

        // Act: create the view
        var info = new ComponentInfo(component);

        // Assert: the fields
        Assert.Equal(("Name", "1.0", "Supplier"), (info.Name, info.Version, info.Supplier));
        Assert.Equal("pkg:nuget/Name@1.0", info.Purl);
        Assert.Equal(component.Cpe, info.Cpe);
        Assert.Equal("Name 1.0", info.ToString());
        Assert.Empty(info.DependsOn);
    }

    /// <summary>
    ///     Proves that the concluded license is preferred over the declared one.
    /// </summary>
    [Fact]
    public void ComponentInfo_License_ConcludedAndDeclared_ReturnsConcluded()
    {
        // Arrange: a component with both licenses
        var component = new Component
        {
            Key = "k",
            Name = "N",
            DeclaredLicense = LicenseValue.Parse("MIT OR Apache-2.0"),
            ConcludedLicense = LicenseValue.Parse("MIT"),
            ConcludedProvenance = LicenseProvenance.Decoration,
        };

        // Act: create the view
        var info = new ComponentInfo(component);

        // Assert: the concluded license
        Assert.Equal("MIT", info.License);
    }

    /// <summary>
    ///     Proves that a license without a determination has no value, and the declared license is used when nothing
    ///     was concluded.
    /// </summary>
    [Fact]
    public void ComponentInfo_License_NoAssertion_IsNull()
    {
        // Act: views of components without and with a declared license
        var none = new ComponentInfo(new Component { Key = "a", Name = "A" });
        var declared = new ComponentInfo(new Component { Key = "b", Name = "B", DeclaredLicense = LicenseValue.Parse("MIT") });

        // Assert: null for NOASSERTION, the declared license otherwise
        Assert.Null(none.License);
        Assert.Equal("MIT", declared.License);
    }

    /// <summary>
    ///     Proves that "no license" is exposed as NONE.
    /// </summary>
    [Fact]
    public void ComponentInfo_License_None_IsNoneText()
    {
        // Act: the view of a component with NONE
        var info = new ComponentInfo(new Component { Key = "a", Name = "A", DeclaredLicense = LicenseValue.None });

        // Assert: NONE
        Assert.Equal("NONE", info.License);
    }

    /// <summary>
    ///     Proves that dependencies of a cyclic graph reference the same view objects.
    /// </summary>
    [Fact]
    public void ComponentInfo_DependsOn_Cycle_ReferencesSameInstances()
    {
        // Arrange: a document with the cycle A to B to A
        var document = Document(CorpusModels.Cycle());

        // Act: follow the cycle
        var a = document.Components.Single(c => c.Name == "Cycle.A");
        var b = Assert.Single(a.DependsOn);
        var back = Assert.Single(b.DependsOn);

        // Assert: the same instance closes the cycle
        Assert.Same(a, back);
        Assert.Equal("Cycle.B", b.Name);
    }
}
