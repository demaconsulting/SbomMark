### SbomIdentity

![Model Structure](ModelView.svg)

#### Purpose

`SbomIdentity` derives the identifiers of one saved document: the CycloneDX serial number and version, and the SPDX
document namespace. Generated documents derive their identity from the artifact type and the package identity,
including the version [D8], so that rebuilds are reproducible and the CycloneDX and SPDX files of one artifact share
one UUID. Loaded documents follow the revision rules of [D21]: an unchanged save keeps the source identity, and a
revision (a modified or version-upgraded document) gets a revised one. The unit also computes the revision digest that
decides whether a document was modified and derives the revised SPDX namespace.

The unit is in `SbomIdentity.cs`, which also holds the static helper `Uuid5` that creates name-based (version 5) and
random (version 4) UUIDs as RFC 9562 text, and in `RevisionDigest.cs`, which holds the canonical projection of a model
and its RFC 8785 serialization. The file `SpanText.cs` holds a small internal helper that joins and parses slices
of text with the span-based overloads where the target framework has them (.NET 9 and later) and with a copy of the slice where it has not
(.NET Standard 2.0); the license, assets and identity code share it.

#### Data Model

**SbomIdentity** (immutable record, thread-safe):

- `SerialNumber`: `string?` — the CycloneDX `serialNumber` (`urn:uuid:...`), or null to omit it.
- `CycloneDxVersion`: `int` — the CycloneDX `version`.
- `SpdxNamespace`: `string` — the SPDX `documentNamespace`; empty when the identity is derived for a CycloneDX save.
- `IsRevision`: `bool` — true when the save revises a loaded document of the same family, so the writers remove a
  signature [D21].

**Namespace**: `const string` — `8353effb-aadd-4ae3-96fd-7d19cf1ad532`, the SbomMark UUID namespace, fixed forever
[D8].

**DefaultNamespaceBase**: `const string` — `https://spdx.org/spdxdocs`, the default base of SPDX document namespaces,
which SPDX 2.3 section 6.5 allows when the creator owns no website.

**Uuid5** (static, stateless and thread-safe): handles the UUID bytes in network (big-endian) order throughout, as
RFC 9562 prescribes, instead of through `Guid`, whose byte layout is little-endian for the first three fields. UUIDs
are returned as lowercase 8-4-4-4-12 text.

#### Key Methods

**ForGenerated**: Derives the identity of a generated model.

- *Parameters*: `SbomModel model` — the generated model.
- *Returns*: `SbomIdentity`.
- *Preconditions*: The model has an `ArtifactType` and a subject with a name and a non-empty version in NuGet's
  normalized form.
- *Postconditions*: The model is unchanged.

The derivation is:

```text
identityPurl = "pkg:nuget/" + lower(id) + "@" + lower(version)                      (Nupkg)
             | "pkg:generic/" + lower(uriEscape(name)) + "@" + lower(version)       (Msi, Folder)
name         = "sbommark-identity/1" + "\n" + artifactType + "\n" + identityPurl    artifactType: nupkg, msi, folder
uuid         = UUIDv5(Namespace, UTF-8(name))
CycloneDX:     serialNumber = "urn:uuid:" + uuid ; version = 1
SPDX:          documentNamespace = base + "/" + uriEscape(subjectName) + "-" + uriEscape(subjectVersion) + "-" + uuid
```

The base is `model.NamespaceBase` with trailing slashes removed, or `DefaultNamespaceBase` when it is null. The format
is not part of the name, so both files of one artifact share the UUID. With `model.RandomIdentity` set, a random
version 4 UUID replaces the derived one (the opt-out of [D8]); the serial number and the namespace still share it.
Lowercasing uses the invariant culture, so the result does not depend on the machine culture.

**ForLoaded**: Derives the identity of a loaded model for a save in a format [D21].

- *Parameters*: `SbomModel model` — the loaded, canonical model; `FormatId target` — the family and version being
  written; `string currentDigest` — the revision digest of the model now.
- *Returns*: `SbomIdentity`.
- *Preconditions*: None; a missing `SourceIdentity` is treated as empty.
- *Postconditions*: The model is unchanged; the same model and target always give the same identity.

The model is *modified* when `SbomModel.LoadDigest` is set and differs from `currentDigest`, and a same-family save is
an *upgrade* when the target version differs from the source version. The rule is:

- **Same family, no-op** (not modified, not upgraded): the save keeps the source identity: a CycloneDX save keeps the
  `serialNumber` (null when the source has none) and the `version` (1 when absent); an SPDX save keeps the
  `documentNamespace`.
- **CycloneDX revision** (same family, modified or upgraded): the serial number stays and the version is the source
  version (1 when absent) plus 1; `IsRevision` is true.
- **SPDX revision** (same family, modified or upgraded): the namespace is `{base}/{name}-{version}-{uuid}` with
  `uuid = UUIDv5(Namespace, "sbommark-revision/1\n" + sourceNamespace + "\n" + currentDigest)`; the base is
  `model.NamespaceBase` or the default base, and the name and version are those of the subject (escaped);
  `IsRevision` is true.
