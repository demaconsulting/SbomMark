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
using System.Text;
using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the embedding, report and notices options of the GenerateCommand class.
/// </summary>
public class GenerateCommandEmbedTests
{
    /// <summary>
    ///     The manifest path of the embedded CycloneDX SBOM.
    /// </summary>
    private const string CycloneDxEntry = "_manifest/cyclonedx_1.6/manifest.cdx.json";

    /// <summary>
    ///     The manifest path of the embedded SPDX SBOM.
    /// </summary>
    private const string SpdxEntry = "_manifest/spdx_2.3/manifest.spdx.json";

    /// <summary>
    ///     The manifest path of the embedded notices.
    /// </summary>
    private const string NoticesEntry = "_manifest/notices/THIRD-PARTY-NOTICES.md";

    /// <summary>
    ///     Test that --embed adds both SBOMs to the package, reports it, and writes no other file without --output.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_Embed_AddsSbomsToPackage()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, EmbedArguments(fixture, "--embed"));

        // Assert: the package holds both SBOMs, which load, and nothing else was written
        Assert.Equal(0, exitCode);
        Assert.Contains($"Embedded the SBOMs into {fixture.Package}", log);
        using var archive = ZipFile.OpenRead(fixture.Package);
        Assert.NotNull(archive.GetEntry(CycloneDxEntry));
        Assert.NotNull(archive.GetEntry(SpdxEntry));
        Assert.Null(archive.GetEntry(NoticesEntry));
        using var stream = archive.GetEntry(CycloneDxEntry)!.Open();
        Assert.Equal("Fixture.Lib", SbomDocument.Load(stream).Subject!.Name);
        Assert.DoesNotContain(Directory.GetFiles(folder.Path, "*.json"), f => !f.EndsWith("project.assets.json", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that --embed with --output writes sidecar files that are byte copies of the embedded SBOMs.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedWithOutput_SidecarsEqualEmbeddedSboms()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sidecars");

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out _, EmbedArguments(fixture, "--embed", "--output", output));

        // Assert
        Assert.Equal(0, exitCode);
        using var archive = ZipFile.OpenRead(fixture.Package);
        Assert.Equal(ReadEntry(archive, CycloneDxEntry), File.ReadAllBytes(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        Assert.Equal(ReadEntry(archive, SpdxEntry), File.ReadAllBytes(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
    }

    /// <summary>
    ///     Test that --format limits the embedded SBOMs.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedWithFormat_EmbedsOnlyThatFormat()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        CommandRunner.Run(GenerateCommand.Run, folder, out _, EmbedArguments(fixture, "--embed", "--format", "cyclonedx"));

        // Assert
        using var archive = ZipFile.OpenRead(fixture.Package);
        Assert.NotNull(archive.GetEntry(CycloneDxEntry));
        Assert.Null(archive.GetEntry(SpdxEntry));
    }

    /// <summary>
    ///     Test that --embed-notices adds the notices entry, at the heading depth of --notices-depth.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedNotices_AddsNoticesEntry()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out _, EmbedArguments(fixture, "--embed", "--embed-notices"));

        // Assert: the notices are Markdown with a level-1 title
        Assert.Equal(0, exitCode);
        using var archive = ZipFile.OpenRead(fixture.Package);
        Assert.StartsWith("# ", Encoding.UTF8.GetString(ReadEntry(archive, NoticesEntry)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a decoration that takes the license text and the copyright from files of the package reaches the
    ///     notices that --embed-notices embeds and that <c>report --notices</c> writes from the embedded SBOM: both carry
    ///     the license text that was read from the RTF file, and the SBOM carries the copyright of the shipped file.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedNoticesWithTextFiles_NoticesAndReportCarryTheLicenseText()
    {
        // Arrange: a package with an RTF license and a copyright file, and a decoration that reads both
        using var folder = new TestFolder();
        var package = folder.Combine("Text.Tool.1.0.0.nupkg");
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            GenerationFixture.AddEntry(archive, "Text.Tool.nuspec", Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\"?><package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata>" +
                "<id>Text.Tool</id><version>1.0.0</version><authors>A</authors><description>d</description>" +
                "<license type=\"expression\">GPL-2.0-or-later</license></metadata></package>"));
            GenerationFixture.AddEntry(archive, "tools/native.exe", [0x4D, 0x5A, 0x90, 0x00, 0x01]);
            GenerationFixture.AddEntry(archive, "docs/COPYING.rtf", Encoding.ASCII.GetBytes(
                "{\\rtf1\\ansi{\\fonttbl{\\f0 Helvetica;}}\n{\\pard \\f0 EXAMPLE LICENSE TEXT\\par}\n{\\pard The author\\u8217's terms.\\par}\n}"));
            GenerationFixture.AddEntry(archive, "docs/COPYRIGHT.txt", Encoding.UTF8.GetBytes("Native\nCopyright (C) 2006-2024 John Example\n"));
        }

        var decoration = folder.Combine("text.decoration.yaml");
        File.WriteAllText(decoration, """
            schema: sbommark-decoration/1
            components:
              - id: native
                name: Native Core
                version: "3.9"
                license: GPL-2.0-or-later
                concluded-license: GPL-2.0-or-later
                license-text-file: docs/COPYING.rtf
                copyright-file: docs/COPYRIGHT.txt
                copyright-pattern: "^Copyright"
                files: [ "tools/native.exe" ]
            """);

        // Act: generate and embed the SBOMs and the notices, then report the notices from the package
        var generated = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--nupkg", package, "--decoration", decoration, "--timestamp", GenerationFixture.Timestamp, "--embed", "--embed-notices");
        var reported = CommandRunner.Run(ReportCommand.Run, folder, out var notices, "report", package, "--notices");

        // Assert: both ran, and the embedded notices hold the text of the file and no link
        Assert.True(generated == 0, log);
        Assert.Equal(0, reported);
        using var embedded = ZipFile.OpenRead(package);
        var embeddedNotices = Encoding.UTF8.GetString(ReadEntry(embedded, NoticesEntry));
        Assert.Contains("EXAMPLE LICENSE TEXT", embeddedNotices, StringComparison.Ordinal);
        Assert.Contains("The author\u2019s terms.", embeddedNotices, StringComparison.Ordinal);
        Assert.DoesNotContain("The text of this license is at", embeddedNotices, StringComparison.Ordinal);

        // Assert: the report of the embedded SBOM has the same text, and the SBOM holds the copyright of the file
        Assert.Contains("EXAMPLE LICENSE TEXT", notices, StringComparison.Ordinal);
        Assert.Contains("Copyright (C) 2006-2024 John Example", Encoding.UTF8.GetString(ReadEntry(embedded, CycloneDxEntry)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --embed-notices without --embed is rejected before any work is done.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedNoticesWithoutEmbed_ThrowsArgumentException()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act and assert
        var exception = Assert.Throws<ArgumentException>(() =>
            CommandRunner.Run(GenerateCommand.Run, folder, out _, EmbedArguments(fixture, "--embed-notices")));
        Assert.Equal("--embed-notices requires --embed", exception.Message);
    }

    /// <summary>
    ///     Test that a signed package is refused with SBM5007, exit code 1, the package unchanged and no sidecar.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedIntoSignedPackage_ReportsSbm5007AndWritesNothing()
    {
        // Arrange: a package with a signature entry
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        using (var archive = ZipFile.Open(fixture.Package, ZipArchiveMode.Update))
        {
            using var writer = new StreamWriter(archive.CreateEntry(".signature.p7s").Open());
            writer.Write("signature");
        }

        var before = File.ReadAllBytes(fixture.Package);
        var output = folder.Combine("sidecars");

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, EmbedArguments(fixture, "--embed", "--output", output));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM5007:", log);
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that --report-file and --notices-file write the documents, creating their folders, with LF line
    ///     endings and no byte order mark, at the depths that the options give.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ReportAndNoticesFiles_WritesDocuments()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine("docs/generated/dependencies.md");
        var notices = folder.Combine("docs/generated/notices.md");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            EmbedArguments(
                fixture, "--report-file", report, "--notices-file", notices, "--depth", "2", "--notices-depth", "3",
                "--report-dependencies", "all", "--report-group", "license", "--output", folder.Combine("out")));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains($"Wrote {report}", log);
        var reportBytes = File.ReadAllBytes(report);
        Assert.NotEqual(0xEF, reportBytes[0]);
        Assert.DoesNotContain((byte)'\r', reportBytes);
        var reportText = Encoding.UTF8.GetString(reportBytes);
        Assert.StartsWith("## ", reportText, StringComparison.Ordinal);
        Assert.Contains("Fixture.Transitive", reportText, StringComparison.Ordinal);
        Assert.Contains("| Name | Version | Supplier |", reportText, StringComparison.Ordinal);
        Assert.DoesNotContain("License |", reportText, StringComparison.Ordinal);
        Assert.StartsWith("### ", File.ReadAllText(notices), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the default report lists the direct dependencies only.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ReportFileDefaults_ListsDirectDependenciesOnly()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var report = folder.Combine("dependencies.md");

        // Act
        CommandRunner.Run(GenerateCommand.Run, folder, out _, EmbedArguments(fixture, "--report-file", report, "--output", folder.Combine("out")));

        // Assert: Fixture.Dep is direct, Fixture.Transitive is not
        var text = File.ReadAllText(report);
        Assert.Contains("Fixture.Dep", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Fixture.Transitive", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the report of generate has no Purl column by default and gets one with --report-purl.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ReportPurl_AddsPurlColumnOnlyWhenAsked()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var without = folder.Combine("without.md");
        var with = folder.Combine("with.md");

        // Act
        CommandRunner.Run(GenerateCommand.Run, folder, out _, EmbedArguments(fixture, "--report-file", without, "--output", folder.Combine("out")));
        CommandRunner.Run(GenerateCommand.Run, folder, out _, EmbedArguments(fixture, "--report-file", with, "--report-purl", "--output", folder.Combine("out2")));

        // Assert
        Assert.Contains("| Name | Version | License | Supplier |", File.ReadAllText(without), StringComparison.Ordinal);
        Assert.DoesNotContain("Purl", File.ReadAllText(without), StringComparison.Ordinal);
        Assert.Contains("| Name | Version | License | Supplier | Purl |", File.ReadAllText(with), StringComparison.Ordinal);
        Assert.Contains("`pkg:nuget/Fixture.Dep@1.2.3`", File.ReadAllText(with), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an expected identity that differs from the nuspec gives the warning SBM5003.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ExpectedIdentityDiffers_ReportsWarningSbm5003()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            EmbedArguments(fixture, "--expected-name", "Other.Name", "--expected-version", "9.9.9", "--output", folder.Combine("out")));

        // Assert: warnings do not fail the run
        Assert.Equal(0, exitCode);
        Assert.Contains("warning SBM5003:", log);
        Assert.Contains("'9.9.9' differs from the nuspec version '1.0.0'", log);
    }

    /// <summary>
    ///     Test that an invalid value of a report or notices option is rejected.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <param name="value">The invalid value.</param>
    /// <param name="expected">A fragment of the expected message.</param>
    [Theory]
    [InlineData("--notices-depth", "9", "--notices-depth requires an integer between 1 and 6, not '9'")]
    [InlineData("--report-group", "color", "--group must be none, license or supplier, not 'color'")]
    [InlineData("--report-dependencies", "some", "--dependencies must be direct or all, not 'some'")]
    public void GenerateCommand_Run_InvalidReportOption_ThrowsArgumentException(string option, string value, string expected)
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            EmbedArguments(fixture, "--report-file", folder.Combine("r.md"), "--notices-file", folder.Combine("n.md"), option, value, "--output", folder.Combine("out"))));

        // Assert
        Assert.Contains(expected, exception.Message);
    }

    /// <summary>
    ///     Test that an invalid report option is rejected before the package is changed.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedWithInvalidReportOption_LeavesPackageUnchanged()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var before = File.ReadAllBytes(fixture.Package);

        // Act
        Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            EmbedArguments(fixture, "--embed", "--report-file", folder.Combine("r.md"), "--report-group", "color")));

        // Assert
        Assert.Equal(before, File.ReadAllBytes(fixture.Package));
    }

    /// <summary>
    ///     Test that the embedded notices use the heading depth of --notices-depth.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedNoticesWithDepth_UsesNoticesDepth()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out _, EmbedArguments(fixture, "--embed", "--embed-notices", "--notices-depth", "3"));

        // Assert
        Assert.Equal(0, exitCode);
        using var archive = ZipFile.OpenRead(fixture.Package);
        Assert.StartsWith("### ", Encoding.UTF8.GetString(ReadEntry(archive, NoticesEntry)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds the arguments of a generate run without an output folder.
    /// </summary>
    /// <param name="fixture">The fixture files.</param>
    /// <param name="extra">More arguments.</param>
    /// <returns>The arguments.</returns>
    private static string[] EmbedArguments(GenerationFixture fixture, params string[] extra) =>
        ["generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder, "--timestamp", GenerationFixture.Timestamp, .. extra];

    /// <summary>
    ///     Reads an entry of an archive.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="name">The entry name.</param>
    /// <returns>The bytes.</returns>
    private static byte[] ReadEntry(ZipArchive archive, string name)
    {
        using var stream = archive.GetEntry(name)!.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
