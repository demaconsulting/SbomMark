## Generation

![Generation Structure](GenerationView.svg)

### Overview

The `Generation` subsystem builds a neutral SBOM model for a NuGet package from three inputs: the produced `.nupkg`
file, the restore data (assets files) of the project that built it, and the local package folders that the assets
files name. It never uses the network: all metadata comes from files that are already on the machine. It hashes the
payload, reads the package's own nuspec, builds the dependency graph, resolves licenses, suppliers and manufacturers,
classifies dependencies by shipping evidence, fills the BSI TR-03183-2 fields that can be derived, and then hands the
model to the *Decoration*, *Model* and *Conformance* subsystems to finish the document.

The subsystem is planned to hold seven units: `PayloadReader`, `ContentSniffer`, `AssetsFileReader`,
`PackageMetadataResolver`, `LicenseResolver`, `DependencyClassifier` and `GenerationEngine`. They are documented
under *Units* below until the implementing pull request (PR 5) adds a design file per unit. Generation covers a
`.nupkg` artifact; folder generation from a publish folder is added in PR 9 and MSI generation in PR 10.

The subsystem implements decisions D5 (licenses), D6 (dependency classification), D7 (timestamp), D8 (identity),
D10 (identity authority), D11 (supplier and manufacturer), D12 (payload paths), D20 (input authority and
completeness), D22 (BSI fields), D23 (concluded license) and D27 (identifier
normalization).

### Interfaces

**SbomGenerator.Generate**: Builds an SBOM for an artifact.

- *Type*: In-process .NET static method of the public API (see *Api Design*).
- *Role*: Provider.
- *Contract*: Accepts an `SbomGenerationOptions` and returns an `SbomGenerationResult` holding the generated
  `SbomDocument` and the diagnostics. The returned diagnostics include the aggregated conformance findings (see
  *Conformance Design*).
- *Constraints*: A missing, unbound or invalid input is an error diagnostic; *Api Design* defines how errors surface
  (an `SbomException` carrying the diagnostics). Identical inputs and an identical timestamp give a byte-identical
  document.

**SbomGenerationOptions**: The caller inputs of a generation run (PR 5 unless noted).

- *Type*: Public .NET options class; members are `init`-only and no method has optional parameters.
- *Role*: Consumer (the subsystem reads it).
- *Contract*: The members are:
  - `PackagePath`: the `.nupkg`; the identity comes from its nuspec [D10];
  - `PayloadDirectory`: a folder payload (PR 9);
  - `SubjectName`, `SubjectVersion`: used for folder and MSI artifacts only, and cross-checked for packages;
  - `SubjectKind`: the neutral component kind of the subject;
  - `Supplier`, `Author`, `AuthorUrl`, `AuthorEmail`, `ManufacturerUrl`: the supplier and the BSI SBOM creator and
    subject creator values;
  - `Assets`: a list of `SbomAssetsBinding` (an assets file, its target frameworks and an optional runtime
    identifier);
  - `IncludeBuildDependencies` (default `true`) and `ConcludeFromDeclared` [D6, D23];
  - `Timestamp` and `DeterministicTimestamp`: see *Timestamp*;
  - `NamespaceBase` and `RandomIdentity` [D8];
  - `ConformanceProfiles`: default `bsi-tr-03183-2`, or none [D22];
  - `Decoration`: an optional `SbomDecoration` (PR 7).
- *Constraints*: Unknown or missing required values give the SBM3xxx diagnostics listed below.

**Diagnostics emitted**: The codes that the subsystem reports. The Api subsystem's Diagnostic Catalog holds the
complete catalog.

- *Errors*: SBM3001 (assets file missing or unsupported), SBM3002 (binding missing, or the target framework or runtime
  identifier is not in the file), SBM3007 (payload source missing), SBM3009 (invalid timestamp), SBM3011 (invalid
  namespace base, including a query or fragment) and SBM3012 (unsafe or case-colliding payload path).
- *Warnings*: SBM3003 (package not in the local package folders), SBM3004 (license unresolved), SBM3006 (supplier
  missing or equal to the assembly name or package id), SBM3008 (payload empty), SBM3010 (subject license not
  declared), SBM3014 (assets graph does not match the packed nuspec), SBM3015 (license file text not found) and
  SBM3016 (a shipped binary cannot be attributed to a component) and SBM3017 (a component has no resolvable
  version).
