### SbomGenerator

![Api Structure](ApiView.svg)

#### Purpose

`SbomGenerator` is the public entry point of generation. Its single responsibility is to take the generator inputs as
plain data, run the Generation subsystem for a package or for a folder (including the administrative image or payload
of an MSI), apply the decoration, evaluate the conformance profiles, and return the generated `SbomDocument` with the
warnings and information of the run, so that the MSBuild extension, the tool and other embedding tools call one
generator without sharing build-engine types.

The unit is in `SbomGenerator.cs`. It is documented together with the public data types that carry its inputs and
result, which are in the root namespace `DemaConsulting.SbomMark`: `SbomGenerationOptions`, `SbomAssetsBinding`,
`SbomInstallerEvidence` (in `SbomInstallerEvidence.cs`) and `SbomGenerationResult` (the generator), the plugin interface
`ISbomDetector` with its `SbomDetectionContext`, `SbomDetection` and `SbomDetectedComponent` (see *Plugin interface*),
and `SbomReportOptions` (with `SbomReportGrouping` and `SbomReportDependencies`) and `SbomNoticesOptions` (the report
methods of `SbomDocument`, see *SbomDocument Design*). The embedding class `NupkgSbom` and its options
`SbomEmbedOptions` and `SbomExtractOptions` are the unit `NupkgSbom` (see *NupkgSbom Design*).

#### Data Model

**SbomGenerator**: `public static class`, stateless and thread-safe.

**SbomGenerationOptions**: `public sealed class` whose members are `init`-only; the package identity always comes from
the nuspec inside the package [D10], so there is no name or version member. Every list member (`Assets`,
`PackageFolders`, `PackagesConfigs`, `AssemblyNames`, `PublishedProjects`, `Detectors`, `DetectorPlugins`,
`Decorations`, `InputSboms`, `LicenseConclusions`, `ProjectLicenses`, `Waivers` and `ConformanceProfiles`, and
`SbomAssetsBinding.TargetFrameworks`) copies the list that it is given into a read-only collection when it is set, so a
later change of the caller's list has no effect on a run, and a null list throws `ArgumentNullException` (D61). The
property types stay `IReadOnlyList<T>`, so every initializer still compiles. The elements are not copied; they are
immutable or init-only data.

- `PackagePath`: `string?` — the produced `.nupkg`; required unless `PayloadDirectory` is set.
- `PayloadDirectory`: `string?` — a folder of files to describe instead of a package; `SubjectName` and
  `SubjectVersion`: `string?` — the name and the version of the subject of a folder, which are required with it. See
  *Folder generation* in the Generation design.
- `SubjectLicense`, `SubjectPurl` and `SubjectUrl`: `string?` — the license (an SPDX license expression), the package
  URL and the home page (an absolute http or https URL) of the subject of a folder or an MSI, which have no nuspec to
  state them; an invalid value is SBM3051, a decoration override of the license outranks `SubjectLicense`, and a package
  ignores all three [D74].
- `InstallerEvidence`: `SbomInstallerEvidence` — what `PayloadDirectory` stands for when it describes a Windows
  Installer (MSI) package: `InstalledBytes` (the administrative image of the MSI, whose file hashes are those of the
  installed bytes), `PayloadFolder` (the payload that is bound into an installer that is not built yet, SBM3023) or
  `FallbackFolder` (a payload that stands in for an administrative image that could not be made, SBM3022). The default
  `None` is a plain folder, and any other value is an `ArgumentException`. An installer gives the SBOM the identity of
  an MSI [D8] and labels the evidence in its creation context.
- `ExpectedName` and `ExpectedVersion`: `string?` — the identity that the caller expects; they are cross-checked against
  the nuspec only (a different value gives SBM5003) and the nuspec wins [D10].
- `SubjectKind`: `string?` — `library` (the default for a package whose nuspec does not declare the package type
  `DotnetTool`; the nuspec of such a tool makes it `application`, decision D76), `application`, `framework`,
  `container`, `file` or `other`, in any
  letter case; a value that is set always wins. It is a string because the neutral component kind is internal; the
  enumeration `SbomComponentKind` of
  the design sketch is not added.
- `Supplier`, `Author`, `AuthorUrl`, `AuthorEmail`, `ManufacturerUrl`: `string?` — the supplier of the subject and the
  BSI SBOM creator and subject creator values; each defaults from the nuspec as the Generation design describes.
- `Assets`: `IReadOnlyList<SbomAssetsBinding>` — the restore evidence of a package; without one the restore graph is
  skipped and the nuspec or a packages list gives the dependencies (decision D34).
