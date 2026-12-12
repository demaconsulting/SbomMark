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
///     Synthetic fixtures with the shape of native library packages that are packed by hand with <c>nuget pack</c>: no
///     assets file exists, the nuspec declares the dependencies in a <c>native0.0</c> group, the package folders hold the
///     headers package, and the SBOMs that the packages carry are SPDX 2.2 documents whose root has a swid package URL and
///     the real version of the package. The names are invented (Contoso).
/// </summary>
/// <remarks>
///     A1 is a static library for Windows (a <c>.lib</c> and a <c>.pdb</c> per configuration, a targets file) that depends
///     on its headers package. A2 is the same library for an embedded toolchain (<c>.a</c> and <c>.icf</c> files) whose
///     SBOM lists vendored third-party code with <c>CONTAINS</c> and the toolchain with <c>BUILD_TOOL_OF</c>; a firmware
///     application package depends on it. A3 is the headers-only package with an empty dependency group.
/// </remarks>
internal static class NativePackageScenarios
{
    /// <summary>The version of the packages of the scenarios.</summary>
    public const string PackageVersion = "2.0.0-beta.9";

    /// <summary>The package id of the headers package.</summary>
    public const string HeadersId = "Contoso.Platform.headers";

    /// <summary>
    ///     Gets the bytes of a static library: the <c>!&lt;arch&gt;</c> magic number followed by a name that makes the
    ///     content unique.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The bytes.</returns>
    public static byte[] StaticLibrary(string name) => Encoding.UTF8.GetBytes("!<arch>\n" + name);

    /// <summary>
    ///     Builds the nuspec of a hand-packed native package: a native dependency group with the given dependencies, or an
    ///     empty group.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="license">The license expression.</param>
    /// <param name="dependencies">The dependencies as id to version range.</param>
    /// <returns>The nuspec XML.</returns>
    public static string Nuspec(string id, string license, IDictionary<string, string>? dependencies = null)
    {
        var group = dependencies == null || dependencies.Count == 0
            ? "<group targetFramework=\"native0.0\" />"
            : "<group targetFramework=\"native0.0\">" +
              string.Concat(dependencies.Select(d => $"<dependency id=\"{d.Key}\" version=\"{d.Value}\" />")) +
              "</group>";
        return PackageFixture.Nuspec(
            id,
            PackageVersion,
            $"<authors>Contoso Ltd.</authors><description>Native platform library</description><license type=\"expression\">{license}</license><dependencies>{group}</dependencies>");
    }

