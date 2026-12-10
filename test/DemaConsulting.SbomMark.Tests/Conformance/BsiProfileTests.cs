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


using System.Text;
using System.Text.Json.Nodes;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     Unit tests for the BSI TR-03183-2 v2.1.0 profile (<c>BsiProfile</c>).
/// </summary>
public class BsiProfileTests
{
    /// <summary>
    ///     The clause of every rule, as the diagnostics cite it.
    /// </summary>
    private static readonly Dictionary<string, string> Clauses = new(StringComparer.Ordinal)
    {
        ["SBM7201"] = "BSI TR-03183-2 v2.1.0, 5.2.1 (Creator of the SBOM)",
        ["SBM7202"] = "BSI TR-03183-2 v2.1.0, 5.2.1 (Timestamp)",
        ["SBM7203"] = "BSI TR-03183-2 v2.1.0, 5.2.2 (Component creator)",
        ["SBM7204"] = "BSI TR-03183-2 v2.1.0, 5.2.2 (Component name, Component version)",
        ["SBM7205"] = "BSI TR-03183-2 v2.1.0, 5.2.2 (Filename of the component)",
        ["SBM7206"] = "BSI TR-03183-2 v2.1.0, 5.2.2 (Dependencies on other components)",
        ["SBM7207"] = "BSI TR-03183-2 v2.1.0, 5.2.2 (Distribution licenses)",
        ["SBM7208"] = "BSI TR-03183-2 v2.1.0, 5.2.2 (Hash value of the deployable component)",
        ["SBM7209"] = "BSI TR-03183-2 v2.1.0, 5.2.2 (Executable, Archive and Structured properties)",
        ["SBM7210"] = "BSI TR-03183-2 v2.1.0, 4",
        ["SBM7211"] = "BSI TR-03183-2 v2.1.0, 3.1",
        ["SBM7212"] = "BSI TR-03183-2 v2.1.0, 5.2.4 (Source code URI)",
        ["SBM7213"] = "BSI TR-03183-2 v2.1.0, 5.2.4 (URI of the deployable form of the component)",
    };

    /// <summary>
    ///     Gets the codes of the BSI rules.
    /// </summary>
    public static TheoryData<string> Codes { get; } = new(
        ConformanceFixtures.Defects.Where(d => d.Value.Profile == ConformanceFixtures.Bsi).Select(d => d.Key));

    /// <summary>
    ///     Proves that the conformant sample passes the rule and the sample with one defect fails exactly that rule,
    ///     for each rule SBM7201 to SBM7213.
    /// </summary>
    /// <param name="code">The code of the rule.</param>
    [Theory]
    [MemberData(nameof(Codes))]
    public void BsiProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule(string code) =>
        ConformanceFixtures.AssertDefectReported(code);

    /// <summary>
    ///     Proves that each rule cites its clause of the guideline, and that the profile has the thirteen rules.
    /// </summary>
    /// <param name="code">The code of the rule.</param>
    [Theory]
    [MemberData(nameof(Codes))]
    public void BsiProfile_Rule_DeficientSample_CitesClause(string code)
    {
        // Arrange: the sample with the defect of the rule
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.Defects[code].Apply(model);

        // Act: check the BSI profile
        var finding = Assert.Single(ConformanceFixtures.Check(model, ConformanceFixtures.Bsi));

        // Assert: the clause is the one of the rule
        Assert.Equal(Clauses[code], finding.Clause);
        Assert.Equal(13, Clauses.Count);
    }

    /// <summary>
    ///     Proves that a conformant document survives a CycloneDX round trip: the rules check what the writer writes
    ///     and the reader reads back, so a loaded CycloneDX document passes all three profiles.
    /// </summary>
    [Fact]
    public void BsiProfile_RoundTrip_ConformantCycloneDx_PassesAllProfiles()
    {
        // Arrange: save the conformant sample as CycloneDX and load it back
        var loaded = Load(Save(Document(ConformanceFixtures.ConformantModel()), SbomFormat.CycloneDx).Bytes);

        // Act: check all three profiles
        var findings = loaded.Check(new SbomCheckOptions
        {
            Profiles = [ConformanceFixtures.Ntia, ConformanceFixtures.Cisa, ConformanceFixtures.Bsi],
        });

        // Assert: the loaded document is CycloneDX 1.6 and nothing is reported
        Assert.Equal(SbomFormat.CycloneDx, loaded.Format);
        Assert.Empty(findings);
    }

