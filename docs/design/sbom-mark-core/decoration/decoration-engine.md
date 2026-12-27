### DecorationEngine

![Decoration Structure](DecorationView.svg)

#### Purpose

`DecorationEngine` applies a validated decoration to the neutral model: it adds the bundled third-party components,
moves their files, sets suppliers, manufacturers, licenses and completeness, reclassifies dependencies, and adds
relationships. It works on a generated model and on a loaded foreign model alike. Its single responsibility is to make
the same change to a model every time: the operation is idempotent, and a decoration that cannot be applied changes
nothing.

The unit is the static class `DecorationEngine`, with the glob matcher `DecorationGlob` in the same folder. Both are
stateless and thread-safe; the model passed in is mutated. `SbomDocument.Apply` calls the engine, canonicalizes the
model and rebuilds the read-only view.

#### Data Model

The engine holds no state. The property `sbommark:decorationId` (a component property) records the local id of the
decoration component that added a component; it makes a second application replace the component in place instead of
colliding with it.

**Keys**: a decoration component gets the identity key of its purl (decision D27), or `component:{name}@{version}`
(`component:{name}` without a version) when it has no purl.

#### Key Methods

**Apply**: Applies a decoration to a model.

- *Parameters*: `SbomModel model`, `DecorationData data`, `string sourceName`.
- *Returns*: `IReadOnlyList<SbomDiagnostic>` — the information SBM4007 and the warning SBM4008.
- *Preconditions*: `model` and `data` are not null.
- *Postconditions*: On return the model holds the decoration. On an `SbomException` it is unchanged.

**ApplyAll**: Applies several decorations in order (decision D43): a local component id that two decorations declare is
SBM4006 (naming both sources, also for a file that is named twice) and nothing is applied; otherwise each decoration is
applied with `Apply`, so a later one sees what an earlier one added, and the warnings are the union.

Phase 1 of `Apply` plans and checks without touching the model:

- SBM4006 for a component whose key or purl is that of an existing component or file (unless the existing component
  carries the marker of the same local id), and for two components of the file with the same identity.
- SBM4005 for a relationship end that matches nothing: `subject` in a document without a subject, or a `purl:`
  reference that no component of the document or of the decoration has.
- SBM4009 for an override license with a `LicenseRef-` id whose text neither the document's extracted licenses nor a
  decoration component supplies.
- SBM4011 for a component with `hashes.sha512-file` whose file is missing, is a folder or cannot be read. The files are
  read here, one streaming pass each (`ContentHashes.ComputeFileHashes`), and only read: nothing is written and nothing
  is added to the payload or the document. The error names the component id and the resolved full path (decision D76).

Phase 2 applies the operations in order:

1. **Components**: each is created with its values (suppliers and manufacturers get the source `Decorated`; the
   download address becomes the distribution reference; hashes, file name and completeness are set, the hashes being the
   literal ones or the SHA-256 and SHA-512 that phase 1 computed from the hash file, never the SHA-1; a
   `dependencies-complete` of true or false gives complete or incomplete, and no statement leaves it unknown [D20])
   and gets the marker
   property. A concluded license is stored with the provenance `decoration` [D23]. The text of a `LicenseRef-`
   license is stored as an extracted license.
2. **Files**: for each component with `files`, the subject gets a *contains* relationship to it, and each file whose
   path matches a glob (case-sensitive; `*` and `?` stay within a folder, `**` crosses folders) loses its *contains*
   edge from the subject and gains one from the component. A glob that matches no file is SBM4008 (aggregated).
   An override with `files` moves the files that its globs match to the first component that it matches, from
   whatever contained them (decision D48), after it sets its values.
