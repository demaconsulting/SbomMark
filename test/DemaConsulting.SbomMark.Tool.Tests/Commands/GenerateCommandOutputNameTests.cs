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
///     Unit tests for the <c>--output-name</c> option of the GenerateCommand class and its pattern class
///     <c>OutputName</c>: the fields, the literal names, and the structural check of the name (decision D79).
/// </summary>
public class GenerateCommandOutputNameTests
{
    /// <summary>
    ///     Test that the fields <c>{subject}</c>, <c>{version}</c> and <c>{format}</c> name the files of a package: the
    ///     files hold the bytes of the default names, and the default names are not written.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameFields_WritesNamedFilesWithDefaultBytes()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var plain = folder.Combine("plain");
        var named = folder.Combine("named");

        // Act: the default names, and a pattern
        var plainCode = CommandRunner.Run(GenerateCommand.Run, folder, out _, NupkgArguments(fixture, plain));
        var namedCode = CommandRunner.Run(GenerateCommand.Run, folder, out var log, NupkgArguments(fixture, named, "--output-name", "{subject}-{version}.{format}"));

        // Assert: both formats are written under the name, with the content of the default files, and nothing else
        Assert.Equal(0, plainCode);
        Assert.Equal(0, namedCode);
        Assert.Equal(
            File.ReadAllBytes(Path.Join(plain, GenerationFixture.BaseName + ".cdx.json")),
            File.ReadAllBytes(Path.Join(named, "Fixture.Lib-1.0.0.cdx.json")));
        Assert.Equal(
            File.ReadAllBytes(Path.Join(plain, GenerationFixture.BaseName + ".spdx.json")),
            File.ReadAllBytes(Path.Join(named, "Fixture.Lib-1.0.0.spdx.json")));
        Assert.Equal(2, Directory.GetFiles(named).Length);
        Assert.Contains($"Wrote {Path.Join(named, "Fixture.Lib-1.0.0.cdx.json")}", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>{rid}</c> is the runtime identifier of <c>--runtime</c> or of the <c>rid=</c> part of the first
    ///     <c>--assets</c> value that has one, and that the field names are not case sensitive.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameRuntimeField_UsesRuntimeOptionOrRidPart()
    {
        // Arrange: a folder and an assets file with the runtime target net10.0/win-x64
        using var folder = new TestFolder();
        var wrapper = GenerateCommandFolderTests.WrapperFolder(folder);
        var fixture = GenerationFixture.Create(folder.Path);
        GenerateCommandAssetsTests.AddRuntimeTarget(fixture.Assets);
        var option = folder.Combine("option");
        var part = folder.Combine("part");

        // Act: the runtime from the option, and from the part of the value
        var optionCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            GenerateCommandFolderTests.WrapperArguments(
                wrapper, "--output", option, "--assets", fixture.Assets, "--framework", "net10.0", "--runtime", "win-x64",
                "--package-folder", fixture.PackagesFolder, "--output-name", "{Subject}_{VERSION}_{rid}.{format}"));
        var partCode = CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            GenerateCommandFolderTests.WrapperArguments(
                wrapper, "--output", part, "--assets", $"{fixture.Assets};tfm=net10.0;rid=win-x64", "--format", "spdx",
                "--package-folder", fixture.PackagesFolder, "--output-name", "{rid}.{format}"));

        // Assert
        Assert.Equal(0, optionCode);
        Assert.Equal(0, partCode);
        Assert.Equal(
            ["DotnetToolWrapper_1.0.0_win-x64.cdx.json", "DotnetToolWrapper_1.0.0_win-x64.spdx.json"],
            Directory.GetFiles(option).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(["win-x64.spdx.json"], Directory.GetFiles(part).Select(Path.GetFileName));
    }

    /// <summary>
    ///     Test that a name without fields is a literal file name for one format, and that a name for several formats
    ///     needs <c>{format}</c>, with the name of a folder and an installer subject working like a package.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameLiteral_WritesThatFileForOneFormat()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var cyclonedx = folder.Combine("cyclonedx");
        var spdx = folder.Combine("spdx");

