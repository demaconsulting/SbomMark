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
///     Unit tests for the separate <c>--framework</c> and <c>--runtime</c> options of the GenerateCommand class, which
///     give the target frameworks and the runtime identifier to every <c>--assets</c> value (decision D78).
/// </summary>
public class GenerateCommandAssetsTests
{
    /// <summary>
    ///     The message of the error that rejects the separate options together with the parts of an assets value.
    /// </summary>
    private const string BothForms =
        "--framework and --runtime cannot be combined with the tfm= and rid= parts of --assets; use one form";

    /// <summary>
    ///     Test that <c>--framework</c> binds the assets file exactly as <c>tfm=</c> does: the files that the two forms
    ///     write are byte-identical, and the part <c>bundled</c> still works beside the option.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FrameworkOption_WritesSameFilesAsTfmPart()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var combined = folder.Combine("combined");
        var separate = folder.Combine("separate");
        var bundled = folder.Combine("bundled");

        // Act: bind the file with the part, with the option, and with the option and the part bundled
        var combinedCode = CommandRunner.Run(GenerateCommand.Run, folder, out _, NupkgArguments(fixture, combined, "--assets", fixture.AssetsArgument));
        var separateCode = CommandRunner.Run(GenerateCommand.Run, folder, out _, NupkgArguments(fixture, separate, "--assets", fixture.Assets, "--framework", "net10.0"));
        var bundledCode = CommandRunner.Run(GenerateCommand.Run, folder, out var bundledLog, NupkgArguments(fixture, bundled, "--assets", $"{fixture.Assets};bundled", "--framework", "net10.0"));

