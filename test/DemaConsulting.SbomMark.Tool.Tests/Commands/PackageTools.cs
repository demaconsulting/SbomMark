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
using System.Security.Cryptography;
using System.Text.Json;
using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Helpers of the verify and extract tests: a package that embeds its SBOMs, and ways to tamper with it.
/// </summary>
internal static class PackageTools
{
    /// <summary>
    ///     Creates the fixture package and embeds its SBOMs with the <c>generate</c> command.
    /// </summary>
    /// <param name="folder">The folder that holds the fixture.</param>
    /// <param name="generateOptions">More options of the <c>generate</c> command, such as <c>--namespace-base</c>.</param>
    /// <returns>The fixture; its package now embeds the SBOMs.</returns>
    public static GenerationFixture EmbeddedPackage(TestFolder folder, params string[] generateOptions)
    {
        var fixture = GenerationFixture.Create(folder.Path);
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            ["generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--timestamp", GenerationFixture.Timestamp, "--embed", .. generateOptions]);
        Assert.True(exitCode == 0, log);
        return fixture;
    }

    /// <summary>
    ///     Reads the namespace of an SPDX file.
    /// </summary>
    /// <param name="path">The path of the SPDX JSON file.</param>
    /// <returns>The value of <c>documentNamespace</c>.</returns>
    public static string SpdxNamespaceOf(string path) => SpdxNamespaceOfText(File.ReadAllText(path));

    /// <summary>
    ///     Reads the namespace of the SPDX document that a package embeds.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns>The value of <c>documentNamespace</c>.</returns>
    public static string EmbeddedSpdxNamespaceOf(string package)
    {
        using var archive = ZipFile.OpenRead(package);
        using var reader = new StreamReader(archive.GetEntry("_manifest/spdx_2.3/manifest.spdx.json")!.Open());
        return SpdxNamespaceOfText(reader.ReadToEnd());
    }

    /// <summary>
    ///     Reads the namespace of SPDX JSON text.
    /// </summary>
    /// <param name="json">The SPDX JSON text.</param>
    /// <returns>The value of <c>documentNamespace</c>.</returns>
    private static string SpdxNamespaceOfText(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("documentNamespace").GetString()!;
    }

    /// <summary>
    ///     Adds an entry to a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <param name="name">The entry name.</param>
    /// <param name="content">The entry content.</param>
    public static void AddEntry(string package, string name, byte[] content)
    {
        using var archive = ZipFile.Open(package, ZipArchiveMode.Update);
        using var stream = archive.CreateEntry(name).Open();
        stream.Write(content, 0, content.Length);
    }

    /// <summary>
    ///     Replaces the content of an entry of a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <param name="name">The entry name.</param>
    /// <param name="content">The new content.</param>
    public static void ReplaceEntry(string package, string name, byte[] content)
    {
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Update))
        {
            archive.GetEntry(name)!.Delete();
        }

        AddEntry(package, name, content);
    }

    /// <summary>
    ///     Computes the SHA-512 of a file.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns>The lowercase hexadecimal hash.</returns>
    public static string Sha512Of(string path)
    {
        return Convert.ToHexString(SHA512.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    }
}
