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

using System.Text.Json;
using System.Text.RegularExpressions;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of the merge of the SBOM that a library carries into the SBOM of the package that consumes it
///     (decisions D32 and D63): a library with real runtime dependencies, one of them transitive, is packed with its
///     SBOMs, and a tool that consumes it is packed from the local feed.
/// </summary>
public partial class EmbeddedMergeTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     Gets the expression that finds the digits of a year in a provenance entry (source generated).
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex("20[0-9]{2}-[0-9]{2}-[0-9]{2}")]
    private static partial Regex Date();

    /// <summary>
    ///     Proves that a package that consumes a library with real runtime dependencies gets, from the SBOM that the
    ///     library carries, the dependency graph (two direct dependencies and a transitive one), the completeness that
    ///     the library states, the supplier that the library states with the source <c>embedded-sbom</c>, and a
    ///     provenance entry that names the format, the path and the stable identity of the library's SBOM and holds no
    ///     time.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConsumerOfLibraryWithRuntimeDependencies_MergesGraphCompletenessSupplierAndProvenance()
    {
        // Arrange: pack the three libraries into one feed with a version that no earlier run used, then the consumer
        var version = $"1.0.0-merge.{Guid.NewGuid():N}";
        using var libraries = PackageTestHarness.Prepare("EmbeddedMerge");
        foreach (var project in new[] { "Contoso.Primitives", "Contoso.Formatting", "Contoso.Widgets" })
        {
            libraries.Pack($"{project}/{project}.csproj", $"-p:Version={version}", FixedTimestamp).Succeeded();
        }

        using var consumer = PackageTestHarness.Prepare("EmbeddedMergeConsumer", libraries.PackageFolder);
        var project2 = consumer.PathOf("Contoso.Console.csproj");
        File.WriteAllText(project2, File.ReadAllText(project2).Replace("Include=\"Contoso.Widgets\" Version=\"1.0.0\"", $"Include=\"Contoso.Widgets\" Version=\"{version}\"", StringComparison.Ordinal));

        // Act
        consumer.Pack("Contoso.Console.csproj", "-p:Version=1.0.0", FixedTimestamp).Succeeded();

        // Assert: the library states its own completeness and its stable identity in the SBOM that it carries
        using var library = PackageTestHarness.CycloneDx(libraries.OnlyPackage("Contoso.Widgets.*.nupkg"));
        var libraryIdentity = SbomJson.Text(library.RootElement, "serialNumber")!;
        Assert.StartsWith("urn:uuid:", libraryIdentity, StringComparison.Ordinal);

        // Assert: the merged graph has the two direct dependencies of the library and the transitive one beneath them
        var package = consumer.OnlyPackage("Contoso.Console.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        string Ref(string name) => SbomJson.Text(SbomJson.Find(cyclonedx, name) ?? SbomJson.Subject(cyclonedx), "bom-ref")!;
        var dependsOn = cyclonedx.RootElement.GetProperty("dependencies").EnumerateArray()
            .ToDictionary(d => SbomJson.Text(d, "ref")!, d => d.TryGetProperty("dependsOn", out var list) ? list.EnumerateArray().Select(e => e.GetString()!).ToList() : []);
        Assert.Contains(Ref("Contoso.Widgets"), dependsOn[Ref("Contoso.Console")]);
        Assert.Equal(
            new[] { Ref("Contoso.Formatting"), Ref("Newtonsoft.Json") }.Order(StringComparer.Ordinal),
            dependsOn[Ref("Contoso.Widgets")].Order(StringComparer.Ordinal));
        Assert.Equal([Ref("Contoso.Primitives")], dependsOn[Ref("Contoso.Formatting")]);

        // Assert: the completeness that the library states is carried: the dependencies and the assemblies of every
        // library that carries an SBOM are complete, and Newtonsoft.Json, which carries none, stays unknown
        var complete = cyclonedx.RootElement.GetProperty("compositions").EnumerateArray()
            .Where(c => SbomJson.Text(c, "aggregate") == "complete")
            .ToList();
        List<string> Listed(string member) =>
            [.. complete.Where(c => c.TryGetProperty(member, out _)).SelectMany(c => c.GetProperty(member).EnumerateArray().Select(e => e.GetString()!))];
        foreach (var name in new[] { "Contoso.Widgets", "Contoso.Formatting", "Contoso.Primitives" })
        {
            Assert.Contains(Ref(name), Listed("dependencies"));
            Assert.Contains(Ref(name), Listed("assemblies"));
        }

        Assert.DoesNotContain(Ref("Newtonsoft.Json"), Listed("assemblies"));

        // Assert: the supplier that the library states replaces the one inferred from the authors, and says where it came from
        var widgets = SbomJson.Find(cyclonedx, "Contoso.Widgets")!.Value;
        Assert.Equal("Contoso Ltd.", SbomJson.Text(widgets.GetProperty("supplier"), "name"));
        Assert.Equal("embedded-sbom", Property(widgets, "sbommark:supplierSource"));
        var json = SbomJson.Find(cyclonedx, "Newtonsoft.Json")!.Value;
        Assert.Equal("inferred", Property(json, "sbommark:supplierSource"));

        // Assert: the provenance names the format, the path and the stable identity, and holds no time
        var source = Property(widgets, "sbommark:sourceSbom")!;
        Assert.Equal($"pkg:nuget/Contoso.Widgets@{version} cyclonedx-1.6 _manifest/cyclonedx_1.6/manifest.cdx.json {libraryIdentity}", source);
        Assert.DoesNotMatch(Date(), source);
        Assert.Equal("embedded-sbom,project-assets", Property(widgets, "sbommark:detector"));
        Assert.StartsWith($"pkg:nuget/Contoso.Widgets@{version} cyclonedx-1.6 ", Property(json, "sbommark:sourceSbom"), StringComparison.Ordinal);

        // Assert: the SPDX document carries the same statements as package comment lines
        using var spdx = JsonDocument.Parse(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry));
        var comment = spdx.RootElement.GetProperty("packages").EnumerateArray()
            .Single(p => SbomJson.Text(p, "name") == "Contoso.Widgets")
            .GetProperty("comment").GetString()!.Split('\n');
        Assert.Contains("sbommark:supplierSource=embedded-sbom", comment);

        // Assert: SPDX states completeness with relationships (DEPENDS_ON NONE for a known-empty list, DEPENDS_ON
        // NOASSERTION for a list that is not stated complete), so the three libraries carry no NOASSERTION and the leaf
        // library is known-empty; SPDX has no statement for the contents (the assemblies) of a component
        var packages = spdx.RootElement.GetProperty("packages").EnumerateArray().ToList();
        string SpdxId(string name) => SbomJson.Text(packages.Single(p => SbomJson.Text(p, "name") == name), "SPDXID")!;
        var relationships = spdx.RootElement.GetProperty("relationships").EnumerateArray().ToList();
        bool Has(string name, string target) => relationships.Any(r =>
            SbomJson.Text(r, "spdxElementId") == SpdxId(name) &&
            SbomJson.Text(r, "relationshipType") == "DEPENDS_ON" &&
            SbomJson.Text(r, "relatedSpdxElement") == target);
        foreach (var name in new[] { "Contoso.Widgets", "Contoso.Formatting", "Contoso.Primitives" })
        {
            Assert.False(Has(name, "NOASSERTION"), name + " must not be written as not stated complete");
        }

        Assert.True(Has("Contoso.Primitives", "NONE"));
        Assert.True(Has("Contoso.Widgets", SpdxId("Contoso.Formatting")));
        Assert.True(Has("Contoso.Widgets", SpdxId("Newtonsoft.Json")));
        Assert.True(Has("Contoso.Formatting", SpdxId("Contoso.Primitives")));
        Assert.Contains(comment, line => line.StartsWith($"sbommark:sourceSbom=pkg:nuget/Contoso.Widgets@{version} spdx-2.3 ", StringComparison.Ordinal) || line.StartsWith($"sbommark:sourceSbom=pkg:nuget/Contoso.Widgets@{version} cyclonedx-1.6 ", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a library that the same release publishes, consumed as a restored package from a local feed, carries
    ///     the concluded license that the SBOM of the library states for itself (an AND expression, as it is), with the
    ///     source <c>embedded-sbom</c>, when the consumer lists it in <c>SbomMarkPublishedProjects</c>; and that without the
    ///     list the concluded license of an embedded SBOM is never copied (decision D23), and a conclusion of the consumer
    ///     wins and removes the marker (decision D68, 0.1.6).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SamePackageSibling_ListedAsPublished_CarriesConcludedLicenseOfItsSbom()
    {
        // Arrange: pack the three libraries into one feed, Contoso.Widgets with a conclusion of its own
        var version = $"1.0.0-concluded.{Guid.NewGuid():N}";
        using var libraries = PackageTestHarness.Prepare("EmbeddedMerge");
        foreach (var project in new[] { "Contoso.Primitives", "Contoso.Formatting", "Contoso.Widgets" })
        {
            libraries.Pack($"{project}/{project}.csproj", $"-p:Version={version}", FixedTimestamp, "-p:WidgetsConcluded=true").Succeeded();
        }

        void PackConsumer(FixtureWorkspace consumer, params string[] arguments)
        {
            var project = consumer.PathOf("Contoso.Console.csproj");
            File.WriteAllText(project, File.ReadAllText(project).Replace("Include=\"Contoso.Widgets\" Version=\"1.0.0\"", $"Include=\"Contoso.Widgets\" Version=\"{version}\"", StringComparison.Ordinal));
            consumer.Pack("Contoso.Console.csproj", ["-p:Version=1.0.0", FixedTimestamp, .. arguments]).Succeeded();
        }

        // Act: the consumer lists the library as published, does not list it, and lists it while concluding it itself
        using var listed = PackageTestHarness.Prepare("EmbeddedMergeConsumer", libraries.PackageFolder);
        PackConsumer(listed, "-p:SbomMarkPublishedProjects=Contoso.Widgets");
        using var unlisted = PackageTestHarness.Prepare("EmbeddedMergeConsumer", libraries.PackageFolder);
        PackConsumer(unlisted);
        using var decorated = PackageTestHarness.Prepare("EmbeddedMergeConsumer", libraries.PackageFolder);
        File.WriteAllText(
            decorated.PathOf("consumer-decoration.yaml"),
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Contoso.Widgets }\n    concluded-license: ISC\n");
        PackConsumer(decorated, "-p:SbomMarkPublishedProjects=Contoso.Widgets", "-p:SbomMarkDecorationFile=consumer-decoration.yaml");

        // Assert: listed, the conclusion of the library's SBOM is carried with its marker, in both formats
        var package = listed.OnlyPackage("Contoso.Console.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var widgets = SbomJson.Find(cyclonedx, "Contoso.Widgets")!.Value;
        Assert.Equal(["MIT", "Apache-2.0"], SbomJson.Concluded(widgets));
        Assert.Equal("embedded-sbom", Property(widgets, "sbommark:concludedSource"));
        using var spdx = JsonDocument.Parse(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry));
        var spdxWidgets = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => SbomJson.Text(p, "name") == "Contoso.Widgets");
        Assert.Equal("MIT AND Apache-2.0", SbomJson.Text(spdxWidgets, "licenseConcluded"));
        Assert.Contains("sbommark:concludedSource=embedded-sbom", spdxWidgets.GetProperty("comment").GetString()!.Split('\n'));

        // Assert: a dependency of the library that the consumer did not list carries nothing from the library's SBOM
        Assert.Null(Property(SbomJson.Find(cyclonedx, "Contoso.Formatting")!.Value, "sbommark:concludedSource"));

        // Assert: not listed, the concluded license of an embedded SBOM is never copied
        using var plain = PackageTestHarness.CycloneDx(unlisted.OnlyPackage("Contoso.Console.*.nupkg"));
        var plainWidgets = SbomJson.Find(plain, "Contoso.Widgets")!.Value;
        Assert.Empty(SbomJson.Concluded(plainWidgets));
        Assert.Null(Property(plainWidgets, "sbommark:concludedSource"));

        // Assert: the consumer's own conclusion wins and takes the marker with it
        using var winner = PackageTestHarness.CycloneDx(decorated.OnlyPackage("Contoso.Console.*.nupkg"));
        var winnerWidgets = SbomJson.Find(winner, "Contoso.Widgets")!.Value;
        Assert.Equal(["ISC"], SbomJson.Concluded(winnerWidgets));
        Assert.Null(Property(winnerWidgets, "sbommark:concludedSource"));
    }

    /// <summary>
    ///     Reads a <c>sbommark:*</c> property of a CycloneDX component.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value, or null when the component has no such property.</returns>
    private static string? Property(JsonElement component, string name) =>
        component.TryGetProperty("properties", out var properties)
            ? properties.EnumerateArray().Where(p => SbomJson.Text(p, "name") == name).Select(p => SbomJson.Text(p, "value")).FirstOrDefault()
            : null;
}
