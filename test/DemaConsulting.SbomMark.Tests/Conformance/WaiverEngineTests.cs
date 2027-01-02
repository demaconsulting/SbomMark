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
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     Unit tests for the <see cref="WaiverEngine"/> class: the waivable rules, the validation and resolution of the
///     waivers of the generation options, and the date that an expiry is compared with.
/// </summary>
public class WaiverEngineTests
{
    /// <summary>
    ///     Creates a valid waiver for the defective component.
    /// </summary>
    /// <returns>The waiver.</returns>
    private static SbomWaiver Valid() => new()
    {
        Rule = "SBM7001",
        Component = ConformanceFixtures.DefectName,
        Reason = "System library",
    };

    /// <summary>
    ///     Validates waivers and returns the diagnostics of the failure.
    /// </summary>
    /// <param name="waivers">The waivers.</param>
    /// <returns>The diagnostics.</returns>
    private static IReadOnlyList<SbomDiagnostic> Fail(params SbomWaiver?[] waivers) =>
        Assert.Throws<SbomException>(() => WaiverEngine.ValidateOptions(waivers)).Diagnostics;

    /// <summary>
    ///     Proves that the component-level rules of the three profiles are waivable and the document-level rules, the
    ///     license policy findings and the notes are not, each with a message that says why.
    /// </summary>
    [Theory]
    [InlineData("SBM7001", null)]
    [InlineData("SBM7008", null)]
    [InlineData("SBM7101", null)]
    [InlineData("SBM7205", null)]
    [InlineData("SBM7215", null)]
    [InlineData("SBM7006", "about the document as a whole")]
    [InlineData("SBM7210", "about the document as a whole")]
    [InlineData("SBM7301", "license policy")]
    [InlineData("SBM7304", "license policy")]
    [InlineData("SBM7307", "not a component-level conformance rule")]
    [InlineData("SBM9999", "not a component-level conformance rule")]
    [InlineData("SBM70", "is not a rule code")]
    [InlineData("foo", "is not a rule code")]
    public void WaiverEngine_CheckRule_RuleCode_WaivableOrExplained(string rule, string? problem)
    {
        // Act
        var result = WaiverEngine.CheckRule(rule);

        // Assert
        if (problem == null)
        {
            Assert.Null(result);
            Assert.Contains(rule, WaiverEngine.WaivableCodes);
        }
        else
        {
            Assert.Contains(problem, result, StringComparison.Ordinal);
            Assert.DoesNotContain(rule, WaiverEngine.WaivableCodes);
        }
    }

    /// <summary>
    ///     Proves that valid waivers pass the validation, with and without the optional fields.
    /// </summary>
    [Fact]
    public void WaiverEngine_ValidateOptions_ValidWaivers_Accepted()
    {
        // Act / Assert: no exception
        WaiverEngine.ValidateOptions([]);
        WaiverEngine.ValidateOptions([Valid(), new SbomWaiver { Rule = "SBM7101", Component = "subject", Reason = "r", ReviewedBy = "me", Until = "2027-06-30" }]);
    }

