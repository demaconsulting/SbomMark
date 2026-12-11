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
///     Unit tests of the <c>DetectorCombiner</c> class: identity by purl, precedence, conflicts, edges and provenance
///     of the detections that plugins return (decision D31).
/// </summary>
public class DetectorCombinerTests
{
    /// <summary>
    ///     The package URL of the subject of the test models.
    /// </summary>
    private const string SubjectPurl = "pkg:nuget/Subject@1.0.0";

    /// <summary>
    ///     A model with a subject and the component of the standard detector, and the edges that were added.
    /// </summary>
    private sealed class Fixture
    {
        /// <summary>Gets the model.</summary>
        public SbomModel Model { get; } = new();

        /// <summary>Gets the subject.</summary>
        public Component Subject { get; }

        /// <summary>Gets the diagnostics.</summary>
        public DiagnosticList Diagnostics { get; } = new();

        /// <summary>Gets the edges as <c>from -> to</c> text.</summary>
        public List<string> Edges { get; } = [];

        /// <summary>
        ///     Initializes a new instance of the <see cref="Fixture"/> class with the standard component
        ///     <c>pkg:nuget/Kept.Pkg@1.0.0</c> (Apache-2.0, supplier Kept Supplier, no description).
        /// </summary>
        public Fixture()
        {
            Subject = Add(SubjectPurl, "Subject");
            var kept = Add("pkg:nuget/Kept.Pkg@1.0.0", "Kept.Pkg");
            kept.DeclaredLicense = LicenseValue.Parse("Apache-2.0");
            kept.Supplier = new Party { Name = "Kept Supplier" };
            kept.Properties[GenerationProperties.Detector] = "project-assets";
        }

        /// <summary>
        ///     Combines the detections.
        /// </summary>
        /// <param name="detections">The detections in order.</param>
        public void Combine(params (string, SbomDetection)[] detections) =>
            DetectorCombiner.Combine(Model, Subject, detections, Diagnostics, (from, to) => Edges.Add(from + " -> " + to));

        /// <summary>
        ///     Gets a component by package URL.
        /// </summary>
        /// <param name="purl">The package URL.</param>
        /// <returns>The component.</returns>
        public Component Get(string purl) => Model.Components[PackageUrl.Parse(purl).Key];

        /// <summary>
        ///     Adds a component to the model.
        /// </summary>
        /// <param name="purl">The package URL.</param>
        /// <param name="name">The name.</param>
        /// <returns>The component.</returns>
        private Component Add(string purl, string name)
        {
            var parsed = PackageUrl.Parse(purl);
            var component = new Component { Key = parsed.Key, Name = name, Purl = parsed.ToString(), Version = parsed.Version };
            Model.Components[component.Key] = component;
            return component;
        }

    }

    /// <summary>
    ///     Proves that a new component gets the data of the detector, unknown completeness and the provenance, and is
    ///     a direct dependency of the subject.
    /// </summary>
    [Fact]
    public void DetectorCombiner_Combine_NewComponent_AddedWithDataAndProvenance()
    {
        // Arrange
        var fixture = new Fixture();
        var detection = new SbomDetection
        {
            Components =
            [
                new SbomDetectedComponent
                {
                    Purl = "pkg:generic/zlib@1.3.1",
                    License = "Zlib",
                    Supplier = "Zlib Authors",
                    Description = "Compression",
                    Homepage = "https://zlib.net",
                },
            ],
        };

        // Act
        fixture.Combine(("vendor-list", detection));

        // Assert
        var component = fixture.Get("pkg:generic/zlib@1.3.1");
        Assert.Equal("zlib", component.Name);
        Assert.Equal("1.3.1", component.Version);
        Assert.Equal("Zlib", component.DeclaredLicense.ToString());
        Assert.Equal("Zlib Authors", component.Supplier?.Name);
        Assert.Equal("Compression", component.Description);
        Assert.Equal("https://zlib.net", component.Homepage);
        Assert.Equal(Completeness.Unknown, component.DependencyCompleteness);
        Assert.Equal("vendor-list", component.Properties[GenerationProperties.Detector]);
        Assert.Equal([fixture.Subject.Key + " -> pkg:generic/zlib@1.3.1"], fixture.Edges);
        Assert.Empty(fixture.Diagnostics.ToList());
    }

