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
///     Unit tests of <c>MarkdownReporter</c> (and its helpers <c>ReportGraph</c> and <c>StandardLicenseTexts</c>)
///     through the public report methods of <see cref="SbomDocument"/>.
/// </summary>
public class MarkdownReporterTests
{
    /// <summary>
    ///     Proves that grouping by license splits a section into one table per license expression, in order.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_GroupByLicense_OneTablePerLicense()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { GroupBy = SbomReportGrouping.License });

        // Assert: BSD-3-Clause before MIT, one table each
        Assert.True(report.IndexOf("### BSD-3-Clause", StringComparison.Ordinal) < report.IndexOf("### MIT", StringComparison.Ordinal));
        Assert.Equal(2, report.Split('\n').Count(l => l == "| Name | Version | License | Supplier | Purl |"));
    }

    /// <summary>
    ///     Proves that grouping by supplier names the supplier in each group heading.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_GroupBySupplier_OneTablePerSupplier()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { GroupBy = SbomReportGrouping.Supplier });

        // Assert
        Assert.Contains("### Jb Evain", report, StringComparison.Ordinal);
        Assert.Contains("### Sam Harwell", report, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the third-party filter removes the first-party project from the report.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_ThirdPartyOnly_ExcludesFirstParty()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var names = Names(Report(ToolDocument(fixture), new SbomReportOptions { ThirdPartyOnly = true }));

        // Assert
        Assert.DoesNotContain("Fixture.Core", names);
        Assert.Contains("Mono.Cecil", names);
    }

    /// <summary>
    ///     Proves that a depth outside 1 to 6 is rejected and a custom title is used.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_DepthOutOfRange_Rejected()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);

        // Act / Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => Report(document, new SbomReportOptions { Depth = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Notices(document, new SbomNoticesOptions { Depth = 7 }));
        Assert.StartsWith("# My Title\n", Report(document, new SbomReportOptions { Title = "My Title" }), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a package that redistributes nothing gets a notices document that says so.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_NothingRedistributed_SaysSo()
    {
        // Arrange: a library that only declares a dependency
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);

        // Act
        var notices = Notices(SbomGenerator.Generate(GenerationScenarios.Options(package, assets)).Document);

        // Assert
        Assert.Equal("# Third-Party Notices\n\nThis package does not redistribute any third-party components.\n", notices);
    }

    /// <summary>
    ///     Proves that the output uses LF line endings only, ends with one line feed and is repeatable.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Output_LfOnlyOneFinalNewlineRepeatable()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);
        var report = Report(document, new SbomReportOptions { IncludeBuildDependencies = true, GroupBy = SbomReportGrouping.Supplier });
        var notices = Notices(document);

        // Assert
        foreach (var text in new[] { report, notices })
        {
            Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
            Assert.EndsWith("\n", text, StringComparison.Ordinal);
            Assert.False(text.EndsWith("\n\n", StringComparison.Ordinal));
        }

        Assert.Equal(report, Report(document, new SbomReportOptions { IncludeBuildDependencies = true, GroupBy = SbomReportGrouping.Supplier }));
    }

    /// <summary>
    ///     Proves that the standard text of an SPDX-listed license is available for the common licenses without
    ///     the placeholder copyright line, and unknown licenses have none.
    /// </summary>
    [Fact]
    public void StandardLicenseTexts_Find_CommonLicenses_TextWithoutCopyrightPlaceholder()
    {
        // Act / Assert
        foreach (var id in new[] { "MIT", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause", "ISC" })
        {
            var text = Reporting_StandardLicenseTexts(id);
            Assert.NotNull(text);
            Assert.DoesNotContain("<year>", text, StringComparison.Ordinal);
        }

        Assert.Null(Reporting_StandardLicenseTexts("GPL-2.0-only"));
    }

    /// <summary>
    ///     Finds a standard license text.
    /// </summary>
    /// <param name="id">The license id.</param>
    /// <returns>The text, or null.</returns>
    private static string? Reporting_StandardLicenseTexts(string id) => SbomMark.Reporting.StandardLicenseTexts.Find(id);
}
