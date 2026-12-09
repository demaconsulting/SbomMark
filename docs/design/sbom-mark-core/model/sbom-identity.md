### SbomIdentity

![Model Structure](ModelView.svg)

#### Purpose

`SbomIdentity` derives the identifiers of one saved document: the CycloneDX serial number and version, and the SPDX
document namespace. Generated documents derive their identity from the artifact type and the package identity,
including the version [D8], so that rebuilds are reproducible and the CycloneDX and SPDX files of one artifact share
one UUID. Loaded documents follow an interim rule until the revision identity of [D21] replaces it in PR 4.

The unit is in `SbomIdentity.cs`, which also holds the static helper `Uuid5` that creates name-based (version 5) and
random (version 4) UUIDs as RFC 9562 text.

#### Data Model

**SbomIdentity** (immutable record, thread-safe):

- `SerialNumber`: `string?` — the CycloneDX `serialNumber` (`urn:uuid:...`), or null to omit it.
- `CycloneDxVersion`: `int` — the CycloneDX `version`.
- `SpdxNamespace`: `string` — the SPDX `documentNamespace`; empty when the identity is derived for a CycloneDX save.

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

**ForLoaded**: Derives the identity of a loaded model for a save in a format family (interim rule until [D21]).

- *Parameters*: `SbomModel model` — the loaded model; `FormatFamily target` — the family being written.
- *Returns*: `SbomIdentity`.
- *Preconditions*: None; a missing `SourceIdentity` is treated as empty.
- *Postconditions*: The model is unchanged; the same model and target always give the same identity.

The rule is:

- **Same family**: a CycloneDX save of a CycloneDX source keeps the source `serialNumber` (null when the source has
  none) and `version` (1 when absent); an SPDX save of an SPDX source keeps the source `documentNamespace`.
- **CycloneDX to SPDX**: the namespace is `{DefaultNamespaceBase}/{name}-{version}-{serial uuid}`, where the name and
  version are those of the subject (escaped) and the serial UUID is the lowercased source `serialNumber` without its
  `urn:uuid:` prefix.
- **SPDX to CycloneDX**: the serial number is `urn:uuid:` + `UUIDv5(Namespace, "sbommark-source/1\n" + sourceNamespace)`
  and the version is 1.
- **Fallback**: when the source lacks the identifier that the rule needs (a CycloneDX source without a `urn:uuid:`
  serial number, or an SPDX source without a namespace), the UUID is derived from the seed
  `"sbommark-source/1\n" + documentName + "\n" + subjectVersion`, so the result stays deterministic. The document name
  is the model name, else the subject name, else `sbom`.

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
- `ForGenerated` and `ForLoaded` throw `ArgumentNullException` for a null model; `Uuid5.Create` throws it for a null
  name.
- `Uuid5.Create` throws `FormatException` when the namespace text is not 32 hexadecimal digits.

All exceptions propagate to the caller; the unit handles nothing locally.

#### Dependencies

- **SbomModel** — the input model (`Subject`, `ArtifactType`, `NamespaceBase`, `RandomIdentity`, `Name`,
  `SourceFormat` and `SourceIdentity`).
- **ContentHashes** — `ToHex` formats the UUID bytes.
- **.NET BCL** — `SHA1`, `RandomNumberGenerator`, `Encoding.UTF8` and `Uri.EscapeDataString`.

#### Callers

- **Api** — `SbomDocument.Save` calls `ForGenerated` for a generated model and `ForLoaded` for a loaded one, after
  canonicalization (see *Api Design*).
- **Formats** — `CycloneDxWriter` and `SpdxWriter` write the identity they are given (see *Formats Design*).
