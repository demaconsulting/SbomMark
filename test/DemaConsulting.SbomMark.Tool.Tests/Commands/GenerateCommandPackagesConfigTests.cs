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
///     Unit tests for the <c>--packages-config</c> and <c>--packages-dir</c> options of the GenerateCommand class
///     (decisions D33 and D35): they are evidence that every input accepts, a package, a folder and an installer payload,
///     and a directory without a file is a mistake.
/// </summary>
public class GenerateCommandPackagesConfigTests
{
    /// <summary>
    ///     Test that a package gets the packages of a named <c>packages.config</c>, found in the folder beside it with
    ///     the layout of <c>nuget install -x</c>: the SBOMs list the package, its static linkage and the headers
    ///     package that its nuspec depends on, and SPDX writes <c>STATIC_LINK</c>.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_NupkgWithPackagesConfig_WritesSbomsOfListedPackages()
    {
        // Arrange
        using var folder = new TestFolder();
        var (config, _) = WriteProject(folder);
        var package = WritePackage(folder);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--nupkg", package, "--packages-config", config, "--supplier", "Contoso Ltd.", "--output", output,
            "--timestamp", GenerationFixture.Timestamp);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("error", log, StringComparison.Ordinal);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "contoso.firmware.1.0.0.cdx.json"));
        Assert.Contains(cyclonedx.Components, c => c.Name == "Contoso.Platform.arm" && c.Version == "1.1.0");
        Assert.Contains(cyclonedx.Components, c => c.Name == "Contoso.Platform.headers");
        var spdxText = File.ReadAllText(Path.Join(output, "contoso.firmware.1.0.0.spdx.json"));
        Assert.Contains("\"STATIC_LINK\"", spdxText, StringComparison.Ordinal);
        Assert.Contains("\"sbommark:linkage\"", File.ReadAllText(Path.Join(output, "contoso.firmware.1.0.0.cdx.json")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a folder and the payload of an installer get the packages of a named <c>packages.config</c>, with the
    ///     packages directory named, and that a log line says which folder was read.
    /// </summary>
    /// <param name="installerPayload">True to describe the folder as the payload of an installer.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenerateCommand_Run_FolderWithPackagesConfig_WritesSbomsOfListedPackages(bool installerPayload)
    {
        // Arrange
        using var folder = new TestFolder();
        var (config, packages) = WriteProject(folder);
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var output = folder.Combine("out");
        var arguments = new List<string>(GenerateCommandFolderTests.FolderArguments(publish, "--output", output, "--packages-config", config, "--packages-dir", packages));
        if (installerPayload)
        {
            arguments.Add("--msi-payload");
        }

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, [.. arguments]);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3040", log, StringComparison.Ordinal);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.cdx.json"));
        Assert.Contains(cyclonedx.Components, c => c.Name == "Contoso.Platform.arm");
        Assert.Contains(cyclonedx.Components, c => c.Name == "Some.Package");
    }

    /// <summary>
    ///     Test that <c>--packages-dir</c> without <c>--packages-config</c> is rejected.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_PackagesDirWithoutConfig_Rejected()
    {
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);

        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            GenerateCommandFolderTests.FolderArguments(publish, "--packages-dir", folder.Combine("packages"))));

        Assert.Contains("--packages-dir requires --packages-config", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Writes a project folder with a <c>packages.config</c> that lists one native package and a <c>packages</c> folder
    ///     beside it, as <c>nuget install -x</c> leaves it.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <returns>The path of the <c>packages.config</c> and of the <c>packages</c> folder.</returns>
    internal static (string Config, string Packages) WriteProject(TestFolder folder)
    {
        var project = folder.Combine("repo/firmware");
        Directory.CreateDirectory(project);
        Directory.CreateDirectory(folder.Combine("repo/.git"));
        var config = Path.Join(project, "packages.config");
        File.WriteAllText(config, "<packages><package id=\"Contoso.Platform.arm\" version=\"1.1.0\" targetFramework=\"native\" /></packages>");
        var packages = Path.Join(project, "packages");
        WritePackage(packages, "Contoso.Platform.arm", "1.1.0", "<dependencies><group targetFramework=\"native0.0\"><dependency id=\"Contoso.Platform.headers\" version=\"[1.1.0, )\" /></group></dependencies>", "lib/native/lib/Release/platform.a", "!<arch>\nplatform");
        WritePackage(packages, "Contoso.Platform.headers", "1.1.0", "<dependencies><group targetFramework=\"native0.0\" /></dependencies>", "include/platform.h", "#pragma once");
        return (config, packages);
    }

    /// <summary>
    ///     Installs one package the way <c>nuget install -x</c> does: a folder named after the id, with the nuspec and the
    ///     files.
    /// </summary>
    /// <param name="packages">The <c>packages</c> folder.</param>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="dependencies">The <c>dependencies</c> element.</param>
    /// <param name="file">The package-relative path of the one file.</param>
    /// <param name="content">The content of the file.</param>
    private static void WritePackage(string packages, string id, string version, string dependencies, string file, string content)
    {
        var directory = Path.Join(packages, id);
        var path = Path.Join(directory, file.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        File.WriteAllText(
            Path.Join(directory, id + ".nuspec"),
            $"<package><metadata><id>{id}</id><version>{version}</version><authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>{dependencies}</metadata></package>");
    }

    /// <summary>
    ///     Writes the package of the firmware application: a nuspec without dependencies and one content file.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <returns>The path of the package.</returns>
    internal static string WritePackage(TestFolder folder)
    {
        var path = folder.Combine("contoso.firmware.1.0.0.nupkg");
        using var file = File.Create(path);
        using var archive = new ZipArchive(file, ZipArchiveMode.Create);
        GenerationFixture.AddEntry(archive, "Contoso.Firmware.nuspec", Encoding.UTF8.GetBytes(
            "<package><metadata><id>Contoso.Firmware</id><version>1.0.0</version><authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license></metadata></package>"));
        GenerationFixture.AddEntry(archive, "contentFiles/any/any/app.srec", Encoding.UTF8.GetBytes("S9030000FC\n"));
        return path;
    }
}
