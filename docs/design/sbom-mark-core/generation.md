## Generation

![Generation Structure](GenerationView.svg)

### Overview

The `Generation` subsystem builds a neutral SBOM model for a NuGet package from three inputs: the produced `.nupkg`
file, the restore data (assets files) of the project that built it, and the local package folders that the assets
files name. It never uses the network: all metadata comes from files that are already on the machine. It hashes the
payload, reads the package's own nuspec, builds the dependency graph, resolves licenses, suppliers and manufacturers,
classifies dependencies by shipping evidence, fills the BSI TR-03183-2 fields that can be derived, and returns the
neutral model, which the *Api* subsystem wraps in an `SbomDocument`. The later *Decoration* and *Conformance*
subsystems finish the document.

The subsystem holds twenty units, each with its own design document: `PayloadReader`, `ContentSniffer`, `AssetsFile`,
`PackageMetadataResolver`, `ConfinedFiles`, `PackageFolderTrust`, `LicenseResolver`, `DependencyClassifier`,
`DependencyGraphStage`, `GenerationEngine`, `FolderEngine`, `DepsFile`, `DetectorSelection`, `AssetsDetector`,
`NuspecDetector`, `PackagesConfigDetector` (with its helpers `PackagesConfigFile` and `PackagesFolderLocator`),
`DetectorCombiner`, `EmbeddedSbomDetector`, `EmbeddedSbomMerger` and `InputSbomDetector`.
The design planned the unit `AssetsFileReader`; it is named `AssetsFile` (see *AssetsFile Design*), and its helper
`NuGetVersion` is documented there. The helpers `NuspecInfo` (see *PackageMetadataResolver Design*) and
`GenerationProperties` (see *GenerationEngine Design*) are documented with the units that use them. Generation covers a
`.nupkg` artifact (`GenerationEngine`) and a folder of files such as a publish folder (`FolderEngine`, with `DepsFile`,
PR 9; see *Folder generation*); MSI generation is the folder engine with installer evidence (PR 10). Decoration and
conformance are applied to the generated document by `SbomGenerator` for both.

Dependency detection is an extension point (decision D31, PR 12): the restore graph (steps 3 and 4 below) is the
standard detector `project-assets`, the SBOMs that dependency packages carry are merged beneath the dependencies by the
standard detector `embedded-sbom` (decision D32, PR 13), a package without an assets file gets its dependencies from its
own nuspec by the standard detector `nuspec` (decision D34, PR 14a), the SBOMs that the caller names are merged with the
role of their root by the standard detector `input-sbom` (decisions D38 and D43, PR 14c), and plugins that library users
supply add components and edges that `DetectorCombiner` combines into the model (see *Detectors*).

The subsystem implements decisions D5 (licenses), D6 (dependency classification), D7 (timestamp), D8 (identity), D10
(identity authority), D11 (supplier and manufacturer), D12 (payload paths), D20 (input authority and completeness), D22
(BSI fields), D23 (concluded license), D25 (notice texts), D27 (identifier normalization) and D28 (project references).
The subsystem is tested through fixtures that build a `.nupkg`, a package cache and a `project.assets.json` in a
temporary folder (see *Generation Verification*).

### Interfaces

**SbomGenerator.Generate**: Builds an SBOM for an artifact.

- *Type*: In-process .NET static method of the public API (see *Api Design*).
- *Role*: Provider.
- *Contract*: Accepts an `SbomGenerationOptions` and returns an `SbomGenerationResult` holding the generated
  `SbomDocument` and the diagnostics (warnings and information, and the aggregated conformance findings of
  `ConformanceProfiles`, see *Conformance Design*).
- *Constraints*: A missing, unbound or invalid input is an error diagnostic; *Api Design* defines how errors surface
  (an `SbomException` carrying the diagnostics). Identical inputs and an identical timestamp give a byte-identical
  document.

**SbomGenerationOptions**: The caller inputs of a generation run (see *SbomGenerator Design*).

- *Type*: Public .NET options class; members are `init`-only and no method has optional parameters.
- *Role*: Consumer (the subsystem reads it).
- *Contract*: The members are:
  - `PackagePath`: the `.nupkg`; the identity comes from its nuspec [D10];
  - `PayloadDirectory`, `SubjectName` and `SubjectVersion`: a folder of files to describe instead of a package, with the
    name and version of its subject (see *Folder generation*);
  - `SubjectLicense`, `SubjectPurl` and `SubjectUrl`: the license, package URL and home page of the subject of a folder
    or an MSI [D74];
  - `SubjectKind`: the kind of the subject as a string (`library` by default; `application` for a package whose nuspec
    declares the package type `DotnetTool`; a value that is set always wins) [D76];
  - `Supplier`, `Author`, `AuthorUrl`, `AuthorEmail`, `ManufacturerUrl`: the supplier and the BSI SBOM creator and
    subject creator values;
  - `Assets`: a list of `SbomAssetsBinding` (an assets file, its target frameworks, an optional runtime identifier and
    whether it is the restore data of a bundled project [D47]);
  - `PackagesConfigs` and `PackagesDirectory`: the `packages.config` files that list the packages of the subject and
    the folder that holds them, for a package, a folder and an installer alike [D33, D35];
  - `InputSboms`: a list of `SbomInputSbom` (a file, the role of its root and a scope) that the `input-sbom` detector
    merges, for a package, a folder and an installer alike [D38, D43];
  - `Decoration` and `Decorations`: the decorations that `SbomGenerator` applies in order [D37, D43];
  - `PublishedProjects`: the package ids of the projects published in the same release, each optionally `id=version`
    [D28, D47];
  - `IncludeBuildDependencies` (default `true`) and `ConcludeFromDeclared` [D6, D23];
  - `ExcludedPackages` (package ids, compared without regard to case) and `ExcludeImplicitPackages` (default `false`):
    packages that are left out of the SBOM when they do not ship [D75];
  - `LicenseConclusions`: the reviewed license conclusions of single packages, applied after the engine and before the
    decoration [D54];
  - `Timestamp` and `DeterministicTimestamp`: strings, see *Timestamp*;
  - `NamespaceBase` (a string) and `RandomIdentity` [D8].
