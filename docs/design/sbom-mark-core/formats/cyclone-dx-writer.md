### CycloneDxWriter

![Formats Structure](FormatsView.svg)

#### Purpose

`CycloneDxWriter` writes the neutral model as a CycloneDX 1.6 JSON document. It builds SbomMark's own CycloneDX
JSON types (`CdxBom`, see *CycloneDxJsonModel Design*) [D29] from the neutral model and serializes them with
`CycloneDxJsonContext`; it never converts from SPDX and always writes 1.6 [D24]. Files are nested under their
container and bundled components stay at top level [D14], the BSI attributes are written as fields and taxonomy
properties [D22], completeness becomes compositions [D20], and every piece of data that CycloneDX 1.6 cannot carry is
reported as one coded warning with a count.

The unit is in `CycloneDxWriter.cs`. It holds the private nested class `Graph`, an index of the model relationships
built once per write. The unit also uses the shared helpers of the FormatShared unit (see *FormatShared Design*).

#### Data Model

The writer is a stateless static class; it only reads the model and is thread-safe. Its constant and its per-write
index are:

**PlainText**: `const string` — `text/plain`, the content type of embedded license texts.

**Graph** (private, one instance per write):

- `FileParent`: `Dictionary<string, string>` — the container of each contained file: the source of the first
  *contains* relationship to the file in canonical order.
- `ComponentParents`: `Dictionary<string, SortedSet<string>>` — the containers of each contained component, in
  ordinal order.
- `Ancestors`: `Dictionary<string, SortedSet<string>>` — the origins of each derived component (the targets of its
  *derived-from* edges), in ordinal order (decision D60).
- `IncomingScopes`: `Dictionary<string, SortedSet<DependencyScope>>` — the scopes of the edges that reach each
  component; a *contains* edge and a *derived-from* edge count as `Runtime`, a *depends-on* edge without a scope counts
  as `Runtime`.
- `Diagnostics`: `DiagnosticList` — the list that receives the findings of the write.

The property literals come from the shared `PropertyNames` class (see *Formats Design*).

#### Key Methods

**Write**: Writes a model as CycloneDX 1.6 JSON text.

- *Parameters*: `SbomModel model` — the canonical model; `SbomIdentity identity` — the serial number and version to
  write; `DiagnosticList diagnostics` — the list that receives one warning per kind of dropped data.
- *Returns*: `string` — the JSON text as the serializer writes it; the caller normalizes it with `JsonOutput`.
- *Preconditions*: All arguments are not null; the model is canonical (see *ModelOrdering Design*), so the output
  follows model order and identical models give identical text.
- *Postconditions*: The model is unchanged; the diagnostics hold the drop warnings of this write.

The steps are: build the `Graph` (reporting SBM2007), write the metadata, write the top-level components (every
component except the subject, then the files without a container), write one dependency entry per component, write the
compositions, restore the extension bags (for a loaded CycloneDX document), report the unmapped source data with
`FormatText.ReportUnmapped`, and serialize. Each component also gets its `sbommark:derivedFrom` properties (one per
origin, decision D60) and its `sbommark:relationshipComments` property (the comments of the relationships that start at
it as a JSON array of `kind`, `to` and `comment` objects, decision D59); a CycloneDX dependency has no comment field, so
nothing is dropped and SBM2002 is not raised.

For a loaded CycloneDX document the writer restores the bags into the written objects (decision D21): a component or
file gets its bag members as extension data (and the unmapped properties and external references join the written
ones), the metadata gets the `metadata/` members, the tools that remain get their source component back, the document
gets its members, the residual compositions are appended and the residual dependency entries are merged into the
entry of the same reference (SBM2016 when the component is gone). A `$schema` member names the 1.6 schema. A
`signature` of the document, a component or a file is written only when the save is no revision (`SbomIdentity.
IsRevision` is false); otherwise it is removed and SBM2017 counts the signatures.

##### Document mapping