- `PackagesConfigs` and `PackagesDirectory`: `IReadOnlyList<string>` and `string?` — the `packages.config` files that
  list the packages of the subject and the folder that holds them (decisions D33 and D35); for a package, a folder and
  an installer alike. A file is the evidence for the `packages-config` detector and is never discovered; a folder that
  is not named is found inside the repository of the file.
- `PackageFolders` and `TrustAssetsPackageFolders`: the package folders of the NuGet configuration of the build, which
  are the only folders read for package files, and the opt-in that trusts the folders that the assets file names (see
  *PackageFolderTrust Design*).
- `AssemblyNames`: `IReadOnlyList<string>` — the output assembly names of the packaged project, so that its own binaries
  are not reported as unattributed (SBM3016).
- `PublishedProjects`: `IReadOnlyList<string>` — the names of the projects published in the same release (decision
  D28): a package id or, for a bundled project, also the name of its project file or its assembly name (decision D51); a
  bundled project reference with one of these names keeps its real `pkg:nuget` identity, and any other bundled
  project is a first-party component with a `pkg:generic` purl and no NuGet purl (decision D51). An entry is an id or
  `id=version`; without a version the project has the version of its restore data unless that is `0.0.0` (a restore that
  ran before the version was set), and then the version of the package (decision D47).
- `Detectors`: `IReadOnlyList<string>` — the names of the detectors that find the dependencies (decision D31); empty
  runs the standard detectors whose evidence exists (`project-assets`, `packages-config`, `nuspec`, `embedded-sbom` and
  `input-sbom`) and every plugin, a list runs exactly the named detectors, an unknown name is SBM3024, and a named
  detector that cannot apply is ignored with SBM3028. `DetectorPlugins`: `IReadOnlyList<ISbomDetector>` — the plugins
  that a library user adds. They apply to a package, a folder and an installer. The tool (`--detector`) and the MSBuild
  extension (`SbomMarkDetectors`) set `Detectors` and never load a plugin, because decision D31 leaves the loading of
  third-party detectors open and this step adds no assembly loading.
- `IncludeBuildDependencies`: `bool`, default true [D6].
- `ExcludedPackages`: `IReadOnlyList<string>` — the ids of packages that are left out of the SBOM when they do not ship
  (compared without regard to letter case; a snapshot, a null list is an `ArgumentNullException`).
  `ExcludeImplicitPackages`: `bool`, default false — leaves out the packages that the SDK adds to the project and what
  only they bring. A package that ships is kept and the warning SBM3052 names it; a name that no package has is ignored
  [D75].
- `ConcludeFromDeclared`: `bool`, default false [D23].
- `LicenseConclusions`: `IReadOnlyList<SbomLicenseConclusion>` — the reviewed license conclusions of single packages
  (decisions D54 and D55), each with `PackageId`, an optional `Version` (a version, which is exactly that version, or a
  NuGet version range), an optional `Declared` license (the SPDX expression that the package declared when it was
  reviewed, a guard), an SPDX `License` and a `Reason`. They are validated
  before anything is read (SBM3048) and applied by `LicenseResolver.ApplyConclusions` after the engine and before the
  decoration, with the provenance `review`. The precedence of the concluded license is a decoration, then a reviewed
  conclusion, then the license URL table, then `ConcludeFromDeclared`, then none.
- `ProjectLicenses`: `IReadOnlyList<SbomProjectLicense>` — the licenses of the projects of the same build that the
  subject references (decision D68), each with a `Name`, an optional `Alias` and exactly one of a `License` (an SPDX
  expression) and a `LicenseFile`. A project that is published in the same release (a package dependency, or a bundled
  project of `PublishedProjects`) has the license that its entry states, and NOASSERTION with SBM3004 when it has none,
  never the license of the subject; an internal project that is published nowhere else keeps the license of the
  subject. An entry that is null, has no name or states neither or both of the license and the file is an
  `ArgumentException` (see `LicenseResolver.ValidateProjectLicenses`). An entry that states the `Decorations` of its
  project also lets the conclusion of the project reach the SBOM (below).
- `Timestamp`: `string?` — an ISO 8601 date or time, or epoch seconds; `DeterministicTimestamp`: `string?` — the value
  of NuGet's property, used when `Timestamp` is not set; `true` and `false` are ignored [D7].
- `NamespaceBase`: `string?` and `RandomIdentity`: `bool` [D8].
- `Decoration`: `SbomDecoration?` — the decoration that `Generate` applies to the generated document before it is
  canonicalized, or null for none (see *DecorationEngine Design*). `Decorations`: `IReadOnlyList<SbomDecoration>` — more
  decorations that are applied in order after it (decisions D37 and D43); a component id that two of them declare is
  SBM4006.
