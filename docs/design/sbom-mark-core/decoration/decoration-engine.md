### DecorationEngine

![Decoration Structure](DecorationView.svg)

#### Purpose

`DecorationEngine` applies a validated decoration to the neutral model: it adds the bundled third-party components,
moves their files, sets suppliers, manufacturers, licenses and completeness, reclassifies dependencies, adds
relationships, and records the waivers of conformance findings (decision D82). It works on a generated model and on a
loaded foreign model alike. Its single responsibility is to make the same change to a model every time: the operation is
idempotent, and a decoration that cannot be applied changes nothing.

The unit is the static class `DecorationEngine`, with the glob matcher `DecorationGlob`, the reader of the text files of
a package `PackageTextFiles` and the RTF converter `RtfText` in the same folder. The helpers are stateless (a
`PackageTextFiles` instance only names the package or folder) and thread-safe; the model passed in is mutated.
`SbomDocument.Apply` calls the engine, canonicalizes the model and rebuilds the read-only view.

#### Data Model

The engine holds no state. The property `sbommark:decorationId` (a component property) records the local id of the
decoration component that added a component; it makes a second application replace the component in place instead of
colliding with it.

**Keys**: a decoration component gets the identity key of its purl (decision D27), or `component:{name}@{version}`
(`component:{name}` without a version) when it has no purl.

#### Key Methods

**Apply**: Applies a decoration to a model.

- *Parameters*: `SbomModel model`, `DecorationData data`, `string sourceName`, and optionally the set that receives
  the attributed paths, a `PackageTextFiles? files` (the package or payload folder that `license-text-file` and
  `copyright-file` are read from; `SbomGenerator` creates it from `PackagePath` or `PayloadDirectory`, and
  `SbomDocument.Apply` passes none) and the `LicenseRef-` license texts that the run has taken from files so far, by
  identifier.
- *Returns*: `IReadOnlyList<SbomDiagnostic>` — the information SBM4007 and the warning SBM4008.
- *Preconditions*: `model` and `data` are not null.
- *Postconditions*: On return the model holds the decoration. On an `SbomException` it is unchanged.

**ApplyAll**: Applies several decorations in order (decision D43): a local component id that two decorations declare is
SBM4006 (naming both sources, also for a file that is named twice) and nothing is applied; otherwise each decoration is
applied with `Apply`, so a later one sees what an earlier one added, and the warnings are the union.

Phase 1 of `Apply` plans and checks without touching the model:

- SBM4006 for a component whose full package URL (`Key`, with the qualifiers and the subpath) or key is that of an
  existing component or file (unless the existing component carries the marker of the same local id), and for two
  components of the file with the same identity key. A component of the document with another key (a loaded document
  keys by bom-ref or SPDXID) collides when its purl parses to the same full package URL; a purl that differs only in a
  qualifier or the subpath is another package and does not collide (issue 105).
- SBM4005 for a relationship end or a waiver component that matches nothing: `subject` in a document without a
  subject, or a `purl:` reference that no component of the document or of the decoration has (a waiver does not keep a
  build-only package that generation left out, so a `purl:` of such a package is SBM4005).
- SBM4009 for a `purl:` reference that matches several components, in a relationship end, a waiver component and the
  `match.purl` of an override (issue 105): one private resolver, `Resolve`, compares the reference with the full package
  URL of the components of the document and of the decoration (`PackageUrl.FindByPurl`), and a reference that leaves
  out the qualifiers and the subpath is accepted only when exactly one component has that base identity; the message
  (`PackageUrl.AmbiguousReference`) names the candidates and says to use the full package URL with its qualifiers and
  subpath, or the decoration id. No component is ever taken because it comes first. An override whose `match.purl`
  matches nothing is not an error but the information SBM4007.
- SBM4006 for a waiver that the component already records for the rule with another reason, reviewer or expiry (from
  another decoration of the run, or from a loaded SBOM: `WaiverEngine.Conflicts`), and for two waivers of the file that
  resolve to the same component and rule. The same waiver again is not an error.
- SBM4009 for an override license with a `LicenseRef-` id whose text neither the document's extracted licenses nor a
  decoration component supplies.
- SBM4011 for a component with `hashes.sha512-file` whose file is missing, is a folder or cannot be read. The files are
  read here, one streaming pass each (`ContentHashes.ComputeFileHashes`), and only read: nothing is written and nothing
  is added to the payload or the document. The error names the component id and the resolved full path (decision D76).
