## Model

![Model Structure](ModelView.svg)

### Overview

The `Model` subsystem is the internal neutral SBOM model. Both formats are read into it and written from it, so the
two output files of one artifact carry the same content and conversion between the formats never goes through
a lossy intermediate. The subsystem owns the types, the invariants, the relationship set, the completeness
statements, the hash algorithms, the identity derivation, the canonical ordering, the canonical projection and the
extension bag.

All types are internal (`DemaConsulting.SbomMark.Model`), mutable while being built, and canonicalized before
identity derivation, conformance and writing. The subsystem references no third-party library.

This document describes the designed state of the subsystem for all PRs. The units listed under *Units* that are
implemented have their own unit design documents; the extension bag (`ExtensionBag`), the canonical projection
(`CanonicalProjection`), the revision triggers (`RevisionTriggers`) and the revision identity remain designed here
and arrive with PR 4 [D21]. Until then `SbomModel.UnmappedCounts` is the precursor of the extension bag (see
*Extension bag*), and loaded documents follow an interim identity rule (see *Identity*).

### Interfaces

The Model subsystem is internal. It is consumed by the other subsystems:

- **Formats** reads documents into the model and writes the model (see *Formats Design*).
- **Generation** and **Decoration** build and change the model.
- **Conformance** and **Reporting** read the model; Conformance also reads the CycloneDX projection that the writer
  would produce.
- **Api** wraps the model in `SbomDocument` and `ComponentInfo`.

Of these consumers, Formats and Api are implemented; Generation, Decoration, Conformance and Reporting are designed
for later PRs.

The subsystem provides:

- the model types described under *Design*;
- content hashes and the streaming payload file hashes (`ContentHashes`);
- SPDX license expression parsing and validation against the embedded SPDX License List (`LicenseExpression` and
  `SpdxLicenseList`);
- package URL parsing and canonicalization (`PackageUrl`);
- identity derivation for generated documents, the interim identity rule for loaded documents and, from PR 4, the
  revision identity (`SbomIdentity`);
- canonicalization (`ModelOrdering`);
- from PR 4, the canonical projection (`CanonicalProjection`) and the revision digest;
- from PR 4, the extension bag (`ExtensionBag`) that carries data the neutral model has no field for.

### Design

#### Types

The block shows the designed types. Fields marked `(PR 4)` are designed and not yet implemented; the implemented types
are described in detail in *SbomModel Design*, *ContentHashes Design*, *LicenseExpression Design* and
*SbomIdentity Design*.

