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
///     Package tests of the licenses of the sibling projects of one build (decision D68): a library that references two
///     packable projects of its repository, one with an expression license and one with a license file, while the library
///     declares a third license. The probe of the extension reads the license of each sibling from its project file, so
///     the SBOM states it, whether or not the sibling uses SbomMark.
/// </summary>
public class SiblingLicenseTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     Proves that each sibling project that the library references carries the license of its own project, as an
    ///     expression and as a license file with its text, and the library carries its own license, in the embedded SBOM.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SiblingLicenses_EachSiblingCarriesItsOwnLicense()
    {
        // Arrange and act: pack the library, which references both siblings
        using var workspace = PackageTestHarness.Prepare("SiblingLicenses");
        var result = workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", FixedTimestamp).Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Consumer.*.nupkg"));
        Assert.Contains("MIT", SbomJson.Subject(cyclonedx).GetProperty("licenses").ToString(), StringComparison.Ordinal);
        var shared = SbomJson.Find(cyclonedx, "Sample.Shared")!.Value;
        Assert.Equal("pkg:nuget/Sample.Shared@2.0.0", SbomJson.Text(shared, "purl"));
        var sharedLicense = shared.GetProperty("licenses").ToString();
        Assert.Contains("Apache-2.0", sharedLicense, StringComparison.Ordinal);
        Assert.DoesNotContain("MIT", sharedLicense, StringComparison.Ordinal);
        var data = SbomJson.Find(cyclonedx, "Sample.Data")!.Value.GetProperty("licenses").ToString();
        Assert.Contains("LicenseRef-sbommark-Sample.Data-", data, StringComparison.Ordinal);
        Assert.Contains("Sample Data License", data, StringComparison.Ordinal);
        Assert.DoesNotContain("MIT", data, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3004", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a change of the license of a sibling, its expression or the text of its license file, is a change
    ///     of an input of the incremental build: the SBOM of the library is generated again with the new license.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SiblingLicenseChanged_SbomRegenerated()
    {
        // Arrange: pack once
        using var workspace = PackageTestHarness.Prepare("SiblingLicenses");
        workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", FixedTimestamp).Succeeded();

        // Act: change the expression of one sibling, then the text of the license file of the other
        workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", FixedTimestamp, "-p:SampleSharedLicense=BSD-3-Clause").Succeeded();
        using var expression = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Consumer.*.nupkg"));
        var expressionLicense = SbomJson.Find(expression, "Sample.Shared")!.Value.GetProperty("licenses").ToString();
        var licenseFile = workspace.PathOf("Sample.Data/PACKAGE-LICENSE.md");
        File.AppendAllText(licenseFile, "\nThe data may be changed.\n");
        File.SetLastWriteTimeUtc(licenseFile, DateTime.UtcNow.AddMinutes(1));
        workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", FixedTimestamp, "-p:SampleSharedLicense=BSD-3-Clause").Succeeded();
        using var text = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Consumer.*.nupkg"));

        // Assert
        Assert.Contains("BSD-3-Clause", expressionLicense, StringComparison.Ordinal);
        Assert.DoesNotContain("Apache-2.0", expressionLicense, StringComparison.Ordinal);
        Assert.Contains("The data may be changed.", SbomJson.Find(text, "Sample.Data")!.Value.GetProperty("licenses").ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the extension carries the concluded license that each sibling states in its own decoration (decision
    ///     D68, 0.1.6): the probe exports the decoration, the variable file and the variables of the sibling project, whether
    ///     or not it uses SbomMark, and the SBOM of the library states the concluded AND expressions with the provenance of a
    ///     decoration and the marker of the source, so that the conformance profile of BSI reports no missing conclusion
    ///     for the siblings (the same run without the decorations does report it for the license file).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SiblingConcludedByOwnDecoration_ProjectReference_CarriesAndExpression()
    {
        // Arrange: the siblings conclude their own licenses in their own decorations (variables from the project file,
        // a variable item and a variable file); a second workspace packs the same projects without the decorations
        const string bsi = "-p:SbomMarkConformance=bsi-tr-03183-2";
        using var workspace = PackageTestHarness.Prepare("SiblingLicenses");
        using var plain = PackageTestHarness.Prepare("SiblingLicenses");

        // Act
        var result = workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", FixedTimestamp, bsi, "-p:SampleDecorated=true").Succeeded();
        var undecorated = plain.Pack("Sample.Consumer/Sample.Consumer.csproj", FixedTimestamp, bsi).Succeeded();

        // Assert: the concluded expressions of both siblings, next to their declared licenses
        var package = workspace.OnlyPackage("Sample.Consumer.*.nupkg");
        using var cyclonedx = PackageTestHarness.CycloneDx(package);
        var shared = SbomJson.Find(cyclonedx, "Sample.Shared")!.Value;
        Assert.Contains("Apache-2.0", shared.GetProperty("licenses").ToString(), StringComparison.Ordinal);
        Assert.Equal(["Apache-2.0", "BSD-3-Clause"], SbomJson.Concluded(shared));
        Assert.Equal("sibling-decoration", SbomJson.Property(shared, "sbommark:concludedSource"));
        var data = SbomJson.Find(cyclonedx, "Sample.Data")!.Value;
        Assert.Contains("LicenseRef-sbommark-Sample.Data-", data.GetProperty("licenses").ToString(), StringComparison.Ordinal);
        Assert.Equal(["MIT", "CC-BY-4.0"], SbomJson.Concluded(data));
        Assert.Equal("sibling-decoration", SbomJson.Property(data, "sbommark:concludedSource"));

        // Assert: the library itself is unchanged
        Assert.Null(SbomJson.Property(SbomJson.Subject(cyclonedx), "sbommark:concludedSource"));
        Assert.DoesNotContain("SBM3004", result.Output, StringComparison.Ordinal);

        // Assert: the SPDX document states the same conclusions with the marker as a comment line
        using var spdx = JsonDocument.Parse(PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry));
        var spdxData = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => SbomJson.Text(p, "name") == "Sample.Data");
        Assert.Equal("MIT AND CC-BY-4.0", SbomJson.Text(spdxData, "licenseConcluded"));
        Assert.Contains("sbommark:concludedSource=sibling-decoration", spdxData.GetProperty("comment").GetString()!.Split('\n'));

        // Assert: BSI reports a sibling without a conclusion (the license file one) only when it has no decoration
        Assert.Matches(@"SBM7207[^\r\n]*Sample\.Data", undecorated.Output);
        Assert.DoesNotMatch(@"SBM7207[^\r\n]*Sample\.(Data|Shared)", result.Output);
    }

    /// <summary>
    ///     Proves that a change of the decoration of a sibling, of its variable file or of a variable of its project file is
    ///     a change of an input of the incremental build: the SBOM of the library is generated again with the new
    ///     conclusion, and a decoration in a folder whose name contains a semicolon is kept whole.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SiblingDecorationChanged_SbomRegenerated()
    {
        // Arrange: the decoration of Sample.Shared is in a folder whose name contains a semicolon; pack once
        using var workspace = PackageTestHarness.Prepare("SiblingLicenses");
        var folder = workspace.PathOf("Sample.Shared/legal;terms");
        Directory.CreateDirectory(folder);
        File.Move(workspace.PathOf("Sample.Shared/sbom-decoration.yaml"), Path.Join(folder, "sbom-decoration.yaml"));
        const string semicolonEscape = "%3B";
        string[] decorated = ["-p:SampleDecorated=true", $"-p:SampleDecorationFolder=legal{semicolonEscape}terms/"];
        var first = workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", [FixedTimestamp, .. decorated]).Succeeded();
        using var before = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Consumer.*.nupkg"));
        var beforeShared = SbomJson.Find(before, "Sample.Shared")!.Value;

        // Act: change the decoration of one sibling, then the variable file of the other
        var decoration = Path.Join(folder, "sbom-decoration.yaml");
        File.WriteAllText(
            decoration,
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Sample.Shared }\n    concluded-license: \"Apache-2.0 AND Zlib\"\n");
        File.SetLastWriteTimeUtc(decoration, DateTime.UtcNow.AddMinutes(1));
        workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", [FixedTimestamp, .. decorated]).Succeeded();
        using var changed = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Consumer.*.nupkg"));
        var changedShared = SbomJson.Find(changed, "Sample.Shared")!.Value;
        var variables = workspace.PathOf("Sample.Data/variables.json");
        File.WriteAllText(variables, "{ \"data-extra\": \"CC0-1.0\" }");
        File.SetLastWriteTimeUtc(variables, DateTime.UtcNow.AddMinutes(2));
        workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", [FixedTimestamp, .. decorated]).Succeeded();
        using var variableChanged = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Consumer.*.nupkg"));

        // Assert: the decoration in the folder with the semicolon was read, and each change reached the SBOM
        Assert.Equal(["Apache-2.0", "BSD-3-Clause"], SbomJson.Concluded(beforeShared));
        Assert.DoesNotContain("SBM4001", first.Output, StringComparison.Ordinal);
        Assert.Equal(["Apache-2.0", "Zlib"], SbomJson.Concluded(changedShared));
        Assert.Equal(["MIT", "CC0-1.0"], SbomJson.Concluded(SbomJson.Find(variableChanged, "Sample.Data")!.Value));
    }

    /// <summary>
    ///     Proves that the conclusion of the consumer wins over the one that a sibling carries (its own decoration
    ///     overrides the sibling's), without the sibling's marker, while the other sibling keeps its carried conclusion.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SiblingConcludedByOwnDecoration_ConsumerOverrideWins()
    {
        // Arrange and act: the consumer concludes Sample.Shared itself
        using var workspace = PackageTestHarness.Prepare("SiblingLicenses");
        workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", FixedTimestamp, "-p:SampleDecorated=true", "-p:SampleConsumerDecoration=true").Succeeded();

        // Assert
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Consumer.*.nupkg"));
        var shared = SbomJson.Find(cyclonedx, "Sample.Shared")!.Value;
        Assert.Equal(["ISC"], SbomJson.Concluded(shared));
        Assert.Null(SbomJson.Property(shared, "sbommark:concludedSource"));
        var data = SbomJson.Find(cyclonedx, "Sample.Data")!.Value;
        Assert.Equal(["MIT", "CC-BY-4.0"], SbomJson.Concluded(data));
        Assert.Equal("sibling-decoration", SbomJson.Property(data, "sbommark:concludedSource"));
    }

    /// <summary>
    ///     Proves that the probe keeps a license file whose path contains a semicolon, a legal character of a file name
    ///     that is also the separator of an MSBuild list: the sibling still carries the text of its own license file, and
    ///     the file is an input of the incremental build.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_LicenseFilePathWithSemicolon_SiblingCarriesItsLicense()
    {
        // Arrange: move the license file of the sibling into a folder whose name contains a semicolon
        using var workspace = PackageTestHarness.Prepare("SiblingLicenses");
        var folder = workspace.PathOf("Sample.Data/legal;terms");
        Directory.CreateDirectory(folder);
        File.Move(workspace.PathOf("Sample.Data/PACKAGE-LICENSE.md"), Path.Join(folder, "PACKAGE-LICENSE.md"));
        const string semicolonEscape = "%3B";
        var folderProperty = $"-p:SampleDataLicenseFolder=legal{semicolonEscape}terms/";

        // Act
        var result = workspace.Pack("Sample.Consumer/Sample.Consumer.csproj", FixedTimestamp, folderProperty).Succeeded();

        // Assert: the text of the file is in the SBOM, and no license was left unresolved
        using var cyclonedx = PackageTestHarness.CycloneDx(workspace.OnlyPackage("Sample.Consumer.*.nupkg"));
        var data = SbomJson.Find(cyclonedx, "Sample.Data")!.Value.GetProperty("licenses").ToString();
        Assert.Contains("Sample Data License", data, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3004", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3015", result.Output, StringComparison.Ordinal);
    }
}
