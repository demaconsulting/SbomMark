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
using DemaConsulting.SbomMark.Tests.Conformance;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Unit tests for the <see cref="SbomDocument"/> class.
/// </summary>
public class SbomDocumentTests
{
    /// <summary>
    ///     Proves that a CycloneDX document loads from a stream, and that the stream is left open.
    /// </summary>
    [Fact]
    public void SbomDocument_Load_CycloneDxStream_ReturnsDocument()
    {
        // Arrange: a stream over the dotnet-CycloneDX fixture
        using var stream = File.OpenRead(Fixture("Foreign", "dotnet-cyclonedx-16.cdx.json"));

        // Act: load the document
        var document = SbomDocument.Load(stream);

        // Assert: the format, the version, the subject, and the open stream
        Assert.Equal(SbomFormat.CycloneDx, document.Format);
        Assert.Equal("1.6", document.FormatVersion);
        Assert.Equal("x", document.Subject?.Name);
        Assert.True(stream.CanRead);
    }

    /// <summary>
    ///     Proves that a missing file is reported as SBM1001 with its path.
    /// </summary>
    [Fact]
    public void SbomDocument_Load_MissingFile_ThrowsSbm1001()
    {
        // Arrange: a path that does not exist
        var path = Path.Join(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.json");

        // Act: load the document
        var exception = Assert.Throws<SbomException>(() => SbomDocument.Load(path));

        // Assert: SBM1001 with the path as location
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM1001", diagnostic.Code);
        Assert.Equal(path, diagnostic.Location);
    }

    /// <summary>
    ///     Proves that content that is not JSON is reported as SBM1002.
    /// </summary>
    [Fact]
    public void SbomDocument_Load_NotJson_ThrowsSbm1002()
    {
        // Act: load the tag-value fixture
        var exception = Assert.Throws<SbomException>(() => SbomDocument.Load(Fixture("Unsupported", "not-json.txt")));

        // Assert: SBM1002
        Assert.Equal("SBM1002", exception.Diagnostics[0].Code);
    }

    /// <summary>
    ///     Proves that an SBOM whose JSON does not match the format's object model is reported as SBM1003.
    /// </summary>
    [Fact]
    public void SbomDocument_Load_SchemaMismatch_ThrowsSbm1003()
    {
        // Arrange: a CycloneDX document whose components are not an array
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"components\":\"oops\"}"));

        // Act: load the document
        var exception = Assert.Throws<SbomException>(() => SbomDocument.Load(stream));

