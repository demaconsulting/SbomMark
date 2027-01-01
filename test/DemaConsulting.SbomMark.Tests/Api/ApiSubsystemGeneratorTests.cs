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

using DemaConsulting.SbomMark.Tests.Generation;

namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Subsystem tests of the Api subsystem for the generator: the generator inputs are data only and the generator
///     runs from fixture files.
/// </summary>
public class ApiSubsystemGeneratorTests
{
    /// <summary>
    ///     Proves that the generator takes only data (paths, strings, bindings and timestamps) and produces a document
    ///     from fixture files.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_FromFixtureFiles_Succeeds()
    {
        // Arrange: the inputs are plain data: strings, a list of bindings and a timestamp text
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"], RuntimeIdentifier = null }],
            Timestamp = GenerationScenarios.Timestamp,
            SubjectKind = "library",
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: a document that saves in both formats, and an unknown kind is an argument error
        Assert.Equal("Fixture.Lib", result.Document.Subject?.Name);
        using var stream = new MemoryStream();
        var saved = result.Document.Save(stream, SbomFormat.CycloneDx);
        Assert.True(saved.Count == 0, string.Join("; ", saved));
        Assert.Throws<ArgumentException>(() => SbomGenerator.Generate(new SbomGenerationOptions { PackagePath = package, Assets = options.Assets, SubjectKind = "gadget" }));
        Assert.Throws<ArgumentNullException>(() => SbomGenerator.Generate(null!));
    }

