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

using System.Text.RegularExpressions;
using System.Xml.Linq;
using DemaConsulting.SbomMark.Tests.Generation;

namespace DemaConsulting.SbomMark.Tests;

/// <summary>
///     Keeps the example of the packaged API reference (the <c>ApiMarkLibraryDescription</c> of the core library
///     project, shown on the landing page of <c>api/api.md</c>) compiling and working: the test runs the same calls on
///     fixture files.
/// </summary>
public partial class ApiReferenceExampleTests
{
    /// <summary>
    ///     Matches a diagnostic code with its documented severity in the collapsed documentation text.
    /// </summary>
#if NET7_0_OR_GREATER
    [GeneratedRegex(@"SBM(\d{4}) \((error|warning|info)[,)]")]
    private static partial Regex DocumentedCode();
#else
    private static readonly Regex DocumentedCodeInstance = new(@"SBM(\d{4}) \((error|warning|info)[,)]");

    private static Regex DocumentedCode() => DocumentedCodeInstance;
#endif

    /// <summary>
    ///     Matches a run of whitespace, which the documentation text collapses to one space.
    /// </summary>
#if NET7_0_OR_GREATER
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
#else
    private static readonly Regex WhitespaceInstance = new(@"\s+");

    private static Regex Whitespace() => WhitespaceInstance;
#endif

    /// <summary>
    ///     Proves that the calls of the landing-page example compile against the public API and work together:
    ///     generate the SBOM of a package, embed it, verify it, then load, check and list an SBOM.
    /// </summary>
    [Fact]
    public void SbomMarkCore_ApiReference_GenerateEmbedVerifyLoadCheck_RunsAsDocumented()
    {
        // Arrange: a package, its restore data and the package folders, as the example names them
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);

