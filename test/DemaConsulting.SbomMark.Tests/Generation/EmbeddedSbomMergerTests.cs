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
///     Unit tests of the <c>EmbeddedSbomMerger</c> class (decision D32): the rules of the merge on hand-built models, so
///     that each rule is proved alone: build-only components, licenses, precedence, identity, provenance and the
///     guards.
/// </summary>
public class EmbeddedSbomMergerTests
{
    /// <summary>
    ///     The package URL of the dependency that carries the SBOM.
    /// </summary>
    private const string DependencyPurl = "pkg:nuget/Dep.Pkg@1.0.0";

    /// <summary>
    ///     The model of the run with a subject and the dependency, a referenced SBOM with the root, and the results of
    ///     the merge.
    /// </summary>
    private sealed class Fixture
    {
        /// <summary>Gets the model of the run.</summary>
        public SbomModel Model { get; } = new();

        /// <summary>Gets the dependency, which the referenced root stands for.</summary>
        public Component Dependency { get; }

        /// <summary>Gets the referenced SBOM.</summary>
        public SbomModel Referenced { get; } = new();

        /// <summary>Gets the diagnostics.</summary>
        public DiagnosticList Diagnostics { get; } = new();

        /// <summary>Gets the edges that were added, as <c>from -> kind scope -> to</c> text.</summary>
        public List<string> Edges { get; } = [];

        /// <summary>
        ///     Initializes a new instance of the <see cref="Fixture"/> class.
        /// </summary>
        public Fixture()
        {
            var subject = AddTo(Model, "pkg:nuget/Subject@1.0.0", "Subject");
            Model.DescribedKeys.Add(subject.Key);
            Dependency = AddTo(Model, DependencyPurl, "Dep.Pkg");
            Referenced.Components["root"] = new Component { Key = "root", Name = "Dep.Pkg", Version = "1.0.0", Purl = DependencyPurl };
            Referenced.DescribedKeys.Add("root");
        }

        /// <summary>
        ///     Adds a component to the referenced SBOM under a document-scoped key.
        /// </summary>
        /// <param name="key">The key in the referenced SBOM.</param>
        /// <param name="purl">The package URL, or null.</param>
        /// <param name="name">The name.</param>
        /// <param name="version">The version.</param>
        /// <returns>The component.</returns>
        public Component Add(string key, string? purl, string name, string? version = "1.0.0")
        {
            var component = new Component { Key = key, Name = name, Version = version, Purl = purl };
            Referenced.Components[key] = component;
            return component;
        }

        /// <summary>
        ///     Adds an edge to the referenced SBOM.
        /// </summary>
        /// <param name="from">The source key.</param>
        /// <param name="to">The target key.</param>
        /// <param name="scope">The scope of a depends-on edge.</param>
        public void DependsOn(string from, string to, DependencyScope scope = DependencyScope.Runtime) =>
            Referenced.Relationships.Add(new Relationship(from, RelationshipKind.DependsOn, scope, to));

        /// <summary>Gets or sets whether the root of the SBOM names the package exactly (what the detector checks).</summary>
        public bool RootIsPackage { get; set; } = true;

        /// <summary>Gets the ids of the dependencies of the nuspec whose assets do not flow to a consumer as run-time assets.</summary>
        public List<string> BuildOnlyIds { get; } = [];

        /// <summary>Gets the outcome of the last merge: what it left out and what it labeled.</summary>
        public MergeOutcome Outcome { get; private set; }

        /// <summary>Gets or sets the settings of the merge; those of an embedded SBOM by default.</summary>
        public MergeSettings Settings { get; set; } = MergeSettings.Embedded;

        /// <summary>
        ///     Merges the referenced SBOM.
        /// </summary>
        /// <param name="kind">The kind of the SBOM.</param>
        /// <param name="declared">The package ids that the nuspec declares, or null.</param>
        /// <returns>The number of components that were left out, build-only and unreached.</returns>
        public int Merge(EmbeddedSbomKind kind = EmbeddedSbomKind.SbomMarkCycloneDx, params string[]? declared)
        {
            var excluded = MergeOnly(kind, declared);
            EmbeddedSbomMerger.ApplyCarried(Model);
            return excluded;
        }

        /// <summary>
        ///     Merges the referenced SBOM and leaves the completeness statements undecided, as they are until the graph is
        ///     final (the test then adds its own edges and calls <see cref="EmbeddedSbomMerger.ApplyCarried"/>).
        /// </summary>
        /// <param name="kind">The kind of the SBOM.</param>
        /// <param name="declared">The package ids that the nuspec declares, or null.</param>
        /// <returns>The number of components that were left out, build-only and unreached.</returns>
        public int MergeOnly(EmbeddedSbomKind kind = EmbeddedSbomKind.SbomMarkCycloneDx, params string[]? declared)
        {
            var evidence = declared == null || declared.Length == 0
                ? null
                : new DependencyEvidence(
                    new HashSet<string>(declared, StringComparer.OrdinalIgnoreCase),
                    new HashSet<string>(BuildOnlyIds, StringComparer.OrdinalIgnoreCase));
            Outcome = EmbeddedSbomMerger.Merge(
                new MergeTarget(Model, Diagnostics, (from, kindOf, scope, to) => Edges.Add(from + " -> " + kindOf + " " + scope + " -> " + to)),
                Dependency,
                new EmbeddedSbom(Referenced, kind, "_manifest/x.json", "root", "cyclonedx-1.6", "urn:uuid:11111111-2222-3333-4444-555555555555", RootIsPackage),
                evidence,
                "pkg:nuget/Dep.Pkg@1.0.0",
                Settings);
            return Outcome.BuildOnly + Outcome.Unreached;
        }

        /// <summary>
        ///     Gets a component of the run by package URL.
        /// </summary>
        /// <param name="purl">The package URL.</param>
        /// <returns>The component.</returns>
        public Component Get(string purl) => Model.Components[PackageUrl.Parse(purl).Key];

        /// <summary>
        ///     Adds a component to a model.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <param name="purl">The package URL.</param>
        /// <param name="name">The name.</param>
        /// <returns>The component.</returns>
        public static Component AddTo(SbomModel model, string purl, string name)
        {
            var parsed = PackageUrl.Parse(purl);
            var component = new Component { Key = parsed.Key, Name = name, Version = parsed.Version, Purl = parsed.ToString() };
            model.Components[component.Key] = component;
            return component;
        }
    }

    /// <summary>
    ///     Proves that a runtime component that only the SBOM describes is added with the data of the SBOM, beneath the
    ///     dependency, with the completeness claim of the SBOM and the provenance.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_RuntimeComponent_AddedBeneathDependencyWithTheDataOfTheSbom()
    {
        // Arrange
        var fixture = new Fixture();
        var source = fixture.Add("SPDXRef-Package-1", "pkg:nuget/New.Pkg@2.0.0", "New.Pkg", "2.0.0");
        source.Supplier = new Party { Name = "New Supplier", Source = ValueSource.Inferred };
        source.DeclaredLicense = LicenseValue.Parse("MIT");
        source.Description = "A new package";
        source.Hashes.Add(HashAlgorithmId.Sha512, new string('b', 128));
        source.DependencyCompleteness = Completeness.Complete;
        source.Classification.Archive = true;
        fixture.DependsOn("root", "SPDXRef-Package-1");

        // Act
        var excluded = fixture.Merge();

        // Assert: the document key is not used; the identity is the canonical package URL
        Assert.Equal(0, excluded);
        var merged = fixture.Get("pkg:nuget/New.Pkg@2.0.0");
        Assert.Equal("pkg:nuget/new.pkg@2.0.0", merged.Key);
        Assert.Equal("New Supplier", merged.Supplier?.Name);
        Assert.Equal(ValueSource.Inferred, merged.Supplier?.Source);
        Assert.Equal("MIT", merged.DeclaredLicense.ToString());
        Assert.Equal("A new package", merged.Description);
        Assert.Equal(new string('b', 128), merged.Hashes[HashAlgorithmId.Sha512]);
        Assert.Equal(Completeness.Complete, merged.DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, merged.ContentCompleteness);
        Assert.True(merged.Classification.Archive);
        Assert.Equal(["pkg:nuget/dep.pkg@1.0.0 -> DependsOn Runtime -> pkg:nuget/new.pkg@2.0.0"], fixture.Edges);
        Assert.Empty(fixture.Diagnostics.ToList());
    }

    /// <summary>
    ///     Proves rule (a): the concluded license of the SBOM is never copied, whether the component is new or exists,
    ///     and the concluded license of an existing component is not touched.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ConcludedLicense_NeverCopied()
    {
        // Arrange: a new component and a known one, both concluded in the SBOM
        var fixture = new Fixture();
        var known = Fixture.AddTo(fixture.Model, "pkg:nuget/Known.Pkg@1.0.0", "Known.Pkg");
        known.ConcludedLicense = LicenseValue.Parse("Apache-2.0");
        known.ConcludedProvenance = LicenseProvenance.DeclaredCopy;
        foreach (var (key, purl, name) in new[] { ("a", "pkg:nuget/New.Pkg@1.0.0", "New.Pkg"), ("b", "pkg:nuget/Known.Pkg@1.0.0", "Known.Pkg") })
        {
            var source = fixture.Add(key, purl, name);
            source.DeclaredLicense = LicenseValue.Parse("MIT");
            source.ConcludedLicense = LicenseValue.Parse("MIT");
            source.ConcludedProvenance = LicenseProvenance.FirstParty;
            fixture.DependsOn("root", key);
        }

        // Act
        fixture.Merge();

        // Assert: the declared license is copied, the concluded one is not
        var created = fixture.Get("pkg:nuget/New.Pkg@1.0.0");
        Assert.Equal("MIT", created.DeclaredLicense.ToString());
        Assert.False(created.ConcludedLicense.IsExpression);
        Assert.Null(created.ConcludedProvenance);
        Assert.Equal("Apache-2.0", known.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.DeclaredCopy, known.ConcludedProvenance);
    }

