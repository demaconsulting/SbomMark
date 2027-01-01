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

using DemaConsulting.SbomMark.Conformance;
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     Unit tests of the upstream data-quality findings of the <see cref="RuleEngine"/> class (decision D69): the
///     findings of a component rule that fails only for components that the detector <c>embedded-sbom</c> alone
///     produced are reported apart, under their own codes and gate, on hand-built models.
/// </summary>
public class UpstreamConformanceTests
{
    /// <summary>The source entry of an upstream SBOM: the package, the format, the path and the identity.</summary>
    private const string Source = "pkg:nuget/Acme.Toolkit@1.2.0 cyclonedx-1.7 _manifest/cyclonedx/bom.cdx.json urn:uuid:3f1c2d4e-5a6b-47c8-9d0e-1f2a3b4c5d6e";

    /// <summary>
    ///     Adds a dependency of the subject that has no supplier and that only an upstream SBOM describes.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="name">The package id.</param>
    /// <param name="detector">The detectors of the component, as the property writes them.</param>
    /// <param name="source">The source entry.</param>
    /// <returns>The component.</returns>
    private static Component AddUpstream(SbomModel model, string name, string detector = GenerationProperties.EmbeddedSbomDetector, string source = Source)
    {
        var component = ConformanceFixtures.AddDependency(model, name, c => c.Supplier = null, true, true);
        component.Properties[GenerationProperties.Detector] = detector;
        component.Properties[GenerationProperties.SourceSbom] = source;
        return component;
    }

    /// <summary>
    ///     Proves that a rule that fails for components that only an upstream SBOM describes gives one SBM7308 warning, not
    ///     the rule code, with the rule and its title, the count and the names, the source SBOM (<c>upstream: purl
    ///     path</c>) and the clause of the rule.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_UpstreamOnlyComponents_ReportedAsSbm7308WithSourceAttribution()
    {
        // Arrange: three components without a supplier that only the upstream SBOM describes
        var model = ConformanceFixtures.ConformantModel();
        foreach (var name in new[] { "Up.One", "Up.Two", "Up.Three" })
        {
            AddUpstream(model, name);
        }

        // Act
        var findings = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);

        // Assert
        var finding = Assert.Single(findings);
        Assert.Equal("SBM7308", finding.Code);
        Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Assert.Equal("NTIA 2021, Data Fields: Supplier Name", finding.Clause);
        Assert.Contains("SBM7001 (Components have no supplier): 3 affected (", finding.Message, StringComparison.Ordinal);
        Assert.All(new[] { "Up.One", "Up.Two", "Up.Three" }, name => Assert.Contains(name, finding.Message, StringComparison.Ordinal));
        Assert.EndsWith("upstream: pkg:nuget/Acme.Toolkit@1.2.0 _manifest/cyclonedx/bom.cdx.json", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(findings, f => f.Code == "SBM7001");
    }

    /// <summary>
    ///     Proves that the sources are listed sorted, three at most, and the others are counted.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_ManySourceSboms_NamesThreeAndCountsTheRest()
    {
        // Arrange: five components, each from another upstream SBOM
        var model = ConformanceFixtures.ConformantModel();
        for (var i = 1; i <= 5; i++)
        {
            AddUpstream(model, $"Up.{i}", source: $"pkg:nuget/Dep.{i}@1.0.0 cyclonedx-1.6 _manifest/x.cdx.json urn:uuid:{i}");
        }

        // Act
        var finding = Assert.Single(RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue));

        // Assert
        Assert.Contains("upstream: pkg:nuget/Dep.1@1.0.0 _manifest/x.cdx.json; pkg:nuget/Dep.2@1.0.0 _manifest/x.cdx.json; pkg:nuget/Dep.3@1.0.0 _manifest/x.cdx.json; and 2 more", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a gap in a component that no upstream SBOM alone describes keeps its rule code in the same run
    ///     that reports the upstream gap apart: the first-party gate stays strict.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_FirstPartyGap_KeepsTheRuleCode()
    {
        // Arrange: one first-party component and one upstream component, both without a supplier
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "First.Party", c => c.Supplier = null, true, true);
        AddUpstream(model, "Up.One");

        // Act
        var findings = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);

