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
        NuspecInfo Nuspec(string metadata)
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
        NuspecInfo Nuspec(string url)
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
        NuspecInfo Nuspec(string metadata)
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
}
