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
///     Unit tests for the folder input of the GenerateCommand class.
/// </summary>
public class GenerateCommandFolderTests
{
    /// <summary>
    ///     The deps file of the small application of these tests.
    /// </summary>
    private const string DepsJson = """
        {
          "runtimeTarget": { "name": ".NETCoreApp,Version=v10.0" },
          "targets": {
            ".NETCoreApp,Version=v10.0": {
              "MyApp/1.2.3": { "dependencies": { "Some.Package": "4.5.6" }, "runtime": { "MyApp.dll": {} } },
              "Some.Package/4.5.6": { "runtime": { "lib/net10.0/Some.Package.dll": {} } }
            }
          },
          "libraries": {
            "MyApp/1.2.3": { "type": "project", "sha512": "" },
            "Some.Package/4.5.6": { "type": "package", "sha512": "" }
          }
        }
        """;

    /// <summary>
    ///     Test that a folder gets both SBOMs, named after the subject, with the packages of its deps file.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_Folder_WritesSbomsOfDepsFile()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = PublishFolder(folder);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            FolderArguments(publish, "--output", output));

        // Assert
        Assert.Equal(0, exitCode);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.cdx.json"));
        var spdx = SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.spdx.json"));
        Assert.Equal("MyApp", cyclonedx.Subject?.Name);
        Assert.Equal("1.2.3", spdx.Subject?.Version);
        Assert.Contains(cyclonedx.Components, c => c.Name == "Some.Package" && c.Version == "4.5.6");
    }

    /// <summary>
    ///     Test that --detector with a folder is ignored and continues (decision D31): both SBOMs are written with the
    ///     packages of the deps file, and the warning SBM3028 says that the selection was ignored.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderWithDetector_WritesSbomsAndWarnsSbm3028()
    {
        // Arrange
        using var folder = new TestFolder();
        var publish = PublishFolder(folder);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            FolderArguments(publish, "--output", output, "--detector", "project-assets"));

        // Assert: the documents are written and the selection is reported as ignored
        Assert.Equal(0, exitCode);
        Assert.Contains("warning SBM3028:", log);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.cdx.json"));
        Assert.True(File.Exists(Path.Join(output, "MyApp.1.2.3.spdx.json")));
        Assert.Contains(cyclonedx.Components, c => c.Name == "Some.Package" && c.Version == "4.5.6");
    }
    /// <summary>
    ///     Test that the options of the other kind of input, a missing subject and both inputs are rejected.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderOptionMisuse_Rejected()
    {
        using var folder = new TestFolder();
        var publish = PublishFolder(folder);
        var fixture = GenerationFixture.Create(folder.Path);

        AssertRejected(folder, "--nupkg, --folder and --msi cannot be combined", "generate", "--folder", publish, "--nupkg", fixture.Package);
        AssertRejected(folder, "generate requires --nupkg <file>, --folder <dir> or --msi <file>", "generate");
        AssertRejected(folder, "--folder requires --subject-name", "generate", "--folder", publish, "--subject-name", "MyApp");
        AssertRejected(folder, "--embed applies only with --nupkg", [.. FolderArguments(publish), "--embed"]);
        AssertRejected(folder, "--embed-notices applies only with --nupkg", [.. FolderArguments(publish), "--embed-notices"]);
        AssertRejected(folder, "--expected-name applies only with --nupkg", [.. FolderArguments(publish), "--expected-name", "X"]);
        AssertRejected(folder, "--subject-name applies only with --folder", "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--subject-name", "X");
    }

    /// <summary>
    ///     Test that a folder takes the restore graph of an assets file (decision D45): the packages of the graph join the
    ///     packages of the deps file with the license of their package folder, a binding needs no target framework when
    ///     the file has one target, and a build-only package is classified as it is for a package.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderWithAssets_AddsRestoreGraph()
    {
        // Arrange: the assets file of the package fixture lists a direct and a transitive package that the folder does not
        // hold, so that both are build-only evidence
        using var folder = new TestFolder();
        var publish = PublishFolder(folder);
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");
        var excluded = folder.Combine("excluded");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            FolderArguments(publish, "--output", output, "--assets", fixture.Assets, "--package-folder", fixture.PackagesFolder));
        var excludedCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var excludedLog,
            FolderArguments(publish, "--output", excluded, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder, "--build-dependencies", "exclude"));

        // Assert: the packages of both sources are listed, and the license comes from the package folder
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM3028", log);
        var cyclonedx = SbomDocument.Load(Path.Join(output, "MyApp.1.2.3.cdx.json"));
        Assert.Contains(cyclonedx.Components, c => c.Name == "Some.Package" && c.Version == "4.5.6");
        var dep = Assert.Single(cyclonedx.Components, c => c.Name == "Fixture.Dep");
        Assert.Equal("MIT", dep.License);
        Assert.Contains(cyclonedx.Components, c => c.Name == "Fixture.Transitive");

        // Assert: the classification of the restore graph applies, so the build-only packages can be left out
        Assert.Equal(0, excludedCode);
        Assert.Contains("SBM3013", excludedLog);
        Assert.DoesNotContain(SbomDocument.Load(Path.Join(excluded, "MyApp.1.2.3.cdx.json")).Components, c => c.Name == "Fixture.Dep");
    }

    /// <summary>
    ///     Test that an assets file that does not exist is an error for a folder and writes nothing.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderWithMissingAssets_ErrorSbm3001()
    {
        using var folder = new TestFolder();
        var publish = PublishFolder(folder);
        var output = folder.Combine("out");

        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            FolderArguments(publish, "--output", output, "--assets", folder.Combine("missing.json")));

        Assert.Equal(1, exitCode);
        Assert.Contains("SBM3001", log);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that a single-file bundle in a folder is reported with the information SBM3043, which names the remedy,
    ///     and that the information is gone with an assets file.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderWithSingleFileBundle_InformsSbm3043()
    {
        // Arrange: a folder with a bundle and no deps file, and the assets file of the package fixture
        using var folder = new TestFolder();
        var publish = folder.Combine("publish");
        Directory.CreateDirectory(publish);
        File.WriteAllBytes(Path.Join(publish, "MyApp.exe"), BundleHost());
        var fixture = GenerationFixture.Create(folder.Path);

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, FolderArguments(publish, "--output", folder.Combine("out")));
        CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var withAssets,
            FolderArguments(publish, "--output", folder.Combine("out2"), "--assets", fixture.Assets, "--package-folder", fixture.PackagesFolder));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3043", log);
        Assert.Contains("MyApp.exe", log, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3043", withAssets);
        var cyclonedx = SbomDocument.Load(Path.Join(folder.Combine("out2"), "MyApp.1.2.3.cdx.json"));
        Assert.Contains(cyclonedx.Components, c => c.Name == "Fixture.Dep");
    }

    /// <summary>
    ///     Gets the bytes of a host executable that is a single-file bundle: a PE header, the offset of the bundle header and
    ///     the signature that follows it.
    /// </summary>
    /// <returns>The bytes.</returns>
    internal static byte[] BundleHost() =>
    [
        0x4D, 0x5A, 0x90, 0x00,
        .. new byte[200],
        .. BitConverter.GetBytes(78623L),
        0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38, 0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32,
        0x13, 0xf5, 0xb9, 0xe6, 0xef, 0xae, 0x33, 0x18, 0xee, 0x3b, 0x2d, 0xce, 0x24, 0xb3, 0x6a, 0xae,
        .. new byte[100],
    ];

    /// <summary>
    ///     Test that a folder that does not exist is reported with SBM3007 and writes nothing.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MissingFolder_ErrorSbm3007()
    {
        using var folder = new TestFolder();
        var output = folder.Combine("out");

        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            FolderArguments(folder.Combine("missing"), "--output", output));

        Assert.Equal(1, exitCode);
        Assert.Contains("SBM3007", log);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Creates the publish folder of a small application.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <returns>The path of the publish folder.</returns>
    internal static string PublishFolder(TestFolder folder)
    {
        var publish = folder.Combine("publish");
        Directory.CreateDirectory(publish);
        File.WriteAllBytes(Path.Join(publish, "MyApp.dll"), [(byte)'M', (byte)'Z', 1]);
        File.WriteAllBytes(Path.Join(publish, "Some.Package.dll"), [(byte)'M', (byte)'Z', 2]);
        File.WriteAllText(Path.Join(publish, "MyApp.deps.json"), DepsJson);
        return publish;
    }

    /// <summary>
    ///     Builds the arguments of the generate command for a publish folder.
    /// </summary>
    /// <param name="publish">The folder.</param>
    /// <param name="extra">More arguments.</param>
    /// <returns>The arguments.</returns>
    internal static string[] FolderArguments(string publish, params string[] extra) =>
    [
        "generate", "--folder", publish, "--subject-name", "MyApp", "--subject-version", "1.2.3",
        "--supplier", "Fixture Corp", "--timestamp", GenerationFixture.Timestamp, .. extra
    ];

    /// <summary>
    ///     Asserts that running the generate command with arguments throws an argument error with a message.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <param name="message">The part of the message to expect.</param>
    /// <param name="args">The arguments.</param>
    private static void AssertRejected(TestFolder folder, string message, params string[] args) =>
        Assert.Contains(message, Assert.Throws<ArgumentException>(() => CommandRunner.Run(GenerateCommand.Run, folder, out _, args)).Message);
}
