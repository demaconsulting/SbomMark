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

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     The sample SBOMs, packages and policies of the <c>check</c> command tests, written to a scratch folder.
/// </summary>
/// <remarks>
///     The good sample is a CycloneDX 1.6 document that satisfies every rule of the NTIA 2021, CISA 2025 and BSI
///     TR-03183-2 profiles; the deficient sample is a bare CycloneDX document that fails most of them. The tool tests
///     use only the public API of the core library, so the samples are JSON text.
/// </remarks>
internal sealed class CheckFixtures : IDisposable
{
    /// <summary>
    ///     A SHA-512 digest.
    /// </summary>
    private static readonly string Sha512 = new('a', 128);

    /// <summary>
    ///     Initializes a new instance of the <see cref="CheckFixtures"/> class with a new scratch folder.
    /// </summary>
    public CheckFixtures()
    {
        Directory = Path.Join(Path.GetTempPath(), "sbommark-check-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
    }

    /// <summary>
    ///     Gets the scratch folder.
    /// </summary>
    public string Directory { get; }

    /// <summary>
    ///     Writes a file in the scratch folder.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <param name="content">The text.</param>
    /// <returns>The full path.</returns>
    public string Write(string name, string content)
    {
        var path = Path.Join(Directory, name);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    /// <summary>
    ///     Writes the conformant CycloneDX sample, with a dependency under the given license.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <param name="dependencyLicense">The SPDX license identifier of the dependency.</param>
    /// <returns>The full path.</returns>
    public string WriteGood(string name = "good.cdx.json", string dependencyLicense = "MIT") =>
        Write(name, GoodCycloneDx(dependencyLicense));

    /// <summary>
    ///     Writes the deficient CycloneDX sample: one component with only a name and a version.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WriteDeficient(string name = "deficient.cdx.json") =>
        Write(name, """
            {
              "bomFormat": "CycloneDX",
              "specVersion": "1.6",
              "serialNumber": "urn:uuid:0e671687-395b-41f5-a30f-a58921a69b79",
              "version": 1,
              "components": [ { "type": "library", "bom-ref": "bare", "name": "Bare", "version": "1.0.0" } ]
            }
            """);

    /// <summary>
    ///     Writes a package that embeds the conformant sample as its CycloneDX SBOM.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WritePackage(string name = "good.1.0.0.nupkg")
    {
        var path = Path.Join(Directory, name);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(archive.CreateEntry("_manifest/cyclonedx_1.6/manifest.cdx.json").Open(), new UTF8Encoding(false));
        writer.Write(GoodCycloneDx("MIT"));
        return path;
    }

    /// <summary>
    ///     Writes a package that embeds the conformant sample without the hash of its subject, as every embedded SBOM
    ///     is (the package cannot hold its own hash).
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WritePackageWithoutSubjectHash(string name = "no-hash.1.0.0.nupkg")
    {
        var path = Path.Join(Directory, name);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(archive.CreateEntry("_manifest/cyclonedx_1.6/manifest.cdx.json").Open(), new UTF8Encoding(false));
        writer.Write(WithoutSubjectHash());
        return path;
    }

    /// <summary>
    ///     Writes the conformant CycloneDX sample without the hash of its subject, as a standalone file.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WriteWithoutSubjectHash(string name = "no-hash.cdx.json") => Write(name, WithoutSubjectHash());

    /// <summary>
    ///     Builds the conformant sample without the hash and the hashed distribution reference of the subject.
    /// </summary>
    /// <returns>The JSON text.</returns>
    private static string WithoutSubjectHash()
    {
        var lines = GoodCycloneDx("MIT").Split('\n').ToList();
        lines.RemoveAt(lines.FindIndex(l => l.Contains("\"hashes\"", StringComparison.Ordinal) && !l.Contains("distribution", StringComparison.Ordinal)));
        lines.RemoveAt(lines.FindIndex(l => l.Contains("\"type\": \"distribution\"", StringComparison.Ordinal)));
        return string.Join("\n", lines);
    }

    /// <summary>
    ///     Writes a package that embeds only foreign SBOMs, below a vendor folder: an SPDX file that sorts first and
    ///     the conformant CycloneDX sample.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WriteForeignSbomPackage(string name = "foreign.1.0.0.nupkg")
    {
        var path = Path.Join(Directory, name);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var spdx = new StreamWriter(archive.CreateEntry("_manifest/a-vendor/first.spdx.json").Open(), new UTF8Encoding(false)))
        {
            spdx.Write("{ \"spdxVersion\": \"SPDX-2.3\" }");
        }

        using var cdx = new StreamWriter(archive.CreateEntry("_manifest/vendor/deep/bom.cdx.json").Open(), new UTF8Encoding(false));
        cdx.Write(GoodCycloneDx("MIT"));
        return path;
    }

    /// <summary>
    ///     Writes a package that embeds only an SPDX SBOM.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WriteSpdxOnlyPackage(string name = "package-with-spdx.1.0.0.nupkg")
    {
        var path = Path.Join(Directory, name);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(archive.CreateEntry("_manifest/spdx_2.2/manifest.spdx.json").Open(), new UTF8Encoding(false));
        writer.Write("{ \"spdxVersion\": \"SPDX-2.3\" }");
        return path;
    }

    /// <summary>
    ///     Writes the CycloneDX sample with a build-only analyzer: a subject with a license, a dependency that ships and
    ///     has no license, and an analyzer with <c>scope: excluded</c> that has no supplier and no license.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WriteWithExcludedAnalyzer(string name = "excluded.cdx.json") =>
        Write(name, $$"""
            {
              "bomFormat": "CycloneDX",
              "specVersion": "1.6",
              "serialNumber": "urn:uuid:5e671687-395b-41f5-a30f-a58921a69b79",
              "version": 1,
              "metadata": {
                "timestamp": "2026-12-01T12:00:00Z",
                "manufacturer": { "name": "Contoso" },
                "component": {
                  "type": "library", "bom-ref": "pkg:nuget/Demo.Good@1.0.0", "name": "Demo.Good", "version": "1.0.0",
                  "purl": "pkg:nuget/Demo.Good@1.0.0", "supplier": { "name": "Contoso" },
                  "hashes": [ { "alg": "SHA-512", "content": "{{Sha512}}" } ],
                  "licenses": [ { "license": { "id": "MIT", "acknowledgement": "concluded" } } ]
                }
              },
              "components": [
                {
                  "type": "library", "bom-ref": "pkg:nuget/Dep.One@2.0.0", "name": "Dep.One", "version": "2.0.0",
                  "purl": "pkg:nuget/Dep.One@2.0.0", "supplier": { "name": "Example Supplier" },
                  "hashes": [ { "alg": "SHA-512", "content": "{{Sha512}}" } ]
                },
                {
                  "type": "library", "bom-ref": "pkg:nuget/Analyzer.One@3.0.0", "name": "Analyzer.One", "version": "3.0.0",
                  "purl": "pkg:nuget/Analyzer.One@3.0.0", "scope": "excluded"
                }
              ],
              "dependencies": [
                { "ref": "pkg:nuget/Demo.Good@1.0.0", "dependsOn": [ "pkg:nuget/Dep.One@2.0.0", "pkg:nuget/Analyzer.One@3.0.0" ] },
                { "ref": "pkg:nuget/Dep.One@2.0.0" },
                { "ref": "pkg:nuget/Analyzer.One@3.0.0" }
              ],
              "compositions": [
                { "aggregate": "complete", "dependencies": [ "pkg:nuget/Demo.Good@1.0.0", "pkg:nuget/Dep.One@2.0.0", "pkg:nuget/Analyzer.One@3.0.0" ] }
              ]
            }
            """);

    /// <summary>
    ///     Writes the CycloneDX sample with components that only an upstream SBOM describes (decision D69): the subject
    ///     and a dependency that conform to NTIA, <c>Upstream.Js</c> that has no supplier and records the detector
    ///     <c>embedded-sbom</c> and its source SBOM, and optionally <c>First.Gap</c> that has no supplier and no detector.
    /// </summary>
    /// <param name="firstPartyGap">Whether to add the component without a supplier that no upstream SBOM describes.</param>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WriteWithUpstreamComponent(bool firstPartyGap = false, string name = "upstream.cdx.json")
    {
        const string source = "pkg:nuget/Dep.One@2.0.0 cyclonedx-1.7 _manifest/cyclonedx/bom.cdx.json urn:uuid:3f1c2d4e-5a6b-47c8-9d0e-1f2a3b4c5d6e";
        var gap = firstPartyGap
            ? """
              ,
                {
                  "type": "library", "bom-ref": "pkg:nuget/First.Gap@1.0.0", "name": "First.Gap", "version": "1.0.0",
                  "purl": "pkg:nuget/First.Gap@1.0.0"
                }
              """
            : string.Empty;
        var gapRef = firstPartyGap ? ", \"pkg:nuget/First.Gap@1.0.0\"" : string.Empty;
        var gapDependency = firstPartyGap ? ",\n    { \"ref\": \"pkg:nuget/First.Gap@1.0.0\" }" : string.Empty;
        return Write(name, $$"""
            {
              "bomFormat": "CycloneDX",
              "specVersion": "1.6",
              "serialNumber": "urn:uuid:6e671687-395b-41f5-a30f-a58921a69b79",
              "version": 1,
              "metadata": {
                "timestamp": "2026-12-01T12:00:00Z",
                "manufacturer": { "name": "Contoso" },
                "component": {
                  "type": "library", "bom-ref": "pkg:nuget/Demo.Good@1.0.0", "name": "Demo.Good", "version": "1.0.0",
                  "purl": "pkg:nuget/Demo.Good@1.0.0", "supplier": { "name": "Contoso" }
                }
              },
              "components": [
                {
                  "type": "library", "bom-ref": "pkg:nuget/Dep.One@2.0.0", "name": "Dep.One", "version": "2.0.0",
                  "purl": "pkg:nuget/Dep.One@2.0.0", "supplier": { "name": "Example Supplier" }
                },
                {
                  "type": "library", "bom-ref": "pkg:npm/upstream-js@1.0.0", "name": "Upstream.Js", "version": "1.0.0",
                  "purl": "pkg:npm/upstream-js@1.0.0",
                  "properties": [
                    { "name": "sbommark:detector", "value": "embedded-sbom" },
                    { "name": "sbommark:sourceSbom", "value": "{{source}}" }
                  ]
                }{{gap}}
              ],
              "dependencies": [
                { "ref": "pkg:nuget/Demo.Good@1.0.0", "dependsOn": [ "pkg:nuget/Dep.One@2.0.0", "pkg:npm/upstream-js@1.0.0"{{gapRef}} ] },
                { "ref": "pkg:nuget/Dep.One@2.0.0" },
                { "ref": "pkg:npm/upstream-js@1.0.0" }{{gapDependency}}
              ],
              "compositions": [
                { "aggregate": "complete", "dependencies": [ "pkg:nuget/Demo.Good@1.0.0", "pkg:nuget/Dep.One@2.0.0", "pkg:npm/upstream-js@1.0.0"{{gapRef}} ] }
              ]
            }
            """);
    }

    /// <summary>
    ///     Writes the SPDX 2.3 sample with a build-only analyzer: the analyzer is a <c>BUILD_TOOL_OF</c> the subject, has
    ///     no supplier and no license.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WriteSpdxWithBuildTool(string name = "build-tool.spdx.json") =>
        Write(name, """
            {
              "spdxVersion": "SPDX-2.3",
              "dataLicense": "CC0-1.0",
              "SPDXID": "SPDXRef-DOCUMENT",
              "name": "Demo.Good",
              "documentNamespace": "https://example.com/spdx/demo-good-1.0.0",
              "creationInfo": { "created": "2026-12-01T12:00:00Z", "creators": [ "Organization: Contoso", "Tool: SbomMark-0.0.0" ] },
              "documentDescribes": [ "SPDXRef-Package-Demo.Good" ],
              "packages": [
                {
                  "SPDXID": "SPDXRef-Package-Demo.Good", "name": "Demo.Good", "versionInfo": "1.0.0",
                  "supplier": "Organization: Contoso", "downloadLocation": "NOASSERTION", "filesAnalyzed": false,
                  "licenseConcluded": "MIT", "licenseDeclared": "MIT", "copyrightText": "NOASSERTION",
                  "externalRefs": [ { "referenceCategory": "PACKAGE-MANAGER", "referenceType": "purl", "referenceLocator": "pkg:nuget/Demo.Good@1.0.0" } ]
                },
                {
                  "SPDXID": "SPDXRef-Package-Analyzer.One", "name": "Analyzer.One", "versionInfo": "3.0.0",
                  "downloadLocation": "NOASSERTION", "filesAnalyzed": false,
                  "licenseConcluded": "NOASSERTION", "licenseDeclared": "NOASSERTION", "copyrightText": "NOASSERTION",
                  "externalRefs": [ { "referenceCategory": "PACKAGE-MANAGER", "referenceType": "purl", "referenceLocator": "pkg:nuget/Analyzer.One@3.0.0" } ]
                }
              ],
              "relationships": [
                { "spdxElementId": "SPDXRef-DOCUMENT", "relationshipType": "DESCRIBES", "relatedSpdxElement": "SPDXRef-Package-Demo.Good" },
                { "spdxElementId": "SPDXRef-Package-Analyzer.One", "relationshipType": "BUILD_TOOL_OF", "relatedSpdxElement": "SPDXRef-Package-Demo.Good" }
              ]
            }
            """);

    /// <summary>
    ///     Writes a license policy that denies GPL-3.0-only.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The full path.</returns>
    public string WriteDenyPolicy(string name = "policy.yaml") =>
        Write(name, "schema: sbommark-license-policy/1\ndeny: [GPL-3.0-only]\n");

    /// <inheritdoc/>
    public void Dispose()
    {
        if (System.IO.Directory.Exists(Directory))
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }

    /// <summary>
    ///     Builds the conformant CycloneDX sample.
    /// </summary>
    /// <param name="dependencyLicense">The license identifier of the dependency.</param>
    /// <returns>The JSON text.</returns>
    private static string GoodCycloneDx(string dependencyLicense) => $$"""
        {
          "bomFormat": "CycloneDX",
          "specVersion": "1.6",
          "serialNumber": "urn:uuid:3e671687-395b-41f5-a30f-a58921a69b79",
          "version": 1,
          "metadata": {
            "timestamp": "2026-12-01T12:00:00Z",
            "lifecycles": [ { "phase": "post-build" } ],
            "tools": { "components": [ { "type": "application", "name": "SbomMark", "version": "0.0.0" } ] },
            "manufacturer": { "name": "DEMA Consulting", "url": [ "https://www.demaconsulting.com" ], "contact": [ { "email": "sbom@demaconsulting.com" } ] },
            "properties": [ { "name": "sbommark:generationContext", "value": "Generated by the tool tests" } ],
            "component": {
              "type": "library",
              "bom-ref": "pkg:nuget/Demo.Good@1.0.0",
              "name": "Demo.Good",
              "version": "1.0.0",
              "purl": "pkg:nuget/Demo.Good@1.0.0",
              "supplier": { "name": "DEMA Consulting", "url": [ "https://www.demaconsulting.com" ] },
              "manufacturer": { "name": "DEMA Consulting", "url": [ "https://www.demaconsulting.com" ] },
              "hashes": [ { "alg": "SHA-512", "content": "{{Sha512}}" } ],
              "licenses": [
                { "license": { "id": "MIT", "acknowledgement": "declared" } },
                { "license": { "id": "MIT", "acknowledgement": "concluded" } }
              ],
              "externalReferences": [
                { "type": "distribution", "url": "https://api.nuget.org/v3-flatcontainer/demo.good/1.0.0/demo.good.1.0.0.nupkg", "hashes": [ { "alg": "SHA-512", "content": "{{Sha512}}" } ] },
                { "type": "vcs", "url": "https://github.com/demaconsulting/demo-good.git" }
              ],
              "properties": [
                { "name": "bsi:component:filename", "value": "demo.good.1.0.0.nupkg" },
                { "name": "bsi:component:executable", "value": "non-executable" },
                { "name": "bsi:component:archive", "value": "archive" },
                { "name": "bsi:component:structured", "value": "structured" }
              ]
            }
          },
          "components": [
            {
              "type": "library",
              "bom-ref": "pkg:nuget/Dep.One@2.0.0",
              "name": "Dep.One",
              "version": "2.0.0",
              "purl": "pkg:nuget/Dep.One@2.0.0",
              "supplier": { "name": "Example Supplier", "url": [ "https://example.com" ] },
              "manufacturer": { "name": "Example Supplier", "url": [ "https://example.com" ] },
              "hashes": [ { "alg": "SHA-512", "content": "{{Sha512}}" } ],
              "licenses": [
                { "license": { "id": "{{dependencyLicense}}", "acknowledgement": "declared" } },
                { "license": { "id": "{{dependencyLicense}}", "acknowledgement": "concluded" } }
              ],
              "externalReferences": [
                { "type": "distribution", "url": "https://api.nuget.org/v3-flatcontainer/dep.one/2.0.0/dep.one.2.0.0.nupkg", "hashes": [ { "alg": "SHA-512", "content": "{{Sha512}}" } ] },
                { "type": "vcs", "url": "https://github.com/example/dep-one.git" }
              ],
              "properties": [
                { "name": "bsi:component:filename", "value": "dep.one.2.0.0.nupkg" },
                { "name": "bsi:component:executable", "value": "non-executable" },
                { "name": "bsi:component:archive", "value": "archive" },
                { "name": "bsi:component:structured", "value": "structured" }
              ]
            }
          ],
          "dependencies": [
            { "ref": "pkg:nuget/Demo.Good@1.0.0", "dependsOn": [ "pkg:nuget/Dep.One@2.0.0" ] },
            { "ref": "pkg:nuget/Dep.One@2.0.0" }
          ],
          "compositions": [
            { "aggregate": "complete", "dependencies": [ "pkg:nuget/Demo.Good@1.0.0", "pkg:nuget/Dep.One@2.0.0" ] }
          ]
        }
        """;
}
