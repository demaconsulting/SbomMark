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


using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests;

/// <summary>
///     System tests of SbomMarkCore: the behavior of the library through its public API, on the corpus models and
///     on SBOMs written by other tools.
/// </summary>
public partial class IntegrationTests
{
    /// <summary>
    ///     Gets the expression that finds a reference to an extracted license (source generated).
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(@"LicenseRef-[A-Za-z0-9.\-]+")]
    private static partial Regex LicenseRef();

    /// <summary>
    ///     The foreign fixtures that the library loads and saves again.
    /// </summary>
    public static readonly string[] ForeignFixtures =
    [
        "microsoft-reqstream.spdx.json",
        "spdxtool-pandoc.spdx.json",
        "spdx-annotated-23.spdx.json",
        "hand-made-14.cdx.json",
        "hand-made-15.cdx.json",
        "dotnet-cyclonedx-16.cdx.json",
        "dotnet-cyclonedx-17.cdx.json",
        "signed-cyclonedx-16.cdx.json",
    ];

    /// <summary>
    ///     Proves that the CycloneDX output of every corpus document and every re-saved foreign SBOM is valid against
    ///     the official CycloneDX 1.6 schema (vendored under <c>Fixtures/Schemas</c>), that the schema rejects a
    ///     document with an unknown component type, and exports the corpus for the CI validators.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SbomMarkCore_Save_CycloneDx_PassesOfficialSchema()
    {
        foreach (var (name, document) in CorpusDocuments())
        {
            // Arrange / Act: save the document as CycloneDX and export the corpus
            var (bytes, _) = Save(document, SbomFormat.CycloneDx);
            Export(name, document);

            // Assert: the official 1.6 schema accepts the output
            var violations = await OfficialSchemas.ValidateCycloneDxAsync(System.Text.Encoding.UTF8.GetString(bytes));
            Assert.True(violations.Count == 0, $"{name}: {string.Join("; ", violations)}");
        }

        // Assert: the negative control, a component of an unknown type, is rejected, so the schema is applied
        var control = System.Text.Encoding.UTF8.GetString(Save(Document(CorpusModels.FullPackage()), SbomFormat.CycloneDx).Bytes)
            .Replace("\"type\": \"library\"", "\"type\": \"gadget\"");
        Assert.NotEmpty(await OfficialSchemas.ValidateCycloneDxAsync(control));
    }

    /// <summary>
    ///     Proves that the SPDX output of every corpus document and every re-saved foreign SBOM passes the official
    ///     SPDX 2.3 JSON schema (vendored under <c>Fixtures/Schemas</c>) and the semantic rules that the official SPDX
    ///     validator checks, and that the schema rejects a document without its SPDX version.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SbomMarkCore_Save_Spdx_PassesSchemaAndSemanticRules()
    {
        foreach (var (name, document) in CorpusDocuments())
        {
            // Arrange / Act: save the document as SPDX
            var (bytes, _) = Save(document, SbomFormat.Spdx);
            var text = System.Text.Encoding.UTF8.GetString(bytes);

            // Assert: the schema accepts the output and the semantic rules hold
            var violations = await OfficialSchemas.ValidateSpdxAsync(text);
            Assert.True(violations.Count == 0, $"{name}: {string.Join("; ", violations)}");
            AssertSpdxSemantics(name, JsonElement.Parse(text));
        }

        // Assert: the negative control, a document without its SPDX version, is rejected, so the schema is applied
        var control = System.Text.Encoding.UTF8.GetString(Save(Document(CorpusModels.FullPackage()), SbomFormat.Spdx).Bytes)
            .Replace("\"spdxVersion\": \"SPDX-2.3\",", string.Empty);
        Assert.NotEmpty(await OfficialSchemas.ValidateSpdxAsync(control));
    }

    /// <summary>
    ///     Proves that both formats written from one document carry the same components, versions, identifiers,
    ///     hashes, licenses, suppliers, dependency relationships and completeness statements (complete dependencies that
    ///     are listed come back unknown from SPDX, which has no statement for them).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Save_BothFormats_SameNtiaContent()
    {
        // Arrange: the full package document
        var document = Document(CorpusModels.FullPackage());

        // Act: save it in both formats and load each file back
        var fromCycloneDx = Load(Save(document, SbomFormat.CycloneDx).Bytes).Model;
        var fromSpdx = Load(Save(document, SbomFormat.Spdx).Bytes).Model;

        // Assert: the content of each component, matched by purl, is the same in both files
        var cdx = fromCycloneDx.Components.Values.ToDictionary(c => c.Purl!);
        var spdx = fromSpdx.Components.Values.ToDictionary(c => c.Purl!);
        Assert.Equal(cdx.Keys.OrderBy(k => k, StringComparer.Ordinal), spdx.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var purl in cdx.Keys)
        {
            var a = cdx[purl];
            var b = spdx[purl];
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.Version, b.Version);
            Assert.Equal(a.Cpe, b.Cpe);
            Assert.Equal(a.Supplier?.Name, b.Supplier?.Name);
            Assert.Equal(a.Hashes.ToList(), b.Hashes.ToList());
            Assert.Equal(a.DeclaredLicense, b.DeclaredLicense);
            Assert.Equal(a.ConcludedLicense, b.ConcludedLicense);
            // SPDX has no statement for complete dependencies that are listed, so they come back unknown, and never
            // more complete than written
            var listed = Dependencies(fromCycloneDx, a).Any();
            Assert.Equal(
                a.DependencyCompleteness == Completeness.Complete && listed ? Completeness.Unknown : a.DependencyCompleteness,
                b.DependencyCompleteness);
            Assert.Equal(Dependencies(fromCycloneDx, a), Dependencies(fromSpdx, b));
        }

        // Assert: the files carry the same hashes
        Assert.Equal(
            fromCycloneDx.Files.Values.Select(f => (f.Path, string.Join(",", f.Hashes))).OrderBy(x => x.Path, StringComparer.Ordinal),
            fromSpdx.Files.Values.Select(f => (f.Path, string.Join(",", f.Hashes))).OrderBy(x => x.Path, StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that a Microsoft SBOM tool SPDX 2.2 manifest loads with its packages, files and creators.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Load_MicrosoftSpdx22Manifest_Succeeds()
    {
        // Act: load the manifest
        var document = SbomDocument.Load(Fixture("Foreign", "microsoft-reqstream.spdx.json"));

        // Assert: SPDX 2.2 with its subject, components and authors
        Assert.Equal(SbomFormat.Spdx, document.Format);
        Assert.Equal("2.2", document.FormatVersion);
        Assert.NotNull(document.Subject);
        Assert.Equal(14, document.Components.Count);
        Assert.Contains("DEMA Consulting", document.Authors);
        Assert.NotNull(document.Timestamp);
    }

    /// <summary>
    ///     Proves that CycloneDX 1.4, 1.5, 1.6 and 1.7 documents load with their versions, subjects and components.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Load_CycloneDx14To17_Succeeds()
    {
        foreach (var (file, version) in new[]
                 {
                     ("hand-made-14.cdx.json", "1.4"),
                     ("hand-made-15.cdx.json", "1.5"),
                     ("dotnet-cyclonedx-16.cdx.json", "1.6"),
                     ("dotnet-cyclonedx-17.cdx.json", "1.7"),
                 })
        {
            // Act: load the document
            var document = SbomDocument.Load(Fixture("Foreign", file));

            // Assert: CycloneDX of the expected version, with a subject and components
            Assert.Equal(SbomFormat.CycloneDx, document.Format);
            Assert.Equal(version, document.FormatVersion);
            Assert.NotNull(document.Subject);
            Assert.NotEmpty(document.Components);
        }
    }

    /// <summary>
    ///     Proves that an SpdxTool-decorated SBOM, which the official validator rejects as written, loads and saves
    ///     as valid SPDX.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Load_SpdxToolDecoratedSbom_Succeeds()
    {
        // Act: load the decorated SBOM and save it again
        var document = SbomDocument.Load(Fixture("Foreign", "spdxtool-pandoc.spdx.json"));
        var (bytes, _) = Save(document, SbomFormat.Spdx);

        // Assert: the content loaded, and the saved file satisfies the semantic rules
        Assert.Equal(SbomFormat.Spdx, document.Format);
        Assert.Equal(6, document.Components.Count);
        AssertSpdxSemantics("spdxtool-pandoc", JsonElement.Parse(bytes));
    }

    /// <summary>
    ///     Proves that a document of an unsupported format or version is rejected with SBM1004 naming the detected
    ///     format and version.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Load_UnsupportedVersion_ReportsFormatAndVersion()
    {
        foreach (var (file, expected) in new[]
                 {
                     ("cyclonedx-13.cdx.json", "CycloneDX 1.3"),
                     ("cyclonedx-18.cdx.json", "CycloneDX 1.8"),
                     ("spdx-30.spdx.json", "SPDX 3.0.1"),
                 })
        {
            // Act: load the unsupported document
            var exception = Assert.Throws<SbomException>(() => SbomDocument.Load(Fixture("Unsupported", file)));

            // Assert: SBM1004 names the detected format and version
            var diagnostic = Assert.Single(exception.Diagnostics);
            Assert.Equal("SBM1004", diagnostic.Code);
            Assert.Equal(SbomSeverity.Error, diagnostic.Severity);
            Assert.Contains(expected, diagnostic.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that SPDX annotations, which CycloneDX cannot carry, are reported as SBM2006 with their count when
    ///     the document is saved as CycloneDX.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Save_SpdxAnnotationsToCycloneDx_WarnsSbm2006()
    {
        // Arrange: an SPDX document with two annotations
        var document = SbomDocument.Load(Fixture("Foreign", "spdx-annotated-23.spdx.json"));

        // Act: save it as CycloneDX
        var (_, diagnostics) = Save(document, SbomFormat.CycloneDx);

        // Assert: one SBM2006 warning names the annotations and their count
        var warning = Assert.Single(diagnostics, d => d.Code == "SBM2006" && d.Message.Contains("annotations"));
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("2 occurrence(s)", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that saving the same document twice gives identical bytes in both formats.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Save_SameDocumentTwice_IdenticalBytes()
    {
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            // Arrange: two documents built from the same content
            var first = Document(CorpusModels.FullPackage());
            var second = Document(CorpusModels.FullPackage());

            // Act: save both
            var a = Save(first, format).Bytes;
            var b = Save(second, format).Bytes;

            // Assert: the bytes are identical
            Assert.Equal(a, b);
        }
    }

    /// <summary>
    ///     Proves that the output of the golden model matches the committed bytes on every operating system and target
    ///     framework.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Save_GoldenModel_MatchesCommittedBytes()
    {
        foreach (var (format, extension) in new[] { (SbomFormat.CycloneDx, ".cdx.json"), (SbomFormat.Spdx, ".spdx.json") })
        {
            // Arrange: the committed golden file
            var expected = File.ReadAllBytes(Fixture("Golden", "full-package" + extension));

            // Act: save the golden model
            var actual = Save(Document(CorpusModels.FullPackage()), format).Bytes;

            // Assert: the bytes match exactly
            Assert.True(expected.SequenceEqual(actual), $"full-package{extension} differs from the golden file");
        }
    }

    /// <summary>
    ///     Proves that the output and the diagnostics of every corpus document (the corpus models and the re-saved
    ///     foreign fixtures) match the committed golden files on every operating system and target framework.
    /// </summary>
    /// <remarks>
    ///     The golden files under <c>Fixtures/Golden/Corpus</c> were generated with the CycloneDX library implementation
    ///     of the formats, so they prove that SbomMark's own format types write the same bytes and diagnostics.
    /// </remarks>
    [Fact]
    public void SbomMarkCore_Save_CorpusDocuments_MatchCommittedBytes()
    {
        foreach (var (format, extension) in new[] { (SbomFormat.CycloneDx, ".cdx"), (SbomFormat.Spdx, ".spdx") })
        {
            foreach (var (name, document) in CorpusDocuments())
            {
                // Arrange: the committed bytes and diagnostics of the case; the golden files of a case are rewritten when
                // the update variable names the source folder (the output of a deliberate change, reviewed in the diff)
                if (UpdateGolden(name + extension, document, format))
                {
                    continue;
                }

                var expectedBytes = File.ReadAllBytes(Fixture("Golden", "Corpus", name + extension + ".json"));
                var expectedDiagnostics = File.ReadAllText(Fixture("Golden", "Corpus", name + extension + ".diagnostics.txt"))
                    .Replace("\r\n", "\n");

                // Act: save the document
                var (bytes, diagnostics) = Save(document, format);

                // Assert: the bytes and the load and save diagnostics match exactly
                Assert.True(expectedBytes.SequenceEqual(bytes), $"{name}{extension}.json differs from the golden file");
                Assert.Equal(expectedDiagnostics, DescribeDiagnostics(document.LoadDiagnostics, diagnostics));
            }
        }
    }

    /// <summary>
    ///     Rewrites the golden files of a case when the <c>SBOMMARK_UPDATE_GOLDEN</c> variable names the folder of the
    ///     test project sources (for example <c>test/DemaConsulting.SbomMark.Tests</c>).
    /// </summary>
    /// <param name="name">The case name with the format extension.</param>
    /// <param name="document">The document.</param>
    /// <param name="format">The format.</param>
    /// <returns>True when the files were rewritten.</returns>
    private static bool UpdateGolden(string name, SbomDocument document, SbomFormat format)
    {
        var source = Environment.GetEnvironmentVariable("SBOMMARK_UPDATE_GOLDEN");
        if (string.IsNullOrEmpty(source))
        {
            return false;
        }

        var (bytes, diagnostics) = Save(document, format);
        var folder = Path.Join(source, "Fixtures", "Golden", "Corpus");
        File.WriteAllBytes(Path.Join(folder, name + ".json"), bytes);
        File.WriteAllText(Path.Join(folder, name + ".diagnostics.txt"), DescribeDiagnostics(document.LoadDiagnostics, diagnostics));
        return true;
    }

    /// <summary>
    ///     Describes the load and save diagnostics of a document as the text of a golden diagnostics file.
    /// </summary>
    /// <param name="load">The load diagnostics.</param>
    /// <param name="save">The save diagnostics.</param>
    /// <returns>One line per diagnostic (<c>load</c> or <c>save</c>, code, severity and message), each ending in LF.</returns>
    internal static string DescribeDiagnostics(IEnumerable<SbomDiagnostic> load, IEnumerable<SbomDiagnostic> save) =>
        string.Concat(
            load.Select(d => $"load {d.Code} {d.Severity} {d.Message}\n")
                .Concat(save.Select(d => $"save {d.Code} {d.Severity} {d.Message}\n")));

    /// <summary>
    ///     Proves that a generated package document gets the serial number and namespace derived from the artifact
    ///     type and the package identity (decision D8), shared by both formats.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Save_GeneratedPackageModel_IdentityFromArtifactAndPackage()
    {
        // Arrange: the derivation of decision D8 for DemaConsulting.Sample 1.2.3
        var uuid = Uuid5.Create(
            "8353effb-aadd-4ae3-96fd-7d19cf1ad532",
            "sbommark-identity/1\nnupkg\npkg:nuget/demaconsulting.sample@1.2.3");

        // Act: save the generated package document in both formats
        var cdx = SaveJson(CorpusModels.FullPackage(), SbomFormat.CycloneDx).Root;
        var spdx = SaveJson(CorpusModels.FullPackage(), SbomFormat.Spdx).Root;

        // Assert: the serial number and the namespace carry the same derived UUID
        Assert.Equal("urn:uuid:" + uuid, Text(cdx, "serialNumber"));
        Assert.Equal(1, cdx.GetProperty("version").GetInt32());
        Assert.Equal($"https://spdx.org/spdxdocs/DemaConsulting.Sample-1.2.3-{uuid}", Text(spdx, "documentNamespace"));
    }

    /// <summary>
    ///     Proves that another package version gives another identity.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Save_DifferentPackageVersion_DifferentIdentity()
    {
        // Act: save two versions of the same package
        var first = SaveJson(CorpusModels.Minimal("1.0.0"), SbomFormat.CycloneDx).Root;
        var second = SaveJson(CorpusModels.Minimal("1.0.1"), SbomFormat.CycloneDx).Root;

        // Assert: the serial numbers differ
        Assert.NotEqual(Text(first, "serialNumber"), Text(second, "serialNumber"));
    }

    /// <summary>
    ///     Proves that the random-identity opt-in gives a new random serial number on every save.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Save_RandomIdentityRequested_DiffersPerSave()
    {
        // Arrange: a generated document that requests random identifiers
        var model = CorpusModels.Minimal("1.0.0");
        model.RandomIdentity = true;
        var document = Document(model);

        // Act: save it twice
        var first = JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes);
        var second = JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes);

        // Assert: the serial numbers differ and are version 4 UUIDs
        Assert.NotEqual(Text(first, "serialNumber"), Text(second, "serialNumber"));
        Assert.Equal('4', Text(first, "serialNumber")![23]);
    }

    /// <summary>
    ///     Proves that the CycloneDX output of a BSI-attributed document carries the BSI TR-03183-2 fields: the SBOM
    ///     creator with a URL and email, the component creator, the file name and classification, the deployable
    ///     hash and URI, the source URI, the licenses, the completeness statements and the timestamp.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Save_BsiAttributedModel_CycloneDxCarriesBsiFields()
    {
        // Act: save the BSI-attributed package as CycloneDX
        var root = SaveJson(CorpusModels.FullPackage(), SbomFormat.CycloneDx).Root;
        var metadata = root.GetProperty("metadata");
        var subject = metadata.GetProperty("component");
        var yaml = CdxComponent(root, "pkg:nuget/yamldotnet@16.3.0");

        // Assert: the SBOM creator with URL and email, and the timestamp
        Assert.Equal("https://www.demaconsulting.com", Array(metadata.GetProperty("manufacturer"), "url").Single().GetString());
        Assert.Equal("sbom@demaconsulting.com", Text(Array(metadata.GetProperty("manufacturer"), "contact").Single(), "email"));
        Assert.Equal("2026-12-01T12:00:00Z", Text(metadata, "timestamp"));

        // Assert: the component creator, file name, classification and licenses of the subject
        Assert.Equal("https://www.demaconsulting.com", Array(subject.GetProperty("manufacturer"), "url").Single().GetString());
        Assert.Equal(["demaconsulting.sample.1.2.3.nupkg"], Properties(subject, "bsi:component:filename"));
        Assert.Equal(["non-executable"], Properties(subject, "bsi:component:executable"));
        Assert.Equal(["archive"], Properties(subject, "bsi:component:archive"));
        Assert.Equal(["structured"], Properties(subject, "bsi:component:structured"));
        Assert.Equal(["MIT"], Properties(subject, "bsi:component:effectiveLicense"));
        Assert.Contains(Array(subject, "licenses"), l => Text(l.GetProperty("license"), "acknowledgement") == "concluded");

        // Assert: the deployable hash and URI, and the source URI
        var distribution = Array(yaml, "externalReferences").Single(r => Text(r, "type") == "distribution");
        Assert.Equal("SHA-512", Text(Array(distribution, "hashes").Single(), "alg"));
        Assert.Contains(Array(subject, "externalReferences"), r => Text(r, "type") == "vcs");
        Assert.Contains(Array(subject, "externalReferences"), r => Text(r, "type") == "source-distribution");

        // Assert: the completeness statements
        Assert.Contains(Array(root, "compositions"), c => Text(c, "aggregate") == "complete");
    }

    /// <summary>
    ///     Proves that a loaded SPDX document exposes the NTIA minimum elements.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Load_Spdx_ExposesNtiaElements()
    {
        // Act: load the annotated SPDX document
        var document = SbomDocument.Load(Fixture("Foreign", "spdx-annotated-23.spdx.json"));

        // Assert: format, timestamp, authors, subject and the component elements
        Assert.Equal(SbomFormat.Spdx, document.Format);
        Assert.Equal("2.3", document.FormatVersion);
        Assert.Equal(new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero), document.Timestamp);
        Assert.Equal(["Example Org", "John Smith"], document.Authors);
        var subject = Assert.IsType<ComponentInfo>(document.Subject);
        Assert.Equal("Example.App", subject.Name);
        Assert.Equal("1.0.0", subject.Version);
        Assert.Equal("Example Org", subject.Supplier);
        Assert.Equal("pkg:nuget/Example.App@1.0.0", subject.Purl);
        Assert.Equal("MIT", subject.License);
        Assert.Equal(
            ["Example.BuildTool", "Example.DevTool", "Example.Runtime"],
            subject.DependsOn.Select(d => d.Name).OrderBy(n => n, StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that a loaded CycloneDX document exposes the NTIA minimum elements.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Load_CycloneDx_ExposesNtiaElements()
    {
        // Act: load the CycloneDX 1.4 document
        var document = SbomDocument.Load(Fixture("Foreign", "hand-made-14.cdx.json"));

        // Assert: format, timestamp, authors, subject and the component elements
        Assert.Equal(SbomFormat.CycloneDx, document.Format);
        Assert.Equal("1.4", document.FormatVersion);
        Assert.Equal(new DateTimeOffset(2025, 3, 4, 5, 6, 7, TimeSpan.Zero), document.Timestamp);
        Assert.Equal(["Jane Doe"], document.Authors);
        var subject = Assert.IsType<ComponentInfo>(document.Subject);
        Assert.Equal("Legacy.App", subject.Name);
        Assert.Equal("4.0.0", subject.Version);
        Assert.Equal("pkg:nuget/Legacy.App@4.0.0", subject.Purl);
        Assert.Equal("Apache-2.0", subject.License);
        var library = Assert.Single(subject.DependsOn, d => d.Name == "Legacy.Lib");
        Assert.Equal("Library Supplier", library.Supplier);
        Assert.Equal("1.2.0", library.Version);
    }

    /// <summary>
    ///     Proves that no exported type of the core library exposes a type of a third-party library in its signatures.
    /// </summary>
    [Fact]
    public void SbomMarkCore_PublicApi_AllExportedTypes_ReferenceNoThirdPartyTypes()
    {
        // Arrange: the exported types of the core library
        var assembly = typeof(SbomDocument).Assembly;

        // Act: collect every type that appears in a public or protected signature
        var referenced = assembly.GetExportedTypes().SelectMany(SignatureTypes).ToList();

        // Assert: every referenced type comes from the core library or the framework
        var offending = referenced
            .Where(t => t.Assembly != assembly && !IsFrameworkAssembly(t.Assembly))
            .Select(t => t.FullName)
            .Distinct()
            .ToList();
        Assert.Empty(offending);
        Assert.NotEmpty(referenced);
    }

    /// <summary>
    ///     Proves that a document saved to a stream and loaded from a stream keeps its content.
    /// </summary>
    [Fact]
    public void SbomMarkCore_SaveLoad_Stream_RoundTripsContent()
    {
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            // Arrange: the full package document
            var document = Document(CorpusModels.FullPackage());

            // Act: save it to a stream and load it back
            using var stream = new MemoryStream();
            document.Save(stream, format);
            stream.Position = 0;
            var loaded = SbomDocument.Load(stream);

            // Assert: the format, the subject and the components came back
            Assert.Equal(format, loaded.Format);
            Assert.Equal("DemaConsulting.Sample", loaded.Subject?.Name);
            Assert.Equal(
                document.Components.Select(c => c.Purl).OrderBy(p => p, StringComparer.Ordinal),
                loaded.Components.Select(c => c.Purl).OrderBy(p => p, StringComparer.Ordinal));
        }
    }

    /// <summary>
    ///     Proves that a document saved to a file and loaded from the file keeps its content.
    /// </summary>
    [Fact]
    public void SbomMarkCore_SaveLoad_FilePath_RoundTripsContent()
    {
        // Arrange: the full package document and a temporary file
        var document = Document(CorpusModels.FullPackage());
        var path = Path.Join(Path.GetTempPath(), $"sbommark-{Guid.NewGuid():N}.json");
        try
        {
            // Act: save it to the file and load it back
            document.Save(path, SbomFormat.Spdx);
            var loaded = SbomDocument.Load(path);

            // Assert: the subject and the components came back
            Assert.Equal("DemaConsulting.Sample", loaded.Subject?.Name);
            Assert.Equal(document.Components.Count, loaded.Components.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Gets the corpus documents: every corpus model and every foreign fixture.
    /// </summary>
    /// <returns>The case names and documents.</returns>
    internal static IEnumerable<(string Name, SbomDocument Document)> CorpusDocuments() =>
        CorpusModels.Cases.Select(c => (c.Name, Document(c.Build())))
            .Concat(ForeignFixtures.Select(f =>
                (string.Concat("foreign-", f.AsSpan(0, f.IndexOf('.'))), SbomDocument.Load(Fixture("Foreign", f)))));

    /// <summary>
    ///     Checks the SPDX 2.3 semantic rules that the official validator checks.
    /// </summary>
    /// <param name="name">The case name, for messages.</param>
    /// <param name="root">The SPDX document.</param>
    internal static void AssertSpdxSemantics(string name, JsonElement root)
    {
        // Every file has a SHA-1
        var files = Array(root, "files").ToList();
        Assert.All(files, f => Assert.Contains(Array(f, "checksums"), c => Text(c, "algorithm") == "SHA1"));

        // filesAnalyzed is true exactly when the package lists files, and only then has a verification code
        foreach (var package in Array(root, "packages"))
        {
            var analyzed = package.TryGetProperty("filesAnalyzed", out var value) && value.GetBoolean();
            var hasFiles = Array(package, "hasFiles").Any();
            Assert.True(analyzed == hasFiles, $"{name}: {Text(package, "SPDXID")} filesAnalyzed does not match hasFiles");
            Assert.True(
                analyzed == package.TryGetProperty("packageVerificationCode", out _),
                $"{name}: {Text(package, "SPDXID")} verification code does not match filesAnalyzed");

            // Suppliers are prefixed
            var supplier = Text(package, "supplier");
            Assert.True(
                supplier is null or "NOASSERTION" || supplier.StartsWith("Organization: ", StringComparison.Ordinal) ||
                supplier.StartsWith("Person: ", StringComparison.Ordinal),
                $"{name}: supplier '{supplier}' is not prefixed");
        }

        // Creators, a DESCRIBES relationship and a whole-second timestamp
        var creation = root.GetProperty("creationInfo");
        Assert.NotEmpty(Array(creation, "creators"));
        Assert.NotEmpty(SpdxRelationships(root, "SPDXRef-DOCUMENT", "DESCRIBES", null));
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$", Text(creation, "created"));

        // Every license reference has an extracted-licensing entry with text
        var extracted = Array(root, "hasExtractedLicensingInfos")
            .ToDictionary(e => Text(e, "licenseId")!, e => Text(e, "extractedText"));
        var used = Array(root, "packages").Concat(files)
            .SelectMany(e => new[] { Text(e, "licenseDeclared"), Text(e, "licenseConcluded") })
            .Where(l => l != null)
            .SelectMany(l => LicenseRef().Matches(l!))
            .Select(m => m.Value)
            .Distinct();
        Assert.All(used, r => Assert.False(string.IsNullOrEmpty(extracted.GetValueOrDefault(r)), $"{name}: {r} has no text"));
    }

    /// <summary>
    ///     Gets the dependency purls of a component: depends-on and contained components.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>The ordered purls.</returns>
    private static List<string?> Dependencies(SbomModel model, SbomMark.Model.Component component) =>
        model.Relationships
            .Where(r => r.From == component.Key && model.Components.ContainsKey(r.To))
            .Select(r => model.Components[r.To].Purl)
            .Distinct()
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    ///     Enumerates the types that appear in the public and protected signatures of a type.
    /// </summary>
    /// <param name="type">The exported type.</param>
    /// <returns>The referenced types, with generic arguments and element types expanded.</returns>
    private static IEnumerable<Type> SignatureTypes(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                   BindingFlags.Static | BindingFlags.DeclaredOnly;
        var direct = new List<Type>();
        if (type.BaseType != null)
        {
            direct.Add(type.BaseType);
        }

        direct.AddRange(type.GetInterfaces());
        foreach (var member in type.GetMembers(flags))
        {
            switch (member)
            {
                case MethodBase method when method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly:
                    direct.AddRange(method.GetParameters().Select(p => p.ParameterType));
                    if (method is MethodInfo info)
                    {
                        direct.Add(info.ReturnType);
                    }

                    break;
                case FieldInfo field when field.IsPublic || field.IsFamily:
                    direct.Add(field.FieldType);
                    break;
                default:
                    break;
            }
        }

        return direct.SelectMany(Expand);

        // Expand arrays, references and generic arguments
        static IEnumerable<Type> Expand(Type t)
        {
            if (t.HasElementType)
            {
                return Expand(t.GetElementType()!);
            }

            return t.IsGenericType ? new[] { t }.Concat(t.GetGenericArguments().SelectMany(Expand)) : [t];
        }
    }

    /// <summary>
    ///     Checks whether an assembly belongs to the .NET framework.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    /// <returns>True for the base class library assemblies.</returns>
    private static bool IsFrameworkAssembly(Assembly assembly)
    {
        var name = assembly.GetName().Name ?? string.Empty;
        return name is "mscorlib" or "netstandard" or "System" or "System.Private.CoreLib" ||
               name.StartsWith("System.", StringComparison.Ordinal) ||
               name.StartsWith("Microsoft.", StringComparison.Ordinal);
    }

    /// <summary>
    ///     A CycloneDX 1.6 document with data that the model does not represent: services, vulnerabilities,
    ///     annotations, document and component properties, external references, a pedigree and a member of another
    ///     tool.
    /// </summary>
    private const string CycloneDxWithUnmappedData = """
        {
          "bomFormat": "CycloneDX",
          "specVersion": "1.6",
          "serialNumber": "urn:uuid:5c1a1d2e-0b7d-4b53-8d56-4f0a6d3c7e11",
          "version": 5,
          "metadata": {
            "timestamp": "2026-01-02T03:04:05Z",
            "component": { "type": "application", "bom-ref": "app", "name": "App", "version": "1.0.0" }
          },
          "components": [
            {
              "type": "library",
              "bom-ref": "lib",
              "name": "Lib",
              "version": "2.0.0",
              "mime-type": "application/octet-stream",
              "pedigree": { "notes": "Patched upstream." },
              "properties": [ { "name": "example:ring", "value": "inner" }, { "name": "example:ring", "value": "outer" } ],
              "externalReferences": [ { "type": "issue-tracker", "url": "https://example.com/issues" } ]
            }
          ],
          "services": [ { "bom-ref": "svc", "name": "Service", "endpoints": [ "https://example.com/api" ] } ],
          "dependencies": [ { "ref": "app", "dependsOn": [ "lib" ], "provides": [ "svc" ] }, { "ref": "lib" } ],
          "vulnerabilities": [ { "id": "CVE-2026-0001", "affects": [ { "ref": "lib" } ] } ],
          "annotations": [ { "subjects": [ "lib" ], "text": "Reviewed.", "timestamp": "2026-01-02T03:04:05Z" } ],
          "properties": [ { "name": "example:doc", "value": "kept" } ],
          "externalReferences": [ { "type": "website", "url": "https://example.com" } ]
        }
        """;

    /// <summary>
    ///     Proves that a CycloneDX 1.6 document saved as CycloneDX 1.6 keeps the services, vulnerabilities,
    ///     annotations, properties, external references and pedigree that the model does not represent, and warns
    ///     about nothing.
    /// </summary>
    [Fact]
    public void SbomMarkCore_RoundTrip_CycloneDx16_PreservesServicesAndProperties()
    {
        // Arrange: load the document with the unmapped data
        var document = Load(System.Text.Encoding.UTF8.GetBytes(CycloneDxWithUnmappedData));

        // Act: save it in its own format
        var (bytes, diagnostics) = Save(document, SbomFormat.CycloneDx);
        var root = JsonElement.Parse(bytes);

        // Assert: the data is restored, and no data is reported as dropped
        Assert.Empty(diagnostics);
        Assert.Equal("svc", Text(Array(root, "services").Single(), "bom-ref"));
        Assert.Equal("CVE-2026-0001", Text(Array(root, "vulnerabilities").Single(), "id"));
        Assert.Equal("Reviewed.", Text(Array(root, "annotations").Single(), "text"));
        Assert.Equal(["kept"], Properties(root, "example:doc"));
        Assert.Contains(Array(root, "externalReferences"), r => Text(r, "type") == "website");
        var lib = CdxComponent(root, "lib");
        Assert.Equal("Patched upstream.", Text(lib.GetProperty("pedigree"), "notes"));
        Assert.Equal("application/octet-stream", Text(lib, "mime-type"));
        Assert.Equal(["inner", "outer"], Properties(lib, "example:ring").OrderBy(v => v, StringComparer.Ordinal));
        Assert.Contains(Array(lib, "externalReferences"), r => Text(r, "type") == "issue-tracker");
        Assert.Equal("svc", Array(Array(root, "dependencies").Single(d => Text(d, "ref") == "app"), "provides").Single().GetString());

        // Assert: the restored document loads again and, saved once more, gives the same bytes
        Assert.Equal(bytes, Save(Load(bytes), SbomFormat.CycloneDx).Bytes);
    }

    /// <summary>
    ///     Proves that an SPDX document saved as SPDX keeps its annotations, the relationship types the model maps
    ///     onto one scope, and the relationship types it cannot represent.
    /// </summary>
    [Fact]
    public void SbomMarkCore_RoundTrip_Spdx23_PreservesAnnotationsAndRelationshipTypes()
    {
        // Arrange: the annotated SPDX 2.3 document, with DEV_DEPENDENCY_OF, BUILD_TOOL_OF and GENERATED_FROM
        var source = JsonElement.Parse(File.ReadAllText(Fixture("Foreign", "spdx-annotated-23.spdx.json")));
        var document = SbomDocument.Load(Fixture("Foreign", "spdx-annotated-23.spdx.json"));

        // Act: save it in its own format
        var (bytes, diagnostics) = Save(document, SbomFormat.Spdx);
        var root = JsonElement.Parse(bytes);

        // Assert: the annotations are restored, and nothing is reported as dropped
        Assert.Equal(2, Array(root, "annotations").Count());
        Assert.DoesNotContain(diagnostics, d => d.Code is "SBM2001" or "SBM2006" or "SBM2009");

        // Assert: every source relationship comes back with its type and direction
        static string Key(JsonElement r) =>
            Text(r, "spdxElementId") + " " + Text(r, "relationshipType") + " " + Text(r, "relatedSpdxElement");
        var written = new HashSet<string>(Array(root, "relationships").Select(Key), StringComparer.Ordinal);
        foreach (var relationship in Array(source, "relationships").Where(r => !Key(r).Contains("missing", StringComparison.Ordinal)))
        {
            Assert.Contains(Key(relationship), written);
        }
        Assert.Contains(written, w => w.Contains("GENERATED_FROM", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a Microsoft SBOM tool SPDX 2.2 manifest (the manifest of the ReqStream 2.0.0 package) saved as SPDX
    ///     keeps every file, package, checksum, license statement and relationship, as SPDX 2.3.
    /// </summary>
    [Fact]
    public void SbomMarkCore_RoundTrip_MicrosoftSpdx22Manifest_KeepsEverySourceFact()
    {
        // Arrange: the manifest and its document
        var source = JsonElement.Parse(File.ReadAllText(Fixture("Foreign", "microsoft-reqstream.spdx.json")));
        var document = SbomDocument.Load(Fixture("Foreign", "microsoft-reqstream.spdx.json"));

        // Act: save it as SPDX
        var (bytes, diagnostics) = Save(document, SbomFormat.Spdx);
        var root = JsonElement.Parse(bytes);

        // Assert: SPDX 2.3, one information diagnostic, and no dropped data
        Assert.Equal("SPDX-2.3", Text(root, "spdxVersion"));
        Assert.Equal(["SBM1103"], diagnostics.Select(d => d.Code));

        // Assert: every file keeps its SPDXID, checksums, license statements and copyright
        var files = Array(root, "files").ToDictionary(f => Text(f, "SPDXID")!, StringComparer.Ordinal);
        Assert.Equal(Array(source, "files").Count(), files.Count);
        foreach (var file in Array(source, "files"))
        {
            var written = files[Text(file, "SPDXID")!];
            Assert.Equal(Text(file, "fileName"), Text(written, "fileName"));
            Assert.Equal(file.GetProperty("checksums").GetRawText().Length, written.GetProperty("checksums").GetRawText().Length);
            Assert.Equal(
                Array(file, "licenseInfoInFiles").Select(l => l.GetString()),
                Array(written, "licenseInfoInFiles").Select(l => l.GetString()));
            Assert.Equal(Text(file, "copyrightText"), Text(written, "copyrightText"));
        }

        // Assert: every package keeps its identifiers, supplier and external references, and every relationship comes back
        var packages = Array(root, "packages").ToDictionary(p => Text(p, "SPDXID")!, StringComparer.Ordinal);
        foreach (var package in Array(source, "packages"))
        {
            var written = packages[Text(package, "SPDXID")!];
            Assert.Equal(Text(package, "name"), Text(written, "name"));
            Assert.Equal(Text(package, "versionInfo"), Text(written, "versionInfo"));
            Assert.Equal(Text(package, "supplier"), Text(written, "supplier"));
            Assert.Equal(Array(package, "externalRefs").Count(), Array(written, "externalRefs").Count());
        }

        static string Key(JsonElement r) =>
            Text(r, "spdxElementId") + " " + Text(r, "relationshipType") + " " + Text(r, "relatedSpdxElement");
        var relationships = new HashSet<string>(Array(root, "relationships").Select(Key), StringComparer.Ordinal);
        Assert.All(Array(source, "relationships").Select(Key), key => Assert.Contains(key, relationships));
    }

    /// <summary>
    ///     Proves that revising an SPDX document gives it a new namespace that is derived from the source namespace and
    ///     the revised content: the same edit gives the same namespace and another edit another one.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Revise_Spdx_NewDeterministicNamespace()
    {
        // Arrange: three loads of the Microsoft manifest, two of them edited in the same way and one in another way
        static SbomDocument Edited(string description)
        {
            var document = SbomDocument.Load(Fixture("Foreign", "microsoft-reqstream.spdx.json"));
            document.Model.Components.Values.First().Description = description;
            return document;
        }

        // Act: save the unchanged document (an upgrade to 2.3) and the edited documents
        var source = JsonElement.Parse(File.ReadAllText(Fixture("Foreign", "microsoft-reqstream.spdx.json")));
        var sourceNamespace = Text(source, "documentNamespace");
        static string NamespaceOf(SbomDocument document) =>
            Text(JsonElement.Parse(Save(document, SbomFormat.Spdx).Bytes), "documentNamespace")!;
        var upgraded = NamespaceOf(SbomDocument.Load(Fixture("Foreign", "microsoft-reqstream.spdx.json")));
        var first = NamespaceOf(Edited("A change."));
        var second = NamespaceOf(Edited("A change."));
        var other = NamespaceOf(Edited("Another change."));

        // Assert: every revision has a new namespace; the same edit gives the same one, another edit another one
        Assert.NotEqual(sourceNamespace, upgraded);
        Assert.NotEqual(sourceNamespace, first);
        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
        Assert.NotEqual(first, upgraded);
        Assert.Matches("^https://spdx\\.org/spdxdocs/.+-[0-9a-f]{8}-[0-9a-f]{4}-5[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$", first);
    }

    /// <summary>
    ///     Proves that saving an unchanged document in its own format keeps the identity of both families.
    /// </summary>
    [Fact]
    public void SbomMarkCore_NoOpSave_KeepsIdentity()
    {
        // Arrange: an unchanged SPDX 2.3 document and an unchanged CycloneDX 1.6 document
        var spdx = SbomDocument.Load(Fixture("Foreign", "spdx-annotated-23.spdx.json"));
        var cdx = SbomDocument.Load(Fixture("Foreign", "signed-cyclonedx-16.cdx.json"));

        // Act: save both unchanged
        var spdxRoot = JsonElement.Parse(Save(spdx, SbomFormat.Spdx).Bytes);
        var cdxResult = Save(cdx, SbomFormat.CycloneDx);
        var cdxRoot = JsonElement.Parse(cdxResult.Bytes);

        // Assert: the identity and the signature are kept, and the document is not modified
        Assert.False(spdx.IsModified);
        Assert.False(cdx.IsModified);
        Assert.Equal("https://example.com/spdx/annotated-sample-1", Text(spdxRoot, "documentNamespace"));
        Assert.Equal("urn:uuid:3e671687-395b-41f5-a30f-a58921a69b79", Text(cdxRoot, "serialNumber"));
        Assert.Equal(2, cdxRoot.GetProperty("version").GetInt32());
        Assert.True(cdxRoot.TryGetProperty("signature", out _));
        Assert.Empty(cdxResult.Diagnostics);
    }

    /// <summary>
    ///     Proves that a revised CycloneDX document keeps its serial number and increments its version, and that a
    ///     version upgrade is a revision too.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Revise_CycloneDx_VersionIncremented()
    {
        // Arrange: a modified CycloneDX 1.6 document, and a CycloneDX 1.5 document that is only upgraded
        var modified = SbomDocument.Load(Fixture("Foreign", "signed-cyclonedx-16.cdx.json"));
        modified.Model.Components.Values.First().Description = "A change.";
        var upgraded = SbomDocument.Load(Fixture("Foreign", "hand-made-15.cdx.json"));
        var sourceVersion = JsonElement.Parse(File.ReadAllText(Fixture("Foreign", "hand-made-15.cdx.json"))).GetProperty("version").GetInt32();

        // Act: save both
        var modifiedRoot = JsonElement.Parse(Save(modified, SbomFormat.CycloneDx).Bytes);
        var upgradedRoot = JsonElement.Parse(Save(upgraded, SbomFormat.CycloneDx).Bytes);

        // Assert: the serial numbers stay and the versions increment
        Assert.True(modified.IsModified);
        Assert.Equal("urn:uuid:3e671687-395b-41f5-a30f-a58921a69b79", Text(modifiedRoot, "serialNumber"));
        Assert.Equal(3, modifiedRoot.GetProperty("version").GetInt32());
        Assert.Equal(sourceVersion + 1, upgradedRoot.GetProperty("version").GetInt32());
    }

    /// <summary>
    ///     Proves that revising a document with an embedded signature removes the signature, with a warning.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Revise_SignedCycloneDx_SignatureRemovedWithWarning()
    {
        // Arrange: a signed document, modified
        var document = SbomDocument.Load(Fixture("Foreign", "signed-cyclonedx-16.cdx.json"));
        document.Model.Components.Values.First().Description = "A change.";

        // Act: save it
        var (bytes, diagnostics) = Save(document, SbomFormat.CycloneDx);
        var root = JsonElement.Parse(bytes);

        // Assert: neither the document signature nor the component signature is written, and SBM2017 warns
        Assert.False(root.TryGetProperty("signature", out _));
        Assert.All(AllCdxComponents(root), c => Assert.False(c.TryGetProperty("signature", out _)));
        var warning = Assert.Single(diagnostics, d => d.Code == "SBM2017");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("2 occurrence(s)", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a CycloneDX 1.7 document loads and is saved as CycloneDX 1.6 with an information diagnostic, a
    ///     warning for the data that exists only in 1.7, and valid 1.6 output.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SbomMarkCore_Save_CycloneDx17Source_Writes16AndReportsOnly17Data()
    {
        // Arrange: a dotnet-cyclonedx style 1.7 document with 1.7-only data
        var document = SbomDocument.Load(Fixture("Foreign", "dotnet-cyclonedx-17.cdx.json"));

        // Act: save it as CycloneDX
        var (bytes, diagnostics) = Save(document, SbomFormat.CycloneDx);
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        var root = JsonElement.Parse(text);

        // Assert: it loads as 1.7, is written as 1.6 with SBM1106, and reports the 1.7-only data
        Assert.Equal("1.7", document.FormatVersion);
        Assert.Equal("1.6", Text(root, "specVersion"));
        Assert.Contains(diagnostics, d => d.Code == "SBM1106" && d.Severity == SbomSeverity.Info);
        Assert.Contains(diagnostics, d => d.Code == "SBM2006" && d.Message.Contains("CycloneDX 1.7 only data"));
        Assert.Contains(diagnostics, d => d.Code == "SBM2009");

        // Assert: the 1.7-only members are gone, the rest is kept, and the official 1.6 schema accepts the output
        foreach (var member in new[] { "citations", "isExternal", "versionRange", "expressionDetails", "distributionConstraints", "patentAssertions", "Streebog" })
        {
            Assert.DoesNotContain(member, text, StringComparison.Ordinal);
        }

        Assert.Equal("nightly", Properties(root.GetProperty("metadata"), "example:pipeline").Single());
        Assert.Equal("Rebuilt from the upstream sources.", Text(CdxComponent(root, "pkg:nuget/Example.Core@1.4.0").GetProperty("pedigree"), "notes"));
        Assert.Empty(await OfficialSchemas.ValidateCycloneDxAsync(text));
    }

    /// <summary>
    ///     Proves that an SPDX 2.3 document reports that it cannot conform to BSI TR-03183-2: SBM7210 with its clause
    ///     and no other BSI finding.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Check_BsiOnSpdx23_FormatFinding()
    {
        // Arrange: an SPDX 2.3 document
        var document = SbomDocument.Load(Fixture("Foreign", "spdx-annotated-23.spdx.json"));

        // Act: check the BSI profile
        var findings = document.Check(new SbomCheckOptions { Profiles = ["bsi-tr-03183-2"] });

        // Assert: the format finding only, naming SPDX 2.3 and citing the format clause
        var finding = Assert.Single(findings);
        Assert.Equal("SBM7210", finding.Code);
        Assert.Contains("SPDX 2.3", finding.Message, StringComparison.Ordinal);
        Assert.Equal("BSI TR-03183-2 v2.1.0, 4", finding.Clause);
    }

    /// <summary>
    ///     Proves that a component without a supplier is a finding of the NTIA 2021 profile, and that a document that
    ///     names its supplier does not have it.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Check_NtiaMissingSupplier_Finding()
    {
        // Arrange: the same sample with and without the supplier of a dependency
        var withSupplier = Conformance.ConformanceFixtures.ConformantModel();
        var withoutSupplier = Conformance.ConformanceFixtures.ConformantModel();
        Conformance.ConformanceFixtures.AddDefective(withoutSupplier, c => c.Supplier = null);

        // Act: check NTIA on both, through a saved and loaded CycloneDX file
        var options = new SbomCheckOptions { Profiles = ["ntia-2021"] };
        var good = Load(Save(Document(withSupplier), SbomFormat.CycloneDx).Bytes).Check(options);
        var bad = Load(Save(Document(withoutSupplier), SbomFormat.CycloneDx).Bytes).Check(options);

        // Assert: only the document with the unnamed supplier has SBM7001, naming the component
        Assert.Empty(good);
        var finding = Assert.Single(bad);
        Assert.Equal("SBM7001", finding.Code);
        Assert.Contains(Conformance.ConformanceFixtures.DefectName, finding.Message, StringComparison.Ordinal);
        Assert.Equal("NTIA 2021, Data Fields: Supplier Name", finding.Clause);
    }

    /// <summary>
    ///     Proves that a GPL component in an MIT package is an error against a license policy that allows MIT only.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Check_DeniedLicense_Error()
    {
        // Arrange: an MIT package with a GPL dependency, saved and loaded, and a policy file
        var model = Conformance.ConformanceFixtures.ConformantModel();
        Conformance.ConformanceFixtures.AddDependency(model, "Gpl.Dependency", c =>
        {
            c.DeclaredLicense = LicenseValue.Parse("GPL-3.0-only");
            c.ConcludedLicense = LicenseValue.Parse("GPL-3.0-only");
        }, true, true);
        var document = Load(Save(Document(model), SbomFormat.CycloneDx).Bytes);
        var policy = Path.Join(Path.GetTempPath(), $"policy-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(policy, "schema: sbommark-license-policy/1\ndeny: [GPL-3.0-only, AGPL-3.0-only]\n");
        try
        {
            // Act: check the license policy
            var findings = document.Check(new SbomCheckOptions { LicensePolicyPath = policy });

            // Assert: one error that names the component and its license
            var finding = Assert.Single(findings);
            Assert.Equal(("SBM7301", SbomSeverity.Error), (finding.Code, finding.Severity));
            Assert.Contains("Gpl.Dependency (GPL-3.0-only)", finding.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(policy);
        }
    }

    /// <summary>
    ///     Proves that a license policy file that is an alias bomb is rejected through the public API with SBM7305 that
    ///     names the limit and the position, instead of expanding without end (decision D71).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Check_PolicyAliasBomb_RejectedSbm7305()
    {
        // Arrange: a loaded document and a policy file whose aliases expand to more than half a million nodes
        var document = Load(Save(Document(Conformance.ConformanceFixtures.ConformantModel()), SbomFormat.CycloneDx).Bytes);
        var policy = Path.Join(Path.GetTempPath(), $"policy-{Guid.NewGuid():N}.yaml");
        var bomb = new System.Text.StringBuilder("schema: sbommark-license-policy/1\nl0: &l0 [MIT]\n");
        for (var level = 1; level <= 6; level++)
        {
            bomb.Append($"l{level}: &l{level} [{string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9))}]\n");
        }

        File.WriteAllText(policy, bomb.ToString());
        try
        {
            // Act: check the license policy
            var exception = Assert.Throws<SbomException>(() => document.Check(new SbomCheckOptions { LicensePolicyPath = policy }));

            // Assert: SBM7305 at the policy file, naming the limit and a line and column
            var diagnostic = Assert.Single(exception.Diagnostics);
            Assert.Equal(("SBM7305", policy), (diagnostic.Code, diagnostic.Location));
            Assert.Contains("100000", diagnostic.Message, StringComparison.Ordinal);
            Assert.Matches(@"\(line \d+, column \d+\)", diagnostic.Message);
        }
        finally
        {
            File.Delete(policy);
        }
    }

    /// <summary>
    ///     Proves that damaged and hostile SBOMs are reported with their codes and never as the internal error SBM9001:
    ///     a CycloneDX or SPDX array with a null element and a timestamp that is not a date are not SBOMs (SBM1003), an
    ///     escaped surrogate without its pair is not valid JSON (SBM1002), and a component with twenty thousand licenses
    ///     loads and saves.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Load_HostileSboms_ReportedWithTheirCodes()
    {
        // Arrange: four damaged documents and one with very many licenses
        const string head = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,";
        var damaged = new Dictionary<string, string>
        {
            [head + "\"components\":[null]}"] = "SBM1003",
            ["{\"spdxVersion\":\"SPDX-2.3\",\"packages\":[null]}"] = "SBM1003",
            [head + "\"metadata\":{\"timestamp\":\"2025-06-07T08:\\u0000:10Z\"}}"] = "SBM1003",
            [head + "\"components\":[{\"type\":\"library\",\"name\":\"a\\uD800\"}]}"] = "SBM1002",
        };
        var licenses = string.Join(",", Enumerable.Repeat("{\"license\":{\"id\":\"MIT\"}}", 20000));
        var many = head + "\"components\":[{\"type\":\"library\",\"bom-ref\":\"a\",\"name\":\"a\",\"version\":\"1\",\"licenses\":[" + licenses + "]}]}";

        // Act
        var codes = damaged.Keys
            .Select(json =>
            {
                using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
                return Assert.Throws<SbomException>(() => SbomDocument.Load(stream));
            })
            .Select(ex => ex.Diagnostics.Single().Code)
            .ToList();
        using var manyStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(many));
        var document = SbomDocument.Load(manyStream);
        var saved = Save(document, SbomFormat.Spdx);

        // Assert
        Assert.Equal(damaged.Values, codes);
        Assert.Contains(string.Join(" AND ", Enumerable.Repeat("MIT", 20000)), System.Text.Encoding.UTF8.GetString(saved.Bytes), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the fixed input limits: a license expression nested deeper than 64 levels of parentheses is an invalid
    ///     license that the load replaces by NOASSERTION (SBM1104), an SBOM embedded in a package that expands beyond
    ///     16 MiB is refused as SBM3007 that names the limit, and so are SBOMs of a package beyond 32 MiB in total.
    /// </summary>
    [Fact]
    public void SbomMarkCore_FixedLimits_InputBeyondLimit_ReportedWithTheirCodes()
    {
        // Arrange: an expression one level beyond the limit and one at the limit, and a package with an oversize SBOM
        static string Document(int depth) =>
            "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"components\":[{\"type\":\"library\",\"bom-ref\":\"a\",\"name\":\"a\",\"version\":\"1\",\"licenses\":[{\"expression\":\"" +
            new string('(', depth) + "MIT" + new string(')', depth) + "\"}]}]}";
        using var fixture = new Packaging.EmbedFixture();
        Packaging.HostileArchive.AddExpandingEntry(fixture.Package, "_manifest/cyclonedx_1.6/manifest.cdx.json", (16L * 1024 * 1024) + 1);
        using var many = new Packaging.EmbedFixture();
        for (var i = 0; i < 3; i++)
        {
            Packaging.HostileArchive.AddExpandingEntry(many.Package, $"_manifest/vendor/sbom{i}.cdx.json", 12L * 1024 * 1024);
        }


        using var beyondStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Document(65)));
        using var atLimitStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Document(64)));

        // Act
        var beyond = SbomDocument.Load(beyondStream);
        var atLimit = SbomDocument.Load(atLimitStream);
        var oversize = Assert.Throws<SbomException>(() => NupkgSbom.ReadEmbedded(fixture.Package));
        var beyondTotal = Assert.Throws<SbomException>(() => NupkgSbom.ReadEmbedded(many.Package));

        // Assert
        Assert.Contains(beyond.LoadDiagnostics, d => d.Code == "SBM1104");
        Assert.DoesNotContain(atLimit.LoadDiagnostics, d => d.Code == "SBM1104");
        Assert.Equal("MIT", atLimit.Components.Single(c => c.Name == "a").License);
        var diagnostic = Assert.Single(oversize.Diagnostics);
        Assert.Equal("SBM3007", diagnostic.Code);
        Assert.Contains("16 MiB", diagnostic.Message, StringComparison.Ordinal);
        var total = Assert.Single(beyondTotal.Diagnostics);
        Assert.Equal("SBM3007", total.Code);
        Assert.Contains("32 MiB", total.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that damaged restore files of a generation are reported with their codes and never as the internal
    ///     error SBM9001: an assets file whose library key has no version is malformed (SBM3001), and a dependency
    ///     manifest whose library has no name is not read (SBM3019).
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_HostileRestoreFiles_ReportedWithTheirCodes()
    {
        // Arrange: a publish folder with a nameless library in its manifest, and an assets file with a versionless key
        using var fixture = new Generation.PackageFixture();
        var publish = Directory.CreateDirectory(Path.Join(fixture.Root, "publish")).FullName;
        File.WriteAllBytes(Path.Join(publish, "App.dll"), Generation.PackageFixture.Binary("app"));
        File.WriteAllText(
            Path.Join(publish, "App.deps.json"),
            """{"runtimeTarget":{"name":"t"},"targets":{"t":{"App/1.0.0":{"runtime":{"App.dll":{}}},"/1.0.0":{}}},"libraries":{"App/1.0.0":{"type":"project"},"/1.0.0":{"type":"package"}}}""");
        var assets = Path.Join(fixture.Root, "project.assets.json");
        File.WriteAllText(
            assets,
            """{"version":3,"targets":{"net10.0":{"Dep":{"type":"package"}}},"libraries":{"Dep":{"type":"package","path":"dep/1.0.0"}},"project":{"version":"1.0.0","restore":{"projectName":"App"},"frameworks":{"net10.0":{"dependencies":{}}}}}""");
        var folder = new SbomGenerationOptions { PayloadDirectory = publish, SubjectName = "App", SubjectVersion = "1.0.0" };

        // Act
        var withManifest = SbomGenerator.Generate(folder);
        var withAssets = Assert.Throws<SbomException>(() => SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = publish,
            SubjectName = "App",
            SubjectVersion = "1.0.0",
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
        }));

        // Assert
        Assert.Contains(withManifest.Diagnostics, d => d.Code == "SBM3019");
        Assert.Contains(withAssets.Diagnostics, d => d.Code == "SBM3001");
        Assert.DoesNotContain(withAssets.Diagnostics, d => d.Code == DiagnosticCatalog.InternalError);
    }
}
