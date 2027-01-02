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

using System.Text.Json.Nodes;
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
    ///     Test that --exclude-package (repeatable, any letter case) and --exclude-implicit-packages reach the generator:
    ///     a build-only package that is named, or that the restore data marks as added by the SDK, is left out of the
    ///     SBOM, and nothing is left out without them (decision D75).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ExcludePackageAndExcludeImplicitPackages_ReachGenerator()
    {
        // Arrange: a build-only analyzer in the restore result
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithBuildOnlyAnalyzer();

        // Act: without the options, named twice (one name that no package has), and once the restore data marks the
        // analyzer as added by the SDK
        var plain = CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(folder.Combine("plain")));
        var named = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var namedLog,
            fixture.GenerateArguments(folder.Combine("named"), "--exclude-package", "FIXTURE.ANALYZER", "--exclude-package", "No.Such.Package"));
        var notYet = CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(folder.Combine("not-yet"), "--exclude-implicit-packages"));
        var root = JsonNode.Parse(File.ReadAllText(fixture.Assets))!;
        root["project"]!["frameworks"]!["net10.0"]!["dependencies"]!["Fixture.Analyzer"]!["autoReferenced"] = true;
        File.WriteAllText(fixture.Assets, root.ToJsonString());
        var implicitFlag = CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(folder.Combine("implicit"), "--exclude-implicit-packages"));
        var implicitDefault = CommandRunner.Run(GenerateCommand.Run, folder, out _, fixture.GenerateArguments(folder.Combine("implicit-default")));

        // Assert
        Assert.Equal([0, 0, 0, 0, 0], new[] { plain, named, notYet, implicitFlag, implicitDefault });
        Assert.Contains("Fixture.Analyzer", ComponentNames(folder.Combine("plain")));
        Assert.DoesNotContain("Fixture.Analyzer", ComponentNames(folder.Combine("named")));
        Assert.Contains("SBM3013", namedLog, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3052", namedLog, StringComparison.Ordinal);
        Assert.Contains("Fixture.Analyzer", ComponentNames(folder.Combine("not-yet")));
        Assert.DoesNotContain("Fixture.Analyzer", ComponentNames(folder.Combine("implicit")));
        Assert.Contains("Fixture.Analyzer", ComponentNames(folder.Combine("implicit-default")));
        Assert.Contains("Fixture.Dep", ComponentNames(folder.Combine("implicit")));
    }

    /// <summary>
    ///     Lists the component names of the CycloneDX file that the generate command wrote into a folder.
    /// </summary>
    /// <param name="output">The output folder.</param>
    /// <returns>The component names.</returns>
    private static List<string> ComponentNames(string output) =>
        [.. SbomDocument.Load(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")).Components.Select(c => c.Name)];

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

    /// <summary>
    ///     Encodes a value of <c>--project-license</c> as the MSBuild task does.
    /// </summary>
    /// <param name="name">The project name.</param>
    /// <param name="license">The license expression, or null.</param>
    /// <param name="file">The license file, or null.</param>
    /// <param name="alias">The alias, or null.</param>
    /// <returns>The option value.</returns>
    private static string ProjectLicense(string name, string? license, string? file = null, string? alias = null) =>
        "name=" + Uri.EscapeDataString(name) +
        (alias == null ? string.Empty : "&alias=" + Uri.EscapeDataString(alias)) +
        (license == null ? string.Empty : "&license=" + Uri.EscapeDataString(license)) +
        (file == null ? string.Empty : "&file=" + Uri.EscapeDataString(file));

    /// <summary>
    ///     Test that <c>--project-license</c> gives a sibling project of the build its own license, as an expression and
    ///     as a license file (matched by its alias), while the package keeps its own license, and that without the option
    ///     the sibling has no license and SBM3004 reports it (decision D68).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ProjectLicense_AppliedToSibling()
    {
        // Arrange: Fixture.Lib (MIT) depends on the project Fixture.Sibling of the same build
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);
        var licenseFile = folder.Combine("SIBLING-LICENSE.md");
        File.WriteAllText(licenseFile, "Sibling License\r\n");
        var expression = folder.Combine("expression");
        var text = folder.Combine("text");
        var none = folder.Combine("none");

        // Act
        var expressionExit = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var expressionLog,
            fixture.GenerateArguments(expression, "--project-license", ProjectLicense("fixture.sibling", "Apache-2.0")));
        var textExit = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            fixture.GenerateArguments(text, "--project-license", ProjectLicense("Some.Package.Id", null, licenseFile, "Fixture.Sibling")));
        var noneExit = CommandRunner.Run(GenerateCommand.Run, folder, out var noneLog, fixture.GenerateArguments(none));

        // Assert: the expression is declared and concluded, the package keeps MIT
        Assert.Equal(0, expressionExit);
        Assert.DoesNotContain("SBM3004", expressionLog, StringComparison.Ordinal);
        Assert.Equal("Apache-2.0", SpdxValue(expression, "Fixture.Sibling", "licenseDeclared"));
        Assert.Equal("Apache-2.0", SpdxValue(expression, "Fixture.Sibling", "licenseConcluded"));
        Assert.Equal("MIT", SpdxValue(expression, "Fixture.Lib", "licenseDeclared"));

        // Assert: the license file is declared as a reference, found through the alias, and not concluded
        Assert.Equal(0, textExit);
        Assert.StartsWith("LicenseRef-sbommark-Fixture.Sibling-", SpdxValue(text, "Fixture.Sibling", "licenseDeclared"), StringComparison.Ordinal);
        Assert.Equal("NOASSERTION", SpdxValue(text, "Fixture.Sibling", "licenseConcluded"));

        // Assert: no statement is no license, reported, and never the license of the package
        Assert.Equal(0, noneExit);
        Assert.Contains("warning SBM3004:", noneLog, StringComparison.Ordinal);
        Assert.Equal("NOASSERTION", SpdxValue(none, "Fixture.Sibling", "licenseDeclared"));
    }

    /// <summary>
    ///     Test that <c>--project-license</c> with the decorations of the sibling (a decoration, a variable file and a
    ///     variable, percent-encoded, the decoration in a folder whose name holds a semicolon) carries the sibling's own
    ///     concluded license into the written SBOM, loaded with the sibling's variables, while the sibling without
    ///     decoration keeps its first-party conclusion and the consumer's own <c>--conclude-license</c> wins (decision
    ///     D68, 0.1.6).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ProjectLicenseDecoration_ConcludedLicenseCarried()
    {
        // Arrange: the decoration of the sibling concludes "Apache-2.0 AND <variable>" and names the sibling by a variable
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);
        Directory.CreateDirectory(folder.Combine("sibling;dir"));
        var decoration = folder.Combine("sibling;dir/sbom-decoration.yaml");
        File.WriteAllText(
            decoration,
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: \"${sibling-name}\" }\n    concluded-license: \"Apache-2.0 AND ${extra-license}\"\n");
        var variables = folder.Combine("sibling;dir/variables.json");
        File.WriteAllText(variables, "{ \"sibling-name\": \"Fixture.Sibling\", \"extra-license\": \"Zlib\" }");
        var carried = folder.Combine("carried");
        var wins = folder.Combine("wins");
        var plain = folder.Combine("plain");
        var parts = ProjectLicense("Fixture.Sibling", "Apache-2.0") +
                    "&decoration=" + Uri.EscapeDataString(decoration) +
                    "&variable-file=" + Uri.EscapeDataString(variables) +
                    "&variable=" + Uri.EscapeDataString("extra-license=OFL-1.1-RFN");

        // Act
        var carriedExit = CommandRunner.Run(GenerateCommand.Run, folder, out var carriedLog, fixture.GenerateArguments(carried, "--project-license", parts));
        var winsExit = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            fixture.GenerateArguments(
                wins,
                "--project-license",
                parts,
                "--conclude-license",
                "id=Fixture.Sibling&license=ISC&reason=" + Uri.EscapeDataString("Reviewed by the consumer.")));
        var plainExit = CommandRunner.Run(
            GenerateCommand.Run, folder, out _, fixture.GenerateArguments(plain, "--project-license", ProjectLicense("Fixture.Sibling", "Apache-2.0")));

        // Assert: the variable of the command line wins over the variable file, and the marker is written
        Assert.True(carriedExit == 0, carriedLog);
        Assert.Equal("Apache-2.0", SpdxValue(carried, "Fixture.Sibling", "licenseDeclared"));
        Assert.Equal("Apache-2.0 AND OFL-1.1-RFN", SpdxValue(carried, "Fixture.Sibling", "licenseConcluded"));
        Assert.Contains(
            "sbommark:concludedSource=sibling-decoration",
            SpdxValue(carried, "Fixture.Sibling", "comment"),
            StringComparison.Ordinal);

        // Assert: the consumer's reviewed conclusion wins, and a sibling without decoration is unchanged
        Assert.Equal(0, winsExit);
        Assert.Equal("ISC", SpdxValue(wins, "Fixture.Sibling", "licenseConcluded"));
        Assert.DoesNotContain("concludedSource", SpdxValue(wins, "Fixture.Sibling", "comment") ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(0, plainExit);
        Assert.Equal("Apache-2.0", SpdxValue(plain, "Fixture.Sibling", "licenseConcluded"));
    }

    /// <summary>
    ///     Test that the parts of <c>--project-license</c> that give the decorations of the sibling are strict: a variable
    ///     without a decoration, a variable that is not <c>name=value</c> and a repeated <c>license=</c> are argument
    ///     errors, and a decoration file that cannot be loaded ends the command with the error that names the file
    ///     (the sibling's own pack would fail on it too) and writes nothing.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ProjectLicenseDecorationInvalid_FailsAndWritesNothing()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);
        var decoration = folder.Combine("sbom-decoration.yaml");
        File.WriteAllText(decoration, "schema: sbommark-decoration/1\n");
        var broken = folder.Combine("broken.yaml");
        File.WriteAllText(broken, "overrides: [");
        var missing = folder.Combine("missing.yaml");
        var baseValue = ProjectLicense("Fixture.Sibling", "Apache-2.0");

        // Act and assert: the argument errors
        foreach (var value in new[]
                 {
                     baseValue + "&variable=" + Uri.EscapeDataString("a=b"),
                     baseValue + "&variable-file=" + Uri.EscapeDataString(decoration),
                     baseValue + "&decoration=" + Uri.EscapeDataString(decoration) + "&variable=" + Uri.EscapeDataString("no equals sign"),
                     baseValue + "&decoration=" + Uri.EscapeDataString(decoration) + "&license=MIT",
                 })
        {
            var output = folder.Combine("arg-" + Math.Abs(value.GetHashCode()));
            var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
                GenerateCommand.Run, folder, out _, fixture.GenerateArguments(output, "--project-license", value)));
            Assert.Contains("--project-license", exception.Message, StringComparison.Ordinal);
            Assert.False(Directory.Exists(output));
        }

        // Act and assert: a decoration that cannot be read or loaded is an error that names the file
        foreach (var file in new[] { missing, broken })
        {
            var output = folder.Combine("load-" + Path.GetFileNameWithoutExtension(file));
            var exitCode = CommandRunner.Run(
                GenerateCommand.Run,
                folder,
                out var log,
                fixture.GenerateArguments(output, "--project-license", baseValue + "&decoration=" + Uri.EscapeDataString(file)));
            Assert.Equal(1, exitCode);
            Assert.Contains("error SBM40", log, StringComparison.Ordinal);
            Assert.Contains(Path.GetFileName(file), log, StringComparison.Ordinal);
            Assert.False(Directory.Exists(output));
        }
    }

    /// <summary>
    ///     Test that a malformed <c>--project-license</c> value (an unknown key, a part without a value separator, a
    ///     repeated key, or an empty part) is an argument error and nothing is written.
    /// </summary>
    /// <param name="value">The option value.</param>
    [Theory]
    [InlineData("name=Fixture.Sibling&bogus=1&license=MIT")]
    [InlineData("name=Fixture.Sibling&license")]
    [InlineData("name=Fixture.Sibling&license=MIT&license=Apache-2.0")]
    [InlineData("Fixture.Sibling")]
    [InlineData("name=Fixture.Sibling&&license=MIT")]
    [InlineData("name=Fixture.Sibling&license=MIT&")]
    [InlineData("")]
    public void GenerateCommand_Run_ProjectLicenseMalformed_FailsWithArgumentError(string value)
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);
        var output = folder.Combine("out");

        // Act
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, fixture.GenerateArguments(output, "--project-license", value)));

        // Assert
        Assert.Contains("--project-license", exception.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that a <c>--project-license</c> value that parses but is not valid (no name, no license, or both a license
    ///     and a file) is rejected by the generator as an argument error and nothing is written.
    /// </summary>
    /// <param name="value">The option value.</param>
    [Theory]
    [InlineData("license=MIT")]
    [InlineData("name=Fixture.Sibling")]
    [InlineData("name=Fixture.Sibling&license=MIT&file=LICENSE.md")]
    public void GenerateCommand_Run_ProjectLicenseInvalid_FailsWithArgumentError(string value)
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path, withSibling: true);
        var output = folder.Combine("out");

        // Act
        var exception = Assert.ThrowsAny<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, fixture.GenerateArguments(output, "--project-license", value)));

        // Assert
        Assert.Contains("project license", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Reads one property of a package of the SPDX document that a run wrote.
    /// </summary>
    /// <param name="output">The output folder.</param>
    /// <param name="name">The package name.</param>
    /// <param name="property">The property name.</param>
    /// <returns>The text of the property.</returns>
    private static string? SpdxValue(string output, string name, string property)
    {
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
        return document.RootElement.GetProperty("packages").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == name)
            .GetProperty(property).GetString();
    }

    /// <summary>
    ///     Encodes a value of <c>--conclude-license</c> as the MSBuild task does.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version, or null.</param>
    /// <param name="license">The license.</param>
    /// <param name="reason">The reason.</param>
    /// <param name="declared">The declared license that was reviewed, or null.</param>
    /// <returns>The option value.</returns>
    private static string Conclusion(string id, string? version, string license, string reason, string? declared = null) =>
        "id=" + Uri.EscapeDataString(id) +
        (version == null ? string.Empty : "&version=" + Uri.EscapeDataString(version)) +
        (declared == null ? string.Empty : "&declared=" + Uri.EscapeDataString(declared)) +
        "&license=" + Uri.EscapeDataString(license) +
        "&reason=" + Uri.EscapeDataString(reason);

    /// <summary>
    ///     Test that <c>declared=</c> and a version range of <c>--conclude-license</c> reach the conclusion: it is applied
    ///     to the version inside the range while the package still declares the reviewed license (in another spelling),
    ///     and both written SBOMs record the reviewed declared license next to the reason (decision D55).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConcludeLicenseRangeAndDeclared_AppliedAndRecorded()
    {
        // Arrange: Fixture.Dep 1.2.3 declares MIT
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            fixture.GenerateArguments(
                output,
                "--conclude-license",
                Conclusion("Fixture.Dep", "[1.0.0, 2.0.0)", "Apache-2.0", "Reviewed the license file.", " mit ")));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM3046", log, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3049", log, StringComparison.Ordinal);
        using var cdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        var component = cdx.RootElement.GetProperty("components").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Fixture.Dep");
        var reviewed = component.GetProperty("properties").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "sbommark:licenseReviewedDeclared");
        Assert.Equal("MIT", reviewed.GetProperty("value").GetString());
        using var spdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
        var package = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Fixture.Dep");
        Assert.Equal("Apache-2.0", package.GetProperty("licenseConcluded").GetString());
        Assert.Contains("sbommark:licenseReviewedDeclared=MIT", package.GetProperty("comment").GetString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a <c>declared=</c> license that the package no longer declares is the warning SBM3049 (exit code 0)
    ///     and the conclusion is not applied, that a version outside the range is the warning SBM3046 that says so, and
    ///     that a declared license that is not an SPDX expression and a range that is not valid are the error SBM3048.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConcludeLicenseDeclaredChangedOrInvalid_ReportsCodes()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var changed = folder.Combine("changed");
        var outside = folder.Combine("outside");
        var invalid = folder.Combine("invalid");

        // Act
        var changedExit = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var changedLog,
            fixture.GenerateArguments(changed, "--conclude-license", Conclusion("Fixture.Dep", "[1.0.0, 2.0.0)", "MIT", "Reviewed.", "Apache-2.0")));
        var outsideExit = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var outsideLog,
            fixture.GenerateArguments(outside, "--conclude-license", Conclusion("Fixture.Dep", "[2.0.0, 3.0.0)", "MIT", "Reviewed.", "MIT")));
        var invalidExit = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var invalidLog,
            fixture.GenerateArguments(
                invalid,
                "--conclude-license", Conclusion("Fixture.Dep", null, "MIT", "Reviewed.", "NOT A LICENSE"),
                "--conclude-license", Conclusion("Fixture.Transitive", "[2.0.0, 1.0.0]", "MIT", "Reviewed.")));

        // Assert: the changed license is a warning and nothing is concluded
        Assert.Equal(0, changedExit);
        Assert.Contains("warning SBM3049:", changedLog, StringComparison.Ordinal);
        Assert.Contains("declared license changed since review: was Apache-2.0, now MIT", changedLog, StringComparison.Ordinal);
        Assert.DoesNotContain("sbommark:licenseReason", File.ReadAllText(Path.Join(changed, GenerationFixture.BaseName + ".cdx.json")), StringComparison.Ordinal);

        // Assert: a version outside the range is the stale warning
        Assert.Equal(0, outsideExit);
        Assert.Contains("warning SBM3046:", outsideLog, StringComparison.Ordinal);
        Assert.Contains("outside the reviewed version range", outsideLog, StringComparison.Ordinal);

        // Assert: invalid values are errors and nothing is written
        Assert.Equal(1, invalidExit);
        Assert.Contains("the Declared license 'NOT A LICENSE' is not an SPDX license expression", invalidLog, StringComparison.Ordinal);
        Assert.Contains("the lower bound is higher than the upper bound", invalidLog, StringComparison.Ordinal);
        Assert.False(Directory.Exists(invalid));
    }

    /// <summary>
    ///     Test that <c>--conclude-license</c> concludes the license of a dependency with the review provenance and the
    ///     reason in both written SBOMs, matching the package id ignoring letter case.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConcludeLicense_AppliedToComponent()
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
            fixture.GenerateArguments(output, "--conclude-license", Conclusion("FIXTURE.dep", "1.2.3", "MIT", "Reviewed the license file.")));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM3046", log, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM3047", log, StringComparison.Ordinal);
        var cdx = File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json"));
        Assert.Contains("\"sbommark:licenseReason\"", cdx, StringComparison.Ordinal);
        Assert.Contains("Reviewed the license file.", cdx, StringComparison.Ordinal);
        Assert.Contains("\"value\": \"review\"", cdx, StringComparison.Ordinal);
        using var spdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".spdx.json")));
        var package = spdx.RootElement.GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Fixture.Dep");
        Assert.Equal("MIT", package.GetProperty("licenseConcluded").GetString());
        Assert.Contains("Reviewed the license file.", package.GetProperty("licenseComments").GetString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a reason with <c>;</c>, <c>&amp;</c>, <c>=</c>, <c>%</c> and a line break survives the percent-encoded
    ///     argument unchanged (the line break becomes a space).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConcludeLicenseEncodedReason_RoundTrips()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out _,
            fixture.GenerateArguments(output, "--conclude-license", Conclusion("Fixture.Dep", null, "Apache-2.0 OR MIT", "Checked a;b & c=d at 100%\nof the files")));

        // Assert
        Assert.Equal(0, exitCode);
        using var cdx = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Join(output, GenerationFixture.BaseName + ".cdx.json")));
        var component = cdx.RootElement.GetProperty("components").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Fixture.Dep");
        var reason = component.GetProperty("properties").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "sbommark:licenseReason");
        Assert.Equal("Checked a;b & c=d at 100% of the files", reason.GetProperty("value").GetString());
    }

    /// <summary>
    ///     Test that a malformed <c>--conclude-license</c> value (an unknown key, a part without a value separator, a
    ///     repeated key, or an empty part from a leading, trailing or doubled <c>&amp;</c>) is an argument error and
    ///     nothing is written.
    /// </summary>
    /// <param name="value">The option value.</param>
    [Theory]
    [InlineData("id=Fixture.Dep&bogus=1&license=MIT&reason=x")]
    [InlineData("id=Fixture.Dep&license")]
    [InlineData("id=Fixture.Dep&id=Other&license=MIT&reason=x")]
    [InlineData("Fixture.Dep")]
    [InlineData("id=Fixture.Dep&&license=MIT&reason=r")]
    [InlineData("id=Fixture.Dep&license=MIT&reason=r&")]
    [InlineData("&id=Fixture.Dep&license=MIT&reason=r")]
    [InlineData("")]
    public void GenerateCommand_Run_ConcludeLicenseMalformed_FailsWithArgumentError(string value)
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, fixture.GenerateArguments(output, "--conclude-license", value)));

        // Assert
        Assert.Contains("--conclude-license", exception.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that an invalid conclusion (a missing reason, a license that is not an SPDX expression) is reported as
    ///     SBM3048 with exit code 1 and nothing is written, and that a stale version warns SBM3046 and an unused package
    ///     SBM3047 without failing.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_ConcludeLicenseInvalidStaleUnused_ReportsCodes()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var failed = folder.Combine("failed");
        var warned = folder.Combine("warned");

        // Act
        var invalid = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var invalidLog,
            fixture.GenerateArguments(
                failed,
                "--conclude-license", Conclusion("Fixture.Dep", null, "NOT A LICENSE", "x"),
                "--conclude-license", Conclusion("Fixture.Dep", "1.2.3", "MIT", string.Empty)));
        var stale = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var staleLog,
            fixture.GenerateArguments(
                warned,
                "--conclude-license", Conclusion("Fixture.Dep", "9.9.9", "MIT", "Reviewed."),
                "--conclude-license", Conclusion("Example.Missing", null, "MIT", "Reviewed.")));

        // Assert
        Assert.Equal(1, invalid);
        Assert.Contains("error SBM3048:", invalidLog, StringComparison.Ordinal);
        Assert.Contains("is not an SPDX license expression", invalidLog, StringComparison.Ordinal);
        Assert.Contains("the Reason is missing", invalidLog, StringComparison.Ordinal);
        Assert.False(Directory.Exists(failed));
        Assert.Equal(0, stale);
        Assert.Contains("warning SBM3046:", staleLog, StringComparison.Ordinal);
        Assert.Contains("warning SBM3047:", staleLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>--upstream-conformance</c> reaches the generator (decision D69): the default and <c>warn</c> print
    ///     the upstream finding as the warning SBM7308 and exit 0, <c>error</c> prints the error SBM7309 and exits 1, and
    ///     <c>ignore</c> prints the information SBM7310 (with <c>--verbose</c>, which prints each finding).
    /// </summary>
    [Theory]
    [InlineData(null, 0, "warning SBM7308:")]
    [InlineData("warn", 0, "warning SBM7308:")]
    [InlineData("WARN", 0, "warning SBM7308:")]
    [InlineData("error", 1, "error SBM7309:")]
    [InlineData("ignore", 0, "info SBM7310:")]
    public void GenerateCommand_Run_UpstreamConformance_FollowsTheSetting(string? mode, int expectedExitCode, string expectedLine)
    {
        // Arrange: Fixture.Dep embeds an SBOM that lists an npm package with no supplier
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path).WithUpstreamSbom();
        string[] extra = mode == null
            ? ["--conformance", "ntia-2021", "--verbose"]
            : ["--conformance", "ntia-2021", "--verbose", "--upstream-conformance", mode];

        // Act
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, fixture.GenerateArguments(folder.Combine("out"), extra));

        // Assert: the line of the setting, and no upstream finding under the rule code
        Assert.Equal(expectedExitCode, exitCode);
        Assert.Contains(expectedLine, log, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7001:", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a value of <c>--upstream-conformance</c> that is not <c>warn</c>, <c>error</c> or <c>ignore</c> is an
    ///     argument error.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_UpstreamConformanceInvalidValue_IsAnArgumentError()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);

        // Act / Assert
        var error = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, fixture.GenerateArguments(folder.Combine("out"), "--upstream-conformance", "maybe")));
        Assert.Contains("--upstream-conformance must be warn, error or ignore, not 'maybe'", error.Message, StringComparison.Ordinal);
    }
}
