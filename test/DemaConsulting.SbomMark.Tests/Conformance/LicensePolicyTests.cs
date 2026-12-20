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
///     Unit tests for the <see cref="LicensePolicy"/> class.
/// </summary>
public class LicensePolicyTests
{
    /// <summary>
    ///     A policy that allows MIT and Apache-2.0 only.
    /// </summary>
    private const string PermissivePolicy = "schema: sbommark-license-policy/1\nallow: [MIT, Apache-2.0]\n";

    /// <summary>
    ///     Builds a model whose subject is an MIT package and whose dependencies have the given declared licenses.
    /// </summary>
    /// <param name="licenses">The package id and declared license (text, or null for NOASSERTION) of each dependency.</param>
    /// <returns>The model.</returns>
    private static SbomModel ModelWith(params (string Id, string? License)[] licenses)
    {
        var model = CorpusModels.NewGenerated("Demo.Mit", "1.0.0");
        model.Subject!.DeclaredLicense = LicenseValue.Parse("MIT");
        foreach (var (id, license) in licenses)
        {
            var component = CorpusModels.AddPackage(model, id, "1.0.0", "Supplier");
            component.DeclaredLicense = license == null ? LicenseValue.NoAssertion : LicenseValue.Parse(license);
            CorpusModels.Depend(model, model.Subject.Key, component.Key, DependencyScope.Runtime);
        }

        return model;
    }

    /// <summary>
    ///     Evaluates a policy text over a model.
    /// </summary>
    /// <param name="policy">The policy YAML.</param>
    /// <param name="model">The model.</param>
    /// <returns>The diagnostics.</returns>
    private static IReadOnlyList<SbomDiagnostic> Evaluate(string policy, SbomModel model) =>
        LicensePolicy.Parse(policy, "policy.yaml").Evaluate(model, int.MaxValue);