- SBM4012 for a component with `license-text-file` or `copyright-file` whose file cannot be used (decision D77): without
  a `PackageTextFiles` (a loaded document has no package) every such component; with one, a file that is not a payload
  file of the model, whose bytes (at most 4 MiB, read again from the package or folder) do not have the SHA-256 that the
  model records, that holds a NUL byte, that is RTF that `RtfText` rejects, that has no text, or from which the
  `copyright-pattern` or `copyright-line` selects no line. The error names the component, the key, the path and the
  reason. The text of a local `LicenseRef-` license is also compared with the texts that other components of the run
  took for the same reference: a different text is SBM4006 (the run shares one dictionary of these texts between the
  decorations of `ApplyAll`). The text of a listed identifier belongs to the component that names the file, so two
  components may give one listed identifier different texts, and nothing is compared (decision D84).

Phase 2 applies the operations in order:

1. **Components**: each is created with its values (suppliers and manufacturers get the source `Decorated`; the
   download address becomes the distribution reference; hashes, file name and completeness are set, the hashes being the
   literal ones or the SHA-256 and SHA-512 that phase 1 computed from the hash file, never the SHA-1; a
   `dependencies-complete` of true or false gives complete or incomplete, and no statement leaves it unknown [D20])
   and gets the marker
   property. A concluded license is stored with the provenance `decoration` [D23]. The text of a local `LicenseRef-`
   license is stored as an extracted license (the `license-text` or the text that phase 1 read from the
   `license-text-file`). The text that phase 1 read from the `license-text-file` of a component with one listed license
   identifier is given to that component only (`SbomModel.SetLicenseText`: the entry
   `LicenseRef-sbommark-text-{identifier}-{hash}` and the component property `sbommark:licenseText`; equal texts share
   the entry) [D77, D84], and when the component replaces one that an earlier application added, the old entry is
   released unless another component has it (`SbomModel.ReleaseLicenseText`). A copyright that
   phase 1 read from `copyright-file` is the copyright of the component.
2. **Files**: for each component with `files`, the subject gets a *contains* relationship to it, and each file whose
   path matches a glob (case-sensitive; `*` and `?` stay within a folder, `**` crosses folders) loses its *contains*
   edge from the subject and gains one from the component. A glob that matches no file is SBM4008 (aggregated).
   An override with `files` moves the files that its globs match to the first component that it matches, from
   whatever contained them (decision D48), after it sets its values.
3. **Overrides**: an override matches by the full package URL of `match.purl` (the one component that
   `PackageUrl.FindByPurl` names; a reference without qualifiers and subpath names the one component with that identity,
   several are SBM4009 in phase 1, and a reference that names nothing is SBM4007) or by name glob with an optional exact
   version (every component whose name matches, and `files` go to the first of them, decision D48), and
   sets the supplier (or `unknown`, which clears it), manufacturer, declared license, concluded license (provenance
   `decoration`; it replaces a reviewed conclusion of decisions D54 and D55 and removes its `sbommark:licenseReason` and
   `sbommark:licenseReviewedDeclared` properties, and the property `sbommark:concludedSource` of a conclusion that was
   carried from a sibling or a package of the same release (decision D68, 0.1.6), while an override that states no
   concluded license leaves the review as it is) and completeness of every component it matches. A component whose
   license an override replaces loses a text that it had for the old identifier (`SbomModel.DropStaleLicenseText`: the
   property and, unless another component names it, the entry), so the model does not keep a text of a license that the
   component no longer has [D84]. The static helpers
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
4. **Relationships**: `subject`, a component id or a purl reference resolve to model keys (a purl reference by its
   full package URL as in the checks above, so the qualifiers and the subpath are part of the name); an edge is added
   unless the
   same (from, kind, scope, to) exists, and a comment replaces the comment of an existing edge. A *derived-from* edge
   has no scope (decision D60).
5. **Waivers** (decision D82): each waiver resolves its `component` (`subject`, a component id or a purl reference) to a
   model key (`subject` and an id as a relationship end; a purl reference by the full package URL, see the checks
   above), and `WaiverEngine.Attach` records it on that component as the properties `sbommark:waiver:<rule>`,
   `sbommark:waiver:<rule>:reviewed-by` and `sbommark:waiver:<rule>:until` (see *SbomModel Design*); the waiver is also
   handed back, resolved to the key, to the caller that asked for the waivers that the run applies (`SbomGenerator`).
   The waivers come last, so that a waiver can name a component that the decoration added in phase 2. Recording a waiver
   that the component already records in the same form changes nothing, so the operation stays idempotent, also when the
   decoration is applied to an SBOM that an earlier run of it wrote. A recorded waiver is not evaluated by a later check
   unless the caller gives the decoration to the check.

**Names**: Checks whether a decoration names a NuGet package, for generation.

- *Parameters*: `DecorationData data`, `string id`, `string version`.
- *Returns*: `bool` — true when an override matches the package by purl, or by name (and optional version) while it
  sets a `scope`, or a relationship end is the `purl:` of the package.
- *Postconditions*: None; the method changes nothing. `DependencyClassifier` calls it for the build-only packages that
  `IncludeBuildDependencies` would leave out, and keeps the packages for which it returns true.

