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

    /// <summary>
    ///     Proves that the entry of a license text is named by the listed identifier and the first 12 hexadecimal digits
    ///     of the SHA-256 of the text (the SHA-256 of "abc" starts with <c>ba7816bf8f01</c>), as the license
    ///     files of packages are, and that the identifier is parsed back from such a name and from no other.
    /// </summary>
    [Fact]
    public void SbomModel_LicenseTextEntryId_NamedByIdentifierAndHash_ParsedBack()
    {
        // Act
        var id = SbomModel.LicenseTextEntryId("GPL-2.0-or-later", "abc");

        // Assert: the name, and the identifier parsed back
        Assert.Equal("LicenseRef-sbommark-text-GPL-2.0-or-later-ba7816bf8f01", id);
        Assert.True(SbomModel.TryGetListedTextId(id, out var listed));
        Assert.Equal("GPL-2.0-or-later", listed);

        // Assert: the identifier of the old shape, a short or upper-case hash, and foreign names are not such names
        Assert.False(SbomModel.TryGetListedTextId("LicenseRef-sbommark-text-MIT", out _));
        Assert.False(SbomModel.TryGetListedTextId("LicenseRef-sbommark-text-MIT-ba7816bf8f0", out _));
        Assert.False(SbomModel.TryGetListedTextId("LicenseRef-sbommark-text-MIT-BA7816BF8F01", out _));
        Assert.False(SbomModel.TryGetListedTextId("LicenseRef-sbommark-text--ba7816bf8f01", out _));
        Assert.False(SbomModel.TryGetListedTextId("LicenseRef-Foreign-ba7816bf8f01", out _));
    }

    /// <summary>
    ///     Proves that the text of a listed license belongs to the component that it is set for: another component
    ///     with the same identifier has none, and a text for another identifier is not returned.
    /// </summary>
    [Fact]
    public void SbomModel_SetLicenseText_TextBelongsToThatComponentOnly()
    {
        // Arrange: two components with the same license
        var model = new SbomModel();
        var alpha = new Component { Key = "alpha", Name = "Alpha" };
        var beta = new Component { Key = "beta", Name = "Beta" };
        model.Components["alpha"] = alpha;
        model.Components["beta"] = beta;

        // Act
        model.SetLicenseText(alpha, "MIT", "Copyright (c) Alice");

        // Assert: Alpha has the text, Beta and another identifier have none, and the entry is the hashed one
        Assert.Equal("Copyright (c) Alice", model.GetLicenseText(alpha, "MIT"));
        Assert.Null(model.GetLicenseText(beta, "MIT"));
        Assert.Null(model.GetLicenseText(alpha, "BSD-3-Clause"));
        var entryId = SbomModel.LicenseTextEntryId("MIT", "Copyright (c) Alice");
        Assert.Equal(entryId, alpha.Properties["sbommark:licenseText"]);
        Assert.Equal(entryId, Assert.Single(model.ExtractedLicenses).Key);
        Assert.False(beta.Properties.ContainsKey("sbommark:licenseText"));
    }

    /// <summary>
    ///     Proves that components with an identical text share one entry and components with different texts have one
    ///     each, and that a text of the old shape (an entry under the bare identifier) is attributed to nobody.
    /// </summary>
    [Fact]
    public void SbomModel_SetLicenseText_SharedOrDifferentTexts_EntriesAndUnattributedOldShape()
    {
        // Arrange: three components, and an entry of the old shape for the identifier
        var model = new SbomModel();
        var components = new[] { "a", "b", "c" }.Select(k => new Component { Key = k, Name = k }).ToList();
        components.ForEach(c => model.Components[c.Key] = c);
        model.ExtractedLicenses["MIT"] = new ExtractedLicense { Id = "MIT", Text = "Old text" };

        // Act
        model.SetLicenseText(components[0], "MIT", "Same text");
        model.SetLicenseText(components[1], "MIT", "Same text");
        model.SetLicenseText(components[2], "MIT", "Other text");

        // Assert: two entries for the new texts besides the old one, and each component reads its own text
        Assert.Equal(3, model.ExtractedLicenses.Count);
        Assert.Equal(components[0].Properties["sbommark:licenseText"], components[1].Properties["sbommark:licenseText"]);
        Assert.NotEqual(components[0].Properties["sbommark:licenseText"], components[2].Properties["sbommark:licenseText"]);
        Assert.Equal("Same text", model.GetLicenseText(components[1], "MIT"));
        Assert.Equal("Other text", model.GetLicenseText(components[2], "MIT"));

        // Assert: a component without a link never gets the text of the old shape
        Assert.Null(model.GetLicenseText(new Component { Key = "d", Name = "d" }, "MIT"));
    }

    /// <summary>
    ///     Proves that releasing the text of a replaced component removes its entry when no other component uses it, and
    ///     keeps an entry that another component still uses.
    /// </summary>
    [Fact]
    public void SbomModel_ReleaseLicenseText_RemovesOnlyTheEntryNoOneUses()
    {
        // Arrange: a and b share a text, c has its own
        var model = new SbomModel();
        var components = new[] { "a", "b", "c" }.Select(k => new Component { Key = k, Name = k }).ToList();
        components.ForEach(c => model.Components[c.Key] = c);
        model.SetLicenseText(components[0], "MIT", "Shared");
        model.SetLicenseText(components[1], "MIT", "Shared");
        model.SetLicenseText(components[2], "MIT", "Own");

        // Act / Assert: the shared entry stays while b uses it, and goes when the last user is released
        model.Components.Remove("a");
        model.ReleaseLicenseText(components[0]);
        Assert.Equal(2, model.ExtractedLicenses.Count);
        model.Components.Remove("b");
        model.ReleaseLicenseText(components[1]);
        Assert.Equal(SbomModel.LicenseTextEntryId("MIT", "Own"), Assert.Single(model.ExtractedLicenses).Key);
    }
}
