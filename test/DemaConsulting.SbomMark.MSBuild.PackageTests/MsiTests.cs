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

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of the WiX installer hook (Windows only): a sample WiX project is built with the packed extension,
///     and the SBOMs that it wrote next to the <c>.msi</c> are compared with an administrative install of that MSI.
/// </summary>
/// <remarks>
///     The tests only ever run <c>msiexec /a</c>, the administrative install, which extracts the files of the product
///     into a temporary folder without a user interface and changes nothing on the machine. They never install the
///     product.
/// </remarks>
public class MsiTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix, so that the SBOM bytes do not depend on the clock.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     The folder of the installed files in an administrative image of the sample installer.
    /// </summary>
    private const string InstalledFolder = "PFiles64/SampleInstaller/";

    /// <summary>
    ///     Proves that the SBOMs next to the MSI hold, for every file that the MSI installs, the hash of the bytes that an
    ///     administrative install extracts, in both formats, and that the dependencies of the payload (a package and a
    ///     runtime pack) are components.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildWixProject_SidecarHashesMatchAdminInstall()
    {
        // Arrange
        SkipUnlessWindows();
        using var workspace = PackageTestHarness.Prepare("Wix");

        // Act
        Build(workspace, FixedTimestamp).Succeeded();
        var msi = workspace.PathOf("bin/Release/SampleInstaller.msi");
        using var image = AdminImage.Extract(msi);

        // Assert: the SBOMs are next to the MSI
        var cyclonedxPath = workspace.PathOf("bin/Release/SampleInstaller.cdx.json");
        var spdxPath = workspace.PathOf("bin/Release/SampleInstaller.spdx.json");
        Assert.True(File.Exists(cyclonedxPath), "The CycloneDX sidecar is next to the MSI");
        Assert.True(File.Exists(spdxPath), "The SPDX sidecar is next to the MSI");

        // Assert: every installed file has the hash of the bytes in the administrative image, and nothing else is listed
        var installed = image.FileHashes();
        Assert.Equal(7, installed.Count);
        using var cyclonedx = JsonDocument.Parse(File.ReadAllBytes(cyclonedxPath));
        using var spdx = JsonDocument.Parse(File.ReadAllBytes(spdxPath));
        Assert.Equal(installed, SbomJson.FileHashes(cyclonedx));
        Assert.Equal(installed, SbomJson.SpdxFileHashes(spdx));

        // Assert: the evidence is the installed bytes, and the dependencies of the payload are components
        Assert.Contains("those of the installed bytes", File.ReadAllText(cyclonedxPath), StringComparison.Ordinal);
        Assert.Equal("SampleInstaller", SbomJson.Text(SbomJson.Subject(cyclonedx), "name"));
        Assert.Equal("1.2.3", SbomJson.Text(SbomJson.Subject(cyclonedx), "version"));
        Assert.NotNull(SbomJson.Find(cyclonedx, "Sample.Lib"));
        Assert.NotNull(SbomJson.Find(cyclonedx, "runtimepack.Microsoft.NETCore.App.Runtime.win-x64"));
    }

    /// <summary>
    ///     Proves that with <c>SbomMarkMsiInstallSboms</c> the installer carries SBOMs of its payload whose hashes are
    ///     those of the installed files, and that the sidecar then also lists the installed SBOM files.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildWixProject_InstallSboms_InstallerCarriesPayloadSboms()
    {
        // Arrange
        SkipUnlessWindows();
        using var workspace = PackageTestHarness.Prepare("Wix");

        // Act
        Build(workspace, FixedTimestamp, "-p:SbomMarkMsiInstallSboms=true").Succeeded();
        using var image = AdminImage.Extract(workspace.PathOf("bin/Release/SampleInstaller.msi"));

        // Assert: the installer installs both SBOMs of the payload into _manifest
        var installed = image.FileHashes();
        var cyclonedxName = InstalledFolder + "_manifest/SampleInstaller.1.2.3.cdx.json";
        var spdxName = InstalledFolder + "_manifest/SampleInstaller.1.2.3.spdx.json";
        Assert.Contains(cyclonedxName, installed.Keys);
        Assert.Contains(spdxName, installed.Keys);

        // Assert: the hashes in the installed SBOM are those of the installed payload files, which they describe
        // relative to the payload folder; the installed SBOM files themselves are not part of the payload
        var payloadFiles = installed
            .Where(file => !file.Key.StartsWith(InstalledFolder + "_manifest/", StringComparison.Ordinal))
            .ToDictionary(file => file.Key[InstalledFolder.Length..], file => file.Value);
        Assert.Equal(7, payloadFiles.Count);
        using var carried = JsonDocument.Parse(File.ReadAllBytes(Path.Join(image.Folder, "PFiles64", "SampleInstaller", "_manifest", "SampleInstaller.1.2.3.cdx.json")));
        Assert.Equal(payloadFiles, SbomJson.FileHashes(carried));
        Assert.Contains("bound into the installer", File.ReadAllText(Path.Join(image.Folder, "PFiles64", "SampleInstaller", "_manifest", "SampleInstaller.1.2.3.cdx.json")), StringComparison.Ordinal);

        // Assert: the sidecar describes the installed bytes, including the installed SBOM files
        using var sidecar = JsonDocument.Parse(File.ReadAllBytes(workspace.PathOf("bin/Release/SampleInstaller.cdx.json")));
        Assert.Equal(installed, SbomJson.FileHashes(sidecar));
    }

    /// <summary>
    ///     Proves that an installer whose cabinet is external, not embedded, gets the same result: the SBOM lists the
    ///     installed files of an independent administrative image, and no cabinet.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildWixProject_ExternalCabinet_SidecarListsOnlyInstalledFiles()
    {
        // Arrange
        SkipUnlessWindows();
        using var workspace = PackageTestHarness.Prepare("Wix");

        // Act
        Build(workspace, FixedTimestamp, "-p:ExternalCab=true").Succeeded();
        Assert.True(File.Exists(workspace.PathOf("bin/Release/cab1.cab")), "The cabinet is external");
        using var image = AdminImage.Extract(workspace.PathOf("bin/Release/SampleInstaller.msi"));

        // Assert
        using var cyclonedx = JsonDocument.Parse(File.ReadAllBytes(workspace.PathOf("bin/Release/SampleInstaller.cdx.json")));
        var listed = SbomJson.FileHashes(cyclonedx);
        Assert.Equal(7, listed.Count);
        Assert.DoesNotContain(listed.Keys, name => name.EndsWith(".cab", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(image.FileHashes(), listed);
    }

    /// <summary>
    ///     Proves that an installer project without a subject version fails with SBM5013, and that turning SbomMark off
    ///     writes no SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildWixProject_NoVersionOrDisabled_FailsOrWritesNothing()
    {
        // Arrange
        SkipUnlessWindows();
        using var workspace = PackageTestHarness.Prepare("Wix");

        // Act and assert: a missing version is an error with its code
        var failed = Build(workspace, "-p:SbomMarkMsiVersion=");
        Assert.NotEqual(0, failed.ExitCode);
        Assert.Contains("SBM5013", failed.Output, StringComparison.Ordinal);

        // Act and assert: a disabled SbomMark leaves the installer alone
        Build(workspace, "-p:SbomMarkEnabled=false").Succeeded();
        Assert.True(File.Exists(workspace.PathOf("bin/Release/SampleInstaller.msi")));
        Assert.False(File.Exists(workspace.PathOf("bin/Release/SampleInstaller.cdx.json")));
    }

    /// <summary>
    ///     Proves that <c>SbomMarkMsiAssetsFile</c> adds the restore graph of the project that the payload was published
    ///     from (decision D45): the package of the assets file is found by the <c>project-assets</c> detector too, with its
    ///     direct dependency, and changing the file regenerates the SBOMs.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildWixProject_AssetsFile_AddsRestoreGraph()
    {
        // Arrange: the assets file of the application whose publish folder the installer harvests, with one more package
        // than the deps file of the payload lists
        SkipUnlessWindows();
        using var workspace = PackageTestHarness.Prepare("Wix");
        var assets = workspace.PathOf("app/project.assets.json");
        Directory.CreateDirectory(Path.GetDirectoryName(assets)!);
        File.WriteAllText(
            assets,
            """
            {
              "version": 3,
              "targets": {
                "net10.0": {
                  "Sample.Lib/2.0.0": { "type": "package", "runtime": { "lib/net10.0/Sample.Lib.dll": {} } },
                  "Contoso.Extra/1.0.0": { "type": "package" }
                }
              },
              "libraries": {
                "Sample.Lib/2.0.0": { "type": "package", "sha512": "AAAA", "path": "sample.lib/2.0.0", "files": [ "lib/net10.0/Sample.Lib.dll" ] },
                "Contoso.Extra/1.0.0": { "type": "package", "sha512": "BBBB", "path": "contoso.extra/1.0.0", "files": [ "readme.txt" ] }
              },
              "projectFileDependencyGroups": { "net10.0": [ "Sample.Lib >= 2.0.0", "Contoso.Extra >= 1.0.0" ] },
              "packageFolders": {},
              "project": {
                "version": "1.0.0",
                "restore": { "projectName": "SampleApp" },
                "frameworks": { "net10.0": { "dependencies": { "Sample.Lib": { "target": "Package", "version": "[2.0.0, )" }, "Contoso.Extra": { "target": "Package", "version": "[1.0.0, )" } } } }
              }
            }
            """);

        // Act: without the property the extra package is unknown; with it, it is a component of the sidecar
        Build(workspace, FixedTimestamp).Succeeded();
        var cyclonedxPath = workspace.PathOf("bin/Release/SampleInstaller.cdx.json");
        using (var without = JsonDocument.Parse(File.ReadAllBytes(cyclonedxPath)))
        {
            Assert.Null(SbomJson.Find(without, "Contoso.Extra"));
        }

        var result = Build(workspace, FixedTimestamp, "-p:SbomMarkMsiAssetsFile=app/project.assets.json", "-v:n").Succeeded();

        // Assert
        Assert.DoesNotContain("Skipping target \"SbomMarkGenerateMsi\"", result.Output, StringComparison.Ordinal);
        using var with = JsonDocument.Parse(File.ReadAllBytes(cyclonedxPath));
        Assert.NotNull(SbomJson.Find(with, "Contoso.Extra"));
        var lib = SbomJson.Find(with, "Sample.Lib");
        Assert.NotNull(lib);
        Assert.Contains("project-assets", Property(lib.Value, "sbommark:detector") ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the subject name and version of an installer select its SBOMs: changing either regenerates the
    ///     sidecars of an unchanged installer, and an unchanged build is skipped.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildWixProject_SubjectChanged_Regenerates()
    {
        // Arrange
        SkipUnlessWindows();
        using var workspace = PackageTestHarness.Prepare("Wix");
        Build(workspace, FixedTimestamp).Succeeded();
        var sidecar = workspace.PathOf("bin/Release/SampleInstaller.cdx.json");
        var unchanged = Build(workspace, FixedTimestamp, "-v:n").Succeeded();
        Assert.Contains("Skipping target \"SbomMarkGenerateMsi\"", unchanged.Output, StringComparison.Ordinal);

        // Act and assert: another version regenerates the sidecar with that version
        var version = Build(workspace, FixedTimestamp, "-p:SbomMarkMsiVersion=4.5.6", "-v:n").Succeeded();
        Assert.DoesNotContain("Skipping target \"SbomMarkGenerateMsi\"", version.Output, StringComparison.Ordinal);
        using (var document = JsonDocument.Parse(File.ReadAllBytes(sidecar)))
        {
            Assert.Equal("4.5.6", SbomJson.Text(SbomJson.Subject(document), "version"));
        }

        // Act and assert: another name regenerates it with that name
        var name = Build(workspace, FixedTimestamp, "-p:SbomMarkMsiVersion=4.5.6", "-p:SbomMarkMsiName=OtherName", "-v:n").Succeeded();
        Assert.DoesNotContain("Skipping target \"SbomMarkGenerateMsi\"", name.Output, StringComparison.Ordinal);
        using (var document = JsonDocument.Parse(File.ReadAllBytes(sidecar)))
        {
            Assert.Equal("OtherName", SbomJson.Text(SbomJson.Subject(document), "name"));
        }
    }

    /// <summary>
    ///     Proves that the files of the payload folder that the SBOMs describe select the SBOMs: deleting one regenerates
    ///     the sidecars of an installer that is otherwise unchanged (the payload folder here is a copy that the installer
    ///     does not harvest, so that the installer itself stays the same).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildWixProject_PayloadFileDeleted_Regenerates()
    {
        // Arrange
        SkipUnlessWindows();
        using var workspace = PackageTestHarness.Prepare("Wix");
        var copy = workspace.PathOf("described");
        foreach (var file in Directory.GetFiles(workspace.PathOf("Payload"), "*", SearchOption.AllDirectories))
        {
            var target = Path.Join(copy, Path.GetRelativePath(workspace.PathOf("Payload"), file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var payload = "-p:SbomMarkMsiPayloadDirectory=" + copy;
        Build(workspace, FixedTimestamp, payload).Succeeded();
        var unchanged = Build(workspace, FixedTimestamp, payload, "-v:n").Succeeded();
        Assert.Contains("Skipping target \"SbomMarkGenerateMsi\"", unchanged.Output, StringComparison.Ordinal);

        // Act: a file of the described payload disappears
        File.Delete(Path.Join(copy, "readme.txt"));
        var deleted = Build(workspace, FixedTimestamp, payload, "-v:n").Succeeded();

        // Assert
        Assert.DoesNotContain("Skipping target \"SbomMarkGenerateMsi\"", deleted.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Reads a property of a CycloneDX component.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value, or null when the component has no such property.</returns>
    private static string? Property(JsonElement component, string name) =>
        component.TryGetProperty("properties", out var properties)
            ? properties.EnumerateArray().Where(p => SbomJson.Text(p, "name") == name).Select(p => SbomJson.Text(p, "value")).FirstOrDefault()
            : null;

    /// <summary>
    ///     Skips the calling test unless the operating system is Windows, the only one that can make an administrative
    ///     image.
    /// </summary>
    private static void SkipUnlessWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("An administrative install needs Windows.");
        }
    }

    /// <summary>
    ///     Builds the sample WiX project in Release configuration.
    /// </summary>
    /// <param name="workspace">The workspace that holds the fixture.</param>
    /// <param name="arguments">More arguments, for example <c>-p:Name=Value</c>.</param>
    /// <returns>The result of <c>dotnet build</c>.</returns>
    private static DotnetResult Build(FixtureWorkspace workspace, params string[] arguments) =>
        FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            ["build", "Sample.wixproj", "--configuration", "Release", .. arguments]);

    /// <summary>
    ///     The administrative image of an MSI, in a temporary folder that is deleted on disposal.
    /// </summary>
    private sealed class AdminImage : IDisposable
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="AdminImage"/> class.
        /// </summary>
        /// <param name="folder">The folder of the image.</param>
        /// <param name="msiName">The file name of the MSI, whose copy in the image is not an installed file.</param>
        private AdminImage(string folder, string msiName)
        {
            Folder = folder;
            MsiName = msiName;
        }

        /// <summary>
        ///     Gets the folder of the image.
        /// </summary>
        public string Folder { get; }

        /// <summary>
        ///     Gets the file name of the MSI.
        /// </summary>
        private string MsiName { get; }

        /// <summary>
        ///     Makes the administrative image of an MSI with <c>msiexec /a</c>: no user interface, and only the files are
        ///     extracted; the product is not installed.
        /// </summary>
        /// <param name="msi">The path of the MSI.</param>
        /// <returns>The image.</returns>
        public static AdminImage Extract(string msi)
        {
            msi = Path.GetFullPath(msi);
            Assert.True(File.Exists(msi), $"The MSI {msi} was built");
            var folder = Path.Join(Path.GetTempPath(), $"sbommark-admin-{Guid.NewGuid():N}");
            Directory.CreateDirectory(folder);

            // Windows Installer runs one installation at a time: exit code 1618 (another installation is in progress)
            // is retried after a short wait; any other exit code, such as the generic failure 1603, is final
            var exitCode = -1;
            for (var attempt = 1; attempt <= 6; attempt++)
            {
                var startInfo = new ProcessStartInfo(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.System), "msiexec.exe"))
                {
                    Arguments = $"/a \"{msi}\" /qn /norestart TARGETDIR=\"{folder}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var process = Process.Start(startInfo)!;
                Assert.True(process.WaitForExit(TimeSpan.FromMinutes(5)), "The administrative install finished");
                exitCode = process.ExitCode;
                if (exitCode != 1618)
                {
                    break;
                }

                Thread.Sleep(TimeSpan.FromSeconds(5 * attempt));
            }

            Assert.Equal(0, exitCode);
            return new AdminImage(folder, Path.GetFileName(msi));
        }

        /// <summary>
        ///     Hashes the installed files of the image, which are all files but the copy of the MSI.
        /// </summary>
        /// <returns>The lower-case hexadecimal SHA-256 hash of each file, by path relative to the image with <c>/</c>.</returns>
        public Dictionary<string, string> FileHashes()
        {
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in Directory.GetFiles(Folder, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(Folder, file).Replace('\\', '/');
                if (relative != MsiName)
                {
                    hashes[relative] = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));
                }
            }

            return hashes;
        }

        /// <summary>
        ///     Deletes the folder of the image.
        /// </summary>
        public void Dispose()
        {
            try
            {
                Directory.Delete(Folder, recursive: true);
            }
            catch (IOException)
            {
                // A temporary folder that a stray process still holds is left for the operating system to clean up
            }
        }
    }
}
