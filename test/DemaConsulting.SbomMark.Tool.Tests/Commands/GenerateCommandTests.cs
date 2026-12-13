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
///     Unit tests for the GenerateCommand class.
/// </summary>
public class GenerateCommandTests
{
    /// <summary>
    ///     The file name extensions of the two SBOM documents that a generation writes.
    /// </summary>
    private static readonly string[] SbomExtensions = [".cdx.json", ".spdx.json"];

    /// <summary>
    ///     Test that --format spdx writes only the SPDX SBOM, named after the package.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FormatSpdx_WritesOnlySpdx()
    {
        // Arrange: the fixture package and an output folder that does not exist yet
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act: generate only SPDX
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(output, "--format", "spdx"));

        // Assert: the folder was created and holds only the SPDX file, which the command reports
        Assert.Equal(0, exitCode);
        var spdx = Path.Join(output, GenerationFixture.BaseName + ".spdx.json");
        Assert.True(File.Exists(spdx));
        Assert.False(File.Exists(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        Assert.Contains($"Wrote {spdx}", log);
        Assert.Equal(SbomFormat.Spdx, SbomDocument.Load(spdx).Format);
    }

    /// <summary>
    ///     Test that --decoration applies the decoration file, with --variable values, to the written SBOMs.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_DecorationWithVariable_AppliedToSbom()
    {
        // Arrange: the fixture package and a decoration file with a variable
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");
        var decoration = folder.Combine("tool.decoration.yaml");
        File.WriteAllText(
            decoration,
            "schema: sbommark-decoration/1\ncomponents:\n  - id: tool\n    name: Bundled Tool\n    version: ${tool-version}\n"
            + "    purl: pkg:generic/bundled-tool@${tool-version}\nrelationships:\n  - { from: subject, type: depends-on, to: tool }\n");

        // Act: generate with the decoration
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            fixture.GenerateArguments(output, "--decoration", decoration, "--variable", "tool-version=2.5"));

        // Assert: both SBOMs list the bundled tool with the variable's value as a dependency of the subject
        Assert.Equal(0, exitCode);
        foreach (var extension in new[] { ".cdx.json", ".spdx.json" })
        {
            var document = SbomDocument.Load(Path.Join(output, GenerationFixture.BaseName + extension));
            var tool = Assert.Single(document.Components, c => c.Name == "Bundled Tool");
            Assert.Equal("2.5", tool.Version);
            Assert.Contains(document.Subject!.DependsOn, c => c.Name == "Bundled Tool");
        }
    }

    /// <summary>
    ///     Test that an invalid decoration file is reported with its code, file and position, and nothing is written.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_InvalidDecoration_ReportsErrorAndWritesNothing()
    {
        // Arrange: a decoration with a YAML anchor
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");
        var decoration = folder.Combine("bad.decoration.yaml");
        File.WriteAllText(decoration, "schema: sbommark-decoration/1\ncomponents:\n  - &a { id: x, name: X }\n");

        // Act: generate with it, and with a --variable but no --decoration
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(output, "--decoration", decoration));

