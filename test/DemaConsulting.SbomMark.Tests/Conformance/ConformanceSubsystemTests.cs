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
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     Subsystem tests of the Conformance subsystem: the rule engine, the NTIA, CISA and BSI profiles and the license
///     policy working together on good and deficient sample SBOMs.
/// </summary>
public class ConformanceSubsystemTests
{
    /// <summary>
    ///     Gets the rule codes of a profile that have a fixture pair.
    /// </summary>
    /// <param name="profile">The profile name.</param>
    /// <returns>The codes.</returns>
    private static IEnumerable<string> CodesOf(string profile) =>
        ConformanceFixtures.Defects.Where(d => d.Value.Profile == profile).Select(d => d.Key);

    /// <summary>
    ///     Proves that each of the thirteen BSI rules passes the conformant sample, fails the sample with its defect,
    ///     and cites its clause.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_BsiRules_EveryRule_PositiveAndNegativeFixture()
    {
        // Act / Assert: the thirteen rules SBM7201 to SBM7213 each have a fixture pair
        var codes = CodesOf(ConformanceFixtures.Bsi).ToList();
        Assert.Equal(13, codes.Count);
        foreach (var code in codes)
        {
            ConformanceFixtures.AssertDefectReported(code);
        }
    }

    /// <summary>
    ///     Proves that each of the eight NTIA 2021 rules (including known unknowns) and the four CISA 2025 draft rules
    ///     passes the conformant sample and fails the sample with its defect.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_NtiaCisaRules_EveryRule_PositiveAndNegativeFixture()
    {
        // Act / Assert: the twelve rules each have a fixture pair
        var codes = CodesOf(ConformanceFixtures.Ntia).Concat(CodesOf(ConformanceFixtures.Cisa)).ToList();
        Assert.Equal(12, codes.Count);
        foreach (var code in codes)
        {
            ConformanceFixtures.AssertDefectReported(code);
        }
    }

    /// <summary>
    ///     Proves that a model that fails several rules for twelve components each gives one diagnostic per failed rule
    ///     at generation, with the count and at most five names.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_ManyFailures_OneDiagnosticPerRule()
    {
        // Arrange: twelve components without a supplier, a hash and a license
        var model = ConformanceFixtures.ConformantModel();
        for (var i = 1; i <= 12; i++)
        {
            ConformanceFixtures.AddDependency(model, $"Bare.{i:D2}", c =>
            {
                c.Supplier = null;
                c.Manufacturer = null;
                c.DeclaredLicense = LicenseValue.NoAssertion;
                c.ConcludedLicense = LicenseValue.NoAssertion;
                c.ConcludedProvenance = null;
            }, true, false);
        }

        // Act: evaluate the three profiles as the generation pipeline does
        var diagnostics = RuleEngine.EvaluateForGeneration(model, RuleEngine.ProfileNames);

        // Assert: one diagnostic per failed rule, none repeated, each with the count and at most five names
        Assert.Equal(diagnostics.Select(d => d.Code).Distinct(StringComparer.Ordinal).Count(), diagnostics.Count);
        var supplier = Assert.Single(diagnostics, d => d.Code == "SBM7001");
        Assert.Contains("12 affected (Bare.01, Bare.02, Bare.03, Bare.04, Bare.05, and 7 more)", supplier.Message, StringComparison.Ordinal);
        Assert.Contains(diagnostics, d => d.Code == "SBM7101");
        Assert.Contains(diagnostics, d => d.Code == "SBM7102");
        Assert.Contains(diagnostics, d => d.Code == "SBM7203");
        Assert.Contains(diagnostics, d => d.Code == "SBM7207");
        Assert.Contains(diagnostics, d => d.Code == "SBM7208");
        Assert.All(diagnostics.Where(d => d.Message.Contains("affected", StringComparison.Ordinal)),
            d => Assert.True(d.Message.Split(',').Length <= 6, d.Message));
    }

    /// <summary>
    ///     Proves that an OR expression with one allowed branch passes the license policy while an AND expression
    ///     with a license that is not allowed fails it.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_OrExpressionOneAllowed_Passes()
    {
        // Arrange: a dual-licensed and a jointly licensed dependency, and a policy that allows MIT
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Dual.Licensed", c =>
        {
            c.DeclaredLicense = LicenseValue.Parse("GPL-3.0-only OR MIT");
            c.ConcludedLicense = LicenseValue.NoAssertion;
            c.ConcludedProvenance = null;
        }, true, true);
        ConformanceFixtures.AddDependency(model, "Jointly.Licensed", c =>
        {
            c.DeclaredLicense = LicenseValue.Parse("GPL-3.0-only AND MIT");
            c.ConcludedLicense = LicenseValue.NoAssertion;
            c.ConcludedProvenance = null;
        }, true, true);
        var policy = Path.Combine(Path.GetTempPath(), $"policy-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(policy, "schema: sbommark-license-policy/1\nallow: [MIT]\n");
        try
        {
            // Act: check the policy
            var findings = Document(model).Check(new SbomCheckOptions { LicensePolicyPath = policy });

            // Assert: only the AND expression fails
            var finding = Assert.Single(findings);
            Assert.Equal("SBM7302", finding.Code);
            Assert.Contains("Jointly.Licensed", finding.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("Dual.Licensed", finding.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(policy);
        }
    }

    /// <summary>
    ///     Proves that an SPDX 2.3 document gets the BSI format finding and nothing else from the BSI profile, while
    ///     the NTIA profile still evaluates its content.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_Spdx23_BsiFormatFindingOnly_NtiaEvaluated()
    {
        // Arrange: the conformant sample saved as SPDX and loaded
        var loaded = Load(Save(Document(ConformanceFixtures.ConformantModel()), SbomFormat.Spdx).Bytes);

        // Act: check BSI and NTIA
        var bsi = loaded.Check(new SbomCheckOptions { Profiles = ["bsi-tr-03183-2"] });
        var ntia = loaded.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] });

        // Assert: BSI reports the format only; the NTIA content of the SPDX document passes
        Assert.Equal(["SBM7210"], bsi.Select(f => f.Code));
        Assert.Empty(ntia);
    }
}
