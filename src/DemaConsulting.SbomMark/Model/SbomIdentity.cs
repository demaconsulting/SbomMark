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


using System.Security.Cryptography;
using System.Text;

namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     Creates name-based (version 5) and random (version 4) UUIDs as RFC 9562 text.
/// </summary>
/// <remarks>
///     The bytes are handled in network (big-endian) order throughout, as RFC 9562 prescribes, instead of through
///     <see cref="Guid"/>, whose byte layout is little-endian for the first three fields. Stateless and thread-safe.
/// </remarks>
internal static class Uuid5
{
    /// <summary>
    ///     Creates a version 5 UUID from a namespace and a name.
    /// </summary>
    /// <remarks>
    ///     RFC 9562 section 5.5: the SHA-1 of the namespace bytes followed by the name bytes, truncated to 16 bytes,
    ///     with the version set to 5 and the variant to the RFC variant. SHA-1 is used here as the RFC prescribes for
    ///     identifiers, not for security.
    /// </remarks>
    /// <param name="namespaceId">The namespace UUID in its text form.</param>
    /// <param name="name">The name bytes. Must not be null.</param>
    /// <returns>The lowercase UUID text.</returns>
    /// <exception cref="FormatException">Thrown when <paramref name="namespaceId"/> is not a UUID.</exception>
    public static string Create(string namespaceId, byte[] name)
    {
        ArgumentNullException.ThrowIfNull(name);

        // Hash the namespace bytes in network order followed by the name
        var input = ParseBytes(namespaceId).Concat(name).ToArray();
#pragma warning disable CA5350, S4790 // SHA-1 is mandated by RFC 9562 for version 5 UUIDs; it is not used for security
        var hash = CryptographicOperations.HashData(HashAlgorithmName.SHA1, input);
#pragma warning restore CA5350, S4790

        // Set the version (5) and variant (binary 10) bits
        var bytes = hash.Take(16).ToArray();
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return Format(bytes);
    }

    /// <summary>
    ///     Creates a version 5 UUID from a namespace and a UTF-8 name.
    /// </summary>
    /// <param name="namespaceId">The namespace UUID in its text form.</param>
    /// <param name="name">The name, encoded as UTF-8.</param>
    /// <returns>The lowercase UUID text.</returns>
    public static string Create(string namespaceId, string name) => Create(namespaceId, Encoding.UTF8.GetBytes(name));

    /// <summary>
    ///     Creates a random version 4 UUID from a cryptographic random number generator.
    /// </summary>
    /// <returns>The lowercase UUID text.</returns>
    public static string CreateRandom()
    {
        var bytes = new byte[16];
        using (var random = RandomNumberGenerator.Create())
        {
            random.GetBytes(bytes);
        }

        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x40);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return Format(bytes);
    }

    /// <summary>
    ///     Converts UUID text to its 16 bytes in network order.
    /// </summary>
    /// <param name="text">The UUID text with or without hyphens.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="FormatException">Thrown when the text is not 32 hexadecimal digits.</exception>
    private static byte[] ParseBytes(string text)
    {
        var hex = text.Replace("-", string.Empty);
        if (hex.Length != 32)
        {
            throw new FormatException($"'{text}' is not a UUID.");
        }

        var bytes = new byte[16];
        for (var i = 0; i < 16; i++)
        {
            bytes[i] = byte.Parse(
                hex.Substring(2 * i, 2),
                System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture);
        }

        return bytes;
    }

    /// <summary>
    ///     Formats 16 bytes in network order as lowercase UUID text.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The UUID text (8-4-4-4-12).</returns>
    private static string Format(byte[] bytes)
    {
        var hex = ContentHashes.ToHex(bytes);
        return $"{hex.Substring(0, 8)}-{hex.Substring(8, 4)}-{hex.Substring(12, 4)}-{hex.Substring(16, 4)}-{hex.Substring(20)}";
    }
}