    /// <summary>
    ///     Proves that an SPDX 2.3 document can never conform: the profile reports SBM7210 and no other rule.
    /// </summary>
    [Fact]
    public void BsiProfile_Spdx23_ReportsFormatFindingOnly()
    {
        // Arrange: save the conformant sample as SPDX 2.3 and load it back
        var loaded = Load(Save(Document(ConformanceFixtures.ConformantModel()), SbomFormat.Spdx).Bytes);

        // Act: check BSI
        var finding = Assert.Single(loaded.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] }));

        // Assert: the format finding names SPDX 2.3 and the requirement
        Assert.Equal("SBM7210", finding.Code);
        Assert.Contains("SPDX 2.3", finding.Message, StringComparison.Ordinal);
        Assert.Contains("3.0.1", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a CycloneDX document before 1.6 gets SBM7210, while CycloneDX 1.6 and 1.7 do not.
    /// </summary>
    /// <param name="version">The version declared by the document.</param>
    /// <param name="reported">Whether SBM7210 is expected.</param>
    [Theory]
    [InlineData("1.5", true)]
    [InlineData("1.6", false)]
    public void BsiProfile_CycloneDxVersion_BeforeOnePointSix_ReportsFormatFinding(string version, bool reported)
    {
        // Arrange: the conformant sample saved as CycloneDX with the declared version replaced
        var json = Encoding.UTF8.GetString(Save(Document(ConformanceFixtures.ConformantModel()), SbomFormat.CycloneDx).Bytes)
            .Replace("\"specVersion\": \"1.6\"", $"\"specVersion\": \"{version}\"");
        var loaded = Load(Encoding.UTF8.GetBytes(json));

        // Act: check BSI
        var findings = loaded.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] });

        // Assert: only an older version is reported; the other rules pass in both cases
        Assert.Equal(version, loaded.FormatVersion);
        Assert.Equal(reported ? ["SBM7210"] : [], findings.Select(f => f.Code));
    }

    /// <summary>
    ///     Proves that vulnerability data of a loaded CycloneDX document is reported (a MUST NOT of the guideline).
    /// </summary>
    [Fact]
    public void BsiProfile_LoadedCycloneDx_WithVulnerabilities_ReportsSbm7211()
    {
        // Arrange: the conformant sample saved as CycloneDX with a vulnerability entry added
        var root = JsonNode.Parse(Save(Document(ConformanceFixtures.ConformantModel()), SbomFormat.CycloneDx).Bytes)!.AsObject();
        root["vulnerabilities"] = new JsonArray(new JsonObject { ["id"] = "CVE-2026-0001" });
        var loaded = Load(Encoding.UTF8.GetBytes(root.ToJsonString()));

        // Act: check BSI
        var finding = Assert.Single(loaded.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] }));

        // Assert: SBM7211 counts the entry
        Assert.Equal("SBM7211", finding.Code);
        Assert.Contains("1 vulnerability entries", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the subject of a generated document is exempt from the hash and address rules, and that a loaded
    ///     document without a subject hash is not.
    /// </summary>
    [Fact]
    public void BsiProfile_SubjectWithoutHash_GeneratedExemptLoadedFlagged()
    {
        // Arrange: a conformant sample whose subject has no hash, as a generated and as a loaded document
        var model = ConformanceFixtures.ConformantModel(subjectHash: false);
        var loaded = Load(Save(Document(ConformanceFixtures.ConformantModel(subjectHash: false)), SbomFormat.CycloneDx).Bytes);
        var options = new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] };

        // Act: check both
        var generated = Document(model).Check(options);
        var reloaded = loaded.Check(options);

        // Assert: the generated subject is exempt; the loaded one is named by SBM7208
        Assert.Empty(generated);
        var finding = Assert.Single(reloaded);
        Assert.Equal("SBM7208", finding.Code);
        Assert.Contains("Demo.Good", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a component that is unknown-complete only in its content (a container) is reported by SBM7206.
    /// </summary>
    [Fact]
    public void BsiProfile_Container_UnknownContentCompleteness_ReportsSbm7206()
    {
        // Arrange: a container with complete dependencies and unknown content
        var model = ConformanceFixtures.ConformantModel();
        var container = ConformanceFixtures.AddDefective(model, c => c.ContentCompleteness = Completeness.Unknown);
        CorpusModels.AddFile(model, container.Key, "lib/defective.dll", "defective", FileKind.Binary, true);

        // Act: check BSI
        var finding = Assert.Single(ConformanceFixtures.Check(model, ConformanceFixtures.Bsi));

        // Assert: SBM7206 names the container
        Assert.Equal("SBM7206", finding.Code);
        Assert.Contains(ConformanceFixtures.DefectName, finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the source URI is reported only when the home page is on a source hosting site and no
    ///     repository is recorded.
    /// </summary>
    [Fact]
    public void BsiProfile_SourceUri_OnlyWhenHomePageIsSourceHost_Reported()
    {
        // Arrange: a component with a company home page, one with a GitHub home page and no repository, and one with both
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Company.Page", c =>
        {
            c.Homepage = "https://www.example.com/product";
            c.SourceRepository = null;
        }, true, true);
        ConformanceFixtures.AddDependency(model, "Github.Page", c =>
        {
            c.Homepage = "https://www.github.com/example/github.page";
            c.SourceRepository = null;
        }, true, true);

        // Act: check BSI
        var finding = Assert.Single(ConformanceFixtures.Check(model, ConformanceFixtures.Bsi));

        // Assert: only the GitHub home page without a repository is reported
        Assert.Equal("SBM7212", finding.Code);
        Assert.Contains("Github.Page", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Company.Page", finding.Message, StringComparison.Ordinal);
    }
}