        // Act: generate the SBOM of the package from the package and the restore data of its project
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            PackageFolders = [fixture.Packages],
            Timestamp = GenerationScenarios.Timestamp,
        });

        // Act: warnings and information come back as coded diagnostics
        var codes = new List<string>();
        foreach (var diagnostic in result.Diagnostics)
        {
            codes.Add(diagnostic.ToString());
        }

        // Act: embed the CycloneDX and SPDX SBOMs in the package and check that they still describe it
        NupkgSbom.Embed(package, result.Document, new SbomEmbedOptions());
        var findings = NupkgSbom.Verify(package);

        // Act: load an SBOM (the format is detected from the content), check it and list its components
        var sbomPath = Path.Join(fixture.Root, "bom.cdx.json");
        result.Document.Save(sbomPath, SbomFormat.CycloneDx);
        var document = SbomDocument.Load(sbomPath);
        var problems = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] });
        var lines = new List<string>();
        foreach (var component in document.Components)
        {
            lines.Add(component.Name + " " + component.Version + " " + component.License);
        }

        // Assert: the package verifies, the document round-trips and the check ran
        Assert.Empty(findings);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == SbomSeverity.Error);
        Assert.Equal(codes.Count, result.Diagnostics.Count);
        Assert.Equal(SbomFormat.CycloneDx, document.Format);
        Assert.Equal("Fixture.Lib", document.Subject?.Name);
        Assert.Equal(document.Components.Count, lines.Count);
        Assert.NotNull(problems);
    }

    /// <summary>
    ///     Proves that the diagnostic catalog of the API reference (the documentation of
    ///     <c>SbomDiagnostic.Code</c>) lists every code of the diagnostic catalog, once, with its fixed severity, so
    ///     that the hand-written reference cannot drift from the code.
    /// </summary>
    [Fact]
    public void SbomMarkCore_ApiReference_EveryDiagnosticCode_IsDocumentedOnceWithItsSeverity()
    {
        // Arrange: the XML documentation of the code property, as ApiMark reads it
        var xmlPath = Path.ChangeExtension(typeof(SbomDiagnostic).Assembly.Location, ".xml");
        Assert.True(File.Exists(xmlPath), $"The documentation file {xmlPath} is next to the assembly");
        var member = XDocument.Load(xmlPath).Descendants("member")
            .Single(m => (string?)m.Attribute("name") == "P:DemaConsulting.SbomMark.SbomDiagnostic.Code");
        var text = Whitespace().Replace(member.Value, " ");

        // Act: the codes with their documented severities
        var documented = DocumentedCode().Matches(text)
            .Cast<Match>()
            .GroupBy(m => "SBM" + m.Groups[1].Value)
            .ToDictionary(g => g.Key, g => g.Select(m => m.Groups[2].Value).ToList());

        // Assert: every catalog code is documented once with its severity, and nothing else is
        var expected = DiagnosticCatalog.Codes.ToList();
        Assert.Equal(expected, documented.Keys.Order(StringComparer.Ordinal).ToList());
        foreach (var code in expected)
        {
            var severity = Assert.Single(documented[code]);
            Assert.Equal(DiagnosticCatalog.SeverityOf(code).ToString().ToLowerInvariant(), severity);
        }
    }

    /// <summary>
    ///     The complete decoration file of the <c>SbomDecoration</c> documentation, word for word.
    /// </summary>
    private const string DocumentedDecoration = """
        schema: sbommark-decoration/1
        variables:
          pandoc-version: "3.9"
        components:
          - id: pandoc
            name: Pandoc
            version: ${pandoc-version}
            kind: application
            supplier: { organization: John MacFarlane, url: "https://pandoc.org" }
            manufacturer: { organization: John MacFarlane }
            originator: { person: John MacFarlane, email: jgm@berkeley.edu }
            license: GPL-2.0-or-later
            concluded-license: GPL-2.0-or-later
            copyright: Copyright John MacFarlane
            description: Universal document converter
            homepage: "https://pandoc.org"
            download: "https://github.com/jgm/pandoc/releases"
            source: "https://github.com/jgm/pandoc"
            purl: pkg:github/jgm/pandoc@${pandoc-version}
            cpe: "cpe:2.3:a:pandoc:pandoc:3.9:*:*:*:*:*:*:*"
            hashes:
              sha256: "0000000000000000000000000000000000000000000000000000000000000000"
            filename: pandoc.exe
            dependencies-complete: false
            files: [ "tools/pandoc/**" ]
          - id: acme-sdk
            name: Acme SDK
            version: "2.0"
            license: LicenseRef-acme
            license-text: The Acme SDK may only be used with Acme products.
        overrides:
          - match: { purl: "pkg:nuget/Newtonsoft.Json@13.0.3" }
            supplier: { organization: Newtonsoft }
            license: MIT
            concluded-license: MIT
            scope: runtime
          - match: { name: "Microsoft.*" }
            supplier: { organization: Microsoft Corporation, url: "https://www.microsoft.com" }
            dependencies-complete: true
        relationships:
          - { from: subject, type: depends-on, to: pandoc, scope: build }
          - { from: subject, type: depends-on, to: acme-sdk }
          - { from: acme-sdk, type: depends-on, to: "purl:pkg:github/jgm/pandoc@${pandoc-version}", comment: Runs it }
        """;

    /// <summary>
    ///     Proves that the documented decoration file is valid and that the documented way to create an SBOM from
    ///     scratch (a folder SBOM plus a decoration that adds the components) works: the added components, their
    ///     licenses and the dependencies of the subject appear in the view and in both saved formats.
    /// </summary>
    [Fact]
    public void SbomMarkCore_ApiReference_DecorationFileOnFolder_CreatesDocumentFromScratch()
    {
        // Arrange: a folder with the file that the decoration selects, and the documented decoration
        using var fixture = new PackageFixture();
        var folder = Path.Join(fixture.Root, "publish");
        Directory.CreateDirectory(Path.Join(folder, "tools", "pandoc"));
        File.WriteAllText(Path.Join(folder, "tools", "pandoc", "pandoc.exe"), "binary");
        var decoration = SbomDecoration.Parse(DocumentedDecoration, "extras.decoration.yaml", null);

        // Act: generate the folder SBOM with the decoration, as the SbomDocument documentation shows
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.0.0",
            Supplier = "My Company",
            Timestamp = GenerationScenarios.Timestamp,
            Decoration = decoration,
        });

        // Assert: both added components are in the view, with their licenses and as dependencies of the subject
        var document = result.Document;
        var pandoc = Assert.Single(document.Components, c => c.Name == "Pandoc");
        var acme = Assert.Single(document.Components, c => c.Name == "Acme SDK");
        Assert.Equal("GPL-2.0-or-later", pandoc.License);
        Assert.Equal("LicenseRef-acme", acme.License);
        Assert.Contains(pandoc, document.Subject!.DependsOn);
        Assert.Contains(acme, document.Subject.DependsOn);

        // Assert: the two overrides matched nothing here (warnings), the glob matched the file, nothing is an error
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM4007");
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM4008");
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == SbomSeverity.Error);
        using var cycloneDx = new MemoryStream();
        using var spdx = new MemoryStream();
        Assert.DoesNotContain(document.Save(cycloneDx, SbomFormat.CycloneDx), d => d.Severity == SbomSeverity.Error);
        Assert.DoesNotContain(document.Save(spdx, SbomFormat.Spdx), d => d.Severity == SbomSeverity.Error);
    }

    /// <summary>
    ///     Proves the license semantics that the documentation states: an override <c>license</c> sets the declared
    ///     license, which the view shows only while the component has no concluded license, and an override
    ///     <c>concluded-license</c> sets the license that the view shows.
    /// </summary>
    [Fact]
    public void SbomMarkCore_ApiReference_LicenseOverride_DeclaredVersusConcluded()
    {
        // Arrange: a generated document whose dependency Declared.Pkg has a declared license and no concluded one
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(GenerationScenarios.Options(package, assets)).Document;
        Assert.Equal("Apache-2.0", Assert.Single(document.Components, c => c.Name == "Declared.Pkg").License);

        // Act and assert: the declared license is what the view shows while there is no concluded license
        document.Apply(SbomDecoration.Parse(
            "schema: sbommark-decoration/1\noverrides:\n  - { match: { name: Declared.Pkg }, license: BSD-3-Clause }\n",
            "declared",
            null));
        Assert.Equal("BSD-3-Clause", Assert.Single(document.Components, c => c.Name == "Declared.Pkg").License);

        // Act and assert: once a concluded license exists, an override of the declared one no longer changes the view
        document.Apply(SbomDecoration.Parse(
            "schema: sbommark-decoration/1\noverrides:\n  - { match: { name: Declared.Pkg }, concluded-license: MIT }\n",
            "concluded",
            null));
        document.Apply(SbomDecoration.Parse(
            "schema: sbommark-decoration/1\noverrides:\n  - { match: { name: Declared.Pkg }, license: Apache-2.0 }\n",
            "declared-again",
            null));
        Assert.Equal("MIT", Assert.Single(document.Components, c => c.Name == "Declared.Pkg").License);
    }

    /// <summary>
    ///     Proves the timestamp statements of the documentation: a fixed <c>Timestamp</c> gives byte-identical output
    ///     and the timestamp is set (the current time) when none is given.
    /// </summary>
    [Fact]
    public void SbomMarkCore_ApiReference_Timestamp_FixedGivesIdenticalBytesAndDefaultIsSet()
    {
        // Arrange: a package and its restore data
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);

        // Act: generate twice with the fixed timestamp, and once without one
        string Save(string? timestamp)
        {
            var options = GenerationScenarios.Options(package, assets);
            var document = SbomGenerator.Generate(new SbomGenerationOptions
            {
                PackagePath = options.PackagePath,
                PackageFolders = options.PackageFolders,
                Assets = options.Assets,
                Timestamp = timestamp,
            }).Document;
            using var stream = new MemoryStream();
            document.Save(stream, SbomFormat.CycloneDx);
            return Convert.ToBase64String(stream.ToArray());
        }

        var first = Save(GenerationScenarios.Timestamp);
        var second = Save(GenerationScenarios.Timestamp);
        var unset = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = GenerationScenarios.Options(package, assets).PackageFolders,
            Assets = GenerationScenarios.Options(package, assets).Assets,
        }).Document;

        // Assert: identical bytes with the fixed timestamp, and a timestamp is recorded without one
        Assert.Equal(first, second);
        Assert.NotNull(unset.Timestamp);
    }

    /// <summary>
    ///     Proves that the license policy file of the <c>SbomCheckOptions</c> documentation is valid and that
    ///     findings with error severity are returned, not thrown.
    /// </summary>
    [Fact]
    public void SbomMarkCore_ApiReference_LicensePolicy_DocumentedFileChecksDocument()
    {
        // Arrange: a document, and the documented policy that does not allow the license of a dependency
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        var document = SbomGenerator.Generate(GenerationScenarios.Options(package, assets)).Document;
        var policy = Path.Join(fixture.Root, "license-policy.yaml");
        File.WriteAllText(
            policy,
            "schema: sbommark-license-policy/1\nallow: [MIT, BSD-3-Clause]\ndeny: [GPL-3.0-only, AGPL-3.0-only]\n"
            + "noassertion: error\nexceptions:\n  - match: Legacy.Library\n    reason: Reviewed by legal on 2026-01-15\n");

        // Act: check with the policy
        var findings = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"], LicensePolicyPath = policy });

        // Assert: Apache-2.0 is not on the allow list, and the finding is an error that was returned
        Assert.Contains(findings, f => f.Code == "SBM7302" && f.Severity == SbomSeverity.Error);
    }
}
