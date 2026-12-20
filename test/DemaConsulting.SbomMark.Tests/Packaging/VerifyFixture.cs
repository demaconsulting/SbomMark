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
using System.Text;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Packaging;

/// <summary>
///     A package that embeds its SBOMs, with helpers that tamper with it the way a verification must notice.
/// </summary>
internal sealed class VerifyFixture : IDisposable
{
    /// <summary>
    ///     The package fixture whose package the SBOMs describe.
    /// </summary>
    private readonly EmbedFixture _fixture;

    /// <summary>
    ///     Initializes a new instance of the <see cref="VerifyFixture"/> class: the package gets both SBOMs embedded.
    /// </summary>
    public VerifyFixture()
        : this(null)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="VerifyFixture"/> class: the package gets both SBOMs embedded,
    ///     generated under a namespace base.
    /// </summary>
    /// <param name="namespaceBase">The namespace base of the generation, or null for the default base.</param>
    public VerifyFixture(string? namespaceBase)
    {
        _fixture = new EmbedFixture(namespaceBase);
        NupkgSbom.Embed(_fixture.Package, _fixture.Document, new SbomEmbedOptions());
    }

    /// <summary>
    ///     Gets the path of the package.
    /// </summary>
    public string Package => _fixture.Package;

    /// <summary>
    ///     Gets the document that was embedded.
    /// </summary>
    public SbomDocument Document => _fixture.Document;

    /// <summary>
    ///     Gets the folder of the package.
    /// </summary>
    public string Folder => _fixture.Folder;

    /// <summary>
    ///     Gets the names of the payload entries of the package: not the OPC parts and not the embedded SBOMs.
    /// </summary>
    public IReadOnlyList<string> PayloadNames
    {
        get
        {
            using var archive = ZipFile.OpenRead(Package);
            return
            [
                .. archive.Entries
                    .Select(e => e.FullName)
                    .Where(n => !n.EndsWith('/') &&
                                !n.StartsWith("_manifest/", StringComparison.Ordinal) &&
                                !n.StartsWith("_rels/", StringComparison.Ordinal) &&
                                !n.StartsWith("package/", StringComparison.Ordinal) &&
                                n != "[Content_Types].xml"),
            ];
        }
    }

    /// <summary>
    ///     Gets the name of a payload entry that is not the nuspec.
    /// </summary>
    public string SomePayloadFile => PayloadNames.First(n => !n.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Replaces the content of an entry.
    /// </summary>
    /// <param name="name">The entry name.</param>
    /// <param name="content">The new content.</param>
    public void Replace(string name, byte[] content)
    {
        using var archive = ZipFile.Open(Package, ZipArchiveMode.Update);
        archive.GetEntry(name)!.Delete();
        using var stream = archive.CreateEntry(name).Open();
        stream.Write(content, 0, content.Length);
    }

    /// <summary>
    ///     Removes an entry.
    /// </summary>
    /// <param name="name">The entry name.</param>
    public void Remove(string name)
    {
        using var archive = ZipFile.Open(Package, ZipArchiveMode.Update);
        archive.GetEntry(name)!.Delete();
    }

    /// <summary>
    ///     Adds an entry.
    /// </summary>
    /// <param name="name">The entry name.</param>
    /// <param name="text">The entry text.</param>
    public void Add(string name, string text) => EmbedFixture.AddEntry(Package, name, text);

    /// <summary>
    ///     Marks the package as signed by adding a signature entry.
    /// </summary>
    public void MarkSigned() => Add(".signature.p7s", "not a real signature");

    /// <summary>
    ///     Computes the SHA-512 of the package file.
    /// </summary>
    /// <returns>The lowercase hexadecimal hash.</returns>
    public string PackageSha512()
    {
        return ContentHashes.ToHex(CryptographicOperations.HashData(HashAlgorithmName.SHA512, File.ReadAllBytes(Package)));
    }

    /// <summary>
    ///     Reads the text of an entry.
    /// </summary>
    /// <param name="name">The entry name.</param>
    /// <returns>The text.</returns>
    public string ReadText(string name)
    {
        using var archive = ZipFile.OpenRead(Package);
        using var reader = new StreamReader(archive.GetEntry(name)!.Open(), new UTF8Encoding(false));
        return reader.ReadToEnd();
    }

    /// <summary>
    ///     Disposes the fixture.
    /// </summary>
    public void Dispose() => _fixture.Dispose();
}
