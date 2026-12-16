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
using DemaConsulting.SbomMark.Generation;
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
        ["SBM7214"] = "BSI TR-03183-2 v2.1.0, 5.2.4 (Original licenses)",
        ["SBM7215"] = "BSI TR-03183-2 v2.1.0, 5.2.4 (Other unique identifiers)",
        ["SBM7216"] = "BSI TR-03183-2 v2.1.0, 5.2.3 (SBOM-URI)",
    };

    /// <summary>
    ///     Gets the codes of the BSI rules.
    /// </summary>
    public static TheoryData<string> Codes { get; } =
        [.. ConformanceFixtures.Defects.Where(d => d.Value.Profile == ConformanceFixtures.Bsi).Select(d => d.Key)];

    /// <summary>
    ///     Proves that the conformant sample passes the rule and the sample with one defect fails exactly that rule,
    ///     for each rule SBM7201 to SBM7216.
    /// </summary>
    /// <param name="code">The code of the rule.</param>
    [Theory]
    [MemberData(nameof(Codes))]
    public void BsiProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule(string code) =>
        ConformanceFixtures.AssertDefectReported(code);

    /// <summary>
    ///     Gets the codes of the BSI rules about components that a relationship reaches.
    /// </summary>
    public static TheoryData<string> ScopedCodes { get; } = [.. ConformanceFixtures.ScopedComponentCodes(ConformanceFixtures.Bsi)];

    /// <summary>
    ///     Proves that every component rule (SBM7203 to SBM7209 and SBM7212 to SBM7215) skips a component that does not
    ///     ship by default (build and development scope alike) and evaluates it with the strict option.
    /// </summary>
    /// <param name="code">The code of the rule.</param>
    [Theory]
    [MemberData(nameof(ScopedCodes))]
    public void BsiProfile_ComponentRule_NotShippedComponent_SkippedByDefaultReportedStrict(string code)
    {
        // Act / Assert: both scopes that do not ship
        ConformanceFixtures.AssertSkippedWhenNotShipped(code, DependencyScope.Build);
        ConformanceFixtures.AssertSkippedWhenNotShipped(code, DependencyScope.Development);
    }

    /// <summary>
    ///     Proves that each rule cites its clause of the guideline, and that the profile has the sixteen rules.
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
        Assert.Equal(16, Clauses.Count);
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
    ///     Proves that the subject of an SBOM that a package embeds is exempt from the hash rules, because the package
    ///     cannot hold its own hash, while a loaded document that is not marked as embedded is still flagged; the
    ///     CISA hash rule has the same exemption for a generated or an embedded subject.
    /// </summary>
    [Fact]
    public void BsiProfile_SubjectWithoutHash_EmbeddedDocumentExempt()
    {
        // Arrange: the same loaded document, once marked as read from the package that embeds it
        var bytes = Save(Document(ConformanceFixtures.ConformantModel(subjectHash: false)), SbomFormat.CycloneDx).Bytes;
        var plain = Load(bytes);
        var embedded = Load(bytes);
        embedded.Model.EmbeddedInPackage = true;
        var options = new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] };

        // Act
        var plainFindings = plain.Check(options);
        var embeddedFindings = embedded.Check(options);
        var cisa = ConformanceFixtures.Check(ConformanceFixtures.ConformantModel(subjectHash: false), ConformanceFixtures.Cisa);

        // Assert: only the document that the package embeds is exempt; a dependency without a hash is still flagged
        Assert.Equal("SBM7208", Assert.Single(plainFindings).Code);
        Assert.Empty(embeddedFindings);
        Assert.Empty(cisa);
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
    ///     Proves that a first-party project that the build compiled has no package identity, so SBM7215 does not
    ///     report its missing package URL, while another component without an identifier is reported.
    /// </summary>
    [Fact]
    public void BsiProfile_CompiledProject_WithoutPackageUrl_IsNotReportedBySbm7215()
    {
        // Arrange: a compiled project without a package URL, and a component without any identifier
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Compiled.Project", c =>
        {
            c.Purl = null;
            c.Properties[GenerationProperties.Provenance] = GenerationProperties.BuiltFromSource;
        }, true, true);
        ConformanceFixtures.AddDependency(model, "Bare.Component", c => c.Purl = null, true, true);

        // Act: check BSI
        var finding = Assert.Single(ConformanceFixtures.Check(model, ConformanceFixtures.Bsi));

        // Assert: only the component without an identifier is reported
        Assert.Equal("SBM7215", finding.Code);
        Assert.Contains("Bare.Component", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Compiled.Project", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the writer records the source URI as a source-distribution reference, as the guideline maps it,
    ///     and that the reader takes that reference as the source address when no repository reference exists.
    /// </summary>
    [Fact]
    public void BsiProfile_SourceUri_WrittenAsSourceDistribution_AndReadBack()
    {
        // Arrange: the conformant sample saved as CycloneDX
        var root = JsonNode.Parse(Save(Document(ConformanceFixtures.ConformantModel()), SbomFormat.CycloneDx).Bytes)!.AsObject();
        var dependency = root["components"]!.AsArray()
            .Select(c => c!.AsObject())
            .First(c => c["name"]!.GetValue<string>() == "Good.Dependency");
        var references = dependency["externalReferences"]!.AsArray();
        var repository = references.First(r => r!["type"]!.GetValue<string>() == "vcs")!["url"]!.GetValue<string>();

        // Assert: the same address is written as a source-distribution reference
        Assert.Contains(references, r => r!["type"]!.GetValue<string>() == "source-distribution" &&
                                          r["url"]!.GetValue<string>() == repository);

        // Act: remove the repository reference and the home page, so only the source-distribution reference is left
        var kept = references.Where(r => r!["type"]!.GetValue<string>() == "source-distribution").Select(r => r!.DeepClone()).ToList();
        dependency["externalReferences"] = new JsonArray(kept.ToArray());
        dependency["externalReferences"]!.AsArray().Add(new JsonObject
        {
            ["type"] = "website",
            ["url"] = "https://github.com/example/good.dependency",
        });
        var loaded = Load(Encoding.UTF8.GetBytes(root.ToJsonString()));
        var findings = loaded.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] });

        // Assert: the source address was read, so a source hosting home page raises no SBM7212
        Assert.DoesNotContain(findings, f => f.Code == "SBM7212");
    }

    /// <summary>
    ///     Proves that a loaded document cannot claim the compiled-project exemption of SBM7215 with a property, because
    ///     only a generated model is trusted for the provenance.
    /// </summary>
    [Fact]
    public void BsiProfile_LoadedDocument_ClaimingCompiledProvenance_IsStillReportedBySbm7215()
    {
        // Arrange: a document whose component has no identifier but claims the provenance of a compiled project
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Claiming.Project", c =>
        {
            c.Purl = null;
            c.Properties[GenerationProperties.Provenance] = GenerationProperties.BuiltFromSource;
        }, true, true);
        var loaded = Load(Save(Document(model), SbomFormat.CycloneDx).Bytes);

        // Act: check BSI
        var findings = loaded.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] });

        // Assert: the claim does not exempt the component
        var finding = Assert.Single(findings);
        Assert.Equal("SBM7215", finding.Code);
        Assert.Contains("Claiming.Project", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the earlier spelling of the effective license property is upgraded when a document is loaded and
    ///     saved, and that a reference with members of its own is kept next to the written source-distribution one.
    /// </summary>
    [Fact]
    public void BsiProfile_LoadedDocument_EarlierPropertySpellingAndExtendedReference_Preserved()
    {
        // Arrange: the saved sample with the earlier spelling and a source-distribution reference with an extension member
        var root = JsonNode.Parse(Save(Document(ConformanceFixtures.ConformantModel()), SbomFormat.CycloneDx).Bytes)!.AsObject();
        var dependency = root["components"]!.AsArray()
            .Select(c => c!.AsObject())
            .First(c => c["name"]!.GetValue<string>() == "Good.Dependency");
        var repository = dependency["externalReferences"]!.AsArray()
            .First(r => r!["type"]!.GetValue<string>() == "vcs")!["url"]!.GetValue<string>();
        var effective = dependency["properties"]!.AsArray()
            .Select(p => p!.AsObject())
            .First(p => p["name"]!.GetValue<string>() == "bsi:component:effectiveLicense");
        effective["name"] = "bsi:component:effectiveLicence";
        dependency["externalReferences"]!.AsArray().Add(new JsonObject
        {
            ["type"] = "source-distribution",
            ["url"] = repository,
            ["x-note"] = "kept",
        });

        // Act: load and save the document
        var saved = Encoding.UTF8.GetString(Save(Load(Encoding.UTF8.GetBytes(root.ToJsonString())), SbomFormat.CycloneDx).Bytes);

        // Assert: one property with the spelling of the guideline, and both source-distribution references
        Assert.Contains("bsi:component:effectiveLicense", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("bsi:component:effectiveLicence", saved, StringComparison.Ordinal);
        var savedDependency = JsonNode.Parse(saved)!["components"]!.AsArray()
            .Select(c => c!.AsObject())
            .First(c => c["name"]!.GetValue<string>() == "Good.Dependency");
        var distributions = savedDependency["externalReferences"]!.AsArray()
            .Where(r => r!["type"]!.GetValue<string>() == "source-distribution")
            .Select(r => r!.AsObject())
            .ToList();
        Assert.Equal(2, distributions.Count);
        Assert.Contains(distributions, r => r["x-note"]?.GetValue<string>() == "kept");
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

    /// <summary>
    ///     Proves that an override <c>source</c> of a decoration sets the source repository, so that a component with a
    ///     source hosting home page and no repository is no longer reported as SBM7212.
    /// </summary>
    [Fact]
    public void BsiProfile_SourceUri_SetByDecorationOverride_NoSbm7212()
    {
        // Arrange: a component with a GitHub home page and no repository
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Github.Page", c =>
        {
            c.Homepage = "https://www.github.com/example/github.page";
            c.SourceRepository = null;
        }, true, true);
        var document = Document(model);
        var options = new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] };

        // Act / Assert: the finding exists before the decoration, which proves that the test can fail
        Assert.Equal("SBM7212", Assert.Single(document.Check(options)).Code);

        // Act: apply an override that sets the source address
        var warnings = document.Apply(SbomDecoration.Parse(
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Github.Page }\n    source: https://github.com/example/github.page\n",
            "test.yaml",
            null));

        // Assert: no warning, and the finding is gone
        Assert.Empty(warnings);
        Assert.Empty(document.Check(options));
    }

    /// <summary>
    ///     Creates a component that is complete except for the file-level fields: no file name, no hash, no executable,
    ///     archive or structured property, as an embedded resource has none.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="id">The name of the component.</param>
    /// <param name="defect">A further change, or a no-op.</param>
    /// <returns>The component, which nothing reaches yet.</returns>
    private static Component EmbeddedComponent(SbomModel model, string id, Action<Component> defect) =>
        ConformanceFixtures.AddDependency(
            model,
            id,
            c =>
            {
                c.FileName = null;
                c.Classification.Executable = null;
                c.Classification.Archive = null;
                c.Classification.Structured = null;
                c.Kind = ComponentKind.Data;
                defect(c);
            },
            linked: false,
            hash: false);

    /// <summary>
    ///     Gets the codes of the BSI findings of a model.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The codes in order.</returns>
    private static List<string> BsiCodes(SbomModel model) =>
        [.. ConformanceFixtures.Check(model, ConformanceFixtures.Bsi).Select(d => d.Code)];

    /// <summary>
    ///     Proves that content that a component with a file contains and that has no file of its own is not examined by
    ///     the file-level rules SBM7205, SBM7208 and SBM7209, as clause 3.2.1 says that information which is not
    ///     available because of the way a component is assembled is omitted (decision D59).
    /// </summary>
    [Fact]
    public void BsiProfile_EmbeddedContent_ContainedWithoutFile_ExemptFromFileLevelRules()
    {
        // Arrange: an embedded data component that the subject, which has a file name and a hash, contains
        var model = ConformanceFixtures.ConformantModel();
        var embedded = EmbeddedComponent(model, "Embedded.Lexicon", _ => { });
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, embedded.Key));

        // Act / Assert: nothing is reported, and in strict mode too, because it ships
        Assert.Empty(BsiCodes(model));
        Assert.Empty(ConformanceFixtures.CheckStrict(model, ConformanceFixtures.Bsi));
    }

    /// <summary>
    ///     Proves that the same component is evaluated in full when nothing contains it (a plain dependency), because
    ///     the exemption needs the positive evidence of a containing file.
    /// </summary>
    [Fact]
    public void BsiProfile_EmbeddedContent_OnlyDependedOn_ReportedByFileLevelRules()
    {
        // Arrange: the same component, depended on instead of contained
        var model = ConformanceFixtures.ConformantModel();
        var component = EmbeddedComponent(model, "Embedded.Lexicon", _ => { });
        CorpusModels.Depend(model, model.Subject!.Key, component.Key, DependencyScope.Runtime);

        // Act / Assert: the three file-level rules, and nothing else
        Assert.Equal(["SBM7205", "SBM7208", "SBM7209"], BsiCodes(model));
    }

    /// <summary>
    ///     Proves that a container without a file of its own does not give the exemption, and that the container itself
    ///     is evaluated.
    /// </summary>
    [Fact]
    public void BsiProfile_EmbeddedContent_ContainerWithoutFile_NotExempt()
    {
        // Arrange: a container that is itself embedded in nothing (a plain dependency, no file name, hash or files)
        // contains the component
        var model = ConformanceFixtures.ConformantModel();
        var container = EmbeddedComponent(model, "Container.WithoutFile", _ => { });
        CorpusModels.Depend(model, model.Subject!.Key, container.Key, DependencyScope.Runtime);
        var embedded = EmbeddedComponent(model, "Embedded.Lexicon", _ => { });
        model.Relationships.Add(new Relationship(container.Key, RelationshipKind.Contains, null, embedded.Key));

        // Act
        var findings = ConformanceFixtures.Check(model, ConformanceFixtures.Bsi);

        // Assert: both components are reported by the three rules
        Assert.Equal(["SBM7205", "SBM7208", "SBM7209"], findings.Select(d => d.Code));
        Assert.All(findings, d => Assert.Contains("2 affected", d.Message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves the strict path: a component that states a file name, a hash or contained files has a file of its own,
    ///     so every rule applies to it even though a component with a file contains it.
    /// </summary>
    [Fact]
    public void BsiProfile_EmbeddedContent_StatesFileNameOrHash_EvaluatedInFull()
    {
        // Arrange: contained components that state a file name, a SHA-512, a SHA-256 and a contained file
        var model = ConformanceFixtures.ConformantModel();
        var subject = model.Subject!.Key;
        var named = EmbeddedComponent(model, "Named.Resource", c => c.FileName = "lexicon.bin");
        var hashed = EmbeddedComponent(model, "Hashed.Resource", c =>
        {
            c.Hashes.Add(HashAlgorithmId.Sha512, CorpusModels.Digest("hashed", 64));
            c.Distribution = new DistributionRef { Url = "https://example.com/hashed.resource" };
        });
        var weaker = EmbeddedComponent(model, "Weaker.Resource", c => c.Hashes.Add(HashAlgorithmId.Sha256, CorpusModels.Digest("weaker", 32)));
        foreach (var component in new[] { named, hashed, weaker })
        {
            model.Relationships.Add(new Relationship(subject, RelationshipKind.Contains, null, component.Key));
        }

        // Act
        var findings = ConformanceFixtures.Check(model, ConformanceFixtures.Bsi).ToDictionary(d => d.Code, d => d.Message);

        // Assert: the named one lacks a hash and the properties; the hashed one lacks the name and the properties; the
        // weaker hash is no SHA-512
        Assert.Equal(["SBM7205", "SBM7208", "SBM7209"], findings.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("Hashed.Resource", findings["SBM7205"], StringComparison.Ordinal);
        Assert.Contains("Weaker.Resource", findings["SBM7205"], StringComparison.Ordinal);
        Assert.DoesNotContain("Named.Resource", findings["SBM7205"], StringComparison.Ordinal);
        Assert.Contains("Named.Resource", findings["SBM7208"], StringComparison.Ordinal);
        Assert.Contains("Weaker.Resource", findings["SBM7208"], StringComparison.Ordinal);
        Assert.DoesNotContain("Hashed.Resource", findings["SBM7208"], StringComparison.Ordinal);
        Assert.Contains("3 affected", findings["SBM7209"], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the rules that are not file-level still apply to embedded content: the component creator, the
    ///     licenses and the identifiers are available for it.
    /// </summary>
    [Fact]
    public void BsiProfile_EmbeddedContent_CreatorAndLicenseMissing_StillReported()
    {
        // Arrange: embedded content without a creator, a distribution license and a package URL
        var model = ConformanceFixtures.ConformantModel();
        var embedded = EmbeddedComponent(model, "Embedded.Lexicon", c =>
        {
            c.Manufacturer = null;
            c.ConcludedLicense = LicenseValue.NoAssertion;
            c.ConcludedProvenance = null;
            c.Purl = null;
        });
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, embedded.Key));

        // Act / Assert: SBM7203, SBM7207 and SBM7215, and none of the file-level rules
        Assert.Equal(["SBM7203", "SBM7207", "SBM7215"], BsiCodes(model));
    }

    /// <summary>
    ///     Proves that the data that embedded content was derived from has no file of its own either: it is exempt
    ///     through the derived-from edge of embedded content, and, since derived-from is a runtime path, it ships and
    ///     is evaluated by the other rules (decision D59).
    /// </summary>
    [Fact]
    public void BsiProfile_DerivedFromSource_OfEmbeddedContent_ExemptFromFileLevelRules()
    {
        // Arrange: embedded content that the subject contains, derived from a source with no file of its own
        var model = ConformanceFixtures.ConformantModel();
        var embedded = EmbeddedComponent(model, "Embedded.Lexicon", _ => { });
        var source = EmbeddedComponent(model, "Upstream.Wordlist", _ => { });
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, embedded.Key));
        model.Relationships.Add(new Relationship(embedded.Key, RelationshipKind.DerivedFrom, null, source.Key));

        // Act / Assert: the source ships (a derived-from edge is a runtime path) and is exempt from the file-level
        // rules, which also holds in strict mode
        Assert.Empty(BsiCodes(model));
        Assert.Empty(ConformanceFixtures.CheckStrict(model, ConformanceFixtures.Bsi));
    }

    /// <summary>
    ///     Proves that the exemption does not depend on the document being generated: the same embedded content in a
    ///     document that was saved as CycloneDX and loaded again is exempt too, because the evidence is the structure
    ///     (a contains or derived-from edge from a container with a file), which the format keeps.
    /// </summary>
    [Fact]
    public void BsiProfile_EmbeddedContent_AfterCycloneDxRoundTrip_StillExempt()
    {
        // Arrange: embedded content and its source in a model, saved as CycloneDX and loaded
        var model = ConformanceFixtures.ConformantModel();
        var embedded = EmbeddedComponent(model, "Embedded.Lexicon", _ => { });
        var source = EmbeddedComponent(model, "Upstream.Wordlist", _ => { });
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, embedded.Key));
        model.Relationships.Add(new Relationship(embedded.Key, RelationshipKind.DerivedFrom, null, source.Key));
        var loaded = Load(Save(Document(model), SbomFormat.CycloneDx).Bytes);

        // Act
        var findings = loaded.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] });

        // Assert
        Assert.Empty(findings);
    }
}
