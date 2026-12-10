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
///     Unit tests for SbomMark's own CycloneDX JSON types (<see cref="CdxBom"/> and the types it holds) and their
///     source-generated context <see cref="CycloneDxJsonContext"/>.
/// </summary>
public class CycloneDxJsonModelTests
{
    /// <summary>
    ///     The JSON property names that the types declare only for reading; the writers never emit them, so the golden
    ///     files do not hold them.
    /// </summary>
    private static readonly HashSet<string> ReadOnlyNames =
    [
        "services", "vulnerabilities", "annotations", "formulation", "declarations", "definitions", "citations",
        "signature", "manufacture", "author", "publisher", "swid", "pedigree", "evidence", "releaseNotes", "modelCard",
        "data", "cryptoProperties", "provides", "comment", "encoding", "vendor",
    ];

    /// <summary>
    ///     Proves that a fully populated document is written with the CycloneDX property names in the specification
    ///     order, with <c>bomFormat</c> first, null members omitted and empty strings kept.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Serialize_FullDocument_SpecificationNamesAndOrder()
    {
        // Arrange: a document that sets every written member of the component, metadata and graph types
        var bom = new CdxBom
        {
            SpecVersion = "1.6",
            SerialNumber = "urn:uuid:1",
            Version = 1,
            Metadata = new CdxMetadata
            {
                Timestamp = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                Lifecycles = [new CdxLifecycle { Phase = "post-build" }],
                Tools = new CdxTools { Components = [new CdxComponent { Type = "application", Name = "T" }] },
                Authors = [new CdxOrganizationalContact { Name = "A", Email = "a@example.com" }],
                Manufacturer = new CdxOrganizationalEntity { Name = "M", Url = ["https://m"], Contact = [new CdxOrganizationalContact { Email = "m@example.com" }] },
                Properties = [new CdxProperty { Name = "n", Value = string.Empty }],
            },
            Components =
            [
                new CdxComponent
                {
                    Type = "library",
                    BomRef = "r",
                    Group = "g",
                    Name = "N",
                    Version = "1",
                    Description = "d",
                    Scope = "required",
                    Hashes = [new CdxHash { Alg = "SHA-256", Content = "00" }],
                    Licenses =
                    [
                        new CdxLicenseChoice
                        {
                            License = new CdxLicense
                            {
                                Name = "L",
                                Text = new CdxAttachedText { Content = "t" },
                                Properties = [new CdxProperty { Name = "p", Value = "v" }],
                                Acknowledgement = "declared",
                            },
                        },
                        new CdxLicenseChoice { Expression = "MIT OR Apache-2.0", Acknowledgement = "concluded" },
                    ],
                    Copyright = "c",
                    Cpe = "cpe",
                    Purl = "pkg:nuget/N@1",
                    ExternalReferences = [new CdxExternalReference { Url = "https://u", Type = "distribution", Hashes = [new CdxHash { Alg = "SHA-512", Content = "11" }] }],
                },
            ],
            Dependencies = [new CdxDependency { Ref = "r", DependsOn = ["s"] }, new CdxDependency { Ref = "s" }],
            Compositions = [new CdxComposition { Aggregate = "complete", Assemblies = ["r"] }],
        };

        // Act: serialize the document
        var json = Serialize(bom);

        // Assert: the names, order and omissions of the specification
        Assert.Equal(
            """
            {
              "bomFormat": "CycloneDX",
              "specVersion": "1.6",
              "serialNumber": "urn:uuid:1",
              "version": 1,
              "metadata": {
                "timestamp": "2026-01-02T03:04:05Z",
                "lifecycles": [
                  {
                    "phase": "post-build"
                  }
                ],
                "tools": {
                  "components": [
                    {
                      "type": "application",
                      "name": "T"
                    }
                  ]
                },
                "authors": [
                  {
                    "name": "A",
                    "email": "a@example.com"
                  }
                ],
                "manufacturer": {
                  "name": "M",
                  "url": [
                    "https://m"
                  ],
                  "contact": [
                    {
                      "email": "m@example.com"
                    }
                  ]
                },
                "properties": [
                  {
                    "name": "n",
                    "value": ""
                  }
                ]
              },
              "components": [
                {
                  "type": "library",
                  "bom-ref": "r",
                  "group": "g",
                  "name": "N",
                  "version": "1",
                  "description": "d",
                  "scope": "required",
                  "hashes": [
                    {
                      "alg": "SHA-256",
                      "content": "00"
                    }
                  ],
                  "licenses": [
                    {
                      "license": {
                        "name": "L",
                        "text": {
                          "contentType": "text/plain",
                          "content": "t"
                        },
                        "properties": [
                          {
                            "name": "p",
                            "value": "v"
                          }
                        ],
                        "acknowledgement": "declared"
                      }
                    },
                    {
                      "expression": "MIT OR Apache-2.0",
                      "acknowledgement": "concluded"
                    }
                  ],
                  "copyright": "c",
                  "cpe": "cpe",
                  "purl": "pkg:nuget/N@1",
                  "externalReferences": [
                    {
                      "url": "https://u",
                      "type": "distribution",
                      "hashes": [
                        {
                          "alg": "SHA-512",
                          "content": "11"
                        }
                      ]
                    }
                  ]
                }
              ],
              "dependencies": [
                {
                  "ref": "r",
                  "dependsOn": [
                    "s"
                  ]
                },
                {
                  "ref": "s"
                }
              ],
              "compositions": [
                {
                  "aggregate": "complete",
                  "assemblies": [
                    "r"
                  ]
                }
              ]
            }
            """,
            json);
    }

