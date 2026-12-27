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


using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Generation;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Subsystem tests of decoration during generation: <see cref="SbomGenerationOptions.Decoration"/> on fixture
///     packages, including build-only packages that generation leaves out.
/// </summary>
public class DecorationGenerationTests
{
    /// <summary>
    ///     The first line of every test decoration.
    /// </summary>
    private const string Header = "schema: sbommark-decoration/1\n";

    /// <summary>
    ///     Creates generation options for the tool-like fixture, with a decoration.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <param name="assets">The assets file path.</param>
    /// <param name="decoration">The decoration text after the schema line, or null for none.</param>
    /// <param name="includeBuild">Whether build-only packages are included.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions OptionsWith(string package, string assets, string? decoration, bool includeBuild) =>
        new()
        {
            PackagePath = package,
            PackageFolders = [Path.Join(Path.GetDirectoryName(Path.GetFullPath(assets))!, "packages")],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            IncludeBuildDependencies = includeBuild,
            Decoration = decoration == null ? null : SbomDecoration.Parse(Header + decoration, "gen.yaml", null),
        };

    /// <summary>
    ///     Proves that a decoration in the generation options is applied to the generated document, with its
    ///     warnings in the result.
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_DecorationApplied_WarningsInResult()
    {
        // Arrange / Act: add a bundled tool, correct a supplier, and include an override that matches nothing
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var result = SbomGenerator.Generate(OptionsWith(package, assets, """
            components:
              - id: pandoc
                name: Pandoc
                version: "3.9"
                purl: pkg:github/jgm/pandoc@3.9
                supplier: { person: John MacFarlane }
                license: GPL-2.0-or-later
                concluded-license: GPL-2.0-or-later
            relationships:
              - { from: subject, type: depends-on, to: pandoc }
            overrides:
              - match: { name: Mono.Cecil }
                supplier: { organization: Cecil Project }
              - match: { name: Absent.Package }
                supplier: unknown
            """, includeBuild: true));

        // Assert: the component and the corrected supplier are in the document, and the warning is reported
        var model = ModelOf(result);
        Assert.Equal(LicenseProvenance.Decoration, Find(model, "Pandoc").ConcludedProvenance);
        Assert.Contains(model.Relationships, r => r.From == SubjectOf(model).Key && r.To == "pkg:github/jgm/pandoc@3.9");
        Assert.Equal("Cecil Project", Find(model, "Mono.Cecil").Supplier!.Name);
        Assert.Equal("Pandoc", Assert.Single(result.Document.Components, c => c.Name == "Pandoc").Name);
        Assert.Equal("SBM4007", Assert.Single(result.Diagnostics, d => d.Code.StartsWith("SBM4", StringComparison.Ordinal)).Code);
    }

    /// <summary>
    ///     Proves the embedded-data scenario of decision D59 end to end: a decoration adds embedded data that the
    ///     package contains and the upstream data it was derived from; both formats are written without a warning
    ///     (data kind, relationship comments, derived-from), and the BSI rules about files do not examine the embedded
    ///     content, while it is still in scope for the other rules.
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_EmbeddedDataDerivedFrom_BothFormatsWithoutWarnings()
    {
        // Arrange: embedded data contained by the package, derived from upstream data, each with a creator and licenses
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var options = OptionsWith(package, assets, """
            components:
              - id: lexicon
                name: Contoso.Lexicon.Data
                version: "1.0"
                kind: data
                purl: pkg:generic/contoso.lexicon.data@1.0
                manufacturer: { organization: Contoso, url: "https://contoso.example" }
                supplier: { organization: Contoso, url: "https://contoso.example" }
                license: CC-BY-4.0
                concluded-license: CC-BY-4.0
                dependencies-complete: true
              - id: wordlist
                name: Contoso.Wordlist
                version: "2024"
                kind: data
                purl: pkg:generic/contoso.wordlist@2024
                manufacturer: { organization: Contoso Research, url: "https://research.contoso.example" }
                license: CC-BY-4.0
                concluded-license: CC-BY-4.0
                dependencies-complete: true
            relationships:
              - { from: subject, type: contains, to: lexicon, comment: Compiled into the assembly as an embedded resource }
              - { from: lexicon, type: derived-from, to: wordlist, comment: Adapted and compiled into a binary format }
            """, includeBuild: true);
        options = new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            PackageFolders = options.PackageFolders,
            Assets = options.Assets,
            Timestamp = options.Timestamp,
            IncludeBuildDependencies = true,
            Decoration = options.Decoration,
            ConformanceProfiles = ["bsi-tr-03183-2"],
        };