        // Assert: SBM4003 with the position, exit code 1, no output
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM4003:", log);
        Assert.Contains("bad.decoration.yaml(3,", log);
        Assert.False(Directory.Exists(output));
        Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, fixture.GenerateArguments(output, "--variable", "a=b")));
        Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, fixture.GenerateArguments(output, "--decoration", decoration, "--variable", "no-equals-sign")));
    }

    /// <summary>
    ///     Test that the package folder of the assets file is read only when it is a package folder of the NuGet
    ///     configuration: without --package-folder it is refused with SBM3021, with it, or with
    ///     --trust-assets-package-folders, the packages are found.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_PackageFolderOptions_TrustOnlyConfiguredFolders()
    {
        // Arrange: the fixture, whose assets file names its package folder
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act: no folder, the configured folder, and the opt-in
        CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var untrusted,
            "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--output", folder.Combine("a"), "--timestamp", GenerationFixture.Timestamp);
        CommandRunner.Run(
            GenerateCommand.Run, folder, out var configured, fixture.GenerateArguments(folder.Combine("b")));
        CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var trusted,
            "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--output", folder.Combine("c"), "--timestamp", GenerationFixture.Timestamp,
            "--trust-assets-package-folders");

        // Assert: the warning names the folder, and the packages are not found; the other two runs have neither
        Assert.Contains("SBM3021", untrusted, StringComparison.Ordinal);
        Assert.Contains("SBM3003", untrusted, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3021", configured, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3003", configured, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3021", trusted, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3003", trusted, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --assembly-name names an output assembly of the packaged project, so its binary is not reported
    ///     as unattributed (SBM3016).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_AssemblyName_OwnBinaryNotReported()
    {
        // Arrange: a package with a binary named after neither the package id nor the project
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var package = folder.Combine("Custom.1.0.0.nupkg");
        using (var archive = System.IO.Compression.ZipFile.Open(package, System.IO.Compression.ZipArchiveMode.Create))
        {
            GenerationFixture.AddEntry(
                archive,
                "Fixture.Lib.nuspec",
                System.Text.Encoding.UTF8.GetBytes(
                    "<?xml version=\"1.0\"?><package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata>" +
                    "<id>Fixture.Lib</id><version>1.0.0</version><authors>A</authors><license type=\"expression\">MIT</license></metadata></package>"));
            GenerationFixture.AddEntry(archive, "lib/net10.0/Custom.Name.dll", [(byte)'M', (byte)'Z', .. new byte[62]]);
        }

        string[] common = ["generate", "--nupkg", package, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder, "--timestamp", GenerationFixture.Timestamp];

        // Act: without and with the assembly name
        CommandRunner.Run(GenerateCommand.Run, folder, out var without, [.. common, "--output", folder.Combine("a")]);
        CommandRunner.Run(GenerateCommand.Run, folder, out var with, [.. common, "--output", folder.Combine("b"), "--assembly-name", "Custom.Name"]);

        // Assert
        Assert.Contains("SBM3016", without, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3016", with, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that two runs with the same inputs and a fixed time stamp write identical files.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FixedTimestamp_WritesIdenticalFiles()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var first = folder.Combine("first");
        var second = folder.Combine("second");

        // Act: generate twice
        CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(first));
        CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(second));

        // Assert: both formats are byte-identical
        foreach (var name in SbomExtensions.Select(extension => GenerationFixture.BaseName + extension))
        {
            Assert.Equal(File.ReadAllBytes(Path.Join(first, name)), File.ReadAllBytes(Path.Join(second, name)));
        }
    }

    /// <summary>
    ///     Test that an assets value without tfm= reaches the generator, which reports its error code.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_AssetsWithoutTfm_ReportsErrorAndWritesNothing()
    {
        // Arrange: the fixture package with an assets value that has no target framework
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act: generate
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--nupkg", fixture.Package, "--assets", fixture.Assets, "--output", output);

        // Assert: the error is reported with its code, the exit code is 1 and no file was written
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM3002:", log);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that a missing package is reported as an error diagnostic and no file is written.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MissingPackage_ReportsErrorAndExitsOne()
    {
        // Arrange: a package path that does not exist
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act: generate from the missing package
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--nupkg", folder.Combine("missing.nupkg"), "--assets", fixture.AssetsArgument, "--output", output);

        // Assert: an error diagnostic with an SBM code, exit code 1 and no output folder
        Assert.Equal(1, exitCode);
        Assert.Matches(@"error SBM\d{4}:", log);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that a diagnostic of the generator is written as a warning line and does not fail the run.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_PackageWithoutLicense_ReportsWarningAndSucceeds()
    {
        // Arrange: a package whose nuspec declares no license
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, declareLicense: false);
        var output = folder.Combine("out");

        // Act: generate
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(output, "--format", "cyclonedx"));

        // Assert: the license warning is reported with its code, and the SBOM was written
        Assert.Equal(0, exitCode);
        Assert.Matches(@"warning SBM3010:", log);
        Assert.True(File.Exists(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
    }

    /// <summary>
    ///     Test that generate without --nupkg is an argument error.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_MissingNupkgOption_ThrowsArgumentException()
    {
        // Arrange and act: run the command without a package
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(
            () => CommandRunner.Run(GenerateCommand.Run, folder, out _, "generate"));

        // Assert: the message names the missing options
        Assert.Equal("generate requires --nupkg <file>, --folder <dir> or --msi <file>", exception.Message);
    }

    /// <summary>
    ///     Test that an invalid value of --format, --build-dependencies or --assets is an argument error.
    /// </summary>
    /// <param name="option">The option name.</param>
    /// <param name="value">The invalid value.</param>
    /// <param name="expected">A fragment of the expected message.</param>
    [Theory]
    [InlineData("--format", "xml", "--format must be cyclonedx, spdx or all, not 'xml'")]
    [InlineData("--build-dependencies", "maybe", "--build-dependencies must be include or exclude, not 'maybe'")]
    [InlineData("--assets", "a.json;frameworks=net10.0", "--assets part 'frameworks=net10.0' must be")]
    [InlineData("--assets", ";tfm=net10.0", "--assets requires a file path")]
    public void GenerateCommand_Run_InvalidOptionValue_ThrowsArgumentException(string option, string value, string expected)
    {
        // Arrange and act: run the command with the invalid value
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, "generate", "--nupkg", "x.nupkg", option, value));

        // Assert: the message names the option and the value
        Assert.Contains(expected, exception.Message);
    }

    /// <summary>
    ///     Test that --assets takes several target frameworks and a runtime identifier, and that the option repeats.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_AssetsWithFrameworksAndRid_ReachesGenerator()
    {
        // Arrange: the fixture with two framework aliases and a runtime identifier that the file lacks
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act: bind net10.0 and a second framework with a runtime identifier
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--nupkg", fixture.Package, "--output", folder.Combine("out"),
            "--assets", $"{fixture.Assets};tfm=net10.0,net8.0;rid=linux-x64");

        // Assert: the generator rejected the binding because the file has no such target, not the parser
        Assert.Equal(1, exitCode);
        Assert.Matches(@"error SBM\d{4}:", log);
    }

    /// <summary>
    ///     Test that --assets accepts the part <c>bundled</c> (the restore data of a bundled project) and that
    ///     --published-project accepts <c>id=version</c>: the generator receives both and writes the files.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_AssetsBundledAndPublishedProjectVersion_ReachesGenerator()
    {
        // Arrange: the fixture, whose assets file is also bound as the restore data of a bundled project
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            fixture.GenerateArguments(output, "--assets", $"{fixture.Assets};tfm=net10.0;bundled", "--published-project", "Some.Project=1.2.3"));

        // Assert: the parser accepted both and the generator ran
        Assert.DoesNotContain("--assets part", log);
        Assert.True(File.Exists(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Test that --detector project-assets, the standard detector, writes the same files as the default, and that
    ///     the option repeats.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_DetectorStandard_SameFilesAsDefault()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var defaults = folder.Combine("defaults");
        var named = folder.Combine("named");

        // Act: generate without the option, and with the standard detector named twice
        CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(defaults));
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out _, fixture.GenerateArguments(named, "--detector", "project-assets", "--detector", "PROJECT-ASSETS"));

        // Assert: both formats are byte-identical
        Assert.Equal(0, exitCode);
        foreach (var name in SbomExtensions.Select(extension => GenerationFixture.BaseName + extension))
        {
            Assert.Equal(File.ReadAllBytes(Path.Join(defaults, name)), File.ReadAllBytes(Path.Join(named, name)));
        }
    }

    /// <summary>
    ///     Test that a package that is packed by hand, with no assets file, gets its SBOMs from the dependencies that its
    ///     nuspec declares (decision D34): the exit code is 0, the dependency is found in the package folder at the
    ///     version of the range, the nuspec detector is its provenance and the restore graph is reported as skipped.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_NoAssetsFile_DependenciesFromNuspec()
    {
        // Arrange: the fixture package and its package folder, but no --assets
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate",
            "--nupkg", fixture.Package,
            "--package-folder", fixture.PackagesFolder,
            "--output", output,
            "--timestamp", GenerationFixture.Timestamp);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("SBM3034", log, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3001", log, StringComparison.Ordinal);
        var cdx = File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json"));
        Assert.Contains("pkg:nuget/Fixture.Dep@1.2.3", cdx, StringComparison.Ordinal);
        Assert.Contains("\"value\": \"nuspec\"", cdx, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that naming the restore graph without an assets file is the error SBM3001 and writes nothing.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_RestoreGraphNamedWithoutAssets_ReportsSbm3001()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate",
            "--nupkg", fixture.Package,
            "--package-folder", fixture.PackagesFolder,
            "--output", output,
            "--detector", "project-assets");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM3001:", log, StringComparison.Ordinal);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that a --detector name that no standard detector has reports SBM3024 and writes nothing, because the
    ///     tool loads no other detector.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_DetectorUnknown_ReportsSbm3024AndWritesNothing()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(output, "--detector", "vendor-list"));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("error SBM3024:", log);
        Assert.False(Directory.Exists(output));
    }
}