- **CycloneDX to SPDX**: the namespace is `{base}/{name}-{version}-{uuid}`, where the UUID is the lowercased source
  serial UUID (without `urn:uuid:`), or, when the model was modified, `UUIDv5(Namespace, "sbommark-revision/1\n" +
  serialUuid + "\n" + currentDigest)`.
- **SPDX to CycloneDX**: the serial number is `urn:uuid:` + `UUIDv5(Namespace, "sbommark-source/1\n" +
  sourceNamespace)` and the version is 1; when the model was modified, the name is `"sbommark-revision/1\n" +
  sourceNamespace + "\n" + currentDigest`.
- **Fallback**: when the source lacks the identifier that the rule needs (a CycloneDX source without a `urn:uuid:`
  serial number, or an SPDX source without a namespace), the UUID is derived from the seed
  `"sbommark-source/1\n" + documentName + "\n" + subjectVersion` (or the revision name over the seed), so the result
  stays deterministic. The document name is the model name, else the subject name, else `sbom`.

**RevisionName** (internal): Builds the `sbommark-revision/1` name text of the revision derivation above.

**RevisionDigest.Compute**: Computes the revision digest of a canonical model.

- *Parameters*: `SbomModel model`.
- *Returns*: `string` — the lowercase hexadecimal SHA-256 of the UTF-8 canonical JSON of the projection.
- *Postconditions*: The model is unchanged; equal content gives equal digests, and any change of a neutral field or an
  extension member changes the digest, while the identity fields (origin, source format and identity, the generated
  identity inputs) and the counters do not.

The projection (`RevisionDigest.CanonicalJson`) lists the document name, timestamp, creation information, described
keys, components (every neutral field, with their extension bags), files, relationships (including the source type),
extracted licenses and the document extension bag. Members without a value and empty collections are left out. The text
is RFC 8785 (JCS): members sorted by UTF-16 code units, no insignificant whitespace, `"`, `\` and control characters
escaped (`\b \t \n \f \r`, otherwise `\u00xx` in lowercase), and numbers as the ECMAScript serialization of the double
they denote. The members of an extension bag are parsed from their JSON text and written the same way; a number is
formatted by `RevisionDigest.FormatNumber` (the shortest digits that read back as the same double, laid out as
ECMAScript does; a number beyond the range of a double is laid out from its decimal digits).

**RevisionDigest.Canonicalize**: Writes JSON text in its canonical form (RFC 8785), which the tests use to check the
rules against the specification's examples.
**DerivationName** (internal): Builds the UTF-8 name text of the [D8] derivation shown above.

**Uuid5.Create**: Creates a version 5 UUID.

- *Parameters*: `string namespaceId` — the namespace UUID text, with or without hyphens; `byte[] name` (or a `string`
  overload that encodes the name as UTF-8).
- *Returns*: `string` — the lowercase UUID text.
- *Preconditions*: `name` is not null.
- *Postconditions*: The result depends only on the inputs.

RFC 9562 section 5.5: the SHA-1 of the 16 namespace bytes followed by the name bytes, truncated to 16 bytes, with the
version nibble set to 5 and the variant bits to binary `10`. SHA-1 is used because the RFC prescribes it for this
identifier, not for security.

**Uuid5.CreateRandom**: Creates a version 4 UUID from 16 bytes of a cryptographic random number generator, with the
version nibble set to 4 and the variant bits to binary `10`.

#### Error Handling

- `ForGenerated` throws `InvalidOperationException` ("A generated model needs an artifact type and a subject with a
  name and a version.") when the model has no artifact type, no subject, or a subject without a version.
- `ForGenerated`, `ForLoaded` and `RevisionDigest.CanonicalJson` throw `ArgumentNullException` for a null model;
  `Uuid5.Create` throws it for a null name.
- `Uuid5.Create` throws `FormatException` when the namespace text is not 32 hexadecimal digits.

All exceptions propagate to the caller; the unit handles nothing locally.

#### Dependencies

- **SbomModel** — the input model (`Subject`, `ArtifactType`, `NamespaceBase`, `RandomIdentity`, `Name`,
  `SourceFormat`, `SourceIdentity` and `LoadDigest`; for the digest every neutral field and the extension bags).
- **ContentHashes** — `ToHex` formats the UUID bytes.
- **.NET BCL** — `SHA1`, `SHA256`, `RandomNumberGenerator`, `Encoding.UTF8`, `Uri.EscapeDataString` and
  `System.Text.Json.JsonDocument` (to parse the extension members for the projection).

#### Callers

- **Api** — `SbomDocument` computes the load digest when it wraps a loaded model, and `Save` calls `ForGenerated` for a
  generated model and `ForLoaded` (with the current digest) for a loaded one, after canonicalization (see *Api
  Design*).
- **Formats** — `CycloneDxWriter` and `SpdxWriter` write the identity they are given (see *Formats Design*).
