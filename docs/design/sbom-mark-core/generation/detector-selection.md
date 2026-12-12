### DetectorSelection

![Generation Structure](GenerationView.svg)

#### Purpose

`DetectorSelection` chooses the detectors of a run (decision D31). Its single responsibility is to turn the detector
names and the plugins of the options into the ordered list of detectors that run, and to refuse a selection that cannot
work.

The unit is in `DetectorSelection.cs` and is accompanied by three small types that make up the internal detector
contract: `IDetector.cs` (the interface that the standard detectors and the plugin adapter implement),
`DetectionState.cs` (what the detectors of a run share) and `PluginDetector.cs` (the adapter that runs a public
`ISbomDetector`).

#### Data Model

**DetectorSelection**: `static class`, stateless and thread-safe. `StandardNames` holds the names of the standard
detectors in order of precedence: `project-assets`, `packages-config`, `nuspec`, `embedded-sbom`, then `input-sbom`.

**IDetector**: `internal interface` with `string Name` and `void Detect(DetectionState state)`. A detector reads one
kind of evidence and records the result in the state. **IPostClassificationDetector** is an `IDetector` that the engine
runs after the dependencies are classified and their components and relationships exist (the embedded SBOMs, decision
D32): it merges into `DetectionState.Model` through `NodeComponents` (the components of the recorded graph nodes) and
`AddEdge`, which the engine sets for it; the other detectors run before the classification.

**DetectionState**: `sealed class`, one per run, not thread-safe: the options, the `DiagnosticList`, the
`FileAccessReport`, the restore graph (`SortedDictionary<string, DependencyNode>`), the names of the own assemblies, the
identity of the subject (id, version and package URL), the first assets file that was read, the nuspec of the subject,
the list of the detections of the plugins in the order in which the detectors ran and, for the detectors that run after
the classification, the model, the components of the nodes and the operation that adds an edge once.

**PluginDetector**: `sealed class` over one `ISbomDetector` and the name that the selection validated. The name of a
plugin is read once, in `Select`: the adapter keeps that value and never calls the foreign getter again, so a getter
that throws or changes on the second access can neither change the provenance name nor escape as an internal error.

#### Key Methods

**Select**: Chooses the detectors that run.

- *Parameters*: `SbomGenerationOptions options`; `DiagnosticList diagnostics`; `bool folder`, true when the subject is a
  folder or an installer image.
- *Returns*: `IReadOnlyList<IDetector>` — the standard detectors that are selected, then the selected plugins in the
  order of `DetectorPlugins`.

With no names (empty entries are ignored), the standard detectors whose evidence exists and every plugin run (decisions
D34 and D35): `project-assets` when an assets file is bound (a package, a folder or an installer, decision D45),
`packages-config` when a `packages.config` file is named (any subject), `nuspec` when no assets file is bound (a package
only; the information SBM3034 says that the restore graph was skipped), and `embedded-sbom` (for a folder only together
with `packages-config` or `project-assets`, because a folder has no other detector that finds packages), and
`input-sbom` when SBOMs are named in `InputSboms` (any subject). With names, only the named detectors run; names are
compared ignoring letter case and repeats count once. A name that no detector has gives SBM3024 and names the standard
detectors. A named standard detector that cannot apply is ignored with SBM3028 (decision D41): `nuspec` for a folder,
`project-assets` for a folder without an assets file, `packages-config` without a file, `embedded-sbom` for a folder
without `packages-config` or `project-assets`, and `input-sbom` when no SBOM is named. A list that leaves `input-sbom`
out while SBOMs are named is also SBM3028, because a named file must not vanish silently (decision D43); the restore
graph of a package without an assets file is not one of them and stays the error SBM3001 of the engine. A plugin is
refused with SBM3024 when it is null, when its name is not valid (see `IsValidName`), or when its name is used twice or
is the name of a standard detector; a plugin whose `Name` throws is SBM3026. A refused plugin is not run.

**IsValidName**: True when a name starts with a letter or digit and holds only letters, digits, `.`, `_` and `-`. The
restriction keeps the provenance value (comma-separated names) unambiguous.

**PluginDetector.Detect**: Calls the plugin with an `SbomDetectionContext` (the options, and the id, the normalized
version and the package URL of the subject), reports each warning of the result as SBM3025 with the detector name,
and adds the result to the detections of the state. An exception of the plugin is SBM3026, and the run stops with the
errors that were collected. A null result is an empty detection.

#### Error Handling

All findings are diagnostics: SBM3024 and SBM3026 are errors that the engine throws with the other input errors, SBM3025
and SBM3028 are warnings and SBM3034 is information. Catching every exception of a plugin is deliberate: a plugin is
foreign code, and what it throws is a detector failure of the run, not an internal error.

#### Dependencies

- **DiagnosticList** (Api) — receives SBM3024, SBM3025, SBM3026, SBM3028 and SBM3034.
- **AssetsDetector**, **PackagesConfigDetector**, **NuspecDetector**, **EmbeddedSbomDetector** and **InputSbomDetector**
  — the standard detectors that the selection creates.
- **SbomGenerationOptions**, **ISbomDetector**, **SbomDetectionContext** and **SbomDetection** (Api) — the inputs and
  the plugin contract.

#### Callers

- **GenerationEngine** and **FolderEngine** — select the detectors, run them, and keep their state.
