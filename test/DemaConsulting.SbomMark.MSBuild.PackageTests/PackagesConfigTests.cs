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

using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of the hook for projects that are not SDK-style and have a <c>packages.config</c> (decision D44): a
///     stub with the shape of a Visual C++ project imports the props and targets of the extracted extension, as a
///     <c>packages.config</c> install does, and a <c>Build</c> target that copies a prebuilt binary and a prebuilt library
///     stands in for the compiler. The tests need no C++ toolchain; they prove the hook, not the behavior of Visual
///     Studio.
/// </summary>
public class PackagesConfigTests
{
    /// <summary>
    ///     The files of the native project that the test reads back.
    /// </summary>
    private static readonly string[] NativeProjectFiles = ["Native.vcxproj", "packages.config"];

    /// <summary>
    ///     The SBOM timestamp that the tests fix, so that the SBOM bytes do not depend on the clock.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     The folder of the SBOMs of the stub, which is the <c>sbommark</c> folder of its intermediate folder.
    /// </summary>
    private const string SidecarFolder = "obj/x64/Release/sbommark/";

    /// <summary>
    ///     The bytes of a prebuilt Windows binary: the start of a PE file.
    /// </summary>
    private static readonly byte[] PeBytes = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];

    /// <summary>
    ///     Proves that building the stub writes both SBOMs after <c>Build</c>, from the files of the output folder and the
    ///     packages that <c>packages.config</c> lists, into the intermediate folder and not into the output folder, and
    ///     that the extension itself is a build-time dependency.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_PackagesConfig_WritesSbomsAfterBuild()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act
        var result = Build(workspace, FixedTimestamp).Succeeded();

        // Assert: both formats are in the intermediate folder, and the output folder holds nothing but the build output
        var cyclonedxPath = workspace.PathOf(SidecarFolder + "Native.1.2.3.cdx.json");
        Assert.True(File.Exists(cyclonedxPath), "The CycloneDX SBOM is in the intermediate folder");
        Assert.True(File.Exists(workspace.PathOf(SidecarFolder + "Native.1.2.3.spdx.json")), "The SPDX SBOM is in the intermediate folder");
        Assert.Equal(["Native.exe", "imaging.dll"], [.. Directory.GetFiles(workspace.PathOf("bin/x64/Release")).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)]);
        Assert.DoesNotContain("SBM3016", result.Output, StringComparison.Ordinal);

        // Assert: the subject is the project, an application, and it contains the files that the build wrote
        using var cyclonedx = JsonDocument.Parse(File.ReadAllBytes(cyclonedxPath));
        var subject = SbomJson.Subject(cyclonedx);
        Assert.Equal("Native", SbomJson.Text(subject, "name"));
        Assert.Equal("1.2.3", SbomJson.Text(subject, "version"));
        Assert.Equal("application", SbomJson.Text(subject, "type"));
        Assert.Contains("Native.exe", SbomJson.FileNames(cyclonedx));

        // Assert: the packages of packages.config are components, and the extension is a development dependency
        Assert.NotNull(SbomJson.Find(cyclonedx, "Contoso.Platform.windows"));
        Assert.NotNull(SbomJson.Find(cyclonedx, "Contoso.Platform.headers"));
        Assert.NotNull(SbomJson.Find(cyclonedx, "Contoso.Imaging"));
        var extension = SbomJson.Find(cyclonedx, PackageTestHarness.PackageId);
        Assert.NotNull(extension);
        Assert.Equal("excluded", SbomJson.Text(extension.Value, "scope"));
        Assert.Equal("required", SbomJson.Text(SbomJson.Find(cyclonedx, "Contoso.Platform.windows")!.Value, "scope"));
    }

    /// <summary>
    ///     Proves that the evidence of <c>packages.config</c> is used: a static library of a package is recorded as
    ///     statically linked, a library that equals a file of the output as dynamically linked, and a dependency that the
    ///     nuspec lists is a component that the SBOM relates to the package.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_PackagesConfig_UsesPackageEvidence()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act
        Build(workspace, FixedTimestamp).Succeeded();

        // Assert
        using var cyclonedx = JsonDocument.Parse(File.ReadAllBytes(workspace.PathOf(SidecarFolder + "Native.1.2.3.cdx.json")));
        Assert.Equal("static", Property(SbomJson.Find(cyclonedx, "Contoso.Platform.windows")!.Value, "sbommark:linkage"));
        Assert.Equal("dynamic", Property(SbomJson.Find(cyclonedx, "Contoso.Imaging")!.Value, "sbommark:linkage"));
        Assert.Equal("payload", Property(SbomJson.Find(cyclonedx, "Contoso.Imaging")!.Value, "sbommark:linkageBasis"));
        Assert.Contains("imaging.dll", SbomJson.FileNames(cyclonedx));
        var platform = SbomJson.Text(SbomJson.Find(cyclonedx, "Contoso.Platform.windows")!.Value, "bom-ref");
        var headers = SbomJson.Text(SbomJson.Find(cyclonedx, "Contoso.Platform.headers")!.Value, "bom-ref");
        var dependency = cyclonedx.RootElement.GetProperty("dependencies").EnumerateArray().Single(d => SbomJson.Text(d, "ref") == platform);
        Assert.Contains(headers, dependency.GetProperty("dependsOn").EnumerateArray().Select(d => d.GetString()));
    }

    /// <summary>
    ///     Proves that a project without a subject version fails with SBM5013, and that the identity properties name the
    ///     subject and its kind.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_NoVersionOrNamedSubject_FailsOrUsesIdentity()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act and assert: a missing version is an error with its code
        var failed = Build(workspace, "-p:Version=");
        Assert.NotEqual(0, failed.ExitCode);
        Assert.Contains("SBM5013", failed.Output, StringComparison.Ordinal);

        // Act and assert: the properties of the subject win, and the kind follows ConfigurationType
        Build(workspace, FixedTimestamp, "-p:SbomMarkSubjectName=Contoso.Firmware.App", "-p:SbomMarkSubjectVersion=4.5.6", "-p:ConfigurationType=DynamicLibrary").Succeeded();
        using var cyclonedx = JsonDocument.Parse(File.ReadAllBytes(workspace.PathOf(SidecarFolder + "Contoso.Firmware.App.4.5.6.cdx.json")));
        Assert.Equal("Contoso.Firmware.App", SbomJson.Text(SbomJson.Subject(cyclonedx), "name"));
        Assert.Equal("library", SbomJson.Text(SbomJson.Subject(cyclonedx), "type"));
    }

    /// <summary>
    ///     Proves that <c>SbomMarkEnabled</c>, <c>GenerateSBOM</c> and <c>SbomMarkPackagesConfigSbom</c> set to false turn
    ///     the hook off, and that a project without a <c>packages.config</c> gets no SBOM.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_OptOut_WritesNothing()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act and assert: each switch leaves the build output alone
        foreach (var switchOff in new[] { "-p:SbomMarkEnabled=false", "-p:GenerateSBOM=false", "-p:SbomMarkPackagesConfigSbom=false" })
        {
            Build(workspace, switchOff).Succeeded();
            Assert.True(File.Exists(workspace.PathOf("bin/x64/Release/Native.exe")), switchOff);
            Assert.False(Directory.Exists(workspace.PathOf(SidecarFolder)), switchOff);
        }

        // Act and assert: without a packages.config the project is not described
        File.Delete(workspace.PathOf("packages.config"));
        Build(workspace).Succeeded();
        Assert.False(Directory.Exists(workspace.PathOf(SidecarFolder)), "A project without packages.config");
    }

    /// <summary>
    ///     Proves that a second build with unchanged inputs skips the hook and leaves the SBOMs alone, and that a changed
    ///     output file and an edited decoration file each regenerate them.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_Twice_SecondRunSkipped()
    {
        // Arrange
        using var workspace = PrepareStub();
        Build(workspace, FixedTimestamp).Succeeded();
        var cyclonedxPath = workspace.PathOf(SidecarFolder + "Native.1.2.3.cdx.json");
        var bytes = File.ReadAllBytes(cyclonedxPath);
        var written = File.GetLastWriteTimeUtc(cyclonedxPath);

        // Act: build again with the same inputs
        var second = Build(workspace, FixedTimestamp, "-v:n").Succeeded();

        // Assert: skipped and not rewritten
        Assert.Contains("Skipping target \"SbomMarkGeneratePackagesConfig\"", second.Output, StringComparison.Ordinal);
        Assert.Equal(written, File.GetLastWriteTimeUtc(cyclonedxPath));
        Assert.Equal(bytes, File.ReadAllBytes(cyclonedxPath));

        // Act and assert: a changed binary regenerates
        File.WriteAllBytes(workspace.PathOf("Prebuilt/Native.exe"), [.. PeBytes, 0x01]);
        var changed = Build(workspace, FixedTimestamp, "-v:n").Succeeded();
        Assert.DoesNotContain("Skipping target \"SbomMarkGeneratePackagesConfig\"", changed.Output, StringComparison.Ordinal);
        Assert.NotEqual(bytes, File.ReadAllBytes(cyclonedxPath));

        // Act and assert: a decoration file that the settings name is an input, so a change of it regenerates
        File.WriteAllText(workspace.PathOf("later.decoration.yaml"), "schema: sbommark-decoration/1\n");
        Build(workspace, FixedTimestamp, "-p:SbomMarkDecorationFile=later.decoration.yaml").Succeeded();
        var decorated = File.ReadAllBytes(cyclonedxPath);
        File.WriteAllText(
            workspace.PathOf("later.decoration.yaml"),
            "schema: sbommark-decoration/1\ncomponents:\n  - id: vendored\n    name: Contoso.Vendored\n    version: 1.0.0\n    kind: library\nrelationships:\n  - { from: subject, type: depends-on, scope: runtime, to: vendored }\n");
        var edited = Build(workspace, FixedTimestamp, "-p:SbomMarkDecorationFile=later.decoration.yaml", "-v:n").Succeeded();
        Assert.DoesNotContain("Skipping target \"SbomMarkGeneratePackagesConfig\"", edited.Output, StringComparison.Ordinal);
        Assert.NotEqual(decorated, File.ReadAllBytes(cyclonedxPath));
    }

    /// <summary>
    ///     Proves that a sidecar folder inside the folder that the SBOMs describe is refused with SBM5014, and that an
    ///     intermediate folder that is also the output folder (a single-project solution) falls back to the obj folder.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_SidecarsNeverInsidePayload()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act and assert: a named sidecar folder inside the payload is an error
        var refused = Build(workspace, "-p:SbomMarkSidecarDirectory=bin/x64/Release/sboms");
        Assert.NotEqual(0, refused.ExitCode);
        Assert.Contains("SBM5014", refused.Output, StringComparison.Ordinal);

        // Act and assert: with one folder for the output and the intermediate files, the SBOMs go to the obj folder
        Build(workspace, FixedTimestamp, "-p:IntDir=bin/x64/Release/").Succeeded();
        Assert.True(File.Exists(workspace.PathOf("obj/sbommark/Release/x64/Native.1.2.3.cdx.json")));
        Assert.Equal(2, Directory.GetFiles(workspace.PathOf("bin/x64/Release")).Length);
    }

    /// <summary>
    ///     Proves that the check for a sidecar folder inside the payload never touches a file of the user: files that
    ///     carry the name that an earlier version of the check used for its marker survive, and no marker is left behind.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_FileNamedLikeOldMarker_LeftAlone()
    {
        // Arrange: files of the user in the work folder and in a named sidecar folder
        using var workspace = PrepareStub();
        Directory.CreateDirectory(workspace.PathOf(SidecarFolder));
        Directory.CreateDirectory(workspace.PathOf("sboms"));
        var inWork = workspace.PathOf(SidecarFolder + "sbommark-work-folder.marker");
        var inSidecar = workspace.PathOf("sboms/sbommark-work-folder.marker");
        File.WriteAllText(inWork, "mine");
        File.WriteAllText(inSidecar, "mine too");

        // Act
        Build(workspace, FixedTimestamp, "-p:SbomMarkSidecarDirectory=sboms").Succeeded();

        // Assert: the files are as they were, and no other marker is left
        Assert.Equal("mine", File.ReadAllText(inWork));
        Assert.Equal("mine too", File.ReadAllText(inSidecar));
        Assert.DoesNotContain(Directory.GetFiles(workspace.PathOf(SidecarFolder), "*.marker"), file => Path.GetFileName(file) != "sbommark-work-folder.marker");
        Assert.DoesNotContain(Directory.GetFiles(workspace.PathOf("sboms"), "*.marker"), file => Path.GetFileName(file) != "sbommark-work-folder.marker");
    }

    /// <summary>
    ///     Proves that every input that selects what is described regenerates the SBOMs when it changes: a deleted payload
    ///     file, another payload folder, a named packages folder and a <c>packages.config</c> path that names an older
    ///     file, none of which touches a file that the target compares by time stamp.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_SelectionChanged_Regenerates()
    {
        // Arrange: build once, so that the next build with the same inputs is skipped
        using var workspace = PrepareStub();
        Build(workspace, FixedTimestamp).Succeeded();
        Assert.Contains("Skipping target \"SbomMarkGeneratePackagesConfig\"", Build(workspace, FixedTimestamp, "-v:n").Succeeded().Output, StringComparison.Ordinal);

        // Act and assert: a payload file that is gone (and so no file is newer than the SBOMs)
        File.Delete(workspace.PathOf("Prebuilt/imaging.dll"));
        File.Delete(workspace.PathOf("bin/x64/Release/imaging.dll"));
        AssertRegenerated(workspace);

        // Act and assert: another payload folder, whose files are older than the SBOMs
        Directory.CreateDirectory(workspace.PathOf("other"));
        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.WriteAllBytes(workspace.PathOf("other/Native.exe"), PeBytes);
        File.SetLastWriteTimeUtc(workspace.PathOf("other/Native.exe"), old);
        AssertRegenerated(workspace, "-p:SbomMarkPayloadDirectory=other");

        // Act and assert: a named packages folder
        AssertRegenerated(workspace, "-p:SbomMarkPackagesDirectory=packages");

        // Act and assert: a packages.config that is another, older file
        Directory.CreateDirectory(workspace.PathOf("older"));
        File.Copy(workspace.PathOf("packages.config"), workspace.PathOf("older/packages.config"));
        File.SetLastWriteTimeUtc(workspace.PathOf("older/packages.config"), old);
        AssertRegenerated(workspace, "-p:SbomMarkPackagesConfig=older/packages.config");
    }

    /// <summary>
    ///     Proves that the intermediate folder of the project, the last place that the SBOMs can go, is refused with
    ///     SBM5014 when it lies inside the output folder too (an output folder that is the project folder).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_ObjInsidePayload_ErrorSbm5014()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act: the output folder is the project folder, which holds obj
        var result = Build(workspace, "-p:OutDir=" + workspace.Root + Path.DirectorySeparatorChar);

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("SBM5014", result.Output, StringComparison.Ordinal);
        Assert.False(Directory.Exists(workspace.PathOf("obj/sbommark")), "Nothing is written inside the payload");
    }

    /// <summary>
    ///     Proves that the same check holds when the output folder reaches the project folder through a link, which a
    ///     comparison of the path text cannot see (macOS has <c>/var</c> for <c>/private/var</c>, Windows has junctions
    ///     and short names).
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_ObjInsidePayloadThroughLink_ErrorSbm5014()
    {
        // Arrange: a link to the project folder, as the output folder
        using var workspace = PrepareStub();
        var link = workspace.Root + "-link";
        MakeLink(link, workspace.Root);
        try
        {
            // Act
            var result = Build(workspace, "-p:OutDir=" + link + Path.DirectorySeparatorChar);

            // Assert
            Assert.NotEqual(0, result.ExitCode);
            Assert.Contains("SBM5014", result.Output, StringComparison.Ordinal);
            Assert.False(Directory.Exists(workspace.PathOf("obj/sbommark")) && Directory.GetFiles(workspace.PathOf("obj/sbommark"), "*", SearchOption.AllDirectories).Length > 0, "Nothing is generated");
        }
        finally
        {
            // Remove the link itself and never what it points to
            Directory.Delete(link, recursive: false);
        }
    }

    /// <summary>
    ///     Makes a directory link, a symbolic link where the system allows it and else a junction (Windows).
    /// </summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">The folder that it points to.</param>
    private static void MakeLink(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (OperatingSystem.IsWindows() && ex is UnauthorizedAccessException or IOException)
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { UseShellExecute = false, CreateNoWindow = true })!;
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }
    }

    /// <summary>
    ///     Proves that the subject name is identity only: the binary is attributed by <c>TargetName</c>, which is the only
    ///     assembly name that the settings pass, so the output of the project is the subject's own (no SBM3016) although
    ///     the subject has another name.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_SubjectNameDiffersFromTargetName_AttributesByTargetName()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act
        var result = Build(workspace, FixedTimestamp, "-p:SbomMarkSubjectName=Contoso.Firmware.App").Succeeded();

        // Assert: the output stem is the one assembly name, and the subject name is not one
        Assert.DoesNotContain("SBM3016", result.Output, StringComparison.Ordinal);
        var lines = File.ReadAllLines(workspace.PathOf(SidecarFolder + "settings.rsp"));
        var names = lines.Select((line, index) => (line, index)).Where(l => l.line == "--assembly-name").Select(l => lines[l.index + 1]);
        Assert.Equal(["Native"], names);
    }

    /// <summary>
    ///     Proves that the outputs of the incremental build carry the file name that the tool writes: a subject name with a
    ///     character that a file name cannot hold gives SBOM files with an underscore in its place, and a second build
    ///     with the same inputs is skipped.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_SubjectNameWithInvalidFileNameCharacter_SecondRunSkipped()
    {
        // Arrange
        using var workspace = PrepareStub();
        const string Name = "-p:SbomMarkSubjectName=Contoso/Firmware";

        // Act
        Build(workspace, FixedTimestamp, Name).Succeeded();
        var second = Build(workspace, FixedTimestamp, Name, "-v:n").Succeeded();

        // Assert
        Assert.True(File.Exists(workspace.PathOf(SidecarFolder + "Contoso_Firmware.1.2.3.cdx.json")));
        Assert.True(File.Exists(workspace.PathOf(SidecarFolder + "Contoso_Firmware.1.2.3.spdx.json")));
        Assert.Contains("Skipping target \"SbomMarkGeneratePackagesConfig\"", second.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds again with changed inputs and asserts that the SBOM generation ran and did not skip.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="arguments">More arguments.</param>
    private static void AssertRegenerated(FixtureWorkspace workspace, params string[] arguments)
    {
        var output = Build(workspace, [FixedTimestamp, "-v:n", .. arguments]).Succeeded().Output;
        Assert.DoesNotContain("Skipping target \"SbomMarkGeneratePackagesConfig\"", output, StringComparison.Ordinal);
        Assert.Contains("SBM3040", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>SbomMarkRecordBuildTools</c> records the MSBuild version and the toolset of the build as
    ///     build-time components, and records nothing by default.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_BuildNonSdkProject_RecordBuildTools_RecordsEngineAndToolset()
    {
        // Arrange
        using var workspace = PrepareStub();

        // Act and assert: nothing by default
        Build(workspace, FixedTimestamp).Succeeded();
        var cyclonedxPath = workspace.PathOf(SidecarFolder + "Native.1.2.3.cdx.json");
        using (var plain = JsonDocument.Parse(File.ReadAllBytes(cyclonedxPath)))
        {
            Assert.Null(SbomJson.Find(plain, "Microsoft Visual C++ Toolset"));
        }

        // Act and assert: opted in, the engine and the toolset are build-time components, and the change regenerates
        Build(workspace, FixedTimestamp, "-p:SbomMarkRecordBuildTools=true").Succeeded();
        using var recorded = JsonDocument.Parse(File.ReadAllBytes(cyclonedxPath));
        var toolset = SbomJson.Find(recorded, "Microsoft Visual C++ Toolset");
        Assert.NotNull(toolset);
        Assert.Equal("14.38.33130", SbomJson.Text(toolset.Value, "version"));
        Assert.Equal("excluded", SbomJson.Text(toolset.Value, "scope"));
        var engine = SbomJson.Find(recorded, "Microsoft Build Engine (MSBuild)");
        Assert.NotNull(engine);
        Assert.False(string.IsNullOrEmpty(SbomJson.Text(engine.Value, "version")));
    }

    /// <summary>
    ///     Reads a property of a CycloneDX component.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value, or null when the component has no such property.</returns>
    private static string? Property(JsonElement component, string name) =>
        component.TryGetProperty("properties", out var properties)
            ? properties.EnumerateArray().Where(p => SbomJson.Text(p, "name") == name).Select(p => SbomJson.Text(p, "value")).FirstOrDefault()
            : null;

    /// <summary>
    ///     Builds the stub with <c>dotnet msbuild</c>, as a <c>vcxproj</c> is built with MSBuild.
    /// </summary>
    /// <param name="workspace">The workspace that holds the stub.</param>
    /// <param name="arguments">More arguments, for example <c>-p:Name=Value</c>.</param>
    /// <returns>The result of the build.</returns>
    private static DotnetResult Build(FixtureWorkspace workspace, params string[] arguments) =>
        FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            ["msbuild", "Native.vcxproj", "-t:Build", "-nodeReuse:false", .. arguments]);

    /// <summary>
    ///     Prepares the stub as a restore of <c>packages.config</c> leaves it: the packed extension extracted into
    ///     <c>packages/{id}.{version}</c> next to the packages that the project uses, and the prebuilt output.
    /// </summary>
    /// <returns>The workspace.</returns>
    private static FixtureWorkspace PrepareStub()
    {
        var workspace = PackageTestHarness.Prepare("PackagesConfig");
        try
        {
            // The stub and packages.config name the version of the package under test
            var package = PackageTestHarness.FindPackage(PackageTestHarness.ResolvePackagesDir())!;
            var version = Path.GetFileNameWithoutExtension(package)[(PackageTestHarness.PackageId.Length + 1)..];
            foreach (var path in NativeProjectFiles.Select(workspace.PathOf))
            {
                File.WriteAllText(path, File.ReadAllText(path).Replace(PackageTestHarness.PackageId + ".0.0.0", PackageTestHarness.PackageId + "." + version, StringComparison.Ordinal)
                    .Replace("id=\"" + PackageTestHarness.PackageId + "\" version=\"0.0.0\"", "id=\"" + PackageTestHarness.PackageId + "\" version=\"" + version + "\"", StringComparison.Ordinal));
            }

            // The extension as a packages.config install leaves it: the package extracted, with the .nupkg kept
            var extension = workspace.PathOf("packages/" + PackageTestHarness.PackageId + "." + version);
            ZipFile.ExtractToDirectory(package, extension);
            File.Copy(package, Path.Join(extension, Path.GetFileName(package)));

            // A restore stamps the files with the time of the extraction, not with the time that the zip entries hold
            foreach (var file in Directory.GetFiles(extension, "*", SearchOption.AllDirectories))
            {
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
            }

            // The native packages: a platform package with a static library that depends on a headers package, and an
            // imaging package whose library the build copies to the output
            WritePackage(workspace, "Contoso.Platform.windows", "1.1.0", "<group targetFramework=\"native0.0\"><dependency id=\"Contoso.Platform.headers\" version=\"[1.1.0, )\" /></group>", "lib/native/lib/Release/platform.lib", Encoding.ASCII.GetBytes("!<arch>\nplatform"));
            WritePackage(workspace, "Contoso.Platform.headers", "1.1.0", "<group targetFramework=\"native0.0\" />", "include/platform.h", Encoding.ASCII.GetBytes("#pragma once"));
            WritePackage(workspace, "Contoso.Imaging", "2.0.1", string.Empty, "lib/native/imaging.dll", PeBytes);

            // The prebuilt output that the Build target of the stub copies
            Directory.CreateDirectory(workspace.PathOf("Prebuilt"));
            File.WriteAllBytes(workspace.PathOf("Prebuilt/Native.exe"), PeBytes);
            File.WriteAllBytes(workspace.PathOf("Prebuilt/imaging.dll"), PeBytes);
            return workspace;
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Installs one native package into the <c>packages</c> folder as a restore does: a folder named
    ///     <c>{id}.{version}</c> with the nuspec and one file.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="groups">The dependency groups of the nuspec, or empty for none.</param>
    /// <param name="file">The package-relative path of the file.</param>
    /// <param name="content">The content of the file.</param>
    private static void WritePackage(FixtureWorkspace workspace, string id, string version, string groups, string file, byte[] content)
    {
        var folder = workspace.PathOf($"packages/{id}.{version}");
        var path = Path.Join(folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        File.WriteAllText(
            Path.Join(folder, id + ".nuspec"),
            $"<package><metadata><id>{id}</id><version>{version}</version><authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license><dependencies>{groups}</dependencies></metadata></package>");
    }
}
