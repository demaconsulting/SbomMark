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
///     Unit tests for the VerifyCommand class.
/// </summary>
public class VerifyCommandTests
{
    /// <summary>
    ///     Test that a package that is as its SBOMs describe it passes with exit code 0.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_UntouchedPackage_ExitsZero()
    {
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);

        var exitCode = CommandRunner.Run(VerifyCommand.Run, folder, out var log, "verify", fixture.Package);

        Assert.Equal(0, exitCode);
        Assert.Contains("matches its embedded SBOM", log);
    }

    /// <summary>
    ///     Test that a changed, an extra and a missing file are each printed with their code and exit code 1.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_ModifiedPayload_PrintsEachFindingAndExitsOne()
    {
        // Arrange: a changed file, an extra file and a removed file
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        PackageTools.ReplaceEntry(fixture.Package, "lib/net10.0/Fixture.Lib.dll", [1, 2, 3]);
        PackageTools.AddEntry(fixture.Package, "content/extra.txt", [4]);
        using (var archive = ZipFile.Open(fixture.Package, ZipArchiveMode.Update))
        {
            archive.GetEntry("README.md")!.Delete();
        }

        // Act
        var exitCode = CommandRunner.Run(VerifyCommand.Run, folder, out var log, "verify", fixture.Package);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM6002", log);
        Assert.Contains("lib/net10.0/Fixture.Lib.dll", log);
        Assert.Contains("error SBM6003", log);
        Assert.Contains("content/extra.txt", log);
        Assert.Contains("error SBM6004", log);
        Assert.Contains("README.md", log);
        Assert.DoesNotContain("matches", log);
    }

    /// <summary>
    ///     Test that --sbom checks the payload against that SBOM file and needs no embedded SBOM.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_SbomOption_ComparesWithFile()
    {
        // Arrange: a sidecar of a package that embeds nothing
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sidecars");
        Assert.Equal(0, CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(output, "--format", "cyclonedx")));
        var sidecar = Path.Join(output, GenerationFixture.BaseName + ".cdx.json");

        // Act and assert: the package matches its sidecar until a file is added
        Assert.Equal(0, CommandRunner.Run(VerifyCommand.Run, folder, out var log, "verify", fixture.Package, "--sbom", sidecar));
        Assert.Contains($"matches {GenerationFixture.BaseName}.cdx.json", log);
        PackageTools.AddEntry(fixture.Package, "content/extra.txt", [4]);
        Assert.Equal(1, CommandRunner.Run(VerifyCommand.Run, folder, out log, "verify", fixture.Package, "--sbom", sidecar));
        Assert.Contains("SBM6003", log);
    }

    /// <summary>
    ///     Test that a package without an SBOM, a missing package and a missing SBOM file fail with their codes, and that
    ///     the arguments are checked.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_InvalidInput_ExitsOneWithCode()
    {
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        Assert.Equal(1, CommandRunner.Run(VerifyCommand.Run, folder, out var log, "verify", fixture.Package));
        Assert.Contains("SBM6001", log);
        Assert.Equal(1, CommandRunner.Run(VerifyCommand.Run, folder, out log, "verify", folder.Combine("missing.nupkg")));
        Assert.Contains("SBM3007", log);
        Assert.Equal(1, CommandRunner.Run(VerifyCommand.Run, folder, out log, "verify", fixture.Package, "--sbom", folder.Combine("missing.json")));
        Assert.Contains("SBM1001", log);
        var noInput = Assert.Throws<ArgumentException>(() => CommandRunner.Run(VerifyCommand.Run, folder, out _, "verify"));
        Assert.Contains("verify requires one input", noInput.Message);
    }
}
