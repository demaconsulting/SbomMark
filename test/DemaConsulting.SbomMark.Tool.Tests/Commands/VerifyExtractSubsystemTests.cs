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

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Subsystem tests for the verify and extract commands and the folder input of the generate command, run through
///     <see cref="Program.Main"/>, which parses the arguments with the Cli subsystem and dispatches the command.
/// </summary>
[Collection("Sequential")]
public class VerifyExtractSubsystemTests
{
    /// <summary>
    ///     Test that verify names the changed file and exits with 1, and that the package verified before.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Verify_ModifiedPayload_ReportsFinding()
    {
        // Arrange: a package that verifies
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        Assert.Equal(0, InProcessTool.Run(out var passed, out _, "verify", fixture.Package));
        Assert.DoesNotContain("Copyright", passed);

        // Act: change a file of the package and verify again
        PackageTools.ReplaceEntry(fixture.Package, "lib/net10.0/Fixture.Lib.dll", [9, 9, 9]);
        var exitCode = InProcessTool.Run(out _, out var stderr, "verify", fixture.Package);

        // Assert: the findings are diagnostics, so they go to standard error
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM6002", stderr);
        Assert.Contains("lib/net10.0/Fixture.Lib.dll", stderr);
    }

    /// <summary>
    ///     Test that extract writes the sidecars of a signed package with the hash of the signed bytes.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Extract_SignedPackage_WritesSidecars()
    {
        // Arrange: sign after embedding
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        PackageTools.AddEntry(fixture.Package, ".signature.p7s", [1, 2, 3]);
        var output = folder.Combine("release");

        // Act
        var exitCode = InProcessTool.Run(out var stdout, out var stderr, "extract", fixture.Package, "--output", output);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, stderr);
        Assert.Contains("Wrote ", stdout);
        var hash = PackageTools.Sha512Of(fixture.Package);
        Assert.Contains(hash, File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        Assert.Contains(hash, File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
    }

    /// <summary>
    ///     Test that extract writes the SPDX file under the namespace base of the embedded document.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar()
    {
        // Arrange: a package whose SBOMs were generated under a namespace base
        const string namespaceBase = "https://example.com/subsystem/sbom";
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder, "--namespace-base", namespaceBase);
        var output = folder.Combine("release");

        // Act
        var exitCode = InProcessTool.Run(out _, out var stderr, "extract", fixture.Package, "--output", output);

        // Assert: a new namespace under the same base
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, stderr);
        var extracted = PackageTools.SpdxNamespaceOf(Path.Join(output, GenerationFixture.BaseName + ".spdx.json"));
        Assert.StartsWith(namespaceBase + "/", extracted, StringComparison.Ordinal);
        Assert.NotEqual(PackageTools.EmbeddedSpdxNamespaceOf(fixture.Package), extracted);
    }

    /// <summary>
    ///     Test that extract --namespace-base writes the SPDX file under that base, and that an invalid base exits with
    ///     1 and an SBM3011 error on standard error without writing a file.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Extract_NamespaceBaseOption_SetsBaseOrFails()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        var output = folder.Combine("release");
        var rejected = folder.Combine("rejected");

        // Act
        var exitCode = InProcessTool.Run(out _, out var stderr, "extract", fixture.Package, "--output", output, "--namespace-base", "https://example.com/subsystem");
        var failedCode = InProcessTool.Run(out _, out var failed, "extract", fixture.Package, "--output", rejected, "--namespace-base", "https://example.com/a#b");

        // Assert: the base of the option is used, and the invalid base is a coded error
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, stderr);
        Assert.StartsWith(
            "https://example.com/subsystem/",
            PackageTools.SpdxNamespaceOf(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")),
            StringComparison.Ordinal);
        Assert.Equal(1, failedCode);
        Assert.Contains("error SBM3011", failed);
        Assert.False(Directory.Exists(rejected));
    }

    /// <summary>
    ///     Test that generate --folder writes both SBOMs of a publish folder.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Generate_Folder_WritesBothFormats()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var output = folder.Combine("out");

        // Act
        var exitCode = InProcessTool.Run(out _, out var stderr, GenerateCommandFolderTests.FolderArguments(publish, "--output", output));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, stderr);
        Assert.Equal(SbomFormat.CycloneDx, SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.cdx.json")).Format);
        Assert.Equal(SbomFormat.Spdx, SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.spdx.json")).Format);
    }
}