```text
SbomModel
  Origin            : ModelOrigin { Generated, Loaded }                                  [D21]
  SourceFormat      : FormatId?        Loaded only: {Family: CycloneDx|Spdx, Version: "1.4".."1.7" | "2.2"|"2.3"}
  SourceIdentity    : SourceIdentity?  Loaded only: {SerialNumber, CycloneDxVersion} or {SpdxNamespace}
  ArtifactType      : ArtifactType?    { Nupkg, Msi, Folder }; generated only                [D8]
  NamespaceBase     : string?          SPDX namespace base of a generated document; null => default base
  RandomIdentity    : bool             random UUIDv4 instead of the derived UUID             [D8]
  Name              : string?          SPDX document name; null => "{subject.Name} {subject.Version}"
  Timestamp         : DateTimeOffset?  UTC, whole seconds
  Creation          : CreationInfo
  DescribedKeys     : List<string>     subject first
  Components        : SortedDictionary<string, Component>      ordinal
  Files             : SortedDictionary<string, FileEntry>      ordinal
  Relationships     : List<Relationship>   ordered and freed of duplicates by ModelOrdering
  ExtractedLicenses : SortedDictionary<string, ExtractedLicense>
  UnmappedCounts    : SortedDictionary<string, int>   PR 3 precursor of the extension bag
  Extensions        : ExtensionBag?                                                       (PR 4)
  RevisionTriggers  : RevisionTrigger flags { Decorated, Upgraded, ArtifactHashAdded, Edited }   (PR 4) [D21]

CreationInfo
  Organizations : List<Party>   (Kind = Organization; Url/Email carried for BSI SBOM creator)
  Persons       : List<Party>
  Tools         : List<ToolInfo>
  Lifecycle     : LifecyclePhase? { Design, PreBuild, Build, PostBuild, Operations, Discovery, Decommission }
                                (the CycloneDX 1.6 lifecycle phases)
  Context       : string?       generation context (CISA 2025),
                                e.g. "Generated during dotnet pack from the produced package"
  Comment       : string?

ToolInfo        { Name; Version?; Vendor? }
Party           { Kind: PartyKind {Organization, Person}; Name; Email?; Url?; Source: ValueSource }
ValueSource     { Declared, Inferred, Decorated, Caller }                                   [D11]

Element keys    ordinal strings.
                Generated: the canonical purl for packages (NuGet: id lowercased for the key only [D27]);
                "component:{name}@{version}" without a purl; "file:{path}".
                Loaded: the source bom-ref / SPDXID verbatim [D21]

Component
  Key, Kind     : ComponentKind { Application, Library, Framework, Container, OperatingSystem, Device,
                                  DeviceDriver, Firmware, Platform, MachineLearningModel, Data,
                                  CryptographicAsset, Archive, File, Other }
  Group?, Name, Version?
  Supplier      : Party?           null => NOASSERTION; Source records inferred/declared
  Manufacturer  : Party?           BSI component creator (name + url/email)                      [D11, D22]
  Originators   : List<Party>
  Purl?, Cpe?
  Hashes        : ContentHashes    content hashes (for NuGet packages: SHA-512 of the .nupkg)
  Distribution  : DistributionRef? { Url: string?; Hashes: ContentHashes }   BSI deployable form   [D22]
  SourceRepository : string?       nuspec repository url, kept as written -> externalReferences vcs
  Homepage      : string?          kept as written
  Description?, Copyright?
  NoticeText    : string?          the package's NOTICE file text, recorded offline for the notices [D25]
  FileName      : string?          bsi:component:filename / SPDX packageFileName
  Classification: BsiClass { Executable: bool?; Archive: bool?; Structured: bool? }
  DeclaredLicense  : LicenseValue
  ConcludedLicense : LicenseValue
  ConcludedProvenance : LicenseProvenance? { Decoration, UrlTable, FirstParty, DeclaredCopy, Source }   [D23]
  DependencyCompleteness : Completeness { Unknown, Complete, Incomplete }                        [D20]
  ContentCompleteness    : Completeness
  Properties    : SortedDictionary<string,string>   ("sbommark:*" and read-through)
  Extensions    : ExtensionBag?                                                                  (PR 4)

FileEntry
  Key, Path     (package-relative, '/', no "./", validated [D12])
  Hashes        : ContentHashes    (generated: SHA-1, SHA-256 and SHA-512 always)
  Kinds         : SortedSet<FileKind> { Binary, Source, Text, Archive, Documentation, Image, Application, Other }
  Classification: BsiClass         from content sniffing                                         [D22]
  ConcludedLicense, Copyright?
  Extensions?                                                                                    (PR 4)
  (version, supplier and manufacturer are resolved from the container at write time [D22])

Relationship    record (From, Kind: RelationshipKind {Contains, DependsOn},
                        Scope?: DependencyScope {Runtime, Development, Build}, To, Comment?)
                Extensions?                                                                      (PR 4)
LicenseValue    NoAssertion | None | Expression(LicenseExpression)
ExtractedLicense{ Id "LicenseRef-..."; Name?; Text? (required for generated documents); SeeAlso }
HashAlgorithmId { Md5, Sha1, Sha256, Sha384, Sha512, Sha3_256, Sha3_384, Sha3_512, Blake2b256, Blake2b384,
                  Blake2b512, Blake3 }
                (the intersection of SPDX 2.3 and CycloneDX 1.6; Streebog exists only in CycloneDX 1.7 ->
                 extension bag [D24])
FormatId        record (Family: FormatFamily {CycloneDx, Spdx}, Version)
SourceIdentity  { SerialNumber?; CycloneDxVersion?; SpdxNamespace? }
SbomIdentity    record (SerialNumber? "urn:uuid:..."; CycloneDxVersion: int; SpdxNamespace: string)
```

