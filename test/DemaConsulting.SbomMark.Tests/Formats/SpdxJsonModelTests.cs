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


using System.Text.Json;
using DemaConsulting.SbomMark.Formats;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Unit tests for SbomMark's own SPDX JSON types (<see cref="SpdxJsonDocument"/> and the types it holds) and their
///     source-generated context <see cref="SpdxJsonContext"/>.
/// </summary>
public class SpdxJsonModelTests
{
    /// <summary>
    ///     The JSON property names that the types declare only for reading; the writers never emit them, so the golden
    ///     files do not hold them.
    /// </summary>
    private static readonly HashSet<string> ReadOnlyNames =
    [
        "externalDocumentRefs", "annotations", "revieweds", "documentDescribes", "snippets", "builtDate",
        "licenseInfoFromFiles", "releaseDate", "sourceInfo", "summary", "validUntilDate", "fileContributors",
        "licenseInfoInFiles", "noticeText",
    ];

    /// <summary>
    ///     Proves that a fully populated document is written with the SPDX property names in the specification order,
    ///     with null members omitted and empty strings kept.
    /// </summary>
    [Fact]
    public void SpdxJsonModel_Serialize_FullDocument_SpecificationNamesAndOrder()
    {
        // Arrange: a document that sets every written member of the document, package, file and relationship types
        var document = new SpdxJsonDocument
        {
            SpdxId = "SPDXRef-DOCUMENT",
            SpdxVersion = "SPDX-2.3",
            CreationInfo = new SpdxJsonCreationInfo
            {
                Comment = "c",
                Created = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                Creators = ["Tool: T"],
                LicenseListVersion = "3.27",
            },
            Name = "N",
            DataLicense = "CC0-1.0",
            HasExtractedLicensingInfos =
                [new SpdxJsonExtractedLicense { LicenseId = "LicenseRef-X", ExtractedText = "t", Name = "X", SeeAlsos = ["https://x"] }],
            DocumentNamespace = "https://ns",
            Packages =
            [
                new SpdxJsonPackage
                {
                    SpdxId = "SPDXRef-P",
                    AttributionTexts = ["a"],
                    Checksums = [new SpdxJsonChecksum { Algorithm = "SHA3-256", ChecksumValue = "00" }],
                    Comment = string.Empty,
                    CopyrightText = "NOASSERTION",
                    Description = "d",
                    DownloadLocation = "NOASSERTION",
                    ExternalRefs = [new SpdxJsonExternalRef { ReferenceCategory = "PACKAGE-MANAGER", ReferenceLocator = "pkg:nuget/P@1", ReferenceType = "purl" }],
                    FilesAnalyzed = true,
                    Homepage = "https://h",
                    LicenseComments = "lc",
                    LicenseConcluded = "MIT",
                    LicenseDeclared = "NOASSERTION",
                    Name = "P",
                    Originator = "Person: O",
                    PackageFileName = "p.nupkg",
                    PackageVerificationCode = new SpdxJsonVerificationCode { PackageVerificationCodeValue = "v" },
                    PrimaryPackagePurpose = "LIBRARY",
                    HasFiles = ["SPDXRef-F"],
                    Supplier = "Organization: S",
                    VersionInfo = "1",
                },
            ],
            Files =
            [
                new SpdxJsonFile
                {
                    SpdxId = "SPDXRef-F",
                    Checksums = [new SpdxJsonChecksum { Algorithm = "SHA1", ChecksumValue = "11" }],
                    CopyrightText = "NOASSERTION",
                    FileName = "./f",
                    FileTypes = ["BINARY", "TEXT"],
                    LicenseConcluded = "NOASSERTION",
                },
            ],
            Relationships = [new SpdxJsonRelationship { SpdxElementId = "SPDXRef-DOCUMENT", Comment = "r", RelationshipType = "DESCRIBES", RelatedSpdxElement = "SPDXRef-P" }],
        };

        // Act: serialize the document
        var json = Serialize(document);

        // Assert: the names, order and omissions of the specification
        Assert.Equal(
            """
            {
              "SPDXID": "SPDXRef-DOCUMENT",
              "spdxVersion": "SPDX-2.3",
              "creationInfo": {
                "comment": "c",
                "created": "2026-01-02T03:04:05Z",
                "creators": [
                  "Tool: T"
                ],
                "licenseListVersion": "3.27"
              },
              "name": "N",
              "dataLicense": "CC0-1.0",
              "hasExtractedLicensingInfos": [
                {
                  "licenseId": "LicenseRef-X",
                  "extractedText": "t",
                  "name": "X",
                  "seeAlsos": [
                    "https://x"
                  ]
                }
              ],
              "documentNamespace": "https://ns",
              "packages": [
                {
                  "SPDXID": "SPDXRef-P",
                  "attributionTexts": [
                    "a"
                  ],
                  "checksums": [
                    {
                      "algorithm": "SHA3-256",
                      "checksumValue": "00"
                    }
                  ],
                  "comment": "",
                  "copyrightText": "NOASSERTION",
                  "description": "d",
                  "downloadLocation": "NOASSERTION",
                  "externalRefs": [
                    {
                      "referenceCategory": "PACKAGE-MANAGER",
                      "referenceLocator": "pkg:nuget/P@1",
                      "referenceType": "purl"
                    }
                  ],
                  "filesAnalyzed": true,
                  "homepage": "https://h",
                  "licenseComments": "lc",
                  "licenseConcluded": "MIT",
                  "licenseDeclared": "NOASSERTION",
                  "name": "P",
                  "originator": "Person: O",
                  "packageFileName": "p.nupkg",
                  "packageVerificationCode": {
                    "packageVerificationCodeValue": "v"
                  },
                  "primaryPackagePurpose": "LIBRARY",
                  "hasFiles": [
                    "SPDXRef-F"
                  ],
                  "supplier": "Organization: S",
                  "versionInfo": "1"
                }
              ],
              "files": [
                {
                  "SPDXID": "SPDXRef-F",
                  "checksums": [
                    {
                      "algorithm": "SHA1",
                      "checksumValue": "11"
                    }
                  ],
                  "copyrightText": "NOASSERTION",
                  "fileName": "./f",
                  "fileTypes": [
                    "BINARY",
                    "TEXT"
                  ],
                  "licenseConcluded": "NOASSERTION"
                }
              ],
              "relationships": [
                {
                  "spdxElementId": "SPDXRef-DOCUMENT",
                  "comment": "r",
                  "relationshipType": "DESCRIBES",
                  "relatedSpdxElement": "SPDXRef-P"
                }
              ]
            }
            """,
            json);
    }

