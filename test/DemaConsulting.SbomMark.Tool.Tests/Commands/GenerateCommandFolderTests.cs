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

using System.Text;
using System.Text.Json.Nodes;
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
    ///     Test that <c>--subject-license</c>, <c>--subject-purl</c> and <c>--subject-url</c> describe the subject of a folder
    ///     in both formats, without a decoration and without the warning SBM3010: the license, the package URL and the
    ///     home page of a tool wrapper that is released as a zip.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderSubjectOptions_WritesCompleteSubject()
    {
        // Arrange
        using var folder = new TestFolder();
        var wrapper = WrapperFolder(folder);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, WrapperArguments(wrapper, "--output", output));

        // Assert: the log has no warning about the license and the options are not reported as misplaced
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM3010", log);

        // Assert: the license and the home page are in the CycloneDX document, and the purl is the identity of the subject
        var cyclonedx = SbomDocument.Load(Path.Join(output, "DotnetToolWrapper.1.0.0.cdx.json"));
        Assert.Equal("MIT", cyclonedx.Subject?.License);
        Assert.Equal("pkg:github/demaconsulting/dotnettoolwrapper@1.0.0", cyclonedx.Subject?.Purl);
        var text = File.ReadAllText(Path.Join(output, "DotnetToolWrapper.1.0.0.cdx.json"));
        Assert.Contains("https://github.com/demaconsulting/DotnetToolWrapper", text, StringComparison.Ordinal);

        // Assert: the SPDX document says the same
        var spdx = SbomDocument.Load(Path.Join(output, "DotnetToolWrapper.1.0.0.spdx.json"));
        Assert.Equal("MIT", spdx.Subject?.License);
        Assert.Equal("pkg:github/demaconsulting/dotnettoolwrapper@1.0.0", spdx.Subject?.Purl);
    }

    /// <summary>
    ///     Test the acceptance of the subject options: a folder SBOM with the three options passes the NTIA 2021 profile
    ///     with no finding, when it is generated and when the written file is checked, with no decoration file.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderSubjectOptions_PassNtia2021WithoutFindings()
    {
        // Arrange: the wrapper folder with the restore graph of its project
        using var folder = new TestFolder();
        var wrapper = WrapperFolder(folder);
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act: generate with the profile, then check the written file with the check command
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            WrapperArguments(wrapper, "--output", output, "--conformance", "ntia-2021", "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder));
        var checkCode = CommandRunner.Run(
            CheckCommand.Run,
            folder,
            out var checkLog,
            "check", Path.Join(output, "DotnetToolWrapper.1.0.0.cdx.json"), "--profile", "ntia-2021");
        var spdxCode = CommandRunner.Run(
            CheckCommand.Run,
            folder,
            out var spdxLog,
            "check", Path.Join(output, "DotnetToolWrapper.1.0.0.spdx.json"), "--profile", "ntia-2021");

        // Assert: no conformance finding is reported on generation, and both written files have none
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM70", log, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3010", log, StringComparison.Ordinal);
        Assert.Equal(0, checkCode);
        Assert.Contains("No findings.", checkLog, StringComparison.Ordinal);
        Assert.Equal(0, spdxCode);
        Assert.Contains("No findings.", spdxLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a subject license, package URL or home page that is not valid is the error SBM3051 and writes nothing.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderInvalidSubjectOption_ErrorSbm3051()
    {
        // Arrange
        using var folder = new TestFolder();
        var wrapper = WrapperFolder(folder);
        var output = folder.Combine("out");

        // Act
        var license = CommandRunner.Run(GenerateCommand.Run, folder, out var licenseLog, WrapperArguments(wrapper, "--output", output, "--subject-license", "Not-A-License"));
        var purl = CommandRunner.Run(GenerateCommand.Run, folder, out var purlLog, WrapperArguments(wrapper, "--output", output, "--subject-purl", "dotnettoolwrapper"));
        var url = CommandRunner.Run(GenerateCommand.Run, folder, out var urlLog, WrapperArguments(wrapper, "--output", output, "--subject-url", "github.com/demaconsulting"));

        // Assert: each value is an error that names its option, and no file is written
        Assert.Equal([1, 1, 1], [license, purl, url]);
        Assert.Contains("error SBM3051:", licenseLog);
        Assert.Contains("SubjectLicense", licenseLog, StringComparison.Ordinal);
        Assert.Contains("error SBM3051:", purlLog);
        Assert.Contains("SubjectPurl", purlLog, StringComparison.Ordinal);
        Assert.Contains("error SBM3051:", urlLog);
        Assert.Contains("SubjectUrl", urlLog, StringComparison.Ordinal);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that the subject options apply to a folder or an MSI only: with a package they are rejected like
    ///     <c>--subject-name</c>, because the package takes them from its nuspec.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_NupkgWithSubjectOptions_Rejected()
    {
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        AssertRejected(folder, "--subject-license applies only with --folder or --msi", "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--subject-license", "MIT");
        AssertRejected(folder, "--subject-purl applies only with --folder or --msi", "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--subject-purl", "pkg:generic/a@1");
        AssertRejected(folder, "--subject-url applies only with --folder or --msi", "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--subject-url", "https://example.org");
    }

    /// <summary>
    ///     Test that one assets file with several target frameworks is read for a folder, in the list form
    ///     (<c>tfm=net8.0,net10.0</c>) and in the repeated form (<c>--assets</c> twice), so that a wrapper that is released
    ///     as a zip for each framework lists the packages of all of them.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FolderAssetsSeveralFrameworks_BothTargetsRead()
    {
        // Arrange: an assets file whose net10.0 target has Fixture.Dep and whose net8.0 target has Fixture.Legacy
        using var folder = new TestFolder();
        var wrapper = WrapperFolder(folder);
        var fixture = GenerationFixture.Create(folder.Path);
        AddNet8Target(fixture.Assets);
        var list = folder.Combine("list");
        var repeated = folder.Combine("repeated");
        var single = folder.Combine("single");

        // Act
        var listCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var listLog,
            WrapperArguments(wrapper, "--output", list, "--assets", $"{fixture.Assets};tfm=net8.0,net10.0", "--package-folder", fixture.PackagesFolder));
        var repeatedCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var repeatedLog,
            WrapperArguments(wrapper, "--output", repeated, "--assets", $"{fixture.Assets};tfm=net8.0", "--assets", $"{fixture.Assets};tfm=net10.0", "--package-folder", fixture.PackagesFolder));
        CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            WrapperArguments(wrapper, "--output", single, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder));

        // Assert: both forms list the packages of both targets and report no problem with the binding
        Assert.Equal(0, listCode);
        Assert.Equal(0, repeatedCode);
        Assert.DoesNotContain("SBM3002", listLog + repeatedLog, StringComparison.Ordinal);
        foreach (var directory in new[] { list, repeated })
        {
            var components = SbomDocument.Load(Path.Join(directory, "DotnetToolWrapper.1.0.0.cdx.json")).Components;
            Assert.Contains(components, c => c.Name == "Fixture.Dep");
            Assert.Contains(components, c => c.Name == "Fixture.Legacy");
        }

        // Assert: the binding of one framework reads that target only
        var onlyNet10 = SbomDocument.Load(Path.Join(single, "DotnetToolWrapper.1.0.0.cdx.json")).Components;
        Assert.Contains(onlyNet10, c => c.Name == "Fixture.Dep");
        Assert.DoesNotContain(onlyNet10, c => c.Name == "Fixture.Legacy");
    }

    /// <summary>
    ///     Adds a <c>net8.0</c> target with a package that the <c>net10.0</c> target lacks to the assets file of the fixture.
    /// </summary>
    /// <param name="assets">The path of the assets file.</param>
    internal static void AddNet8Target(string assets)
    {
        var root = JsonNode.Parse(File.ReadAllText(assets))!;
        root["targets"]!["net8.0"] = new JsonObject { ["Fixture.Legacy/2.0.0"] = new JsonObject { ["type"] = "package" } };
        root["libraries"]!["Fixture.Legacy/2.0.0"] = new JsonObject
        {
            ["sha512"] = "DDDD",
            ["type"] = "package",
            ["path"] = "fixture.legacy/2.0.0",
            ["files"] = new JsonArray("fixture.legacy.nuspec"),
        };
        root["projectFileDependencyGroups"]!["net8.0"] = new JsonArray("Fixture.Legacy >= 2.0.0");
        root["project"]!["frameworks"]!["net8.0"] = new JsonObject
        {
            ["targetAlias"] = "net8.0",
            ["dependencies"] = new JsonObject
            {
                ["Fixture.Legacy"] = new JsonObject { ["target"] = "Package", ["version"] = "[2.0.0, )" },
            },
        };
        File.WriteAllText(assets, root.ToJsonString(), new UTF8Encoding(false));
    }

    /// <summary>
    ///     Creates the folder of a tool wrapper that is released as a zip: the wrapper and the native tool that it runs,
    ///     with no deps file.
    /// </summary>
    /// <param name="folder">The test folder.</param>
    /// <returns>The path of the wrapper folder.</returns>
    internal static string WrapperFolder(TestFolder folder)
    {
        var wrapper = folder.Combine("wrapper");
        Directory.CreateDirectory(wrapper);
        File.WriteAllBytes(Path.Join(wrapper, "DotnetToolWrapper.dll"), [(byte)'M', (byte)'Z', 3]);
        File.WriteAllBytes(Path.Join(wrapper, "pandoc.exe"), [(byte)'M', (byte)'Z', 4]);
        File.WriteAllText(Path.Join(wrapper, "DotnetToolWrapper.runtimeconfig.json"), "{}");
        return wrapper;
    }

    /// <summary>
    ///     Builds the arguments of the generate command for the wrapper folder, with the three subject options.
    /// </summary>
    /// <param name="wrapper">The folder.</param>
    /// <param name="extra">More arguments.</param>
    /// <returns>The arguments.</returns>
    internal static string[] WrapperArguments(string wrapper, params string[] extra) =>
    [
        "generate", "--folder", wrapper, "--subject-name", "DotnetToolWrapper", "--subject-version", "1.0.0",
        "--supplier", "DEMA Consulting", "--timestamp", GenerationFixture.Timestamp,
        "--subject-license", "MIT",
        "--subject-purl", "pkg:github/demaconsulting/dotnettoolwrapper@1.0.0",
        "--subject-url", "https://github.com/demaconsulting/DotnetToolWrapper", .. extra
    ];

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
