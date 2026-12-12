### PackagesConfigDetector

![Generation Structure](GenerationView.svg)

#### Purpose

`PackagesConfigDetector` is the standard detector `packages-config` (decisions D33 and D35). Its single responsibility
is to turn the `packages.config` files that the caller names, and the packages that a restore installed for them, into
the nodes of the dependency graph, for a package, a folder or an installer.

The unit is in `PackagesConfigDetector.cs` with two helpers: `PackagesConfigFile.cs` (the reader of the file) and
`PackagesFolderLocator.cs` (the folder of the installed packages and its trust boundary).

#### Data Model

`PackagesConfigDetector` is a `sealed class` that implements `IDetector`; it is stateless, and a private `Run` object
holds the state of one run: the nodes by package id, the folder and framework of each node that it created, the queue of
nodes whose dependencies are still to be read, and the names of the folders of a packages folder.

`PackagesConfigFile` is an immutable list of `PackagesConfigEntry` (id, version text, target framework, development
dependency, user installed). `PackagesFolderLocator` is a static class with `Locate`, `Boundary` and `IsInside`.

#### Key Methods

**Detect**: Reads each named file once (a path that repeats counts once) and walks the packages.

For each file `PackagesConfigFile.Read` gives the entries and `PackagesFolderLocator.Locate` the packages folder; the
entries are direct when the file has no `userInstalled="true"` entry, else when they have it. For each entry the folder
of the package is found, and its nuspec, the files that it holds and the SHA-512 of the retained package make the node;
the listing is one bounded walk of the package folder (at most 50 000 files and 32 levels deep, the files at the root
included), and a listing that a limit cuts short is SBM3036 and makes the package Unknown. A listed package whose folder
is missing is a node with the listed version, no content and unknown completeness (SBM3003). A node ships by
declaration when it is direct and not a development dependency; a
development dependency is an entry or a nuspec that says so. The first entry of a package sets the flags; later
entries of the same package can only make it ship.

The queue then reads the dependencies of each node from its nuspec, whichever detector made the node and for every
target framework of its entries (the groups of the frameworks are united, each package id once). **SelectDependencies**
takes, for one framework: the groups whose framework
name equals that of the entry (with `native`, `native0.0` and `native,Version=v0.0` as one name), else the dependencies
outside any group, else all groups (SBM3038); an entry without a framework takes the only group. For each dependency:
a package that is listed (or was found already) is the child, with SBM3014 when its version is outside the range; else
the installed folders `{id}.{version}` and `{id}` are searched for the lowest version that the range allows, and a
package that is found becomes a node that is not direct and is read in turn; else a node without a version records the
range (SBM3003). A node whose nuspec was read completely is Complete; a missing folder, a combined group or an
unresolved dependency makes it Unknown.

**FindFolder**: The folder of a listed package is `{id}.{version}` (with the version as written, then normalized), then
`{id}`, accepted only when its nuspec has the listed version (SBM3037 otherwise), each matched exactly and then without
regard to case.

**PackagesConfigFile.Read**: Reads a file of at most 4 MiB with DTD processing prohibited and no resolver. The limit is
enforced on the bytes of the opened stream (one byte more is read), not on a size that was looked at before the open
(decision D46). A missing,
too large or malformed file, an entry without a valid id or version, and an id that repeats with another version (the
first wins) are SBM3036. A file that was not read, or that had a skipped entry, is not evidence: the detector sets
`DetectionState.ListEvidenceComplete` to false, and the engines then leave the dependencies of the subject Unknown
(the engines count every recorded package, also one that the options leave out of the output).

**PackagesFolderLocator.Locate**: The folder that the caller names, which is trusted because it is named (SBM3036 when
it does not exist), else the first existing of: the `repositoryPath` of the nearest `nuget.config` (read only up to the
repository boundary, at most 1 MiB, bounded on the opened stream), the `packages` folder of the nearest folder with a
solution, the `packages` folder beside the
file, and the one beside its folder. A candidate outside the repository (the nearest ancestor with `.git`, else the
nearest with a solution, else the parent of the folder of the file) is refused with SBM3021. The containment is decided
by physical identity (`PathIdentity.IsContained`, decision D46), not by the text of the path: a candidate whose path is
inside the repository but that is, or lies below, a link or junction that leads out of it is refused, and on
`netstandard2.0`, which cannot resolve a link, a link anywhere below the boundary is refused. The folder that is used is
reported (SBM3040).

#### Error Handling

All findings are diagnostics: SBM3003, SBM3014, SBM3021, SBM3036, SBM3037, SBM3038 and SBM3040. Nothing throws: a file
or a folder that cannot be read is a package that is not found. All reads of the packages folder go through
`ConfinedFiles`, rooted at the packages folder, so a link cannot lead out of it (decision D12).

#### Dependencies

- **ConfinedFiles**, **PackageMetadataResolver** and **PackageFolderTrust** — the confined reads, the metadata of a
  package folder and the comparison of paths.
- **NuspecInfo** (see *PackageMetadataResolver Design*) — the dependency groups; **AssetsFile** — the normalization of
  framework names; **NuGetVersion** — parsing, ordering and the range test.
- **DependencyNode** (see *DependencyClassifier Design*) — the node that it creates.
- **DiagnosticList** (Api) — receives its diagnostics.

#### Callers

- **DetectorSelection** — creates it as the standard detector; **GenerationEngine** and **FolderEngine** run it.
