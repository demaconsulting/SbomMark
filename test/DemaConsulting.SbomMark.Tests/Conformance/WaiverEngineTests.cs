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
        Assert.Contains("names 2 components (pkg:nuget/Twice.Package@1.0.0, pkg:nuget/Twice.Package@2.0.0)", diagnostics[3].Message, StringComparison.Ordinal);
        Assert.Contains("full purl: reference", diagnostics[3].Message, StringComparison.Ordinal);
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
    ///     Adds a component with a package URL, keyed like a loaded or generated one (the key of the canonical purl).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="purl">The package URL text, which may carry qualifiers and a subpath.</param>
    /// <returns>The component.</returns>
    private static SbomMark.Model.Component AddPurl(SbomModel model, string purl)
    {
        var parsed = PackageUrl.Parse(purl);
        var component = new SbomMark.Model.Component
        {
            Key = parsed.Key,
            Name = parsed.Name,
            Version = parsed.Version,
            Purl = purl,
            Supplier = new Party { Name = "Acme" },
        };
        model.Components[component.Key] = component;
        return component;
    }

    /// <summary>
    ///     Applies one waiver for a component text and returns the diagnostics of its failure.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component text.</param>
    /// <returns>The single diagnostic.</returns>
    private static SbomDiagnostic Refuse(SbomModel model, string component) =>
        Assert.Single(Assert.Throws<SbomException>(() => WaiverEngine.ApplyOptions(
            model,
            [new SbomWaiver { Rule = "SBM7001", Component = component, Reason = "r" }])).Diagnostics);

    /// <summary>
    ///     Proves that a full purl reference names exactly the component with that qualifiers and subpath, even when other
    ///     components share the name and the version.
    /// </summary>
    [Fact]
    public void WaiverEngine_ApplyOptions_FullPurlWithQualifiers_NamesTheExactComponent()
    {
        // Arrange: three components that differ only in a qualifier or the subpath
        var model = ConformanceFixtures.ConformantModel();
        var linux = AddPurl(model, "pkg:nuget/Qual.Pkg@1.0.0?os=linux");
        var windows = AddPurl(model, "pkg:nuget/Qual.Pkg@1.0.0?os=windows");
        var sub = AddPurl(model, "pkg:generic/tool@2.0#bin/x64");
        AddPurl(model, "pkg:generic/tool@2.0#bin/arm64");

        // Act
        WaiverEngine.ApplyOptions(model, [
            new SbomWaiver { Rule = "SBM7001", Component = "purl:pkg:nuget/Qual.Pkg@1.0.0?os=windows", Reason = "win" },
            new SbomWaiver { Rule = "SBM7001", Component = "purl:pkg:generic/tool@2.0#bin/x64", Reason = "sub" },
        ]);

        // Assert: only the named components record a waiver
        Assert.Empty(WaiverProperties.Read(linux));
        Assert.Equal("win", Assert.Single(WaiverProperties.Read(windows)).Reason);
        Assert.Equal("sub", Assert.Single(WaiverProperties.Read(sub)).Reason);
        Assert.Equal(2, model.Components.Values.Count(c => WaiverProperties.Read(c).Count > 0));
    }

    /// <summary>
    ///     Proves that a purl that leaves out the qualifiers of several components is refused as ambiguous, with the
    ///     candidates and the remedy, and that the model stays unchanged.
    /// </summary>
    [Theory]
    [InlineData("purl:pkg:nuget/Qual.Pkg@1.0.0")]
    [InlineData("purl:pkg:nuget/qual.pkg@1.0.0")]
    public void WaiverEngine_ApplyOptions_PurlWithoutQualifiersOfSeveral_Sbm4009WithCandidates(string reference)
    {
        // Arrange: two components with the same base identity
        var model = ConformanceFixtures.ConformantModel();
        AddPurl(model, "pkg:nuget/Qual.Pkg@1.0.0?os=linux");
        AddPurl(model, "pkg:nuget/Qual.Pkg@1.0.0?os=windows");

        // Act
        var diagnostic = Refuse(model, reference);

        // Assert
        Assert.Equal("SBM4009", diagnostic.Code);
        Assert.Contains("matches 2 components (pkg:nuget/Qual.Pkg@1.0.0?os=linux, pkg:nuget/Qual.Pkg@1.0.0?os=windows)", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("full package URL with its qualifiers and subpath, or the decoration id", diagnostic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(model.Components.Values, c => WaiverProperties.Read(c).Count > 0);
    }

    /// <summary>
    ///     Proves that the qualifiers and the subpath may be left out when exactly one component has the base identity,
    ///     that the exact component wins when it is one of several, and that a qualifier that no component has matches
    ///     nothing instead of falling back to the base identity.
    /// </summary>
    [Fact]
    public void WaiverEngine_ApplyOptions_PurlOmittingQualifiers_AcceptedOnlyWhenUnique()
    {
        // Arrange: one component with a qualifier, and a pair of which one has none
        var model = ConformanceFixtures.ConformantModel();
        var single = AddPurl(model, "pkg:nuget/Single.Pkg@1.0.0?repository_url=https%3A%2F%2Ffeed.example%2Fv3");
        var plain = AddPurl(model, "pkg:nuget/Pair.Pkg@1.0.0");
        AddPurl(model, "pkg:nuget/Pair.Pkg@1.0.0?os=linux");

        // Act
        WaiverEngine.ApplyOptions(model, [
            new SbomWaiver { Rule = "SBM7001", Component = "purl:pkg:nuget/Single.Pkg@1.0.0", Reason = "unique" },
            new SbomWaiver { Rule = "SBM7001", Component = "purl:pkg:nuget/Pair.Pkg@1.0.0", Reason = "exact" },
        ]);

        // Assert
        Assert.Equal("unique", Assert.Single(WaiverProperties.Read(single)).Reason);
        Assert.Equal("exact", Assert.Single(WaiverProperties.Read(plain)).Reason);
        Assert.Equal("SBM4005", Refuse(model, "purl:pkg:nuget/Single.Pkg@1.0.0?os=linux").Code);
        Assert.Equal("SBM4005", Refuse(model, "purl:pkg:nuget/Pair.Pkg@1.0.0#sub").Code);
    }

    /// <summary>
    ///     Proves that a purl reference is normalized like a component purl (type, case rules of the type, qualifier order
    ///     and the subpath) before it is compared.
    /// </summary>
    [Theory]
    [InlineData("purl:PKG:GitHub/Some-Org/Repo@1.0?b=2&a=1#src/x", "pkg:github/some-org/repo@1.0?a=1&b=2#src/x")]
    [InlineData("purl:pkg:nuget/NORM.pkg@1.0.0.0?os=linux", "pkg:nuget/Norm.Pkg@1.0.0?os=linux")]
    [InlineData("purl:pkg:pypi/My_Module@2.0", "pkg:pypi/my-module@2.0")]
    public void WaiverEngine_ApplyOptions_PurlReference_NormalizedBeforeMatching(string reference, string purl)
    {
        // Arrange: a component whose purl is in canonical form, beside one that differs in a qualifier
        var model = ConformanceFixtures.ConformantModel();
        var component = AddPurl(model, purl);
        AddPurl(model, purl + (purl.Contains('?', StringComparison.Ordinal) ? "&z=9" : "?z=9"));

        // Act
        WaiverEngine.ApplyOptions(model, [new SbomWaiver { Rule = "SBM7001", Component = reference, Reason = "n" }]);

        // Assert
        Assert.Equal("n", Assert.Single(WaiverProperties.Read(component)).Reason);
    }

    /// <summary>
    ///     Proves that a component name that several components share is refused with the candidates, whatever the letter
    ///     case.
    /// </summary>
    [Fact]
    public void WaiverEngine_ApplyOptions_NameOfSeveralComponents_Sbm4009WithCandidates()
    {
        // Arrange: two components with one name and different purls
        var model = ConformanceFixtures.ConformantModel();
        AddPurl(model, "pkg:nuget/Shared@1.0.0?os=linux");
        AddPurl(model, "pkg:nuget/Shared@1.0.0?os=windows");

        // Act
        var diagnostic = Refuse(model, "SHARED");

        // Assert
        Assert.Equal("SBM4009", diagnostic.Code);
        Assert.Contains("(pkg:nuget/Shared@1.0.0?os=linux, pkg:nuget/Shared@1.0.0?os=windows)", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Reads a decoration that holds waivers only (or waivers and one component).
    /// </summary>
    /// <param name="text">The text after the schema line.</param>
    /// <param name="name">The source name.</param>
    /// <returns>The data and a source name.</returns>
    private static (DecorationData Data, string SourceName) Decoration(string text, string name = "extras.decoration.yaml") =>
        (DecorationFileReader.Read("schema: sbommark-decoration/1\n" + text, name, null), name);

    /// <summary>
    ///     Proves that the waivers of the caller (options and decorations) are resolved against a loaded model without
    ///     recording anything: a decoration waiver names the subject, a package URL or the id that the generation recorded,
    ///     an option names a component as it does in a generation, and the model is unchanged.
    /// </summary>
    [Fact]
    public void WaiverEngine_Supplied_OptionsAndDecorations_ResolvedAndNothingRecorded()
    {
        // Arrange: a loaded model with a component that carries the id of a decoration component, and a package
        var model = ConformanceFixtures.ConformantModel();
        var native = CorpusModels.AddPackage(model, "Native.Core", "1.0", "Acme");
        native.Properties[DecorationEngine.IdProperty] = "native";
        var package = CorpusModels.AddPackage(model, "Some.Package", "1.2.3", "Acme");
        var before = model.Components.Values.Sum(c => c.Properties.Count);
        var decoration = Decoration("""
            components:
              - id: native
                name: Native.Core
            waivers:
              - { rule: SBM7001, component: subject, reason: one, reviewed-by: me, until: 2027-06-30 }
              - { rule: SBM7001, component: native, reason: two }
              - { rule: SBM7101, component: "purl:pkg:nuget/Some.Package@1.2.3", reason: three }
            """);

        // Act
        var supplied = WaiverEngine.Supplied(
            model,
            [new SbomWaiver { Rule = "SBM7101", Component = "Native.Core", Reason = "four" }],
            [decoration]);

        // Assert
        Assert.Equal(
            [
                (model.Subject!.Key, "SBM7001", "one"),
                (native.Key, "SBM7001", "two"),
                (package.Key, "SBM7101", "three"),
                (native.Key, "SBM7101", "four"),
            ],
            supplied.Select(s => (s.Key, s.Waiver.Rule, s.Waiver.Reason)));
        Assert.Equal(new DateOnly(2027, 6, 30), supplied[0].Waiver.Until);
        Assert.Equal(before, model.Components.Values.Sum(c => c.Properties.Count));
    }

    /// <summary>
    ///     Proves that a decoration id that the loaded model does not record is SBM4005 that says where the id is found,
    ///     that an ambiguous package URL of a decoration is SBM4009, and that every problem is reported.
    /// </summary>
    [Fact]
    public void WaiverEngine_Supplied_DecorationReferenceNotResolvable_Errors()
    {
        // Arrange: a model without the decoration id, and two components that share a base package URL
        var model = ConformanceFixtures.ConformantModel();
        AddPurl(model, "pkg:nuget/Qual.Pkg@1.0.0?os=linux");
        AddPurl(model, "pkg:nuget/Qual.Pkg@1.0.0?os=windows");
        var decoration = Decoration("""
            components:
              - id: native
                name: Native.Core
            waivers:
              - { rule: SBM7001, component: native, reason: one }
              - { rule: SBM7001, component: "purl:pkg:nuget/Qual.Pkg@1.0.0", reason: two }
              - { rule: SBM7101, component: "purl:pkg:nuget/Missing@9.9.9", reason: three }
            """);

        // Act
        var diagnostics = Assert.Throws<SbomException>(() => WaiverEngine.Supplied(model, [], [decoration])).Diagnostics;

        // Assert
        Assert.Equal(["SBM4005", "SBM4009", "SBM4005"], diagnostics.Select(d => d.Code));
        Assert.Contains("sbommark:decorationId", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains("matches 2 components", diagnostics[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same waiver from two sources is accepted once (so a check accepts the decorations and options of a
    ///     generation), and that a different waiver for the same rule and component, or the same waiver twice from one
    ///     source, is SBM4006.
    /// </summary>
    [Fact]
    public void WaiverEngine_Supplied_SameRuleAndComponent_IdenticalFromTwoSourcesAcceptedOtherwiseSbm4006()
    {
        // Arrange
        var model = ConformanceFixtures.ConformantModel();
        var decoration = Decoration("waivers:\n  - { rule: SBM7001, component: subject, reason: same, reviewed-by: me }\n");
        var other = Decoration("waivers:\n  - { rule: SBM7001, component: subject, reason: same, reviewed-by: me }\n", "other.yaml");
        var different = Decoration("waivers:\n  - { rule: SBM7001, component: subject, reason: different }\n", "different.yaml");
        var same = new SbomWaiver { Rule = "SBM7001", Component = "Demo.Good", Reason = "same", ReviewedBy = "me" };
        var again = new SbomWaiver { Rule = "SBM7001", Component = "subject", Reason = "same", ReviewedBy = "me" };

        // Act
        var accepted = WaiverEngine.Supplied(model, [same], [decoration, other]);
        var clash = Assert.Throws<SbomException>(() => WaiverEngine.Supplied(model, [], [decoration, different]));
        var twice = Assert.Throws<SbomException>(() => WaiverEngine.Supplied(model, [same, again], []));

        // Assert
        Assert.Single(accepted);
        Assert.Equal("SBM4006", Assert.Single(clash.Diagnostics).Code);
        Assert.Equal("SBM4006", Assert.Single(twice.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the waivers that a model records are listed as recorded unless the caller supplied a waiver of the
    ///     same rule for the same component, ordered by rule and component name.
    /// </summary>
    [Fact]
    public void WaiverEngine_Recorded_SuppliedOnesLeftOutOthersOrdered()
    {
        // Arrange: three records on two components
        var model = ConformanceFixtures.ConformantModel();
        var b = CorpusModels.AddPackage(model, "B.Pkg", "1.0.0", "Acme");
        var a = CorpusModels.AddPackage(model, "A.Pkg", "1.0.0", "Acme");
        WaiverProperties.Write(b, new WaiverRecord("SBM7001", "b1", null, null));
        WaiverProperties.Write(b, new WaiverRecord("SBM7003", "b3", "me", new DateOnly(2027, 1, 2)));
        WaiverProperties.Write(a, new WaiverRecord("SBM7001", "a1", null, null));

        // Act
        var all = WaiverEngine.Recorded(model, []);
        var left = WaiverEngine.Recorded(model, [new AppliedWaiver(a.Key, new WaiverRecord("SBM7001", "other", null, null))]);

        // Assert
        Assert.Equal(["SBM7001:A.Pkg", "SBM7001:B.Pkg", "SBM7003:B.Pkg"], all.Select(r => r.Rule + ":" + r.Component));
        Assert.Equal(["SBM7001:B.Pkg", "SBM7003:B.Pkg"], left.Select(r => r.Rule + ":" + r.Component));
        Assert.Equal(("me", "2027-01-02"), (left[1].ReviewedBy, left[1].Until));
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
