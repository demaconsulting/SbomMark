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

- *Parameters*: `SbomModel model`; the dependency `Component` (the root of the SBOM); `EmbeddedSbom sbom`; the package
  ids that the nuspec of the dependency declares (or null); the package URL of the dependency without qualifiers;
  `DiagnosticList diagnostics`; the operation that adds a relationship to the model once.
- *Returns*: the number of components of the SBOM that are build-only and were left out.
- *Postconditions*: the model holds the runtime components of the SBOM and their edges; every component that the SBOM
  contributed to records the provenance.
- *Overload with `MergeSettings`* (decision D43): the same merge for an SBOM that the caller names. The settings say the
  detector that is recorded (`input-sbom`), the words of the messages (`input SBOM`), whether the root is the subject
  (then the edges of the subject are followed and the root is not mistaken for a foreign subject), whether the hashes
  and the distribution of the root are copied into it (they are not for the subject), and the scope of the dependency
  edges between the components that the SBOM brings (runtime, or the scope of a build tool). The label of the source is
  the package URL of the dependency, or the file name of an input SBOM. The settings of an embedded SBOM are the
  default.

The rules, in the order in which they apply:

1. **Identity** (decision D27): each component of the SBOM gets the key of its canonical package URL, else
   `component:{name}@{version}`. The key of the source document is never used; the root is the dependency. A component
   that has the identity of the dependency (a Microsoft manifest lists the package among its own dependencies) or of the
   subject is that component and is merged into nothing else. No followed edge starts or ends at the subject (a
   dependency SBOM that lists the consumer would otherwise create a cycle), so nothing that only the subject reaches is
   merged.
2. **Build-only components are left out** (decision D6): the components that the root reaches through contains edges and
   runtime depends-on edges are merged. An edge with another scope is not followed, so a CycloneDX component with scope
   `excluded` and an SPDX `BUILD_TOOL_OF`, `DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF` or `TEST_TOOL_OF`
   (the scopes that the readers map, see *Formats Design*) and everything that only they reach are left out. For the
   `MicrosoftSpdx` kind, which marks nothing, an edge from the root to a NuGet package that the nuspec of the dependency
   does not declare is not followed either: a private asset does not flow to a consumer. A visited set stops cycles.
   Files and dangling references are not components and are not followed.
3. **Licenses** (decision D23): the declared license is copied, with the text of a `LicenseRef` (unless the model has a
   different text under the same id, then the license is not copied and the information SBM3027 says so); the concluded
   license is never copied and a created component has none.
4. **Precedence** (decision D20): for a component that the model already has (the dependency, anything that the restore
   graph found, a component of an earlier SBOM), the data of the model wins. A gap is filled: an absent or empty
   description, copyright, home page, source repository, CPE, notice text, file name, supplier, manufacturer,
   originators, distribution and BSI class, a declared license that is `NOASSERTION`, and a hash algorithm that the
   model lacks. A different concrete description, copyright, home page, source repository, supplier, declared license or
   hash is kept as it is, reported as the information SBM3027 and recorded as an entry `fact=value` (the value of the
   SBOM) in the property `sbommark:conflict`. The concluded license, the completeness and the properties of the model
   are not touched. A component that nothing else describes is created with the data of the SBOM, the completeness claim
   of the SBOM (unknown when it makes none, decision D20) and no properties of the source; a component without a name is
   skipped with SBM3025.
5. **Edges**: the edges of the followed set are added through the engine, between the mapped keys, as contains edges or
   runtime depends-on edges; an edge from a component to itself is not added, and the engine adds each edge once.
6. **Provenance** (decision D32): every component that the SBOM contributed to, including the dependency, records the
   detector (`sbommark:detector` gains `embedded-sbom`, sorted, comma-separated) and the source SBOM
   (`sbommark:sourceSbom`: the entries sorted and separated by `; `, each the package URL of the dependency, then the
   format and the creation time in parentheses).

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
- **DiagnosticList** (Api) — receives SBM3025 and SBM3027.

#### Callers

- **EmbeddedSbomDetector** — merges each usable SBOM beneath its dependency; **InputSbomDetector** — merges each named
  SBOM beneath the component of its root.