        // Assert
        Assert.Equal(["SBM7001", "SBM7308"], findings.Select(f => f.Code));
        Assert.Contains("1 affected (First.Party)", findings[0].Message, StringComparison.Ordinal);
        Assert.Contains("1 affected (Up.One)", findings[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a component that another detector also produced, or that records no detector, has evidence of its
    ///     own, so its findings are first-party.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_MixedDetectors_ComponentIsFirstParty()
    {
        // Arrange: a component from two detectors, and one that names a detector but no source SBOM
        var model = ConformanceFixtures.ConformantModel();
        AddUpstream(model, "Mixed.One", "embedded-sbom,project-assets");
        var withoutSource = AddUpstream(model, "No.Source");
        withoutSource.Properties.Remove(GenerationProperties.SourceSbom);

        // Act
        var finding = Assert.Single(RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue));

        // Assert
        Assert.Equal("SBM7001", finding.Code);
        Assert.Contains("2 affected (Mixed.One, No.Source)", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the setting <c>Error</c> gives SBM7309 with the same message and clause.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_UpstreamError_ReportsSbm7309Errors()
    {
        // Arrange
        var model = ConformanceFixtures.ConformantModel();
        AddUpstream(model, "Up.One");

        // Act
        var warn = Assert.Single(RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue, false, SbomUpstreamConformance.Warn));
        var error = Assert.Single(RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue, false, SbomUpstreamConformance.Error));

        // Assert
        Assert.Equal("SBM7309", error.Code);
        Assert.Equal(SbomSeverity.Error, error.Severity);
        Assert.Equal(warn.Clause, error.Clause);
        Assert.Equal(warn.Message.Split(": ", 2)[1], error.Message.Split(": ", 2)[1]);
    }

    /// <summary>
    ///     Proves that the setting <c>Ignore</c> suppresses the upstream findings, leaves the first-party findings alone,
    ///     and reports one SBM7310 information with the number of findings and the rules.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_UpstreamIgnore_SuppressedWithOneSbm7310()
    {
        // Arrange: two upstream components that fail the supplier rule and the known-unknowns rule, one first-party gap
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "First.Party", c => c.Supplier = null, true, true);
        foreach (var name in new[] { "Up.One", "Up.Two" })
        {
            AddUpstream(model, name).DependencyCompleteness = Completeness.Unknown;
        }

        // Act
        var findings = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue, false, SbomUpstreamConformance.Ignore);

        // Assert
        Assert.Equal(["SBM7001", "SBM7310"], findings.Select(f => f.Code));
        Assert.Equal(SbomSeverity.Info, findings[1].Severity);
        Assert.Contains("4 finding(s) of SBM7001, SBM7008 were not reported", findings[1].Message, StringComparison.Ordinal);
        Assert.Contains("1 affected (First.Party)", findings[0].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that no finding is reported, and no information, when the gap is filled: a supplier that a decoration
    ///     or another detector set is in the final model, so the rule passes.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_UpstreamGapFilledByDecoration_NoFinding()
    {
        // Arrange: the upstream component has the supplier that a decoration states
        var model = ConformanceFixtures.ConformantModel();
        AddUpstream(model, "Up.One").Supplier = new Party { Name = "Decorated Supplier", Source = ValueSource.Decorated };

        // Act / Assert: nothing in any mode
        foreach (var mode in Enum.GetValues<SbomUpstreamConformance>())
        {
            Assert.Empty(RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue, false, mode));
        }
    }

