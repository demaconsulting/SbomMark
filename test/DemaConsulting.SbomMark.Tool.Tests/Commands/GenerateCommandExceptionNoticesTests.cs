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
///     Tests that the notices of every command path carry the text of the license exception of a <c>WITH</c>
///     expression (GitHub issue #98): <c>generate --notices-file</c>, <c>generate --embed-notices</c> and
///     <c>report --notices</c> of both SBOM formats.
/// </summary>
public class GenerateCommandExceptionNoticesTests
{
    /// <summary>
    ///     The decoration of the issue: a native library under Apache-2.0 with the LLVM exception, whose files are the
    ///     given paths.
    /// </summary>
    private const string Decoration = """
        schema: sbommark-decoration/1
        components:
          - id: native
            name: Native
            version: "1.0.0"
            kind: library
            supplier: { organization: Upstream Project, url: "https://upstream.example/" }
            license: Apache-2.0 WITH LLVM-exception
            concluded-license: Apache-2.0 WITH LLVM-exception
            purl: pkg:generic/native@1.0.0
            dependencies-complete: false
            files: [ "FILE" ]
        relationships:
          - { from: subject, type: contains, to: native }
        """;

    /// <summary>
    ///     The first line of the text of the LLVM exception.
    /// </summary>
    private const string LlvmText = "---- LLVM Exceptions to the Apache 2.0 License ----";

    /// <summary>
    ///     Test that <c>generate --notices-file</c> writes the exception under its own heading with its own users, and
    ///     that <c>report --notices</c> of the written CycloneDX file and of the written SPDX file print the same notices.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_NoticesFileAndReportNotices_ExceptionTextInEveryPath()
    {
        // Arrange: the folder and the decoration of the issue
        using var folder = new TestFolder();
        var payload = folder.Combine("payload");
        Directory.CreateDirectory(payload);
        File.WriteAllBytes(Path.Join(payload, "native.dll"), [(byte)'M', (byte)'Z', 1]);
        var decoration = folder.Combine("repro.yaml");
        File.WriteAllText(decoration, Decoration.Replace("FILE", "native.dll", StringComparison.Ordinal));
        var output = folder.Combine("out");
        var file = folder.Combine("NOTICES.md");

        // Act: generate with the notices file, then report the notices of each written SBOM
        var generated = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--folder", payload, "--subject-name", "Repro", "--subject-version", "1.0.0", "--supplier", "Example",
            "--subject-license", "MIT", "--decoration", decoration, "--notices-file", file, "--conformance", "none",
            "--timestamp", GenerationFixture.Timestamp, "--output", output);
        var cdx = CommandRunner.Run(ReportCommand.Run, folder, out var cdxNotices, "report", Path.Join(output, "Repro.1.0.0.cdx.json"), "--notices");
        var spdx = CommandRunner.Run(ReportCommand.Run, folder, out var spdxNotices, "report", Path.Join(output, "Repro.1.0.0.spdx.json"), "--notices");

        // Assert: the notices file has the exception, and the two reports agree with it
        Assert.True(generated == 0, log);
        var notices = File.ReadAllText(file);
        AssertExceptionText(notices);
        Assert.Equal(0, cdx);
        Assert.Equal(0, spdx);
        AssertExceptionText(cdxNotices);
        AssertExceptionText(spdxNotices);
    }

    /// <summary>
    ///     Test that <c>generate --embed-notices</c> puts the exception text into the notices entry of the package, and
    ///     that <c>report --notices</c> of the package prints it from the embedded SBOM.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_EmbedNotices_ExceptionTextInEmbeddedNoticesAndReport()
    {
        // Arrange: a package with a native file, and the decoration of the issue for it
        using var folder = new TestFolder();
        var package = folder.Combine("Native.Tool.1.0.0.nupkg");
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            GenerationFixture.AddEntry(archive, "Native.Tool.nuspec", Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\"?><package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata>" +
                "<id>Native.Tool</id><version>1.0.0</version><authors>A</authors><description>d</description>" +
                "<license type=\"expression\">MIT</license></metadata></package>"));
            GenerationFixture.AddEntry(archive, "tools/native.dll", [0x4D, 0x5A, 0x90, 0x00, 0x01]);
        }

        var decoration = folder.Combine("native.decoration.yaml");
        File.WriteAllText(decoration, Decoration.Replace("FILE", "tools/native.dll", StringComparison.Ordinal));

        // Act: generate and embed the SBOMs and the notices, then report the notices from the package
        var generated = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--nupkg", package, "--decoration", decoration, "--timestamp", GenerationFixture.Timestamp, "--embed", "--embed-notices");
        var reported = CommandRunner.Run(ReportCommand.Run, folder, out var notices, "report", package, "--notices");

        // Assert: the embedded notices entry and the report of the embedded SBOM both carry the exception text
        Assert.True(generated == 0, log);
        Assert.Equal(0, reported);
        using var embedded = ZipFile.OpenRead(package);
        using var stream = embedded.GetEntry("_manifest/notices/THIRD-PARTY-NOTICES.md")!.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var entry = reader.ReadToEnd();
        AssertExceptionText(entry);
        AssertExceptionText(notices);
    }

    /// <summary>
    ///     Asserts that notices have the license and the exception of the decoration, each with its text and its own
    ///     users.
    /// </summary>
    /// <param name="notices">The notices.</param>
    private static void AssertExceptionText(string notices)
    {
        var text = notices.Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.Contains("- **Native**: Apache-2.0 WITH LLVM-exception", text, StringComparison.Ordinal);
        Assert.Contains("\n### Apache-2.0\n", text, StringComparison.Ordinal);
        var exception = text.IndexOf("\n### LLVM-exception\n", StringComparison.Ordinal);
        Assert.True(exception >= 0, "The notices have no subsection of the exception.");
        Assert.Contains(LlvmText, text[exception..], StringComparison.Ordinal);
        Assert.Contains("Used by: Native.", text[exception..], StringComparison.Ordinal);
    }
}
