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

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of the documents that the build generates from the SBOM: the Markdown dependency report, the
///     third-party notices and the embedding of the notices into the package (decision D25).
/// </summary>
/// <remarks>
///     The tool-shaped fixture serves here because its tool package has direct third-party dependencies (through
///     the first-party library), transitive ones (Microsoft.Extensions.Logging brings several packages) and a
///     build-time dependency (the SbomMark package), so each report option has something to select.
/// </remarks>
public class DocumentTests
{
    /// <summary>
    ///     Proves that the dependency report is written to the named file during the pack, at the named heading depth,
    ///     with LF line endings and no byte order mark.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ReportFileSet_WritesDependencyReport()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var report = workspace.PathOf("docs/generated/dependencies.md");

        // Act
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={report}", "-p:SbomMarkReportDepth=2").Succeeded();

        // Assert: the file, in a folder that did not exist, is a level-2 document
        var bytes = File.ReadAllBytes(report);
        Assert.NotEqual(0xEF, bytes[0]);
        Assert.DoesNotContain((byte)'\r', bytes);
        var text = Encoding.UTF8.GetString(bytes);
        Assert.StartsWith("## ", text, StringComparison.Ordinal);
        Assert.Contains("Sample.Lib", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the report lists the direct dependencies of the package by default, and the transitive
    ///     dependencies and the build-time components only when asked.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ReportDefaults_DirectDependenciesOnly()
    {
        // Arrange: pack with the defaults, then with both options
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var defaults = workspace.PathOf("docs/default.md");
        var everything = workspace.PathOf("docs/everything.md");
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={defaults}").Succeeded();

        // Act
        workspace.Pack(
            "Sample.Tool/Sample.Tool.csproj",
            $"-p:SbomMarkReportFile={everything}",
            "-p:SbomMarkReportDependencies=all",
            "-p:SbomMarkReportIncludeBuildDependencies=true").Succeeded();

        // Assert: by default the direct dependencies are there (the first-party library is looked through), the
        // transitive packages of Microsoft.Extensions.Logging and the build tool are not
        var direct = File.ReadAllText(defaults);
        Assert.Contains("Newtonsoft.Json", direct, StringComparison.Ordinal);
        Assert.Contains("Microsoft.Extensions.Logging ", direct, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft.Extensions.Options", direct, StringComparison.Ordinal);
        Assert.DoesNotContain(PackageTestHarness.PackageId, direct, StringComparison.Ordinal);

        // Assert: asked for, the transitive packages and the build tool are listed too
        var all = File.ReadAllText(everything);
        Assert.Contains("Microsoft.Extensions.Options", all, StringComparison.Ordinal);
        Assert.Contains(PackageTestHarness.PackageId, all, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the grouping property groups the report by license or by supplier.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ReportGrouping_GroupsByLicenseAndSupplier()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var plain = workspace.PathOf("docs/plain.md");
        var byLicense = workspace.PathOf("docs/license.md");
        var bySupplier = workspace.PathOf("docs/supplier.md");
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={plain}").Succeeded();

        // Act
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={byLicense}", "-p:SbomMarkReportGrouping=license").Succeeded();
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={bySupplier}", "-p:SbomMarkReportGrouping=supplier").Succeeded();

        // Assert: a group heading under the shipped section only with the option
        Assert.DoesNotMatch(@"(?m)^### ", File.ReadAllText(plain));
        Assert.Contains("### MIT", File.ReadAllText(byLicense), StringComparison.Ordinal);
        Assert.Matches(@"(?m)^### \S", File.ReadAllText(bySupplier));

        // Assert: a grouped table leaves out the grouped-by column (the ungrouped table keeps all four)
        Assert.Contains("| Name | Version | License | Supplier |", File.ReadAllText(plain), StringComparison.Ordinal);
        Assert.Contains("| Name | Version | Supplier |", File.ReadAllText(byLicense), StringComparison.Ordinal);
        Assert.DoesNotContain("| License |", File.ReadAllText(byLicense), StringComparison.Ordinal);
        Assert.Contains("| Name | Version | License |", File.ReadAllText(bySupplier), StringComparison.Ordinal);
        Assert.DoesNotContain("| Supplier |", File.ReadAllText(bySupplier), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the third-party-only property leaves the first-party library out of the report.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ReportThirdPartyOnly_LeavesFirstPartyOut()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var all = workspace.PathOf("docs/all.md");
        var thirdParty = workspace.PathOf("docs/third-party.md");
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={all}").Succeeded();

        // Act
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={thirdParty}", "-p:SbomMarkReportThirdPartyOnly=true").Succeeded();

        // Assert: the first-party library is a row of the default report only
        Assert.Matches(@"\| Sample\.Lib \|", File.ReadAllText(all));
        Assert.DoesNotMatch(@"\| Sample\.Lib \|", File.ReadAllText(thirdParty));
        Assert.Contains("Newtonsoft.Json", File.ReadAllText(thirdParty), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the report has no purl column by default and gets one with the purl property.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ReportPurl_AddsPurlColumnOnlyWhenAsked()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var plain = workspace.PathOf("docs/plain.md");
        var withPurl = workspace.PathOf("docs/purl.md");
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={plain}").Succeeded();

        // Act
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkReportFile={withPurl}", "-p:SbomMarkReportPurl=true").Succeeded();

        // Assert: the column and the purl of a package only with the property
        Assert.Contains("| Name | Version | License | Supplier |", File.ReadAllText(plain), StringComparison.Ordinal);
        Assert.DoesNotContain("Purl", File.ReadAllText(plain), StringComparison.Ordinal);
        Assert.DoesNotContain("pkg:nuget", File.ReadAllText(plain), StringComparison.Ordinal);
        Assert.Contains("| Supplier | Purl |", File.ReadAllText(withPurl), StringComparison.Ordinal);
        Assert.Contains("`pkg:nuget/Newtonsoft.Json@13.0.3`", File.ReadAllText(withPurl), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the third-party notices are written to the named file, cover the transitive third-party
    ///     component whatever the report options say, and carry no versions.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_NoticesFileSet_WritesNotices()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var notices = workspace.PathOf("docs/THIRD-PARTY-NOTICES.md");

        // Act
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", $"-p:SbomMarkNoticesFile={notices}").Succeeded();

        // Assert
        var text = File.ReadAllText(notices);
        Assert.Contains("Newtonsoft.Json", text, StringComparison.Ordinal);
        Assert.Contains("MIT", text, StringComparison.Ordinal);
        Assert.DoesNotContain("13.0.3", text, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', text);
    }

    /// <summary>
    ///     Proves that the notices are embedded into the package as the owned notices entry when asked, and are the
    ///     same text as the notices file of the same pack.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_EmbedNotices_PackageHasNotices()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("ToolShaped");
        var notices = workspace.PathOf("docs/THIRD-PARTY-NOTICES.md");

        // Act
        workspace.Pack("Sample.Tool/Sample.Tool.csproj", "-p:SbomMarkEmbedNotices=true", $"-p:SbomMarkNoticesFile={notices}").Succeeded();

        // Assert
        var package = workspace.OnlyPackage("Sample.Tool.*.nupkg");
        Assert.Equal(File.ReadAllBytes(notices), PackageTestHarness.EntryBytes(package, SbomJson.NoticesEntry));
    }

    /// <summary>
    ///     Proves that the notices are not embedded unless asked.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_EmbedNoticesOff_PackageHasNoNotices()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("ToolShaped");

        // Act
        workspace.Pack("Sample.Lib/Sample.Lib.csproj").Succeeded();

        // Assert
        Assert.DoesNotContain(SbomJson.NoticesEntry, PackageTestHarness.EntryNames(workspace.OnlyPackage("Sample.Lib.*.nupkg")));
    }
}
