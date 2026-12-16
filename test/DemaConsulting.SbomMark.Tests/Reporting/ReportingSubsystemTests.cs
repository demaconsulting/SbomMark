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

using DemaConsulting.SbomMark.Tests.Generation;
using static DemaConsulting.SbomMark.Tests.Reporting.ReportTestSupport;

namespace DemaConsulting.SbomMark.Tests.Reporting;

/// <summary>
///     Subsystem tests of the Reporting subsystem: the dependency report and the third-party notices rendered from
///     generated documents.
/// </summary>
public class ReportingSubsystemTests
{
    /// <summary>
    ///     Proves that the heading depth offsets every heading of the report.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Depth_OffsetsAllHeadings()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);

        // Act: depth 1 and depth 3, with the build section and grouping so that every heading level appears
        string Render(int depth) => Report(document, new SbomReportOptions { Depth = depth, IncludeBuildDependencies = true, GroupBy = SbomReportGrouping.License });
        var headings1 = Render(1).Split('\n').Where(l => l.StartsWith('#')).ToList();
        var headings3 = Render(3).Split('\n').Where(l => l.StartsWith('#')).ToList();

        // Assert: each heading is two levels deeper, in the same order
        Assert.Equal(headings1.Select(h => "##" + h), headings3);
        Assert.StartsWith("# Dependency Report", headings1[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the report is a table with the columns name, version, license and supplier, and no purl.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Report_ColumnsNameVersionLicenseSupplier()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture));

        // Assert: the header and one complete row, and no purl anywhere
        Assert.Contains("| Name | Version | License | Supplier |\n| --- | --- | --- | --- |\n", report, StringComparison.Ordinal);
        Assert.Contains("| Mono.Cecil | 0.11.6 | MIT | Jb Evain |\n", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Purl", report, StringComparison.Ordinal);
        Assert.DoesNotContain("pkg:", report, StringComparison.Ordinal);
        Assert.EndsWith("|\n", report, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the purl column is added when the options ask for it, and only then.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Report_IncludePurl_AddsPurlColumn()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { IncludePurl = true });

        // Assert: the header and one complete row with the purl as a code span
        Assert.Contains("| Name | Version | License | Supplier | Purl |\n| --- | --- | --- | --- | --- |\n", report, StringComparison.Ordinal);
        Assert.Contains("| Mono.Cecil | 0.11.6 | MIT | Jb Evain | `pkg:nuget/Mono.Cecil@0.11.6` |\n", report, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the default report lists the direct, shipped dependencies only: the bundled packages that the
    ///     first-party project chose are direct, the build tools are not listed.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Default_ListsDirectShippedOnly()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var names = Names(Report(ToolDocument(fixture)));

        // Assert
        Assert.Equal(["Antlr4.Runtime.Standard", "Fixture.Core", "Microsoft.Extensions.FileSystemGlobbing", "Mono.Cecil", "Polyfill"], names);
    }

    /// <summary>
    ///     Proves that the transitive dependencies are listed when asked: a transitive dependency of a third-party
    ///     package is absent by default and present with the option.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Dependencies_All_ListsTransitive()
    {
        // Arrange: a library whose declared dependency has a transitive dependency
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(GenerationScenarios.Options(package, assets)).Document;

        // Act
        var direct = Names(Report(document));
        var all = Names(Report(document, new SbomReportOptions { Dependencies = SbomReportDependencies.All }));

        // Assert
        Assert.Equal(["Declared.Pkg"], direct);
        Assert.Equal(["Declared.Pkg", "Declared.Transitive"], all);
    }

    /// <summary>
    ///     Proves that the build-time components are listed in a separate section after the shipped components only
    ///     when asked, independently of the dependency depth.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_IncludeBuildDependencies_AddsSeparateSection()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);

        // Act
        var without = Report(document);
        var with = Report(document, new SbomReportOptions { IncludeBuildDependencies = true });

        // Assert: the build tools appear only with the option, after the shipped section
        Assert.DoesNotContain("SonarAnalyzer.CSharp", without, StringComparison.Ordinal);
        var shippedAt = with.IndexOf("## Shipped Components", StringComparison.Ordinal);
        var buildAt = with.IndexOf("## Build-Time and Development Dependencies", StringComparison.Ordinal);
        Assert.True(shippedAt >= 0 && buildAt > shippedAt);
        Assert.True(with.IndexOf("SonarAnalyzer.CSharp", StringComparison.Ordinal) > buildAt);
        Assert.True(with.IndexOf("Polyfill", StringComparison.Ordinal) < buildAt);
    }

    /// <summary>
    ///     Proves that the notices contain no component version.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Notices_ContainNoVersions()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var notices = Notices(ToolDocument(fixture));

