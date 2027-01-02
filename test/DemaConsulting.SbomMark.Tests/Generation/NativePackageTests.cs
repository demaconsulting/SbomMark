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

using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;
using static DemaConsulting.SbomMark.Tests.Generation.NativePackageScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Subsystem tests of generation for native library packages that are packed by hand and have no assets file
///     (decisions D33, D34, D39 and D40): the <c>nuspec</c> detector with the embedded SBOMs of the packages it finds,
///     the default detector set, the static libraries of the payload, and the three stories of the fixtures (a Windows
///     library, an embedded library with vendored code, and a headers-only package).
/// </summary>
public class NativePackageTests
{
    /// <summary>
    ///     Proves story A1: the Windows library without an assets file gets an SBOM from its nuspec. The headers package
    ///     is found at the lowest version that the range allows, its SPDX 2.2 (a swid root with the real version) is merged
    ///     without its build tool, the static libraries are payload files of the subject and raise no warning, and the
    ///     run says what it skipped and what it could not know.
    /// </summary>
    [Fact]
    public void NativePackage_PlatformWindows_NuspecDependencyWithEmbeddedSbomAndStaticLibraries()
    {
        // Arrange: the cache holds the version below the range, the one that the range names, and a later one
        using var fixture = new PackageFixture();
        AddHeadersPackage(fixture, "2.0.0-beta.8", withSbom: false);
        AddHeadersPackage(fixture);
        AddHeadersPackage(fixture, "2.1.0", withSbom: false);
        var package = PlatformWindows(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(fixture, package));
        var model = ModelOf(result);

        // Assert: the subject, and the dependency at the lowest version that the range allows
        var subject = SubjectOf(model);
        Assert.Equal("pkg:nuget/Contoso.Platform.windows@2.0.0-beta.9", subject.Purl);
        var headers = Find(model, HeadersId);
        Assert.Equal("pkg:nuget/Contoso.Platform.headers@2.0.0-beta.9", headers.Purl);
        Assert.Equal("embedded-sbom,nuspec", headers.Properties["sbommark:detector"]);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.DependsOn && r.Scope == DependencyScope.Runtime && r.To == headers.Key);
        Assert.Equal("Contoso Ltd.", headers.Supplier?.Name);