3. **Overrides**: an override matches by purl (the identity key) or by name glob with an optional exact version, and
   sets the supplier (or `unknown`, which clears it), manufacturer, declared license, concluded license (provenance
   `decoration`; it replaces a reviewed conclusion of decisions D54 and D55 and removes its `sbommark:licenseReason` and
   `sbommark:licenseReviewedDeclared` properties, and the property `sbommark:concludedSource` of a conclusion that was
   carried from a sibling or a package of the same release (decision D68, 0.1.6), while an override that states no
   concluded license leaves the review as it is) and completeness of every component it matches. The static helpers
   `FindConcluded` and `FindLicenseText` give the license resolver the conclusion that the overrides of some decorations
   state for one component (the last matching override wins, by the same match as above) and the text that a component
   of the decorations supplies for a `LicenseRef-`; they change no model. A `scope` reclassifies the depends-on edges
   that point at the component, so a build-only source generator becomes shipped; a component that nothing depends on
   gets an edge from the subject. A `linkage` sets `sbommark:linkage` with the basis `declared` and replaces what
   generation inferred, and `none` removes the linkage and its basis (decision D43); a component that a decoration adds
   can state its linkage the same way. A `source` replaces the source repository and a `description` replaces the
   description of every component it matches, whether the value was detected (for example from the package metadata) or
   came from an earlier decoration; an override without the key leaves the value (decision D65). A supplier that an
   override or a component sets has the source `Decorated`, which the writers record as
   `sbommark:supplierSource=decoration`. The writers carry both as they carry the detected values: CycloneDX writes the
   `vcs` and `source-distribution` references (D22) and the `description`, and SPDX writes the package `description` and
   the comment line `sbommark:sourceRepository=`. An override that matches nothing is the information SBM4007
   (aggregated, decision D51).
4. **Relationships**: `subject`, a component id or a purl reference resolve to model keys; an edge is added unless the
   same (from, kind, scope, to) exists, and a comment replaces the comment of an existing edge. A *derived-from* edge
   has no scope (decision D60).

**Names**: Checks whether a decoration names a NuGet package, for generation.

- *Parameters*: `DecorationData data`, `string id`, `string version`.
- *Returns*: `bool` — true when an override matches the package by purl, or by name (and optional version) while it
  sets a `scope`, or a relationship end is the `purl:` of the package.
- *Postconditions*: None; the method changes nothing. `DependencyClassifier` calls it for the build-only packages that
  `IncludeBuildDependencies` would leave out, and keeps the packages for which it returns true.

Purl comparison ignores qualifiers and subpath, so `pkg:nuget/Foo@1.0.0` names the package whose purl also carries
`repository_url`.

**DecorationGlob.ToRegex** and **IsMatch**: translate a glob into an anchored, culture-invariant regular expression:
`**/` matches zero or more folders, `**` any characters, `*` any characters except `/`, `?` one character except `/`;
every other character matches itself.

#### Error Handling

The errors SBM4005, SBM4006, SBM4009 and SBM4011 are collected in phase 1 and thrown together in one `SbomException`,
with the decoration's source name as the location. Phase 2 cannot fail for a checked decoration. The warnings are
returned.

`DecorationGlob` compiles a pattern with `RegexOptions.NonBacktracking`, which matches in time linear in the length of
the text: the translation uses only `.*`, `[^/]*`, `[^/]`, `(?:.*/)?` and escaped characters, all of which the engine
supports, so a pattern with many wildcards (`*a*a*a*b`) cannot make a match explode against a long path or name and time
out as an internal error. The timeout of 5 seconds stays as a second guard (decision D73). The engine bounds the size of
its automaton: a pattern with about a thousand wildcards cannot be compiled (`NotSupportedException`), so
`DecorationGlob.IsSupported` lets the file reader refuse such a pattern as an invalid value before the engine sees it.

#### Dependencies

- **SbomModel**, **Component**, **Relationship**, **PackageUrl**, **LicenseValue** (Model subsystem).
- **DiagnosticCatalog** and **DiagnosticList** (Api subsystem) — diagnostics with fixed severity and aggregation.

#### Callers

- **SbomDocument** (Api subsystem) — `Apply`.
