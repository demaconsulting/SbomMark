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

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Synthetic fixtures with the shape of a firmware application that is shipped as a content-only package and whose
///     libraries come from a <c>packages.config</c> restore: the package holds flash images and scripts and no
///     dependencies in its nuspec, the <c>packages.config</c> lists the platform packages and their headers packages with
///     the framework <c>native</c> and no <c>userInstalled</c> attribute, and the packages sit in a <c>packages</c> folder
///     beside the file, as <c>nuget install -x</c> leaves them (a folder per id without the version). The names are
///     invented (Contoso).
/// </summary>
/// <remarks>
///     The platform packages hold static libraries (<c>.a</c>), and the nuspec of each has a <c>native0.0</c> group that
///     depends on its headers package; the SBOM of the arm platform package is an SPDX 2.2 document with a swid root, the
///     vendored code as <c>CONTAINS</c> and the toolchain as <c>BUILD_TOOL_OF</c>. The headers packages hold headers only.
///     The repository has a <c>.git</c> folder, so the packages folder is inside the boundary of discovery.
/// </remarks>
internal static class FirmwareScenarios
{
    /// <summary>The version of the platform packages.</summary>
    public const string Version = "1.1.0-beta.2";

    /// <summary>The id of the firmware package.</summary>
    public const string AppId = "Contoso.Firmware.App.arm";

    /// <summary>The id of the platform library for the arm toolchain.</summary>
    public const string PlatformId = "Contoso.Platform.arm";

    /// <summary>The id of the headers package of the platform library.</summary>
    public const string PlatformHeadersId = "Contoso.Platform.headers";

    /// <summary>The id of the real-time library for the arm toolchain.</summary>
    public const string RealTimeId = "Contoso.RealTime.arm";

    /// <summary>The id of the headers package of the real-time library.</summary>
    public const string RealTimeHeadersId = "Contoso.RealTime.headers";

    /// <summary>
    ///     Gets the folder of the project that has the <c>packages.config</c> (inside a repository).
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The folder, which exists.</returns>
    public static string ProjectFolder(PackageFixture fixture)
    {
        var folder = Path.Join(fixture.Root, "repo", "firmware", "iar");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(Path.Join(fixture.Root, "repo", ".git"));
        return folder;
    }

    /// <summary>
    ///     Gets the <c>packages</c> folder beside the <c>packages.config</c> file.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The folder path (it is created by the first package that is installed).</returns>
    public static string PackagesFolder(PackageFixture fixture) => Path.Join(ProjectFolder(fixture), "packages");

