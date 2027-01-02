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
    ///     Proves that each of the sixteen BSI rules passes the conformant sample, fails the sample with its defect,
    ///     and cites its clause.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_BsiRules_EveryRule_PositiveAndNegativeFixture()
    {
        // Act / Assert: the sixteen rules SBM7201 to SBM7216 each have a fixture pair
        var codes = CodesOf(ConformanceFixtures.Bsi).ToList();
        Assert.Equal(16, codes.Count);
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
        var policy = Path.Join(Path.GetTempPath(), $"policy-{Guid.NewGuid():N}.yaml");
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
    ///     Proves that a license policy file with hostile or unbounded YAML is rejected by the check with SBM7305 that
    ///     names the reason, the line and the column, and that the check does not end the process.
    /// </summary>
    /// <param name="kind">The kind of input (see the cases).</param>
    /// <param name="reason">Text that the message must contain.</param>
    [Theory]
    [InlineData("nesting", "maximum nesting depth of 64")]
    [InlineData("alias-bomb", "100000")]
    [InlineData("repeated-key", "the key 'allow' is a duplicate")]
    [InlineData("unknown-tag", "the tag '!custom' is not allowed")]
    public void ConformanceSubsystem_HostilePolicyYaml_RejectedSbm7305WithPosition(string kind, string reason)
    {
        // Arrange: a conformant document and a policy file of the kind
        const string head = "schema: sbommark-license-policy/1\n";
        var text = kind switch
        {
            "nesting" => head + "allow: " + Decoration.YamlLoaderTests.Nested(64) + "\n",
            "alias-bomb" => head + Decoration.YamlLoaderTests.AliasBomb(),
            "repeated-key" => head + "allow: [MIT]\nallow: [MIT]\n",
            "unknown-tag" => head + "allow: !custom [MIT]\n",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        var document = Document(ConformanceFixtures.ConformantModel());
        var policy = Path.Join(Path.GetTempPath(), $"policy-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(policy, text);
        try
        {
            // Act: check the policy
            var exception = Assert.Throws<SbomException>(() => document.Check(new SbomCheckOptions { LicensePolicyPath = policy }));

            // Assert: SBM7305 with the reason and a line and column, at the policy file
            var diagnostic = Assert.Single(exception.Diagnostics);
            Assert.Equal("SBM7305", diagnostic.Code);
            Assert.Contains(reason, diagnostic.Message, StringComparison.Ordinal);
            Assert.Matches(@"\(line \d+, column \d+\)", diagnostic.Message);
            Assert.Equal(policy, diagnostic.Location);
        }
        finally
        {
            File.Delete(policy);
        }
    }

    /// <summary>
    ///     Proves that a license policy file that shares values through anchors and aliases within the bound is
    ///     evaluated like the same file written out.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_PolicyAliasesWithinBound_Evaluated()
    {
        // Arrange: a GPL dependency, and a policy whose deny list is an alias of an anchored list
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Gpl.Dependency", c =>
        {
            c.DeclaredLicense = LicenseValue.Parse("GPL-3.0-only");
            c.ConcludedLicense = LicenseValue.Parse("GPL-3.0-only");
        }, true, true);
        var policy = Path.Join(Path.GetTempPath(), $"policy-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(
            policy,
            "schema: sbommark-license-policy/1\ndeny: &copyleft [GPL-3.0-only, AGPL-3.0-only]\n" +
            "exceptions:\n  - match: Not.Present\n    reason: &why Reviewed\n  - match: Also.Not.Present\n    reason: *why\n");
        try
        {
            // Act: check the policy
            var findings = Document(model).Check(new SbomCheckOptions { LicensePolicyPath = policy });

            // Assert: the denied dependency is the one finding
            var finding = Assert.Single(findings);
            Assert.Equal("SBM7301", finding.Code);
            Assert.Contains("Gpl.Dependency", finding.Message, StringComparison.Ordinal);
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

    /// <summary>
    ///     Gets a CycloneDX document from another generator: a component marked <c>scope: excluded</c> with no
    ///     <c>dependencies</c> entry that reaches it.
    /// </summary>
    /// <returns>The document bytes.</returns>
    private static byte[] ExcludedWithoutDependencyEntry() => System.Text.Encoding.UTF8.GetBytes(
        "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1," +
        "\"metadata\":{\"timestamp\":\"2025-01-01T00:00:00Z\",\"component\":{\"type\":\"application\",\"bom-ref\":\"app\"," +
        "\"name\":\"App\",\"version\":\"1.0.0\",\"supplier\":{\"name\":\"Acme\",\"url\":[\"https://acme.example\"]}}}," +
        "\"components\":[{\"type\":\"library\",\"bom-ref\":\"tool\",\"name\":\"Analyzer.One\",\"version\":\"1.0.0\"," +
        "\"scope\":\"excluded\"}],\"dependencies\":[{\"ref\":\"app\"}]}");

    /// <summary>
    ///     Proves that a component with <c>scope: excluded</c> that no dependency entry reaches is skipped by
    ///     default and evaluated with the strict option, and that it is still skipped after a round trip through
    ///     CycloneDX (<c>scope: excluded</c> and a dependency entry) and through SPDX (<c>BUILD_TOOL_OF</c>).
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_DeliveryScope_ExcludedWithoutDependencyEntry_SkippedByDefaultEvaluatedStrict()
    {
        // Arrange: the foreign document, and its CycloneDX and SPDX copies
        var original = Load(ExcludedWithoutDependencyEntry());
        var cyclone = Save(original, SbomFormat.CycloneDx).Bytes;
        var spdx = Save(original, SbomFormat.Spdx).Bytes;
        var documents = new[] { ("original", original), ("cyclonedx", Load(cyclone)), ("spdx", Load(spdx)) };
        var profiles = new[] { ConformanceFixtures.Ntia, ConformanceFixtures.Cisa };

        // Act / Assert: the analyzer is skipped by default and named by the strict evaluation, in every copy
        foreach (var (name, document) in documents)
        {
            var findings = document.Check(new SbomCheckOptions { Profiles = profiles });
            Assert.True(findings.Any(f => f.Code == "SBM7307" && f.Message.Contains("Analyzer.One", StringComparison.Ordinal)), $"{name}: skipped");
            Assert.DoesNotContain(findings, f => f.Code != "SBM7307" && f.Message.Contains("Analyzer.One", StringComparison.Ordinal));
            var strict = document.Check(new SbomCheckOptions { Profiles = profiles, IncludeExcluded = true });
            Assert.DoesNotContain(strict, f => f.Code == "SBM7307");
            Assert.True(strict.Any(f => f.Code == "SBM7001" && f.Message.Contains("Analyzer.One", StringComparison.Ordinal)), $"{name}: strict");
        }

        // The CycloneDX copy says it again, and the SPDX copy says it as a build tool of the subject
        using var json = System.Text.Json.JsonDocument.Parse(cyclone);
        var tool = json.RootElement.GetProperty("components").EnumerateArray()
            .Single(c => c.GetProperty("name").GetString() == "Analyzer.One");
        Assert.Equal("excluded", tool.GetProperty("scope").GetString());
        Assert.Contains("BUILD_TOOL_OF", System.Text.Encoding.UTF8.GetString(spdx), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Gets a model with a runtime dependency and a build-only analyzer that fails the NTIA supplier rule, the CISA
    ///     license rule and the BSI creator rule.
    /// </summary>
    /// <param name="scope">The scope of the relationship that reaches the analyzer.</param>
    /// <returns>The model.</returns>
    private static SbomModel ModelWithAnalyzer(DependencyScope scope)
    {
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddScoped(model, "Analyzer.One", c =>
        {
            c.Supplier = null;
            c.Manufacturer = null;
            c.DeclaredLicense = LicenseValue.NoAssertion;
            c.ConcludedLicense = LicenseValue.NoAssertion;
            c.ConcludedProvenance = null;
        }, scope);
        return model;
    }

    /// <summary>
    ///     Proves that every profile skips the component that does not ship by default, in generation and in a check,
    ///     and evaluates it with the strict option.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_DeliveryScope_EveryProfile_SkipsExcludedByDefault()
    {
        // Arrange: a model with a build-only analyzer that fails a rule of each profile
        var model = ModelWithAnalyzer(DependencyScope.Build);

        // Act: generation-time evaluation (default and strict) and a check of the document (default and strict)
        var generation = RuleEngine.EvaluateForGeneration(model, RuleEngine.ProfileNames);
        var generationStrict = RuleEngine.EvaluateForGeneration(model, RuleEngine.ProfileNames, includeExcluded: true);
        var check = Document(model).Check(new SbomCheckOptions { Profiles = RuleEngine.ProfileNames });
        var checkStrict = Document(model).Check(new SbomCheckOptions { Profiles = RuleEngine.ProfileNames, IncludeExcluded = true });

        // Assert: by default one information; strict names the analyzer in a rule of each profile
        Assert.Equal(["SBM7307"], generation.Select(f => f.Code));
        Assert.Equal(["SBM7307"], check.Select(f => f.Code));
        foreach (var findings in new[] { generationStrict, checkStrict })
        {
            Assert.Equal(["SBM7001", "SBM7102", "SBM7203", "SBM7207", "SBM7214"], findings.Select(f => f.Code));
        }
    }

    /// <summary>
    ///     Proves that a CycloneDX document with <c>scope: excluded</c> and SPDX documents with each of the build and
    ///     development relationship types give the same decision, and that a relationship that ships does not.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_DeliveryScope_CycloneDxExcludedAndSpdxBuildToolOf_SameDecision()
    {
        // Arrange: the model saved as CycloneDX and as SPDX, once with a build and once with a development scope
        var documents = new List<(string Name, SbomDocument Document, bool Skipped)>();
        foreach (var scope in new[] { DependencyScope.Build, DependencyScope.Development })
        {
            var model = ModelWithAnalyzer(scope);
            documents.Add(($"cyclonedx-{scope}", Load(Save(Document(model), SbomFormat.CycloneDx).Bytes), true));
            var spdx = System.Text.Encoding.UTF8.GetString(Save(Document(model), SbomFormat.Spdx).Bytes);
            var type = scope == DependencyScope.Build ? "BUILD_TOOL_OF" : "DEV_DEPENDENCY_OF";
            Assert.Contains(type, spdx, StringComparison.Ordinal);

            // Every relationship type that the SPDX specification gives for a tool or a dependency of the build
            foreach (var other in new[] { "BUILD_TOOL_OF", "DEV_TOOL_OF", "DEV_DEPENDENCY_OF", "TEST_DEPENDENCY_OF", "TEST_TOOL_OF" })
            {
                documents.Add(($"spdx-{other}", Load(System.Text.Encoding.UTF8.GetBytes(spdx.Replace(type, other, StringComparison.Ordinal))), true));
            }

            // BUILD_DEPENDENCY_OF is a compile-scope dependency that ships
            documents.Add(($"spdx-BUILD_DEPENDENCY_OF-{scope}", Load(System.Text.Encoding.UTF8.GetBytes(spdx.Replace(type, "BUILD_DEPENDENCY_OF", StringComparison.Ordinal))), false));
        }

        // Act / Assert: the same profiles that apply to the format give the same decision
        foreach (var (name, document, skipped) in documents)
        {
            var codes = document.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Ntia, ConformanceFixtures.Cisa] })
                .Select(f => f.Code).ToList();
            var strict = document.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Ntia, ConformanceFixtures.Cisa], IncludeExcluded = true })
                .Select(f => f.Code).ToList();
            Assert.True(skipped == codes.SequenceEqual(["SBM7307"]), $"{name}: {string.Join(", ", codes)}");
            Assert.True(strict.SequenceEqual(["SBM7001", "SBM7102"]), $"{name} strict: {string.Join(", ", strict)}");
        }

        // The BSI profile of the CycloneDX documents skips the analyzer as well
        var cyclone = documents.First(d => d.Name.StartsWith("cyclonedx", StringComparison.Ordinal)).Document;
        Assert.Equal(["SBM7307"], cyclone.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] }).Select(f => f.Code));
    }

    /// <summary>
    ///     Proves that a runtime dependency that only a build tool reaches is skipped in the same way at pack time and
    ///     in a check of a CycloneDX or SPDX document, and is evaluated again with the strict option.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_DeliveryScope_RuntimeDependencyOfBuildTool_SameDecisionInBothFormats()
    {
        // Arrange: subject -> tool (build) -> library (runtime), generated, saved as CycloneDX and as SPDX, and loaded
        var model = ConformanceFixtures.ConformantModel();
        var tool = ConformanceFixtures.AddScoped(model, "Build.Tool", c => c.Supplier = null, DependencyScope.Build);
        var library = ConformanceFixtures.AddDependency(model, "Tool.Library", c => c.Supplier = null, linked: false, hash: true);
        CorpusModels.Depend(model, tool.Key, library.Key, DependencyScope.Runtime);
        var documents = new[]
        {
            ("generated", Document(model)),
            ("cyclonedx", Load(Save(Document(model), SbomFormat.CycloneDx).Bytes)),
            ("spdx", Load(Save(Document(model), SbomFormat.Spdx).Bytes)),
        };

        // Act / Assert: the same decision everywhere, and both are evaluated when strict
        Assert.Equal(["SBM7307"], RuleEngine.EvaluateForGeneration(model, [ConformanceFixtures.Ntia]).Select(f => f.Code));
        foreach (var (name, document) in documents)
        {
            var findings = document.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Ntia] });
            var information = Assert.Single(findings);
            Assert.True(information.Code == "SBM7307" &&
                        information.Message.Contains("2 skipped (Build.Tool, Tool.Library)", StringComparison.Ordinal),
                $"{name}: {information.Code} {information.Message}");
            var strict = Assert.Single(document.Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Ntia], IncludeExcluded = true }));
            Assert.True(strict.Code == "SBM7001" && strict.Message.Contains("2 affected", StringComparison.Ordinal), $"{name} strict");
        }
    }

    /// <summary>
    ///     Proves that the strict option evaluates every listed component of every profile, so a document that has only
    ///     build-only defects is clean by default and fails when strict.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_DeliveryScope_IncludeExcluded_EvaluatesAll()
    {
        // Arrange: a loaded CycloneDX document with a build-only analyzer
        var document = Load(Save(Document(ModelWithAnalyzer(DependencyScope.Build)), SbomFormat.CycloneDx).Bytes);

        // Act
        var byDefault = document.Check(new SbomCheckOptions { Profiles = RuleEngine.ProfileNames });
        var strict = document.Check(new SbomCheckOptions { Profiles = RuleEngine.ProfileNames, IncludeExcluded = true });

        // Assert: by default only information, and no warning; strict names the analyzer
        Assert.All(byDefault, f => Assert.Equal(SbomSeverity.Info, f.Severity));
        Assert.Contains(byDefault, f => f.Code == "SBM7307" && f.Message.Contains("Analyzer.One", StringComparison.Ordinal));
        Assert.DoesNotContain(strict, f => f.Code == "SBM7307");
        Assert.Contains(strict, f => f.Code == "SBM7001" && f.Message.Contains("Analyzer.One", StringComparison.Ordinal));
        Assert.Contains(strict, f => f.Code == "SBM7203" && f.Message.Contains("Analyzer.One", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that content with no file of its own that a component with a file contains is left out of the BSI file
    ///     rules by the generated model and by the same model saved as CycloneDX and loaded, while a look-alike that is
    ///     only depended on is reported by both, the same way (decision D59).
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_EmbeddedContent_GeneratedAndLoaded_SameDecision()
    {
        // Arrange: embedded content that the subject contains, and a look-alike that the subject only depends on
        var model = ConformanceFixtures.ConformantModel();
        static void NoFile(DemaConsulting.SbomMark.Model.Component c)
        {
            c.FileName = null;
            c.Classification.Executable = null;
            c.Classification.Archive = null;
            c.Classification.Structured = null;
            c.Kind = ComponentKind.Data;
        }

        var embedded = ConformanceFixtures.AddDependency(model, "Embedded.Lexicon", NoFile, linked: false, hash: false);
        model.Relationships.Add(new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, embedded.Key));
        ConformanceFixtures.AddDependency(model, "Plain.Data", NoFile, linked: true, hash: false);

        // Act: check the generated model and the saved and loaded document
        var generated = ConformanceFixtures.Check(model, ConformanceFixtures.Bsi);
        var loaded = Load(Save(Document(model), SbomFormat.CycloneDx).Bytes)
            .Check(new SbomCheckOptions { Profiles = [ConformanceFixtures.Bsi] });

        // Assert: only the look-alike is named, with the same findings in both
        Assert.Equal(["SBM7205", "SBM7208", "SBM7209"], generated.Select(f => f.Code));
        Assert.All(generated, f => Assert.Contains("Plain.Data", f.Message, StringComparison.Ordinal));
        Assert.All(generated, f => Assert.DoesNotContain("Embedded.Lexicon", f.Message, StringComparison.Ordinal));
        Assert.Equal(generated.Select(f => (f.Code, f.Message)), loaded.Select(f => (f.Code, f.Message)));
    }

    /// <summary>
    ///     Proves that a license policy exception pattern with many wildcards is matched against the names and purls of
    ///     the components of a document without the match timing out, and that a pattern with too many wildcards to
    ///     compile is an invalid policy (SBM7305).
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_PolicyPattern_ManyWildcards_CheckedWithoutTimeout()
    {
        // Arrange: a document whose component has a long name, and a policy exception that never matches it
        var model = ConformanceFixtures.ConformantModel();
        foreach (var component in model.Components.Values.Where(c => c != model.Subject))
        {
            component.Name = new string('a', 200);
        }

        var policy = Path.Join(Path.GetTempPath(), $"policy-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(policy, "schema: sbommark-license-policy/1\nallow: [MIT]\nexceptions:\n  - match: '*a*a*a*a*a*a*a*a*a*a*a*a*a*a*b'\n    reason: never\n");
        try
        {
            // Act
            var findings = Document(model).Check(new SbomCheckOptions { LicensePolicyPath = policy });
            File.WriteAllText(policy, "schema: sbommark-license-policy/1\nallow: [MIT]\nexceptions:\n  - match: '" + string.Concat(Enumerable.Repeat("*a", 1000)) + "'\n    reason: too many\n");
            var complex = Assert.Throws<SbomException>(() => Document(model).Check(new SbomCheckOptions { LicensePolicyPath = policy }));

            // Assert: the check completes and reports no internal error, and the pattern that cannot be compiled is SBM7305
            Assert.DoesNotContain(findings, f => f.Code == DiagnosticCatalog.InternalError);
            Assert.Equal("SBM7305", Assert.Single(complex.Diagnostics).Code);
        }
        finally
        {
            File.Delete(policy);
        }
    }

    /// <summary>
    ///     Proves the waivers of the caller through the subsystem (issue 101): a valid waiver takes its component out of the
    ///     finding and lists it as waived, a waiver that has expired at the creation time of the SBOM returns the finding
    ///     and is reported as SBM7313, and a waiver that matches no finding is reported as stale (SBM7312), whatever the
    ///     date of today is. A waiver that the SBOM records itself is only listed.
    /// </summary>
    [Fact]
    public void ConformanceSubsystem_Waivers_AcceptedExpiredAndStale_ReportedFromTheCreationTime()
    {
        // Arrange: an SBOM created on 2026-06-01 with three components: one without a supplier and a waiver that holds
        // (until 2026-06-01), one without a supplier and a waiver that expired the day before, and one with a supplier
        // whose waiver of the supplier rule matches nothing; and a recorded waiver for a fourth gap
        var model = ConformanceFixtures.ConformantModel();
        model.Timestamp = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        ConformanceFixtures.AddDependency(model, "Holds.Package", c => c.Supplier = null, true, true);
        ConformanceFixtures.AddDependency(model, "Expired.Package", c => c.Supplier = null, true, true);
        ConformanceFixtures.AddDependency(model, "Stale.Package", _ => { }, true, true);
        var recorded = ConformanceFixtures.AddDependency(model, "Recorded.Package", c => c.Supplier = null, true, true);
        WaiverProperties.Write(recorded, new WaiverRecord("SBM7001", "recorded by the producer", null, null));

        // Act
        var result = Document(model).CheckDetailed(new SbomCheckOptions
        {
            Profiles = [ConformanceFixtures.Ntia],
            Waivers =
            [
                new SbomWaiver { Rule = "SBM7001", Component = "Holds.Package", Reason = "reviewed", ReviewedBy = "build-team", Until = "2026-06-01" },
                new SbomWaiver { Rule = "SBM7001", Component = "Expired.Package", Reason = "reviewed", ReviewedBy = "build-team", Until = "2026-05-31" },
                new SbomWaiver { Rule = "SBM7001", Component = "Stale.Package", Reason = "old gap", ReviewedBy = "build-team" },
            ],
        });

        // Assert: one waived component, the finding of the expired one and of the recorded one stays, and the expired and
        // the stale waiver are reported
        Assert.Equal(["Holds.Package"], result.Waived.Select(w => w.Component));
        Assert.Equal(["SBM7001", "SBM7312", "SBM7313"], result.Findings.Select(f => f.Code).Order(StringComparer.Ordinal));
        Assert.Contains("2 affected (Expired.Package, Recorded.Package)", Assert.Single(result.Findings, f => f.Code == "SBM7001").Message, StringComparison.Ordinal);
        Assert.Equal("Recorded.Package", Assert.Single(result.RecordedWaivers).Component);
    }
}