        // Act: generate, then save in both formats
        var result = SbomGenerator.Generate(options);
        var saved = new[] { SbomFormat.CycloneDx, SbomFormat.Spdx }.ToDictionary(
            format => format,
            format =>
            {
                using var stream = new MemoryStream();
                var diagnostics = result.Document.Save(stream, format);
                return (Json: System.Text.Encoding.UTF8.GetString(stream.ToArray()), Diagnostics: diagnostics);
            });

        // Assert: nothing at warning level or above is returned by either save, which is what TreatWarningsAsErrors
        // would fail on, and the only information is the SPDX kind note
        Assert.All(saved.Values, s => Assert.DoesNotContain(s.Diagnostics, d => d.Severity >= SbomSeverity.Warning));
        Assert.Equal("SBM2019", Assert.Single(saved[SbomFormat.Spdx].Diagnostics, d => d.Code.StartsWith("SBM2", StringComparison.Ordinal)).Code);
        Assert.DoesNotContain(saved[SbomFormat.CycloneDx].Diagnostics, d => d.Code.StartsWith("SBM2", StringComparison.Ordinal));

        // Assert: CycloneDX has the data type and SPDX the OTHER purpose with a comment on DESCENDANT_OF
        using var cyclonedx = System.Text.Json.JsonDocument.Parse(saved[SbomFormat.CycloneDx].Json);
        Assert.Contains(
            cyclonedx.RootElement.GetProperty("components").EnumerateArray(),
            c => c.GetProperty("name").GetString() == "Contoso.Lexicon.Data" && c.GetProperty("type").GetString() == "data");
        using var spdx = System.Text.Json.JsonDocument.Parse(saved[SbomFormat.Spdx].Json);
        Assert.Contains(
            spdx.RootElement.GetProperty("packages").EnumerateArray(),
            p => p.GetProperty("name").GetString() == "Contoso.Lexicon.Data" && p.GetProperty("primaryPackagePurpose").GetString() == "OTHER");
        Assert.Contains(
            spdx.RootElement.GetProperty("relationships").EnumerateArray(),
            r => r.GetProperty("relationshipType").GetString() == "DESCENDANT_OF" &&
                 r.GetProperty("comment").GetString() == "Adapted and compiled into a binary format");

