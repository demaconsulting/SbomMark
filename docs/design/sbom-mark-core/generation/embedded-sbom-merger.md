### EmbeddedSbomMerger

![Generation Structure](GenerationView.svg)

#### Purpose

`EmbeddedSbomMerger` merges the components and relationships of an SBOM that a dependency carries into the model of the
run, beneath the dependency (decision D32). Its single responsibility is the rules of that merge: which components enter
(build-only ones do not), what data they bring (declared licenses, never concluded ones), who wins when the model
already has the component, how components are unified, and the provenance that each one records.

The unit is in `EmbeddedSbomMerger.cs`.

#### Data Model

`EmbeddedSbomMerger` is a `static class`, stateless and thread-safe. It works on the `SbomModel` of the run and on the
`EmbeddedSbom` that `EmbeddedSbomDetector` checked (see *EmbeddedSbomDetector Design*).

#### Key Methods

**Merge**: Merges one SBOM beneath the dependency that carried it.

- *Parameters*: `MergeTarget target` (the model, the diagnostics and the operation that adds a relationship to the model
  once); the dependency `Component` (the root of the SBOM); `EmbeddedSbom sbom`; the `DependencyEvidence` of the nuspec
  of the dependency (the package ids that it declares, and the ids whose assets do not flow to a consumer as run-time
  assets; null when the nuspec is unknown); the package URL of the dependency without qualifiers.
- *Returns*: a `MergeOutcome`: the number of build-only components that were left out, the number of components that no
  edge of the SBOM reaches from its root (not merged), and the number of components that were created and labeled
  `upstream-asserted` (decision D69).
- *Postconditions*: the model holds the runtime components of the SBOM and their edges; every component that the SBOM
  contributed to records the provenance.
- *Overload with `MergeSettings`* (decision D43): the same merge for an SBOM that the caller names. The settings say the
  detector that is recorded (`input-sbom`), the words of the messages (`input SBOM`), whether the root is the subject
  (then the edges of the subject are followed and the root is not mistaken for a foreign subject), whether the hashes
  and the distribution of the root are copied into it (they are not for the subject), and the scope of the dependency
  edges between the components that the SBOM brings (runtime, or the scope of a build tool), whether the statements
  about the root are carried (decision D63: the embedded SBOM does, an input SBOM does not), the source that a supplier
  taken from the SBOM gets (`EmbeddedSbom` for an embedded SBOM, `Declared` for an input SBOM), and whether the merge
  classifies the delivery of the components and infers a supplier from the authors (decision D69: the embedded SBOM
  does, an input SBOM does not). The label of the source is the package URL of the dependency, or the file name of an
  input SBOM. The settings of an embedded SBOM are the default.

The rules, in the order in which they apply:

1. **Identity** (decision D27): each component of the SBOM gets the key of its canonical package URL, else
   `component:{name}@{version}`. The key of the source document is never used; the root is the dependency. A component
   that has the identity of the dependency (a Microsoft manifest lists the package among its own dependencies) or of the
   subject is that component and is merged into nothing else. No followed edge starts or ends at the subject (a
   dependency SBOM that lists the consumer would otherwise create a cycle), so nothing that only the subject reaches is
   merged.
2. **Build-only components are left out** (decisions D6 and D69): the components that the root reaches through contains
   edges and runtime depends-on edges are merged. An edge with another scope is not followed, so a CycloneDX component
   with scope `excluded` and an SPDX `BUILD_TOOL_OF`, `DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF` or
   `TEST_TOOL_OF` (the scopes that the readers map, see *Formats Design*) and everything that only they reach are left
   out. For every kind of SBOM, an edge from the root to a NuGet package that the nuspec of the dependency lists in
   `DependencyEvidence.BuildOnlyIds` is not followed either: the `include` and `exclude` of its nuspec dependency leave
   no compile, runtime or native asset, so it does not flow to a consumer as a run-time component (the NuGet default
   `exclude="Build,Analyzers"` alone is no such evidence, see *PackageMetadataResolver Design*). For the `MicrosoftSpdx`
   kind, which marks nothing, an edge from the root to a NuGet package that the nuspec of the dependency does not
   declare is not followed either: a private asset does not flow to a consumer. For another kind that inference is not
   made, because a closure holds transitive packages that a nuspec never lists. A visited set stops cycles. Files and
   dangling references are not components and are not followed. The left-out components are counted in two numbers: a
   second walk over every edge of the SBOM (whatever its kind or scope, without the edges of the subject) tells the
   components that some edge reaches but the followed edges do not (build-only) from the components that no edge reaches
   (unreached, the shipped-binary entries of a flat document).