- *Constraints*: `InstallerEvidence` (PR 10) marks a folder as an MSI. `Decoration` (an
  `SbomDecoration`, PR 6) is applied by `SbomGenerator` as step 11, and `ConformanceProfiles`
  (PR 8) names the profiles that are evaluated on the result. Unknown or missing
  required values give the SBM3xxx diagnostics listed below, and an unknown subject kind is an
  `ArgumentException`. `PackagePath` and `PayloadDirectory` are exclusive.

**Diagnostics emitted**: The codes that the subsystem reports. The Api subsystem's Diagnostic Catalog holds the
complete catalog.

- *Errors*: SBM3001 (assets file missing or unsupported), SBM3002 (binding missing, or the target framework or runtime
  identifier is not in the file), SBM3007 (payload source missing), SBM3009 (invalid timestamp), SBM3011 (invalid
  namespace base, including a query or fragment), SBM3012 (unsafe or case-colliding payload path), SBM3041 (an input
  SBOM or its role is not valid, or the file could not be read) and SBM3048 (a reviewed license conclusion is not
  valid; thrown before the engine runs).
- *Warnings*: SBM3003 (package not in the local package folders), SBM3004 (license unresolved, for a component that
  ships), SBM3006 (supplier missing or equal to the package id or the assets project name), SBM3008 (payload empty),
  SBM3010 (subject license not declared), SBM3014 (assets graph does not match the packed nuspec), SBM3015 (license file
  text not found), SBM3016 (a shipped binary cannot be attributed to a component), SBM3017 (a component has no
  resolvable version), SBM3019 (a `*.deps.json` file of a folder cannot be read), SBM3020 (links in a folder were not
  followed), SBM3021 (a package folder that only the assets file names is not trusted and was skipped), SBM3022
  (installer evidence that is not the installed bytes), SBM3028 (a named detector cannot apply and was ignored), SBM3029
  (an SBOM of a dependency is not valid or too large), SBM3030 (an SBOM of a dependency does not describe it), SBM3032
  (the format reader warned while reading it), SBM3036 (a `packages.config` file or the folder of its packages could not
  be used completely), SBM3037 (the folder of a package holds another version than the file lists), SBM3046 (a reviewed
  license conclusion names a version or version range that the graph does not resolve and was not applied), SBM3047 (a
  reviewed conclusion names a package that is not in the graph), SBM3049 (a reviewed conclusion whose declared
  license the package no longer declares was not applied) and SBM3052 (a package that the exclusion list names ships, so
  it was kept).
- *Information*: SBM3005 (license mapped from a known URL), SBM3045 (license unresolved, for a build-only or development
  component), SBM3013 (build-only packages left out because `IncludeBuildDependencies` is off, or because the exclusion
  list or `ExcludeImplicitPackages` names them, names listed), SBM3031
  (components of the SBOMs of dependencies left out, counted apart: the build-only ones, and the ones that no edge of
  the SBOM reaches from its root), SBM3050 (components that only such an SBOM lists were kept and labeled
  `upstream-asserted`, decision D69), SBM3033 (reader information, or data of such an SBOM that is not merged), SBM3018
  (package folders read with reduced file-access guarantees because their file system is not classified as local),
  SBM3038 (the groups of a nuspec were combined), SBM3039 (linkage was inferred), SBM3040 (the packages folder that was
  read) and SBM3042 (an input SBOM was merged), SBM3043 (a single-file bundle without an assets file) and SBM3044 (an
  invalid entry of the published projects, an error).

**Model consumption**: The subsystem produces the internal model described in *Model Design*.

- *Type*: In-process internal .NET calls.
- *Role*: Provider (the model) and consumer (the model types, purls, hashes and license values).
- *Contract*: The model it returns is complete but not canonicalized, has `Origin` set to `Generated`, and carries the
  artifact type and the identity choice; the `SbomDocument` that wraps it puts it in canonical order and derives the
  identity when it is saved [D8]. `SbomGenerator` applies the decoration of the options to the model it returns
  (PR 7); the call into *Conformance* is added with that subsystem.
- *Constraints*: The subsystem never uses the CycloneDX and SPDX JSON types; only the *Formats* subsystem does.

### Design

#### Detectors

Dependency detection is an extension point (decision D31). A **detector** turns one kind of evidence into components,
dependency edges and provenance. The engine selects the detectors (`DetectorSelection`), runs them in order after it has
read the payload, and combines their results; the classification of decision D6, licenses, suppliers and payload
attribution stay in the engine and work on the combined model.

- The standard detector is `project-assets` (`AssetsDetector`): the restore graph of the bound assets files, with the
  package metadata of the trusted package folders and the project references of the packaged project (decisions D20 and
  D28). It fills the dependency graph that the engine classifies. Its output is that of the release before detectors
  existed, plus the property `sbommark:detector` on each component that it found. It also runs for a folder or an
  installer when an assets file is named (decision D45): the restore graph adds the licenses, suppliers and scopes to
  the packages of the deps files, and is the only description of a single-file publish or of a native project.