    /// <summary>
    ///     Proves that a GPL component of an MIT package is reported as not allowed (SBM7302), and as denied (SBM7301)
    ///     when the deny list names it; an allowed component passes.
    /// </summary>
    [Fact]
    public void LicensePolicy_Evaluate_GplComponentInMitPackage_ReportedAsNotAllowedOrDenied()
    {
        // Arrange: a GPL dependency and an Apache-2.0 dependency of an MIT subject
        var model = ModelWith(("Gpl.Library", "GPL-3.0-only"), ("Apache.Library", "Apache-2.0"));

        // Act: evaluate an allow list, and a deny list
        var notAllowed = Evaluate(PermissivePolicy, model);
        var denied = Evaluate("schema: sbommark-license-policy/1\ndeny: [GPL-3.0-only]\n", model);

        // Assert: SBM7302 with the allow list and SBM7301 with the deny list, both naming the component and its license
        var finding = Assert.Single(notAllowed);
        Assert.Equal(("SBM7302", SbomSeverity.Error), (finding.Code, finding.Severity));
        Assert.Contains("Gpl.Library (GPL-3.0-only)", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Apache.Library", finding.Message, StringComparison.Ordinal);
        var deniedFinding = Assert.Single(denied);
        Assert.Equal(("SBM7301", SbomSeverity.Error), (deniedFinding.Code, deniedFinding.Severity));
    }

    /// <summary>
    ///     Proves that an OR expression passes when any branch is allowed, that an AND expression needs every term,
    ///     and that a denied term fails an AND but not an OR with an allowed branch.
    /// </summary>
    [Fact]
    public void LicensePolicy_Evaluate_OrAndExpressions_AnyBranchOrAllTerms()
    {
        // Arrange: four expressions over MIT and GPL-3.0-only
        var model = ModelWith(
            ("Or.One", "MIT OR GPL-3.0-only"),
            ("And.One", "MIT AND GPL-3.0-only"),
            ("Or.Both", "GPL-2.0-only OR GPL-3.0-only"),
            ("And.Both", "MIT AND Apache-2.0"));

        // Act: evaluate the allow list, and a deny list
        var allowed = Evaluate(PermissivePolicy, model);
        var denied = Evaluate("schema: sbommark-license-policy/1\ndeny: [GPL-3.0-only]\n", model);

        // Assert: the OR with an allowed branch and the AND of allowed terms pass; the other two fail the allow list
        var finding = Assert.Single(allowed);
        Assert.Equal("SBM7302", finding.Code);
        Assert.Contains("And.One", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Or.Both", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Or.One", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("And.Both", finding.Message, StringComparison.Ordinal);

        // Assert: with a deny list alone, the OR with an allowed branch passes, the AND with a denied term is denied,
        // and an OR of two licenses where only one is denied passes
        var deniedFinding = Assert.Single(denied);
        Assert.Equal("SBM7301", deniedFinding.Code);
        Assert.Contains("And.One", deniedFinding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Or.One", deniedFinding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Or.Both", deniedFinding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a WITH term matches the list entry of its license, and that a <c>+</c> term matches the
    ///     <c>-or-later</c> identifier.
    /// </summary>
    [Fact]
    public void LicensePolicy_Evaluate_WithExceptionAndOrLater_MatchBaseLicense()
    {
        // Arrange: a license with an exception, and an or-later license
        var model = ModelWith(("With.Exception", "GPL-2.0-only WITH Classpath-exception-2.0"), ("Or.Later", "GPL-2.0+"));

        // Act: allow the base license; deny the or-later identifier
        var allowed = Evaluate("schema: sbommark-license-policy/1\nallow: [GPL-2.0-only, MIT]\n", model);
        var denied = Evaluate("schema: sbommark-license-policy/1\ndeny: [GPL-2.0-or-later]\n", model);

        // Assert: the exception term passes the allow list; the or-later term does not, and it is denied by its identifier
        var finding = Assert.Single(allowed);
        Assert.Contains("Or.Later", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("With.Exception", finding.Message, StringComparison.Ordinal);
        var deniedFinding = Assert.Single(denied);
        Assert.Equal("SBM7301", deniedFinding.Code);
        Assert.Contains("Or.Later", deniedFinding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the concluded license is evaluated in preference to the declared license.
    /// </summary>
    [Fact]
    public void LicensePolicy_Evaluate_ConcludedLicense_PreferredOverDeclared()
    {
        // Arrange: a component declared GPL but concluded MIT
        var model = ModelWith(("Relicensed.Library", "GPL-3.0-only"));
        var component = model.Components.Values.First(c => c.Name == "Relicensed.Library");
        component.ConcludedLicense = LicenseValue.Parse("MIT");
        component.ConcludedProvenance = LicenseProvenance.Decoration;

        // Act: evaluate
        var findings = Evaluate(PermissivePolicy, model);

        // Assert: the concluded license passes
        Assert.Empty(findings);
    }

    /// <summary>
    ///     Proves that a license of NOASSERTION is an error, a warning or ignored, as the policy says, and that a
    ///     warning is the default.
    /// </summary>
    [Fact]
    public void LicensePolicy_Evaluate_NoAssertion_SeverityFromPolicy()
    {
        // Arrange: a component without a license assertion
        var model = ModelWith(("Silent.Library", null));

        // Act: evaluate with each setting and with the default
        var asError = Assert.Single(Evaluate("schema: sbommark-license-policy/1\nnoassertion: error\n", model));
        var asWarning = Assert.Single(Evaluate("schema: sbommark-license-policy/1\nnoassertion: warning\n", model));
        var byDefault = Assert.Single(Evaluate("schema: sbommark-license-policy/1\n", model));
        var ignored = Evaluate("schema: sbommark-license-policy/1\nnoassertion: ignore\n", model);

        // Assert: error SBM7303, warning SBM7304 (also the default), and nothing when ignored
        Assert.Equal(("SBM7303", SbomSeverity.Error), (asError.Code, asError.Severity));
        Assert.Equal(("SBM7304", SbomSeverity.Warning), (asWarning.Code, asWarning.Severity));
        Assert.Equal("SBM7304", byDefault.Code);
        Assert.Empty(ignored);
    }

    /// <summary>
    ///     Proves that an exception exempts a component by name pattern, by name and version, or by package URL.
    /// </summary>
    [Fact]
    public void LicensePolicy_Evaluate_ExceptionMatches_ExemptComponent()
    {
        // Arrange: four GPL components, three of which the policy exempts by name pattern, name@version and purl
        var model = ModelWith(
            ("Legacy.Core", "GPL-3.0-only"),
            ("Legacy.Extra", "GPL-3.0-only"),
            ("Exact.Version", "GPL-3.0-only"),
            ("Purl.Match", "GPL-3.0-only"),
            ("Not.Exempt", "GPL-3.0-only"));
        const string Policy = """
            schema: sbommark-license-policy/1
            allow: [MIT]
            exceptions:
              - match: "legacy.*"
                reason: Reviewed by legal
              - match: "Exact.Version@1.0.0"
                reason: Version reviewed
              - match: "pkg:nuget/Purl.Match@1.0.0"
                reason: Purl reviewed
            """;

        // Act: evaluate
        var finding = Assert.Single(Evaluate(Policy, model));

        // Assert: only the component without an exception is reported
        Assert.Equal("SBM7302", finding.Code);
        Assert.Contains("1 affected (Not.Exempt (GPL-3.0-only))", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an invalid policy file is rejected with SBM7305 and a reason, for every kind of mistake.
    /// </summary>
    /// <param name="policy">The policy text.</param>
    /// <param name="reason">Text that the message must contain.</param>
    [Theory]
    [InlineData("allow: [MIT]\n", "schema is required")]
    [InlineData("schema: other/1\n", "schema must be")]
    [InlineData("schema: sbommark-license-policy/1\nallowed: [MIT]\n", "unknown key 'allowed'")]
    [InlineData("schema: sbommark-license-policy/1\nallow: MIT\n", "allow must be a list")]
    [InlineData("schema: sbommark-license-policy/1\nallow: [NotALicense]\n", "not an SPDX license identifier")]
    [InlineData("schema: sbommark-license-policy/1\ndeny: [MIT OR Apache-2.0]\n", "one license identifier")]
    [InlineData("schema: sbommark-license-policy/1\nnoassertion: maybe\n", "noassertion must be")]
    [InlineData("schema: sbommark-license-policy/1\nexceptions:\n  - match: x\n", "reason is required")]
    [InlineData("schema: sbommark-license-policy/1\nexceptions:\n  - match: x\n    reason: y\n    extra: z\n", "match and reason only")]
    [InlineData("- a\n- b\n", "one YAML mapping")]
    [InlineData("schema: [unclosed\n", "invalid")]
    public void LicensePolicy_Parse_InvalidFile_ThrowsSbm7305(string policy, string reason)
    {
        // Act: parse the invalid text
        var exception = Assert.Throws<SbomException>(() => LicensePolicy.Parse(policy, "policy.yaml"));

        // Assert: SBM7305 with the reason and the source
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM7305", diagnostic.Code);
        Assert.Contains(reason, diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("policy.yaml", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that YAML that is hostile or outside the bounds of the reader is SBM7305 with the reason, the line
    ///     and the column, and never ends the process.
    /// </summary>
    /// <param name="kind">The kind of input (see the cases).</param>
    /// <param name="reason">Text that the message must contain.</param>
    /// <param name="position">The position that the message must name.</param>
    [Theory]
    [InlineData("nesting", "maximum nesting depth of 64", "(line 3, column 70)")]
    [InlineData("alias-bomb", "100000", "(line ")]
    [InlineData("repeated-key", "the key 'allow' is a duplicate", "(line 3, column 1)")]
    [InlineData("unknown-tag", "the tag '!custom' is not allowed", "(line 2, column 8)")]
    [InlineData("control-character", "character", "(line 2, column 12)")]
    [InlineData("malformed-second-document", "flow sequence", "(line 5, column 1)")]
    [InlineData("forward-alias", "the alias '*later' has no anchor before it", "(line 2, column 9)")]
    public void LicensePolicy_Parse_HostileYaml_ThrowsSbm7305WithPosition(string kind, string reason, string position)
    {
        // Arrange: the policy text of the kind
        const string head = "schema: sbommark-license-policy/1\n";
        var policy = kind switch
        {
            "nesting" => head + "allow: [MIT]\ndeny: " + new string('[', 64) + new string(']', 64) + "\n",
            "alias-bomb" => head + "allow: [MIT]\n" + Decoration.YamlLoaderTests.AliasBomb(),
            "repeated-key" => head + "allow: [MIT]\nallow: [MIT]\n",
            "unknown-tag" => head + "allow: !custom [MIT]\n",
            "control-character" => head + "allow: [MIT\u0001]\n",
            "malformed-second-document" => head + "allow: [MIT]\n---\nallow: [unclosed\n",
            "forward-alias" => head + "allow: [*later]\ndeny: &later [GPL-3.0-only]\n",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        // Act: parse the text
        var exception = Assert.Throws<SbomException>(() => LicensePolicy.Parse(policy, "policy.yaml"));

        // Assert: SBM7305 with the reason and the position, at the source
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM7305", diagnostic.Code);
        Assert.Contains(reason, diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains(position, diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("policy.yaml", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that a policy that reuses values through anchors and aliases within the bound is read.
    /// </summary>
    [Fact]
    public void LicensePolicy_Parse_AliasesWithinBound_Accepted()
    {
        // Act: an allow list reused as part of nothing else, and a reason shared by two exceptions
        var policy = LicensePolicy.Parse(
            "schema: sbommark-license-policy/1\nallow: &permissive [MIT, Apache-2.0]\nexceptions:\n" +
            "  - match: A\n    reason: &why Reviewed by legal\n  - match: B\n    reason: *why\n",
            "policy.yaml");

        // Assert: both exceptions are read, and the allow list applies
        Assert.Equal(2, policy.ExceptionCount);
        Assert.Empty(policy.Evaluate(ModelWith(("Dep.Mit", "MIT")), int.MaxValue));
    }

    /// <summary>
    ///     Proves that a policy file with a second YAML document is SBM7305.
    /// </summary>
    [Fact]
    public void LicensePolicy_Parse_SecondDocument_ThrowsSbm7305()
    {
        // Act: two valid documents
        var exception = Assert.Throws<SbomException>(() => LicensePolicy.Parse(
            PermissivePolicy + "---\n" + PermissivePolicy,
            "policy.yaml"));

        // Assert: SBM7305, one YAML mapping
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM7305", diagnostic.Code);
        Assert.Contains("the file must hold one YAML mapping", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a policy file is read from disk, and that a missing file is SBM7305.
    /// </summary>
    [Fact]
    public void LicensePolicy_Load_FileAndMissingFile_ReadsOrThrows()
    {
        // Arrange: a policy file with a list of allowed licenses and an exception
        var path = Path.Join(Path.GetTempPath(), $"policy-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(path, PermissivePolicy + "exceptions:\n  - match: x\n    reason: y\n");
        try
        {
            // Act: load it, and a file that does not exist
            var policy = LicensePolicy.Load(path);
            var missing = Assert.Throws<SbomException>(() => LicensePolicy.Load(path + ".missing"));

            // Assert: the exception is counted, and the missing file is SBM7305
            Assert.Equal(1, policy.ExceptionCount);
            Assert.Equal("SBM7305", Assert.Single(missing.Diagnostics).Code);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that an exception pattern with many wildcards is matched against a long component name without the
    ///     match timing out: the pattern is matched in time linear in the name.
    /// </summary>
    [Fact]
    public void LicensePolicy_Evaluate_ManyWildcardsLongName_EvaluatesWithoutTimeout()
    {
        // Arrange: a name of 200 letters a, which a backtracking match of the pattern would explore exponentially
        var model = ModelWith((new string('a', 200), "GPL-3.0-only"));
        const string Policy = """
            schema: sbommark-license-policy/1
            allow: [MIT]
            exceptions:
              - match: "*a*a*a*a*a*a*a*a*a*a*a*a*a*a*b"
                reason: Never matches
            """;

        // Act: evaluate
        var finding = Assert.Single(Evaluate(Policy, model));

        // Assert: the component is not exempt and is reported, with no timeout
        Assert.Equal("SBM7302", finding.Code);
    }

    /// <summary>
    ///     Proves that an exception pattern with so many wildcards that the matcher cannot compile it is an invalid
    ///     policy (SBM7305), not an internal error.
    /// </summary>
    [Fact]
    public void LicensePolicy_Parse_PatternWithTooManyWildcards_IsSbm7305()
    {
        // Arrange: an exception pattern of a thousand wildcards
        var policy = "schema: sbommark-license-policy/1\nallow: [MIT]\nexceptions:\n  - match: '" +
                     string.Concat(Enumerable.Repeat("*a", 1000)) + "'\n    reason: too many\n";

        // Act
        var exception = Assert.Throws<SbomException>(() => LicensePolicy.Parse(policy, "policy.yaml"));

        // Assert
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM7305", diagnostic.Code);
        Assert.Contains("too many wildcards", diagnostic.Message, StringComparison.Ordinal);
    }
}
