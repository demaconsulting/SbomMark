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
using DemaConsulting.SbomMark.Fuzz.Targets;
using static DemaConsulting.SbomMark.Fuzz.Seeds.SeedGenerator;

namespace DemaConsulting.SbomMark.Fuzz.Seeds;

/// <summary>
///     Creates the seeds of the package targets (<c>nupkg</c> and <c>generate</c>): small <c>.nupkg</c> archives built
///     in memory, valid ones and damaged ones.
/// </summary>
/// <remarks>
///     The package with embedded SBOMs is generated and embedded with SbomMark itself, so it matches the current
///     embedding layout. Every archive is a few kilobytes.
/// </remarks>
internal static class PackageSeeds
{
    /// <summary>The nuspec of the seed packages.</summary>
    private static readonly string PackageNuspec = FixedInputs.Nuspec(
        "Fuzz.Pkg",
        "1.0.0",
        "<authors>Fuzz Authors</authors><description>A package</description><license type=\"expression\">MIT</license>" +
        "<projectUrl>https://example.com/fuzz</projectUrl><repository type=\"git\" url=\"https://github.com/fuzz/pkg\" />" +
        "<dependencies><group targetFramework=\"net10.0\"><dependency id=\"Fuzz.Dep\" version=\"[1.0.0, )\" /></group></dependencies>");

    /// <summary>
    ///     Creates every package seed, each for both package targets.
    /// </summary>
    /// <returns>The seeds.</returns>
    internal static IEnumerable<Seed> All()
    {
        var plain = Package(Payload());
        var packages = new List<(string Name, byte[] Data)>
        {
            ("plain", plain),
            ("embedded", Embedded(plain)),
            ("license-file", Package(new Dictionary<string, byte[]>
            {
                ["Fuzz.Pkg.nuspec"] = Text(FixedInputs.Nuspec("Fuzz.Pkg", "1.0.0", "<license type=\"file\">LICENSE.txt</license>")),
                ["LICENSE.txt"] = Text("Fuzz license text\r\n"),
                ["lib/net10.0/Fuzz.Pkg.dll"] = FixedInputs.Binary
            })),
            ("foreign-manifest", Package(new Dictionary<string, byte[]>(Payload())
            {
                ["_manifest/spdx_2.2/manifest.spdx.json"] = Text(MinimalSpdx22),
                ["_manifest/vendor/a/b/other.cdx.json"] = Text("""{"bomFormat":"CycloneDX","specVersion":"1.5","version":1}""")
            })),
            ("signed", Package(new Dictionary<string, byte[]>(Payload()) { [".signature.p7s"] = [0x30, 0x82, 0x01, 0x00, 0x06, 0x09] })),
            ("unsafe-paths", Package(new Dictionary<string, byte[]>
            {
                ["Fuzz.Pkg.nuspec"] = Text(PackageNuspec),
                ["../evil.dll"] = FixedInputs.Binary,
                ["/abs.dll"] = FixedInputs.Binary,
                ["C:/drive.dll"] = FixedInputs.Binary,
                ["lib/A.dll"] = FixedInputs.Binary,
                ["lib/a.dll"] = FixedInputs.Binary,
                ["ctl\u0001.txt"] = Text("x")
            })),
            ("no-nuspec", Package(new Dictionary<string, byte[]> { ["lib/net10.0/Lone.dll"] = FixedInputs.Binary })),
            ("stored", Package(Payload(), CompressionLevel.NoCompression)),
            ("truncated", plain[..(plain.Length / 2)]),
            ("not-a-zip", Text("PK\u0003\u0004 not really a zip"))
        };

        foreach (var (name, data) in packages)
        {
            yield return new Seed(Known("nupkg"), name, data);
            yield return new Seed(Known("generate"), name, data);
        }

        // The namespace bases of the extraction (decision D72): one embedded under a base, and the base that the
        // package target gives the extraction in the archive comment (blank, valid with a trailing slash, invalid)
        var embedded = packages[1].Data;
        yield return new Seed(Known("nupkg"), "embedded-namespace-base", Embedded(plain, "https://example.com/fuzz/sbom"));
        yield return new Seed(Known("nupkg"), "extract-blank-base", WithComment(embedded, "   "));
        yield return new Seed(Known("nupkg"), "extract-trailing-slash-base", WithComment(embedded, " https://example.com/releases/2.0.0/ "));
        yield return new Seed(Known("nupkg"), "extract-file-base", WithComment(embedded, "file:///tmp/sbom"));
        yield return new Seed(Known("nupkg"), "extract-query-base", WithComment(embedded, "https://example.com/sbom?release=1"));

        // More other SBOMs than the read limit of one package (decision D73): refused before any is read
        var many = new Dictionary<string, byte[]>(Payload());
        for (var i = 0; i <= 32; i++)
        {
            many[$"_manifest/vendor/{i:D2}.cdx.json"] = Text("""{"bomFormat":"CycloneDX","specVersion":"1.6","version":1}""");
        }

        yield return new Seed(Known("nupkg"), "many-manifest-sboms", Package(many));
    }