#### Invariants

- Every relationship endpoint and described key resolves (dangling gives SBM1101 at read).
- A generated document has exactly one subject, a timestamp, an organization or person creator, and a tool.
- A file has at most one *contains* parent (extra parents give SBM2007).
- *depends-on* never touches a file, and *contains* never starts at a file.
- Keys are unique across components and files [D27].
- Strings are trimmed; empty strings become null.
- `ConcludedLicense` is an expression only when `ConcludedProvenance` is set [D23].

`SbomModel.Validate` checks the resolution, file, key and provenance invariants for callers that build models directly
(see *SbomModel Design*); `ModelOrdering` applies the trimming rule (see *ModelOrdering Design*).

#### Relationship set, scopes and completeness

The relationship set has three neutral kinds:

- **describes**: the document describes the subject. It has no scope.
- **contains**: a component physically includes a component or a file. It has no scope.
- **depends-on**: a component needs another component. It has one of three scopes:
  - *Runtime*: the dependency ships and is used.
  - *Development*: the dependency is used for development or test only.
  - *Build*: the dependency is used to build or package and does not ship.

*describes* is held by `SbomModel.DescribedKeys`, because it always starts at the document. *contains* and
*depends-on* are `Relationship` edges in a list, which `ModelOrdering` puts in canonical order and frees of exact
duplicates.

Every dependency of the restore graph is a component with one of these scopes (decision D6): the SBOM records shipped
and build-only dependencies alike, and the scope tells them apart. **Direct or transitive** is not stored: a
component is *direct* when the subject depends on it or contains it, and *transitive* otherwise. It is derived from the
graph, so it also works for SBOMs from other tools, and the dependency report uses it (decision D25).

**Completeness** [D20] is attached to components:

- `DependencyCompleteness` covers the component's direct *depends-on* set;
- `ContentCompleteness` covers its *contains* set.

Generated components from the restore graph are Complete (the assets file is a full transitive closure). The subject's
content is Complete (the whole artifact is hashed). Decoration components are Unknown unless the decoration declares
`dependencies-complete: true`. Unmatched nuspec dependencies are Unknown.

#### Hash algorithms

- **Payload files**: SHA-1, SHA-256 and SHA-512, always, in one streaming pass (three `IncrementalHash` instances in
  `ContentHashes.ComputeFileHashes`). SHA-1 is required by SPDX 2.x and is never the only hash.
- **NuGet packages**: the SHA-512 of the `.nupkg` (from the assets `sha512`, base64 converted to lowercase hex), in
  `hashes` and in the distribution reference [D22].
- **Bundled-file matching** [D6]: the SHA-256 of a package folder's asset files, compared with the payload files'
  SHA-256 values, after a leaf-name prefilter.
- **Subject**: no hash in the embedded SBOM. `extract` sidecars add the artifact's SHA-512 as the distribution
  reference [D19].
- **Foreign**: every neutral algorithm is kept; others (SPDX: SHA224, MD2, MD4, MD6, ADLER32; CycloneDX 1.7: Streebog)
  go to the extension bag, restored or reported (SBM2009). In PR 3 they are counted in `UnmappedCounts` and reported
  with SBM2009 on every save. Hash values that are not valid hexadecimal of the expected length are skipped by the
  readers and counted as `invalid hashes` (see *ContentHashes Design*).

#### Identity

**Generated documents** (owner rule [D8]: derived from the package identity, including the version):

```text
SbomMarkNamespace = 8353effb-aadd-4ae3-96fd-7d19cf1ad532          (fixed forever)
name  = UTF-8( "sbommark-identity/1" + "\n" + artifactType + "\n" + identityPurl )
          artifactType  in { "nupkg", "msi", "folder" }
          identityPurl  = "pkg:nuget/" + lower(id) + "@" + lower(normalizedVersion)        (nupkg)
                        | "pkg:generic/" + lower(uriEscape(name)) + "@" + lower(version)   (msi, folder)
uuid  = UUIDv5(SbomMarkNamespace, name)                    RFC 9562 5.5 (SHA-1, version 5, variant 10)
CycloneDX: serialNumber = "urn:uuid:" + uuid ; version = 1
SPDX:      documentNamespace = base + "/" + uriEscape(subjectName) + "-" + uriEscape(subjectVersion) + "-" + uuid
           base default "https://spdx.org/spdxdocs"; fleet sets a DEMA base; a query or fragment -> SBM3011
```

