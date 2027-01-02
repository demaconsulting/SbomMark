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

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of the migration from <c>Microsoft.Sbom.Targets</c> and of the inputs that describe the SBOM
///     author and the manufacturer: the property spellings that are honored, the dead ones that are reported, the
///     cross-checks against the nuspec and the build-time dependencies.
/// </summary>
public class MigrationTests
{
    /// <summary>
    ///     Proves that the <c>SbomGenerationPackage*</c> names, which Microsoft.Sbom.Targets reads, are honored: the
    ///     supplier overrides the authors, and a name and version that equal the nuspec give no warning.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SbomGenerationNames_Honored()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack(
            "SampleLib.csproj",
            "-p:SbomGenerationPackageSupplier=Organization: Honored Corp",
            "-p:SbomGenerationPackageName=SampleLib",
            "-p:SbomGenerationPackageVersion=1.0.0").Succeeded();

        // Assert: the supplier is the one given, without its prefix, and nothing is reported about the names
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        Assert.Equal("Honored Corp", SbomJson.Subject(cyclonedx).GetProperty("supplier").GetProperty("name").GetString());
        Assert.DoesNotContain("SBM5003", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM5011", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that each dead <c>SBOMPackage*</c> property that a project sets gets the warning SBM5011, which names
    ///     the property that Microsoft.Sbom.Targets does read, and that the values are still cross-checked.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_DeadSbomPackageNames_WarnsSbm5011()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: the DEMA template sets these three names
        var result = workspace.Pack(
            "SampleLib.csproj",
            "-p:SBOMPackageName=SampleLib",
            "-p:SBOMPackageVersion=1.0.0",
            "-p:SBOMPackageSupplier=Organization: Template Corp").Succeeded();

        // Assert: one warning per property, naming the live property
        foreach (var name in new[] { "SBOMPackageName", "SBOMPackageVersion", "SBOMPackageSupplier" })
        {
            Assert.Contains(
                result.Output.Split('\n'),
                line => line.Contains("warning SBM5011", StringComparison.Ordinal) &&
                        line.Contains($"The property {name} ", StringComparison.Ordinal) &&
                        line.Contains(name.Replace("SBOMPackage", "SbomGenerationPackage", StringComparison.Ordinal), StringComparison.Ordinal));
        }

        // Assert: the supplier is still honored, so a migrating project keeps working
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        Assert.Equal("Template Corp", SbomJson.Subject(cyclonedx).GetProperty("supplier").GetProperty("name").GetString());
    }

    /// <summary>
    ///     Proves that a legacy version that differs from the nuspec gives SBM5003 and that the nuspec version is the
    ///     one in the SBOM.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_LegacyVersionDiffers_WarnsNuspecWins()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack("SampleLib.csproj", "-p:SbomGenerationPackageVersion=9.9.9").Succeeded();

        // Assert
        Assert.Contains("warning SBM5003", result.Output, StringComparison.Ordinal);
        Assert.Contains("'9.9.9' differs from the nuspec version '1.0.0'", result.Output, StringComparison.Ordinal);
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        Assert.Equal("1.0.0", SbomJson.Text(SbomJson.Subject(cyclonedx), "version"));
    }

    /// <summary>
    ///     Proves that <c>GenerateSBOM=false</c>, the switch of Microsoft.Sbom.Targets, turns SbomMark off.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_GenerateSbomFalse_NoManifest()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        workspace.Pack("SampleLib.csproj", "-p:GenerateSBOM=false").Succeeded();

        // Assert
        Assert.DoesNotContain(
            PackageTestHarness.EntryNames(workspace.OnlyPackage("SampleLib.*.nupkg")),
            name => name.StartsWith("_manifest/", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the SBOM creator and the manufacturer take their URL from the project URL when no input names
    ///     one, and that the inputs override the defaults.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_Defaults_AuthorUrlFromProjectUrl()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: the project URL is the only URL
        workspace.Pack("SampleLib.csproj", "-p:PackageProjectUrl=https://example.org/sample", "-p:Authors=Sample Co").Succeeded();

        // Assert: the creator and the manufacturer of the subject use it
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using (var defaults = PackageTestHarness.CycloneDx(package))
        {
            var creator = defaults.RootElement.GetProperty("metadata").GetProperty("manufacturer");
            Assert.Equal("https://example.org/sample", creator.GetProperty("url")[0].GetString());
            Assert.Equal("https://example.org/sample", SbomJson.Subject(defaults).GetProperty("manufacturer").GetProperty("url")[0].GetString());
        }

        // Act: name the creator, its URL and email, and the manufacturer URL
        workspace.Pack(
            "SampleLib.csproj",
            "-p:PackageProjectUrl=https://example.org/sample",
            "-p:Authors=Sample Co",
            "-p:SbomMarkAuthor=Author Org",
            "-p:SbomMarkAuthorUrl=https://example.org/author",
            "-p:SbomMarkAuthorEmail=sbom@example.org",
            "-p:SbomMarkManufacturerUrl=https://example.org/maker").Succeeded();

        // Assert
        using var explicitInputs = PackageTestHarness.CycloneDx(package);
        var named = explicitInputs.RootElement.GetProperty("metadata").GetProperty("manufacturer");
        Assert.Equal("Author Org", named.GetProperty("name").GetString());
        Assert.Equal("https://example.org/author", named.GetProperty("url")[0].GetString());
        Assert.Equal("sbom@example.org", named.GetProperty("contact")[0].GetProperty("email").GetString());
        Assert.Equal("https://example.org/maker", SbomJson.Subject(explicitInputs).GetProperty("manufacturer").GetProperty("url")[0].GetString());
    }

    /// <summary>
    ///     Proves that the SBOM creator and the manufacturer take their URL from the repository URL when the project
    ///     has no project URL.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NoProjectUrl_AuthorUrlFromRepositoryUrl()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act: the repository URL is the only URL
        workspace.Pack("SampleLib.csproj", "-p:RepositoryUrl=https://example.org/sample.git", "-p:Authors=Sample Co").Succeeded();

        // Assert: the creator and the manufacturer of the subject use it
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var creator = cyclonedx.RootElement.GetProperty("metadata").GetProperty("manufacturer");
        Assert.Equal("https://example.org/sample.git", creator.GetProperty("url")[0].GetString());
        Assert.Equal("https://example.org/sample.git", SbomJson.Subject(cyclonedx).GetProperty("manufacturer").GetProperty("url")[0].GetString());
    }

    /// <summary>
    ///     Proves that <c>SbomMarkConcludeFromDeclared=true</c> concludes the license of a third-party component from
    ///     its declared license, and that it does not by default.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ConcludeFromDeclared_ConcludesThirdPartyLicense()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj").Succeeded();
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        string withoutOption;
        using (var defaults = PackageTestHarness.CycloneDx(package))
        {
            withoutOption = SbomJson.Find(defaults, PackageTestHarness.PackageId)!.Value.GetRawText();
        }

        // Act: pack again with the option
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkConcludeFromDeclared=true").Succeeded();

        // Assert: the third-party component has a concluded license only with the option
        using var concluded = PackageTestHarness.CycloneDx(package);
        var withOption = SbomJson.Find(concluded, PackageTestHarness.PackageId)!.Value.GetRawText();
        Assert.DoesNotContain("concluded", withoutOption, StringComparison.Ordinal);
        Assert.Contains("concluded", withOption, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the build-time dependencies, here the SbomMark package itself, are in the SBOM by default,
    ///     classified as excluded from the shipped scope.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_Default_SbomHoldsBuildDependencies()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        workspace.Pack("SampleLib.csproj").Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var buildTool = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId);
        Assert.NotNull(buildTool);
        Assert.Equal("excluded", SbomJson.Text(buildTool.Value, "scope"));
    }

    /// <summary>
    ///     Proves that <c>SbomMarkIncludeBuildDependencies=false</c> leaves the build-time dependencies out.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_IncludeBuildDependenciesFalse_SbomOmitsThem()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkIncludeBuildDependencies=false").Succeeded();

        // Assert: the package is not in the SBOM, in either format
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        Assert.Null(SbomJson.Find(cyclonedx, PackageTestHarness.PackageId));
        Assert.DoesNotContain(PackageTestHarness.PackageId, PackageTestHarness.EntryText(package, SbomJson.SpdxEntry), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the formats property limits the embedded SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_FormatsProperty_EmbedsOnlyTheNamedFormat()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        workspace.Pack("SampleLib.csproj", "-p:SbomMarkFormats=SPDX").Succeeded();

        // Assert
        var entries = PackageTestHarness.EntryNames(workspace.OnlyPackage("SampleLib.*.nupkg"));
        Assert.Contains(SbomJson.SpdxEntry, entries);
        Assert.DoesNotContain(SbomJson.CycloneDxEntry, entries);
    }

    /// <summary>
    ///     Proves that the sidecar directory receives byte copies of the embedded SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SidecarDirectory_HoldsByteCopiesOfEmbeddedSboms()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        var sidecars = workspace.PathOf("sidecars");

        // Act
        workspace.Pack("SampleLib.csproj", $"-p:SbomMarkSidecarDirectory={sidecars}").Succeeded();

        // Assert
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        Assert.Equal(PackageTestHarness.EntryBytes(package, SbomJson.CycloneDxEntry), File.ReadAllBytes(Path.Join(sidecars, "SampleLib.1.0.0.cdx.json")));
        Assert.Equal(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry), File.ReadAllBytes(Path.Join(sidecars, "SampleLib.1.0.0.spdx.json")));
        using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Join(sidecars, "SampleLib.1.0.0.cdx.json")));
        Assert.Equal("CycloneDX", json.RootElement.GetProperty("bomFormat").GetString());
    }

    /// <summary>
    ///     Proves that <c>SbomMarkOutputName</c> names the sidecar files (the tool fills the fields), that the sidecars are
    ///     still byte copies of the embedded SBOMs, that a changed pattern regenerates the SBOMs under the new names, and
    ///     that a name that is a path fails the build with the message of the tool (decision D79).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_OutputNameProperty_NamesSidecarFiles()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");
        var sidecars = workspace.PathOf("sidecars");

        // Act: a pattern with fields, then another pattern
        workspace.Pack("SampleLib.csproj", $"-p:SbomMarkSidecarDirectory={sidecars}", "-p:SbomMarkOutputName={subject}_{version}.{format}").Succeeded();
        var first = Directory.GetFiles(sidecars).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        workspace.Pack("SampleLib.csproj", $"-p:SbomMarkSidecarDirectory={sidecars}", "-p:SbomMarkOutputName=bom-{version}.{format}").Succeeded();
        var both = Directory.GetFiles(sidecars).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();

        // Assert: each pattern names the files of its pack, and they are byte copies of the embedded SBOMs
        Assert.Equal(["SampleLib_1.0.0.cdx.json", "SampleLib_1.0.0.spdx.json"], first);
        Assert.Equal(["SampleLib_1.0.0.cdx.json", "SampleLib_1.0.0.spdx.json", "bom-1.0.0.cdx.json", "bom-1.0.0.spdx.json"], both);
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        Assert.Equal(PackageTestHarness.EntryBytes(package, SbomJson.CycloneDxEntry), File.ReadAllBytes(Path.Join(sidecars, "bom-1.0.0.cdx.json")));
        Assert.Equal(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry), File.ReadAllBytes(Path.Join(sidecars, "bom-1.0.0.spdx.json")));

        // Act and assert: a name with a path fails the pack with the message of the tool (and deletes the package)
        var refused = workspace.Pack("SampleLib.csproj", $"-p:SbomMarkSidecarDirectory={sidecars}", "-p:SbomMarkOutputName=sub/{subject}.{format}");
        Assert.NotEqual(0, refused.ExitCode);
        Assert.Contains("has a path separator", refused.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the sidecar files that <c>SbomMarkOutputName</c> names are outputs of the incremental build although
    ///     only the tool knows their names: a pack with nothing changed is skipped, and a sidecar file that was deleted is
    ///     written again by the next pack (decision D79).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_OutputNameSidecarDeleted_RegeneratesIt()
    {
        // Arrange: pack once with a pattern, and pack again with nothing changed
        using var workspace = PackageTestHarness.Prepare("Direct");
        var sidecars = workspace.PathOf("sidecars");
        string[] arguments = [$"-p:SbomMarkSidecarDirectory={sidecars}", "-p:SbomMarkOutputName={subject}_{version}.{format}", "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z", "-v:n"];
        workspace.Pack("SampleLib.csproj", arguments).Succeeded();
        var cyclonedx = Path.Join(sidecars, "SampleLib_1.0.0.cdx.json");
        var spdx = Path.Join(sidecars, "SampleLib_1.0.0.spdx.json");
        var unchanged = workspace.Pack("SampleLib.csproj", arguments).Succeeded();
        var bytes = File.ReadAllBytes(cyclonedx);

        // Act: delete one sidecar file and pack again
        File.Delete(cyclonedx);
        var deleted = workspace.Pack("SampleLib.csproj", arguments).Succeeded();

        // Assert: the unchanged pack was skipped, and the deleted file is back, as it was, next to the other one
        Assert.Contains("Skipping target \"SbomMarkGenerate\"", unchanged.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Skipping target \"SbomMarkGenerate\"", deleted.Output, StringComparison.Ordinal);
        Assert.Equal(bytes, File.ReadAllBytes(cyclonedx));
        Assert.True(File.Exists(spdx));
    }
}