    /// <summary>
    ///     Proves identity by canonical purl: the same NuGet package in another letter case is one component, whose
    ///     kept data wins, whose gaps are filled and whose provenance lists both detectors sorted.
    /// </summary>
    [Fact]
    public void DetectorCombiner_Combine_SamePackageOtherCase_OneComponentKeptDataWinsGapsFilled()
    {
        // Arrange: the same package, with a different license and supplier and a description that the kept one lacks
        var fixture = new Fixture();
        var detection = new SbomDetection
        {
            Components =
            [
                new SbomDetectedComponent
                {
                    Purl = "pkg:nuget/KEPT.pkg@1.0.0.0",
                    License = "MIT",
                    Supplier = "Other Supplier",
                    Description = "From the detector",
                },
            ],
        };
        var count = fixture.Model.Components.Count;

        // Act
        fixture.Combine(("another", detection));

        // Assert: still one component for the package, kept values, filled gap, both detectors
        Assert.Equal(count, fixture.Model.Components.Count);
        var component = fixture.Get("pkg:nuget/Kept.Pkg@1.0.0");
        Assert.Equal("Apache-2.0", component.DeclaredLicense.ToString());
        Assert.Equal("Kept Supplier", component.Supplier?.Name);
        Assert.Equal("From the detector", component.Description);
        Assert.Equal("another,project-assets", component.Properties[GenerationProperties.Detector]);

        // Assert: each differing value is reported once as information, nothing is reported for the gap
        var findings = fixture.Diagnostics.ToList();
        var finding = Assert.Single(findings);
        Assert.Equal("SBM3027", finding.Code);
        Assert.Equal(SbomSeverity.Info, finding.Severity);
        Assert.Contains("license 'Apache-2.0' is kept, 'MIT'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("supplier 'Kept Supplier' is kept, 'Other Supplier'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that among plugins the earlier detector wins and the later one is only recorded as provenance.
    /// </summary>
    [Fact]
    public void DetectorCombiner_Combine_TwoPlugins_EarlierWins()
    {
        // Arrange
        var fixture = new Fixture();
        SbomDetection Detection(string license) => new()
        {
            Components = [new SbomDetectedComponent { Purl = "pkg:generic/lib@1.0", License = license }],
        };

        // Act
        fixture.Combine(("first", Detection("MIT")), ("second", Detection("BSD-3-Clause")));

        // Assert
        var component = fixture.Get("pkg:generic/lib@1.0");
        Assert.Equal("MIT", component.DeclaredLicense.ToString());
        Assert.Equal("first,second", component.Properties[GenerationProperties.Detector]);
        Assert.Equal("SBM3027", Assert.Single(fixture.Diagnostics.ToList()).Code);
    }

    /// <summary>
    ///     Proves that the edges are the union: direct components hang off the subject, the dependencies of a
    ///     component are added, and a component that nothing reaches is attached to the subject.
    /// </summary>
    [Fact]
    public void DetectorCombiner_Combine_Edges_UnionWithSubjectAttachment()
    {
        // Arrange: a root that depends on a leaf, the leaf marked not direct, and a stray not-direct component
        var fixture = new Fixture();
        var detection = new SbomDetection
        {
            Components =
            [
                new SbomDetectedComponent { Purl = "pkg:generic/root@1", DependsOn = ["pkg:generic/leaf@1", "pkg:nuget/Kept.Pkg@1.0.0"] },
                new SbomDetectedComponent { Purl = "pkg:generic/leaf@1", Direct = false },
                new SbomDetectedComponent { Purl = "pkg:generic/stray@1", Direct = false },
            ],
        };

        // Act
        fixture.Combine(("list", detection));

        // Assert: the subject reaches the root and the stray one, the root reaches the leaf and the standard component
        Assert.Equal(
            [
                "pkg:generic/root@1 -> pkg:generic/leaf@1",
                "pkg:generic/root@1 -> pkg:nuget/kept.pkg@1.0.0",
                "pkg:nuget/subject@1.0.0 -> pkg:generic/root@1",
                "pkg:nuget/subject@1.0.0 -> pkg:generic/stray@1",
            ],
            fixture.Edges.Order(StringComparer.Ordinal).ToList());
    }

    /// <summary>
    ///     Proves that a component without a valid package URL, a dependency that is no component, and a listing of
    ///     the subject itself are skipped, the first two with SBM3025.
    /// </summary>
    [Fact]
    public void DetectorCombiner_Combine_InvalidData_SkippedWithWarning()
    {
        // Arrange
        var fixture = new Fixture();
        var detection = new SbomDetection
        {
            Components =
            [
                new SbomDetectedComponent { Purl = "not a purl" },
                new SbomDetectedComponent { Purl = SubjectPurl, License = "MIT" },
                new SbomDetectedComponent { Purl = "pkg:generic/ok@1", DependsOn = ["pkg:generic/missing@1"] },
                new SbomDetectedComponent { Purl = "pkg:generic/ok@1" },
            ],
        };
        var before = fixture.Model.Components.Count;

        // Act
        fixture.Combine(("list", detection));

        // Assert: one new component, the subject is untouched, and SBM3025 is a warning
        Assert.Equal(before + 1, fixture.Model.Components.Count);
        Assert.False(fixture.Subject.Properties.ContainsKey(GenerationProperties.Detector));
        Assert.Equal(LicenseValue.NoAssertion, fixture.Subject.DeclaredLicense);
        var finding = Assert.Single(fixture.Diagnostics.ToList());
        Assert.Equal("SBM3025", finding.Code);
        Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Assert.Equal(["pkg:nuget/subject@1.0.0 -> pkg:generic/ok@1"], fixture.Edges);
    }

    /// <summary>
    ///     Proves that a license that is not valid, or that refers to a license text, is ignored.
    /// </summary>
    [Theory]
    [InlineData("not a license ((")]
    [InlineData("LicenseRef-Custom")]
    public void DetectorCombiner_Combine_UnusableLicense_Ignored(string license)
    {
        // Arrange
        var fixture = new Fixture();
        var detection = new SbomDetection { Components = [new SbomDetectedComponent { Purl = "pkg:generic/lib@1", License = license }] };

        // Act
        fixture.Combine(("list", detection));

        // Assert
        Assert.Equal(LicenseValue.NoAssertion, fixture.Get("pkg:generic/lib@1").DeclaredLicense);
    }

    /// <summary>
    ///     Proves that an edge can name a component that a later detector reports: the edges are resolved after the
    ///     components of every detection are in the model.
    /// </summary>
    [Fact]
    public void DetectorCombiner_Combine_EdgeToComponentOfLaterDetector_Kept()
    {
        // Arrange: detector A lists a component that depends on b, which only detector B reports
        var fixture = new Fixture();
        var first = new SbomDetection { Components = [new SbomDetectedComponent { Purl = "pkg:generic/a@1", DependsOn = ["pkg:generic/b@1"] }] };
        var second = new SbomDetection { Components = [new SbomDetectedComponent { Purl = "pkg:generic/b@1", Direct = false }] };

        // Act
        fixture.Combine(("first", first), ("second", second));

        // Assert: the edge a -> b exists, and b is reached through it instead of hanging off the subject
        Assert.Contains("pkg:generic/a@1 -> pkg:generic/b@1", fixture.Edges);
        Assert.DoesNotContain(fixture.Edges, e => e.EndsWith("-> pkg:generic/b@1", StringComparison.Ordinal) && e.StartsWith(fixture.Subject.Key, StringComparison.Ordinal));
        Assert.DoesNotContain(fixture.Diagnostics.ToList(), d => d.Code == "SBM3025");
    }

    /// <summary>
    ///     Proves that a version spelling that differs from the kept one (the purl key collapses equivalent NuGet
    ///     spellings) keeps the first value and is reported as SBM3027, like the other facts.
    /// </summary>
    [Fact]
    public void DetectorCombiner_Combine_VersionSpellingDiffers_KeepsFirstAndReports()
    {
        // Arrange: the same package with an explicit version of another spelling
        var fixture = new Fixture();
        var detection = new SbomDetection { Components = [new SbomDetectedComponent { Purl = "pkg:nuget/Kept.Pkg@1.0.0", Version = "1.0.0.0" }] };

        // Act
        fixture.Combine(("another", detection));

        // Assert
        Assert.Equal("1.0.0", fixture.Get("pkg:nuget/Kept.Pkg@1.0.0").Version);
        var finding = Assert.Single(fixture.Diagnostics.ToList());
        Assert.Equal("SBM3027", finding.Code);
        Assert.Contains("version '1.0.0' is kept, '1.0.0.0'", finding.Message, StringComparison.Ordinal);
    }
}
