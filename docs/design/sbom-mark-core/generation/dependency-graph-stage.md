### DependencyGraphStage

![Generation Structure](GenerationView.svg)

#### Purpose

`DependencyGraphStage` is the half of generation that does not depend on the kind of the subject (decisions D33 and
D41). Its single responsibility is to turn the dependency graph that the detectors built and the payload view of the
subject (the entries of a package, a folder or an installer image) into the components, files and relationships of the
neutral model, after one classification (decision D6).

The unit is in `DependencyGraphStage.cs`. It was extracted from `GenerationEngine` in a refactor that changed no
behavior, so that `FolderEngine` can use it.

#### Data Model

`DependencyGraphStage` is a `sealed class` with a primary constructor, one instance per run, not thread-safe. It holds
the options, the diagnostics, the model, the graph (`SortedDictionary<string, DependencyNode>`), the report of
reduced file access, the license resolver, the names of the own assemblies, the components by node key and the
relationships that were added already (each edge once). The engine gives it the payload when it classifies and the
subject when it builds.

#### Key Methods

**Classify**: Classifies the nodes against the payload (see *DependencyClassifier Design*), with the package ids that
the subject declares, the decision names that keep a build-only package in the SBOM, and the exclusions of the options
(`ExcludedPackages`, trimmed and without blanks, and `ExcludeImplicitPackages`; decision D75).

**Build**: Creates the components of the included nodes, the files and the relationships, and attributes the binaries.

- *Parameters*: the subject; the declared dependencies that no node satisfies (components without a version); the owners
  of payload files that other evidence than the graph gave (the `*.deps.json` files of a folder), or null; whether a
  static library outside `lib/` is reported.
- A node becomes a package component (supplier from the authors as a comma-and-space list [D66], the SHA-512 of the
  package file, license and notices from the package folder, the linkage and its basis), a project component (decision
  D28) or, for a dependency that no package folder holds, a component without a version that carries the range of its
  dependent.
- Each payload file belongs to the node that claims it, else to the owner that the engine gave, else to the subject.
- The license of a project component (`SetProjectLicense`, decision D68): a project that is published in the same
  release (a packable project, which is a package dependency, or a bundled project of the published-project setting) has
  the license of its own project, found in `SbomGenerationOptions.ProjectLicenses` by its package id or one of its
  aliases (ignoring letter case) and resolved by `LicenseResolver.ResolveProject`: an expression is declared and
  concluded as first-party, a license file is a `LicenseRef` with its text and is not concluded, and no entry, an
  invalid expression or a license file that cannot be read gives NOASSERTION and an unresolved license (SBM3004 or
  SBM3045 after the decoration, decision D50), never the license of the subject. A bundled project that is published
  nowhere else keeps the license of the subject (decision D28) unless an entry names it. The supplier, manufacturer,
  homepage and source repository of a project component still come from the subject. A package that the subject depends
  on as a restored package has the license of its nuspec (`CreatePackageComponent`) and is not affected. The concluded
  license of such a project is its own too (decision D68, 0.1.6): `ResolveProject` also gets the version and the package
  URL of the component, and when the entry has `Decorations` and one of their overrides names the project and sets
  `concluded-license`, that conclusion replaces the first-party one (or the missing one of a license file) with the
  provenance `decoration`, and `SetProjectLicense` writes the property `sbommark:concludedSource=sibling-decoration`.
  The reviewed conclusions (`ApplyConclusions`) and the decorations of the subject run later, replace the conclusion
  and remove the property. A package of the same release that is restored as a package gets its conclusion from the
  embedded-SBOM merge instead (see the design of `EmbeddedSbomMerger`).
- The version of a project reference is the one that a published-project entry names, else the one of the restore data
  unless it is the unset `0.0.0`, else the lower bound of the range that the nuspec declares for it (a sibling project
  of the same release), else, for a published project, the version of the subject (decision D48). The feed of a package
  is a `repository_url` qualifier of its package URL only when it is an `https` address that is not nuget.org (any
  nuget.org host is the default source), without credentials, query and fragment.