        // Assert: both forms succeed and write identical files, and bundled is accepted with the option
        Assert.Equal(0, combinedCode);
        Assert.Equal(0, separateCode);
        Assert.Equal(0, bundledCode);
        Assert.DoesNotContain("--assets part", bundledLog);
        foreach (var name in new[] { ".cdx.json", ".spdx.json" }.Select(extension => GenerationFixture.BaseName + extension))
        {
            Assert.Equal(File.ReadAllBytes(Path.Join(combined, name)), File.ReadAllBytes(Path.Join(separate, name)));
        }
    }

    /// <summary>
    ///     Test that the target frameworks are a list in one value (separated by <c>,</c> or <c>;</c>) or one value each,
    ///     so that every form reads both targets of the assets file.
    /// </summary>
    /// <param name="values">The arguments that name the frameworks.</param>
    [Theory]
    [InlineData("--framework", "net8.0,net10.0")]
    [InlineData("--framework", "net8.0;net10.0")]
    [InlineData("--framework", " net8.0 , net10.0 ")]
    public void GenerateCommand_Run_FrameworkList_ReadsEveryTarget(params string[] values)
    {
        // Arrange: an assets file whose net10.0 target has Fixture.Dep and whose net8.0 target has Fixture.Legacy
        using var folder = new TestFolder();
        var wrapper = GenerateCommandFolderTests.WrapperFolder(folder);
        var fixture = GenerationFixture.Create(folder.Path);
        GenerateCommandFolderTests.AddNet8Target(fixture.Assets);
        var output = folder.Combine("out");

        // Act
        string[] arguments = [.. GenerateCommandFolderTests.WrapperArguments(wrapper, "--output", output, "--assets", fixture.Assets, "--package-folder", fixture.PackagesFolder), .. values];
        var exitCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, arguments);

        // Assert: the packages of both targets are listed
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM3002", log, StringComparison.Ordinal);
        AssertComponents(output, ["Fixture.Dep", "Fixture.Legacy"]);
    }

    /// <summary>
    ///     Test that a repeated <c>--framework</c> adds its frameworks, and that the frameworks apply to every
    ///     <c>--assets</c> value: two values without <c>tfm=</c> of a file with two targets would each be SBM3002.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_FrameworkRepeatedAndSeveralAssets_AppliesToEveryValue()
    {
        // Arrange: the same two-target assets file is named twice
        using var folder = new TestFolder();
        var wrapper = GenerateCommandFolderTests.WrapperFolder(folder);
        var fixture = GenerationFixture.Create(folder.Path);
        GenerateCommandFolderTests.AddNet8Target(fixture.Assets);
        var output = folder.Combine("out");

        // Act
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            GenerateCommandFolderTests.WrapperArguments(
                wrapper, "--output", output, "--assets", fixture.Assets, "--assets", fixture.Assets,
                "--package-folder", fixture.PackagesFolder, "--framework", "net8.0", "--framework", "net10.0"));

        // Assert: both values got both frameworks, so the binding is not ambiguous
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("SBM3002", log, StringComparison.Ordinal);
        AssertComponents(output, ["Fixture.Dep", "Fixture.Legacy"]);
    }

    /// <summary>
    ///     Test that <c>--runtime</c> chooses the runtime target of the assets file exactly as <c>rid=</c> does, and that
    ///     the SBOM without it does not list the package of the runtime target.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_RuntimeOption_ChoosesRuntimeTargetLikeRidPart()
    {
        // Arrange: an assets file with the targets net10.0 and net10.0/win-x64, whose runtime target has Fixture.Rid
        using var folder = new TestFolder();
        var wrapper = GenerateCommandFolderTests.WrapperFolder(folder);
        var fixture = GenerationFixture.Create(folder.Path);
        AddRuntimeTarget(fixture.Assets);
        var combined = folder.Combine("combined");
        var separate = folder.Combine("separate");
        var plain = folder.Combine("plain");

        // Act: the rid part, the option, and no runtime identifier
        var combinedCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            GenerateCommandFolderTests.WrapperArguments(wrapper, "--output", combined, "--assets", $"{fixture.Assets};tfm=net10.0;rid=win-x64", "--package-folder", fixture.PackagesFolder));
        var separateCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            GenerateCommandFolderTests.WrapperArguments(wrapper, "--output", separate, "--assets", fixture.Assets, "--framework", "net10.0", "--runtime", "win-x64", "--package-folder", fixture.PackagesFolder));
        var plainCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            GenerateCommandFolderTests.WrapperArguments(wrapper, "--output", plain, "--assets", fixture.AssetsArgument, "--package-folder", fixture.PackagesFolder));

        // Assert: the two forms write identical files that list the runtime package, and the plain call does not
        Assert.Equal(0, combinedCode);
        Assert.Equal(0, separateCode);
        Assert.Equal(0, plainCode);
        AssertComponents(separate, ["Fixture.Dep", "Fixture.Rid"]);
        Assert.Equal(
            File.ReadAllBytes(Path.Join(combined, "DotnetToolWrapper.1.0.0.cdx.json")),
            File.ReadAllBytes(Path.Join(separate, "DotnetToolWrapper.1.0.0.cdx.json")));
        Assert.DoesNotContain(
            SbomDocument.Load(Path.Join(plain, "DotnetToolWrapper.1.0.0.cdx.json")).Components,
            c => c.Name == "Fixture.Rid");
    }

    /// <summary>
    ///     Test that the separate options together with the parts of an assets value are rejected with one message,
    ///     whichever option meets whichever part.
    /// </summary>
    /// <param name="option">The separate option.</param>
    /// <param name="value">Its value.</param>
    /// <param name="part">The part of the assets value.</param>
    [Theory]
    [InlineData("--framework", "net10.0", ";tfm=net10.0")]
    [InlineData("--runtime", "win-x64", ";rid=win-x64")]
    [InlineData("--framework", "net10.0", ";rid=win-x64")]
    [InlineData("--runtime", "win-x64", ";tfm=net10.0")]
    [InlineData("--framework", "net10.0", ";tfm=")]
    public void GenerateCommand_Run_SeparateOptionsWithCombinedParts_ThrowsArgumentException(string option, string value, string part)
    {
        // Arrange and act: run the command with both forms
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, "generate", "--nupkg", "x.nupkg", "--assets", "a.json" + part, option, value));

        // Assert: the message tells to use one form
        Assert.Equal(BothForms, exception.Message);
    }

    /// <summary>
    ///     Test that one value of several that uses a part is enough to reject the separate options.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_SeparateOptionWithOneCombinedValueOfSeveral_ThrowsArgumentException()
    {
        // Arrange and act: the first value is plain, the second has a part
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            "generate", "--nupkg", "x.nupkg", "--assets", "a.json", "--assets", "b.json;tfm=net8.0", "--framework", "net10.0"));

        // Assert
        Assert.Equal(BothForms, exception.Message);
    }

    /// <summary>
    ///     Test that <c>--framework</c> or <c>--runtime</c> without <c>--assets</c> is an argument error that names it.
    /// </summary>
    /// <param name="option">The separate option.</param>
    /// <param name="value">Its value.</param>
    [Theory]
    [InlineData("--framework", "net10.0")]
    [InlineData("--runtime", "win-x64")]
    public void GenerateCommand_Run_SeparateOptionWithoutAssets_ThrowsArgumentException(string option, string value)
    {
        // Arrange and act: run the command with a package and the option, but no assets file
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, "generate", "--nupkg", "x.nupkg", option, value));

        // Assert: the message names the option and what it needs
        Assert.Equal($"{option} requires --assets <file>", exception.Message);
    }

    /// <summary>
    ///     Test that a second <c>--runtime</c>, and an empty value or list element, are argument errors.
    /// </summary>
    /// <param name="expected">The expected message.</param>
    /// <param name="options">The separate options.</param>
    [Theory]
    [InlineData("--runtime can be given only once", "--runtime", "win-x64", "--runtime", "linux-x64")]
    [InlineData("--framework requires target framework monikers, not 'net10.0,,net8.0'", "--framework", "net10.0,,net8.0")]
    [InlineData("--framework requires target framework monikers, not ' '", "--framework", " ")]
    [InlineData("--runtime requires a runtime identifier", "--runtime", " ")]
    public void GenerateCommand_Run_InvalidSeparateOptions_ThrowsArgumentException(string expected, params string[] options)
    {
        // Arrange and act: run the command with an assets file and the invalid options
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, ["generate", "--nupkg", "x.nupkg", "--assets", "a.json", .. options]));

        // Assert
        Assert.Equal(expected, exception.Message);
    }

    /// <summary>
    ///     Asserts that the CycloneDX file that a generation wrote lists components.
    /// </summary>
    /// <param name="output">The output folder.</param>
    /// <param name="names">The names that must be listed.</param>
    private static void AssertComponents(string output, string[] names)
    {
        var components = SbomDocument.Load(Path.Join(output, "DotnetToolWrapper.1.0.0.cdx.json")).Components;
        foreach (var name in names)
        {
            Assert.Contains(components, c => c.Name == name);
        }
    }

    /// <summary>
    ///     Builds the arguments of the generate command for the fixture package without an <c>--assets</c> option.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="output">The value of <c>--output</c>.</param>
    /// <param name="extra">More arguments.</param>
    /// <returns>The arguments.</returns>
    private static string[] NupkgArguments(GenerationFixture fixture, string output, params string[] extra) =>
    [
        "generate", "--nupkg", fixture.Package, "--package-folder", fixture.PackagesFolder, "--output", output,
        "--timestamp", GenerationFixture.Timestamp, .. extra
    ];

    /// <summary>
    ///     Adds the runtime target <c>net10.0/win-x64</c> to the assets file of the fixture: the packages of the
    ///     <c>net10.0</c> target and <c>Fixture.Rid</c>, which only the runtime target has.
    /// </summary>
    /// <param name="assets">The path of the assets file.</param>
    internal static void AddRuntimeTarget(string assets)
    {
        var root = JsonNode.Parse(File.ReadAllText(assets))!;
        var runtimeTarget = root["targets"]!["net10.0"]!.DeepClone();
        runtimeTarget["Fixture.Dep/1.2.3"]!["dependencies"]!["Fixture.Rid"] = "3.0.0";
        runtimeTarget["Fixture.Rid/3.0.0"] = new JsonObject { ["type"] = "package" };
        root["targets"]!["net10.0/win-x64"] = runtimeTarget;
        root["libraries"]!["Fixture.Rid/3.0.0"] = new JsonObject
        {
            ["sha512"] = "EEEE",
            ["type"] = "package",
            ["path"] = "fixture.rid/3.0.0",
            ["files"] = new JsonArray("fixture.rid.nuspec"),
        };
        File.WriteAllText(assets, root.ToJsonString(), new UTF8Encoding(false));
    }
}