/// <summary>
///     The identifiers of one saved document: the CycloneDX serial number and version, and the SPDX namespace.
/// </summary>
/// <remarks>
///     <para>
///         Generated documents derive their identity from the artifact type and the package identity, including the
///         version (decision D8), so that rebuilds are reproducible and the CycloneDX and SPDX files of one artifact
///         share one UUID. Loaded documents follow the revision rules of decision D21: a save in the source family
///         without a change keeps the source identity, a revision (a modified or upgraded document) keeps the
///         CycloneDX serial number and increments its version, or derives a new SPDX namespace from the source
///         namespace and the revision digest (see <see cref="RevisionDigest"/>), and a save in the other family
///         derives a new identity from the source identity (and from the digest when the document was modified).
///     </para>
///     <para>
///         Instances are immutable and thread-safe.
///     </para>
/// </remarks>
/// <param name="SerialNumber">The CycloneDX <c>serialNumber</c> (<c>urn:uuid:...</c>), or null to omit it.</param>
/// <param name="CycloneDxVersion">The CycloneDX <c>version</c>.</param>
/// <param name="SpdxNamespace">The SPDX <c>documentNamespace</c>.</param>
/// <param name="IsRevision">
///     True when the save revises a loaded document of the same family, so the writers remove a signature (decision
///     D21).
/// </param>
internal sealed record SbomIdentity(string? SerialNumber, int CycloneDxVersion, string SpdxNamespace, bool IsRevision = false)
{
    /// <summary>
    ///     The SbomMark UUID namespace, fixed forever (decision D8).
    /// </summary>
    public const string Namespace = "8353effb-aadd-4ae3-96fd-7d19cf1ad532";

    /// <summary>
    ///     The default base of SPDX document namespaces, which SPDX 6.5 allows when the creator owns no website.
    /// </summary>
    public const string DefaultNamespaceBase = "https://spdx.org/spdxdocs";

    /// <summary>
    ///     Derives the identity of a generated model.
    /// </summary>
    /// <remarks>
    ///     <c>uuid = UUIDv5(Namespace, "sbommark-identity/1\n" + artifactType + "\n" + identityPurl)</c>, where the
    ///     identity purl is <c>pkg:nuget/{id}@{version}</c> for packages and <c>pkg:generic/{name}@{version}</c>
    ///     otherwise, in lowercase. The version must already be in NuGet's normalized form. With
    ///     <see cref="SbomModel.RandomIdentity"/> set, a random version 4 UUID replaces the derived one.
    /// </remarks>
    /// <param name="model">The generated model, with an artifact type and a subject that has a version.</param>
    /// <returns>The identity.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the model has no artifact type or no subject with a name and a version.
    /// </exception>
    public static SbomIdentity ForGenerated(SbomModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var subject = model.Subject;
        if (model.ArtifactType is not { } artifactType || subject?.Version is not { Length: > 0 } version)
        {
            throw new InvalidOperationException(
                "A generated model needs an artifact type and a subject with a name and a version.");
        }

        // Derive the UUID from the artifact type and the lowercase identity purl, or draw a random one
        var uuid = model.RandomIdentity
            ? Uuid5.CreateRandom()
            : Uuid5.Create(Namespace, DerivationName(artifactType, subject.Name, version));
        return new SbomIdentity(
            "urn:uuid:" + uuid,
            1,
            SpdxNamespaceFor(model.NamespaceBase, subject.Name, version, uuid));
    }

