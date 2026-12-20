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

using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Generation.EmbeddedSbomScenarios;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Tests of the <c>EmbeddedSbomDetector</c> class (decisions D31 and D32): the standard detector that reads the SBOMs
///     in the <c>_manifest/</c> folder of dependency packages and merges them beneath the dependencies. The vendor SBOMs
///     of SbomMark's formats are generated with SbomMark itself; the SPDX 2.2 documents are Microsoft.Sbom.Targets
///     output: a copy of the manifest of the package DemaConsulting.TestResults 1.5.0 (MIT, from the DEMA Consulting
///     repository TestResults) and a hand-written document of the same shape that adds a bundled component.
/// </summary>
public partial class EmbeddedSbomDetectorTests
{
    /// <summary>
    ///     Gets the expression that finds the version of the root package that has a swid reference (source generated).
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex("\"versionInfo\": \"2.0.0\"(,\\s*\"externalRefs\": \\[\\s*\\{[^}]*pkg:swid)")]
    private static partial Regex RootVersionWithSwid();

    /// <summary>
    ///     Gets the expression that finds the root package with its swid reference locator (source generated).
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex("\"versionInfo\": \"2.0.0\"(,\\s*\"externalRefs\": \\[\\s*\\{[^}]*\"referenceLocator\": \")pkg:swid[^\"]*\"")]
    private static partial Regex RootSwidLocator();

    /// <summary>
    ///     Gets the bytes of the generated consumer SBOM in one format.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <param name="format">The format.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Bytes(SbomGenerationResult result, SbomFormat format) => TestSupport.Save(result.Document, format).Bytes;

    /// <summary>
    ///     Proves that the CycloneDX SBOM of a dependency is merged: the bundled runtime component that only the vendor
    ///     describes is added beneath the dependency with its declared license and without its concluded license, the
    ///     build-only component is left out and counted, and the dependency records both detectors.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_SbomMarkCycloneDx_MergesRuntimeComponentsOnly()
    {
        // Arrange: the vendor SBOM concludes the license of the bundled component, which the consumer must not copy
        var vendor = VendorSbom();
        Assert.True(vendor.Model.Components.Values.Single(c => c.Name == "Native.Zlib").ConcludedLicense.IsExpression);
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, vendor, SbomFormat.CycloneDx);

        // Act
        var result = Generate(fixture, package, assets);
        var model = ModelOf(result);

        // Assert: Native.Zlib is authoritative from the SBOM, except for the concluded license
        var zlib = Find(model, "Native.Zlib");
        Assert.Equal("pkg:nuget/Native.Zlib@1.3.1", zlib.Purl);
        Assert.Equal("Zlib", zlib.DeclaredLicense.ToString());
        Assert.False(zlib.ConcludedLicense.IsExpression);
        Assert.Null(zlib.ConcludedProvenance);
        Assert.Equal("Zlib Authors", zlib.Supplier?.Name);
        Assert.NotNull(zlib.Hashes[HashAlgorithmId.Sha512]);
        Assert.Equal("embedded-sbom", zlib.Properties["sbommark:detector"]);
        Assert.Equal(VendorCycloneDxSource, zlib.Properties["sbommark:sourceSbom"]);
        var vendorComponent = Find(model, "Vendor.Lib");
        Assert.Contains(model.Relationships, r => r.From == vendorComponent.Key && r.To == zlib.Key);

        // The build-only component is left out and counted in one information diagnostic
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Build.Tool");
        var info = Assert.Single(result.Diagnostics, d => d.Code == "SBM3031");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("1 occurrence", info.Message, StringComparison.Ordinal);

        // The dependency records both sources, and nothing else warns
        Assert.Equal("embedded-sbom,project-assets", vendorComponent.Properties["sbommark:detector"]);
        Assert.Equal(VendorCycloneDxSource, vendorComponent.Properties["sbommark:sourceSbom"]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == SbomSeverity.Warning && d.Code is "SBM3029" or "SBM3030");
    }

    /// <summary>
    ///     Proves precedence: the data of the restore graph stays for a component that it knows, a gap is filled from the
    ///     SBOM, and a different concrete value is kept as information and as the property sbommark:conflict.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_KnownComponent_KeepsEvidenceFillsGapsAndRecordsConflict()
    {
        // Arrange: the consumer's Vendor.Core says MIT and has no description; the vendor SBOM says Apache-2.0
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, VendorSbom(), SbomFormat.CycloneDx);

        // Act
        var result = Generate(fixture, package, assets);
        var core = Find(ModelOf(result), "Vendor.Core");

        // Assert
        Assert.Equal("MIT", core.DeclaredLicense.ToString());
        Assert.Equal("Core of the vendor", core.Description);
        Assert.Equal("embedded-sbom,project-assets", core.Properties["sbommark:detector"]);
        Assert.Equal(VendorCycloneDxSource, core.Properties["sbommark:sourceSbom"]);
        Assert.Equal("declaredLicense=Apache-2.0", core.Properties["sbommark:conflict"]);
        var info = Assert.Single(result.Diagnostics, d => d.Code == "SBM3027");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("declaredLicense 'MIT' is kept, 'Apache-2.0' of the embedded SBOM of '" + VendorPurl + "' differs", info.Message, StringComparison.Ordinal);
        Assert.Equal(1, ModelOf(result).Components.Values.Count(c => c.Name == "Vendor.Core"));
    }

    /// <summary>
    ///     Proves that the SPDX 2.3 SBOM of SbomMark is merged like the CycloneDX one.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_SbomMarkSpdx_MergesRuntimeComponentsOnly()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, VendorSbom(), SbomFormat.Spdx);

        // Act
        var result = Generate(fixture, package, assets);
        var model = ModelOf(result);

        // Assert: the same components as from CycloneDX, with the SPDX format in the source
        var zlib = Find(model, "Native.Zlib");
        Assert.Equal("Zlib", zlib.DeclaredLicense.ToString());
        Assert.False(zlib.ConcludedLicense.IsExpression);
        Assert.Equal(VendorSpdxSource, zlib.Properties["sbommark:sourceSbom"]);
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Build.Tool");
        Assert.Contains("1 occurrence", result.Diagnostics.Single(d => d.Code == "SBM3031").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the SPDX 2.2 manifest of Microsoft.Sbom.Targets is merged: the dependency of the dependency and
    ///     the bundled component without a NuGet identity come in, the build tool that the nuspec does not declare is
    ///     left out, the concluded license of the bundled component is not copied, and the file hashes of the manifest
    ///     agree with the files of the package folder.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_MicrosoftSpdx_MergesDeclaredClosureAndBundledComponents()
    {
        // Arrange: the manifest of the vendor package, placed where Microsoft.Sbom.Targets writes it
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, "_manifest/spdx_2.2/manifest.spdx.json", FixtureFile("microsoft-vendor-lib-2.0.0.spdx.json"));

        // Act
        var result = Generate(fixture, package, assets);
        var model = ModelOf(result);

        // Assert: the transitive dependency of Vendor.Core and the bundled zlib
        var helper = Find(model, "Core.Helper");
        Assert.Equal("MIT", helper.DeclaredLicense.ToString());
        Assert.Equal("Helper Authors", helper.Supplier?.Name);
        var core = Find(model, "Vendor.Core");
        Assert.Contains(model.Relationships, r => r.From == core.Key && r.To == helper.Key && r.Scope == DependencyScope.Runtime);
        var zlib = Find(model, "zlib");
        Assert.Equal("pkg:generic/zlib@1.3.1", zlib.Purl);
        Assert.Equal("Zlib", zlib.DeclaredLicense.ToString());
        Assert.False(zlib.ConcludedLicense.IsExpression);
        Assert.Contains(model.Relationships, r => r.From == Find(model, "Vendor.Lib").Key && r.Kind == RelationshipKind.Contains && r.To == zlib.Key);
        Assert.Equal(
            VendorPurl + " spdx-2.2 _manifest/spdx_2.2/manifest.spdx.json http://spdx.org/spdxdocs/Vendor.Lib/Vendor.Lib/2.0.0/aB3dEfGhIjKlMnOpQrStUw",
            zlib.Properties["sbommark:sourceSbom"]);

        // Microsoft.Sbom.Targets is not declared by the nuspec of the dependency: a private asset of its build
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Microsoft.Sbom.Targets");
        Assert.Contains("1 occurrence", result.Diagnostics.Single(d => d.Code == "SBM3031").Message, StringComparison.Ordinal);

        // The package listed as its own dependency is the dependency itself, not a second component
        Assert.Equal(1, model.Components.Values.Count(c => c.Name == "Vendor.Lib"));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030");
    }

    /// <summary>
    ///     Proves the real manifest of DemaConsulting.TestResults 1.5.0: its root has the version 0.0.0, which the tool
    ///     writes before the version is resolved, and the package is identified by its own listing; all six packages
    ///     that it lists are build tools that the nuspec does not declare, so none is merged.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_MicrosoftSpdx_RealManifest_RootWithUnresolvedVersionAcceptedBuildToolsLeftOut()
    {
        // Arrange: the real manifest and nuspec in the package folder of the real package id and version; the manifest
        // lists the hash of the nuspec, which NuGet extracts unchanged, so the file check passes on the real bytes (the
        // assemblies that it lists are not in the folder, which is no mismatch)
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "DemaConsulting.TestResults",
            "1.5.0",
            "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license><projectUrl>https://github.com/demaconsulting/TestResults</projectUrl>",
            new Dictionary<string, byte[]>
            {
                ["DemaConsulting.TestResults".ToLowerInvariant() + ".nuspec"] = FixtureFile("microsoft-real-package-1.5.0.nuspec"),
                ["_manifest/spdx_2.2/manifest.spdx.json"] = FixtureFile("microsoft-real-manifest-1.5.0.spdx.json"),
            });
        var assets = fixture.Assets("Consumer.App")
            .Package("DemaConsulting.TestResults", "1.5.0", ["lib/net10.0/DemaConsulting.TestResults.dll"], direct: true)
            .Write();
        var package = fixture.WriteNupkg(
            "consumer.app.1.0.0.nupkg",
            PackageFixture.Nuspec("Consumer.App", "1.0.0", "<authors>Consumer Inc</authors>", new Dictionary<string, string> { ["DemaConsulting.TestResults"] = "1.5.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Consumer.App.dll"] = PackageFixture.Binary("consumer") },
            "Consumer.App.nuspec");

        // Act
        var result = Generate(fixture, package, assets);
        var model = ModelOf(result);

        // Assert: only the subject and the dependency; the dependency records the manifest as a source
        Assert.Equal(["Consumer.App", "DemaConsulting.TestResults"], model.Components.Values.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
        var dependency = Find(model, "DemaConsulting.TestResults");
        Assert.Equal("embedded-sbom,project-assets", dependency.Properties["sbommark:detector"]);
        Assert.Equal(Completeness.Unknown, dependency.ContentCompleteness);
        Assert.Equal(
            "pkg:nuget/DemaConsulting.TestResults@1.5.0 spdx-2.2 _manifest/spdx_2.2/manifest.spdx.json http://spdx.org/spdxdocs/DemaConsulting.TestResults/DemaConsulting.TestResults/0.0.0/72tPZ-KRAkKbCgcat2OCOQ",
            dependency.Properties["sbommark:sourceSbom"]);
        Assert.Contains("6 occurrence", result.Diagnostics.Single(d => d.Code == "SBM3031").Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030" or "SBM3032" or "SBM3033");
    }

    /// <summary>
    ///     Proves, through the public API, that the SBOM of a dependency is merged into both formats of the generated
    ///     SBOM: the bundled component is in both, the build-only component of the dependency is in neither.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_EmbeddedSbom_MergedIntoBothFormats()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, VendorSbom(), SbomFormat.Spdx);

        // Act
        var result = Generate(fixture, package, assets);
        var (cdx, _) = TestSupport.SaveJson(ModelOf(result), SbomFormat.CycloneDx);
        var (spdx, _) = TestSupport.SaveJson(ModelOf(result), SbomFormat.Spdx);

        // Assert
        Assert.Contains(TestSupport.AllCdxComponents(cdx), c => TestSupport.Text(c, "name") == "Native.Zlib");
        Assert.DoesNotContain(TestSupport.AllCdxComponents(cdx), c => TestSupport.Text(c, "name") == "Build.Tool");
        Assert.Equal("Native.Zlib", TestSupport.Text(TestSupport.SpdxPackage(spdx, "Native.Zlib"), "name"));
        Assert.DoesNotContain(TestSupport.Array(spdx, "packages"), p => TestSupport.Text(p, "name") == "Build.Tool");
    }

    /// <summary>
    ///     Proves the identity of the root of a Microsoft SPDX 2.2 manifest: the tool writes the root before the version of
    ///     the build is final, so the placeholder versions and a version that the SBOM contradicts with a listing of the
    ///     package itself are accepted, and a root with another name is not.
    /// </summary>
    /// <param name="rootName">The name of the root.</param>
    /// <param name="rootVersion">The version of the root.</param>
    /// <param name="accepted">Whether the manifest is merged.</param>
    [Theory]
    [InlineData("Vendor.Lib", "2.0.0", true)]
    [InlineData("vendor.lib", "1.0.0", true)]
    [InlineData("Vendor.Lib", "0.0.0", true)]
    [InlineData("Vendor.Lib", "7.7.7", true)]
    [InlineData("Other.Lib", "2.0.0", false)]
    [InlineData("Other.Lib", "1.0.0", false)]
    public void EmbeddedSbomDetector_MicrosoftSpdx_RootIdentity_NameAndPlaceholderOrOwnListing(string rootName, string rootVersion, bool accepted)
    {
        // Arrange: the hand-written manifest with the name and version of its root package changed
        var text = Encoding.UTF8.GetString(FixtureFile("microsoft-vendor-lib-2.0.0.spdx.json"));
        text = text.Replace("\"name\": \"Vendor.Lib\",\n      \"SPDXID\": \"SPDXRef-RootPackage\"", "\"name\": \"" + rootName + "\",\n      \"SPDXID\": \"SPDXRef-RootPackage\"");
        text = RootVersionWithSwid().Replace(text, "\"versionInfo\": \"" + rootVersion + "\"$1");
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, "_manifest/spdx_2.2/manifest.spdx.json", Encoding.UTF8.GetBytes(text));

        // Act
        var result = Generate(fixture, package, assets);

        // Assert
        Assert.Equal(accepted, ModelOf(result).Components.Values.Any(c => c.Name == "zlib"));
        Assert.Equal(accepted ? 0 : 1, result.Diagnostics.Count(d => d.Code == "SBM3030"));
    }
    /// <summary>
    ///     Proves that a NuGet package URL on the root of a Microsoft manifest is an identity that must match the
    ///     package, and so must any other package URL (only the swid URL of the tool falls back to the name rule).
    /// </summary>
    /// <param name="locator">The package URL of the root.</param>
    /// <param name="accepted">Whether the manifest is merged.</param>
    [Theory]
    [InlineData("pkg:nuget/Vendor.Lib@9.9.9", false)]
    [InlineData("pkg:nuget/Other.Lib@2.0.0", false)]
    [InlineData("pkg:nuget/Vendor.Lib@2.0.0", true)]
    [InlineData("pkg:generic/Vendor.Lib@1.0.0", false)]
    [InlineData("not a package url", false)]
    [InlineData("pkg:swid/Vendor%20Inc/spdx.org/Vendor.Lib@1.0.0", true)]
    public void EmbeddedSbomDetector_MicrosoftSpdx_RootWithNuGetPurl_MustMatchThePackage(string locator, bool accepted)
    {
        // Arrange: the root has the placeholder version 1.0.0 and the package URL under test
        var text = Encoding.UTF8.GetString(FixtureFile("microsoft-vendor-lib-2.0.0.spdx.json"));
        text = RootSwidLocator().Replace(text, "\"versionInfo\": \"1.0.0\"$1" + locator + "\"");
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, "_manifest/spdx_2.2/manifest.spdx.json", Encoding.UTF8.GetBytes(text));

        // Act
        var result = Generate(fixture, package, assets);

        // Assert
        Assert.Equal(accepted, ModelOf(result).Components.Values.Any(c => c.Name == "zlib"));
        Assert.Equal(accepted ? 0 : 1, result.Diagnostics.Count(d => d.Code == "SBM3030"));
    }

    /// <summary>
    ///     Proves that a package URL on the root of an SbomMark document is the identity of the root, so that a valid
    ///     URL of another type cannot be taken for the package by its name and version, and that a root without one is
    ///     matched by name and version.
    /// </summary>
    /// <param name="purl">The package URL of the root, or null for none.</param>
    /// <param name="accepted">Whether the SBOM is merged.</param>
    [Theory]
    [InlineData("pkg:generic/Vendor.Lib@2.0.0", false)]
    [InlineData("pkg:nuget/Vendor.Lib@2.0.0", true)]
    [InlineData(null, true)]
    public void EmbeddedSbomDetector_SbomMarkRoot_PurlIsTheIdentity(string? purl, bool accepted)
    {
        // Arrange: the root keeps its name and version and gets the package URL under test
        var vendor = VendorSbom();
        vendor.Model.Subject!.Purl = purl;
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, vendor, SbomFormat.CycloneDx);

        // Act
        var result = Generate(fixture, package, assets);

        // Assert
        Assert.Equal(accepted, ModelOf(result).Components.Values.Any(c => c.Name == "Native.Zlib"));
        Assert.Equal(accepted ? 0 : 1, result.Diagnostics.Count(d => d.Code == "SBM3030"));
    }

    /// <summary>
    ///     Proves that the root of an SBOM is matched to the package by NuGet's version equality, not by the text: a
    ///     pre-release label with a leading zero or in another case, build metadata and a zero fourth part name the same
    ///     version, and another pre-release does not.
    /// </summary>
    /// <param name="rootVersion">The version of the root.</param>
    /// <param name="packageVersion">The version of the package, as the restore graph names it.</param>
    /// <param name="useLocator">True to name the root by a package URL, false by its name and version.</param>
    /// <param name="accepted">Whether the root is the package.</param>
    [Theory]
    [InlineData("1.0.0-beta.01", "1.0.0-beta.1", false, true)]
    [InlineData("1.0.0-beta.01", "1.0.0-beta.1", true, true)]
    [InlineData("1.0.0-BETA.1", "1.0.0-beta.1", false, true)]
    [InlineData("1.0.0-BETA.1", "1.0.0-beta.1", true, true)]
    [InlineData("1.0.0+build.5", "1.0.0", true, true)]
    [InlineData("1.0.0.0", "1.0.0", false, true)]
    [InlineData("1.0.0-beta.2", "1.0.0-beta.1", false, false)]
    [InlineData("1.0.0-beta.2", "1.0.0-beta.1", true, false)]
    [InlineData("1.0.0-beta", "1.0.0", true, false)]
    public void EmbeddedSbomDetector_RootMatches_PrereleaseAndMetadata_ComparedByNuGetEquality(string rootVersion, string packageVersion, bool useLocator, bool accepted)
    {
        // Arrange
        var root = new Component { Key = "root", Name = "Vendor.Lib", Version = rootVersion };
        if (useLocator)
        {
            root.Purl = "pkg:nuget/Vendor.Lib@" + rootVersion.Replace("+", "%2B", StringComparison.Ordinal);
        }

        var node = new DependencyNode { Id = "Vendor.Lib", Version = packageVersion };

        // Act and assert
        Assert.Equal(accepted, EmbeddedSbomDetector.RootMatches(root, node));
    }

    /// <summary>
    ///     Proves that what the reader found in a used SBOM is reported with the package: an invalid license is the
    ///     warning SBM3032 (and the document is still merged), and data that the model has no place for is the
    ///     information SBM3033.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_ReaderFindings_ReportedWithThePackage()
    {
        // Arrange: the Microsoft manifest with a license that is not an expression and a document annotation
        var text = Encoding.UTF8.GetString(FixtureFile("microsoft-vendor-lib-2.0.0.spdx.json"))
            .Replace("\"licenseDeclared\": \"MIT\"", "\"licenseDeclared\": \"MIT AND (BROKEN\"")
            .Replace(
                "\"spdxVersion\": \"SPDX-2.2\",",
                "\"spdxVersion\": \"SPDX-2.2\",\n  \"annotations\": [{ \"annotationType\": \"OTHER\", \"annotator\": \"Tool: x\", \"annotationDate\": \"2026-01-01T00:00:00Z\", \"comment\": \"c\" }],");
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, "_manifest/spdx_2.2/manifest.spdx.json", Encoding.UTF8.GetBytes(text));

        // Act
        var result = Generate(fixture, package, assets);

        // Assert: still merged, with the findings named after the package and the document
        Assert.Contains(ModelOf(result).Components.Values, c => c.Name == "zlib");
        var warning = Assert.Single(result.Diagnostics, d => d.Code == "SBM3032");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Vendor.Lib 2.0.0 _manifest/spdx_2.2/manifest.spdx.json: SBM1104", warning.Message, StringComparison.Ordinal);
        var info = Assert.Single(result.Diagnostics, d => d.Code == "SBM3033");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("not merged", info.Message, StringComparison.Ordinal);
    }
    /// <summary>
    ///     Proves that the version of the specification must be the one that the path says: SPDX 2.2 in the SPDX 2.3
    ///     folder, SPDX 2.3 in the Microsoft 2.2 folder and CycloneDX 1.5 in the 1.6 folder are SBM3029.
    /// </summary>
    /// <param name="kind">The mismatch under test.</param>
    [Theory]
    [InlineData("spdx22In23")]
    [InlineData("spdx23In22")]
    [InlineData("cdx15In16")]
    public void EmbeddedSbomDetector_SpecVersionOfAnotherLocation_WarnsSbm3029(string kind)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        switch (kind)
        {
            case "spdx22In23":
                Place(vendorFolder, "_manifest/spdx_2.3/manifest.spdx.json", FixtureFile("microsoft-vendor-lib-2.0.0.spdx.json"));
                break;
            case "spdx23In22":
                Place(vendorFolder, "_manifest/spdx_2.2/manifest.spdx.json", TestSupport.Save(VendorSbom(), SbomFormat.Spdx).Bytes);
                break;
            default:
                var cdx = Encoding.UTF8.GetString(TestSupport.Save(VendorSbom(), SbomFormat.CycloneDx).Bytes).Replace("\"specVersion\": \"1.6\"", "\"specVersion\": \"1.5\"");
                Assert.Contains("\"specVersion\": \"1.5\"", cdx, StringComparison.Ordinal);
                Place(vendorFolder, "_manifest/cyclonedx_1.6/manifest.cdx.json", Encoding.UTF8.GetBytes(cdx));
                break;
        }

        // Act
        var result = Generate(fixture, package, assets);

        // Assert: nothing is merged and the mismatch is reported
        var warning = Assert.Single(result.Diagnostics, d => d.Code == "SBM3029");
        Assert.Contains(", not ", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ModelOf(result).Components.Values, c => c.Properties.ContainsKey("sbommark:sourceSbom"));
    }
    /// <summary>
    ///     Proves the preference order: SbomMark's CycloneDX 1.6 is used before SbomMark's SPDX 2.3 and the SPDX 2.2 of
    ///     Microsoft, and a document that is not usable is reported and the next one is tried.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_SeveralSboms_OnePerPackageByPreference()
    {
        // Arrange: all three kinds, with the Microsoft one carrying a component that the others lack
        var vendor = VendorSbom();
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, vendor, SbomFormat.CycloneDx);
        Place(vendorFolder, vendor, SbomFormat.Spdx);
        Place(vendorFolder, "_manifest/spdx_2.2/manifest.spdx.json", FixtureFile("microsoft-vendor-lib-2.0.0.spdx.json"));

        // Act: with all three, then with the CycloneDX spoiled, then with the SPDX 2.3 spoiled as well
        var all = ModelOf(Generate(fixture, package, assets));
        Place(vendorFolder, "_manifest/cyclonedx_1.6/manifest.cdx.json", Encoding.UTF8.GetBytes("{ not json"));
        var second = Generate(fixture, package, assets);
        Place(vendorFolder, "_manifest/spdx_2.3/manifest.spdx.json", Encoding.UTF8.GetBytes("[]"));
        var third = Generate(fixture, package, assets);

        // Assert: one SBOM per package, by the preference order
        Assert.EndsWith(VendorCycloneDxId, Find(all, "Native.Zlib").Properties["sbommark:sourceSbom"], StringComparison.Ordinal);
        Assert.DoesNotContain(all.Components.Values, c => c.Name == "Core.Helper");
        Assert.Contains(" spdx-2.3 _manifest/spdx_2.3/manifest.spdx.json ", Find(ModelOf(second), "Native.Zlib").Properties["sbommark:sourceSbom"], StringComparison.Ordinal);
        Assert.Equal(["SBM3029"], second.Diagnostics.Where(d => d.Code == "SBM3029").Select(d => d.Code));
        Assert.EndsWith(
            " spdx-2.2 _manifest/spdx_2.2/manifest.spdx.json http://spdx.org/spdxdocs/Vendor.Lib/Vendor.Lib/2.0.0/aB3dEfGhIjKlMnOpQrStUw",
            Find(ModelOf(third), "zlib").Properties["sbommark:sourceSbom"],
            StringComparison.Ordinal);
        Assert.Contains("2 occurrence", third.Diagnostics.Single(d => d.Code == "SBM3029").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a root that is another package is a warning and that the result is that of a dependency that
    ///     carries no SBOM.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_RootOfAnotherPackage_WarnsSbm3030AndFallsBack()
    {
        // Arrange: the SBOM of the vendor package, in the folder of a package with another version
        using var baseline = new PackageFixture();
        var (baselinePackage, baselineAssets, _) = Consumer(baseline);
        var expected = Generate(baseline, baselinePackage, baselineAssets);
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        var other = VendorSbom();
        other.Model.Subject!.Version = "9.9.9";
        other.Model.Subject.Purl = "pkg:nuget/Vendor.Lib@9.9.9";
        Place(vendorFolder, other, SbomFormat.CycloneDx);

        // Act
        var result = Generate(fixture, package, assets);

        // Assert: a warning, and the bytes of a run without the SBOM
        var warning = Assert.Single(result.Diagnostics, d => d.Code == "SBM3030");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("not the package", warning.Message, StringComparison.Ordinal);
        Assert.Equal(Bytes(expected, SbomFormat.CycloneDx), Bytes(result, SbomFormat.CycloneDx));
        Assert.Equal(Bytes(expected, SbomFormat.Spdx), Bytes(result, SbomFormat.Spdx));
    }

    /// <summary>
    ///     Proves that a malformed, unsupported or too large SBOM is the warning SBM3029 and that the result is that of
    ///     a dependency that carries no SBOM.
    /// </summary>
    /// <param name="content">The kind of the broken content.</param>
    [Theory]
    [InlineData("malformed")]
    [InlineData("notAnSbom")]
    [InlineData("unsupported")]
    [InlineData("wrongFormat")]
    [InlineData("tooLarge")]
    public void EmbeddedSbomDetector_BrokenSbom_WarnsSbm3029AndFallsBack(string content)
    {
        // Arrange: the baseline without an SBOM, and the broken document at the CycloneDX path
        using var baseline = new PackageFixture();
        var (baselinePackage, baselineAssets, _) = Consumer(baseline);
        var expected = Generate(baseline, baselinePackage, baselineAssets);
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        var bytes = content switch
        {
            "malformed" => Encoding.UTF8.GetBytes("{ \"bomFormat\": \"CycloneDX\", "),
            "notAnSbom" => Encoding.UTF8.GetBytes("{ \"hello\": 1 }"),
            "unsupported" => Encoding.UTF8.GetBytes("{ \"bomFormat\": \"CycloneDX\", \"specVersion\": \"1.3\" }"),
            "wrongFormat" => TestSupport.Save(VendorSbom(), SbomFormat.Spdx).Bytes,
            _ => Encoding.UTF8.GetBytes(new string(' ', (int)EmbeddedSbomDetector.MaxBytes + 1)),
        };
        Place(vendorFolder, "_manifest/cyclonedx_1.6/manifest.cdx.json", bytes);

        // Act
        var result = Generate(fixture, package, assets);

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == "SBM3029");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Vendor.Lib 2.0.0 _manifest/cyclonedx_1.6/manifest.cdx.json", warning.Message, StringComparison.Ordinal);
        Assert.Equal(Bytes(expected, SbomFormat.CycloneDx), Bytes(result, SbomFormat.CycloneDx));
    }

    /// <summary>
    ///     Proves the hash checks: a file hash of the SBOM that differs from the file of the package folder is the
    ///     warning SBM3030 and no merge, while a file that the folder does not have is no mismatch; a root hash that
    ///     agrees with the restored package is accepted and one that differs is the same warning.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Hashes_MismatchWarnsSbm3030AndMatchOrMissingMerges()
    {
        // Arrange: three packages: a file that differs, a root hash that differs, and a matching root hash with a file
        // that the folder lacks
        using var differentFile = new PackageFixture();
        var (package1, assets1, folder1) = Consumer(differentFile, new Dictionary<string, byte[]> { ["lib/net10.0/Vendor.Lib.dll"] = PackageFixture.Binary("tampered"), ["runtimes/win-x64/native/zlib1.dll"] = ZlibDll });
        Place(folder1, VendorSbom(), SbomFormat.CycloneDx);
        using var differentRoot = new PackageFixture();
        var (package2, assets2, folder2) = Consumer(differentRoot);
        Place(folder2, VendorSbom(new string('a', 128)), SbomFormat.CycloneDx);
        using var matching = new PackageFixture();
        var (package3, assets3, folder3) = Consumer(matching, new Dictionary<string, byte[]> { ["lib/net10.0/Vendor.Lib.dll"] = VendorDll });
        Place(folder3, VendorSbom(VendorSha512), SbomFormat.CycloneDx);

        // Act
        var file = Generate(differentFile, package1, assets1);
        var root = Generate(differentRoot, package2, assets2);
        var accepted = Generate(matching, package3, assets3);

        // Assert: the mismatches are warnings and nothing is merged; the agreeing SBOM merges without a warning
        Assert.Contains("the hash of lib/net10.0/Vendor.Lib.dll differs", Assert.Single(file.Diagnostics, d => d.Code == "SBM3030").Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ModelOf(file).Components.Values, c => c.Name == "Native.Zlib");
        Assert.Contains("the SHA-512 of the root differs", Assert.Single(root.Diagnostics, d => d.Code == "SBM3030").Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ModelOf(root).Components.Values, c => c.Name == "Native.Zlib");
        Assert.Equal("Zlib", Find(ModelOf(accepted), "Native.Zlib").DeclaredLicense.ToString());
        Assert.DoesNotContain(accepted.Diagnostics, d => d.Code is "SBM3029" or "SBM3030");
    }

    /// <summary>
    ///     Proves that an SBOM is merged only from a package of a trusted package folder: a folder that only the assets
    ///     file names is refused (SBM3021), so its packages and their SBOMs are not read.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_UntrustedPackageFolder_SbomNotRead()
    {
        // Arrange: the SBOM is in a folder that the options do not trust
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, VendorSbom(), SbomFormat.CycloneDx);
        using var trusted = new PackageFixture();
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [trusted.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
        };

        // Act
        var result = SbomGenerator.Generate(options);
        var model = ModelOf(result);

        // Assert: the folder is refused, no package is described by its folder, and nothing came from an SBOM
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3021");
        Assert.DoesNotContain(model.Components.Values, c => c.Properties.ContainsKey("sbommark:sourceSbom"));
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Native.Zlib");
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030" or "SBM3031");
    }

    /// <summary>
    ///     Proves that the SBOM of a build-only dependency is not read: its parts do not flow to a consumer, so a
    ///     broken document is not even reported.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_BuildOnlyDependency_SbomNotRead()
    {
        // Arrange: the vendor package is a private asset that the nuspec does not declare, with a broken SBOM
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture, vendorIsPrivate: true);
        Place(vendorFolder, "_manifest/cyclonedx_1.6/manifest.cdx.json", Encoding.UTF8.GetBytes("{ broken"));

        // Act
        var result = Generate(fixture, package, assets);

        // Assert
        var vendor = Find(ModelOf(result), "Vendor.Lib");
        Assert.Equal("project-assets", vendor.Properties["sbommark:detector"]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030" or "SBM3031");
    }

    /// <summary>
    ///     Proves the selection: the detector is on by default and adds nothing when no dependency carries an SBOM
    ///     (the bytes of a run with only the restore graph), and naming only the restore graph leaves the SBOM out.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Selection_DefaultOnAndNoSbomMeansUnchangedBytes()
    {
        // Arrange: a package without an SBOM, and one with
        using var plain = new PackageFixture();
        var (plainPackage, plainAssets, _) = Consumer(plain);
        using var carrying = new PackageFixture();
        var (carryingPackage, carryingAssets, folder) = Consumer(carrying);
        Place(folder, VendorSbom(), SbomFormat.CycloneDx);

        // Act
        var byDefault = Generate(plain, plainPackage, plainAssets);
        var restoreGraphOnly = Generate(plain, plainPackage, plainAssets, "project-assets");
        var carryingDefault = Generate(carrying, carryingPackage, carryingAssets);
        var carryingRestoreGraphOnly = Generate(carrying, carryingPackage, carryingAssets, "project-assets");
        var embeddedAlone = Generate(carrying, carryingPackage, carryingAssets, "embedded-sbom");

        // Assert: nothing changes without an SBOM, and an SBOM is merged by default but not when it is not selected
        Assert.Equal(Bytes(restoreGraphOnly, SbomFormat.CycloneDx), Bytes(byDefault, SbomFormat.CycloneDx));
        Assert.Equal(Bytes(restoreGraphOnly, SbomFormat.Spdx), Bytes(byDefault, SbomFormat.Spdx));
        Assert.Contains(ModelOf(carryingDefault).Components.Values, c => c.Name == "Native.Zlib");
        Assert.DoesNotContain(ModelOf(carryingRestoreGraphOnly).Components.Values, c => c.Name == "Native.Zlib");

        // The detector alone has no packages to read: it says so
        Assert.DoesNotContain(ModelOf(embeddedAlone).Components.Values, c => c.Name == "Native.Zlib");
        Assert.Contains("name one of them too", Assert.Single(embeddedAlone.Diagnostics, d => d.Code == "SBM3025").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the provenance is written like every other component property: a CycloneDX property and a line of
    ///     the SPDX package comment, for the source SBOM and for a conflict.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Provenance_WrittenInBothFormats()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, VendorSbom(), SbomFormat.CycloneDx);
        var model = ModelOf(Generate(fixture, package, assets));

        // Act
        var (cdx, _) = TestSupport.SaveJson(model, SbomFormat.CycloneDx);
        var (spdx, _) = TestSupport.SaveJson(model, SbomFormat.Spdx);

        // Assert: CycloneDX properties
        var cdxZlib = TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Native.Zlib");
        Assert.Equal([VendorCycloneDxSource], TestSupport.Properties(cdxZlib, "sbommark:sourceSbom"));
        Assert.Equal(["embedded-sbom"], TestSupport.Properties(cdxZlib, "sbommark:detector"));
        var cdxCore = TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Vendor.Core");
        Assert.Equal(["declaredLicense=Apache-2.0"], TestSupport.Properties(cdxCore, "sbommark:conflict"));
        Assert.Equal(["embedded-sbom,project-assets"], TestSupport.Properties(cdxCore, "sbommark:detector"));

        // SPDX package comment lines
        var spdxZlib = TestSupport.Text(TestSupport.SpdxPackage(spdx, "Native.Zlib"), "comment")!.Split('\n');
        Assert.Contains("sbommark:sourceSbom=" + VendorCycloneDxSource, spdxZlib);
        Assert.Contains("sbommark:detector=embedded-sbom", spdxZlib);
        var spdxCore = TestSupport.Text(TestSupport.SpdxPackage(spdx, "Vendor.Core"), "comment")!.Split('\n');
        Assert.Contains("sbommark:conflict=declaredLicense=Apache-2.0", spdxCore);
    }

    /// <summary>
    ///     Proves decision D63 (provenance): the entry names the format, the path in the package and the stable identity
    ///     of the document, holds no time, does not change when the vendor rebuilds its SBOM with another timestamp, and
    ///     is read back unchanged from both formats.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Provenance_StableAndReadBackFromBothFormats()
    {
        // Arrange: the same vendor SBOM built at two times
        static string Entry(string timestamp, SbomFormat saved, SbomFormat embedded)
        {
            using var fixture = new PackageFixture();
            var (package, assets, vendorFolder) = Consumer(fixture);
            Place(vendorFolder, VendorSbom(timestamp: timestamp), embedded);
            var result = Generate(fixture, package, assets);
            var loaded = TestSupport.Load(TestSupport.Save(result.Document, saved).Bytes);
            return Find(ModelOf(result), "Native.Zlib").Properties["sbommark:sourceSbom"] +
                   "|" + loaded.Model.Components.Values.Single(c => c.Name == "Native.Zlib").Properties["sbommark:sourceSbom"];
        }

        // Act
        var early = Entry("2026-01-02T03:04:05Z", SbomFormat.CycloneDx, SbomFormat.CycloneDx);
        var late = Entry("2027-06-07T08:09:10Z", SbomFormat.CycloneDx, SbomFormat.CycloneDx);
        var spdxEarly = Entry("2026-01-02T03:04:05Z", SbomFormat.Spdx, SbomFormat.Spdx);
        var spdxLate = Entry("2027-06-07T08:09:10Z", SbomFormat.Spdx, SbomFormat.Spdx);

        // Assert: no time, equal across the rebuilds, and the readers give back what the writers wrote
        Assert.Equal(VendorCycloneDxSource + "|" + VendorCycloneDxSource, early);
        Assert.Equal(early, late);
        Assert.Equal(VendorSpdxSource + "|" + VendorSpdxSource, spdxEarly);
        Assert.Equal(spdxEarly, spdxLate);
        Assert.DoesNotContain("2026", early, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document without a serial number or namespace is identified by the hash of its bytes.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_DocumentIdentity_WithoutSerialNumberOrNamespace_IsTheHashOfTheDocument()
    {
        // Arrange
        var bytes = Encoding.UTF8.GetBytes("{}");

        // Act
        var identity = EmbeddedSbomDetector.DocumentIdentity(new SbomModel(), bytes);

        // Assert
        Assert.Equal("sha256:44136fa355b3678a1146ad16f7e8649e94fb4fc21fe77e8310c060f61caaff8a", identity);
    }

    /// <summary>
    ///     Proves decision D63 (supplier): the supplier that the SBOM of a dependency states replaces the supplier that the
    ///     build inferred from the authors, is attributed to the embedded SBOM in both formats and reads back; a supplier
    ///     that the SBOM itself inferred (a component that is not the package) stays inferred.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_StatedSupplier_ReplacesInferredAndIsAttributedToTheEmbeddedSbom()
    {
        // Arrange: the vendor states Contoso Ltd.; the consumer's nuspec names Vendor Inc as author (the inferred supplier)
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, VendorSbom(supplier: "Contoso Ltd."), SbomFormat.CycloneDx);

        // Act
        var result = Generate(fixture, package, assets);
        var model = ModelOf(result);
        var (cdx, _) = TestSupport.SaveJson(model, SbomFormat.CycloneDx);
        var (spdx, _) = TestSupport.SaveJson(model, SbomFormat.Spdx);
        var reloaded = TestSupport.Load(TestSupport.Save(result.Document, SbomFormat.CycloneDx).Bytes).Model;
        var reloadedSpdx = TestSupport.Load(TestSupport.Save(result.Document, SbomFormat.Spdx).Bytes).Model;

        // Assert: the dependency takes the supplier that the vendor stated; the component that only the SBOM lists keeps
        // what the SBOM says about it, which is inferred from its authors
        var lib = Find(model, "Vendor.Lib").Supplier!;
        Assert.Equal(("Contoso Ltd.", ValueSource.EmbeddedSbom), (lib.Name, lib.Source));
        Assert.Equal(ValueSource.EmbeddedSbom, Find(reloaded, "Vendor.Lib").Supplier!.Source);
        Assert.Equal(ValueSource.EmbeddedSbom, Find(reloadedSpdx, "Vendor.Lib").Supplier!.Source);
        Assert.Equal(
            ["embedded-sbom"],
            TestSupport.Properties(TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Vendor.Lib"), "sbommark:supplierSource"));
        Assert.Contains("sbommark:supplierSource=embedded-sbom", TestSupport.Text(TestSupport.SpdxPackage(spdx, "Vendor.Lib"), "comment")!.Split('\n'));
        var zlib = Find(model, "Native.Zlib").Supplier!;
        Assert.Equal(("Zlib Authors", ValueSource.Inferred), (zlib.Name, zlib.Source));

        // The vendor SBOM that takes the supplier of its own package from the authors states it as the supplier of the
        // package (declared), so the consumer's inferred guess gives way to it too
        using var authors = new PackageFixture();
        var (package2, assets2, vendorFolder2) = Consumer(authors);
        Place(vendorFolder2, VendorSbom(), SbomFormat.CycloneDx);
        var fromAuthors = Find(ModelOf(Generate(authors, package2, assets2)), "Vendor.Lib").Supplier!;
        Assert.Equal(("Vendor Inc", ValueSource.EmbeddedSbom), (fromAuthors.Name, fromAuthors.Source));

        // Without an SBOM the supplier stays inferred from the authors
        using var plain = new PackageFixture();
        var (package3, assets3, _) = Consumer(plain);
        var guessed = Find(ModelOf(Generate(plain, package3, assets3)), "Vendor.Lib").Supplier!;
        Assert.Equal(("Vendor Inc", ValueSource.Inferred), (guessed.Name, guessed.Source));
    }

    /// <summary>
    ///     Proves decision D63 (completeness): the statements that the SBOM of a dependency makes about the package itself
    ///     are carried onto the component, so that a consumer is no longer told that the completeness of its contents is
    ///     unknown; a component that only the SBOM lists keeps its own claim, and a root that does not name the package
    ///     exactly (the placeholder version of Microsoft.Sbom.Targets) carries nothing.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Completeness_StatedByTheSbom_CarriedOntoTheDependency()
    {
        // Arrange: the vendor SBOM states complete dependencies and contents for Vendor.Lib
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, VendorSbom(), SbomFormat.CycloneDx);
        using var plain = new PackageFixture();
        var (plainPackage, plainAssets, _) = Consumer(plain);

        // Act
        var model = ModelOf(Generate(fixture, package, assets));
        var withoutSbom = ModelOf(Generate(plain, plainPackage, plainAssets));
        var (cdx, _) = TestSupport.SaveJson(model, SbomFormat.CycloneDx);

        // Assert: without the SBOM the contents of the dependency are unknown, with it they are complete
        Assert.Equal(Completeness.Unknown, Find(withoutSbom, "Vendor.Lib").ContentCompleteness);
        var vendorLib = Find(model, "Vendor.Lib");
        Assert.Equal(Completeness.Complete, vendorLib.ContentCompleteness);
        Assert.Equal(Completeness.Complete, vendorLib.DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, Find(model, "Vendor.Core").ContentCompleteness);

        // The composition of the written document says so (the dependencies and the assemblies aggregates)
        var assemblies = TestSupport.Array(cdx, "compositions")
            .Where(c => TestSupport.Text(c, "aggregate") == "complete" && c.TryGetProperty("assemblies", out _))
            .SelectMany(c => c.GetProperty("assemblies").EnumerateArray().Select(a => a.GetString()))
            .ToList();
        Assert.Contains(vendorLib.Key, assemblies);
    }

    /// <summary>
    ///     Proves decision D63 (final graph): a decoration that adds a contained component to a merged library, or a
    ///     dependency to it, is applied after the merge and takes back the <c>complete</c> that the library's SBOM stated
    ///     for the list that the decoration has grown; a list that the decoration leaves alone keeps the statement, and
    ///     a decoration that states the completeness itself wins.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Completeness_DecorationAddsToTheGraph_CarriedStatementIsRevalidated()
    {
        // Arrange: the library states complete dependencies and contents; the decoration adds a part that it contains
        const string header = "schema: sbommark-decoration/1\n";
        var addsContent = SbomDecoration.Parse(
            header + "components:\n  - id: extra\n    name: Extra Part\n    version: \"1.0\"\n" +
            "relationships:\n  - { from: \"purl:pkg:nuget/Vendor.Lib@2.0.0\", type: contains, to: extra }\n",
            "extra.yaml",
            null);
        var addsDependency = SbomDecoration.Parse(
            header + "components:\n  - id: extra\n    name: Extra Part\n    version: \"1.0\"\n" +
            "relationships:\n  - { from: \"purl:pkg:nuget/Vendor.Lib@2.0.0\", type: depends-on, to: extra }\n",
            "extra-dependency.yaml",
            null);
        var states = SbomDecoration.Parse(
            header + "components:\n  - id: extra\n    name: Extra Part\n    version: \"1.0\"\n" +
            "relationships:\n  - { from: \"purl:pkg:nuget/Vendor.Lib@2.0.0\", type: depends-on, to: extra }\n" +
            "overrides:\n  - { match: { purl: \"pkg:nuget/Vendor.Lib@2.0.0\" }, dependencies-complete: true }\n",
            "states.yaml",
            null);
        static Completeness Run(SbomDecoration? decoration, bool contents, params string[] detectors)
        {
            using var fixture = new PackageFixture();
            var (package, assets, vendorFolder) = Consumer(fixture);
            Place(vendorFolder, VendorSbom(), SbomFormat.CycloneDx);
            var lib = Find(ModelOf(Generate(fixture, package, assets, decoration, detectors)), "Vendor.Lib");
            return contents ? lib.ContentCompleteness : lib.DependencyCompleteness;
        }

        // Act and assert: the contents. Without a decoration the library's statement is carried; with a part that the
        // library does not list it is not, whatever the order of the steps
        Assert.Equal(Completeness.Complete, Run(null, true));
        Assert.Equal(Completeness.Unknown, Run(addsContent, true));

        // The dependencies, from the package list (the nuspec detector), where the graph is not known: the statement of
        // the library is carried; a dependency that the decoration adds drops it; a decoration that states it keeps it
        Assert.Equal(Completeness.Complete, Run(null, false, "nuspec", "embedded-sbom"));
        Assert.Equal(Completeness.Unknown, Run(addsDependency, false, "nuspec", "embedded-sbom"));
        Assert.Equal(Completeness.Complete, Run(states, false, "nuspec", "embedded-sbom"));
    }

    /// <summary>
    ///     Proves that the merge is deterministic: two runs on fixtures of the same content give the same bytes in
    ///     both formats, and the license of the merged component is the same in both.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Merge_SameInputsSameBytes()
    {
        // Arrange and act: two independent fixtures with the same content
        var runs = Enumerable.Range(0, 2).Select(_ =>
        {
            using var fixture = new PackageFixture();
            var (package, assets, vendorFolder) = Consumer(fixture);
            Place(vendorFolder, VendorSbom(), SbomFormat.CycloneDx);
            Place(vendorFolder, "_manifest/spdx_2.2/manifest.spdx.json", FixtureFile("microsoft-vendor-lib-2.0.0.spdx.json"));
            var result = Generate(fixture, package, assets);
            return (Cdx: Bytes(result, SbomFormat.CycloneDx), Spdx: Bytes(result, SbomFormat.Spdx));
        }).ToList();

        // Assert
        Assert.Equal(runs[0].Cdx, runs[1].Cdx);
        Assert.Equal(runs[0].Spdx, runs[1].Spdx);
    }

    /// <summary>
    ///     Proves that the locations of the detector are the paths that SbomMark embeds, so that its own SBOMs are found.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Locations_SbomMarkPathsAreTheEmbeddedOnes()
    {
        Assert.Equal(DemaConsulting.SbomMark.Packaging.NupkgEmbedder.CycloneDxPath, EmbeddedSbomDetector.Locations[0].Path);
        Assert.Equal(DemaConsulting.SbomMark.Packaging.NupkgEmbedder.SpdxPath, EmbeddedSbomDetector.Locations[1].Path);
        Assert.Equal("_manifest/spdx_2.2/manifest.spdx.json", EmbeddedSbomDetector.Locations[2].Path);
    }

    /// <summary>
    ///     Proves decision D40: an SBOM that sits at another path below <c>_manifest/</c> is found by the globs
    ///     <c>_manifest/**/*.cdx.json</c> and <c>_manifest/**/*.spdx.json</c> when no standard location holds one, in
    ///     either format.
    /// </summary>
    /// <param name="relativePath">The path of the SBOM in the package.</param>
    /// <param name="format">The format of the document.</param>
    [Theory]
    [InlineData("_manifest/vendor/bom.cdx.json", SbomFormat.CycloneDx)]
    [InlineData("_manifest/a/b/c/other.spdx.json", SbomFormat.Spdx)]
    [InlineData("_manifest/UPPER.CDX.JSON", SbomFormat.CycloneDx)]
    public void EmbeddedSbomDetector_Discovery_OtherPathsBelowManifest_AreFound(string relativePath, SbomFormat format)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, relativePath, TestSupport.Save(VendorSbom(), format).Bytes);

        // Act
        var result = Generate(fixture, package, assets);

        // Assert
        Assert.Contains(ModelOf(result).Components.Values, c => c.Name == "Native.Zlib");
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030");
    }

    /// <summary>
    ///     Proves that the standard locations are preferred to the files that the globs find, whatever their path order,
    ///     and that a file of another path is not read when a standard one is usable.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Discovery_StandardLocationPreferredToOtherFiles()
    {
        // Arrange: a standard SPDX 2.3 and, in an earlier path, a CycloneDX document that is not even valid
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, VendorSbom(), SbomFormat.Spdx);
        Place(vendorFolder, "_manifest/aaa/first.cdx.json", Encoding.UTF8.GetBytes("not json"));

        // Act
        var result = Generate(fixture, package, assets);

        // Assert: the standard document was used and the other file was never read
        Assert.Equal(VendorSpdxSource, Find(ModelOf(result), "Native.Zlib").Properties["sbommark:sourceSbom"]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030");
    }

    /// <summary>
    ///     Proves that a package with more SBOM files than the discovery reads is searched only up to the limits, a usable
    ///     document in the first files is still merged, and the cut is reported.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Discovery_TooManyFiles_SearchCutOffAndReported()
    {
        // Arrange: a usable SBOM that sorts first, and 40 files that are no SBOMs
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, "_manifest/a/usable.cdx.json", TestSupport.Save(VendorSbom(), SbomFormat.CycloneDx).Bytes);
        for (var i = 0; i < 40; i++)
        {
            Place(vendorFolder, "_manifest/z/f" + i.ToString("D2", System.Globalization.CultureInfo.InvariantCulture) + ".cdx.json", Encoding.UTF8.GetBytes("not json"));
        }

        // Act
        var result = Generate(fixture, package, assets);

        // Assert
        Assert.Contains(ModelOf(result).Components.Values, c => c.Name == "Native.Zlib");
        Assert.Contains("cut off", result.Diagnostics.Single(d => d.Code == "SBM3029").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the other files follow in path order and that a file that is not usable is reported and the next one
    ///     is tried: an unusable standard document, an unusable file of an earlier path, then a usable one.
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Discovery_UnusableDocumentsAreReportedAndNextIsTried()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, "_manifest/spdx_2.3/manifest.spdx.json", Encoding.UTF8.GetBytes("{}"));
        Place(vendorFolder, "_manifest/aaa/first.cdx.json", Encoding.UTF8.GetBytes("not json"));
        Place(vendorFolder, "_manifest/bbb/second.spdx.json", TestSupport.Save(VendorSbom(), SbomFormat.Spdx).Bytes);

        // Act
        var result = Generate(fixture, package, assets);

        // Assert
        Assert.Contains(ModelOf(result).Components.Values, c => c.Name == "Native.Zlib");
        var warnings = result.Diagnostics.Where(d => d.Code == "SBM3029").ToList();
        var warning = Assert.Single(warnings);
        Assert.Contains("2 occurrence", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document whose format is not the one that its extension says is not used, and that an SPDX 2.2
    ///     document that was found by the globs is treated like the one of Microsoft.Sbom.Targets (its build tools are
    ///     left out by the root's dependencies that the nuspec does not declare).
    /// </summary>
    [Fact]
    public void EmbeddedSbomDetector_Discovery_ContentDecidesTheKind()
    {
        // Arrange: a CycloneDX document under an SPDX name, and the Microsoft manifest under a name of its own
        using var fixture = new PackageFixture();
        var (package, assets, vendorFolder) = Consumer(fixture);
        Place(vendorFolder, "_manifest/a/wrong.spdx.json", TestSupport.Save(VendorSbom(), SbomFormat.CycloneDx).Bytes);
        Place(vendorFolder, "_manifest/b/vendor.spdx.json", FixtureFile("microsoft-vendor-lib-2.0.0.spdx.json"));

        // Act
        var result = Generate(fixture, package, assets);
        var model = ModelOf(result);

        // Assert
        Assert.Single(result.Diagnostics, d => d.Code == "SBM3029");
        Assert.Contains(model.Components.Values, c => c.Name == "zlib");
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Microsoft.Sbom.Targets");
    }
}
