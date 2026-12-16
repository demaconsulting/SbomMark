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
///     Synthetic SBOMs of another tool, with the shape of the manifest that sits next to vendored code: an SPDX 2.3
///     document whose root is a vendor bundle (the invented <c>VendorSdk</c>) that contains an RTOS and a TCP/IP stack,
///     and a flasher that is a build tool of the bundle. The names are invented.
/// </summary>
internal static class InputSbomScenarios
{
    /// <summary>The version of the vendor bundle.</summary>
    public const string VendorVersion = "1.17.1";

    /// <summary>The file name of the vendor SBOM, which the provenance records.</summary>
    public const string VendorFileName = "vendor-sdk.manifest.spdx.json";

    /// <summary>The provenance entry that the components of the vendor SBOM record.</summary>
    public const string VendorSource = VendorFileName + " spdx-2.3 " + VendorFileName + " https://example.org/spdxdocs/vendor/1";

    /// <summary>
    ///     Builds an SPDX 2.3 package object.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="spdxId">The SPDX identifier.</param>
    /// <param name="version">The version.</param>
    /// <param name="license">The declared license.</param>
    /// <param name="purl">The package URL, or null.</param>
    /// <returns>The JSON text.</returns>
    public static string Package(string name, string spdxId, string version, string license, string? purl) =>
        "{\"name\":\"" + name + "\",\"SPDXID\":\"" + spdxId + "\",\"downloadLocation\":\"NOASSERTION\",\"filesAnalyzed\":false," +
        "\"licenseConcluded\":\"" + license + "\",\"licenseDeclared\":\"" + license + "\",\"copyrightText\":\"NOASSERTION\"," +
        "\"versionInfo\":\"" + version + "\"," +
        (purl == null ? string.Empty : "\"externalRefs\":[{\"referenceCategory\":\"PACKAGE-MANAGER\",\"referenceType\":\"purl\",\"referenceLocator\":\"" + purl + "\"}],") +
        "\"supplier\":\"Organization: Contoso Ltd.\"}";

    /// <summary>
    ///     Builds a relationship object.
    /// </summary>
    /// <param name="from">The SPDX identifier of the source.</param>
    /// <param name="type">The relationship type.</param>
    /// <param name="to">The SPDX identifier of the target.</param>
    /// <returns>The JSON text.</returns>
    public static string Relationship(string from, string type, string to) =>
        "{\"spdxElementId\":\"" + from + "\",\"relationshipType\":\"" + type + "\",\"relatedSpdxElement\":\"" + to + "\"}";

    /// <summary>
    ///     Builds an SPDX 2.3 document.
    /// </summary>
    /// <param name="packages">The package objects; the first is the root.</param>
    /// <param name="relationships">The relationship objects, without the DESCRIBES of the root.</param>
    /// <param name="describes">The SPDX identifiers that the document describes; the root by default.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Document(IReadOnlyList<string> packages, IReadOnlyList<string> relationships, params string[] describes)
    {
        var described = describes.Length == 0 ? ["SPDXRef-Root"] : describes;
        var all = described.Select(d => Relationship("SPDXRef-DOCUMENT", "DESCRIBES", d)).Concat(relationships);
        var text = "{\"spdxVersion\":\"SPDX-2.3\",\"dataLicense\":\"CC0-1.0\",\"SPDXID\":\"SPDXRef-DOCUMENT\"," +
                   "\"name\":\"vendor\",\"documentNamespace\":\"https://example.org/spdxdocs/vendor/1\"," +
                   "\"creationInfo\":{\"created\":\"2026-01-02T03:04:05Z\",\"creators\":[\"Organization: Contoso Ltd.\",\"Tool: Example.SbomTool-1.0\"]}," +
                   "\"packages\":[" + string.Join(",", packages) + "],\"relationships\":[" + string.Join(",", all) + "]}";
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>
    ///     Builds the SBOM of the vendor bundle: the root contains an RTOS and a TCP/IP stack, and a flasher is a build
    ///     tool of the bundle.
    /// </summary>
    /// <returns>The SPDX 2.3 document.</returns>
    public static byte[] VendorSdk() =>
        Document(
            [
                Package("VendorSdk", "SPDXRef-Root", VendorVersion, "BSD-3-Clause", "pkg:generic/vendor-sdk@" + VendorVersion),
                Package("Vendored RTOS", "SPDXRef-Rtos", "11.2.0", "MIT", "pkg:github/contoso/vendored-rtos@11.2.0"),
                Package("Vendored TCP-IP Stack", "SPDXRef-Net", "2.2.1", "BSD-3-Clause", "pkg:github/contoso/vendored-net@2.2.1"),
                Package("Example Flasher", "SPDXRef-Flasher", "3.0.0", "MIT", "pkg:generic/example-flasher@3.0.0"),
            ],
            [
                Relationship("SPDXRef-Root", "CONTAINS", "SPDXRef-Rtos"),
                Relationship("SPDXRef-Root", "CONTAINS", "SPDXRef-Net"),
                Relationship("SPDXRef-Flasher", "BUILD_TOOL_OF", "SPDXRef-Root"),
            ]);

    /// <summary>
    ///     Writes an SBOM next to the fixture.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="content">The content.</param>
    /// <param name="fileName">The file name.</param>
    /// <returns>The path of the file.</returns>
    public static string Write(PackageFixture fixture, byte[] content, string fileName = VendorFileName)
    {
        var folder = Path.Join(fixture.Root, "thirdparty");
        Directory.CreateDirectory(folder);
        var path = Path.Join(folder, fileName);
        File.WriteAllBytes(path, content);
        return path;
    }
}
