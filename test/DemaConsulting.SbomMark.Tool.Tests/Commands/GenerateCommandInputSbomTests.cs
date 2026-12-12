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
///     Unit tests for the options <c>--input-sbom</c>, <c>--decoration</c> (repeated) and <c>--variable-file</c> of the
///     GenerateCommand class (decisions D37 and D38).
/// </summary>
public class GenerateCommandInputSbomTests
{
    /// <summary>
    ///     A shared toolchain decoration whose version comes from a variable.
    /// </summary>
    private const string Toolchain = """
        schema: sbommark-decoration/1
        components:
          - id: arm-compiler
            name: Example ARM Compiler
            version: ${arm}
            supplier: { organization: Example Tools AB }
          - id: nuget
            name: NuGet
            version: ${nuget}
        relationships:
          - { from: subject, type: depends-on, to: arm-compiler, scope: build }
          - { from: subject, type: depends-on, to: nuget, scope: build }
        """;

    /// <summary>
    ///     The SPDX document of a vendor bundle that contains an RTOS.
    /// </summary>
    private const string VendorSbom = """
        {
          "spdxVersion": "SPDX-2.3", "dataLicense": "CC0-1.0", "SPDXID": "SPDXRef-DOCUMENT", "name": "vendor",
          "documentNamespace": "https://example.org/spdxdocs/vendor/1",
          "creationInfo": { "created": "2026-01-02T03:04:05Z", "creators": [ "Tool: Example.SbomTool-1.0" ] },
          "packages": [
            { "name": "VendorSdk", "SPDXID": "SPDXRef-Root", "versionInfo": "1.17.1", "downloadLocation": "NOASSERTION", "filesAnalyzed": false,
              "licenseDeclared": "BSD-3-Clause", "licenseConcluded": "NOASSERTION", "copyrightText": "NOASSERTION",
              "externalRefs": [ { "referenceCategory": "PACKAGE-MANAGER", "referenceType": "purl", "referenceLocator": "pkg:generic/vendor-sdk@1.17.1" } ] },
            { "name": "Vendored RTOS", "SPDXID": "SPDXRef-Rtos", "versionInfo": "11.2.0", "downloadLocation": "NOASSERTION", "filesAnalyzed": false,
              "licenseDeclared": "MIT", "licenseConcluded": "NOASSERTION", "copyrightText": "NOASSERTION",
              "externalRefs": [ { "referenceCategory": "PACKAGE-MANAGER", "referenceType": "purl", "referenceLocator": "pkg:github/contoso/vendored-rtos@11.2.0" } ] }
          ],
          "relationships": [
            { "spdxElementId": "SPDXRef-DOCUMENT", "relationshipType": "DESCRIBES", "relatedSpdxElement": "SPDXRef-Root" },
            { "spdxElementId": "SPDXRef-Root", "relationshipType": "CONTAINS", "relatedSpdxElement": "SPDXRef-Rtos" }
          ]
        }
        """;

    /// <summary>
    ///     Writes the files of a scenario into a folder.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The paths of the vendor SBOM, the toolchain decoration and the capture.</returns>
    internal static (string Sbom, string Toolchain, string Capture) WriteFiles(TestFolder folder)
    {
        var sbom = folder.Combine("vendor.spdx.json");
        var toolchain = folder.Combine("arm-toolchain.yaml");
        var capture = folder.Combine("versions.json");
        File.WriteAllText(sbom, VendorSbom);
        File.WriteAllText(toolchain, Toolchain);
        File.WriteAllText(capture, "{ \"JobId\": \"build\", \"Versions\": { \"arm\": \"9.60.2\", \"nuget\": \"7.3.1\" } }");
        return (sbom, toolchain, capture);
    }

