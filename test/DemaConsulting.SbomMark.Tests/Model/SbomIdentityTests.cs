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
    ///     Proves that a loaded document saved unchanged in its own family and version keeps its source identity.
    /// </summary>
    [Fact]
    public void SbomIdentity_ForLoaded_SameFamily_KeepsSourceIdentity()
    {
        // Arrange: a loaded CycloneDX model and a loaded SPDX model, unchanged since the load
        var cdx = Loaded(FormatFamily.CycloneDx);
        cdx.SourceIdentity = new SourceIdentity { SerialNumber = "urn:uuid:11111111-2222-3333-4444-555555555555", CycloneDxVersion = 7 };
        var spdx = Loaded(FormatFamily.Spdx);
        spdx.SourceIdentity = new SourceIdentity { SpdxNamespace = "https://example.com/doc-1" };

        // Act: derive the identities for the same family
        var cdxIdentity = ForLoaded(cdx, FormatFamily.CycloneDx, "1.6");
        var spdxIdentity = ForLoaded(spdx, FormatFamily.Spdx, "2.3");

        // Assert: the source identifiers are kept and the saves are no revisions
        Assert.Equal("urn:uuid:11111111-2222-3333-4444-555555555555", cdxIdentity.SerialNumber);
        Assert.Equal(7, cdxIdentity.CycloneDxVersion);
        Assert.Equal("https://example.com/doc-1", spdxIdentity.SpdxNamespace);
        Assert.False(cdxIdentity.IsRevision);
        Assert.False(spdxIdentity.IsRevision);
    }

    /// <summary>
    ///     Proves that a modified or upgraded CycloneDX document keeps its serial number and increments its version.
    /// </summary>
    [Fact]
    public void SbomIdentity_ForLoaded_CycloneDxRevision_IncrementsVersion()
    {
        // Arrange: a loaded CycloneDX 1.6 model that is then changed, and a 1.5 model that is unchanged
        var modified = Loaded(FormatFamily.CycloneDx);
        modified.SourceIdentity = new SourceIdentity { SerialNumber = "urn:uuid:11111111-2222-3333-4444-555555555555", CycloneDxVersion = 7 };
        modified.LoadDigest = RevisionDigest.Compute(modified);
        modified.Components["app"].Description = "changed";
        var upgraded = Loaded(FormatFamily.CycloneDx);
        upgraded.SourceFormat = new FormatId(FormatFamily.CycloneDx, "1.5");
        upgraded.SourceIdentity = new SourceIdentity { SerialNumber = "urn:uuid:11111111-2222-3333-4444-555555555555" };
        upgraded.LoadDigest = RevisionDigest.Compute(upgraded);

        // Act: derive the identities
        var modifiedIdentity = ForLoaded(modified, FormatFamily.CycloneDx, "1.6");
        var upgradedIdentity = ForLoaded(upgraded, FormatFamily.CycloneDx, "1.6");

        // Assert: the serial number stays and the version increments (an absent version counts as 1)
        Assert.Equal("urn:uuid:11111111-2222-3333-4444-555555555555", modifiedIdentity.SerialNumber);
        Assert.Equal(8, modifiedIdentity.CycloneDxVersion);
        Assert.True(modifiedIdentity.IsRevision);
        Assert.Equal(2, upgradedIdentity.CycloneDxVersion);
        Assert.True(upgradedIdentity.IsRevision);
    }

    /// <summary>
    ///     Proves that a revised SPDX document gets a namespace derived from the source namespace and the revision
    ///     digest, and that the same edit gives the same namespace.
    /// </summary>
    [Fact]
    public void SbomIdentity_ForLoaded_SpdxRevision_NamespaceFromSourceAndDigest()
    {
        // Arrange: an SPDX 2.2 model upgraded to 2.3 with no other change, and the same model edited
        var upgraded = Loaded(FormatFamily.Spdx);
        upgraded.SourceFormat = new FormatId(FormatFamily.Spdx, "2.2");
        upgraded.SourceIdentity = new SourceIdentity { SpdxNamespace = "https://example.com/doc-1" };
        upgraded.LoadDigest = RevisionDigest.Compute(upgraded);
        var edited = Loaded(FormatFamily.Spdx);
        edited.SourceIdentity = new SourceIdentity { SpdxNamespace = "https://example.com/doc-1" };
        edited.LoadDigest = RevisionDigest.Compute(edited);
        edited.Components["app"].Description = "changed";

        // Act: derive the identities, the edit twice
        var upgradedIdentity = ForLoaded(upgraded, FormatFamily.Spdx, "2.3");
        var editedIdentity = ForLoaded(edited, FormatFamily.Spdx, "2.3");
        var editedAgain = ForLoaded(edited, FormatFamily.Spdx, "2.3");

        // Assert: the namespace is the UUIDv5 of the source namespace and the digest, and differs by content
        var uuid = Uuid5.Create(SbomIdentity.Namespace, SbomIdentity.RevisionName("https://example.com/doc-1", RevisionDigest.Compute(edited)));
        Assert.Equal($"https://spdx.org/spdxdocs/App-1.0-{uuid}", editedIdentity.SpdxNamespace);
        Assert.Equal(editedIdentity, editedAgain);
        Assert.NotEqual(upgradedIdentity.SpdxNamespace, editedIdentity.SpdxNamespace);
        Assert.NotEqual("https://example.com/doc-1", upgradedIdentity.SpdxNamespace);
        Assert.True(upgradedIdentity.IsRevision);
    }

    /// <summary>
    ///     Proves that a loaded document saved in the other family gets a deterministic identity derived from its
    ///     source identity, and a different one when it was modified.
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
        var toSpdx = ForLoaded(cdx, FormatFamily.Spdx, "2.3");
        var toCdx = ForLoaded(spdx, FormatFamily.CycloneDx, "1.6");
        var toCdxAgain = ForLoaded(spdx, FormatFamily.CycloneDx, "1.6");
        spdx.LoadDigest = RevisionDigest.Compute(spdx);
        spdx.Components["app"].Description = "changed";
        var modifiedToCdx = ForLoaded(spdx, FormatFamily.CycloneDx, "1.6");

        // Assert: the serial UUID moves into the namespace; the namespace seeds a stable serial number, which the
        // digest changes when the content changed
        Assert.Equal("https://spdx.org/spdxdocs/App-1.0-11111111-2222-3333-4444-555555555555", toSpdx.SpdxNamespace);
        Assert.Equal(
            "urn:uuid:" + Uuid5.Create(SbomIdentity.Namespace, "sbommark-source/1\nhttps://example.com/doc-1"),
            toCdx.SerialNumber);
        Assert.Equal(toCdx, toCdxAgain);
        Assert.NotEqual(toCdx.SerialNumber, modifiedToCdx.SerialNumber);
        Assert.Equal(1, modifiedToCdx.CycloneDxVersion);
    }

    /// <summary>
    ///     Proves that a CycloneDX serial number that is not a well-formed urn:uuid takes the deterministic fallback
    ///     instead of being copied into the SPDX namespace.
    /// </summary>
    [Theory]
    [InlineData("urn:uuid:not-a-uuid")]
    [InlineData("urn:uuid:")]
    [InlineData("urn:uuid:1111111-2222-3333-4444-555555555555")]
    public void SbomIdentity_ForLoaded_MalformedSerial_UsesFallback(string serial)
    {
        // Arrange: a loaded CycloneDX model with a malformed serial, and one without any serial
        var malformed = Loaded(FormatFamily.CycloneDx);
        malformed.SourceIdentity = new SourceIdentity { SerialNumber = serial };
        var absent = Loaded(FormatFamily.CycloneDx);

        // Act: derive the SPDX identities
        var fromMalformed = ForLoaded(malformed, FormatFamily.Spdx, "2.3");
        var fromAbsent = ForLoaded(absent, FormatFamily.Spdx, "2.3");

        // Assert: both use the same deterministic fallback and the namespace ends in a well-formed UUID
        Assert.Equal(fromAbsent.SpdxNamespace, fromMalformed.SpdxNamespace);
        Assert.DoesNotContain("not-a-uuid", fromMalformed.SpdxNamespace, StringComparison.Ordinal);
        Assert.True(Guid.TryParseExact(fromMalformed.SpdxNamespace.Substring(fromMalformed.SpdxNamespace.Length - 36), "D", out _));
    }

    /// <summary>
    ///     Derives the identity of a loaded model with its current revision digest.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="family">The target family.</param>
    /// <param name="version">The target version.</param>
    /// <returns>The identity.</returns>
    private static SbomIdentity ForLoaded(SbomModel model, FormatFamily family, string version) =>
        SbomIdentity.ForLoaded(model, new FormatId(family, version), RevisionDigest.Compute(model));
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

    /// <summary>
    ///     Proves that JSON text is canonicalized as RFC 8785 prescribes: sorted members, minimal escapes, and numbers
    ///     in the ECMAScript layout.
    /// </summary>
    [Fact]
    public void RevisionDigest_Canonicalize_Rfc8785Rules_Applied()
    {
        // Arrange: an object with unsorted members, the escapes of RFC 8785 section 3.2.2 and several number forms
        const string json = "{\"numbers\":[333333333.33333329,1E30,4.50,2e-3,0.000000000000000000000000001,100,-0,1.5e300],"
                            + "\"string\":\"\\u20ac$\\u000F\\u000aA'B\\\"\\\\\\\\\\\"/\",\"literals\":[null,true,false]}";

        // Act: canonicalize
        var canonical = RevisionDigest.Canonicalize(json);

        // Assert: members sorted, numbers in the ECMAScript layout, only the required characters escaped
        Assert.Equal(
            "{\"literals\":[null,true,false],\"numbers\":[333333333.3333333,1e+30,4.5,0.002,1e-27,100,0,1.5e+300],"
            + "\"string\":\"\u20ac$\\u000f\\nA'B\\\"\\\\\\\\\\\"/\"}",
            canonical);
    }

    /// <summary>
    ///     Proves the number serialization of RFC 8785: the ECMAScript layout of the double, and the decimal layout for a
    ///     number beyond the range of a double.
    /// </summary>
    /// <param name="text">The number as JSON writes it.</param>
    /// <param name="expected">The canonical text.</param>
    [Theory]
    [InlineData("0", "0")]
    [InlineData("0.0", "0")]
    [InlineData("12", "12")]
    [InlineData("-12.50", "-12.5")]
    [InlineData("0.000001", "0.000001")]
    [InlineData("0.0000001", "1e-7")]
    [InlineData("1e21", "1e+21")]
    [InlineData("1e20", "100000000000000000000")]
    [InlineData("123.456e2", "12345.6")]
    [InlineData("333333333.33333329", "333333333.3333333")]
    [InlineData("9007199254740993", "9007199254740992")]
    [InlineData("0.1", "0.1")]
    [InlineData("5e-324", "5e-324")]
    [InlineData("1.7976931348623157e308", "1.7976931348623157e+308")]
    [InlineData("1e400", "1e+400")]
    public void RevisionDigest_FormatNumber_EcmaScriptLayout(string text, string expected) =>
        Assert.Equal(expected, RevisionDigest.FormatNumber(text));
}
