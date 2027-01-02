## Model

![Model Structure](ModelView.svg)

### Overview

The `Model` subsystem is the internal neutral SBOM model. Both formats are read into it and written from it, so the
two output files of one artifact carry the same content and conversion between the formats never goes through
a lossy intermediate. The subsystem owns the types, the invariants, the relationship set, the completeness
statements, the hash algorithms, the identity derivation, the canonical ordering, the revision digest and the
extension bag.

All types are internal (`DemaConsulting.SbomMark.Model`), mutable while being built, and canonicalized before
identity derivation, conformance and writing. The subsystem references no third-party library.

This document describes the designed state of the subsystem for all PRs. The units listed under *Units* have their own
unit design documents. The extension bag (`ExtensionBag`) is part of the SbomModel unit, and the revision digest
(`RevisionDigest`, which holds the canonical projection and the RFC 8785 writer) is part of the SbomIdentity unit
[D21]. `SbomModel.UnmappedCounts` is the counting side of the extension bag (see *Extension bag*).

### Interfaces

The Model subsystem is internal. It is consumed by the other subsystems:

- **Formats** reads documents into the model and writes the model (see *Formats Design*).
- **Generation** and **Decoration** build and change the model.
- **Conformance** and **Reporting** read the model; Conformance also reads the CycloneDX projection that the writer
  would produce.
- **Api** wraps the model in `SbomDocument` and `ComponentInfo`.

Every one of these consumers is implemented.

The subsystem provides:

- the model types described under *Design*;
- content hashes and the streaming payload file hashes (`ContentHashes`);
- SPDX license expression parsing and validation against the embedded SPDX License List (`LicenseExpression` and
  `SpdxLicenseList`);
- package URL parsing and canonicalization (`PackageUrl`);
- identity derivation for generated documents, and the revision identity of loaded documents (`SbomIdentity`);
- canonicalization (`ModelOrdering`);
- the canonical projection and the revision digest (`RevisionDigest`);
- the extension bag (`ExtensionBag`) that carries data the neutral model has no field for.

### Design

#### Types

The block shows the types. The types are described in detail in *SbomModel Design*, *ContentHashes Design*,
*LicenseExpression Design* and *SbomIdentity Design*.