        // Assert: the BSI file rules do not name the embedded content, which still ships and is examined
        var bsi = result.Diagnostics.Where(d => d.Code.StartsWith("SBM72", StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(bsi, d => d.Message.Contains("Contoso", StringComparison.Ordinal));
        Assert.Contains(ModelOf(result).Relationships, r => r.Kind == RelationshipKind.DerivedFrom);
    }

    /// <summary>
    ///     Proves that a binary that a decoration attributes with a <c>files</c> glob of a component or of an override
    ///     is not reported as unattributed (SBM3016), while a binary that no decoration names still is.
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_FilesAttributedByDecoration_NoSbm3016()
    {
        // Arrange: three stray binaries; the decoration names two of them (a component and an override of the tool)
        using var fixture = new PackageFixture();
        var (_, assets) = ToolBundlingProjectReferences(fixture);
        var package = fixture.WriteNupkg(
            "stray.1.0.0.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Tool", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/DemaConsulting.Fixture.Tool.dll"] = PackageFixture.Binary("tool"),
                ["win-x64/helper.exe"] = PackageFixture.Binary("helper"),
                ["tools/net10.0/any/Wrapper.dll"] = PackageFixture.Binary("wrapper"),
                ["tools/net10.0/any/Mystery.dll"] = PackageFixture.Binary("mystery"),
            },
            "DemaConsulting.Fixture.Tool.nuspec");

        // Act
        var without = SbomGenerator.Generate(OptionsWith(package, assets, null, includeBuild: true));
        var with = SbomGenerator.Generate(OptionsWith(package, assets, """
            components:
              - id: helper
                name: Helper
                version: "1.0"
                files: [ "win-x64/*.exe" ]
            overrides:
              - match: { name: Mono.Cecil }
                files: [ "tools/net10.0/any/Wrapper.dll" ]
            """, includeBuild: true));

        // Assert: three binaries without the decoration; only the unnamed one with it, and the files moved
        var before = Assert.Single(without.Diagnostics, d => d.Code == "SBM3016");
        Assert.Contains("helper.exe", before.Message, StringComparison.Ordinal);
        Assert.Contains("Wrapper.dll", before.Message, StringComparison.Ordinal);
        var after = Assert.Single(with.Diagnostics, d => d.Code == "SBM3016");
        Assert.Contains("Mystery.dll", after.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("helper.exe", after.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Wrapper.dll", after.Message, StringComparison.Ordinal);
        var model = ModelOf(with);
        Assert.True(ContainsFile(model, Find(model, "Helper"), "win-x64/helper.exe"));
        Assert.True(ContainsFile(model, Find(model, "Mono.Cecil"), "tools/net10.0/any/Wrapper.dll"));
    }

    /// <summary>
    ///     Proves that an override whose match finds no component attributes nothing, so its files glob does not hide
    ///     the binary from SBM3016, and the unmatched override is reported (SBM4007).
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_OverrideMatchingNothing_StillSbm3016()
    {
        // Arrange: a stray binary that only an unmatched override names
        using var fixture = new PackageFixture();
        var (_, assets) = ToolBundlingProjectReferences(fixture);
        var package = fixture.WriteNupkg(
            "stray.1.0.0.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Tool", "1.0.0", "<authors>DEMA Consulting</authors><license type=\"expression\">MIT</license>"),
            new Dictionary<string, byte[]>
            {
                ["tools/net10.0/any/DemaConsulting.Fixture.Tool.dll"] = PackageFixture.Binary("tool"),
                ["tools/net10.0/any/Wrapper.dll"] = PackageFixture.Binary("wrapper"),
            },
            "DemaConsulting.Fixture.Tool.nuspec");

        // Act
        var result = SbomGenerator.Generate(OptionsWith(package, assets, """
            overrides:
              - match: { name: Absent.Package }
                files: [ "tools/net10.0/any/Wrapper.dll" ]
            """, includeBuild: true));

        // Assert
        Assert.Contains("Wrapper.dll", Assert.Single(result.Diagnostics, d => d.Code == "SBM3016").Message, StringComparison.Ordinal);
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM4007");
    }

    /// <summary>
    ///     Proves that a decoration that cannot be applied fails the generation with its error code.
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_CollidingDecoration_ThrowsSbm4006()
    {
        // Arrange: a decoration component with the purl of a package that the build already lists
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var mono = Find(ModelOf(SbomGenerator.Generate(Options(package, assets))), "Mono.Cecil");
        var options = OptionsWith(
            package,
            assets,
            $"components:\n  - id: dup\n    name: Dup\n    purl: pkg:nuget/Mono.Cecil@{mono.Version}\n",
            includeBuild: true);

        // Act / Assert
        var exception = Assert.Throws<SbomException>(() => SbomGenerator.Generate(options));
        Assert.Equal("SBM4006", Assert.Single(exception.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the license of the subject is evaluated after the decoration like the license of any other component:
    ///     a package without a license gives one SBM3004 (and SBM3010) without a decoration, and a decoration override that
    ///     states the license gives neither (decision D51); a concluded license alone resolves SBM3004 but not SBM3010.
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_SubjectLicenseFromDecoration_ResolvesSbm3004()
    {
        // Arrange: a package whose nuspec states no license
        using var fixture = new PackageFixture();
        var (_, assets) = ToolBundlingProjectReferences(fixture);
        var package = fixture.WriteNupkg(
            "unlicensed.1.0.0.nupkg",
            PackageFixture.Nuspec("DemaConsulting.Fixture.Tool", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]> { ["tools/net10.0/any/DemaConsulting.Fixture.Tool.dll"] = PackageFixture.Binary("tool") },
            "DemaConsulting.Fixture.Tool.nuspec");

        // Act
        var plain = SbomGenerator.Generate(OptionsWith(package, assets, null, includeBuild: true));
        var declared = SbomGenerator.Generate(OptionsWith(package, assets, "overrides:\n  - match: { name: DemaConsulting.Fixture.Tool }\n    license: MIT\n", includeBuild: true));
        var concluded = SbomGenerator.Generate(OptionsWith(package, assets, "overrides:\n  - match: { name: DemaConsulting.Fixture.Tool }\n    concluded-license: MIT\n", includeBuild: true));

        // Assert: one SBM3004 for the subject, not two, and none once the decoration states the license
        var warning = Assert.Single(plain.Diagnostics, d => d.Code == "SBM3004");
        Assert.Contains("DemaConsulting.Fixture.Tool", warning.Message, StringComparison.Ordinal);
        Assert.Contains("1 occurrence", warning.Message, StringComparison.Ordinal);
        Assert.Contains(plain.Diagnostics, d => d.Code == "SBM3010");
        Assert.DoesNotContain(declared.Diagnostics, d => d.Code is "SBM3004" or "SBM3010");
        Assert.DoesNotContain(concluded.Diagnostics, d => d.Code == "SBM3004");
        Assert.Contains(concluded.Diagnostics, d => d.Code == "SBM3010");
    }

    /// <summary>
    ///     Proves that an override that matches nothing is information, not a warning (decision D51): a decoration file
    ///     that several projects share matches in some of them only.
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_UnmatchedOverride_IsInformation()
    {
        // Arrange / Act
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var result = SbomGenerator.Generate(OptionsWith(package, assets, "overrides:\n  - match: { name: Absent.Package }\n    supplier: unknown\n", includeBuild: true));

        // Assert
        Assert.Equal(SbomSeverity.Info, Assert.Single(result.Diagnostics, d => d.Code == "SBM4007").Severity);
    }

    /// <summary>
    ///     Proves that an unresolved license is information (SBM3045) for build-only components and a warning (SBM3004) for
    ///     shipped ones, and that the scope the decoration leaves decides: a decoration that promotes a build-only package
    ///     to runtime makes its unresolved license a warning again (decision D50).
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_UnresolvedLicense_SeverityFollowsDecoratedScope()
    {
        // Arrange: two build-only packages whose nuspec names only the shared Microsoft license link
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        const string unresolved = "<authors>Fixture Authors</authors><licenseUrl>http://go.microsoft.com/fwlink/?LinkId=329770</licenseUrl>";
        fixture.AddCachedPackage("Microsoft.SourceLink.GitHub", "10.0.100", unresolved, new Dictionary<string, byte[]> { ["build/Microsoft.SourceLink.GitHub.props"] = PackageFixture.Text("<Project />") });
        fixture.AddCachedPackage("SonarAnalyzer.CSharp", "10.0.0", unresolved, new Dictionary<string, byte[]> { ["analyzers/dotnet/cs/SonarAnalyzer.dll"] = PackageFixture.Binary("sonar") });

        // Act
        var plain = SbomGenerator.Generate(OptionsWith(package, assets, null, includeBuild: true));
        var promoted = SbomGenerator.Generate(OptionsWith(
            package,
            assets,
            "overrides:\n  - match: { name: SonarAnalyzer.CSharp }\n    scope: runtime\n",
            includeBuild: true));

        // Assert: without the decoration both are information and nothing is a warning
        Assert.DoesNotContain(plain.Diagnostics, d => d.Code == "SBM3004");
        var info = Assert.Single(plain.Diagnostics, d => d.Code == "SBM3045");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("SonarAnalyzer.CSharp", info.Message, StringComparison.Ordinal);
        Assert.Contains("Microsoft.SourceLink.GitHub", info.Message, StringComparison.Ordinal);

        // Assert: with the promotion the analyzer is the warning and the other package stays information
        var warning = Assert.Single(promoted.Diagnostics, d => d.Code == "SBM3004");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("SonarAnalyzer.CSharp", warning.Message, StringComparison.Ordinal);
        var rest = Assert.Single(promoted.Diagnostics, d => d.Code == "SBM3045");
        Assert.Contains("Microsoft.SourceLink.GitHub", rest.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("SonarAnalyzer.CSharp", rest.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that, with build-only packages left out, an override that names one by purl keeps it and promotes it
    ///     to shipped, while the others stay out and are named in SBM3013.
    /// </summary>
    [Fact]
    public void DecorationGeneration_BuildDependenciesOff_PurlOverridePromotesLeftOutPackage()
    {
        // Arrange: the analyzer that generation classifies as build-only
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var sonar = Find(ModelOf(SbomGenerator.Generate(Options(package, assets))), "SonarAnalyzer.CSharp");

        // Act: leave build packages out, but promote the analyzer by purl
        var result = SbomGenerator.Generate(OptionsWith(
            package,
            assets,
            $"overrides:\n  - match: {{ purl: 'pkg:nuget/SonarAnalyzer.CSharp@{sonar.Version}' }}\n    scope: runtime\n",
            includeBuild: false));

        // Assert: the analyzer is shipped now, the other build tool is still left out and named
        var model = ModelOf(result);
        var promoted = Find(model, "SonarAnalyzer.CSharp");
        Assert.Equal([DependencyScope.Runtime], Scopes(model, promoted));
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Microsoft.SourceLink.GitHub");
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == "SBM3013");
        Assert.Contains("Microsoft.SourceLink.GitHub", diagnostic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("SonarAnalyzer.CSharp", diagnostic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM4007");
    }

    /// <summary>
    ///     Proves that a relationship that names a left-out package by purl keeps it, and that a broad name override
    ///     without a scope does not undo the exclusion.
    /// </summary>
    [Fact]
    public void DecorationGeneration_BuildDependenciesOff_RelationshipKeepsPackageNamePatternDoesNot()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var link = Find(ModelOf(SbomGenerator.Generate(Options(package, assets))), "Microsoft.SourceLink.GitHub");

        // Act: a supplier override by name pattern (no scope) and a relationship by purl
        var result = SbomGenerator.Generate(OptionsWith(
            package,
            assets,
            "overrides:\n  - match: { name: 'Sonar*' }\n    supplier: { organization: Sonar }\n"
            + $"relationships:\n  - {{ from: subject, type: depends-on, scope: build, to: 'purl:pkg:nuget/Microsoft.SourceLink.GitHub@{link.Version}' }}\n",
            includeBuild: false));

        // Assert: the related package is kept, the pattern kept nothing and warns that it matched nothing
        var model = ModelOf(result);
        Assert.Contains(model.Components.Values, c => c.Name == "Microsoft.SourceLink.GitHub");
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "SonarAnalyzer.CSharp");
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM4007");
    }

    /// <summary>
    ///     Proves the acceptance of the hash file end to end: a decoration file next to a download outside the package
    ///     gives the component the same SHA-256 and SHA-512 as computing them independently, in both formats, the file
    ///     is found relative to the decoration file wherever the process runs, and a missing file is SBM4011 from the
    ///     generator.
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_HashFile_SameHashesAsIndependentComputationInBothFormats()
    {
        // Arrange: a decoration file whose path points to a download that sits outside its own folder
        using var fixture = new PackageFixture();
        var (package, assets) = ToolBundlingProjectReferences(fixture);
        var bytes = System.Text.Encoding.UTF8.GetBytes("the upstream pandoc archive");
        var downloads = Path.Join(fixture.Root, "downloads");
        Directory.CreateDirectory(downloads);
        File.WriteAllBytes(Path.Join(downloads, "pandoc-3.9.zip"), bytes);
        var folder = Path.Join(fixture.Root, "decoration");
        Directory.CreateDirectory(folder);
        var path = Path.Join(folder, "pandoc.decoration.yaml");
        File.WriteAllText(path, Header + """
            variables: { pandoc-version: "3.9" }
            components:
              - id: pandoc
                name: Pandoc
                version: ${pandoc-version}
                purl: pkg:github/jgm/pandoc@${pandoc-version}
                hashes:
                  sha512-file: ../downloads/pandoc-${pandoc-version}.zip
            """);
        var sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
        var sha512 = Convert.ToHexStringLower(System.Security.Cryptography.SHA512.HashData(bytes));
        SbomGenerationOptions With(SbomDecoration decoration) => new()
        {
            PackagePath = package,
            PackageFolders = [Path.Join(Path.GetDirectoryName(Path.GetFullPath(assets))!, "packages")],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = Timestamp,
            Decoration = decoration,
        };

        // Act: generate with the decoration, and save both formats
        var result = SbomGenerator.Generate(With(SbomDecoration.Load(path)));
        var saved = new[] { SbomFormat.CycloneDx, SbomFormat.Spdx }.Select(format =>
        {
            using var stream = new MemoryStream();
            result.Document.Save(stream, format);
            return System.Text.Encoding.UTF8.GetString(stream.ToArray());
        }).ToList();

        // Assert: the model and both formats carry the hashes of the file, in the case that the writers use
        var pandoc = Find(ModelOf(result), "Pandoc");
        Assert.Equal(sha256, pandoc.Hashes[HashAlgorithmId.Sha256]);
        Assert.Equal(sha512, pandoc.Hashes[HashAlgorithmId.Sha512]);
        Assert.All(saved, json => Assert.Contains(sha512, json, StringComparison.OrdinalIgnoreCase));
        Assert.All(saved, json => Assert.Contains(sha256, json, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == SbomSeverity.Error);

        // Act / Assert: with the download gone, the generator throws SBM4011 and names the path
        File.Delete(Path.Join(downloads, "pandoc-3.9.zip"));
        var exception = Assert.Throws<SbomException>(() => SbomGenerator.Generate(With(SbomDecoration.Load(path))));
        Assert.Equal("SBM4011", Assert.Single(exception.Diagnostics).Code);
        Assert.Contains("pandoc-3.9.zip", exception.Diagnostics[0].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The decoration of the text file scenarios: Pandoc with its license text and copyright from files of the
    ///     package.
    /// </summary>
    private const string PandocTextFiles = """
        components:
          - id: pandoc
            name: Pandoc
            version: "3.9"
            purl: pkg:github/jgm/pandoc@3.9
            supplier: { person: John Example }
            license: GPL-2.0-or-later
            concluded-license: GPL-2.0-or-later
            license-text-file: docs/COPYING.rtf
            copyright-file: docs/COPYRIGHT.txt
            copyright-pattern: "^Copyright"
            files: [ "win-x64/**", "docs/**" ]
        """;

    /// <summary>
    ///     The copyright line of the package of <see cref="TextFilesPackage"/>.
    /// </summary>
    private const string PandocCopyright = "Copyright (C) 2006-2024 John Example <jgm at example dot org>";

    /// <summary>
    ///     Writes a Pandoc-shaped package: a native binary, a license as RTF and a copyright file.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="payload">Receives the payload by path, which a folder test writes out.</param>
    /// <returns>The package path.</returns>
    private static string TextFilesPackage(PackageFixture fixture, out Dictionary<string, byte[]> payload)
    {
        payload = new Dictionary<string, byte[]>
        {
            ["win-x64/pandoc.exe"] = PackageFixture.Binary("pandoc"),
            ["docs/COPYING.rtf"] = System.Text.Encoding.ASCII.GetBytes(RtfTextTests.PandocShaped),
            ["docs/COPYRIGHT.txt"] = PackageFixture.Text("Pandoc\n\n" + PandocCopyright + "\nSome other line\n"),
        };
        return fixture.WriteNupkg(
            "demaconsulting.pandoctool.1.0.0.nupkg",
            PackageFixture.Nuspec(
                "DemaConsulting.PandocTool",
                "1.0.0",
                "<authors>DEMA Consulting</authors><description>Pandoc</description><license type=\"expression\">GPL-2.0-or-later</license>" +
                "<projectUrl>https://example.org/pandoc</projectUrl>"),
            payload,
            "DemaConsulting.PandocTool.nuspec");
    }

    /// <summary>
    ///     Saves a document in a format.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="format">The format.</param>
    /// <returns>The text.</returns>
    private static string SaveText(SbomDocument document, SbomFormat format)
    {
        using var stream = new MemoryStream();
        document.Save(stream, format);
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    ///     Proves the acceptance of the text files end to end: the notices of a generated package carry the license
    ///     text that was read from the (RTF) file and the copyright from the file; both saved formats carry them and
    ///     are valid under the official schemas; and a document that is saved and loaded again keeps the texts and
    ///     saves identically.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DecorationGeneration_Generate_TextFiles_NoticesAndBothFormatsCarryTheTexts()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = TextFilesPackage(fixture, out _);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            Timestamp = Timestamp,
            ConformanceProfiles = [],
            Decoration = SbomDecoration.Parse(Header + PandocTextFiles, "gen.yaml", null),
        });
        var pandoc = Find(ModelOf(result), "Pandoc");
        Corpus.TestSupport.Export("pandoc-text-files", result.Document);
        var cyclone = SaveText(result.Document, SbomFormat.CycloneDx);
        var spdx = SaveText(result.Document, SbomFormat.Spdx);
        using var notices = new StringWriter();
        result.Document.WriteThirdPartyNotices(notices, new SbomNoticesOptions());

        // Assert: the model, with the copyright of the file and the text of the listed license
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == SbomSeverity.Error);
        Assert.Equal(PandocCopyright, pandoc.Copyright);
        Assert.Equal(RtfTextTests.PandocShapedText, ModelOf(result).ExtractedLicenses["GPL-2.0-or-later"].Text);

        // Assert: CycloneDX has license.text on the license object, SPDX has the carrier entry and the copyright
        using var cdx = System.Text.Json.JsonDocument.Parse(cyclone);
        var component = cdx.RootElement.GetProperty("components").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Pandoc");
        var license = component.GetProperty("licenses").EnumerateArray().First().GetProperty("license");
        Assert.Equal("GPL-2.0-or-later", license.GetProperty("id").GetString());
        Assert.Equal(RtfTextTests.PandocShapedText, license.GetProperty("text").GetProperty("content").GetString());
        Assert.Equal(PandocCopyright, component.GetProperty("copyright").GetString());
        using var spdxDocument = System.Text.Json.JsonDocument.Parse(spdx);
        var extracted = Assert.Single(spdxDocument.RootElement.GetProperty("hasExtractedLicensingInfos").EnumerateArray());
        Assert.Equal("LicenseRef-sbommark-text-GPL-2.0-or-later", extracted.GetProperty("licenseId").GetString());
        Assert.Equal(RtfTextTests.PandocShapedText, extracted.GetProperty("extractedText").GetString());
        Assert.Contains(spdxDocument.RootElement.GetProperty("packages").EnumerateArray(), p =>
            p.GetProperty("name").GetString() == "Pandoc" && p.GetProperty("copyrightText").GetString() == PandocCopyright);

        // Assert: both are valid under the official schemas, and the SPDX semantic rules hold
        Assert.Empty(await Corpus.OfficialSchemas.ValidateCycloneDxAsync(cyclone));
        Assert.Empty(await Corpus.OfficialSchemas.ValidateSpdxAsync(spdx));
        IntegrationTests.AssertSpdxSemantics("pandoc-text-files", spdxDocument.RootElement);

        // Assert: the notices have the text of the file instead of the link, with the component that uses it
        var text = notices.ToString();
        Assert.Contains("EXAMPLE LICENSE", text, StringComparison.Ordinal);
        Assert.Contains("Everyone may copy this text verbatim.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("The text of this license is at", text, StringComparison.Ordinal);
        Assert.Contains("Used by: Pandoc", text, StringComparison.Ordinal);

        // Assert: each saved format loads back with the text under the listed identifier (not under the carrier), and
        // a save in the same format carries it again, so that the text survives any number of revisions
        foreach (var (format, saved) in new[] { (SbomFormat.CycloneDx, cyclone), (SbomFormat.Spdx, spdx) })
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(saved));
            var loaded = SbomDocument.Load(stream);
            Assert.Equal(RtfTextTests.PandocShapedText, loaded.Model.ExtractedLicenses["GPL-2.0-or-later"].Text);
            Assert.DoesNotContain(loaded.Model.ExtractedLicenses.Keys, k => k.StartsWith("LicenseRef-sbommark-text-", StringComparison.Ordinal));
            var again = SaveText(loaded, format);
            using var second = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(again));
            Assert.Equal(RtfTextTests.PandocShapedText, SbomDocument.Load(second).Model.ExtractedLicenses["GPL-2.0-or-later"].Text);
            Assert.Contains(format == SbomFormat.Spdx ? "LicenseRef-sbommark-text-GPL-2.0-or-later" : "\"text\"", again, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the texts are read from a payload folder as well, and that a license text file that the folder
    ///     does not hold is SBM4012 from the generator, naming the file.
    /// </summary>
    [Fact]
    public void DecorationGeneration_Generate_TextFilesFromFolder_ReadOrSbm4012()
    {
        // Arrange: the payload of the package written out as a folder
        using var fixture = new PackageFixture();
        _ = TextFilesPackage(fixture, out var payload);
        var folder = Path.Join(fixture.Root, "payload");
        foreach (var pair in payload)
        {
            var path = Path.Join(folder, pair.Key.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, pair.Value);
        }

        SbomGenerationOptions With(string decoration) => new()
        {
            PayloadDirectory = folder,
            SubjectName = "PandocTool",
            SubjectVersion = "1.0.0",
            Timestamp = Timestamp,
            ConformanceProfiles = [],
            Decoration = SbomDecoration.Parse(Header + decoration, "gen.yaml", null),
        };

        // Act
        var result = SbomGenerator.Generate(With(PandocTextFiles));

        // Assert: the folder gives the same texts
        Assert.Equal(PandocCopyright, Find(ModelOf(result), "Pandoc").Copyright);
        Assert.Equal(RtfTextTests.PandocShapedText, ModelOf(result).ExtractedLicenses["GPL-2.0-or-later"].Text);

        // Act / Assert: a file that the folder does not hold
        var exception = Assert.Throws<SbomException>(() => SbomGenerator.Generate(With(PandocTextFiles.Replace("docs/COPYING.rtf", "docs/MISSING.rtf", StringComparison.Ordinal))));
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM4012", diagnostic.Code);
        Assert.Contains("docs/MISSING.rtf", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <see cref="SbomDocument.Apply(SbomDecoration)"/>, which has no package to read from, reports
    ///     a component that names a text file as SBM4012 and leaves the document unchanged, while a decoration without
    ///     the keys still applies.
    /// </summary>
    [Fact]
    public void DecorationGeneration_DocumentApply_TextFiles_Sbm4012WithoutAPackage()
    {
        // Arrange: a generated document
        using var fixture = new PackageFixture();
        var package = TextFilesPackage(fixture, out _);
        var document = SbomGenerator.Generate(new SbomGenerationOptions { PackagePath = package, Timestamp = Timestamp, ConformanceProfiles = [] }).Document;
        var before = SaveText(document, SbomFormat.CycloneDx);

        // Act / Assert: the keys cannot be resolved
        var exception = Assert.Throws<SbomException>(() => document.Apply(SbomDecoration.Parse(Header + PandocTextFiles, "apply.yaml", null)));
        Assert.Equal(2, exception.Diagnostics.Count);
        Assert.All(exception.Diagnostics, d => Assert.Equal("SBM4012", d.Code));
        Assert.Equal(before, SaveText(document, SbomFormat.CycloneDx));

        // Act / Assert: without the keys the same component applies
        Assert.Empty(document.Apply(SbomDecoration.Parse(Header + "components:\n  - id: pandoc\n    name: Pandoc\n    copyright: Copyright 2024 Example\n", "apply.yaml", null)));
    }
}