        // Assert: names and licenses, but none of the versions of the fixture packages
        Assert.Contains("**Mono.Cecil**: MIT", notices, StringComparison.Ordinal);
        foreach (var version in new[] { "4.13.1", "9.0.0", "0.11.6", "11.4.5", "1.2.3" })
        {
            Assert.DoesNotContain(version, notices, StringComparison.Ordinal);
        }

        Assert.Contains("_manifest/", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that each license text is written once, followed by the components that use it.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Notices_LicenseTextWrittenOnce()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var notices = Notices(ToolDocument(fixture));

        // Assert: three MIT components, one MIT section
        Assert.Equal(1, Occurrences(notices, "Permission is hereby granted, free of charge"));
        Assert.Contains("Used by: Microsoft.Extensions.FileSystemGlobbing, Mono.Cecil, Polyfill.", notices, StringComparison.Ordinal);
        Assert.Contains("Used by: Antlr4.Runtime.Standard.", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the upstream NOTICE text of a redistributed component is included.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Notices_UpstreamNoticeIncluded()
    {
        // Arrange: a bundled package with a NOTICE file
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "Noticed.Pkg",
            "1.0.0",
            "<authors>A</authors><license type=\"expression\">Apache-2.0</license><copyright>Copyright Noticed</copyright>",
            new Dictionary<string, byte[]>
            {
                ["NOTICE.txt"] = PackageFixture.Text("Noticed upstream text\n"),
                ["lib/net10.0/Noticed.Pkg.dll"] = PackageFixture.Binary("noticed"),
            });
        var assets = fixture.Assets("Fixture.Noticed").Package("Noticed.Pkg", "1.0.0", ["lib/net10.0/Noticed.Pkg.dll"], direct: true, suppress: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.noticed.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Noticed", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Fixture.Noticed.dll"] = PackageFixture.Binary("noticed-own"),
                ["lib/net10.0/Noticed.Pkg.dll"] = PackageFixture.Binary("noticed"),
            },
            "Fixture.Noticed.nuspec");

        // Act
        var notices = Notices(SbomGenerator.Generate(GenerationScenarios.Options(package, assets)).Document);

        // Assert: the copyright statement, the standard Apache-2.0 text and the upstream notice
        Assert.Contains("**Noticed.Pkg**: Apache-2.0. Copyright Noticed", notices, StringComparison.Ordinal);
        Assert.Contains("Apache License", notices, StringComparison.Ordinal);
        Assert.Contains("## Upstream Notices", notices, StringComparison.Ordinal);
        Assert.Contains("Noticed upstream text", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the report starts with its title and a summary sentence that names the subject, the dependencies
    ///     that it lists and the number of components, and that a title that the caller gives replaces the default.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Report_TitleAndSummary()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);
        var report = Report(document);
        var titled = Report(document, new SbomReportOptions { Title = "Release Dependencies" });

        // Assert: the default title and a summary with the count of shipped components
        Assert.StartsWith("# Dependency Report\n\nThis report lists the direct dependencies of ", report, StringComparison.Ordinal);
        Assert.Contains("5 shipped components", report, StringComparison.Ordinal);
        Assert.StartsWith("# Release Dependencies\n\nThis report lists the direct dependencies of ", titled, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the components are listed in a deterministic order: the same document gives the same text, and the
    ///     names are in ordinal order.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Report_DeterministicOrder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);
        var options = new SbomReportOptions { Dependencies = SbomReportDependencies.All, IncludeBuildDependencies = true };

        // Act
        var first = Report(document, options);
        var second = Report(document, options);
        var names = Names(Report(document));

        // Assert: repeatable text and sorted names
        Assert.Equal(first, second);
        Assert.Equal(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), names);
    }

    /// <summary>
    ///     Proves that grouping by license and by supplier splits the shipped components into one table per group, each
    ///     under a heading that names the group.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Report_GroupsByLicenseAndSupplier()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);

        // Act
        var byLicense = Report(document, new SbomReportOptions { GroupBy = SbomReportGrouping.License });
        var bySupplier = Report(document, new SbomReportOptions { GroupBy = SbomReportGrouping.Supplier });

