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

using System.IO.Compression;
using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the ReportCommand class.
/// </summary>
public class ReportCommandTests
{
    /// <summary>
    ///     Generates the SBOMs of the fixture package into a folder.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <param name="fixture">The fixture, which receives the generated files in the <c>sbom</c> subfolder.</param>
    /// <returns>The path of the output folder.</returns>
    private static string GenerateSboms(TestFolder folder, out GenerationFixture fixture)
    {
        fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sbom");
        Assert.Equal(
            0,
            CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(output)));
        return output;
    }

    /// <summary>
    ///     Test that without --output the Markdown goes to the output of the context and nothing else does.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_NoOutputOption_WritesMarkdownToOutput()
    {
        // Arrange: a generated SBOM
        using var folder = new TestFolder();
        var sboms = GenerateSboms(folder, out _);

        // Act: report on it without --output
        var exitCode = CommandRunner.Run(
            ReportCommand.Run, folder, out var log, "report", Path.Join(sboms, GenerationFixture.BaseName + ".cdx.json"));

        // Assert: the log, which mirrors the output, holds the report from its first character
        Assert.Equal(0, exitCode);
        Assert.StartsWith("# ", log);
        Assert.Contains("Fixture.Dep", log);
    }

    /// <summary>
    ///     Test that --output writes a UTF-8 file without a byte order mark, with LF line endings, and creates its folder.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_OutputOption_WritesFileWithLfEndings()
    {
        // Arrange: a generated SBOM and an output file in a folder that does not exist
        using var folder = new TestFolder();
        var sboms = GenerateSboms(folder, out _);
        var report = folder.Combine(Path.Join("docs", "dependencies.md"));

        // Act: report on the SPDX SBOM
        var exitCode = CommandRunner.Run(
            ReportCommand.Run,
            folder,
            out var log,
            "report", Path.Join(sboms, GenerationFixture.BaseName + ".spdx.json"), "--output", report);

        // Assert: the file starts with the title, has no BOM and no CR, and the command says where it wrote
        Assert.Equal(0, exitCode);
        var bytes = File.ReadAllBytes(report);
        Assert.Equal((byte)'#', bytes[0]);
        Assert.DoesNotContain((byte)'\r', bytes);
        Assert.Contains($"Wrote {report}", log);
    }

    /// <summary>
    ///     Test that --depth sets the level of the title, --title replaces the title and the other headings follow.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_DepthAndTitle_OffsetsHeadings()
    {
        // Arrange: a generated SBOM
        using var folder = new TestFolder();
        var sboms = GenerateSboms(folder, out _);

        // Act: report at depth 3 with a title
        var exitCode = CommandRunner.Run(
            ReportCommand.Run,
            folder,
            out var log,
            "report", Path.Join(sboms, GenerationFixture.BaseName + ".cdx.json"), "--depth", "3", "--title", "Release Dependencies");

        // Assert: the title is a level-3 heading, and no heading is above level 3
        Assert.Equal(0, exitCode);
        Assert.StartsWith("### Release Dependencies", log);
        Assert.DoesNotMatch(@"(?m)^#{1,2} ", log);
    }

    /// <summary>
    ///     Test that --dependencies all lists the transitive dependency that the default report leaves out.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_DependenciesAll_ListsTransitiveDependencies()
    {
        // Arrange: a generated SBOM
        using var folder = new TestFolder();
        var sboms = GenerateSboms(folder, out _);
        var sbom = Path.Join(sboms, GenerationFixture.BaseName + ".cdx.json");

        // Act: report with the defaults and with --dependencies all
        CommandRunner.Run(ReportCommand.Run, folder, out var direct, "report", sbom);
        CommandRunner.Run(ReportCommand.Run, folder, out var all, "report", sbom, "--dependencies", "all");

        // Assert: only the all report lists the transitive component
        Assert.DoesNotContain("Fixture.Transitive", direct);
        Assert.Contains("Fixture.Transitive", all);
    }

    /// <summary>
    ///     Test that --notices writes the third-party notices instead of the report.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_NoticesFlag_WritesNotices()
    {
        // Arrange: a generated SBOM
        using var folder = new TestFolder();
        var sboms = GenerateSboms(folder, out _);
        var sbom = Path.Join(sboms, GenerationFixture.BaseName + ".cdx.json");

        // Act: write the report and the notices
        CommandRunner.Run(ReportCommand.Run, folder, out var report, "report", sbom);
        CommandRunner.Run(ReportCommand.Run, folder, out var notices, "report", sbom, "--notices");

        // Assert: the notices are a different document that names the redistributed components
        Assert.NotEqual(report, notices);
        Assert.StartsWith("# ", notices);
        Assert.Contains("Fixture.Dep", notices);
    }

    /// <summary>
    ///     Test that --notices prints the text of the license exception of a <c>WITH</c> expression under its own heading,
    ///     from a CycloneDX file, from an SPDX file and from the SBOM that a package embeds (GitHub issue #98).
    /// </summary>
    /// <param name="format">The kind of input: <c>cdx</c>, <c>spdx</c> or <c>nupkg</c>.</param>
    [Theory]
    [InlineData("cdx")]
    [InlineData("spdx")]
    [InlineData("nupkg")]
    public void ReportCommand_Run_NoticesFlag_ExceptionLicense_PrintsExceptionText(string format)
    {
        // Arrange: an SBOM whose bundled component is under Apache-2.0 WITH LLVM-exception
        using var folder = new TestFolder();
        string input;
        if (format == "nupkg")
        {
            input = folder.Combine("Native.Tool.1.0.0.nupkg");
            using var archive = ZipFile.Open(input, ZipArchiveMode.Create);
            GenerationFixture.AddEntry(archive, "_manifest/cyclonedx_1.6/manifest.cdx.json", System.Text.Encoding.UTF8.GetBytes(ExceptionCycloneDx));
        }
        else
        {
            input = folder.Combine("native." + format + ".json");
            File.WriteAllText(input, format == "cdx" ? ExceptionCycloneDx : ExceptionSpdx);
        }

        // Act
        var exitCode = CommandRunner.Run(ReportCommand.Run, folder, out var notices, "report", input, "--notices");

        // Assert: the license and the exception, each with its text and its users
        Assert.Equal(0, exitCode);
        GenerateCommandExceptionNoticesTests.AssertExceptionText(notices);
    }

    /// <summary>
    ///     A CycloneDX document whose subject contains a component under an expression with an exception.
    /// </summary>
    private const string ExceptionCycloneDx = """
        {
          "bomFormat": "CycloneDX", "specVersion": "1.6", "version": 1,
          "metadata": { "component": { "type": "application", "bom-ref": "app", "name": "App", "version": "1.0.0",
            "components": [
              { "type": "library", "bom-ref": "native", "name": "Native", "version": "1.0.0", "scope": "required",
                "supplier": { "name": "Upstream Project" }, "licenses": [ { "expression": "Apache-2.0 WITH LLVM-exception" } ] }
            ] } },
          "dependencies": [ { "ref": "app", "dependsOn": [ "native" ] } ]
        }
        """;

    /// <summary>
    ///     An SPDX 2.3 document whose subject contains a package under an expression with an exception.
    /// </summary>
    private const string ExceptionSpdx = """
        {
          "spdxVersion": "SPDX-2.3", "dataLicense": "CC0-1.0", "SPDXID": "SPDXRef-DOCUMENT", "name": "App",
          "documentNamespace": "https://example.com/spdx/app-1.0.0",
          "creationInfo": { "created": "2026-01-02T03:04:05Z", "creators": [ "Tool: test" ] },
          "packages": [
            { "SPDXID": "SPDXRef-App", "name": "App", "versionInfo": "1.0.0", "downloadLocation": "NOASSERTION" },
            { "SPDXID": "SPDXRef-Native", "name": "Native", "versionInfo": "1.0.0", "downloadLocation": "NOASSERTION",
              "supplier": "Organization: Upstream Project",
              "licenseDeclared": "Apache-2.0 WITH LLVM-exception", "licenseConcluded": "Apache-2.0 WITH LLVM-exception" }
          ],
          "relationships": [
            { "spdxElementId": "SPDXRef-DOCUMENT", "relationshipType": "DESCRIBES", "relatedSpdxElement": "SPDXRef-App" },
            { "spdxElementId": "SPDXRef-App", "relationshipType": "CONTAINS", "relatedSpdxElement": "SPDXRef-Native" }
          ]
        }
        """;

    /// <summary>
    ///     The CycloneDX document of the report option tests: a subject that depends on a first-party component, two
    ///     third-party components under two licenses and suppliers, and a build tool.
    /// </summary>
    internal const string OptionsSbom = """
        {
          "bomFormat": "CycloneDX",
          "specVersion": "1.6",
          "version": 1,
          "metadata": {
            "timestamp": "2026-01-02T03:04:05Z",
            "component": { "type": "library", "bom-ref": "app", "name": "App", "version": "1.0.0" }
          },
          "components": [
            { "type": "library", "bom-ref": "own", "name": "Acme.Own", "version": "1.0.0",
              "supplier": { "name": "Acme" }, "licenses": [ { "expression": "MIT" } ],
              "properties": [ { "name": "sbommark:provenance", "value": "built-from-source" } ] },
            { "type": "library", "bom-ref": "zed", "name": "Zed.Lib", "version": "2.0.0",
              "purl": "pkg:nuget/Zed.Lib@2.0.0",
              "supplier": { "name": "Zed Corp" }, "licenses": [ { "expression": "MIT" } ] },
            { "type": "library", "bom-ref": "beta", "name": "Beta.Lib", "version": "3.0.0",
              "supplier": { "name": "Beta Inc" }, "licenses": [ { "expression": "Apache-2.0" } ] },
            { "type": "library", "bom-ref": "tool", "name": "Build.Tool", "version": "4.0.0", "scope": "excluded",
              "supplier": { "name": "Tool Corp" }, "licenses": [ { "expression": "MIT" } ] }
          ],
          "dependencies": [ { "ref": "app", "dependsOn": [ "own", "zed", "beta", "tool" ] } ]
        }
        """;

    /// <summary>
    ///     Writes the SBOM of the report option tests.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <returns>The path of the SBOM.</returns>
    internal static string WriteOptionsSbom(TestFolder folder)
    {
        var path = folder.Combine("options.cdx.json");
        File.WriteAllText(path, OptionsSbom);
        return path;
    }

    /// <summary>
    ///     Test that --group license and --group supplier give one table per group, and none is the default.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_Group_OneTablePerLicenseOrSupplier()
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = WriteOptionsSbom(folder);

        // Act: group by license, by supplier, and ungrouped
        CommandRunner.Run(ReportCommand.Run, folder, out var byLicense, "report", sbom, "--group", "license");
        CommandRunner.Run(ReportCommand.Run, folder, out var bySupplier, "report", sbom, "--group", "supplier");
        CommandRunner.Run(ReportCommand.Run, folder, out var none, "report", sbom);

        // Assert: a heading for each group, and none without the option
        Assert.Contains("### Apache-2.0", byLicense, StringComparison.Ordinal);
        Assert.Contains("### MIT", byLicense, StringComparison.Ordinal);
        Assert.Contains("### Beta Inc", bySupplier, StringComparison.Ordinal);
        Assert.Contains("### Zed Corp", bySupplier, StringComparison.Ordinal);
        Assert.DoesNotContain("### MIT", none, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a grouped report leaves out the column of the grouped-by field, with and without --purl, and that
    ///     the ungrouped report keeps all columns.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_Group_OmitsGroupedByColumn()
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = WriteOptionsSbom(folder);

        // Act
        CommandRunner.Run(ReportCommand.Run, folder, out var byLicense, "report", sbom, "--group", "license");
        CommandRunner.Run(ReportCommand.Run, folder, out var bySupplier, "report", sbom, "--group", "supplier");
        CommandRunner.Run(ReportCommand.Run, folder, out var byLicensePurl, "report", sbom, "--group", "license", "--purl");
        CommandRunner.Run(ReportCommand.Run, folder, out var bySupplierPurl, "report", sbom, "--group", "supplier", "--purl");
        CommandRunner.Run(ReportCommand.Run, folder, out var none, "report", sbom);

        // Assert: the license grouping keeps the supplier, the supplier grouping keeps the license
        Assert.Contains("| Name | Version | Supplier |\n| --- | --- | --- |\n", byLicense, StringComparison.Ordinal);
        Assert.DoesNotContain("License |", byLicense, StringComparison.Ordinal);
        Assert.Contains("| Name | Version | License |\n| --- | --- | --- |\n", bySupplier, StringComparison.Ordinal);
        Assert.DoesNotContain("Supplier |", bySupplier, StringComparison.Ordinal);

        // Assert: the purl column stays the last column
        Assert.Contains("| Name | Version | Supplier | Purl |\n", byLicensePurl, StringComparison.Ordinal);
        Assert.Contains("| Zed.Lib | 2.0.0 | Zed Corp | `pkg:nuget/Zed.Lib@2.0.0` |", byLicensePurl, StringComparison.Ordinal);
        Assert.Contains("| Name | Version | License | Purl |\n", bySupplierPurl, StringComparison.Ordinal);
        Assert.Contains("| Zed.Lib | 2.0.0 | MIT | `pkg:nuget/Zed.Lib@2.0.0` |", bySupplierPurl, StringComparison.Ordinal);

        // Assert: no grouping keeps all four columns
        Assert.Contains("| Name | Version | License | Supplier |\n", none, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --third-party-only leaves out the first-party component.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_ThirdPartyOnly_LeavesOutFirstParty()
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = WriteOptionsSbom(folder);

        // Act
        CommandRunner.Run(ReportCommand.Run, folder, out var all, "report", sbom);
        CommandRunner.Run(ReportCommand.Run, folder, out var thirdParty, "report", sbom, "--third-party-only");

        // Assert
        Assert.Contains("| Acme.Own |", all, StringComparison.Ordinal);
        Assert.DoesNotContain("| Acme.Own |", thirdParty, StringComparison.Ordinal);
        Assert.Contains("| Zed.Lib |", thirdParty, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --build-dependencies adds the build-time components in a separate section after the shipped ones.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_BuildDependencies_AddsSeparateSection()
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = WriteOptionsSbom(folder);

        // Act
        CommandRunner.Run(ReportCommand.Run, folder, out var without, "report", sbom);
        CommandRunner.Run(ReportCommand.Run, folder, out var with, "report", sbom, "--build-dependencies");

        // Assert: the build tool appears only with the option, after the shipped components
        Assert.DoesNotContain("| Build.Tool |", without, StringComparison.Ordinal);
        var shipped = with.IndexOf("| Zed.Lib |", StringComparison.Ordinal);
        var build = with.IndexOf("| Build.Tool |", StringComparison.Ordinal);
        Assert.True(shipped >= 0 && build > shipped);
    }

    /// <summary>
    ///     Test that the table has no Purl column by default and gets one with --purl.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_Purl_AddsPurlColumnOnlyWhenAsked()
    {
        // Arrange
        using var folder = new TestFolder();
        var sbom = WriteOptionsSbom(folder);

        // Act
        CommandRunner.Run(ReportCommand.Run, folder, out var without, "report", sbom);
        CommandRunner.Run(ReportCommand.Run, folder, out var with, "report", sbom, "--purl");

        // Assert: the default table ends with the supplier, and --purl adds the code span of the purl
        Assert.Contains("| Name | Version | License | Supplier |", without, StringComparison.Ordinal);
        Assert.DoesNotContain("Purl", without, StringComparison.Ordinal);
        Assert.DoesNotContain("pkg:nuget", without, StringComparison.Ordinal);
        Assert.Contains("| Name | Version | License | Supplier | Purl |", with, StringComparison.Ordinal);
        Assert.Contains("| Zed.Lib | 2.0.0 | MIT | Zed Corp | `pkg:nuget/Zed.Lib@2.0.0` |", with, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a package input is read through the SBOM embedded under _manifest/.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_NupkgInput_ReadsEmbeddedSbom()
    {
        // Arrange: a package that embeds the SPDX SBOM the way Microsoft's tooling places it
        using var folder = new TestFolder();
        var sboms = GenerateSboms(folder, out _);
        var package = folder.Combine("Embedded.1.0.0.nupkg");
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            GenerationFixture.AddEntry(archive, "readme.txt", [1]);
            GenerationFixture.AddEntry(
                archive,
                "_manifest/spdx_2.2/manifest.spdx.json",
                File.ReadAllBytes(Path.Join(sboms, GenerationFixture.BaseName + ".spdx.json")));
        }

        // Act: report on the package
        var exitCode = CommandRunner.Run(ReportCommand.Run, folder, out var log, "report", package);

        // Assert: the report lists the dependency of the embedded SBOM
        Assert.Equal(0, exitCode);
        Assert.Contains("Fixture.Dep", log);
    }

    /// <summary>
    ///     Test that a package without an embedded SBOM is reported as SBM6001 with exit code 1 and writes no document.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_NupkgWithoutSbom_ReportsSbm6001AndExitsOne()
    {
        // Arrange: a package with only a readme
        using var folder = new TestFolder();
        var package = folder.Combine("Plain.1.0.0.nupkg");
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            GenerationFixture.AddEntry(archive, "readme.txt", [1]);
        }

        var output = folder.Combine("report.md");

        // Act: report on the package
        var exitCode = CommandRunner.Run(ReportCommand.Run, folder, out var log, "report", package, "--output", output);

        // Assert: the error carries the code that check, verify and extract use, and no document is written
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM6001:", log);
        Assert.Contains("Plain.1.0.0.nupkg", log);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a package that does not exist or is not a zip archive is reported as SBM3007 with exit code 1.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_MissingOrBrokenPackage_ReportsSbm3007AndExitsOne()
    {
        // Arrange: a missing package and a file that only has the extension of a package
        using var folder = new TestFolder();
        var broken = folder.Combine("Broken.1.0.0.nupkg");
        File.WriteAllText(broken, "this is not a zip archive");

        // Act: report on each
        var missingExit = CommandRunner.Run(ReportCommand.Run, folder, out var missingLog, "report", folder.Combine("Missing.1.0.0.nupkg"));
        var brokenExit = CommandRunner.Run(ReportCommand.Run, folder, out var brokenLog, "report", broken);

        // Assert: both are coded errors, not a plain exception
        Assert.Equal(1, missingExit);
        Assert.Contains("error SBM3007:", missingLog);
        Assert.Equal(1, brokenExit);
        Assert.Contains("error SBM3007:", brokenLog);
    }

    /// <summary>
    ///     Test that a missing SBOM file is reported with its code on the error output, with exit code 1.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_MissingSbomFile_ReportsErrorAndExitsOne()
    {
        // Arrange and act: report on a file that does not exist
        using var folder = new TestFolder();
        var exitCode = CommandRunner.Run(
            ReportCommand.Run, folder, out var log, "report", folder.Combine("missing.cdx.json"));

        // Assert: the error carries the code of a missing file
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM1001:", log);
    }

    /// <summary>
    ///     Test that a wrong number of inputs and an invalid option value are argument errors.
    /// </summary>
    /// <param name="option">The option name, or an empty string for none.</param>
    /// <param name="value">The option value.</param>
    /// <param name="inputs">The number of input arguments.</param>
    /// <param name="expected">A fragment of the expected message.</param>
    [Theory]
    [InlineData("", "", 0, "report requires one input")]
    [InlineData("", "", 2, "report requires one input")]
    [InlineData("--group", "purple", 1, "--group must be none, license or supplier, not 'purple'")]
    [InlineData("--dependencies", "some", 1, "--dependencies must be direct or all, not 'some'")]
    public void ReportCommand_Run_InvalidArguments_ThrowsArgumentException(
        string option, string value, int inputs, string expected)
    {
        // Arrange: the arguments of the invalid call
        using var folder = new TestFolder();
        var args = new List<string> { "report" };
        args.AddRange(Enumerable.Range(1, inputs).Select(i => $"input{i}.json"));
        if (option.Length > 0)
        {
            args.AddRange([option, value]);
        }

        // Act and assert: the command rejects them with a message that names the problem
        var exception = Assert.Throws<ArgumentException>(
            () => CommandRunner.Run(ReportCommand.Run, folder, out _, [.. args]));
        Assert.Contains(expected, exception.Message);
    }
}
