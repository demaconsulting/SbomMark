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
    /// <returns>The fixture; its package now embeds the SBOMs.</returns>
    public static GenerationFixture EmbeddedPackage(TestFolder folder)
    {
        var fixture = GenerationFixture.Create(folder.Path);
        var exitCode = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--nupkg", fixture.Package, "--assets", fixture.AssetsArgument, "--timestamp", GenerationFixture.Timestamp, "--embed");
        Assert.True(exitCode == 0, log);
        return fixture;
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
        using var sha512 = SHA512.Create();
        return Convert.ToHexString(sha512.ComputeHash(File.ReadAllBytes(path))).ToLowerInvariant();
    }
}