- `InputSboms`: `IReadOnlyList<SbomInputSbom>` — the SBOMs of other tools that are merged by the detector `input-sbom`,
  each with a path, the role of its root and a scope (decisions D38 and D43). An entry that cannot be used is SBM3041.
- `ConformanceProfiles`: `IReadOnlyList<string>` — the conformance profiles that are evaluated on the finished document
  (`bsi-tr-03183-2` by default); the findings are returned as warnings (see *RuleEngine Design*).
- `Waivers`: `IReadOnlyList<SbomWaiver>` — the conformance waivers of the run (decision D82), a snapshot like the other
  lists (a null list throws `ArgumentNullException` when it is set); the default is none. `--waive` and the MSBuild
  item `SbomMarkWaive` set it. They are validated before anything is read and recorded on the components after the
  decorations (below). A decoration can state the same waivers in its `waivers` list.

**SbomAssetsBinding**: `public sealed class` — `Path` (the assets file), `TargetFrameworks` (the target frameworks of
the file that the package is built for, for example `net10.0`), `RuntimeIdentifier` (or null) and `Bundled` (default
`false`; `true` when the file is the restore data of a project whose output the package bundles, decision D47). A
binding without target frameworks is an error (SBM3002) [D20].

**SbomLicenseConclusion**: `public sealed class` with `init`-only members — `PackageId` (compared ignoring letter case),
`Version` (null or empty for every version; compared as a NuGet version), `License` (an SPDX expression, not
`NOASSERTION`, `NONE` or a `LicenseRef-`) and `Reason` (required; line breaks and runs of white space become one space).
It holds data only and is tracked in `PublicAPI.Unshipped.txt` [D54].

**SbomWaiver**: `public sealed class` with `init`-only members, parallel to `SbomLicenseConclusion` (decision D82) —
`Rule` (the code of a component-level conformance rule, for example `SBM7001`), `Component` (`subject`, the local id of
a decoration component, `purl:` and a package URL, which names one component by its full package URL, or a name that
exactly one component has, compared ignoring letter case; this is the package id of a NuGet package; a package URL
without qualifiers and subpath, or a name, that several components match is SBM4009), `Reason` (required; line breaks
and runs of white space become one
space), and the optional `ReviewedBy` and `Until` (the last day, `yyyy-MM-dd`, UTC, inclusive). It holds data only and
is tracked in `PublicAPI.Unshipped.txt`. `SbomCheckOptions.Waivers` takes the same type.

**SbomWaivedFinding**: `public sealed class` with an internal constructor and getters only (decision D82) — a
conformance finding that a waiver accepts: `Code`, `Severity` (the severity that the finding would have had),
`Message` (the title of the code), `Clause` (or null), `Component` (the name of the component), `Reason`, and
`ReviewedBy` and `Until` (or null). It is not an `SbomDiagnostic`: a diagnostic has one fixed severity per code, and
every consumer counts diagnostics. It is tracked in `PublicAPI.Unshipped.txt`.

**SbomRecordedWaiver**: `public sealed class` with an internal constructor and getters only (decision D82) — a waiver
that an SBOM records and that the caller did not apply: `Rule`, `Component` (the name of the component), `Reason`, and
`ReviewedBy` and `Until` (or null, the date as recorded). It is shown by `SbomCheckResult.RecordedWaivers` and changes
no finding. It is tracked in `PublicAPI.Unshipped.txt`.

**SbomProjectLicense**: `public sealed class` with `init`-only members — `Name` (the package id or project name,
compared ignoring letter case), `Alias` (another name of the project, or null), `License` (an SPDX expression) and
`LicenseFile` (the path of a license file, at most four megabytes of UTF-8 text). Exactly one of the last two is set. It
holds data only and is tracked in `PublicAPI.Unshipped.txt` [D68]. `Decorations` (`IReadOnlyList<SbomDecoration>`,
default empty, a snapshot like the lists of the options: a null list throws `ArgumentNullException` when it is set, and
a null element is an `ArgumentException` when the SBOM is generated; added in 0.1.6, additive) holds the decorations of
the project itself, loaded by the caller with the variables of the project (`SbomDecoration.LoadVariables` and
`SbomDecoration.Load(path, variables)`). The generator reads only the overrides that name the project and set
`concluded-license`, and the text of the `LicenseRef-` of that conclusion that a component of the same decoration
supplies, and carries the conclusion with the provenance of a decoration and the component property
`sbommark:concludedSource=sibling-decoration`; a project that declares no license carries no conclusion, and a
`LicenseRef-` without a known text is not carried, silently [D68].