- **The format is not part of the name**: both files of one artifact share the UUID (a visible pair). The id and the
  version come from the produced nuspec [D10]. `normalizedVersion` is NuGet's normalized form (no build metadata,
  trailing `.0` revision dropped).
- **Trade-off**: rebuilds of the same id and version produce the same serial and namespace even if the content
  changed. This deviates from the CycloneDX SHOULD ("unique ... even if the contents ... have not changed") and from
  SPDX 6.5 for unreleased rebuilds. It is acceptable because nuget.org forbids re-publishing an id and version, so
  colliding documents never ship together. The risk is a private feed that is re-pushed with stale caches. The opt-out
  `SbomMarkRandomIdentity=true` (CLI `--random-identity`) uses UUIDv4.
- **Model fields**: the base is `SbomModel.NamespaceBase` (null gives the default) and the opt-out is
  `SbomModel.RandomIdentity`; `SbomIdentity.ForGenerated` applies the rule (see *SbomIdentity Design*).

**Loaded documents (interim rule, PR 3)**: until the revision identity below arrives with PR 4, `SbomIdentity.ForLoaded`
derives the identity of a loaded document from its source identity. It is superseded by [D21] in PR 4.

- **Same family**: the save keeps the source identity: the CycloneDX `serialNumber` and `version` (1 when absent), or
  the SPDX `documentNamespace`.
- **CycloneDX to SPDX**: `documentNamespace = "https://spdx.org/spdxdocs/" + uriEscape(name) + "-" +
  uriEscape(version) + "-" + serialUuid`, where the name and version are those of the subject and `serialUuid` is the
  source `serialNumber` without its `urn:uuid:` prefix, in lowercase.
- **SPDX to CycloneDX**: `serialNumber = "urn:uuid:" + UUIDv5(SbomMarkNamespace, "sbommark-source/1\n" +
  sourceNamespace)` and `version = 1`.
- **Fallback**: when the source lacks the identifier that the rule needs, the UUID is derived from the seed
  `"sbommark-source/1\n" + documentName + "\n" + subjectVersion`, so the result stays deterministic.

**Revisions** (loaded documents that change, and `extract` sidecars; PR 4) [D21]:

- **CycloneDX**: keep `serialNumber` and increment `version`.
- **SPDX**: `documentNamespace = base + "/" + name + "-" + version + "-" + uuid`, where
  `uuid = UUIDv5(SbomMarkNamespace, "sbommark-revision/1\n" + sourceNamespace + "\n" + revisionDigest)`.
- **`revisionDigest`**: the lowercase hex SHA-256 of the RFC 8785 (JCS) canonical JSON of the canonical model
  projection. The projection includes every neutral field and the extension payloads, serialized by the format data
  types and then canonicalized, and excludes the identity fields.
- **No-op**: if the revision digest equals the digest at load time and no upgrade happened, the source identity is
  kept.

#### Canonical ordering

`ModelOrdering` puts the model in canonical form before identity derivation, conformance and writing:

- components and files by key (ordinal sorted dictionaries);
- relationships by (From, Kind, Scope, To, Comment), with exact duplicates removed;
- hashes by algorithm (`ContentHashes` enumerates in the `HashAlgorithmId` order);
- properties and extracted licenses by name (ordinal sorted dictionaries);
- creators: the first organization (the SBOM creator) stays first, the other organizations and the persons
  (separate lists) by name, then email; tools by name, then version;
- described keys in their order with repetitions removed, so the subject stays first;
- compositions by (aggregate, kind); the model holds no compositions, the CycloneDX writer derives them from the
  completeness values (see *Formats Design*).

