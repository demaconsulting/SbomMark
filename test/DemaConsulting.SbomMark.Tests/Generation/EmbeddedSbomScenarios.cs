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

using System.Security.Cryptography;
using System.Text;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     The scenario of the embedded SBOM tests: a vendor package that SbomMark itself generated an SBOM for, and a
///     consumer package that restores the vendor package with that SBOM in its <c>_manifest/</c> folder.
/// </summary>
/// <remarks>
///     The vendor <c>Vendor.Lib 2.0.0</c> declares <c>Vendor.Core</c> (a runtime dependency, Apache-2.0), bundles the
///     native <c>Native.Zlib</c> (a runtime component that only the vendor SBOM describes, declared Zlib and concluded
///     Zlib) and uses the analyzer <c>Build.Tool</c> (build-only). The consumer restores <c>Vendor.Lib</c> and
///     <c>Vendor.Core</c>, but its copy of <c>Vendor.Core</c> says MIT and has no description.
/// </remarks>
internal static class EmbeddedSbomScenarios
{
    /// <summary>The package URL of the vendor package.</summary>
    public const string VendorPurl = "pkg:nuget/Vendor.Lib@2.0.0";

    /// <summary>The stable identity (serial number) of the CycloneDX SBOM of the vendor, derived from its package identity.</summary>
    public const string VendorCycloneDxId = "urn:uuid:060624e1-9ff0-54e7-a380-37042e3a67e9";

    /// <summary>The source entry that the CycloneDX SBOM of the vendor gives its components: no timestamp (decision D63).</summary>
    public const string VendorCycloneDxSource = VendorPurl + " cyclonedx-1.6 _manifest/cyclonedx_1.6/manifest.cdx.json " + VendorCycloneDxId;

    /// <summary>The source entry that the SPDX 2.3 SBOM of the vendor gives its components.</summary>
    public const string VendorSpdxSource = VendorPurl + " spdx-2.3 _manifest/spdx_2.3/manifest.spdx.json https://spdx.org/spdxdocs/Vendor.Lib-2.0.0-060624e1-9ff0-54e7-a380-37042e3a67e9";

    /// <summary>
    ///     Gets the bytes of the assembly of the vendor package.
    /// </summary>
    public static byte[] VendorDll => PackageFixture.Binary("vendor-dll");

    /// <summary>
    ///     Gets the bytes of the native library that the vendor package bundles.
    /// </summary>
    public static byte[] ZlibDll => PackageFixture.Binary("zlib");

    /// <summary>
    ///     Gets the SHA-512 of the vendor package as the fixture writes it into the assets file, in lowercase hex.
    /// </summary>
    public static string VendorSha512 { get; } = ComputeVendorSha512();

    /// <summary>
    ///     Computes the SHA-512 that the fixture gives the vendor package.
    /// </summary>
    /// <returns>The lowercase hex hash.</returns>
    private static string ComputeVendorSha512()
    {
        return ContentHashes.ToHex(CryptographicOperations.HashData(HashAlgorithmName.SHA512, Encoding.UTF8.GetBytes("Vendor.Lib2.0.0")));
    }

