### SbomModel

![Model Structure](ModelView.svg)

#### Purpose

`SbomModel` is the root of the internal neutral SBOM model. Its single responsibility is to hold the content of one
SBOM document in a format-neutral form, so that both readers fill the same types and both writers produce their format
from the same content, and to check the model invariants on request.

The unit also holds the tightly coupled data types that the root is built from, because they have no behavior of
their own and change together:

- `SbomModel.cs`: the document root `SbomModel`;
- `ExtensionBag.cs`: `ExtensionBag`, the data of a loaded element that the model has no field for [D21];
- `Component.cs`: `Component`, `FileEntry` and `Relationship`;
- `ElementKinds.cs`: the enumerations `ComponentKind`, `FileKind`, `RelationshipKind`, `DependencyScope`,
  `PartyKind`, `ValueSource`, `LicenseProvenance`, `LifecyclePhase`, `ModelOrigin`, `ArtifactType` and `FormatFamily`;
- `Completeness.cs`: the `Completeness` enumeration [D20];
- `FormatId.cs`: `FormatId` and `SourceIdentity`;
- `Party.cs`: `Party`;
- `CreationInfo.cs`: `CreationInfo` and `ToolInfo`;
- `BsiClass.cs`: `BsiClass`, `DistributionRef` and `ExtractedLicense`;
- `WaiverProperties.cs`: `WaiverRecord` and `WaiverProperties`, the codec that records a conformance waiver as
  component properties (decision D82).

All types are internal to `DemaConsulting.SbomMark.Model`. The classes are mutable while a model is built and are not
thread-safe; `FormatId` and `Relationship` are immutable records. The model references no third-party library.

#### Data Model

**SbomModel** (the document root):

- `Origin`: `ModelOrigin` (`Generated`, `Loaded`) — the origin state [D21]; default `Generated`.
- `SourceFormat`: `FormatId?` — the format family and declared version of a loaded document; null when generated.
- `SourceIdentity`: `SourceIdentity?` — the identity of a loaded document; null when generated.
- `ArtifactType`: `ArtifactType?` (`Nupkg`, `Msi`, `Folder`) — the artifact kind of a generated document, part of its
  identity [D8].
- `NamespaceBase`: `string?` — the base address of the SPDX namespace of a generated document, or of the revision of a
  loaded document that an extraction writes (the extraction sets the base of the embedded document [D72]); null for the
  default (see *SbomIdentity Design*).
- `RandomIdentity`: `bool` — true when a generated document uses random identifiers instead of the derived ones [D8].
- `Name`: `string?` — the document name; null lets the writers use the subject name and version.
- `Timestamp`: `DateTimeOffset?` — the creation time (UTC, whole seconds), or null when unknown.
- `Creation`: `CreationInfo` — the creation information (read-only reference).
- `DescribedKeys`: `List<string>` — the keys of the described elements; the subject comes first. The *describes*
  relationship is held here instead of as an edge, because it always starts at the document.
- `Components`: `SortedDictionary<string, Component>` — the components by key, in ordinal order.
- `Files`: `SortedDictionary<string, FileEntry>` — the payload files by key, in ordinal order.
- `Relationships`: `List<Relationship>` — the *contains* and *depends-on* edges. The list is not a sorted set:
  `ModelOrdering` puts it in canonical order and removes exact duplicates (see *ModelOrdering Design*).
- `ExtractedLicenses`: `SortedDictionary<string, ExtractedLicense>` — the licenses that are not on the SPDX License
  List, by `LicenseRef-` identifier, and the texts of listed licenses (three shapes, see *ExtractedLicense* below), in
  ordinal order.
- `UnmappedCounts`: `SortedDictionary<string, int>` — the number of occurrences of source data that the model cannot
  represent, by category name (for example `services` or `hash algorithms`), in ordinal order. It is the counting side
  of the extension bag [D21]: the readers count unmapped data, and a save in the other family reports each non-empty
  category.
- `UnrestoredCategories`: `SortedSet<string>` — the categories of `UnmappedCounts` whose data no extension bag keeps;
  a save in the source family reports only these.
- `Extensions`: `ExtensionBag?` — the document-level data of the loaded source that the model has no field for, or
  null.
- `LoadDigest`: `string?` — the revision digest of the model when it was loaded, or null for a generated model. A
  loaded model is modified when its current digest differs [D21].