- The standard detector `nuspec` (`NuspecDetector`, decision D34) is the fallback when there is no assets file, which
  is the case for a package that was packed by hand: the dependencies that the nuspec of the package declares become
  direct runtime dependencies at the lowest version that the trusted package folders hold and the range allows, so that
  their package folder, metadata and SBOM can be found. They have unknown completeness, as has the subject, because a
  nuspec lists what its author declared and not what the package holds (SBM3035).
- The standard detector `packages-config` (`PackagesConfigDetector`, decision D35) reads the `packages.config` files
  that the caller names, for a package, a folder or an installer (decision D33): the listed packages are found in the
  folder that a restore filled (`{id}.{version}` or the `{id}` that `nuget install -x` leaves), the edges are the
  dependencies of their nuspec files, which are walked into the folder also for packages that are installed but not
  listed, and a dependency that is not installed is a component without a version. Every entry is a direct dependency
  unless some entry was installed by a person. It never runs without a named file.
- The standard detector `embedded-sbom` (`EmbeddedSbomDetector` and `EmbeddedSbomMerger`, decision D32) runs after the
  dependencies are classified. For each dependency package that flows to a consumer and comes from a trusted package
  folder, it reads the SBOM in the `_manifest/` folder of the package (SbomMark's CycloneDX 1.6 and SPDX 2.3, then the
  SPDX 2.2 of Microsoft.Sbom.Targets, then any other `*.cdx.json` or `*.spdx.json` below `_manifest/`, decision D40; one
  per package, in that order), checks that it describes the package (the root, the package hash and the file hashes),
  and merges its runtime components beneath the dependency: the declared licenses are copied and the concluded licenses
  never, build-only components are left out (an upstream scope, or a nuspec dependency whose `include` and `exclude`
  leave no run-time asset; counted apart from the components that no edge reaches, SBM3031), a component that only the
  SBOM lists is kept and labeled `sbommark:delivery=upstream-asserted` (SBM3050), a component that states no supplier
  gets one from its authors (inferred, decision D69), the data that the build evidence has wins and a different value is
  reported (SBM3027, `sbommark:conflict`), and each component records the source (`sbommark:sourceSbom`: the format, the
  path and the stable identity of the document, no time, decision D63). What the SBOM states about the package itself is
  carried onto the dependency: its completeness (recorded by the merge and decided on the final graph, after the plugins
  and the decorations: a complete statement stays only while the graph adds nothing to what it called complete) and its
  supplier (`sbommark:supplierSource=embedded-sbom`). A malformed or mismatched SBOM is the warning SBM3029 or SBM3030
  and the generation falls back to the other detectors. It is on by default and changes nothing for a package that
  carries no SBOM.
- The standard detector `input-sbom` (`InputSbomDetector`, decisions D38 and D43) runs after `embedded-sbom` and merges
  the SBOMs that the caller names in `SbomGenerationOptions.InputSboms` (tool `--input-sbom`, MSBuild item
  `SbomMarkInputSbom`), with the role of the root: `contained` (a component that the subject contains, with its tree),
  `subject` (its components and edges are added under the subject), `depends-on`, `static-link`, `dynamic-link` (with
  the linkage `declared`) and `build-tool` (scope build). The merge is that of `EmbeddedSbomMerger` without the root
  check, because the role defines the root. Only a named file is read, with a size limit; one that cannot be used is the
  error SBM3041, not a fallback, and SBM3042 says what was merged.
- A plugin is an `ISbomDetector` that a library user passes in `SbomGenerationOptions.DetectorPlugins`. It returns
  components identified by package URL and the edges between them; `PluginDetector` runs it and hands the result to
  `DetectorCombiner`, which adds it to the model after the relationships of the restore graph are built.
- **Selection**: no names run the standard detectors whose evidence exists (the restore graph with an assets file, for a
  folder too, the
  `packages-config` detector with a named file, else for a package the `nuspec` detector, `embedded-sbom`, and
  `input-sbom` when SBOMs are named; the skipped restore graph is the information SBM3034) and every plugin;
  `SbomGenerationOptions.Detectors` (tool
  `--detector`, MSBuild `SbomMarkDetectors`) names exactly the detectors that run. A name that no detector has is the
  error SBM3024, so a typo does not silently find nothing. The tool and the MSBuild extension select standard detectors
  by name only: decision D31 leaves the loading of third-party detectors open, and this step adds no assembly loading,
  so plugins reach the generator through the API only. A folder or an installer runs the detectors through the same
  graph stage as a package (decisions D33 and D41; its `*.deps.json` reading is evidence of the same kind that can move
  behind the interface later); a named detector that cannot apply to it is ignored with SBM3028.
- **Combination** (decision D31, item 5): a component is identified by its canonical package URL. The data of the
  restore graph (read from the trusted package folders) wins over a plugin, and an earlier plugin wins over a later one;
  a gap is filled from the other detector, and a value that loses and differs is reported as the information SBM3027;
  nothing is overwritten silently. Edges are the union. A plugin component has unknown dependency completeness, the
  weakest claim (decision D20).
- **Provenance** (decision D31, item 6): each component records the detectors that produced it in the property
  `sbommark:detector`. A component property holds one value in both formats, so the value is the sorted detector names
  separated by commas (for example `project-assets,vendor-list`); it is a CycloneDX property and an SPDX `name=value`
  line like the other `sbommark:` properties. The subject is not produced by a detector and has none, and a component
  that the engine adds for an unmatched nuspec dependency (SBM3014) has none either.

#### Pipeline

`GenerationEngine` runs the following steps in order. Each step names the unit that does the work.

1. **Inputs** [D20]: the package (a `.nupkg`; for a folder see *Folder generation*), the assets files with their target
   framework
   and runtime identifier bindings, and the caller options. A missing or invalid package gives SBM3007, a missing or
   unsupported assets file gives SBM3001, and a binding without target frameworks, or with a target that the file does
   not hold, gives SBM3002. An invalid timestamp gives SBM3009 and an invalid namespace base SBM3011. These errors are
   thrown before any component is built.