Purl comparison in `Names` ignores qualifiers and subpath (`PackageUrl.SameIdentity`), so `pkg:nuget/Foo@1.0.0` names
the package whose purl also carries `repository_url`. This is deliberate and the only identity comparison left in the
unit: generation has no model yet, the purl it constructs for the package cannot carry the qualifiers of the feed, and
`Names` only keeps a package and never attributes anything to it. The reference is resolved by its full package URL
afterwards, like every other reference, so one that names nothing is SBM4005 and one that names several is SBM4009.

**FindConcluded**: The override of a purl matches a candidate by `PackageUrl.FindByPurl` over that one candidate: the
full package URL, or the identity when the override states neither qualifiers nor a subpath. One candidate cannot be
ambiguous.

**DecorationGlob.ToRegex** and **IsMatch**: translate a glob into an anchored, culture-invariant regular expression:
`**/` matches zero or more folders, `**` any characters, `*` any characters except `/`, `?` one character except `/`;
every other character matches itself.

**PackageTextFiles** and **RtfText**: read the text files of the package for `license-text-file` and `copyright-file`
(decision D77).

- `PackageTextFiles.TryReadText(model, path, out text, out problem)` finds the payload file in the model (`file:` and
  the path, else the model file with that path), opens the package (a zip entry by exact name) or the payload folder
  (the full path must stay inside the folder) again, reads at most 4 MiB with `BoundedReader`, compares the SHA-256 of
  the bytes with the one of the model, and decodes: RTF when the first non-blank bytes (after an optional byte order
  mark) are `{\rtf`, whatever the name, else UTF-8 with LF line ends and without surrounding blank lines; a NUL byte
  or no text is a problem. It returns a message and never throws for a file that cannot be used.
- `PackageTextFiles.TrySelectCopyright(text, pattern, line, ...)` returns the first line, trimmed, that the pattern
  matches (the engine is non-backtracking), the numbered line, or the whole text; a copyright of more than 16 384
  characters is refused.
- `RtfText.TryConvert` is one loop over the bytes with an explicit stack of group states (skip flag and `\uc` count), so
  no input recurses; a nesting of more than 64 groups, an unclosed group, a closing brace without a group, a document
  without a group and a backslash at the end are returned as a message. The skipped destinations are the groups that
  start with `\*` and the fonttbl, colortbl, stylesheet, info, pict, object, header and footer families, footnote,
  annotation, fldinst, the list tables and the other tables that hold no text, and `\bin N` data is skipped by its
  length (clamped to the input). The output is never longer than the input; a lone surrogate becomes U+FFFD.

#### Error Handling

The errors SBM4005, SBM4006, SBM4009, SBM4011 and SBM4012 are collected in phase 1 and thrown together in one
`SbomException`, with the decoration's source name as the location. Phase 2 cannot fail for a checked decoration. The
warnings are returned.

`DecorationGlob` compiles a pattern with `RegexOptions.NonBacktracking`, which matches in time linear in the length of
the text: the translation uses only `.*`, `[^/]*`, `[^/]`, `(?:.*/)?` and escaped characters, all of which the engine
supports, so a pattern with many wildcards (`*a*a*a*b`) cannot make a match explode against a long path or name and time
out as an internal error. The timeout of 5 seconds stays as a second guard (decision D73). The engine bounds the size of
its automaton: a pattern with about a thousand wildcards cannot be compiled (`NotSupportedException`), so
`DecorationGlob.IsSupported` lets the file reader refuse such a pattern as an invalid value before the engine sees it.

#### Dependencies

- **SbomModel**, **Component**, **Relationship**, **PackageUrl**, **LicenseValue**, **WaiverProperties** (Model
  subsystem).
- **WaiverEngine** (Conformance subsystem) — `Conflicts` in the checks of phase 1 and `Attach` in phase 2.
  `WaiverEngine` in turn reads `DecorationEngine.IdProperty`, so the two units depend on each other (decision D82).
- **PackageUrl** (Model subsystem) — `FindByPurl` and `AmbiguousReference` for every `purl:` reference and `match.purl`,
  `TryParse` and `Key` for the collision check, and `SameIdentity` in `Names`.
- **BoundedReader** and `PayloadReader.MaxTextBytes` (Generation subsystem) — the bounded read of a text file.
- **Utf8Text** (Generation subsystem) — the length of a leading byte order mark, which `RtfText.IsRtf` skips.
- **DiagnosticCatalog** and **DiagnosticList** (Api subsystem) — diagnostics with fixed severity and aggregation.

#### Callers

- **SbomDocument** (Api subsystem) — `Apply`.
- **SbomGenerator** (Api subsystem) — `ApplyAll`, with the package or payload folder of the run.
