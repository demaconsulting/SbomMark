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
using System.Text.Json;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     System tests of the decoration capability of SbomMarkCore: a decoration file applied through the public API
///     (<see cref="SbomDecoration"/> and <see cref="SbomDocument.Apply(SbomDecoration)"/>), shaped on PandocTool.
/// </summary>
public class DecorationSystemTests
{
    /// <summary>
    ///     The PandocTool-shaped decoration: a bundled third-party binary, the wrapper that launches it and the SDK
    ///     that packages it (the example of the Decoration design).
    /// </summary>
    internal const string PandocDecoration = """
        schema: sbommark-decoration/1
        variables:
          pandoc-version: "0.0.0"
          pandoc-sha256: "0000000000000000000000000000000000000000000000000000000000000000"
          wrapper-version: "0.0.0"
          dotnet-sdk-version: "0.0.0"
        components:
          - id: pandoc
            name: Pandoc
            version: ${pandoc-version}
            kind: application
            supplier: { person: John MacFarlane, url: https://pandoc.org/ }
            manufacturer: { person: John MacFarlane, url: https://pandoc.org/ }
            license: GPL-2.0-or-later
            concluded-license: GPL-2.0-or-later
            copyright: "Copyright (C) 2006-2024 John MacFarlane <jgm at berkeley dot edu>"
            description: Universal markup converter
            homepage: https://pandoc.org/
            download: https://github.com/jgm/pandoc/releases/tag/${pandoc-version}
            source: https://github.com/jgm/pandoc
            purl: pkg:github/jgm/pandoc@${pandoc-version}
            hashes: { sha256: "${pandoc-sha256}" }
            dependencies-complete: false
            files: [ "win-x64/pandoc.exe" ]
          - id: dotnet-tool-wrapper
            name: DemaConsulting.DotnetToolWrapper
            version: ${wrapper-version}
            kind: application
            supplier: { organization: DEMA Consulting, url: "https://github.com/demaconsulting" }
            manufacturer:
              organization: DEMA Consulting
              url: https://github.com/demaconsulting/DotnetToolWrapper
            license: MIT
            concluded-license: MIT
            purl: pkg:github/demaconsulting/dotnettoolwrapper@${wrapper-version}
            dependencies-complete: true
            files: [ "tools/*/any/DemaConsulting.DotnetToolWrapper.*" ]
          - id: dotnet-sdk
            name: .NET SDK
            version: ${dotnet-sdk-version}
            kind: application
            supplier: { organization: Microsoft Corporation, url: https://dotnet.microsoft.com/ }
            license: MIT
            purl: pkg:generic/dotnet-sdk@${dotnet-sdk-version}
        relationships:
          - from: subject
            type: depends-on
            scope: runtime
            to: pandoc
            comment: The wrapper launches the bundled Pandoc
          - from: subject
            type: depends-on
            scope: build
            to: dotnet-sdk
            comment: Used to package DemaConsulting.PandocTool
        overrides:
          - match: { name: "Microsoft.*" }
            supplier: { organization: Microsoft Corporation }
        """;

    /// <summary>
    ///     Creates the generated model of a PandocTool-shaped package: the wrapper, the bundled Pandoc binary and the
    ///     license text, all contained by the subject.
    /// </summary>
    /// <param name="pandocSha256">Receives the SHA-256 of the bundled binary.</param>
    /// <returns>The model.</returns>
    internal static SbomModel PandocToolPackage(out string pandocSha256)
    {
        var model = CorpusModels.NewGenerated("DemaConsulting.PandocTool", "3.9.0");
        var subject = model.Subject!.Key;
        var pandoc = CorpusModels.AddFile(model, subject, "win-x64/pandoc.exe", "the bundled pandoc binary", FileKind.Binary, true);
        CorpusModels.AddFile(model, subject, "win-x64/COPYING.txt", "GPL text", FileKind.Text, false);
        CorpusModels.AddFile(model, subject, "tools/net10.0/any/DemaConsulting.DotnetToolWrapper.dll", "wrapper", FileKind.Binary, true);
        CorpusModels.AddFile(model, subject, "tools/net10.0/any/DemaConsulting.PandocTool.dll", "tool", FileKind.Binary, true);
        var logging = CorpusModels.AddPackage(model, "Microsoft.Extensions.Logging", "9.0.0", "unknown supplier");
        CorpusModels.Depend(model, subject, logging.Key, DependencyScope.Runtime);
        pandocSha256 = pandoc.Hashes[HashAlgorithmId.Sha256]!;
        return model;
    }

