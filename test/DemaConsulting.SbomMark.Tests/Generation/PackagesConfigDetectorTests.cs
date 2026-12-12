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
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;
using static DemaConsulting.SbomMark.Tests.Generation.FirmwareScenarios;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Tests of the <c>packages-config</c> detector (decision D35) through the generator: the firmware application
///     package of the fixtures, both folder layouts, the walk into installed but unlisted packages, the packages that are
///     not installed, the direct and development entries, the dependency groups, a folder and an installer as the subject,
///     and the payload evidence.
/// </summary>
public class PackagesConfigDetectorTests
{
    /// <summary>
    ///     Proves story B: a content-only firmware package whose <c>packages.config</c> lists four native packages (no
    ///     <c>userInstalled</c>) and whose packages sit in <c>packages/{id}</c> (what <c>nuget install -x</c> leaves) gets
    ///     a full SBOM. Every listed entry is a direct dependency, the nuspec dependencies of the platform packages are the
    ///     edges to their headers packages, the static libraries make the platform packages static and the headers
    ///     packages embedded source (with the basis <c>package-content</c>), the SBOM of the platform package is merged
    ///     with its vendored tree, and the subject has complete dependencies.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_FirmwarePackage_VersionlessLayout_FullSbom()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var config = WriteFirmwarePackagesConfig(fixture);
        InstallPackages(fixture);

        // Act
        var result = SbomGenerator.Generate(Options(package, config));
        var model = ModelOf(result);

