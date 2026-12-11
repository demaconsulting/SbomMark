### NuspecDetector

![Generation Structure](GenerationView.svg)

#### Purpose

`NuspecDetector` is the standard detector `nuspec` (decision D34). Its single responsibility is to turn the dependencies
that the nuspec of the package declares into the nodes of the dependency graph, for a package that has no restore
evidence (a package that was packed by hand, for example with `nuget pack` of a handwritten nuspec).

The unit is in `NuspecDetector.cs`.

#### Data Model

`NuspecDetector` is a `sealed class` that implements `IDetector`; it is stateless. It reads the nuspec of the subject
from `DetectionState.Nuspec` and records its results in the same state as the restore graph: a `DependencyNode` for each
declared package that a trusted package folder holds, with the detector `nuspec`, the direct flag, the package metadata
(and so the folder, from which the embedded SBOM is read later), the SHA-512 of the package file that NuGet keeps in
`{id}.{version}.nupkg.sha512`, and the dependency completeness Unknown (`DependencyNode.DependencyCompleteness`).

#### Key Methods

**Detect**: Reads the declared dependencies.

- *Parameters*: `DetectionState state`, whose `Nuspec` the engine has set.
- *Postconditions*: each declared dependency that a trusted package folder holds is a node; the information SBM3035 is
  reported when no assets file was read.

For each dependency of the nuspec (all dependency groups, each id once, as `NuspecInfo.Dependencies` has them):

1. A package that the restore graph already lists (any version) is left to the graph.
2. `LowestPresent` finds the version folder (below).
3. `PackageMetadataResolver.Resolve` reads the metadata of that folder; a dependency that no trusted folder holds, or
   whose folder cannot be read, gives SBM3003 with the id and the range, and no node: the engine then records the
   existing component without a version, with the property `sbommark:versionRange` (step 5 of the engine pipeline).
4. The node key is the lowercase id and the normalized version, so the same package from two sources is one node.

**LowestPresent**: Finds the lowest version that is present and allowed.

- *Parameters*: the trusted folders, the package id, the version range text (or null) and the file access report.
- *Returns*: the folder and the name of the version folder, or null.

NuGet resolves a dependency range to its lowest applicable version, so the detector lists the folders
`{folder}/{lowercase id}/*` of each trusted folder (`ConfinedFiles.ListDirectories`), keeps those whose name is a NuGet
version that `NuGetVersion.Satisfies` allows, and takes the lowest by NuGet's precedence order (a pre-release is below
its stable version). When the same version is in two folders, the first folder wins. An id that holds a character other
than a letter, a digit, `.`, `_` or `-` is not a NuGet package id and is never looked up, because it would name a path.

#### Error Handling

All findings are diagnostics: SBM3003 (warning) for a declared dependency that no folder holds, and SBM3035
(information) that the dependencies come from the nuspec alone. Nothing throws: a folder that cannot be listed or read
is a folder that does not hold the package. The package folders are the trusted ones
(`PackageFolderTrust.TrustedFolders`), read through the confined reads (decision D12).

#### Dependencies

- **ConfinedFiles** — `ListDirectories` and the confined reads of the metadata and the package hash.
- **PackageMetadataResolver** and **PackageFolderTrust** — the metadata of a package folder and the trusted folders.
- **NuGetVersion** (see *AssetsFile Design*) — parsing, ordering and the range test.
- **DependencyNode** (see *DependencyClassifier Design*) — the node that it creates.
- **DiagnosticList** (Api) — receives SBM3003 and SBM3035.

#### Callers

- **DetectorSelection** — creates it as the standard detector; **GenerationEngine** runs it.
