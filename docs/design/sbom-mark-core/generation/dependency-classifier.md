### DependencyClassifier

![Generation Structure](GenerationView.svg)

#### Purpose

`DependencyClassifier` classifies every package and project of the restore graph from evidence and assigns the payload
files to the dependencies that contain them (decisions D6 and D28). Its single responsibility is to answer, for each
node of the graph: does it ship, with which scope, which payload files belong to it, and is it recorded in the SBOM.

The unit is in `DependencyClassifier.cs`, which also holds the enumeration `ProjectRole`, the classes `DependencyNode`
and the records `BuildOnlyPolicy` (which build-only packages stay) and `ExclusionPolicy` (which packages the caller
leaves out, decision D75).

#### Data Model

**ProjectRole**: `enum` — what a project reference becomes: `None` (a package), `Packable` (its id is in the nuspec
dependencies, so NuGet turns it into a package dependency), `BundledPublished` (its assembly is in the payload and its
id is published in the same release), `BundledInternal` (its assembly is in the payload and it is not published) and
`Unlisted` (no payload file belongs to it).

**DependencyNode**: `sealed class` — one package or project of the graph, created by the engine from the assets files
and completed here: `Key` (lowercase id and normalized version), `Id`, `Version` (normalized), `Library` (the
`AssetsLibrary`), `IsProject`, `CompilesContent`, `AssemblyNames` (the assembly file names of a project), `Frameworks`
(the target frameworks of the bindings that use it), `Children` (the keys of the nodes that it depends on), `Direct`
(the packaged project references it directly), `AutoReferenced` and `ExplicitReference` (a restore framework lists it as
a direct dependency that the SDK adds, or that the project references itself; decision D75), `Metadata` (the package
folder data, or null), and the results `Role`,
`Scope` (`DependencyScope`: runtime, build or development), `Embedded` (compiled in as source), `Files` (the payload
files that belong to it), `MatchedFiles` (the package files that matched them), `Included` (recorded in the SBOM), and
the members that the detectors of package lists use (decision D35): `ShipsByDeclaration` (a direct entry that is not a
development dependency flows like a nuspec dependency), `DevelopmentDependency`, `Unresolved` with `UnresolvedRange` (a
dependency that no package folder holds: a component without a version) and the results `Linkage` and `LinkageBasis`
(decision D36).

The nodes are mutable while the run builds them and are never shared between runs. The classifier is stateless and
thread-safe.

#### Key Methods

**Classify**: Classifies the nodes.

- *Parameters*: `SortedDictionary<string, DependencyNode> nodes`; `PayloadContent payload`; `ISet<string> declaredIds` —
  the package ids that the nuspec declares; `ISet<string> publishedProjects` — the package ids published in the same
  release; `BuildOnlyPolicy policy` — which build-only packages stay in the SBOM; `DiagnosticList diagnostics` —
  receives SBM3013, SBM3039 and SBM3052; `FileAccessReport? access`; `ExclusionPolicy? exclusions` — the package ids
  that the caller names and whether to leave out the implicit packages (none by default).
- *Returns*: `void`; the nodes carry the result.
- *Preconditions*: The nodes hold the graph of all bindings.
- *Postconditions*: Every node has a scope, a role (projects), its payload files and its inclusion.

The evidence order for a package is:

1. **Declared**: a package that the nuspec declares as a dependency, or that a package list marks as shipping
   (`ShipsByDeclaration`), and everything reachable from it in the graph, flows to consumers and is Runtime.
2. **Bundled**: a payload file that is byte-identical (SHA-256, after a prefilter on the file name) to a file of the
   package folder belongs to the package; the package is Runtime and the payload file moves under the package, so the
   package *contains* the file. When several packages hold an identical file the owner is chosen by decision D48: a
   package that is a development dependency (its nuspec says so) never owns a file; then the package whose file has
   the path of the payload file (the end of the payload path, at a folder boundary), so the file below
   `runtimes/osx-x64/native` is the one of the package of that identifier; then a package that the nuspec declares; then
   the package nearest to the packaged project in the graph; then the node key. A file that is not a binary is the
   package's only when the paths agree or the package owns a binary in the same payload folder (the documentation or
   symbol file of an assembly), so an icon or a license that two packages share stays with the subject. A development
   dependency that owns no file is classified by the later rules (build or development), and the detector of the
   embedded SBOMs does not read its SBOM.
