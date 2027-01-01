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
using DemaConsulting.SbomMark.Tests.Conformance;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;
using static DemaConsulting.SbomMark.Tests.Formats.FormatsTestSupport;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Round-trip tests of the dependency completeness through both writers and both readers (decision D20,
///     GitHub issue #97).
/// </summary>
public class CompletenessRoundTripTests
{
    /// <summary>
    ///     Gets the three completeness states, each without and with a dependency of the component: the state, whether
    ///     the component has a dependency, and the state that the SPDX reader gives back.
    /// </summary>
    /// <remarks>
    ///     SPDX has no statement for "the listed dependencies are of unknown completeness": a component with listed
    ///     dependencies and no statement is what the known-unknowns convention reads as complete (clause 11.1), so the
    ///     one cell that SPDX cannot hold is unknown with a dependency.
    /// </remarks>
    public static TheoryData<string, bool, string> States { get; } = new()
    {
        { "Complete", false, "Complete" },
        { "Complete", true, "Complete" },
        { "Incomplete", false, "Incomplete" },
        { "Incomplete", true, "Incomplete" },
        { "Unknown", false, "Unknown" },
        { "Unknown", true, "Complete" },
    };

    /// <summary>
    ///     Proves that CycloneDX gives every state back as written, that SPDX does the same except for an unknown
    ///     component with a dependency, and that the known-unknowns rule of NTIA 2021 (SBM7008) gives the same findings
    ///     for both formats.
    /// </summary>
    /// <param name="stateName">The completeness of the component.</param>
    /// <param name="withDependency">True when the component has a dependency of its own.</param>
    /// <param name="spdxStateName">The completeness that the SPDX reader gives back.</param>
    [Theory]
    [MemberData(nameof(States))]
    public void CompletenessRoundTrip_ThreeStates_AgreeInBothFormats(string stateName, bool withDependency, string spdxStateName)
    {
        // Arrange: a subject with complete dependencies, the component under test, a complete leaf that states NONE in
        // SPDX, and the dependency of the component when it has one
        var state = Enum.Parse<Completeness>(stateName);
        var spdxState = Enum.Parse<Completeness>(spdxStateName);
        var model = CorpusModels.NewGenerated("Demo.App", "1.0.0");
        model.Subject!.DependencyCompleteness = Completeness.Complete;
        var native = CorpusModels.AddPackage(model, "Native", "1.0.0", "Upstream Project");
        native.DependencyCompleteness = state;
        var other = CorpusModels.AddPackage(model, "Other", "1.0.0", "Upstream Project");
        other.DependencyCompleteness = Completeness.Complete;
        CorpusModels.Depend(model, model.Subject.Key, native.Key, DependencyScope.Runtime);
        CorpusModels.Depend(model, model.Subject.Key, other.Key, DependencyScope.Runtime);
        if (withDependency)
        {
            CorpusModels.Depend(model, native.Key, other.Key, DependencyScope.Runtime);
        }

        // Act: write both formats and read them back
        var (cdxModel, _) = ReadCycloneDx(WriteCycloneDx(model).Root.GetRawText());
        var (spdxModel, _) = ReadSpdx(WriteSpdx(model).Root.GetRawText());

        // Assert: the states that the readers give back
        Assert.Equal(state, CompletenessOf(cdxModel, "Native"));
        Assert.Equal(spdxState, CompletenessOf(spdxModel, "Native"));

        // Assert: the known-unknowns finding is the same for both formats, and is given exactly for an unknown
        // component without a dependency
        var cdxFindings = ConformanceFixtures.Check(cdxModel, ConformanceFixtures.Ntia).Where(f => f.Code == "SBM7008").ToList();
        var spdxFindings = ConformanceFixtures.Check(spdxModel, ConformanceFixtures.Ntia).Where(f => f.Code == "SBM7008").ToList();
        Assert.Equal(cdxFindings.Select(f => f.Message), spdxFindings.Select(f => f.Message));
        Assert.Equal(state == Completeness.Unknown && !withDependency, cdxFindings.Count > 0);
    }

    /// <summary>
    ///     Proves that the SPDX writer states DEPENDS_ON NOASSERTION for a component whose dependencies are incomplete
    ///     whether or not it has dependencies, and nothing for one whose dependencies are unknown.
    /// </summary>
    /// <param name="stateName">The completeness of the component.</param>
    /// <param name="withDependency">True when the component has a dependency of its own.</param>
    /// <param name="spdxStateName">Not used: the states of the reader are proved by the round trip.</param>
    [Theory]
    [MemberData(nameof(States))]
    public void CompletenessRoundTrip_SpdxWriter_NoAssertionOnlyForIncomplete(string stateName, bool withDependency, string spdxStateName)
    {
        // Arrange: a subject and a component of the state, with a dependency when asked
        _ = spdxStateName;
        var state = Enum.Parse<Completeness>(stateName);
        var model = CorpusModels.NewGenerated("Demo.App", "1.0.0");
        var native = CorpusModels.AddPackage(model, "Native", "1.0.0", "Upstream Project");
        native.DependencyCompleteness = state;
        var other = CorpusModels.AddPackage(model, "Other", "1.0.0", "Upstream Project");
        CorpusModels.Depend(model, model.Subject!.Key, native.Key, DependencyScope.Runtime);
        if (withDependency)
        {
            CorpusModels.Depend(model, native.Key, other.Key, DependencyScope.Runtime);
        }

        // Act: write the SPDX
        var root = WriteSpdx(model).Root;
        var id = Text(SpdxPackage(root, "Native"), "SPDXID");

        // Assert: NOASSERTION only for incomplete dependencies
        Assert.Equal(
            state == Completeness.Incomplete ? 1 : 0,
            SpdxRelationships(root, id, "DEPENDS_ON", "NOASSERTION").Count);
    }

    /// <summary>
    ///     Gets the dependency completeness of the component with a name.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="name">The component name.</param>
    /// <returns>The completeness.</returns>
    private static Completeness CompletenessOf(SbomModel model, string name) =>
        model.Components.Values.Single(c => c.Name == name).DependencyCompleteness;
}