    /// <summary>
    ///     Proves the one exception to rule (a) (decision D68): with the settings of a package of the same release the
    ///     dependency takes the concluded license and the provenance of the root of its SBOM, with its license text and the
    ///     marker of the source, only when it has no concluded license yet and the text of every reference is held; a
    ///     component that is not the root never gets a concluded license, and the standard settings copy nothing.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_PublishedSettings_RootConclusionCarried()
    {
        // Arrange: the root concludes an expression with a LicenseRef whose text the SBOM holds, and a child is concluded too
        static Fixture Build(MergeSettings settings, string conclusion)
        {
            var fixture = new Fixture { Settings = settings };
            var root = fixture.Referenced.Components["root"];
            root.ConcludedLicense = LicenseValue.Parse(conclusion);
            root.ConcludedProvenance = LicenseProvenance.Decoration;
            fixture.Referenced.ExtractedLicenses["LicenseRef-Terms"] = new ExtractedLicense { Id = "LicenseRef-Terms", Text = "The terms." };
            var child = fixture.Add("a", "pkg:nuget/Child.Pkg@1.0.0", "Child.Pkg");
            child.ConcludedLicense = LicenseValue.Parse("MIT");
            fixture.DependsOn("root", "a");
            return fixture;
        }

        var carried = Build(MergeSettings.EmbeddedPublished, "MIT AND LicenseRef-Terms");
        var standard = Build(MergeSettings.Embedded, "MIT AND LicenseRef-Terms");
        var noText = Build(MergeSettings.EmbeddedPublished, "MIT AND LicenseRef-Missing");
        var concluded = Build(MergeSettings.EmbeddedPublished, "MIT AND LicenseRef-Terms");
        concluded.Dependency.ConcludedLicense = LicenseValue.Parse("Apache-2.0");
        concluded.Dependency.ConcludedProvenance = LicenseProvenance.DeclaredCopy;

        // Act
        carried.Merge();
        standard.Merge();
        noText.Merge();
        concluded.Merge();

        // Assert: carried with the provenance of the root, the text and the marker; the child is never concluded
        Assert.Equal("MIT AND LicenseRef-Terms", carried.Dependency.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, carried.Dependency.ConcludedProvenance);
        Assert.Equal("embedded-sbom", carried.Dependency.Properties[GenerationProperties.ConcludedSource]);
        Assert.Equal("The terms.", carried.Model.ExtractedLicenses["LicenseRef-Terms"].Text);
        Assert.False(carried.Get("pkg:nuget/Child.Pkg@1.0.0").ConcludedLicense.IsExpression);

        // Assert: the standard settings copy nothing, an unknown text carries nothing silently, and a conclusion that the
        // model has is kept
        Assert.False(standard.Dependency.ConcludedLicense.IsExpression);
        Assert.False(standard.Dependency.Properties.ContainsKey(GenerationProperties.ConcludedSource));
        Assert.False(noText.Dependency.ConcludedLicense.IsExpression);
        Assert.False(noText.Dependency.Properties.ContainsKey(GenerationProperties.ConcludedSource));
        Assert.Empty(noText.Diagnostics.ToList());
        Assert.Equal("Apache-2.0", concluded.Dependency.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.DeclaredCopy, concluded.Dependency.ConcludedProvenance);
        Assert.False(concluded.Dependency.Properties.ContainsKey(GenerationProperties.ConcludedSource));
    }