    /// <summary>
    ///     Gives an archive without a comment the comment that the package target reads as the namespace base of the
    ///     extraction.
    /// </summary>
    /// <param name="archive">The archive bytes, which end with an end of central directory record without a comment.</param>
    /// <param name="comment">The comment, shorter than 256 bytes in UTF-8.</param>
    /// <returns>The archive bytes with the comment.</returns>
    private static byte[] WithComment(byte[] archive, string comment)
    {
        var text = Text(comment);
        var result = new byte[archive.Length + text.Length];
        archive.CopyTo(result, 0);
        text.CopyTo(result, archive.Length);
        result[archive.Length - 2] = (byte)text.Length;
        return result;
    }

    /// <summary>
    ///     A minimal SPDX 2.2 SBOM, as another tool would embed it.
    /// </summary>
    private const string MinimalSpdx22 =
        """{"spdxVersion":"SPDX-2.2","SPDXID":"SPDXRef-DOCUMENT","name":"Fuzz.Pkg","dataLicense":"CC0-1.0","documentNamespace":"https://example.com/fuzz","creationInfo":{"created":"2026-01-01T00:00:00Z","creators":["Tool: other"]},"packages":[{"SPDXID":"SPDXRef-Root","name":"Fuzz.Pkg","versionInfo":"1.0.0","downloadLocation":"NOASSERTION","licenseConcluded":"MIT","licenseDeclared":"MIT","copyrightText":"NOASSERTION"}],"files":[{"SPDXID":"SPDXRef-File","fileName":"./lib/net10.0/Fuzz.Pkg.dll","checksums":[{"algorithm":"SHA256","checksumValue":"00"}]}],"relationships":[{"spdxElementId":"SPDXRef-DOCUMENT","relationshipType":"DESCRIBES","relatedSpdxElement":"SPDXRef-Root"}]}""";

    /// <summary>
    ///     Creates the payload of the plain seed package: the nuspec, an assembly, and a text file.
    /// </summary>
    /// <returns>The entries by name.</returns>
    private static Dictionary<string, byte[]> Payload() => new(StringComparer.Ordinal)
    {
        ["Fuzz.Pkg.nuspec"] = Text(PackageNuspec),
        ["lib/net10.0/Fuzz.Pkg.dll"] = FixedInputs.Binary,
        ["README.md"] = Text("# Fuzz.Pkg\n")
    };

    /// <summary>
    ///     Builds a package archive with the OPC parts that a packer writes and the given entries.
    /// </summary>
    /// <param name="entries">The entries by name.</param>
    /// <param name="level">The compression level.</param>
    /// <returns>The archive bytes.</returns>
    private static byte[] Package(IDictionary<string, byte[]> entries, CompressionLevel level = CompressionLevel.Optimal)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            var all = new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                ["[Content_Types].xml"] = Text("<Types />"),
                ["_rels/.rels"] = Text("<Relationships />"),
                ["package/services/metadata/core-properties/x.psmdcp"] = Text("<coreProperties />")
            };
            foreach (var pair in entries)
            {
                all[pair.Key] = pair.Value;
            }

            foreach (var pair in all)
            {
                var entry = archive.CreateEntry(pair.Key, level);
                entry.LastWriteTime = new DateTimeOffset(2026, 1, 2, 3, 4, 6, TimeSpan.Zero);
                using var content = entry.Open();
                content.Write(pair.Value);
            }
        }

        return stream.ToArray();
    }

    /// <summary>
    ///     Generates the SBOM of a package and embeds it with its notices, as the MSBuild extension does after packing.
    /// </summary>
    /// <param name="package">The archive bytes.</param>
    /// <param name="namespaceBase">The namespace base of the generation, or null for the default.</param>
    /// <returns>The bytes of the package with its embedded SBOMs.</returns>
    private static byte[] Embedded(byte[] package, string? namespaceBase = null)
    {
        using var scratch = new FuzzScratch();
        var path = scratch.Write("fuzz.pkg.1.0.0.nupkg", package);
        var result = SbomGenerator.Generate(new SbomGenerationOptions { PackagePath = path, Timestamp = FixedInputs.Timestamp, NamespaceBase = namespaceBase });
        NupkgSbom.Embed(path, result.Document, new SbomEmbedOptions { Notices = new SbomNoticesOptions() });
        return File.ReadAllBytes(path);
    }

    /// <summary>
    ///     Encodes text as UTF-8 without a byte order mark.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Text(string text) => new UTF8Encoding(false).GetBytes(text);
}
