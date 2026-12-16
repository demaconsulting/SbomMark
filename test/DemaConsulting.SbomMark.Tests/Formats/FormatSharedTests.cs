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

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Unit tests of the shared helpers of the Formats subsystem (<c>FormatShared.cs</c>): <c>FormatText</c>,
///     <c>KeyAllocator</c>, <c>SpdxRelationshipTypes</c> and <c>BagJson</c>.
/// </summary>
public class FormatSharedTests
{
    /// <summary>
    ///     Proves that every license provenance has a text that parses back to the same provenance, and that an
    ///     unknown text parses to nothing.
    /// </summary>
    [Fact]
    public void FormatShared_FormatText_Provenance_RoundTripsEveryValue()
    {
        // Act and assert: each provenance gives its text, and the text gives the provenance back
        foreach (var provenance in Enum.GetValues<LicenseProvenance>())
        {
            var text = FormatText.Provenance(provenance);
            Assert.Equal(provenance, FormatText.ParseProvenance(text));
        }

        Assert.Equal("url-table", FormatText.Provenance(LicenseProvenance.UrlTable));
        Assert.Equal("review", FormatText.Provenance(LicenseProvenance.Reviewed));
        Assert.Equal(LicenseProvenance.Reviewed, FormatText.ParseProvenance("review"));
        Assert.Null(FormatText.ParseProvenance("unknown"));
        Assert.Null(FormatText.ParseProvenance(null));
    }

    /// <summary>
    ///     Proves that the supplier sources that are written (inferred, embedded SBOM and decoration) have a text that
    ///     parses back to the same source, and that the other sources are not written and an unknown text parses as
    ///     declared.
    /// </summary>
    [Fact]
    public void FormatShared_FormatText_SupplierSource_WrittenSourcesRoundTrip()
    {
        // Act and assert: each written source gives its text, and the text gives the source back
        Assert.Equal("inferred", FormatText.SupplierSourceText(ValueSource.Inferred));
        Assert.Equal("embedded-sbom", FormatText.SupplierSourceText(ValueSource.EmbeddedSbom));
        Assert.Equal("decoration", FormatText.SupplierSourceText(ValueSource.Decorated));
        foreach (var source in new[] { ValueSource.Inferred, ValueSource.EmbeddedSbom, ValueSource.Decorated })
        {
            Assert.Equal(source, FormatText.ParseSupplierSource(FormatText.SupplierSourceText(source)));
        }

        // Assert: declared and caller values are not written, and an unknown or missing text is declared
        Assert.Null(FormatText.SupplierSourceText(ValueSource.Declared));
        Assert.Null(FormatText.SupplierSourceText(ValueSource.Caller));
        Assert.Equal(ValueSource.Declared, FormatText.ParseSupplierSource("unknown"));
        Assert.Equal(ValueSource.Declared, FormatText.ParseSupplierSource(null));
    }

    /// <summary>
    ///     Proves that a loaded license value that is empty gives NOASSERTION without a finding, a valid expression is
    ///     parsed, and an invalid expression gives NOASSERTION with SBM1104.
    /// </summary>
    [Fact]
    public void FormatShared_FormatText_ReadLicense_EmptyValidAndInvalid_ParsesOrReports()
    {
        // Arrange: the diagnostics of one read
        var diagnostics = new DiagnosticList();

        // Act: read an empty, a valid and an invalid license text
        var empty = FormatText.ReadLicense("  ", "pkg", diagnostics);
        var valid = FormatText.ReadLicense("MIT", "pkg", diagnostics);
        var invalid = FormatText.ReadLicense("not a ((license", "pkg", diagnostics);

        // Assert: only the invalid text gave a finding, and it became NOASSERTION
        Assert.Equal(LicenseValueKind.NoAssertion, empty.Kind);
        Assert.Equal("MIT", valid.ToString());
        Assert.Equal(LicenseValueKind.NoAssertion, invalid.Kind);
        Assert.Equal(["SBM1104"], diagnostics.ToList().Select(d => d.Code).ToArray());
    }

    /// <summary>
    ///     Proves that a loaded time is converted to a UTC timestamp in whole seconds, and that an unspecified kind is
    ///     taken as UTC.
    /// </summary>
    [Fact]
    public void FormatShared_FormatText_WholeSeconds_DropsFractionAndTakesUnspecifiedAsUtc()
    {
        // Act: convert a time with a fraction of a second and an unspecified kind
        var converted = FormatText.WholeSeconds(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified).AddTicks(1234567));