    /// <summary>
    ///     Writes a <c>packages.config</c> file.
    /// </summary>
    /// <param name="folder">The folder of the file.</param>
    /// <param name="entries">The package elements, as XML text.</param>
    /// <returns>The path of the file.</returns>
    public static string WritePackagesConfig(string folder, params string[] entries)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Join(folder, "packages.config");
        File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<packages>\n" + string.Concat(entries.Select(e => "  " + e + "\n")) + "</packages>\n");
        return path;
    }

    /// <summary>
    ///     Gets a <c>package</c> element of a <c>packages.config</c> file.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="framework">The target framework, or null for none.</param>
    /// <param name="attributes">More attributes, as XML text.</param>
    /// <returns>The element.</returns>
    public static string Entry(string id, string version = Version, string? framework = "native", string attributes = "") =>
        $"<package id=\"{id}\" version=\"{version}\"" + (framework == null ? string.Empty : $" targetFramework=\"{framework}\"") +
        (attributes.Length == 0 ? string.Empty : " " + attributes) + " />";

    /// <summary>
    ///     Installs a package in a <c>packages</c> folder: the nuspec, the files and the retained package.
    /// </summary>
    /// <param name="packages">The <c>packages</c> folder.</param>
    /// <param name="folderName">The name of the package folder (<c>{id}</c> or <c>{id}.{version}</c>).</param>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version in the nuspec.</param>
    /// <param name="dependencies">The <c>dependencies</c> element of the nuspec, as XML text, or empty for none.</param>
    /// <param name="files">The package files by package-relative path.</param>
    /// <param name="metadata">More nuspec metadata elements, as XML text.</param>
    /// <returns>The path of the package folder.</returns>
    public static string Install(
        string packages,
        string folderName,
        string id,
        string version,
        string dependencies,
        IDictionary<string, byte[]>? files = null,
        string metadata = "")
    {
        var folder = Path.Join(packages, folderName);
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Join(folder, id + ".nuspec"),
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata>" +
            $"<id>{id}</id><version>{version}</version><authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>{metadata}{dependencies}</metadata></package>");
        File.WriteAllBytes(Path.Join(folder, id + "." + version + ".nupkg"), PackageFixture.Text("package " + id + " " + version));
        foreach (var pair in files ?? new Dictionary<string, byte[]>())
        {
            var path = Path.Join(folder, pair.Key.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, pair.Value);
        }

        return folder;
    }

    /// <summary>
    ///     Gets a <c>dependencies</c> element with one group.
    /// </summary>
    /// <param name="framework">The target framework of the group, or null for dependencies outside any group.</param>
    /// <param name="dependencies">The dependencies as id to version range.</param>
    /// <returns>The element.</returns>
    public static string Dependencies(string? framework, IDictionary<string, string> dependencies)
    {
        var items = string.Concat(dependencies.Select(d => $"<dependency id=\"{d.Key}\" version=\"{d.Value}\" />"));
        return framework == null
            ? "<dependencies>" + items + "</dependencies>"
            : "<dependencies><group targetFramework=\"" + framework + "\">" + items + "</group></dependencies>";
    }

    /// <summary>
    ///     Installs the packages of the firmware application the way <c>nuget install -o packages -x</c> does (a folder per
    ///     id) or the way a <c>packages.config</c> restore does (<c>{id}.{version}</c>).
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="versioned">True for the folder names <c>{id}.{version}</c>.</param>
    /// <returns>The <c>packages</c> folder.</returns>
    public static string InstallPackages(PackageFixture fixture, bool versioned = false)
    {
        var packages = PackagesFolder(fixture);
        string Name(string id) => versioned ? id + "." + Version : id;
        var range = "[" + Version + ", )";
        Install(
            packages,
            Name(PlatformId),
            PlatformId,
            Version,
            Dependencies("native0.0", new Dictionary<string, string> { [PlatformHeadersId] = range }),
            new Dictionary<string, byte[]>
            {
                ["lib/native/lib/Release/Contoso.Platform.a"] = NativePackageScenarios.StaticLibrary("platform-release"),
                ["lib/native/lib/Debug/Contoso.Platform.a"] = NativePackageScenarios.StaticLibrary("platform-debug"),
                ["lib/native/linker/Contoso.Platform.icf"] = PackageFixture.Text("define symbol rom_start = 0x08000000;"),
                ["build/native/Contoso.Platform.arm.targets"] = PackageFixture.Text("<Project />"),
                ["_manifest/spdx_2.2/manifest.spdx.json"] = NativePackageScenarios.PlatformArmSbom(Version),
            });
        Install(
            packages,
            Name(PlatformHeadersId),
            PlatformHeadersId,
            Version,
            Dependencies("native0.0", new Dictionary<string, string>()),
            new Dictionary<string, byte[]>
            {
                ["include/contoso/platform.h"] = PackageFixture.Text("#pragma once\n"),
                ["README.md"] = PackageFixture.Text("# Headers\n"),
                ["_manifest/spdx_2.2/manifest.spdx.json"] = NativePackageScenarios.Spdx22(PlatformHeadersId, Version),
            });
        Install(
            packages,
            Name(RealTimeId),
            RealTimeId,
            Version,
            Dependencies("native0.0", new Dictionary<string, string> { [RealTimeHeadersId] = range }),
            new Dictionary<string, byte[]>
            {
                ["lib/native/lib/Release/Contoso.RealTime.a"] = NativePackageScenarios.StaticLibrary("realtime-release"),
            });
        Install(
            packages,
            Name(RealTimeHeadersId),
            RealTimeHeadersId,
            Version,
            Dependencies("native0.0", new Dictionary<string, string>()),
            new Dictionary<string, byte[]> { ["include/contoso/realtime.h"] = PackageFixture.Text("#pragma once\n") });
        return packages;
    }

    /// <summary>
    ///     Writes the <c>packages.config</c> of the firmware project: the three kinds of package, all with the framework
    ///     <c>native</c> and none marked as installed by a person.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The path of the file.</returns>
    public static string WriteFirmwarePackagesConfig(PackageFixture fixture) =>
        WritePackagesConfig(
            ProjectFolder(fixture),
            Entry(PlatformId),
            Entry(PlatformHeadersId),
            Entry(RealTimeId),
            Entry(RealTimeHeadersId));

    /// <summary>
    ///     Writes the firmware package: a nuspec without dependencies and the flash images and scripts as content files.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The path of the package.</returns>
    public static string FirmwarePackage(PackageFixture fixture) =>
        fixture.WriteNupkg(
            "contoso.firmware.app.arm.1.4.0.nupkg",
            PackageFixture.Nuspec(AppId, "1.4.0", "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["contentFiles/any/any/Release/app.srec"] = Encoding.UTF8.GetBytes("S0030000FC\nS9030000FC\n"),
                ["contentFiles/any/any/Debug/app.srec"] = Encoding.UTF8.GetBytes("S0030000FD\nS9030000FD\n"),
                ["contentFiles/any/any/flash-release.cmd"] = PackageFixture.Text("@echo off\n"),
                ["contentFiles/any/any/flash-debug.cmd"] = PackageFixture.Text("@echo off\n"),
                ["LICENSE.md"] = PackageFixture.Text("MIT"),
            },
            AppId + ".nuspec");

    /// <summary>
    ///     Creates the options of a run for the firmware package.
    /// </summary>
    /// <param name="package">The path of the package.</param>
    /// <param name="packagesConfig">The path of the <c>packages.config</c> file.</param>
    /// <returns>The options; the cache folders are not used.</returns>
    public static SbomGenerationOptions Options(string package, string packagesConfig) =>
        new()
        {
            PackagePath = package,
            PackagesConfigs = [packagesConfig],
            Timestamp = GenerationScenarios.Timestamp,
            Supplier = "Contoso Ltd.",
        };
}
