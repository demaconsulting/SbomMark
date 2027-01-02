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
using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Fuzz.Targets;
using static DemaConsulting.SbomMark.Fuzz.Seeds.SeedGenerator;

namespace DemaConsulting.SbomMark.Fuzz.Seeds;

/// <summary>
///     Creates the seeds of the targets whose input is text: SBOMs, decorations, variables, policies, expressions,
///     purls, versions, patterns, assets files, dependency manifests and NuGet XML.
/// </summary>
internal static partial class TextSeeds
{
    /// <summary>
    ///     Creates every text seed.
    /// </summary>
    /// <param name="repository">The root of the repository, whose test fixtures and user guide supply seeds.</param>
    /// <returns>The seeds.</returns>
    internal static IEnumerable<Seed> All(string repository) =>
        SbomSeeds(repository)
            .Concat(YamlSeeds(repository))
            .Concat(VariableSeeds())
            .Concat(ExpressionSeeds())
            .Concat(PurlSeeds())
            .Concat(VersionSeeds())
            .Concat(GlobSeeds())
            .Concat(AssetsSeeds())
            .Concat(DepsSeeds())
            .Concat(XmlSeeds(repository));

    /// <summary>
    ///     Matches a fenced YAML block of a Markdown file.
    /// </summary>
    /// <returns>The expression; group <c>body</c> is the content of the block.</returns>
    [GeneratedRegex("^```yaml\\n(?<body>.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline, 1000)]
    private static partial Regex YamlBlock();

    /// <summary>
    ///     Creates the seeds of the SBOM targets (and of the input and embedded SBOM targets) from the test fixtures,
    ///     and the hostile probes.
    /// </summary>
    /// <param name="repository">The root of the repository.</param>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> SbomSeeds(string repository)
    {
        // The fixtures, except the converted copies of the foreign files and the schemas
        var fixtures = Path.Join(repository, "test", "DemaConsulting.SbomMark.Tests", "Fixtures");
        var files = Directory.EnumerateFiles(fixtures, "*.json", SearchOption.AllDirectories)
            .Where(path => !path.Contains("Schemas", StringComparison.Ordinal) &&
                           !Path.GetFileName(path).StartsWith("foreign-", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        foreach (var path in files)
        {
            var name = Path.GetFileName(path);
            var target = name.EndsWith(".spdx.json", StringComparison.Ordinal) ? "spdx" : "cyclonedx";
            var stem = Path.GetFileName(Path.GetDirectoryName(path)!).ToLowerInvariant() + "-" + name[..name.IndexOf('.', StringComparison.Ordinal)];
            yield return new Seed(Known(target), stem, File.ReadAllBytes(path));

            // The small fixtures also seed the targets that read an SBOM of another tool, and the schema validation,
            // which takes the unsupported documents too (it reports them)
            if (new FileInfo(path).Length <= 16 * 1024)
            {
                yield return new Seed(Known("schema"), stem, File.ReadAllBytes(path));
            }

            if (new FileInfo(path).Length <= 16 * 1024 && !path.Contains("Unsupported", StringComparison.Ordinal))
            {
                yield return new Seed(Known("input-sbom"), stem, File.ReadAllBytes(path));
                yield return new Seed(Known("embedded-sbom"), stem, File.ReadAllBytes(path));
            }
        }

        // Hostile probes of the schema validation: each one is a document that a schema or the parser of the schema engine
        // has to handle (a violation in a deep place, nesting beyond the parser limit, comments and duplicate names that the
        // two parsers treat differently, a huge number, and many violations)
        yield return FromText("schema", "probe-deep-nesting", "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"x\":" + new string('[', 200) + new string(']', 200) + "}");
        yield return FromText("schema", "probe-comments", "{/* c */\"bomFormat\":\"CycloneDX\",// c\n\"specVersion\":\"1.6\",\"version\":1}");
        yield return FromText("schema", "probe-duplicate-names", """{"bomFormat":"CycloneDX","specVersion":"1.6","version":1,"version":"x","components":[{"type":"library","name":"a","type":"gadget"}]}""");
        yield return FromText("schema", "probe-huge-number", """{"bomFormat":"CycloneDX","specVersion":"1.6","version":1e999,"components":[{"type":"library","name":"a","version":123456789012345678901234567890}]}""");
        yield return FromText("schema", "probe-many-violations", "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"components\":[" + string.Join(",", Enumerable.Range(0, 200).Select(i => "{\"type\":\"gadget\",\"name\":\"c" + i + "\"}")) + "]}");
        yield return FromText("schema", "probe-wrong-kinds-spdx", """{"spdxVersion":"SPDX-2.3","SPDXID":7,"packages":{},"relationships":"x","creationInfo":[],"name":null}""");
        yield return FromText("schema", "probe-lone-surrogate", """{"spdxVersion":"SPDX-2.2","SPDXID":"SPDXRef-DOCUMENT","name":"\uD800","dataLicense":"CC0-1.0","documentNamespace":"https://x/n","creationInfo":{"created":"2026-01-01T00:00:00Z","creators":["Tool: x"]}}""");
        yield return FromText("schema", "probe-cyclonedx-17-crypto", """{"bomFormat":"CycloneDX","specVersion":"1.7","version":1,"components":[{"type":"cryptographic-asset","name":"k","cryptoProperties":{"assetType":"key"}}]}""");

        // Hostile probes of the readers
        yield return FromText("cyclonedx", "probe-lone-surrogate", """{"bomFormat":"CycloneDX","specVersion":"1.6","components":[{"type":"library","name":"\uD800","version":"1"}],"metadata":{"component":{"type":"library","name":"x\uDFFF"}}}""");
        yield return FromText("cyclonedx", "probe-null-members", """{"bomFormat":"CycloneDX","specVersion":"1.6","components":[null,{"type":"library","name":"a","licenses":[null,{"license":null}],"hashes":[null],"externalReferences":[null]}],"dependencies":[null,{"ref":null,"dependsOn":[null]}],"compositions":[null]}""");
        yield return FromText("cyclonedx", "probe-extension-null", """{"bomFormat":"CycloneDX","specVersion":"1.6","version":1,"x-top":[null,1],"metadata":{"component":{"type":"application","bom-ref":"app","name":"App","version":"1","x-meta":[null]}},"components":[{"type":"library","bom-ref":"a","name":"a","version":"1","x-foo":[null,1],"pedigree":{"notes":null,"ancestors":[]}}]}""");
        yield return FromText("cyclonedx", "probe-wrong-kinds", """{"bomFormat":"CycloneDX","specVersion":"1.5","version":"one","components":{"type":"library"},"metadata":[],"dependencies":"x"}""");
        yield return FromText("cyclonedx", "probe-nested-components", NestedComponents(20));
        yield return FromText("cyclonedx", "probe-dependency-chain", DependencyChain(300));
        yield return FromText(
            "cyclonedx",
            "probe-license-chain",
            "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"components\":[{\"type\":\"library\",\"bom-ref\":\"a\",\"name\":\"a\",\"version\":\"1\",\"licenses\":[{\"expression\":\"" +
            string.Join(" OR ", Enumerable.Range(0, 400).Select(i => i % 2 == 0 ? "MIT" : "Apache-2.0")) + "\"}]}]}");
        yield return FromText("spdx", "probe-lone-surrogate", """{"spdxVersion":"SPDX-2.3","SPDXID":"SPDXRef-DOCUMENT","name":"\uD800","dataLicense":"CC0-1.0","documentNamespace":"https://x/\uDC00","creationInfo":{"created":"2026-01-01T00:00:00Z","creators":["Tool: x"]},"packages":[{"SPDXID":"SPDXRef-a","name":"a\uD800","downloadLocation":"NOASSERTION"}]}""");
        yield return FromText("spdx", "probe-null-members", """{"spdxVersion":"SPDX-2.3","SPDXID":"SPDXRef-DOCUMENT","name":"n","dataLicense":"CC0-1.0","documentNamespace":"https://x/n","creationInfo":{"created":"2026-01-01T00:00:00Z","creators":[null]},"packages":[null,{"SPDXID":null,"name":null,"checksums":[null],"externalRefs":[null]}],"relationships":[null,{"spdxElementId":null,"relationshipType":null}],"files":[null],"hasExtractedLicensingInfos":[null]}""");
        yield return FromText("spdx", "probe-extension-null", """{"spdxVersion":"SPDX-2.3","SPDXID":"SPDXRef-DOCUMENT","name":"n","dataLicense":"CC0-1.0","documentNamespace":"https://x/n","x-top":[null,1],"creationInfo":{"created":"2026-01-01T00:00:00Z","creators":["Tool: x"],"x-info":[null]},"packages":[{"SPDXID":"SPDXRef-a","name":"a","downloadLocation":"NOASSERTION","x-foo":[null,1]}]}""");
        yield return FromText("spdx", "probe-wrong-kinds", """{"spdxVersion":"SPDX-2.2","SPDXID":7,"packages":{},"relationships":"x","creationInfo":[]}""");
        yield return FromText(
            "spdx",
            "probe-license-chain",
            "{\"spdxVersion\":\"SPDX-2.3\",\"SPDXID\":\"SPDXRef-DOCUMENT\",\"name\":\"n\",\"dataLicense\":\"CC0-1.0\",\"documentNamespace\":\"https://x/n\",\"creationInfo\":{\"created\":\"2026-01-01T00:00:00Z\",\"creators\":[\"Tool: x\"]},\"packages\":[{\"SPDXID\":\"SPDXRef-a\",\"name\":\"a\",\"downloadLocation\":\"NOASSERTION\",\"licenseConcluded\":\"" +
            string.Join(" AND ", Enumerable.Range(0, 400).Select(i => "LicenseRef-" + i)) + "\"}],\"documentDescribes\":[\"SPDXRef-a\"]}");
    }

    /// <summary>
    ///     Builds a CycloneDX SBOM whose components nest a number of levels deep.
    /// </summary>
    /// <param name="depth">The number of levels.</param>
    /// <returns>The SBOM text.</returns>
    private static string NestedComponents(int depth)
    {
        var inner = "[]";
        for (var level = depth; level > 0; level--)
        {
            inner = $$"""[{"type":"library","bom-ref":"c{{level}}","name":"c{{level}}","version":"1.0.{{level}}","components":{{inner}}}]""";
        }

        return $$"""{"bomFormat":"CycloneDX","specVersion":"1.6","version":1,"components":{{inner}}}""";
    }

    /// <summary>
    ///     Builds a CycloneDX SBOM whose subject depends on a chain of components, each depending on the next.
    /// </summary>
    /// <param name="length">The number of components in the chain.</param>
    /// <returns>The SBOM text.</returns>
    private static string DependencyChain(int length)
    {
        var components = string.Join(",", Enumerable.Range(0, length).Select(i => $$"""{"type":"library","bom-ref":"c{{i}}","name":"c{{i}}","version":"1"}"""));
        var dependencies = string.Join(",", Enumerable.Range(0, length).Select(i => i + 1 < length
            ? $$"""{"ref":"c{{i}}","dependsOn":["c{{i + 1}}"]}"""
            : $$"""{"ref":"c{{i}}"}"""));
        return "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"metadata\":{\"component\":{\"type\":\"application\",\"bom-ref\":\"root\",\"name\":\"root\",\"version\":\"1\"}},\"components\":[" +
               components + "],\"dependencies\":[{\"ref\":\"root\",\"dependsOn\":[\"c0\"]}," + dependencies + "]}";
    }

    /// <summary>
    ///     Creates the seeds of the decoration and license policy targets from the examples of the user guide, and the
    ///     hostile probes of the YAML reader.
    /// </summary>
    /// <param name="repository">The root of the repository.</param>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> YamlSeeds(string repository)
    {
        var guide = File.ReadAllText(Path.Join(repository, "docs", "user_guide", "introduction.md")).Replace("\r\n", "\n", StringComparison.Ordinal);
        var blocks = YamlBlock().Matches(guide).Select(match => match.Groups["body"].Value).ToList();
        var decorations = blocks.Where(block => block.Contains("schema: sbommark-decoration/1", StringComparison.Ordinal)).ToList();
        var policies = blocks.Where(block => block.Contains("schema: sbommark-license-policy/1", StringComparison.Ordinal)).ToList();
        for (var i = 0; i < decorations.Count; i++)
        {
            yield return FromText(Known("decoration"), $"user-guide-{i + 1}", decorations[i]);
        }

        for (var i = 0; i < policies.Count; i++)
        {
            yield return FromText(Known("license-policy"), $"user-guide-{i + 1}", policies[i]);
        }

        // Decorations that reach every key, the JSON form, and the variables of the target
        yield return FromText("decoration", "all-keys", """
            schema: sbommark-decoration/1
            variables:
              tool-version: "2.0"
            components:
              - id: tool
                name: Fuzz.Tool
                version: ${version}
                kind: application
                supplier: { organization: "${vendor}", url: "https://example.com/" }
                manufacturer: { organization: Fuzz Maker }
                license: MIT OR Apache-2.0
                concluded-license: MIT
                copyright: Copyright Fuzz
                purl: pkg:generic/fuzz-tool@${tool-version}
                cpe: cpe:2.3:a:fuzz:tool:2.0:*:*:*:*:*:*:*
                source: https://github.com/fuzz/tool
                description: A tool
                linkage: static
                dependencies-complete: true
                files: [ "lib/**/*.dll", "*.txt" ]
            relationships:
              - { from: subject, type: depends-on, scope: build, to: tool, comment: a comment }
              - { from: tool, type: derived-from, to: "purl:pkg:nuget/Fuzz.Dep@1.0.0" }
            overrides:
              - match: { name: "Fuzz.*", version: 1.0.0 }
                supplier: { person: A Person }
                license: Apache-2.0
                scope: runtime
                linkage: dynamic
              - match: { purl: "pkg:nuget/Fuzz.Dep@1.0.0" }
                concluded-license: Apache-2.0
                description: The dependency
            """);
        yield return FromText("decoration", "json-form", """{"schema":"sbommark-decoration/1","overrides":[{"match":{"name":"**"},"supplier":{"organization":"X"}}]}""");
        yield return FromText("decoration", "probe-alias", "schema: sbommark-decoration/1\nx: &a [1]\ny: *a\n");
        yield return FromText("decoration", "probe-nesting", "schema: sbommark-decoration/1\nvariables: " + new string('[', 70) + new string(']', 70) + "\n");
        yield return FromText("decoration", "probe-escape", "schema: sbommark-decoration/1\nvariables:\n  a: \"$${x}${b}\"\n  b: ${a}\ncomponents:\n  - name: ${a}\n    version: \"1\"\n");
        yield return FromText("license-policy", "all-keys", "schema: sbommark-license-policy/1\nallow: [MIT, Apache-2.0, GPL-2.0+, GPL-2.0-only WITH Classpath-exception-2.0, LicenseRef-Fuzz]\ndeny: [GPL-3.0-only]\nnoassertion: error\nexceptions:\n  - match: 'Fuzz.*@1.*'\n    reason: reviewed\n  - match: 'pkg:npm/*'\n    reason: npm\n");
        yield return FromText("license-policy", "probe-alias-fan-out", "schema: sbommark-license-policy/1\na: &a [MIT, MIT, MIT, MIT, MIT, MIT, MIT, MIT, MIT, MIT]\nb: &b [*a, *a, *a, *a, *a, *a, *a, *a, *a, *a]\nc: &c [*b, *b, *b, *b, *b, *b, *b, *b, *b, *b]\nd: &d [*c, *c, *c, *c, *c, *c, *c, *c, *c, *c]\ne: [*d, *d, *d, *d, *d, *d, *d, *d, *d, *d, *d, *d]\n");
        yield return FromText("license-policy", "probe-nesting", "schema: sbommark-license-policy/1\nallow: " + new string('[', 70) + new string(']', 70) + "\n");
        yield return FromText("license-policy", "probe-pattern", "schema: sbommark-license-policy/1\ndeny: [MIT]\nexceptions:\n  - match: '*a*a*a*a*a*a*a*a*a*a*a*a*b'\n    reason: backtracking\n");
    }

    /// <summary>
    ///     Creates the seeds of the variable file target.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> VariableSeeds()
    {
        yield return FromText(Known("variables"), "flat", """{"version":"1.2.3","vendor":"Fuzz Vendor","license":"MIT OR Apache-2.0"}""");
        yield return FromText("variables", "capture", """{"JobId":"job-1","Versions":{"version":"9.60.2","vendor":"IAR","license":"LicenseRef-IAR"}}""");
        yield return FromText("variables", "invalid-name", """{"a b":"x"}""");
        yield return FromText("variables", "not-a-string", """{"version":1}""");
        yield return FromText("variables", "hostile-values", """{"version":"${version}","vendor":"\u0000\uD800","license":"((MIT"}""");
        yield return FromText("variables", "probe-lone-surrogate-name", """{"a\uD800":"x"}""");
    }

    /// <summary>
    ///     Creates the seeds of the license expression target.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> ExpressionSeeds()
    {
        string[] expressions =
        [
            "MIT",
            "Apache-2.0 OR MIT",
            "(MIT AND BSD-3-Clause) OR Apache-2.0",
            "GPL-2.0-or-later WITH Classpath-exception-2.0",
            "LGPL-2.1+",
            "LicenseRef-Proprietary AND DocumentRef-other:LicenseRef-x",
            "mit or apache-2.0 and bsd-2-clause",
            "NOASSERTION",
            "((((MIT))))",
            "MIT WITH",
            "AND"
        ];
        for (var i = 0; i < expressions.Length; i++)
        {
            yield return FromText(Known("license-expression"), $"expression-{i + 1}", expressions[i]);
        }

        yield return FromText("license-expression", "probe-or-chain", string.Join(" OR ", Enumerable.Repeat("MIT", 300)));
    }

    /// <summary>
    ///     Creates the seeds of the package URL target.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> PurlSeeds()
    {
        string[] purls =
        [
            "pkg:nuget/Newtonsoft.Json@13.0.3",
            "pkg:npm/%40angular/core@17.0.0?arch=x64#src/index.js",
            "pkg:github/DemaConsulting/SbomMark@v1.0.0",
            "pkg:pypi/Django_Rest-Framework@3.0",
            "pkg:maven/org.apache.commons/commons-lang3@3.12.0?classifier=sources&type=jar",
            "pkg:generic/openssl@3.0.0?download_url=https%3A%2F%2F127.0.0.1%2Fa.tgz&checksum=sha256:abc",
            "pkg:nuget/Fuzz.Dep@01.002.0003.0+build",
            "pkg:deb/debian/curl@7.50.3-1?arch=i386&distro=jessie",
            "pkg:docker/library/nginx@sha256%3A244fd47e07d1004f0aed9c",
            "pkg:/nuget//x@",
            "pkg:nuget/%zz@1"
        ];
        for (var i = 0; i < purls.Length; i++)
        {
            yield return FromText(Known("purl"), $"purl-{i + 1}", purls[i]);
        }
    }

    /// <summary>
    ///     Creates the seeds of the version range target: a range, a line feed, and a version.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> VersionSeeds()
    {
        string[] inputs =
        [
            "[1.0.0, )\n1.2.3",
            "(1.0, 2.0]\n2.0.0-beta.1+meta",
            "[1.2.3]\n1.2.3.0",
            "1.0\n01.02.03.04",
            "(, 3.0)\n3.0.0-rc.1",
            "[1.0.0, 2.0.0)\nnot-a-version",
            "*\n1.0.0",
            "[2.0, 1.0]\n1.5",
            "1.0.0-alpha.1.2.3.4.5.6.7.8.9\n1.0.0-alpha.1.2.3.4.5.6.7.8.10"
        ];
        for (var i = 0; i < inputs.Length; i++)
        {
            yield return FromText(Known("version-range"), $"range-{i + 1}", inputs[i]);
        }
    }

    /// <summary>
    ///     Creates the seeds of the pattern target.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> GlobSeeds()
    {
        string[] patterns =
        [
            "*",
            "**",
            "**/*.dll",
            "lib/**/Fuzz.*.dll",
            "?.txt",
            "Microsoft.*",
            "[bracket].txt",
            "{brace}.txt",
            "a//b",
            "\u00fcn\u00ef/**",
            "pkg:nuget/*",
            "it's",
            "**/**/**/**/x",
            "*a*a*a*a*a*a*a*a*a*a*a*a*b"
        ];
        for (var i = 0; i < patterns.Length; i++)
        {
            yield return FromText(Known("glob"), $"pattern-{i + 1}", patterns[i]);
        }
    }

    /// <summary>
    ///     Creates the seeds of the assets file target: the fixed assets file of the harness and its variants.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> AssetsSeeds()
    {
        var fixedAssets = FixedInputs.AssetsJson("/fuzz/packages");
        yield return FromText(Known("assets"), "fixed", fixedAssets);
        yield return FromText("assets", "two-frameworks", fixedAssets.Replace(
            "\"targets\": {",
            "\"targets\": {\n    \"net8.0\": { \"Fuzz.Dep/1.0.0\": { \"type\": \"package\" } },",
            StringComparison.Ordinal));
        yield return FromText("assets", "project-reference", """
            {
              "version": 3,
              "targets": {
                "net10.0": {
                  "Fuzz.Dep/1.0.0": { "type": "package", "dependencies": { "Fuzz.Missing": "[2.0.0, )" }, "runtime": { "lib/net10.0/Fuzz.Dep.dll": {} } },
                  "Fuzz.Lib/1.0.0": { "type": "project", "runtime": { "bin/placeholder/Fuzz.Lib.dll": {} } }
                }
              },
              "libraries": {
                "Fuzz.Dep/1.0.0": { "type": "package", "path": "fuzz.dep/1.0.0", "files": ["lib/net10.0/Fuzz.Dep.dll"] },
                "Fuzz.Lib/1.0.0": { "type": "project", "path": "../Fuzz.Lib/Fuzz.Lib.csproj" }
              },
              "project": {
                "version": "1.0.0",
                "restore": { "projectName": "Fuzz.App", "frameworks": { "net10.0": { "projectReferences": { "../Fuzz.Lib/Fuzz.Lib.csproj": {} } } } },
                "frameworks": { "net10.0": { "dependencies": { "Fuzz.Dep": { "target": "Package", "version": "[1.0.0, )", "suppressParent": "All" } } } }
              }
            }
            """);
        yield return FromText("assets", "probe-hostile-paths", """
            {
              "version": 3,
              "targets": { "net10.0": { "Evil/1.0.0": { "type": "package", "runtime": { "../../../etc/passwd": {}, "/abs/x.dll": {}, "C:\\x.dll": {} } } } },
              "libraries": { "Evil/1.0.0": { "type": "package", "path": "../../evil/1.0.0", "files": ["../x"] } },
              "project": { "version": "1.0.0", "restore": { "projectName": "Fuzz.App" }, "frameworks": { "net10.0": { "dependencies": { "Evil": { "target": "Package", "version": "[1.0.0, )" } } } } }
            }
            """);
        yield return FromText("assets", "probe-wrong-kinds", """{"version":"3","targets":[],"libraries":{"a/1":null},"project":{"frameworks":{"net10.0":{"dependencies":[]}}}}""");
    }

    /// <summary>
    ///     Creates the seeds of the dependency manifest target.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> DepsSeeds()
    {
        yield return FromText(Known("deps"), "application", """
            {
              "runtimeTarget": { "name": ".NETCoreApp,Version=v10.0/linux-x64" },
              "targets": {
                ".NETCoreApp,Version=v10.0": {},
                ".NETCoreApp,Version=v10.0/linux-x64": {
                  "Fuzz.App/1.0.0": { "dependencies": { "Fuzz.Dep": "1.0.0", "runtimepack.Microsoft.NETCore.App.Runtime.linux-x64": "10.0.0" }, "runtime": { "Fuzz.App.dll": {} } },
                  "Fuzz.Dep/1.0.0": { "runtime": { "lib/net10.0/Fuzz.Dep.dll": { "assemblyVersion": "1.0.0.0" } }, "native": { "runtimes/linux-x64/native/native.so": {} } },
                  "runtimepack.Microsoft.NETCore.App.Runtime.linux-x64/10.0.0": { "runtime": { "System.Private.CoreLib.dll": {} } }
                }
              },
              "libraries": {
                "Fuzz.App/1.0.0": { "type": "project", "serviceable": false, "sha512": "" },
                "Fuzz.Dep/1.0.0": { "type": "package", "serviceable": true, "sha512": "sha512-AAAA", "path": "fuzz.dep/1.0.0" },
                "runtimepack.Microsoft.NETCore.App.Runtime.linux-x64/10.0.0": { "type": "runtimepack", "serviceable": false, "sha512": "" }
              }
            }
            """);
        yield return FromText("deps", "no-runtime-target", """{"targets":{".NETCoreApp,Version=v10.0":{"A/1.0.0":{}},".NETCoreApp,Version=v10.0/win-x64":{"B/2.0.0":{"runtime":{"lib/net10.0/B.dll":{}}}}},"libraries":{"A/1.0.0":{"type":"package"},"B/2.0.0":{"type":"runtimepack","sha512":"not a hash"}}}""");
        yield return FromText("deps", "probe-hostile-paths", """{"runtimeTarget":{"name":"t"},"targets":{"t":{"Evil/1.0.0":{"runtime":{"../../x.dll":{},"/abs.dll":{},"":{}}}}},"libraries":{"Evil/1.0.0":{"type":"package","path":"../.."}}}""");
        yield return FromText("deps", "probe-wrong-kinds", """{"runtimeTarget":"x","targets":{"t":[]},"libraries":[]}""");
    }

    /// <summary>
    ///     Creates the seeds of the NuGet XML target: nuspec files and <c>packages.config</c> files.
    /// </summary>
    /// <param name="repository">The root of the repository.</param>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> XmlSeeds(string repository)
    {
        var fixtures = Path.Join(repository, "test", "DemaConsulting.SbomMark.Tests", "Fixtures", "Embedded");
        foreach (var path in Directory.EnumerateFiles(fixtures, "*.nuspec").Order(StringComparer.Ordinal))
        {
            yield return new Seed(Known("xml"), "nuspec-" + Path.GetFileNameWithoutExtension(path), File.ReadAllBytes(path));
        }

        yield return FromText("xml", "nuspec-dependency-groups", FixedInputs.Nuspec(
            "Fuzz.Lib",
            "1.0.0",
            "<authors>A, B</authors><license type=\"file\">LICENSE.txt</license><developmentDependency>true</developmentDependency>" +
            "<dependencies><dependency id=\"Outside\" version=\"1.0\" /><group targetFramework=\"net10.0\"><dependency id=\"Fuzz.Dep\" version=\"[1.0.0, )\" exclude=\"Build,Analyzers\" /><dependency id=\"Build.Only\" version=\"1.0\" include=\"build\" /></group><group targetFramework=\".NETStandard2.0\" /></dependencies>"));
        yield return FromText("xml", "packages-config", "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<packages>\n  <package id=\"Fuzz.Dep\" version=\"1.0.0\" targetFramework=\"net48\" />\n  <package id=\"Dev.Tool\" version=\"2.0.0\" developmentDependency=\"true\" />\n  <package id=\"bad id\" version=\"x\" />\n</packages>\n");
        yield return FromText("xml", "probe-dtd", "<!DOCTYPE packages [<!ENTITY x \"y\">]><packages>&x;</packages>");
        yield return new Seed("xml", "probe-undecodable-declaration", [.. Encoding.ASCII.GetBytes("<?xml version=\"1.0\" encoding=\"utf-16\"?><a>"), 0xFF, 0xFE, 0x00, 0xD8]);
    }
}