        // Assert: the fraction is dropped and the offset is zero
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), converted);
    }

    /// <summary>
    ///     Proves that the unmapped categories are reported per category with the code of the category, and that a
    ///     same-family save reports only the categories that the extension bags cannot restore.
    /// </summary>
    [Fact]
    public void FormatShared_FormatText_ReportUnmapped_ByCategoryAndFamily_ReportsOnlyUnrestored()
    {
        // Arrange: a model with three unmapped categories, one of which the bags cannot restore
        var model = new SbomModel();
        model.UnmappedCounts[FormatText.RelationshipTypes] = 2;
        model.UnmappedCounts[FormatText.HashAlgorithms] = 1;
        model.UnmappedCounts[FormatText.Cdx17Data] = 4;
        model.UnrestoredCategories.Add(FormatText.Cdx17Data);

        // Act: report for the other family, then for the same family
        var otherFamily = new DiagnosticList();
        FormatText.ReportUnmapped(model, otherFamily, sameFamily: false);
        var sameFamily = new DiagnosticList();
        FormatText.ReportUnmapped(model, sameFamily, sameFamily: true);

        // Assert: the other family reports every category with its code, the same family only the unrestored one
        Assert.Equal(
            ["SBM2001", "SBM2006", "SBM2009"],
            otherFamily.ToList().Select(d => d.Code).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(["SBM2006"], sameFamily.ToList().Select(d => d.Code).ToArray());
    }

    /// <summary>
    ///     Proves that the allocator hands out the reference verbatim, renames a repeated reference with the separator
    ///     and a number and reports SBM1102, and resolves a reference to its first element.
    /// </summary>
    [Fact]
    public void FormatShared_KeyAllocator_DuplicateReference_RenamedReportedAndResolvesToFirst()
    {
        // Arrange: an allocator of one read with the separator of SPDX
        var diagnostics = new DiagnosticList();
        var allocator = new KeyAllocator(diagnostics, "-");

        // Act: allocate a reference twice, an element without a reference, and resolve references
        var first = allocator.Allocate("SPDXRef-a", "fallback-1");
        var second = allocator.Allocate("SPDXRef-a", "fallback-2");
        var anonymous = allocator.Allocate(null, "fallback-3");
        var found = allocator.TryResolve("SPDXRef-a", out var resolved);
        var missing = allocator.TryResolve("SPDXRef-b", out var none);

        // Assert: verbatim first key, numbered second key with one SBM1102, the fallback for the anonymous element
        Assert.Equal("SPDXRef-a", first);
        Assert.Equal("SPDXRef-a-2", second);
        Assert.Equal("fallback-3", anonymous);
        Assert.True(found);
        Assert.Equal("SPDXRef-a", resolved);
        Assert.False(missing);
        Assert.Null(none);
        Assert.Equal(["SBM1102"], diagnostics.ToList().Select(d => d.Code).ToArray());
    }

    /// <summary>
    ///     Proves that the SPDX relationship types map onto a kind, a scope and a direction, that the writer derives
    ///     the default type of a kind and scope, and that a source type describes an edge only when it maps onto the
    ///     same kind and scope.
    /// </summary>
    [Fact]
    public void FormatShared_SpdxRelationshipTypes_MapDefaultAndDescribes_FollowDecisionD6()
    {
        // Act: map a forward type, a reversed type, a development type and an unknown type
        var dependsOn = SpdxRelationshipTypes.Map("DEPENDS_ON", out var kind1, out var scope1, out var reversed1);
        var runtime = SpdxRelationshipTypes.Map("RUNTIME_DEPENDENCY_OF", out var kind2, out var scope2, out var reversed2);
        var test = SpdxRelationshipTypes.Map("TEST_DEPENDENCY_OF", out _, out var scope3, out _);
        var unknown = SpdxRelationshipTypes.Map("DESCRIBES", out _, out _, out _);

        // Assert: the mapping, the default types and the description rule
        Assert.True(dependsOn);
        Assert.Equal((RelationshipKind.DependsOn, DependencyScope.Runtime, false), (kind1, scope1!.Value, reversed1));
        Assert.True(runtime);
        Assert.Equal((RelationshipKind.DependsOn, DependencyScope.Runtime, true), (kind2, scope2!.Value, reversed2));
        Assert.True(test);
        Assert.Equal(DependencyScope.Development, scope3);
        Assert.False(unknown);
        Assert.Equal("CONTAINS", SpdxRelationshipTypes.DefaultType(RelationshipKind.Contains, null));
        Assert.Equal("BUILD_TOOL_OF", SpdxRelationshipTypes.DefaultType(RelationshipKind.DependsOn, DependencyScope.Build));
        Assert.Equal("DEPENDS_ON", SpdxRelationshipTypes.DefaultType(RelationshipKind.DependsOn, DependencyScope.Runtime));
        Assert.True(SpdxRelationshipTypes.Describes("RUNTIME_DEPENDENCY_OF", RelationshipKind.DependsOn, DependencyScope.Runtime, out var reversed));
        Assert.True(reversed);
        Assert.False(SpdxRelationshipTypes.Describes("CONTAINS", RelationshipKind.DependsOn, DependencyScope.Runtime, out _));
    }

    /// <summary>
    ///     Proves that the JSON helpers of the extension bags write and read strings and arrays, strip members from an
    ///     object or from every object of an array and count them, and merge bag members into extension data.
    /// </summary>
    [Fact]
    public void FormatShared_BagJson_StringsStripAndMerge_RoundTripAndCount()
    {
        // Act: write and read strings, strip members from an array of objects, and merge two members
        var text = BagJson.String("a\"b");
        var list = BagJson.Strings(["x", "y"]);
        var stripped = BagJson.Strip("[{\"a\":1,\"b\":2},{\"a\":3}]", ["a", "c"], out var removed);
        var merged = BagJson.Merge([new KeyValuePair<string, string>("k", "{\"v\":1}")], null);

        // Assert: the text round trips, the members are removed and counted, and the merge holds the parsed value
        Assert.Equal("a\"b", BagJson.ReadString(text));
        Assert.Equal(["x", "y"], BagJson.ReadStrings(list));
        Assert.Equal("[{\"b\":2},{}]", stripped);
        Assert.Equal(2, removed);
        Assert.Equal(1, merged!["k"].GetProperty("v").GetInt32());
        Assert.Equal("[1,2]", BagJson.Array([BagJson.Element("1"), BagJson.Element("2")]));
    }
}