Each item names the model data and the CycloneDX 1.6 field that receives it:

- Always: `bomFormat: CycloneDX`, `specVersion: 1.6`.
- `identity.SerialNumber`, `identity.CycloneDxVersion`: `serialNumber` (omitted when null), `version`.
- `Timestamp`: `metadata.timestamp` in UTC whole seconds (`yyyy-MM-ddTHH:mm:ssZ`).
- `Creation.Lifecycle`: `metadata.lifecycles[{phase}]` (`pre-build`, `build`, `post-build` and the other phases).
- `Creation.Tools`: `metadata.tools.components[]` with `type: application`, name, version and `manufacturer.name` =
  vendor.
- `Creation.Organizations[0]`: `metadata.manufacturer {name, url[], contact[{email}]}` (the BSI SBOM creator).
- `Creation.Persons`: `metadata.authors[{name, email}]`.
- `Creation.Context`: `metadata.properties[{sbommark:generationContext}]`.
- `Subject`: `metadata.component` (with its nested files) and `metadata.supplier` = the subject's supplier.

The legacy `metadata.tools` array is never written.

##### Component mapping

Each item names the model data and the CycloneDX 1.6 field that receives it:

- `Key`: `bom-ref` (unique by the model invariant [D27]).
- `Kind`: `type`; `Archive` and `Other` become `library` plus `sbommark:kind=archive` or `sbommark:kind=other`.
- `Group`, `Name`, `Version`, `Description`, `Copyright`, `Purl`, `Cpe`: the same-named fields.
- `Supplier`: `supplier {name, url[], contact[{email}]}`; `sbommark:supplierSource=inferred` when the source is
  `Inferred` [D11], `sbommark:supplierSource=embedded-sbom` when it is `EmbeddedSbom` [D63] and
  `sbommark:supplierSource=decoration` when it is `Decorated` [D65];
  `sbommark:supplierKind=person` for a person.
- `Manufacturer`: `manufacturer {name, url[], contact[{email}]}`.
- `Originators`: `authors[{name, email}]`.
- `Hashes`: `hashes[]` in the canonical algorithm order.
- `Distribution` with a URL: `externalReferences[{type: distribution, url, hashes}]`.
- `Distribution` without a URL: its hashes are added to `hashes` (values already present are kept).
- `SourceRepository`, `Homepage`: `externalReferences[{type: vcs}]` and
  `externalReferences[{type: source-distribution}]` for the repository (BSI maps the source code URI to the latter), and
  `externalReferences[{type: website}]`. A restored reference that repeats the written `source-distribution` reference
  is not written twice.
- `FileName`: `bsi:component:filename`.
- `Classification`: `bsi:component:executable` (`executable` or `non-executable`), `bsi:component:archive` (`archive` or
  `no archive`), `bsi:component:structured` (`structured` or `unstructured`); only the known values are written.
- `ConcludedLicense` (an expression): `bsi:component:effectiveLicense` = the concluded expression text [D23].
- `NoticeText`: `sbommark:noticeText` [D25].
- The containers of the component: one `sbommark:containedBy={container key}` per container [D14].
- `Properties`: `properties[{name, value}]`. The `sbommark:waiver:*` properties (the conformance waivers of the
  component, decision D82) are written like every other property, the subject's included, so the writer has no code of
  its own for them.

All properties of a component are sorted by name, then value (ordinal). The BSI names and values are the literals of
the BSI CycloneDX property taxonomy [D22].

##### File mapping

A `FileEntry` becomes a component with `type: file` [D14, D22]:

- `Key`, `Path`: `bom-ref`, `name`.
- The container: `version`, `supplier` and `manufacturer` of the container; `sbommark:versionSource=container` when the
  container has a version.
- `Hashes`, `Copyright`: `hashes[]`, `copyright`.
- `ConcludedLicense`: one `licenses` entry with `acknowledgement: concluded` (no provenance).
- The leaf of `Path`, `Classification`: `bsi:component:filename` and the BSI classification properties.
- `Kinds`: not written; SBM2015.