2. **Payload** (`PayloadReader`) [D12]: enumerate the zip entries. The following are excluded, compared with
   `OrdinalIgnoreCase`: `[Content_Types].xml`, `_rels/**`, `package/**`, `.signature.p7s`, `_manifest/**` and
   directory entries (names that end in `/`). The `.nuspec` entry is part of the payload. Unsafe or case-colliding
   paths are rejected (SBM3012). Each entry is hashed with SHA-1, SHA-256 and SHA-512, and `ContentSniffer` sets the
   BSI classification from the first bytes of the entry. Then the `.nuspec` entry is read: id, version, authors,
   license, licenseUrl, description, copyright, projectUrl, repository and the dependency groups. DTD processing is
   prohibited.
3. **Restore graph** (the standard detector `AssetsDetector`, which reads with `AssetsFile`, assets file versions 3 and
   4, with System.Text.Json; see *Detectors*):
   - for each binding, the direct dependencies come from `project.frameworks[alias].dependencies`, and the transitive
     closure comes from `targets[tfm or tfm/rid]`;
   - the property `sbommark:targetFrameworks` records which bindings use each package;
   - NuGet ids are deduplicated case-insensitively, with NuGet-normalized versions [D27];
   - project references are classified by what happens to them (decision D28, see *Project references* below):
     packable ones that NuGet turns into package dependencies become `pkg:nuget/{id}@{built version}` components;
   - the graph is cross-checked against the nuspec dependency groups, and a mismatch gives SBM3014 and Unknown
     completeness for the unmatched dependency [D20].
4. **Package metadata** (`PackageMetadataResolver`):
   - the `{id}.nuspec` in the package folder supplies authors, license, licenseUrl, copyright, description, projectUrl
     and repository; a missing file gives SBM3003;
   - the `source` in `.nupkg.metadata` gives the distribution URL for nuget.org packages
     (`https://api.nuget.org/v3-flatcontainer/{lowerId}/{lowerVersion}/{lowerId}.{lowerVersion}.nupkg`); for other
     feeds there is no URL, and the purl gets a `repository_url` qualifier [D27];
   - the file name is `{lowerId}.{lowerVersion}.nupkg`;
   - the classification is archive and structured.
5. **License** (`LicenseResolver`) [D5, D23]:
   - an expression is the declared license (an invalid expression gives SBM1104);
   - a `licenses.nuget.org/{expr}` URL is the declared license;
   - another URL in the curated table is the concluded license, with the provenance `url-table` (reported as the
     information SBM3005);
   - an unknown URL gives `NOASSERTION` and is reported after the decoration, as SBM3004 for a component that ships and
     as the information SBM3045 for one that does not (by the scope that the decoration left, decision D50), and not at
     all for a component to which the decoration gave a license expression, the subject included (decision D51);
   - a license file is read, and its text is used with the identifier `LicenseRef-sbommark-{id}-{hash12}` (SBM3015
     when the file is missing);
   - for third-party packages, the concluded license is set only by a curated URL or by `ConcludeFromDeclared`
     (provenance `declared-copy`; a decoration will add a third basis in PR 7); the subject, and the first-party
     project components, which take the licenses of the subject, get concluded = declared, with the provenance
     `first-party`;
   - the reviewed conclusions of the caller are not part of this step: `SbomGenerator` applies them to the finished
     model after the engine and before the decoration (decision D54), so they replace what this step concluded, and
     a decoration replaces them.
6. **Supplier and manufacturer** [D11, D66]: the supplier is `Organization: {authors}` with `Source=Inferred`; the
   manufacturer is `{authors, projectUrl, else the repository url}`. The authors are the comma-separated names of the
   nuspec joined by a comma and a space (`NuspecInfo.NormalizeAuthors`); a supplier that a caller, a decoration or an
   embedded SBOM gives is not normalized.
7. **Classification** [D6] (`DependencyClassifier`): every restore-graph package is recorded and classified from
   evidence, in this order (see *DependencyClassifier Design*):
   - packages that the nuspec declares as dependencies, and everything reachable from them, flow to consumers and are
     Runtime;
   - bundled packages (an asset file's SHA-256 equals a payload file's SHA-256) are Runtime, and that payload file
     moves to *contains* from the package;
   - compiled-in packages (contentFiles with `buildAction: Compile`) are Runtime with the property
     `sbommark:linkage=embedded-source`;
   - a package that ships also gets its linkage (decision D36): `dynamic` when a shared library of a native folder
     matches a payload file (basis `payload`), else `static` for a static library below `lib/native` and
     `embedded-source` for headers and nothing compiled (basis `package-content`); SBM3039 counts the packages;
   - all others are build-time or development-only: they are recorded with Build scope when they bring build,
     buildTransitive, analyzers or tools assets, and with Development scope otherwise, when `IncludeBuildDependencies`
     is on, which is the default. When it is off, they are left out and named in one information diagnostic (SBM3013).
     The caller can also name packages (`ExcludedPackages`) and ask to leave out the implicit framework packages that
     the SDK adds (`ExcludeImplicitPackages`): a build-only package that is named, or that only the implicit packages
     bring, is left out and named in the same SBM3013, a named package that ships is kept with the warning SBM3052, and
     a name that no package has is ignored (decision D75). A decoration reclassifies a component (PR 7), and a
     decoration override that names a left-out package by purl (or by name with a `scope`), or a relationship that names
     it by `purl:`, keeps that package in the SBOM so that the decoration can promote it to shipped;
   - packages reached through project references are part of the same graph, so assemblies bundled through
     `ProjectReference`s are classified like any other package (the ApiMark 0.6.1 finding);
   - a project reference is a packable dependency when its id is in the nuspec dependencies, a bundled project when
     its assembly (from the `runtime` entries of the assets target) is in the payload, and is not listed when no
     payload file belongs to it; its dependencies are then treated as direct dependencies of the subject (see
     *Project references*);
   - whether a component is direct or transitive follows from the graph (the subject depends on it) and is not stored.
   The notice texts are collected by the engine: the text of each package's license file and of its `NOTICE` file, read
   offline from the package folder, are recorded with the component that the package redistributes, for the
   third-party notices (D25).
   **Payload attribution** [D6]: after the classification, every binary of the payload is mapped to a component: a
   bundled package that contains it, or the subject when it is one of the project's own assemblies (the assemblies of
   the packaged project and of its project references, including a custom `AssemblyName`, which the caller passes). A
   binary that is neither gives SBM3016 and stays under the subject. A static library (an `!<arch>` file named `.lib`
   or `.a`, decision D39) is attributed like a binary, except that one in the `lib/` folder of the package belongs to
   the subject without a warning, because that is where a native package keeps what it builds.
