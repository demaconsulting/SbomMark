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

namespace DemaConsulting.SbomMark.Tests.Model;

/// <summary>
///     Unit tests for the <see cref="SbomModel"/> class.
/// </summary>
public class SbomModelTests
{
    /// <summary>
    ///     Proves that the subject is the first described element when it is a component.
    /// </summary>
    [Fact]
    public void SbomModel_Subject_FirstDescribedComponent_Returned()
    {
        // Arrange: a model that describes two components
        var model = new SbomModel();
        model.Components["a"] = new Component { Key = "a", Name = "A" };
        model.Components["b"] = new Component { Key = "b", Name = "B" };
        model.DescribedKeys.Add("b");
        model.DescribedKeys.Add("a");

        // Act: get the subject
        var subject = model.Subject;

        // Assert: the first described component is the subject
        Assert.Same(model.Components["b"], subject);
    }

    /// <summary>
    ///     Proves that unmapped source data accumulates per category and ignores non-positive counts.
    /// </summary>
    [Fact]
    public void SbomModel_CountUnmapped_RepeatedCategory_Accumulates()
    {
        // Arrange: an empty model
        var model = new SbomModel();

        // Act: count one category three times and another with zero
        model.CountUnmapped("services");
        model.CountUnmapped("services", 2);
        model.CountUnmapped("annotations", 0);

        // Assert: one category with the total count
        var entry = Assert.Single(model.UnmappedCounts);
        Assert.Equal("services", entry.Key);
        Assert.Equal(3, entry.Value);
    }

    /// <summary>
    ///     Proves that a depends-on relationship that touches a file is reported as an invariant violation.
    /// </summary>
    [Fact]
    public void SbomModel_Relationship_DependsOnFile_Rejected()
    {
        // Arrange: a component that depends on a file
        var model = new SbomModel();
        model.Components["c"] = new Component { Key = "c", Name = "C" };
        model.Files["f"] = new FileEntry { Key = "f", Path = "f.dll" };
        model.Relationships.Add(new Relationship("c", RelationshipKind.DependsOn, DependencyScope.Runtime, "f"));

        // Act: validate the model
        var problems = model.Validate();

        // Assert: the violation is reported
        Assert.Contains(problems, p => p.Contains("touches a file"));
    }

    /// <summary>
    ///     Proves that a key shared by a component and a file is reported.
    /// </summary>
    [Fact]
    public void SbomModel_Validate_KeySharedByComponentAndFile_Reported()
    {
        // Arrange: a component and a file with the same key
        var model = new SbomModel();
        model.Components["same"] = new Component { Key = "same", Name = "Same" };
        model.Files["same"] = new FileEntry { Key = "same", Path = "same.dll" };

        // Act: validate the model
        var problems = model.Validate();

        // Assert: the shared key is reported
        Assert.Contains(problems, p => p.Contains("'same' names both a component and a file", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that relationships and described keys that do not resolve are reported.
    /// </summary>
    [Fact]
    public void SbomModel_Validate_DanglingReference_Reported()
    {
        // Arrange: a relationship and a described key that name missing elements
        var model = new SbomModel();
        model.Components["c"] = new Component { Key = "c", Name = "C" };
        model.Relationships.Add(new Relationship("c", RelationshipKind.DependsOn, DependencyScope.Runtime, "missing"));
        model.DescribedKeys.Add("gone");

        // Act: validate the model
        var problems = model.Validate();

        // Assert: both are reported
        Assert.Equal(2, problems.Count);
    }

    /// <summary>
    ///     Proves that a concluded license expression without a recorded basis is reported (decision D23).
    /// </summary>
    [Fact]
    public void SbomModel_ConcludedLicense_WithoutProvenance_Rejected()
    {
        // Arrange: a concluded expression without provenance
        var model = new SbomModel();
        model.Components["c"] = new Component { Key = "c", Name = "C", ConcludedLicense = LicenseValue.Parse("MIT") };

        // Act: validate the model
        var problems = model.Validate();

        // Assert: the missing provenance is reported
        Assert.Contains(problems, p => p.Contains("without a provenance"));
    }

    /// <summary>
    ///     Proves that a valid model, with every relationship kind and scope, reports no violation.
    /// </summary>
    [Fact]
    public void SbomModel_Validate_ValidModel_NoProblems()
    {
        // Arrange: a container, a dependency of each scope and a contained file
        var model = new SbomModel();
        foreach (var key in new[] { "app", "run", "dev", "build" })
        {
            model.Components[key] = new Component { Key = key, Name = key };
        }

        model.Files["f"] = new FileEntry { Key = "f", Path = "f.dll" };
        model.DescribedKeys.Add("app");
        model.Relationships.Add(new Relationship("app", RelationshipKind.Contains, null, "f"));
        model.Relationships.Add(new Relationship("app", RelationshipKind.DependsOn, DependencyScope.Runtime, "run"));
        model.Relationships.Add(new Relationship("app", RelationshipKind.DependsOn, DependencyScope.Development, "dev"));
        model.Relationships.Add(new Relationship("app", RelationshipKind.DependsOn, DependencyScope.Build, "build"));

        // Act: validate the model
        var problems = model.Validate();

        // Assert: no violation
        Assert.Empty(problems);
    }

    /// <summary>
    ///     Proves that an extension bag keeps its members in ordinal order and that a clone is independent of the
    ///     original.
    /// </summary>
    [Fact]
    public void SbomModel_ExtensionBag_Clone_IsIndependentDeepCopy()
    {
        // Arrange: a bag with two members
        var bag = new ExtensionBag(FormatFamily.Spdx);
        Assert.True(bag.IsEmpty);
        bag.Set("b", "[1]");
        bag.Set("a", "{\"x\":true}");

        // Act: clone it and change the original
        var clone = bag.Clone();
        bag.Set("a", "null");

        // Assert: the clone has the family and the members of the time of the copy, in ordinal order
        Assert.Equal(FormatFamily.Spdx, clone.Family);
        Assert.Equal(["a", "b"], clone.Members.Keys);
        Assert.Equal("{\"x\":true}", clone.Members["a"]);
        Assert.False(clone.IsEmpty);
    }
}