A contained file is nested in the `components` of its container (the subject's files in `metadata.component`); a file
without a container is written at top level.

##### Licenses

The declared and concluded licenses are written to the one `licenses` array, each entry with its `acknowledgement`
(`declared` or `concluded`):

- NOASSERTION: no entry.
- NONE: `license {name: "NONE"}`, because CycloneDX has no NONE keyword.
- A single listed id: `license {id}`; when the component has a text for the identifier [D77, D84], the first license
  object of the component that names it (the declared one, else the concluded one) also has `text {content,
  contentType: text/plain}`, so a text is written once per component, never on a file's license, and never on another
  component with the same identifier, and only while the text applies to the current license of the component
  (`SbomModel.GetLicenseText`: a replaced license or a hash that is not the hash of the text gives none). The property
  `sbommark:licenseText` that links the text is not written.
- A single `LicenseRef-`: `license {name: "LicenseRef-...", text {content, contentType: text/plain}}` with the text of
  the extracted license, when known.
- A compound expression: `expression`.
- A conjunction of single identifiers and local `LicenseRef-` values (`AND` only) on both sides, at least one side with
  an `AND`: one license object per identifier, the declared ones first, as described below [D56].

The concluded provenance [D23] is written as `license.properties[{sbommark:licenseProvenance}]` on a concluded license
object (a listed id or a `LicenseRef-`). A concluded compound expression cannot carry it, because CycloneDX 1.6
expression entries have no properties, so the provenance is written as a component property
`sbommark:licenseProvenance` instead. The provenance values are `decoration`, `url-table`, `first-party`,
`declared-copy`, `review` and `source`. The reason of a reviewed conclusion [D54] is the ordinary component property
`sbommark:licenseReason`, which is written with the other properties and read back through them.

A CycloneDX 1.6 `licenses` array holds either license objects or exactly one expression. When the declared and the
concluded licenses both produce an entry and either of them is an expression, the writer first tries the object form
[D56]: if both licenses are a single listed identifier, a single local `LicenseRef-` or an `AND` of such (nested
conjunctions flattened in order, no `OR`, `WITH`, `+` or `DocumentRef-`) and at least one is an `AND`, `licenses`
is one `license` object per declared identifier (`acknowledgement: declared`) followed by one per concluded identifier
(`acknowledgement: concluded`, each with the provenance property). An identifier that is both declared and concluded
is written twice, once per acknowledgement. The reader joins the objects of each acknowledgement with `AND`, so the
round trip returns the same declared and concluded expressions, and the BSI rule SBM7214 sees the declared license. Any
other combination keeps the single-expression rule: only the concluded entry is written and the declared license is
reported as SBM2003. A compound expression loses the texts of the `LicenseRef-` identifiers it contains; each known
text lost is counted in SBM2004 (the object form keeps them).

##### Relationships, scopes and completeness

- **Contains a file**: the file is nested in its container. A file with more than one container is nested under the
  first one, and SBM2007 is reported [D14].
- **Contains a component**: the component stays at top level, appears in the container's `dependsOn`, and carries
  `sbommark:containedBy={container}`. The container appears in an `assemblies` composition through its content
  completeness [D14].
- **Depends-on**: `dependencies[{ref, dependsOn}]` has one entry per component, including the subject and components
  without dependencies; `dependsOn` lists the targets of every relationship from the component to a component, in
  ordinal order. Files never appear in `dependencies`.
- **Scope**: a component reached by any runtime edge (or a *contains* edge) gets `scope: required`. Otherwise it gets
  `scope: excluded` plus `sbommark:dependencyScope=build` when a build edge reaches it, else
  `sbommark:dependencyScope=development`. The precedence is therefore runtime over build over development. CycloneDX
  has one scope per component, so a component reached with more than one scope is reported as SBM2008. A component
  that no edge reaches has no scope.
- **Completeness** [D20]: `compositions` holds one entry per (aggregate, kind) group, in the order `complete`,
  `incomplete`, `unknown`, and within each aggregate the `assemblies` entry before the `dependencies` entry. The
  `dependencies` entries list every component by its dependency completeness. The `assemblies` entries list the
  components by their content completeness; a component with unknown content is listed only when it contains
  something. Empty groups are not written. A known-empty dependency set is a component in a `complete` dependencies
  composition whose `dependencies` entry has no `dependsOn`.

##### Drop diagnostics

- **SBM2001**: relationship types of the source that the model cannot represent; the `relationship types` count of
  `UnmappedCounts`.
- **SBM2002**: no longer raised. A relationship comment is written as the `sbommark:relationshipComments` property of
  its source component and read back (decision D59); the code is reserved.
- **SBM2003**: declared licenses under the one-expression rule (an `OR`, a `WITH` or another combination that license
  objects cannot carry [D56]); one per component, naming its key.
- **SBM2004**: `LicenseRef-` texts inside compound expressions; the number of known texts, naming the expression.
- **SBM2005**: described elements other than the subject; the number of extra described keys, naming the first.
- **SBM2006**: other source data that the model does not carry; one per `UnmappedCounts` category, with its count (for
  a save in the source family only the `UnrestoredCategories`).
- **SBM2016**: restored dependency entries whose component is gone; one per entry.
- **SBM2017**: signatures removed by a revision; the number of signatures.
- **SBM2007**: further containers of a file; one per file, naming its key.
- **SBM2008**: mixed dependency scopes; one per component, naming its key.
- **SBM2009**: source hash algorithms outside the neutral set; the `hash algorithms` count of `UnmappedCounts`.
- **SBM2013**: creating organizations after the first; the number of extra organizations, naming the last.
- **SBM2014**: the creation comment; one occurrence.
- **SBM2015**: file kinds; one per file with kinds, naming its path.

The `DiagnosticList` aggregates the findings into one warning per code (and per category for SBM2006), with the count
and up to five examples. SBM2001, SBM2006 and SBM2009 come from `FormatText.ReportUnmapped`, which reports the counts
that the readers collected: all of them for a save in the other family, the unrestored categories for a save in the
source family (see *Formats Design*).

**WholeSecondsUtc** (internal): Converts a `DateTimeOffset` to a UTC `DateTime` truncated to whole seconds; also used
by `SpdxWriter`.

**LeafName** (internal): Returns the last segment of a package-relative path (after the last `/`); also used by
`SpdxWriter` for file SPDXIDs.

#### Error Handling

- `Write` throws `ArgumentNullException` when an argument is null.
- Data that CycloneDX 1.6 cannot carry never fails the write; it is reported through the drop diagnostics above.
- Exceptions of the serializer propagate; `SbomDocument.Save` wraps any exception that is not an `SbomException` in
  SBM9001 (see *Api Design*). `DiagnosticList.Add` throws `ArgumentException` for a code that is not in the catalog,
  which would be a programming error.

#### Dependencies

- **Model** — `SbomModel`, `Component`, `FileEntry`, `Party`, `LicenseValue`, `ContentHashes` and `SbomIdentity` (see
  *Model Design*).
- **Formats** — the shared helpers `PropertyNames` and `FormatText` (see *Formats Design*).
- **Api** — `DiagnosticList` for the drop warnings (see *Api Design*).
- **CycloneDxJsonModel** — the CycloneDX JSON types and `CycloneDxJsonContext` (see *CycloneDxJsonModel Design*).

#### Callers

- **FormatRegistry** — the `CycloneDxJsonFormat` adapter calls `Write` for the CycloneDX format, on behalf
  of `SbomDocument.Save`, which canonicalizes the model and derives the identity first and normalizes the text with
  `JsonOutput` afterwards (see *FormatRegistry Design* and *Api Design*).
- **Formats** — `SpdxWriter` uses `WholeSecondsUtc` and `LeafName`.
