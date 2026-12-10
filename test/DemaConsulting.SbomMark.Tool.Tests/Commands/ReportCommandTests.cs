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
    ///     Test that a package without an embedded SBOM is a data error.
    /// </summary>
    [Fact]
    public void ReportCommand_Run_NupkgWithoutSbom_ThrowsInvalidDataException()
    {
        // Arrange: a package with only a readme
        using var folder = new TestFolder();
        var package = folder.Combine("Plain.1.0.0.nupkg");
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            GenerationFixture.AddEntry(archive, "readme.txt", [1]);
        }

        // Act and assert: the report fails with a message that names the manifest folder
        var exception = Assert.Throws<InvalidDataException>(
            () => CommandRunner.Run(ReportCommand.Run, folder, out _, "report", package));
        Assert.Contains("_manifest/", exception.Message);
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
