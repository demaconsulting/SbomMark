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

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the administrative image of an installer in the GenerateCommand class (Windows only): a tiny
///     uncompressed installer is written with the Windows Installer API, so the test needs neither WiX nor a user
///     interface, and the command runs <c>msiexec /a</c>, the administrative install, which extracts the files without
///     installing anything and needs no elevation.
/// </summary>
public class GenerateCommandMsiImageTests
{
    /// <summary>
    ///     The content of the single file that the test installer carries.
    /// </summary>
    internal static readonly byte[] PayloadBytes = System.Text.Encoding.ASCII.GetBytes("payload of the installer");

    /// <summary>
    ///     Test that an installer is described by its administrative image: the file hash in the SBOM is that of the
    ///     bytes that the installer installs, and the SBOM carries no fallback label.
    /// </summary>
    [Fact]
    public async Task GenerateCommand_Run_MsiAdministrativeImage_HashesInstalledBytes()
    {
        // Arrange: the installer can be made, and run, only on Windows
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("An administrative install needs Windows.");
        }

        using var folder = new TestFolder();
        var msi = WriteInstaller(folder);
        var output = folder.Combine("out");

        // Act: generate the SBOMs of the installer; the Windows Installer service runs one installation at a time for
        // the whole machine, so an attempt that collides with another installation is repeated
        var exitCode = 0;
        string log = string.Empty;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                exitCode = CommandRunner.Run(
                    GenerateCommand.Run,
                    folder,
                    out log,
                    "generate", "--msi", msi, "--subject-name", "MyApp", "--subject-version", "1.2.3", "--supplier", "Fixture Corp",
                    "--timestamp", GenerationFixture.Timestamp, "--output", output);
                break;
            }
            catch (IOException) when (attempt < 5)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
        }

        // Assert: both formats are named after the installer, the hash is that of the installed bytes, and the evidence
        // is not labeled as a fallback or as a payload folder
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM3022", log);
        var expected = Convert.ToHexString(SHA256.HashData(PayloadBytes));
        foreach (var name in new[] { "Setup.cdx.json", "Setup.spdx.json" })
        {
            var text = await File.ReadAllTextAsync(Path.Join(output, name), TestContext.Current.CancellationToken);
            Assert.Contains(expected, text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("payload.txt", text, StringComparison.Ordinal);
            Assert.DoesNotContain("fallback evidence", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that an installer that is described from its administrative image takes the restore graph of the project that
    ///     it packages (decision D45): the installer holds no deps file, so the direct package of the assets file is the
    ///     runtime dependency, with the license of its package folder.
    /// </summary>
    [Fact]
    public async Task GenerateCommand_Run_MsiAdministrativeImageWithAssets_ListsRestoreGraph()
    {
        // Arrange: the installer can be made, and run, only on Windows
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("An administrative install needs Windows.");
        }

        using var folder = new TestFolder();
        var msi = WriteInstaller(folder);
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act: an attempt that collides with another installation of the machine is repeated, as above
        var exitCode = 0;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                exitCode = CommandRunner.Run(
                    GenerateCommand.Run,
                    folder,
                    out _,
                    "generate", "--msi", msi, "--subject-name", "MyApp", "--subject-version", "1.2.3", "--supplier", "Fixture Corp",
                    "--timestamp", GenerationFixture.Timestamp, "--output", output,
                    "--assets", fixture.Assets, "--package-folder", fixture.PackagesFolder);
                break;
            }
            catch (IOException) when (attempt < 5)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
        }

        // Assert
        Assert.Equal(0, exitCode);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "Setup.cdx.json"));
        var dep = Assert.Single(cyclonedx.Components, c => c.Name == "Fixture.Dep");
        Assert.Equal("MIT", dep.License);
        Assert.Contains(cyclonedx.Components, c => c.Name == "Fixture.Transitive");
    }

    /// <summary>
    ///     Writes an uncompressed installer with one file into the test folder: the installer and the folder with its
    ///     source file.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <returns>The path of the <c>.msi</c> file.</returns>
    internal static string WriteInstaller(TestFolder folder)
    {
        var source = folder.Combine("src");
        Directory.CreateDirectory(Path.Join(source, "Sample"));
        File.WriteAllBytes(Path.Join(source, "Sample", "payload.txt"), PayloadBytes);
        var msi = Path.Join(source, "Setup.msi");

        var statements = new[]
        {
            "CREATE TABLE `Property` (`Property` CHAR(72) NOT NULL, `Value` CHAR(255) NOT NULL LOCALIZABLE PRIMARY KEY `Property`)",
            "CREATE TABLE `Directory` (`Directory` CHAR(72) NOT NULL, `Directory_Parent` CHAR(72), `DefaultDir` CHAR(255) NOT NULL LOCALIZABLE PRIMARY KEY `Directory`)",
            "CREATE TABLE `Component` (`Component` CHAR(72) NOT NULL, `ComponentId` CHAR(38), `Directory_` CHAR(72) NOT NULL, `Attributes` SHORT NOT NULL, `Condition` CHAR(255), `KeyPath` CHAR(72) PRIMARY KEY `Component`)",
            "CREATE TABLE `Feature` (`Feature` CHAR(38) NOT NULL, `Feature_Parent` CHAR(38), `Title` CHAR(64) LOCALIZABLE, `Description` CHAR(255) LOCALIZABLE, `Display` SHORT, `Level` SHORT NOT NULL, `Directory_` CHAR(72), `Attributes` SHORT NOT NULL PRIMARY KEY `Feature`)",
            "CREATE TABLE `FeatureComponents` (`Feature_` CHAR(38) NOT NULL, `Component_` CHAR(72) NOT NULL PRIMARY KEY `Feature_`, `Component_`)",
            "CREATE TABLE `File` (`File` CHAR(72) NOT NULL, `Component_` CHAR(72) NOT NULL, `FileName` CHAR(255) NOT NULL LOCALIZABLE, `FileSize` LONG NOT NULL, `Version` CHAR(72), `Language` CHAR(20), `Attributes` SHORT, `Sequence` SHORT NOT NULL PRIMARY KEY `File`)",
            "CREATE TABLE `Media` (`DiskId` SHORT NOT NULL, `LastSequence` SHORT NOT NULL, `DiskPrompt` CHAR(64) LOCALIZABLE, `Cabinet` CHAR(255), `VolumeLabel` CHAR(32), `Source` CHAR(32) PRIMARY KEY `DiskId`)",
            "CREATE TABLE `AdminExecuteSequence` (`Action` CHAR(72) NOT NULL, `Condition` CHAR(255), `Sequence` SHORT PRIMARY KEY `Action`)",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('ProductCode', '{3F2A6B1C-8D4E-4B7A-9C55-1A2B3C4D5E6F}')",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('ProductName', 'Test Installer')",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('ProductVersion', '1.2.3')",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('ProductLanguage', '1033')",
            "INSERT INTO `Property` (`Property`, `Value`) VALUES ('Manufacturer', 'Fixture Corp')",
            "INSERT INTO `Directory` (`Directory`, `Directory_Parent`, `DefaultDir`) VALUES ('TARGETDIR', NULL, 'SourceDir')",
            "INSERT INTO `Directory` (`Directory`, `Directory_Parent`, `DefaultDir`) VALUES ('AppFolder', 'TARGETDIR', 'Sample')",
            "INSERT INTO `Component` (`Component`, `ComponentId`, `Directory_`, `Attributes`, `KeyPath`) VALUES ('C1', '{7B0C5E2D-1F3A-4C8B-8E6D-9A0B1C2D3E4F}', 'AppFolder', 0, 'F1')",
            "INSERT INTO `Feature` (`Feature`, `Title`, `Level`, `Attributes`) VALUES ('Main', 'Main', 1, 0)",
            "INSERT INTO `FeatureComponents` (`Feature_`, `Component_`) VALUES ('Main', 'C1')",
            $"INSERT INTO `File` (`File`, `Component_`, `FileName`, `FileSize`, `Attributes`, `Sequence`) VALUES ('F1', 'C1', 'payload.txt', {PayloadBytes.Length}, 0, 1)",
            "INSERT INTO `Media` (`DiskId`, `LastSequence`) VALUES (1, 1)",
            "INSERT INTO `AdminExecuteSequence` (`Action`, `Sequence`) VALUES ('CostInitialize', 800)",
            "INSERT INTO `AdminExecuteSequence` (`Action`, `Sequence`) VALUES ('FileCost', 900)",
            "INSERT INTO `AdminExecuteSequence` (`Action`, `Sequence`) VALUES ('CostFinalize', 1000)",
            "INSERT INTO `AdminExecuteSequence` (`Action`, `Sequence`) VALUES ('InstallValidate', 1400)",
            "INSERT INTO `AdminExecuteSequence` (`Action`, `Sequence`) VALUES ('InstallInitialize', 1500)",
            "INSERT INTO `AdminExecuteSequence` (`Action`, `Sequence`) VALUES ('InstallAdminPackage', 3900)",
            "INSERT INTO `AdminExecuteSequence` (`Action`, `Sequence`) VALUES ('InstallFiles', 4000)",
            "INSERT INTO `AdminExecuteSequence` (`Action`, `Sequence`) VALUES ('InstallFinalize', 6600)"
        };

        Check(NativeMethods.MsiOpenDatabaseW(msi, new IntPtr(4), out var database));
        try
        {
            foreach (var statement in statements)
            {
                Check(NativeMethods.MsiDatabaseOpenViewW(database, statement, out var view));
                try
                {
                    Check(NativeMethods.MsiViewExecute(view, IntPtr.Zero));
                }
                finally
                {
                    NativeMethods.MsiCloseHandle(view);
                }
            }

            WriteSummary(database);
            Check(NativeMethods.MsiDatabaseCommit(database));
        }
        finally
        {
            NativeMethods.MsiCloseHandle(database);
        }

        return msi;
    }

    /// <summary>
    ///     Writes the summary information stream that an installer needs: the package code, the schema version and the
    ///     flag for uncompressed source files with long names.
    /// </summary>
    /// <param name="database">The handle of the database.</param>
    private static void WriteSummary(IntPtr database)
    {
        Check(NativeMethods.MsiGetSummaryInformationW(database, null, 20, out var summary));
        try
        {
            Check(NativeMethods.MsiSummaryInfoSetPropertyW(summary, 1, 2, 1252, IntPtr.Zero, null));
            Check(NativeMethods.MsiSummaryInfoSetPropertyW(summary, 2, 30, 0, IntPtr.Zero, "Test Installer"));
            Check(NativeMethods.MsiSummaryInfoSetPropertyW(summary, 7, 30, 0, IntPtr.Zero, "Intel;1033"));
            Check(NativeMethods.MsiSummaryInfoSetPropertyW(summary, 9, 30, 0, IntPtr.Zero, "{5C1D2E3F-4A5B-4C6D-8E7F-0A1B2C3D4E5F}"));
            Check(NativeMethods.MsiSummaryInfoSetPropertyW(summary, 14, 3, 200, IntPtr.Zero, null));
            Check(NativeMethods.MsiSummaryInfoSetPropertyW(summary, 15, 3, 0, IntPtr.Zero, null));
            Check(NativeMethods.MsiSummaryInfoPersist(summary));
        }
        finally
        {
            NativeMethods.MsiCloseHandle(summary);
        }
    }

    /// <summary>
    ///     Asserts that a call of the Windows Installer API succeeded.
    /// </summary>
    /// <param name="result">The result code; zero is success.</param>
    private static void Check(uint result) =>
        Assert.True(result == 0, $"A Windows Installer API call failed with error {result}.");

    /// <summary>
    ///     The functions of the Windows Installer API (<c>msi.dll</c>) that write a database. This is the only
    ///     unmanaged code in the repository: the fixture authors a minimal MSI with the installer's own API, and the
    ///     test is skipped outside Windows. The declarations stay together here, so CodeQL's <c>cs/unmanaged-code</c>
    ///     findings (the declarations) and <c>cs/call-to-unmanaged-code</c> findings (the fixture calls) are confined
    ///     to this one class and its callers.
    /// </summary>
    private static class NativeMethods
    {
        [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern uint MsiOpenDatabaseW(string path, IntPtr persist, out IntPtr database);

        [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern uint MsiDatabaseOpenViewW(IntPtr database, string query, out IntPtr view);

        [DllImport("msi.dll", ExactSpelling = true)]
        internal static extern uint MsiViewExecute(IntPtr view, IntPtr record);

        [DllImport("msi.dll", ExactSpelling = true)]
        internal static extern uint MsiDatabaseCommit(IntPtr database);

        [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern uint MsiGetSummaryInformationW(IntPtr database, string? path, uint updateCount, out IntPtr summary);

        [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern uint MsiSummaryInfoSetPropertyW(IntPtr summary, uint property, uint dataType, int intValue, IntPtr fileTime, string? text);

        [DllImport("msi.dll", ExactSpelling = true)]
        internal static extern uint MsiSummaryInfoPersist(IntPtr summary);

        [DllImport("msi.dll", ExactSpelling = true)]
        internal static extern uint MsiCloseHandle(IntPtr handle);
    }
}