- *Information*: SBM3005 (license mapped from a known URL) and SBM3013 (build-only packages left out because
  `IncludeBuildDependencies` is off, names listed).

**Model consumption**: The subsystem produces the internal model described in *Model Design* and calls the internal
entry points of the *Decoration* and *Conformance* subsystems and the identity and canonical-ordering functions of the
*Model* subsystem.

- *Type*: In-process internal .NET calls.
- *Role*: Provider (the model) and consumer (decoration, identity, conformance).
- *Contract*: The model it returns is canonicalized, carries a derived identity, and has `Origin` set to `Generated`.
- *Constraints*: The subsystem never uses the CycloneDX and SPDX JSON types; only the *Formats* subsystem does.

### Design

#### Pipeline

`GenerationEngine` runs the following steps in order. Each step names the unit that does the work.

1. **Inputs** [D20]: the artifact (a `.nupkg`, or a folder in PR 9), the assets files with their target framework and
   runtime identifier bindings, and the caller options. A missing input gives SBM3001 or SBM3007, and a missing
   binding gives SBM3002.
2. **Payload** (`PayloadReader`) [D12]: enumerate the zip entries. The following are excluded, compared with
   `OrdinalIgnoreCase`: `[Content_Types].xml`, `_rels/**`, `package/**`, `.signature.p7s`, `_manifest/**` and
   directory entries (names that end in `/`). The `.nuspec` entry is part of the payload. Unsafe or case-colliding
   paths are rejected (SBM3012). Each entry is hashed with SHA-1, SHA-256 and SHA-512, and `ContentSniffer` sets the
   BSI classification from the first bytes of the entry. Then the `.nuspec` entry is read: id, version, authors,
   license, licenseUrl, description, copyright, projectUrl, repository and the dependency groups. DTD processing is
   prohibited.
3. **Restore graph** (`AssetsFileReader`, assets file versions 3 and 4, read with System.Text.Json):
   - for each binding, the direct dependencies come from `project.frameworks[alias].dependencies` (honoring
     `suppressParent`), and the transitive closure comes from `targets[tfm or tfm/rid]`;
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
   - another URL in the curated table is the concluded license, with the provenance `url-table` and the URL in the
     comments;
   - an unknown URL gives `NOASSERTION` and SBM3004;
   - a license file is read, and its text is used with the identifier `LicenseRef-sbommark-{id}-{hash12}` (SBM3015
     when the file is missing);
   - for third-party packages, the concluded license is set only by a decoration or by `ConcludeFromDeclared`
     (provenance `declared-copy`); the subject and first-party components (supplier = the SBOM author organization)
     get concluded = declared, with the provenance `first-party`.
6. **Supplier and manufacturer** [D11]: the supplier is `Organization: {authors}` with `Source=Inferred`; the
   manufacturer is `{authors, projectUrl, else the repository url}`.
7. **Classification** [D6] (`DependencyClassifier`): every restore-graph package is recorded and classified from
   evidence:
   - packages that flow are Runtime;
   - bundled packages (an asset file's SHA-256 equals a payload file's SHA-256) are Runtime, and that payload file
     moves to *contains* from the package;
   - compiled-in packages (contentFiles with `buildAction: Compile`) are Runtime with the property
     `sbommark:linkage=embedded-source`;
   - all others are build-time or development-only: they are recorded with Build scope (Development for
     development-only items) when `IncludeBuildDependencies` is on, which is the default. When it is off, they are
     left out and named in one information diagnostic (SBM3013). Decorations can reclassify a component;
   - packages reached through project references are part of the same graph, so assemblies bundled through
     `ProjectReference`s are classified like any other package (the ApiMark 0.6.1 finding);
   - whether a component is direct or transitive follows from the graph (the subject depends on it) and is not stored.
   The notice texts are collected here too: the text of each package's license file and of its `NOTICE` file, read
   offline from the package folder, are recorded with the component for the third-party notices (D25).
   **Payload attribution** [D6]: after the classification, every binary of the payload is mapped to a component: a
   bundled package that contains it, or the subject when it is one of the project's own assemblies (the assemblies of
   the packaged project and of its project references). A binary that is neither gives SBM3016 and stays under the
   subject.