        // The SBOM of the headers package is merged: its swid root with the real version is accepted and its build tool
        // is left out
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030");
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "NuGet");
        Assert.Contains("1 occurrence", result.Diagnostics.Single(d => d.Code == "SBM3031").Message, StringComparison.Ordinal);

        // The libraries of the four configurations are payload files of the subject, and not executable images
        var libraries = model.Files.Values.Where(f => f.Path.EndsWith(".lib", StringComparison.Ordinal)).ToList();
        Assert.Equal(4, libraries.Count);
        Assert.All(libraries, f => Assert.True(ContainsFile(model, subject, f.Path)));
        Assert.All(libraries, f => Assert.False(f.Classification.Executable));
        Assert.All(libraries, f => Assert.False(f.Classification.Archive));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3016" or "SBM3001" or "SBM3014");

        // The run says what it skipped, and the dependencies are not claimed to be complete
        Assert.Equal(SbomSeverity.Info, Assert.Single(result.Diagnostics, d => d.Code == "SBM3034").Severity);
        Assert.Equal(SbomSeverity.Info, Assert.Single(result.Diagnostics, d => d.Code == "SBM3035").Severity);
        Assert.Equal(Completeness.Unknown, subject.DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, headers.DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that the SBOM of a package that is described from its nuspec alone is written in both formats, and
    ///     states nothing in SPDX about the dependencies of the subject, which are unknown (GitHub issue #97).
    /// </summary>
    [Fact]
    public void NativePackage_PlatformWindows_BothFormatsAreWritten()
    {
        // Arrange
        using var fixture = new PackageFixture();
        AddHeadersPackage(fixture);
        var package = PlatformWindows(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(fixture, package));
        var cdx = Corpus.TestSupport.SaveJson(result.Document.Model, SbomFormat.CycloneDx).Root;
        var spdx = Corpus.TestSupport.SaveJson(result.Document.Model, SbomFormat.Spdx).Root;

        // Assert
        Assert.Contains(Corpus.TestSupport.AllCdxComponents(cdx), c => Corpus.TestSupport.Text(c, "name") == HeadersId);
        Assert.DoesNotContain(Corpus.TestSupport.Array(spdx, "relationships"), r =>
            Corpus.TestSupport.Text(r, "relationshipType") == "DEPENDS_ON" &&
            Corpus.TestSupport.Text(r, "relatedSpdxElement") == "NOASSERTION");
    }

    /// <summary>
    ///     Proves story A2: the embedded library has <c>.a</c> and <c>.icf</c> files, which are payload files of the
    ///     subject (a static library under <c>lib/</c> raises no SBM3016).
    /// </summary>
    [Fact]
    public void NativePackage_PlatformArm_StaticArchivesAndLinkerScriptsAreSubjectFiles()
    {
        // Arrange: the headers package is not in the cache
        using var fixture = new PackageFixture();
        var package = PlatformArm(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(fixture, package));
        var model = ModelOf(result);

        // Assert: both archives and the linker script belong to the subject, and nothing is unattributed
        var archives = model.Files.Values.Where(f => f.Path.EndsWith(".a", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, archives.Count);
        Assert.All(archives, f => Assert.False(f.Classification.Executable));
        Assert.All(model.Files.Values, f => Assert.True(ContainsFile(model, SubjectOf(model), f.Path)));
        Assert.Contains(model.Files.Values, f => f.Path.EndsWith(".icf", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");

        // The dependency that no folder holds is reported and kept with its range
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3003" && d.Message.Contains(HeadersId, StringComparison.Ordinal));
        var headers = Find(model, HeadersId);
        Assert.Null(headers.Version);
        Assert.Equal("[2.0.0-beta.9, )", headers.Properties["sbommark:versionRange"]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3014");
    }

    /// <summary>
    ///     Proves story A2 for a consumer: the firmware application depends on the embedded library; the SBOM that the
    ///     library carries gives the vendored components with their contains tree, and the toolchain and NuGet, which are
    ///     build tools of the library, are excluded.
    /// </summary>
    [Fact]
    public void NativePackage_FirmwareApp_VendoredComponentsMergedAndBuildToolsExcluded()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwareApp(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(fixture, package));
        var model = ModelOf(result);

        // Assert: the library at the version that the exact range names, with the vendored tree beneath it
        var platform = Find(model, "Contoso.Platform.arm");
        Assert.Equal("2.0.0-beta.9", platform.Version);
        var hal = Find(model, "Vendored HAL");
        Assert.Contains(model.Relationships, r => r.From == platform.Key && r.Kind == RelationshipKind.Contains && r.To == hal.Key);
        Assert.Contains(model.Relationships, r => r.From == hal.Key && r.Kind == RelationshipKind.Contains && r.To == Find(model, "Vendored Kernel").Key);
        Assert.Contains(model.Relationships, r => r.From == hal.Key && r.Kind == RelationshipKind.Contains && r.To == Find(model, "Vendored Net Stack").Key);
        Assert.Equal("BSD-3-Clause", hal.DeclaredLicense.ToString());
        Assert.False(hal.ConcludedLicense.IsExpression);

        // The tools are not components of the consumer
        Assert.DoesNotContain(model.Components.Values, c => c.Name is "Example ARM Compiler" or "NuGet");
        Assert.Contains("2 occurrence", result.Diagnostics.Single(d => d.Code == "SBM3031").Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030" or "SBM3016");

        // The images and scripts are text, so nothing is unattributed
        Assert.Equal("embedded-sbom,nuspec", platform.Properties["sbommark:detector"]);
    }

    /// <summary>
    ///     Proves story A3: the headers-only package has an empty dependency group, which is no proof that nothing else is
    ///     inside, so the dependencies are unknown, with the information that says so; a decoration that asserts
    ///     completeness changes that.
    /// </summary>
    [Fact]
    public void NativePackage_HeadersOnly_EmptyGroupIsUnknownUntilDecorationAsserts()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = HeadersOnly(fixture);

        // Act
        var unknown = SbomGenerator.Generate(Options(fixture, package));
        var complete = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Timestamp = Timestamp,
            Decoration = SbomDecoration.Parse(
                "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Contoso.Platform.headers }\n    dependencies-complete: true\n",
                "complete.yaml",
                null),
        });

        // Assert
        Assert.Equal(Completeness.Unknown, SubjectOf(ModelOf(unknown)).DependencyCompleteness);
        Assert.Contains(unknown.Diagnostics, d => d.Code == "SBM3035");
        Assert.Equal(Completeness.Complete, SubjectOf(ModelOf(complete)).DependencyCompleteness);
        Assert.DoesNotContain(ModelOf(unknown).Relationships, r => r.Kind == RelationshipKind.DependsOn);
    }

    /// <summary>
    ///     Proves decision D34: naming the restore graph without an assets file stays the error SBM3001, naming only the
    ///     nuspec detector gives no skip information, and the embedded SBOM detector alone is told that it has no
    ///     packages to read.
    /// </summary>
    [Fact]
    public void NativePackage_ExplicitDetectors_RestoreGraphWithoutAssetsFails()
    {
        // Arrange
        using var fixture = new PackageFixture();
        AddHeadersPackage(fixture);
        var package = PlatformWindows(fixture);

        // Act
        var error = Assert.Throws<SbomException>(() => SbomGenerator.Generate(Options(fixture, package, "project-assets")));
        var nuspecOnly = SbomGenerator.Generate(Options(fixture, package, "nuspec"));
        var embeddedOnly = SbomGenerator.Generate(Options(fixture, package, "embedded-sbom"));

        // Assert
        Assert.Equal("SBM3001", Assert.Single(error.Diagnostics).Code);
        Assert.DoesNotContain(nuspecOnly.Diagnostics, d => d.Code == "SBM3034");
        Assert.Equal("nuspec", Find(ModelOf(nuspecOnly), HeadersId).Properties["sbommark:detector"]);
        Assert.Contains(nuspecOnly.Diagnostics, d => d.Code == "SBM3035");
        Assert.Contains("name one of them too", Assert.Single(embeddedOnly.Diagnostics, d => d.Code == "SBM3025").Message, StringComparison.Ordinal);
        Assert.Null(Find(ModelOf(embeddedOnly), HeadersId).Version);
    }

    /// <summary>
    ///     Proves that the nuspec detector run next to an assets file adds nothing for a package that the restore graph
    ///     lists (the graph has the exact version), and that nothing is reported as skipped.
    /// </summary>
    [Fact]
    public void NativePackage_NuspecNamedNextToAssets_RestoreGraphWins()
    {
        // Arrange: the nuspec range allows 1.0.0 and the cache also holds 1.0.5, which the graph chose
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        fixture.AddCachedPackage("Declared.Pkg", "1.0.5", "<authors>Declared Authors</authors>");
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            Detectors = ["project-assets", "nuspec"],
        };

        // Act
        var result = SbomGenerator.Generate(options);
        var model = ModelOf(result);

        // Assert: one component, from the graph, with no unknown completeness
        var declared = Find(model, "Declared.Pkg");
        Assert.Equal("1.0.0", declared.Version);
        Assert.Equal("project-assets", declared.Properties["sbommark:detector"]);
        Assert.Equal(Completeness.Complete, SubjectOf(model).DependencyCompleteness);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3034" or "SBM3035");
    }

    /// <summary>
    ///     Proves that a run with an assets file does not run the nuspec detector by default and says nothing about a
    ///     skipped detector (the behavior of an SDK-style project does not change).
    /// </summary>
    [Fact]
    public void NativePackage_WithAssetsFile_DefaultSetUnchanged()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3034" or "SBM3035");
        Assert.Equal(Completeness.Complete, SubjectOf(ModelOf(result)).DependencyCompleteness);
        Assert.Equal("project-assets", Find(ModelOf(result), "Declared.Pkg").Properties["sbommark:detector"]);
    }

    /// <summary>
    ///     Proves that a static library outside the <c>lib/</c> folder of a package, which nothing names, is reported as
    ///     an unattributed binary (SBM3016), unless it is named like an assembly of the project.
    /// </summary>
    [Fact]
    public void NativePackage_StaticLibraryOutsideLib_ReportedUnlessNamedLikeTheProject()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = fixture.WriteNupkg(
            "contoso.vendor.1.0.0.nupkg",
            PackageFixture.Nuspec("Contoso.Vendor", "1.0.0", "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/other.a"] = StaticLibrary("other"),
                ["tools/Contoso.Vendor.lib"] = StaticLibrary("own"),
                ["lib/native/inside.a"] = StaticLibrary("inside"),
            },
            "Contoso.Vendor.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(fixture, package));

        // Assert: only the library that is neither under lib/ nor named like the project
        var finding = Assert.Single(result.Diagnostics, d => d.Code == "SBM3016");
        Assert.Contains("tools/other.a", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Contoso.Vendor.lib", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves, through the public API, that a package without an assets file is described from its nuspec in both
    ///     formats: the dependency and the component that its SBOM carries are in both, the build tool of that SBOM is in
    ///     neither, and the dependencies of the subject, which are unknown, are not stated in SPDX (GitHub issue #97).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_NativePackageWithoutAssets_NuspecDependencyMerged()
    {
        // Arrange: the firmware application, whose nuspec declares the embedded library that carries an SBOM
        using var fixture = new PackageFixture();
        var package = FirmwareApp(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(fixture, package));
        var (cdx, _) = Corpus.TestSupport.SaveJson(ModelOf(result), SbomFormat.CycloneDx);
        var (spdx, _) = Corpus.TestSupport.SaveJson(ModelOf(result), SbomFormat.Spdx);

        // Assert
        Assert.Contains(Corpus.TestSupport.AllCdxComponents(cdx), c => Corpus.TestSupport.Text(c, "name") == "Contoso.Platform.arm");
        Assert.Contains(Corpus.TestSupport.AllCdxComponents(cdx), c => Corpus.TestSupport.Text(c, "name") == "Vendored HAL");
        Assert.DoesNotContain(Corpus.TestSupport.AllCdxComponents(cdx), c => Corpus.TestSupport.Text(c, "name") == "Example ARM Compiler");
        Assert.Equal("Vendored HAL", Corpus.TestSupport.Text(Corpus.TestSupport.SpdxPackage(spdx, "Vendored HAL"), "name"));
        Assert.DoesNotContain(Corpus.TestSupport.Array(spdx, "packages"), p => Corpus.TestSupport.Text(p, "name") == "Example ARM Compiler");
        Assert.DoesNotContain(Corpus.TestSupport.Array(spdx, "relationships"), r =>
            Corpus.TestSupport.Text(r, "relationshipType") == "DEPENDS_ON" && Corpus.TestSupport.Text(r, "relatedSpdxElement") == "NOASSERTION");
    }

    /// <summary>
    ///     Proves that the root of the SPDX 2.2 of a package is accepted when it has a swid package URL and the real
    ///     version of the package (decision D39), and rejected when the version is another one and nothing else vouches
    ///     for it.
    /// </summary>
    /// <param name="rootVersion">The version of the root.</param>
    /// <param name="accepted">Whether the SBOM is merged.</param>
    [Theory]
    [InlineData("2.0.0-beta.9", true)]
    [InlineData("2.0.0-BETA.9", true)]
    [InlineData("0.0.0", true)]
    [InlineData("1.0.0", true)]
    [InlineData("2.0.0-beta.8", false)]
    [InlineData("3.1.4", false)]
    public void NativePackage_SwidRoot_RealVersionIsAcceptedOtherVersionIsNot(string rootVersion, bool accepted)
    {
        // Arrange: the headers package carries a document whose root has the version under test
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            HeadersId,
            PackageVersion,
            "<authors>Contoso Ltd.</authors>",
            new Dictionary<string, byte[]> { ["_manifest/spdx_2.2/manifest.spdx.json"] = Spdx22(HeadersId, rootVersion) });
        var package = PlatformWindows(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(fixture, package));

        // Assert
        Assert.Equal(accepted ? 0 : 1, result.Diagnostics.Count(d => d.Code == "SBM3030"));
        Assert.Equal(accepted, result.Diagnostics.Any(d => d.Code == "SBM3031"));
    }
}