**SbomInstallerEvidence**: `public enum` — `None` (0), `InstalledBytes` (1), `PayloadFolder` (2) and `FallbackFolder`
(3); see `InstallerEvidence` above. Its members are tracked in `PublicAPI.Unshipped.txt`.

**SbomGenerationResult**: `public sealed class` with an internal constructor — `Document` (the generated
`SbomDocument`), `Diagnostics` (the warnings and information, ordered by code) and `Conformance` (decision D80). Errors
are thrown, not returned. The diagnostics include one conformance warning per failed rule of the profiles. `Conformance`
is an `SbomConformanceSummary` (never null): `Profiles` (one `SbomProfileResult` for each profile, in the order of
`ConformanceProfiles`, with `Profile`, `Findings` ordered by code, and the counts `Errors` and `Warnings` of the
findings, the upstream warnings SBM7308 included in `Warnings`, and `Waived`, the `SbomWaivedFinding` list of the
findings that waivers accept, ordered by code and then by component name, which is not counted in `Errors` and
`Warnings`; `Findings` holds the warnings SBM7312 and SBM7313 of stale and expired waivers) and `Notes` (SBM7307 and
SBM7310, which belong to no profile), and `RecordedWaivers`, the `SbomRecordedWaiver` list of the waivers that the
document records and the run did not apply, which is empty for a generation (it applies every waiver that it records;
decision D82); the first two are empty when `ConformanceProfiles` is empty. The findings are the same
`SbomDiagnostic` objects that `Diagnostics` holds, so that the content and the order of `Diagnostics` are those of
earlier versions and a caller can write one line for each profile without deriving the profile from a code (the upstream
findings carry SBM7308 to SBM7310 whatever the rule). The two types are immutable and have internal constructors; their
members are tracked in `PublicAPI.Unshipped.txt`.

**SbomReportOptions**: `public sealed class` — `Depth` (1 to 6, default 1), `Title`, `GroupBy` (`SbomReportGrouping`:
none, license or supplier; a grouped table leaves out the grouped-by column, decision D66), `ThirdPartyOnly`,
`Dependencies` (`SbomReportDependencies`: direct, the default, or all) and `IncludeBuildDependencies` (default false)
and `IncludePurl` (default false, decision D64). **SbomNoticesOptions**: `Depth` and `Title`.

**Plugin interface** (decision D31, PR 12): the public surface for detector plugins is kept to one interface and three
data types, plus the two options above.

- `ISbomDetector` — `string Name { get; }` (the name that components record and the selection names; letters, digits,
  `.`, `_` and `-`, not the name of a standard detector, unique ignoring letter case) and
  `SbomDetection Detect(SbomDetectionContext context)`.
- `SbomDetectionContext` — `init`-only `Options` (the `SbomGenerationOptions` of the run), `SubjectName`,
  `SubjectVersion` and `SubjectPurl` of the package that is described.
- `SbomDetection` — `Components` (`IReadOnlyList<SbomDetectedComponent>`) and `Warnings` (`IReadOnlyList<string>`, each
  reported as SBM3025 naming the detector).
- `SbomDetectedComponent` — `Purl` (the identity, required), `Name`, `Version`, `License` (an SPDX expression),
  `Supplier`, `Description`, `Homepage`, `Direct` (default true: the package depends on it) and `DependsOn` (the package
  URLs of the components it depends on). A plugin reports runtime dependencies; scope, classification and payload
  attribution are not available to it. The combination rules are in *DetectorCombiner Design*.

The context and the detection types are classes with `init`-only members, like the options, so that a plugin can be
tested without the generator. No model type appears in them: the components are the data that the plugin knows, and
`DetectorCombiner` turns them into the internal model. The interface is documented with an example in the XML
documentation of `ISbomDetector`.

Invariants: the types hold data only, no MSBuild type and no model type appears in them, and they are tracked in
`PublicAPI.Unshipped.txt` [D15].

#### Key Methods

**Generate**: Generates the SBOM of a NuGet package, or of a folder when `PayloadDirectory` is set.

- *Parameters*: `SbomGenerationOptions options`.
- *Returns*: `SbomGenerationResult`.
- *Preconditions*: `options` is not null.
- *Postconditions*: The document is in canonical order and has no source format; identical options and an identical
  timestamp give a byte-identical document when it is saved.