8. **Subject**:
   - the id and version come from the nuspec;
   - the kind comes from the caller;
   - the supplier is taken from the caller, then the legacy properties, then the nuspec authors (SBM3006 when it
     equals the assembly name or the package id);
   - the manufacturer URL is `SbomMarkManufacturerUrl`, then projectUrl, then the repository url;
   - the declared license comes from the nuspec, and the concluded license has the provenance `first-party`;
   - the file name is the artifact name, and the classification is archive and structured;
   - the source repository is recorded, and the content completeness is Complete.
9. **Creation**: Organizations = [`{SbomMarkAuthor ?? supplier, url: SbomMarkAuthorUrl ?? projectUrl ?? repository,
   email: SbomMarkAuthorEmail}`]; Tools = [SbomMark]; Lifecycle Build; Context "Generated during dotnet pack from the
   produced package {file name}".
10. **Relationships**: *contains* (the subject to each remaining payload file, and a package to its bundled files) and
    *depends-on* along the classified graph.
11. **Decoration**, if one is given (see *Decoration Design*).
12. **Canonicalize, derive the identity, and run conformance**: the model is put in canonical order, the identity is
    derived (see *Identity*), and the profiles named in `ConformanceProfiles` run (default `bsi-tr-03183-2`). The
    aggregated SBM70xx to SBM72xx findings are returned as warnings [D22]. The document and the diagnostics are
    returned.

**Offline guarantee**: Generation has no `System.Net.Http` use (an architecture test checks it), and the JSON schemas
that the self-validation uses are embedded resources.

#### Project references

Decision D28 fixes how the references between the projects of one repository appear in the SBOM of each package.
`DependencyClassifier` classifies every project reference of the packaged project, and the SBOMs of the sibling
packages of one release agree with each other.

- **Packable project reference that NuGet turns into a package dependency** (library to library): a normal NuGet
  dependency component, `pkg:nuget/{id}@{built version}` with *depends-on* Runtime, with its transitive dependencies.
  The version is the version actually built against, even when the nuspec range is `>=`.
- **Bundled project reference** (the referenced DLLs ship in the package, as in tool, MSBuild and MSI packages): a
  *contained* component (SPDX `CONTAINS`, CycloneDX nested component) with all its dependencies, marked as shipped.
  - Published in the same release: its real identity, `pkg:nuget/{id}@{version}`, so that it matches that package's own
    SBOM.
  - Internal and never published: a first-party component with supplier DEMA, the repository license and the release
    version, and **no NuGet purl**.
- **Provenance**: a first-party component carries the property `sbommark:provenance=built-from-source`.
- **Self-contained SBOMs**: each package's SBOM repeats its dependencies and never relies on a sibling SBOM. The same
  component has the same purl and `bom-ref` in every sibling SBOM, because both come from the canonical identity [D27].
- **Cross-links**: optional. A CycloneDX BOM-Link external reference to a sibling SBOM, and an SPDX
  `externalDocumentRef` only when the checksum can be obtained. The targets are computed from the deterministic serial
  number and namespace [D8], so the packages can be built in any order.
- **Edge cases**: projects with differing versions in one repository use the version of their own build. A bundled
  DLL whose target framework differs from the published package's set records the shipped framework in
  `sbommark:targetFrameworks`. An internal non-packable project is a first-party component only when it is bundled.
  The subject is never its own dependency, and an unresolvable version gives SBM3017, never `0.0.0`.
- **Worked example**, the three packages of SbomMark:

  - *Core*: depends on System.Text.Json (`netstandard2.0` only) and YamlDotNet; contains Polyfill (embedded source).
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
- *Package metadata*: the package folders named in the assets files. A package that is missing from the cache keeps
  its graph but has `NOASSERTION` metadata (SBM3003).
- *Supplier override, SBOM author, namespace base and timestamp*: the caller options.
- *Bundled third-party facts*: the decoration file.