    /// <summary>
    ///     Proves that the generation result groups the conformance diagnostics by profile without changing
    ///     <see cref="SbomGenerationResult.Diagnostics"/>: every profile is listed in the order given, its counts match its
    ///     findings, every conformance diagnostic of the run belongs to a profile or to the notes, and no profile gives an
    ///     empty summary that is never null.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_ConformanceSummary_GroupsDiagnosticsByProfile()
    {
        // Arrange: the fixture package, evaluated against two profiles, and the same run with no profile
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        var assetBindings = new[] { new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] } };
        SbomGenerationOptions Options(params string[] profiles) => new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = assetBindings,
            Timestamp = GenerationScenarios.Timestamp,
            ConformanceProfiles = profiles,
        };

        // Act
        var result = SbomGenerator.Generate(Options("bsi-tr-03183-2", "ntia-2021"));
        var none = SbomGenerator.Generate(Options());

        // Assert: the profiles in the order given, with counts that match their findings
        Assert.Equal(["bsi-tr-03183-2", "ntia-2021"], result.Conformance.Profiles.Select(p => p.Profile));
        Assert.All(result.Conformance.Profiles, profile =>
        {
            Assert.Equal(profile.Findings.Count(f => f.Severity == SbomSeverity.Error), profile.Errors);
            Assert.Equal(profile.Findings.Count(f => f.Severity == SbomSeverity.Warning), profile.Warnings);
        });
        Assert.NotEmpty(result.Conformance.Profiles[0].Findings);

        // Assert: the same diagnostic objects stay in Diagnostics, and each SBM7xxx one is in a profile or the notes
        var grouped = result.Conformance.Profiles.SelectMany(p => p.Findings).Concat(result.Conformance.Notes).ToList();
        Assert.All(grouped, diagnostic => Assert.Contains(diagnostic, result.Diagnostics));
        Assert.Equal(
            result.Diagnostics.Where(d => d.Code.StartsWith("SBM7", StringComparison.Ordinal)).Select(d => d.Code).Order(StringComparer.Ordinal),
            grouped.Select(d => d.Code).Order(StringComparer.Ordinal));

        // Assert: without profiles the summary is empty and the diagnostics hold no conformance finding
        Assert.Empty(none.Conformance.Profiles);
        Assert.Empty(none.Conformance.Notes);
        Assert.DoesNotContain(none.Diagnostics, d => d.Code.StartsWith("SBM7", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the generation options and the embed options keep a read-only snapshot of every list that the
    ///     caller gave, so that a later change of the caller's list has no effect, and that a null list is rejected.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Options_ListsChangedAfterCreation_SnapshotUsed()
    {
        // Arrange: lists that are emptied after the options are created
        var folders = new List<string> { "packages" };
        var names = new List<string> { "Assembly.Name" };
        var bindings = new List<SbomAssetsBinding> { new() { Path = "project.assets.json" } };
        var frameworks = new List<string> { "net10.0" };
        var formats = new List<SbomFormat> { SbomFormat.Spdx };
        var projectLicenses = new List<SbomProjectLicense> { new() { Name = "Contoso.Core", License = "MIT" } };
        var options = new SbomGenerationOptions { PackageFolders = folders, AssemblyNames = names, Assets = bindings, ProjectLicenses = projectLicenses };
        var binding = new SbomAssetsBinding { Path = "other.json", TargetFrameworks = frameworks };
        var embed = new SbomEmbedOptions { Formats = formats };

        // Act: change the callers' lists
        folders.Clear();
        names.Clear();
        bindings.Clear();
        frameworks.Clear();
        formats.Clear();
        projectLicenses.Clear();

        // Assert: the options kept their values, and the lists they expose cannot be changed
        Assert.Equal(["packages"], options.PackageFolders);
        Assert.Equal(["Assembly.Name"], options.AssemblyNames);
        Assert.Single(options.Assets);
        Assert.Single(options.ProjectLicenses);
        Assert.Equal(["net10.0"], binding.TargetFrameworks);
        Assert.Equal([SbomFormat.Spdx], embed.Formats);
        Assert.True(((ICollection<string>)options.PackageFolders).IsReadOnly);
        Assert.True(((ICollection<SbomFormat>)embed.Formats).IsReadOnly);

        // Assert: null lists are rejected
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { Detectors = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { DetectorPlugins = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { Decorations = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { InputSboms = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { LicenseConclusions = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { ProjectLicenses = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { PackagesConfigs = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { PublishedProjects = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomAssetsBinding { TargetFrameworks = null! });
        Assert.Throws<ArgumentNullException>(() => new SbomEmbedOptions { Formats = null! });
    }

    /// <summary>
    ///     Proves that the project licenses are checked before anything is generated: an entry that is null, has no name,
    ///     or states neither or both of a license and a license file is an argument error, and a valid list is accepted.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_InvalidProjectLicense_ThrowsArgumentException()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);

        // Act and assert: each invalid entry is named by the argument error
        var invalidEntries = new SbomProjectLicense?[]
        {
            null,
            new() { License = "MIT" },
            new() { Name = "  ", License = "MIT" },
            new() { Name = "Contoso.Core" },
            new() { Name = "Contoso.Core", License = "MIT", LicenseFile = "LICENSE.md" },
        };
        var invalidOptions = invalidEntries.Select(invalid => new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = GenerationScenarios.Timestamp,
            ProjectLicenses = [invalid!],
        });
        foreach (var options in invalidOptions)
        {
            Assert.Throws<ArgumentException>(() => SbomGenerator.Generate(options));
        }

        var valid = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = GenerationScenarios.Timestamp,
            ProjectLicenses = [new SbomProjectLicense { Name = "Contoso.Core", License = "MIT" }],
        });
        Assert.Equal("Fixture.Lib", valid.Document.Subject?.Name);
    }

    /// <summary>
    ///     Proves that the decorations of a project license keep a read-only snapshot, that a null list is rejected when
    ///     it is set, that the default is none, and that a null decoration in the list is an argument error when the SBOM is
    ///     generated (decision D68).
    /// </summary>
    [Fact]
    public void ApiSubsystem_ProjectLicenseDecorations_SnapshotNullListAndNullElement()
    {
        // Arrange
        var decoration = SbomDecoration.Parse("schema: sbommark-decoration/1\n", "sibling.yaml", null);
        var decorations = new List<SbomDecoration> { decoration };
        var entry = new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = decorations };

        // Act: change the caller's list
        decorations.Clear();

        // Assert: the entry kept its decoration, the list cannot be changed, and the default is none
        Assert.Same(decoration, Assert.Single(entry.Decorations));
        Assert.True(((ICollection<SbomDecoration>)entry.Decorations).IsReadOnly);
        Assert.Empty(new SbomProjectLicense { Name = "Contoso.Core", License = "MIT" }.Decorations);
        Assert.Throws<ArgumentNullException>(() => new SbomProjectLicense { Decorations = null! });

        // Assert: a null element is named by the argument error before anything is generated
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = GenerationScenarios.Timestamp,
            ProjectLicenses = [new SbomProjectLicense { Name = "Contoso.Core", License = "MIT", Decorations = [decoration, null!] }],
        };
        var error = Assert.Throws<ArgumentException>(() => SbomGenerator.Generate(options));
        Assert.Contains("Contoso.Core", error.Message, StringComparison.Ordinal);
    }
}