The method first validates `LicenseConclusions` with `LicenseResolver.ValidateConclusions` (SBM3048 before any input is
read), `Waivers` with `WaiverEngine.ValidateOptions` (SBM4009 and SBM4006 before any input is read, decision D82) and
`ProjectLicenses` with `LicenseResolver.ValidateProjectLicenses` (an `ArgumentException`; decision D68), then calls
`GenerationEngine.Run` for a package or `FolderEngine.Run` for a folder or an installer, applies the reviewed
conclusions with `LicenseResolver.ApplyConclusions` (the warnings SBM3046, SBM3047 and SBM3049 join the diagnostics in
code order; decisions D54 and D55), applies the decoration with `DecorationEngine.ApplyAll` for `Decoration` and
`Decorations` (step 11 of the pipeline, before the model is canonicalized; the package of `PackagePath`, or the payload
folder, is the source of the files that `license-text-file` and `copyright-file` name, decision D77; the waivers of the
decorations are recorded and collected as the waivers that the run applies), applies and records the waivers of the
options on the components with `WaiverEngine.ApplyOptions` (after the decorations, so that a waiver can name a component
that a decoration added; SBM4005, SBM4006 or SBM4009 for a component that is not found, a waiver that clashes with one
of a decoration, or a name or package URL that several components match), decides the completeness statements that
embedded SBOMs made about their packages, and the statements that the build makes about its bundled first-party projects
(decision D67), on the final graph with `EmbeddedSbomMerger.ApplyCarried` (decision D63: after the plugins and the
decorations, so that a decoration that adds an edge or states the completeness is respected), reports the components
that remain `upstream-asserted` in SBM3050 from that same final model with `EmbeddedSbomMerger.ReportUpstreamAsserted`
(decision D69), wraps the model in an `SbomDocument` with no load diagnostics, and evaluates `ConformanceProfiles` on
the document with `RuleEngine.EvaluateForGenerationDetailed` (with `ConformanceIncludeExcluded`, decision D54: by
default the components that do not ship are skipped and one SBM7307 information reports them, and with
`UpstreamConformance`, decision D69: the findings that only an upstream SBOM causes are SBM7308 warnings by default,
SBM7309 errors or one SBM7310 information, and with the waivers that the run applied (those of its decorations and its
options, and nothing that a component records from another source), decision D82: a waived finding leaves the finding
and is listed as waived, a stale waiver is SBM7312 and an expired one SBM7313, compared with the timestamp of the
document); the decoration warnings and the conformance warnings are added to the diagnostics, and the conformance
findings are grouped by profile into `SbomGenerationResult.Conformance` (decision D80).

#### Error Handling

- A null `options` throws `ArgumentNullException`; an unknown `SubjectKind`, or an invalid entry of `ProjectLicenses`
  (null, without a name, with neither or both of a license and a license file, or with a null decoration), throws
  `ArgumentException`.
- A missing or invalid input throws `SbomException` with the error diagnostics SBM3001, SBM3002, SBM3007, SBM3009,
  SBM3011 or SBM3012, SBM3024 or SBM3026 for a detector that cannot be used or that fails, SBM3041 for an input SBOM
  that cannot be used, SBM3048 for an invalid reviewed license conclusion (all of them in one exception), SBM4005,
  SBM4006, SBM4009, SBM4011 or SBM4012 when a decoration or a waiver cannot be applied, or SBM7306 for an unknown
  conformance profile (see *Api Design* for the catalog). An unknown `SubjectKind` or `InstallerEvidence` is an
  `ArgumentException`.
- Any other exception, including I/O errors, is wrapped as `SbomException` with SBM9001 and the original exception as
  inner exception; `SbomException` and `ArgumentException` pass through unchanged.

#### Dependencies

- **GenerationEngine** — the pipeline of a package (see *GenerationEngine Design*).
- **FolderEngine** — the pipeline of a folder, with or without installer evidence (see *FolderEngine Design*).
- **DecorationEngine** — applies the decoration of the options (see *DecorationEngine Design*).
- **EmbeddedSbomMerger** — `ApplyCarried` decides the completeness that embedded SBOMs stated (see *EmbeddedSbomMerger
  Design*).
- **RuleEngine** — evaluates the conformance profiles (see *RuleEngine Design*).
- **WaiverEngine** — `ValidateOptions` and `ApplyOptions` for the waivers of the options (see *WaiverEngine Design*).
- **SbomDocument** — the wrapper of the generated model (see *SbomDocument Design*).
- **SbomDiagnostic** — `SbomException`, the diagnostics and the catalog.

#### Callers

- **External callers** — the `generate` command of SbomMarkTool (see *GenerateCommand Design*), the MSBuild extension
  through the tool, and other embedding tools.
- **Tests** — the Generation and Api subsystem tests call `Generate` with fixture packages.