        // Act
        var cyclonedxCode = CommandRunner.Run(GenerateCommand.Run, folder, out _, NupkgArguments(fixture, cyclonedx, "--format", "cyclonedx", "--output-name", "bom.json"));
        var spdxCode = CommandRunner.Run(GenerateCommand.Run, folder, out _, NupkgArguments(fixture, spdx, "--format", "SPDX", "--output-name", "release.spdx"));

        // Assert: one file with the name as given, of the format that was asked for
        Assert.Equal(0, cyclonedxCode);
        Assert.Equal(0, spdxCode);
        Assert.Equal(["bom.json"], Directory.GetFiles(cyclonedx).Select(Path.GetFileName));
        Assert.Equal(SbomFormat.CycloneDx, SbomDocument.Load(Path.Join(cyclonedx, "bom.json")).Format);
        Assert.Equal(["release.spdx"], Directory.GetFiles(spdx).Select(Path.GetFileName));
        Assert.Equal(SbomFormat.Spdx, SbomDocument.Load(Path.Join(spdx, "release.spdx")).Format);
    }

    /// <summary>
    ///     Test that a name without <c>{format}</c> for two formats is an error with a message that says what to do, and
    ///     that it is reported before any work is done (the package does not even exist).
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameLiteralWithBothFormats_ThrowsBeforeAnyWork()
    {
        // Arrange and act: the default format is all; the package does not exist
        using var folder = new TestFolder();
        var output = folder.Combine("out");
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, "generate", "--nupkg", "missing.nupkg", "--output", output, "--output-name", "bom.json"));

        // Assert
        Assert.Equal(
            "--output-name without {format} names one file; give --format cyclonedx or --format spdx, or put {format} in the name",
            exception.Message);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that a pattern that is not one file name, or has a wrong field, is an argument error that names the
    ///     problem, before any work is done: an empty name, an unknown, unclosed or stray field, a path separator of
    ///     either platform, a name that is exactly <c>..</c> or <c>.</c>, and a rooted name.
    /// </summary>
    /// <param name="pattern">The value of <c>--output-name</c>.</param>
    /// <param name="expected">The text that the message must contain.</param>
    [Theory]
    [InlineData("", "is empty")]
    [InlineData("   ", "is empty")]
    [InlineData("{size}.{format}", "has the unknown field '{size}'")]
    [InlineData("{subject.{format}", "has the unknown field '{subject.{format}'")]
    [InlineData("{subject}{format", "has a '{' without a '}'")]
    [InlineData("a}.json", "has a '}' without a '{'")]
    [InlineData("../x.json", "has a path separator")]
    [InlineData("sub/{subject}.json", "has a path separator")]
    [InlineData("sub\\{subject}.json", "has a path separator")]
    [InlineData("{subject}\\x.json", "has a path separator")]
    [InlineData("a/../b.json", "has a path separator")]
    [InlineData("..", "is not a file name")]
    [InlineData(".", "is not a file name")]
    [InlineData("/x.json", "is a rooted path")]
    public void GenerateCommand_Run_OutputNameInvalidPattern_ThrowsArgumentException(string pattern, string expected)
    {
        // Arrange and act: the package does not exist, so only the checks before the work can fail
        using var folder = new TestFolder();
        var output = folder.Combine("out");
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            "generate", "--nupkg", "missing.nupkg", "--format", "cyclonedx", "--output", output, "--output-name", pattern));

        // Assert: the message names the option and the problem, and nothing is written
        Assert.StartsWith($"--output-name '{pattern}' ", exception.Message, StringComparison.Ordinal);
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(output));
    }

    /// <summary>
    ///     Test that a name with dots in it is a file name: <c>..</c> inside a name is not a directory, so the name is
    ///     accepted by the pattern check and written as one file of the output folder.
    /// </summary>
    /// <param name="pattern">The value of <c>--output-name</c>.</param>
    /// <param name="expected">The name of the file that is written.</param>
    [Theory]
    [InlineData("a..b.json", "a..b.json")]
    [InlineData("..a.json", "..a.json")]
    [InlineData("{subject}..{format}", "Fixture.Lib..cdx.json")]
    [InlineData(".hidden", ".hidden")]
    public void GenerateCommand_Run_OutputNameWithDotsInName_WritesOneFileOfTheFolder(string pattern, string expected)
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var code = CommandRunner.Run(
            GenerateCommand.Run, folder, out _, NupkgArguments(fixture, output, "--format", "cyclonedx", "--output-name", pattern));

        // Assert: one file with that name, and no other file or folder
        Assert.Equal(0, code);
        Assert.Equal([expected], Directory.GetFiles(output).Select(Path.GetFileName));
        Assert.Empty(Directory.GetDirectories(output));
    }

    /// <summary>
    ///     Test that a name that Windows reads as the output folder itself (a name of dots) or as another place is
    ///     rejected by the identity of the folders, not by its text, and that nothing is left in the output folder.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameReadAsAnotherPlace_RejectedByIdentity()
    {
        // Arrange: only Windows reads "..." as the folder itself
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows reads a name of dots as a folder.");
        }

        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");

        // Act
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, NupkgArguments(fixture, output, "--format", "cyclonedx", "--output-name", "...")));

        // Assert: the message says that the file would be written outside the folder, and the folder holds no file
        Assert.Contains("would be written outside the output folder", exception.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(output));
    }

    /// <summary>
    ///     Test that an existing link at the place of the file that leads out of the output folder is refused, the file
    ///     that it leads to is not changed, and that a link that leads to a file of the folder itself (also through
    ///     another link to the folder) is followed.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameOverLink_RefusedOutsideFollowedInside()
    {
        // Arrange: a file outside the output folder and a link to it, and a link to a file inside the folder
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("out");
        var elsewhere = folder.Combine("elsewhere");
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(elsewhere);
        var outside = Path.Join(elsewhere, "secret.json");
        File.WriteAllText(outside, "keep");
        RequireSymbolicLink(Path.Join(output, "out.json"), outside);
        File.WriteAllText(Path.Join(output, "real.json"), "old");
        RequireSymbolicLink(Path.Join(output, "in.json"), Path.Join(output, "real.json"));

        // Act
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, NupkgArguments(fixture, output, "--format", "cyclonedx", "--output-name", "out.json")));
        var code = CommandRunner.Run(
            GenerateCommand.Run, folder, out _, NupkgArguments(fixture, output, "--format", "cyclonedx", "--output-name", "in.json"));

        // Assert: the outside file is not written, the inside one is, and no marker file is left behind
        Assert.Contains("would be written outside the output folder", exception.Message, StringComparison.Ordinal);
        Assert.Equal("keep", File.ReadAllText(outside));
        Assert.Equal(0, code);
        Assert.Equal(SbomFormat.CycloneDx, SbomDocument.Load(Path.Join(output, "real.json")).Format);
        Assert.Equal(["in.json", "out.json", "real.json"], Directory.GetFiles(output).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Test that an output folder that is itself a link to another folder is the folder: the files are written into
    ///     the folder that the link leads to.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputFolderIsLink_WritesIntoTheLinkedFolder()
    {
        // Arrange
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var real = folder.Combine("real");
        var link = folder.Combine("link");
        Directory.CreateDirectory(real);
        RequireSymbolicLink(link, real, true);

        // Act
        var code = CommandRunner.Run(
            GenerateCommand.Run, folder, out _, NupkgArguments(fixture, link, "--format", "spdx", "--output-name", "a..b.json"));

        // Assert
        Assert.Equal(0, code);
        Assert.Equal(["a..b.json"], Directory.GetFiles(real).Select(Path.GetFileName));
    }

    /// <summary>
    ///     Test that a Windows drive path is rejected on every platform: it is rooted on Windows and has a separator
    ///     everywhere.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameDrivePath_ThrowsArgumentException()
    {
        // Arrange and act
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            "generate", "--nupkg", "missing.nupkg", "--format", "spdx", "--output-name", "C:\\x.json"));

        // Assert
        Assert.StartsWith("--output-name 'C:\\x.json' ", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>{rid}</c> without a known runtime identifier is an error that says to give <c>--runtime</c>, and
    ///     does not leave an empty part in the name.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameRuntimeFieldWithoutRuntime_ThrowsArgumentException()
    {
        // Arrange and act: an assets file without a runtime identifier
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            "generate", "--nupkg", "missing.nupkg", "--assets", "a.json;tfm=net10.0", "--output-name", "{subject}-{rid}.{format}"));

        // Assert
        Assert.Equal("--output-name uses {rid} but no runtime identifier is known; give --runtime", exception.Message);
    }

    /// <summary>
    ///     Test that <c>--output-name</c> with <c>--embed</c> and no <c>--output</c> is an error, because no file is
    ///     written that the name could apply to.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameWithEmbedAndNoOutput_ThrowsArgumentException()
    {
        // Arrange and act
        using var folder = new TestFolder();
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            "generate", "--nupkg", "missing.nupkg", "--embed", "--output-name", "{subject}.{format}"));

        // Assert
        Assert.Equal("--output-name requires --output when --embed is given, because no file is written without it", exception.Message);
    }

    /// <summary>
    ///     Test that a value of a field that holds <c>..</c> is never written as a path: a subject with <c>../../</c> has
    ///     its separators replaced and is one file of the output folder, a subject that is exactly <c>..</c> gives the
    ///     name <c>..</c> and is an error with nothing created, and a subject with a single separator gets <c>_</c>.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameHostileSubject_SanitizedInsideOutputFolderOrRejected()
    {
        // Arrange
        using var folder = new TestFolder();
        var wrapper = GenerateCommandFolderTests.WrapperFolder(folder);
        var rejected = folder.Combine("rejected");
        var sanitized = folder.Combine("sanitized");
        var dots = folder.Combine("dots");

        // Act
        var exception = Assert.Throws<ArgumentException>(() => CommandRunner.Run(
            GenerateCommand.Run, folder, out _, [.. FolderArguments(wrapper, "..", rejected, "{subject}"), "--format", "cyclonedx"]));
        var code = CommandRunner.Run(GenerateCommand.Run, folder, out _, FolderArguments(wrapper, "a/b\\c", sanitized, "{subject}.{format}"));
        var dotsCode = CommandRunner.Run(GenerateCommand.Run, folder, out _, FolderArguments(wrapper, "../../evil", dots, "{subject}.{format}"));

        // Assert: the expansion is reported with the pattern, and the other subjects are files of their folders
        Assert.Equal("--output-name '{subject}' gives the file name '..', which is not a file name", exception.Message);
        Assert.False(Directory.Exists(rejected));
        Assert.Equal(0, code);
        Assert.Equal(
            ["a_b_c.cdx.json", "a_b_c.spdx.json"],
            Directory.GetFiles(sanitized).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Empty(Directory.GetDirectories(sanitized));
        Assert.Equal(0, dotsCode);
        Assert.Equal(
            [".._.._evil.cdx.json", ".._.._evil.spdx.json"],
            Directory.GetFiles(dots).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Empty(Directory.GetDirectories(dots));
    }

    /// <summary>
    ///     Test that an embedded package with <c>--output</c> writes the named sidecar files.
    /// </summary>
    [Fact]
    public void GenerateCommand_Run_OutputNameWithEmbedAndOutput_WritesNamedSidecars()
    {
        // Arrange: the fixture package
        using var folder = new TestFolder();
        var fixture = GenerationFixture.Create(folder.Path);
        var output = folder.Combine("sidecars");

        // Act
        var code = CommandRunner.Run(
            GenerateCommand.Run, folder, out _,
            NupkgArguments(fixture, output, "--embed", "--assets", fixture.AssetsArgument, "--output-name", "sbom-{version}.{format}"));

        // Assert
        Assert.Equal(0, code);
        Assert.Equal(
            ["sbom-1.0.0.cdx.json", "sbom-1.0.0.spdx.json"],
            Directory.GetFiles(output).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Test that the values of the fields are made into file names (<c>_</c> for a separator of either platform and
    ///     for a character that a file name cannot hold), that the field names are not case sensitive, and that the
    ///     extension is that of the format.
    /// </summary>
    [Fact]
    public void GenerateCommand_OutputName_Expand_ValuesMadeIntoFileNames()
    {
        // Arrange
        var name = OutputName.Parse("{SUBJECT}@{Version}#{rid}.{Format}", 2, "linux/x64");

        // Act
        var cyclonedx = name.Expand(" My/Lib\\Core ", " 1.0.0+build\0 ", "linux/x64", SbomFormat.CycloneDx);
        var spdx = name.Expand("My.Lib", "1.0.0", "linux-x64", SbomFormat.Spdx);

        // Assert
        Assert.Equal("My_Lib_Core@1.0.0+build_#linux_x64.cdx.json", cyclonedx);
        Assert.Equal("My.Lib@1.0.0#linux-x64.spdx.json", spdx);
        Assert.Equal("cdx.json", OutputName.Extension(SbomFormat.CycloneDx));
        Assert.Equal("spdx.json", OutputName.Extension(SbomFormat.Spdx));
    }

    /// <summary>
    ///     Test that a NUL character in a pattern is rejected like any other character that a file name cannot hold, and
    ///     that a subject without a version cannot fill <c>{version}</c>.
    /// </summary>
    [Fact]
    public void GenerateCommand_OutputName_Parse_NulCharacterAndMissingVersion_Rejected()
    {
        // Act
        var nul = Assert.Throws<ArgumentException>(() => OutputName.Parse("a\0b.json", 1, null));
        var missing = Assert.Throws<ArgumentException>(() => OutputName.Parse("{version}.{format}", 2, null).Expand("Lib", null, null, SbomFormat.Spdx));

        // Assert
        Assert.Contains("contains the control character U+0000, which a file name cannot hold", nul.Message, StringComparison.Ordinal);
        Assert.Equal("--output-name uses {version} but the subject has no version", missing.Message);
    }

    /// <summary>
    ///     Builds the arguments of the generate command for the fixture package with a fixed time stamp.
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
    ///     Builds the arguments of the generate command for the wrapper folder with a subject name of the caller.
    /// </summary>
    /// <param name="wrapper">The folder.</param>
    /// <param name="subject">The subject name.</param>
    /// <param name="output">The value of <c>--output</c>.</param>
    /// <param name="pattern">The value of <c>--output-name</c>.</param>
    /// <returns>The arguments.</returns>
    private static string[] FolderArguments(string wrapper, string subject, string output, string pattern) =>
    [
        "generate", "--folder", wrapper, "--subject-name", subject, "--subject-version", "1.0.0",
        "--timestamp", GenerationFixture.Timestamp, "--output", output, "--output-name", pattern
    ];

    /// <summary>
    ///     Creates a symbolic link, or skips the test where the platform or its privileges do not allow one (in
    ///     continuous integration the test fails instead, so that the evidence cannot be skipped silently).
    /// </summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">The path that the link points to.</param>
    /// <param name="isFolder">True for a link to a folder.</param>
    internal static void RequireSymbolicLink(string link, string target, bool isFolder = false)
    {
        try
        {
            if (isFolder)
            {
                Directory.CreateSymbolicLink(link, target);
            }
            else
            {
                File.CreateSymbolicLink(link, target);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            if (IsContinuousIntegration("GITHUB_ACTIONS") || IsContinuousIntegration("CI"))
            {
                throw new InvalidOperationException("A link test cannot run in continuous integration: " + ex.Message);
            }

            Assert.Skip("The platform cannot create a symbolic link here: " + ex.Message);
        }
    }

    /// <summary>
    ///     Tests whether a continuous integration variable is set to a value other than empty, <c>false</c> or <c>0</c>.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>True when the variable marks a continuous integration run.</returns>
    private static bool IsContinuousIntegration(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value &&
        !value.Equals("false", StringComparison.OrdinalIgnoreCase) &&
        value != "0";
}
