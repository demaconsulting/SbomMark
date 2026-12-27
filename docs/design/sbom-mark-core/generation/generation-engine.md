### GenerationEngine

![Generation Structure](GenerationView.svg)

#### Purpose

`GenerationEngine` runs the generation pipeline for one package: it validates the inputs, reads the payload, runs the
detectors, resolves package metadata and licenses, and builds the neutral model with the subject and the creation
information; the classification, the components and the relationships are the shared *DependencyGraphStage* (decisions
D33 and D41; see the pipeline in *Generation Design*).
Its single responsibility is to turn the inputs of one run into a complete model and the diagnostics of the run.

The unit is in `GenerationEngine.cs`, which is accompanied by `GenerationProperties.cs`. `GenerationProperties` is a
static class of constants, documented here: the names and values of the `sbommark:*` properties that generation
records on components. They are the `sbommark:targetFrameworks` property (the target frameworks of the bindings that
use the component, comma-separated), the `sbommark:linkage` property with the values `embedded-source`, `static` and
`dynamic` and the `sbommark:linkageBasis` property with the values `payload`, `declared` and `package-content`
(decision D36), the
`sbommark:provenance` property with the value `built-from-source` (first-party components built in this build) and the
`sbommark:versionRange` property (the nuspec range of an unmatched dependency) and the `sbommark:detector` property (the
detectors that produced the component, sorted and comma-separated, decision D31) with the names of the standard
detectors (`project-assets`, `packages-config`, `nuspec` and `embedded-sbom`).

#### Data Model

**GenerationEngine**: `sealed class`, one instance per run, not thread-safe. Its state is the options of the run
(`SbomGenerationOptions`), the `DiagnosticList`, the `SbomModel` under construction, the restore graph
(`SortedDictionary<string, DependencyNode>`), the `DependencyGraphStage`, the names of the project's own assemblies, the
`LicenseResolver` and the `PayloadContent`.

**Run**: the only entry point (a static method) returning
`(SbomModel Model, IReadOnlyList<SbomDiagnostic> Diagnostics)`.

The model that the engine returns is complete but not canonicalized: the `SbomDocument` that wraps it puts it in
canonical order and derives the identity when it is saved.

#### Key Methods

**Run**: Generates the model of a package.

- *Parameters*: `SbomGenerationOptions options`.
- *Returns*: the model and the warnings and information, ordered by code.
- *Preconditions*: `options` is not null.
- *Postconditions*: The model has `Origin` generated, the artifact type `nupkg`, a subject that is described, the
  timestamp, and the namespace base and identity choice of the options.

The steps, in order:

1. **Subject kind**: `SubjectKind` is parsed without regard to case (hyphens and underscores are ignored) before any
   input is read; an unknown value throws `ArgumentException`. A kind that is set wins. With no value (or a blank one)
   the kind is decided after the payload is read (step 3): an `application` when the nuspec declares the package type
   `DotnetTool` (`NuspecInfo.IsDotnetTool`), otherwise a library (decision D76).
2. **Input validation**: a package path that is empty or does not exist gives SBM3007; a namespace base that is not an
   absolute http or https URI, or has a query or fragment, gives SBM3011; a restore graph that runs without an assets
   binding gives SBM3001 (the default set runs it only when a binding exists); a binding without target frameworks gives
   SBM3002. The timestamp is resolved here (see *Timestamp*). Collected errors are thrown as one `SbomException`.
3. **Payload**: `PayloadReader.Read`; a file that is not a zip archive, or a nuspec without id and version, gives
   SBM3007. The subject kind is settled from the nuspec when the caller named none (step 1).
