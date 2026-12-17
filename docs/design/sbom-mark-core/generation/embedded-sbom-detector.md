### EmbeddedSbomDetector

![Generation Structure](GenerationView.svg)

#### Purpose

`EmbeddedSbomDetector` is the standard detector `embedded-sbom` (decisions D31 and D32). Its single responsibility is to
find, read and check the SBOM that a dependency package carries in its `_manifest/` folder, and to hand the usable one
to `EmbeddedSbomMerger`. It does not decide how components are merged.

The unit is in `EmbeddedSbomDetector.cs`. It holds the internal `EmbeddedSbomKind` enumeration and the `EmbeddedSbom`
record that carry a checked SBOM to the merger.

#### Data Model

`EmbeddedSbomDetector` is a `sealed class` that implements `IPostClassificationDetector` (see *DetectorSelection
Design*); it is stateless. `EmbeddedSbom` holds the model that the reader of the format built (with the keys of the
source document), the kind, the path, the key of the root, the format token (`cyclonedx-1.6`, `spdx-2.3`), the stable
identity of the document (`Id`) and whether the root names the package exactly (`RootIsPackage`, the strict
`RootMatches`, which is false for the placeholder root version that the SPDX 2.2 of Microsoft.Sbom.Targets is accepted
with). The creation time of the document is not kept: it would change the provenance on every upstream rebuild (decision
D63). The `Id` is the CycloneDX `serialNumber` or the SPDX `documentNamespace` of the document (a document that SbomMark
wrote derives it from the artifact type and the package identity, decision D8, so it is the same after a rebuild), else
`sha256:` and the hash of the bytes of the document.

The standard locations are fixed, in the order of preference:

| Path in the package | Kind | Format and version | Written by |
| :--------------------------------------------- | :------------------- | :-------------- | :------------------------- |
| `_manifest/cyclonedx_1.6/manifest.cdx.json` | `SbomMarkCycloneDx` | CycloneDX 1.6 | SbomMark (`NupkgEmbedder`) |
| `_manifest/spdx_2.3/manifest.spdx.json` | `SbomMarkSpdx` | SPDX 2.3 | SbomMark (`NupkgEmbedder`) |
| `_manifest/spdx_2.2/manifest.spdx.json` | `MicrosoftSpdx` | SPDX 2.2 | Microsoft.Sbom.Targets |

One SBOM per package is used: the first location whose document is valid and describes the package. SbomMark's two
documents describe the same package, so one is enough; CycloneDX comes first because it is the richer of the two, and
the SPDX 2.2 of Microsoft.Sbom.Targets comes last because it has no scope marks and no concluded license.

**Discovery** (decision D40): the SBOMs are looked for with the globs `_manifest/**/*.cdx.json` and
`_manifest/**/*.spdx.json`. The standard locations above are tried first, in that order; only when none of them gives a
usable SBOM does the detector list the other files that the globs find (`ConfinedFiles.FindFiles`, at most four levels
below `_manifest/`, 32 files and 2048 entries looked at, in path order; a search that a limit cuts short is the warning
SBM3029) and try them in that order, so the list is built lazily and a package
that carries a standard SBOM costs no listing. The family of such a file comes from its extension (a document of another
family is SBM3029); its version is the one of the document, and the kind comes from it: SPDX 2.2 is read like the
document of Microsoft.Sbom.Targets (`MicrosoftSpdx`), any other supported document like the documents of SbomMark.

#### Key Methods

**Detect**: Reads and merges the SBOMs of the dependencies.

- *Parameters*: `DetectionState state`, whose `Model`, `NodeComponents` and `AddEdge` the engine has set.
- *Postconditions*: each usable SBOM is merged beneath its dependency; the diagnostics hold what was not usable.

For each node of the graph (the restore graph and the nodes of the `nuspec` detector), in key order, that is a package
(not a project), is recorded, has package metadata (its folder is a trusted package folder, so an untrusted folder,
SBM3021, has none) and flows to a consumer (runtime scope), the detector finds the SBOM and calls
`EmbeddedSbomMerger.Merge`, with the `DependencyEvidence` of the nuspec of the package (the ids that it declares, and
the ids whose `include` and `exclude` leave no compile, runtime or native asset; null when the package has no nuspec),
and with the settings `MergeSettings.EmbeddedPublished` when the package id is one of `PublishedProjects` (the package
of the same release carries the concluded license of the root of its own SBOM, decision D68) and
`MergeSettings.Embedded` otherwise. A package that is build-only or development-only is not read: its parts do not flow
to a consumer (decision D6), so a broken SBOM there is not even reported. The numbers that the merger returns
(`MergeOutcome`, decision D69) are reported for each package: SBM3031 twice, with the subject `build-only` and with the
subject `not reached from the root of the SBOM`. SBM3050 (the components that were kept and labeled `upstream-asserted`)
is not raised here: it is decided on the final model, like the completeness (decision D63). `SbomGenerator` reports it
through `EmbeddedSbomMerger.ReportUpstreamAsserted` after `EmbeddedSbomMerger.ApplyCarried`, which has removed the label
from a component that another detector, such as the input SBOM or the restore graph, also produced. It counts the
components of the final model that still carry the label, for the package of the first source entry of each. The
counts of SBM3031 describe what the merge left out, which a later detector does not change, so they stay at the merge.