- `Subject` (derived): `Component?` — the component named by the first described key, or null when there is no
  described key or the first one names a file or nothing.

**ExtensionBag** (the data of one loaded element that the model has no field for):

- `Family`: `FormatFamily` — the format family of the source; a writer of another family ignores the bag.
- `Members`: `SortedDictionary<string, string>` — the members by name in ordinal order; each value is compact JSON
  text of the source format (a member that is only partly unmapped holds the array of the unmapped items).
- `IsEmpty`, `Set(name, json)` and `Clone()` — whether the bag holds no member, setting a member, and a deep copy.

A bag is held by the document (`SbomModel.Extensions`), a `Component`, a `FileEntry` and an `ExtractedLicense`
(`Extensions`, null when there is nothing to keep), so removing the element drops the bag with it. Only the Formats
subsystem interprets the JSON text.

**Component**:

- `Key`: `string` — the element key, unique across components and files [D27]. Generated keys are the canonical purl
  (with the NuGet id in lowercase) or `component:{name}@{version}` without a purl; loaded keys are the source
  `bom-ref` or SPDXID verbatim [D21].
- `Kind`: `ComponentKind` — default `Library`. The 15 values are the union of the CycloneDX 1.6 component types and
  the SPDX 2.3 package purposes: `Application`, `Library`, `Framework`, `Container`, `OperatingSystem`, `Device`,
  `DeviceDriver`, `Firmware`, `Platform`, `MachineLearningModel`, `Data`, `CryptographicAsset`, `Archive`, `File` and
  `Other`.
- `Group`, `Version`: `string?` — the group (namespace) and the version, or null.
- `Name`: `string` — the component name; never empty in a canonical model.
- `Supplier`: `Party?` — the supplier, or null for NOASSERTION [D11].
- `Manufacturer`: `Party?` — the BSI component creator, or null when unknown [D22].
- `Originators`: `List<Party>` — the originators (authors); the first is the primary one.
- `Purl`, `Cpe`: `string?` — the package URL and the CPE name, or null.
- `Hashes`: `ContentHashes` — the content hashes; for NuGet packages the SHA-512 of the package file.
- `Distribution`: `DistributionRef?` — the deployable form (BSI), or null when unknown [D22].
- `SourceRepository`, `Homepage`: `string?` — the source repository and home page addresses, kept as written (not
  parsed as URIs), or null.
- `Description`, `Copyright`: `string?` — free text, or null.
- `NoticeText`: `string?` — the text of the component's NOTICE file, or null [D25].
- `FileName`: `string?` — the file name of the deployable form (BSI `bsi:component:filename`, SPDX
  `packageFileName`), or null.
- `Classification`: `BsiClass` — the BSI classification (read-only reference).
- `DeclaredLicense`, `ConcludedLicense`: `LicenseValue` — the declared (original) and concluded (distribution)
  licenses; default NOASSERTION (see *LicenseExpression Design*).
- `ConcludedProvenance`: `LicenseProvenance?` (`Decoration`, `UrlTable`, `FirstParty`, `DeclaredCopy`, `Source`) —
  the basis of the concluded license, or null when no conclusion was made [D23].
- `DependencyCompleteness`, `ContentCompleteness`: `Completeness` (`Unknown`, `Complete`, `Incomplete`) — whether the
  direct *depends-on* set and the *contains* set are complete; default `Unknown` [D20]. A complete set with no members
  (known-empty) is distinct from an unknown set.
- `Properties`: `SortedDictionary<string, string>` — additional properties (`sbommark:*` and properties read through
  from a source), by name in ordinal order. The properties `sbommark:waiver:*` record the conformance waivers of the
  component (see *WaiverProperties* below); they are ordinary properties, so the canonical ordering, the revision digest
  and the CycloneDX writer and reader carry them without special code.
- `Carried`: `CarriedCompleteness?` — internal and transient (decisions D63 and D67): the completeness statements that
  an embedded SBOM made about this component, which was its root, with the identities that the root listed, or the
  statements that the build makes about a bundled first-party project (`FromBuild`, with `CountsFiles` so that the
  listed contents include files); recorded by the merge or by `DependencyGraphStage.RecordBuiltStatements` and decided
  and cleared by `EmbeddedSbomMerger.ApplyCarried` on the final graph, so that it is null in every model that a writer
  sees.

**FileEntry**:

- `Key`: `string` — the element key, unique across components and files.
- `Path`: `string` — the package-relative path with `/` separators and no leading `./` [D12].
- `Hashes`: `ContentHashes` — the content hashes (generated files: SHA-1, SHA-256 and SHA-512).
- `Kinds`: `SortedSet<FileKind>` (`Binary`, `Source`, `Text`, `Archive`, `Documentation`, `Image`, `Application`,
  `Other`) — the SPDX 2.3 file types that payload files of .NET artifacts use.
- `Classification`: `BsiClass` — the BSI classification.
- `ConcludedLicense`: `LicenseValue` — default NOASSERTION.
- `Copyright`: `string?` — the copyright text, or null.

The version, supplier and manufacturer of a file are those of its container and are resolved by the writers [D22].

**Relationship** (immutable record): `From` (`string`), `Kind` (`RelationshipKind`: `Contains`, `DependsOn`,
`DerivedFrom`), `Scope` (`DependencyScope?`: `Runtime`, `Development`, `Build`; null for *contains*, for *derived-from*
and for *depends-on* of unknown scope) [D6], `To` (`string`), `Comment` (`string?`) and `SourceType` (`string?`, the
SPDX relationship type of a loaded
relationship when it differs from the type that the SPDX writer derives from the kind and scope, for example
`BUILD_DEPENDENCY_OF`; a same-family save writes it again [D21]). Records compare by value, so two identical edges are
equal. *Derived-from* states that the source was adapted or compiled from the target, which ships as its origin
(decision D60); like *depends-on* it never touches a file.

**Party**: `Kind` (`PartyKind`: `Organization`, `Person`; default `Organization`), `Name` (`string`; never empty in a
canonical model), `Email` and `Url` (`string?`; BSI TR-03183-2 needs one of them for the SBOM creator and the component
creator) and `Source` (`ValueSource`: `Declared`, `Inferred`, `Decorated`, `Caller`, `EmbeddedSbom`; default `Declared`)
[D11, D63].

**CreationInfo**: `Organizations` and `Persons` (`List<Party>`; the first organization is the BSI SBOM creator),
`Tools` (`List<ToolInfo>`), `Lifecycle` (`LifecyclePhase?`), `Context` (`string?`, the CISA generation context) and
`Comment` (`string?`). The `LifecyclePhase` values are the CycloneDX 1.6 lifecycle phases: `Design`, `PreBuild`,
`Build`, `PostBuild`, `Operations`, `Discovery` and `Decommission`.

**ToolInfo**: `Name` (`string`), `Version` and `Vendor` (`string?`).

**BsiClass**: `Executable`, `Archive` and `Structured` (`bool?`; null when unknown) [D22].

**DistributionRef**: `Url` (`string?`; null when it cannot be derived) and `Hashes` (`ContentHashes`).

**ExtractedLicense**: `Id` (`string`), `Name` (`string?`), `Text` (`string?`; null when the source did not provide it)
and `SeeAlso` (`List<string>`). An entry of `SbomModel.ExtractedLicenses` has one of three shapes:

- a `LicenseRef-` id that a license expression names: a license that is not on the SPDX License List;
- a text entry, `LicenseRef-sbommark-text-{identifier}-{12 hex}`: the license text that a component has of its own for
  a listed SPDX license (the text of `license-text-file`, decision D84). The component names it in the property
  `sbommark:licenseText`; the identifier is parsed out of the id and is not stored;
- an entry whose key is a listed SPDX identifier (`MIT`): the text for a whole identifier that SbomMark 0.4.0 wrote to
  SPDX and a reader keeps. It does not say which component it belongs to, so no component is given it.

**FormatId** (immutable record): `Family` (`FormatFamily`: `CycloneDx`, `Spdx`) and `Version` (`string`, the version
text that the document declares without the family prefix, for example `1.5` or `2.2`).

**SourceIdentity**: `SerialNumber` (`string?`) and `CycloneDxVersion` (`int?`) for a CycloneDX source, and
`SpdxNamespace` (`string?`) for an SPDX source; the fields of the other family stay null.

**Invariants** checked by `Validate`:

- No key names both a component and a file [D27].
- Every described key resolves to a component or a file.
- Both endpoints of every relationship resolve.
- A *depends-on* relationship touches no file, and a *contains* relationship does not start at a file.
- A concluded license is an expression only when `ConcludedProvenance` is set [D23].