```text
SbomModel
  Origin            : ModelOrigin { Generated, Loaded }                                  [D21]
  SourceFormat      : FormatId?        Loaded only: {Family: CycloneDx|Spdx, Version: "1.4".."1.7" | "2.2"|"2.3"}
  SourceIdentity    : SourceIdentity?  Loaded only: {SerialNumber, CycloneDxVersion} or {SpdxNamespace}
  ArtifactType      : ArtifactType?    { Nupkg, Msi, Folder }; generated only                [D8]
  NamespaceBase     : string?          SPDX namespace base of a generated document, or of the revision that an
                                       extraction writes [D72]; null => default base
  RandomIdentity    : bool             random UUIDv4 instead of the derived UUID             [D8]
  Name              : string?          SPDX document name; null => "{subject.Name} {subject.Version}"
  Timestamp         : DateTimeOffset?  UTC, whole seconds
  Creation          : CreationInfo
  DescribedKeys     : List<string>     subject first
  Components        : SortedDictionary<string, Component>      ordinal
  Files             : SortedDictionary<string, FileEntry>      ordinal
  Relationships     : List<Relationship>   ordered and freed of duplicates by ModelOrdering
  ExtractedLicenses : SortedDictionary<string, ExtractedLicense>
  UnmappedCounts    : SortedDictionary<string, int>   counts of unmapped source data, for the other-family writer
  UnrestoredCategories : SortedSet<string>          categories of UnmappedCounts that no bag restores
  Extensions        : ExtensionBag?                                                                 [D21]
  LoadDigest        : string?          Loaded only: the revision digest at load time; modified = digest differs [D21]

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
ValueSource     { Declared, Inferred, Decorated, Caller, EmbeddedSbom }                     [D11, D63]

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
  SourceRepository : string?       nuspec repository url, kept as written -> externalReferences vcs and source-distribution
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
  Extensions    : ExtensionBag?                                                                  [D21]

FileEntry
  Key, Path     (package-relative, '/', no "./", validated [D12])
  Hashes        : ContentHashes    (generated: SHA-1, SHA-256 and SHA-512 always)
  Kinds         : SortedSet<FileKind> { Binary, Source, Text, Archive, Documentation, Image, Application, Other }
  Classification: BsiClass         from content sniffing                                         [D22]
  ConcludedLicense, Copyright?
  Extensions?                                                                                    [D21]
  (version, supplier and manufacturer are resolved from the container at write time [D22])

Relationship    record (From, Kind: RelationshipKind {Contains, DependsOn, DerivedFrom},
                        Scope?: DependencyScope {Runtime, Development, Build}, To, Comment?)   [D59, D60]
                SourceType?: string   the SPDX type of a loaded relationship when the writer would derive another [D21]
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

**Loaded documents** [D21]: `SbomIdentity.ForLoaded` derives the identity of a loaded document for a save from its
source identity, the revision digest and the output version. A model is *modified* when its digest differs from
`SbomModel.LoadDigest`, and a same-family save is an *upgrade* when the output version differs from the source version
(SPDX 2.2 to 2.3, CycloneDX 1.4, 1.5 and 1.7 to 1.6).

- **No-op** (same family, not modified, not upgraded): the save keeps the source identity: the CycloneDX
  `serialNumber` and `version` (1 when absent), or the SPDX `documentNamespace`. Only the bytes are normalized.
- **Revision, CycloneDX** (same family, modified or upgraded): keep `serialNumber` and increment `version` (an absent
  version counts as 1). The writers remove a signature (SBM2017).
- **Revision, SPDX** (same family, modified or upgraded): `documentNamespace = base + "/" + name + "-" + version + "-"
  - uuid`, where `uuid = UUIDv5(SbomMarkNamespace, "sbommark-revision/1\n" + sourceNamespace + "\n" + revisionDigest)`
  and the base is `SbomModel.NamespaceBase` or the default base. Different content gives a different namespace, and
  the same edit gives the same one. The base of a loaded model is null unless the caller sets it: the extraction sets
  the base of the embedded document [D72].
- **Other family, CycloneDX to SPDX**: `documentNamespace = base + "/" + uriEscape(name) + "-" + uriEscape(version) +
  "-" + serialUuid`, where `serialUuid` is the source `serialNumber` without its `urn:uuid:` prefix, in lowercase;
  when the model was modified, `serialUuid` is `UUIDv5(SbomMarkNamespace, "sbommark-revision/1\n" + serialUuid + "\n"
  - revisionDigest)`.
- **Other family, SPDX to CycloneDX**: `serialNumber = "urn:uuid:" + UUIDv5(SbomMarkNamespace, "sbommark-source/1\n"
  - sourceNamespace)`and`version = 1`; when the model was modified, the name is `"sbommark-revision/1\n" +
  sourceNamespace + "\n" + revisionDigest`.
- **Fallback**: when the source lacks the identifier that the rule needs, the UUID is derived from the seed
  `"sbommark-source/1\n" + documentName + "\n" + subjectVersion`, so the result stays deterministic.
- **`revisionDigest`**: the lowercase hex SHA-256 of the RFC 8785 (JCS) canonical JSON of the canonical model
  projection (see *RevisionDigest*). `SbomDocument.IsModified` (internal) compares it with the digest at load time, so
  no call is tracked.

#### Canonical ordering

`ModelOrdering` puts the model in canonical form before identity derivation, conformance and writing:

- components and files by key (ordinal sorted dictionaries);
- relationships by (From, Kind, Scope, To, Comment, SourceType), with exact duplicates removed;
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
round trip in its own format family.

**Counting side**: `SbomModel.UnmappedCounts` holds, per category (for example `services`, `annotations` or
`hash algorithms`), the number of occurrences of source data that the readers could not map. A save in the other
family restores nothing and reports every non-empty category: SBM2001 for relationship types, SBM2009 for hash
algorithms and SBM2006 for every other category (see *Formats Design*). A save in the source family reports only the
categories in `SbomModel.UnrestoredCategories`, the data that no bag keeps.

**The bag**: `ExtensionBag` belongs to one element: the document (`SbomModel.Extensions`), a component, a file or an
extracted license. It holds the format family of the source and its members by name in ordinal order; each member is
one JSON value of the source format as compact JSON text, so the model stays free of the format types. A member that
is only partly unmapped, such as the `properties` of a component, holds the JSON array of the unmapped items.
Removing an element drops its bag with it.

- **What it holds**: the members that the format JSON types do not declare (their `Extensions`) and the sections that
  the reader only counted: services, vulnerabilities, annotations, formulation, declarations, definitions, citations,
  signatures, `externalDocumentRefs`, snippets, the unmapped relationships (with the keys of the model), the
  properties, external references and checksums that the model did not take, package and file details, and the
  metadata that the model has no field for.
- **Same-family writer**: builds the output from the model, then restores the bag members into the written object.
  Loaded relationships keep their type while it still describes the edge (`Relationship.SourceType`), and restored
  relationships whose endpoints are gone are dropped (SBM2016).
- **Signature**: a CycloneDX signature is kept only when the save leaves the document unchanged; on a revision it is
  removed (SBM2017).
- **Other-family writer**: ignores the bags and reports every non-empty unmapped category, with counts.
- **Identity**: the extension payloads are part of the revision digest, so an edit to restored data changes the
  revision identity.
- **Limits**: members of mapped sub-objects that the format types do not model (for example the comment of a
  CycloneDX external reference that became a model field, or the details of a legacy CycloneDX 1.4 tool) are not kept;
  the legacy tool details are reported (SBM2006). CycloneDX 1.7-only data cannot be written as 1.6 and is reported
  (SBM2006) [D24].

#### Revision digest

`RevisionDigest` (part of the SbomIdentity unit) builds the canonical projection of a canonical model and hashes it. The
projection lists every neutral field of the model, its components, files, relationships and extracted licenses, and the
members of the extension bags (parsed from their JSON text); it leaves out the identity fields (origin, source format
and identity, the generated identity inputs) and the counters. It is serialized as RFC 8785 (JCS) JSON: members sorted
by their UTF-16 code units, no insignificant whitespace, minimal string escapes, and numbers as the ECMAScript
serialization of the double they denote (the shortest digits that read back as the same double; a number beyond the
range of a double is laid out from its decimal digits). Members without a value and empty collections are left out. The
digest is the lowercase hexadecimal SHA-256 of the UTF-8 text.

#### Units

The design names `HashSet` and `HashAlgorithm` were implemented as `ContentHashes` and `HashAlgorithmId`, to avoid
confusion with `System.Collections.Generic.HashSet<T>` and `System.Security.Cryptography.HashAlgorithm`.
`SpdxLicenseList` and `PackageUrl` were added as units of their own. The data types `Component`, `FileEntry`,
`Relationship`, `Party` and `Completeness` are part of the `SbomModel` unit.

- **SbomModel**: the document root and its tightly coupled data types (and the `ExtensionBag`). It holds the origin
  state, source format and identity (loaded only), the artifact type and identity options (generated only), the name,
  the timestamp, the creation information, the described keys, the components, the files, the relationships, the
  extracted licenses, the unmapped counts and the extension bags; a component carries its parties, license values,
  hashes, distribution reference, classification, completeness and properties; a file its package-relative path, hashes,
  kinds, classification and license. The codec of the conformance waivers as component properties
  (`WaiverProperties`, decision D82) is part of the unit too. See *SbomModel Design*.
- **ContentHashes**: the content hashes of an element, keyed by `HashAlgorithmId`, and the streaming payload file
  hashes. See *ContentHashes Design*.
- **LicenseExpression**: `LicenseValue` (NOASSERTION, NONE or an expression) and the SPDX license expression tree. The
  expression tree is designed to be used by Conformance for the license policy (`OR` passes if any branch passes;
  `AND` needs all). See *LicenseExpression Design*.
- **SpdxLicenseList**: the embedded SPDX License List identifiers, looked up case-insensitively. See
  *SpdxLicenseList Design*.
- **PackageUrl**: purl parsing, per-type canonical rendering and the identity key [D27]. See *PackageUrl Design*.
- **SbomIdentity**: the serial number, the CycloneDX version and the SPDX namespace, with the derivation rules above,
  the RFC 9562 UUID helper `Uuid5`, and the revision digest (`RevisionDigest`). See *SbomIdentity Design*.
- **ModelOrdering**: the canonicalization. See *ModelOrdering Design*.