4. **Detectors** (decision D31): `DetectorSelection.Select` chose the detectors before the inputs were validated (an
   unknown name is SBM3024), and the engine runs them in order. The standard detector `AssetsDetector` does the restore
   graph below, `PackagesConfigDetector` the packages that the named `packages.config` files list (decision D35) and
   `NuspecDetector` takes the declared dependencies of the nuspec when there is no assets file (decision D34); each
   plugin is run by `PluginDetector`. The engine keeps the shared state in a `DetectionState`: the graph, the names of
   the own assemblies, the package identity, the names of the detectors that ran and the detections of the plugins.
   After the relationships are built, the detectors that run after the classification (`EmbeddedSbomDetector`, decision
   D32, and `InputSbomDetector`, decision D38) merge the SBOMs of the dependencies and the SBOMs that the caller names
   into the model through the state (`Model`, `NodeComponents`, `AddEdge`), and then `DetectorCombiner.Combine` adds the
   components and edges of the plugins (see *Detectors* in *Generation Design*). An error of the input SBOMs (SBM3041)
   ends the run there. Naming `embedded-sbom` without `project-assets`, `packages-config` or `nuspec` is the warning
   SBM3025: it reads the packages that those detectors find. With the restore graph detector not selected, no assets
   file is required (the SBM3001 and SBM3002 checks of step 2 apply only when it runs) and the restore graph is empty:
   the `nuspec` detector supplies the declared dependencies that a trusted package folder holds (SBM3003 for one that
   none holds, SBM3035 for the run unless a package list is the evidence), and a declared dependency that nothing
   supplies is an unmatched dependency (step 5). **Restore graph** (`AssetsDetector`): for each binding,
   `AssetsFile.Read` and, for each target framework, `FindTarget`; a missing target gives SBM3002. Each entry of the
   target except the subject itself becomes or updates a node: its key is the lowercase id and the normalized version,
   its frameworks and assembly names accumulate, its children are the dependencies that the same target holds, and its
   package folder metadata is resolved (SBM3003 when missing). The graph is the union over the bindings. A node is
   *direct* when the packaged project references it: a package that the framework lists as a dependency, or, when the
   file has no direct information, a package that nothing else depends on; a project that the restore data names, or
   that nothing else depends on.
5. **Nuspec cross-check**: each nuspec dependency must match a direct node with that id and a version inside the range
   (`NuGetVersion.Satisfies`). A mismatch is reported as SBM3014 when the restore graph ran (without it there is no
   graph to disagree with; the `nuspec` detector reported what it did not find). When no direct node has that id at all,
   the dependency is recorded as a component with unknown dependency completeness and the property
   `sbommark:versionRange`; a direct node of the wrong version only gives SBM3014.
6. **Classification**: `DependencyClassifier.Classify` with the ids of the nuspec dependencies, the
   `PublishedProjects` option and `IncludeBuildDependencies`.
7. **Subject**: the id and version come from the nuspec (the normalized version); the purl is
   `pkg:nuget/{id}@{version}`. The supplier is the `Supplier` option as given, else the nuspec authors as a
   comma-and-space list (`NuspecInfo.NormalizeAuthors`, decision D66); a missing supplier, or
   one equal to the package id or the assets project name, gives SBM3006. The manufacturer has the supplier name and the
   `ManufacturerUrl` option, else the project URL, else the repository URL. The file name is that of the package, the
   classification is archive and structured (not executable), and the content completeness is complete; the dependency
   completeness is complete when the restore graph ran, or when a package list ran, every package of it could be read
   and no declared dependency is unmatched, and unknown otherwise (decisions D34 and D35), and a node that the
   `nuspec` detector found has unknown dependency completeness too. The license comes from `LicenseResolver`; a declared
   license is also the concluded license with the provenance `first-party`, and a missing one gives SBM3010.
8. **Creation information**: the organization is the `Author` option, else the supplier, with the URL from `AuthorUrl`,
   else the project URL, else the repository URL, and the email; the tool is SbomMark with the library version and
   the vendor DEMA Consulting; the lifecycle is build; the context is "Generated during dotnet pack from the produced
   package {file name}".
9. **Components**: the stage creates one component per included node (see *DependencyGraphStage Design*).
   - A *package* gets its purl (with a `repository_url` qualifier when it did not come from nuget.org), its file name,
     the archive and structured flags, its authors (as a comma-and-space list, decision D66) as an inferred supplier and
     manufacturer, the SHA-512 of the package file from the assets (base64 converted to hexadecimal) as hash and, for
     nuget.org, as distribution hash with the distribution URL, and its licenses. The text of its `NOTICE` file is
     recorded when the package redistributes it (it has payload files or is embedded source).
   - A *project* is a first-party component built from source in this build. An internal project (bundled and not
     published) has the purl and key `pkg:generic/{name}@{version}`, no NuGet purl and the release (subject) version. A
     bundled project, published or not, that owns its assembly (one `.dll` of its exact name, or identical copies) has
     the hashes of that assembly, its file name and `sbommark:hashSource=payload` (decisions D51 and D67), and its
     statements of completeness are recorded for the decision on the final graph (`RecordBuiltStatements`, decision
     D67). A published or packable project has the
     purl `pkg:nuget/{id}@{version}` with the version it was built with; the assets version `0.0.0` means an unresolved
     version, which is written without a version in the purl and reported as SBM3017. Its supplier, manufacturer, source
     repository, homepage and licenses are those of the subject.
   - Every recorded component has the target frameworks property, the `sbommark:detector` property and the dependency
     completeness of its node (complete unless a detector found it with less evidence); a package that ships also has
     the `sbommark:linkage` and `sbommark:linkageBasis` properties when its linkage is known (decision D36); the
     components for unmatched dependencies have unknown completeness.
