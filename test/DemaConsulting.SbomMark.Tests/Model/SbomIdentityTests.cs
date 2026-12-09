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

namespace DemaConsulting.SbomMark.Tests.Model;

/// <summary>
///     Unit tests for the <see cref="SbomIdentity"/> and <see cref="Uuid5"/> classes.
/// </summary>
public class SbomIdentityTests
{
    /// <summary>
    ///     Proves that the UUIDv5 implementation matches the example of RFC 9562 appendix A.4.
    /// </summary>
    [Fact]
    public void SbomIdentity_UuidV5_RfcExample_MatchesVector()
    {
        // Act: the version 5 UUID of "www.example.com" in the DNS namespace
        var uuid = Uuid5.Create("6ba7b810-9dad-11d1-80b4-00c04fd430c8", "www.example.com");

        // Assert: the RFC test vector
        Assert.Equal("2ed6657d-e927-568b-95e1-2665a8aea6a2", uuid);
    }

    /// <summary>
    ///     Proves that a generated package identity follows the decision D8 derivation: the lowercase identity purl,
    ///     the same UUID in the serial number and the namespace, and version 1.
    /// </summary>
    [Fact]
    public void SbomIdentity_ForGenerated_NupkgIdentity_MatchesDerivation()
    {
        // Arrange: a generated package model with a mixed-case id and a release label
        var model = Generated("2.0.0-Beta");

        // Act: derive the identity
        var identity = SbomIdentity.ForGenerated(model);

        // Assert: the derivation over the lowercase purl, shared by both identifiers
        var uuid = Uuid5.Create(SbomIdentity.Namespace, "sbommark-identity/1\nnupkg\npkg:nuget/demo.minimal@2.0.0-beta");
        Assert.Equal("urn:uuid:" + uuid, identity.SerialNumber);
        Assert.Equal(1, identity.CycloneDxVersion);
        Assert.Equal($"https://spdx.org/spdxdocs/Demo.Minimal-2.0.0-Beta-{uuid}", identity.SpdxNamespace);
    }

    /// <summary>
    ///     Proves that the random-identity opt-in gives version 4 UUIDs that differ per derivation.
    /// </summary>
    [Fact]
    public void SbomIdentity_ForGenerated_RandomRequested_Version4Uuid()
    {
        // Arrange: a generated model that requests random identifiers
        var model = Generated("1.0.0");
        model.RandomIdentity = true;

        // Act: derive the identity twice
        var first = SbomIdentity.ForGenerated(model);
        var second = SbomIdentity.ForGenerated(model);

        // Assert: version 4 UUIDs that differ
        Assert.Equal('4', first.SerialNumber![23]);
        Assert.NotEqual(first.SerialNumber, second.SerialNumber);
    }

    /// <summary>
    ///     Proves that a model without an artifact type or subject version cannot derive a generated identity.
    /// </summary>
    [Fact]
    public void SbomIdentity_ForGenerated_NoArtifactType_Throws()
    {
        // Arrange: a generated model without an artifact type
        var model = Generated("1.0.0");
        model.ArtifactType = null;

        // Act / Assert: the derivation is refused
        Assert.Throws<InvalidOperationException>(() => SbomIdentity.ForGenerated(model));
    }

    /// <summary>
    ///     Proves that a loaded document saved in its own family keeps its source identity.
    /// </summary>
    [Fact]
    public void SbomIdentity_ForLoaded_SameFamily_KeepsSourceIdentity()
    {
        // Arrange: a loaded CycloneDX model and a loaded SPDX model
        var cdx = Loaded(FormatFamily.CycloneDx);
        cdx.SourceIdentity = new SourceIdentity { SerialNumber = "urn:uuid:11111111-2222-3333-4444-555555555555", CycloneDxVersion = 7 };
        var spdx = Loaded(FormatFamily.Spdx);
        spdx.SourceIdentity = new SourceIdentity { SpdxNamespace = "https://example.com/doc-1" };

        // Act: derive the identities for the same family
        var cdxIdentity = SbomIdentity.ForLoaded(cdx, FormatFamily.CycloneDx);
        var spdxIdentity = SbomIdentity.ForLoaded(spdx, FormatFamily.Spdx);

        // Assert: the source identifiers are kept
        Assert.Equal("urn:uuid:11111111-2222-3333-4444-555555555555", cdxIdentity.SerialNumber);
        Assert.Equal(7, cdxIdentity.CycloneDxVersion);
        Assert.Equal("https://example.com/doc-1", spdxIdentity.SpdxNamespace);
    }

    /// <summary>
    ///     Proves that a loaded document saved in the other family gets a deterministic identity derived from its
    ///     source identity.
    /// </summary>
    [Fact]
    public void SbomIdentity_ForLoaded_OtherFamily_DerivedDeterministically()
    {
        // Arrange: a loaded CycloneDX model and a loaded SPDX model
        var cdx = Loaded(FormatFamily.CycloneDx);
        cdx.SourceIdentity = new SourceIdentity { SerialNumber = "urn:uuid:11111111-2222-3333-4444-555555555555" };
        var spdx = Loaded(FormatFamily.Spdx);
        spdx.SourceIdentity = new SourceIdentity { SpdxNamespace = "https://example.com/doc-1" };

        // Act: derive the identities for the other family, twice for SPDX
        var toSpdx = SbomIdentity.ForLoaded(cdx, FormatFamily.Spdx);
        var toCdx = SbomIdentity.ForLoaded(spdx, FormatFamily.CycloneDx);
        var toCdxAgain = SbomIdentity.ForLoaded(spdx, FormatFamily.CycloneDx);

        // Assert: the serial UUID moves into the namespace; the namespace seeds a stable serial number
        Assert.Equal("https://spdx.org/spdxdocs/App-1.0-11111111-2222-3333-4444-555555555555", toSpdx.SpdxNamespace);
        Assert.Equal(
            "urn:uuid:" + Uuid5.Create(SbomIdentity.Namespace, "sbommark-source/1\nhttps://example.com/doc-1"),
            toCdx.SerialNumber);
        Assert.Equal(toCdx, toCdxAgain);
    }

    /// <summary>
    ///     Creates a generated package model with a Demo.Minimal subject.
    /// </summary>
    /// <param name="version">The package version.</param>
    /// <returns>The model.</returns>
    private static SbomModel Generated(string version)
    {
        var model = new SbomModel { ArtifactType = ArtifactType.Nupkg };
        model.Components["subject"] = new Component { Key = "subject", Name = "Demo.Minimal", Version = version };
        model.DescribedKeys.Add("subject");
        return model;
    }

    /// <summary>
    ///     Creates a loaded model with an App 1.0 subject.
    /// </summary>
    /// <param name="family">The source family.</param>
    /// <returns>The model.</returns>
    private static SbomModel Loaded(FormatFamily family)
    {
        var model = new SbomModel
        {
            Origin = ModelOrigin.Loaded,
            SourceFormat = new FormatId(family, family == FormatFamily.CycloneDx ? "1.6" : "2.3"),
        };
        model.Components["app"] = new Component { Key = "app", Name = "App", Version = "1.0" };
        model.DescribedKeys.Add("app");
        return model;
    }
}
