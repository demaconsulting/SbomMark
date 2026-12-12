### DetectorCombiner

![Generation Structure](GenerationView.svg)

#### Purpose

`DetectorCombiner` combines the detections of plugins into the model by the rules of decision D31. Its single
responsibility is to give the same component from several detectors one identity, a fixed precedence per fact, a
reported conflict, the union of the edges and a provenance property.

The unit is in `DetectorCombiner.cs`.

#### Data Model

`DetectorCombiner` is a `static class`, stateless and thread-safe. It works on the `SbomModel` that the engine has built
(with the subject, the components of the standard detector and their relationships) and adds to it.

#### Key Methods

**Combine**: Adds the detections to the model.

- *Parameters*: `SbomModel model`; `Component subject`; the detections (detector name and `SbomDetection`) in the order
  in which the detectors ran; `DiagnosticList diagnostics`; `Action<string, string> addDependsOn` (the engine adds a
  runtime depends-on edge once).
- *Postconditions*: every valid component of every detection is in the model; the model is otherwise unchanged except
  for the filled gaps and the provenance.

For each detection, in order, each component is handled as follows:

1. **Identity**: the package URL is parsed and canonicalized; the key is `PackageUrl.Key` (decision D27), so the same
   NuGet package in another letter case or spelling of its version is one component. A component without a valid package
   URL is skipped with SBM3025; a listing of the subject is skipped; a second listing of a key in the same detection
   is ignored.
2. **New component**: the component is created with the name and version of the data (else those of the package URL),
   the declared license (an expression that is valid and refers to no `LicenseRef`; anything else is ignored), the
   supplier (source declared), the description and the home page, unknown dependency completeness (decision D20) and the
   property `sbommark:detector` with the detector name. No concluded license is set: a conclusion is not made for
   components of another claim (decision D23).
3. **Existing component** (from the restore graph or from an earlier detector): the data that the model has wins. A gap
   (a version, supplier, description, home page or declared license that is missing) is filled from the detector. A
   value that is present in both and differs is reported as the information SBM3027, naming both values (the version
   too: the key collapses equivalent NuGet spellings, so another spelling is a differing value; a supplier is never a
   conflict fact, decision D40); nothing is overwritten.
   The detector is added to `sbommark:detector`, whose value is the sorted names separated by commas.

After the components of every detection are in the model (so that an edge can name a component that a later detector
reports), the edges of each detection are added: each `DependsOn` target that is a component of the model (and not the
subject) becomes a depends-on edge, any other target is dropped with SBM3025; the subject depends on each `Direct`
component and on each component that no dependency of any detection reaches. The runtime scope is used. The edges are
added through the engine, so that each appears once and the edges of all detectors are their union.

#### Error Handling

Invalid data is skipped and reported (SBM3025); a conflict is information (SBM3027); nothing throws. The data of a
plugin is foreign: it can neither change the subject nor overwrite data that the model has.

#### Dependencies

- **SbomModel**, **Component**, **PackageUrl**, **LicenseValue** and **Party** — the model (see *Model Design*).
- **DiagnosticList** (Api) — receives SBM3025 and SBM3027.
- **SbomDetection** and **SbomDetectedComponent** (Api) — the plugin data.

#### Callers

- **GenerationEngine** — combines the detections after the relationships of the restore graph are built.
