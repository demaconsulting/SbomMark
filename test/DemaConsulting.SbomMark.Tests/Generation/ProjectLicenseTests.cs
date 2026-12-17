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
using static DemaConsulting.SbomMark.Tests.Generation.EmbeddedSbomScenarios;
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
    ///     Parses a decoration of a sibling project, as the caller loads it with the variables of the sibling.
    /// </summary>
    /// <param name="body">The decoration without its schema line.</param>
    /// <param name="variables">The variables of the sibling, or null for none.</param>
    /// <returns>The decoration.</returns>
    private static SbomDecoration SiblingDecoration(string body, IReadOnlyDictionary<string, string>? variables = null) =>
        SbomDecoration.Parse("schema: sbommark-decoration/1\n" + body, "sibling.yaml", variables);

    /// <summary>
    ///     Gets the decoration in which a sibling concludes its own license.
    /// </summary>
    /// <param name="name">The name of the sibling.</param>
    /// <param name="license">The concluded expression.</param>
    /// <returns>The decoration.</returns>
    private static SbomDecoration Concludes(string name, string license) =>
        SiblingDecoration($"overrides:\n  - match: {{ name: {name} }}\n    concluded-license: \"{license}\"\n");

    /// <summary>
    ///     Proves that a sibling that concludes its own license in its own decoration carries that conclusion into the
    ///     SBOM of the library that depends on it, as an AND expression, with the provenance of a decoration and the
    ///     marker of the source, and that the library and a sibling without a conclusion are unchanged (decision D68).
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingConcludedByOwnDecoration_AndExpression_Carried()
    {
        // Arrange: Contoso.Core declares MIT and concludes "MIT AND OFL-1.1-RFN" itself; Contoso.Data concludes nothing
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);

        // Act
        var model = ModelOf(Generate(
            fixture,
            package,
            assets,
            [
                new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [Concludes("Contoso.Core", "MIT AND OFL-1.1-RFN")] },
                new SbomProjectLicense { Name = "Contoso.Data", License = "Apache-2.0" },
            ]));

        // Assert: the declared license is the project's own, the conclusion is the one of its decoration
        var core = Find(model, "Contoso.Core");
        Assert.Equal("MIT", core.DeclaredLicense.ToString());
        Assert.Equal("MIT AND OFL-1.1-RFN", core.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, core.ConcludedProvenance);
        Assert.Equal("sibling-decoration", core.Properties["sbommark:concludedSource"]);

        // Assert: a sibling without a conclusion keeps the first-party conclusion and no marker, and the library is its own
        var data = Find(model, "Contoso.Data");
        Assert.Equal("Apache-2.0", data.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.FirstParty, data.ConcludedProvenance);
        Assert.False(data.Properties.ContainsKey("sbommark:concludedSource"));
        Assert.Equal(SubjectLicense, SubjectOf(model).DeclaredLicense.ToString());
        Assert.False(SubjectOf(model).Properties.ContainsKey("sbommark:concludedSource"));
    }

    /// <summary>
    ///     Proves that a sibling that declares a license file, and so is never concluded by the build itself, is
    ///     concluded by an AND expression of its own decoration, with the text of its license file as a declared
    ///     <c>LicenseRef-</c> (the case that needed a hash-keyed override in the SBOM of the consumer).
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingLicenseFileRoot_ConcludedByAndExpression_Carried()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var file = WriteLicenseFile(fixture);

        // Act
        var model = ModelOf(Generate(
            fixture,
            package,
            assets,
            [new SbomProjectLicense { Name = "Contoso.Files", LicenseFile = file, Decorations = [Concludes("Contoso.Files", "MIT AND CC-BY-4.0")] }]));

        // Assert
        var files = Find(model, "Contoso.Files");
        Assert.StartsWith("LicenseRef-sbommark-Contoso.Files-", files.DeclaredLicense.ToString(), StringComparison.Ordinal);
        Assert.Equal("MIT AND CC-BY-4.0", files.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, files.ConcludedProvenance);
        Assert.Equal("sibling-decoration", files.Properties["sbommark:concludedSource"]);
        Assert.Single(model.ExtractedLicenses);
    }

    /// <summary>
    ///     Proves that a sibling that concludes the exact <c>LicenseRef-</c> of its own license file has that conclusion
    ///     carried, with the license text once in the model: the text is the one of the file that the sibling declares.
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingLicenseFileRoot_ConcludedByOwnLicenseRef_Carried()
    {
        // Arrange: the id that the file text gives (the hash is of the text with LF line endings)
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var file = WriteLicenseFile(fixture);
        var id = LicenseResolver.LicenseRefId("Contoso.Files", "Data License\n\nUse the data.\n");

        // Act
        var model = ModelOf(Generate(
            fixture,
            package,
            assets,
            [new SbomProjectLicense { Name = "Contoso.Files", LicenseFile = file, Decorations = [Concludes("Contoso.Files", id)] }]));

        // Assert
        var files = Find(model, "Contoso.Files");
        Assert.Equal(id, files.DeclaredLicense.ToString());
        Assert.Equal(id, files.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, files.ConcludedProvenance);
        Assert.Equal("Data License\n\nUse the data.\n", Assert.Single(model.ExtractedLicenses).Value.Text);
    }

    /// <summary>
    ///     Proves that a <c>LicenseRef-</c> in the conclusion of a sibling is carried when a component of the same
    ///     decoration supplies its text (the text goes into the model once), and that the conclusion is silently not
    ///     carried, without an exception and without a marker, when no text is known or the text differs from the one the
    ///     model already holds under the same id.
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingLicenseRef_CarriedOnlyWhenItsTextIsKnown()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var file = WriteLicenseFile(fixture);
        var withText = SiblingDecoration(
            "components:\n  - id: terms\n    name: Terms\n    version: '1'\n    license: LicenseRef-Terms\n    license-text: The terms.\n" +
            "overrides:\n  - match: { name: Contoso.Core }\n    concluded-license: \"MIT AND LicenseRef-Terms\"\n");
        var withoutText = SiblingDecoration("overrides:\n  - match: { name: Contoso.Data }\n    concluded-license: \"MIT AND LicenseRef-Nowhere\"\n");

        // A text that differs from the one that the model holds: the sibling's own license file is LicenseRef-sbommark-...,
        // so a decoration component that supplies another text for that id is a conflict
        var id = LicenseResolver.LicenseRefId("Contoso.Files", "Data License\n\nUse the data.\n");
        var different = SiblingDecoration(
            $"components:\n  - id: other\n    name: Other\n    version: '1'\n    license: {id}\n    license-text: Another text.\n" +
            $"overrides:\n  - match: {{ name: Contoso.Files }}\n    concluded-license: {id}\n");

        // Act
        var result = Generate(
            fixture,
            package,
            assets,
            [
                new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [withText] },
                new SbomProjectLicense { Name = "Contoso.Data", License = "Apache-2.0", Decorations = [withoutText] },
                new SbomProjectLicense { Name = "Contoso.Files", LicenseFile = file, Decorations = [different] },
            ]);
        var model = ModelOf(result);

        // Assert: the text that the decoration supplies is carried with the conclusion
        var core = Find(model, "Contoso.Core");
        Assert.Equal("MIT AND LicenseRef-Terms", core.ConcludedLicense.ToString());
        Assert.Equal("The terms.", model.ExtractedLicenses["LicenseRef-Terms"].Text);

        // Assert: no text, or a different text, means not carried: the sibling keeps what its declared license gave
        var data = Find(model, "Contoso.Data");
        Assert.Equal("Apache-2.0", data.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.FirstParty, data.ConcludedProvenance);
        Assert.False(data.Properties.ContainsKey("sbommark:concludedSource"));
        Assert.DoesNotContain(model.ExtractedLicenses.Keys, k => k == "LicenseRef-Nowhere");
        var files = Find(model, "Contoso.Files");
        Assert.Equal(LicenseValue.NoAssertion, files.ConcludedLicense);
        Assert.False(files.Properties.ContainsKey("sbommark:concludedSource"));
        Assert.Equal("Data License\n\nUse the data.\n", model.ExtractedLicenses[id].Text);
    }

    /// <summary>
    ///     Proves that a sibling that a tool bundles and the build publishes carries the conclusion of its own decoration
    ///     too (the role of a bundled published project uses the same path as a dependency).
    /// </summary>
    [Fact]
    public void ProjectLicense_BundledPublishedSiblingInTool_ConcludedCarried()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var file = WriteLicenseFile(fixture);

        // Act
        var core = Find(
            ModelOf(GenerateTool(
                package,
                assets,
                fixture,
                [new SbomProjectLicense { Name = "Fixture.Core", LicenseFile = file, Decorations = [Concludes("Fixture.Core", "Apache-2.0 AND MIT")] }])),
            "Fixture.Core");

        // Assert
        Assert.StartsWith("pkg:nuget/Fixture.Core@", core.Purl, StringComparison.Ordinal);
        Assert.Equal("Apache-2.0 AND MIT", core.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, core.ConcludedProvenance);
        Assert.Equal("sibling-decoration", core.Properties["sbommark:concludedSource"]);
    }

    /// <summary>
    ///     Proves that an internal project that the package bundles, for which the caller gave an entry with a decoration,
    ///     carries the conclusion of that decoration, while an internal project with no entry keeps the license of the
    ///     package (decision D28).
    /// </summary>
    [Fact]
    public void ProjectLicense_BundledInternalProjectWithEntry_ConcludedCarried()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);

        // Act: the internal project has an entry that concludes by the purl of its generic identity
        var core = Find(
            ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
            {
                PackagePath = package,
                PackageFolders = [fixture.Packages],
                Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
                ProjectLicenses =
                [
                    new SbomProjectLicense { Name = "Fixture.Core", License = "Apache-2.0", Decorations = [Concludes("Fixture.Core", "Apache-2.0 AND MIT")] },
                ],
                Timestamp = Timestamp,
            })),
            "Fixture.Core");

        // Assert
        Assert.StartsWith("pkg:generic/Fixture.Core@", core.Purl, StringComparison.Ordinal);
        Assert.Equal("Apache-2.0", core.DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0 AND MIT", core.ConcludedLicense.ToString());
        Assert.Equal("sibling-decoration", core.Properties["sbommark:concludedSource"]);
    }

    /// <summary>
    ///     Proves that the decoration of the consumer wins over a carried conclusion and removes its marker, and that a
    ///     reviewed conclusion of the consumer wins over it too (carried &lt; reviewed conclusion &lt; decoration).
    /// </summary>
    [Fact]
    public void ProjectLicense_ConsumerConclusion_WinsOverCarriedAndRemovesMarker()
    {
        // Arrange: both siblings conclude themselves; the consumer concludes Core by a decoration, Data by a review
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var licenses = new[]
        {
            new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [Concludes("Contoso.Core", "MIT AND OFL-1.1-RFN")] },
            new SbomProjectLicense { Name = "Contoso.Data", License = "Apache-2.0", Decorations = [Concludes("Contoso.Data", "Apache-2.0 AND Zlib")] },
        };
        var consumer = SiblingDecoration("overrides:\n  - match: { name: Contoso.Core }\n    concluded-license: BSD-2-Clause\n");
        var review = new SbomLicenseConclusion { PackageId = "Contoso.Data", License = "ISC", Reason = "Reviewed by the consumer." };

        // Act
        var model = ModelOf(Generate(fixture, package, assets, licenses, consumer, [review]));

        // Assert: the consumer's decoration concluded Core, and nothing of the carried conclusion is left
        var core = Find(model, "Contoso.Core");
        Assert.Equal("BSD-2-Clause", core.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, core.ConcludedProvenance);
        Assert.False(core.Properties.ContainsKey("sbommark:concludedSource"));

        // Assert: the reviewed conclusion concluded Data, with its reason and no marker
        var data = Find(model, "Contoso.Data");
        Assert.Equal("ISC", data.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Reviewed, data.ConcludedProvenance);
        Assert.Equal("Reviewed by the consumer.", data.Properties["sbommark:licenseReason"]);
        Assert.False(data.Properties.ContainsKey("sbommark:concludedSource"));
    }

    /// <summary>
    ///     Proves that only an override that names the sibling and sets <c>concluded-license</c> concludes it: an
    ///     override of another package, of another exact version, one that sets only the declared license, and a
    ///     sibling that declares no usable license leave the conclusion as it was (an expression stays concluded as
    ///     first-party, a license file stays not concluded).
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingWithoutMatchingOverride_Unchanged()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var file = WriteLicenseFile(fixture);
        var otherPackage = Concludes("Contoso.Other", "MIT AND Zlib");
        var otherVersion = SiblingDecoration("overrides:\n  - match: { name: Contoso.Core, version: '9.9.9' }\n    concluded-license: \"MIT AND Zlib\"\n");
        var declaredOnly = SiblingDecoration("overrides:\n  - match: { name: Contoso.Data }\n    license: ISC\n");

        // Act: an invalid declared expression is unresolved, so the sibling carries nothing
        var result = Generate(
            fixture,
            package,
            assets,
            [
                new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [otherPackage, otherVersion] },
                new SbomProjectLicense { Name = "Contoso.Data", License = "Apache-2.0", Decorations = [declaredOnly] },
                new SbomProjectLicense { Name = "Contoso.Files", LicenseFile = file, Decorations = [otherPackage] },
            ]);
        var model = ModelOf(result);

        // Assert
        var core = Find(model, "Contoso.Core");
        Assert.Equal("MIT", core.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.FirstParty, core.ConcludedProvenance);
        var data = Find(model, "Contoso.Data");
        Assert.Equal("Apache-2.0", data.DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0", data.ConcludedLicense.ToString());
        Assert.Equal(LicenseValue.NoAssertion, Find(model, "Contoso.Files").ConcludedLicense);
        Assert.DoesNotContain(model.Components.Values, c => c.Properties.ContainsKey("sbommark:concludedSource"));

        // Act: a sibling whose declared license is invalid has no license to conclude
        var invalid = ModelOf(Generate(
            fixture,
            package,
            assets,
            [new SbomProjectLicense { Name = "Contoso.Core", License = "MIT AND", Decorations = [Concludes("Contoso.Core", "MIT AND Zlib")] }]));
        Assert.Equal(LicenseValue.NoAssertion, Find(invalid, "Contoso.Core").ConcludedLicense);
        Assert.False(Find(invalid, "Contoso.Core").Properties.ContainsKey("sbommark:concludedSource"));
    }

    /// <summary>
    ///     Proves that the winning override is the last one that matches, in the order of the decorations and of the
    ///     overrides, as in the SBOM of the sibling itself: a later override wins over an earlier one, a match by purl and
    ///     one by an exact version count, and NOASSERTION clears the conclusion without carrying anything.
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingOverrides_LastMatchWinsAndNoAssertionClears()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var first = Concludes("Contoso.Core", "MIT AND Zlib");
        var second = SiblingDecoration("overrides:\n  - match: { purl: \"pkg:nuget/Contoso.Core@1.0.0\" }\n    concluded-license: \"MIT AND ISC\"\n");
        var third = SiblingDecoration("overrides:\n  - match: { name: \"Contoso.*\", version: '1.0.0' }\n    concluded-license: NOASSERTION\n");

        // Act
        var wins = Find(
            ModelOf(Generate(fixture, package, assets, [new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [first, second] }])),
            "Contoso.Core");
        var cleared = Find(
            ModelOf(Generate(fixture, package, assets, [new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [first, second, third] }])),
            "Contoso.Core");

        // Assert
        Assert.Equal("MIT AND ISC", wins.ConcludedLicense.ToString());
        Assert.Equal("sibling-decoration", wins.Properties["sbommark:concludedSource"]);
        Assert.Equal(LicenseValue.NoAssertion, cleared.ConcludedLicense);
        Assert.Null(cleared.ConcludedProvenance);
        Assert.False(cleared.Properties.ContainsKey("sbommark:concludedSource"));
    }

    /// <summary>
    ///     Proves the contract of the caller: the decoration of the sibling is loaded with the variables of the sibling
    ///     (here a variable that the sibling defines), so a conclusion that names a variable is the sibling's own.
    /// </summary>
    [Fact]
    public void ProjectLicense_SiblingDecoration_LoadedWithItsOwnVariables_Carried()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var decoration = SiblingDecoration(
            "overrides:\n  - match: { name: Contoso.Core }\n    concluded-license: \"MIT AND ${data-license}\"\n",
            new Dictionary<string, string> { ["data-license"] = "CC-BY-4.0" });

        // Act
        var core = Find(
            ModelOf(Generate(fixture, package, assets, [new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [decoration] }])),
            "Contoso.Core");

        // Assert
        Assert.Equal("MIT AND CC-BY-4.0", core.ConcludedLicense.ToString());
    }

    /// <summary>
    ///     Proves that the marker of a carried conclusion is written to both formats and read back with the document, and
    ///     that the concluded license and its provenance survive the round trip.
    /// </summary>
    [Fact]
    public void ProjectLicense_ConcludedSourceProperty_RoundTripsInBothFormats()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = LibraryWithSiblings(fixture);
        var result = Generate(
            fixture,
            package,
            assets,
            [new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [Concludes("Contoso.Core", "MIT AND OFL-1.1-RFN")] }]);
        var (cdx, _) = Corpus.TestSupport.SaveJson(result.Document.Model, SbomFormat.CycloneDx);
        var (spdx, _) = Corpus.TestSupport.SaveJson(result.Document.Model, SbomFormat.Spdx);

        // Assert: the CycloneDX property, and the SPDX comment line
        var component = Corpus.TestSupport.AllCdxComponents(cdx).First(c => Corpus.TestSupport.Text(c, "name") == "Contoso.Core");
        Assert.Equal(["sibling-decoration"], Corpus.TestSupport.Properties(component, "sbommark:concludedSource"));
        var lines = Corpus.TestSupport.Text(Corpus.TestSupport.SpdxPackage(spdx, "Contoso.Core"), "comment")!.Split('\n');
        Assert.Contains("sbommark:concludedSource=sibling-decoration", lines);

        // Assert: a document that is read back keeps the marker, the license and the provenance
        foreach (var reloaded in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx }
                     .Select(format => Find(Corpus.TestSupport.Load(Corpus.TestSupport.Save(result.Document, format).Bytes).Model, "Contoso.Core")))
        {
            Assert.Equal("sibling-decoration", reloaded.Properties["sbommark:concludedSource"]);
            Assert.Equal("MIT AND OFL-1.1-RFN", reloaded.ConcludedLicense.ToString());
        }
    }

    /// <summary>
    ///     Proves that a package of the same release that the library consumes as a restored package, and that the
    ///     caller lists as published, carries the concluded license and the provenance of the root of its own embedded
    ///     SBOM (an AND expression as it is), with the marker of the source; a package that is not listed never gets a
    ///     concluded license from an embedded SBOM (decision D23); and the conclusion of the consumer wins over the
    ///     carried one and removes the marker.
    /// </summary>
    [Fact]
    public void ProjectLicense_SamePackageSibling_ListedInPublishedProjects_EmbeddedRootConclusionCarried()
    {
        // Arrange: the embedded SBOM of Vendor.Lib concludes "MIT AND Apache-2.0" for the root
        var vendor = VendorSbom();
        vendor.Model.Subject!.ConcludedLicense = LicenseValue.Parse("MIT AND Apache-2.0");
        vendor.Model.Subject.ConcludedProvenance = LicenseProvenance.Decoration;
        var overridden = SiblingDecoration("overrides:\n  - match: { name: Vendor.Lib }\n    concluded-license: BSD-2-Clause\n");

        SbomGenerationResult Run(string[] published, SbomDecoration? decoration = null)
        {
            using var fixture = new PackageFixture();
            var (package, assets, vendorFolder) = Consumer(fixture);
            Place(vendorFolder, vendor, SbomFormat.CycloneDx);
            return SbomGenerator.Generate(new SbomGenerationOptions
            {
                PackagePath = package,
                PackageFolders = [fixture.Packages],
                Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
                PublishedProjects = published,
                Decoration = decoration,
                Timestamp = Timestamp,
            });
        }

        // Act
        var listed = Run(["Vendor.Lib"]);
        var unlisted = Run([]);
        var decorated = Run(["Vendor.Lib"], overridden);

        // Assert: listed, the root's conclusion and provenance are carried, with the marker, and nothing else changes
        var carried = Find(ModelOf(listed), "Vendor.Lib");
        Assert.Equal("MIT", carried.DeclaredLicense.ToString());
        Assert.Equal("MIT AND Apache-2.0", carried.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, carried.ConcludedProvenance);
        Assert.Equal("embedded-sbom", carried.Properties["sbommark:concludedSource"]);
        Assert.False(Find(ModelOf(listed), "Native.Zlib").ConcludedLicense.IsExpression);
        Assert.False(Find(ModelOf(listed), "Vendor.Core").Properties.ContainsKey("sbommark:concludedSource"));

        // Assert: not listed, the concluded license of a merged SBOM is never copied (decision D23)
        var never = Find(ModelOf(unlisted), "Vendor.Lib");
        Assert.Equal(LicenseValue.NoAssertion, never.ConcludedLicense);
        Assert.False(never.Properties.ContainsKey("sbommark:concludedSource"));

        // Assert: the consumer's decoration wins and takes the marker with it
        var wins = Find(ModelOf(decorated), "Vendor.Lib");
        Assert.Equal("BSD-2-Clause", wins.ConcludedLicense.ToString());
        Assert.False(wins.Properties.ContainsKey("sbommark:concludedSource"));

        // Assert: both formats carry the marker of the listed package
        var (cdx, _) = Corpus.TestSupport.SaveJson(ModelOf(listed), SbomFormat.CycloneDx);
        var component = Corpus.TestSupport.AllCdxComponents(cdx).First(c => Corpus.TestSupport.Text(c, "name") == "Vendor.Lib");
        Assert.Equal(["embedded-sbom"], Corpus.TestSupport.Properties(component, "sbommark:concludedSource"));
    }

    /// <summary>
    ///     Proves that a package of the same release whose embedded SBOM concludes a <c>LicenseRef-</c> without a text
    ///     that the consumer's model can hold carries nothing, silently, and that a package that the consumer already
    ///     concluded (a license copied from the declared one on request) keeps that conclusion.
    /// </summary>
    [Fact]
    public void ProjectLicense_SamePackageSibling_RootConclusionWithoutTextOrAlreadyConcluded_NotCarried()
    {
        // Arrange: the embedded SBOM of Vendor.Lib concludes a reference whose text its own document does not hold
        var vendor = VendorSbom();
        vendor.Model.Subject!.ConcludedLicense = LicenseValue.Parse("MIT AND LicenseRef-Nowhere");
        vendor.Model.Subject.ConcludedProvenance = LicenseProvenance.Decoration;

        SbomGenerationResult Run(bool concludeFromDeclared)
        {
            using var fixture = new PackageFixture();
            var (package, assets, vendorFolder) = Consumer(fixture);
            Place(vendorFolder, vendor, SbomFormat.CycloneDx);
            return SbomGenerator.Generate(new SbomGenerationOptions
            {
                PackagePath = package,
                PackageFolders = [fixture.Packages],
                Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
                PublishedProjects = ["Vendor.Lib"],
                ConcludeFromDeclared = concludeFromDeclared,
                Timestamp = Timestamp,
            });
        }

        // Act
        var withoutText = Find(ModelOf(Run(false)), "Vendor.Lib");
        var alreadyConcluded = Find(ModelOf(Run(true)), "Vendor.Lib");

        // Assert: nothing is carried without a text, and an existing conclusion is kept
        Assert.Equal(LicenseValue.NoAssertion, withoutText.ConcludedLicense);
        Assert.False(withoutText.Properties.ContainsKey("sbommark:concludedSource"));
        Assert.Equal("MIT", alreadyConcluded.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.DeclaredCopy, alreadyConcluded.ConcludedProvenance);
        Assert.False(alreadyConcluded.Properties.ContainsKey("sbommark:concludedSource"));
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
    /// <param name="decoration">The decoration of the consumer, or null for none.</param>
    /// <param name="conclusions">The reviewed conclusions of the consumer, or null for none.</param>
    /// <returns>The result.</returns>
    private static SbomGenerationResult Generate(
        PackageFixture fixture,
        string package,
        string assets,
        IReadOnlyList<SbomProjectLicense> licenses,
        SbomDecoration? decoration = null,
        IReadOnlyList<SbomLicenseConclusion>? conclusions = null) =>
        SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            ProjectLicenses = licenses,
            Decoration = decoration,
            LicenseConclusions = conclusions ?? [],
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