    /// <summary>
    ///     Proves that the creation time is read as ISO 8601 (a <c>Z</c> time as UTC, an offset time converted) and that
    ///     a missing creation time reads as the default value.
    /// </summary>
    [Fact]
    public void SpdxJsonModel_Created_IsoReadAndMissingDefault()
    {
        // Act: read a UTC time, a time with an offset and no time
        var utc = Deserialize("""{"creationInfo":{"created":"2025-01-02T03:04:05Z"}}""").CreationInfo!.Created;
        var offset = Deserialize("""{"creationInfo":{"created":"2025-01-02T03:04:05+02:00"}}""").CreationInfo!.Created;
        var missing = Deserialize("""{"creationInfo":{}}""").CreationInfo!.Created;

        // Assert: the same instant as UTC, and the default value
        Assert.Equal(new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc), utc);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(new DateTime(2025, 1, 2, 1, 4, 5, DateTimeKind.Utc), offset.ToUniversalTime());
        Assert.Equal(default, missing);
    }

    /// <summary>
    ///     Proves that enumerated values are read in any letter case, checksum algorithms and reference categories with
    ///     a hyphen or an underscore, and kept in their canonical specification spelling.
    /// </summary>
    [Fact]
    public void SpdxJsonModel_Deserialize_EnumeratedValues_Canonicalized()
    {
        // Arrange: values in unusual letter case and separators
        const string json = """
            {"packages":[{"primaryPackagePurpose":"operating_system",
               "checksums":[{"algorithm":"sha3_256"},{"algorithm":"Blake2B-512"},{"algorithm":"sha1"}],
               "externalRefs":[{"referenceCategory":"PACKAGE_MANAGER"},{"referenceCategory":"persistent-id"}]}],
             "files":[{"fileTypes":["binary","Source"]}],
             "relationships":[{"relationshipType":"depends_on"}]}
            """;

        // Act: read the document
        var document = Deserialize(json);

        // Assert: the canonical spellings
        var package = Assert.Single(document.Packages!);
        Assert.Equal("OPERATING_SYSTEM", package.PrimaryPackagePurpose);
        Assert.Equal(["SHA3-256", "BLAKE2b-512", "SHA1"], package.Checksums!.Select(c => c.Algorithm));
        Assert.Equal(["PACKAGE-MANAGER", "PERSISTENT-ID"], package.ExternalRefs!.Select(r => r.ReferenceCategory));
        Assert.Equal(["BINARY", "SOURCE"], Assert.Single(document.Files!).FileTypes!);
        Assert.Equal("DEPENDS_ON", Assert.Single(document.Relationships!).RelationshipType);
    }

    /// <summary>
    ///     Proves that a value outside an enumeration, a hyphenated relationship type, an integer value and a file type
    ///     list that is not an array do not match the format.
    /// </summary>
    /// <param name="json">The document with the invalid value.</param>
    [Theory]
    [InlineData("""{"packages":[{"primaryPackagePurpose":"GADGET"}]}""")]
    [InlineData("""{"packages":[{"checksums":[{"algorithm":"SHA999"}]}]}""")]
    [InlineData("""{"packages":[{"externalRefs":[{"referenceCategory":"ELSEWHERE"}]}]}""")]
    [InlineData("""{"files":[{"fileTypes":["HOLOGRAM"]}]}""")]
    [InlineData("""{"files":[{"fileTypes":"BINARY"}]}""")]
    [InlineData("""{"relationships":[{"relationshipType":"DEPENDS-ON"}]}""")]
    [InlineData("""{"relationships":[{"relationshipType":27}]}""")]
    public void SpdxJsonModel_Deserialize_InvalidEnumeratedValue_ThrowsJsonException(string json)
    {
        // Act / Assert: the document does not match the format
        Assert.ThrowsAny<JsonException>(() => Deserialize(json));
    }

    /// <summary>
    ///     Proves that members the types do not declare are kept with their raw JSON at the top level, in a package
    ///     and in a file, including the deprecated SPDX 2.2 members.
    /// </summary>
    [Fact]
    public void SpdxJsonModel_Deserialize_UnknownMembers_KeptWithRawJson()
    {
        // Arrange: unknown and deprecated members at several levels
        const string json = """
            {"x-top":[1],"packages":[{"name":"P","x-package":{"a":"b"}}],
             "files":[{"fileName":"./f","artifactOfs":[{"name":"A"}],"fileDependencies":["SPDXRef-G"]}]}
            """;

        // Act: read the document
        var document = Deserialize(json);

        // Assert: the raw JSON of each member
        Assert.Equal("[1]", document.Extensions!["x-top"].GetRawText());
        Assert.Equal("""{"a":"b"}""", Assert.Single(document.Packages!).Extensions!["x-package"].GetRawText());
        var file = Assert.Single(document.Files!);
        Assert.Equal("""[{"name":"A"}]""", file.Extensions!["artifactOfs"].GetRawText());
        Assert.Equal("""["SPDXRef-G"]""", file.Extensions["fileDependencies"].GetRawText());
    }

    /// <summary>
    ///     Proves that the sections that SbomMark only counts are kept as raw JSON whatever their content.
    /// </summary>
    [Fact]
    public void SpdxJsonModel_Deserialize_CountedSections_KeptAsRawJson()
    {
        // Arrange: counted sections with content of any shape
        const string json = """
            {"annotations":[{"annotationDate":"not a date"}],"revieweds":[{}],"snippets":[{},{}],
             "packages":[{"builtDate":"2020-01-01T00:00:00Z","releaseDate":123}]}
            """;

        // Act: read the document
        var document = Deserialize(json);

        // Assert: the sections are present with their content
        Assert.Single(document.Annotations!);
        Assert.Single(document.Revieweds!);
        Assert.Equal(2, document.Snippets!.Count);
        var package = Assert.Single(document.Packages!);
        Assert.Equal(JsonValueKind.String, package.BuiltDate!.Value.ValueKind);
        Assert.Equal(JsonValueKind.Number, package.ReleaseDate!.Value.ValueKind);
        Assert.Null(package.ValidUntilDate);
    }

    /// <summary>
    ///     Proves that every JSON property that the types write appears in at least one SPDX golden file, so the golden
    ///     files pin the name and position of every written property.
    /// </summary>
    [Fact]
    public void SpdxJsonModel_WrittenProperties_AllPinnedByGoldenFiles()
    {
        // Arrange: the text of every SPDX golden file
        var golden = string.Concat(Directory.GetFiles(Fixture("Golden", "Corpus"), "*.spdx.json").Select(File.ReadAllText));

        // Act: collect the JSON property names of every type reachable from the document
        var names = CycloneDxJsonModelTests.PropertyNames(SpdxJsonContext.Default, typeof(SpdxJsonDocument));

        // Assert: every written name appears in a golden file
        var missing = names.Where(n => !ReadOnlyNames.Contains(n) && !golden.Contains($"\"{n}\":", StringComparison.Ordinal)).ToList();
        Assert.Empty(missing);
        Assert.Contains("SPDXID", names);
    }

    /// <summary>
    ///     Proves that the default JavaScript encoder escapes non-ASCII and HTML-sensitive characters as upper-case
    ///     <c>\uXXXX</c>, which the golden files of every target framework pin.
    /// </summary>
    [Fact]
    public void SpdxJsonModel_Serialize_HostileText_DefaultEscaping()
    {
        // Arrange: a package with non-ASCII, HTML-sensitive and control characters
        var document = new SpdxJsonDocument { Packages = [new SpdxJsonPackage { Name = "東京 +<>&'\"\\ \u2028" }] };

        // Act: serialize the document
        var json = Serialize(document);

        // Assert: the escaped spelling
        Assert.Contains(
            "\"name\": \"\\u6771\\u4EAC \\u002B\\u003C\\u003E\\u0026\\u0027\\u0022\\\\ \\u2028\"",
            json,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Serializes a document with the context and normalizes the line endings to LF.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The JSON text.</returns>
    private static string Serialize(SpdxJsonDocument document) =>
        JsonSerializer.Serialize(document, SpdxJsonContext.Default.SpdxJsonDocument).Replace("\r\n", "\n");

    /// <summary>
    ///     Deserializes a document with the context.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The document.</returns>
    private static SpdxJsonDocument Deserialize(string json) =>
        JsonSerializer.Deserialize(json, SpdxJsonContext.Default.SpdxJsonDocument)!;
}