    /// <summary>
    ///     Proves that each kind of invalid waiver is SBM4009 with a message that names the problem.
    /// </summary>
    [Theory]
    [InlineData("", "C", "r", null, null, "has no rule")]
    [InlineData("SBM9999", "C", "r", null, null, "not a component-level conformance rule")]
    [InlineData("SBM7006", "C", "r", null, null, "document as a whole")]
    [InlineData("SBM7301", "C", "r", null, null, "license policy")]
    [InlineData("SBM7001", "", "r", null, null, "names no component")]
    [InlineData("SBM7001", "C", "", null, null, "has no reason")]
    [InlineData("SBM7001", "C", " \n ", null, null, "has no reason")]
    [InlineData("SBM7001", "C", "r", " ", null, "reviewer of the waiver is blank")]
    [InlineData("SBM7001", "C", "r", null, "2027-02-30", "is not a date")]
    [InlineData("SBM7001", "C", "r", null, "tomorrow", "is not a date")]
    public void WaiverEngine_ValidateOptions_InvalidWaiver_Sbm4009(
        string rule,
        string component,
        string reason,
        string? reviewedBy,
        string? until,
        string message)
    {
        // Arrange
        var waiver = new SbomWaiver { Rule = rule, Component = component, Reason = reason, ReviewedBy = reviewedBy, Until = until };

        // Act
        var diagnostic = Assert.Single(Fail(waiver));

        // Assert
        Assert.Equal("SBM4009", diagnostic.Code);
        Assert.Contains(message, diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("SbomGenerationOptions.Waivers[0]", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that the same rule for the same component twice is SBM4006 (the component text ignoring letter case),
    ///     that a null element is reported, and that every problem of the list is reported.
    /// </summary>
    [Fact]
    public void WaiverEngine_ValidateOptions_DuplicateAndNull_AllProblemsReported()
    {
        // Arrange: a duplicate, a null element and an unknown rule
        var diagnostics = Fail(
            Valid(),
            new SbomWaiver { Rule = "SBM7001", Component = ConformanceFixtures.DefectName.ToUpperInvariant(), Reason = "again" },
            null,
            new SbomWaiver { Rule = "SBM1234", Component = "C", Reason = "r" });

        // Assert
        Assert.Equal(["SBM4006", "SBM4009", "SBM4009"], diagnostics.Select(d => d.Code));
        Assert.Contains("SbomGenerationOptions.Waivers[1]", diagnostics[0].Location, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the component text resolves to the subject, to a package URL, to the id of a decoration component and
    ///     to the unique name of a component ignoring letter case, and that the waiver is recorded with its fields.
    /// </summary>
    [Fact]
    public void WaiverEngine_ApplyOptions_ReferenceForms_RecordedOnTheComponent()
    {
        // Arrange: a model with a dependency and a component that a decoration added
        var model = ConformanceFixtures.ConformantModel();
        var dependency = CorpusModels.AddPackage(model, "Some.Package", "1.2.3", "Acme");
        var added = CorpusModels.AddPackage(model, "Added.Tool", "1.0.0", "Acme");
        added.Properties[DecorationEngine.IdProperty] = "added-tool";

        // Act
        WaiverEngine.ApplyOptions(model, [
            new SbomWaiver { Rule = "SBM7001", Component = "subject", Reason = "one", ReviewedBy = "me", Until = "2027-06-30" },
            new SbomWaiver { Rule = "SBM7001", Component = "purl:pkg:nuget/some.package@1.2.3", Reason = "two" },
            new SbomWaiver { Rule = "SBM7001", Component = "added-tool", Reason = "three" },
            new SbomWaiver { Rule = "SBM7101", Component = "SOME.package", Reason = "four\nlines" },
        ]);

        // Assert
        var subject = WaiverProperties.Read(model.Subject!);
        Assert.Equal(new WaiverRecord("SBM7001", "one", "me", new DateOnly(2027, 6, 30)), Assert.Single(subject));
        Assert.Equal(
            ["SBM7001:two", "SBM7101:four lines"],
            WaiverProperties.Read(dependency).Select(w => w.Rule + ":" + w.Reason));
        Assert.Equal("three", Assert.Single(WaiverProperties.Read(added)).Reason);
    }

    /// <summary>
    ///     Proves that a component that is not found is SBM4005, a name that several components share is SBM4009 that names
    ///     purl as the remedy, and that the model is unchanged when any waiver fails.
    /// </summary>
    [Fact]
    public void WaiverEngine_ApplyOptions_NotFoundOrAmbiguous_ErrorsAndModelUnchanged()
    {
        // Arrange: two versions of one package, and a valid waiver before the failing ones
        var model = ConformanceFixtures.ConformantModel();
        CorpusModels.AddPackage(model, "Twice.Package", "1.0.0", "Acme");
        CorpusModels.AddPackage(model, "Twice.Package", "2.0.0", "Acme");
        var before = model.Components.Values.Sum(c => c.Properties.Count);

        // Act
        var diagnostics = Assert.Throws<SbomException>(() => WaiverEngine.ApplyOptions(model, [
            new SbomWaiver { Rule = "SBM7001", Component = "subject", Reason = "fine" },
            new SbomWaiver { Rule = "SBM7001", Component = "Missing.Package", Reason = "r" },
            new SbomWaiver { Rule = "SBM7001", Component = "purl:pkg:nuget/missing@1.0.0", Reason = "r" },
            new SbomWaiver { Rule = "SBM7001", Component = "purl:not-a-purl", Reason = "r" },
            new SbomWaiver { Rule = "SBM7001", Component = "twice.package", Reason = "r" },
        ])).Diagnostics;

        // Assert: four errors, a hint for the ambiguity, and nothing recorded
        Assert.Equal(["SBM4005", "SBM4005", "SBM4009", "SBM4009"], diagnostics.Select(d => d.Code));
        Assert.Contains("names 2 components; name one of them with purl:", diagnostics[3].Message, StringComparison.Ordinal);
        Assert.Equal(before, model.Components.Values.Sum(c => c.Properties.Count));
    }

    /// <summary>
    ///     Proves that two waivers that resolve to the same component and rule are SBM4006, and that a waiver that the
    ///     component already records in another form is SBM4006 while the same waiver again is accepted.
    /// </summary>
    [Fact]
    public void WaiverEngine_ApplyOptions_SameRuleTwice_Sbm4006UnlessIdentical()
    {
        // Arrange: a waiver that is already recorded on the defective component
        var model = ConformanceFixtures.ConformantModel();
        var component = ConformanceFixtures.AddDefective(model, c => c.Supplier = null);
        WaiverProperties.Write(component, new WaiverRecord("SBM7001", "recorded", null, null));

        // Act / Assert: the identical waiver is accepted again (idempotent), a different one clashes
        WaiverEngine.ApplyOptions(model, [new SbomWaiver { Rule = "SBM7001", Component = component.Name, Reason = "recorded" }]);
        var clash = Assert.Throws<SbomException>(() =>
            WaiverEngine.ApplyOptions(model, [new SbomWaiver { Rule = "SBM7001", Component = component.Name, Reason = "different" }]));
        Assert.Equal("SBM4006", Assert.Single(clash.Diagnostics).Code);

        // Assert: two options that name one component by two references clash as well
        var twice = Assert.Throws<SbomException>(() => WaiverEngine.ApplyOptions(model, [
            new SbomWaiver { Rule = "SBM7101", Component = component.Name, Reason = "x" },
            new SbomWaiver { Rule = "SBM7101", Component = component.Purl!.Replace("pkg:", "purl:pkg:"), Reason = "x" },
        ]));
        Assert.Equal("SBM4006", Assert.Single(twice.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the date that an expiry is compared with is the UTC date of the creation time of the SBOM, and is
    ///     absent when the SBOM has no creation time.
    /// </summary>
    [Fact]
    public void WaiverEngine_AsOf_CreationTime_UtcDate()
    {
        // Arrange: a time late in the evening at UTC-5, which is the next day at UTC
        var model = ConformanceFixtures.ConformantModel();
        model.Timestamp = new DateTimeOffset(2027, 6, 30, 22, 0, 0, TimeSpan.FromHours(-5));

        // Assert
        Assert.Equal(new DateOnly(2027, 7, 1), WaiverEngine.AsOf(model));
        model.Timestamp = null;
        Assert.Null(WaiverEngine.AsOf(model));
    }
}
