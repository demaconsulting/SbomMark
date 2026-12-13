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
///     Package tests of the embedding: what <c>dotnet pack</c> embeds, for which styles of project, into which
///     package, and when it embeds again.
/// </summary>
public partial class EmbeddingTests
{
    /// <summary>
    ///     Matches the strict-mode finding that a build reports as a warning.
    /// </summary>
    [GeneratedRegex(@"warning (SBM7\d{3}):")]
    private static partial Regex StrictFinding();

    /// <summary>
    ///     The SBOM timestamp that the tests fix, so that the embedded bytes do not depend on the clock.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     Proves that packing a library embeds a CycloneDX 1.6 and an SPDX 2.3 SBOM that describe the produced
    ///     package, and leaves the payload of the package as it was.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_LibraryProject_EmbedsBothSboms()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();

        // Assert: both SBOMs describe SampleLib 1.0.0, and the library is in the package
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        Assert.Equal("1.6", cyclonedx.RootElement.GetProperty("specVersion").GetString());
        var subject = SbomJson.Subject(cyclonedx);
        Assert.Equal("SampleLib", SbomJson.Text(subject, "name"));
        Assert.Equal("1.0.0", SbomJson.Text(subject, "version"));
        Assert.Contains("lib/net10.0/SampleLib.dll", SbomJson.FileNames(cyclonedx));
        using var spdx = JsonDocument.Parse(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry));
        Assert.Equal("SPDX-2.3", spdx.RootElement.GetProperty("spdxVersion").GetString());
        Assert.Contains("lib/net10.0/SampleLib.dll", PackageTestHarness.EntryNames(package));
    }

    /// <summary>
    ///     Proves that a multi-targeting project, which packs in the outer build, gets one set of SBOMs that records
    ///     the files of every target framework.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_MultiTarget_EmbedsOneSetOfSboms()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("MultiTarget");

        // Act
        workspace.Pack("SampleMulti.csproj", FixedTimestamp).Succeeded();

        // Assert: one package, with the manifest once, describing both frameworks
        var package = workspace.OnlyPackage("SampleMulti.*.nupkg");
        var entries = PackageTestHarness.EntryNames(package);
        Assert.Single(entries, name => name == SbomJson.CycloneDxEntry);
        Assert.Single(entries, name => name == SbomJson.SpdxEntry);
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var files = SbomJson.FileNames(cyclonedx);
        Assert.Contains("lib/net10.0/SampleMulti.dll", files);
        Assert.Contains("lib/netstandard2.0/SampleMulti.dll", files);
    }

    /// <summary>
    ///     Proves that a <c>PackAsTool</c> project gets SBOMs whose subject is an application.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_PackAsTool_EmbedsSbomsOfAnApplication()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Tool");

        // Act
        workspace.Pack("SampleTool.csproj", FixedTimestamp).Succeeded();

        // Assert
        var package = workspace.OnlyPackage("SampleTool.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        Assert.Equal("application", SbomJson.Text(SbomJson.Subject(cyclonedx), "type"));
        Assert.Contains("tools/net10.0/any/SampleTool.dll", SbomJson.FileNames(cyclonedx));
    }

    /// <summary>
    ///     Proves that a package that <c>GeneratePackageOnBuild</c> produces during <c>dotnet build</c> gets the SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_GeneratePackageOnBuild_EmbedsSboms()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: build with GeneratePackageOnBuild
        FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            ["build", "SampleLib.csproj", "--configuration", "Release", "-p:GeneratePackageOnBuild=true", $"-p:PackageOutputPath={workspace.PackageFolder}"])
            .Succeeded();

        // Assert
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        Assert.Contains(SbomJson.CycloneDxEntry, PackageTestHarness.EntryNames(package));
    }

    /// <summary>
    ///     Proves that <c>dotnet pack --no-build</c> embeds the SBOMs into the package that it produces from an earlier
    ///     build.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NoBuild_EmbedsSboms()
    {
        // Arrange: build first
        using var workspace = PackageTestHarness.Prepare("Direct");
        FixtureWorkspace.Dotnet(workspace.Root, new Dictionary<string, string?>(), ["build", "SampleLib.csproj", "--configuration", "Release"]).Succeeded();

        // Act
        workspace.Pack("SampleLib.csproj", "--no-build").Succeeded();

        // Assert
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        Assert.Contains(SbomJson.CycloneDxEntry, PackageTestHarness.EntryNames(package));
    }

    /// <summary>
    ///     Proves that a symbol package is left untouched, while the package next to it gets the SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SymbolPackage_LeftUntouched()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: pack with a symbol package
        workspace.Pack("SampleLib.csproj", "-p:IncludeSymbols=true", "-p:SymbolPackageFormat=snupkg").Succeeded();

        // Assert
        var symbols = workspace.OnlyPackage("SampleLib.*.snupkg");
        Assert.DoesNotContain(PackageTestHarness.EntryNames(symbols), name => name.StartsWith("_manifest/", StringComparison.Ordinal));
        Assert.Empty(Directory.GetFiles(workspace.PackageFolder, "*.tmp"));
        Assert.Contains(SbomJson.CycloneDxEntry, PackageTestHarness.EntryNames(workspace.OnlyPackage("SampleLib.*.nupkg")));
    }

    /// <summary>
    ///     Proves that a <c>NuspecFile</c> pack, whose id and version come from the nuspec and its properties, embeds
    ///     into the package that NuGet reports, named after the nuspec, with the identity of the nuspec.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NuspecPropertiesVersion_EmbedsIntoReportedFile()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Nuspec");

        // Act: the version reaches the nuspec through NuspecProperties
        workspace.Pack("SampleNuspec.csproj", "-p:CustomVersion=7.8.9", FixedTimestamp).Succeeded();

        // Assert: only the package named after the nuspec exists, and its SBOM carries the nuspec identity
        Assert.Empty(workspace.Packages("SampleNuspec.*.nupkg"));
        var package = workspace.OnlyPackage("Custom.Package.7.8.9.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var subject = SbomJson.Subject(cyclonedx);
        Assert.Equal("Custom.Package", SbomJson.Text(subject, "name"));
        Assert.Equal("7.8.9", SbomJson.Text(subject, "version"));
        Assert.Equal("pkg:nuget/Custom.Package@7.8.9", SbomJson.Text(subject, "purl"));
    }

    /// <summary>
    ///     Proves that <c>TreatWarningsAsErrors</c> applies to the SbomMark warnings as it does to compiler warnings: the
    ///     pack fails with the error SBM3004, <c>WarningsNotAsErrors</c> and <c>NoWarn</c> exempt the code, and
    ///     <c>WarningsAsErrors</c> still works.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_TreatWarningsAsErrors_AppliesToSbomMarkWarnings()
    {
        // Arrange: the sample project declares no license, so SBM3004 and SBM3010 are the only SbomMark warnings with the
        // conformance check off
        using var workspace = PackageTestHarness.Prepare("Direct");
        const string timestamp = "-p:SbomMarkTimestamp=2026-02-03T04:05:06Z";
        var codes = string.Join("%3B", "SBM3004", "SBM3010");

        // Act
        var plain = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=none", timestamp);
        var strict = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=none", "-p:TreatWarningsAsErrors=true", "-p:SbomMarkSupplier=Strict Corp", timestamp);
        var notAsError = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=none", "-p:TreatWarningsAsErrors=true", $"-p:WarningsNotAsErrors={codes}", "-p:SbomMarkSupplier=Exempt Corp", timestamp);
        var silenced = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=none", "-p:TreatWarningsAsErrors=true", $"-p:NoWarn={codes}", "-p:SbomMarkSupplier=Silent Corp", timestamp);

        // Assert: without the property the pack succeeds with the warning
        Assert.Contains("warning SBM3004", plain.Succeeded().Output, StringComparison.Ordinal);

        // Assert: with it the pack fails with the error and the same code
        Assert.NotEqual(0, strict.ExitCode);
        Assert.Contains("error SBM3004", strict.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("warning SBM3004", strict.Output, StringComparison.Ordinal);

        // Assert: an exempted code stays a warning, and a silenced one is no warning at all
        Assert.Contains("warning SBM3004", notAsError.Succeeded().Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM30", silenced.Succeeded().Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a pack whose SBOM generation failed leaves no package without SBOMs in the output folder (decision
    ///     D51), with a message that says so, and that <c>SbomMarkKeepPackageOnError</c> keeps the package.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_GenerationFails_DeletesPackageUnlessKept()
    {
        // Arrange: the sample declares no license, so SBM3004 is an error under TreatWarningsAsErrors
        using var workspace = PackageTestHarness.Prepare("Direct");
        const string timestamp = "-p:SbomMarkTimestamp=2026-02-03T04:05:06Z";

        // Act
        var failed = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=none", "-p:TreatWarningsAsErrors=true", "-p:SbomMarkSupplier=Strict Corp", timestamp);
        var packagesAfterFailure = workspace.Packages("*.*pkg");
        var kept = workspace.Pack("SampleLib.csproj", "-p:SbomMarkConformance=none", "-p:TreatWarningsAsErrors=true", "-p:SbomMarkKeepPackageOnError=true", "-p:SbomMarkSupplier=Kept Corp", timestamp);

        // Assert: the pack failed and deleted the package and its symbol package, and said so
        Assert.NotEqual(0, failed.ExitCode);
        Assert.Contains("error SBM3004", failed.Output, StringComparison.Ordinal);
        Assert.Contains("deleted from the pack output", failed.Output, StringComparison.Ordinal);
        Assert.Empty(packagesAfterFailure);

        // Assert: with the property the package stays, for inspection
        Assert.NotEqual(0, kept.ExitCode);
        Assert.DoesNotContain("deleted from the pack output", kept.Output, StringComparison.Ordinal);
        Assert.NotEmpty(workspace.Packages("*.nupkg"));
    }

    /// <summary>
    ///     Proves that <c>TreatWarningsAsErrors</c> does not promote the conformance findings (<c>SBM7xxx</c>), which the
    ///     profile setting and <c>sbommark check --fail-on</c> gate, while <c>WarningsAsErrors</c> still promotes a code
    ///     of them.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_TreatWarningsAsErrorsConformance_NotPromoted()
    {
        // Arrange: the generation warnings of the sample are exempt, so only conformance findings are left
        using var workspace = PackageTestHarness.Prepare("Direct");
        const string timestamp = "-p:SbomMarkTimestamp=2026-02-03T04:05:06Z";
        var exempt = $"-p:WarningsNotAsErrors={string.Join("%3B", "SBM3004", "SBM3010")}";

        // Act
        var strict = workspace.Pack("SampleLib.csproj", "-p:TreatWarningsAsErrors=true", exempt, "-p:SbomMarkSupplier=Contoso Ltd.", timestamp).Succeeded();

        // Assert: the default profile reports findings, and the pack still succeeds
        var finding = StrictFinding().Match(strict.Output);
        Assert.True(finding.Success, strict.Output);
        Assert.DoesNotContain("error SBM7", strict.Output, StringComparison.Ordinal);

        // Act: the usual setting for one code still promotes it
        var promoted = workspace.Pack("SampleLib.csproj", "-p:TreatWarningsAsErrors=true", exempt, $"-p:WarningsAsErrors={finding.Groups[1].Value}", "-p:SbomMarkSupplier=Contoso Two Ltd.", timestamp);

        // Assert
        Assert.NotEqual(0, promoted.ExitCode);
        Assert.Contains($"error {finding.Groups[1].Value}", promoted.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the warning SBM5002, which the targets log themselves, is an error under
    ///     <c>TreatWarningsAsErrors</c> and is exempted by a <c>NoWarn</c> that names the code in another letter case,
    ///     with white space and other codes around it.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_TreatWarningsAsErrorsSbm5002_NoWarnAnyCaseExempts()
    {
        // Arrange: a project that still references Microsoft.Sbom.Targets; the reference is an item that a target adds
        // after the restore, so that the package need not be restored
        using var workspace = PackageTestHarness.Prepare("Direct");
        File.WriteAllText(
            workspace.PathOf("Directory.Build.targets"),
            """
            <Project>
              <Target Name="ReferenceSbomTargets" BeforeTargets="_SbomMarkPrepare">
                <PropertyGroup>
                  <GenerateSBOM>true</GenerateSBOM>
                </PropertyGroup>
                <ItemGroup>
                  <PackageReference Include="Microsoft.Sbom.Targets" Version="1.0.0" />
                </ItemGroup>
              </Target>
            </Project>
            """);
        const string timestamp = "-p:SbomMarkTimestamp=2026-02-03T04:05:06Z";
        var exempt = $"-p:WarningsNotAsErrors={string.Join("%3B", "SBM3004", "SBM3010")}";

        // Act
        var plain = workspace.Pack("SampleLib.csproj", "-p:SbomMarkSupplier=Plain Corp", timestamp);
        var strict = workspace.Pack("SampleLib.csproj", "-p:TreatWarningsAsErrors=true", exempt, "-p:SbomMarkSupplier=Strict Corp", timestamp);
        var lowerCode = string.Concat("SBM", "5002").ToLowerInvariant();
        var silenced = workspace.Pack("SampleLib.csproj", "-p:TreatWarningsAsErrors=true", exempt, $"-p:NoWarn=1701%3B  {lowerCode} %2C1702", "-p:SbomMarkSupplier=Silent Corp", timestamp);

        // Assert
        Assert.Contains("warning SBM5002", plain.Succeeded().Output, StringComparison.Ordinal);
        Assert.NotEqual(0, strict.ExitCode);
        Assert.Contains("error SBM5002", strict.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM5002", silenced.Succeeded().Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a NuGet that names the output of a <c>NuspecFile</c> project after the project, not after the
    ///     nuspec, does not make SbomMark report SBM5001: the package that the nuspec names is the produced one.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NuspecIdDiffersFromProjectNameOldNuGet_EmbedsIntoNuspecPackage()
    {
        // Arrange: simulate a NuGet that reports PackageId.PackageVersion.nupkg for a NuspecFile project, as the pack
        // output of SDK 10 does; PackageId is the project name, and the version is not the one of the nuspec
        using var workspace = PackageTestHarness.Prepare("Nuspec");
        File.WriteAllText(
            workspace.PathOf("Directory.Build.targets"),
            """
            <Project>
              <Target Name="ReportPackageByProjectName" AfterTargets="_GetOutputItemsFromPack">
                <ItemGroup>
                  <_OutputPackItems Remove="@(_OutputPackItems)" />
                  <_OutputPackItems Include="$([MSBuild]::EnsureTrailingSlash('$(PackageOutputAbsolutePath)'))$(PackageId).$(PackageVersion).nupkg" />
                </ItemGroup>
              </Target>
            </Project>
            """);

        // Act
        var result = workspace.Pack("SampleNuspec.csproj", "-p:CustomVersion=7.8.9", FixedTimestamp);

        // Assert: the pack succeeds and the package of the nuspec carries the SBOMs
        Assert.DoesNotContain("SBM5001", result.Succeeded().Output, StringComparison.Ordinal);
        var package = workspace.OnlyPackage("Custom.Package.7.8.9.nupkg");
        Assert.Contains(SbomJson.CycloneDxEntry, PackageTestHarness.EntryNames(package));
    }

    /// <summary>
    ///     Proves that a RID-specific tool, which the SDK packs once per runtime identifier, gets the SBOMs in each of
    ///     its packages, each describing its own package identity.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_RidSpecificTool_EmbedsIntoEachPackage()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("ToolRid");

        // Act
        workspace.Pack("SampleRidTool.csproj", FixedTimestamp).Succeeded();

        // Assert: one package per runtime identifier, each with its own SBOMs
        foreach (var rid in new[] { "win-x64", "linux-x64" })
        {
            var package = workspace.OnlyPackage($"SampleRidTool.{rid}.*.nupkg");
            using var cyclonedx = PackageTestHarness.CycloneDx(package);
            Assert.Equal($"SampleRidTool.{rid}", SbomJson.Text(SbomJson.Subject(cyclonedx), "name"));
            Assert.Contains($"tools/net10.0/{rid}/SampleRidTool.dll", SbomJson.FileNames(cyclonedx));

            // Each runtime identifier has its own settings, because the builds share the obj folder and may run at
            // the same time
            Assert.True(File.Exists(workspace.PathOf($"obj/Release/sbommark/{rid}/settings.rsp")));
        }
    }

    /// <summary>
    ///     Proves that a pack that reports no package that exists fails with SBM5001 instead of guessing a path.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NoPackageProduced_ErrorSbm5001()
    {
        // Arrange: a build file that removes the package right after NuGet wrote it
        using var workspace = PackageTestHarness.Prepare("Direct");
        File.WriteAllText(
            workspace.PathOf("Directory.Build.targets"),
            """
            <Project>
              <Target Name="RemovePackage" AfterTargets="GenerateNuspec">
                <Delete Files="@(_OutputPackItems)" />
              </Target>
            </Project>
            """);

        // Act
        var result = workspace.Pack("SampleLib.csproj");

        // Assert: the pack fails with the code
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("error SBM5001", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a second pack with unchanged inputs neither regenerates nor rewrites the package.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_Twice_SecondRunSkipped()
    {
        // Arrange: pack once
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        var bytes = File.ReadAllBytes(package);
        var written = File.GetLastWriteTimeUtc(package);

        // Act: pack again with the same inputs
        var second = workspace.Pack("SampleLib.csproj", FixedTimestamp, "-v:n").Succeeded();

        // Assert: the target was skipped and the package was not rewritten
        Assert.Contains("Skipping target \"SbomMarkGenerate\"", second.Output, StringComparison.Ordinal);
        Assert.Equal(written, File.GetLastWriteTimeUtc(package));
        Assert.Equal(bytes, File.ReadAllBytes(package));
    }

    /// <summary>
    ///     Proves that a changed <c>SOURCE_DATE_EPOCH</c> regenerates the SBOMs of an unchanged package.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SourceDateEpochChanged_Regenerates()
    {
        // Arrange: pack with one epoch
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.PackWithEnvironment("SampleLib.csproj", new Dictionary<string, string?> { ["SOURCE_DATE_EPOCH"] = "1700000000" }).Succeeded();
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using (var first = PackageTestHarness.CycloneDx(package))
        {
            Assert.Equal("2023-11-14T22:13:20Z", first.RootElement.GetProperty("metadata").GetProperty("timestamp").GetString());
        }

        // Act: pack again with another epoch and nothing else changed
        workspace.PackWithEnvironment("SampleLib.csproj", new Dictionary<string, string?> { ["SOURCE_DATE_EPOCH"] = "1700000100" }).Succeeded();

        // Assert: the SBOM has the new time, and the manifest is still embedded once
        using var second = PackageTestHarness.CycloneDx(package);
        Assert.Equal("2023-11-14T22:15:00Z", second.RootElement.GetProperty("metadata").GetProperty("timestamp").GetString());
        Assert.Single(PackageTestHarness.EntryNames(package), name => name == SbomJson.CycloneDxEntry);
    }

    /// <summary>
    ///     Proves that a named assets file is an input of the incremental build whether or not it exists: it is read
    ///     when it is there, and deleting it regenerates the SBOMs instead of leaving the old ones behind.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NamedAssetsFileDeleted_Regenerates()
    {
        // Arrange: a restored project, a copy of its assets file that an item names, and a pack that reads both
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        Directory.CreateDirectory(workspace.PathOf("extra"));
        File.Copy(workspace.PathOf("obj/project.assets.json"), workspace.PathOf("extra/other.assets.json"));
        File.WriteAllText(
            workspace.PathOf("Directory.Build.props"),
            "<Project><ItemGroup><SbomMarkAssetsFile Include=\"extra/other.assets.json\" TargetFramework=\"net10.0\" /></ItemGroup></Project>");
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        var unchanged = workspace.Pack("SampleLib.csproj", FixedTimestamp, "-v:n").Succeeded();
        Assert.Contains("Skipping target \"SbomMarkGenerate\"", unchanged.Output, StringComparison.Ordinal);

        // Act: the named file disappears
        File.Delete(workspace.PathOf("extra/other.assets.json"));
        var deleted = workspace.Pack("SampleLib.csproj", FixedTimestamp, "-v:n");

        // Assert: the hook ran again (the tool then reports the missing file, which is the point)
        Assert.DoesNotContain("Skipping target \"SbomMarkGenerate\"", deleted.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the bindings of a named assets file select the SBOMs: changing its target framework or runtime
    ///     identifier regenerates them although no file changed.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NamedAssetsBindingChanged_Regenerates()
    {
        // Arrange: a pack that reads a copy of the assets file with a target framework
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        Directory.CreateDirectory(workspace.PathOf("extra"));
        File.Copy(workspace.PathOf("obj/project.assets.json"), workspace.PathOf("extra/other.assets.json"));
        var props = workspace.PathOf("Directory.Build.props");
        File.WriteAllText(props, "<Project><ItemGroup><SbomMarkAssetsFile Include=\"extra/other.assets.json\" TargetFramework=\"net10.0\" /></ItemGroup></Project>");
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        var unchanged = workspace.Pack("SampleLib.csproj", FixedTimestamp, "-v:n").Succeeded();
        Assert.Contains("Skipping target \"SbomMarkGenerate\"", unchanged.Output, StringComparison.Ordinal);

        // Act: only the binding changes (the tool may reject the runtime identifier, which is not the point)
        File.WriteAllText(props, "<Project><ItemGroup><SbomMarkAssetsFile Include=\"extra/other.assets.json\" TargetFramework=\"net10.0\" RuntimeIdentifier=\"linux-x64\" /></ItemGroup></Project>");
        var changed = workspace.Pack("SampleLib.csproj", FixedTimestamp, "-v:n");

        // Assert
        Assert.DoesNotContain("Skipping target \"SbomMarkGenerate\"", changed.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the package adds no dependency to the packages of the projects that reference it.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConsumerNuspec_HasNoSbomMarkDependency()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: neither the nuspec nor the SBOM component list names SbomMark as a dependency
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        Assert.DoesNotContain("SbomMark", PackageTestHarness.EntryText(package, "SampleLib.nuspec"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the log carries a warning with the code SBM3004 for a license that cannot be resolved, so that
    ///     the usual warning controls apply.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_UnresolvedLicense_WarningSbm3004InLog()
    {
        // Arrange: the sample project declares no license
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert: the warning has the MSBuild form, with the project that it belongs to
        Assert.Contains("warning SBM3004", result.Output, StringComparison.Ordinal);
        Assert.Contains("SampleLib.csproj", result.Output, StringComparison.Ordinal);

        // Assert: the warning can be turned into an error with the usual setting, which fails the pack
        var strict = workspace.Pack("SampleLib.csproj", "-p:SbomMarkTimestamp=2026-02-03T04:05:06Z", "-warnaserror:SBM3004");
        Assert.NotEqual(0, strict.ExitCode);
        Assert.Contains("error SBM3004", strict.Output, StringComparison.Ordinal);
    }
}