    /// <summary>
    ///     Test that a folder gets the vendored code of <c>--input-sbom</c> with the default role, and that the options
    ///     work together: two decoration files, the versions of a capture, and a <c>--variable</c> that wins over it.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_InputSbomAndSharedToolchain_WritesMergedSboms()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var (sbom, toolchain, capture) = WriteFiles(folder);
        var product = folder.Combine("product.yaml");
        File.WriteAllText(product, "schema: sbommark-decoration/1\noverrides:\n  - { match: { name: Vendored RTOS }, supplier: { organization: Contoso Ltd. } }\n");
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            GenerateCommandFolderTests.FolderArguments(
                publish,
                "--output", output,
                "--input-sbom", sbom,
                "--decoration", toolchain,
                "--decoration", product,
                "--variable-file", capture,
                "--variable", "nuget=7.4.0"));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3042", log, StringComparison.Ordinal);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.cdx.json"));
        Assert.Contains(cyclonedx.Components, c => c.Name == "VendorSdk" && c.Version == "1.17.1");
        Assert.Contains(cyclonedx.Components, c => c.Name == "Vendored RTOS" && c.Supplier == "Contoso Ltd.");
        Assert.Contains(cyclonedx.Components, c => c.Name == "Example ARM Compiler" && c.Version == "9.60.2");
        Assert.Contains(cyclonedx.Components, c => c.Name == "NuGet" && c.Version == "7.4.0");
        var spdx = File.ReadAllText(Path.Join(output, "MyApp.1.2.3.spdx.json"));
        Assert.Contains("\"BUILD_TOOL_OF\"", spdx, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the role and the scope of <c>--input-sbom</c> reach the generator: a link role gives the SPDX link
    ///     type, and a role that is not allowed is the error SBM3041 with exit code 1 and no files written.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_InputSbomRoles_ReachTheGenerator()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var (sbom, _, _) = WriteFiles(folder);
        var output = folder.Combine("out");
        var failed = folder.Combine("failed");

        // Act
        var good = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            GenerateCommandFolderTests.FolderArguments(publish, "--output", output, "--input-sbom", sbom + ";role=static-link"));
        var bad = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            GenerateCommandFolderTests.FolderArguments(publish, "--output", failed, "--input-sbom", sbom + ";role=vendored"));

        // Assert
        Assert.Equal(0, good);
        Assert.Contains("\"STATIC_LINK\"", File.ReadAllText(Path.Join(output, "MyApp.1.2.3.spdx.json")), StringComparison.Ordinal);
        Assert.Equal(1, bad);
        Assert.Contains("SBM3041", log, StringComparison.Ordinal);
        Assert.False(Directory.Exists(failed));
    }

    /// <summary>
    ///     Test that the role of <c>--input-sbom</c> reaches the generator for a package: a link role gives the SPDX link
    ///     type, and a role that is not allowed is the error SBM3041 with exit code 1 and no files written.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_InputSbomRolesPackage_ReachTheGenerator()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var (sbom, _, _) = WriteFiles(folder);
        var output = folder.Combine("out");
        var failed = folder.Combine("failed");

        // Act
        var good = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            "generate", "--nupkg", fixture.Package, "--package-folder", fixture.PackagesFolder, "--output", output,
            "--timestamp", GenerationFixture.Timestamp, "--input-sbom", sbom + ";role=static-link");
        var bad = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--nupkg", fixture.Package, "--package-folder", fixture.PackagesFolder, "--output", failed,
            "--timestamp", GenerationFixture.Timestamp, "--input-sbom", sbom + ";role=vendored");

        // Assert
        Assert.Equal(0, good);
        Assert.Contains("\"STATIC_LINK\"", File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")), StringComparison.Ordinal);
        Assert.Equal(1, bad);
        Assert.Contains("SBM3041", log, StringComparison.Ordinal);
        Assert.False(Directory.Exists(failed));
    }

    /// <summary>
    ///     Test that the role of <c>--input-sbom</c> reaches the generator for an installer: a link role gives the SPDX
    ///     link type, and a role that is not allowed is the error SBM3041 with exit code 1 and no files written.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_InputSbomRolesMsi_ReachTheGenerator()
    {
        // Arrange: a file that is not an installer, so that the fallback folder describes it on any operating system
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var msi = folder.Combine("Setup.msi");
        File.WriteAllText(msi, "this is not a Windows Installer package");
        var (sbom, _, _) = WriteFiles(folder);
        var output = folder.Combine("out");
        var failed = folder.Combine("failed");
        string[] common = ["generate", "--msi", msi, "--fallback-folder", publish, "--subject-name", "MyApp", "--subject-version", "1.2.3", "--supplier", "Fixture Corp", "--timestamp", GenerationFixture.Timestamp];

        // Act
        var good = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            [.. common, "--output", output, "--input-sbom", sbom + ";role=static-link"]);
        var bad = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            [.. common, "--output", failed, "--input-sbom", sbom + ";role=vendored"]);

        // Assert
        Assert.Equal(0, good);
        Assert.Contains("\"STATIC_LINK\"", File.ReadAllText(Path.Join(output, "Setup.spdx.json")), StringComparison.Ordinal);
        Assert.Equal(1, bad);
        Assert.Contains("SBM3041", log, StringComparison.Ordinal);
        Assert.False(Directory.Exists(failed));
    }

    /// <summary>
    ///     Test the rejected forms of the options: an input SBOM without a path or with an unknown or repeated part, and
    ///     a variable file without a decoration.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <param name="value">The value.</param>
    /// <param name="fragment">A fragment of the message.</param>
    [Theory]
    [InlineData("--input-sbom", ";role=contained", "requires a file path")]
    [InlineData("--input-sbom", "x.json;shade=red", "must be role=<role> or scope=<scope>")]
    [InlineData("--input-sbom", "x.json;role=contained;role=subject", "each at most once")]
    [InlineData("--variable-file", "versions.json", "require --decoration")]
    public void GenerateCommand_Run_InputOptionMisuse_Rejected(string option, string value, string fragment)
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);

        // Act
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            GenerateCommandFolderTests.FolderArguments(publish, option, value)));

        // Assert
        Assert.Contains(fragment, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a variable file that is not valid and a component id that two decoration files declare are reported
    ///     with their codes, exit code 1 and no files.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_InvalidVariableFileAndDuplicateId_ReportCodes()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var (_, toolchain, capture) = WriteFiles(folder);
        var broken = folder.Combine("broken.json");
        File.WriteAllText(broken, "{ \"arm\": 9 }");
        var output = folder.Combine("out");

        // Act
        var variableExit = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var variableLog,
            GenerateCommandFolderTests.FolderArguments(publish, "--output", output, "--decoration", toolchain, "--variable-file", broken));
        var duplicateExit = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var duplicateLog,
            GenerateCommandFolderTests.FolderArguments(
                publish, "--output", output, "--decoration", toolchain, "--decoration", toolchain, "--variable-file", capture));

        // Assert
        Assert.Equal(1, variableExit);
        Assert.Contains("SBM4010", variableLog, StringComparison.Ordinal);
        Assert.Equal(1, duplicateExit);
        Assert.Contains("SBM4006", duplicateLog, StringComparison.Ordinal);
        Assert.False(Directory.Exists(output));
    }
}