        // Assert: the subject is the produced package, and every listed entry is a direct dependency
        var subject = SubjectOf(model);
        Assert.Equal("pkg:nuget/Contoso.Firmware.App.arm@1.4.0", subject.Purl);
        var platform = Find(model, PlatformId);
        var headers = Find(model, PlatformHeadersId);
        var realTime = Find(model, RealTimeId);
        var realTimeHeaders = Find(model, RealTimeHeadersId);
        Assert.Equal("pkg:nuget/Contoso.Platform.arm@1.1.0-beta.2", platform.Purl);
        foreach (var dependency in new[] { platform, headers, realTime, realTimeHeaders })
        {
            Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.DependsOn && r.Scope == DependencyScope.Runtime && r.To == dependency.Key);
            Assert.Equal("native", dependency.Properties["sbommark:targetFrameworks"]);
        }

        // The edges come from the nuspec of the platform packages
        Assert.Contains(model.Relationships, r => r.From == platform.Key && r.Kind == RelationshipKind.DependsOn && r.To == headers.Key);
        Assert.Contains(model.Relationships, r => r.From == realTime.Key && r.Kind == RelationshipKind.DependsOn && r.To == realTimeHeaders.Key);

        // The linkage is inferred from what the packages hold, with its basis
        Assert.Equal("static", platform.Properties["sbommark:linkage"]);
        Assert.Equal("package-content", platform.Properties["sbommark:linkageBasis"]);
        Assert.Equal("static", realTime.Properties["sbommark:linkage"]);
        Assert.Equal("embedded-source", headers.Properties["sbommark:linkage"]);
        Assert.Equal("package-content", headers.Properties["sbommark:linkageBasis"]);
        Assert.Equal("embedded-source", realTimeHeaders.Properties["sbommark:linkage"]);
        var linkage = Assert.Single(result.Diagnostics, d => d.Code == "SBM3039");
        Assert.Equal(SbomSeverity.Info, linkage.Severity);
        Assert.Contains("4 occurrence", linkage.Message, StringComparison.Ordinal);

        // The detector is recorded, and the supplier, license and hash come from the package folder
        Assert.Equal("embedded-sbom,packages-config", platform.Properties["sbommark:detector"]);
        Assert.Equal("packages-config", realTime.Properties["sbommark:detector"]);
        Assert.Equal("Contoso Ltd.", platform.Supplier?.Name);
        Assert.Equal("MIT", platform.DeclaredLicense.ToString());
        Assert.NotNull(platform.Hashes[HashAlgorithmId.Sha512]);

        // The SBOM of the platform package is merged beneath it, and its build tools are left out
        var hal = Find(model, "Vendored HAL");
        Assert.Contains(model.Relationships, r => r.From == platform.Key && r.Kind == RelationshipKind.Contains && r.To == hal.Key);
        Assert.DoesNotContain(model.Components.Values, c => c.Name is "Example ARM Compiler" or "NuGet");
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3029" or "SBM3030" or "SBM3016" or "SBM3003" or "SBM3036" or "SBM3037");

        // The images and scripts are payload files of the subject
        Assert.True(ContainsFile(model, subject, "contentFiles/any/any/Release/app.srec"));
        Assert.True(ContainsFile(model, subject, "contentFiles/any/any/flash-debug.cmd"));
        Assert.True(model.Files.Values.All(f => !f.Path.EndsWith(".a", StringComparison.Ordinal)));

        // The dependencies are complete: the list is the evidence and every package could be read
        Assert.Equal(Completeness.Complete, subject.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, platform.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, headers.DependencyCompleteness);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3035");
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3040" && d.Message.Contains("beside the file", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves at system level that the firmware package of story B gets a full SBOM in both formats: SPDX writes
    ///     <c>STATIC_LINK</c> from the subject to the platform packages and <c>DEPENDS_ON</c> to the headers, with the
    ///     vendored tree of the platform package beneath it; CycloneDX writes the dependencies and the linkage
    ///     properties.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_FirmwarePackageWithPackagesConfig_FullSbomInBothFormats()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var config = WriteFirmwarePackagesConfig(fixture);
        InstallPackages(fixture);

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, config)));
        var (spdx, _) = SaveJson(model, SbomFormat.Spdx);
        var (cdx, _) = SaveJson(model, SbomFormat.CycloneDx);
        string? Id(string name) => Text(SpdxPackage(spdx, name), "SPDXID");

        // Assert: SPDX
        Assert.Single(SpdxRelationships(spdx, Id(AppId), "STATIC_LINK", Id(PlatformId)));
        Assert.Single(SpdxRelationships(spdx, Id(AppId), "STATIC_LINK", Id(RealTimeId)));
        Assert.Single(SpdxRelationships(spdx, Id(AppId), "DEPENDS_ON", Id(PlatformHeadersId)));
        Assert.Single(SpdxRelationships(spdx, Id(PlatformId), "DEPENDS_ON", Id(PlatformHeadersId)));
        Assert.Single(SpdxRelationships(spdx, Id(PlatformId), "CONTAINS", Id("Vendored HAL")));

        // Assert: CycloneDX
        var platform = AllCdxComponents(cdx).First(c => Text(c, "name") == PlatformId);
        Assert.Equal(["static"], Properties(platform, "sbommark:linkage"));
        Assert.Equal(["package-content"], Properties(platform, "sbommark:linkageBasis"));
        var headers = AllCdxComponents(cdx).First(c => Text(c, "name") == PlatformHeadersId);
        Assert.Equal(["embedded-source"], Properties(headers, "sbommark:linkage"));
        Assert.Contains(AllCdxComponents(cdx), c => Text(c, "name") == "Vendored HAL");
    }

    /// <summary>
    ///     Proves that the layout <c>packages/{id}.{version}</c> of a <c>packages.config</c> restore gives the same
    ///     components and edges as the layout without the version.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_VersionedLayout_SameGraphAsVersionless()
    {
        // Arrange
        using var plain = new PackageFixture();
        using var versioned = new PackageFixture();
        var plainResult = RunFirmware(plain, versioned: false);

        // Act
        var versionedResult = RunFirmware(versioned, versioned: true);

        // Assert
        Assert.Equal(Graph(plainResult), Graph(versionedResult));
        Assert.Contains(versionedResult.Document.Model.Components.Values, c => c.Name == "Vendored HAL");
    }

    /// <summary>
    ///     Proves that a folder subject lists the packages of a named <c>packages.config</c>, that an installer subject
    ///     does the same and is an MSI, and that neither needs an assets file or a nuspec.
    /// </summary>
    /// <param name="installer">True for an installer image.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PackagesConfigDetector_FolderAndInstallerSubjects_ListThePackages(bool installer)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var config = WriteFirmwarePackagesConfig(fixture);
        InstallPackages(fixture);
        var output = Path.Join(ProjectFolder(fixture), "Release", "Exe");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Join(output, "firmware.hex"), ":00000001FF\n");

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = output,
            SubjectName = "Contoso.Firmware",
            SubjectVersion = "1.4.0",
            Supplier = "Contoso Ltd.",
            SubjectKind = "firmware",
            InstallerEvidence = installer ? SbomInstallerEvidence.PayloadFolder : SbomInstallerEvidence.None,
            PackagesConfigs = [config],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert
        var subject = SubjectOf(model);
        Assert.Equal("pkg:generic/Contoso.Firmware@1.4.0", subject.Purl);
        Assert.Equal(ComponentKind.Firmware, subject.Kind);
        Assert.Equal(installer ? ArtifactType.Msi : ArtifactType.Folder, model.ArtifactType);
        var platform = Find(model, PlatformId);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.DependsOn && r.To == platform.Key);
        Assert.Equal("static", platform.Properties["sbommark:linkage"]);
        Assert.Contains(model.Components.Values, c => c.Name == "Vendored HAL");
        Assert.Equal(Completeness.Complete, subject.DependencyCompleteness);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3028" or "SBM3025" or "SBM3001");
    }

    /// <summary>
    ///     Proves that a folder that holds another version than the entry lists is not used (SBM3037 and SBM3003), while
    ///     the entry stays a component with the listed version.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_VersionlessFolderWithOtherVersion_MismatchReported()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var packages = PackagesFolder(fixture);
        Install(packages, RealTimeId, RealTimeId, "1.0.0", string.Empty);
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry(RealTimeId));

        // Act
        var result = SbomGenerator.Generate(Options(package, config));
        var model = ModelOf(result);

        // Assert
        var component = Find(model, RealTimeId);
        Assert.Equal(FirmwareScenarios.Version, component.Version);
        Assert.Contains("1.0.0", Assert.Single(result.Diagnostics, d => d.Code == "SBM3037").Message, StringComparison.Ordinal);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3003");
        Assert.Equal(Completeness.Unknown, component.DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, SubjectOf(model).DependencyCompleteness);
        Assert.False(component.Properties.ContainsKey("sbommark:linkage"));
    }

    /// <summary>
    ///     Proves that a package that is installed but not listed (what <c>nuget install</c> adds for a dependency) is
    ///     walked from the nuspec of its dependent: it is a component with an edge from the dependent, and not a direct
    ///     dependency of the subject.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_UnlistedInstalledDependency_WalkedFromNuspec()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        InstallPackages(fixture, versioned: true);
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry(PlatformId));

        // Act
        var result = SbomGenerator.Generate(Options(package, config));
        var model = ModelOf(result);

        // Assert
        var subject = SubjectOf(model);
        var platform = Find(model, PlatformId);
        var headers = Find(model, PlatformHeadersId);
        Assert.Equal("pkg:nuget/Contoso.Platform.headers@1.1.0-beta.2", headers.Purl);
        Assert.Contains(model.Relationships, r => r.From == platform.Key && r.Kind == RelationshipKind.DependsOn && r.To == headers.Key);
        Assert.DoesNotContain(model.Relationships, r => r.From == subject.Key && r.To == headers.Key);
        Assert.Equal("embedded-source", headers.Properties["sbommark:linkage"]);
        Assert.DoesNotContain(model.Components.Values, c => c.Name == RealTimeId);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3003" or "SBM3036");
    }

    /// <summary>
    ///     Proves that a dependency that no folder holds is a component without a version, with its range and unknown
    ///     completeness, and the package that needs it has unknown completeness too (SBM3003).
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_UninstalledDependency_UnmatchedComponentWithUnknownCompleteness()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var packages = PackagesFolder(fixture);
        Install(
            packages,
            PlatformId,
            PlatformId,
            FirmwareScenarios.Version,
            Dependencies("native0.0", new Dictionary<string, string> { [PlatformHeadersId] = "[1.1.0-beta.2, )" }),
            new Dictionary<string, byte[]> { ["lib/native/lib/Release/Contoso.Platform.a"] = NativePackageScenarios.StaticLibrary("p") });
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry(PlatformId));

        // Act
        var result = SbomGenerator.Generate(Options(package, config));
        var model = ModelOf(result);

        // Assert
        var platform = Find(model, PlatformId);
        var headers = Find(model, PlatformHeadersId);
        Assert.Null(headers.Version);
        Assert.Equal("[1.1.0-beta.2, )", headers.Properties["sbommark:versionRange"]);
        Assert.Equal(Completeness.Unknown, headers.DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, platform.DependencyCompleteness);
        Assert.Equal(Completeness.Unknown, SubjectOf(model).DependencyCompleteness);
        Assert.Contains(model.Relationships, r => r.From == platform.Key && r.Kind == RelationshipKind.DependsOn && r.To == headers.Key);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3003" && d.Message.Contains(PlatformHeadersId, StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3017");
    }

    /// <summary>
    ///     Proves that the entries that a person installed (<c>userInstalled="true"</c>) are the direct dependencies when
    ///     the file marks any, and that the other packages hang below the packages that need them.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_UserInstalledEntries_AreTheDirectDependencies()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        InstallPackages(fixture);
        var config = WritePackagesConfig(
            ProjectFolder(fixture),
            Entry(PlatformId, attributes: "userInstalled=\"true\""),
            Entry(PlatformHeadersId),
            Entry(RealTimeId),
            Entry(RealTimeHeadersId));

        // Act
        var model = ModelOf(SbomGenerator.Generate(Options(package, config)));

        // Assert
        var subject = SubjectOf(model);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.DependsOn && r.To == Find(model, PlatformId).Key);
        Assert.DoesNotContain(model.Relationships, r => r.From == subject.Key && r.To == Find(model, PlatformHeadersId).Key);
        Assert.Contains(model.Relationships, r => r.From == Find(model, PlatformId).Key && r.To == Find(model, PlatformHeadersId).Key);

        // A package that nothing reaches hangs off the subject
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.To == Find(model, RealTimeId).Key);
    }

    /// <summary>
    ///     Proves that a development dependency (the entry says so, or its nuspec does) is development, not shipped, is
    ///     written as a development dependency in SPDX, and is left out when build dependencies are excluded (SBM3013); a
    ///     payload file that matches one of its files makes it ship.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_DevelopmentDependency_DevelopmentScope()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var packages = PackagesFolder(fixture);
        Install(packages, "Contoso.Generator", "Contoso.Generator", "3.0.0", string.Empty, new Dictionary<string, byte[]> { ["tools/gen.exe"] = PackageFixture.Binary("gen") });
        Install(packages, "Contoso.Analyzer", "Contoso.Analyzer", "2.0.0", string.Empty, new Dictionary<string, byte[]> { ["analyzers/a.txt"] = PackageFixture.Text("a") }, "<developmentDependency>true</developmentDependency>");
        var config = WritePackagesConfig(
            ProjectFolder(fixture),
            Entry("Contoso.Generator", "3.0.0", "native", "developmentDependency=\"true\""),
            Entry("Contoso.Analyzer", "2.0.0"));

        // Act
        var included = SbomGenerator.Generate(Options(package, config));
        var excluded = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackagesConfigs = [config],
            Timestamp = Timestamp,
            Supplier = "Contoso Ltd.",
            IncludeBuildDependencies = false,
        });
        var model = ModelOf(included);

        // Assert
        var subject = SubjectOf(model);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Scope == DependencyScope.Development && r.To == Find(model, "Contoso.Generator").Key);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Scope == DependencyScope.Development && r.To == Find(model, "Contoso.Analyzer").Key);
        Assert.DoesNotContain(ModelOf(excluded).Components.Values, c => c.Name is "Contoso.Generator" or "Contoso.Analyzer");
        Assert.Contains("2 occurrence", excluded.Diagnostics.Single(d => d.Code == "SBM3013").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file that is missing, malformed or too large is the warning SBM3036 and that the run goes on
    ///     with the other files, and that a file whose packages folder cannot be found records its packages as missing.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_BadFileAndMissingFolder_ReportedAndRunContinues()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var folder = ProjectFolder(fixture);
        var missing = Path.Join(folder, "absent.config");
        var broken = Path.Join(folder, "broken.config");
        File.WriteAllText(broken, "<packages><package id=");
        var noFolder = WritePackagesConfig(Path.Join(fixture.Root, "repo", "other"), Entry(PlatformId));

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackagesConfigs = [missing, broken, noFolder],
            Timestamp = Timestamp,
            Supplier = "Contoso Ltd.",
        });
        var model = ModelOf(result);

        // Assert
        Assert.Contains("3", Assert.Single(result.Diagnostics, d => d.Code == "SBM3036").Message, StringComparison.Ordinal);
        var platform = Find(model, PlatformId);
        Assert.False(platform.DeclaredLicense.IsExpression);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3003" && d.Message.Contains(PlatformId, StringComparison.Ordinal));
        Assert.Equal(Completeness.Unknown, SubjectOf(model).DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that a packages folder that the caller names is used, wherever it is, and that one that does not exist
    ///     is reported.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_NamedPackagesDirectory_IsUsed()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        InstallPackages(fixture);
        var elsewhere = Path.Join(fixture.Root, "restored");
        Directory.Move(PackagesFolder(fixture), elsewhere);
        var config = WriteFirmwarePackagesConfig(fixture);

        // Act
        var found = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackagesConfigs = [config],
            PackagesDirectory = elsewhere,
            Timestamp = Timestamp,
            Supplier = "Contoso Ltd.",
        });
        var absent = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackagesConfigs = [config],
            PackagesDirectory = Path.Join(fixture.Root, "nowhere"),
            Timestamp = Timestamp,
            Supplier = "Contoso Ltd.",
        });

        // Assert
        Assert.Contains(ModelOf(found).Components.Values, c => c.Name == "Vendored HAL");
        Assert.Contains(found.Diagnostics, d => d.Code == "SBM3040" && d.Message.Contains("named", StringComparison.Ordinal));
        Assert.Contains(absent.Diagnostics, d => d.Code == "SBM3036" && d.Message.Contains("does not exist", StringComparison.Ordinal));
        Assert.Contains(absent.Diagnostics, d => d.Code == "SBM3003");
    }

    /// <summary>
    ///     Proves that a shared library of a native folder that matches a payload file by hash is dynamic with the basis
    ///     <c>payload</c>, that the payload file belongs to the package, and that a package that is not matched is not
    ///     touched by it.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_SharedLibraryInPayload_DynamicWithPayloadBasis()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry("Contoso.Codec", "2.0.0", "native"));
        var shared = PackageFixture.Binary("codec");
        Install(
            PackagesFolder(fixture),
            "Contoso.Codec",
            "Contoso.Codec",
            "2.0.0",
            string.Empty,
            new Dictionary<string, byte[]> { ["lib/native/x64/codec.dll"] = shared, ["lib/native/x64/codec.lib"] = NativePackageScenarios.StaticLibrary("codec-import") });
        var output = Path.Join(ProjectFolder(fixture), "Release", "Exe");
        Directory.CreateDirectory(output);
        File.WriteAllBytes(Path.Join(output, "codec.dll"), shared);
        File.WriteAllBytes(Path.Join(output, "unknown-tool.exe"), PackageFixture.Binary("tool"));

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = output,
            SubjectName = "firmware",
            SubjectVersion = "1.0.0",
            Supplier = "Contoso Ltd.",
            PackagesConfigs = [config],
            Timestamp = Timestamp,
        });
        var model = ModelOf(result);

        // Assert
        var codec = Find(model, "Contoso.Codec");
        Assert.Equal("dynamic", codec.Properties["sbommark:linkage"]);
        Assert.Equal("payload", codec.Properties["sbommark:linkageBasis"]);
        Assert.True(ContainsFile(model, codec, "codec.dll"));
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3016" && d.Message.Contains("unknown-tool.exe", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016" && d.Message.Contains("codec.dll", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the detector runs only when a file is named, and that naming it without a file is ignored with
    ///     the warning SBM3028.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_NoFileNamed_DoesNotRunAndNamedIsIgnored()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);

        // Act
        var byDefault = SbomGenerator.Generate(new SbomGenerationOptions { PackagePath = package, Timestamp = Timestamp, Supplier = "Contoso Ltd." });
        var named = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            Detectors = ["packages-config", "nuspec"],
            Timestamp = Timestamp,
            Supplier = "Contoso Ltd.",
        });

        // Assert
        Assert.DoesNotContain(byDefault.Diagnostics, d => d.Code is "SBM3028" or "SBM3036" or "SBM3040");
        Assert.Equal(SbomSeverity.Warning, Assert.Single(named.Diagnostics, d => d.Code == "SBM3028").Severity);
        Assert.DoesNotContain(ModelOf(byDefault).Components.Values, c => c.Name == PlatformId);
    }

    /// <summary>
    ///     Proves the choice of the dependency group of a nuspec: the exact framework (with the native names as one),
    ///     else the dependencies outside any group, else all groups together.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_SelectDependencies_ExactThenUngroupedThenUnion()
    {
        // Arrange
        var grouped = Nuspec("<dependencies><group targetFramework=\"native0.0\"><dependency id=\"A\" version=\"1.0.0\" /></group>" +
                             "<group targetFramework=\"net48\"><dependency id=\"B\" version=\"1.0.0\" /></group></dependencies>");
        var ungrouped = Nuspec("<dependencies><dependency id=\"C\" version=\"1.0.0\" /><group targetFramework=\"net48\"><dependency id=\"B\" version=\"1.0.0\" /></group></dependencies>");
        var empty = Nuspec("<dependencies><group targetFramework=\"native0.0\" /></dependencies>");
        var single = Nuspec("<dependencies><group targetFramework=\"native0.0\"><dependency id=\"A\" version=\"1.0.0\" /></group></dependencies>");

        // Act and assert: the exact group, with the native names as one name
        Assert.Equal(["A"], Ids(PackagesConfigDetector.SelectDependencies(grouped, "native"), expectCombined: false));
        Assert.Equal(["A"], Ids(PackagesConfigDetector.SelectDependencies(grouped, "native,Version=v0.0"), expectCombined: false));
        Assert.Equal(["B"], Ids(PackagesConfigDetector.SelectDependencies(grouped, ".NETFramework,Version=v4.8"), expectCombined: false));

        // No group matches and there are no ungrouped dependencies: all groups together
        Assert.Equal(["A", "B"], Ids(PackagesConfigDetector.SelectDependencies(grouped, "net10.0"), expectCombined: true));

        // The dependencies outside a group apply to every framework
        Assert.Equal(["C"], Ids(PackagesConfigDetector.SelectDependencies(ungrouped, "net10.0"), expectCombined: false));

        // An empty group that matches is an empty list, not a fallback
        Assert.Empty(Ids(PackagesConfigDetector.SelectDependencies(empty, "native"), expectCombined: false));

        // An entry without a framework takes the only group
        Assert.Equal(["A"], Ids(PackagesConfigDetector.SelectDependencies(single, null), expectCombined: false));
        Assert.Equal(["A", "B"], Ids(PackagesConfigDetector.SelectDependencies(grouped, null), expectCombined: true));
    }

    /// <summary>
    ///     Proves that a nuspec dependency group is combined with the information SBM3038 and unknown completeness when no
    ///     group matches the framework of the entry.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_NoMatchingGroup_CombinedWithSbm3038AndUnknownCompleteness()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var packages = PackagesFolder(fixture);
        Install(packages, PlatformId, PlatformId, FirmwareScenarios.Version, Dependencies("net48", new Dictionary<string, string> { [PlatformHeadersId] = "1.0.0" }));
        Install(packages, PlatformHeadersId, PlatformHeadersId, "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["include/a.h"] = PackageFixture.Text("#pragma once") });
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry(PlatformId));

        // Act
        var result = SbomGenerator.Generate(Options(package, config));
        var model = ModelOf(result);

        // Assert
        Assert.Equal(SbomSeverity.Info, Assert.Single(result.Diagnostics, d => d.Code == "SBM3038").Severity);
        Assert.Equal(Completeness.Unknown, Find(model, PlatformId).DependencyCompleteness);
        Assert.Contains(model.Relationships, r => r.From == Find(model, PlatformId).Key && r.To == Find(model, PlatformHeadersId).Key);
    }

    /// <summary>
    ///     Proves that a version of an installed dependency outside the range of its dependent is reported (SBM3014) and
    ///     the edge is kept.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_ListedVersionOutsideRange_ReportedAndEdgeKept()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var packages = PackagesFolder(fixture);
        Install(packages, PlatformId, PlatformId, FirmwareScenarios.Version, Dependencies("native0.0", new Dictionary<string, string> { [PlatformHeadersId] = "[2.0.0, )" }));
        Install(packages, PlatformHeadersId, PlatformHeadersId, "1.0.0", string.Empty);
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry(PlatformId), Entry(PlatformHeadersId, "1.0.0"));

        // Act
        var result = SbomGenerator.Generate(Options(package, config));
        var model = ModelOf(result);

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3014" && d.Message.Contains(PlatformHeadersId, StringComparison.Ordinal));
        Assert.Contains(model.Relationships, r => r.From == Find(model, PlatformId).Key && r.To == Find(model, PlatformHeadersId).Key);
    }

    /// <summary>
    ///     Proves that a named <c>packages.config</c> that is missing, malformed or without a usable entry is not
    ///     evidence: the detector ran, but the dependencies of the subject stay unknown, for a package and for a folder
    ///     subject alike.
    /// </summary>
    /// <param name="kind">What is wrong with the file: <c>missing</c>, <c>malformed</c> or <c>unusable</c>.</param>
    /// <param name="folderSubject">True for a folder as the subject.</param>
    [Theory]
    [InlineData("missing", false)]
    [InlineData("malformed", false)]
    [InlineData("unusable", false)]
    [InlineData("missing", true)]
    [InlineData("malformed", true)]
    [InlineData("unusable", true)]
    public void PackagesConfigDetector_ListWithoutEvidence_SubjectCompletenessUnknown(string kind, bool folderSubject)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var folder = ProjectFolder(fixture);
        var config = Path.Join(folder, "packages.config");
        if (kind == "malformed")
        {
            File.WriteAllText(config, "<packages><package id=");
        }
        else if (kind == "unusable")
        {
            WritePackagesConfig(folder, Entry(PlatformId, "not-a-version"));
        }

        var output = Path.Join(folder, "Release", "Exe");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Join(output, "firmware.hex"), ":00000001FF\n");
        var options = folderSubject
            ? new SbomGenerationOptions
            {
                PayloadDirectory = output,
                SubjectName = "Contoso.Firmware",
                SubjectVersion = "1.4.0",
                Supplier = "Contoso Ltd.",
                PackagesConfigs = [config],
                Timestamp = Timestamp,
            }
            : Options(FirmwarePackage(fixture), config);

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert
        Assert.Equal(Completeness.Unknown, SubjectOf(ModelOf(result)).DependencyCompleteness);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3036");
    }

    /// <summary>
    ///     Proves that a listed package that is left out of the output (a development dependency when build
    ///     dependencies are excluded) still counts when its package folder is missing: leaving a package out is not
    ///     knowing it.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_ExcludedUnresolvedEntry_SubjectCompletenessStaysUnknown()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        InstallPackages(fixture);
        var config = WritePackagesConfig(
            ProjectFolder(fixture),
            Entry(PlatformId),
            Entry(PlatformHeadersId),
            Entry("Contoso.Generator", "3.0.0", "native", "developmentDependency=\"true\""));

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackagesConfigs = [config],
            Timestamp = Timestamp,
            Supplier = "Contoso Ltd.",
            IncludeBuildDependencies = false,
        });
        var model = ModelOf(result);

        // Assert
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Contoso.Generator");
        Assert.Equal(Completeness.Unknown, SubjectOf(model).DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that the dependencies of a package are read from its nuspec when the restore graph of an assets file
    ///     made the node and the <c>packages.config</c> lists it too: the edges of both detectors are in the graph.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_NodeOfTheRestoreGraph_DependenciesStillRead()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var range = "[" + FirmwareScenarios.Version + ", )";
        fixture.AddCachedPackage(
            PlatformId,
            FirmwareScenarios.Version,
            "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>" + Dependencies("native0.0", new Dictionary<string, string> { [PlatformHeadersId] = range }),
            new Dictionary<string, byte[]> { ["lib/native/lib/Contoso.Platform.a"] = NativePackageScenarios.StaticLibrary("p") });
        var assets = fixture.Assets(AppId)
            .Package(PlatformId, FirmwareScenarios.Version, ["lib/native/lib/Contoso.Platform.a"], direct: true)
            .Write();
        var packages = PackagesFolder(fixture);
        Install(
            packages,
            PlatformId,
            PlatformId,
            FirmwareScenarios.Version,
            Dependencies("native0.0", new Dictionary<string, string> { [PlatformHeadersId] = range }),
            new Dictionary<string, byte[]> { ["lib/native/lib/Contoso.Platform.a"] = NativePackageScenarios.StaticLibrary("p") });
        Install(packages, PlatformHeadersId, PlatformHeadersId, FirmwareScenarios.Version, string.Empty, new Dictionary<string, byte[]> { ["include/a.h"] = PackageFixture.Text("#pragma once") });
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry(PlatformId));

        // Act
        var model = ModelOf(SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            PackagesConfigs = [config],
            Timestamp = Timestamp,
        }));

        // Assert: the node of the restore graph has the edge that only the nuspec of the packages folder gives
        var platform = Find(model, PlatformId);
        Assert.Contains("project-assets", platform.Properties["sbommark:detector"], StringComparison.Ordinal);
        Assert.Contains("packages-config", platform.Properties["sbommark:detector"], StringComparison.Ordinal);
        Assert.Contains(model.Relationships, r => r.From == platform.Key && r.Kind == RelationshipKind.DependsOn && r.To == Find(model, PlatformHeadersId).Key);
    }

    /// <summary>
    ///     Proves that a package that is listed for several target frameworks has the dependencies of the group of each
    ///     framework: two entries of the same id and version, one for <c>native</c> and one for <c>net48</c>, give the
    ///     edges of both groups, each once.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_SameVersionForSeveralFrameworks_GroupsOfEachFrameworkRead()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = FirmwarePackage(fixture);
        var packages = PackagesFolder(fixture);
        Install(
            packages,
            PlatformId,
            PlatformId,
            FirmwareScenarios.Version,
            "<dependencies><group targetFramework=\"native0.0\"><dependency id=\"Contoso.Native.Part\" version=\"1.0.0\" /></group>" +
            "<group targetFramework=\"net48\"><dependency id=\"Contoso.Managed.Part\" version=\"1.0.0\" /></group></dependencies>");
        Install(packages, "Contoso.Native.Part", "Contoso.Native.Part", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["include/n.h"] = PackageFixture.Text("#pragma once") });
        Install(packages, "Contoso.Managed.Part", "Contoso.Managed.Part", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["lib/net48/m.dll"] = PackageFixture.Binary("m") });
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry(PlatformId, framework: "native"), Entry(PlatformId, framework: "net48"));

        // Act
        var result = SbomGenerator.Generate(Options(package, config));
        var model = ModelOf(result);

        // Assert
        var platform = Find(model, PlatformId);
        Assert.Single(model.Relationships, r => r.From == platform.Key && r.To == Find(model, "Contoso.Native.Part").Key);
        Assert.Single(model.Relationships, r => r.From == platform.Key && r.To == Find(model, "Contoso.Managed.Part").Key);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3038");
        Assert.Equal(Completeness.Complete, platform.DependencyCompleteness);
    }

    /// <summary>
    ///     Proves that a listing of the files of a package that a limit cuts short is reported (SBM3036) and makes the
    ///     completeness of that package unknown, for a file in a sub-folder.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_ListingCutOffInSubfolder_UnknownCompletenessAndReported()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var files = Enumerable.Range(0, 6).ToDictionary(i => "lib/native/lib/f" + i + ".a", i => NativePackageScenarios.StaticLibrary("f" + i));

        // Act
        var (node, diagnostics) = DetectWithLimit(fixture, files, 3);

        // Assert
        Assert.Equal(Completeness.Unknown, node.DependencyCompleteness);
        Assert.True(node.Library.Files.Count <= 3);
        Assert.Contains(diagnostics.ToList(), d => d.Code == "SBM3036" && d.Message.Contains("cut off", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the limit on the number of files applies to the files at the root of a package too, not only to the
    ///     files of its sub-folders, and that a package within the limit is complete.
    /// </summary>
    [Fact]
    public void PackagesConfigDetector_ListingCutOffAtRoot_LimitAppliesToEveryLevel()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var files = Enumerable.Range(0, 6).ToDictionary(i => "f" + i + ".txt", i => PackageFixture.Text("f" + i));

        // Act
        var (cut, cutDiagnostics) = DetectWithLimit(fixture, files, 3);
        using var other = new PackageFixture();
        var (whole, wholeDiagnostics) = DetectWithLimit(other, files, 100);

        // Assert
        Assert.True(cut.Library.Files.Count <= 3);
        Assert.Equal(Completeness.Unknown, cut.DependencyCompleteness);
        Assert.Contains(cutDiagnostics.ToList(), d => d.Code == "SBM3036");
        Assert.Equal(6, whole.Library.Files.Count);
        Assert.DoesNotContain(whole.Library.Files, f => f.EndsWith(".nuspec", StringComparison.Ordinal) || f.EndsWith(".nupkg", StringComparison.Ordinal));
        Assert.NotEqual(Completeness.Unknown, whole.DependencyCompleteness);
        Assert.DoesNotContain(wholeDiagnostics.ToList(), d => d.Code == "SBM3036");
    }

    /// <summary>
    ///     Installs the platform package with the files and runs the detector on a <c>packages.config</c> that lists it,
    ///     with a limit on the number of files of a package.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="files">The files of the package.</param>
    /// <param name="maxFiles">The limit.</param>
    /// <returns>The node of the package and the diagnostics.</returns>
    private static (DependencyNode Node, DiagnosticList Diagnostics) DetectWithLimit(PackageFixture fixture, IDictionary<string, byte[]> files, int maxFiles)
    {
        Install(PackagesFolder(fixture), PlatformId, PlatformId, FirmwareScenarios.Version, string.Empty, files);
        var config = WritePackagesConfig(ProjectFolder(fixture), Entry(PlatformId));
        var diagnostics = new DiagnosticList();
        var nodes = new SortedDictionary<string, DependencyNode>(StringComparer.Ordinal);
        var state = new DetectionState(
            new SbomGenerationOptions { PackagesConfigs = [config] },
            diagnostics,
            new FileAccessReport(),
            nodes,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            AppId,
            "1.4.0",
            "pkg:nuget/" + AppId + "@1.4.0");
        new PackagesConfigDetector(maxFiles).Detect(state);
        return (nodes.Values.Single(), diagnostics);
    }

    /// <summary>
    ///     Writes and runs the firmware scenario in a layout.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="versioned">True for the layout <c>{id}.{version}</c>.</param>
    /// <returns>The result.</returns>
    private static SbomGenerationResult RunFirmware(PackageFixture fixture, bool versioned)
    {
        var package = FirmwarePackage(fixture);
        var config = WriteFirmwarePackagesConfig(fixture);
        InstallPackages(fixture, versioned);
        return SbomGenerator.Generate(Options(package, config));
    }

    /// <summary>
    ///     Describes the components and relationships of a result without anything that depends on the layout.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The sorted component and relationship lines.</returns>
    private static List<string> Graph(SbomGenerationResult result)
    {
        var model = ModelOf(result);
        return
        [
            .. model.Components.Values.Select(c => "c " + c.Purl + " " + c.Name + " " + string.Join(";", c.Properties.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value))),
            .. model.Relationships.Select(r => "r " + model.Components.GetValueOrDefault(r.From)?.Name + " " + r.Kind + " " + r.Scope + " " + (model.Components.GetValueOrDefault(r.To)?.Name ?? r.To)),
        ];
    }

    /// <summary>
    ///     Parses a nuspec with the given <c>dependencies</c> element.
    /// </summary>
    /// <param name="dependencies">The element, as XML text.</param>
    /// <returns>The parsed nuspec.</returns>
    private static NuspecInfo Nuspec(string dependencies)
    {
        using var stream = new MemoryStream(PackageFixture.Text(
            "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata><id>X</id><version>1.0.0</version>" + dependencies + "</metadata></package>"));
        return NuspecInfo.Parse(stream);
    }

    /// <summary>
    ///     Gets the ids of a selection and checks whether the groups were combined.
    /// </summary>
    /// <param name="selection">The selection.</param>
    /// <param name="expectCombined">Whether the groups must have been combined.</param>
    /// <returns>The ids in order.</returns>
    private static List<string> Ids((IReadOnlyList<NuspecDependency> Dependencies, bool Combined) selection, bool expectCombined)
    {
        Assert.Equal(expectCombined, selection.Combined);
        return [.. selection.Dependencies.Select(d => d.Id)];
    }
}
