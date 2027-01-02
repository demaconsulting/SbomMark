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
using ModelComponent = DemaConsulting.SbomMark.Model.Component;

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     Unit tests of the conformance waivers in the <see cref="RuleEngine"/> class (issue 101): which findings a waiver of
///     the caller accepts, when it is stale or expired, how the expiry is compared with the creation time of the SBOM, and
///     that a waiver that the SBOM records is shown and never applied.
/// </summary>
public class WaiverConformanceTests
{
    /// <summary>
    ///     Adds a component without a supplier (NTIA rule SBM7001) and records a waiver of that rule on it. The tests that
    ///     check the model supply the recorded waivers as the waivers of the caller (see <see cref="Supply"/>), which is
    ///     what a check does when it is given the decoration of the generation that recorded them.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="name">The package id.</param>
    /// <param name="until">The expiry date, or null.</param>
    private static void AddWaived(SbomModel model, string name, DateOnly? until = null)
    {
        var component = ConformanceFixtures.AddDependency(model, name, c => c.Supplier = null, true, true);
        WaiverProperties.Write(component, new WaiverRecord("SBM7001", "System library", "build-team", until));
    }

    /// <summary>
    ///     Gets the waivers that a model records, as the waivers that a caller supplies: the same rule, component (by its
    ///     package URL), reason, reviewer and expiry.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The waivers of the caller.</returns>
    private static IReadOnlyList<SbomWaiver> Supply(SbomModel model) =>
        [.. model.Components.Values.SelectMany(component => WaiverProperties.Read(component).Select(waiver => new SbomWaiver
        {
            Rule = waiver.Rule,
            Component = "purl:" + component.Purl,
            Reason = waiver.Reason,
            ReviewedBy = waiver.ReviewedBy,
            Until = waiver.Until is { } until ? WaiverProperties.FormatDate(until) : null,
        }))];

    /// <summary>
    ///     Gets the waivers that a model records, in the form that the evaluation applies.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The applied waivers.</returns>
    private static IReadOnlyList<AppliedWaiver> Applied(SbomModel model) =>
        [.. model.Components.Values.SelectMany(component => WaiverProperties.Read(component).Select(waiver => new AppliedWaiver(component.Key, waiver)))];

    /// <summary>
    ///     Checks a model through the public API with the waivers it records supplied as the caller's waivers.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="includeExcluded">Whether the components that do not ship are evaluated as well.</param>
    /// <param name="profiles">The profile names; NTIA by default.</param>
    /// <returns>The check result.</returns>
    private static SbomCheckResult Check(SbomModel model, bool includeExcluded = false, params string[] profiles) =>
        TestSupport.Document(model).CheckDetailed(new SbomCheckOptions
        {
            Profiles = profiles.Length == 0 ? [ConformanceFixtures.Ntia] : profiles,
            IncludeExcluded = includeExcluded,
            Waivers = Supply(model),
        });

    /// <summary>
    ///     Checks a model through the public API without any waiver of the caller.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The check result.</returns>
    private static SbomCheckResult CheckAsIs(SbomModel model) =>
        TestSupport.Document(model).CheckDetailed(new SbomCheckOptions { Profiles = [ConformanceFixtures.Ntia] });

