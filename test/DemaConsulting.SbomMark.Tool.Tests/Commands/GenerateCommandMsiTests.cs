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
///     Unit tests for the MSI input of the GenerateCommand class: the payload folder of an installer and the fallback
///     when no administrative image can be made. The administrative image of a real MSI is tested against a built
///     installer by the package tests of the MSBuild extension.
/// </summary>
public class GenerateCommandMsiTests
{
    /// <summary>
    ///     Test that the payload folder that is bound into an installer says so, with the message SBM3023 and the identity of
    ///     an MSI.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MsiPayload_LabelsPayloadEvidence()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var output = folder.Combine("out");
        var plainOutput = folder.Combine("plain");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            GenerateCommandFolderTests.FolderArguments(publish, "--msi-payload", "--output", output));
        CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            GenerateCommandFolderTests.FolderArguments(publish, "--output", plainOutput));

        // Assert: the message is printed and the document names the evidence, which is not that of a fallback
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3023", log);
        Assert.DoesNotContain("SBM3022", log);
        var text = File.ReadAllText(Path.Join(output, "MyApp.1.2.3.cdx.json"));
        Assert.Contains("bound into the installer", text, StringComparison.Ordinal);

        // Assert: an MSI and a folder of the same name and version have different identities (decision D8)
        var plain = SbomSerial(Path.Join(plainOutput, "MyApp.1.2.3.cdx.json"));
        Assert.NotEqual(plain, SbomSerial(Path.Join(output, "MyApp.1.2.3.cdx.json")));
    }

    /// <summary>
    ///     Test that an installer that cannot be extracted is described by its fallback folder, with the label of the
    ///     fallback evidence, and that the sidecars are named after the installer.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MsiUnreadable_UsesFallbackFolder()
    {
        // Arrange: a file that is not an installer, so that no image can be made on any operating system
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var msi = folder.Combine("Setup.msi");
        File.WriteAllText(msi, "this is not a Windows Installer package");
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--msi", msi, "--fallback-folder", publish, "--subject-name", "MyApp", "--subject-version", "1.2.3",
            "--supplier", "Fixture Corp", "--timestamp", GenerationFixture.Timestamp, "--output", output);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3022", log);
        Assert.Contains("Describing the fallback folder", log, StringComparison.Ordinal);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "Setup.cdx.json"));
        Assert.Equal("MyApp", cyclonedx.Subject?.Name);
        Assert.True(File.Exists(Path.Join(output, "Setup.spdx.json")));
        Assert.Contains("fallback evidence", File.ReadAllText(Path.Join(output, "Setup.spdx.json")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --detector with an installer is ignored and continues (decision D31), like a folder: the SBOMs are
    ///     written from the fallback folder and the warning SBM3028 says that the selection was ignored.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MsiWithDetector_WritesSbomsAndWarnsSbm3028()
    {
        // Arrange: a file that is not an installer, so that the fallback folder describes it on any operating system
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var msi = folder.Combine("Setup.msi");
        File.WriteAllText(msi, "this is not a Windows Installer package");
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--msi", msi, "--fallback-folder", publish, "--subject-name", "MyApp", "--subject-version", "1.2.3",
            "--supplier", "Fixture Corp", "--timestamp", GenerationFixture.Timestamp, "--output", output, "--detector", "embedded-sbom");

        // Assert: the selection is reported as ignored and both documents are written
        Assert.Equal(0, exitCode);
        Assert.Contains("warning SBM3028:", log);
        Assert.True(File.Exists(Path.Join(output, "Setup.cdx.json")));
        Assert.True(File.Exists(Path.Join(output, "Setup.spdx.json")));
    }
    /// <summary>
    ///     Test that the subject options are accepted for an installer as for a folder: the SBOM of the installer, here
    ///     described from its fallback folder, has the license and the package URL of the options and no SBM3010.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MsiSubjectOptions_Accepted()
    {
        // Arrange: a file that is not an installer, so that the fallback folder describes it on any operating system
        using var folder = new TestFolder();
        var wrapper = GenerateCommandFolderTests.WrapperFolder(folder);
        var msi = folder.Combine("DotnetToolWrapper.msi");
        File.WriteAllText(msi, "this is not a Windows Installer package");
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--msi", msi, "--fallback-folder", wrapper, "--subject-name", "DotnetToolWrapper", "--subject-version", "1.0.0",
            "--supplier", "DEMA Consulting", "--timestamp", GenerationFixture.Timestamp, "--output", output,
            "--subject-license", "MIT", "--subject-purl", "pkg:github/demaconsulting/dotnettoolwrapper@1.0.0",
            "--subject-url", "https://github.com/demaconsulting/DotnetToolWrapper");

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3022", log);
        Assert.DoesNotContain("SBM3010", log);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "DotnetToolWrapper.cdx.json"));
        Assert.Equal("MIT", cyclonedx.Subject?.License);
        Assert.Equal("pkg:github/demaconsulting/dotnettoolwrapper@1.0.0", cyclonedx.Subject?.Purl);
    }

    /// <summary>
    ///     Test that the restore graph of an assets file is read for an installer as for a folder: the fallback folder is
    ///     described and the packages of the graph join its components (decision D45).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MsiWithAssets_AddsRestoreGraph()
    {
        // Arrange: a file that is not an installer, so that the fallback folder describes it on any operating system
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var msi = folder.Combine("Setup.msi");
        File.WriteAllText(msi, "this is not a Windows Installer package");
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--msi", msi, "--fallback-folder", publish, "--subject-name", "MyApp", "--subject-version", "1.2.3",
            "--supplier", "Fixture Corp", "--timestamp", GenerationFixture.Timestamp, "--output", output,
            "--assets", fixture.Assets, "--package-folder", fixture.PackagesFolder);

        // Assert: the packages of the deps file and of the graph are listed, and the evidence is still labeled a fallback
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3022", log);
        Assert.DoesNotContain("SBM3028", log);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "Setup.cdx.json"));
        Assert.Contains(cyclonedx.Components, c => c.Name == "Some.Package");
        Assert.Equal("MIT", Assert.Single(cyclonedx.Components, c => c.Name == "Fixture.Dep").License);
        Assert.Contains(cyclonedx.Components, c => c.Name == "Fixture.Transitive");
    }

    /// <summary>
    ///     Test that an installer that cannot be extracted, without a fallback folder, is an error that writes nothing.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MsiUnreadableWithoutFallback_Fails()
    {
        // Arrange
        using var folder = new TestFolder();
        var msi = folder.Combine("Setup.msi");
        File.WriteAllText(msi, "this is not a Windows Installer package");
        var output = folder.Combine("out");

        // Act
        var exitCode = InProcessTool.Run(
            out _,
            out var error,
            "generate", "--msi", msi, "--subject-name", "MyApp", "--subject-version", "1.2.3", "--output", output);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Setup.msi", error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that an installer that does not exist is an error.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MsiMissing_Fails()
    {
        using var folder = new TestFolder();

        var exitCode = InProcessTool.Run(
            out _,
            out var error,
            "generate", "--msi", folder.Combine("missing.msi"), "--subject-name", "MyApp", "--subject-version", "1.2.3");

        Assert.Equal(1, exitCode);
        Assert.Contains("missing.msi", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the options of the installer input that do not fit are rejected.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MsiOptionMisuse_Rejected()
    {
        using var folder = new TestFolder();
        var publish = GenerateCommandFolderTests.PublishFolder(folder);
        var msi = folder.Combine("Setup.msi");
        File.WriteAllText(msi, "x");

        AssertRejected(folder, "--msi requires --subject-name", "generate", "--msi", msi);
        AssertRejected(folder, "cannot be combined", "generate", "--msi", msi, "--folder", publish);
        AssertRejected(folder, "--embed applies only with --nupkg", "generate", "--msi", msi, "--subject-name", "A", "--subject-version", "1", "--embed");
        AssertRejected(folder, "--fallback-folder applies only with --msi", [.. GenerateCommandFolderTests.FolderArguments(publish), "--fallback-folder", publish]);
        AssertRejected(folder, "--msi-payload applies only with --folder", "generate", "--msi", msi, "--subject-name", "A", "--subject-version", "1", "--msi-payload");
    }

    /// <summary>
    ///     Reads the serial number of a CycloneDX file.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The <c>serialNumber</c> value.</returns>
    private static string SbomSerial(string path)
    {
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        return json.RootElement.GetProperty("serialNumber").GetString()!;
    }

    /// <summary>
    ///     Asserts that the generate command rejects the arguments with an <see cref="ArgumentException"/> that holds a message.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <param name="message">The part of the message.</param>
    /// <param name="args">The arguments of the tool.</param>
    private static void AssertRejected(TestFolder folder, string message, params string[] args) =>
        Assert.Contains(
            message,
            Assert.Throws<ArgumentException>(() => CommandRunner.Run(GenerateCommand.Run, folder, out _, args)).Message,
            StringComparison.Ordinal);
}