    /// <summary>
    ///     Proves the hash file of the decoration through the public API: Pandoc declares
    ///     <c>hashes.sha512-file</c> instead of literal hashes, so a build need not pass the hashes of the upstream
    ///     archive in, and the document gets the SHA-256 and SHA-512 of the file in both formats and stays valid.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Apply_HashFileDecoration_HashesComeFromTheArchive()
    {
        // Arrange: the upstream archive on disk, outside the package, and the PandocTool package model
        var archive = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N") + "-pandoc-windows-x86_64.zip");
        var bytes = Encoding.UTF8.GetBytes("pandoc upstream archive");
        File.WriteAllBytes(archive, bytes);
        try
        {
            var model = PandocToolPackage(out _);
            var document = Document(model);
            var decoration = SbomDecoration.Parse(
                "schema: sbommark-decoration/1\ncomponents:\n  - id: pandoc\n    name: Pandoc\n    version: '3.9'\n" +
                "    purl: pkg:github/jgm/pandoc@3.9\n    hashes:\n      sha512-file: '" + archive + "'\n" +
                "relationships:\n  - { from: subject, type: contains, to: pandoc }\n",
                "pandoc.decoration.yaml",
                null);

            // Act: apply, then save both formats
            var warnings = document.Apply(decoration);
            var (cdx, _) = Save(document, SbomFormat.CycloneDx);
            var (spdx, _) = Save(document, SbomFormat.Spdx);

            // Assert: the component has the hashes of the file, and both formats carry them
            Assert.Empty(warnings);
            var sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
            var sha512 = Convert.ToHexStringLower(System.Security.Cryptography.SHA512.HashData(bytes));
            var pandoc = model.Components["pkg:github/jgm/pandoc@3.9"];
            Assert.Equal((sha256, sha512), (pandoc.Hashes[HashAlgorithmId.Sha256], pandoc.Hashes[HashAlgorithmId.Sha512]));
            foreach (var bytesOfFormat in new[] { cdx, spdx })
            {
                var json = Encoding.UTF8.GetString(bytesOfFormat);
                Assert.Contains(sha256, json, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(sha512, json, StringComparison.OrdinalIgnoreCase);
            }

            Assert.Empty(model.Validate());
        }
        finally
        {
            File.Delete(archive);
        }
    }

    /// <summary>
    ///     Proves that a decoration takes the license text and the copyright from files of the package through the public
    ///     API: generating the package of a repackaged Pandoc with <c>license-text-file</c> and <c>copyright-file</c>
    ///     gives notices that print the text read from the RTF file instead of a link, and a copyright that is the line
    ///     of the shipped file.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_TextFilesDecoration_NoticesCarryLicenseTextAndCopyrightFromThePackage()
    {
        // Arrange: a package that ships the files, and the decoration that reads them
        using var fixture = new Generation.PackageFixture();
        var package = fixture.WriteNupkg(
            "demaconsulting.pandoctool.1.0.0.nupkg",
            Generation.PackageFixture.Nuspec("DemaConsulting.PandocTool", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["win-x64/pandoc.exe"] = Generation.PackageFixture.Binary("pandoc"),
                ["docs/COPYING.rtf"] = Encoding.ASCII.GetBytes(RtfTextTests.PandocShaped),
                ["docs/COPYRIGHT.txt"] = Generation.PackageFixture.Text("Pandoc\nCopyright (C) 2006-2024 John Example\n"),
            },
            "DemaConsulting.PandocTool.nuspec");
        var decoration = SbomDecoration.Parse(
            """
            schema: sbommark-decoration/1
            components:
              - id: pandoc
                name: Pandoc
                version: "3.9"
                purl: pkg:github/jgm/pandoc@3.9
                license: GPL-2.0-or-later
                concluded-license: GPL-2.0-or-later
                license-text-file: docs/COPYING.rtf
                copyright-file: docs/COPYRIGHT.txt
                copyright-pattern: "^Copyright"
                files: [ "win-x64/**", "docs/**" ]
            """,
            "pandoc.decoration.yaml",
            null);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = "2026-01-02T03:04:05Z",
            ConformanceProfiles = [],
            Decoration = decoration,
        });
        using var notices = new StringWriter();
        result.Document.WriteThirdPartyNotices(notices, new SbomNoticesOptions());