The setters do not enforce the invariants, because a model is mutable while it is built. Trimming and the
empty-to-null rule are applied by `ModelOrdering`.

#### Key Methods

**Subject**: Derived property that returns the subject of the document.

- *Parameters*: None.
- *Returns*: `Component?` — the component named by `DescribedKeys[0]`, or null.
- *Preconditions*: None.
- *Postconditions*: The model is unchanged.

**CountUnmapped**: Adds occurrences of unmapped source data to a category of `UnmappedCounts`.

- *Parameters*: `string category` — the category name; `int count` — the number of occurrences, default 1.
- *Returns*: `void`.
- *Preconditions*: `category` is not null.
- *Postconditions*: When `count` is greater than zero, the category holds its previous total plus `count` (a new
  category starts at `count`); a count of zero or less changes nothing, so no empty category is ever recorded.

**ContainsElement**: Checks whether a key names a component or a file.

- *Parameters*: `string key` — the key to look up.
- *Returns*: `bool` — true when `Components` or `Files` holds the key.
- *Preconditions*: `key` is not null.
- *Postconditions*: The model is unchanged.

**LicenseTextEntryId** and **TryGetListedTextId** (static): name the entry of a license text and read the identifier
back (decision D84). `LicenseTextEntryId(listedId, text)` returns
`LicenseRef-sbommark-text-{listedId}-{first 12 hex digits of the SHA-256 of the UTF-8 text}`
(`ContentHashes.TextDigest`, the function that names the license files of packages), so equal texts of one identifier
always have one name. The helper itself validates the identifier, so no caller has to: it must be exactly one
identifier of the SPDX License List (the license expression parser decides), and its canonical spelling is used in
the id (`mit` gives `MIT`). It throws `ArgumentException` for an unknown identifier that only fits the character set,
a `LicenseRef-`, an or-later form (`MIT+`), an expression and an empty text. `TryGetListedTextId(entryId, out
listedId)` is true only for that form: the prefix, a single listed identifier in its canonical spelling, a hyphen and
12 lowercase hex digits; the bare form of 0.4.0 (`LicenseRef-sbommark-text-MIT`) and every other id give false.

**SetLicenseText**, **GetLicenseText**, **GetLicenseTextEntryId**, **DropStaleLicenseText** and
**ReleaseLicenseText**: the text of a component (decision D84).

- *Parameters*: `Component component`; `string listedId` and `string text` for `SetLicenseText` and for
  `GetLicenseText` the identifier.
- *Returns*: `SetLicenseText`, `DropStaleLicenseText` and `ReleaseLicenseText` return nothing; `GetLicenseText` returns
  the text or null; `GetLicenseTextEntryId` returns the id of the entry that holds the text of the component or null.
- *Preconditions*: the identifier of `SetLicenseText` is a listed identifier (`LicenseTextEntryId`; an
  `ArgumentException` is thrown before anything is stored).
- *Postconditions*: `SetLicenseText` creates the entry when the model has none for this identifier and text and shares
  it when it has, sets the property `sbommark:licenseText` of the component to the entry id, and removes the entry
  that the component had before when no other component names it. `GetLicenseText` returns the text of the entry that
  the component names only when all of these hold: the entry is of the same identifier; the hash in its id is the
  hash of its text (a foreign entry of the same shape stays foreign); and the declared or the concluded license of the
  component is exactly that single listed identifier, so an override that replaced the license ends the text even
  though the property still names it, and a compound expression carries none. It never returns a text of the old
  shape, so a text belongs to the component that names it and to no other component with the identifier. Every output
  asks `GetLicenseText` or `GetLicenseTextEntryId`, so the outputs agree. `DropStaleLicenseText` removes the property
  of a component whose text no longer applies, and its entry unless another component names it. `ReleaseLicenseText`
  removes the entry that a replaced component named unless another component of the model still names it.

**Validate**: Checks the invariants listed under *Data Model*.

- *Parameters*: None.
- *Returns*: `IReadOnlyList<string>` — one message per violation; empty when the model is valid.
- *Preconditions*: None.
- *Postconditions*: The model is unchanged (no side effects).