    /// <summary>
    ///     Derives the identity of a loaded model for a save in a format (decision D21).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The model is <em>modified</em> when its revision digest differs from <see cref="SbomModel.LoadDigest"/>,
    ///         and a same-family save is an <em>upgrade</em> when the output version differs from the source version
    ///         (2.2 to 2.3, 1.4, 1.5 and 1.7 to 1.6). A same-family save of an unchanged, not upgraded model keeps the
    ///         source identity. Otherwise it is a revision: CycloneDX keeps the serial number and increments the
    ///         version, and SPDX gets the namespace <c>{base}/{name}-{version}-{uuid}</c> with
    ///         <c>uuid = UUIDv5(Namespace, "sbommark-revision/1\n" + sourceNamespace + "\n" + revisionDigest)</c>.
    ///     </para>
    ///     <para>
    ///         A save in the other family is a new document of that family. A CycloneDX source saved as SPDX gets the
    ///         namespace with the UUID of its serial number; an SPDX source saved as CycloneDX gets the serial
    ///         <c>urn:uuid:UUIDv5(Namespace, "sbommark-source/1\n" + sourceNamespace)</c> and version 1. When the model
    ///         was modified, the digest joins the derivation (<c>sbommark-revision/1</c>), so different content never
    ///         shares an identity. When the source lacks the identifier that a rule needs, the document name takes
    ///         its place, so the result stays deterministic.
    ///     </para>
    /// </remarks>
    /// <param name="model">The loaded, canonical model.</param>
    /// <param name="target">The family and version being written.</param>
    /// <param name="currentDigest">The revision digest of the model now (see <see cref="RevisionDigest"/>).</param>
    /// <returns>The identity.</returns>
    public static SbomIdentity ForLoaded(SbomModel model, FormatId target, string currentDigest)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(currentDigest);
        var source = model.SourceIdentity ?? new SourceIdentity();
        var sourceFamily = model.SourceFormat?.Family;
        var subject = model.Subject;
        var name = subject?.Name ?? model.Name ?? "sbom";
        var version = subject?.Version;
        var modified = model.LoadDigest != null && !string.Equals(model.LoadDigest, currentDigest, StringComparison.Ordinal);
        var sameFamily = sourceFamily == target.Family;
        var revised = sameFamily && (modified || model.SourceFormat!.Version != target.Version);

        // A fallback seed for sources without the identifier that the rule needs
        var seed = "sbommark-source/1\n" + (model.Name ?? name) + "\n" + version;

        if (target.Family == FormatFamily.CycloneDx)
        {
            return CycloneDxIdentityFor(source, sameFamily, revised, modified, seed, currentDigest);
        }

        if (sameFamily && source.SpdxNamespace is { Length: > 0 } sourceNamespace)
        {
            return SameFamilySpdxIdentityFor(model, sourceNamespace, name, version, revised, currentDigest);
        }