    /// <summary>
    ///     Proves that a waiver that an SBOM records is shown and never applied (issue 101): the finding stays active with
    ///     the component counted, nothing is waived, the record lists its rule, component, reason, reviewer and expiry, and
    ///     it is neither stale nor expired, whatever its date.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_RecordedWaiver_ShownAndNotApplied()
    {
        // Arrange: three recorded waivers: one that names a real gap, one that is long expired, and one for a rule that has
        // no finding for its component
        var model = ConformanceFixtures.ConformantModel();
        AddWaived(model, "Native.Core", new DateOnly(2027, 6, 30));
        AddWaived(model, "Old.Gap", new DateOnly(2020, 1, 1));
        var fixedUp = ConformanceFixtures.AddDependency(model, "Fixed.Package", _ => { }, true, true);
        WaiverProperties.Write(fixedUp, new WaiverRecord("SBM7001", "old gap", null, null));

        // Act
        var result = CheckAsIs(model);

        // Assert: the finding is there for both components, nothing is waived, and no stale or expired warning exists
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SBM7001", finding.Code);
        Assert.Contains("2 affected (Native.Core, Old.Gap)", finding.Message, StringComparison.Ordinal);
        Assert.Empty(result.Waived);

        // Assert: the records are listed with all their data, ordered by rule and component
        Assert.Equal(
            [
                ("SBM7001", "Fixed.Package", "old gap", null, null),
                ("SBM7001", "Native.Core", "System library", "build-team", "2027-06-30"),
                ("SBM7001", "Old.Gap", "System library", "build-team", "2020-01-01"),
            ],
            result.RecordedWaivers.Select(r => (r.Rule, r.Component, r.Reason, r.ReviewedBy, r.Until)));
    }

    /// <summary>
    ///     Proves that a recorded waiver is not evaluated at all: the flat check result is the same with and without it,
    ///     and it does not change a finding of the detailed evaluation.
    /// </summary>
    [Fact]
    public void WaiverConformance_Check_RecordedWaiver_ChangesNoFinding()
    {
        // Arrange: the same model with and without the recorded waiver
        var plain = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(plain, "Native.Core", c => c.Supplier = null, true, true);
        var recorded = ConformanceFixtures.ConformantModel();
        AddWaived(recorded, "Native.Core");
        var options = new SbomCheckOptions { Profiles = [ConformanceFixtures.Ntia, ConformanceFixtures.Cisa, ConformanceFixtures.Bsi] };

        // Act
        var without = TestSupport.Document(plain).Check(options);
        var with = TestSupport.Document(recorded).Check(options);
        var evaluation = RuleEngine.EvaluateDetailed(recorded, RuleEngine.ProfileNames, int.MaxValue);

        // Assert
        Assert.Equal(without.Select(d => (d.Code, d.Message)), with.Select(d => (d.Code, d.Message)));
        Assert.All(evaluation.Profiles, p => Assert.Empty(p.Waived));
        Assert.Equal("Native.Core", Assert.Single(evaluation.RecordedWaivers).Component);
    }