3. **Licenses** (decision D23): the declared license is copied, with the text of a `LicenseRef` (unless the model has a
   different text under the same id, then the license is not copied and the information SBM3027 says so); the concluded
   license is never copied and a created component has none. The one exception is the root of the SBOM of a package that
   the same release publishes (decision D68, 0.1.6): with the setting `CarryRootConclusion`
   (`MergeSettings.EmbeddedPublished`, chosen by the `embedded-sbom` detector for a package whose id is listed in
   `PublishedProjects`; an input SBOM and every other package keep `Embedded`), a dependency that has no concluded
   expression yet takes the concluded license and the provenance of the root of its own SBOM (`Source` when the document
   states none), together with the text of every `LicenseRef` of it, and the property
   `sbommark:concludedSource=embedded-sbom`. A reference without a text in the SBOM, or whose text differs from the one
   the model holds, means that nothing is carried, silently (`ImportLicense` with `report` false). A conclusion of the
   consumer (`SbomMarkConclude`, a decoration) replaces the carried one and removes the property.
4. **Precedence** (decision D20): for a component that the model already has (the dependency, anything that the restore
   graph found, a component of an earlier SBOM), the data of the model wins. A gap is filled: an absent or empty
   description, copyright, home page, source repository, CPE, notice text, file name, supplier, manufacturer,
   originators, distribution and BSI class, a declared license that is `NOASSERTION`, and a hash algorithm that the
   model lacks. A different concrete description, copyright, home page, source repository, supplier, declared license or
   hash is kept as it is, reported as the information SBM3027 and recorded as an entry `fact=value` (the value of the
   SBOM) in the property `sbommark:conflict`. The concluded license and the properties of the model are not touched, and
   neither is a completeness statement of the model (rule 7 carries the statements about the dependency itself). A
   component that nothing else describes is created with the data of the SBOM, the completeness claim of the SBOM
   (unknown when it makes none, decision D20) and no properties of the source; a component without a name is skipped
   with SBM3025. **Supplier** (decisions D40 and D63): a different supplier is no conflict and a missing one is filled.
   A supplier that is taken from an embedded SBOM gets the source `EmbeddedSbom` (written as
   `sbommark:supplierSource=embedded-sbom`), except that a supplier which the SBOM itself marks as inferred stays
   `Inferred`. A supplier of the model that was only inferred (from the authors of the nuspec) is replaced by the
   supplier that the SBOM states and does not infer; a supplier of the caller, of a decoration or of a detector is never
   replaced. The settings of an input SBOM keep the source `Declared` and replace nothing. A supplier that the SBOM does
   not state may still be inferred from its authors (rule 10).
5. **Edges**: the edges of the followed set are added through the engine, between the mapped keys, as contains edges or
   runtime depends-on edges; an edge from a component to itself is not added, and the engine adds each edge once.
6. **Provenance** (decisions D32 and D63): every component that the SBOM contributed to, including the dependency,
   records the detector (`sbommark:detector` gains `embedded-sbom`, sorted, comma-separated) and the source SBOM
   (`sbommark:sourceSbom`: the entries sorted and separated by `; `, each four fields on single spaces: the package URL
   of the dependency (or the file name of an input SBOM), the format (`cyclonedx-1.6`, `spdx-2.3`), the path of the
   document in the package and the stable identity of the document). No field holds a time. A space, a semicolon, a
   percent sign or a control character inside a field is written as percent-encoded UTF-8, exactly `%XX` for each byte
   of the character (`ParseSourceEntry` decodes it the same way); other characters stay as they are.
