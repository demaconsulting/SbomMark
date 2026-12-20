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
using DemaConsulting.SbomMark.Tests.Generation;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     A throwaway package that SBOMs are embedded into, with the document that describes it.
/// </summary>
internal sealed class EmbedFixture : IDisposable
{
    /// <summary>
    ///     The fixture folders and files.
    /// </summary>
    private readonly PackageFixture _fixture = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="EmbedFixture"/> class with a generated package and document.
    /// </summary>
    public EmbedFixture()
        : this(null)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="EmbedFixture"/> class with a generated package and a document
    ///     whose SPDX namespace is under a namespace base.
    /// </summary>
    /// <param name="namespaceBase">The namespace base of the generation, or null for the default base.</param>
    public EmbedFixture(string? namespaceBase)
    {
        var (package, assets) = DeclaredDependencies(_fixture);
        Package = package;
        var options = Options(package, assets);
        Document = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            PackageFolders = options.PackageFolders,
            Assets = options.Assets,
            Timestamp = options.Timestamp,
            NamespaceBase = namespaceBase,
        }).Document;
    }

    /// <summary>
    ///     Gets the path of the package.
    /// </summary>
    public string Package { get; }

    /// <summary>
    ///     Gets the document that describes the package.
    /// </summary>
    public SbomDocument Document { get; }

    /// <summary>
    ///     Gets the folder of the package.
    /// </summary>
    public string Folder => Path.GetDirectoryName(Package)!;

    /// <summary>
    ///     Reads the entries of a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns>The entry bytes by entry name, in package order.</returns>
    public static List<(string Name, byte[] Content)> Entries(string package)
    {
        using var archive = ZipFile.OpenRead(package);
        var result = new List<(string, byte[])>();
        foreach (var entry in archive.Entries)
        {
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            result.Add((entry.FullName, buffer.ToArray()));
        }

        return result;
    }

    /// <summary>
    ///     Adds an entry to a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <param name="name">The entry name.</param>
    /// <param name="text">The entry text.</param>
    public static void AddEntry(string package, string name, string text)
    {
        using var archive = ZipFile.Open(package, ZipArchiveMode.Update);
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());
        writer.Write(text);
    }

    /// <summary>
    ///     Copies the package under another name.
    /// </summary>
    /// <param name="name">The file name of the copy.</param>
    /// <returns>The path of the copy.</returns>
    public string Copy(string name)
    {
        var path = Path.Join(Folder, name);
        File.Copy(Package, path);
        return path;
    }

    /// <summary>
    ///     Disposes the fixture folder.
    /// </summary>
    public void Dispose() => _fixture.Dispose();
}