    /// <summary>
    ///     Proves that the detailed evaluation attributes SBM7308 and SBM7309 to the profile of the rule that failed, and
    ///     that SBM7310 (the findings were not reported) is a note that belongs to no profile.
    /// </summary>
    [Fact]
    public void RuleEngine_EvaluateDetailed_UpstreamFindings_AttributedToProfileOrNote()
    {
        // Arrange: an upstream component without a supplier, which only the NTIA profile requires
        var model = ConformanceFixtures.ConformantModel();
        AddUpstream(model, "Up.One");
        string[] profiles = [ConformanceFixtures.Cisa, ConformanceFixtures.Ntia];

        // Act
        var warn = RuleEngine.EvaluateDetailed(model, profiles, int.MaxValue, false, SbomUpstreamConformance.Warn);
        var error = RuleEngine.EvaluateDetailed(model, profiles, int.MaxValue, false, SbomUpstreamConformance.Error);
        var ignore = RuleEngine.EvaluateDetailed(model, profiles, int.MaxValue, false, SbomUpstreamConformance.Ignore);

        // Assert: the finding is the NTIA profile's in both modes that report it, and the note belongs to no profile
        Assert.Empty(warn.Profiles[0].Findings);
        Assert.Equal(["SBM7308"], warn.Profiles[1].Findings.Select(f => f.Code));
        Assert.Empty(warn.Notes);
        Assert.Equal(["SBM7309"], error.Profiles[1].Findings.Select(f => f.Code));
        Assert.All(ignore.Profiles, p => Assert.Empty(p.Findings));
        Assert.Equal(["SBM7310"], ignore.Notes.Select(f => f.Code));
        Assert.Equal(["SBM7310"], ignore.All.Select(f => f.Code));
    }

    /// <summary>
    ///     Proves that the rules about the document as a whole are not affected by the upstream setting.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_DocumentLevelRules_NotAffectedByUpstream()
    {
        // Arrange: a document without a timestamp, and an upstream gap
        var model = ConformanceFixtures.ConformantModel();
        model.Timestamp = null;
        AddUpstream(model, "Up.One");

        // Act
        var codes = Enum.GetValues<SbomUpstreamConformance>()
            .Select(mode => string.Join(",", RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue, false, mode).Select(f => f.Code)))
            .ToList();

        // Assert
        Assert.Equal(["SBM7007,SBM7308", "SBM7007,SBM7309", "SBM7007,SBM7310"], codes);
    }

    /// <summary>
    ///     Proves that the scope of delivery (decision D54) is applied first: an upstream component that does not ship is
    ///     skipped in both passes and counted by SBM7307.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_UpstreamNotShipped_SkippedByScopeAsBefore()
    {
        // Arrange: an upstream component that only a build relationship reaches
        var model = ConformanceFixtures.ConformantModel();
        var tool = ConformanceFixtures.AddDependency(model, "Up.Tool", c => c.Supplier = null, false, true);
        tool.Properties[GenerationProperties.Detector] = GenerationProperties.EmbeddedSbomDetector;
        tool.Properties[GenerationProperties.SourceSbom] = Source;
        CorpusModels.Depend(model, model.Subject!.Key, tool.Key, DependencyScope.Build);

        // Act
        var skipped = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);
        var included = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue, true);

        // Assert
        Assert.Equal(["SBM7307"], skipped.Select(f => f.Code));
        Assert.Equal(["SBM7308"], included.Select(f => f.Code));
    }

    /// <summary>
    ///     Proves that the default of the setting is <c>Warn</c>: the parameter that is left out and the explicit value
    ///     give the same findings, and so does the default of the public options.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_DefaultMode_IsWarn()
    {
        // Arrange
        var model = ConformanceFixtures.ConformantModel();
        AddUpstream(model, "Up.One");

        // Act
        var omitted = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);
        var explicitWarn = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue, false, SbomUpstreamConformance.Warn);

        // Assert
        Assert.Equal(explicitWarn.Select(f => f.Message), omitted.Select(f => f.Message));
        Assert.Equal("SBM7308", Assert.Single(omitted).Code);
        Assert.Equal(SbomUpstreamConformance.Warn, new SbomCheckOptions().UpstreamConformance);
        Assert.Equal(SbomUpstreamConformance.Warn, new SbomGenerationOptions().UpstreamConformance);
    }
}
