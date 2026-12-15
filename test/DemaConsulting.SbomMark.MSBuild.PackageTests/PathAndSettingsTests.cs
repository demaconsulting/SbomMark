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

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of how settings and paths reach the tool: values that the response file format treats specially,
///     and a checkout whose path holds blanks and characters outside ASCII.
/// </summary>
public class PathAndSettingsTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     The path of the workspace below the temporary folder: a blank and a Greek capital delta.
    /// </summary>
    private const string UnicodeRoot = "build space/\u0394 checkout";

    /// <summary>
    ///     Proves that a setting whose value starts with <c>#</c> or <c>@</c> reaches the real tool
    ///     whole: the settings file does not hold the value as a line of its own (the tool would drop it as a comment or
    ///     read it as another response file), and the SBOM names the supplier exactly as it was given.
    /// </summary>
    /// <param name="supplier">The supplier that the project sets.</param>
    [Theory]
    [InlineData("#1 Software Inc")]
    [InlineData("@Acme Corp")]
    [InlineData("@@Double Corp")]
    public void SbomMarkMsbuild_Pack_SupplierWithSpecialFirstCharacter_ReachesToolWhole(string supplier)
    {
        // Arrange and act
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj", FixedTimestamp, $"-p:SbomMarkSupplier={supplier}", "-p:SbomMarkAuthor=#Author Org").Succeeded();

        // Assert: the settings file keeps the values out of the response file lines
        var settings = File.ReadAllLines(Assert.Single(Directory.GetFiles(workspace.PathOf("obj"), "settings.rsp", SearchOption.AllDirectories)));
        Assert.DoesNotContain(settings, line => line == supplier || line == "#Author Org");

        // Assert: the tool read both values, which are in the SBOM as they were given
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("SampleLib.*.nupkg"));
        var text = cyclonedx.RootElement.GetRawText();
        Assert.Contains(System.Text.Json.JsonSerializer.Serialize(supplier).Trim('"'), text, StringComparison.Ordinal);
        Assert.Contains("#Author Org", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a pack in a checkout whose path holds a blank and a character outside ASCII works end to end: the
    ///     real task, the settings file, the tool, the embedded SBOMs, the sidecar folder, the report and the notices all
    ///     work with paths below it, and the files are written where the project asked.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_UnicodeAndSpacePath_WritesEveryOutput()
    {
        // Arrange: the workspace below "build space/Δ checkout", and outputs with the same kind of names
        using var workspace = PackageTestHarness.PrepareAt("Direct", UnicodeRoot);
        var sidecars = workspace.PathOf("sidecar \u0394");
        var report = workspace.PathOf("docs \u0394/dependency report.md");
        var notices = workspace.PathOf("docs \u0394/notices \u0394.md");

        // Act
        workspace.Pack(
            "SampleLib.csproj",
            FixedTimestamp,
            $"-p:SbomMarkSidecarDirectory={sidecars}",
            $"-p:SbomMarkReportFile={report}",
            $"-p:SbomMarkNoticesFile={notices}").Succeeded();

        // Assert: the package has the SBOMs, the sidecars are byte copies of them, and the documents exist
        Assert.Contains(UnicodeRoot.Replace('/', Path.DirectorySeparatorChar), workspace.Root, StringComparison.Ordinal);
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        Assert.Equal(PackageTestHarness.EntryBytes(package, SbomJson.CycloneDxEntry), File.ReadAllBytes(Path.Join(sidecars, "SampleLib.1.0.0.cdx.json")));
        Assert.Equal(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry), File.ReadAllBytes(Path.Join(sidecars, "SampleLib.1.0.0.spdx.json")));
        Assert.Contains("SampleLib", File.ReadAllText(report), StringComparison.Ordinal);
        Assert.True(new FileInfo(notices).Length > 0, "The notices file is written");

        // Assert: the settings file is in the intermediate folder of the project, below the same path
        Assert.Single(Directory.GetFiles(workspace.PathOf("obj"), "settings.rsp", SearchOption.AllDirectories));
    }
}