        // Assert: the headings of the groups, and every component is still listed once
        Assert.Contains("### MIT", byLicense, StringComparison.Ordinal);
        Assert.Contains("### BSD-3-Clause", byLicense, StringComparison.Ordinal);
        Assert.Contains("### Jb Evain", bySupplier, StringComparison.Ordinal);
        Assert.Contains("### Sam Harwell", bySupplier, StringComparison.Ordinal);
        Assert.Equal(Names(Report(document)).OrderBy(n => n, StringComparer.Ordinal), Names(byLicense).OrderBy(n => n, StringComparer.Ordinal));
        Assert.Equal(Names(Report(document)).OrderBy(n => n, StringComparer.Ordinal), Names(bySupplier).OrderBy(n => n, StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that a report grouped by a field leaves that field's column out of every table: the License column
    ///     for the license grouping, the Supplier column for the supplier grouping, and the other columns stay.
    /// </summary>
    [Theory]
    [InlineData(SbomReportGrouping.License, "License", "Supplier")]
    [InlineData(SbomReportGrouping.Supplier, "Supplier", "License")]
    public void ReportingSubsystem_Report_GroupedByField_OmitsThatColumn(SbomReportGrouping grouping, string omitted, string kept)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);

        // Act
        var report = Report(document, new SbomReportOptions { GroupBy = grouping, IncludePurl = true });

        // Assert: every header has Name, Version, the kept column and Purl, in that order
        var headers = report.Split('\n').Where(l => l.StartsWith("| Name |", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(headers);
        Assert.All(headers, header => Assert.Equal($"| Name | Version | {kept} | Purl |", header));
        Assert.DoesNotContain($"| {omitted} |", report, StringComparison.Ordinal);
        Assert.DoesNotContain($"{omitted} | Purl", report, StringComparison.Ordinal);

        // Assert: the ungrouped report keeps both columns
        Assert.Contains("| Name | Version | License | Supplier | Purl |", Report(document, new SbomReportOptions { IncludePurl = true }), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that every grouping field removes exactly one column: a field that a future version adds fails here
    ///     until the table writer handles it.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Report_EveryGroupField_OmitsOneColumn()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);
        static int Columns(string report) => report.Split('\n').First(l => l.StartsWith("| Name |", StringComparison.Ordinal)).Count(c => c == '|') - 1;
        var ungrouped = Columns(Report(document));

        // Act / Assert
        foreach (var grouping in Enum.GetValues<SbomReportGrouping>().Where(g => g != SbomReportGrouping.None))
        {
            Assert.Equal(ungrouped - 1, Columns(Report(document, new SbomReportOptions { GroupBy = grouping })));
        }
    }

    /// <summary>
    ///     Proves that the third-party filter removes the first-party project and keeps the third-party components.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Report_ThirdPartyOnly_ExcludesFirstParty()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);

        // Act
        var all = Names(Report(document));
        var thirdParty = Names(Report(document, new SbomReportOptions { ThirdPartyOnly = true }));

        // Assert
        Assert.Contains("Fixture.Core", all);
        Assert.DoesNotContain("Fixture.Core", thirdParty);
        Assert.Contains("Mono.Cecil", thirdParty);
    }

    /// <summary>
    ///     Proves that the options combine independently: transitive dependencies, the build section, grouping and the
    ///     third-party filter together give the union of what each asks for.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Report_OptionCombination_AppliesEachOption()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);

        // Act
        var report = Report(
            document,
            new SbomReportOptions
            {
                Depth = 2,
                GroupBy = SbomReportGrouping.License,
                ThirdPartyOnly = true,
                Dependencies = SbomReportDependencies.All,
                IncludeBuildDependencies = true
            });

        // Assert: the depth, the grouping and the build section apply, and the first-party project is absent
        Assert.StartsWith("## Dependency Report\n", report, StringComparison.Ordinal);
        Assert.Contains("#### MIT", report, StringComparison.Ordinal);
        Assert.Contains("### Build-Time and Development Dependencies", report, StringComparison.Ordinal);
        Assert.Contains("SonarAnalyzer.CSharp", report, StringComparison.Ordinal);
        Assert.DoesNotContain("| Fixture.Core |", report, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the notices list each redistributed component with its license, then the license texts and the
    ///     upstream notices, under the heading depth that the caller gives.
    /// </summary>
    [Fact]
    public void ReportingSubsystem_Notices_CompleteContentAtDepth()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var notices = Notices(ToolDocument(fixture), new SbomNoticesOptions { Depth = 2, Title = "Notices" });

        // Assert: title, component list, license texts and the manifest pointer, in that order, at the given depth
        Assert.StartsWith("## Notices\n", notices, StringComparison.Ordinal);
        var components = notices.IndexOf("### Components", StringComparison.Ordinal);
        var licenses = notices.IndexOf("### License Texts", StringComparison.Ordinal);
        Assert.True(components > 0 && licenses > components);
        Assert.Contains("- **Antlr4.Runtime.Standard**: BSD-3-Clause", notices, StringComparison.Ordinal);
        Assert.Contains("- **Mono.Cecil**: MIT", notices, StringComparison.Ordinal);
        Assert.DoesNotContain("Fixture.Core", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Counts the occurrences of a text.
    /// </summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The value to count.</param>
    /// <returns>The number of non-overlapping occurrences.</returns>
    private static int Occurrences(string text, string value)
    {
        var count = 0;
        for (var at = text.IndexOf(value, StringComparison.Ordinal); at >= 0; at = text.IndexOf(value, at + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
