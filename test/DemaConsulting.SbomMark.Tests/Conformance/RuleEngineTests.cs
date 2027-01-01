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
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     Unit tests for the <see cref="RuleEngine"/> class.
/// </summary>
public class RuleEngineTests
{
    /// <summary>
    ///     Builds a model in which twelve components have no supplier, so that one NTIA rule fails for each of them.
    /// </summary>
    /// <returns>The model.</returns>
    private static SbomModel ManyFailures()
    {
        var model = ConformanceFixtures.ConformantModel();
        for (var i = 1; i <= 12; i++)
        {
            ConformanceFixtures.AddDependency(model, $"Anonymous.{i:D2}", c => c.Supplier = null, true, true);
        }

        return model;
    }

    /// <summary>
    ///     Proves that a rule that fails for twelve components gives one diagnostic with the count and five examples
    ///     at generation, and the whole list in a check.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_TwelveFailures_OneDiagnosticWithCountAndExamples()
    {
        // Arrange: twelve components without a supplier
        var model = ManyFailures();

        // Act: evaluate for generation (five examples) and for a check (all)
        var generation = RuleEngine.EvaluateForGeneration(model, [ConformanceFixtures.Ntia]);
        var check = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);

        // Assert: one diagnostic per rule; the generation message names five and counts the rest
        var finding = Assert.Single(generation);
        Assert.Equal("SBM7001", finding.Code);
        Assert.Contains("12 affected (Anonymous.01, Anonymous.02, Anonymous.03, Anonymous.04, Anonymous.05, and 7 more)", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Anonymous.12", Assert.Single(check).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that profile names are matched without regard to letter case, repeated names count once, and the
    ///     findings of several profiles are ordered by code.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_SeveralProfiles_OrderedByCodeAndDeduplicated()
    {
        // Arrange: a model that fails a BSI, an NTIA and a CISA rule
        var model = ConformanceFixtures.ConformantModel();
        model.Timestamp = null;
        model.Creation.Tools.Clear();

        // Act: evaluate the profiles in reverse order, with a repeated name in another letter case
        var findings = RuleEngine.Evaluate(model, ["BSI-TR-03183-2", "cisa-2025", "ntia-2021", "bsi-tr-03183-2"], int.MaxValue);

        // Assert: one finding per failed rule, in code order
        Assert.Equal(["SBM7007", "SBM7103", "SBM7202"], findings.Select(f => f.Code));
    }

    /// <summary>
    ///     Proves that the detailed evaluation attributes each finding to the profile of its rule, lists every profile in
    ///     the order given (a profile that passes has an empty list), and flattens to the diagnostics that the plain
    ///     evaluation returns, in the same order.
    /// </summary>
    [Fact]
    public void RuleEngine_EvaluateDetailed_SeveralProfiles_FindingsAttributedToTheirProfile()
    {
        // Arrange: a model that fails one BSI, one NTIA and one CISA rule, and a profile order that is not alphabetical
        var model = ConformanceFixtures.ConformantModel();
        model.Timestamp = null;
        model.Creation.Tools.Clear();
        string[] profiles = ["BSI-TR-03183-2", "cisa-2025", "ntia-2021", "bsi-tr-03183-2"];

        // Act
        var detailed = RuleEngine.EvaluateDetailed(model, profiles, int.MaxValue);
        var flat = RuleEngine.Evaluate(model, profiles, int.MaxValue);

        // Assert: each profile has its own finding, the notes are empty, and the flat list is the plain result
        Assert.Equal(["bsi-tr-03183-2", "cisa-2025", "ntia-2021"], detailed.Profiles.Select(p => p.Profile));
        Assert.Equal(["SBM7202"], detailed.Profiles[0].Findings.Select(f => f.Code));
        Assert.Equal(["SBM7103"], detailed.Profiles[1].Findings.Select(f => f.Code));
        Assert.Equal(["SBM7007"], detailed.Profiles[2].Findings.Select(f => f.Code));
        Assert.Empty(detailed.Notes);
        Assert.Equal(flat.Select(f => (f.Code, f.Message)), detailed.All.Select(f => (f.Code, f.Message)));
        Assert.Same(detailed.All[0], detailed.Profiles[2].Findings[0]);
    }

    /// <summary>
    ///     Proves that a profile without findings is listed with an empty list, and that SBM7307, which belongs to no single
    ///     profile, is a note and in no profile.
    /// </summary>
    [Fact]
    public void RuleEngine_EvaluateDetailed_SkippedComponents_NoteBelongsToNoProfile()
    {
        // Arrange: build-only components and a document that otherwise conforms
        var model = ConformanceFixtures.ConformantModel();
        AddDefectiveScoped(model, "Analyzer.01", DependencyScope.Build);

        // Act
        var detailed = RuleEngine.EvaluateForGenerationDetailed(model, RuleEngine.ProfileNames);

        // Assert
        Assert.Equal(RuleEngine.ProfileNames, detailed.Profiles.Select(p => p.Profile));
        Assert.All(detailed.Profiles, p => Assert.Empty(p.Findings));
        Assert.Equal("SBM7307", Assert.Single(detailed.Notes).Code);
        Assert.Equal("SBM7307", Assert.Single(detailed.All).Code);
    }

    /// <summary>
    ///     Proves that no profile gives an empty evaluation and that an unknown profile is still SBM7306.
    /// </summary>
    [Fact]
    public void RuleEngine_EvaluateDetailed_NoProfile_IsEmptyAndUnknownProfileThrows()
    {
        // Arrange
        var model = ConformanceFixtures.ConformantModel();

        // Act
        var none = RuleEngine.EvaluateDetailed(model, [], int.MaxValue);
        var unknown = Assert.Throws<SbomException>(() => RuleEngine.EvaluateDetailed(model, ["pci-dss"], int.MaxValue));

        // Assert
        Assert.Empty(none.Profiles);
        Assert.Empty(none.Notes);
        Assert.Empty(none.All);
        Assert.Equal("SBM7306", Assert.Single(unknown.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that an unknown or empty profile name is rejected with SBM7306, and that no profile gives no finding.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_UnknownProfile_ThrowsSbm7306()
    {
        // Arrange: the conformant model
        var model = ConformanceFixtures.ConformantModel();

        // Act: evaluate an unknown profile, an empty name, and no profile
        var unknown = Assert.Throws<SbomException>(() => RuleEngine.Evaluate(model, ["pci-dss"], int.MaxValue));
        var empty = Assert.Throws<SbomException>(() => RuleEngine.Evaluate(model, [" "], int.MaxValue));
        var none = RuleEngine.Evaluate(model, [], int.MaxValue);

        // Assert: SBM7306 names the profile and the known ones
        var diagnostic = Assert.Single(unknown.Diagnostics);
        Assert.Equal("SBM7306", diagnostic.Code);
        Assert.Contains("'pci-dss'", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("bsi-tr-03183-2", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("SBM7306", Assert.Single(empty.Diagnostics).Code);
        Assert.Empty(none);
    }

    /// <summary>
    ///     Adds a build-only component that fails one rule of each profile (no supplier, no license, no creator).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="id">The package id.</param>
    /// <param name="scope">The scope of the depends-on relationship from the subject.</param>
    /// <returns>The component.</returns>
    private static Component AddDefectiveScoped(SbomModel model, string id, DependencyScope scope) =>
        ConformanceFixtures.AddScoped(model, id, c =>
        {
            c.Supplier = null;
            c.Manufacturer = null;
            c.DeclaredLicense = LicenseValue.NoAssertion;
            c.ConcludedLicense = LicenseValue.NoAssertion;
            c.ConcludedProvenance = null;
        }, scope);

    /// <summary>
    ///     Proves that the component rules of every profile skip a component that does not ship and report one
    ///     information for it, and that the strict option evaluates it.
    /// </summary>
    /// <param name="profile">The profile name.</param>
    /// <param name="code">The code of one rule of the profile that the component fails.</param>
    [Theory]
    [InlineData(ConformanceFixtures.Ntia, "SBM7001")]
    [InlineData(ConformanceFixtures.Cisa, "SBM7102")]
    [InlineData(ConformanceFixtures.Bsi, "SBM7203")]
    public void RuleEngine_Evaluate_BuildOnlyComponent_SkippedByComponentRulesOfEveryProfile(string profile, string code)
    {
        // Arrange: a build-only analyzer that fails a rule of each profile
        var model = ConformanceFixtures.ConformantModel();
        AddDefectiveScoped(model, "Analyzer.One", DependencyScope.Build);

        // Act
        var skipped = RuleEngine.Evaluate(model, [profile], int.MaxValue);
        var strict = RuleEngine.Evaluate(model, [profile], int.MaxValue, includeExcluded: true);

        // Assert: skipped by default, with the information; evaluated with the strict option, without it
        Assert.Equal(["SBM7307"], skipped.Select(f => f.Code));
        Assert.Contains(strict, f => f.Code == code && f.Message.Contains("Analyzer.One", StringComparison.Ordinal));
        Assert.DoesNotContain(strict, f => f.Code == "SBM7307");
    }

    /// <summary>
    ///     Proves that the strict option reports no SBM7307 and evaluates every listed component.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_IncludeExcluded_EvaluatesBuildOnlyComponent()
    {
        // Arrange: two build-only components with defects
        var model = ConformanceFixtures.ConformantModel();
        AddDefectiveScoped(model, "Analyzer.One", DependencyScope.Build);
        AddDefectiveScoped(model, "Analyzer.Two", DependencyScope.Development);

        // Act
        var findings = RuleEngine.Evaluate(model, RuleEngine.ProfileNames, int.MaxValue, includeExcluded: true);

        // Assert: both are named by the rules, and nothing was skipped
        Assert.DoesNotContain(findings, f => f.Code == "SBM7307");
        var supplier = Assert.Single(findings, f => f.Code == "SBM7001");
        Assert.Contains("2 affected (Analyzer.One, Analyzer.Two)", supplier.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the information gives the count and at most five names, in order, and is not a warning.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_Skipped_OneInfoWithCountAndNames()
    {
        // Arrange: seven build-only components and a document that otherwise conforms
        var model = ConformanceFixtures.ConformantModel();
        for (var i = 1; i <= 7; i++)
        {
            AddDefectiveScoped(model, $"Analyzer.{i:D2}", i % 2 == 0 ? DependencyScope.Development : DependencyScope.Build);
        }

        // Act: a check lists every name of a rule, but the information names five
        var findings = RuleEngine.Evaluate(model, RuleEngine.ProfileNames, int.MaxValue);

        // Assert: nothing but one information
        var information = Assert.Single(findings);
        Assert.Equal("SBM7307", information.Code);
        Assert.Equal(SbomSeverity.Info, information.Severity);
        Assert.Contains("7 skipped (Analyzer.01, Analyzer.02, Analyzer.03, Analyzer.04, Analyzer.05, and 2 more)", information.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a model in which every component ships gives no information.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_NothingSkipped_NoInfo()
    {
        // Arrange: the conformant model, whose dependency is a runtime dependency
        var model = ConformanceFixtures.ConformantModel();

        // Act
        var findings = RuleEngine.Evaluate(model, RuleEngine.ProfileNames, int.MaxValue);

        // Assert
        Assert.Empty(findings);
    }

    /// <summary>
    ///     Proves that the rules about the document as a whole are not affected by the scope of delivery.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_DocumentRules_UnaffectedByScope()
    {
        // Arrange: a document without timestamp, and a build-only component
        var model = ConformanceFixtures.ConformantModel();
        model.Timestamp = null;
        AddDefectiveScoped(model, "Analyzer.One", DependencyScope.Build);

        // Act
        var skipped = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia, ConformanceFixtures.Bsi], int.MaxValue);
        var strict = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia, ConformanceFixtures.Bsi], int.MaxValue, includeExcluded: true);

        // Assert: the timestamp rules report in both modes
        Assert.Equal(["SBM7007", "SBM7202", "SBM7307"], skipped.Select(f => f.Code));
        Assert.Equal(["SBM7001", "SBM7007", "SBM7202", "SBM7203", "SBM7207", "SBM7214"], strict.Select(f => f.Code));
    }

    /// <summary>
    ///     Proves that a component that anything contains, that a runtime relationship also reaches, or that nothing
    ///     reaches ships, and that the subject is never skipped.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_ContainedMixedScopeOrUnreachedComponent_NotSkipped()
    {
        // Arrange: a component with a build edge that the subject also contains, one with a build and a runtime edge
        // from different sources, one that nothing reaches, and a subject with a build edge to it
        var model = ConformanceFixtures.ConformantModel();
        var good = model.Components.Values.Single(c => c.Name == "Good.Dependency");
        var contained = AddDefectiveScoped(model, "Contained.One", DependencyScope.Build);
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, contained.Key));
        var mixed = AddDefectiveScoped(model, "Mixed.One", DependencyScope.Build);
        CorpusModels.Depend(model, good.Key, mixed.Key, DependencyScope.Runtime);
        ConformanceFixtures.AddDefective(model, c => c.Supplier = null, linked: false);
        model.Subject.Supplier = null;
        var tool = ConformanceFixtures.AddDependency(model, "Tool.One", _ => { }, linked: false, hash: true);
        CorpusModels.Depend(model, tool.Key, model.Subject.Key, DependencyScope.Build);

        // Act
        var findings = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);

        // Assert: all four are evaluated, and nothing is skipped
        Assert.DoesNotContain(findings, f => f.Code == "SBM7307");
        var supplier = Assert.Single(findings, f => f.Code == "SBM7001");
        Assert.Contains("Contained.One", supplier.Message, StringComparison.Ordinal);
        Assert.Contains("Mixed.One", supplier.Message, StringComparison.Ordinal);
        Assert.Contains(ConformanceFixtures.DefectName, supplier.Message, StringComparison.Ordinal);
        Assert.Contains("4 affected", supplier.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds a conformant model with a build tool that the subject reaches by a build edge, and a library that
    ///     only the build tool needs at run time; both lack a supplier.
    /// </summary>
    /// <param name="tool">The build tool.</param>
    /// <param name="library">The library of the build tool.</param>
    /// <returns>The model.</returns>
    private static SbomModel WithBuildToolLibrary(out Component tool, out Component library)
    {
        var model = ConformanceFixtures.ConformantModel();
        tool = AddDefectiveScoped(model, "Build.Tool", DependencyScope.Build);
        library = ConformanceFixtures.AddDependency(model, "Tool.Library", c => c.Supplier = null, linked: false, hash: true);
        CorpusModels.Depend(model, tool.Key, library.Key, DependencyScope.Runtime);
        return model;
    }

    /// <summary>
    ///     Proves that a runtime dependency that only a build tool reaches does not ship, so the component rules skip
    ///     both and the strict option evaluates both.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_RuntimeDependencyOfBuildTool_SkippedAndStrictEvaluates()
    {
        // Arrange: subject -> tool (build), tool -> library (runtime)
        var model = WithBuildToolLibrary(out var tool, out var library);

        // Act
        var skipped = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);
        var strict = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue, includeExcluded: true);

        // Assert: both are skipped by default; strict evaluates both and reports no information
        var information = Assert.Single(skipped);
        Assert.Equal("SBM7307", information.Code);
        Assert.Contains("2 skipped (Build.Tool, Tool.Library)", information.Message, StringComparison.Ordinal);
        Assert.Equal([tool.Key, library.Key], RuleText.NotShipped(model).Order(StringComparer.Ordinal));
        var supplier = Assert.Single(strict);
        Assert.Equal("SBM7001", supplier.Code);
        Assert.Contains("2 affected (Build.Tool, Tool.Library)", supplier.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a component that one runtime path also reaches ships although a build tool needs it as well.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_DiamondWithOneRuntimePath_LibraryShips()
    {
        // Arrange: subject -> tool (build) -> library, and subject -> middle (runtime) -> library
        var model = WithBuildToolLibrary(out var tool, out var library);
        var middle = ConformanceFixtures.AddDependency(model, "Middle.One", _ => { }, linked: true, hash: true);
        CorpusModels.Depend(model, middle.Key, library.Key, DependencyScope.Runtime);

        // Act
        var findings = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);

        // Assert: only the tool is skipped, and the library without a supplier is reported
        Assert.Equal([tool.Key], RuleText.NotShipped(model));
        var supplier = Assert.Single(findings, f => f.Code == "SBM7001");
        Assert.Contains("1 affected (Tool.Library)", supplier.Message, StringComparison.Ordinal);
        Assert.Contains("1 skipped (Build.Tool)", Assert.Single(findings, f => f.Code == "SBM7307").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the subject is never skipped, whatever reaches it, and that its own defects are evaluated.
    /// </summary>
    [Fact]
    public void RuleEngine_NotShipped_SubjectReachedOnlyByBuildEdges_NeverSkipped()
    {
        // Arrange: a tool and a library reach the subject by build edges, the subject reaches itself, and it lacks a
        // supplier
        var model = WithBuildToolLibrary(out _, out var library);
        var subject = model.Subject!;
        CorpusModels.Depend(model, library.Key, subject.Key, DependencyScope.Build);
        CorpusModels.Depend(model, subject.Key, subject.Key, DependencyScope.Build);
        subject.Supplier = null;

        // Act
        var findings = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);

        // Assert: the subject is not in the set and the rule reports it
        Assert.DoesNotContain(subject.Key, RuleText.NotShipped(model));
        Assert.Contains("Demo.Good", Assert.Single(findings, f => f.Code == "SBM7001").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the traversal ends on cycles, whether the cycle is reached by a runtime path or only through a
    ///     build tool, and gives the right result for both.
    /// </summary>
    [Fact]
    public void RuleEngine_NotShipped_Cycles_TerminateWithCorrectResult()
    {
        // Arrange: a cycle that the subject reaches (and that leads back to it), and a cycle that only the build tool reaches
        var model = ConformanceFixtures.ConformantModel();
        var shippedOne = ConformanceFixtures.AddDependency(model, "Shipped.One", _ => { }, linked: true, hash: true);
        var shippedTwo = ConformanceFixtures.AddDependency(model, "Shipped.Two", _ => { }, linked: false, hash: true);
        CorpusModels.Depend(model, shippedOne.Key, shippedTwo.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, shippedTwo.Key, shippedOne.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, shippedTwo.Key, model.Subject!.Key, DependencyScope.Runtime);
        var tool = AddDefectiveScoped(model, "Build.Tool", DependencyScope.Build);
        var cycleOne = ConformanceFixtures.AddDependency(model, "Cycle.One", _ => { }, linked: false, hash: true);
        var cycleTwo = ConformanceFixtures.AddDependency(model, "Cycle.Two", _ => { }, linked: false, hash: true);
        CorpusModels.Depend(model, tool.Key, cycleOne.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, cycleOne.Key, cycleTwo.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, cycleTwo.Key, cycleOne.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, cycleTwo.Key, tool.Key, DependencyScope.Runtime);

        // Act
        var notShipped = RuleText.NotShipped(model);

        // Assert: the tool and the cycle behind it do not ship; the cycle of the subject does
        Assert.Equal([tool.Key, cycleOne.Key, cycleTwo.Key], notShipped.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that a component that no root reaches by any path, such as a runtime cycle that nothing reaches, is
    ///     evaluated because skipping requires positive evidence, while a cycle that hangs off a build tool and that
    ///     only the build edge reaches is skipped.
    /// </summary>
    [Fact]
    public void RuleEngine_NotShipped_UnreachedCycle_Evaluated()
    {
        // Arrange: a runtime cycle with a runtime dependency that no root reaches, and a build tool whose cycle only
        // the build edge reaches
        var model = ConformanceFixtures.ConformantModel();
        var lostOne = ConformanceFixtures.AddDependency(model, "Lost.One", _ => { }, linked: false, hash: true);
        var lostTwo = ConformanceFixtures.AddDependency(model, "Lost.Two", _ => { }, linked: false, hash: true);
        var lostLeaf = ConformanceFixtures.AddDependency(model, "Lost.Leaf", _ => { }, linked: false, hash: true);
        CorpusModels.Depend(model, lostOne.Key, lostTwo.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, lostTwo.Key, lostOne.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, lostTwo.Key, lostLeaf.Key, DependencyScope.Runtime);
        var tool = AddDefectiveScoped(model, "Build.Tool", DependencyScope.Build);
        var hung = ConformanceFixtures.AddDependency(model, "Hung.One", _ => { }, linked: false, hash: true);
        CorpusModels.Depend(model, tool.Key, hung.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, hung.Key, tool.Key, DependencyScope.Runtime);

        // Act
        var notShipped = RuleText.NotShipped(model);

        // Assert: only what the roots reach through a build path is skipped
        Assert.Equal([tool.Key, hung.Key], notShipped.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that a document without relationships skips nothing, because every component is a root.
    /// </summary>
    [Fact]
    public void RuleEngine_NotShipped_FlatDocumentWithoutRelationships_NothingSkipped()
    {
        // Arrange: a subject and two more components, with no relationship at all
        var model = CorpusModels.NewGenerated("Demo.Flat", "1.0.0");
        CorpusModels.AddPackage(model, "Flat.One", "1.0.0", "Flat Supplier");
        CorpusModels.AddPackage(model, "Flat.Two", "1.0.0", "Flat Supplier");

        // Act
        var findings = RuleEngine.Evaluate(model, [ConformanceFixtures.Ntia], int.MaxValue);

        // Assert: nothing is skipped and the components are evaluated
        Assert.Empty(RuleText.NotShipped(model));
        Assert.DoesNotContain(findings, f => f.Code == "SBM7307");
        Assert.Contains("2 affected (Flat.One, Flat.Two)", Assert.Single(findings, f => f.Code == "SBM7005").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a component ships when a component that ships contains it, and does not when only a component
    ///     that does not ship contains it.
    /// </summary>
    [Fact]
    public void RuleEngine_NotShipped_ContainedByShippedOrBuildTool_FollowsTheContainer()
    {
        // Arrange: the subject contains one component, and a build tool contains another
        var model = ConformanceFixtures.ConformantModel();
        var part = ConformanceFixtures.AddDependency(model, "Part.One", _ => { }, linked: false, hash: true);
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, part.Key));
        var tool = AddDefectiveScoped(model, "Build.Tool", DependencyScope.Build);
        var inner = ConformanceFixtures.AddDependency(model, "Tool.Inner", _ => { }, linked: false, hash: true);
        model.Relationships.Add(new Relationship(tool.Key, RelationshipKind.Contains, null, inner.Key));

        // Act / Assert
        Assert.Equal([tool.Key, inner.Key], RuleText.NotShipped(model).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that an SPDX document that BSI evaluates only for its format has nothing skipped and no information,
    ///     while the NTIA profile of the same document skips the build tool.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_SpdxBsi_FormatRuleOnly_NoInfo()
    {
        // Arrange: a document with a build-only component saved as SPDX and loaded
        var model = ConformanceFixtures.ConformantModel();
        AddDefectiveScoped(model, "Analyzer.One", DependencyScope.Build);
        var loaded = TestSupport.Load(TestSupport.Save(TestSupport.Document(model), SbomFormat.Spdx).Bytes);

        // Act
        var bsi = loaded.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] });
        var ntia = loaded.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Ntia] });

        // Assert: only the format finding for BSI; the information for NTIA
        Assert.Equal(["SBM7210"], bsi.Select(f => f.Code));
        Assert.Equal(["SBM7307"], ntia.Select(f => f.Code));
    }

    /// <summary>
    ///     Proves that evaluation does not modify the model.
    /// </summary>
    [Fact]
    public void RuleEngine_Evaluate_Model_NotModified()
    {
        // Arrange: a deficient model and its revision digest
        var model = ManyFailures();
        ModelOrdering.Canonicalize(model);
        var before = RevisionDigest.Compute(model);

        // Act: evaluate every profile
        RuleEngine.Evaluate(model, RuleEngine.ProfileNames, int.MaxValue);

        // Assert: the digest is unchanged
        Assert.Equal(before, RevisionDigest.Compute(model));
    }
}