10. **Relationships**: every payload file is a file element *contained* by the component that owns it (the dependency
    to which the classifier assigned it) or else by the subject. The subject *depends on* each direct node with the
    scope of the evidence (a project that is not listed is looked through to its own dependencies) and *contains* each
    bundled project (a packable project is a dependency instead). Each recorded node *depends on* the recorded nodes of
    its children with the scope of the child. A component that nothing reaches (its only parents were left out)
    hangs off the subject. Each edge is added once and the subject is never its own dependency.
11. **Payload attribution**: each binary of the payload that no component owns must be an assembly of the packaged
    project (the package id, the assets project name, an `AssemblyName` that the caller passes from the build, the
    assembly names of the compile and runtime entries of a project reference, or a project reference name, ignoring
    `.resources`); any other binary is reported as SBM3016 and stays under the subject. A static library (decision D39:
    `ContentClass.StaticLibrary`) is checked the same way, except that one under the `lib/` folder of the package is the
    subject's own without a warning. The assets file does not list
    the packaged project's own output, so a custom `AssemblyName` of that project comes only from the caller
    (`SbomGenerationOptions.AssemblyNames`; MSBuild passes `$(AssemblyName)`, the tool takes `--assembly-name`).
12. **Identity inputs and version check**: the artifact type, the namespace base and the random identity choice are set,
    and every component without a version (and without a version range) is reported as SBM3017. The document derives
    the identity when it is saved [D8].

**Timestamp**: the caller `Timestamp`, else the `DeterministicTimestamp` when it is not `true` or `false`, else the
environment variable `SOURCE_DATE_EPOCH`, else the current UTC time. The first present value is the only candidate. A
value of digits is epoch seconds in `[0, 9999999999]`; anything else is parsed as an ISO 8601 date or time and taken as
UTC when it has no offset. The result is truncated to whole seconds. An invalid candidate gives SBM3009 naming its
source [D7].

#### Error Handling

- The error diagnostics SBM3001, SBM3002, SBM3007, SBM3009, SBM3011 and SBM3012 are collected and thrown as one
  `SbomException` after the step that found them: the engine does not continue with an input it cannot trust. The
  inputs are validated first, then the payload, then the assets, so a missing package does not hide behind an assets
  error, and each step reports all its own errors.
- The warnings and information are returned with the model, aggregated by code.
- An unknown subject kind throws `ArgumentException`; a null `options` is rejected by `SbomGenerator`.
- Every failure of the zip reader on the package (`PayloadReader.IsUnreadableArchive`: an `InvalidDataException`, or a
  `NotSupportedException` or `EndOfStreamException` of an entry that cannot be decoded) is the error SBM3007 with the
  reason of the reader (decision D73).
- Any other exception propagates to `SbomGenerator.Generate`, which wraps it as SBM9001.

#### Dependencies

- **PayloadReader**, **PackageMetadataResolver**, **LicenseResolver**, **DependencyClassifier** and **ContentSniffer**
  (through the payload) — the pipeline steps.
- **DependencyGraphStage** — the classification, components, relationships and attribution that the folder engine
  shares.
- **DetectorSelection**, **AssetsDetector**, **PackagesConfigDetector**, **NuspecDetector**, **EmbeddedSbomDetector**
  and **DetectorCombiner** — the
  choice of the detectors, the restore graph detector (which uses **AssetsFile**), the merge of the embedded SBOMs and
  the combination of plugin results (see *Detectors* in *Generation Design*).
- **SbomModel**, **PackageUrl** and **ContentHashes** — the model, the purls and the hashes (see *Model Design*).
- **SbomDiagnostic** — `DiagnosticList` and the catalog.
- **SbomMarkLibrary** — the version of the tool entry.
- **.NET BCL** — `Environment.GetEnvironmentVariable` and `DateTimeOffset`.

#### Callers

- **SbomGenerator** — calls `Run` and wraps the model in an `SbomDocument`.
