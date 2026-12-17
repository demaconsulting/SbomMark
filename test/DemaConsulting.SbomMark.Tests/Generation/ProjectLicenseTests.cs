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
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Tests of the licenses of the projects of the same build (decision D68): a project reference that is published in
///     the same release, whether the package depends on it or the package bundles it, has the license of its own
///     project, never the license of the package that is built; a project that ships inside the package and is
///     published nowhere else keeps the license of the package (decision D28).
/// </summary>
public class ProjectLicenseTests
{
    /// <summary>
    ///     The license of the packages that the tests build: different from the license of every sibling, so that an
    ///     inherited license shows.
    /// </summary>
    private const string SubjectLicense = "BSD-3-Clause";

    /// <summary>
    ///     The text of the license file of a sibling, with the line endings of a Windows checkout.
    /// </summary>
    private const string FileText = "Data License\r\n\r\nUse the data.\r\n";

    /// <summary>
    ///     Proves that two siblings of one build that the library references as projects, and that have different
    ///     licenses, each carry their own license, as an expression and as a license file, and neither carries the
    ///     license of the library (the failure that this decision fixes).
    /// </summary>
    [Fact]
    public void ProjectLicense_PackableSiblingsWithDifferentLicenses_EachCarriesItsOwn()
    {
        // Arrange: a library that depends on three sibling packages of its build, restored as projects
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var file = WriteLicenseFile(fixture);

        // Act
        var result = Generate(
            fixture,
            package,
            assets,
            [
                new SbomProjectLicense { Name = "Contoso.Core", License = "MIT" },
                new SbomProjectLicense { Name = "Contoso.Data", License = "Apache-2.0" },
                new SbomProjectLicense { Name = "Contoso.Files", LicenseFile = file },
            ]);
        var model = ModelOf(result);

        // Assert: the expressions are declared and concluded as first-party, each its own
        var core = Find(model, "Contoso.Core");
        Assert.Equal("MIT", core.DeclaredLicense.ToString());
        Assert.Equal("MIT", core.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.FirstParty, core.ConcludedProvenance);
        var data = Find(model, "Contoso.Data");
        Assert.Equal("Apache-2.0", data.DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0", data.ConcludedLicense.ToString());

        // Assert: a license file is the text of the sibling as a LicenseRef, not concluded without a review
        var files = Find(model, "Contoso.Files");
        var id = files.DeclaredLicense.ToString();
        Assert.StartsWith("LicenseRef-sbommark-Contoso.Files-", id, StringComparison.Ordinal);
        Assert.Equal("Data License\n\nUse the data.\n", model.ExtractedLicenses[id].Text);
        Assert.Equal(LicenseValue.NoAssertion, files.ConcludedLicense);

        // Assert: the license of the library is its own
        Assert.Equal(SubjectLicense, SubjectOf(model).DeclaredLicense.ToString());
        Assert.DoesNotContain(model.Components.Values.Where(c => c.Name.StartsWith("Contoso.", StringComparison.Ordinal)),
            c => c.DeclaredLicense.ToString() == SubjectLicense);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3004" or "SBM3015" or "SBM1104");
    }

    /// <summary>
    ///     Proves that two siblings of one build that the library consumes as restored packages (built into a local feed
    ///     in the same run) each carry the license of their own package, as an expression and as a license file: the
    ///     package path reads the nuspec of the restored package, so it never took the license of the library.
    /// </summary>
    [Fact]
    public void ProjectLicense_SamePackageSiblingsWithDifferentLicenses_EachCarriesItsOwn()
    {
        // Arrange: the siblings are restored packages with licenses of their own
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage(
            "Contoso.Core",
            "1.0.0",
            "<authors>Contoso</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]> { ["lib/net10.0/Contoso.Core.dll"] = PackageFixture.Binary("core") });
        fixture.AddCachedPackage(
            "Contoso.Files",
            "1.0.0",
            "<authors>Contoso</authors><license type=\"file\">LICENSE.md</license>",
            new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Contoso.Files.dll"] = PackageFixture.Binary("files"),
                ["LICENSE.md"] = PackageFixture.Text(FileText),
            });
        var assets = fixture.Assets("Fixture.Lib")
            .Package("Contoso.Core", "1.0.0", ["lib/net10.0/Contoso.Core.dll"], direct: true)
            .Package("Contoso.Files", "1.0.0", ["lib/net10.0/Contoso.Files.dll", "LICENSE.md"], direct: true)
            .Write();
        var package = WriteLibrary(fixture, new Dictionary<string, string> { ["Contoso.Core"] = "[1.0.0, )", ["Contoso.Files"] = "[1.0.0, )" });

        // Act
        var model = ModelOf(Generate(fixture, package, assets, []));

        // Assert: each sibling has the license of its package
        Assert.Equal("MIT", Find(model, "Contoso.Core").DeclaredLicense.ToString());
        var id = Find(model, "Contoso.Files").DeclaredLicense.ToString();
        Assert.StartsWith("LicenseRef-sbommark-Contoso.Files-", id, StringComparison.Ordinal);
        Assert.Equal("Data License\n\nUse the data.\n", model.ExtractedLicenses[id].Text);
        Assert.Equal(SubjectLicense, SubjectOf(model).DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that a sibling project that a tool bundles and the build publishes carries its own license, as an
    ///     expression and as a license file, while the tool declares another license.
    /// </summary>
    [Fact]
    public void ProjectLicense_BundledPublishedSiblingInTool_CarriesItsOwnLicense()
    {
        // Arrange: Fixture.Core is bundled in the tool (MIT) and published as a package with its own license
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var file = WriteLicenseFile(fixture);

        // Act: once with an expression, once with a license file
        var expression = ModelOf(GenerateTool(package, assets, fixture, [new SbomProjectLicense { Name = "Fixture.Core", License = "Apache-2.0" }]));
        var license = ModelOf(GenerateTool(package, assets, fixture, [new SbomProjectLicense { Name = "Fixture.Core", LicenseFile = file }]));

        // Assert: the sibling has the license of its project, the tool its own
        var core = Find(expression, "Fixture.Core");
        Assert.StartsWith("pkg:nuget/Fixture.Core@", core.Purl, StringComparison.Ordinal);
        Assert.Equal("Apache-2.0", core.DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0", core.ConcludedLicense.ToString());
        Assert.Equal("MIT", SubjectOf(expression).DeclaredLicense.ToString());
        Assert.StartsWith("LicenseRef-sbommark-Fixture.Core-", Find(license, "Fixture.Core").DeclaredLicense.ToString(), StringComparison.Ordinal);
        Assert.Equal("MIT", SubjectOf(license).DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that an internal project that the package bundles and that is published nowhere else keeps the license
    ///     of the package (decision D28), and that a license that the caller states for it wins.
    /// </summary>
    [Fact]
    public void ProjectLicense_BundledInternalProject_KeepsPackageLicense()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);

        // Act: without a project license, then with one for the internal project
        var inherited = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
        }));
        var stated = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            ProjectLicenses = [new SbomProjectLicense { Name = "Fixture.Core", License = "Apache-2.0" }],
            Timestamp = Timestamp,
        }));

        // Assert
        var core = Find(inherited, "Fixture.Core");
        Assert.StartsWith("pkg:generic/Fixture.Core@", core.Purl, StringComparison.Ordinal);
        Assert.Equal("MIT", core.DeclaredLicense.ToString());
        Assert.Equal("MIT", core.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.FirstParty, core.ConcludedProvenance);
        Assert.Equal("Apache-2.0", Find(stated, "Fixture.Core").DeclaredLicense.ToString());
    }

    /// <summary>
    ///     Proves that a published sibling for which the caller states no license has no license (NOASSERTION) and is
    ///     reported (SBM3004), never given the license of the package.
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingWithoutProjectLicense_NoAssertionAndSbm3004()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);

        // Act: only one of the three siblings has a license
        var result = Generate(fixture, package, assets, [new SbomProjectLicense { Name = "Contoso.Core", License = "MIT" }]);
        var model = ModelOf(result);

        // Assert: the other two are not asserted and reported by name
        Assert.Equal("MIT", Find(model, "Contoso.Core").DeclaredLicense.ToString());
        foreach (var name in new[] { "Contoso.Data", "Contoso.Files" })
        {
            var sibling = Find(model, name);
            Assert.Equal(LicenseValue.NoAssertion, sibling.DeclaredLicense);
            Assert.Equal(LicenseValue.NoAssertion, sibling.ConcludedLicense);
            Assert.Contains(result.Diagnostics, d => d.Code == "SBM3004" && d.Message.Contains(name, StringComparison.Ordinal));
        }

        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3004" && d.Message.Contains("Contoso.Core", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a license file that cannot be read gives NOASSERTION, SBM3015 and SBM3004, and that an empty file
    ///     is the same.
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingLicenseFileMissing_NoAssertion()
    {
        // Arrange: one file does not exist, one is empty
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var empty = Path.Join(fixture.Root, "empty.md");
        File.WriteAllText(empty, "  \n");

        // Act
        var result = Generate(
            fixture,
            package,
            assets,
            [
                new SbomProjectLicense { Name = "Contoso.Data", LicenseFile = Path.Join(fixture.Root, "missing.md") },
                new SbomProjectLicense { Name = "Contoso.Files", LicenseFile = empty },
            ]);
        var model = ModelOf(result);

        // Assert
        Assert.Equal(LicenseValue.NoAssertion, Find(model, "Contoso.Data").DeclaredLicense);
        Assert.Equal(LicenseValue.NoAssertion, Find(model, "Contoso.Files").DeclaredLicense);
        var unreadable = Assert.Single(result.Diagnostics, d => d.Code == "SBM3015");
        Assert.Contains("Contoso.Data", unreadable.Message, StringComparison.Ordinal);
        Assert.Contains("Contoso.Files", unreadable.Message, StringComparison.Ordinal);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3004" && d.Message.Contains("Contoso.Data", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a license expression that is not valid, and a <c>LicenseRef-</c> that needs a text, are reported
    ///     (SBM1104) and give NOASSERTION.
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingInvalidExpression_NoAssertionAndSbm1104()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);

        // Act
        var result = Generate(
            fixture,
            package,
            assets,
            [
                new SbomProjectLicense { Name = "Contoso.Core", License = "MIT AND" },
                new SbomProjectLicense { Name = "Contoso.Data", License = "LicenseRef-Mine" },
            ]);
        var model = ModelOf(result);

        // Assert
        Assert.Equal(LicenseValue.NoAssertion, Find(model, "Contoso.Core").DeclaredLicense);
        Assert.Equal(LicenseValue.NoAssertion, Find(model, "Contoso.Data").DeclaredLicense);
        var invalid = Assert.Single(result.Diagnostics, d => d.Code == "SBM1104");
        Assert.Contains("Contoso.Core", invalid.Message, StringComparison.Ordinal);
        Assert.Contains("Contoso.Data", invalid.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a reviewed conclusion concludes the license of a sibling that declares a license file, as it
    ///     concludes the license of a package, with the provenance review.
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingLicenseFile_ConcludedByReviewedConclusion()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var file = WriteLicenseFile(fixture);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            ProjectLicenses = [new SbomProjectLicense { Name = "Contoso.Files", LicenseFile = file }],
            LicenseConclusions =
            [
                new SbomLicenseConclusion { PackageId = "Contoso.Files", License = "CC-BY-4.0", Reason = "Reviewed the license file of the project." },
            ],
            Timestamp = Timestamp,
        });

        // Assert
        var files = Find(ModelOf(result), "Contoso.Files");
        Assert.StartsWith("LicenseRef-sbommark-Contoso.Files-", files.DeclaredLicense.ToString(), StringComparison.Ordinal);
        Assert.Equal("CC-BY-4.0", files.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Reviewed, files.ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that an entry is found by its name or its alias, ignoring letter case, that the names are tried in the
    ///     order given, and that an entry that names another project is not found.
    /// </summary>
    [Fact]
    public void ProjectLicense_FindProjectLicense_NameOrAliasIgnoringCase()
    {
        // Arrange
        var byName = new SbomProjectLicense { Name = "Contoso.Core", License = "MIT" };
        var byAlias = new SbomProjectLicense { Name = "Contoso.Package", Alias = "Contoso.Other", License = "Apache-2.0" };
        IReadOnlyList<SbomProjectLicense> entries = [byName, byAlias];

        // Act and assert
        Assert.Same(byName, LicenseResolver.FindProjectLicense(entries, ["contoso.CORE"]));
        Assert.Same(byAlias, LicenseResolver.FindProjectLicense(entries, ["CONTOSO.OTHER"]));
        Assert.Same(byAlias, LicenseResolver.FindProjectLicense(entries, ["Missing", "contoso.package"]));
        Assert.Null(LicenseResolver.FindProjectLicense(entries, ["Missing"]));
        Assert.Null(LicenseResolver.FindProjectLicense([], ["Contoso.Core"]));
    }

    /// <summary>
    ///     Proves that the resolver reads the license of a project: an expression is declared and concluded as
    ///     first-party, a license file is declared and not concluded, a file larger than the limit is unreadable, and no
    ///     entry is unresolved.
    /// </summary>
    [Fact]
    public void ProjectLicense_ResolveProject_ExpressionFileOrNothing()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var model = new SbomModel();
        var diagnostics = new DiagnosticList();
        var resolver = new LicenseResolver(model, diagnostics);
        var file = WriteLicenseFile(fixture);
        var large = Path.Join(fixture.Root, "large.md");
        File.WriteAllText(large, new string('x', (int)PayloadReader.MaxTextBytes + 1));

        // Act
        var expression = resolver.ResolveProject("Contoso.Core", new SbomProjectLicense { Name = "Contoso.Core", License = " MIT " });
        var text = resolver.ResolveProject("Contoso.Files", new SbomProjectLicense { Name = "Contoso.Files", LicenseFile = file });
        var tooLarge = resolver.ResolveProject("Contoso.Large", new SbomProjectLicense { Name = "Contoso.Large", LicenseFile = large });
        var nothing = resolver.ResolveProject("Contoso.None", null);

        // Assert
        Assert.Equal("MIT", expression.Declared.ToString());
        Assert.Equal("MIT", expression.Concluded.ToString());
        Assert.Equal(LicenseProvenance.FirstParty, expression.Provenance);
        Assert.False(expression.Unresolved);
        Assert.True(text.Declared.IsExpression);
        Assert.Equal(LicenseValue.NoAssertion, text.Concluded);
        Assert.False(text.Unresolved);
        Assert.Single(model.ExtractedLicenses);
        Assert.True(tooLarge.Unresolved);
        Assert.True(nothing.Unresolved);
        Assert.Equal(["SBM3015"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Writes the license file of a sibling.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The path of the file.</returns>
    private static string WriteLicenseFile(PackageFixture fixture)
    {
        var path = Path.Join(fixture.Root, "PACKAGE-LICENSE.md");
        File.WriteAllText(path, FileText);
        return path;
    }

    /// <summary>
    ///     Writes the library that the sibling tests build: it declares the license <see cref="SubjectLicense"/> and the
    ///     given dependencies.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="dependencies">The dependencies as id to version range.</param>
    /// <returns>The path of the package.</returns>
    private static string WriteLibrary(PackageFixture fixture, Dictionary<string, string> dependencies) =>
        fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec(
                "Fixture.Lib",
                "1.0.0",
                $"<authors>DEMA Consulting</authors><license type=\"expression\">{SubjectLicense}</license>",
                dependencies),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");

    /// <summary>
    ///     Creates the library whose restore data lists three sibling projects of the same build, each with the
    ///     dependency that the nuspec declares for it, as the package of a project with project references has.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The package path and the assets path.</returns>
    private static (string Package, string Assets) LibraryWithSiblings(PackageFixture fixture)
    {
        var assets = fixture.Assets("Fixture.Lib")
            .Project("Contoso.Core", "1.0.0", ["Contoso.Core.dll"])
            .Project("Contoso.Data", "1.0.0", ["Contoso.Data.dll"])
            .Project("Contoso.Files", "1.0.0", ["Contoso.Files.dll"])
            .Write();
        var package = WriteLibrary(
            fixture,
            new Dictionary<string, string>
            {
                ["Contoso.Core"] = "[1.0.0, )",
                ["Contoso.Data"] = "[1.0.0, )",
                ["Contoso.Files"] = "[1.0.0, )",
            });
        return (package, assets);
    }

    /// <summary>
    ///     Generates the SBOM of a package with project licenses.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="package">The package path.</param>
    /// <param name="assets">The assets path.</param>
    /// <param name="licenses">The project licenses.</param>
    /// <returns>The result.</returns>
    private static SbomGenerationResult Generate(PackageFixture fixture, string package, string assets, IReadOnlyList<SbomProjectLicense> licenses) =>
        SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            ProjectLicenses = licenses,
            Timestamp = Timestamp,
        });

    /// <summary>
    ///     Generates the SBOM of the tool that bundles <c>Fixture.Core</c>, published in the same release.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <param name="assets">The assets path.</param>
    /// <param name="fixture">The fixture.</param>
    /// <param name="licenses">The project licenses.</param>
    /// <returns>The result.</returns>
    private static SbomGenerationResult GenerateTool(string package, string assets, PackageFixture fixture, IReadOnlyList<SbomProjectLicense> licenses) =>
        SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            PublishedProjects = ["Fixture.Core"],
            ProjectLicenses = licenses,
            Timestamp = Timestamp,
        });
}