        // A CycloneDX source keeps its serial UUID in the derived namespace; a modified one gets a new UUID.
        var serialUuid = SerialUuidOf(source.SerialNumber);
        var uuid = modified
            ? Uuid5.Create(Namespace, RevisionName(serialUuid ?? seed, currentDigest))
            : serialUuid ?? Uuid5.Create(Namespace, seed);
        return new SbomIdentity(null, 1, SpdxNamespaceFor(model.NamespaceBase, name, version, uuid), revised);
    }

    /// <summary>
    ///     Derives the identity of a loaded model that is saved as CycloneDX.
    /// </summary>
    /// <param name="source">The identity read from the source document.</param>
    /// <param name="sameFamily">True when the source is CycloneDX too.</param>
    /// <param name="revised">True when the save is a revision of a same-family source.</param>
    /// <param name="modified">True when the model changed since it was loaded.</param>
    /// <param name="seed">The fallback seed for sources without the identifier that the rule needs.</param>
    /// <param name="currentDigest">The revision digest of the model now.</param>
    /// <returns>The identity.</returns>
    private static SbomIdentity CycloneDxIdentityFor(
        SourceIdentity source, bool sameFamily, bool revised, bool modified, string seed, string currentDigest)
    {
        if (sameFamily)
        {
            // The serial number stays; a revision increments the version (an absent version means 1)
            var current = source.CycloneDxVersion ?? 1;
            return new SbomIdentity(source.SerialNumber, revised ? current + 1 : current, string.Empty, revised);
        }

        var basis = source.SpdxNamespace ?? seed;
        var plain = source.SpdxNamespace != null ? "sbommark-source/1\n" + source.SpdxNamespace : seed;
        var seedText = modified ? RevisionName(basis, currentDigest) : plain;
        return new SbomIdentity("urn:uuid:" + Uuid5.Create(Namespace, seedText), 1, string.Empty);
    }

    /// <summary>
    ///     Derives the identity of a loaded SPDX model that is saved as SPDX and has a source namespace.
    /// </summary>
    /// <param name="model">The loaded, canonical model.</param>
    /// <param name="sourceNamespace">The namespace of the source document.</param>
    /// <param name="name">The subject name.</param>
    /// <param name="version">The subject version, or null.</param>
    /// <param name="revised">True when the save is a revision of the source.</param>
    /// <param name="currentDigest">The revision digest of the model now.</param>
    /// <returns>The identity.</returns>
    private static SbomIdentity SameFamilySpdxIdentityFor(
        SbomModel model, string sourceNamespace, string name, string? version, bool revised, string currentDigest)
    {
        if (!revised)
        {
            return new SbomIdentity(null, 1, sourceNamespace);
        }

        var revisionUuid = Uuid5.Create(Namespace, RevisionName(sourceNamespace, currentDigest));
        return new SbomIdentity(null, 1, SpdxNamespaceFor(model.NamespaceBase, name, version, revisionUuid), true);
    }

    /// <summary>
    ///     Gets the UUID of a CycloneDX serial number.
    /// </summary>
    /// <param name="serialNumber">The serial number, or null.</param>
    /// <returns>The lowercase UUID, or null when the serial number is absent or not a well-formed <c>urn:uuid:</c>.</returns>
    /// <remarks>
    ///     A serial that is not a well-formed urn:uuid is treated as absent, so the deterministic fallback applies.
    /// </remarks>
    private static string? SerialUuidOf(string? serialNumber)
    {
        const string urnPrefix = "urn:uuid:";
        return serialNumber != null &&
               serialNumber.StartsWith(urnPrefix, StringComparison.OrdinalIgnoreCase) &&
               Guid.TryParseExact(serialNumber.Substring(urnPrefix.Length), "D", out _)
            ? serialNumber.Substring(urnPrefix.Length).ToLowerInvariant()
            : null;
    }

    /// <summary>
    ///     Builds the UTF-8 name of the revision derivation of decision D21.
    /// </summary>
    /// <param name="source">The source namespace or other source identifier.</param>
    /// <param name="digest">The revision digest.</param>
    /// <returns>The derivation name text.</returns>
    internal static string RevisionName(string source, string digest) =>
        "sbommark-revision/1\n" + source + "\n" + digest;
    /// <summary>
    ///     Builds the UTF-8 name of the decision D8 derivation.
    /// </summary>
    /// <param name="artifactType">The artifact type.</param>
    /// <param name="name">The package id or artifact name.</param>
    /// <param name="version">The normalized version.</param>
    /// <returns>The derivation name text.</returns>
    internal static string DerivationName(ArtifactType artifactType, string name, string version)
    {
        var identityPurl = artifactType == ArtifactType.Nupkg
            ? "pkg:nuget/" + name.ToLowerInvariant() + "@" + version.ToLowerInvariant()
            : "pkg:generic/" + Uri.EscapeDataString(name).ToLowerInvariant() + "@" + version.ToLowerInvariant();
        var typeText = artifactType switch
        {
            ArtifactType.Nupkg => "nupkg",
            ArtifactType.Msi => "msi",
            _ => "folder",
        };
        return "sbommark-identity/1\n" + typeText + "\n" + identityPurl;
    }

    /// <summary>
    ///     Builds an SPDX document namespace.
    /// </summary>
    /// <param name="namespaceBase">The base, or null for the default.</param>
    /// <param name="name">The subject name.</param>
    /// <param name="version">The subject version, or null.</param>
    /// <param name="uuid">The UUID text.</param>
    /// <returns><c>{base}/{name}-{version}-{uuid}</c> with the name and version escaped.</returns>
    private static string SpdxNamespaceFor(string? namespaceBase, string name, string? version, string uuid)
    {
        var baseText = (namespaceBase ?? DefaultNamespaceBase).TrimEnd('/');
        var versionText = version is { Length: > 0 } text ? Uri.EscapeDataString(text) + "-" : string.Empty;
        return baseText + "/" + Uri.EscapeDataString(name) + "-" + versionText + uuid;
    }
}
