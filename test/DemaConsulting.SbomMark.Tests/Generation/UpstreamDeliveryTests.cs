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
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Generation.EmbeddedSbomScenarios;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     End-to-end tests of decision D69 on a fixture upstream SBOM in the style of a large UI toolkit: a flat CycloneDX
///     document whose root lists every component, with neutral names. A consumer restores the toolkit package, whose
///     nuspec declares four packages (one with no run-time asset) and whose SBOM adds four NuGet packages that only it
///     lists (with authors, no supplier), one component with the scope <c>excluded</c>, three npm packages without
///     authors, and two <c>binary:</c> entries that no edge reaches. The tests prove the classification, the inferred
///     suppliers, the counts of SBM3031 and SBM3050, and the upstream findings with their gate.
/// </summary>
public class UpstreamDeliveryTests
{
    /// <summary>The package URL of the toolkit package.</summary>
    private const string ToolkitPurl = "pkg:nuget/Acme.Toolkit@1.2.0";

    /// <summary>The path of the SBOM in the package, found by the search of the <c>_manifest/</c> folder.</summary>
    private const string SbomPath = "_manifest/cyclonedx/bom.cdx.json";

    /// <summary>
    ///     Creates the consumer: it restores the toolkit and the native package that both the restore graph and the
    ///     nuspec of the toolkit know, and optionally a package with no authors of its own (a first-party gap).
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="firstPartyGap">True to add a direct dependency that has no authors and is in no SBOM.</param>
    /// <returns>The consumer package and its assets file.</returns>
    private static (string Package, string Assets) Consumer(PackageFixture fixture, bool firstPartyGap = false)
    {
        fixture.AddCachedPackage(
            "Acme.Toolkit",
            "1.2.0",
            "<authors>Acme Inc</authors>",
            new Dictionary<string, byte[]>
            {
                ["acme.toolkit.nuspec"] = FixtureFile("flat-upstream-1.2.0.nuspec"),
                [SbomPath] = FixtureFile("flat-upstream-1.2.0.cdx.json"),
                ["lib/net10.0/Acme.Toolkit.dll"] = PackageFixture.Binary("toolkit"),
            });
        fixture.AddCachedPackage("Acme.Native", "1.2.0", "<authors>Native Authors</authors>", new Dictionary<string, byte[]> { ["lib/net10.0/Acme.Native.dll"] = PackageFixture.Binary("native") });
        var assets = fixture.Assets("Consumer.App")
            .Package("Acme.Toolkit", "1.2.0", ["lib/net10.0/Acme.Toolkit.dll"], new Dictionary<string, string> { ["Acme.Native"] = "1.2.0" }, direct: true)
            .Package("Acme.Native", "1.2.0", ["lib/net10.0/Acme.Native.dll"]);
        var dependencies = new Dictionary<string, string> { ["Acme.Toolkit"] = "1.2.0" };
        if (firstPartyGap)
        {
            fixture.AddCachedPackage("Acme.Bare", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["lib/net10.0/Acme.Bare.dll"] = PackageFixture.Binary("bare") });
            assets = assets.Package("Acme.Bare", "1.0.0", ["lib/net10.0/Acme.Bare.dll"], direct: true);
            dependencies["Acme.Bare"] = "1.0.0";
        }

