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

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     Unit tests for the CISA 2025 draft profile (<c>CisaProfile</c>).
/// </summary>
public class CisaProfileTests
{
    /// <summary>
    ///     Gets the codes of the CISA rules.
    /// </summary>
    public static TheoryData<string> Codes { get; } =
        [.. ConformanceFixtures.Defects.Where(d => d.Value.Profile == ConformanceFixtures.Cisa).Select(d => d.Key)];

    /// <summary>
    ///     Proves that the conformant sample passes the rule and the sample with one defect fails exactly that rule,
    ///     for each rule SBM7101 to SBM7104.
    /// </summary>
    /// <param name="code">The code of the rule.</param>
    [Theory]
    [MemberData(nameof(Codes))]
    public void CisaProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule(string code) =>
        ConformanceFixtures.AssertDefectReported(code);

    /// <summary>
    ///     Gets the codes of the CISA rules about components that a relationship reaches.
    /// </summary>
    public static TheoryData<string> ScopedCodes { get; } = [.. ConformanceFixtures.ScopedComponentCodes(ConformanceFixtures.Cisa)];

    /// <summary>
    ///     Proves that every component rule skips a component that does not ship by default (build and development
    ///     scope alike) and evaluates it with the strict option.
    /// </summary>
    /// <param name="code">The code of the rule.</param>
    [Theory]
    [MemberData(nameof(ScopedCodes))]
    public void CisaProfile_ComponentRule_NotShippedComponent_SkippedByDefaultReportedStrict(string code)
    {
        // Act / Assert: both scopes that do not ship
        ConformanceFixtures.AssertSkippedWhenNotShipped(code, DependencyScope.Build);
        ConformanceFixtures.AssertSkippedWhenNotShipped(code, DependencyScope.Development);
    }

    /// <summary>
    ///     Proves that the profile has exactly the four rules SBM7101 to SBM7104, each with a fixture pair.
    /// </summary>
    [Fact]
    public void CisaProfile_Rules_AllFour_HaveFixtures() =>
        Assert.Equal(
            ["SBM7101", "SBM7102", "SBM7103", "SBM7104"],
            ConformanceFixtures.Defects.Where(d => d.Value.Profile == ConformanceFixtures.Cisa).Select(d => d.Key).ToList());

    /// <summary>
    ///     Proves that a hash of the distribution reference counts, that a license of NONE is no license, and that the
    ///     context text alone records the generation context.
    /// </summary>
    [Fact]
    public void CisaProfile_Interpretations_DistributionHashNoneLicenseContextText_Apply()
    {
        // Arrange: a component whose only hash is the distribution hash, a component with the license NONE, and a
        // document with a context text but no lifecycle phase
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Distribution.Hash", c =>
        {
            c.Distribution = new DistributionRef { Url = "https://example.com/distribution.hash.2.0.0.nupkg" };
            c.Distribution.Hashes.Add(HashAlgorithmId.Sha512, Corpus.CorpusModels.Digest("distribution-hash", 64));
        }, true, false);
        ConformanceFixtures.AddDependency(model, "No.License", c =>
        {
            c.DeclaredLicense = LicenseValue.None;
            c.ConcludedLicense = LicenseValue.None;
            c.ConcludedProvenance = null;
        }, true, true);
        model.Creation.Lifecycle = null;

        // Act: check CISA
        var findings = ConformanceFixtures.Check(model, ConformanceFixtures.Cisa);

        // Assert: only the NONE license is reported
        var finding = Assert.Single(findings);
        Assert.Equal("SBM7102", finding.Code);
        Assert.Contains("No.License", finding.Message, StringComparison.Ordinal);
    }
}
