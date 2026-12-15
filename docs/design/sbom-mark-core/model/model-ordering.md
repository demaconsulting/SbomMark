### ModelOrdering

![Model Structure](ModelView.svg)

#### Purpose

`ModelOrdering` puts a model into canonical form: trimmed values, unique NuGet components, canonical purls and a
canonical order. Byte-identical output on every operating system needs an order that depends neither on the input
order nor on the machine culture, so every comparison is ordinal. The canonicalization runs before identity derivation
and writing, and it is idempotent: running it twice changes nothing.

The unit is a static class in `ModelOrdering.cs`. It is stateless and thread-safe; it mutates only the model passed in.

#### Data Model

**RelationshipComparer**: `IComparer<Relationship>` — the canonical order of relationships: `From` (ordinal), then
`Kind` (declaration order: `Contains`, `DependsOn`, `DerivedFrom`), then `Scope` (null first, then `Runtime`,
`Development`, `Build`), then `To` (ordinal), then `Comment` (ordinal, null first), then `SourceType` (ordinal, null
first). The source type is part of the record's identity, so it must be part of the order; otherwise relationships that
differ only in it would keep the order of the input.

The unit has no other state. The canonical order of the other collections comes from the model types themselves:

- components and files are held by key in ordinal sorted dictionaries;
- hashes enumerate in the `HashAlgorithmId` order (see *ContentHashes Design*);
- properties and extracted licenses are held by name in ordinal sorted dictionaries.

#### Key Methods

**Canonicalize**: Canonicalizes a model in place.

- *Parameters*: `SbomModel model` — the model to canonicalize.
- *Returns*: `void`.
- *Preconditions*: `model` is not null.
- *Postconditions*: The model is in canonical form; a second call changes nothing.

The steps are:

1. **Document values**: the document name, the creation context and the creation comment are cleaned (see `Clean`).
   The organizations and the persons are cleaned and parties without a name are removed. The first organization is
   the SBOM creator (the CycloneDX metadata manufacturer and BSI SBOM creator, see *SbomModel Design*), a designation
   rather than an order, so it stays first and only the other organizations are ordered by name, then email; the
   persons are all ordered by name, then email. The tools are trimmed, tools without a name are removed, and the rest
   are ordered by name, then version.
2. **Component values**: the name is trimmed; the group, version, CPE, source repository, home page, description,
   copyright, notice text, file name and distribution URL are cleaned; the supplier and the manufacturer are cleaned
   and become null when they have no name; originators without a name are removed while the order of the others is
   kept (the first is the primary one); properties with a blank value are removed. A purl is cleaned and, when it
   parses, replaced by its canonical form (see *PackageUrl Design*); a purl that does not parse is kept as written by
   its source [D27].
3. **File values**: the copyright is cleaned.
4. **Deduplication**: NuGet case variants are merged (see `Deduplicate`).
5. **Relationships**: exact duplicates (same edge, comment and source type) are removed, and the rest are ordered with
   `RelationshipComparer`.
6. **Described keys**: repeated keys are removed and the first occurrence keeps its place, so the subject stays first.

All comparisons use `StringComparer.Ordinal` or `string.CompareOrdinal`, and the only case conversions are the
invariant-culture conversions of `PackageUrl`, so the result is the same under every machine culture.

**Deduplicate** (internal): Merges components whose NuGet purls differ only in letter case [D27].

- *Parameters*: `SbomModel model`.
- *Returns*: `void`.
- *Preconditions*: The purls are canonical (called from `Canonicalize` after step 2).
- *Postconditions*: No two components have NuGet purls with the same `PackageUrl.Key`.

The components with a parsable `nuget` purl are grouped by `PackageUrl.Key`. In each group with more than one member
the component with the ordinal-smallest key survives and the others are removed. Every relationship endpoint and
described key that names a removed component is redirected to the survivor, and edges that become self-references are
dropped.

**Clean** (internal): Trims a value and turns a blank value into null.

- *Parameters*: `string? value`.
- *Returns*: `string?` — the trimmed value, or null when it is null, empty or whitespace only.
- *Preconditions*: None.
- *Postconditions*: None (pure function).

#### Error Handling

`Canonicalize` throws `ArgumentNullException` for a null model. Invalid data is not an error here: an invalid purl is
kept as written, and blank values and unnamed parties are removed silently. Invariant violations are reported by
`SbomModel.Validate`, not by this unit (see *SbomModel Design*).

#### Dependencies

- **SbomModel** — the model types that are canonicalized.
- **PackageUrl** — parses, canonicalizes and keys the purls.
- **.NET BCL** — LINQ, `Comparer<T>` and `StringComparer.Ordinal`.

#### Callers

- **Api** — `SbomDocument` canonicalizes a loaded model when it wraps it and canonicalizes again before each save
  (see *Api Design*).
- **Formats** — `SpdxReader` uses `Clean` for the creation comment, creator emails and relationship comments (see
  *Formats Design*).