8. **Subject**:
   - the id and version come from the nuspec (the normalized version);
   - the kind comes from the caller;
   - the supplier is taken from the caller, else from the nuspec authors as a comma-and-space list [D66] (SBM3006 when
     it is missing or equals the
     assets project name or the package id);
   - the manufacturer URL is the caller's `ManufacturerUrl`, then projectUrl, then the repository url;
   - the declared license comes from the nuspec, and the concluded license has the provenance `first-party`;
   - the file name is the artifact name, and the classification is archive and structured;
   - the source repository is recorded, and the dependency and content completeness are Complete.
9. **Creation**: Organizations = [`{Author ?? supplier, url: AuthorUrl ?? projectUrl ?? repository, email:
   AuthorEmail}`]; Tools = [SbomMark]; Lifecycle Build; Context "Generated during dotnet pack from the produced package
   {file name}".
10. **Relationships**: *contains* (the subject to each payload file that no dependency owns, and a package to its
    bundled files) and *depends-on* along the classified graph.
11. **Result**: the model carries the artifact type, the namespace base, the identity choice and the timestamp, and
    the components without a resolvable version are reported (SBM3017). The `SbomDocument` that wraps the model puts
    it in canonical order, and derives the identity when it is saved (see *Identity*). `SbomGenerator` applies the
    decoration of the options (PR 6) to the model before the document wraps it, and adds its warnings to the returned
    diagnostics. The conformance profiles of `ConformanceProfiles` (PR 8) are then evaluated on the document with
    `RuleEngine.EvaluateForGeneration`, and the returned diagnostics are those of generation and decoration followed by
    one warning per failed rule.

**Offline guarantee**: The core library references no `System.Net` assembly, and generation reads only files (a system
test checks both), so a run needs no network access.

#### Project references

Decision D28 fixes how the references between the projects of one repository appear in the SBOM of each package.
`DependencyClassifier` classifies every project reference of the packaged project, and the SBOMs of the sibling
packages of one release agree with each other.

- **Packable project reference that NuGet turns into a package dependency** (library to library; its id is in the
  dependencies of the packed nuspec): a normal NuGet dependency component, `pkg:nuget/{id}@{built version}` with
  *depends-on* Runtime, with its transitive dependencies. The version is the version actually built against, even
  when the nuspec range is `>=`.
- **Bundled project reference** (a project whose assembly, taken from the `runtime` entries of the assets target, is in
  the payload, as in tool, MSBuild and MSI packages): a *contained* component (SPDX `CONTAINS`, CycloneDX nested
  component) with all its dependencies, marked as shipped. The caller names the projects that are published in the same
  release in the generation option `PublishedProjects`.
  - Published in the same release (its id is in `PublishedProjects`): its real identity,
    `pkg:nuget/{id}@{version}`, so that it matches that package's own SBOM. The version is that of the `id=version`
    entry, else that of the restore data unless that is the unset `0.0.0`, else the version of the package, because the
    projects of one release are built with one version (a CI restore runs before it is known) [D47]. The component
    also has the package file name and the archive classification, like any package, until it carries the hash of its
    assembly (see *Bundled projects state what the build knows* below).
  - Internal and never published: a first-party component with the supplier, manufacturer, license and source
    repository of the subject, the release (subject) version, **no NuGet purl** but the generic purl
    `pkg:generic/{name}@{version}` (its key), so that it is uniquely identified.
  - **Bundled projects state what the build knows** [D67]. A bundled project, published or internal, is the build's own
    and ships in this package, so it is described on the basis of the root: the SHA-1, SHA-256 and SHA-512 of its
    assembly (the one `.dll` of its exact name, or identical copies per target framework folder [D51]; none when the
    copies differ), under the file name and the classification of that assembly, with `sbommark:hashSource=payload`; and
    its dependencies (restore graph) and its contents (the files that the build attributed to it, which include its
    satellite assemblies) **complete**. The stage only records the statements; `ApplyCarried` decides them once on the
    final graph, with the rule of D63 (a decoration or plugin that adds an unlisted dependency, component or file drops
    the claim; a decoration that states the completeness wins) and writes `sbommark:completenessSource=build` when it
    applied one. A packable sibling, a project that ships nothing, a third-party package and the statements of an
    embedded SBOM are not touched. A folder or an installer does the same for the first-party projects of its deps
    files.