It also trims every string value (empty strings become null), removes unnamed parties, tools and blank properties,
canonicalizes valid purls, and merges NuGet components whose purls differ only in letter case [D27] (see
*ModelOrdering Design*).

Everything is ordinal and uses the invariant culture. No absolute paths, user names or machine names appear in the
model output. The writers add the byte-level normalization (see *Formats Design*).

#### Extension bag

The extension bag [D21] carries data that the neutral model has no field for, so that a loaded document survives a
round trip. It is designed for PR 4.

**PR 3 precursor**: `SbomModel.UnmappedCounts` holds, per category (for example `services`, `annotations` or
`hash algorithms`), the number of occurrences of source data that the readers could not map. Nothing is restored yet,
so every save reports each non-empty category, whatever the target family: SBM2001 for relationship types, SBM2009 for
hash algorithms and SBM2006 for every other category (see *Formats Design*).

The designed extension bag:

- **What it holds**: each loaded element keeps a deep clone of its format data object (SbomMark's own JSON types, with
  their `Extensions`, decision D29) and the source family. The document bag keeps the unmapped remainders: services,
  vulnerabilities, annotations, snippets, unmapped relationships with their original SPDXIDs, `externalDocumentRefs`,
  BOM-links, and the signature.
- **Same-family writer**: starts from the clone, overwrites every mapped field from the model, rebuilds the structure,
  writes unchanged loaded relationships with their original type, and drops restored relationships whose endpoints are
  gone (SBM2016).
- **Signature**: a signature is kept only on a no-op save; otherwise it is removed (SBM2017).
- **Other-family writer**: one SBM2006 per non-empty unmapped category, with counts.
- **Identity**: the extension payloads are part of the revision digest, so an edit to restored data changes the
  revision identity.
- **Limits**: none for JSON members: the format data types keep every member they do not declare with its raw JSON.
  CycloneDX 1.7-only data cannot be written to 1.6 (SBM2006) [D24].

#### Units

The design names `HashSet` and `HashAlgorithm` were implemented as `ContentHashes` and `HashAlgorithmId`, to avoid
confusion with `System.Collections.Generic.HashSet<T>` and `System.Security.Cryptography.HashAlgorithm`.
`SpdxLicenseList` and `PackageUrl` were added as units of their own. The data types `Component`, `FileEntry`,
`Relationship`, `Party` and `Completeness` are part of the `SbomModel` unit.

- **SbomModel**: the document root and its tightly coupled data types. It holds the origin state, source format and
  identity (loaded only), the artifact type and identity options (generated only), the name, the timestamp, the
  creation information, the described keys, the components, the files, the relationships, the extracted licenses and
  the unmapped counts; a component carries its parties, license values, hashes, distribution reference,
  classification, completeness and properties; a file its package-relative path, hashes, kinds, classification and
  license. See *SbomModel Design*.
- **ContentHashes**: the content hashes of an element, keyed by `HashAlgorithmId`, and the streaming payload file
  hashes. See *ContentHashes Design*.
- **LicenseExpression**: `LicenseValue` (NOASSERTION, NONE or an expression) and the SPDX license expression tree. The
  expression tree is designed to be used by Conformance for the license policy (`OR` passes if any branch passes;
  `AND` needs all). See *LicenseExpression Design*.
- **SpdxLicenseList**: the embedded SPDX License List identifiers, looked up case-insensitively. See
  *SpdxLicenseList Design*.
- **PackageUrl**: purl parsing, per-type canonical rendering and the identity key [D27]. See *PackageUrl Design*.
- **SbomIdentity**: the serial number, the CycloneDX version and the SPDX namespace, with the derivation rules above,
  and the RFC 9562 UUID helper `Uuid5`. See *SbomIdentity Design*.
- **ModelOrdering**: the canonicalization. See *ModelOrdering Design*.
- **ExtensionBag** (PR 4): the deep clones and the unmapped remainders; it replaces `UnmappedCounts`.
- **CanonicalProjection** (PR 4): the neutral-field projection (including the extension payloads) from which the
  revision digest is computed.
