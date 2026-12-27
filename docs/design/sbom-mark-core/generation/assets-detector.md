### AssetsDetector

![Generation Structure](GenerationView.svg)

#### Purpose

`AssetsDetector` is the standard detector `project-assets` (decision D31): the first standard detector, which is the
restore graph logic that the generation engine had before detectors existed. Its single responsibility is to read the
bound `project.assets.json` files and build the dependency graph with the package metadata of the trusted package
folders, including the project references of the packaged project (decisions D20 and D28).

The unit is in `AssetsDetector.cs`. The move behind the detector contract changes nothing in the graph: the golden files
of the release before detectors, compared without the provenance property, prove it.

#### Data Model

`AssetsDetector` is a `sealed class` that implements `IDetector`; it is stateless. It records its results in the
`DetectionState`: the nodes of the restore graph (`DependencyNode`, which has the set `Detectors` that names the
detectors that found it), the names of the own assemblies and the first assets file.

#### Key Methods

**Detect**: Reads the bound assets files.

- *Parameters*: `DetectionState state`.
- *Postconditions*: the graph holds the union over the bindings; each node has the detector `project-assets`.

For each binding that has target frameworks, the file is read with `AssetsFile.Read` (SBM3001 when it is missing or
not supported). For a folder or an installer (`DetectionState.InferTargetFramework`, decision D45) a binding without a
target framework is read too, and stands for the only target of the file that has the runtime identifier of the
binding (`AssetsFile.SingleFramework`; SBM3002 when there is none or several). The package folders that may be read
are chosen with `PackageFolderTrust` (SBM3021). For each target
framework, `FindTarget` finds the target (SBM3002 when the file has none), and each entry of the target except the
subject itself becomes or updates a node: its key is the lowercase id and the normalized version, its frameworks and
assembly names accumulate, its children are the dependencies that the same target holds, and its package metadata is
resolved from the trusted folders (SBM3003 when missing). A node is *direct* when the packaged project references it:
a package that the framework lists, or, when the file has no direct information, a package that nothing else depends
on; a project that the restore data names, or that nothing else depends on. A package that the framework lists is also
marked as added by the SDK (`AutoReferenced`, when `ImplicitPackages` lists it) or as referenced by the project itself
(`ExplicitReference`), per bound target, which the classifier uses to leave out the implicit packages on request
(decision D75). A project reference adds the names of its
output assemblies to the own assemblies.

The file of a bundled project (`Bundled`, decision D47) gets a node of the project, which owns `{name}.dll`,
`{name}.exe` and the apphost under every name of `BundledProjectNames`: the project name of the restore data (the
package id of a packable project), the name of its project file (`ProjectPath`) and the `AssemblyName` that the project
file sets, which is read from the file of that name in the folder above the `obj` folder of the assets file (never from
the recorded path, which is untrusted; only a plain `AssemblyName` element of a file of at most 1 MiB, with a name made
of letters, digits, `.`, `_`, `-` and `+`). Those names are the aliases of the node (decision D51).

The assets file is untrusted data (decision D46), so before a package entry is resolved `IsSafeEntry` checks it: the
name must be a package id (ASCII letters and digits, `.`, `_` and `-`), the version a package version, and the path of
the library, when it has one, exactly `id/version` (without regard to case, the version normalized), so it has no
separator other than the one, is not rooted and has no `..` segment. An entry that fails is kept in the graph without
package metadata and reported as SBM3003 ("the id, version or path in the assets file is not valid"), and so is an entry
whose resolved folder holds a nuspec that names another id or another version ("the nuspec of the package folder names
another package or version"), so a crafted path cannot make the run attribute another folder of the package cache to a
package.

#### Error Handling

The same diagnostics as before the move: SBM3001, SBM3002, SBM3003 and SBM3021 are reported through the state; a file
that cannot be read is skipped and reported, and the engine throws the collected errors after the detectors ran. SBM3003
also reports an entry whose id, version or path is not valid, or whose nuspec names another package (decision D46).

#### Dependencies

- **AssetsFile**, **PackageMetadataResolver** and **PackageFolderTrust** — the reading of the assets file, of the
  package metadata and the choice of the package folders.
- **DependencyNode** (see *DependencyClassifier Design*) — the node that it creates.
- **DiagnosticList** (Api) — receives the findings.

#### Callers

- **DetectorSelection** — creates it as the standard detector; **GenerationEngine** runs it.
