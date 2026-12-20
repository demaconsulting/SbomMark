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

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     The fixed inputs that the targets combine with the fuzz input: a small SBOM, a restored package, an assets file
///     that references it, and the options of a generation run.
/// </summary>
/// <remarks>
///     Each target varies one input and keeps the others fixed, so that the fuzzer explores the code that reads the
///     varied input while the rest of the pipeline still runs. The fixed inputs are valid: a seed that a target
///     reports as handled reaches the code of the varied input, not an early refusal of a fixed one.
/// </remarks>
internal static class FixedInputs
{
    /// <summary>The id of the restored dependency package.</summary>
    internal const string DependencyId = "Fuzz.Dep";

    /// <summary>The version of the restored dependency package.</summary>
    internal const string DependencyVersion = "1.0.0";

    /// <summary>The timestamp of every generated document, so that a run does not depend on the clock.</summary>
    internal const string Timestamp = "2026-01-02T03:04:05Z";

    /// <summary>
    ///     A small CycloneDX SBOM: a library subject with a license, a purl, a supplier, and one dependency.
    /// </summary>
    internal const string SbomJson =
        """
        {
          "bomFormat": "CycloneDX",
          "specVersion": "1.6",
          "serialNumber": "urn:uuid:3732e33b-9a70-5140-b364-291500eac5b9",
          "version": 1,
          "metadata": {
            "timestamp": "2026-01-02T03:04:05Z",
            "authors": [{ "name": "Fuzz Author" }],
            "component": {
              "type": "library",
              "bom-ref": "pkg:nuget/fuzz.subject@1.0.0",
              "supplier": { "name": "Fuzz Supplier" },
              "name": "Fuzz.Subject",
              "version": "1.0.0",
              "licenses": [{ "expression": "MIT" }],
              "purl": "pkg:nuget/Fuzz.Subject@1.0.0"
            }
          },
          "components": [
            {
              "type": "library",
              "bom-ref": "pkg:nuget/fuzz.dep@1.0.0",
              "supplier": { "name": "Fuzz Dep Supplier" },
              "name": "Fuzz.Dep",
              "version": "1.0.0",
              "hashes": [{ "alg": "SHA-256", "content": "0000000000000000000000000000000000000000000000000000000000000000" }],
              "licenses": [{ "license": { "id": "Apache-2.0" } }],
              "copyright": "Copyright Fuzz",
              "purl": "pkg:nuget/Fuzz.Dep@1.0.0"
            },
            {
              "type": "library",
              "bom-ref": "pkg:npm/%40fuzz/compound@2.0.0",
              "name": "compound",
              "group": "@fuzz",
              "version": "2.0.0",
              "licenses": [{ "expression": "(GPL-2.0-or-later WITH Classpath-exception-2.0 OR MIT) AND LicenseRef-Fuzz" }],
              "purl": "pkg:npm/%40fuzz/compound@2.0.0"
            },
            {
              "type": "library",
              "bom-ref": "unlicensed",
              "name": "Fuzz.Unlicensed",
              "version": "3.0.0-beta.1",
              "scope": "excluded"
            }
          ],
          "dependencies": [
            { "ref": "pkg:nuget/fuzz.subject@1.0.0", "dependsOn": ["pkg:nuget/fuzz.dep@1.0.0", "pkg:npm/%40fuzz/compound@2.0.0", "unlicensed"] },
            { "ref": "pkg:nuget/fuzz.dep@1.0.0" },
            { "ref": "pkg:npm/%40fuzz/compound@2.0.0" },
            { "ref": "unlicensed" }
          ]
        }
        """;

    /// <summary>
    ///     Gets the bytes of a small binary that the content sniffer classifies as a Windows executable.
    /// </summary>
    internal static byte[] Binary { get; } = [0x4D, 0x5A, 0x90, 0x00, .. Encoding.UTF8.GetBytes("fuzz binary")];

    /// <summary>
    ///     Builds nuspec XML.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The package version.</param>
    /// <param name="metadata">More metadata elements, as XML text.</param>
    /// <returns>The nuspec XML.</returns>
    internal static string Nuspec(string id, string version, string metadata = "") =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
        "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata>" +
        $"<id>{id}</id><version>{version}</version>{metadata}</metadata></package>";

    /// <summary>
    ///     Writes the restored dependency package into a package folder of a scratch folder, the layout that a NuGet
    ///     restore leaves: <c>{id}/{version}/</c> with the nuspec, the restore metadata and one assembly.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="packages">The relative path of the package folder.</param>
    /// <returns>The relative path of the folder of the package.</returns>
    internal static string WriteRestoredDependency(FuzzScratch scratch, string packages)
    {
        var folder = $"{packages}/fuzz.dep/1.0.0";
        scratch.Write(
            $"{folder}/fuzz.dep.nuspec",
            Nuspec(DependencyId, DependencyVersion, "<authors>Fuzz Authors</authors><license type=\"expression\">MIT</license>"));
        scratch.Write($"{folder}/.nupkg.metadata", "{\"version\":2,\"contentHash\":\"x\",\"source\":\"https://api.nuget.org/v3/index.json\"}");
        scratch.Write($"{folder}/lib/net10.0/Fuzz.Dep.dll", Binary);
        return folder;
    }

    /// <summary>
    ///     Builds a <c>project.assets.json</c> of the project <c>Fuzz.App</c> for <c>net10.0</c> that references the
    ///     restored dependency package directly.
    /// </summary>
    /// <param name="packageFolder">The full path of the package folder that the restore recorded.</param>
    /// <returns>The JSON text.</returns>
    internal static string AssetsJson(string packageFolder)
    {
        var folder = System.Text.Json.JsonSerializer.Serialize(packageFolder + Path.DirectorySeparatorChar);
        return
            $$"""
            {
              "version": 3,
              "targets": {
                "net10.0": {
                  "Fuzz.Dep/1.0.0": { "type": "package", "runtime": { "lib/net10.0/Fuzz.Dep.dll": {} } }
                }
              },
              "libraries": {
                "Fuzz.Dep/1.0.0": {
                  "sha512": "x",
                  "type": "package",
                  "path": "fuzz.dep/1.0.0",
                  "files": ["fuzz.dep.nuspec", "lib/net10.0/Fuzz.Dep.dll"]
                }
              },
              "packageFolders": { {{folder}}: {} },
              "project": {
                "version": "1.0.0",
                "restore": { "projectName": "Fuzz.App", "frameworks": { "net10.0": { "projectReferences": {} } } },
                "frameworks": { "net10.0": { "dependencies": { "Fuzz.Dep": { "target": "Package", "version": "[1.0.0, )" } } } }
              }
            }
            """;
    }
}