        var package = fixture.WriteNupkg(
            "consumer.app.1.0.0.nupkg",
            PackageFixture.Nuspec("Consumer.App", "1.0.0", "<authors>Consumer Inc</authors><license type=\"expression\">MIT</license>", dependencies),
            new Dictionary<string, byte[]> { ["lib/net10.0/Consumer.App.dll"] = PackageFixture.Binary("consumer") },
            "Consumer.App.nuspec");
        return (package, assets.Write());
    }

    /// <summary>
    ///     Generates the consumer SBOM with the NTIA profile and an upstream setting.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="upstream">The upstream conformance setting.</param>
    /// <param name="firstPartyGap">True to add the first-party gap.</param>
    /// <param name="decoration">A decoration, or null.</param>
    /// <param name="inputSboms">The input SBOMs, which the detector <c>input-sbom</c> merges after the embedded SBOMs.</param>
    /// <returns>The result.</returns>
    private static SbomGenerationResult Generate(
        PackageFixture fixture,
        SbomUpstreamConformance upstream = SbomUpstreamConformance.Warn,
        bool firstPartyGap = false,
        SbomDecoration? decoration = null,
        IReadOnlyList<SbomInputSbom>? inputSboms = null)
    {
        var (package, assets) = Consumer(fixture, firstPartyGap);
        return SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConformanceProfiles = ["ntia-2021"],
            UpstreamConformance = upstream,
            Decoration = decoration,
            InputSboms = inputSboms ?? [],
        });
    }

    /// <summary>
    ///     Gets the conformance findings of a result (the SBM7xxx diagnostics), without the information about skipped
    ///     components.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The findings.</returns>
    private static List<SbomDiagnostic> Findings(SbomGenerationResult result) =>
        [.. result.Diagnostics.Where(d => d.Code.StartsWith("SBM7", StringComparison.Ordinal) && d.Code != "SBM7307")];

    /// <summary>
    ///     Proves the classification and the suppliers on the whole fixture: what the nuspec declares or the restore
    ///     graph knows has no label, what only the SBOM lists is kept and labeled, the component with the scope
    ///     <c>excluded</c>, the package without run-time assets and the unreached entries are left out, the authors give
    ///     inferred suppliers that say so in both formats, and nothing is invented for the npm packages.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_FlatUpstreamSbom_ClassifiesLabelsAndInfersSuppliers()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var result = Generate(fixture);
        var model = ModelOf(result);

        // Assert: the components that the consumer ships, and none that was left out
        Assert.Equal(
            [
                "Acme.Interop", "Acme.Native", "Acme.Runtime", "Acme.Services", "Acme.Toolkit", "Build.Tools.Cecil", "Compiler.Core",
                "Consumer.App", "Legacy.Collections", "Legacy.Text", "js-tokens", "loose-envify", "mobx",
            ],
            model.Components.Values.Select(c => c.Name).Order(StringComparer.Ordinal));

        // The nuspec declares three of them and the restore graph knows the fourth: no label
        foreach (var name in new[] { "Acme.Services", "Acme.Runtime", "Acme.Interop", "Acme.Native", "Acme.Toolkit" })
        {
            Assert.False(Find(model, name).Properties.ContainsKey("sbommark:delivery"), name);
        }

        // The seven that only the SBOM lists are kept with the label
        var asserted = model.Components.Values.Where(c => c.Properties.TryGetValue("sbommark:delivery", out var value) && value == "upstream-asserted")
            .Select(c => c.Name).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["Build.Tools.Cecil", "Compiler.Core", "Legacy.Collections", "Legacy.Text", "js-tokens", "loose-envify", "mobx"], asserted);

        // Suppliers: inferred from the authors (a comma list is normalized), never from an email address, never invented
        Assert.Equal("Acme Services Team", Find(model, "Acme.Services").Supplier?.Name);
        Assert.Equal(ValueSource.Inferred, Find(model, "Acme.Services").Supplier?.Source);
        Assert.Equal("Ada Lovelace, Bob Smith", Find(model, "Legacy.Text").Supplier?.Name);
        Assert.Equal("Cecil Authors", Find(model, "Build.Tools.Cecil").Supplier?.Name);
        Assert.Equal("Compiler Team", Find(model, "Compiler.Core").Supplier?.Name);
        Assert.Null(Find(model, "Legacy.Collections").Supplier);
        Assert.All(new[] { "mobx", "loose-envify", "js-tokens" }, name => Assert.Null(Find(model, name).Supplier));

        // The restore graph's own data wins: the supplier of the nuspec, not the authors of the upstream SBOM
        Assert.Equal("Native Authors", Find(model, "Acme.Native").Supplier?.Name);

        // Both formats write the label and the source of the supplier
        var cdx = Encoding.UTF8.GetString(TestSupport.Save(result.Document, SbomFormat.CycloneDx).Bytes);
        Assert.Contains("\"sbommark:delivery\"", cdx, StringComparison.Ordinal);
        Assert.Contains("\"sbommark:supplierSource\"", cdx, StringComparison.Ordinal);
        var spdx = Encoding.UTF8.GetString(TestSupport.Save(result.Document, SbomFormat.Spdx).Bytes);
        Assert.Contains("sbommark:delivery=upstream-asserted", spdx, StringComparison.Ordinal);
        Assert.Contains("sbommark:supplierSource=inferred", spdx, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the report of what was left out and what was kept: SBM3031 counts the build-only components (the scope
    ///     <c>excluded</c> and the package without run-time assets) apart from the entries that no edge reaches, and
    ///     SBM3050 counts the components that only the SBOM lists.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_FlatUpstreamSbom_Sbm3031AndSbm3050CountsMatch()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var result = Generate(fixture);

        // Assert
        var leftOut = result.Diagnostics.Where(d => d.Code == "SBM3031").Select(d => d.Message).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(2, leftOut.Count);
        Assert.Contains("build-only (2 occurrence(s)), for example Acme.Toolkit", leftOut[0], StringComparison.Ordinal);
        Assert.Contains("not reached from the root of the SBOM (2 occurrence(s)), for example Acme.Toolkit", leftOut[1], StringComparison.Ordinal);
        var kept = Assert.Single(result.Diagnostics, d => d.Code == "SBM3050");
        Assert.Equal(SbomSeverity.Info, kept.Severity);
        Assert.Contains("7 occurrence(s), for example Acme.Toolkit", kept.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that SBM3050 is counted on the final model: a component that the embedded SBOM asserts and that the input
    ///     SBOM, which runs later, also produces has evidence of its own, loses its label and is not counted, while the
    ///     components that stay upstream-only still are.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_ComponentAlsoFromLaterDetector_Sbm3050DoesNotCountIt()
    {
        // Arrange: an input SBOM whose root contains mobx, one of the seven components that only the toolkit SBOM lists
        using var fixture = new PackageFixture();
        var input = InputSbomScenarios.Write(
            fixture,
            InputSbomScenarios.Document(
                [
                    InputSbomScenarios.Package("VendorSdk", "SPDXRef-Root", "1.0.0", "MIT", "pkg:generic/vendor-sdk@1.0.0"),
                    InputSbomScenarios.Package("mobx", "SPDXRef-Mobx", "6.0.0", "MIT", "pkg:npm/mobx@6.0.0"),
                ],
                [InputSbomScenarios.Relationship("SPDXRef-Root", "CONTAINS", "SPDXRef-Mobx")]));

        // Act
        var result = Generate(fixture, inputSboms: [new SbomInputSbom { Path = input }]);
        var model = ModelOf(result);

        // Assert: both detectors produced mobx, so it has no label; the others that only the SBOM lists keep theirs
        var mobx = Find(model, "mobx");
        Assert.Contains("input-sbom", mobx.Properties["sbommark:detector"], StringComparison.Ordinal);
        Assert.Contains("embedded-sbom", mobx.Properties["sbommark:detector"], StringComparison.Ordinal);
        Assert.False(mobx.Properties.ContainsKey("sbommark:delivery"));
        var asserted = model.Components.Values.Where(c => c.Properties.ContainsKey("sbommark:delivery")).Select(c => c.Name).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["Build.Tools.Cecil", "Compiler.Core", "Legacy.Collections", "Legacy.Text", "js-tokens", "loose-envify"], asserted);

        // The count is the one of the final model, reported once
        var kept = Assert.Single(result.Diagnostics, d => d.Code == "SBM3050");
        Assert.Contains("6 occurrence(s), for example Acme.Toolkit", kept.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the default gate: the NTIA profile on the consumer reports the gaps that only the upstream SBOM causes
    ///     as SBM7308 warnings, one for each failed rule, with the rule and the source SBOM in the message; the rule
    ///     codes of those components are not reported, and nothing else warns or fails.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_NtiaOnConsumerOfFlatSbom_DefaultWarnReportsUpstreamAsWarningsOnly()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var findings = Findings(Generate(fixture));

        // Assert: the supplier gap of four components and the known unknowns of the components that the SBOM brought
        Assert.All(findings, finding => Assert.Equal("SBM7308", finding.Code));
        Assert.All(findings, finding => Assert.Equal(SbomSeverity.Warning, finding.Severity));
        var supplier = Assert.Single(findings, f => f.Message.Contains("SBM7001", StringComparison.Ordinal));
        Assert.Contains("4 affected (", supplier.Message, StringComparison.Ordinal);
        Assert.Contains("mobx", supplier.Message, StringComparison.Ordinal);
        Assert.Contains("Legacy.Collections", supplier.Message, StringComparison.Ordinal);
        Assert.Contains("upstream: " + ToolkitPurl + " " + SbomPath, supplier.Message, StringComparison.Ordinal);
        Assert.Equal("NTIA 2021, Data Fields: Supplier Name", supplier.Clause);
        var unknown = Assert.Single(findings, f => f.Message.Contains("SBM7008", StringComparison.Ordinal));
        Assert.Contains("upstream: " + ToolkitPurl + " " + SbomPath, unknown.Message, StringComparison.Ordinal);
        Assert.Equal(2, findings.Count);
    }

    /// <summary>
    ///     Proves that the setting <c>Error</c> turns the same findings into SBM7309 errors, which the caller and the
    ///     tool treat as failures.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_UpstreamErrorMode_ReturnsSbm7309Errors()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var findings = Findings(Generate(fixture, SbomUpstreamConformance.Error));

        // Assert
        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal("SBM7309", finding.Code));
        Assert.All(findings, finding => Assert.Equal(SbomSeverity.Error, finding.Severity));
    }

    /// <summary>
    ///     Proves that the setting <c>Ignore</c> reports no upstream finding and one SBM7310 information that gives the
    ///     number of findings and the rules, so nothing is dropped without a trace.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_UpstreamIgnoreMode_ReturnsNoUpstreamFindings()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var findings = Findings(Generate(fixture, SbomUpstreamConformance.Ignore));

        // Assert
        var information = Assert.Single(findings);
        Assert.Equal("SBM7310", information.Code);
        Assert.Equal(SbomSeverity.Info, information.Severity);
        Assert.Contains("SBM7001, SBM7008", information.Message, StringComparison.Ordinal);
        Assert.Contains("were not reported", information.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a gap in the data of the build itself keeps its rule code and the strict gate in every mode,
    ///     next to the upstream findings.
    /// </summary>
    [Theory]
    [InlineData(SbomUpstreamConformance.Warn)]
    [InlineData(SbomUpstreamConformance.Error)]
    [InlineData(SbomUpstreamConformance.Ignore)]
    public void SbomGenerator_Generate_FirstPartyGapNextToUpstream_StillFailsWithOriginalCode(SbomUpstreamConformance upstream)
    {
        // Arrange: Acme.Bare comes from the restore graph and has no authors
        using var fixture = new PackageFixture();

        // Act
        var findings = Findings(Generate(fixture, upstream, firstPartyGap: true));

        // Assert: the first-party finding names only that package and keeps its code and severity
        var first = Assert.Single(findings, f => f.Code == "SBM7001");
        Assert.Equal(SbomSeverity.Warning, first.Severity);
        Assert.Contains("1 affected (Acme.Bare)", first.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("mobx", first.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a decoration that states the supplier of an upstream component resolves its finding: the component
    ///     has a supplier in the final model and is not counted.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_SupplierDecorationOnUpstreamComponent_ResolvesTheFinding()
    {
        // Arrange
        var decoration = SbomDecoration.Parse(
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: mobx }\n    supplier: { organization: Mobx Maintainers }\n",
            "mobx.yaml",
            null);
        using var fixture = new PackageFixture();

        // Act
        var result = Generate(fixture, decoration: decoration);

        // Assert: three components are left without a supplier
        var supplier = Assert.Single(Findings(result), f => f.Message.Contains("SBM7001", StringComparison.Ordinal));
        Assert.Contains("3 affected (", supplier.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("mobx", supplier.Message, StringComparison.Ordinal);
        Assert.Equal("Mobx Maintainers", Find(ModelOf(result), "mobx").Supplier?.Name);
    }

    /// <summary>
    ///     Proves that a document that was saved and loaded again is classified the same way: the properties of the
    ///     document are all that the check needs, and the three modes give the three kinds of finding.
    /// </summary>
    [Fact]
    public void SbomDocument_Check_UpstreamConformanceModes_ClassifyFromLoadedDocumentProperties()
    {
        // Arrange: save the generated CycloneDX document and load it again
        using var fixture = new PackageFixture();
        var document = Generate(fixture, firstPartyGap: true).Document;
        var path = Path.Join(fixture.Root, "consumer.cdx.json");
        File.WriteAllBytes(path, TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);
        var loaded = SbomDocument.Load(path);
        static SbomCheckOptions Options(SbomUpstreamConformance mode) => new() { Profiles = ["ntia-2021"], UpstreamConformance = mode };

        // Act
        var warn = loaded.Check(Options(SbomUpstreamConformance.Warn)).Where(d => d.Code is "SBM7001" or "SBM7308" or "SBM7309" or "SBM7310").ToList();
        var error = loaded.Check(Options(SbomUpstreamConformance.Error)).Where(d => d.Code is "SBM7001" or "SBM7308" or "SBM7309" or "SBM7310").ToList();
        var ignore = loaded.Check(Options(SbomUpstreamConformance.Ignore)).Where(d => d.Code is "SBM7001" or "SBM7308" or "SBM7309" or "SBM7310").ToList();
        var defaults = loaded.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] }).Where(d => d.Code is "SBM7308").ToList();

        // Assert: the first-party gap is the same in all three, and the upstream findings follow the mode
        Assert.All(new[] { warn, error, ignore }, findings => Assert.Contains("1 affected (Acme.Bare)", Assert.Single(findings, f => f.Code == "SBM7001").Message, StringComparison.Ordinal));
        Assert.Equal(2, warn.Count(d => d.Code == "SBM7308"));
        Assert.Equal(2, error.Count(d => d.Code == "SBM7309"));
        Assert.Equal(["SBM7001", "SBM7310"], ignore.Select(d => d.Code).Order(StringComparer.Ordinal));
        Assert.Equal(2, defaults.Count);
    }
}
