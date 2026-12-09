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


using CycloneDX;
using CycloneDX.Json;
using CycloneDX.Models;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the CycloneDX.Core features that SbomMarkCore uses: serialization and
///     deserialization of CycloneDX 1.4 to 1.6 JSON and validation against the embedded 1.6 schema.
/// </summary>
public class CycloneDxCoreTests
{
    /// <summary>
    ///     Proves that a CycloneDX 1.6 document with the fields SbomMark writes serializes, deserializes back to the
    ///     same values, and serializes again to the same text.
    /// </summary>
    [Fact]
    public void CycloneDxCore_Serializer_Bom16_RoundTrips()
    {
        // Arrange: a document with metadata, a component with hashes, licenses and properties, and compositions
        var bom = new Bom
        {
            SpecVersion = SpecificationVersion.v1_6,
            SerialNumber = "urn:uuid:9b617863-56b0-53c4-8c49-9a3623834de8",
            Version = 1,
            Metadata = new Metadata
            {
                Timestamp = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc),
                Component = new Component { Type = Component.Classification.Library, BomRef = "app", Name = "App", Version = "1.0" },
            },
            Components =
            [
                new Component
                {
                    Type = Component.Classification.Library,
                    BomRef = "lib",
                    Name = "Lib",
                    Version = "2.0",
                    Scope = Component.ComponentScope.Excluded,
                    Hashes = [new Hash { Alg = Hash.HashAlgorithm.SHA_512, Content = new string('a', 128) }],
                    Licenses = [new LicenseChoice { License = new License { Id = "MIT", Acknowledgement = LicenseAcknowledgementEnumeration.Concluded } }],
                    Properties = [new Property { Name = "bsi:component:archive", Value = "archive" }],
                },
            ],
            Dependencies = [new Dependency { Ref = "app", Dependencies = [new Dependency { Ref = "lib" }] }],
            Compositions = [new Composition { Aggregate = Composition.AggregateType.Complete, Dependencies = ["lib"] }],
        };

        // Act: serialize, deserialize and serialize again
        var json = Serializer.Serialize(bom);
        var back = Serializer.Deserialize(json);
        var again = Serializer.Serialize(back);

        // Assert: the values survive and the text is stable
        Assert.Equal("1.6", back.SpecVersionString);
        Assert.Equal(bom.SerialNumber, back.SerialNumber);
        var component = Assert.Single(back.Components);
        Assert.Equal(Component.ComponentScope.Excluded, component.Scope);
        Assert.Equal(LicenseAcknowledgementEnumeration.Concluded, component.Licenses[0].License.Acknowledgement);
        Assert.Equal("lib", Assert.Single(back.Dependencies[0].Dependencies).Ref);
        Assert.Equal(json, again);
    }

    /// <summary>
    ///     Proves that CycloneDX 1.4, 1.5 and 1.6 documents deserialize, including the legacy tools array of 1.4.
    /// </summary>
    [Fact]
    public void CycloneDxCore_Serializer_SpecVersions14To16_Deserialize()
    {
        // Arrange: minimal documents of each version; 1.4 uses the legacy tools array
        const string v14 = """{"bomFormat":"CycloneDX","specVersion":"1.4","metadata":{"tools":[{"vendor":"V","name":"legacy","version":"1"}]}}""";
        const string v15 = """{"bomFormat":"CycloneDX","specVersion":"1.5","metadata":{"tools":{"components":[{"type":"application","name":"modern"}]}}}""";
        const string v16 = """{"bomFormat":"CycloneDX","specVersion":"1.6","metadata":{"manufacturer":{"name":"M"}}}""";

        // Act: deserialize each document
        var bom14 = Serializer.Deserialize(v14);
        var bom15 = Serializer.Deserialize(v15);
        var bom16 = Serializer.Deserialize(v16);

        // Assert: the versions and the version-specific fields
        Assert.Equal("1.4", bom14.SpecVersionString);
        Assert.Equal("legacy", Assert.Single(bom14.Metadata.Tools.Tools).Name);
        Assert.Equal("1.5", bom15.SpecVersionString);
        Assert.Equal("modern", Assert.Single(bom15.Metadata.Tools.Components).Name);
        Assert.Equal("1.6", bom16.SpecVersionString);
        Assert.Equal("M", bom16.Metadata.Manufacturer.Name);
    }

    /// <summary>
    ///     Proves that the validator accepts a valid 1.6 document and rejects an invalid one, offline.
    /// </summary>
    [Fact]
    public void CycloneDxCore_Validator_InvalidBom16_Rejected()
    {
        // Arrange: a valid document and one with an unknown component type
        const string valid = """{"bomFormat":"CycloneDX","specVersion":"1.6","version":1,"components":[{"type":"library","name":"x"}]}""";
        const string invalid = """{"bomFormat":"CycloneDX","specVersion":"1.6","version":1,"components":[{"type":"spaceship","name":"x"}]}""";

        // Act: validate both against the 1.6 schema
        var accepted = Validator.Validate(valid, SpecificationVersion.v1_6);
        var rejected = Validator.Validate(invalid, SpecificationVersion.v1_6);

        // Assert: the valid one passes and the invalid one fails with a message
        Assert.True(accepted.Valid);
        Assert.False(rejected.Valid);
        Assert.NotEmpty(rejected.Messages);
    }
}