- **Bundled project without a reference in the restore graph** [D47]: a package that ships the output of another project
  (a tool under `tools/`) whose project reference only orders the build has no restore graph for it. An assets file
  bound with `SbomAssetsBinding.Bundled` is the restore data of that project: the project is added as a project node
  (its name and the restore version of the file) that the subject contains, with the assemblies `name.dll`, `name.exe`
  and `name` and the files that sit next to the assemblies it owns (`.deps.json`, `.runtimeconfig.json`,
  `.runtimeconfig.dev.json`, `.xml`, `.pdb`, `.dll.config`, `.exe.config`), and the packages and projects that it
  references directly hang beneath it, not beneath the subject. The rest of the file is read like any restore graph, so
  each package of it owns the shipped files that match its own files by hash. The file does not add the project name to
  the subject's own assembly names.
- **Root documents** [D47]: a payload file without a folder that is not a binary (icon, readme, notices) is the
  subject's own and is never attributed to a dependency by hash.
- **Unlisted project**: a project reference whose assembly is not in the payload is not listed as a component; its
  dependencies are treated as direct dependencies of the subject.
- **Provenance**: a first-party component carries the property `sbommark:provenance=built-from-source`.
- **Self-contained SBOMs**: each package's SBOM repeats its dependencies and never relies on a sibling SBOM. The same
  component has the same purl and `bom-ref` in every sibling SBOM, because both come from the canonical identity [D27].
- **Cross-links**: cross-links to sibling SBOMs (a CycloneDX BOM-Link external reference, an SPDX
  `externalDocumentRef`) are not planned any more: a referenced SBOM is merged, not linked [D32]. The sibling SBOMs
  of one release agree through identical purls and `bom-ref` values, which the deterministic identity [D8] and the
  canonical identifiers [D27] already provide, so the packages can be built in any order.
- **Edge cases**: projects with differing versions in one repository use the version of their own build. A bundled
  DLL whose target framework differs from the published package's set records the shipped framework in
  `sbommark:targetFrameworks`. An internal non-packable project is a first-party component only when it is bundled.
  The subject is never its own dependency, and a published or packable project whose built version is `0.0.0`
  (unresolved) is written without a version in its purl and reported as SBM3017, never as `0.0.0`.
- **Worked example**, the three packages of SbomMark:

  - *Core*: depends on SharpYaml and FileScope.
  - *Tool*: contains Core as `pkg:nuget/DemaConsulting.SbomMark@{version}` and the Core dependencies.
  - *MSBuild*: contains the Tool as `pkg:nuget/DemaConsulting.SbomMark.Tool@{version}`, Core and the Core dependencies.

#### Input authority

Each fact has one authoritative source [D20]:

- *Payload files, hashes and file names*: the produced artifact.
- *Subject id, version, declared license, description, project URL and repository*: the `.nuspec` inside the produced
  package. The legacy name and version properties of `Microsoft.Sbom.Targets` are only cross-checked by the MSBuild
  layer (SBM5003), and the nuspec wins [D10].
- *Dependency graph*: the assets files, each bound to explicit target frameworks and runtime identifiers. The
  project's own assets file binds to the project's target frameworks (and to the runtime identifier when it is set).
  Every additional assets file must carry target framework metadata, otherwise SBM3002 is reported.
- *Package metadata*: the package folders named in the assets files that are also package folders of the NuGet
  configuration of the build (see *PackageFolderTrust Design*); any other folder is
  skipped with SBM3021. A package that is missing from the cache keeps
  its graph but has `NOASSERTION` metadata (SBM3003).
- *Supplier override, SBOM author, namespace base and timestamp*: the caller options.
- *Bundled third-party facts*: the decoration file (PR 7).

Each `.nuspec` dependency of each group must match a direct dependency in the bound assets target, with a resolved
version inside the range. A mismatch gives SBM3014 ("assets do not match the packed nuspec: restore is stale or the
nuspec is hand-written"). A nuspec dependency that no direct node of the graph has at all is recorded as a component
with Unknown completeness and its range in the property `sbommark:versionRange`; a direct node of the wrong version
only gives SBM3014, because the graph already holds that component.

#### Completeness defaults

Completeness is attached to components: `DependencyCompleteness` covers the direct *depends-on* set, and
`ContentCompleteness` covers the *contains* set [D20]. Generation sets these defaults:

- Components from the restore graph are Complete, because the assets file holds a full transitive closure.
- The subject's content is Complete, because the whole artifact is hashed.
- Unmatched nuspec dependencies are Unknown.
- Components that a decoration adds are Unknown unless the decoration declares `dependencies-complete: true` (see
  *Decoration Design*).

Known-empty (a complete component with no dependencies) is distinct from Unknown. The writers express the difference
(see *Formats Design*).

#### Relationship scopes

Generation uses two relationship kinds. *contains* means that a component physically includes a component or a file.
*depends-on* means that a component needs another component, and carries a scope: Runtime (ships and is used),
Development (development or test only) or Build (used to build or package; does not ship). The document describes
the subject through its described keys. Files never take part in *depends-on*.

#### Field population

The generator fills every field that BSI TR-03183-2 needs and that can be derived offline, always, not only on request
[D22]:

- *SBOM creator*: the organization of the creation info, with a URL (the author URL, else the project URL, else the
  repository URL) and an optional email.
- *Component creator*: the manufacturer of each component, as in step 6. The subject uses the `ManufacturerUrl` option.
- *Deployable hash and URL*: for a NuGet package the SHA-512 of the `.nupkg` (from the assets `sha512`, base64 to
  lowercase hex), in the component hashes and in the distribution reference together with the URL when one can be
  derived. The subject's own hash is not in the generated SBOM; it exists only in `extract` sidecars (see *Packaging
  Design*).