    /// <summary>
    ///     Generates the SBOM of the vendor package with SbomMark, the way a vendor embeds it.
    /// </summary>
    /// <param name="rootHash">The hash to give the root component, or null for none.</param>
    /// <param name="supplier">The supplier that the caller states for the vendor package, or null to infer it from the authors.</param>
    /// <param name="timestamp">The timestamp of the document, or null for the fixed one.</param>
    /// <returns>The document, with concluded licenses for the declared ones.</returns>
    public static SbomDocument VendorSbom(string? rootHash = null, string? supplier = null, string? timestamp = null)
    {
        using var vendor = new PackageFixture();
        vendor.AddCachedPackage("Vendor.Core", "1.0.0", "<authors>Core Authors</authors><description>Core of the vendor</description><license type=\"expression\">Apache-2.0</license>", new Dictionary<string, byte[]> { ["lib/net10.0/Vendor.Core.dll"] = PackageFixture.Binary("core") });
        vendor.AddCachedPackage("Native.Zlib", "1.3.1", "<authors>Zlib Authors</authors><license type=\"expression\">Zlib</license><projectUrl>https://zlib.net</projectUrl>", new Dictionary<string, byte[]> { ["runtimes/win-x64/native/zlib1.dll"] = ZlibDll });
        vendor.AddCachedPackage("Build.Tool", "5.0.0", "<authors>Tool Authors</authors><license type=\"expression\">MIT</license>", new Dictionary<string, byte[]> { ["analyzers/dotnet/cs/Build.Tool.dll"] = PackageFixture.Binary("tool") });
        var assets = vendor.Assets("Vendor.Lib")
            .Package("Vendor.Core", "1.0.0", ["lib/net10.0/Vendor.Core.dll"], direct: true)
            .Package("Native.Zlib", "1.3.1", ["runtimes/win-x64/native/zlib1.dll"], direct: true, suppress: true)
            .Package("Build.Tool", "5.0.0", ["analyzers/dotnet/cs/Build.Tool.dll"], direct: true, suppress: true)
            .Write();
        var package = vendor.WriteNupkg(
            "vendor.lib.2.0.0.nupkg",
            PackageFixture.Nuspec("Vendor.Lib", "2.0.0", "<authors>Vendor Inc</authors><license type=\"expression\">MIT</license>", new Dictionary<string, string> { ["Vendor.Core"] = "1.0.0" }),
            new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Vendor.Lib.dll"] = VendorDll,
                ["runtimes/win-x64/native/zlib1.dll"] = ZlibDll,
            },
            "Vendor.Lib.nuspec");
        var document = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [vendor.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = timestamp ?? GenerationScenarios.Timestamp,
            Supplier = supplier,
            ConcludeFromDeclared = true,
        }).Document;
        if (rootHash != null)
        {
            document.Model.Subject!.Hashes.Add(HashAlgorithmId.Sha512, rootHash);
        }

        return document;
    }

    /// <summary>
    ///     Creates the consumer package, which restores the vendor package, and returns the folder of the vendor
    ///     package, where the test places the embedded SBOMs.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="vendorFiles">The files of the vendor package folder; the assembly and the native library by default.</param>
    /// <param name="vendorIsPrivate">True when the vendor package is a private asset of the consumer (build-only).</param>
    /// <returns>The consumer package, its assets file and the folder of the vendor package.</returns>
    public static (string Package, string Assets, string VendorFolder) Consumer(
        PackageFixture fixture,
        IDictionary<string, byte[]>? vendorFiles = null,
        bool vendorIsPrivate = false)
    {
        const string dependencies = "<dependencies><group targetFramework=\"net10.0\"><dependency id=\"Vendor.Core\" version=\"1.0.0\" /></group></dependencies>";
        fixture.AddCachedPackage(
            "Vendor.Lib",
            "2.0.0",
            "<authors>Vendor Inc</authors><license type=\"expression\">MIT</license>" + dependencies,
            vendorFiles ?? new Dictionary<string, byte[]>
            {
                ["lib/net10.0/Vendor.Lib.dll"] = VendorDll,
                ["runtimes/win-x64/native/zlib1.dll"] = ZlibDll,
            });
        fixture.AddCachedPackage("Vendor.Core", "1.0.0", "<authors>Core Authors</authors><license type=\"expression\">MIT</license>", new Dictionary<string, byte[]> { ["lib/net10.0/Vendor.Core.dll"] = PackageFixture.Binary("core") });
        var assets = fixture.Assets("Consumer.App")
            .Package("Vendor.Lib", "2.0.0", ["lib/net10.0/Vendor.Lib.dll"], new Dictionary<string, string> { ["Vendor.Core"] = "1.0.0" }, direct: true, suppress: vendorIsPrivate)
            .Package("Vendor.Core", "1.0.0", ["lib/net10.0/Vendor.Core.dll"])
            .Write();
        var package = fixture.WriteNupkg(
            "consumer.app.1.0.0.nupkg",
            PackageFixture.Nuspec(
                "Consumer.App",
                "1.0.0",
                "<authors>Consumer Inc</authors><license type=\"expression\">MIT</license>",
                vendorIsPrivate ? null : new Dictionary<string, string> { ["Vendor.Lib"] = "2.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Consumer.App.dll"] = PackageFixture.Binary("consumer") },
            "Consumer.App.nuspec");
        return (package, assets, Path.Join(fixture.Packages, "vendor.lib", "2.0.0"));
    }

    /// <summary>
    ///     Writes an embedded SBOM into a package folder.
    /// </summary>
    /// <param name="packageFolder">The package folder.</param>
    /// <param name="relativePath">The package-relative path of the SBOM.</param>
    /// <param name="content">The bytes.</param>
    public static void Place(string packageFolder, string relativePath, byte[] content)
    {
        var path = Path.Join(packageFolder, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    /// <summary>
    ///     Writes a document into a package folder at the path that SbomMark embeds it.
    /// </summary>
    /// <param name="packageFolder">The package folder.</param>
    /// <param name="document">The document.</param>
    /// <param name="format">The format, which decides the path.</param>
    public static void Place(string packageFolder, SbomDocument document, SbomFormat format) =>
        Place(
            packageFolder,
            format == SbomFormat.CycloneDx ? "_manifest/cyclonedx_1.6/manifest.cdx.json" : "_manifest/spdx_2.3/manifest.spdx.json",
            TestSupport.Save(document, format).Bytes);

    /// <summary>
    ///     Generates the consumer SBOM.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="package">The consumer package.</param>
    /// <param name="assets">The assets file.</param>
    /// <param name="detectors">The detector names, or none for the default.</param>
    /// <returns>The result.</returns>
    public static SbomGenerationResult Generate(PackageFixture fixture, string package, string assets, params string[] detectors) =>
        Generate(fixture, package, assets, null, detectors);

    /// <summary>
    ///     Generates the consumer SBOM with a decoration.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="package">The consumer package.</param>
    /// <param name="assets">The assets file.</param>
    /// <param name="decoration">The decoration, or null for none.</param>
    /// <param name="detectors">The detector names, or none for the default.</param>
    /// <returns>The result.</returns>
    public static SbomGenerationResult Generate(PackageFixture fixture, string package, string assets, SbomDecoration? decoration, params string[] detectors) =>
        SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = GenerationScenarios.Timestamp,
            Detectors = detectors,
            Decoration = decoration,
        });

    /// <summary>
    ///     Reads a fixture file of the embedded SBOM tests.
    /// </summary>
    /// <param name="name">The file name in <c>Fixtures/Embedded</c>.</param>
    /// <returns>The bytes.</returns>
    public static byte[] FixtureFile(string name) => File.ReadAllBytes(TestSupport.Fixture("Embedded", name));
}
