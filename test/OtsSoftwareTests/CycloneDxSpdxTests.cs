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


using CycloneDX.Spdx.Models.v2_3;
using CycloneDX.Spdx.Serialization;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the CycloneDX.Spdx features that SbomMarkCore uses: the SPDX 2.3 object model and
///     its JSON serializer, for writing SPDX 2.3 and reading SPDX 2.2 and 2.3.
/// </summary>
public class CycloneDxSpdxTests
{
    /// <summary>
    ///     Proves that an SPDX 2.3 document serializes, deserializes back to the same values, and serializes again to
    ///     the same text.
    /// </summary>
    [Fact]
    public void CycloneDxSpdx_Serializer_Document23_RoundTrips()
    {
        // Arrange: a document with one package
        var document = new SpdxDocument
        {
            SPDXID = "SPDXRef-DOCUMENT",
            Name = "Test",
            DocumentNamespace = "https://example.com/test",
            CreationInfo = new CreationInfo
            {
                Created = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc),
                Creators = ["Tool: test"],
            },
            Packages = [new Package { SPDXID = "SPDXRef-A", Name = "A", DownloadLocation = "NOASSERTION", FilesAnalyzed = false }],
        };

        // Act: serialize, deserialize and serialize again
        var json = JsonSerializer.Serialize(document);
        var back = JsonSerializer.Deserialize(json);
        var again = JsonSerializer.Serialize(back);

        // Assert: the version is 2.3, the values survive, the timestamp is whole seconds, and the text is stable
        Assert.Equal("SPDX-2.3", back.SpdxVersion);
        Assert.Equal("https://example.com/test", back.DocumentNamespace);
        Assert.False(Assert.Single(back.Packages).FilesAnalyzed);
        Assert.Contains("\"created\": \"2026-12-01T12:00:00Z\"", json, StringComparison.Ordinal);
        Assert.Equal(json, again);
    }

    /// <summary>
    ///     Proves that an SPDX 2.2 document deserializes into the 2.3 model.
    /// </summary>
    [Fact]
    public void CycloneDxSpdx_Serializer_Document22_Deserializes()
    {
        // Arrange: a minimal SPDX 2.2 document
        const string json = """
            {"spdxVersion":"SPDX-2.2","dataLicense":"CC0-1.0","SPDXID":"SPDXRef-DOCUMENT","name":"Old",
             "documentNamespace":"https://example.com/old","creationInfo":{"created":"2024-01-01T00:00:00Z","creators":["Tool: old"]},
             "packages":[{"SPDXID":"SPDXRef-P","name":"P","downloadLocation":"NOASSERTION","filesAnalyzed":false}]}
            """;

        // Act: deserialize it
        var document = JsonSerializer.Deserialize(json);

        // Assert: the content is read
        Assert.Equal("Old", document.Name);
        Assert.Equal("P", Assert.Single(document.Packages).Name);
        Assert.Equal("Tool: old", Assert.Single(document.CreationInfo.Creators));
    }

    /// <summary>
    ///     Proves that the model preserves the checksums, relationships, creators, suppliers and extracted licenses
    ///     that the SPDX writer maps.
    /// </summary>
    [Fact]
    public void CycloneDxSpdx_Model_ChecksumsRelationshipsCreatorsSuppliers_Preserved()
    {
        // Arrange: a document with the mapped fields
        var document = new SpdxDocument
        {
            SPDXID = "SPDXRef-DOCUMENT",
            Name = "Test",
            DocumentNamespace = "https://example.com/test",
            CreationInfo = new CreationInfo
            {
                Created = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc),
                Creators = ["Organization: Org (org@example.com)", "Tool: test-1.0"],
            },
            Packages =
            [
                new Package
                {
                    SPDXID = "SPDXRef-A",
                    Name = "A",
                    Supplier = "Organization: Supplier",
                    DownloadLocation = "NOASSERTION",
                    FilesAnalyzed = true,
                    HasFiles = ["SPDXRef-F"],
                    LicenseDeclared = "LicenseRef-X",
                    PrimaryPackagePurpose = PrimaryPackagePurposeType.LIBRARY,
                },
            ],
            Files =
            [
                new CycloneDX.Spdx.Models.v2_3.File
                {
                    SPDXID = "SPDXRef-F",
                    FileName = "./a.dll",
                    Checksums =
                    [
                        new Checksum { Algorithm = ChecksumAlgorithm.SHA1, ChecksumValue = new string('1', 40) },
                        new Checksum { Algorithm = ChecksumAlgorithm.SHA512, ChecksumValue = new string('5', 128) },
                    ],
                },
            ],
            Relationships =
            [
                new Relationship { SpdxElementId = "SPDXRef-DOCUMENT", RelationshipType = RelationshipType.DESCRIBES, RelatedSpdxElement = "SPDXRef-A" },
                new Relationship { SpdxElementId = "SPDXRef-A", RelationshipType = RelationshipType.BUILD_TOOL_OF, RelatedSpdxElement = "NONE", Comment = "c" },
            ],
            HasExtractedLicensingInfos = [new ExtractedLicensingInfo { LicenseId = "LicenseRef-X", Name = "X", ExtractedText = "Text" }],
        };

        // Act: round-trip the document
        var back = JsonSerializer.Deserialize(JsonSerializer.Serialize(document));

        // Assert: every mapped field survives
        Assert.Equal(2, back.CreationInfo.Creators.Count);
        Assert.Equal("Organization: Supplier", back.Packages[0].Supplier);
        Assert.Equal(PrimaryPackagePurposeType.LIBRARY, back.Packages[0].PrimaryPackagePurpose);
        Assert.Equal(["SPDXRef-F"], back.Packages[0].HasFiles);
        Assert.Equal([ChecksumAlgorithm.SHA1, ChecksumAlgorithm.SHA512], back.Files[0].Checksums.Select(c => c.Algorithm));
        Assert.Equal(RelationshipType.BUILD_TOOL_OF, back.Relationships[1].RelationshipType);
        Assert.Equal("NONE", back.Relationships[1].RelatedSpdxElement);
        Assert.Equal("c", back.Relationships[1].Comment);
        Assert.Equal("Text", back.HasExtractedLicensingInfos[0].ExtractedText);
    }
}