Each `.nuspec` dependency of each group must match a non-private direct dependency in the bound assets target, with a
resolved version inside the range. A mismatch gives SBM3014 ("assets do not match the packed nuspec: restore is stale
or the nuspec is hand-written"). The unmatched nuspec dependency is recorded with Unknown completeness and its range
in the property `sbommark:versionRange`.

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
- *Component creator*: the manufacturer of each component, as in step 6. The subject uses `SbomMarkManufacturerUrl`.
- *Deployable hash and URL*: for a NuGet package the SHA-512 of the `.nupkg` (from the assets `sha512`, base64 to
  lowercase hex), in the component hashes and in the distribution reference together with the URL when one can be
  derived. The subject's own hash is not in the generated SBOM; it exists only in `extract` sidecars (see *Packaging
  Design*).
- *File name*: packages use `{id}.{version}.nupkg` in lowercase, files use the leaf name, and the subject uses the
  artifact file name.
- *Executable, archive and structured*: from `ContentSniffer`, which examines the first bytes of each file. PE
  (`MZ`), ELF, Mach-O and `#!` mean executable. zip, gzip, tar, cab and MSI (CFB) mean archive. Archives with a
  defined manifest (`.nupkg`, `.msi`, `.jar` and OPC) are also structured. The exact table is fixed and documented
  in PR 5, and a decoration can override the result.
- *Files*: a file takes the version of its container (recorded with `sbommark:versionSource=container`) and the
  supplier and manufacturer of its container. The writers resolve these from the container [D22].
- *Source URI*: the nuspec repository url becomes the component's source repository.

#### Identity

The generator derives the document identity from the package identity [D8]. It passes the artifact type (`nupkg`,
and later `msi` and `folder`) and the identity purl to the identity function of the *Model* subsystem (see *Model
Design* for the derivation). For a package the purl is `pkg:nuget/{lower id}@{lower normalized version}`, built from
the produced nuspec [D10]; the normalized version is NuGet's form, without build metadata and without a trailing
`.0` revision. The format is not part of the name, so the CycloneDX and SPDX documents of one artifact share one
UUID. `RandomIdentity` selects a random UUID instead. `NamespaceBase` defaults to `https://spdx.org/spdxdocs`, and a
base with a query or fragment gives SBM3011.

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

The SBOM timestamp is chosen by this precedence [D7]: the caller `Timestamp` (`SbomMarkTimestamp`), then
`DeterministicTimestamp` (only when its value is a date or an epoch value, not `true` or `false`), then
`SOURCE_DATE_EPOCH`, then the current time. It is in whole seconds UTC, and the accepted epoch range is
`[0, 9999999999]`. An invalid value gives SBM3009. The MSBuild layer passes `DeterministicTimestamp` in the
options, so the library does not read NuGet's property itself.

#### Units

The units are planned and get their own design files in PR 5.

- **PayloadReader**: enumerates the zip entries of the artifact, applies the exclusion list and the path safety rules
  of D12, hashes each entry in one pass, and reads the `.nuspec` entry with DTD processing prohibited. It reports
  SBM3012 and SBM3007.
- **ContentSniffer**: classifies a file as executable, archive or structured from its first bytes, offline and
  deterministically, with a fixed extension and magic table.
- **AssetsFileReader**: reads assets file versions 3 and 4 with System.Text.Json, applies the bindings, and produces
  the direct dependencies, the transitive closure per binding, the target frameworks per package, the content files
  with `buildAction: Compile`, and the `sha512` of each package. It reports SBM3001 and SBM3002.
- **PackageMetadataResolver**: reads the package folder's nuspec and `.nupkg.metadata`, and derives the distribution
  URL, the `repository_url` qualifier and the file name. It reports SBM3003.
- **LicenseResolver**: applies the license rules of step 5, including the curated URL table, the license file text,
  the content-hashed `LicenseRef` identifier and the concluded-license provenance. It reports SBM1104, SBM3004,
  SBM3005, SBM3010 and SBM3015. Severity is fixed: unresolved is always a warning and mapped is always information.
- **DependencyClassifier**: applies the evidence rules of step 7 (flow, bundled-file hash match, compiled-in content
  files, else build-only), records every package, attributes every shipped binary to a component, and reports SBM3013
  and SBM3016.
- **GenerationEngine**: runs the pipeline, builds the subject and creation info, sets the completeness defaults,
  applies the decoration, canonicalizes the model, derives the identity, runs the conformance profiles and returns the
  document and the diagnostics.
