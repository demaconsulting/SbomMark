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
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     Unit tests for the NTIA 2021 profile (<c>NtiaProfile</c>).
/// </summary>
public class NtiaProfileTests
{
    /// <summary>
    ///     Gets the codes of the NTIA rules.
    /// </summary>
    public static TheoryData<string> Codes { get; } = new(
        ConformanceFixtures.Defects.Where(d => d.Value.Profile == ConformanceFixtures.Ntia).Select(d => d.Key));

    /// <summary>
    ///     Proves that the conformant sample passes the rule and the sample with one defect fails exactly that rule,
    ///     for each rule SBM7001 to SBM7008.
    /// </summary>
    /// <param name="code">The code of the rule.</param>
    [Theory]
    [MemberData(nameof(Codes))]
    public void NtiaProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule(string code) =>
        ConformanceFixtures.AssertDefectReported(code);

    /// <summary>
    ///     Proves that the profile has exactly the eight rules SBM7001 to SBM7008, each with a fixture pair.
    /// </summary>
    [Fact]
    public void NtiaProfile_Rules_AllEight_HaveFixtures() =>
        Assert.Equal(
            ["SBM7001", "SBM7002", "SBM7003", "SBM7004", "SBM7005", "SBM7006", "SBM7007", "SBM7008"],
            ConformanceFixtures.Defects.Where(d => d.Value.Profile == ConformanceFixtures.Ntia).Select(d => d.Key).ToList());

    /// <summary>
    ///     Proves that a component with an incomplete dependency set, or with listed dependencies, passes the
    ///     known-unknowns rule even when its completeness is unknown.
    /// </summary>
    [Fact]
    public void NtiaProfile_KnownUnknowns_IncompleteOrListedDependencies_Pass()
    {
        // Arrange: one component with an incomplete set, and one with an unknown set but a listed dependency
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Incomplete.One", c => c.DependencyCompleteness = Completeness.Incomplete, true, true);
        var listed = ConformanceFixtures.AddDependency(model, "Listed.One", c => c.DependencyCompleteness = Completeness.Unknown, true, true);
        var good = model.Components.Keys.First(k => k.Contains("good.dependency", StringComparison.Ordinal));
        CorpusModels.Depend(model, listed.Key, good, DependencyScope.Runtime);

        // Act: check NTIA
        var findings = ConformanceFixtures.Check(model, ConformanceFixtures.Ntia);

        // Assert: nothing is reported
        Assert.Empty(findings);
    }

    /// <summary>
    ///     Proves that a component that only build or development relationships reach is exempt from the supplier and
    ///     known-unknowns rules, and that the same component as a runtime dependency is not.
    /// </summary>
    [Fact]
    public void NtiaProfile_BuildOnlyComponent_NoSupplierOrCompletenessRequired()
    {
        // Arrange: an analyzer from the SBOM of another tool, with no supplier and unknown dependencies, as a build tool
        // and as a runtime dependency
        static void Anonymous(Component c)
        {
            c.Supplier = null;
            c.DependencyCompleteness = Completeness.Unknown;
        }

        var buildOnly = ConformanceFixtures.ConformantModel();
        var analyzer = ConformanceFixtures.AddDependency(buildOnly, "Analyzer.One", Anonymous, false, true);
        CorpusModels.Depend(buildOnly, buildOnly.Subject!.Key, analyzer.Key, DependencyScope.Build);
        var shipped = ConformanceFixtures.ConformantModel();
        var runtime = ConformanceFixtures.AddDependency(shipped, "Analyzer.One", Anonymous, false, true);
        CorpusModels.Depend(shipped, shipped.Subject!.Key, runtime.Key, DependencyScope.Runtime);

        // Act
        var buildFindings = ConformanceFixtures.Check(buildOnly, ConformanceFixtures.Ntia);
        var runtimeFindings = ConformanceFixtures.Check(shipped, ConformanceFixtures.Ntia);

        // Assert: nothing for the build tool, both rules for the shipped component
        Assert.Empty(buildFindings);
        Assert.Equal(["SBM7001", "SBM7008"], runtimeFindings.Select(f => f.Code).ToList());
    }

    /// <summary>
    ///     Proves that the subject is never build-only: another component depends on it with the scope build and it has
    ///     no supplier, and it is still reported by the supplier rule.
    /// </summary>
    [Fact]
    public void NtiaProfile_SubjectWithBuildEdgeToIt_NotBuildOnly()
    {
        // Arrange: the subject has no supplier and unknown dependencies, and a component depends on it with a build scope
        var model = ConformanceFixtures.ConformantModel();
        var subject = model.Subject!;
        subject.Supplier = null;
        subject.DependencyCompleteness = Completeness.Unknown;
        var tool = ConformanceFixtures.AddDependency(model, "Tool.One", _ => { }, true, true);
        CorpusModels.Depend(model, tool.Key, subject.Key, DependencyScope.Build);
        model.Relationships.RemoveAll(r => r.From == subject.Key && r.To == tool.Key);

        // Act
        var codes = ConformanceFixtures.Check(model, ConformanceFixtures.Ntia).Select(f => f.Code).ToList();

        // Assert
        Assert.Contains("SBM7001", codes);
    }

    /// <summary>
    ///     Proves that a component that the subject contains, and that nothing depends on, counts as included.
    /// </summary>
    [Fact]
    public void NtiaProfile_Relationship_ContainedComponent_CountsAsIncluded()
    {
        // Arrange: a component that the subject contains
        var model = ConformanceFixtures.ConformantModel();
        var bundled = ConformanceFixtures.AddDependency(model, "Bundled.One", _ => { }, false, true);
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, bundled.Key));

        // Act: check NTIA
        var findings = ConformanceFixtures.Check(model, ConformanceFixtures.Ntia);

        // Assert: the contains relationship includes it
        Assert.Empty(findings);
    }
}
