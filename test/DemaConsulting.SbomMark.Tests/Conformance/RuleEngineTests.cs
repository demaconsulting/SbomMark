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
