### InputSbomDetector

![Generation Structure](GenerationView.svg)

#### Purpose

`InputSbomDetector` is the standard detector `input-sbom` (decisions D31, D38 and D43). Its single responsibility is to
read the SBOMs that the caller names, each with the role of its root, and to merge them into the model of the run: the
vendored code that a library contains, the SBOM of another generator for this very artifact, or a library, a dependency
or a tool that the subject uses.

The unit is in `InputSbomDetector.cs`; the public type of one entry, `SbomInputSbom`, is in `Api/SbomInputSbom.cs`.

#### Data Model

`InputSbomDetector` is a `sealed class` that implements `IPostClassificationDetector`; it is stateless. The nested enum
`Role` has the six roles. The entries come from `SbomGenerationOptions.InputSboms`: a path, a role and a scope, all
strings. The merge settings of an input SBOM are an instance of `MergeSettings` (see *EmbeddedSbomMerger Design*).

#### Key Methods

**Detect**: Reads and merges each entry, in the order of the option. An entry that is null is SBM3041; the other entries
are still read, so that one run reports every problem.

**ParseRole**: Checks the role and the scope of an entry (letter case is ignored) and returns the reason why they are
not valid, else null. The default role is `contained`. The scope of a dependency role is `runtime`, `development` or
`build`; the default is `runtime` for `depends-on` and the link roles and `build` for `build-tool`. `contained` and
`subject` take no scope, the link roles take `runtime` only and `build-tool` takes `build` or `development`.

**Merge** (one entry):

1. Parse the role and read the file (`Read`). A file that is missing, larger than 16 MiB, unreadable, not a supported
   SBOM (the format detector and the registered readers decide), or that describes no component or several is SBM3041
   with the path and the reason. Only the named path is read, as one buffered read with the size limit; no reference of
   the document is followed. The warnings and the information of the reader are SBM3032 and SBM3033, like those of an
   embedded SBOM.
2. `subject`: the target is the subject component. The merge follows the edges of the subject, copies no hash or
   distribution of the root into it and fills its gaps like any other component.
3. Any other role: the identity of the root is its canonical package URL, else `component:{name}@{version}`. The root of
   the subject's own identity is SBM3041 (the message tells to use the role `subject`), and a root without a name is
   SBM3041. The component of the root is the one that the model has already, else a new one with the facts of the
   root; `contained` adds a contains edge from the subject, the dependency roles a depends-on edge with the scope of the
   role.
4. `EmbeddedSbomMerger.Merge` with the settings of the input SBOM merges the tree beneath the target: runtime
   components only, declared licenses without concluded ones, the model's data wins, a conflict is SBM3027 and
   `sbommark:conflict`, and the edges inside the tree have the scope of the role (so a build tool's parts are not
   shipped code). Every contributed component records the detector `input-sbom` and `sbommark:sourceSbom` with the file
   name (without its folder), the format token, the file name as the path and the stable identity of the document
   (decision D63: no creation time).
5. The link roles set `sbommark:linkage` (`static` or `dynamic`) and `sbommark:linkageBasis` `declared` on the root; a
   declaration outranks an inference (decision D43). The information SBM3042 names the file, the root, the role, the
   number of components that were added and the numbers of build-only components and of components that no edge of the
   SBOM reaches from its root that were left out (decision D69). An input SBOM is neither classified for delivery nor
   given a supplier from its authors.

#### Error Handling

Everything that is wrong with an entry is SBM3041, because a named SBOM is evidence and must not fall back silently;
the engines throw the collected errors after the detectors ran. Nothing is thrown from the unit itself except
`InvalidOperationException` when it is run before the classification, which is a programming error. A document is data
that the caller supplied: any exception of the readers other than running out of memory is the reason of an SBM3041.

#### Dependencies

- **EmbeddedSbomMerger** (and its `MergeSettings`) — the merge; **EmbeddedSbomDetector** — `ReportReading`, the
  messages about what the reader found.
- **FormatDetector** and **FormatRegistry** (see *Formats Design*) — the readers; **SbomModel**, **Component**,
  **PackageUrl** (see *Model Design*) — the data.
- **GenerationProperties** — the names of the properties; **DetectionState** (see *DetectorSelection Design*) — the
  model, the edge operation and the diagnostics of the run.
- **DiagnosticList** (Api) — receives SBM3027, SBM3032, SBM3033, SBM3041 and SBM3042.

#### Callers

- **DetectorSelection** — creates it as the standard detector; **GenerationEngine** and **FolderEngine** run it after
  the classification.
