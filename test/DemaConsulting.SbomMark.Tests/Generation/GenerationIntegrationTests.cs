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
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     System tests of SbomMarkCore generation: the behavior of the public generator on fixture packages that
///     reproduce the fleet shapes (a tool that bundles project references, a package with native binaries, a library
///     with declared dependencies and a repository with sibling packages).
/// </summary>
public class GenerationIntegrationTests
{
    /// <summary>
    ///     Proves that a package SBOM describes the subject, its files and its dependencies in both formats.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_Package_DescribesSubjectFilesAndDependencies()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;
        var (cdx, _) = TestSupport.Save(document, SbomFormat.CycloneDx);
        var (spdx, _) = TestSupport.Save(document, SbomFormat.Spdx);

        // Assert: the public view, then both files hold the subject, the files and the dependency
        Assert.Equal("Fixture.Lib", document.Subject?.Name);
        Assert.Equal("1.0.0", document.Subject?.Version);
        Assert.Contains(document.Subject!.DependsOn, d => d.Name == "Declared.Pkg");
        var cdxJson = System.Text.Json.JsonElement.Parse(cdx);
        Assert.Equal("Fixture.Lib", cdxJson.GetProperty("metadata").GetProperty("component").GetProperty("name").GetString());
        Assert.Contains("lib/net10.0/Fixture.Lib.dll", Encoding.UTF8.GetString(cdx), StringComparison.Ordinal);
        var spdxJson = System.Text.Json.JsonElement.Parse(spdx);
        Assert.Contains(TestSupport.Array(spdxJson, "files"), f => TestSupport.Text(f, "fileName") == "./lib/net10.0/Fixture.Lib.dll");
        Assert.Contains(TestSupport.Array(spdxJson, "packages"), p => TestSupport.Text(p, "name") == "Declared.Pkg");
    }

    /// <summary>
    ///     Proves that generation evaluates the BSI profile on the finished SBOM and reports each failed rule once,
    ///     with the count and the names: a third-party package without a concluded license gives one SBM7207 warning.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ThirdPartyWithoutConcluded_WarnsSbm7207Once()
    {
        // Arrange / Act: generate the package with a declared third-party dependency, under the default profile
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert: one warning for SBM7207 that names the dependency, and no rule is reported twice
        var conformance = result.Diagnostics.Where(d => d.Code.StartsWith("SBM72", StringComparison.Ordinal)).ToList();
        var finding = Assert.Single(conformance, d => d.Code == "SBM7207");
        Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Assert.Contains("Declared.Pkg", finding.Message, StringComparison.Ordinal);
        Assert.NotNull(finding.Clause);
        Assert.Equal(conformance.Count, conformance.Select(d => d.Code).Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>
    ///     Proves that an empty list of conformance profiles evaluates none, that a profile of another name is
    ///     evaluated, and that an unknown profile is rejected with SBM7306.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ConformanceProfiles_NoneOtherAndUnknown()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        SbomGenerationOptions With(params string[] profiles) => new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConformanceProfiles = profiles,
        };

        // Act: no profile, the NTIA profile, and an unknown profile
        var none = SbomGenerator.Generate(With());
        var ntia = SbomGenerator.Generate(With("ntia-2021"));
        var unknown = Assert.Throws<SbomException>(() => SbomGenerator.Generate(With("pci-dss")));

        // Assert: no conformance finding for none, only SBM70xx for NTIA, and SBM7306 for the unknown name
        Assert.DoesNotContain(none.Diagnostics, d => d.Code.StartsWith("SBM7", StringComparison.Ordinal));
        Assert.DoesNotContain(ntia.Diagnostics, d => d.Code.StartsWith("SBM72", StringComparison.Ordinal));
        Assert.Equal("SBM7306", Assert.Single(unknown.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the result groups the conformance findings by profile (decision D80): the default profile has its
    ///     findings in <see cref="SbomGenerationResult.Conformance"/>, the same warnings stay in the diagnostics, and a
    ///     run without profiles has an empty, never null, summary.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ConformanceSummary_ListsFindingsOfTheDefaultProfile()
    {
        // Arrange / Act: the package with a third-party dependency, under the default profile and under none
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));
        var none = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConformanceProfiles = [],
        });

        // Assert: one profile with the SBM7207 finding of the diagnostics, counted as a warning
        var profile = Assert.Single(result.Conformance.Profiles);
        Assert.Equal("bsi-tr-03183-2", profile.Profile);
        Assert.Contains(profile.Findings, d => d.Code == "SBM7207" && result.Diagnostics.Contains(d));
        Assert.Equal(0, profile.Errors);
        Assert.Equal(profile.Findings.Count, profile.Warnings);
        Assert.NotNull(none.Conformance);
        Assert.Empty(none.Conformance.Profiles);
        Assert.Empty(none.Conformance.Notes);
    }

    /// <summary>
    ///     Proves the conformance waivers end to end (issue 101): a waiver that an option gives for a component of the
    ///     package leaves the finding out of the diagnostics and the counts of the generation run and is listed as
    ///     waived; the SBOM records it in both formats, so that a check of the written file, loaded back, shows it as
    ///     recorded and applies nothing, while a check that is given the same waiver lists the same waived finding; and an
    ///     expiry date is compared with the timestamp of the SBOM, so that the waiver holds on
    ///     the day it names and has expired the day after (the finding returns with SBM7313), whatever today is.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_Waiver_ExcludedFromTheGateRecordedInBothFormatsAndCheckedBack()
    {
        // Arrange: the package with a third-party dependency whose supplier a decoration makes unknown (NTIA SBM7001, which a check of
        // SPDX evaluates as well as a check of CycloneDX); the timestamp is 2026-01-02
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var decoration = SbomDecoration.Parse(
            "schema: sbommark-decoration/1\noverrides:\n  - { match: { name: \"Declared.Pkg\" }, supplier: unknown }\n",
            "test.yaml",
            null);
        SbomGenerationOptions With(string until) => new()
        {
            ConformanceProfiles = ["ntia-2021"],
            Decoration = decoration,
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            Waivers =
            [
                new SbomWaiver
                {
                    Rule = "SBM7001",
                    Component = "Declared.Pkg",
                    Reason = "The supplier is unknown.",
                    ReviewedBy = "build-team",
                    Until = until,
                },
            ],
        };

        // Act: generate with a waiver that holds and one that expired the day before the SBOM was created, and check each
        // written file as it is and with the waiver of the run
        var holds = SbomGenerator.Generate(With("2026-01-02"));
        var expired = SbomGenerator.Generate(With("2026-01-01"));
        var checkedBack = new[] { SbomFormat.CycloneDx, SbomFormat.Spdx }
            .Select(format => TestSupport.Load(TestSupport.Save(holds.Document, format).Bytes))
            .Select(loaded => (
                AsWritten: loaded.CheckDetailed(new SbomCheckOptions { Profiles = ["ntia-2021"] }),
                WithWaiver: loaded.CheckDetailed(new SbomCheckOptions { Profiles = ["ntia-2021"], Waivers = With("2026-01-02").Waivers })))
            .ToList();

        // Assert: the waived component is listed apart and leaves the diagnostics
        var profile = Assert.Single(holds.Conformance.Profiles);
        var waived = Assert.Single(profile.Waived);
        Assert.Equal(("SBM7001", "Declared.Pkg", "build-team", "2026-01-02"), (waived.Code, waived.Component, waived.ReviewedBy, waived.Until));
        Assert.DoesNotContain(holds.Diagnostics, d => d.Code == "SBM7001");

        // Assert: both formats record the waiver; a check of each written file shows the record and applies nothing, and
        // the check that is given the waiver of the run waives the same finding
        Assert.All(checkedBack, c => Assert.Empty(c.AsWritten.Waived));
        Assert.All(checkedBack, c => Assert.Contains(c.AsWritten.Findings, f => f.Code == "SBM7001"));
        Assert.All(checkedBack, c => Assert.Equal("Declared.Pkg", Assert.Single(c.AsWritten.RecordedWaivers).Component));
        Assert.All(checkedBack, c => Assert.Single(c.WithWaiver.Waived));
        Assert.All(checkedBack, c => Assert.DoesNotContain(c.WithWaiver.Findings, f => f.Code == "SBM7001"));

        // Assert: the expired waiver lists nothing as waived and returns the finding, with one SBM7313
        Assert.Empty(expired.Conformance.Profiles[0].Waived);
        Assert.Single(expired.Diagnostics, d => d.Code == "SBM7313");
        Assert.Contains("Declared.Pkg", Assert.Single(expired.Diagnostics, d => d.Code == "SBM7001").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the identity comes from the nuspec in the package, not from a project version.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_PackageVersionFromNuspec_NotProjectVersion()
    {
        // Arrange: the assets file says the project is 1.0.0, the produced package is 7.8.9 (a version passed at pack time)
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var package = fixture.WriteNupkg(
            "fixture.lib.7.8.9.nupkg",
            PackageFixture.Nuspec("Fixture.Lib", "7.8.9+build5", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");

        // Act
        var subject = SbomGenerator.Generate(Options(package, assets)).Document.Subject;

        // Assert: the normalized nuspec version, without the build metadata
        Assert.Equal("7.8.9", subject?.Version);
        Assert.Equal("pkg:nuget/Fixture.Lib@7.8.9", subject?.Purl);
    }

    /// <summary>
    ///     Proves that identical inputs and timestamp give byte-identical files.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_SameInputs_IdenticalBytes()
    {
        // Arrange / Act: generate twice from the same fixture
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var first = SbomGenerator.Generate(Options(package, assets)).Document;
        var second = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            Assert.Equal(TestSupport.Save(first, format).Bytes, TestSupport.Save(second, format).Bytes);
        }
    }

    /// <summary>
    ///     Proves that the generated bytes match the golden files on every platform: the SBOMs of the fixture package
    ///     carry no path, clock or platform dependent data. The version of the SbomMark tool itself is masked.
    ///     The golden files are those of the release before detectors existed, so this test also proves that moving the
    ///     restore graph behind the detector interface changed nothing but the <c>sbommark:detector</c> provenance
    ///     (decision D31), which the test removes before it compares and asserts separately.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_GoldenFile_MatchesOnAllPlatforms()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert: every dependency component records the standard detector that found it
        var dependencies = document.Model.Components.Values.Where(c => c.Key != document.Model.DescribedKeys[0]).ToList();
        Assert.NotEmpty(dependencies);
        Assert.All(dependencies, c => Assert.Equal("project-assets", c.Properties[GenerationProperties.Detector]));

        // Assert: without that provenance both formats equal their pre-detector golden files
        foreach (var component in dependencies)
        {
            component.Properties.Remove(GenerationProperties.Detector);
        }

        Reporting.GoldenFiles.AssertMatches("generated-tool.cdx.json", Mask(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes));
        Reporting.GoldenFiles.AssertMatches("generated-tool.spdx.json", Mask(TestSupport.Save(document, SbomFormat.Spdx).Bytes));
    }

    /// <summary>
    ///     Proves that the provenance of a generated SBOM is written like every other component property, in both
    ///     formats: a CycloneDX property and an SPDX comment line.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_DetectorProvenance_WrittenInBothFormats()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;
        var cdx = Encoding.UTF8.GetString(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);
        var spdx = Encoding.UTF8.GetString(TestSupport.Save(document, SbomFormat.Spdx).Bytes);

        // Assert
        Assert.Contains("\"name\": \"sbommark:detector\"", cdx, StringComparison.Ordinal);
        Assert.Contains("\"value\": \"project-assets\"", cdx, StringComparison.Ordinal);
        Assert.Contains("sbommark:detector=project-assets", spdx, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same package id and version give the same serial number and namespace UUID, whatever the
    ///     content.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_SameIdVersion_SameSerialAndNamespaceUuid()
    {
        // Arrange: two builds of the same id and version with different content
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var a = fixture.WriteNupkg("a.nupkg", PackageFixture.Nuspec("Same.Id", "1.0.0", "<authors>A</authors>"), new Dictionary<string, byte[]> { ["lib/a.dll"] = PackageFixture.Binary("a") }, "Same.Id.nuspec");
        var b = fixture.WriteNupkg("b.nupkg", PackageFixture.Nuspec("Same.Id", "1.0.0", "<authors>A</authors>"), new Dictionary<string, byte[]> { ["lib/b.dll"] = PackageFixture.Binary("b") }, "Same.Id.nuspec");

        // Act
        var first = Identity(Options(a, assets));
        var second = Identity(Options(b, assets));

        // Assert: one UUID in the serial number and in the namespace, and it is shared by both formats of one document
        Assert.Equal(first, second);
        Assert.Matches("^urn:uuid:[0-9a-f-]{36}$", first.Serial);
        Assert.EndsWith(first.Serial.Substring("urn:uuid:".Length), first.Namespace, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a different version gives a different serial number.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_DifferentVersion_DifferentSerial()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var one = fixture.WriteNupkg("one.nupkg", PackageFixture.Nuspec("Same.Id", "1.0.0", "<authors>A</authors>"), new Dictionary<string, byte[]> { ["lib/a.dll"] = PackageFixture.Binary("a") }, "Same.Id.nuspec");
        var two = fixture.WriteNupkg("two.nupkg", PackageFixture.Nuspec("Same.Id", "1.0.1", "<authors>A</authors>"), new Dictionary<string, byte[]> { ["lib/a.dll"] = PackageFixture.Binary("a") }, "Same.Id.nuspec");

        // Act / Assert
        Assert.NotEqual(Identity(Options(one, assets)).Serial, Identity(Options(two, assets)).Serial);
    }

    /// <summary>
    ///     Proves that the random identity option gives a different serial number on each run.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_RandomIdentity_DiffersPerRun()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        SbomGenerationOptions Random() => new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            RandomIdentity = true,
        };

        // Act / Assert
        Assert.NotEqual(Identity(Random()).Serial, Identity(Random()).Serial);
    }

    /// <summary>
    ///     Proves that every payload file carries SHA-1, SHA-256 and SHA-512 hashes.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_Package_EveryFileHasSha1Sha256Sha512()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert
        Assert.NotEmpty(model.Files);
        foreach (var file in model.Files.Values)
        {
            Assert.NotNull(file.Hashes[HashAlgorithmId.Sha1]);
            Assert.NotNull(file.Hashes[HashAlgorithmId.Sha256]);
            Assert.NotNull(file.Hashes[HashAlgorithmId.Sha512]);
        }
    }

    /// <summary>
    ///     Proves that the OPC parts, the signature and the embedded manifest are not payload, while the nuspec is.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_Package_ExcludesOpcPartsAndManifest()
    {
        // Arrange: a package with the excluded parts in odd letter case
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var package = fixture.WriteNupkg(
            "parts.nupkg",
            PackageFixture.Nuspec("Parts", "1.0.0", "<authors>A</authors>"),
            new Dictionary<string, byte[]>
            {
                ["lib/Parts.dll"] = PackageFixture.Binary("parts"),
                [".signature.P7S"] = PackageFixture.Text("signature"),
                ["_Manifest/spdx_2.2/manifest.spdx.json"] = PackageFixture.Text("{}"),
                ["_RELS/extra.rels"] = PackageFixture.Text("<r/>"),
            },
            "Parts.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: only the nuspec and the library are payload
        Assert.Equal(["file:Parts.nuspec", "file:lib/Parts.dll"], model.Files.Keys.ToList());
    }

    /// <summary>
    ///     Proves that paths that differ only by case, and unsafe paths, are rejected with SBM3012.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_CaseCollidingEntries_Rejected()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var colliding = fixture.WriteNupkg(
            "collide.nupkg",
            PackageFixture.Nuspec("Collide", "1.0.0", "<authors>A</authors>"),
            new Dictionary<string, byte[]> { ["lib/Foo.dll"] = PackageFixture.Binary("a"), ["lib/foo.dll"] = PackageFixture.Binary("b") },
            "Collide.nuspec");
        var unsafePath = fixture.WriteNupkg(
            "unsafe.nupkg",
            PackageFixture.Nuspec("Unsafe", "1.0.0", "<authors>A</authors>"),
            new Dictionary<string, byte[]> { ["lib/../../evil.dll"] = PackageFixture.Binary("evil") },
            "Unsafe.nuspec");

        // Act / Assert
        Assert.Equal("SBM3012", Assert.Throws<SbomException>(() => SbomGenerator.Generate(Options(colliding, assets))).Diagnostics[0].Code);
        Assert.Equal("SBM3012", Assert.Throws<SbomException>(() => SbomGenerator.Generate(Options(unsafePath, assets))).Diagnostics[0].Code);
    }

    /// <summary>
    ///     Proves that generation needs no network: the library references no networking assembly and generation
    ///     succeeds from files only.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_NoNetwork_Succeeds()
    {
        // Arrange: the assemblies that the library references
        var references = typeof(SbomGenerator).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert: no networking reference, and a document
        Assert.DoesNotContain(references, r => r.StartsWith("System.Net", StringComparison.Ordinal));
        Assert.NotNull(result.Document.Subject);
    }

    /// <summary>
    ///     Proves that a source-only package is listed as embedded source, shipped.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_PrivateSourceOnlyPackage_ListedAsEmbedded()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert
        var polyfill = Find(model, "Polyfill");
        Assert.Equal("embedded-source", polyfill.Properties["sbommark:linkage"]);
        Assert.Equal([DependencyScope.Runtime], Scopes(model, polyfill));
    }

    /// <summary>
    ///     Proves that a bundled tool dependency contains the payload file that matches its package file.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_BundledToolDependency_ContainsMatchedFile()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = NativeBinaries(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: the file moved from the subject to the package that it matches
        var onnx = Find(model, "Microsoft.ML.OnnxRuntime");
        Assert.True(ContainsFile(model, onnx, "tools/net10.0/any/runtimes/win-x64/native/onnxruntime.dll"));
        Assert.False(ContainsFile(model, SubjectOf(model), "tools/net10.0/any/runtimes/win-x64/native/onnxruntime.dll"));
    }

    /// <summary>
    ///     Proves that an analyzer package is listed with build scope.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_AnalyzerPackage_ListedAsBuildScope()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;
        var model = document.Model;

        // Assert: build scope in the model, excluded in CycloneDX and BUILD_TOOL_OF in SPDX
        Assert.Equal([DependencyScope.Build], Scopes(model, Find(model, "Analyzer.Pkg")));
        var cdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);
        var component = TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Analyzer.Pkg");
        Assert.Equal("excluded", TestSupport.Text(component, "scope"));
        Assert.Equal(["build"], TestSupport.Properties(component, "sbommark:dependencyScope"));
        var spdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.Spdx).Bytes);
        Assert.Single(TestSupport.Array(spdx, "relationships"), r => TestSupport.Text(r, "relationshipType") == "BUILD_TOOL_OF");
    }

    /// <summary>
    ///     Proves that the project-reference assemblies of an ApiMark-shaped tool package (Antlr4, FileSystemGlobbing
    ///     and Mono.Cecil, which ApiMark 0.6.1 bundled) are all listed.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ProjectReferenceBundledAssemblies_AllListed()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert: the three third-party packages and the internal project are components, shipped
        var names = document.Components.Select(c => c.Name).ToList();
        Assert.Contains("Antlr4.Runtime.Standard", names);
        Assert.Contains("Microsoft.Extensions.FileSystemGlobbing", names);
        Assert.Contains("Mono.Cecil", names);
        Assert.Contains("Fixture.Core", names);
    }

    /// <summary>
    ///     Proves that direct and transitive dependencies are both listed.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_DirectAndTransitive_BothListed()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert: the transitive dependency is a component, reached through the direct one
        var names = document.Components.Select(c => c.Name).ToList();
        Assert.Contains("Declared.Pkg", names);
        Assert.Contains("Declared.Transitive", names);
        Assert.Contains(document.Components.Single(c => c.Name == "Declared.Pkg").DependsOn, d => d.Name == "Declared.Transitive");
    }

    /// <summary>
    ///     Proves that build dependencies are in the SBOM by default.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_Default_IncludesBuildDependencies()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert
        Assert.Contains(document.Components, c => c.Name == "SonarAnalyzer.CSharp");
        Assert.Contains(document.Components, c => c.Name == "Microsoft.SourceLink.GitHub");
    }

    /// <summary>
    ///     Proves that a build-only package stays in both SBOM formats, that the conformance rules skip it by default
    ///     and say so in one SBM7307 information, and that the strict option evaluates it (decision D54).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_BuildOnlyPackage_ConformanceSkipsItByDefault()
    {
        // Arrange: a tool that has build-only analyzers
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        SbomGenerationOptions With(bool includeExcluded) => new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConformanceProfiles = ["bsi-tr-03183-2", "ntia-2021", "cisa-2025"],
            ConformanceIncludeExcluded = includeExcluded,
        };

        // Act
        var byDefault = SbomGenerator.Generate(With(false));
        var strict = SbomGenerator.Generate(With(true));
        var (cdx, _) = TestSupport.Save(byDefault.Document, SbomFormat.CycloneDx);
        var (spdx, _) = TestSupport.Save(byDefault.Document, SbomFormat.Spdx);

        // Assert: both formats still list the analyzer, as excluded in CycloneDX
        var cdxJson = System.Text.Json.JsonElement.Parse(cdx);
        Assert.Contains(TestSupport.Array(cdxJson, "components"), c => TestSupport.Text(c, "name") == "SonarAnalyzer.CSharp" && TestSupport.Text(c, "scope") == "excluded");
        Assert.Contains(TestSupport.Array(System.Text.Json.JsonElement.Parse(spdx), "packages"), p => TestSupport.Text(p, "name") == "SonarAnalyzer.CSharp");

        // The build-only packages are not named by any warning, and one information says how many were skipped
        var warnings = byDefault.Diagnostics.Where(d => d.Severity == SbomSeverity.Warning && d.Code.StartsWith("SBM7", StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(warnings, d => d.Message.Contains("SonarAnalyzer.CSharp", StringComparison.Ordinal));
        Assert.DoesNotContain(warnings, d => d.Message.Contains("Microsoft.SourceLink.GitHub", StringComparison.Ordinal));
        var information = Assert.Single(byDefault.Diagnostics, d => d.Code == "SBM7307");
        Assert.Equal(SbomSeverity.Info, information.Severity);
        Assert.Contains("SonarAnalyzer.CSharp", information.Message, StringComparison.Ordinal);

        // The strict option evaluates them and has no information
        Assert.DoesNotContain(strict.Diagnostics, d => d.Code == "SBM7307");
        Assert.Contains(strict.Diagnostics, d => d.Code == "SBM7207" && d.Message.Contains("Microsoft.SourceLink.GitHub", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that excluding build dependencies omits them and reports SBM3013.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ExcludeBuildDependencies_OmitsThemAndReportsSbm3013()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            IncludeBuildDependencies = false,
        });

        // Assert
        Assert.DoesNotContain(result.Document.Components, c => c.Name == "SonarAnalyzer.CSharp");
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3013" && d.Severity == SbomSeverity.Info);
        Assert.Contains(result.Document.Components, c => c.Name == "Polyfill");
    }

    /// <summary>
    ///     Proves that a pack-only project (a package without code whose restore graph holds the implicit framework
    ///     packages of the SDK) gets an SBOM in both formats without them when the caller asks, with the packages that the
    ///     project references itself, and the same SBOM as before when the caller does not ask.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ExcludeImplicitPackages_PackOnlyProjectHasNoImplicitPackages()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = PackOnlyProject(fixture);
        SbomGenerationOptions With(bool excludeImplicit) => new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["netstandard2.0"] }],
            Timestamp = Timestamp,
            ExcludeImplicitPackages = excludeImplicit,
        };

        // Act
        var byDefault = SbomGenerator.Generate(With(false));
        var skipped = SbomGenerator.Generate(With(true));

        // Assert: the default lists the implicit packages in both formats, the option leaves them out of both, and the
        // package that the project references itself stays
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            var listed = Encoding.UTF8.GetString(TestSupport.Save(byDefault.Document, format).Bytes);
            var left = Encoding.UTF8.GetString(TestSupport.Save(skipped.Document, format).Bytes);
            Assert.Contains("NETStandard.Library", listed, StringComparison.Ordinal);
            Assert.Contains("Microsoft.NETCore.Platforms", listed, StringComparison.Ordinal);
            Assert.DoesNotContain("NETStandard.Library", left, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.NETCore.Platforms", left, StringComparison.Ordinal);
            Assert.Contains("Fixture.BuildTool", left, StringComparison.Ordinal);
        }

        Assert.Contains(skipped.Diagnostics, d => d.Code == "SBM3013" && d.Severity == SbomSeverity.Info);
    }

    /// <summary>
    ///     Proves that a package of the package type <c>DotnetTool</c> gets an application subject in both formats with
    ///     no option and no extra property (CycloneDX <c>application</c>, SPDX <c>APPLICATION</c>), that a kind that the
    ///     caller names wins, and that the same package without the package type stays a library.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_DotnetToolPackageType_SubjectIsApplication()
    {
        // Arrange
        using var fixture = new PackageFixture();
        string Pack(string name, string packageTypes) => fixture.WriteNupkg(
            name + ".1.0.0.nupkg",
            PackageFixture.Nuspec(name, "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>" + packageTypes),
            new Dictionary<string, byte[]> { ["tools/readme.txt"] = PackageFixture.Text("a tool") },
            name + ".nuspec");
        var tool = Pack("Sample.Tool", "<packageTypes><packageType name=\"DotnetTool\" /></packageTypes>");
        var plain = Pack("Sample.Lib", string.Empty);
        static SbomGenerationOptions With(string package, string? kind = null) => new() { PackagePath = package, SubjectKind = kind, Timestamp = Timestamp };

        // Act
        var inferred = SbomGenerator.Generate(With(tool)).Document;
        var explicitLibrary = SbomGenerator.Generate(With(tool, "library")).Document;
        var withoutType = SbomGenerator.Generate(With(plain)).Document;

        // Assert: the inferred application in both formats, with no option and no property that records the inference
        var cdx = TestSupport.SaveJson(inferred.Model, SbomFormat.CycloneDx).Root;
        var spdx = TestSupport.SaveJson(inferred.Model, SbomFormat.Spdx).Root;
        Assert.Equal("application", TestSupport.Text(cdx.GetProperty("metadata").GetProperty("component"), "type"));
        Assert.Equal("APPLICATION", TestSupport.Text(TestSupport.SpdxPackage(spdx, "Sample.Tool"), "primaryPackagePurpose"));

        // The explicit kind wins, and a package without the package type is a library in both formats a package without the package type is a library in both formats
        foreach (var (document, type, purpose) in new[] { (explicitLibrary, "library", "LIBRARY"), (withoutType, "library", "LIBRARY") })
        {
            var cdxOther = TestSupport.SaveJson(document.Model, SbomFormat.CycloneDx).Root;
            var spdxOther = TestSupport.SaveJson(document.Model, SbomFormat.Spdx).Root;
            Assert.Equal(type, TestSupport.Text(cdxOther.GetProperty("metadata").GetProperty("component"), "type"));
            Assert.Equal(purpose, TestSupport.Text(TestSupport.SpdxPackage(spdxOther, document.Subject!.Name), "primaryPackagePurpose"));
        }
    }

    /// <summary>
    ///     Proves that a packable project reference becomes a NuGet dependency with the version actually built.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_PackableProjectReference_NuGetDependencyWithBuiltVersion()
    {
        // Arrange: a library that references a packable library; the nuspec range is a lower bound
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("Fixture.App").Project("Fixture.Shared", "2.5.0", ["Fixture.Shared.dll"]).Write();
        var package = fixture.WriteNupkg(
            "fixture.app.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.App", "1.0.0", "<authors>DEMA Consulting</authors>", new Dictionary<string, string> { ["Fixture.Shared"] = "2.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.App.dll"] = PackageFixture.Binary("app") },
            "Fixture.App.nuspec");

        // Act
        var document = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert
        var shared = Assert.Single(document.Subject!.DependsOn);
        Assert.Equal("pkg:nuget/Fixture.Shared@2.5.0", shared.Purl);
    }

    /// <summary>
    ///     Proves that a bundled project that is published in the same release keeps its real package identity.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_BundledPublishedProject_ContainedWithRealPurl()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var model = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            PublishedProjects = ["Fixture.Core"],
        }));

        // Assert: contained, with the package identity, and shipping the project's DLL
        var core = Find(model, "Fixture.Core");
        Assert.Equal("pkg:nuget/Fixture.Core@1.2.3", core.Purl);
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.Kind == RelationshipKind.Contains && r.To == core.Key);
        Assert.True(ContainsFile(model, core, "tools/net10.0/any/Fixture.Core.dll"));
    }

    /// <summary>
    ///     Proves that a published project whose restored version is the unset <c>0.0.0</c> takes the version of the
    ///     package (the projects of a release are built with one version), and not an unresolved component (SBM3017).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_PublishedProjectWithUnsetRestoreVersion_TakesVersionOfPackage()
    {
        // Arrange: the restore ran before the version was set, so the assets file says 0.0.0
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture, "0.0.0");

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            PublishedProjects = ["Fixture.Core"],
        });

        // Assert: the identity is the package of the same release, and nothing is unresolved
        var core = Find(ModelOf(result), "Fixture.Core");
        Assert.Equal("pkg:nuget/Fixture.Core@1.2.3", core.Purl);
        Assert.Equal("1.2.3", core.Version);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3017");
    }

    /// <summary>
    ///     Proves that an <c>id=version</c> entry of the published projects names the version of that project.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_PublishedProjectEntryWithVersion_UsesThatVersion()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture, "0.0.0");
        var model = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            PublishedProjects = ["Fixture.Core=2.0.0"],
        }));

        // Assert
        Assert.Equal("pkg:nuget/Fixture.Core@2.0.0", Find(model, "Fixture.Core").Purl);
    }

    /// <summary>
    ///     Proves that an entry of the published projects with a version that is not a package version, or with no id,
    ///     is the error SBM3044 and is not guessed at.
    /// </summary>
    /// <param name="entry">The entry.</param>
    [Theory]
    [InlineData("Fixture.Core=not-a-version")]
    [InlineData("Fixture.Core=")]
    [InlineData("=1.0.0")]
    public void SbomMarkCore_Generate_PublishedProjectEntryInvalid_ThrowsSbm3044(string entry)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);

        // Act
        var exception = Assert.Throws<SbomException>(() => SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            PublishedProjects = [entry],
        }));

        // Assert: one error that names the entry
        var diagnostic = Assert.Single(exception.Diagnostics, d => d.Code == "SBM3044");
        Assert.Equal(SbomSeverity.Error, diagnostic.Severity);
        Assert.Contains(entry, diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the restore data of a bundled project makes the project, its own assemblies, its project
    ///     references and its packages components of the package that bundles them (a task package that ships a tool
    ///     under <c>tools/</c>), with purls, licenses and the files that each one ships.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_BundledAssetsBinding_AttributesTheBundledToolAndItsGraph()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingATool(fixture);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            PublishedProjects = ["Fixture.Core", "Fixture.Tool"],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert: the tool and the core library are published siblings with the version of the package
        var tool = Find(model, "Fixture.Tool");
        var core = Find(model, "Fixture.Core");
        var antlr = Find(model, "Antlr4.Runtime.Standard");
        Assert.Equal("pkg:nuget/Fixture.Tool@3.4.5", tool.Purl);
        Assert.Equal("pkg:nuget/Fixture.Core@3.4.5", core.Purl);
        Assert.Equal("pkg:nuget/Antlr4.Runtime.Standard@4.13.1", antlr.Purl);
        Assert.Equal("BSD-3-Clause", result.Document.Components.Single(c => c.Name == "Antlr4.Runtime.Standard").License);

        // The subject contains the tool and the core library; the tool depends on the core library and the package
        var subject = SubjectOf(model);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.Contains && r.To == tool.Key);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.Contains && r.To == core.Key);
        Assert.Contains(model.Relationships, r => r.From == tool.Key && r.Kind == RelationshipKind.DependsOn && r.To == core.Key);
        Assert.Contains(model.Relationships, r => r.From == core.Key && r.Kind == RelationshipKind.DependsOn && r.To == antlr.Key);

        // Every shipped binary belongs to the component that brought it, none is unattributed (SBM3016)
        Assert.True(ContainsFile(model, tool, "tools/net10.0/Fixture.Tool.dll"));
        Assert.True(ContainsFile(model, tool, "tools/net10.0/Fixture.Tool.exe"));
        Assert.True(ContainsFile(model, tool, "tools/net10.0/Fixture.Tool.deps.json"));
        Assert.True(ContainsFile(model, tool, "tools/net10.0/Fixture.Tool.runtimeconfig.json"));
        Assert.True(ContainsFile(model, core, "tools/net10.0/Fixture.Core.xml"));
        Assert.True(ContainsFile(model, core, "tools/net10.0/Fixture.Core.dll"));
        Assert.True(ContainsFile(model, antlr, "tools/net10.0/Antlr4.Runtime.Standard.dll"));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that a bundled project that is not published is a first-party component with a generic purl and no NuGet
    ///     purl, as an internal bundled project reference is, and that the graph beneath it is attributed all the same.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_BundledAssetsBindingNotPublished_FirstPartyComponentWithGraph()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, ownAssets, toolAssets) = PackageBundlingATool(fixture);
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets =
            [
                new SbomAssetsBinding { Path = ownAssets, TargetFrameworks = ["net10.0"] },
                new SbomAssetsBinding { Path = toolAssets, TargetFrameworks = ["net10.0"], Bundled = true },
            ],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert
        Assert.Equal("pkg:generic/Fixture.Tool@3.4.5", Find(model, "Fixture.Tool").Purl);
        Assert.Equal("pkg:generic/Fixture.Core@3.4.5", Find(model, "Fixture.Core").Purl);
        Assert.Equal("pkg:nuget/Antlr4.Runtime.Standard@4.13.1", Find(model, "Antlr4.Runtime.Standard").Purl);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that the icon or readme at the root of a package is the package's own file even when a dependency
    ///     ships a byte-identical one (two packages of one vendor share their icon).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_RootDocumentIdenticalToDependencyFile_StaysWithSubject()
    {
        // Arrange: the dependency has an Icon.png that is byte-identical to the one of the package
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Vendor.Dep", "1.0.0", "<authors>Vendor</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]> { ["lib/net10.0/Vendor.Dep.dll"] = PackageFixture.Binary("dep"), ["Icon.png"] = PackageFixture.Text("icon") });
        var assets = fixture.Assets("Fixture.App")
            .Package("Vendor.Dep", "1.0.0", ["lib/net10.0/Vendor.Dep.dll", "Icon.png"], direct: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.app.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.App", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Fixture.App.dll"] = PackageFixture.Binary("app"),
                ["lib/net10.0/Vendor.Dep.dll"] = PackageFixture.Binary("dep"),
                ["Icon.png"] = PackageFixture.Text("icon"),
            },
            "Fixture.App.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert: the binary belongs to the dependency, the icon to the subject
        Assert.True(ContainsFile(model, Find(model, "Vendor.Dep"), "lib/net10.0/Vendor.Dep.dll"));
        Assert.False(ContainsFile(model, Find(model, "Vendor.Dep"), "Icon.png"));
        Assert.True(ContainsFile(model, SubjectOf(model), "Icon.png"));
    }

    /// <summary>
    ///     Proves decision D67 for the whole library: a bundled first-party project states complete dependencies and
    ///     contents and carries the hashes of the assembly that ships, in both formats, with the sources recorded, and a
    ///     third-party package that the same package ships stays as it was (unknown contents).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_BundledProject_StatesCompletenessAndCarriesAssemblyHashes()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);
        var core = Find(model, "Fixture.Core");
        var bytes = PackageFixture.Binary("core");

        // Assert: the statements and the hashes of the shipped assembly
        Assert.Equal((Completeness.Complete, Completeness.Complete), (core.DependencyCompleteness, core.ContentCompleteness));
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA512.HashData(bytes)), core.Hashes[HashAlgorithmId.Sha512]);
        Assert.Equal("Fixture.Core.dll", core.FileName);
        Assert.Equal("build", core.Properties["sbommark:completenessSource"]);
        Assert.Equal("payload", core.Properties["sbommark:hashSource"]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM7206" or "SBM7208" && d.Message.Contains("Fixture.Core", StringComparison.Ordinal));

        // Assert: both formats say so, and the third-party package is unchanged
        var cdx = Encoding.UTF8.GetString(TestSupport.Save(result.Document, SbomFormat.CycloneDx).Bytes);
        var spdx = Encoding.UTF8.GetString(TestSupport.Save(result.Document, SbomFormat.Spdx).Bytes);
        Assert.Contains("\"name\": \"sbommark:completenessSource\"", cdx, StringComparison.Ordinal);
        Assert.Contains("sbommark:hashSource=payload", spdx, StringComparison.Ordinal);
        Assert.Equal(Completeness.Unknown, Find(model, "Mono.Cecil").ContentCompleteness);
    }

    /// <summary>
    ///     Proves that a bundled internal project is a first-party component with a generic purl and no NuGet purl.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_BundledInternalProject_FirstPartyGenericPurl()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;
        var core = document.Components.Single(c => c.Name == "Fixture.Core");

        // Assert: the generic purl (decision D51), the release version, supplier and license of the repository
        Assert.Equal("pkg:generic/Fixture.Core@1.2.3", core.Purl);
        Assert.Equal("1.2.3", core.Version);
        Assert.Equal("DEMA Consulting", core.Supplier);
        Assert.Equal("MIT", core.License);
        Assert.DoesNotContain("pkg:nuget/Fixture.Core", Encoding.UTF8.GetString(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that two sibling packages of one release give the same third-party component the same identity: the
    ///     purl and the bom-ref in CycloneDX and the SPDX identifier source are derived from the canonical identity.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_SiblingPackages_SameIdentityForSameComponent()
    {
        // Arrange: two packages that bundle the same third-party package
        using var fixture = new PackageFixture();
        var (toolPackage, toolAssets) = ToolBundlingProjectReferences(fixture);
        var sibling = fixture.WriteNupkg(
            "sibling.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Sibling", "1.2.3", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/DemaConsulting.Fixture.Sibling.dll"] = PackageFixture.Binary("sibling"),
                ["tools/net10.0/any/Mono.Cecil.dll"] = PackageFixture.Binary("cecil"),
            },
            "DemaConsulting.Fixture.Sibling.nuspec");

        // Act
        var first = SbomGenerator.Generate(Options(toolPackage, toolAssets)).Document;
        var second = SbomGenerator.Generate(Options(sibling, toolAssets)).Document;

        // Assert: the component has one identity in both documents and both formats
        Assert.Equal(first.Components.Single(c => c.Name == "Mono.Cecil").Purl, second.Components.Single(c => c.Name == "Mono.Cecil").Purl);
        static string BomRef(SbomDocument document) => TestSupport.Text(
            TestSupport.AllCdxComponents(System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes)).First(c => TestSupport.Text(c, "name") == "Mono.Cecil"),
            "bom-ref")!;
        Assert.Equal(BomRef(first), BomRef(second));
    }

    /// <summary>
    ///     Proves that a bundled DLL records the target framework of the assets that it was restored for.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_BundledDllWithOtherTfm_RecordsShippedTfm()
    {
        // Arrange: the bundled package is restored for net8.0 only, while the package is also built for net10.0
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Old.Tfm", "1.0.0", "<authors>A</authors><license type=\"expression\">MIT</license>", new Dictionary<string, byte[]> { ["lib/net8.0/Old.Tfm.dll"] = PackageFixture.Binary("oldtfm") });
        var assets = fixture.Assets("Fixture.Tfm", "net8.0", "net10.0")
            .Package("Old.Tfm", "1.0.0", ["lib/net8.0/Old.Tfm.dll"], direct: true, suppress: true, frameworks: ["net8.0"])
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.tfm.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Tfm", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]> { ["lib/net8.0/Old.Tfm.dll"] = PackageFixture.Binary("oldtfm"), ["lib/net8.0/Fixture.Tfm.dll"] = PackageFixture.Binary("tfm") },
            "Fixture.Tfm.nuspec");

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets, "net8.0", "net10.0")));

        // Assert
        var component = Find(model, "Old.Tfm");
        Assert.Equal("net8.0", component.Properties["sbommark:targetFrameworks"]);
        Assert.True(ContainsFile(model, component, "lib/net8.0/Old.Tfm.dll"));
    }

    /// <summary>
    ///     Proves that the subject is never its own dependency and that no component has the version 0.0.0.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_NoSelfReferenceAndNoZeroVersion()
    {
        // Arrange: the assets file lists the packaged project itself
        using var fixture = new PackageFixture();
        var assets = fixture.Assets("Fixture.Self").Project("Fixture.Self", "0.0.0", ["Fixture.Self.dll"]).Write();
        var package = fixture.WriteNupkg(
            "fixture.self.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Self", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Self.dll"] = PackageFixture.Binary("self") },
            "Fixture.Self.nuspec");

        // Act
        var document = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert
        Assert.Empty(document.Subject!.DependsOn);
        Assert.DoesNotContain(document.Components, c => c.Version == "0.0.0");
    }

    /// <summary>
    ///     Proves that every DLL that an ApiMark-shaped tool package ships maps to a component.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_EveryShippedDll_MapsToComponent()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var result = SbomGenerator.Generate(Options(package, assets));
        var model = ModelOf(result);

        // Assert: five DLLs, each contained by a component of the model, and none unattributed
        var dlls = model.Files.Values.Where(f => f.Path.EndsWith(".dll", StringComparison.Ordinal)).ToList();
        Assert.Equal(5, dlls.Count);
        Assert.All(dlls, dll => Assert.Contains(model.Relationships, r => r.Kind == RelationshipKind.Contains && r.To == dll.Key && model.Components.ContainsKey(r.From)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that a binary that no component accounts for is reported with SBM3016.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_UnattributedBinary_WarnsSbm3016()
    {
        // Arrange: a native library next to the tool that no package and no project explains
        using var fixture = new PackageFixture();
        var (_, assets) = ToolBundlingProjectReferences(fixture);
        var package = fixture.WriteNupkg(
            "unknown.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Tool", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]> { ["tools/net10.0/any/DemaConsulting.Fixture.Tool.dll"] = PackageFixture.Binary("tool"), ["tools/net10.0/any/libmystery.so"] = PackageFixture.ElfBinary("mystery") },
            "DemaConsulting.Fixture.Tool.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3016" && d.Message.Contains("libmystery.so"));
    }

    /// <summary>
    ///     Proves that the generated SBOM has the NTIA minimum elements for every component: supplier, name,
    ///     version, a unique identifier, the dependency relationship, the author and the timestamp.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_Package_HasNtiaMinimumElements()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert
        Assert.All(document.Components, c =>
        {
            Assert.False(string.IsNullOrEmpty(c.Name));
            Assert.False(string.IsNullOrEmpty(c.Version));
            Assert.False(string.IsNullOrEmpty(c.Supplier));
            Assert.False(string.IsNullOrEmpty(c.Purl));
        });
        Assert.NotEmpty(document.Authors);
        Assert.Equal(DateTimeOffset.Parse(Timestamp, System.Globalization.CultureInfo.InvariantCulture), document.Timestamp);
        Assert.NotEmpty(document.Subject!.DependsOn);
    }

    /// <summary>
    ///     Proves that a leaf package is a known-empty dependency set in both formats.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_LeafPackage_KnownEmptyInBothFormats()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;
        var cdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);
        var spdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.Spdx).Bytes);

        // Assert: CycloneDX has an empty dependsOn for the leaf, and SPDX says DEPENDS_ON NONE
        var leafRef = TestSupport.Text(TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Declared.Transitive"), "bom-ref");
        var dependency = TestSupport.Array(cdx, "dependencies").First(d => TestSupport.Text(d, "ref") == leafRef);
        Assert.Empty(TestSupport.Array(dependency, "dependsOn"));
        Assert.Contains(TestSupport.Array(spdx, "relationships"), r => TestSupport.Text(r, "relationshipType") == "DEPENDS_ON" && TestSupport.Text(r, "relatedSpdxElement") == "NONE");
    }

    /// <summary>
    ///     Proves that an unmatched nuspec dependency is an unknown dependency set in both formats.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_UnmatchedNuspecDependency_UnknownInBothFormats()
    {
        // Arrange: the nuspec declares a dependency that the restore data lacks
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var package = fixture.WriteNupkg(
            "unmatched.nupkg",
            PackageFixture.Nuspec("Unmatched", "1.0.0", "<authors>DEMA Consulting</authors>", new Dictionary<string, string> { ["Missing.Pkg"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Unmatched.dll"] = PackageFixture.Binary("unmatched") },
            "Unmatched.nuspec");

        // Act
        var document = SbomGenerator.Generate(Options(package, assets)).Document;
        var cdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);
        var spdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.Spdx).Bytes);

        // Assert: CycloneDX has an unknown aggregate for the dependency, SPDX states nothing (GitHub issue #97)
        var missingRef = TestSupport.Text(TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Missing.Pkg"), "bom-ref");
        Assert.Contains(TestSupport.Array(cdx, "compositions"), c => TestSupport.Text(c, "aggregate") == "unknown" && TestSupport.Array(c, "dependencies").Any(d => d.GetString() == missingRef));
        Assert.DoesNotContain(TestSupport.Array(spdx, "relationships"), r => TestSupport.Text(r, "relationshipType") == "DEPENDS_ON" && TestSupport.Text(r, "relatedSpdxElement") == "NOASSERTION");
    }

    /// <summary>
    ///     Proves that a stale restore is warned about with SBM3014.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_StaleAssets_WarnsSbm3014()
    {
        // Arrange: the nuspec requires a newer version than the restore resolved
        using var fixture = new PackageFixture();
        var (_, assets) = DeclaredDependencies(fixture);
        var package = fixture.WriteNupkg(
            "stale.nupkg",
            PackageFixture.Nuspec("Stale", "1.0.0", "<authors>DEMA Consulting</authors>", new Dictionary<string, string> { ["Declared.Pkg"] = "[5.0.0, )" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Stale.dll"] = PackageFixture.Binary("stale") },
            "Stale.nuspec");

        // Act
        var result = SbomGenerator.Generate(Options(package, assets));

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3014" && d.Severity == SbomSeverity.Warning);
    }

    /// <summary>
    ///     Proves that an extra assets file without target frameworks is rejected with SBM3002.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_UnboundExtraAssets_ErrorSbm3002()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = Timestamp,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }, new SbomAssetsBinding { Path = assets }],
        };

        // Act / Assert
        Assert.Contains(Assert.Throws<SbomException>(() => SbomGenerator.Generate(options)).Diagnostics, d => d.Code == "SBM3002");
    }

    /// <summary>
    ///     Proves that the CycloneDX output carries the BSI fields that generation can derive: the SBOM creator with
    ///     a URL, the component creator, the file name, the executable, archive and structured properties, the
    ///     SHA-512 of the deployable component with its URL, and the source repository.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_Package_CycloneDxCarriesBsiFields()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;
        var cdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);

        // Assert: the SBOM creator, and the properties and references of a dependency component
        var creator = cdx.GetProperty("metadata").GetProperty("manufacturer");
        Assert.Equal("DEMA Consulting", TestSupport.Text(creator, "name"));
        Assert.Contains("https://example.org/lib", creator.GetProperty("url").EnumerateArray().Select(u => u.GetString()));
        var declared = TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Declared.Pkg");
        Assert.Equal(["declared.pkg.1.0.0.nupkg"], TestSupport.Properties(declared, "bsi:component:filename"));
        Assert.Equal(["non-executable"], TestSupport.Properties(declared, "bsi:component:executable"));
        Assert.Equal(["archive"], TestSupport.Properties(declared, "bsi:component:archive"));
        Assert.Equal(["structured"], TestSupport.Properties(declared, "bsi:component:structured"));
        Assert.Contains(TestSupport.Array(declared, "hashes"), h => TestSupport.Text(h, "alg") == "SHA-512");
        Assert.Contains(TestSupport.Array(declared, "externalReferences"), r => TestSupport.Text(r, "type") == "distribution");
    }

    /// <summary>
    ///     Proves that a third-party component has no concluded license by default.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ThirdPartyDefault_NoConcluded()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var model = ModelOf(SbomGenerator.Generate(Options(package, assets)));

        // Assert
        var declared = Find(model, "Declared.Pkg");
        Assert.Equal("Apache-2.0", declared.DeclaredLicense.ToString());
        Assert.False(declared.ConcludedLicense.IsExpression);
        Assert.Null(declared.ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that the caller opt-in concludes the declared license with its provenance.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ConcludeFromDeclared_ConcludedWithProvenance()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConcludeFromDeclared = true,
        }).Document;
        var cdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);

        // Assert: the provenance is written with the concluded license
        var component = TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Declared.Pkg");
        Assert.Contains("declared-copy", component.GetRawText(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Creates the options of the declared-dependencies scenario with reviewed license conclusions.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="package">The package path.</param>
    /// <param name="assets">The assets file path.</param>
    /// <param name="conclusions">The conclusions.</param>
    /// <param name="decoration">The decoration text after the schema line, or null.</param>
    /// <param name="concludeFromDeclared">Whether the declared license is copied.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions ConclusionOptions(
        PackageFixture fixture,
        string package,
        string assets,
        SbomLicenseConclusion[] conclusions,
        string? decoration = null,
        bool concludeFromDeclared = false) =>
        new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            ConcludeFromDeclared = concludeFromDeclared,
            LicenseConclusions = conclusions,
            Decoration = decoration == null ? null : SbomDecoration.Parse("schema: sbommark-decoration/1\n" + decoration, "gen.yaml", null),
        };

    /// <summary>
    ///     Proves that a reviewed conclusion is applied to the package of the graph in both formats: the concluded
    ///     license that differs from the declared one, the review provenance and the reason, and that it satisfies the
    ///     BSI distribution license rule for that package.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ReviewedConclusion_ConcludedInBothFormatsAndSatisfiesSbm7207()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var result = SbomGenerator.Generate(ConclusionOptions(
            fixture,
            package,
            assets,
            [new SbomLicenseConclusion { PackageId = "declared.pkg", Version = "1.0.0", License = "MIT", Reason = "Reviewed the license file of the package." }]));
        var cdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(result.Document, SbomFormat.CycloneDx).Bytes);
        var spdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(result.Document, SbomFormat.Spdx).Bytes);

        // Assert: the model
        var component = Find(ModelOf(result), "Declared.Pkg");
        Assert.Equal("Apache-2.0", component.DeclaredLicense.ToString());
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (component.ConcludedLicense.ToString(), component.ConcludedProvenance!.Value));

        // Assert: CycloneDX acknowledges the concluded license with the review provenance, and keeps the reason
        var written = TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Declared.Pkg");
        var concluded = TestSupport.Array(written, "licenses").Select(l => l.GetProperty("license")).Single(l => TestSupport.Text(l, "acknowledgement") == "concluded");
        Assert.Equal("MIT", TestSupport.Text(concluded, "id"));
        Assert.Equal(["review"], TestSupport.Properties(concluded, "sbommark:licenseProvenance"));
        Assert.Equal(["Reviewed the license file of the package."], TestSupport.Properties(written, "sbommark:licenseReason"));

        // Assert: SPDX concludes it and explains it in the license comments
        var spdxPackage = TestSupport.SpdxPackage(spdx, "Declared.Pkg");
        Assert.Equal("MIT", TestSupport.Text(spdxPackage, "licenseConcluded"));
        Assert.Contains("reviewed by the SBOM creator: Reviewed the license file of the package.", TestSupport.Text(spdxPackage, "licenseComments"), StringComparison.Ordinal);

        // Assert: the distribution license rule no longer names the reviewed package, only the one that is left
        var finding = Assert.Single(result.Diagnostics, d => d.Code == "SBM7207");
        Assert.DoesNotContain("Declared.Pkg", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Declared.Transitive", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3046" or "SBM3047");
    }

    /// <summary>
    ///     Proves that a version range with a declared license guard is applied in both formats and that both record the
    ///     reviewed declared license next to the reason, and that a guard that no longer matches is the warning SBM3049 in
    ///     the result, with nothing concluded (decision D55).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ReviewedConclusion_RangeAndDeclaredGuard_RecordedInBothFormatsOrWarnsSbm3049()
    {
        // Arrange: Declared.Pkg 1.0.0 declares Apache-2.0
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);

        // Act: a major-version range with the declared license in another spelling, and then a stale declared license
        var reviewed = SbomGenerator.Generate(ConclusionOptions(
            fixture,
            package,
            assets,
            [new() { PackageId = "Declared.Pkg", Version = "[1.0.0, 2.0.0)", Declared = " apache-2.0 ", License = "MIT", Reason = "Reviewed the license file of the package." }]));
        var stale = SbomGenerator.Generate(ConclusionOptions(
            fixture,
            package,
            assets,
            [new() { PackageId = "Declared.Pkg", Version = "[1.0.0, 2.0.0)", Declared = "MIT", License = "MIT", Reason = "Reviewed the license file of the package." }]));
        var cdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(reviewed.Document, SbomFormat.CycloneDx).Bytes);
        var spdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(reviewed.Document, SbomFormat.Spdx).Bytes);

        // Assert: applied without warnings, the model keeps the canonical reviewed declared license
        Assert.DoesNotContain(reviewed.Diagnostics, d => d.Code is "SBM3046" or "SBM3047" or "SBM3049");
        var component = Find(ModelOf(reviewed), "Declared.Pkg");
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (component.ConcludedLicense.ToString(), component.ConcludedProvenance!.Value));
        Assert.Equal("Apache-2.0", component.Properties["sbommark:licenseReviewedDeclared"]);

        // Assert: CycloneDX carries the property next to the reason, SPDX in the package comment
        var written = TestSupport.AllCdxComponents(cdx).First(c => TestSupport.Text(c, "name") == "Declared.Pkg");
        Assert.Equal(["Apache-2.0"], TestSupport.Properties(written, "sbommark:licenseReviewedDeclared"));
        Assert.Equal(["Reviewed the license file of the package."], TestSupport.Properties(written, "sbommark:licenseReason"));
        var spdxPackage = TestSupport.SpdxPackage(spdx, "Declared.Pkg");
        Assert.Contains("sbommark:licenseReviewedDeclared=Apache-2.0", TestSupport.Text(spdxPackage, "comment"), StringComparison.Ordinal);

        // Assert: the stale guard is one warning that names both licenses, and nothing is concluded for the package
        var warning = Assert.Single(stale.Diagnostics, d => d.Code == "SBM3049");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("declared license changed since review: was MIT, now Apache-2.0", warning.Message, StringComparison.Ordinal);
        var notConcluded = Find(ModelOf(stale), "Declared.Pkg");
        Assert.Null(notConcluded.ConcludedProvenance);
        Assert.False(notConcluded.Properties.ContainsKey("sbommark:licenseReviewedDeclared"));
        Assert.DoesNotContain(stale.Diagnostics, d => d.Code is "SBM3046" or "SBM3047");
    }

    /// <summary>
    ///     Proves the precedence of the concluded license: a decoration outranks a reviewed conclusion, which outranks
    ///     the declared copy of <see cref="SbomGenerationOptions.ConcludeFromDeclared"/>.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ReviewedConclusion_PrecedenceDecorationThenItemThenDeclaredCopy()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        SbomLicenseConclusion[] conclusions = [new() { PackageId = "Declared.Pkg", Declared = "Apache-2.0", License = "MIT", Reason = "Reviewed." }];

        // Act: the declared copy alone, with the item, and with the item and a decoration
        var copy = Find(ModelOf(SbomGenerator.Generate(ConclusionOptions(fixture, package, assets, [], concludeFromDeclared: true))), "Declared.Pkg");
        var item = Find(ModelOf(SbomGenerator.Generate(ConclusionOptions(fixture, package, assets, conclusions, concludeFromDeclared: true))), "Declared.Pkg");
        var decorated = SbomGenerator.Generate(ConclusionOptions(
            fixture,
            package,
            assets,
            conclusions,
            "overrides:\n  - match: { name: Declared.Pkg }\n    concluded-license: BSD-3-Clause\n",
            concludeFromDeclared: true));
        var decoratedComponent = Find(ModelOf(decorated), "Declared.Pkg");
        var unrelated = Find(
            ModelOf(SbomGenerator.Generate(ConclusionOptions(
                fixture,
                package,
                assets,
                conclusions,
                "overrides:\n  - match: { name: Declared.Pkg }\n    dependencies-complete: true\n"))),
            "Declared.Pkg");

        // Assert: declared copy < item < decoration; a decoration that states no conclusion keeps the item
        Assert.Equal(("Apache-2.0", LicenseProvenance.DeclaredCopy), (copy.ConcludedLicense.ToString(), copy.ConcludedProvenance!.Value));
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (item.ConcludedLicense.ToString(), item.ConcludedProvenance!.Value));
        Assert.Equal(("BSD-3-Clause", LicenseProvenance.Decoration), (decoratedComponent.ConcludedLicense.ToString(), decoratedComponent.ConcludedProvenance!.Value));
        Assert.False(decoratedComponent.Properties.ContainsKey("sbommark:licenseReason"));
        Assert.False(decoratedComponent.Properties.ContainsKey("sbommark:licenseReviewedDeclared"));
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (unrelated.ConcludedLicense.ToString(), unrelated.ConcludedProvenance!.Value));
        Assert.Equal("Reviewed.", unrelated.Properties["sbommark:licenseReason"]);
        Assert.Equal("Apache-2.0", unrelated.Properties["sbommark:licenseReviewedDeclared"]);
    }

    /// <summary>
    ///     Proves that a version that the graph does not resolve and a package that it does not contain are warnings of
    ///     the result, not applied, and that the conclusion of a package that is there still is.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ReviewedConclusion_StaleAndUnusedWarn()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var result = SbomGenerator.Generate(ConclusionOptions(
            fixture,
            package,
            assets,
            [
                new() { PackageId = "Declared.Pkg", Version = "9.9.9", License = "MIT", Reason = "Reviewed." },
                new() { PackageId = "Example.Missing", License = "MIT", Reason = "Reviewed." },
                new() { PackageId = "Declared.Transitive", License = "Apache-2.0", Reason = "Reviewed." },
            ]));

        // Assert: one warning of each code, and the matching conclusion is applied
        var stale = Assert.Single(result.Diagnostics, d => d.Code == "SBM3046");
        var unused = Assert.Single(result.Diagnostics, d => d.Code == "SBM3047");
        Assert.Equal(SbomSeverity.Warning, stale.Severity);
        Assert.Contains("Declared.Pkg 9.9.9", stale.Message, StringComparison.Ordinal);
        Assert.Contains("Example.Missing", unused.Message, StringComparison.Ordinal);
        var model = ModelOf(result);
        Assert.Null(Find(model, "Declared.Pkg").ConcludedProvenance);
        Assert.Equal(LicenseProvenance.Reviewed, Find(model, "Declared.Transitive").ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that an invalid reviewed conclusion is the error SBM3048 that is thrown before anything is read: the
    ///     package does not exist, and the error is still that of the conclusion, with one error per conclusion.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_InvalidConclusion_ThrowsSbm3048BeforeEngine()
    {
        // Arrange: a package that does not exist, so that the engine would fail with SBM3007
        var options = new SbomGenerationOptions
        {
            PackagePath = Path.Join(Path.GetTempPath(), "missing-" + Guid.NewGuid().ToString("N") + ".nupkg"),
            LicenseConclusions =
            [
                new() { PackageId = "Example.Library", License = "NOT A LICENSE", Reason = "Reviewed." },
                new() { PackageId = "Example.Other", License = "MIT", Reason = "" },
            ],
        };

        // Act
        var exception = Assert.Throws<SbomException>(() => SbomGenerator.Generate(options));

        // Assert
        Assert.Equal(["SBM3048", "SBM3048"], exception.Diagnostics.Select(d => d.Code));
        Assert.All(exception.Diagnostics, d => Assert.Equal(SbomSeverity.Error, d.Severity));
    }

    /// <summary>
    ///     Proves that a reviewed conclusion resolves the license of a package that declares none: the warning SBM3004
    ///     is not reported for it (decision D50 skips a component whose concluded license is an expression).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ReviewedConclusion_ResolvesSbm3004()
    {
        // Arrange: a dependency whose nuspec names no license
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Unlicensed.Pkg", "1.0.0", "<authors>Example Authors</authors>");
        var assets = fixture.Assets("Fixture.Lib")
            .Package("Unlicensed.Pkg", "1.0.0", ["lib/net10.0/Unlicensed.Pkg.dll"], direct: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec(
                "Fixture.Lib",
                "1.0.0",
                "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>",
                new Dictionary<string, string> { ["Unlicensed.Pkg"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");

        // Act: without and with the conclusion
        var without = SbomGenerator.Generate(ConclusionOptions(fixture, package, assets, []));
        var with = SbomGenerator.Generate(ConclusionOptions(
            fixture,
            package,
            assets,
            [new() { PackageId = "Unlicensed.Pkg", License = "MIT", Reason = "Reviewed the repository license file." }]));

        // Assert
        Assert.Contains(without.Diagnostics, d => d.Code == "SBM3004");
        Assert.DoesNotContain(with.Diagnostics, d => d.Code == "SBM3004");
        Assert.Equal("MIT", Find(ModelOf(with), "Unlicensed.Pkg").ConcludedLicense.ToString());
    }

    /// <summary>
    ///     Proves that the subject is never concluded, even when its name equals the package id of a conclusion.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_ConclusionNamingSubject_SubjectKeepsFirstPartyConclusion()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var result = SbomGenerator.Generate(ConclusionOptions(
            fixture,
            package,
            assets,
            [new() { PackageId = "Fixture.Lib", License = "Apache-2.0", Reason = "Reviewed." }]));

        // Assert: the subject stays first-party and the conclusion is unused
        var subject = SubjectOf(ModelOf(result));
        Assert.Equal(("MIT", LicenseProvenance.FirstParty), (subject.ConcludedLicense.ToString(), subject.ConcludedProvenance!.Value));
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3047");
    }

    /// <summary>
    ///     Proves that the subject has a concluded license because the creator is the licensor.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_Subject_ConcludedFirstParty()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var subject = SubjectOf(ModelOf(SbomGenerator.Generate(Options(package, assets))));

        // Assert
        Assert.Equal("MIT", subject.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.FirstParty, subject.ConcludedProvenance);
    }

    /// <summary>
    ///     Proves that the Markdown report of the fixture matches its golden file.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Report_Golden_MatchesExpected()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;

        // Assert: the default report, and the full report with grouping, build tools and transitive dependencies
        Reporting.GoldenFiles.AssertMatches("report-default.md", Reporting.ReportTestSupport.Report(document));
        Reporting.GoldenFiles.AssertMatches(
            "report-full.md",
            Reporting.ReportTestSupport.Report(document, new SbomReportOptions { Depth = 2, Title = "Dependencies", Dependencies = SbomReportDependencies.All, IncludeBuildDependencies = true, GroupBy = SbomReportGrouping.License }));
    }

    /// <summary>
    ///     Proves that the default report lists the direct, shipped dependencies only.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Report_Default_DirectShippedOnly()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var names = Reporting.ReportTestSupport.Names(Reporting.ReportTestSupport.Report(SbomGenerator.Generate(Options(package, assets)).Document));

        // Assert: the direct dependency only; no transitive one and no analyzer
        Assert.Equal(["Declared.Pkg"], names);
    }

    /// <summary>
    ///     Proves that the all-dependencies option lists the transitive dependencies.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Report_AllDependencies_ListsTransitive()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var report = Reporting.ReportTestSupport.Report(
            SbomGenerator.Generate(Options(package, assets)).Document,
            new SbomReportOptions { Dependencies = SbomReportDependencies.All });

        // Assert
        Assert.Equal(["Declared.Pkg", "Declared.Transitive"], Reporting.ReportTestSupport.Names(report));
    }

    /// <summary>
    ///     Proves that build dependencies are listed in a separate section only when asked.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Report_BuildDependencies_SeparateSection()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(Options(package, assets)).Document;
        var report = Reporting.ReportTestSupport.Report(document, new SbomReportOptions { IncludeBuildDependencies = true });

        // Assert
        var build = report.Substring(report.IndexOf("## Build-Time and Development Dependencies", StringComparison.Ordinal));
        Assert.Equal(["Analyzer.Pkg"], Reporting.ReportTestSupport.Names(build));
        Assert.DoesNotContain("Analyzer.Pkg", Reporting.ReportTestSupport.Report(document), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the notices of the fixture match their golden file and contain no versions.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Notices_Golden_NoVersions()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var notices = Reporting.ReportTestSupport.Notices(Reporting.ReportTestSupport.ToolDocument(fixture), new SbomNoticesOptions { Depth = 2 });

        // Assert
        Reporting.GoldenFiles.AssertMatches("tool-notices.md", notices);
        Assert.DoesNotContain("0.11.6", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the notices cover the components that are bundled transitively through a project reference.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Notices_BundledTransitive_Covered()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var notices = Reporting.ReportTestSupport.Notices(Reporting.ReportTestSupport.ToolDocument(fixture));

        // Assert: the bundled packages and the embedded source; neither the build tools nor the first-party project
        foreach (var name in new[] { "Antlr4.Runtime.Standard", "Microsoft.Extensions.FileSystemGlobbing", "Mono.Cecil", "Polyfill" })
        {
            Assert.Contains("**" + name + "**", notices, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("SonarAnalyzer.CSharp", notices, StringComparison.Ordinal);
        Assert.DoesNotContain("Fixture.Core", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Gets the serial number and the SPDX namespace of the document that the options generate.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The CycloneDX serial number and the SPDX document namespace.</returns>
    private static (string Serial, string Namespace) Identity(SbomGenerationOptions options)
    {
        var document = SbomGenerator.Generate(options).Document;
        var cdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);
        var spdx = System.Text.Json.JsonElement.Parse(TestSupport.Save(document, SbomFormat.Spdx).Bytes);
        return (TestSupport.Text(cdx, "serialNumber")!, TestSupport.Text(spdx, "documentNamespace")!);
    }

    /// <summary>
    ///     Masks the version of the SbomMark tool in a generated file, which differs between builds.
    /// </summary>
    /// <param name="bytes">The file bytes.</param>
    /// <returns>The text with the tool version replaced.</returns>
    private static string Mask(byte[] bytes) => Encoding.UTF8.GetString(bytes)
        .Replace(SbomMarkLibrary.Version, "{tool-version}")
        .Replace(SbomMarkLibrary.Version.Replace("+", "\\u002B"), "{tool-version}");
}
