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
        workspace.Dotnet(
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
            // or 1603 (a fatal error that the same contention can cause) is retried after a short wait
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
                if (exitCode is not (1618 or 1603))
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
