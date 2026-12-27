### AssetsFile

![Generation Structure](GenerationView.svg)

#### Purpose

`AssetsFile` reads a `project.assets.json` file (the restore data of a project) into plain data for generation. Its
single responsibility is to expose the libraries, the targets with their dependencies and assemblies, the direct
dependencies and project references per target framework, and the package folders, so that the engine can build the
dependency graph without touching JSON.

The unit is in `AssetsFile.cs`, which also holds the records `AssetsLibrary` and `AssetsTargetEntry`. The design planned
the name `AssetsFileReader`; the unit is named `AssetsFile` because the class holds the parsed file and exposes it, and
the reading is its static method `Read`. The helper `NuGetVersion` (in `NuGetVersion.cs`) belongs to this unit: it
parses and compares NuGet versions and version ranges for the engine's graph and nuspec checks.

#### Data Model

**AssetsLibrary**: `sealed record` — one entry of `libraries`: `Name`, `Version` (as written), `IsProject` (type
`project`), `Sha512` (base64 of the package file, or null), `Path` (the package folder path `id/version`, or null) and
`Files` (the package-relative file paths, without directory entries).

**AssetsTargetEntry**: `sealed record` — one library as one target uses it: `Name`, `Version`, `IsProject`,
`Dependencies` (the dependency ids with their ranges), `AssemblyFiles` (the `compile` and `runtime` assembly paths) and
`CompilesContent` (true when a content file has the build action `Compile`).

**AssetsFile**: `sealed class` — the parsed file:

- `Version`: `int` — the file format version, 3 or 4.
- `ProjectName`: `string?` — `project.restore.projectName`, which is the package id for a packable project.
- `ProjectPath`: `string?` — `project.restore.projectPath`, whose file name is the name of the project file (decision
  D51).
- `PackageFolders`: `List<string>` — the package folders that hold the restored packages.
- `Libraries`: `Dictionary<string, AssetsLibrary>` — by `name/version`, case-insensitive.
- Private tables: the targets by raw key (`net10.0` or `net10.0/win-x64`), and the direct packages, the implicit
  packages (`autoReferenced`) and the direct project references per framework alias.

**NuGetVersion**: `sealed class` — a NuGet version of up to four numeric parts, release labels and build metadata.
The normalized form has three numeric parts (a fourth only when it is not zero), keeps the release labels and drops the
build metadata (decision D27).

Invariants: the file is read once by `Read` into plain data, so nothing refers to the JSON document afterwards and the
object is immutable after `Read`. `NuGetVersion` is immutable and thread-safe.

#### Key Methods

**Read**: Reads an assets file.

- *Parameters*: `string path`; `DiagnosticList diagnostics` — receives SBM3001; `long maxBytes` (default 128 MiB,
  `MaxBytes`).
- *Returns*: `AssetsFile?` — the parsed file, or null after SBM3001.
- *Preconditions*: None.
- *Postconditions*: The file is read completely and not changed.

The path is chosen by the caller (decision D45), so the read is bounded (decision D46): the opened stream is read for
at most one byte more than `maxBytes` (a size looked at before the open could change), and a file above the limit is
SBM3001. The method reports SBM3001 for a file that does not exist, cannot be read (an input or output failure, access
denied, a folder in place of the file), is above the limit, is not valid JSON, or whose `version` is not 3 or 4 or that
has no `targets`. It then reads `libraries`, `targets`, the `project` section (the restore project name, the direct
project references of each framework, the direct package dependencies of each framework) and `packageFolders`.

**FindTarget**: Finds a target by framework and optional runtime identifier.

- *Parameters*: `string framework` (long or short form); `string? runtimeIdentifier`.
- *Returns*: `IReadOnlyList<AssetsTargetEntry>?` — the target entries, or null when the file has no such target.

The framework is compared in its short form, so `.NETCoreApp,Version=v8.0` and `net8.0` find the same target.

**DirectPackages** and **DirectProjects**: Return the ids of the packages and the names of the projects that the
packaged project references directly for a framework (an empty list when the file has no information).

**ImplicitPackages**: Returns the ids of the direct packages that the restore data marks `autoReferenced: true` for a
framework: the packages that the SDK adds to the project (`NETStandard.Library` of a `netstandard2.0` project; the
package that it depends on, `Microsoft.NETCore.Platforms`, is no direct dependency and has no mark). The result is a
subset of `DirectPackages`; a mark that is not the JSON `true` is no mark (decision D75).

**NormalizeFramework**: Converts a long target framework name to its short folder form (`netstandard2.0`, `net48`,
`net8.0`, `netcoreapp3.1`), and lowercases a name that is already short. The native framework has one name
(decision D39): `native`, `native0.0` (a nuspec group) and `native,Version=v0.0` (an assets target) all become `native`,
and a name that only starts with `native` (`natively`) is not changed.

**NuGetVersion.TryParse, Normalize, CompareTo and Satisfies**: Parse a version (false for text that is not a version),
render the normalized form (text that is not a version is returned trimmed), compare in NuGet's precedence order (a
stable version is above its pre-releases, numeric labels compare numerically, as digit strings of any length without
leading zeros, and before alphanumeric ones) and test a
version against a range. `Satisfies` supports the plain minimum form (`1.0`) and the bracket forms; a floating or
unparsable range counts as satisfied, because the check only exists to detect a stale restore.

#### Error Handling

- A missing, malformed or unsupported file is reported as the error SBM3001 and `Read` returns null; the engine stops
  after the restore step.
- A `JsonException` is caught and reported with its message; an input or output failure while the file is read (access
  denied, a sharing violation, a folder in place of the file) is SBM3001 too and never escapes (decision D46).
- A property of an unexpected JSON type is treated as absent, so a restore file of another tool version degrades to
  less information rather than an exception.
- A library key of `libraries` or of a target that is not `name/version` (no slash, or a name or a version that is
  empty or white space) and a dependency whose id is empty or white space throw `FormatException`, which is reported as
  a malformed file (SBM3001): NuGet never writes them, and no component or package URL can be built from them (decision
  D73).

#### Dependencies

- **.NET BCL** — `System.Text.Json` (`JsonDocument`), `FileStream` and `CultureInfo`.
- **BoundedReader** (see *ConfinedFiles Design*) — the read of at most the limit plus one byte.
- **DiagnosticList** — the aggregation of diagnostics (see *SbomDiagnostic Design*).

#### Callers

- **GenerationEngine** — reads each bound assets file and calls `FindTarget`, `DirectPackages` and `DirectProjects`; it
  uses `NuGetVersion` for the normalized identity of every component and for the range check against the nuspec.
- **PackageMetadataResolver** — uses the `AssetsLibrary` of a package to find its folder.
- **DependencyClassifier** — uses the `Files` of a library.