- The subject depends on its direct nodes (looking through projects that are not listed) and contains the bundled
  projects; every node depends on its recorded children with the scope that the classifier gave the child; a recorded
  component that nothing reaches hangs off the subject.
- Every binary that no node or owner claims and that is not an assembly of the project is handed to the caller as
  unattributed (`UnattributedBinaries`), which reports it as SBM3016 after the decoration unless a `files` glob of a
  decoration component or override moved it to a component (decision D48). A static
  library (decision D39) belongs to the subject when it lies in the `lib/` folder of a package; a folder does not report
  static libraries at all.
- A license that the resolver could not resolve for a component is not reported here: the stage records it
  (`UnresolvedLicenses`, the component key and the package id) and the generator reports it after the decoration, as
  SBM3004 for a component that ships and SBM3045 for one that does not, by the scope that the decoration left (decision
  D50); the subject is recorded the same way, and a component to which the decoration gave a declared or a concluded
  license expression is not reported (decision D51). `AddUnresolvedLicense` records one.
- A bundled project (published in the same release or internal) that owns its assembly gets the hashes of that assembly
  (decisions D51 and D67): the payload holds one `.dll` of it, by the exact file name of one of its assembly names, or
  several identical copies (the same assembly in the folder of each target framework of a tool). `AddBinaryHashes`
  selects the entry and `CarryAssemblyHashes` copies every hash of the entry (SHA-1, SHA-256 and SHA-512), sets the file
  name and the classification of the assembly and the property `sbommark:hashSource=payload`; a published project keeps
  the file name and classification of its `.nupkg` when it has no hash. Satellite assemblies, documentation, symbols and
  the apphost are never the deployable form. Copies that differ give the component no hash, so SBM7208 stays for it. An
  internal project also gets the generic purl. A published-project setting names a project by its project name or any of
  its aliases.
- `RecordBuiltStatements` (internal; the stage calls it for each included bundled project after the relationships exist,
  and the folder engine calls it for the first-party projects of its deps files) records the statements that the build
  makes about a project that owns at least one payload file (decision D67): the dependencies `complete` when the
  component came as complete from the restore graph, and the contents `complete`, each with the targets that the
  component has at that moment (the contents with the files too), in `Component.Carried` with `CountsFiles` and
  `FromBuild`; the component starts as `unknown`. The statements are not applied here:
  `EmbeddedSbomMerger.ApplyCarried` decides them once on the final graph (see *EmbeddedSbomMerger Design*). A packable
  sibling, a project without a payload file, a third-party package and a component that has a statement already get
  none.

**RunPostClassificationDetectors** and **CombinePlugins**: Run the detectors that merge into the model (the embedded
SBOMs, decision D32) with the components of the nodes and the operation that adds an edge once, and join the components
of the plugin detectors to the model (see *DetectorCombiner Design*).

**AddEdge** and **ReportUnresolvedVersions**: Add a relationship once; report the components that have neither a version
nor a version range (SBM3017).

#### Error Handling

The stage throws nothing of its own. Findings are diagnostics: SBM3016, SBM3017 and the findings of the classifier
(SBM3013, SBM3039 and SBM3052); the unresolved licenses become SBM3004 or SBM3045 in the generator.

#### Dependencies

- **DependencyClassifier** — the classification, and the nodes that it completes.
- **DetectorCombiner** — the plugin detections.
- **LicenseResolver**, **PackageMetadataResolver** and **PackageUrl** — licenses, the metadata of a package folder, and
  the package URLs.
- **DecorationEngine** — the names that keep a build-only package.
- **DiagnosticList** (Api) — receives SBM3016 and SBM3017.

#### Callers

- **GenerationEngine** and **FolderEngine** — each reads its subject, runs its detectors and calls the stage.
