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

using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the <c>LicenseResolver</c> class.
/// </summary>
public class LicenseResolverTests
{
    /// <summary>
    ///     Proves the license rules: an expression is declared, a licenses.nuget.org URL is declared, an unknown URL
    ///     is unresolved, an invalid expression is reported and none gives a warning.
    /// </summary>
    [Fact]
    public void LicenseResolver_Resolve_Rules_DeclaredConcludedAndUnresolved()
    {
        // Arrange
        var model = new SbomModel();
        var diagnostics = new DiagnosticList();
        var resolver = new LicenseResolver(model, diagnostics);
        static NuspecInfo Nuspec(string metadata)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(PackageFixture.Nuspec("X", "1.0.0", metadata)));
            return NuspecInfo.Parse(stream);
        }

        // Act
        var expression = resolver.Resolve(Nuspec("<license type=\"expression\">MIT OR Apache-2.0</license>"), "X", _ => null, false);
        var nugetUrl = resolver.Resolve(Nuspec("<licenseUrl>https://licenses.nuget.org/MIT</licenseUrl>"), "X", _ => null, false);
        var unknownUrl = resolver.Resolve(Nuspec("<licenseUrl>https://example.org/license</licenseUrl>"), "X", _ => null, false);
        var invalid = resolver.Resolve(Nuspec("<license type=\"expression\">NOT A LICENSE</license>"), "X", _ => null, false);
        var none = resolver.Resolve(Nuspec(string.Empty), "X", _ => null, false);

        // Assert
        Assert.Equal("MIT OR Apache-2.0", expression.Declared.ToString());
        Assert.Equal("MIT", nugetUrl.Declared.ToString());
        Assert.Null(nugetUrl.Provenance);
        Assert.Equal(LicenseValue.NoAssertion, unknownUrl.Declared);
        Assert.Equal(LicenseValue.NoAssertion, invalid.Declared);
        Assert.Equal(LicenseValue.NoAssertion, none.Declared);
        Assert.Equal(["SBM1104", "SBM3004"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Proves that the license URLs of the .NET Foundation repositories that point at the MIT license file are
    ///     concluded as MIT with the provenance of the URL table, whatever the case and the file extension, while the
    ///     shared Microsoft license link of old packages is not guessed at.
    /// </summary>
    [Fact]
    public void LicenseResolver_Resolve_DotNetFoundationUrls_ConcludedMit()
    {
        // Arrange
        var resolver = new LicenseResolver(new SbomModel(), new DiagnosticList());
        static NuspecInfo Nuspec(string url)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(PackageFixture.Nuspec("X", "1.0.0", $"<licenseUrl>{url}</licenseUrl>")));
            return NuspecInfo.Parse(stream);
        }

        // Act
        var standard = resolver.Resolve(Nuspec("https://github.com/dotnet/standard/blob/master/LICENSE.TXT"), "NETStandard.Library", _ => null, false);
        var runtime = resolver.Resolve(Nuspec("http://github.com/dotnet/runtime/blob/main/LICENSE.TXT"), "Microsoft.NETCore.Platforms", _ => null, false);
        var shared = resolver.Resolve(Nuspec("http://go.microsoft.com/fwlink/?LinkId=329770"), "Microsoft.NETCore.Platforms", _ => null, false);

        // Assert
        Assert.Equal("MIT", standard.Concluded.ToString());
        Assert.Equal(LicenseProvenance.UrlTable, standard.Provenance);
        Assert.Equal("MIT", runtime.Concluded.ToString());
        Assert.Equal(LicenseValue.NoAssertion, shared.Concluded);
    }

    /// <summary>
    ///     Proves that an unresolved license (an unknown URL, or no license information) is flagged, stays NOASSERTION, and
    ///     is reported as the warning SBM3004 only when the resolver is asked to: the diagnostics aggregate by code, so
    ///     three occurrences are one diagnostic that counts two and one that counts one. A caller that reports later gets
    ///     nothing in the diagnostics.
    /// </summary>
    [Fact]
    public void LicenseResolver_Resolve_Unresolved_FlaggedAndReportedOnlyWhenAsked()
    {
        // Arrange
        var reported = new DiagnosticList();
        var deferred = new DiagnosticList();
        var reporting = new LicenseResolver(new SbomModel(), reported);
        var deferring = new LicenseResolver(new SbomModel(), deferred);
        static NuspecInfo Nuspec(string metadata)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(PackageFixture.Nuspec("X", "1.0.0", metadata)));
            return NuspecInfo.Parse(stream);
        }

        const string url = "<licenseUrl>http://go.microsoft.com/fwlink/?LinkId=329770</licenseUrl>";

        // Act
        var first = reporting.Resolve(Nuspec(url), "A", _ => null, false);
        var second = reporting.Resolve(Nuspec(string.Empty), "B", _ => null, false);
        var mapped = reporting.Resolve(Nuspec("<license type=\"expression\">MIT</license>"), "C", _ => null, false);
        var later = deferring.Resolve(Nuspec(url), "D", _ => null, false, reportUnresolved: false);

        // Assert
        Assert.True(first.Unresolved);
        Assert.True(second.Unresolved);
        Assert.False(mapped.Unresolved);
        Assert.Equal(LicenseValue.NoAssertion, first.Declared);
        Assert.Equal(LicenseValue.NoAssertion, second.Concluded);
        var diagnostic = Assert.Single(reported.ToList());
        Assert.Equal("SBM3004", diagnostic.Code);
        Assert.Equal(SbomSeverity.Warning, diagnostic.Severity);
        Assert.Contains("2 occurrence", diagnostic.Message, StringComparison.Ordinal);
        Assert.True(later.Unresolved);
        Assert.True(deferred.IsEmpty);
    }

    /// <summary>
    ///     Proves that the deferred report follows the scope in the model: a component that nothing but build or
    ///     development relationships point at is the information SBM3045, any runtime or contains relationship, or none at
    ///     all, makes it the warning SBM3004 (decision D50).
    /// </summary>
    [Fact]
    public void LicenseResolver_ReportUnresolved_ScopeOfRelationshipsDecidesSeverity()
    {
        // Arrange: build-only, mixed (build and runtime), contained, and unrelated components
        var model = new SbomModel();
        model.Relationships.Add(new Relationship("root", RelationshipKind.DependsOn, DependencyScope.Build, "pkg:build"));
        model.Relationships.Add(new Relationship("root", RelationshipKind.DependsOn, DependencyScope.Development, "pkg:dev"));
        model.Relationships.Add(new Relationship("root", RelationshipKind.DependsOn, DependencyScope.Build, "pkg:mixed"));
        model.Relationships.Add(new Relationship("root", RelationshipKind.DependsOn, DependencyScope.Runtime, "pkg:mixed"));
        model.Relationships.Add(new Relationship("root", RelationshipKind.Contains, null, "pkg:contained"));
        UnresolvedLicense[] unresolved =
        [
            new("pkg:build", "Build.Tool"),
            new("pkg:dev", "Dev.Tool"),
            new("pkg:mixed", "Mixed.Lib"),
            new("pkg:contained", "Contained.Lib"),
            new("pkg:none", "Unrelated.Lib"),
        ];
        foreach (var item in unresolved)
        {
            model.Components[item.ComponentKey] = new Component { Key = item.ComponentKey, Name = item.PackageId };
        }

        // Act
        var diagnostics = LicenseResolver.ReportUnresolved(model, unresolved);

        // Assert
        Assert.Equal(["SBM3004", "SBM3045"], diagnostics.Select(d => d.Code));
        var warning = diagnostics.Single(d => d.Code == "SBM3004");
        var info = diagnostics.Single(d => d.Code == "SBM3045");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("3 occurrence", warning.Message, StringComparison.Ordinal);
        Assert.Contains("2 occurrence", info.Message, StringComparison.Ordinal);
        Assert.Contains("Build.Tool", info.Message, StringComparison.Ordinal);
        Assert.Contains("Mixed.Lib", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the warning SBM3004 says where the license is stated: the decoration files in use, or a decoration
    ///     file when there are none.
    /// </summary>
    [Fact]
    public void LicenseResolver_ReportUnresolved_NamesDecorationFiles()
    {
        // Arrange
        var model = new SbomModel();
        model.Components["pkg:open"] = new Component { Key = "pkg:open", Name = "Open.Lib" };
        UnresolvedLicense[] unresolved = [new("pkg:open", "Open.Lib")];

        // Act
        var plain = LicenseResolver.ReportUnresolved(model, unresolved, []).Single();
        var decorated = LicenseResolver.ReportUnresolved(model, unresolved, ["shared/sbom-decoration.yaml", "product.yaml"]).Single();

        // Assert
        Assert.Contains("a decoration file (SbomMarkDecorationFile", plain.Message, StringComparison.Ordinal);
        Assert.Contains("shared/sbom-decoration.yaml, product.yaml", decorated.Message, StringComparison.Ordinal);
        Assert.Contains("Open.Lib", decorated.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a component that the decoration gave a license expression (declared or concluded), or removed, is
    ///     not reported any more, whatever its scope (decision D51), while one that is still unresolved is.
    /// </summary>
    [Fact]
    public void LicenseResolver_ReportUnresolved_LicenseFromDecoration_IsResolved()
    {
        // Arrange: the model after the decoration: one component with a declared license, one with a concluded license,
        // one that is still unresolved, and one that the decoration removed
        var model = new SbomModel();
        model.Components["pkg:declared"] = new Component { Key = "pkg:declared", Name = "Declared.Lib", DeclaredLicense = LicenseValue.Parse("MIT") };
        model.Components["pkg:concluded"] = new Component { Key = "pkg:concluded", Name = "Concluded.Lib", ConcludedLicense = LicenseValue.Parse("Apache-2.0") };
        model.Components["pkg:open"] = new Component { Key = "pkg:open", Name = "Open.Lib" };
        UnresolvedLicense[] unresolved = [new("pkg:declared", "Declared.Lib"), new("pkg:concluded", "Concluded.Lib"), new("pkg:open", "Open.Lib"), new("pkg:gone", "Gone.Lib")];

        // Act
        var diagnostics = LicenseResolver.ReportUnresolved(model, unresolved);

        // Assert: only the component that is still unresolved is named
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("SBM3004", diagnostic.Code);
        Assert.Contains("Open.Lib", diagnostic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Declared.Lib", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same package, reached by the graph more than once (the versions that several target frameworks
    ///     restore, or an entry that is repeated), is one finding and not two: the count of the message is the number of
    ///     distinct packages.
    /// </summary>
    [Fact]
    public void LicenseResolver_ReportUnresolved_SamePackageTwice_IsReportedOnce()
    {
        // Arrange: two components of one package id (two versions) and the same component recorded twice
        var model = new SbomModel();
        model.Components["pkg:open@1"] = new Component { Key = "pkg:open@1", Name = "Open.Lib" };
        model.Components["pkg:open@2"] = new Component { Key = "pkg:open@2", Name = "open.lib" };
        model.Components["pkg:other"] = new Component { Key = "pkg:other", Name = "Other.Lib" };
        UnresolvedLicense[] unresolved =
        [
            new("pkg:open@1", "Open.Lib"),
            new("pkg:open@2", "open.lib"),
            new("pkg:open@1", "Open.Lib"),
            new("pkg:other", "Other.Lib"),
        ];

        // Act
        var diagnostic = Assert.Single(LicenseResolver.ReportUnresolved(model, unresolved));

        // Assert
        Assert.Equal("SBM3004", diagnostic.Code);
        Assert.Contains("2 occurrence", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("Open.Lib, Other.Lib", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the license reference id depends on the text: another text gives another id.
    /// </summary>
    [Fact]
    public void LicenseResolver_LicenseRefId_DependsOnText()
    {
        // Act
        var one = LicenseResolver.LicenseRefId("A.B", "text one");
        var two = LicenseResolver.LicenseRefId("A.B", "text two");

        // Assert
        Assert.NotEqual(one, two);
        Assert.StartsWith("LicenseRef-sbommark-A.B-", one, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Creates a model with a subject and the named packages, each depending on the subject at runtime.
    /// </summary>
    /// <param name="packages">The package ids and versions.</param>
    /// <returns>The model.</returns>
    private static SbomModel ModelWith(params (string Id, string Version)[] packages)
    {
        var model = CorpusModels.NewGenerated("Contoso.Product", "1.0.0");
        var subject = model.Subject!.Key;
        foreach (var (id, version) in packages)
        {
            var component = CorpusModels.AddPackage(model, id, version, "Example Supplier");
            CorpusModels.Depend(model, subject, component.Key, DependencyScope.Runtime);
        }

        return model;
    }

    /// <summary>
    ///     Creates a reviewed conclusion.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version, or null.</param>
    /// <param name="license">The license.</param>
    /// <param name="reason">The reason.</param>
    /// <param name="declared">The declared license that was reviewed, or null.</param>
    /// <returns>The conclusion.</returns>
    private static SbomLicenseConclusion Conclusion(
        string id,
        string? version = null,
        string license = "MIT",
        string reason = "Reviewed the license file.",
        string? declared = null) =>
        new() { PackageId = id, Version = version, License = license, Reason = reason, Declared = declared };

    /// <summary>
    ///     Gives a package of a model the declared license of its package metadata.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="declared">The declared license expression.</param>
    private static void Declare(SbomModel model, string id, string version, string declared) =>
        model.Components["pkg:nuget/" + id.ToLowerInvariant() + "@" + version].DeclaredLicense = LicenseValue.Parse(declared);

    /// <summary>
    ///     Proves that a conclusion sets the concluded license with the provenance of a review and the reason, and
    ///     leaves the other packages alone.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_Match_SetsConcludedWithReviewProvenanceAndReason()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"), ("Example.Other", "1.0.0"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", reason: "Reviewed   the\r\nlicense file.")]);

        // Assert: the reason is on one line, the other package is untouched
        Assert.Empty(warnings);
        var concluded = model.Components["pkg:nuget/example.library@2.1.0"];
        Assert.Equal("MIT", concluded.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Reviewed, concluded.ConcludedProvenance);
        Assert.Equal("Reviewed the license file.", concluded.Properties["sbommark:licenseReason"]);
        var other = model.Components["pkg:nuget/example.other@1.0.0"];
        Assert.False(other.ConcludedLicense.IsExpression);
        Assert.Null(other.ConcludedProvenance);
        Assert.False(other.Properties.ContainsKey("sbommark:licenseReason"));
    }

    /// <summary>
    ///     Proves that a reason with line breaks, tabs, control characters and Unicode line separators becomes one line
    ///     with single spaces and no padding (decision D54).
    /// </summary>
    /// <param name="reason">The reason of the item.</param>
    /// <param name="expected">The reason in the model.</param>
    [Theory]
    [InlineData("Line one\nline two", "Line one line two")]
    [InlineData("Line one\rline two", "Line one line two")]
    [InlineData("  \tChecked\u0007the\u0000license\u0001file\u0085.\u2028\u2029", "Checked the license file .")]
    [InlineData("a\r\n\r\n\r\nb", "a b")]
    public void LicenseResolver_ApplyConclusions_ControlCharactersAndBreaks_ReasonOnOneLine(string reason, string expected)
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));

        // Act
        LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", reason: reason)]);

        // Assert
        Assert.Equal(expected, model.Components["pkg:nuget/example.library@2.1.0"].Properties["sbommark:licenseReason"]);
    }

    /// <summary>
    ///     Proves that the package id is matched ignoring letter case.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_IdCaseInsensitive_Applied()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("EXAMPLE.library")]);

        // Assert
        Assert.Empty(warnings);
        Assert.Equal(LicenseProvenance.Reviewed, model.Components["pkg:nuget/example.library@2.1.0"].ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that a version that equals the resolved one as a NuGet version (a trailing zero revision) applies.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_VersionMatches_Applied()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", "2.1.0.0")]);

        // Assert
        Assert.Empty(warnings);
        Assert.Equal("MIT", model.Components["pkg:nuget/example.library@2.1.0"].ConcludedLicense.ToString());
    }

    /// <summary>
    ///     Proves that a version that the graph does not resolve leaves the component unchanged and warns SBM3046 with
    ///     the resolved versions.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_VersionMismatch_NotAppliedWarnsSbm3046()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", "2.0.0")]);

        // Assert
        var warning = Assert.Single(warnings);
        Assert.Equal("SBM3046", warning.Code);
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Example.Library 2.0.0", warning.Message, StringComparison.Ordinal);
        Assert.Contains("2.1.0", warning.Message, StringComparison.Ordinal);
        var component = model.Components["pkg:nuget/example.library@2.1.0"];
        Assert.False(component.ConcludedLicense.IsExpression);
        Assert.Null(component.ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that an item without a version covers every resolved version, and one with a version only that one,
    ///     and that the specific item wins over the general one for its version.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_VersionlessItem_CoversEveryResolvedVersion()
    {
        // Arrange: two versions of one package, a general item and a specific item for one of them
        var model = ModelWith(("Example.Library", "1.0.0"), ("Example.Library", "2.0.0"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [Conclusion("Example.Library", "2.0.0", "Apache-2.0", "Reviewed 2.0.0."), Conclusion("Example.Library")]);

        // Assert
        Assert.Empty(warnings);
        Assert.Equal("MIT", model.Components["pkg:nuget/example.library@1.0.0"].ConcludedLicense.ToString());
        Assert.Equal("Apache-2.0", model.Components["pkg:nuget/example.library@2.0.0"].ConcludedLicense.ToString());
        Assert.Equal("Reviewed 2.0.0.", model.Components["pkg:nuget/example.library@2.0.0"].Properties["sbommark:licenseReason"]);
    }

    /// <summary>
    ///     Proves that a conclusion of a package that is not in the graph warns SBM3047.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_UnusedPackage_WarnsSbm3047()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Missing")]);

        // Assert
        var warning = Assert.Single(warnings);
        Assert.Equal("SBM3047", warning.Code);
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Example.Missing", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a reviewed license is applied even when it differs from the declared license.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_DiffersFromDeclared_StillApplied()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));
        model.Components["pkg:nuget/example.library@2.1.0"].DeclaredLicense = LicenseValue.Parse("Apache-2.0");

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", license: "MIT")]);

        // Assert
        Assert.Empty(warnings);
        var component = model.Components["pkg:nuget/example.library@2.1.0"];
        Assert.Equal("MIT", component.ConcludedLicense.ToString());
        Assert.Equal("Apache-2.0", component.DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that a reviewed conclusion replaces the conclusion of the license URL table and of a declared copy.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_OverridesUrlTableAndDeclaredCopy()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"), ("Example.Other", "1.0.0"));
        var url = model.Components["pkg:nuget/example.library@2.1.0"];
        url.ConcludedLicense = LicenseValue.Parse("Apache-2.0");
        url.ConcludedProvenance = LicenseProvenance.UrlTable;
        var copy = model.Components["pkg:nuget/example.other@1.0.0"];
        copy.ConcludedLicense = LicenseValue.Parse("BSD-3-Clause");
        copy.ConcludedProvenance = LicenseProvenance.DeclaredCopy;

        // Act
        LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library"), Conclusion("Example.Other", license: "MIT OR Apache-2.0")]);

        // Assert
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (url.ConcludedLicense.ToString(), url.ConcludedProvenance.Value));
        Assert.Equal(("MIT OR Apache-2.0", LicenseProvenance.Reviewed), (copy.ConcludedLicense.ToString(), copy.ConcludedProvenance.Value));
    }

    /// <summary>
    ///     Proves that the subject is never concluded, even when its name equals the package id.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_SubjectIsNeverConcluded()
    {
        // Arrange: a subject that is a NuGet package, named like the conclusion
        var model = CorpusModels.NewGenerated("Example.Library", "1.0.0");
        var subject = model.Subject!;
        subject.Purl = "pkg:nuget/Example.Library@1.0.0";

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library")]);

        // Assert: nothing concluded, so the package counts as unused
        Assert.Equal("SBM3047", Assert.Single(warnings).Code);
        Assert.NotEqual(LicenseProvenance.Reviewed, subject.ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that a component that is not a NuGet package is not matched by name.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_NonNuGetComponent_NotMatched()
    {
        // Arrange
        var model = CorpusModels.NewGenerated("Contoso.Product", "1.0.0");
        var component = new Component { Key = "pkg:github/example/library@1.0", Name = "Example.Library", Version = "1.0", Purl = "pkg:github/example/library@1.0" };
        model.Components[component.Key] = component;

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library")]);

        // Assert
        Assert.Equal("SBM3047", Assert.Single(warnings).Code);
        Assert.Null(component.ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that no conclusions leave the model unchanged.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_NoItems_ModelUnchanged()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));
        var before = RevisionDigest.Compute(model);

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, []);

        // Assert
        Assert.Empty(warnings);
        Assert.Equal(before, RevisionDigest.Compute(model));
    }

    /// <summary>
    ///     Proves that the reviewed provenance and the reason are part of the revision digest, so that changing a
    ///     reviewed conclusion changes the document revision.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_ChangesRevisionDigest()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));
        var before = RevisionDigest.Compute(model);

        // Act
        LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library")]);
        var reviewed = RevisionDigest.Compute(model);
        LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", reason: "Another reason.")]);

        // Assert
        Assert.NotEqual(before, reviewed);
        Assert.NotEqual(reviewed, RevisionDigest.Compute(model));
    }

    /// <summary>
    ///     Proves that valid conclusions, with and without a version, pass the validation.
    /// </summary>
    [Fact]
    public void LicenseResolver_ValidateConclusions_ValidItems_Accepted()
    {
        // Act / Assert: no exception, also for null and an empty list, and for a compound expression
        LicenseResolver.ValidateConclusions(null);
        LicenseResolver.ValidateConclusions([]);
        LicenseResolver.ValidateConclusions(
        [
            Conclusion("Example.Library", license: "MIT OR Apache-2.0"),
            Conclusion("Example.Library", "2.1.0"),
            Conclusion("Example.Other", "1.0.0"),
            Conclusion("Example.Other", "1.0.1"),
        ]);
    }

    /// <summary>
    ///     Proves that a conclusion with an identifier of the SPDX License List that older snapshots lacked (WordNet, added
    ///     in release 3.28.0) is valid, alone and in a compound expression, so that no SBM3048 is reported.
    /// </summary>
    [Fact]
    public void LicenseResolver_ValidateConclusions_WordNetLicense_Accepted()
    {
        // Act / Assert: no exception
        LicenseResolver.ValidateConclusions(
        [
            Conclusion("Example.Library", license: "WordNet"),
            Conclusion("Example.Other", license: "MIT AND WordNet"),
        ]);
    }

    /// <summary>
    ///     Proves that each kind of invalid conclusion is the error SBM3048 that names the package and the problem.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="license">The license.</param>
    /// <param name="reason">The reason.</param>
    /// <param name="expected">The text that the message holds.</param>
    [Theory]
    [InlineData("Example.Library", null, "NOT A LICENSE", "Reviewed.", "is not an SPDX license expression")]
    [InlineData("Example.Library", null, "NOASSERTION", "Reviewed.", "is not an SPDX license expression")]
    [InlineData("Example.Library", null, "", "Reviewed.", "the License is missing")]
    [InlineData("Example.Library", null, "MIT", "", "the Reason is missing")]
    [InlineData("Example.Library", null, "MIT", "  \r\n ", "the Reason is missing")]
    [InlineData("Example.Library", null, "MIT", "\u0007\u0000 \u2028\r\n", "the Reason is missing")]
    [InlineData("Example.Library", null, "LicenseRef-Contoso-Terms", "Reviewed.", "LicenseRef-")]
    [InlineData("Example.Library", null, "MIT AND LicenseRef-Contoso-Terms", "Reviewed.", "LicenseRef-")]
    [InlineData("", null, "MIT", "Reviewed.", "the package id is missing")]
    [InlineData("Example.Library", "one", "MIT", "Reviewed.", "is not a package version")]
    public void LicenseResolver_ValidateConclusions_Invalid_ThrowsSbm3048(string id, string? version, string license, string reason, string expected)
    {
        // Act
        var exception = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions([Conclusion(id, version, license, reason)]));

        // Assert
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM3048", diagnostic.Code);
        Assert.Equal(SbomSeverity.Error, diagnostic.Severity);
        Assert.Contains(expected, diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same package id and version twice (also in another letter case and another spelling of the
    ///     version) is the error SBM3048, while the same id at other versions is allowed.
    /// </summary>
    [Fact]
    public void LicenseResolver_ValidateConclusions_DuplicateIdAndVersion_ThrowsSbm3048()
    {
        // Act
        var versionless = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions([Conclusion("Example.Library"), Conclusion("example.LIBRARY")]));
        var versioned = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions([Conclusion("Example.Library", "2.1.0"), Conclusion("Example.Library", "2.1.0.0")]));

        // Assert
        Assert.Contains("listed twice", Assert.Single(versionless.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("listed twice", Assert.Single(versioned.Diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that one error is reported for every invalid conclusion, so that one run names all of them.
    /// </summary>
    [Fact]
    public void LicenseResolver_ValidateConclusions_SeveralInvalid_OneErrorEach()
    {
        // Act
        var exception = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions(
            [Conclusion("Example.One", license: ""), Conclusion("Example.Two", reason: ""), Conclusion("Example.Three")]));

        // Assert
        Assert.Equal(2, exception.Diagnostics.Count);
        Assert.Contains("Example.One", exception.Diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Contains("Example.Two", exception.Diagnostics[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a version range applies to every resolved version inside it, and to none outside it (decision D55).
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_VersionRange_AppliesToVersionsInsideOnly()
    {
        // Arrange: two versions of the reviewed major version, and the next major version
        var model = ModelWith(("Example.Library", "18.0.1"), ("Example.Library", "18.5.0"), ("Example.Library", "19.0.0"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", "[18.0.0, 19.0.0)")]);

        // Assert
        Assert.Empty(warnings);
        Assert.Equal(LicenseProvenance.Reviewed, model.Components["pkg:nuget/example.library@18.0.1"].ConcludedProvenance);
        Assert.Equal(LicenseProvenance.Reviewed, model.Components["pkg:nuget/example.library@18.5.0"].ConcludedProvenance);
        Assert.Null(model.Components["pkg:nuget/example.library@19.0.0"].ConcludedProvenance);
        Assert.False(model.Components["pkg:nuget/example.library@19.0.0"].Properties.ContainsKey("sbommark:licenseReason"));
    }

    /// <summary>
    ///     Proves that a version range that no component of the package is inside is the warning SBM3046, which says that
    ///     the version is outside the reviewed version range and names the resolved versions, and that nothing is applied.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_VersionRange_OutsideRange_WarnsSbm3046WithRangeMessage()
    {
        // Arrange: the package went to the next major version
        var model = ModelWith(("Example.Library", "19.0.1"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", "[18.0.0, 19.0.0)")]);

        // Assert
        var warning = Assert.Single(warnings);
        Assert.Equal("SBM3046", warning.Code);
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Example.Library [18.0.0, 19.0.0)", warning.Message, StringComparison.Ordinal);
        Assert.Contains("19.0.1", warning.Message, StringComparison.Ordinal);
        Assert.Contains("outside the reviewed version range", warning.Message, StringComparison.Ordinal);
        Assert.Null(model.Components["pkg:nuget/example.library@19.0.1"].ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that a bare version is exactly that version (and not "that version or higher" as in NuGet), and that its
    ///     stale warning does not talk about a range.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_BareVersion_IsExactAndNotMinimum()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"), ("Example.Library", "2.2.0"));

        // Act: the version that is there, and one that only a "minimum" reading would match
        var exact = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", "2.1.0")]);
        var minimum = LicenseResolver.ApplyConclusions(ModelWith(("Example.Library", "2.1.0")), [Conclusion("Example.Library", "2.0.0")]);

        // Assert
        Assert.Empty(exact);
        Assert.Equal(LicenseProvenance.Reviewed, model.Components["pkg:nuget/example.library@2.1.0"].ConcludedProvenance);
        Assert.Null(model.Components["pkg:nuget/example.library@2.2.0"].ConcludedProvenance);
        var warning = Assert.Single(minimum);
        Assert.Equal("SBM3046", warning.Code);
        Assert.DoesNotContain("outside the reviewed version range", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a short spelling of a version and a pre-release are compared as NuGet compares them: 1.0 equals
    ///     1.0.0, and the pre-release of the upper bound is inside a range that excludes the release.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_VersionRange_NuGetNormalizationAndPreReleaseOrder()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "1.0.0"), ("Example.Other", "2.0.0-beta"), ("Example.Third", "1.0.0-beta"));

        // Act
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [
                Conclusion("Example.Library", "[1.0, 2.0)"),
                Conclusion("Example.Other", "[1.0, 2.0)"),
                Conclusion("Example.Third", "[1.0, 2.0)"),
            ]);

        // Assert: 1.0.0 is the lower bound, 2.0.0-beta sorts before 2.0.0 so it is inside, 1.0.0-beta sorts before 1.0.0
        Assert.Equal(["SBM3046"], warnings.Select(w => w.Code));
        Assert.Contains("Example.Third", warnings[0].Message, StringComparison.Ordinal);
        Assert.Equal(LicenseProvenance.Reviewed, model.Components["pkg:nuget/example.library@1.0.0"].ConcludedProvenance);
        Assert.Equal(LicenseProvenance.Reviewed, model.Components["pkg:nuget/example.other@2.0.0-beta"].ConcludedProvenance);
        Assert.Null(model.Components["pkg:nuget/example.third@1.0.0-beta"].ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that the most specific conclusion wins whatever the order of the items: an exact version over a version
    ///     range over a conclusion without a version.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_ExactOverRangeOverVersionless_MostSpecificWins()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "1.5.0"), ("Example.Library", "1.6.0"), ("Example.Library", "2.5.0"));

        // Act: listed from the most to the least specific
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [
                Conclusion("Example.Library", "1.5.0", "Apache-2.0", "Exact."),
                Conclusion("Example.Library", "[1.0.0, 2.0.0)", "BSD-3-Clause", "Range."),
                Conclusion("Example.Library", null, "MIT", "Every version."),
            ]);

        // Assert
        Assert.Empty(warnings);
        Assert.Equal(("Apache-2.0", "Exact."), Reviewed(model, "1.5.0"));
        Assert.Equal(("BSD-3-Clause", "Range."), Reviewed(model, "1.6.0"));
        Assert.Equal(("MIT", "Every version."), Reviewed(model, "2.5.0"));

        // Local helper: the concluded license and the reason of a version of the package
        static (string License, string Reason) Reviewed(SbomModel model, string version)
        {
            var component = model.Components["pkg:nuget/example.library@" + version];
            return (component.ConcludedLicense.ToString(), component.Properties["sbommark:licenseReason"]);
        }
    }

    /// <summary>
    ///     Proves that a conclusion whose declared license is the one of the package applies, also when the spelling of
    ///     the expression differs in letter case of the identifiers and operators, white space or redundant parentheses,
    ///     and that the reviewed declared license is recorded in its canonical form.
    /// </summary>
    /// <param name="declared">The declared license of the conclusion.</param>
    [Theory]
    [InlineData("Apache-2.0 OR MIT")]
    [InlineData("apache-2.0 or mit")]
    [InlineData("  Apache-2.0    OR\tMIT \r\n")]
    [InlineData("(Apache-2.0 OR MIT)")]
    [InlineData("((apache-2.0) Or (MIT))")]
    [InlineData("Apache-2.0 OR (MIT)")]
    public void LicenseResolver_ApplyConclusions_DeclaredEquivalent_AppliesAndRecordsCanonicalDeclared(string declared)
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));
        Declare(model, "Example.Library", "2.1.0", "Apache-2.0 OR MIT");

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", declared: declared)]);

        // Assert
        Assert.Empty(warnings);
        var component = model.Components["pkg:nuget/example.library@2.1.0"];
        Assert.Equal(LicenseProvenance.Reviewed, component.ConcludedProvenance);
        Assert.Equal("Apache-2.0 OR MIT", component.Properties["sbommark:licenseReviewedDeclared"]);
    }

    /// <summary>
    ///     Proves that a declared license that is not the same expression is the warning SBM3049 and the conclusion is not
    ///     applied: another license, an exception, an or-later license, another operator, and the same operands in
    ///     another order (when in doubt, the licenses are different).
    /// </summary>
    /// <param name="packageDeclares">The declared license of the package.</param>
    /// <param name="reviewed">The declared license of the conclusion.</param>
    [Theory]
    [InlineData("Apache-2.0", "MIT")]
    [InlineData("Apache-2.0", "Apache-2.0 OR MIT")]
    [InlineData("Apache-2.0 OR MIT", "Apache-2.0")]
    [InlineData("Apache-2.0", "Apache-2.0+")]
    [InlineData("GPL-2.0-only", "GPL-2.0-only WITH Classpath-exception-2.0")]
    [InlineData("Apache-2.0 OR MIT", "Apache-2.0 AND MIT")]
    [InlineData("Apache-2.0 OR MIT", "MIT OR Apache-2.0")]
    [InlineData("MIT AND (Apache-2.0 OR BSD-3-Clause)", "MIT AND Apache-2.0 OR BSD-3-Clause")]
    public void LicenseResolver_ApplyConclusions_DeclaredDiffers_WarnsSbm3049AndDoesNotApply(string packageDeclares, string reviewed)
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));
        Declare(model, "Example.Library", "2.1.0", packageDeclares);

        // Act
        var warnings = LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", declared: reviewed)]);

        // Assert: one warning that names the package, both licenses, and says what changed
        var warning = Assert.Single(warnings);
        Assert.Equal("SBM3049", warning.Code);
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Example.Library 2.1.0", warning.Message, StringComparison.Ordinal);
        Assert.Contains("declared license changed since review: was " + LicenseValue.Parse(reviewed) + ", now " + LicenseValue.Parse(packageDeclares), warning.Message, StringComparison.Ordinal);
        var component = model.Components["pkg:nuget/example.library@2.1.0"];
        Assert.False(component.ConcludedLicense.IsExpression);
        Assert.Null(component.ConcludedProvenance);
        Assert.False(component.Properties.ContainsKey("sbommark:licenseReason"));
        Assert.False(component.Properties.ContainsKey("sbommark:licenseReviewedDeclared"));
    }

    /// <summary>
    ///     Proves that a package that declares no license expression does not satisfy a conclusion with a declared
    ///     license: SBM3049 says that it now declares NOASSERTION, and the conclusion is not applied.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_NoDeclaredExpression_WarnsSbm3049()
    {
        // Arrange: a package whose nuspec names no license expression
        var model = ModelWith(("Example.Library", "2.1.0"), ("Example.Other", "1.0.0"));
        model.Components["pkg:nuget/example.library@2.1.0"].DeclaredLicense = LicenseValue.NoAssertion;
        model.Components["pkg:nuget/example.other@1.0.0"].DeclaredLicense = LicenseValue.None;

        // Act
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [Conclusion("Example.Library", declared: "MIT"), Conclusion("Example.Other", declared: "MIT")]);

        // Assert
        Assert.Equal(["SBM3049", "SBM3049"], warnings.Select(w => w.Code));
        Assert.Contains("was MIT, now NOASSERTION", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("was MIT, now NONE", warnings[1].Message, StringComparison.Ordinal);
        Assert.All(model.Components.Values, c => Assert.Null(c.ConcludedProvenance));
    }

    /// <summary>
    ///     Proves that the declared license is independent of the concluded license: a review may conclude more than the
    ///     package declares, and the reviewed declared license is recorded next to the reason.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_DeclaredIndependentOfLicense_AppliesBoth()
    {
        // Arrange: the package declares Apache-2.0, the review found BSD-3-Clause code in it too
        var model = ModelWith(("Example.Library", "2.1.0"));
        Declare(model, "Example.Library", "2.1.0", "Apache-2.0");

        // Act
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [Conclusion("Example.Library", license: "Apache-2.0 AND BSD-3-Clause", declared: "Apache-2.0")]);

        // Assert
        Assert.Empty(warnings);
        var component = model.Components["pkg:nuget/example.library@2.1.0"];
        Assert.Equal("Apache-2.0 AND BSD-3-Clause", component.ConcludedLicense.ToString());
        Assert.Equal("Apache-2.0", component.DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0", component.Properties["sbommark:licenseReviewedDeclared"]);
        Assert.Equal("Reviewed the license file.", component.Properties["sbommark:licenseReason"]);
    }

    /// <summary>
    ///     Proves that the guard is checked for each component of a range: a version whose declared license changed is
    ///     skipped with SBM3049 while the others are concluded, and the range is not stale (no SBM3046).
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_RangeWithDeclared_SkipsOnlyTheRelicensedVersion()
    {
        // Arrange: a minor version of the reviewed major version was relicensed
        var model = ModelWith(("Example.Library", "7.10.0"), ("Example.Library", "7.11.0"));
        Declare(model, "Example.Library", "7.10.0", "Apache-2.0");
        Declare(model, "Example.Library", "7.11.0", "SSPL-1.0");

        // Act
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [Conclusion("Example.Library", "[7.0.0, 8.0.0)", "Apache-2.0", declared: "Apache-2.0")]);

        // Assert
        var warning = Assert.Single(warnings);
        Assert.Equal("SBM3049", warning.Code);
        Assert.Contains("Example.Library 7.11.0", warning.Message, StringComparison.Ordinal);
        Assert.Contains("now SSPL-1.0", warning.Message, StringComparison.Ordinal);
        Assert.Equal(LicenseProvenance.Reviewed, model.Components["pkg:nuget/example.library@7.10.0"].ConcludedProvenance);
        Assert.Null(model.Components["pkg:nuget/example.library@7.11.0"].ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that a conclusion without a declared license applies whatever the package declares, records no reviewed
    ///     declared license, and removes the one that a less specific conclusion recorded for the same component.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_WithoutDeclared_NoGuardAndNoReviewedDeclaredProperty()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"), ("Example.Other", "1.0.0"));
        Declare(model, "Example.Library", "2.1.0", "Apache-2.0");
        Declare(model, "Example.Other", "1.0.0", "Apache-2.0");

        // Act: a range with a guard, then the exact version of one package without; and a plain one for the other
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [
                Conclusion("Example.Library", "[2.0.0, 3.0.0)", declared: "Apache-2.0"),
                Conclusion("Example.Library", "2.1.0"),
                Conclusion("Example.Other", declared: "  "),
            ]);

        // Assert
        Assert.Empty(warnings);
        Assert.False(model.Components["pkg:nuget/example.library@2.1.0"].Properties.ContainsKey("sbommark:licenseReviewedDeclared"));
        Assert.False(model.Components["pkg:nuget/example.other@1.0.0"].Properties.ContainsKey("sbommark:licenseReviewedDeclared"));
        Assert.Equal(LicenseProvenance.Reviewed, model.Components["pkg:nuget/example.other@1.0.0"].ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that the reviewed declared license is part of the revision digest, so that changing the guard changes
    ///     the document revision.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_ReviewedDeclared_ChangesRevisionDigest()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "2.1.0"));
        Declare(model, "Example.Library", "2.1.0", "MIT OR Apache-2.0");

        // Act
        LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library")]);
        var plain = RevisionDigest.Compute(model);
        LicenseResolver.ApplyConclusions(model, [Conclusion("Example.Library", declared: "MIT OR Apache-2.0")]);

        // Assert
        Assert.NotEqual(plain, RevisionDigest.Compute(model));
    }

    /// <summary>
    ///     Proves that two spellings of one range, that differ only in the case of a release label, are a duplicate
    ///     (SBM3048), for an exact version, for a bare version and for the bounds of a range, and that ranges that
    ///     differ in a label are not.
    /// </summary>
    [Fact]
    public void LicenseResolver_ValidateConclusions_EquivalentPreReleaseSpellings_ThrowsSbm3048()
    {
        // Act
        var exact = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions(
            [Conclusion("Example.Library", "[1.0.0-beta]"), Conclusion("Example.Library", "[1.0.0-BETA]")]));
        var bare = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions(
            [Conclusion("Example.Library", "1.0.0-Beta.1"), Conclusion("Example.Library", "[1.0.0-beta.1]")]));
        var bounds = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions(
            [Conclusion("Example.Library", "[1.0.0-Alpha, 2.0.0-RC.1)"), Conclusion("Example.Library", "[1.0.0-alpha, 2.0.0-rc.1)")]));
        LicenseResolver.ValidateConclusions(
            [Conclusion("Example.Library", "[1.0.0-beta]"), Conclusion("Example.Library", "[1.0.0-beta.2]")]);

        // Assert
        Assert.Contains("listed twice", Assert.Single(exact.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("listed twice", Assert.Single(bare.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("listed twice", Assert.Single(bounds.Diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the winning conclusion of a component is selected before the guard is checked: when the most
    ///     specific conclusion that matches the version fails its declared license guard, nothing is applied (SBM3049)
    ///     and the component does not fall back to a conclusion without a version or to a less specific range; a more
    ///     specific conclusion whose version does not match is not a candidate.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_WinnerFailsGuard_NoFallbackToLessSpecific()
    {
        // Arrange: 2.1.0 declares Apache-2.0; 3.0.0 declares MIT
        var model = ModelWith(("Example.Library", "2.1.0"), ("Example.Library", "3.0.0"));
        Declare(model, "Example.Library", "2.1.0", "Apache-2.0");
        Declare(model, "Example.Library", "3.0.0", "MIT");

        // Act: an item for every version, a range whose guard fails for 2.1.0, and an exact item for 3.0.0 that does not
        // match 2.1.0
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [
                Conclusion("Example.Library", null, "BSD-3-Clause", "Every version."),
                Conclusion("Example.Library", "[2.0.0, 3.0.0)", "Apache-2.0", "Range.", declared: "MIT"),
                Conclusion("Example.Library", "3.0.0", "MIT", "Exact.", declared: "MIT"),
            ]);

        // Assert: 2.1.0 is decided by the range, whose guard fails, so it has no conclusion and no review properties
        var guarded = model.Components["pkg:nuget/example.library@2.1.0"];
        var warning = Assert.Single(warnings);
        Assert.Equal("SBM3049", warning.Code);
        Assert.Contains("Example.Library 2.1.0", warning.Message, StringComparison.Ordinal);
        Assert.False(guarded.ConcludedLicense.IsExpression);
        Assert.Null(guarded.ConcludedProvenance);
        Assert.False(guarded.Properties.ContainsKey("sbommark:licenseReason"));
        Assert.False(guarded.Properties.ContainsKey("sbommark:licenseReviewedDeclared"));

        // Assert: 3.0.0 is decided by the exact item
        var exact = model.Components["pkg:nuget/example.library@3.0.0"];
        Assert.Equal(("MIT", "Exact."), (exact.ConcludedLicense.ToString(), exact.Properties["sbommark:licenseReason"]));
    }

    /// <summary>
    ///     Proves that an exact conclusion that fails its guard blocks the fallback to a matching range and to a
    ///     conclusion without a version for its own version only: the other version falls to the range that matches it.
    /// </summary>
    [Fact]
    public void LicenseResolver_ApplyConclusions_ExactFailsGuard_BlocksRangeAndVersionless_OthersFallBack()
    {
        // Arrange
        var model = ModelWith(("Example.Library", "1.5.0"), ("Example.Library", "1.6.0"));
        Declare(model, "Example.Library", "1.5.0", "Apache-2.0");
        Declare(model, "Example.Library", "1.6.0", "Apache-2.0");

        // Act
        var warnings = LicenseResolver.ApplyConclusions(
            model,
            [
                Conclusion("Example.Library", null, "MIT", "Every version."),
                Conclusion("Example.Library", "[1.0.0, 2.0.0)", "BSD-3-Clause", "Range.", declared: "Apache-2.0"),
                Conclusion("Example.Library", "1.5.0", "Apache-2.0", "Exact.", declared: "MIT"),
            ]);

        // Assert: 1.5.0 is decided by the exact item and its guard fails; 1.6.0 is decided by the range, which passes
        Assert.Equal(["SBM3049"], warnings.Select(w => w.Code));
        Assert.Null(model.Components["pkg:nuget/example.library@1.5.0"].ConcludedProvenance);
        var range = model.Components["pkg:nuget/example.library@1.6.0"];
        Assert.Equal(("BSD-3-Clause", "Range."), (range.ConcludedLicense.ToString(), range.Properties["sbommark:licenseReason"]));
    }

    /// <summary>
    ///     Proves that the version ranges, the exact versions in brackets, a declared license and an exact version inside
    ///     a range pass the validation.
    /// </summary>
    [Fact]
    public void LicenseResolver_ValidateConclusions_RangesAndDeclared_Accepted()
    {
        // Act / Assert: no exception
        LicenseResolver.ValidateConclusions(
        [
            Conclusion("Example.Library", "[18.0.0, 19.0.0)", declared: "MIT"),
            Conclusion("Example.Library", "[19.0.0, 20.0.0)", declared: "Apache-2.0 OR MIT"),
            Conclusion("Example.Library", "[20.0,)"),
            Conclusion("Example.Library", "18.2.0"),
            Conclusion("Example.Other", "[1.0, 2.0)"),
            Conclusion("Example.Other", "(,1.0)"),
            Conclusion("Example.Other", "[2.0.0]", declared: "LicenseRef-Contoso-Terms"),
            Conclusion("Example.Third", "[1.0, 2.0)", declared: "   "),
        ]);
    }

    /// <summary>
    ///     Proves that a version that is neither a version nor a version range and a declared license that is not an
    ///     SPDX expression are the error SBM3048 that names the package and the problem.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <param name="declared">The declared license.</param>
    /// <param name="expected">The text that the message holds.</param>
    [Theory]
    [InlineData("[1.0.0,", null, "is not a package version or a NuGet version range")]
    [InlineData("[1.0.0, 2.0.0", null, "is not a package version or a NuGet version range")]
    [InlineData("[2.0.0, 1.0.0]", null, "the lower bound is higher than the upper bound")]
    [InlineData("(,)", null, "at least one bound")]
    [InlineData("1.*", null, "is not a package version or a NuGet version range")]
    [InlineData("(1.0.0)", null, "needs square brackets")]
    [InlineData("1.0.0 or higher", null, "is not a package version or a NuGet version range")]
    [InlineData("[1.0.0, 2.0.0)", "NOT A LICENSE", "the Declared license 'NOT A LICENSE' is not an SPDX license expression")]
    [InlineData(null, "NOASSERTION", "the Declared license 'NOASSERTION' is not an SPDX license expression")]
    [InlineData(null, "NONE", "the Declared license 'NONE' is not an SPDX license expression")]
    [InlineData(null, "MIT OR", "the Declared license 'MIT OR' is not an SPDX license expression")]
    public void LicenseResolver_ValidateConclusions_InvalidVersionRangeOrDeclared_ThrowsSbm3048(string? version, string? declared, string expected)
    {
        // Act
        var exception = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions([Conclusion("Example.Library", version, declared: declared)]));

        // Assert
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM3048", diagnostic.Code);
        Assert.Equal(SbomSeverity.Error, diagnostic.Severity);
        Assert.Contains("Example.Library", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains(expected, diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that two spellings of one version range, or of one exact version, are a duplicate (the same package id
    ///     and version), while the same range for another package is not.
    /// </summary>
    [Fact]
    public void LicenseResolver_ValidateConclusions_SameRangeTwice_ThrowsSbm3048()
    {
        // Act
        var ranges = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions(
            [Conclusion("Example.Library", "[1.0, 2.0)"), Conclusion("example.library", "[ 1.0.0 , 2.0.0.0 )")]));
        var exact = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions(
            [Conclusion("Example.Library", "1.0"), Conclusion("Example.Library", "[1.0.0]")]));
        LicenseResolver.ValidateConclusions([Conclusion("Example.Library", "[1.0, 2.0)"), Conclusion("Example.Other", "[1.0, 2.0)")]);

        // Assert
        Assert.Contains("listed twice", Assert.Single(ranges.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("listed twice", Assert.Single(exact.Diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that two ranges of one package that share a version are the error SBM3048, because the winner would
    ///     depend on the order of the items, while ranges that only touch, an exact version inside a range, a range and a
    ///     conclusion without a version, and ranges of different packages are allowed.
    /// </summary>
    [Fact]
    public void LicenseResolver_ValidateConclusions_OverlappingRanges_ThrowsSbm3048()
    {
        // Act
        var overlap = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions(
            [Conclusion("Example.Library", "[1.0, 2.0)"), Conclusion("Example.Library", "[1.5, 3.0)")]));
        var openEnded = Assert.Throws<SbomException>(() => LicenseResolver.ValidateConclusions(
            [Conclusion("Example.Library", "[1.0,)"), Conclusion("Example.Library", "(,5.0]")]));
        LicenseResolver.ValidateConclusions(
        [
            Conclusion("Example.Library", "[1.0, 2.0)"),
            Conclusion("Example.Library", "[2.0, 3.0)"),
            Conclusion("Example.Library", "1.5.0"),
            Conclusion("Example.Library"),
            Conclusion("Example.Other", "[1.0, 3.0)"),
        ]);

        // Assert: the message names the package and both ranges
        var message = Assert.Single(overlap.Diagnostics).Message;
        Assert.Contains("Example.Library", message, StringComparison.Ordinal);
        Assert.Contains("[1.5, 3.0)", message, StringComparison.Ordinal);
        Assert.Contains("[1.0, 2.0)", message, StringComparison.Ordinal);
        Assert.Contains("overlap", message, StringComparison.Ordinal);
        Assert.Contains("overlap", Assert.Single(openEnded.Diagnostics).Message, StringComparison.Ordinal);
    }
}
