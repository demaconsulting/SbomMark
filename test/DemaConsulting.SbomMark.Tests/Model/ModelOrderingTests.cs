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

namespace DemaConsulting.SbomMark.Tests.Model;

/// <summary>
///     Unit tests for the <see cref="ModelOrdering"/> class.
/// </summary>
public class ModelOrderingTests
{
    /// <summary>
    ///     Proves that relationships and creators end in the same order whatever the input order, with the first
    ///     organization (the SBOM creator) kept first.
    /// </summary>
    [Fact]
    public void ModelOrdering_Canonicalize_ShuffledInput_SameOrder()
    {
        // Arrange: the same model built twice, the second with reversed relationships and further organizations
        var first = CorpusModels.FullPackage();
        var second = CorpusModels.FullPackage();
        second.Relationships.Reverse();
        first.Creation.Organizations.Add(new Party { Name = "Zulu Org" });
        first.Creation.Organizations.Add(new Party { Name = "Another Org" });
        second.Creation.Organizations.Add(new Party { Name = "Another Org" });
        second.Creation.Organizations.Add(new Party { Name = "Zulu Org" });

        // Act: canonicalize both
        ModelOrdering.Canonicalize(first);
        ModelOrdering.Canonicalize(second);

        // Assert: the same relationship and creator order, the SBOM creator first and the others by name
        Assert.Equal(first.Relationships, second.Relationships);
        Assert.Equal(["DEMA Consulting", "Another Org", "Zulu Org"], first.Creation.Organizations.Select(o => o.Name));
        Assert.Equal(first.Creation.Organizations.Select(o => o.Name), second.Creation.Organizations.Select(o => o.Name));
        Assert.Equal(first.Relationships.OrderBy(r => r, ModelOrdering.RelationshipComparer), first.Relationships);
    }

    /// <summary>
    ///     Proves that relationships that differ only in their source type end in the same order whatever the input order.
    /// </summary>
    [Fact]
    public void ModelOrdering_Canonicalize_SourceTypeOnlyDifference_SameOrder()
    {
        // Arrange: two models with the same two relationships in opposite order
        var first = CorpusModels.Minimal("1.0.0");
        var second = CorpusModels.Minimal("1.0.0");
        var subject = first.Subject!.Key;
        var a = new Relationship(subject, RelationshipKind.DependsOn, DependencyScope.Runtime, "dep", null, "BUILD_DEPENDENCY_OF");
        var b = new Relationship(subject, RelationshipKind.DependsOn, DependencyScope.Runtime, "dep", null, "DEPENDENCY_OF");
        first.Relationships.AddRange([a, b]);
        second.Relationships.AddRange([b, a]);

        // Act: canonicalize both
        ModelOrdering.Canonicalize(first);
        ModelOrdering.Canonicalize(second);

        // Assert: both end in the same total order
        Assert.Equal(first.Relationships, second.Relationships);
    }

    /// <summary>
    ///     Proves that NuGet components whose ids differ only in case merge into one, with references redirected.
    /// </summary>
    [Fact]
    public void ModelOrdering_Canonicalize_NuGetCaseVariants_Merged()
    {
        // Arrange: two case variants of one package, each referenced by the subject
        var model = CorpusModels.Minimal("1.0.0");
        var subject = model.Subject!.Key;
        model.Components["upper"] = new Component { Key = "upper", Name = "YamlDotNet", Purl = "pkg:nuget/YamlDotNet@16.3.0" };
        model.Components["lower"] = new Component { Key = "lower", Name = "yamldotnet", Purl = "pkg:nuget/yamldotnet@16.3.0" };
        CorpusModels.Depend(model, subject, "upper", DependencyScope.Runtime);
        CorpusModels.Depend(model, subject, "lower", DependencyScope.Runtime);

        // Act: canonicalize
        ModelOrdering.Canonicalize(model);

        // Assert: one component (the ordinal-first key) and one edge to it
        Assert.False(model.Components.ContainsKey("upper"));
        Assert.True(model.Components.ContainsKey("lower"));
        Assert.Single(model.Relationships, r => r.To == "lower");
    }

    /// <summary>
    ///     Proves that values are trimmed, blank values become null, and empty properties are removed.
    /// </summary>
    [Fact]
    public void ModelOrdering_Canonicalize_WhitespaceStrings_TrimmedToNull()
    {
        // Arrange: a component with padded and blank values
        var model = CorpusModels.Minimal("1.0.0");
        var subject = model.Subject!;
        subject.Description = "  padded  ";
        subject.Copyright = "   ";
        subject.Supplier = new Party { Name = "  Supplier  ", Email = " " };
        subject.Properties["empty"] = " ";

        // Act: canonicalize
        ModelOrdering.Canonicalize(model);

        // Assert: trimmed values and nulls
        Assert.Equal("padded", subject.Description);
        Assert.Null(subject.Copyright);
        Assert.Equal("Supplier", subject.Supplier.Name);
        Assert.Null(subject.Supplier.Email);
        Assert.Empty(subject.Properties);
    }

    /// <summary>
    ///     Proves that canonicalization is idempotent.
    /// </summary>
    [Fact]
    public void ModelOrdering_Canonicalize_TwiceInARow_Idempotent()
    {
        // Arrange: a canonical model
        var model = CorpusModels.FullPackage();
        ModelOrdering.Canonicalize(model);
        var relationships = model.Relationships.ToList();

        // Act: canonicalize again
        ModelOrdering.Canonicalize(model);

        // Assert: nothing changed
        Assert.Equal(relationships, model.Relationships);
    }
}