    /// <summary>
    ///     Proves that the default JavaScript encoder escapes non-ASCII and HTML-sensitive characters as upper-case
    ///     <c>\uXXXX</c>, which the golden files of every target framework pin.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Serialize_HostileText_DefaultEscaping()
    {
        // Arrange: a component with non-ASCII, HTML-sensitive and control characters
        var bom = new CdxBom { Components = [new CdxComponent { Name = "Café +<>&'\"\\ \u0001 \U0001F600" }] };

        // Act: serialize the document
        var json = Serialize(bom);

        // Assert: the escaped spelling
        Assert.Contains(
            "\"name\": \"Caf\\u00E9 \\u002B\\u003C\\u003E\\u0026\\u0027\\u0022\\\\ \\u0001 \\uD83D\\uDE00\"",
            json,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the legacy tools array of CycloneDX 1.4 and the tools object of 1.5 and later are both read.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Deserialize_ToolsArrayAndObject_BothRead()
    {
        // Arrange: the two tool shapes
        const string array = """{"metadata":{"tools":[{"vendor":"V","name":"A","version":"1"}]}}""";
        const string obj = """{"metadata":{"tools":{"components":[{"type":"application","name":"B"}],"services":[{"name":"S"}]}}}""";

        // Act: read both documents
        var fromArray = Deserialize(array).Metadata!.Tools!;
        var fromObject = Deserialize(obj).Metadata!.Tools!;

        // Assert: the legacy tool, the tool component and the raw service
        var legacy = Assert.Single(fromArray.LegacyTools!);
        Assert.Equal(("V", "A", "1"), (legacy.Vendor, legacy.Name, legacy.Version));
        Assert.Null(fromArray.Components);
        Assert.Equal("B", Assert.Single(fromObject.Components!).Name);
        Assert.Equal("S", Assert.Single(fromObject.Services!).GetProperty("name").GetString());
        Assert.Null(fromObject.LegacyTools);
    }

    /// <summary>
    ///     Proves that tools of another shape do not match the format.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Deserialize_ToolsString_ThrowsJsonException()
    {
        // Act / Assert: tools given as a string are rejected
        Assert.ThrowsAny<JsonException>(() => Deserialize("""{"metadata":{"tools":"x"}}"""));
    }

    /// <summary>
    ///     Proves that a timestamp with an offset is read as UTC and that a UTC time is written in whole seconds with
    ///     the <c>Z</c> suffix.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Timestamp_OffsetReadAsUtcAndWrittenWithZ()
    {
        // Act: read a time with an offset, and write a UTC time
        var read = Deserialize("""{"metadata":{"timestamp":"2025-01-02T03:04:05+02:00"}}""").Metadata!.Timestamp;
        var written = Serialize(new CdxBom { Metadata = new CdxMetadata { Timestamp = new DateTime(2025, 1, 2, 1, 4, 5, DateTimeKind.Utc) } });

        // Assert: UTC on read, the fixed format on write
        Assert.Equal(new DateTime(2025, 1, 2, 1, 4, 5, DateTimeKind.Utc), read);
        Assert.Equal(DateTimeKind.Utc, read!.Value.Kind);
        Assert.Contains("\"timestamp\": \"2025-01-02T01:04:05Z\"", written, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that enumerated values are read in any letter case, with a hyphen or an underscore, and kept in
    ///     their canonical specification spelling.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Deserialize_EnumeratedValues_Canonicalized()
    {
        // Arrange: values in unusual letter case and separators
        const string json = """
            {"metadata":{"lifecycles":[{"phase":"PRE_BUILD"}]},
             "components":[{"type":"Operating_System","scope":"Excluded",
               "hashes":[{"alg":"sha3_256","content":"0"},{"alg":"blake2B-256","content":"0"}],
               "externalReferences":[{"type":"ISSUE_TRACKER","url":"u"}],
               "licenses":[{"license":{"id":"MIT","acknowledgement":"Declared"}},{"expression":"MIT","acknowledgement":"CONCLUDED"}]}],
             "compositions":[{"aggregate":"INCOMPLETE_FIRST_PARTY_ONLY"}]}
            """;

        // Act: read the document
        var bom = Deserialize(json);

        // Assert: the canonical spellings
        var component = Assert.Single(bom.Components!);
        Assert.Equal("pre-build", Assert.Single(bom.Metadata!.Lifecycles!).Phase);
        Assert.Equal("operating-system", component.Type);
        Assert.Equal("excluded", component.Scope);
        Assert.Equal(["SHA3-256", "BLAKE2b-256"], component.Hashes!.Select(h => h.Alg));
        Assert.Equal("issue-tracker", Assert.Single(component.ExternalReferences!).Type);
        Assert.Equal("declared", component.Licenses![0].License!.Acknowledgement);
        Assert.Equal("concluded", component.Licenses[1].Acknowledgement);
        Assert.Equal("incomplete_first_party_only", Assert.Single(bom.Compositions!).Aggregate);
    }

    /// <summary>
    ///     Proves that a value outside an enumeration, a hyphenated aggregate and a non-string value do not match the
    ///     format.
    /// </summary>
    /// <param name="json">The document with the invalid value.</param>
    [Theory]
    [InlineData("""{"components":[{"type":"gadget"}]}""")]
    [InlineData("""{"components":[{"type":3}]}""")]
    [InlineData("""{"components":[{"scope":"sometimes"}]}""")]
    [InlineData("""{"components":[{"hashes":[{"alg":"SHA-999"}]}]}""")]
    [InlineData("""{"components":[{"externalReferences":[{"type":"homepage"}]}]}""")]
    [InlineData("""{"components":[{"licenses":[{"expression":"MIT","acknowledgement":"assumed"}]}]}""")]
    [InlineData("""{"compositions":[{"aggregate":"incomplete-first-party-only"}]}""")]
    [InlineData("""{"metadata":{"lifecycles":[{"phase":"never"}]}}""")]
    public void CycloneDxJsonModel_Deserialize_InvalidEnumeratedValue_ThrowsJsonException(string json)
    {
        // Act / Assert: the document does not match the format
        Assert.ThrowsAny<JsonException>(() => Deserialize(json));
    }

    /// <summary>
    ///     Proves that members the types do not declare are kept with their raw JSON at the top level, in the
    ///     metadata, in a nested component and in a hash, and that kept members are written back.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Deserialize_UnknownMembers_KeptWithRawJson()
    {
        // Arrange: unknown members at several levels
        const string json = """
            {"x-top":{"a":[1,2]},"metadata":{"x-meta":"m","component":{"name":"S",
              "components":[{"name":"N","mime-type":"text/plain","hashes":[{"alg":"MD5","content":"0","x-hash":true}]}]}}}
            """;

        // Act: read the document and write the nested component back
        var bom = Deserialize(json);
        var nested = Assert.Single(bom.Metadata!.Component!.Components!);
        var written = Serialize(new CdxBom { Components = [nested] });

        // Assert: the raw JSON of each unknown member
        Assert.Equal("""{"a":[1,2]}""", bom.Extensions!["x-top"].GetRawText());
        Assert.Equal("\"m\"", bom.Metadata.Extensions!["x-meta"].GetRawText());
        Assert.Equal("\"text/plain\"", nested.Extensions!["mime-type"].GetRawText());
        Assert.Equal("true", Assert.Single(nested.Hashes!).Extensions!["x-hash"].GetRawText());
        Assert.Contains("\"mime-type\": \"text/plain\"", written, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the sections that SbomMark only counts are kept as raw JSON whatever their content.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Deserialize_CountedSections_KeptAsRawJson()
    {
        // Arrange: counted sections with content of any shape
        const string json = """
            {"services":[{"name":"S"},1],"declarations":{"x":1},"signature":{"algorithm":"RS256"},
             "components":[{"name":"C","swid":{"tagId":"t"},"data":[{"type":"dataset"}]}]}
            """;

        // Act: read the document
        var bom = Deserialize(json);

        // Assert: the sections are present with their content
        Assert.Equal(2, bom.Services!.Count);
        Assert.Equal(JsonValueKind.Object, bom.Declarations!.Value.ValueKind);
        Assert.Equal(JsonValueKind.Object, bom.Signature!.Value.ValueKind);
        var component = Assert.Single(bom.Components!);
        Assert.Equal("t", component.Swid!.Value.GetProperty("tagId").GetString());
        Assert.Single(component.Data!);
    }

    /// <summary>
    ///     Proves that a document without any of the counted sections reads them as absent, including a JSON null.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_Deserialize_NullSections_Absent()
    {
        // Act: read a document with null sections
        var bom = Deserialize("""{"services":null,"declarations":null,"components":[{"name":"C","swid":null}]}""");

        // Assert: no section holds content
        Assert.Null(bom.Services);
        Assert.True(bom.Declarations is null or { ValueKind: JsonValueKind.Null });
        Assert.True(Assert.Single(bom.Components!).Swid is null or { ValueKind: JsonValueKind.Null });
    }

    /// <summary>
    ///     Proves that every JSON property that the types write appears in at least one CycloneDX golden file, so the
    ///     golden files pin the name and position of every written property.
    /// </summary>
    [Fact]
    public void CycloneDxJsonModel_WrittenProperties_AllPinnedByGoldenFiles()
    {
        // Arrange: the text of every CycloneDX golden file
        var golden = string.Concat(Directory.GetFiles(Fixture("Golden", "Corpus"), "*.cdx.json").Select(File.ReadAllText));

        // Act: collect the JSON property names of every type reachable from the document
        var names = PropertyNames(CycloneDxJsonContext.Default, typeof(CdxBom));

        // Assert: every written name appears in a golden file
        var missing = names.Where(n => !ReadOnlyNames.Contains(n) && !golden.Contains($"\"{n}\":", StringComparison.Ordinal)).ToList();
        Assert.Empty(missing);
        Assert.Contains("bom-ref", names);
    }

    /// <summary>
    ///     Collects the JSON property names of a type and of the types of its properties, recursively.
    /// </summary>
    /// <param name="context">The serialization context.</param>
    /// <param name="root">The root type.</param>
    /// <returns>The property names.</returns>
    internal static SortedSet<string> PropertyNames(System.Text.Json.Serialization.JsonSerializerContext context, Type root)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<Type>();
        var pending = new Stack<Type>([root]);
        while (pending.Count > 0)
        {
            var type = pending.Pop();
            if (!visited.Add(type) || context.GetTypeInfo(type) is not { } info)
            {
                continue;
            }

            // Properties without a getter are ignored members (never written); extension data has no fixed name
            foreach (var property in info.Properties.Where(p => p.Get != null && !p.IsExtensionData))
            {
                names.Add(property.Name);
                var propertyType = property.PropertyType;
                pending.Push(propertyType.IsGenericType ? propertyType.GetGenericArguments()[0] : propertyType);
            }
        }

        return names;
    }

    /// <summary>
    ///     Serializes a document with the context and normalizes the line endings to LF.
    /// </summary>
    /// <param name="bom">The document.</param>
    /// <returns>The JSON text.</returns>
    private static string Serialize(CdxBom bom) =>
        JsonSerializer.Serialize(bom, CycloneDxJsonContext.Default.CdxBom).Replace("\r\n", "\n");

    /// <summary>
    ///     Deserializes a document with the context.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The document.</returns>
    private static CdxBom Deserialize(string json) =>
        JsonSerializer.Deserialize(json, CycloneDxJsonContext.Default.CdxBom)!;
}