- *File name*: packages use `{id}.{version}.nupkg` in lowercase, files use the leaf name, and the subject uses the
  artifact file name.
- *Executable, archive and structured*: from `ContentSniffer`, which examines the first bytes of each file. PE
  (`MZ`), ELF, Mach-O and `#!` mean executable. zip, gzip, tar, cab and MSI (CFB) mean archive. Archives with a
  defined manifest (`.nupkg`, `.msi`, `.jar` and OPC) are also structured. The exact table is in *ContentSniffer
  Design*, and a decoration will be able to override the result. The file content kinds of SPDX `fileTypes` are not
  recorded: CycloneDX has no field for them, so every save would warn with SBM2015.
- *Files*: a file takes the version of its container and the supplier and manufacturer of its container. The writers
  resolve these from the container [D22].
- *Source URI*: the nuspec repository url becomes the component's source repository, which the CycloneDX writer records
  as a `vcs` reference and as the `source-distribution` reference that BSI maps the source code URI to.
- *Original and distribution licenses*: the declared license is the original license (`acknowledgement: declared`) and
  the concluded license is the distribution license (`acknowledgement: concluded`) [D23].
- *Other unique identifiers*: the package URL of each package and published project.
- *SBOM URI*: the CycloneDX serial number, always derived [D8].

The BSI fields that the generator cannot yet derive, and the reasons, are:

- the file name, SHA-512 and executable, archive and structured values of a project reference, because the build output
  of the project is not examined (the subject has them; a package has them);
- the deployable URI of a package from a feed other than nuget.org, because it cannot be derived offline (a decoration
  can supply it);
- the source URI of a package whose nuspec has no repository, and the original license of a package whose nuspec
  names none that the license table recognizes;
- the version of a component without one, which the guideline wants to be the modification date of the file, and the
  security.txt URL (an optional field).

#### Identity

The document identity is derived from the package identity [D8]. The generator records the artifact type (`nupkg`, and
later `msi` and `folder`), the namespace base and the choice of random identifiers in the model; the `SbomDocument`
passes the artifact type and the identity purl to the identity function of the *Model* subsystem when it is saved (see
*Model Design* for the derivation). For a package the purl is `pkg:nuget/{lower id}@{lower normalized version}`, built
from the produced nuspec [D10]; the normalized version is NuGet's form, without build metadata and without a trailing
`.0` revision. The format is not part of the name, so the CycloneDX and SPDX documents of one artifact share one
UUID. `RandomIdentity` selects a random UUID instead. `NamespaceBase` defaults to `https://spdx.org/spdxdocs`, and a
base that is not an absolute http or https URI, or has a query or fragment, gives SBM3011.

Rebuilding the same package id and version gives the same serial number and namespace, even when the content changed.
This deviates from the CycloneDX recommendation of a unique serial number and from the SPDX namespace rule for
unreleased rebuilds. It is acceptable because nuget.org forbids re-publishing an id and version, so the colliding
documents never ship together. The deviation is stated in the user guide.

#### Hash algorithms

- *Payload files*: SHA-1, SHA-256 and SHA-512, always, in one streaming pass with three `IncrementalHash` instances.
  SHA-1 is required by SPDX 2.x and is never the only hash.
- *NuGet packages*: the SHA-512 of the `.nupkg`, taken from the assets `sha512`.
- *Bundled-file matching* [D6]: the SHA-256 of the asset files of a package folder is compared with the SHA-256 of the
  payload files, after a prefilter on the leaf name.

#### Timestamp

The SBOM timestamp is chosen by this precedence [D7]: the caller `Timestamp` (`SbomMarkTimestamp`; an ISO 8601 date or
time, or epoch seconds, as a string), then `DeterministicTimestamp` (only when its value is a date or an epoch value,
not `true` or `false`), then `SOURCE_DATE_EPOCH`, then the current time. The first value that is present is the only
candidate. It is in whole seconds UTC, and the accepted epoch range is `[0, 9999999999]`. An invalid value gives
SBM3009. The MSBuild layer passes `DeterministicTimestamp` in the options, so the library does not read NuGet's property
itself.

#### Folder generation

A folder of files, such as the output of `dotnet publish`, has no package file, so `SbomGenerator` chooses
`FolderEngine` instead of `GenerationEngine` when `PayloadDirectory` is set (and a `PackagePath` at the same time is
SBM3007). The pipeline differs from that of a package in its inputs and its components; the steps from the subject
onward, the decoration, the conformance warnings, the canonical order and the identity are the same:

- *Subject*: the caller gives the name and the version, because a folder has no nuspec. The subject is an application by
  default and has the purl `pkg:generic/{name}@{version}` and the artifact type `folder` [D8], so its serial number and
  namespace differ from those of a package with the same name and version. A folder has no license, supplier or file
  name that a build could derive, so SBM3006 and SBM3010 are reported unless a decoration states them.
- *Payload*: every file of the folder is hashed (SHA-1, SHA-256 and SHA-512) and classified, in ordinal order of the
  relative path with `/` separators. Links are neither followed nor listed (SBM3020).
- *Components*: the `*.deps.json` files of the folder give the packages and the runtime packs with their package
  SHA-512, and the project references as first-party components with a generic purl and no NuGet purl [D28, D51]. No
  package folder is read for them, so licenses and suppliers stay NOASSERTION unless a decoration supplies them. The
  packages that a named `packages.config` lists (the output folder of a native build or of an IAR project, an installer
  payload) come from the detector `packages-config` with their metadata, edges and linkage, and unify with the deps
  components by package URL [D33, D35, D41].
- *Attribution* [D6]: each file belongs to the component that contributes it, by its path in the folder or by a payload
  hash match with a package of a list; a binary that
  no component contains and that is not an assembly of the folder's own projects is SBM3016. A static library of a
  folder is an ordinary file.