    /// <summary>
    ///     Proves that a waiver that the caller supplies for the same rule and component replaces the recorded one: the
    ///     finding is waived by the caller's reason and the record is not listed, while a record for another component
    ///     stays listed as not applied.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_CallerWaiverAndRecordedWaiver_CallerWinsAndRecordListedOtherwise()
    {
        // Arrange: two gaps that the SBOM records waivers for, and the caller waives one of them with another reason
        var model = ConformanceFixtures.ConformantModel();
        AddWaived(model, "Native.Core");
        AddWaived(model, "Other.Core");

        // Act
        var result = TestSupport.Document(model).CheckDetailed(new SbomCheckOptions
        {
            Profiles = [ConformanceFixtures.Ntia],
            Waivers = [new SbomWaiver { Rule = "SBM7001", Component = "Native.Core", Reason = "Accepted by the consumer" }],
        });

        // Assert
        var waived = Assert.Single(result.Waived);
        Assert.Equal(("Native.Core", "Accepted by the consumer", null), (waived.Component, waived.Reason, waived.ReviewedBy));
        Assert.Equal("Other.Core", Assert.Single(result.RecordedWaivers).Component);
        Assert.Contains("1 affected (Other.Core)", Assert.Single(result.Findings).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a recorded waiver of a rule that no waiver can name (a rule about the document) is shown like any
    ///     record, is not an error, and changes nothing, while the caller cannot supply such a waiver.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_RecordedWaiverOfDocumentRule_ShownAndNotApplied()
    {
        // Arrange: the document rule SBM7006 fails, and the subject records a waiver of it
        var model = ConformanceFixtures.ConformantModel();
        model.Creation.Organizations.Clear();
        WaiverProperties.Write(model.Subject!, new WaiverRecord("SBM7006", "recorded", null, null));

        // Act
        var result = CheckAsIs(model);

        // Assert: the finding stays, and the record is only listed
        Assert.Equal(["SBM7006"], result.Findings.Select(f => f.Code));
        Assert.Empty(result.Waived);
        Assert.Equal("SBM7006", Assert.Single(result.RecordedWaivers).Rule);

        // Assert: the caller cannot supply a waiver of that rule
        var refused = Assert.Throws<SbomException>(() => TestSupport.Document(model).CheckDetailed(new SbomCheckOptions
        {
            Profiles = [ConformanceFixtures.Ntia],
            Waivers = [new SbomWaiver { Rule = "SBM7006", Component = "subject", Reason = "no" }],
        }));
        Assert.Equal("SBM4009", Assert.Single(refused.Diagnostics).Code);
        Assert.Equal("SbomCheckOptions.Waivers[0]", refused.Diagnostics[0].Location);
    }

    /// <summary>
    ///     Proves that a finding that a waiver accepts is not a finding: the rule passes, the waived finding is listed with
    ///     the rule, the severity it would have had, the component, the reason, the reviewer and the expiry date.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_WaivedComponent_LeavesTheFindingAndIsListedWaived()
    {
        // Arrange: the only gap is waived
        var model = ConformanceFixtures.ConformantModel();
        AddWaived(model, "Native.Core", new DateOnly(2027, 6, 30));

        // Act
        var result = Check(model);

        // Assert
        Assert.Empty(result.Findings);
        var waived = Assert.Single(result.Waived);
        Assert.Equal("SBM7001", waived.Code);
        Assert.Equal(SbomSeverity.Warning, waived.Severity);
        Assert.Equal("Components have no supplier", waived.Message);
        Assert.Equal("NTIA 2021, Data Fields: Supplier Name", waived.Clause);
        Assert.Equal("Native.Core", waived.Component);
        Assert.Equal("System library", waived.Reason);
        Assert.Equal("build-team", waived.ReviewedBy);
        Assert.Equal("2027-06-30", waived.Until);
    }

    /// <summary>
    ///     Proves that a waiver is partial: of five failing components one is waived, so the finding counts the four that
    ///     are not, and a waiver that needs no reviewer or expiry lists none.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_OneOfFiveWaived_FindingCountsTheOtherFour()
    {
        // Arrange: five components without a supplier, the first waived without a reviewer or an expiry
        var model = ConformanceFixtures.ConformantModel();
        var first = ConformanceFixtures.AddDependency(model, "Anon.1", c => c.Supplier = null, true, true);
        WaiverProperties.Write(first, new WaiverRecord("SBM7001", "known", null, null));
        for (var i = 2; i <= 5; i++)
        {
            ConformanceFixtures.AddDependency(model, $"Anon.{i}", c => c.Supplier = null, true, true);
        }

        // Act
        var result = Check(model);

        // Assert
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SBM7001", finding.Code);
        Assert.Contains("4 affected (Anon.2, Anon.3, Anon.4, Anon.5)", finding.Message, StringComparison.Ordinal);
        var waived = Assert.Single(result.Waived);
        Assert.Equal("Anon.1", waived.Component);
        Assert.Null(waived.ReviewedBy);
        Assert.Null(waived.Until);
    }

    /// <summary>
    ///     Proves that the waived findings are ordered by code and then by component name, and that the flat
    ///     <see cref="SbomDocument.Check"/> result is the active findings of the detailed result.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_SeveralWaived_OrderedAndCheckReturnsTheActiveFindings()
    {
        // Arrange: waivers of two rules on three components, and one gap that stays
        var model = ConformanceFixtures.ConformantModel();
        AddWaived(model, "Zeta.Package");
        AddWaived(model, "Alpha.Package");
        var both = ConformanceFixtures.AddDependency(model, "Both.Package", c => { c.Supplier = null; c.Version = null; }, true, true);
        WaiverProperties.Write(both, new WaiverRecord("SBM7003", "no version", null, null));
        ConformanceFixtures.AddDependency(model, "Open.Gap", c => c.Supplier = null, true, true);
        var document = TestSupport.Document(model);
        var options = new SbomCheckOptions { Profiles = [ConformanceFixtures.Ntia], Waivers = Supply(model) };

        // Act
        var result = document.CheckDetailed(options);
        var flat = document.Check(options);

        // Assert
        Assert.Equal(
            ["SBM7001:Alpha.Package", "SBM7001:Zeta.Package", "SBM7003:Both.Package"],
            result.Waived.Select(w => w.Code + ":" + w.Component));
        Assert.Equal(result.Findings.Select(f => (f.Code, f.Message)), flat.Select(f => (f.Code, f.Message)));
        Assert.Contains("SBM7001", flat.Select(f => f.Code));
    }

    /// <summary>
    ///     Proves that an expired waiver leaves the finding in place and is reported once as SBM7313, with the expiry date
    ///     and the creation date of the SBOM.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_ExpiredWaiver_FindingReturnsWithSbm7313()
    {
        // Arrange: the SBOM was created on 2026-12-01 and the waiver ended the day before
        var model = ConformanceFixtures.ConformantModel();
        AddWaived(model, "Native.Core", new DateOnly(2026, 11, 30));

        // Act
        var result = Check(model);

        // Assert: the finding is back, the waiver is no longer listed, and the expiry is a warning
        Assert.Equal(["SBM7001", "SBM7313"], result.Findings.Select(f => f.Code));
        Assert.Empty(result.Waived);
        var expired = result.Findings[1];
        Assert.Equal(SbomSeverity.Warning, expired.Severity);
        Assert.EndsWith(
            "SBM7001 for 'Native.Core' expired on 2026-11-30 (SBOM created 2026-12-01); the finding is reported again",
            expired.Message,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the expiry date is included and compared as a UTC date: the SBOM created in the last second of the
    ///     day is waived, the first second of the next day is expired, and a local offset does not move the boundary.
    /// </summary>
    [Theory]
    [InlineData("2027-06-30T00:00:00+00:00", true)]
    [InlineData("2027-06-30T23:59:59+00:00", true)]
    [InlineData("2027-07-01T00:00:00+00:00", false)]
    [InlineData("2027-06-30T20:00:00-05:00", false)]
    [InlineData("2027-07-01T02:00:00+05:00", true)]
    public void WaiverConformance_CheckDetailed_UntilBoundary_InclusiveByUtcDate(string created, bool waived)
    {
        // Arrange: a waiver until 2027-06-30 and a creation time as the case says
        var model = ConformanceFixtures.ConformantModel();
        AddWaived(model, "Native.Core", new DateOnly(2027, 6, 30));
        model.Timestamp = DateTimeOffset.Parse(created, System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = Check(model);

        // Assert
        Assert.Equal(waived, result.Waived.Count == 1);
        Assert.Equal(waived, result.Findings.Count == 0);
        Assert.Equal(!waived, result.Findings.Any(f => f.Code == "SBM7313"));
    }

    /// <summary>
    ///     Proves that the wall clock is never read: the result depends only on the creation time of the SBOM, so an SBOM
    ///     of the past keeps a waiver whose date is long gone, an SBOM of the far future expires one that is far ahead of
    ///     today, and the same input always gives the same result.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_CreationTimeNotWallClock_Deterministic()
    {
        // Arrange: a waiver until 2021-01-01 (past today) checked in an SBOM of 2020, and one until 2098-12-31 (future today)
        // checked in an SBOM of 2099
        var past = ConformanceFixtures.ConformantModel();
        AddWaived(past, "Native.Core", new DateOnly(2021, 1, 1));
        past.Timestamp = new DateTimeOffset(2020, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var future = ConformanceFixtures.ConformantModel();
        AddWaived(future, "Native.Core", new DateOnly(2098, 12, 31));
        future.Timestamp = new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.Zero);

        // Act: check each twice
        var pastResults = new[] { Check(past), Check(past) };
        var futureResults = new[] { Check(future), Check(future) };

        // Assert: the old SBOM still holds the waiver, the new one has expired it, and the repeats agree
        Assert.All(pastResults, r => { Assert.Empty(r.Findings); Assert.Single(r.Waived); });
        Assert.All(futureResults, r => { Assert.Equal(["SBM7001", "SBM7313"], r.Findings.Select(f => f.Code)); Assert.Empty(r.Waived); });
        Assert.Equal(futureResults[0].Findings.Select(f => f.Message), futureResults[1].Findings.Select(f => f.Message));
    }

    /// <summary>
    ///     Proves that an SBOM without a creation time cannot show that a waiver with an expiry date is current, so that
    ///     waiver has expired (with its own message), while a waiver without an expiry date is not affected.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_NoTimestamp_ExpiryFailsSafeAndNoExpiryHolds()
    {
        // Arrange: two SBOMs without a timestamp, with a dated and an undated waiver
        var dated = ConformanceFixtures.ConformantModel();
        AddWaived(dated, "Native.Core", new DateOnly(2099, 1, 1));
        dated.Timestamp = null;
        var undated = ConformanceFixtures.ConformantModel();
        AddWaived(undated, "Native.Core");
        undated.Timestamp = null;

        // Act
        var datedResult = Check(dated);
        var undatedResult = Check(undated);

        // Assert
        Assert.Contains(datedResult.Findings, f => f.Code == "SBM7313" && f.Message.Contains("the SBOM has no timestamp", StringComparison.Ordinal));
        Assert.Contains(datedResult.Findings, f => f.Code == "SBM7001");
        Assert.DoesNotContain(undatedResult.Findings, f => f.Code is "SBM7001" or "SBM7313");
        Assert.Single(undatedResult.Waived);
    }

    /// <summary>
    ///     Proves that a waiver that matches no finding is SBM7312 in the profile of its rule, and names the reviewer and
    ///     the reason.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_WaiverWithoutFinding_Sbm7312()
    {
        // Arrange: a component that has a supplier, with a waiver of the supplier rule
        var model = ConformanceFixtures.ConformantModel();
        var component = ConformanceFixtures.AddDependency(model, "Fixed.Package", _ => { }, true, true);
        WaiverProperties.Write(component, new WaiverRecord("SBM7001", "old gap", "build-team", null));

        // Act
        var result = Check(model);

        // Assert
        var stale = Assert.Single(result.Findings);
        Assert.Equal("SBM7312", stale.Code);
        Assert.Equal(SbomSeverity.Warning, stale.Severity);
        Assert.EndsWith(
            "SBM7001 for 'Fixed.Package': no finding to waive (reviewed-by build-team; reason: old gap)",
            stale.Message,
            StringComparison.Ordinal);
        Assert.Empty(result.Waived);
    }

    /// <summary>
    ///     Proves that the known-unknowns rule SBM7008 is waivable: a component that lists no dependency and states no
    ///     completeness is waived, the finding leaves the result, and the waiver is listed with the severity of the rule.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_Sbm7008Waived_LeavesTheFindingAndIsListedWaived()
    {
        // Arrange: a component with unknown dependency completeness and no dependency, and a second one that is not waived
        var model = ConformanceFixtures.ConformantModel();
        var native = ConformanceFixtures.AddDependency(model, "Native.Core", c => c.DependencyCompleteness = Completeness.Unknown, true, true);
        WaiverProperties.Write(native, new WaiverRecord("SBM7008", "Vendor does not publish its dependencies", "build-team", new DateOnly(2027, 6, 30)));
        ConformanceFixtures.AddDependency(model, "Open.Gap", c => c.DependencyCompleteness = Completeness.Unknown, true, true);

        // Act
        var result = Check(model);

        // Assert: the finding counts the component that is not waived, and the waived one is listed
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SBM7008", finding.Code);
        Assert.Contains("1 affected (Open.Gap)", finding.Message, StringComparison.Ordinal);
        var waived = Assert.Single(result.Waived);
        Assert.Equal("SBM7008", waived.Code);
        Assert.Equal(SbomSeverity.Warning, waived.Severity);
        Assert.Equal("Native.Core", waived.Component);
        Assert.Equal("2027-06-30", waived.Until);
    }

    /// <summary>
    ///     Proves that a waiver of SBM7008 is waived only while the component really is a known unknown: once the
    ///     component states that its dependencies are complete or incomplete, or lists a dependency or a contained
    ///     component (which count as dependencies), the rule is satisfied and the waiver is stale (SBM7312), so it is
    ///     removed instead of piling up.
    /// </summary>
    /// <param name="state">The completeness that the component states.</param>
    /// <param name="contained">True when the component contains another component.</param>
    /// <param name="waived">True when the waiver still holds.</param>
    [Theory]
    [InlineData(nameof(Completeness.Unknown), false, true)]
    [InlineData(nameof(Completeness.Incomplete), false, false)]
    [InlineData(nameof(Completeness.Complete), false, false)]
    [InlineData(nameof(Completeness.Unknown), true, false)]
    public void WaiverConformance_CheckDetailed_Sbm7008WaiverAndDependenciesComplete_StaleWhenTheRuleIsSatisfied(string state, bool contained, bool waived)
    {
        // Arrange: a component with the waiver and the state of the case
        var model = ConformanceFixtures.ConformantModel();
        var native = ConformanceFixtures.AddDependency(model, "Native.Core", c => c.DependencyCompleteness = Enum.Parse<Completeness>(state), true, true);
        WaiverProperties.Write(native, new WaiverRecord("SBM7008", "Vendor does not publish its dependencies", "build-team", null));
        if (contained)
        {
            var inner = ConformanceFixtures.AddDependency(model, "Inner.Part", _ => { }, false, true);
            model.Relationships.Add(new Relationship(native.Key, RelationshipKind.Contains, DependencyScope.Runtime, inner.Key));
        }

        // Act
        var result = Check(model);

        // Assert: waived and not counted, or stale and the only finding
        Assert.Equal(waived, result.Waived.Count == 1);
        if (waived)
        {
            Assert.Empty(result.Findings);
        }
        else
        {
            var stale = Assert.Single(result.Findings);
            Assert.Equal("SBM7312", stale.Code);
            Assert.EndsWith(
                "SBM7008 for 'Native.Core': no finding to waive (reviewed-by build-team; reason: Vendor does not publish its dependencies)",
                stale.Message,
                StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a waiver of a rule of a profile that the run does not evaluate is not considered, so one
    ///     decoration serves several profiles without noise, and that the waiver is checked once that profile is evaluated.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_RuleOfUnevaluatedProfile_NotConsidered()
    {
        // Arrange: a CISA waiver (hash) on a component that has a hash
        var model = ConformanceFixtures.ConformantModel();
        var component = ConformanceFixtures.AddDependency(model, "Hashed.Package", _ => { }, true, true);
        WaiverProperties.Write(component, new WaiverRecord("SBM7101", "no hash", null, null));

        // Act
        var ntia = Check(model);
        var cisa = Check(model, false, ConformanceFixtures.Cisa);

        // Assert: silent for NTIA, stale for CISA
        Assert.Empty(ntia.Findings);
        Assert.Equal("SBM7312", Assert.Single(cisa.Findings).Code);
    }

    /// <summary>
    ///     Proves that a component that does not ship is not evaluated, so a waiver on it is stale and says so, and that
    ///     with the strict option the component is evaluated and the waiver holds.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_ComponentThatDoesNotShip_StaleUnlessIncluded()
    {
        // Arrange: a build-only component without a supplier, waived
        var model = ConformanceFixtures.ConformantModel();
        var analyzer = ConformanceFixtures.AddScoped(model, "Build.Analyzer", c => c.Supplier = null, DependencyScope.Build);
        WaiverProperties.Write(analyzer, new WaiverRecord("SBM7001", "analyzer", null, null));

        // Act
        var skipped = Check(model);
        var strict = Check(model, includeExcluded: true);

        // Assert
        Assert.Equal(["SBM7307", "SBM7312"], skipped.Findings.Select(f => f.Code));
        Assert.Contains("the component is not evaluated (it does not ship, see SBM7307)", skipped.Findings[1].Message, StringComparison.Ordinal);
        Assert.Empty(strict.Findings);
        Assert.Equal("Build.Analyzer", Assert.Single(strict.Waived).Component);
    }

    /// <summary>
    ///     Proves that a finding about components that only an upstream SBOM describes is waived per component too: the
    ///     SBM7308 finding counts the components that are not waived, and the waived ones are listed.
    /// </summary>
    [Fact]
    public void WaiverConformance_CheckDetailed_UpstreamOnlyComponent_WaivedInTheUpstreamPass()
    {
        // Arrange: three upstream-only components without a supplier, one waived
        var model = ConformanceFixtures.ConformantModel();
        var components = new[] { "Up.One", "Up.Two", "Up.Three" }.Select(name => ConformanceFixtures.AddDependency(model, name, c => c.Supplier = null, true, true));
        foreach (var component in components)
        {
            component.Properties[GenerationProperties.Detector] = GenerationProperties.EmbeddedSbomDetector;
            component.Properties[GenerationProperties.SourceSbom] = "pkg:nuget/Acme.Toolkit@1.2.0 cyclonedx-1.7 _manifest/bom.cdx.json urn:uuid:1";
            if (component.Name == "Up.Two")
            {
                WaiverProperties.Write(component, new WaiverRecord("SBM7001", "upstream gap", null, null));
            }
        }

        // Act
        var result = Check(model);

        // Assert
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SBM7308", finding.Code);
        Assert.Contains("2 affected (Up.One, Up.Three)", finding.Message, StringComparison.Ordinal);
        Assert.Equal("Up.Two", Assert.Single(result.Waived).Component);
    }

    /// <summary>
    ///     Proves that the detailed evaluation attributes the waived findings and the warnings about waivers to the profile
    ///     of their rule, and that the flat list holds no waived finding.
    /// </summary>
    [Fact]
    public void RuleEngine_EvaluateDetailed_Waivers_AttributedToTheProfileOfTheRule()
    {
        // Arrange: a waived NTIA gap, a waived CISA gap (no hash) and a stale BSI waiver
        var model = ConformanceFixtures.ConformantModel();
        AddWaived(model, "Native.Core");
        var noHash = ConformanceFixtures.AddDependency(model, "NoHash", _ => { }, true, hash: false);
        WaiverProperties.Write(noHash, new WaiverRecord("SBM7101", "no hash", null, null));
        WaiverProperties.Write(noHash, new WaiverRecord("SBM7208", "no sha-512", null, null));
        var clean = ConformanceFixtures.AddDependency(model, "Clean", _ => { }, true, true);
        WaiverProperties.Write(clean, new WaiverRecord("SBM7205", "stale", null, null));

        // Act
        var detailed = RuleEngine.EvaluateDetailed(model, RuleEngine.ProfileNames, int.MaxValue, waivers: Applied(model));

        // Assert
        var ntia = detailed.Profiles.Single(p => p.Profile == ConformanceFixtures.Ntia);
        var cisa = detailed.Profiles.Single(p => p.Profile == ConformanceFixtures.Cisa);
        var bsi = detailed.Profiles.Single(p => p.Profile == ConformanceFixtures.Bsi);
        Assert.Equal(["SBM7001"], ntia.Waived.Select(w => w.Code));
        Assert.Empty(ntia.Findings);
        Assert.Equal(["SBM7101"], cisa.Waived.Select(w => w.Code));
        Assert.Equal(["SBM7208"], bsi.Waived.Select(w => w.Code));
        Assert.Equal(["SBM7312"], bsi.Findings.Select(f => f.Code));
        Assert.DoesNotContain(detailed.All, d => d.Code is "SBM7001" or "SBM7101" or "SBM7208");
        Assert.Equal(["SBM7001", "SBM7101", "SBM7208"], detailed.AllWaived().Select(w => w.Code));
    }

    /// <summary>
    ///     Proves that a model without waivers gives the same findings as before, and no waived finding.
    /// </summary>
    [Fact]
    public void RuleEngine_EvaluateDetailed_NoWaivers_NothingWaived()
    {
        // Arrange: a model with gaps and no waiver
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Open.Gap", c => c.Supplier = null, true, true);

        // Act
        var detailed = RuleEngine.EvaluateDetailed(model, [ConformanceFixtures.Ntia], int.MaxValue);

        // Assert
        Assert.Equal(["SBM7001"], detailed.All.Select(d => d.Code));
        Assert.All(detailed.Profiles, p => Assert.Empty(p.Waived));
        Assert.Empty(detailed.AllWaived());
    }

    /// <summary>
    ///     Proves that waivers of a dependency's own SBOM are never imported into the SBOM of a run: the merge builds the
    ///     components field by field and does not copy the properties of the upstream component, so only the waivers of
    ///     this run count.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_UpstreamWaivers_NotImported()
    {
        // Arrange: an upstream SBOM whose root and whose component record waivers
        var model = new SbomModel();
        var subject = new ModelComponent { Key = "pkg:nuget/subject@1.0.0", Name = "Subject", Version = "1.0.0", Purl = "pkg:nuget/Subject@1.0.0" };
        model.Components[subject.Key] = subject;
        model.DescribedKeys.Add(subject.Key);
        var dependency = new ModelComponent { Key = "pkg:nuget/dep.pkg@1.0.0", Name = "Dep.Pkg", Version = "1.0.0", Purl = "pkg:nuget/Dep.Pkg@1.0.0" };
        model.Components[dependency.Key] = dependency;
        var referenced = new SbomModel();
        var root = new ModelComponent { Key = "root", Name = "Dep.Pkg", Version = "1.0.0", Purl = "pkg:nuget/Dep.Pkg@1.0.0" };
        var added = new ModelComponent { Key = "n", Name = "New.Pkg", Version = "1.0.0", Purl = "pkg:nuget/New.Pkg@1.0.0" };
        WaiverProperties.Write(root, new WaiverRecord("SBM7001", "upstream root", null, null));
        WaiverProperties.Write(added, new WaiverRecord("SBM7001", "upstream component", null, null));
        referenced.Components["root"] = root;
        referenced.Components["n"] = added;
        referenced.DescribedKeys.Add("root");
        referenced.Relationships.Add(new Relationship("root", RelationshipKind.DependsOn, DependencyScope.Runtime, "n"));

        // Act
        EmbeddedSbomMerger.Merge(
            new MergeTarget(model, new DiagnosticList(), (_, _, _, _) => { }),
            dependency,
            new EmbeddedSbom(referenced, EmbeddedSbomKind.SbomMarkCycloneDx, "_manifest/x.json", "root", "cyclonedx-1.6", "urn:uuid:11111111-2222-3333-4444-555555555555", true),
            null,
            "pkg:nuget/Dep.Pkg@1.0.0");

        // Assert: the upstream component was merged, and no component of the run records a waiver
        Assert.Contains(model.Components.Values, c => c.Name == "New.Pkg");
        Assert.All(model.Components.Values, c => Assert.Empty(WaiverProperties.Read(c)));
        Assert.All(model.Components.Values, c => Assert.DoesNotContain(c.Properties.Keys, WaiverProperties.IsWaiverProperty));
    }
}