3. **Embedded source**: a package with content files that have the build action `Compile` is Runtime and is marked as
   embedded source (property `sbommark:linkage=embedded-source`).
4. **Build-only**: every other package is build-only. It has the Development scope when its own evidence marks it as a
   development dependency, the Build scope when it brings `build/`, `buildTransitive/`, `analyzers/` or `tools/` assets
   and the Development scope otherwise. It is recorded only when the `BuildOnlyPolicy` keeps it (the caller wants build
   dependencies, or a decoration names the package); otherwise it is left out and its id is named in one SBM3013
   diagnostic.

**Exclusion** (decision D75). The caller can name packages (`ExclusionPolicy.Ids`, compared without regard to letter
case) and ask to leave out the implicit framework packages (`ExcludeImplicit`). Both apply only to a package that is
build-only by the evidence above: such a package is not recorded, even when a decoration names it, and its id is named
in the same SBM3013 diagnostic. A named package that ships (rules 1 to 3) is kept and its id is named in one SBM3052
warning (sorted, one diagnostic); a name that no package of the graph has is ignored. The implicit packages are the
closure of the nodes that a restore framework lists as `autoReferenced` and no restore framework lists as a reference of
the project itself (`AutoReferenced` and not `ExplicitReference`), minus everything that the other direct packages and
projects reach (`Direct` or `ExplicitReference`, the closure over `Children`), so a package that a build tool of the
project also needs stays. The automatic case reports no SBM3052, because the caller did not name a package.

A package that ships also gets its **linkage** (decision D36; see decision D42 for the exact rules): `dynamic` with the
basis `payload` when a shared library of a native folder matches a payload file; without a payload match `static` for a
static library (`.lib` or `.a`) below `lib/native`, and `embedded-source` for headers and nothing compiled, both with
the basis `package-content`. A managed assembly in the payload gets no linkage. One information (SBM3039) counts the
packages whose linkage was inferred.

For a project reference, a payload file with the file name of one of its assemblies (from the `compile` and `runtime`
entries of the assets target, or, for a bundled project of an assets file bound with `Bundled`, `name.dll`, `name.exe`
and `name`) that is a binary belongs to the project, together with the files next to it that are named after the
assembly (`.deps.json`, `.runtimeconfig.json`, `.runtimeconfig.dev.json`, `.xml`, `.pdb`, `.dll.config`, `.exe.config`;
the exact stem plus the suffix, decision D53) and the satellite assemblies of a `.dll` of the project
(`{stem}.resources.dll` in a culture folder directly below a folder that holds the claimed assembly, decision D67; a
file of that name at the root, beside the assembly, in an unrelated folder or deeper is not claimed; they are the
project's own outputs, never its hash). The
role is `Packable` when its id is in the nuspec dependencies, `Unlisted` when it has no payload file (it is then not
recorded, and its dependencies are treated as direct dependencies of the subject), and otherwise `BundledPublished` when
its id is in `publishedProjects` and `BundledInternal` when it is not (decision D28); a bundled project is also
published when one of its aliases (the name of its project file, its assembly name) is in `publishedProjects` (decision
D51). A package file is matched to a payload file by hash except for a non-binary file at the root of the payload, which
is the subject's own (decision D47).

Each payload file is claimed by at most one node, in the order of the node keys.

#### Error Handling

- The unit only reports SBM3013 (information, one per left-out package id, sorted), SBM3039 (information, the
  packages whose linkage was inferred) and SBM3052 (warning, one diagnostic that names the packages that the exclusion
  list names and that ship). It throws nothing for bad evidence: a package whose folder is missing has no
  files to match and is classified by the other rules.
- An unreadable file of a package folder propagates as an I/O exception, which `SbomGenerator.Generate` wraps as
  SBM9001.

#### Dependencies

- **PayloadReader** — `PayloadContent` and `PayloadEntry`.
- **ContentSniffer** — `ContentClass.IsBinary` of the payload entries.
- **AssetsFile** — `AssetsLibrary`.
- **PackageMetadataResolver** — `PackageMetadata`, with the `PackageFolder` of the package.
- **ConfinedFiles** — the confined read of a package file (the file name comes from the untrusted assets file; a refused
  file is not attributed) and the `FileAccessReport`.
- **ContentHashes** and **SbomModel** — the hashes and `DependencyScope`.
- **.NET BCL** — `SHA256`.

#### Callers

- **GenerationEngine** — builds the nodes, calls `Classify` once per run, and then builds the components and
  relationships from the result.