- *Cross-links*: a CycloneDX BOM-Link or an SPDX `externalDocumentRef` to a sibling SBOM is not written, and is no
  longer planned: a referenced SBOM is merged instead (decisions D28 and D32).

#### Units

The subsystem has nineteen units. Each has its own design document, which this section summarizes:

- **PayloadReader** (see *PayloadReader Design*): enumerates the zip entries of the package, applies the exclusion list
  and the path safety rules of D12, hashes and classifies each entry, and reads the nuspec and the license file. It
  reports SBM3012 and SBM3008.
- **ContentSniffer** (see *ContentSniffer Design*): classifies a file as executable, archive or structured from its
  first bytes, offline and deterministically, with a fixed magic number table.
- **AssetsFile** (see *AssetsFile Design*): reads assets file versions 3 and 4 with System.Text.Json and offers the
  targets, the direct dependencies, the libraries with their `sha512` and files, and the content files with
  `buildAction: Compile`; its helper `NuGetVersion` normalizes and compares versions. It reports SBM3001. The engine
  applies the bindings and reports SBM3002.
- **PackageMetadataResolver** (see *PackageMetadataResolver Design*): reads the package folder's nuspec and
  `.nupkg.metadata`, and derives the distribution URL and the file name; its helper `NuspecInfo` parses a nuspec.
  The engine adds the `repository_url` qualifier and reports SBM3003.
- **ConfinedFiles** (see *ConfinedFiles Design*): the only code that reads a file of a package folder whose name comes
  from untrusted data; it applies the lexical check and, on `net10.0` and `net11.0`, a FileScope scope rooted at the
  package cache folder that refuses a link or a hard link that leads outside it. It reports SBM3018 through its
  `FileAccessReport`.
- **PackageFolderTrust** (see *PackageFolderTrust Design*): chooses the package folders that may be read, from the NuGet
  configuration of the build and not from the assets file. It reports SBM3019 and SBM3021.
- **LicenseResolver** (see *LicenseResolver Design*): applies the license rules of step 5, including the curated URL
  table, the license file text, the content-hashed `LicenseRef` identifier and the concluded-license provenance. It
  reports SBM1104, SBM3005 and SBM3015 and, for the subject, SBM3004; the dependency graph stage hands the unresolved
  licenses of the other components to the generator, which reports them after the decoration (see *LicenseResolver
  Design*); the engine reports SBM3010. Severity is fixed per code: mapped is always information, and an unresolved
  license is a warning (SBM3004) for a component that ships and information (SBM3045) for one that does not.
- **DependencyClassifier** (see *DependencyClassifier Design*): applies the evidence rules of step 7 (flow,
  bundled-file hash match, compiled-in content files, else build-only), infers the linkage of a package that ships,
  decides the role of each project reference, and
  assigns the payload files to the dependencies that contain them, and leaves out the packages that the caller excludes
  (decision D75). It reports SBM3013, SBM3039 and SBM3052.
- **DependencyGraphStage** (see *DependencyGraphStage Design*): the half of generation that both engines share: the
  classification, the components of the nodes, the files, the relationships, the attribution of binaries (SBM3016) and
  the detectors that run after the classification.
- **GenerationEngine** (see *GenerationEngine Design*): runs the pipeline, builds the subject and creation info, sets
  the completeness defaults and reports the errors of its inputs; its constants class
  `GenerationProperties` names the recorded properties.
- **FolderEngine** (see *FolderEngine Design*): the engine of a folder of files; see *Folder generation*.
- **DepsFile** (see *DepsFile Design*): reads a `*.deps.json` file for the folder engine.
- **DetectorSelection** (see *DetectorSelection Design*): chooses the detectors of a run from the options, and holds the
  internal detector contract (`IDetector`, `DetectionState`) and the adapter of public plugins (`PluginDetector`). It
  reports SBM3024, SBM3025, SBM3026 and SBM3028.
- **AssetsDetector** (see *AssetsDetector Design*): the standard detector `project-assets`: the restore graph and the
  project references of steps 3 and 4, with the provenance of its nodes; for a folder or an installer too (decision
  D45), with a binding that needs no target framework.
- **NuspecDetector** (see *NuspecDetector Design*): the standard detector `nuspec`: the dependencies that the nuspec of
  the package declares, for a package without an assets file. It reports SBM3003 and SBM3035.
- **PackagesConfigDetector** (see *PackagesConfigDetector Design*): the standard detector `packages-config`: the
  packages that the named `packages.config` files list and their dependencies, for a package, a folder or an installer,
  with its helpers `PackagesConfigFile` and `PackagesFolderLocator`. It reports SBM3003, SBM3014, SBM3021 and SBM3036 to
  SBM3040.
- **DetectorCombiner** (see *DetectorCombiner Design*): combines the detections of plugins into the model by the rules
  of decision D31. It reports SBM3025 and SBM3027.
- **EmbeddedSbomDetector** (see *EmbeddedSbomDetector Design*): the standard detector `embedded-sbom`: finds, reads and
  checks the SBOM of each dependency package, found at the standard paths or by the globs of decision D40. It reports
  SBM3029 to SBM3033.
- **EmbeddedSbomMerger** (see *EmbeddedSbomMerger Design*): merges a checked SBOM beneath its dependency by the rules of
  decision D32, and beneath the root that an input SBOM names by those of decision D43. It reports SBM3025 and SBM3027.
- **InputSbomDetector** (see *InputSbomDetector Design*): the standard detector `input-sbom`: reads the SBOMs that the
  caller names and merges each with the role of its root. It reports SBM3032, SBM3033, SBM3041 and SBM3042.