        // Assert: SBM1003
        Assert.Equal("SBM1003", exception.Diagnostics[0].Code);
    }

    /// <summary>
    ///     Proves that a document saves as SPDX 2.3 to a stream that stays open.
    /// </summary>
    [Fact]
    public void SbomDocument_Save_SpdxToStream_WritesSpdx23()
    {
        // Arrange: a loaded CycloneDX document and a stream
        var document = SbomDocument.Load(Fixture("Foreign", "dotnet-cyclonedx-16.cdx.json"));
        using var stream = new MemoryStream();

        // Act: save it as SPDX
        document.Save(stream, SbomFormat.Spdx);

        // Assert: SPDX 2.3 in the stream, which stays open
        var root = JsonElement.Parse(stream.ToArray());
        Assert.Equal("SPDX-2.3", Text(root, "spdxVersion"));
        Assert.True(stream.CanWrite);
    }

    /// <summary>
    ///     Proves that a document saves to a file path.
    /// </summary>
    [Fact]
    public void SbomDocument_Save_ToPath_CreatesFile()
    {
        // Arrange: a document and a temporary path
        var document = Document(CorpusModels.Minimal("1.0.0"));
        var path = Path.Join(Path.GetTempPath(), $"sbommark-{Guid.NewGuid():N}.cdx.json");
        try
        {
            // Act: save it to the path
            document.Save(path, SbomFormat.CycloneDx);

            // Assert: the file holds CycloneDX 1.6
            Assert.Equal("1.6", Text(JsonElement.Parse(File.ReadAllBytes(path)), "specVersion"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that an undefined format value is rejected.
    /// </summary>
    [Fact]
    public void SbomDocument_Save_UndefinedFormat_ThrowsArgumentOutOfRange()
    {
        // Arrange: a document and a stream
        var document = Document(CorpusModels.Minimal("1.0.0"));
        using var stream = new MemoryStream();

        // Act / Assert: an undefined format is rejected and nothing is written
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Save(stream, (SbomFormat)99));
        Assert.Equal(0, stream.Length);
    }

    /// <summary>
    ///     Proves that an SPDX 2.2 source saved as SPDX gives SBM1103 and a CycloneDX 1.4 source saved as CycloneDX
    ///     gives SBM1105, both information diagnostics.
    /// </summary>
    [Fact]
    public void SbomDocument_Save_OlderSourceVersion_UpgradeInformation()
    {
        // Arrange: an SPDX 2.2 and a CycloneDX 1.4 document
        var spdx = SbomDocument.Load(Fixture("Foreign", "microsoft-reqstream.spdx.json"));
        var cdx = SbomDocument.Load(Fixture("Foreign", "hand-made-14.cdx.json"));

        // Act: save each in its own family
        var spdxDiagnostics = Save(spdx, SbomFormat.Spdx).Diagnostics;
        var cdxDiagnostics = Save(cdx, SbomFormat.CycloneDx).Diagnostics;

        // Assert: the information diagnostics
        Assert.Equal(SbomSeverity.Info, Assert.Single(spdxDiagnostics, d => d.Code == "SBM1103").Severity);
        Assert.Equal(SbomSeverity.Info, Assert.Single(cdxDiagnostics, d => d.Code == "SBM1105").Severity);
    }

    /// <summary>
    ///     Proves that the first organization creator of an SPDX source stays the SBOM creator when the document is
    ///     saved as CycloneDX, even when another organization sorts before it.
    /// </summary>
    [Fact]
    public void SbomDocument_Save_SpdxCreatorsZetaThenAlpha_ZetaIsCycloneDxManufacturer()
    {
        // Arrange: the annotated SPDX fixture with the creators Zeta Org, then Alpha Org, in front of its own
        var text = File.ReadAllText(Fixture("Foreign", "spdx-annotated-23.spdx.json"));
        text = text.Replace("\"creators\": [", "\"creators\": [ \"Organization: Zeta Org\", \"Organization: Alpha Org\",");
        var document = Load(Encoding.UTF8.GetBytes(text));

        // Act: save it as CycloneDX
        var root = JsonElement.Parse(Save(document, SbomFormat.CycloneDx).Bytes);

        // Assert: Zeta Org is the metadata manufacturer (the BSI SBOM creator) and the first author
        Assert.Equal("Zeta Org", Text(root.GetProperty("metadata").GetProperty("manufacturer"), "name"));
        Assert.Equal("Zeta Org", document.Authors[0]);
    }

    /// <summary>
    ///     Proves that the components of a loaded document are all listed, including the subject.
    /// </summary>
    [Fact]
    public void SbomDocument_Components_LoadedDocument_ListsEveryComponent()
    {
        // Act: load the annotated SPDX document
        var document = SbomDocument.Load(Fixture("Foreign", "spdx-annotated-23.spdx.json"));

        // Assert: the four packages, the subject among them
        Assert.Equal(
            ["Example.App", "Example.BuildTool", "Example.DevTool", "Example.Runtime"],
            document.Components.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
        Assert.Contains(document.Subject, document.Components);
    }

    /// <summary>
    ///     Proves that the authors of a loaded SPDX document are its organization and person creators.
    /// </summary>
    [Fact]
    public void SbomDocument_Authors_LoadedSpdx_ListsCreators()
    {
        // Act: load the annotated SPDX document
        var document = SbomDocument.Load(Fixture("Foreign", "spdx-annotated-23.spdx.json"));

        // Assert: the organization, then the person; tools are not authors
        Assert.Equal(["Example Org", "John Smith"], document.Authors);
    }

    /// <summary>
    ///     Proves that a generated document has no source format and no load diagnostics.
    /// </summary>
    [Fact]
    public void SbomDocument_Format_GeneratedDocument_IsNull()
    {
        // Act: wrap a generated model
        var document = Document(CorpusModels.Minimal("1.0.0"));

        // Assert: no format, no version, no load diagnostics
        Assert.Null(document.Format);
        Assert.Null(document.FormatVersion);
        Assert.Empty(document.LoadDiagnostics);
        Assert.Equal(CorpusModels.Timestamp, document.Timestamp);
    }

    /// <summary>
    ///     Proves that the load diagnostics of a document report the problems found while reading.
    /// </summary>
    [Fact]
    public void SbomDocument_LoadDiagnostics_InvalidLicense_Reported()
    {
        // Act: load the CycloneDX 1.4 document with an invalid license and a dangling reference
        var document = SbomDocument.Load(Fixture("Foreign", "hand-made-14.cdx.json"));

        // Assert: the warning is in the load diagnostics
        Assert.Contains(document.LoadDiagnostics, d => d.Code == "SBM1104");
    }

    /// <summary>
    ///     Proves that a loaded document is modified only when its revision digest differs from the digest at load time,
    ///     whatever calls were made.
    /// </summary>
    [Fact]
    public void SbomDocument_IsModified_ComparesRevisionDigests()
    {
        // Arrange: a loaded document
        var document = SbomDocument.Load(Fixture("Foreign", "dotnet-cyclonedx-16.cdx.json"));
        var component = document.Model.Components.Values.First();
        var description = component.Description;

        // Act / Assert: a save does not modify it; a change does; changing it back does not
        Assert.False(document.IsModified);
        using var stream = new MemoryStream();
        document.Save(stream, SbomFormat.CycloneDx);
        Assert.False(document.IsModified);
        component.Description = "A change.";
        Assert.True(document.IsModified);
        component.Description = description;
        Assert.False(document.IsModified);
    }

    /// <summary>
    ///     Proves that checking a loaded document returns the findings of the named profiles and the license policy,
    ///     ordered by code with their clauses, without modifying the document.
    /// </summary>
    [Fact]
    public void SbomDocument_Check_ProfilesAndPolicy_ReturnsFindingsInCodeOrder()
    {
        // Arrange: a loaded hand-made CycloneDX 1.4 document, and a policy that allows MIT only
        var document = SbomDocument.Load(Fixture("Foreign", "hand-made-14.cdx.json"));
        var policy = Path.Join(Path.GetTempPath(), $"check-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(policy, "schema: sbommark-license-policy/1\nallow: [MIT]\nnoassertion: error\n");
        try
        {
            // Act: check the BSI and NTIA profiles with the policy
            var findings = document.Check(new SbomCheckOptions
            {
                Profiles = ["bsi-tr-03183-2", "ntia-2021"],
                LicensePolicyPath = policy,
            });

            // Assert: findings are ordered by code, the BSI ones cite clauses, the old version is reported, and the document is unchanged
            Assert.NotEmpty(findings);
            Assert.Equal(findings.Select(f => f.Code).OrderBy(c => c, StringComparer.Ordinal), findings.Select(f => f.Code));
            Assert.Contains(findings, f => f.Code == "SBM7210" && f.Message.Contains("CycloneDX 1.4", StringComparison.Ordinal));
            Assert.All(findings.Where(f => f.Code.StartsWith("SBM72", StringComparison.Ordinal)), f => Assert.NotNull(f.Clause));
            Assert.False(document.IsModified);
        }
        finally
        {
            File.Delete(policy);
        }
    }

    /// <summary>
    ///     Proves that the options keep a snapshot of the profile names, so that a later change of the caller's list has
    ///     no effect, and that null profile names are rejected.
    /// </summary>
    [Fact]
    public void SbomDocument_Check_ProfilesChangedAfterCreation_SnapshotUsed()
    {
        // Arrange: a document that fails the BSI profile, and options created from a list that is emptied afterwards
        var document = SbomDocument.Load(Fixture("Foreign", "dotnet-cyclonedx-16.cdx.json"));
        var names = new List<string> { "bsi-tr-03183-2" };
        var options = new SbomCheckOptions { Profiles = names };
        names.Clear();

        // Act: check with the options
        var findings = document.Check(options);

        // Assert: the profile of the snapshot was evaluated, and null names are rejected
        Assert.NotEmpty(findings);
        Assert.Equal(["bsi-tr-03183-2"], options.Profiles);
        Assert.Throws<ArgumentNullException>(() => new SbomCheckOptions { Profiles = null! });
    }

    /// <summary>
    ///     Proves that checking with no profile and no policy returns nothing, and that a null option object, an
    ///     unknown profile and a missing policy file are rejected.
    /// </summary>
    [Fact]
    public void SbomDocument_Check_NoOptionsUnknownProfileMissingPolicy_EmptyOrRejected()
    {
        // Arrange: a loaded document
        var document = SbomDocument.Load(Fixture("Foreign", "dotnet-cyclonedx-16.cdx.json"));

        // Act / Assert: nothing is checked by default
        Assert.Empty(document.Check(new SbomCheckOptions()));
        Assert.Throws<ArgumentNullException>(() => document.Check(null!));

        // Assert: SBM7306 for an unknown profile and SBM7305 for a missing policy
        var profile = Assert.Throws<SbomException>(() => document.Check(new SbomCheckOptions { Profiles = ["nope"] }));
        Assert.Equal("SBM7306", Assert.Single(profile.Diagnostics).Code);
        var missing = Assert.Throws<SbomException>(() =>
            document.Check(new SbomCheckOptions { LicensePolicyPath = Path.Join(Path.GetTempPath(), "missing-policy.yaml") }));
        Assert.Equal("SBM7305", Assert.Single(missing.Diagnostics).Code);
    }

    /// <summary>
    ///     Gets a loaded CycloneDX document with a build-only analyzer that has no supplier.
    /// </summary>
    /// <returns>The document.</returns>
    private static SbomDocument DocumentWithBuildOnlyAnalyzer()
    {
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddScoped(model, "Analyzer.One", c => c.Supplier = null, DependencyScope.Build);
        return Load(Save(Document(model), SbomFormat.CycloneDx).Bytes);
    }

    /// <summary>
    ///     Proves that a check skips a component that does not ship by default, reports one SBM7307 information with
    ///     the count and the name, and that the information is the only finding.
    /// </summary>
    [Fact]
    public void SbomDocument_Check_Default_SkipsBuildOnlyAndReportsSbm7307()
    {
        // Arrange: a loaded document whose only defect is on a build-only component
        var document = DocumentWithBuildOnlyAnalyzer();

        // Act
        var findings = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] });

        // Assert
        var information = Assert.Single(findings);
        Assert.Equal("SBM7307", information.Code);
        Assert.Equal(SbomSeverity.Info, information.Severity);
        Assert.Contains("1 skipped (Analyzer.One)", information.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the strict option evaluates the build-only component, so its defect is reported and nothing is
    ///     skipped.
    /// </summary>
    [Fact]
    public void SbomDocument_Check_IncludeExcluded_EvaluatesBuildOnlyComponents()
    {
        // Arrange
        var document = DocumentWithBuildOnlyAnalyzer();

        // Act
        var findings = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"], IncludeExcluded = true });

        // Assert
        var finding = Assert.Single(findings);
        Assert.Equal("SBM7001", finding.Code);
        Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Assert.Contains("Analyzer.One", finding.Message, StringComparison.Ordinal);
    }
}