    /// <summary>
    ///     Builds an SPDX 2.2 document of the shape that the Microsoft SBOM tool writes for a native package after a
    ///     workflow renamed its root: a root with a swid package URL and the real version, and NuGet as a build tool.
    /// </summary>
    /// <param name="rootName">The name of the root package.</param>
    /// <param name="rootVersion">The version of the root package.</param>
    /// <param name="extraPackages">More package objects, as JSON text (comma-separated, without a trailing comma).</param>
    /// <param name="extraRelationships">More relationship objects, as JSON text (comma-separated).</param>
    /// <returns>The document.</returns>
    public static byte[] Spdx22(string rootName, string rootVersion, string extraPackages = "", string extraRelationships = "")
    {
        static string Package(string name, string spdxId, string version, string license, string? purl) =>
            "{\"name\":\"" + name + "\",\"SPDXID\":\"" + spdxId + "\",\"downloadLocation\":\"NOASSERTION\",\"filesAnalyzed\":false," +
            "\"licenseConcluded\":\"NOASSERTION\",\"licenseDeclared\":\"" + license + "\",\"copyrightText\":\"NOASSERTION\"," +
            "\"versionInfo\":\"" + version + "\"," +
            (purl == null ? string.Empty : "\"externalRefs\":[{\"referenceCategory\":\"PACKAGE-MANAGER\",\"referenceType\":\"purl\",\"referenceLocator\":\"" + purl + "\"}],") +
            "\"supplier\":\"Organization: Contoso Ltd.\"}";

        var root = Package(
            rootName,
            "SPDXRef-RootPackage",
            rootVersion,
            "NOASSERTION",
            "pkg:swid/Contoso%20Ltd./spdx.org/" + rootName + "@" + rootVersion + "?tag_id=7d1d2f0e-3a45-4c5b-9a6e-0f1e2d3c4b5a");
        var nuget = Package("NuGet", "SPDXRef-Package-NuGet", "7.3.1.1", "NOASSERTION", "pkg:nuget/NuGet.CommandLine@7.3.1.1");
        var packages = root + "," + nuget + (extraPackages.Length == 0 ? string.Empty : "," + extraPackages);
        var relationships =
            "{\"relationshipType\":\"DESCRIBES\",\"relatedSpdxElement\":\"SPDXRef-RootPackage\",\"spdxElementId\":\"SPDXRef-DOCUMENT\"}," +
            "{\"relationshipType\":\"BUILD_TOOL_OF\",\"relatedSpdxElement\":\"SPDXRef-RootPackage\",\"spdxElementId\":\"SPDXRef-Package-NuGet\"}" +
            (extraRelationships.Length == 0 ? string.Empty : "," + extraRelationships);
        var text = "{\"spdxVersion\":\"SPDX-2.2\",\"dataLicense\":\"CC0-1.0\",\"SPDXID\":\"SPDXRef-DOCUMENT\"," +
                   "\"name\":\"" + rootName + " " + rootVersion + "\"," +
                   "\"documentNamespace\":\"https://example.org/spdxdocs/" + rootName + "/" + rootVersion + "/1\"," +
                   "\"creationInfo\":{\"created\":\"2026-01-02T03:04:05Z\",\"creators\":[\"Organization: Contoso Ltd.\",\"Tool: Example.SbomTool-1.0\"]}," +
                   "\"documentDescribes\":[\"SPDXRef-RootPackage\"],\"files\":[],\"externalDocumentRefs\":[]," +
                   "\"packages\":[" + packages + "],\"relationships\":[" + relationships + "]}";
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>
    ///     Adds the headers package to the package folder with its SBOM, the way it sits in the NuGet cache: a header, a
    ///     README, and the SPDX 2.2 document of the package.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="version">The version of the package.</param>
    /// <param name="withSbom">Whether the package carries its SBOM.</param>
    public static void AddHeadersPackage(PackageFixture fixture, string version = PackageVersion, bool withSbom = true)
    {
        var files = new Dictionary<string, byte[]>
        {
            ["include/contoso/platform.h"] = PackageFixture.Text("#pragma once\n"),
            ["README.md"] = PackageFixture.Text("# Headers\n"),
        };
        if (withSbom)
        {
            files["_manifest/spdx_2.2/manifest.spdx.json"] = Spdx22(HeadersId, version);
        }

        fixture.AddCachedPackage(HeadersId, version, "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>", files);
    }

    /// <summary>
    ///     A1: the Windows static library, packed by hand, with a <c>.lib</c> and a <c>.pdb</c> per configuration, the
    ///     targets file and a nuspec whose <c>native0.0</c> group depends on the headers package.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="range">The version range of the dependency on the headers package.</param>
    /// <returns>The path of the package.</returns>
    public static string PlatformWindows(PackageFixture fixture, string range = "[2.0.0-beta.9, )")
    {
        var payload = new Dictionary<string, byte[]>
        {
            ["build/native/Contoso.Platform.windows.targets"] = PackageFixture.Text("<Project />"),
            ["LICENSE.md"] = PackageFixture.Text("MIT"),
            ["README.md"] = PackageFixture.Text("# Platform"),
        };
        foreach (var configuration in new[] { "Debug", "DebugSim", "Release", "ReleaseSim" })
        {
            payload["lib/native/lib/" + configuration + "/Contoso.Platform.lib"] = StaticLibrary("platform-" + configuration);
            payload["lib/native/lib/" + configuration + "/Contoso.Platform.pdb"] = PackageFixture.Text("pdb " + configuration);
        }

        return fixture.WriteNupkg(
            "contoso.platform.windows." + PackageVersion + ".nupkg",
            Nuspec("Contoso.Platform.windows", "MIT", new Dictionary<string, string> { [HeadersId] = range }),
            payload,
            "Contoso.Platform.windows.nuspec");
    }

    /// <summary>
    ///     A2 (the library): the embedded variant with <c>.a</c> files per configuration and <c>.icf</c> linker scripts.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The path of the package.</returns>
    public static string PlatformArm(PackageFixture fixture)
    {
        var payload = new Dictionary<string, byte[]>
        {
            ["lib/native/lib/Release/Contoso.Platform.a"] = StaticLibrary("platform-arm-release"),
            ["lib/native/lib/Debug/Contoso.Platform.a"] = StaticLibrary("platform-arm-debug"),
            ["lib/native/linker/Contoso.Platform.icf"] = PackageFixture.Text("define symbol rom_start = 0x08000000;"),
            ["LICENSE.md"] = PackageFixture.Text("MIT"),
        };
        return fixture.WriteNupkg(
            "contoso.platform.arm." + PackageVersion + ".nupkg",
            Nuspec("Contoso.Platform.arm", "MIT", new Dictionary<string, string> { [HeadersId] = "[2.0.0-beta.9, )" }),
            payload,
            "Contoso.Platform.arm.nuspec");
    }

    /// <summary>
    ///     A2 (the SBOM that its package carries): the library is built from vendored code. The root contains the vendor
    ///     bundle, which contains two components, and the toolchain and NuGet are build tools.
    /// </summary>
    /// <param name="version">The version of the root of the document.</param>
    /// <returns>The SPDX 2.2 document of <c>Contoso.Platform.arm</c>.</returns>
    public static byte[] PlatformArmSbom(string version = PackageVersion)
    {
        const string vendor = "{\"name\":\"Vendored HAL\",\"SPDXID\":\"SPDXRef-Package-Hal\",\"downloadLocation\":\"NOASSERTION\",\"filesAnalyzed\":false," +
                              "\"licenseConcluded\":\"BSD-3-Clause\",\"licenseDeclared\":\"BSD-3-Clause\",\"copyrightText\":\"NOASSERTION\",\"versionInfo\":\"1.17.1\"," +
                              "\"externalRefs\":[{\"referenceCategory\":\"PACKAGE-MANAGER\",\"referenceType\":\"purl\",\"referenceLocator\":\"pkg:github/contoso/vendored-hal@1.17.1\"}]}," +
                              "{\"name\":\"Vendored Kernel\",\"SPDXID\":\"SPDXRef-Package-Kernel\",\"downloadLocation\":\"NOASSERTION\",\"filesAnalyzed\":false," +
                              "\"licenseConcluded\":\"MIT\",\"licenseDeclared\":\"MIT\",\"copyrightText\":\"NOASSERTION\",\"versionInfo\":\"11.2.0\"," +
                              "\"externalRefs\":[{\"referenceCategory\":\"PACKAGE-MANAGER\",\"referenceType\":\"purl\",\"referenceLocator\":\"pkg:github/contoso/vendored-kernel@11.2.0\"}]}," +
                              "{\"name\":\"Vendored Net Stack\",\"SPDXID\":\"SPDXRef-Package-Net\",\"downloadLocation\":\"NOASSERTION\",\"filesAnalyzed\":false," +
                              "\"licenseConcluded\":\"BSD-3-Clause\",\"licenseDeclared\":\"BSD-3-Clause\",\"copyrightText\":\"NOASSERTION\",\"versionInfo\":\"2.2.1\"," +
                              "\"externalRefs\":[{\"referenceCategory\":\"PACKAGE-MANAGER\",\"referenceType\":\"purl\",\"referenceLocator\":\"pkg:github/contoso/vendored-net@2.2.1\"}]}," +
                              "{\"name\":\"Example ARM Compiler\",\"SPDXID\":\"SPDXRef-Package-Compiler\",\"downloadLocation\":\"NOASSERTION\",\"filesAnalyzed\":false," +
                              "\"licenseConcluded\":\"NOASSERTION\",\"licenseDeclared\":\"NOASSERTION\",\"copyrightText\":\"NOASSERTION\",\"versionInfo\":\"9.60.2\"," +
                              "\"supplier\":\"Organization: Example Tools AB\"}";
        const string relationships =
            "{\"relationshipType\":\"CONTAINS\",\"relatedSpdxElement\":\"SPDXRef-Package-Hal\",\"spdxElementId\":\"SPDXRef-RootPackage\"}," +
            "{\"relationshipType\":\"CONTAINS\",\"relatedSpdxElement\":\"SPDXRef-Package-Kernel\",\"spdxElementId\":\"SPDXRef-Package-Hal\"}," +
            "{\"relationshipType\":\"CONTAINS\",\"relatedSpdxElement\":\"SPDXRef-Package-Net\",\"spdxElementId\":\"SPDXRef-Package-Hal\"}," +
            "{\"relationshipType\":\"BUILD_TOOL_OF\",\"relatedSpdxElement\":\"SPDXRef-RootPackage\",\"spdxElementId\":\"SPDXRef-Package-Compiler\"}";
        return Spdx22("Contoso.Platform.arm", version, vendor, relationships);
    }

    /// <summary>
    ///     A2 (the consumer): a firmware application package, packed by hand, that holds flash images and scripts and
    ///     depends on the embedded library. The library sits in the package folder with its SBOM.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The path of the firmware package.</returns>
    public static string FirmwareApp(PackageFixture fixture)
    {
        fixture.AddCachedPackage(
            "Contoso.Platform.arm",
            PackageVersion,
            "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]>
            {
                ["lib/native/lib/Release/Contoso.Platform.a"] = StaticLibrary("platform-arm-release"),
                ["_manifest/spdx_2.2/manifest.spdx.json"] = PlatformArmSbom(),
            });
        return fixture.WriteNupkg(
            "contoso.firmware.app.1.4.0.nupkg",
            PackageFixture.Nuspec(
                "Contoso.Firmware.App",
                "1.4.0",
                "<authors>Contoso Ltd.</authors><license type=\"expression\">MIT</license>",
                new Dictionary<string, string> { ["Contoso.Platform.arm"] = "[2.0.0-beta.9]" }),
            new Dictionary<string, byte[]>
            {
                ["contentFiles/any/any/Release/app.hex"] = PackageFixture.Text(":00000001FF\n"),
                ["contentFiles/any/any/flash.cmd"] = PackageFixture.Text("@echo off\n"),
            },
            "Contoso.Firmware.App.nuspec");
    }

    /// <summary>
    ///     A3: the headers-only package with an empty dependency group.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The path of the package.</returns>
    public static string HeadersOnly(PackageFixture fixture)
    {
        var payload = new Dictionary<string, byte[]>
        {
            ["include/contoso/platform.h"] = PackageFixture.Text("#pragma once\n"),
            ["include/contoso/types.h"] = PackageFixture.Text("#pragma once\n"),
            ["docs/platform.pdf"] = PackageFixture.Text("%PDF-1.7"),
            ["build/native/Contoso.Platform.headers.targets"] = PackageFixture.Text("<Project />"),
        };
        return fixture.WriteNupkg(
            "contoso.platform.headers." + PackageVersion + ".nupkg",
            Nuspec(HeadersId, "MIT"),
            payload,
            "Contoso.Platform.headers.nuspec");
    }

    /// <summary>
    ///     Creates the options of a run without an assets file, whose trusted package folder is the one of the fixture.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="package">The package path.</param>
    /// <param name="detectors">The detector names, or none for the default set.</param>
    /// <returns>The options.</returns>
    public static SbomGenerationOptions Options(PackageFixture fixture, string package, params string[] detectors) =>
        new()
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Timestamp = GenerationScenarios.Timestamp,
            Detectors = detectors,
        };
}
