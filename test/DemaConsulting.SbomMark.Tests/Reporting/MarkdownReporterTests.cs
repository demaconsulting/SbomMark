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

using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Tests.Generation;
using static DemaConsulting.SbomMark.Tests.Reporting.ReportTestSupport;

namespace DemaConsulting.SbomMark.Tests.Reporting;

/// <summary>
///     Unit tests of <c>MarkdownReporter</c> (and its helpers <c>ReportGraph</c> and <c>StandardLicenseTexts</c>)
///     through the public report methods of <see cref="SbomDocument"/>.
/// </summary>
public partial class MarkdownReporterTests
{
    /// <summary>
    ///     Gets the expression that matches a code span (source generated).
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex("`[^`]*`")]
    private static partial Regex CodeSpan();

    /// <summary>
    ///     Gets the expression that matches the link of a license page (source generated).
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex("<https://spdx\\.org/licenses/[^>]*>")]
    private static partial Regex LicensePageLink();

    /// <summary>
    ///     The SPDX identifiers of the standard license texts that the notices embed.
    /// </summary>
    private static readonly string[] StandardLicenseIds = ["MIT", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause", "ISC"];

    /// <summary>
    ///     Proves that grouping by license splits a section into one table per license expression, in order.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_GroupByLicense_OneTablePerLicense()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { GroupBy = SbomReportGrouping.License });

        // Assert: BSD-3-Clause before MIT, one table each, without the License column that the heading shows
        Assert.True(report.IndexOf("### BSD-3-Clause", StringComparison.Ordinal) < report.IndexOf("### MIT", StringComparison.Ordinal));
        Assert.Equal(2, report.Split('\n').Count(l => l == "| Name | Version | Supplier |"));
    }

    /// <summary>
    ///     Proves that every grouped table has the purl column when the options ask for it, as the last column.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_IncludePurl_GroupedTablesHavePurlColumn()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { GroupBy = SbomReportGrouping.License, IncludePurl = true });

        // Assert: both tables have the column, and a row ends with its purl
        Assert.Equal(2, report.Split('\n').Count(l => l == "| Name | Version | Supplier | Purl |"));
        Assert.Equal(2, report.Split('\n').Count(l => l == "| --- | --- | --- | --- |"));
        Assert.Contains("| Mono.Cecil | 0.11.6 | Jb Evain | `pkg:nuget/Mono.Cecil@0.11.6` |\n", report, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that no grouped table has the purl column by default.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_Default_GroupedTablesHaveNoPurlColumn()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { GroupBy = SbomReportGrouping.Supplier, IncludeBuildDependencies = true });

        // Assert: every table row has three cells, and no purl appears
        var rows = report.Split('\n').Where(l => l.StartsWith("| ", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(rows);
        Assert.DoesNotContain("Purl", report, StringComparison.Ordinal);
        Assert.DoesNotContain("pkg:", report, StringComparison.Ordinal);
        Assert.All(rows, row => Assert.Equal(4, row.Count(c => c == '|')));
    }

    /// <summary>
    ///     Proves that a report grouped by license leaves the License column out of every table, in the shipped and
    ///     the build-time section, and keeps the other columns.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_GroupByLicense_OmitsLicenseColumn()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { GroupBy = SbomReportGrouping.License, IncludeBuildDependencies = true });

        // Assert: no table has a License column; the separator, the header and the rows agree
        var lines = report.Split('\n');
        var headers = lines.Where(l => l.StartsWith("| Name |", StringComparison.Ordinal)).ToList();
        Assert.True(headers.Count >= 2);
        Assert.All(headers, header => Assert.Equal("| Name | Version | Supplier |", header));
        Assert.DoesNotContain(lines, l => l.Contains("License |", StringComparison.Ordinal));
        Assert.Equal(headers.Count, lines.Count(l => l == "| --- | --- | --- |"));
        Assert.Contains("| Mono.Cecil | 0.11.6 | Jb Evain |\n", report, StringComparison.Ordinal);
        Assert.Contains("(build-time)", report, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a report grouped by supplier leaves the Supplier column out of every table, in the shipped and
    ///     the build-time section, and keeps the other columns.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_GroupBySupplier_OmitsSupplierColumn()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { GroupBy = SbomReportGrouping.Supplier, IncludeBuildDependencies = true });

        // Assert
        var lines = report.Split('\n');
        var headers = lines.Where(l => l.StartsWith("| Name |", StringComparison.Ordinal)).ToList();
        Assert.True(headers.Count >= 2);
        Assert.All(headers, header => Assert.Equal("| Name | Version | License |", header));
        Assert.DoesNotContain(lines, l => l.Contains("Supplier |", StringComparison.Ordinal));
        Assert.Equal(headers.Count, lines.Count(l => l == "| --- | --- | --- |"));
        Assert.Contains("| Mono.Cecil | 0.11.6 | MIT |\n", report, StringComparison.Ordinal);
        Assert.Contains("(build-time)", report, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an ungrouped report keeps all four columns, and the purl column as the fifth when asked for.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_NoGrouping_KeepsAllColumns()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var document = ToolDocument(fixture);
        var plain = Report(document, new SbomReportOptions());
        var withPurl = Report(document, new SbomReportOptions { IncludePurl = true });

        // Assert
        Assert.Contains("| Name | Version | License | Supplier |\n| --- | --- | --- | --- |\n", plain, StringComparison.Ordinal);
        Assert.Contains("| Mono.Cecil | 0.11.6 | MIT | Jb Evain |\n", plain, StringComparison.Ordinal);
        Assert.Contains("| Name | Version | License | Supplier | Purl |\n| --- | --- | --- | --- | --- |\n", withPurl, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the purl column stays the last column of a report grouped by supplier.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_GroupBySupplier_IncludePurl_PurlLastColumn()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var report = Report(ToolDocument(fixture), new SbomReportOptions { GroupBy = SbomReportGrouping.Supplier, IncludePurl = true });

        // Assert
        Assert.Contains("| Name | Version | License | Purl |\n| --- | --- | --- | --- |\n", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Supplier |", report, StringComparison.Ordinal);
        Assert.Contains("| Mono.Cecil | 0.11.6 | MIT | `pkg:nuget/Mono.Cecil@0.11.6` |\n", report, StringComparison.Ordinal);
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
    ///     Proves that a NOTICE text that contains code fences cannot terminate the fence of the notices: the
    ///     fence is longer than any backtick run in the text, so the injected Markdown stays inside the block.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_NoticeWithCodeFence_CannotBreakOut()
    {
        // Arrange: a bundled package whose NOTICE closes a fence and then writes a heading
        using var fixture = new PackageFixture();
        const string notice = "before\n```\n# Injected heading\n````\nafter";
        fixture.AddCachedPackage(
            "Fenced.Pkg",
            "1.0.0",
            "<authors>A</authors><license type=\"expression\">Apache-2.0</license>",
            new Dictionary<string, byte[]>
            {
                ["NOTICE.txt"] = PackageFixture.Text(notice),
                ["lib/net10.0/Fenced.Pkg.dll"] = PackageFixture.Binary("fenced"),
            });
        var assets = fixture.Assets("Fixture.Fenced").Package("Fenced.Pkg", "1.0.0", ["lib/net10.0/Fenced.Pkg.dll"], direct: true, suppress: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.fenced.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Fenced", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Fixture.Fenced.dll"] = PackageFixture.Binary("fenced-own"),
                ["lib/net10.0/Fenced.Pkg.dll"] = PackageFixture.Binary("fenced"),
            },
            "Fixture.Fenced.nuspec");

        // Act
        var notices = Notices(SbomGenerator.Generate(GenerationScenarios.Options(package, assets)).Document);

        // Assert: a five-backtick fence encloses the whole text, and the injected heading is inside it
        var lines = notices.Split('\n');
        var open = Array.IndexOf(lines, "`````text");
        Assert.True(open >= 0);
        var close = Array.IndexOf(lines, "`````", open + 1);
        Assert.True(close > open);
        Assert.InRange(Array.IndexOf(lines, "# Injected heading"), open + 1, close - 1);
    }

    /// <summary>
    ///     Proves that the notices print the text that a component carries for a listed license identifier, in place
    ///     of the link to the license list and of the embedded standard text (decisions D77 and D84), for that component
    ///     and with the components that use it, and that the link is still printed for a license without any text.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_ListedLicenseTextOfTheComponent_PrintedInsteadOfLinkAndStandardText()
    {
        // Arrange: a bundled GPL package and a bundled MIT package, as a generated document
        using var fixture = new PackageFixture();
        var document = GplAndMitDocument(fixture);
        // Act: the notices without, then with the texts of the two components in the document
        var without = Notices(document);
        var gpl = document.Model.Components.Values.Single(c => c.Name == "Gpl.Pkg");
        var mit = document.Model.Components.Values.Single(c => c.Name == "Mit.Pkg");
        document.Model.SetLicenseText(gpl, "GPL-2.0-or-later", "GPL text read from the package");
        document.Model.SetLicenseText(mit, "MIT", "MIT text of the package");
        var with = Notices(document);

        // Assert: before, the link and the embedded MIT text
        Assert.Contains("The text of this license is at", without, StringComparison.Ordinal);
        Assert.DoesNotContain("GPL text read from the package", without, StringComparison.Ordinal);
        Assert.Contains("Permission is hereby granted", without, StringComparison.Ordinal);

        // Assert: after, the text of the document wins for both, and the GPL link is gone
        Assert.Contains("GPL text read from the package", with, StringComparison.Ordinal);
        Assert.Contains("MIT text of the package", with, StringComparison.Ordinal);
        Assert.DoesNotContain("The text of this license is at", with, StringComparison.Ordinal);
        Assert.DoesNotContain("Permission is hereby granted", with, StringComparison.Ordinal);
        Assert.Contains("Used by: Gpl.Pkg.", with, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the notices print the standard text, not the text of a component, once the license of the component
    ///     was replaced after the text was set, and for an entry whose hash is not the hash of its text.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_TextOfAReplacedLicenseOrWrongDigest_StandardTextPrinted()
    {
        // Arrange: the GPL and MIT document; the MIT component gets a text and then the Apache-2.0 license, and the GPL
        // component names an entry of the shape with a hash that is not the hash of its text
        using var fixture = new PackageFixture();
        var document = GplAndMitDocument(fixture);
        var gpl = document.Model.Components.Values.Single(c => c.Name == "Gpl.Pkg");
        var mit = document.Model.Components.Values.Single(c => c.Name == "Mit.Pkg");
        document.Model.SetLicenseText(mit, "MIT", "MIT text of the package");
        mit.DeclaredLicense = SbomMark.Model.LicenseValue.Parse("Apache-2.0");
        mit.ConcludedLicense = SbomMark.Model.LicenseValue.Parse("Apache-2.0");
        var wrong = "LicenseRef-sbommark-text-GPL-2.0-or-later-000000000000";
        document.Model.ExtractedLicenses[wrong] = new SbomMark.Model.ExtractedLicense { Id = wrong, Text = "GPL text with a wrong hash" };
        gpl.Properties[SbomMark.Model.SbomModel.LicenseTextProperty] = wrong;

        // Act
        var text = Notices(document);

        // Assert: neither text is printed
        Assert.DoesNotContain("MIT text of the package", text, StringComparison.Ordinal);
        Assert.DoesNotContain("GPL text with a wrong hash", text, StringComparison.Ordinal);
        Assert.Contains("The text of this license is at", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Creates the document of a bundled GPL package and a bundled MIT package.
    /// </summary>
    /// <param name="fixture">The fixture that owns the packages.</param>
    /// <returns>The generated document.</returns>
    private static SbomDocument GplAndMitDocument(PackageFixture fixture)
    {
        fixture.AddCachedPackage(
            "Gpl.Pkg", "1.0.0", "<authors>A</authors><license type=\"expression\">GPL-2.0-or-later</license>",
            new Dictionary<string, byte[]> { ["lib/net10.0/Gpl.Pkg.dll"] = PackageFixture.Binary("gpl") });
        fixture.AddCachedPackage(
            "Mit.Pkg", "1.0.0", "<authors>A</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]> { ["lib/net10.0/Mit.Pkg.dll"] = PackageFixture.Binary("mit") });
        var assets = fixture.Assets("Fixture.Text")
            .Package("Gpl.Pkg", "1.0.0", ["lib/net10.0/Gpl.Pkg.dll"], direct: true)
            .Package("Mit.Pkg", "1.0.0", ["lib/net10.0/Mit.Pkg.dll"], direct: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.text.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Text", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Fixture.Text.dll"] = PackageFixture.Binary("text-own"),
                ["lib/net10.0/Gpl.Pkg.dll"] = PackageFixture.Binary("gpl"),
                ["lib/net10.0/Mit.Pkg.dll"] = PackageFixture.Binary("mit"),
            },
            "Fixture.Text.nuspec");
        return SbomGenerator.Generate(GenerationScenarios.Options(package, assets)).Document;
    }

    /// <summary>
    ///     Proves that a text of the old shape (a text under a bare identifier, which only a document of SbomMark 0.4.0
    ///     produces) is printed once under its identifier, marked as not attributed to a component and without users,
    ///     while the components that use the identifier keep the standard text and are listed with it; and that such a
    ///     text does not replace the text of a component that has its own.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_OldShapeListedLicenseText_PrintedOnceAndNotAttributedToAComponent()
    {
        // Arrange: the GPL and MIT document; the MIT text of the old shape, and a GPL text that the GPL component owns
        using var fixture = new PackageFixture();
        var document = GplAndMitDocument(fixture);
        document.Model.ExtractedLicenses["MIT"] = new SbomMark.Model.ExtractedLicense { Id = "MIT", Text = "Unattributed MIT text" };
        var gpl = document.Model.Components.Values.Single(c => c.Name == "Gpl.Pkg");
        document.Model.SetLicenseText(gpl, "GPL-2.0-or-later", "Own GPL text");

        // Act
        var notices = Notices(document);

        // Assert: the old text once, marked, and without a user; the standard MIT text with its user
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(notices, "Unattributed MIT text"));
        Assert.Contains("MIT (text not attributed to a component)", notices, StringComparison.Ordinal);
        Assert.Contains("Permission is hereby granted", notices, StringComparison.Ordinal);
        Assert.Contains("MIT (Mit.Pkg)", notices, StringComparison.Ordinal);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(notices, "Used by: Mit.Pkg."));

        // Assert: a text of a component that has its own is printed with it
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(notices, "Own GPL text"));
        Assert.Contains("Used by: Gpl.Pkg.", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the fence is three backticks for plain text and longer than any run in the text otherwise.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Fenced_FenceLongerThanAnyBacktickRun()
    {
        // Act / Assert
        Assert.Equal("```text\nplain\n```\n", SbomMark.Reporting.MarkdownReporter.Fenced("plain"));
        Assert.Equal("```text\na `` b\n```\n", SbomMark.Reporting.MarkdownReporter.Fenced("a `` b"));
        Assert.Equal("````text\na ``` b\n````\n", SbomMark.Reporting.MarkdownReporter.Fenced("a ``` b"));
    }

    /// <summary>
    ///     Proves that CRLF and bare CR line endings in untrusted text become LF, so the output is LF-only.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Fenced_CrlfAndCr_NormalizedToLf()
    {
        // Act
        var block = SbomMark.Reporting.MarkdownReporter.Fenced("one\r\ntwo\rthree\nfour");

        // Assert: only line feeds remain
        Assert.DoesNotContain('\r', block);
        Assert.Equal("```text\none\ntwo\nthree\nfour\n```\n", block);
    }

    /// <summary>
    ///     Proves that the standard text of an SPDX-listed license is available for the common licenses without
    ///     the placeholder copyright line, and unknown licenses have none.
    /// </summary>
    [Fact]
    public void StandardLicenseTexts_Find_CommonLicenses_TextWithoutCopyrightPlaceholder()
    {
        // Act / Assert
        foreach (var text in StandardLicenseIds.Select(Reporting_StandardLicenseTexts))
        {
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

    /// <summary>
    ///     A CycloneDX SBOM from an untrusted source: the metadata of one component is crafted to inject Markdown.
    /// </summary>
    private const string HostileSbom = """
        {
          "bomFormat": "CycloneDX",
          "specVersion": "1.6",
          "version": 1,
          "metadata": {
            "component": {
              "type": "application", "bom-ref": "app", "name": "App", "version": "1.0.0",
              "components": [
                {
                  "type": "library",
                  "bom-ref": "evil",
                  "name": "evil|name\n# Injected heading\n- injected item\n[x](javascript:alert(1)) <script>alert(1)</script> ![i](http://evil.example/p.png)",
                  "version": "1.0|`2` <b>",
                  "scope": "required",
                  "supplier": { "name": "<img src=x onerror=alert(1)> *Acme* _Corp_\n## Fake group" },
                  "copyright": "(c) Evil\n\n# Another heading <a href=\"http://evil.example\">click</a>\n1. item",
                  "licenses": [ { "license": { "id": "MIT" } } ]
                }
              ]
            }
          },
          "dependencies": [ { "ref": "app", "dependsOn": [ "evil" ] } ]
        }
        """;

    /// <summary>
    ///     Gets the Markdown metacharacters that are not escaped, outside of fenced code blocks and code spans.
    /// </summary>
    /// <param name="markdown">The Markdown.</param>
    /// <returns>The unescaped brackets and angle brackets that were found.</returns>
    private static List<char> UnescapedMarkup(string markdown)
    {
        var found = new List<char>();
        var fenced = false;
        foreach (var line in markdown.Split('\n'))
        {
            if (line.StartsWith("```", StringComparison.Ordinal))
            {
                fenced = !fenced;
                continue;
            }

            if (fenced)
            {
                continue;
            }

            // The purl code spans and the links of the license pages are the only markup that the reporter writes
            var text = CodeSpan().Replace(line, string.Empty);
            text = LicensePageLink().Replace(text, string.Empty);
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] is '[' or ']' or '<' or '>' && (i == 0 || text[i - 1] != '\\'))
                {
                    found.Add(text[i]);
                }
            }
        }

        return found;
    }

    /// <summary>
    ///     Proves that untrusted component metadata (name, version, supplier) of a foreign SBOM cannot inject Markdown
    ///     into the dependency report: no extra heading, list item, link, image or raw HTML appears, in the table or
    ///     in the group headings, and the injected text is still readable.
    /// </summary>
    [Theory]
    [InlineData(SbomReportGrouping.None)]
    [InlineData(SbomReportGrouping.Supplier)]
    [InlineData(SbomReportGrouping.License)]
    public void MarkdownReporter_Report_HostileMetadata_CannotInjectMarkdown(SbomReportGrouping grouping)
    {
        // Arrange: a foreign SBOM with crafted metadata
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(HostileSbom));
        var document = SbomDocument.Load(stream);

        // Act
        var report = Report(document, new SbomReportOptions { GroupBy = grouping, Dependencies = SbomReportDependencies.All });

        // Assert: the only headings are those of the report (and the group headings, which are single lines)
        var headings = report.Split('\n').Where(l => l.StartsWith('#')).ToList();
        Assert.Equal("# Dependency Report", headings[0]);
        Assert.All(headings, h => Assert.DoesNotContain("Injected", h, StringComparison.Ordinal));
        Assert.DoesNotContain(report.Split('\n'), l => l.StartsWith("- ", StringComparison.Ordinal) || l.StartsWith("1.", StringComparison.Ordinal));
        Assert.Empty(UnescapedMarkup(report));

        // Assert: the only rows are those of the report; the pipes are escaped, and a grouped table has one column less
        var pipes = grouping == SbomReportGrouping.None ? 5 : 4;
        Assert.All(
            report.Split('\n').Where(l => l.StartsWith('|')),
            row => Assert.Equal(pipes, row.Replace("\\|", string.Empty).Count(c => c == '|')));
        Assert.Contains("evil\\|name \\# Injected heading \\- injected item \\[x\\](javascript:alert(1)) \\<script\\>", report, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that untrusted component metadata (name, copyright) cannot inject Markdown into the third-party
    ///     notices: the copyright text is one escaped line of its item, and no heading, link or raw HTML appears.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_HostileMetadata_CannotInjectMarkdown()
    {
        // Arrange: a foreign SBOM with crafted metadata
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(HostileSbom));
        var document = SbomDocument.Load(stream);

        // Act
        var notices = Notices(document);

        // Assert: the only headings are those of the notices, the injected text sits in one list item
        var headings = notices.Split('\n').Where(l => l.StartsWith('#')).ToList();
        Assert.All(headings, h => Assert.DoesNotContain("Injected", h, StringComparison.Ordinal));
        Assert.Empty(UnescapedMarkup(notices));
        var items = notices.Split('\n').Where(l => l.StartsWith("- **", StringComparison.Ordinal)).ToList();
        Assert.Single(items);
        Assert.Contains("\\# Another heading \\<a href=\"http:\\//evil.example\"\\>click\\</a\\> 1\\. item", notices.Replace("\n  ", " "), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an untrusted title cannot add headings: it is rendered as one escaped heading line.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Report_HostileTitle_OneHeadingLine()
    {
        // Arrange
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(HostileSbom));
        var document = SbomDocument.Load(stream);

        // Act
        var report = Report(document, new SbomReportOptions { Title = "Report\n## Fake <b>section</b>" });
        var notices = Notices(document, new SbomNoticesOptions { Title = "Notices\n# Fake" });

        // Assert
        Assert.StartsWith("# Report \\## Fake \\<b\\>section\\</b\\>\n", report, StringComparison.Ordinal);
        Assert.StartsWith("# Notices \\# Fake\n", notices, StringComparison.Ordinal);
    }
}
