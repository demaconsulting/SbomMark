### SbomGenerator

![Api Structure](ApiView.svg)

#### Purpose

`SbomGenerator` is the public entry point of generation. Its single responsibility is to take the generator inputs as
plain data, run the Generation subsystem, and return the generated `SbomDocument` with the warnings and information of
the run, so that the MSBuild extension, the tool and other embedding tools call one generator without sharing
build-engine types.

The unit is in `SbomGenerator.cs`. It is documented together with the public data types that carry its inputs and
result, which are in the root namespace `DemaConsulting.SbomMark`: `SbomGenerationOptions`, `SbomAssetsBinding` and
`SbomGenerationResult` (the generator), and `SbomReportOptions` (with `SbomReportGrouping` and `SbomReportDependencies`)
and `SbomNoticesOptions` (the report methods of `SbomDocument`, see *SbomDocument Design*).

#### Data Model

**SbomGenerator**: `public static class`, stateless and thread-safe.

**SbomGenerationOptions**: `public sealed class` whose members are `init`-only; the package identity always comes from
the nuspec inside the package [D10], so there is no name or version member.

- `PackagePath`: `string?` — the produced `.nupkg`; required unless `PayloadDirectory` is set.
- `PayloadDirectory`: `string?` — a folder of files to describe instead of a package (PR 9); `SubjectName` and
  `SubjectVersion`: `string?` — the name and the version of the subject of a folder, which are required with it. See
  *Folder generation* in the Generation design.
- `SubjectKind`: `string?` — `library` (the default), `application`, `framework`, `container`, `file` or `other`, in any
  letter case. It is a string because the neutral component kind is internal; the enumeration `SbomComponentKind` of
  the design sketch is not added.
- `Supplier`, `Author`, `AuthorUrl`, `AuthorEmail`, `ManufacturerUrl`: `string?` — the supplier of the subject and the
  BSI SBOM creator and subject creator values; each defaults from the nuspec as the Generation design describes.
- `Assets`: `IReadOnlyList<SbomAssetsBinding>` — at least one is required.
- `PublishedProjects`: `IReadOnlyList<string>` — the package ids of the projects published in the same release
  (decision D28): a bundled project reference with one of these ids keeps its real `pkg:nuget` identity, and any other
  bundled project is a first-party component without a NuGet purl.
- `IncludeBuildDependencies`: `bool`, default true [D6].
- `ConcludeFromDeclared`: `bool`, default false [D23].
- `Timestamp`: `string?` — an ISO 8601 date or time, or epoch seconds; `DeterministicTimestamp`: `string?` — the value
  of NuGet's property, used when `Timestamp` is not set; `true` and `false` are ignored [D7].
- `NamespaceBase`: `string?` and `RandomIdentity`: `bool` [D8].

The options carry no MSI, decoration or conformance members yet; later pull requests add them.

**SbomAssetsBinding**: `public sealed class` — `Path` (the assets file), `TargetFrameworks` (the target frameworks of
the file that the package is built for, for example `net10.0`) and `RuntimeIdentifier` (or null). A binding without
target frameworks is an error (SBM3002) [D20].

**SbomGenerationResult**: `public sealed class` with an internal constructor — `Document` (the generated
`SbomDocument`) and `Diagnostics` (the warnings and information, ordered by code). Errors are thrown, not returned.

**SbomReportOptions**: `public sealed class` — `Depth` (1 to 6, default 1), `Title`, `GroupBy` (`SbomReportGrouping`:
none, license or supplier), `ThirdPartyOnly`, `Dependencies` (`SbomReportDependencies`: direct, the default, or all) and
`IncludeBuildDependencies` (default false). **SbomNoticesOptions**: `Depth` and `Title`.

Invariants: the types hold data only, no MSBuild type and no model type appears in them, and they are tracked in
`PublicAPI.Unshipped.txt` [D15].

#### Key Methods

**Generate**: Generates the SBOM of a NuGet package.

- *Parameters*: `SbomGenerationOptions options`.
- *Returns*: `SbomGenerationResult`.
- *Preconditions*: `options` is not null.
- *Postconditions*: The document is in canonical order and has no source format; identical options and an identical
  timestamp give a byte-identical document when it is saved.

The method calls `GenerationEngine.Run` and wraps the model in an `SbomDocument` with no load diagnostics.

#### Error Handling

- A null `options` throws `ArgumentNullException`; an unknown `SubjectKind` throws `ArgumentException`.
- A missing or invalid input throws `SbomException` with the error diagnostics SBM3001, SBM3002, SBM3007, SBM3009,
  SBM3011 or SBM3012 (see *Api Design* for the catalog).
- Any other exception, including I/O errors, is wrapped as `SbomException` with SBM9001 and the original exception as
  inner exception; `SbomException` and `ArgumentException` pass through unchanged.

#### Dependencies

- **GenerationEngine** — the pipeline (see *GenerationEngine Design*).
- **SbomDocument** — the wrapper of the generated model (see *SbomDocument Design*).
- **SbomDiagnostic** — `SbomException`, the diagnostics and the catalog.

#### Callers

- **External callers** — the `generate` command of SbomMarkTool (see *GenerateCommand Design*), the MSBuild extension
  through the tool, and other embedding tools.
- **Tests** — the Generation and Api subsystem tests call `Generate` with fixture packages.
