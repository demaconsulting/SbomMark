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

using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the ExtractCommand class.
/// </summary>
public class ExtractCommandTests
{
    /// <summary>
    ///     Test that both SBOMs are written under the names of the package and carry its SHA-512.
    /// </summary>
    [Fact]
    public void ExtractCommand_Run_EmbeddedPackage_WritesSidecarsWithPackageHash()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        var output = folder.Combine("release");

        // Act
        var exitCode = CommandRunner.Run(ExtractCommand.Run, folder, out var log, "extract", fixture.Package, "--output", output);

        // Assert
        Assert.Equal(0, exitCode);
        var hash = PackageTools.Sha512Of(fixture.Package);
        foreach (var extension in new[] { ".cdx.json", ".spdx.json" })
        {
            var path = Path.Join(output, GenerationFixture.BaseName + extension);
            Assert.Contains($"Wrote {path}", log);
            Assert.Contains(hash, File.ReadAllText(path));
        }
    }

    /// <summary>
    ///     Test that --format limits the files, and that the command works on a signed package.
    /// </summary>
    [Fact]
    public void ExtractCommand_Run_FormatOnSignedPackage_WritesOnlyThatFormat()
    {
        // Arrange: a package that was signed after the SBOMs were embedded
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        PackageTools.AddEntry(fixture.Package, ".signature.p7s", [1, 2, 3]);
        var output = folder.Combine("release");

        // Act
        var exitCode = CommandRunner.Run(ExtractCommand.Run, folder, out _, "extract", fixture.Package, "--output", output, "--format", "spdx");

        // Assert: the file carries the hash of the signed package
        Assert.Equal(0, exitCode);
        var file = Assert.Single(Directory.GetFiles(output));
        Assert.EndsWith(".spdx.json", file);
        Assert.Contains(PackageTools.Sha512Of(fixture.Package), File.ReadAllText(file));
    }

    /// <summary>
    ///     Test that the SPDX file gets a new namespace under the namespace base that the embedded document was
    ///     generated with.
    /// </summary>
    [Fact]
    public void ExtractCommand_Run_EmbeddedNamespaceBase_KeptInSpdxSidecar()
    {
        // Arrange: a package whose SBOMs were generated under a namespace base
        const string namespaceBase = "https://example.com/unit/sbom";
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder, "--namespace-base", namespaceBase);
        var output = folder.Combine("release");

        // Act
        var exitCode = CommandRunner.Run(ExtractCommand.Run, folder, out var log, "extract", fixture.Package, "--output", output, "--format", "spdx");

        // Assert: a new namespace under the same base
        Assert.True(exitCode == 0, log);
        var extracted = PackageTools.SpdxNamespaceOf(Path.Join(output, GenerationFixture.BaseName + ".spdx.json"));
        Assert.StartsWith(namespaceBase + "/", extracted, StringComparison.Ordinal);
        Assert.NotEqual(PackageTools.EmbeddedSpdxNamespaceOf(fixture.Package), extracted);
    }

    /// <summary>
    ///     Test that --namespace-base sets the namespace base of the SPDX file instead of the base of the embedded
    ///     document.
    /// </summary>
    [Fact]
    public void ExtractCommand_Run_NamespaceBaseOption_SetsSpdxBase()
    {
        // Arrange: a package whose SBOMs were generated under one base
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder, "--namespace-base", "https://example.com/embedded");
        var output = folder.Combine("release");

        // Act
        var exitCode = CommandRunner.Run(
            ExtractCommand.Run, folder, out var log, "extract", fixture.Package, "--output", output, "--namespace-base", "https://example.com/release");

        // Assert: the SPDX file is under the base of the option, and both files were written
        Assert.True(exitCode == 0, log);
        Assert.StartsWith(
            "https://example.com/release/",
            PackageTools.SpdxNamespaceOf(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")),
            StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
    }

    /// <summary>
    ///     Test that an invalid --namespace-base fails with SBM3011 and exit code 1, and writes nothing.
    /// </summary>
    [Fact]
    public void ExtractCommand_Run_InvalidNamespaceBase_ExitsOneWithSbm3011()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        var output = folder.Combine("release");

        // Act
        var exitCode = CommandRunner.Run(
            ExtractCommand.Run, folder, out var log, "extract", fixture.Package, "--output", output, "--namespace-base", "ftp://example.com/sbom");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("SBM3011", log);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that a package without an SBOM fails with SBM6001 and writes nothing, and that the options are checked.
    /// </summary>
    [Fact]
    public void ExtractCommand_Run_InvalidInput_ExitsOneOrThrows()
    {
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("release");

        Assert.Equal(1, CommandRunner.Run(ExtractCommand.Run, folder, out var log, "extract", fixture.Package, "--output", output));
        Assert.Contains("SBM6001", log);
        Assert.False(Directory.Exists(output));
        Assert.Contains("extract requires --output", Assert.Throws<ArgumentException>(() =>
            CommandRunner.Run(ExtractCommand.Run, folder, out _, "extract", fixture.Package)).Message);
        Assert.Contains("extract requires one input", Assert.Throws<ArgumentException>(() =>
            CommandRunner.Run(ExtractCommand.Run, folder, out _, "extract", "--output", output)).Message);
        Assert.Contains("--format must be", Assert.Throws<ArgumentException>(() =>
            CommandRunner.Run(ExtractCommand.Run, folder, out _, "extract", fixture.Package, "--output", output, "--format", "xml")).Message);
    }
}
