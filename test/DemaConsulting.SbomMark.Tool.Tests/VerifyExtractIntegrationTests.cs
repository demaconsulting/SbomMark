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

using DemaConsulting.SbomMark.Tool.Tests.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests;

/// <summary>
///     System-level integration tests of the verify and extract commands that run the SbomMark application via dotnet.
/// </summary>
[Collection("Sequential")]
public class VerifyExtractIntegrationTests
{
    /// <summary>
    ///     The path of the tool assembly.
    /// </summary>
    private readonly string _dllPath = Path.Join(AppContext.BaseDirectory, "DemaConsulting.SbomMark.Tool.dll");

    /// <summary>
    ///     Test that verify exits 0 for an untouched package and 1 for a tampered one.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Verify_Tampered_ExitsOne()
    {
        // Arrange: a package that embeds its SBOMs
        Assert.True(File.Exists(_dllPath), $"Could not find SbomMark DLL at {_dllPath}");
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);

        // Act and assert: the untouched package passes, and a package with an extra file fails with its code
        Assert.Equal(0, Runner.Run(out var passed, "dotnet", _dllPath, "verify", fixture.Package));
        Assert.Contains("matches its embedded SBOM", passed);
        PackageTools.AddEntry(fixture.Package, "content/extra.txt", [4]);
        Assert.Equal(1, Runner.Run(out var failed, "dotnet", _dllPath, "verify", fixture.Package));
        Assert.Contains("SBM6003", failed);
    }

    /// <summary>
    ///     Test that verify exits 0 and says that the package matches when the payload is as its embedded SBOM says.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Verify_Untouched_ExitsZero()
    {
        // Arrange: a package that embeds its SBOMs
        Assert.True(File.Exists(_dllPath), $"Could not find SbomMark DLL at {_dllPath}");
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "verify", fixture.Package);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("matches its embedded SBOM", output);
    }
    /// <summary>
    ///     Test that extract writes the SBOMs with the SHA-512 of the package.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Extract_WritesSidecarsWithArtifactHash()
    {
        // Arrange
        Assert.True(File.Exists(_dllPath), $"Could not find SbomMark DLL at {_dllPath}");
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        var output = folder.Combine("release");

        // Act
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, "extract", fixture.Package, "--output", output);

        // Assert
        Assert.Equal(0, exitCode);
        var hash = PackageTools.Sha512Of(fixture.Package);
        Assert.Contains(hash, File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        Assert.Contains(hash, File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
    }

    /// <summary>
    ///     Test that extract writes the SPDX file as a new document under the namespace base of the embedded document,
    ///     the base that the project chose for its SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar()
    {
        // Arrange: a package whose SBOMs were generated under the namespace base of the project
        const string namespaceBase = "https://github.com/demaconsulting/FileScope/sbom";
        Assert.True(File.Exists(_dllPath), $"Could not find SbomMark DLL at {_dllPath}");
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder, "--namespace-base", namespaceBase);
        var output = folder.Combine("release");

        // Act
        var exitCode = Runner.Run(out var log, "dotnet", _dllPath, "extract", fixture.Package, "--output", output);

        // Assert: both namespaces are under the base, and they differ
        Assert.True(exitCode == 0, log);
        var embedded = PackageTools.EmbeddedSpdxNamespaceOf(fixture.Package);
        var extracted = PackageTools.SpdxNamespaceOf(Path.Join(output, GenerationFixture.BaseName + ".spdx.json"));
        Assert.StartsWith(namespaceBase + "/", embedded, StringComparison.Ordinal);
        Assert.StartsWith(namespaceBase + "/", extracted, StringComparison.Ordinal);
        Assert.NotEqual(embedded, extracted);
    }

    /// <summary>
    ///     Test that extract --namespace-base writes the SPDX file under that base, and that an invalid base exits with 1
    ///     and SBM3011 without writing a file.
    /// </summary>
    [Fact]
    public void SbomMarkTool_Extract_NamespaceBaseOption_SetsBaseOrFailsWithSbm3011()
    {
        // Arrange: a package whose SBOMs were generated under the default base
        Assert.True(File.Exists(_dllPath), $"Could not find SbomMark DLL at {_dllPath}");
        using var folder = new TestFolder();
        var fixture = PackageTools.EmbeddedPackage(folder);
        var output = folder.Combine("release");
        var rejected = folder.Combine("rejected");

        // Act
        var exitCode = Runner.Run(
            out var log, "dotnet", _dllPath, "extract", fixture.Package, "--output", output, "--namespace-base", "https://example.com/releases/v1");
        var failedCode = Runner.Run(
            out var failed, "dotnet", _dllPath, "extract", fixture.Package, "--output", rejected, "--namespace-base", "example.com/sbom");

        // Assert: the base of the option is used, and the invalid base is a coded error
        Assert.True(exitCode == 0, log);
        Assert.StartsWith(
            "https://example.com/releases/v1/",
            PackageTools.SpdxNamespaceOf(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")),
            StringComparison.Ordinal);
        Assert.Equal(1, failedCode);
        Assert.Contains("SBM3011", failed);
        Assert.False(Directory.Exists(rejected));
    }
}