    /// <summary>
    ///     Proves rule (b) for the marks of the formats: components that the root reaches only through build or
    ///     development edges are left out and counted, and a component that a runtime edge also reaches stays.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_BuildAndDevelopmentEdges_LeaveComponentsOutAndCountThem()
    {
        // Arrange: runtime A; build tool B with its own runtime child D; development tool C; E reached both ways
        var fixture = new Fixture();
        foreach (var (key, name) in new[] { ("a", "A"), ("b", "B"), ("c", "C"), ("d", "D"), ("e", "E") })
        {
            fixture.Add(key, "pkg:nuget/" + name + "@1.0.0", name);
        }

        fixture.DependsOn("root", "a");
        fixture.DependsOn("root", "b", DependencyScope.Build);
        fixture.DependsOn("root", "c", DependencyScope.Development);
        fixture.DependsOn("b", "d");
        fixture.DependsOn("root", "e", DependencyScope.Build);
        fixture.DependsOn("a", "e");

        // Act
        var excluded = fixture.Merge();

        // Assert: B, C and D are left out; the edge from B and the build edges are not added either
        Assert.Equal(3, excluded);
        Assert.Equal(["A", "Dep.Pkg", "E", "Subject"], fixture.Model.Components.Values.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
        Assert.Equal(
            ["pkg:nuget/a@1.0.0 -> DependsOn Runtime -> pkg:nuget/e@1.0.0", "pkg:nuget/dep.pkg@1.0.0 -> DependsOn Runtime -> pkg:nuget/a@1.0.0"],
            fixture.Edges.OrderBy(e => e, StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves rule (b) for the SPDX 2.2 of Microsoft.Sbom.Targets, which marks nothing: a NuGet package that the root
    ///     depends on and the nuspec does not declare is build-only together with what only it reaches, a component
    ///     that is not a NuGet package stays, the package that the SBOM lists as its own dependency is not counted, and
    ///     an SBOM of the same shape from SbomMark keeps the package.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_MicrosoftKind_UndeclaredNuGetPackagesAreBuildOnly()
    {
        // Arrange: declared D with child T, undeclared U with child V (V also reached from D's child), a generic G, and
        // the package itself
        var fixture = new Fixture();
        fixture.Add("d", "pkg:nuget/Declared@1.0.0", "Declared");
        fixture.Add("t", "pkg:nuget/Transitive@1.0.0", "Transitive");
        fixture.Add("u", "pkg:nuget/Undeclared@1.0.0", "Undeclared");
        fixture.Add("v", "pkg:nuget/OnlyViaUndeclared@1.0.0", "OnlyViaUndeclared");
        fixture.Add("g", "pkg:generic/zlib@1.3.1", "zlib", "1.3.1");
        fixture.Add("self", "pkg:nuget/dep.pkg@1.0.0", "Dep.Pkg");
        fixture.DependsOn("root", "d");
        fixture.DependsOn("root", "u");
        fixture.DependsOn("root", "g");
        fixture.DependsOn("root", "self");
        fixture.DependsOn("d", "t");
        fixture.DependsOn("u", "v");

        // Act: the Microsoft kind with the nuspec of the dependency, then the SbomMark kind in a second run
        var excluded = fixture.Merge(EmbeddedSbomKind.MicrosoftSpdx, "Declared");
        var sbomMark = new Fixture();
        foreach (var component in fixture.Referenced.Components)
        {
            sbomMark.Referenced.Components[component.Key] = component.Value;
        }

        sbomMark.Referenced.Relationships.AddRange(fixture.Referenced.Relationships);
        var keptByDefault = sbomMark.Merge(EmbeddedSbomKind.SbomMarkCycloneDx, "Declared");

        // Assert: Undeclared and OnlyViaUndeclared are left out; the package listed as itself is neither merged nor counted
        Assert.Equal(2, excluded);
        Assert.Equal(["Declared", "Dep.Pkg", "Subject", "Transitive", "zlib"], fixture.Model.Components.Values.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
        Assert.Equal(0, keptByDefault);
        Assert.Contains(sbomMark.Model.Components.Values, c => c.Name == "Undeclared");
    }

    /// <summary>
    ///     Proves that without a nuspec nothing is marked build-only by the Microsoft rule.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_MicrosoftKind_WithoutNuspec_KeepsEverythingRuntime()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("u", "pkg:nuget/Undeclared@1.0.0", "Undeclared");
        fixture.DependsOn("root", "u");

        // Act
        var excluded = fixture.Merge(EmbeddedSbomKind.MicrosoftSpdx);

        // Assert
        Assert.Equal(0, excluded);
        Assert.Contains(fixture.Model.Components.Values, c => c.Name == "Undeclared");
    }

    /// <summary>
    ///     Proves rule (c): the data that the model has wins, gaps are filled, a different concrete value is information
    ///     SBM3027 and the property sbommark:conflict, and the completeness and the concluded license are untouched.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_KnownComponent_KeepsDataFillsGapsAndRecordsConflicts()
    {
        // Arrange: Known has a license, a supplier and a hash; the SBOM has others, plus a description
        var fixture = new Fixture();
        var known = Fixture.AddTo(fixture.Model, "pkg:nuget/Known.Pkg@1.0.0", "Known.Pkg");
        known.DeclaredLicense = LicenseValue.Parse("Apache-2.0");
        known.Supplier = new Party { Name = "Kept Supplier", Source = ValueSource.Caller };
        known.Hashes.Add(HashAlgorithmId.Sha512, new string('a', 128));
        known.DependencyCompleteness = Completeness.Complete;
        var source = fixture.Add("k", "pkg:nuget/Known.Pkg@1.0.0", "Known.Pkg");
        source.DeclaredLicense = LicenseValue.Parse("MIT");
        source.Supplier = new Party { Name = "Other Supplier" };
        source.Description = "Described by the SBOM";
        source.Hashes.Add(HashAlgorithmId.Sha512, new string('c', 128));
        source.Hashes.Add(HashAlgorithmId.Sha256, new string('d', 64));
        source.DependencyCompleteness = Completeness.Unknown;
        fixture.DependsOn("root", "k");

        // Act
        fixture.Merge();

        // Assert: the model wins, the gaps are filled and every different value is reported
        Assert.Equal("Apache-2.0", known.DeclaredLicense.ToString());
        Assert.Equal("Kept Supplier", known.Supplier.Name);
        Assert.Equal(new string('a', 128), known.Hashes[HashAlgorithmId.Sha512]);
        Assert.Equal(new string('d', 64), known.Hashes[HashAlgorithmId.Sha256]);
        Assert.Equal("Described by the SBOM", known.Description);
        Assert.Equal(Completeness.Complete, known.DependencyCompleteness);
        Assert.Equal("declaredLicense=MIT; hash sha512=" + new string('c', 128), known.Properties["sbommark:conflict"]);
        var info = Assert.Single(fixture.Diagnostics.ToList());
        Assert.Equal("SBM3027", info.Code);
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("2 occurrence(s)", info.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves decision D40: a different supplier is no conflict fact (it is neither reported nor recorded), and a
    ///     missing supplier is still filled from the SBOM.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_DifferentSupplier_IsNoConflictAndGapIsFilled()
    {
        // Arrange: one known component with a supplier, one without
        var fixture = new Fixture();
        var withSupplier = Fixture.AddTo(fixture.Model, "pkg:nuget/Has.Supplier@1.0.0", "Has.Supplier");
        withSupplier.Supplier = new Party { Name = "Kept Supplier", Source = ValueSource.Caller };
        var without = Fixture.AddTo(fixture.Model, "pkg:nuget/No.Supplier@1.0.0", "No.Supplier");
        fixture.Add("a", "pkg:nuget/Has.Supplier@1.0.0", "Has.Supplier").Supplier = new Party { Name = "Other Supplier" };
        fixture.Add("b", "pkg:nuget/No.Supplier@1.0.0", "No.Supplier").Supplier = new Party { Name = "Filled Supplier" };
        fixture.DependsOn("root", "a");
        fixture.DependsOn("root", "b");

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal("Kept Supplier", withSupplier.Supplier.Name);
        Assert.DoesNotContain("sbommark:conflict", withSupplier.Properties.Keys);
        Assert.Equal("Filled Supplier", without.Supplier!.Name);
        Assert.DoesNotContain(fixture.Diagnostics.ToList(), d => d.Code == "SBM3027");
    }

    /// <summary>
    ///     Proves that the first SBOM that describes a component wins against a later one: the later one fills no
    ///     concrete value and its different value is a conflict.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_SecondSbom_DoesNotOverrideTheFirst()
    {
        // Arrange: two merges of different SBOMs that both describe New.Pkg
        var fixture = new Fixture();
        var first = fixture.Add("n", "pkg:nuget/New.Pkg@1.0.0", "New.Pkg");
        first.DeclaredLicense = LicenseValue.Parse("MIT");
        fixture.DependsOn("root", "n");
        fixture.Merge();
        var second = new Fixture();
        second.Add("n", "pkg:nuget/New.Pkg@1.0.0", "New.Pkg").DeclaredLicense = LicenseValue.Parse("BSD-3-Clause");
        second.DependsOn("root", "n");

        // Act: merge the second SBOM into the model of the first run
        EmbeddedSbomMerger.Merge(
            new MergeTarget(fixture.Model, fixture.Diagnostics, (_, _, _, _) => { }),
            fixture.Dependency,
            new EmbeddedSbom(second.Referenced, EmbeddedSbomKind.SbomMarkSpdx, "p", "root", "spdx-2.3", "https://spdx.org/spdxdocs/other-1"),
            null,
            "pkg:nuget/Other.Dep@2.0.0");

        // Assert: MIT is kept, the conflict is recorded, and both sources are recorded in order
        var merged = fixture.Get("pkg:nuget/New.Pkg@1.0.0");
        Assert.Equal("MIT", merged.DeclaredLicense.ToString());
        Assert.Equal("declaredLicense=BSD-3-Clause", merged.Properties["sbommark:conflict"]);
        Assert.Equal(
            "pkg:nuget/Dep.Pkg@1.0.0 cyclonedx-1.6 _manifest/x.json urn:uuid:11111111-2222-3333-4444-555555555555; " +
            "pkg:nuget/Other.Dep@2.0.0 spdx-2.3 p https://spdx.org/spdxdocs/other-1",
            merged.Properties["sbommark:sourceSbom"]);
        Assert.Equal("embedded-sbom", merged.Properties["sbommark:detector"]);
    }

    /// <summary>
    ///     Proves identity: two spellings of one package URL are one component, a component without a package URL is
    ///     identified by name and version, and the key of the referenced document is never used.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_Identity_UnifiesByCanonicalPurlAndNameVersion()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("SPDXRef-1", "pkg:nuget/Dup.Pkg@1.0", "Dup.Pkg").Description = "First";
        fixture.Add("SPDXRef-2", "PKG:nuget/dup.pkg@1.0.0", "dup.pkg").Homepage = "https://example.org/dup";
        fixture.Add("SPDXRef-3", null, "native-lib", "4.5");
        fixture.Add("SPDXRef-4", "not a purl", "native-lib", "4.5");
        foreach (var key in new[] { "SPDXRef-1", "SPDXRef-2", "SPDXRef-3", "SPDXRef-4" })
        {
            fixture.DependsOn("root", key);
        }

        // Act
        fixture.Merge();

        // Assert: one Dup.Pkg with the data of both, one native-lib; document keys are gone
        Assert.Equal(["Dep.Pkg", "Dup.Pkg", "Subject", "native-lib"], fixture.Model.Components.Values.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
        var dup = fixture.Get("pkg:nuget/Dup.Pkg@1.0.0");
        Assert.Equal("First", dup.Description);
        Assert.Equal("https://example.org/dup", dup.Homepage);
        Assert.Contains("component:native-lib@4.5", fixture.Model.Components.Keys);
        Assert.Null(fixture.Model.Components["component:native-lib@4.5"].Purl);
        Assert.DoesNotContain(fixture.Model.Components.Keys, k => k.StartsWith("SPDXRef", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves provenance on every component that the SBOM contributed to, including the dependency itself.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_Provenance_DetectorAndSourceOnEveryContributedComponent()
    {
        // Arrange: the dependency already has the detector of the restore graph
        var fixture = new Fixture();
        fixture.Dependency.Properties["sbommark:detector"] = "project-assets";
        fixture.Add("n", "pkg:nuget/New.Pkg@1.0.0", "New.Pkg");
        fixture.DependsOn("root", "n");
        var known = Fixture.AddTo(fixture.Model, "pkg:nuget/Known.Pkg@1.0.0", "Known.Pkg");
        known.Properties["sbommark:detector"] = "project-assets";
        fixture.Add("k", "pkg:nuget/Known.Pkg@1.0.0", "Known.Pkg");
        fixture.DependsOn("root", "k");

        // Act
        fixture.Merge();

        // Assert
        const string source = "pkg:nuget/Dep.Pkg@1.0.0 cyclonedx-1.6 _manifest/x.json urn:uuid:11111111-2222-3333-4444-555555555555";
        Assert.Equal("embedded-sbom,project-assets", fixture.Dependency.Properties["sbommark:detector"]);
        Assert.Equal("embedded-sbom,project-assets", known.Properties["sbommark:detector"]);
        Assert.Equal("embedded-sbom", fixture.Get("pkg:nuget/New.Pkg@1.0.0").Properties["sbommark:detector"]);
        Assert.All(new[] { fixture.Dependency, known, fixture.Get("pkg:nuget/New.Pkg@1.0.0") }, c => Assert.Equal(source, c.Properties["sbommark:sourceSbom"]));
    }

    /// <summary>
    ///     Proves that files and their edges are not merged, that cycles end, and that an edge to the dependency itself
    ///     or from a component to itself is not added.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_FilesCyclesAndSelfEdges_Guarded()
    {
        // Arrange: a file with a contains edge, a cycle between A and B, and edges back to the root
        var fixture = new Fixture();
        fixture.Referenced.Files["f"] = new FileEntry { Key = "f", Path = "lib/x.dll" };
        fixture.Referenced.Relationships.Add(new Relationship("root", RelationshipKind.Contains, null, "f"));
        fixture.Add("a", "pkg:nuget/A@1.0.0", "A");
        fixture.Add("b", "pkg:nuget/B@1.0.0", "B");
        fixture.DependsOn("root", "a");
        fixture.DependsOn("a", "b");
        fixture.DependsOn("b", "a");
        fixture.DependsOn("b", "root");
        fixture.DependsOn("a", "a");

        // Act
        var excluded = fixture.Merge();

        // Assert
        Assert.Equal(0, excluded);
        Assert.Empty(fixture.Model.Files);
        Assert.Equal(
            [
                "pkg:nuget/a@1.0.0 -> DependsOn Runtime -> pkg:nuget/b@1.0.0",
                "pkg:nuget/b@1.0.0 -> DependsOn Runtime -> pkg:nuget/a@1.0.0",
                "pkg:nuget/b@1.0.0 -> DependsOn Runtime -> pkg:nuget/dep.pkg@1.0.0",
                "pkg:nuget/dep.pkg@1.0.0 -> DependsOn Runtime -> pkg:nuget/a@1.0.0",
            ],
            fixture.Edges.OrderBy(e => e, StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that an SBOM that lists the consumer (the generated subject) creates no edge from or to the subject
    ///     and brings nothing that only the subject reaches, and that the subject is not counted as left out.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ListingOfTheSubject_NoEdgesAndNothingBehindIt()
    {
        // Arrange: root -> A -> Subject -> OnlyViaSubject, and root -> Subject
        var fixture = new Fixture();
        fixture.Add("a", "pkg:nuget/A@1.0.0", "A");
        fixture.Add("s", "pkg:nuget/Subject@1.0.0", "Subject");
        fixture.Add("x", "pkg:nuget/OnlyViaSubject@1.0.0", "OnlyViaSubject");
        fixture.DependsOn("root", "a");
        fixture.DependsOn("a", "s");
        fixture.DependsOn("root", "s");
        fixture.DependsOn("s", "x");
        fixture.DependsOn("s", "a");

        // Act
        var excluded = fixture.Merge();

        // Assert: what only the subject reaches is counted as left out, the subject itself is not
        Assert.Equal(1, excluded);
        Assert.Equal(["pkg:nuget/dep.pkg@1.0.0 -> DependsOn Runtime -> pkg:nuget/a@1.0.0"], fixture.Edges);
        Assert.DoesNotContain(fixture.Model.Components.Values, c => c.Name == "OnlyViaSubject");
        Assert.Empty(fixture.Get("pkg:nuget/Subject@1.0.0").Properties);
    }
    /// <summary>
    ///     Proves that a contains edge of the SBOM stays a contains edge and a component without a name is skipped with
    ///     SBM3025.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ContainsAndNamelessComponents_KeptAndSkipped()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("c", "pkg:generic/native@1.0", "native");
        fixture.Referenced.Relationships.Add(new Relationship("root", RelationshipKind.Contains, null, "c"));
        fixture.Add("x", null, string.Empty, null);
        fixture.DependsOn("root", "x");

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal(["pkg:nuget/dep.pkg@1.0.0 -> Contains  -> pkg:generic/native@1.0"], fixture.Edges);
        var skipped = Assert.Single(fixture.Diagnostics.ToList());
        Assert.Equal("SBM3025", skipped.Code);
        Assert.Contains("has no name", skipped.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a license that refers to a license text brings the text along, and that a text that differs from
    ///     one that the model has is not copied and is reported.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_LicenseRef_TextCopiedOrRefusedWhenDifferent()
    {
        // Arrange: two components with a LicenseRef; the model already has another text under the id of the second
        var fixture = new Fixture();
        foreach (var (key, name, id) in new[] { ("a", "A", "LicenseRef-one"), ("b", "B", "LicenseRef-two") })
        {
            fixture.Add(key, "pkg:nuget/" + name + "@1.0.0", name).DeclaredLicense = LicenseValue.Parse(id);
            fixture.Referenced.ExtractedLicenses[id] = new ExtractedLicense { Id = id, Name = id, Text = "text of " + id };
            fixture.DependsOn("root", key);
        }

        fixture.Model.ExtractedLicenses["LicenseRef-two"] = new ExtractedLicense { Id = "LicenseRef-two", Name = "two", Text = "another text" };

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal("LicenseRef-one", fixture.Get("pkg:nuget/A@1.0.0").DeclaredLicense.ToString());
        Assert.Equal("text of LicenseRef-one", fixture.Model.ExtractedLicenses["LicenseRef-one"].Text);
        Assert.False(fixture.Get("pkg:nuget/B@1.0.0").DeclaredLicense.IsExpression);
        Assert.Equal("another text", fixture.Model.ExtractedLicenses["LicenseRef-two"].Text);
        Assert.Equal("SBM3027", Assert.Single(fixture.Diagnostics.ToList()).Code);
    }

    /// <summary>
    ///     Proves that the result does not depend on the order of the components and relationships of the SBOM.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_OrderOfTheSbom_DoesNotChangeTheResult()
    {
        // Arrange: the same graph, built in two orders
        static List<string> Run(bool reverse)
        {
            var fixture = new Fixture();
            var keys = new[] { "a", "b", "c", "d" };
            foreach (var key in reverse ? keys.Reverse() : keys)
            {
                fixture.Add(key, "pkg:nuget/" + key.ToUpperInvariant() + "@1.0.0", key.ToUpperInvariant());
            }

            var edges = new[] { ("root", "a"), ("a", "b"), ("root", "c"), ("c", "d"), ("b", "d") };
            foreach (var (from, to) in reverse ? edges.Reverse() : edges)
            {
                fixture.DependsOn(from, to);
            }

            fixture.Merge();
            return [.. fixture.Edges.OrderBy(e => e, StringComparer.Ordinal), .. fixture.Model.Components.Keys];
        }

        // Act and assert
        Assert.Equal(Run(false), Run(true));
    }

    /// <summary>
    ///     Proves the identity rule on its own.
    /// </summary>
    [Theory]
    [InlineData("pkg:nuget/Foo.Bar@1.0.0.0", "Foo.Bar", "1.0.0.0", "pkg:nuget/foo.bar@1.0.0")]
    [InlineData("pkg:generic/zlib@1.3", "zlib", "1.3", "pkg:generic/zlib@1.3")]
    [InlineData(null, "lib", "2", "component:lib@2")]
    [InlineData(null, "lib", null, "component:lib")]
    [InlineData("garbage", "lib", "2", "component:lib@2")]
    public void EmbeddedSbomMerger_IdentityOf_Components_FollowTheRule(string? purl, string name, string? version, string expected)
    {
        var component = new Component { Key = "k", Name = name, Version = version, Purl = purl };

        Assert.Equal(expected, EmbeddedSbomMerger.IdentityOf(component));
    }

    /// <summary>
    ///     Proves decision D63 (completeness): what the SBOM positively states about the package itself, its dependencies
    ///     and its contents, is carried onto the component of the dependency when the model states nothing and the merged
    ///     graph lists no dependency and no contained component that the SBOM does not list.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_CompleteStatements_CarriedOntoTheDependency()
    {
        // Arrange: the SBOM says complete for the dependencies and the contents of its root, which lists A and contains B
        var fixture = new Fixture();
        var root = fixture.Referenced.Components["root"];
        root.DependencyCompleteness = Completeness.Complete;
        root.ContentCompleteness = Completeness.Complete;
        fixture.Add("a", "pkg:nuget/A@1.0.0", "A");
        fixture.Add("b", "pkg:generic/b@1.0.0", "b");
        fixture.DependsOn("root", "a");
        fixture.Referenced.Relationships.Add(new Relationship("root", RelationshipKind.Contains, null, "b"));

        // The model has the same dependency from the restore graph and a file that the build attributed by its bytes
        fixture.Model.Relationships.Add(new Relationship(fixture.Dependency.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, PackageUrl.Parse("pkg:nuget/A@1.0.0").Key));
        Fixture.AddTo(fixture.Model, "pkg:nuget/A@1.0.0", "A");
        fixture.Model.Files["file:tools/Dep.Pkg.dll"] = new FileEntry { Key = "file:tools/Dep.Pkg.dll", Path = "tools/Dep.Pkg.dll" };
        fixture.Model.Relationships.Add(new Relationship(fixture.Dependency.Key, RelationshipKind.Contains, null, "file:tools/Dep.Pkg.dll"));

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal(Completeness.Complete, fixture.Dependency.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, fixture.Dependency.ContentCompleteness);
    }

    /// <summary>
    ///     Proves that an incomplete statement of the SBOM is carried too (it is a statement), without a check of the
    ///     graph, and that an unknown of the SBOM carries nothing.
    /// </summary>
    [Theory]
    [InlineData("Incomplete", "Incomplete")]
    [InlineData("Unknown", "Unknown")]
    public void EmbeddedSbomMerger_Merge_IncompleteOrUnknownStatement_CarriesOnlyWhatIsStated(string statedText, string expectedText)
    {
        // Arrange: the model lists a dependency that the SBOM does not
        var stated = Enum.Parse<Completeness>(statedText);
        var expected = Enum.Parse<Completeness>(expectedText);
        var fixture = new Fixture();
        var root = fixture.Referenced.Components["root"];
        root.DependencyCompleteness = stated;
        root.ContentCompleteness = stated;
        Fixture.AddTo(fixture.Model, "pkg:nuget/Extra@1.0.0", "Extra");
        fixture.Model.Relationships.Add(new Relationship(fixture.Dependency.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, PackageUrl.Parse("pkg:nuget/Extra@1.0.0").Key));

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal(expected, fixture.Dependency.DependencyCompleteness);
        Assert.Equal(expected, fixture.Dependency.ContentCompleteness);
    }

    /// <summary>
    ///     Proves that a statement of the model is never downgraded or replaced: the model's complete stays when the SBOM
    ///     says incomplete, and the model's incomplete stays when the SBOM says complete.
    /// </summary>
    [Theory]
    [InlineData("Complete", "Incomplete")]
    [InlineData("Incomplete", "Complete")]
    public void EmbeddedSbomMerger_Merge_StatementOfTheModel_Wins(string ownText, string statedText)
    {
        // Arrange
        var own = Enum.Parse<Completeness>(ownText);
        var stated = Enum.Parse<Completeness>(statedText);
        var fixture = new Fixture();
        var root = fixture.Referenced.Components["root"];
        root.DependencyCompleteness = stated;
        root.ContentCompleteness = stated;
        fixture.Dependency.DependencyCompleteness = own;
        fixture.Dependency.ContentCompleteness = own;

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal(own, fixture.Dependency.DependencyCompleteness);
        Assert.Equal(own, fixture.Dependency.ContentCompleteness);
    }

    /// <summary>
    ///     Proves the rule for a graph that adds to the list of the SBOM: a complete dependency list does not stay
    ///     complete when the merged graph holds a dependency that the SBOM does not list, and a contents list does not
    ///     when the dependency contains a component that the SBOM does not list; each relation is decided alone.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_GraphAddsToTheList_StatementIsNotCarried()
    {
        // Arrange: complete in the SBOM for both; the model adds a dependency, and a contained component is also extra
        var fixture = new Fixture();
        var root = fixture.Referenced.Components["root"];
        root.DependencyCompleteness = Completeness.Complete;
        root.ContentCompleteness = Completeness.Complete;
        fixture.Add("a", "pkg:nuget/A@1.0.0", "A");
        fixture.DependsOn("root", "a");
        Fixture.AddTo(fixture.Model, "pkg:nuget/Extra@1.0.0", "Extra");
        fixture.Model.Relationships.Add(new Relationship(fixture.Dependency.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, PackageUrl.Parse("pkg:nuget/Extra@1.0.0").Key));

        // Act: the dependencies differ, the contents (none on either side) agree
        fixture.Merge();

        // Assert
        Assert.Equal(Completeness.Unknown, fixture.Dependency.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, fixture.Dependency.ContentCompleteness);

        // Arrange: the model contains a component that the SBOM does not list
        var contents = new Fixture();
        contents.Referenced.Components["root"].ContentCompleteness = Completeness.Complete;
        Fixture.AddTo(contents.Model, "pkg:generic/extra@1.0.0", "extra");
        contents.Model.Relationships.Add(new Relationship(contents.Dependency.Key, RelationshipKind.Contains, null, PackageUrl.Parse("pkg:generic/extra@1.0.0").Key));

        // Act
        contents.Merge();

        // Assert
        Assert.Equal(Completeness.Unknown, contents.Dependency.ContentCompleteness);
    }

    /// <summary>
    ///     Proves that the statements are carried only when the root of the SBOM names the package exactly, and not for
    ///     the settings of an input SBOM.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_RootNotExactlyThePackageOrInputSbom_NothingIsCarried()
    {
        // Arrange: a root with a placeholder version (RootIsPackage false) and an input SBOM
        var placeholder = new Fixture { RootIsPackage = false };
        placeholder.Referenced.Components["root"].DependencyCompleteness = Completeness.Complete;
        var input = new Fixture();
        input.Referenced.Components["root"].DependencyCompleteness = Completeness.Complete;

        // Act
        placeholder.Merge();
        EmbeddedSbomMerger.Merge(
            new MergeTarget(input.Model, input.Diagnostics, (_, _, _, _) => { }),
            input.Dependency,
            new EmbeddedSbom(input.Referenced, EmbeddedSbomKind.SbomMarkCycloneDx, "vendor.cdx.json", "root", "cyclonedx-1.6", "urn:uuid:1", true),
            null,
            "vendor.cdx.json",
            new MergeSettings(GenerationProperties.InputSbomDetector, "input SBOM", false, true, DependencyScope.Runtime));
        EmbeddedSbomMerger.ApplyCarried(input.Model);

        // Assert
        Assert.Equal(Completeness.Unknown, placeholder.Dependency.DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, input.Dependency.DependencyCompleteness);
    }

    /// <summary>
    ///     Proves decision D63 (supplier): a supplier that the SBOM states replaces a supplier that the build inferred
    ///     from the authors, and gets the source <c>EmbeddedSbom</c>; a supplier that the SBOM itself inferred stays
    ///     inferred; a supplier of the caller, of a decoration or declared by a detector is kept.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_StatedSupplier_ReplacesInferredAndIsAttributedToTheSbom()
    {
        // Arrange: four known packages with different suppliers of the model, and one that the SBOM lists alone
        var fixture = new Fixture();
        var inferred = Fixture.AddTo(fixture.Model, "pkg:nuget/Inferred.Pkg@1.0.0", "Inferred.Pkg");
        inferred.Supplier = new Party { Name = "Authors", Source = ValueSource.Inferred };
        var caller = Fixture.AddTo(fixture.Model, "pkg:nuget/Caller.Pkg@1.0.0", "Caller.Pkg");
        caller.Supplier = new Party { Name = "Caller Corp", Source = ValueSource.Caller };
        var decorated = Fixture.AddTo(fixture.Model, "pkg:nuget/Decorated.Pkg@1.0.0", "Decorated.Pkg");
        decorated.Supplier = new Party { Name = "Decorated Corp", Source = ValueSource.Decorated };
        var sbomInferred = Fixture.AddTo(fixture.Model, "pkg:nuget/Guess.Pkg@1.0.0", "Guess.Pkg");
        sbomInferred.Supplier = new Party { Name = "Authors", Source = ValueSource.Inferred };
        foreach (var (key, name) in new[] { ("i", "Inferred.Pkg"), ("c", "Caller.Pkg"), ("d", "Decorated.Pkg"), ("n", "New.Pkg") })
        {
            fixture.Add(key, "pkg:nuget/" + name + "@1.0.0", name).Supplier = new Party { Name = "Stated Corp", Source = ValueSource.Declared };
            fixture.DependsOn("root", key);
        }

        fixture.Add("g", "pkg:nuget/Guess.Pkg@1.0.0", "Guess.Pkg").Supplier = new Party { Name = "Other Authors", Source = ValueSource.Inferred };
        fixture.DependsOn("root", "g");

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal(("Stated Corp", ValueSource.EmbeddedSbom), (inferred.Supplier.Name, inferred.Supplier.Source));
        Assert.Equal(("Caller Corp", ValueSource.Caller), (caller.Supplier.Name, caller.Supplier.Source));
        Assert.Equal(("Decorated Corp", ValueSource.Decorated), (decorated.Supplier.Name, decorated.Supplier.Source));
        Assert.Equal(("Authors", ValueSource.Inferred), (sbomInferred.Supplier.Name, sbomInferred.Supplier.Source));
        var created = fixture.Get("pkg:nuget/New.Pkg@1.0.0").Supplier!;
        Assert.Equal(("Stated Corp", ValueSource.EmbeddedSbom), (created.Name, created.Source));
        Assert.DoesNotContain(fixture.Diagnostics.ToList(), d => d.Code == "SBM3027");
    }

    /// <summary>
    ///     Proves that the entry of the provenance has no time, escapes the separators inside a field, and is the same
    ///     for the same document whenever it is read.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_SourceEntry_FieldsAreStableAndEscaped()
    {
        // Arrange
        var referenced = new SbomModel { Timestamp = DateTimeOffset.Parse("2026-01-02T03:04:05Z", System.Globalization.CultureInfo.InvariantCulture) };
        var sbom = new EmbeddedSbom(referenced, EmbeddedSbomKind.SbomMarkSpdx, "_manifest/my docs/a;b.spdx.json", "root", "spdx-2.3", "https://spdx.org/spdxdocs/x%1");
        var later = sbom with { Model = new SbomModel { Timestamp = DateTimeOffset.Parse("2027-05-06T07:08:09Z", System.Globalization.CultureInfo.InvariantCulture) } };

        // Act
        var entry = EmbeddedSbomMerger.SourceEntry("my file.json", sbom);

        // Assert: four fields on single spaces, the separators escaped, and the time of the document is no input
        Assert.Equal("my%20file.json spdx-2.3 _manifest/my%20docs/a%3Bb.spdx.json https://spdx.org/spdxdocs/x%251", entry);
        Assert.Equal(entry, EmbeddedSbomMerger.SourceEntry("my file.json", later));
        Assert.Equal(4, entry.Split(' ').Length);
    }

    /// <summary>
    ///     Proves that the escape is percent-encoding of the UTF-8 bytes, exactly <c>%XX</c> for each byte, and that
    ///     <c>ParseSourceEntry</c> gives the fields back: white space and controls above ASCII (a no-break space, an em
    ///     space, a next-line control) become two or three byte sequences, and letters with accents and characters above
    ///     U+FFFF (a surrogate pair) stay as they are and survive the round trip.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_SourceEntry_Utf8PercentEncodingRoundTripsNonAsciiAndAstral()
    {
        // Arrange: fields with a no-break space (C2 A0), an em space (E2 80 83), a next line (C2 85), a tab, a semicolon,
        // a percent sign, an accented letter and an emoji (a surrogate pair)
        var path = "_manifest/caf\u00E9/\uD83D\uDE00 x\u00A0y\u2003z\u0085;%\t.json";
        var identity = "urn:uuid:\u00E9\uD83D\uDE00";
        var sbom = new EmbeddedSbom(new SbomModel(), EmbeddedSbomKind.SbomMarkCycloneDx, path, "root", "cyclonedx-1.6", identity);

        // Act
        var entry = EmbeddedSbomMerger.SourceEntry("pkg:nuget/Contoso.Widgets@1.0.0", sbom);
        var fields = EmbeddedSbomMerger.ParseSourceEntry(entry);

        // Assert: two hex digits for every byte, no code unit above FF in the encoding, and the fields come back
        Assert.Equal(
            "pkg:nuget/Contoso.Widgets@1.0.0 cyclonedx-1.6 _manifest/caf\u00E9/\uD83D\uDE00%20x%C2%A0y%E2%80%83z%C2%85%3B%25%09.json urn:uuid:\u00E9\uD83D\uDE00",
            entry);
        Assert.Equal(["pkg:nuget/Contoso.Widgets@1.0.0", "cyclonedx-1.6", path, identity], fields);
        Assert.Matches(@"^[^%]*(%[0-9A-F]{2}[^%]*)*$", entry);

        // A percent sign that does not start a valid escape is kept as it is, and an entry of 0.1.0 is a sentence
        Assert.Equal(["50%", "%zz", "%4"], EmbeddedSbomMerger.ParseSourceEntry("50% %zz %4"));
    }

    /// <summary>
    ///     Proves decision D63 (final graph): the statements that the SBOM made are decided after the merge, so an edge
    ///     that a plugin, a later detector or a decoration adds to the dependency after it drops a carried
    ///     <c>complete</c> back to unknown, for the dependencies and for the contents each on its own.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_ApplyCarried_GraphGrowsAfterTheMerge_CompleteStatementIsDropped()
    {
        // Arrange: complete for both in the SBOM, which lists A and contains nothing; the merge alone agrees with it
        var fixture = new Fixture();
        var root = fixture.Referenced.Components["root"];
        root.DependencyCompleteness = Completeness.Complete;
        root.ContentCompleteness = Completeness.Complete;
        fixture.Add("a", "pkg:nuget/A@1.0.0", "A");
        fixture.DependsOn("root", "a");
        fixture.MergeOnly();

        // Act: a later step adds a dependency, and a contained component, that the SBOM does not list
        Fixture.AddTo(fixture.Model, "pkg:nuget/Extra@1.0.0", "Extra");
        fixture.Model.Relationships.Add(new Relationship(fixture.Dependency.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, PackageUrl.Parse("pkg:nuget/Extra@1.0.0").Key));
        EmbeddedSbomMerger.ApplyCarried(fixture.Model);

        // Assert: the dependencies are unknown now, the contents (nothing was added) are complete
        Assert.Equal(Completeness.Unknown, fixture.Dependency.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, fixture.Dependency.ContentCompleteness);
        Assert.Null(fixture.Dependency.Carried);

        // Arrange: the same, with a contained component added later
        var contents = new Fixture();
        contents.Referenced.Components["root"].ContentCompleteness = Completeness.Complete;
        contents.MergeOnly();
        Fixture.AddTo(contents.Model, "pkg:generic/extra@1.0.0", "extra");
        contents.Model.Relationships.Add(new Relationship(contents.Dependency.Key, RelationshipKind.Contains, null, PackageUrl.Parse("pkg:generic/extra@1.0.0").Key));

        // Act
        EmbeddedSbomMerger.ApplyCarried(contents.Model);

        // Assert
        Assert.Equal(Completeness.Unknown, contents.Dependency.ContentCompleteness);
    }

    /// <summary>
    ///     Proves that a statement that is made after the merge, by a decoration for example, wins over the one that was
    ///     recorded, in either direction, and that an incomplete statement of the SBOM is applied to a graph that grew.
    /// </summary>
    [Theory]
    [InlineData("Complete", "Complete")]
    [InlineData("Incomplete", "Incomplete")]
    public void EmbeddedSbomMerger_ApplyCarried_StatementMadeAfterTheMerge_Wins(string statedByOthersText, string expectedText)
    {
        // Arrange: complete in the SBOM, an extra edge in the graph, and a statement of the model made after the merge
        var statedByOthers = Enum.Parse<Completeness>(statedByOthersText);
        var fixture = new Fixture();
        fixture.Referenced.Components["root"].DependencyCompleteness = Completeness.Complete;
        fixture.MergeOnly();
        Fixture.AddTo(fixture.Model, "pkg:nuget/Extra@1.0.0", "Extra");
        fixture.Model.Relationships.Add(new Relationship(fixture.Dependency.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, PackageUrl.Parse("pkg:nuget/Extra@1.0.0").Key));
        fixture.Dependency.DependencyCompleteness = statedByOthers;

        // Act
        EmbeddedSbomMerger.ApplyCarried(fixture.Model);

        // Assert
        Assert.Equal(Enum.Parse<Completeness>(expectedText), fixture.Dependency.DependencyCompleteness);

        // An incomplete statement of the SBOM is applied even though the graph grew
        var incomplete = new Fixture();
        incomplete.Referenced.Components["root"].DependencyCompleteness = Completeness.Incomplete;
        incomplete.MergeOnly();
        Fixture.AddTo(incomplete.Model, "pkg:nuget/Extra@1.0.0", "Extra");
        incomplete.Model.Relationships.Add(new Relationship(incomplete.Dependency.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, PackageUrl.Parse("pkg:nuget/Extra@1.0.0").Key));
        EmbeddedSbomMerger.ApplyCarried(incomplete.Model);
        Assert.Equal(Completeness.Incomplete, incomplete.Dependency.DependencyCompleteness);
    }

    /// <summary>
    ///     Proves decision D67 (the same decision for the build): a statement of the build counts the files that the
    ///     component contains as part of its contents, so a file that a later step moves into the component drops a
    ///     <c>complete</c> that the build stated, while a statement of an embedded SBOM, which lists components only,
    ///     ignores the files; a decided statement of the build records the evidence source.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_ApplyCarried_BuiltStatement_CountsFilesOfTheContents()
    {
        // Arrange: the build states complete contents for a project that contains one file
        var model = BuiltProject(out var project);
        model.Files["file:b.dll"] = new FileEntry { Key = "file:b.dll", Path = "b.dll" };
        model.Relationships.Add(new Relationship(project.Key, RelationshipKind.Contains, null, "file:b.dll"));
        project.Carried = new CarriedCompleteness(
            Completeness.Unknown,
            new HashSet<string>(),
            Completeness.Complete,
            new HashSet<string> { "file:a.dll" },
            CountsFiles: true,
            FromBuild: true);

        // Act: the contents grew by a file that the statement does not list
        EmbeddedSbomMerger.ApplyCarried(model);

        // Assert: nothing was decided, so no evidence source is written
        Assert.Equal(Completeness.Unknown, project.ContentCompleteness);
        Assert.False(project.Properties.ContainsKey(GenerationProperties.CompletenessSource));

        // Arrange: the same statement for a graph that did not grow, and the statement of an embedded SBOM for the grown one
        var same = BuiltProject(out var kept);
        kept.Carried = new CarriedCompleteness(Completeness.Complete, new HashSet<string>(), Completeness.Complete, new HashSet<string> { "file:a.dll" }, true, true);
        var embedded = BuiltProject(out var carried);
        embedded.Files["file:b.dll"] = new FileEntry { Key = "file:b.dll", Path = "b.dll" };
        embedded.Relationships.Add(new Relationship(carried.Key, RelationshipKind.Contains, null, "file:b.dll"));
        carried.Carried = new CarriedCompleteness(Completeness.Unknown, new HashSet<string>(), Completeness.Complete, new HashSet<string>());

        // Act
        EmbeddedSbomMerger.ApplyCarried(same);
        EmbeddedSbomMerger.ApplyCarried(embedded);

        // Assert: the build's statement holds and says where it comes from; the embedded statement ignores the file
        Assert.Equal((Completeness.Complete, Completeness.Complete), (kept.DependencyCompleteness, kept.ContentCompleteness));
        Assert.Equal("build", kept.Properties[GenerationProperties.CompletenessSource]);
        Assert.Equal(Completeness.Complete, carried.ContentCompleteness);
        Assert.False(carried.Properties.ContainsKey(GenerationProperties.CompletenessSource));
    }

    /// <summary>
    ///     Proves decision D67 (decoration and growth): a statement that is made after the merge wins over the statement
    ///     of the build, in either direction, with no evidence source of the build; a dependency that the graph gained
    ///     drops the statement about the dependencies only.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_ApplyCarried_BuiltStatement_DecoratorWinsAndGraphGrowthDropsIt()
    {
        // Arrange: three projects with the same statement; one is stated by a decoration, one gains a dependency
        var model = BuiltProject(out var decorated);
        decorated.DependencyCompleteness = Completeness.Incomplete;
        decorated.Carried = new CarriedCompleteness(Completeness.Complete, new HashSet<string>(), Completeness.Unknown, new HashSet<string>(), true, true);
        var grown = BuiltProject(out var grownProject);
        grown.Components["extra"] = new Component { Key = "extra", Name = "Extra" };
        grown.Relationships.Add(new Relationship(grownProject.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, "extra"));
        grownProject.Carried = new CarriedCompleteness(Completeness.Complete, new HashSet<string>(), Completeness.Complete, new HashSet<string> { "file:a.dll" }, true, true);

        // Act
        EmbeddedSbomMerger.ApplyCarried(model);
        EmbeddedSbomMerger.ApplyCarried(grown);

        // Assert: the decoration's statement stays and has no source; the grown dependencies stay unknown, the contents hold
        Assert.Equal(Completeness.Incomplete, decorated.DependencyCompleteness);
        Assert.False(decorated.Properties.ContainsKey(GenerationProperties.CompletenessSource));
        Assert.Equal(Completeness.Unknown, grownProject.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, grownProject.ContentCompleteness);
        Assert.Equal("build", grownProject.Properties[GenerationProperties.CompletenessSource]);
    }

    /// <summary>
    ///     Proves decision D69 (delivery): a component that only the SBOM lists is kept and labeled
    ///     <c>upstream-asserted</c>, whatever its ecosystem (NuGet, npm, or no package URL at all), and is counted.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ComponentOnlyTheSbomLists_KeptAndLabeledUpstreamAsserted()
    {
        // Arrange: a NuGet package, an npm package and a component without a package URL, all reached from the root
        var fixture = new Fixture();
        fixture.Add("n", "pkg:nuget/Only.Sbom@1.0.0", "Only.Sbom");
        fixture.Add("j", "pkg:npm/only-js@2.0.0", "only-js", "2.0.0");
        fixture.Add("b", null, "binary-entry.dll");
        foreach (var key in new[] { "n", "j", "b" })
        {
            fixture.DependsOn("root", key);
        }

        // Act
        fixture.Merge(EmbeddedSbomKind.SbomMarkCycloneDx, "Declared.Pkg");

        // Assert: all three are kept with the label, and the outcome counts them
        Assert.Equal(3, fixture.Outcome.UpstreamAsserted);
        foreach (var component in fixture.Model.Components.Values.Where(c => c.Name is "Only.Sbom" or "only-js" or "binary-entry.dll"))
        {
            Assert.Equal("upstream-asserted", component.Properties[GenerationProperties.Delivery]);
        }

        Assert.Equal(5, fixture.Model.Components.Count);
    }

    /// <summary>
    ///     Proves that a component that the nuspec of the dependency lists is declared (no label), whatever the case of
    ///     its id and whether the nuspec lists it as a build-only dependency or not.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ComponentTheNuspecDeclares_KeptWithoutLabel()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("d", "pkg:nuget/Declared.Pkg@1.0.0", "Declared.Pkg");
        fixture.DependsOn("root", "d");

        // Act: the nuspec spells the id in another case
        fixture.Merge(EmbeddedSbomKind.SbomMarkCycloneDx, "DECLARED.PKG");

        // Assert
        Assert.Equal(0, fixture.Outcome.UpstreamAsserted);
        Assert.False(fixture.Get("pkg:nuget/Declared.Pkg@1.0.0").Properties.ContainsKey(GenerationProperties.Delivery));
    }

    /// <summary>
    ///     Proves that a component that the model already has (the restore graph knows it) gets no label and keeps its
    ///     data, and that a label that an earlier SBOM wrote is removed when this dependency declares the package.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ComponentTheRestoreGraphKnows_KeptWithoutLabel()
    {
        // Arrange: one known component, and one that an earlier SBOM asserted
        var fixture = new Fixture();
        Fixture.AddTo(fixture.Model, "pkg:nuget/Known.Pkg@1.0.0", "Known.Pkg").Supplier = new Party { Name = "Restore Authors", Source = ValueSource.Inferred };
        var asserted = Fixture.AddTo(fixture.Model, "pkg:nuget/Asserted.Pkg@1.0.0", "Asserted.Pkg");
        asserted.Properties[GenerationProperties.Delivery] = GenerationProperties.DeliveryUpstreamAsserted;
        foreach (var (key, purl, name) in new[] { ("k", "pkg:nuget/Known.Pkg@1.0.0", "Known.Pkg"), ("a", "pkg:nuget/Asserted.Pkg@1.0.0", "Asserted.Pkg") })
        {
            fixture.Add(key, purl, name);
            fixture.DependsOn("root", key);
        }

        // Act
        fixture.Merge(EmbeddedSbomKind.SbomMarkCycloneDx, "Asserted.Pkg");

        // Assert
        var known = fixture.Get("pkg:nuget/Known.Pkg@1.0.0");
        Assert.False(known.Properties.ContainsKey(GenerationProperties.Delivery));
        Assert.Equal("Restore Authors", known.Supplier?.Name);
        Assert.False(asserted.Properties.ContainsKey(GenerationProperties.Delivery));
        Assert.Equal(0, fixture.Outcome.UpstreamAsserted);
    }

    /// <summary>
    ///     Proves that a component with the scope <c>excluded</c> in the SBOM is left out and counted as build-only, not
    ///     as unreached.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ExcludedScopeComponent_LeftOutAsBuildOnly()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("x", "pkg:nuget/Excluded.Pkg@1.0.0", "Excluded.Pkg");
        fixture.DependsOn("root", "x", DependencyScope.Build);

        // Act
        fixture.Merge();

        // Assert
        Assert.DoesNotContain(fixture.Model.Components.Values, c => c.Name == "Excluded.Pkg");
        Assert.Equal(1, fixture.Outcome.BuildOnly);
        Assert.Equal(0, fixture.Outcome.Unreached);
    }

    /// <summary>
    ///     Proves that a package that the nuspec lists with no compile, runtime or native asset is build-only for every
    ///     kind of SBOM, and everything that only it reaches is left out with it.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_NuspecDependencyWithoutRuntimeAssets_LeftOutAsBuildOnly()
    {
        // Arrange: Dev.Only is a nuspec dependency without run-time assets and brings Dev.Helper; Runtime.Pkg is declared
        var fixture = new Fixture();
        fixture.Add("d", "pkg:nuget/Dev.Only@1.0.0", "Dev.Only");
        fixture.Add("h", "pkg:nuget/Dev.Helper@1.0.0", "Dev.Helper");
        fixture.Add("r", "pkg:nuget/Runtime.Pkg@1.0.0", "Runtime.Pkg");
        fixture.DependsOn("root", "d");
        fixture.DependsOn("d", "h");
        fixture.DependsOn("root", "r");
        fixture.BuildOnlyIds.Add("Dev.Only");

        // Act
        fixture.Merge(EmbeddedSbomKind.SbomMarkCycloneDx, "Dev.Only", "Runtime.Pkg");

        // Assert
        Assert.Equal(["Dep.Pkg", "Runtime.Pkg", "Subject"], fixture.Model.Components.Values.Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.Equal(2, fixture.Outcome.BuildOnly);
        Assert.Equal(0, fixture.Outcome.Unreached);
    }

    /// <summary>
    ///     Proves the boundary of the generalization: for a kind of SBOM that is not the one of Microsoft.Sbom.Targets, a
    ///     package that the nuspec does not declare is kept (a closure holds transitive packages that a nuspec never
    ///     lists), and labeled.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_NonMicrosoftKindUndeclaredPackage_KeptNotDropped()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("u", "pkg:nuget/Undeclared.Pkg@1.0.0", "Undeclared.Pkg");
        fixture.DependsOn("root", "u");

        // Act
        var excluded = fixture.Merge(EmbeddedSbomKind.SbomMarkSpdx, "Other.Pkg");

        // Assert
        Assert.Equal(0, excluded);
        Assert.Equal("upstream-asserted", fixture.Get("pkg:nuget/Undeclared.Pkg@1.0.0").Properties[GenerationProperties.Delivery]);
    }

    /// <summary>
    ///     Proves that the components that no edge of the SBOM reaches are counted apart from the build-only ones.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ComponentsNoEdgeReaches_CountedAsUnreachedNotBuildOnly()
    {
        // Arrange: one build-only component, two components that nothing reaches
        var fixture = new Fixture();
        fixture.Add("x", "pkg:nuget/Excluded.Pkg@1.0.0", "Excluded.Pkg");
        fixture.DependsOn("root", "x", DependencyScope.Development);
        fixture.Add("b1", null, "first.dll");
        fixture.Add("b2", null, "second.dll");

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal(1, fixture.Outcome.BuildOnly);
        Assert.Equal(2, fixture.Outcome.Unreached);
    }

    /// <summary>
    ///     Proves decision D69 (supplier): the authors of a component that states no supplier give one, marked inferred,
    ///     from the 1.6 author objects (an author that is only an email address is ignored) and from the deprecated
    ///     author text.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_AuthorsWithoutSupplier_SupplierInferredAndTagged()
    {
        // Arrange: an author object, a list of two author objects, an email-only author, and the old author text
        var fixture = new Fixture();
        fixture.Add("a", "pkg:nuget/One.Author@1.0.0", "One.Author").Originators.Add(new Party { Kind = PartyKind.Person, Name = "Ada Lovelace" });
        var two = fixture.Add("t", "pkg:nuget/Two.Authors@1.0.0", "Two.Authors");
        two.Originators.Add(new Party { Kind = PartyKind.Person, Name = "Ada Lovelace" });
        two.Originators.Add(new Party { Kind = PartyKind.Person, Name = "Bob Smith" });
        var mail = fixture.Add("m", "pkg:nuget/Mail.Only@1.0.0", "Mail.Only");
        mail.Originators.Add(new Party { Kind = PartyKind.Person, Name = "mail@example.org", Email = "mail@example.org" });
        fixture.Add("o", "pkg:nuget/Old.Author@1.0.0", "Old.Author").Originators.Add(new Party { Kind = PartyKind.Organization, Name = "Old Authors Inc" });
        foreach (var key in new[] { "a", "t", "m", "o" })
        {
            fixture.DependsOn("root", key);
        }

        // Act
        fixture.Merge();

        // Assert
        var one = fixture.Get("pkg:nuget/One.Author@1.0.0").Supplier;
        Assert.Equal("Ada Lovelace", one?.Name);
        Assert.Equal(ValueSource.Inferred, one?.Source);
        Assert.Equal("Ada Lovelace, Bob Smith", fixture.Get("pkg:nuget/Two.Authors@1.0.0").Supplier?.Name);
        Assert.Null(fixture.Get("pkg:nuget/Mail.Only@1.0.0").Supplier);
        Assert.Equal("Old Authors Inc", fixture.Get("pkg:nuget/Old.Author@1.0.0").Supplier?.Name);
    }

    /// <summary>
    ///     Proves decision D66 for the authors of an SBOM: a comma list is split, trimmed, and joined by a comma and a
    ///     space, the way the authors of a nuspec are.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_CommaListOfAuthors_NormalizedLikeTheNuspec()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("a", "pkg:nuget/Listed.Authors@1.0.0", "Listed.Authors").Originators.Add(new Party { Kind = PartyKind.Person, Name = "Ada Lovelace,  Bob Smith, ,Carol Jones" });
        fixture.DependsOn("root", "a");

        // Act
        fixture.Merge();

        // Assert
        Assert.Equal("Ada Lovelace, Bob Smith, Carol Jones", fixture.Get("pkg:nuget/Listed.Authors@1.0.0").Supplier?.Name);
    }

    /// <summary>
    ///     Proves that no supplier is invented: a component without a supplier and without an author has none.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_NoAuthors_NoSupplierInvented()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("j", "pkg:npm/no-authors@1.0.0", "no-authors");
        fixture.DependsOn("root", "j");

        // Act
        fixture.Merge();

        // Assert
        Assert.Null(fixture.Get("pkg:npm/no-authors@1.0.0").Supplier);
    }

    /// <summary>
    ///     Proves precedence: a supplier that the SBOM states is never replaced by the authors, and a supplier that the
    ///     authors gave (inferred) gives way to a supplier that a later SBOM states.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_StatedSupplier_NotReplacedByAuthorsAndInferredOneReplacedByLaterStatedOne()
    {
        // Arrange: the first SBOM has a stated supplier and an author for one component, and an author only for another
        var fixture = new Fixture();
        var stated = fixture.Add("s", "pkg:nuget/Stated.Pkg@1.0.0", "Stated.Pkg");
        stated.Supplier = new Party { Name = "Stated Supplier" };
        stated.Originators.Add(new Party { Kind = PartyKind.Person, Name = "Some Author" });
        fixture.Add("a", "pkg:nuget/Authored.Pkg@1.0.0", "Authored.Pkg").Originators.Add(new Party { Kind = PartyKind.Person, Name = "Some Author" });
        fixture.DependsOn("root", "s");
        fixture.DependsOn("root", "a");
        fixture.Merge();
        var second = new Fixture();
        second.Add("a", "pkg:nuget/Authored.Pkg@1.0.0", "Authored.Pkg").Supplier = new Party { Name = "Later Supplier" };
        second.DependsOn("root", "a");

        // Act: a second dependency states the supplier of the component that the authors gave one to
        EmbeddedSbomMerger.Merge(
            new MergeTarget(fixture.Model, fixture.Diagnostics, (_, _, _, _) => { }),
            fixture.Dependency,
            new EmbeddedSbom(second.Referenced, EmbeddedSbomKind.SbomMarkCycloneDx, "p", "root", "cyclonedx-1.6", "urn:uuid:2"),
            null,
            "pkg:nuget/Other.Dep@2.0.0");

        // Assert
        Assert.Equal("Stated Supplier", fixture.Get("pkg:nuget/Stated.Pkg@1.0.0").Supplier?.Name);
        Assert.Equal(ValueSource.EmbeddedSbom, fixture.Get("pkg:nuget/Stated.Pkg@1.0.0").Supplier?.Source);
        Assert.Equal("Later Supplier", fixture.Get("pkg:nuget/Authored.Pkg@1.0.0").Supplier?.Name);
        Assert.Equal(ValueSource.EmbeddedSbom, fixture.Get("pkg:nuget/Authored.Pkg@1.0.0").Supplier?.Source);
    }

    /// <summary>
    ///     Proves that a component that the model has without a supplier gets one from the authors of the SBOM (the gap
    ///     fill), and that a supplier of the model is kept.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_ExistingComponentWithoutSupplier_GapFilledFromAuthors()
    {
        // Arrange: the model knows two packages; only one has a supplier
        var fixture = new Fixture();
        Fixture.AddTo(fixture.Model, "pkg:nuget/Bare.Pkg@1.0.0", "Bare.Pkg");
        Fixture.AddTo(fixture.Model, "pkg:nuget/Kept.Pkg@1.0.0", "Kept.Pkg").Supplier = new Party { Name = "Kept Supplier" };
        foreach (var (key, purl, name) in new[] { ("b", "pkg:nuget/Bare.Pkg@1.0.0", "Bare.Pkg"), ("k", "pkg:nuget/Kept.Pkg@1.0.0", "Kept.Pkg") })
        {
            fixture.Add(key, purl, name).Originators.Add(new Party { Kind = PartyKind.Person, Name = "Upstream Author" });
            fixture.DependsOn("root", key);
        }

        // Act
        fixture.Merge();

        // Assert
        var gap = fixture.Get("pkg:nuget/Bare.Pkg@1.0.0").Supplier;
        Assert.Equal("Upstream Author", gap?.Name);
        Assert.Equal(ValueSource.Inferred, gap?.Source);
        Assert.Equal("Kept Supplier", fixture.Get("pkg:nuget/Kept.Pkg@1.0.0").Supplier?.Name);
    }

    /// <summary>
    ///     Proves that an input SBOM, which the caller names, is not classified and infers no supplier: its output is
    ///     what it was before decision D69.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_Merge_InputSbom_NoClassificationAndNoInference()
    {
        // Arrange
        var fixture = new Fixture();
        fixture.Add("a", "pkg:nuget/Vendor.Part@1.0.0", "Vendor.Part").Originators.Add(new Party { Kind = PartyKind.Person, Name = "Some Author" });
        fixture.DependsOn("root", "a");

        // Act
        var outcome = EmbeddedSbomMerger.Merge(
            new MergeTarget(fixture.Model, fixture.Diagnostics, (_, _, _, _) => { }),
            fixture.Dependency,
            new EmbeddedSbom(fixture.Referenced, EmbeddedSbomKind.SbomMarkCycloneDx, "vendor.cdx.json", "root", "cyclonedx-1.6", "urn:uuid:1", true),
            null,
            "vendor.cdx.json",
            new MergeSettings(GenerationProperties.InputSbomDetector, "input SBOM", false, true, DependencyScope.Runtime));

        // Assert
        var part = fixture.Get("pkg:nuget/Vendor.Part@1.0.0");
        Assert.Null(part.Supplier);
        Assert.False(part.Properties.ContainsKey(GenerationProperties.Delivery));
        Assert.Equal(0, outcome.UpstreamAsserted);
    }

    /// <summary>
    ///     Proves that the label does not depend on the order of the detectors: when the final graph shows another
    ///     detector besides <c>embedded-sbom</c>, the component has evidence of its own and loses the label.
    /// </summary>
    [Fact]
    public void EmbeddedSbomMerger_ApplyCarried_LabeledComponentAlsoFromAnotherDetector_LabelDropped()
    {
        // Arrange: two labeled components, one of which a later detector also produced
        var model = new SbomModel();
        var upstream = Fixture.AddTo(model, "pkg:nuget/Upstream.Only@1.0.0", "Upstream.Only");
        var shared = Fixture.AddTo(model, "pkg:nuget/Shared.Pkg@1.0.0", "Shared.Pkg");
        upstream.Properties[GenerationProperties.Detector] = "embedded-sbom";
        shared.Properties[GenerationProperties.Detector] = "embedded-sbom,nuspec";
        upstream.Properties[GenerationProperties.Delivery] = GenerationProperties.DeliveryUpstreamAsserted;
        shared.Properties[GenerationProperties.Delivery] = GenerationProperties.DeliveryUpstreamAsserted;

        // Act
        EmbeddedSbomMerger.ApplyCarried(model);

        // Assert
        Assert.Equal("upstream-asserted", upstream.Properties[GenerationProperties.Delivery]);
        Assert.False(shared.Properties.ContainsKey(GenerationProperties.Delivery));
    }

    /// <summary>
    ///     Creates a model with a first-party project that contains one file.
    /// </summary>
    /// <param name="project">Receives the project.</param>
    /// <returns>The model.</returns>
    private static SbomModel BuiltProject(out Component project)
    {
        var model = new SbomModel();
        project = new Component { Key = "pkg:generic/proj@1.0.0", Name = "Proj", Version = "1.0.0", Purl = "pkg:generic/proj@1.0.0" };
        project.Properties[GenerationProperties.Provenance] = GenerationProperties.BuiltFromSource;
        model.Components[project.Key] = project;
        model.Files["file:a.dll"] = new FileEntry { Key = "file:a.dll", Path = "a.dll" };
        model.Relationships.Add(new Relationship(project.Key, RelationshipKind.Contains, null, "file:a.dll"));
        return model;
    }
}