**Find, Load and Check**: Read and verify one document.

1. The file is read through `ConfinedFiles.ReadFile` (confined to the trusted package cache folder, decision D12) with a
   limit of 16 MiB; no external reference is ever resolved. A missing file is not an error.
2. A document that is larger than the limit, is not JSON, is not an SBOM, has a format or version that no reader
   accepts, or fails in its reader is SBM3029. So is a document whose format family or version is not the one that its
   path says (SPDX 2.2 in the `spdx_2.3` folder, for example): the paths name the specification, and the kind decides
   how the document is read.
3. **Root**: the document must describe exactly one component (CycloneDX `metadata.component`, the target of the SPDX
   DESCRIBES relationship), else SBM3030. The root must be the dependency (`RootMatches`). A root that has a package URL
   is identified by it: a NuGet package URL must name the package (id compared ignoring letter case, version compared by
   NuGet equality, so that `1.0.0-beta.01` and `1.0.0-beta.1` are the same version), and any other package URL, or one
   that is not valid, is a different identity and a mismatch (an SBOM with a valid `pkg:generic/attacker@1.0` root
   cannot pass for the package by its display name and version). Only a root without a package URL is matched by name
   and version, compared the same way.
4. **Microsoft roots**: the root of Microsoft.Sbom.Targets has a swid package URL, which is no identity, and the tool
   writes it before the version of the build is final. For the `MicrosoftSpdx` kind a root that has no package URL or
   the swid URL (a NuGet URL is compared in step 3 and any other URL is a mismatch; neither falls back) and whose name
   is the package id is also accepted when its version is `0.0.0` or `1.0.0` (the MSBuild defaults), when its normalized
   version is the version of the package (the tool run with the real version of the build, decision D39), or when the
   document lists the package itself, by a NuGet package URL with its version, among the dependencies of the root (the
   tool does that).
5. **Hashes**: a SHA-512 on the root must equal the hash of the restored package (the package hash cannot be inside the
   package's own SBOM, decision D19, so this applies to a decorated document or a sidecar placed there). Every file
   entry whose hash is recorded (SHA-512, else SHA-256, else SHA-1) is compared with the file of the package folder,
   read through the confined read; a file that the folder does not have is not a mismatch, because NuGet does not
   extract every part that the document lists.
6. A failed check is SBM3030, naming the package, the path and the reason, and the next location is tried.
7. **Reader findings**: for an SBOM that is used, what the format reader reported is not discarded: its warnings (an
   invalid license expression replaced by `NOASSERTION`, dangling or duplicate references: SBM1101, SBM1102, SBM1104)
   are re-reported as SBM3032, naming the package, the path and the reader code, and its information and the kinds of
   data that the model has no place for (counted by the reader, for example annotations) as SBM3033, so that nothing the
   reader found is lost silently. They do not reject the document: the model that the reader built is what is merged,
   and the merge never carries unmapped data or properties of the source.

#### Error Handling

SBM3029 (the document cannot be used) and SBM3030 (it does not describe the package) are warnings: the generation falls
back to the data of the other detectors, as if the dependency carried no SBOM, and the next location is tried first.
SBM3032 (a warning of the reader) and SBM3033 (information of the reader, or data that is not merged) do not reject the
document: it is used, the model that the reader built is merged, and the findings are only reported. The
detector throws only when it is called without the state of a run (a defect). Reader exceptions of any kind (except the
exhaustion of the process) are caught, because the document is data of a package.

#### Dependencies

- **ConfinedFiles** and **PackageFolderTrust** (through the node metadata) — the confined reads and the listing of
  the trusted folders.
- **FormatDetector** and **FormatRegistry** (Formats) — detect the format and read the document into the model.
- **EmbeddedSbomMerger** — the merge.
- **DependencyNode** (see *DependencyClassifier Design*), **NuGetVersion**, **PackageUrl**, **ContentHashes** — the
  node, the version normalization, the package URL and the file hashes.
- **DiagnosticList** (Api) — receives SBM3029 to SBM3033.

#### Callers

- **DetectorSelection** — creates it as a standard detector; **GenerationEngine** runs it after the classification.