The method first reports every key that names both a component and a file, then every described key that does not
resolve, then one message per faulty relationship (an unresolved endpoint, else a *depends-on* edge that touches a
file, else a *contains* edge that starts at a file), and finally every component with a concluded license expression
and no provenance. The readers enforce the invariants while they build a model and the writers rely on a valid model,
so `Validate` is the check for callers that build models directly.

**WaiverProperties** (internal static, stateless, thread-safe; decision D82): the codec of a conformance waiver as
component properties. It lives in the model layer so that decoration, conformance and the formats share one
definition. `WaiverRecord` is the internal record of `Rule`, `Reason`, `ReviewedBy` (or null) and `Until` (a
`DateOnly`, or null).

- *Property names*: for a rule code `SBMnnnn`, the reason is `sbommark:waiver:SBMnnnn` (required), the reviewer
  `sbommark:waiver:SBMnnnn:reviewed-by` and the expiry `sbommark:waiver:SBMnnnn:until` (`yyyy-MM-dd`), the last two
  only when stated. `IsWaiverProperty` tells whether a name starts with `sbommark:waiver:`.
- **OneLine**: puts a text on one line: every run of white space, line break and control character becomes one space,
  and the text is trimmed; the result is empty when nothing is left. A waiver value goes into line-based places (the
  SPDX annotation comment, the console summary, a Markdown cell), so it must not start a line of its own. The license
  conclusion reason uses the same algorithm (`GenerationProperties.NormalizeLicenseReason` calls it).
- **TryParseDate** and **FormatDate**: the strict `yyyy-MM-dd` form; `TryParseDate` accepts real calendar dates only.
  **IsRuleCode**: `SBM` and exactly four digits; the code is not checked against the catalog.
- **Read**: the waivers that a component records, ordered by rule code. These are *recorded* waivers: the statement of
  whoever produced the SBOM, which `WaiverEngine.Recorded` lists for display and the rule engine never evaluates
  (decision D82). The reading is tolerant: a reason that is blank, a rule that is not a rule code, or an `until` that
  cannot be parsed (the whole waiver is then invalid) is not a waiver and is left out, so an SBOM edited by hand cannot
  fail a check.
- **Write**: records a `WaiverRecord` on a component, replacing the waiver of the same rule, and removes the reviewer
  and expiry properties that the record does not have.

`PackageUrl.FindByPurl` and `PackageUrl.AmbiguousReference` (the *PackageUrl Design* unit) resolve a `purl:` reference
of a decoration or a waiver by its full package URL, and `PackageUrl.SameIdentity(left, right)` compares two purl texts
by identity, ignoring the qualifiers and the subpath, for the reference that leaves them out.

#### Error Handling

The unit reports invariant violations as messages from `Validate` instead of throwing, so the caller decides how to
handle them. `CountUnmapped` ignores counts of zero or less. The members throw no exceptions of their own; a null key
passed to the sorted dictionaries gives the `ArgumentNullException` of the .NET collections, which propagates to the
caller.

#### Dependencies

- **ContentHashes** — the type of `Component.Hashes`, `FileEntry.Hashes` and `DistributionRef.Hashes`, and the short
  digest that names a license text (`TextDigest`).
- **LicenseExpression** — `LicenseValue` is the type of the license fields, and `TryGetListedTextId` checks that the
  identifier of a text entry is a single listed identifier.
- **.NET BCL** — `List<T>`, `SortedDictionary<TKey, TValue>`, `SortedSet<T>` and `StringComparer.Ordinal`.

The unit references no third-party library.

#### Callers

- **Formats** — `CycloneDxReader` and `SpdxReader` build models and call `CountUnmapped`; `CycloneDxWriter` and
  `SpdxWriter` write them; `FormatText.ReportUnmapped` reports `UnmappedCounts` on save (see *Formats Design*);
  `WaiverAnnotations` reads and writes `WaiverProperties` names for the SPDX annotations.
- **Conformance** — `WaiverEngine` reads and writes the waivers through `WaiverProperties`: it records the waivers that
  a generation applies and lists the recorded ones; `RuleEngine` evaluates only the waivers that its caller supplies and
  reads no record.
- **Decoration** — `DecorationFileReader` normalizes and parses the values of a waiver with `WaiverProperties`.
- **Api** — `SbomDocument` wraps a model and `ComponentInfo` reads its components (see *Api Design*).
- **ModelOrdering** — canonicalizes the model in place.
- **SbomIdentity** — reads the subject, the artifact type, the identity options and the source identity.