        // Assert: the notices print the text of the RTF file and the copyright of the shipped file
        var text = notices.ToString();
        Assert.Contains("Everyone may copy this text verbatim.", text, StringComparison.Ordinal);
        Assert.Contains("Copyright (C) 2006-2024 John Example", text, StringComparison.Ordinal);
        Assert.DoesNotContain("The text of this license is at", text, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == SbomSeverity.Error);
    }

    /// <summary>
    ///     Proves that the PandocTool decoration adds Pandoc, the wrapper and the SDK, moves the binaries under the
    ///     components that contain them, matches the file hash, and gives valid CycloneDX and SPDX documents.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SbomMarkCore_Apply_PandocDecoration_PandocContainedWithFiles()
    {
        // Arrange: the package model, and the decoration with the CI variables (including the binary's hash)
        var model = PandocToolPackage(out var sha256);
        var document = Document(model);
        var variables = new Dictionary<string, string>
        {
            ["pandoc-version"] = "3.9",
            ["pandoc-sha256"] = sha256,
            ["wrapper-version"] = "1.2.3",
            ["dotnet-sdk-version"] = "10.0.100",
        };
        var decoration = SbomDecoration.Parse(PandocDecoration, "pandoc.decoration.yaml", variables);

        // Act: apply, then save both formats
        var warnings = document.Apply(decoration);
        Export("pandoc-decorated", document);
        var (cdx, _) = Save(document, SbomFormat.CycloneDx);
        var (spdx, _) = Save(document, SbomFormat.Spdx);

        // Assert: no warnings, and the read-only view lists the new components
        Assert.Empty(warnings);
        var pandocInfo = Assert.Single(document.Components, c => c.Name == "Pandoc");
        Assert.Equal(("3.9", "pkg:github/jgm/pandoc@3.9", "John MacFarlane"), (pandocInfo.Version, pandocInfo.Purl, pandocInfo.Supplier));
        Assert.Equal("GPL-2.0-or-later", pandocInfo.License);
        Assert.Contains(document.Subject!.DependsOn, c => c.Name == "Pandoc");
        Assert.Equal("Microsoft Corporation", Assert.Single(document.Components, c => c.Name == "Microsoft.Extensions.Logging").Supplier);

        // Assert: the binary sits under Pandoc and its hash matches the declared one; the other files stay
        var pandoc = model.Components["pkg:github/jgm/pandoc@3.9"];
        var binary = model.Files["file:win-x64/pandoc.exe"];
        Assert.Equal(pandoc.Hashes[HashAlgorithmId.Sha256], binary.Hashes[HashAlgorithmId.Sha256]);
        var subject = model.Subject!.Key;
        Assert.Contains(new Relationship(pandoc.Key, RelationshipKind.Contains, null, binary.Key), model.Relationships);
        Assert.Contains(new Relationship(subject, RelationshipKind.Contains, null, pandoc.Key), model.Relationships);
        Assert.DoesNotContain(new Relationship(subject, RelationshipKind.Contains, null, binary.Key), model.Relationships);
        Assert.Contains(new Relationship(subject, RelationshipKind.Contains, null, "file:win-x64/COPYING.txt"), model.Relationships);
        var wrapper = model.Components["pkg:github/demaconsulting/dotnettoolwrapper@1.2.3"];
        Assert.Contains(
            new Relationship(wrapper.Key, RelationshipKind.Contains, null, "file:tools/net10.0/any/DemaConsulting.DotnetToolWrapper.dll"),
            model.Relationships);

        // Assert: GPL concluded with the decoration provenance, incomplete dependencies, SDK as a build dependency
        Assert.Equal(LicenseProvenance.Decoration, pandoc.ConcludedProvenance);
        Assert.Equal(Completeness.Incomplete, pandoc.DependencyCompleteness);
        Assert.Contains(
            new Relationship(subject, RelationshipKind.DependsOn, DependencyScope.Build, "pkg:generic/dotnet-sdk@10.0.100", "Used to package DemaConsulting.PandocTool"),
            model.Relationships);
        Assert.Empty(model.Validate());

        // Assert: CycloneDX is valid, Pandoc is a component with its hash and the decoration provenance
        var cdxText = Encoding.UTF8.GetString(cdx);
        Assert.Empty(await OfficialSchemas.ValidateCycloneDxAsync(cdxText));
        var cdxRoot = JsonElement.Parse(cdxText);
        var cdxPandoc = AllCdxComponents(cdxRoot).First(c => Text(c, "name") == "Pandoc");
        Assert.Equal("pkg:github/jgm/pandoc@3.9", Text(cdxPandoc, "purl"));
        Assert.Contains(Array(cdxPandoc, "components"), c => Array(c, "hashes").Any(h => Text(h, "content") == sha256));
        Assert.Contains(AllCdxComponents(cdxRoot), c => Text(c, "name") == ".NET SDK" && Text(c, "scope") == "excluded");

        // Assert: SPDX is valid, Pandoc is a package that has the file, contains relationship from the subject
        var spdxText = Encoding.UTF8.GetString(spdx);
        Assert.Empty(await OfficialSchemas.ValidateSpdxAsync(spdxText));
        var spdxRoot = JsonElement.Parse(spdxText);
        var spdxPandoc = SpdxPackage(spdxRoot, "Pandoc");
        Assert.Equal("GPL-2.0-or-later", Text(spdxPandoc, "licenseDeclared"));
        Assert.Equal("GPL-2.0-or-later", Text(spdxPandoc, "licenseConcluded"));
        Assert.Single(Array(spdxPandoc, "hasFiles"));
        Assert.NotEmpty(SpdxRelationships(spdxRoot, null, "CONTAINS", Text(spdxPandoc, "SPDXID")));
        IntegrationTests.AssertSpdxSemantics("pandoc-decorated", spdxRoot);
    }

    /// <summary>
    ///     Proves that a decoration file with an unsupported schema version is rejected and nothing is applied.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Apply_UnsupportedSchemaVersion_Rejected()
    {
        // Act: parse a version 2 file
        var exception = Assert.Throws<SbomException>(() => SbomDecoration.Parse(
            "schema: sbommark-decoration/2\ncomponents: []\n",
            "future.yaml",
            null));

        // Assert: SBM4002 names the version and the supported one
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM4002", diagnostic.Code);
        Assert.Contains("'2'", diagnostic.Message);
        Assert.Contains("sbommark-decoration/1", diagnostic.Message);
        Assert.StartsWith("future.yaml(", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that a YAML anchor in a decoration file is rejected under the strict profile.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Apply_YamlAnchor_Rejected()
    {
        // Act: parse a file that shares a party through an anchor and an alias
        var exception = Assert.Throws<SbomException>(() => SbomDecoration.Parse(
            """
            schema: sbommark-decoration/1
            components:
              - id: a
                name: A
                supplier: &dema { organization: DEMA Consulting }
              - id: b
                name: B
                supplier: *dema
            """,
            "anchors.yaml",
            null));

        // Assert: the anchor and the alias are SBM4003 with positions
        Assert.Equal(["SBM4003", "SBM4003"], exception.Diagnostics.Select(d => d.Code).ToArray());
        Assert.All(exception.Diagnostics, d => Assert.StartsWith("anchors.yaml(", d.Location));
    }

    /// <summary>
    ///     Proves that a decoration file nested beyond the limit, even a hundred thousand levels deep, is rejected through
    ///     the public API with SBM4001 at its position, without ending the process (decision D71).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Apply_DecorationNestedBeyondLimit_RejectedSbm4001()
    {
        // Arrange: a component name nested 65 levels deep (with the top level and the list), and 100,000 levels
        const string head = "schema: sbommark-decoration/1\ncomponents:\n  - id: a\n    name: ";
        var justBeyond = head + new string('[', 62) + new string(']', 62) + "\n";
        var farBeyond = head + new string('[', 100_000) + new string(']', 100_000) + "\n";

        // Act: parse both through the public API
        var near = Assert.Throws<SbomException>(() => SbomDecoration.Parse(justBeyond, "deep.yaml", null));
        var far = Assert.Throws<SbomException>(() => SbomDecoration.Parse(farBeyond, "deeper.yaml", null));

        // Assert: SBM4001 at the level that exceeds the limit, which the message names
        var nearDiagnostic = Assert.Single(near.Diagnostics);
        var farDiagnostic = Assert.Single(far.Diagnostics);
        Assert.Equal(("SBM4001", "deep.yaml(4,72)"), (nearDiagnostic.Code, nearDiagnostic.Location));
        Assert.Equal(("SBM4001", "deeper.yaml(4,72)"), (farDiagnostic.Code, farDiagnostic.Location));
        Assert.Contains("maximum nesting depth of 64", farDiagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that applying a decoration to a loaded foreign document is a revision: the saved document has the
    ///     next document version, contains the added component, and keeps the source family.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Apply_LoadedDocument_SavesAsRevision()
    {
        // Arrange: a loaded CycloneDX document, saved unchanged first
        var path = Fixture("Foreign", "dotnet-cyclonedx-16.cdx.json");
        var unchanged = SbomDocument.Load(path);
        var before = JsonElement.Parse(Save(unchanged, SbomFormat.CycloneDx).Bytes);
        var document = SbomDocument.Load(path);

        // Act: add a bundled tool
        var decoration = SbomDecoration.Parse(
            "schema: sbommark-decoration/1\ncomponents:\n  - id: bundled\n    name: Bundled Tool\n    version: '1.0'\n    purl: pkg:generic/bundled@1.0\n"
            + "relationships:\n  - { from: subject, type: depends-on, to: bundled }\n",
            "bundled.yaml",
            null);
        Assert.Empty(document.Apply(decoration));
        var after = JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes);

        // Assert: the component is listed and the view sees it, and the revision has the next document version
        Assert.Contains(document.Components, c => c.Name == "Bundled Tool");
        Assert.Contains(AllCdxComponents(after), c => Text(c, "name") == "Bundled Tool");
        Assert.Equal(before.GetProperty("version").GetInt32() + 1, after.GetProperty("version").GetInt32());
    }
}
