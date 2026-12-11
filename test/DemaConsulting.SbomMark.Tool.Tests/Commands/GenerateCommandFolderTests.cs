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
        AssertRejected(folder, "--assets applies only with --nupkg", [.. FolderArguments(publish), "--assets", fixture.AssetsArgument]);
        AssertRejected(folder, "--package-folder applies only with --nupkg", [.. FolderArguments(publish), "--package-folder", fixture.PackagesFolder]);
        AssertRejected(folder, "--trust-assets-package-folders applies only with --nupkg", [.. FolderArguments(publish), "--trust-assets-package-folders"]);
        AssertRejected(folder, "--subject-name applies only with --folder", "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--subject-name", "X");
    }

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