7. **Completeness of the dependency** (decision D63): when the settings carry it (the embedded SBOM, not an input SBOM)
   and the root of the SBOM names the package with exactly its id and version (`EmbeddedSbom.RootIsPackage`, compared by
   NuGet version equality), the merge *records* the statements of the SBOM about its root on the component of the
   dependency (`Component.Carried`: the two statements and the identities that the root lists). It decides nothing yet,
   because a plugin, a later detector or a decoration can still add a dependency or a contained component. The decision
   is `ApplyCarried`, which `SbomGenerator.Generate` calls once on the final model, after the decorations. It acts per
   relation, for the dependencies and the contents separately. Only a statement counts: an unknown of the SBOM carries
   nothing. A statement of the model at that time (anything but unknown, so also one that a decoration made) is never
   replaced or downgraded. An *incomplete* statement is applied as it is. A *complete* statement is applied only when
   the final graph adds nothing to the list that the SBOM called complete: every dependency (depends-on edge to a
   component) of the dependency in the final model is a direct dependency of the root of the SBOM, whatever the scope of
   that edge (the build-only entries are part of what the SBOM called complete); for the contents, every component that
   the dependency contains is a component that the root contains. Files are not compared: the files that the build
   attributed to the dependency by their identical bytes are files of the dependency, not a list of its contents, and
   the statement of the SBOM about the assemblies stands beside them.
8. **Statements of the build about a bundled project** (decision D67): `ApplyCarried` is also the decision for the
   statements that `DependencyGraphStage.RecordBuiltStatements` recorded on a bundled first-party project of the same
   build (`CarriedCompleteness.FromBuild`). The rules are the same, on the same final graph, with one difference: the
   statement is marked `CountsFiles`, so the list of the contents it states includes the files that the build
   attributed to the project, and a file that a decoration moves into the project after the record drops the claim
   (a file that moves out does not). When the decision applied at least one statement of the build, the component
   gets the property `sbommark:completenessSource=build`; nothing is written when a decoration decided or the graph
   disagreed. There is no second decision function.
9. **Delivery** (decision D69): a component that is new to the model is *declared* when the nuspec of the dependency
   lists its NuGet package id (compared without regard to letter case), and then gets no label; otherwise only the SBOM
   lists it, and it is kept and labeled `sbommark:delivery=upstream-asserted` (any ecosystem, a component without a
   package URL included, and every component when the nuspec is unknown), and counted. A component that the model
   already has gets no label, and loses one that an earlier SBOM wrote when this nuspec declares its id. `ApplyCarried`
   removes the label from every component whose detectors, on the final graph, are not `embedded-sbom` alone, so the
   order of the detectors does not matter. `ReportUpstreamAsserted` then counts the components that still carry the
   label (SBM3050) on that final model, so the count is not taken at the merge. An input SBOM is not classified.
10. **Supplier from the authors** (decisions D11, D66 and D69): a component of an embedded SBOM that states no supplier
   gets one from its originators (the reader maps the CycloneDX 1.6 and 1.7 author objects and the deprecated author
   text to them): the names, without an author that is only an email address, are normalized by
   `NuspecInfo.NormalizeAuthors` (split on commas, trimmed, joined by a comma and a space), and the party gets the
   source `Inferred` (written as `sbommark:supplierSource=inferred`). It applies to a new component and fills the gap
   of a component that the model has without a supplier; a supplier that the SBOM states wins over it and a supplier of
   the model is kept; a later SBOM that states the supplier replaces an inferred one (rule 4); no author, no supplier.
   An input SBOM infers nothing.

The components are handled in the order of their identity, so the result does not depend on the order of the SBOM. The
merge does not open the SBOMs of the components inside the SBOM (the SBOM holds the closure), file entries are not
merged, and properties and extension data of the source are not copied.

#### Error Handling

Nothing throws on data of the SBOM: a component that cannot be identified is skipped (SBM3025), a conflict is
information (SBM3027). The caller has checked that the SBOM describes the package.

#### Dependencies

- **SbomModel**, **Component**, **Relationship**, **ExtractedLicense**, **LicenseValue**, **ContentHashes**, **Party**
  and **PackageUrl** — the model (see *Model Design*).
- **GenerationProperties** — the names of the recorded properties.
- **NuspecInfo** — `NormalizeAuthors`, and the `DependencyEvidence` that is read from the dependencies of a nuspec.
- **DiagnosticList** (Api) — receives SBM3025 and SBM3027.

#### Callers

- **EmbeddedSbomDetector** — merges each usable SBOM beneath its dependency; **InputSbomDetector** — merges each named
  SBOM beneath the component of its root.
