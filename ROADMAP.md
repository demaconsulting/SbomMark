# SbomMark Roadmap

This document lays out the planned phases and pull requests (PRs) of SbomMark, in the order they are built. Each PR is
one coherent capability that is delivered with its requirements, design, verification, tests, review-sets and SysML2
model updates. The roadmap carries no dates.

The scaffold (PR 1) and the requirements and design (PR 2) come first. The numbering below continues from them.

## The 0.1.0 Delivery Boundary

**0.1.0 is the first stable release.** The phases and PRs below are ordered as they were built; this section says what
0.1.0 delivers and what stays planned, and the labels of the phases (alpha, pilot, beta) are history.

**Delivered in 0.1.0** (Phases 3 to 8, and the pre-release hardening, decisions D1 to D62):

- The core library: CycloneDX 1.6 and SPDX 2.3 writers, readers for CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3, the
  same-format round trip and revision identity, decoration, the dependency report and the third-party notices, the
  conformance profiles (NTIA 2021, CISA 2025 draft, BSI TR-03183-2 v2.1.0) and the license policy (PRs 3 to 8).
- Generation for packages, folders and Windows Installer (MSI) packages, verification and extraction of sidecar SBOMs,
  and the MSBuild extension with its WiX and non-SDK-style project hooks (PRs 5 to 10, 14d and 15).
- The detectors (PRs 12 to 15): the extension point, the standard detectors (`project-assets`, `nuspec`,
  `packages-config`, `embedded-sbom` and `input-sbom`), native and hand-packed packages, `packages.config`,
  input SBOMs with roles, and the restore graph of a folder or an installer (decisions D31 to D46).
- The pilot hardening (decisions D47 to D53, among them the single target `net10.0;net11.0` of decision D52).
- The scope of delivery and the reviewed license conclusions with version ranges and the declared-license guard (D54,
  D55), CycloneDX license objects (D56), `SBM1107` (D57), component-level excluded scope (D58), embedded data and
  relationship comments (D59), and the derived-from relationship (D60).
- The readiness hardening of the core library, the tool and the MSBuild extension: seventeen self-validation tests
  with the failure paths, `--results` only with `--validate`, coded errors of `report`, snapshots of the option lists
  (D61), parallel packs of one solution, the .NET 10 runtime check (`SBM5004`) and response-file escaping (D62).
- The user guide, the migration guide, the built-in help, self-validation and the API reference of the core package.

**Planned, not part of 0.1.0** (see *Later* and the notes of the PRs):

- The `decorate`, `merge` and `diff` commands, and generation from a project file with the tool (`--project`).
- CycloneDX 1.7 writing, an SPDX 3.0.1 writer, and signing of SBOMs.
- The pilots of a real Visual C++ build and of a real WiX installer that uses `PackageReference` (a known limitation of
  0.1.0: the Visual C++ support is verified with stub projects only, decision D62), the discovery of a
  project and its assets file, and the reading of the dependency manifest inside a single-file bundle.
- Two builds of one checkout at the same time (use one checkout per build; the projects of one solution do pack in
  parallel).
- Detectors for further ecosystems (vcpkg, conan, npm, pip, cargo) and a linker-map reader.

The stable package itself waits for the FileScope release (see *Order and Gates*).

## Requirements by PR

PR 2 holds the design only. Each requirement is introduced in the PR that implements and tests it, so that every
requirement links to a passing test from the day it exists: the requirements of a capability arrive together with its
code and tests, and the requirements that the PR's design covers are listed under it below. Subsystem requirements
decompose system requirements, and OTS requirements are linked from the requirement of the item that uses them.

Notes:

- The scaffold requirement `SbomMarkCore-System-Package` (`netstandard2.0` and `net8.0` or later) is left as it is
  until PR 3 revises it with the new target frameworks (decision D52 later set `net10.0` and `net11.0`).
- The scaffold requirement `SbomMarkMsbuild-System-Package` and the other MSBuild layout requirements (task assemblies
  in `tools/netstandard2.0/`) are left as they are until PR 6 revises them with the out-of-process tool.

---

## Phase 3: Core Library

### PR 3: Native dual-format

- The internal neutral model, ready for BSI TR-03183-2: components, files, relationships, completeness, license
  provenance, identity and the BSI attributes.
- The SPDX license list and the license expression parser.
- CycloneDX 1.6 and SPDX 2.3 writers, each producing its format natively from the model, with canonical ordering,
  stable bytes and the package-identity rule.
- Readers for CycloneDX 1.4 to 1.6 (1.7 arrives with PR 4) and SPDX 2.2 and 2.3. Data that the target format cannot
  carry is counted and reported; PR 4 restores it when the document is saved in its own format.
- The first public API (`SbomDocument`, `ComponentInfo`, diagnostics), tracked by the public API analyzer.
- Core targets `net10.0` and `net11.0` (since decision D52; it began as `netstandard2.0`, `net10.0` and `net11.0` with a
  `net481` test leg on Windows).
- Validators in CI: `pyspdxtools`, the official CycloneDX 1.6 schema, and `sbomqs` as a downstream consumer.
- Requirements introduced: Core formats and documents (write CycloneDX and SPDX, native formats, read foreign SBOMs,
  reject unsupported input, report dropped data, deterministic documents, package identity, BSI fields in the writers,
  public API view, streams, target frameworks); the Api, Model and Formats subsystems, including SbomMark's own
  CycloneDX 1.6 and SPDX 2.3 JSON models and the format adapter registry (decision D29, no third-party SBOM format
  library); the Polyfill OTS requirements; the validator and consumer tool requirements and their quality root; the
  dependency license requirement and its allow-list check in the merge gate.

### PR 4: Foreign round trip and revision

- The extension bag that keeps data the model does not represent, and its restore by the same-format writer.
- The canonical revision digest and the revision identity rules, including no-op saves and signature removal.
- Version upgrades (SPDX 2.2 to 2.3, CycloneDX 1.4, 1.5 and 1.7 to 1.6) as revisions.
- CycloneDX 1.7 reading, with 1.7-only data reported.
- Requirements introduced: same-format round trip, revision identity and signature invalidation; the extension bag,
  revision digest, source relationship type and version upgrade requirements of the Model and Formats subsystems.

---

## Phase 4: Generation, Reports and MSBuild

The fleet documentation needs the generated dependency lists and notices early, so the Markdown report and the notices
arrive with generation (PR 5) and the MSBuild integration (PR 6), not with the late CLI work.

### PR 5: Generation, `sbommark generate` and `sbommark report`

- The generation subsystem: payload reading with path safety, content sniffing, restore graph binding, package
  metadata, license resolution, supplier and manufacturer, dependency classification, timestamps and creation info.
- Multi-project repositories (decision D28): project references that become package dependencies, bundled project
  references (published or first-party), self-contained SBOMs with the same identity across sibling packages.
- The SBOM captures all dependencies: direct and transitive, shipped, bundled through project references, and
  build-time or development-only, each classified (shipped or build-only). Including build-time components is an
  option (default include). Every shipped binary maps to a component.
- The Reporting subsystem: the Markdown dependency report (direct-only by default, with an option for direct and
  transitive; build-time components off by default, listed in a separate section when asked) and the version-free
  third-party notices, from the public API (`SbomDocument`) and the `report` command.
- The public generator API (`SbomGenerator`, `SbomGenerationOptions`).
- The tool commands `generate` for a `.nupkg` (loose files) and `report`, response files, MSBuild diagnostics, the
  standard DEMA features and the first self-validation tests.
- Requirements introduced: Core generation (nupkg SBOM, payload hashes and scope, offline, dependency classification and
  complete dependency capture, binary attribution, multi-project references, NTIA elements, completeness, input
  authority, concluded license basis, BSI field population); the Generation subsystem and generator inputs; the
  dependency report and third-party notices requirements and the Reporting subsystem; the tool `generate`, `report`,
  self-validation, MSBuild diagnostic format and response file requirements, and the Commands requirements for generate,
  report and diagnostics.

### PR 6: MSBuild embedding and generated documents

- Atomic, lock-protected embedding into the produced `.nupkg`, and `generate --embed`.
- The MSBuild package: targets, the task that runs the bundled tool out of process, pack output authority,
  incremental build, migration and BSI properties, and sidecar copies.
- Generation of the dependency report and the third-party notices during the build (MSBuild properties and CLI
  options), so that the documentation build and the package can include them, and embedding of the notices into the
  package (`_manifest/notices/THIRD-PARTY-NOTICES.md`). The packages of SbomMark itself ship generated notices
  instead of a hand-written file.
- Package tests against a local feed, including signing and verification after embedding, and consumption by a
  restoring project.
- Requirements introduced: Core embedding and the Packaging subsystem; the MSBuild requirements (generate on pack,
  project styles, pack output authority, migration properties, BSI inputs, diagnostics, incremental build, signing
  compatibility, no dependency flow, generated reports and notices) with the third-party notices quality root. The
  scaffold package layout requirement is revised here.

### PR 7: Decoration

- Decoration file schema v1 with the strict YAML profile and variables.
- The decoration engine, `SbomDocument.Apply`, the MSBuild properties and `generate --decoration`.
- A PandocTool-shaped package test for bundled third-party binaries.
- Requirements introduced: apply decoration and the versioned decoration schema; the Decoration subsystem; the
  YamlDotNet OTS requirement; the MSBuild decoration file requirement.
- Delivered: schema v1, the reader, the engine, `SbomDecoration`, `SbomDocument.Apply`,
  `SbomGenerationOptions.Decoration`, `generate --decoration` with `--variable`, and the PandocTool-shaped test. The
  MSBuild decoration properties (the MSBuild decoration file requirement) are added by the MSBuild integration (PR 6).

---

## Phase 5: Conformance and Evidence

### PR 8: Conformance and `check`

- The conformance subsystem: BSI TR-03183-2 rules with clause references, NTIA 2021 and CISA 2025 (draft) profiles,
  and the license policy.
- The `check` command and `SbomDocument.Check`.
- Aggregated generation-time conformance diagnostics, surfaced as MSBuild warnings.
- Requirements introduced: BSI conformance at generation and the check profiles; the Conformance subsystem; the MSBuild
  conformance diagnostics requirement; the tool `check` requirements.

### PR 9: `verify`, `extract` and folder generation, then the pilot alpha

- Verifying a package payload against its embedded SBOM, and extracting sidecar SBOMs that carry the package hash.
- Folder generation from the `*.deps.json` files of a publish folder (`generate --folder`). Generation from a restored
  project (`--project`) is deferred: projects are covered by the MSBuild pack hook. The optional BOM-Link and
  `externalDocumentRef` cross-links of decision D28 are replaced by merging referenced SBOMs (decision D32, PR 13).
- Alpha gate: the CI validators and the post-embedding package-consumption tests are green on Windows and Linux. The
  repository is ready for `0.1.0-alpha.1`; the first publish of the new package ids to nuget.org needs the owner, so the
  PR neither tags nor releases.
- Requirements introduced: folder SBOM generation, sidecar extraction and package verification; the tool `verify` and
  `extract` requirements.
- Delivered: `NupkgSbom.ReadEmbedded`, `Verify` and `Extract` with the Packaging units `NupkgVerifier` and
  `NupkgExtractor`, the Generation units `FolderEngine` and `DepsFile` with `SbomGenerationOptions.PayloadDirectory`,
  the tool commands `verify` and `extract` and `generate --folder`, and the verify and extract self-validation tests.

---

## Phase 6: Installers

### PR 10: MSI

- A spike first, proving that the hashes are those of the bytes the MSI installs.
- The WiX project hook, SBOM sidecars next to the `.msi`, runtime packs as dependencies, and the optional pre-bind
  install of the SBOMs.
- Windows-only tests that compare an administrative install with the SBOM. Fallback evidence, if needed, is labeled
  as such.
- Requirements introduced: the MSBuild requirement for MSI generation.
- Delivered: the spike (decision D30: the bytes that WiX binds are the bytes that an administrative install extracts),
  the WiX hook of the MSBuild package (sidecars next to the `.msi` from its administrative image, dependencies and
  runtime packs from the deps files in it, `SbomMarkMsiInstallSboms` for the SBOMs in the product), the tool options
  `generate --msi`, `--fallback-folder` and `--msi-payload`, `SbomGenerationOptions.InstallerEvidence`, and the
  Windows-only package tests. Evidence that is not the installed bytes is labeled as fallback evidence (SBM3022).

---

## Phase 7: Pilot and Beta (delivered; history)

The pilots and the beta are done; 0.1.0 is the stable release that follows them.

### Pilots

Small PRs in fleet repositories, on the alpha, run in parallel with PR 10. They are chosen from the fleet
completeness audit of shipped DLLs:

- ApiMark: bundled project references (the ApiMark 0.6.1 finding), internal first-party projects and several packages.
- DocDown: a tool with bundled dependencies.
- Speech: native ONNX Runtime and PortAudio binaries next to the managed assemblies.
- ReqStream: a PackAsTool project with two target frameworks and legacy SBOM properties.
- HelpCards: a multi-target library.
- PandocTool: a `NuspecFile` pack with a bundled GPL binary, declared through a decoration file.

**Rollout acceptance**: every package of the completeness audit passes the check that every shipped DLL is in the
SBOM (the payload attribution of decision D6, and the project reference rules of decision D28). The packages are
FileAssert, ReviewMark, SysML2Tools, CanvasNet, DocDown, Speech and ApiMark, plus the SBOMs of the repackaged tools
(PandocTool, WeasyprintTool and DoxygenTool) and of SpdxWorkflows.

One pilot SBOM is also imported into Dependency-Track, and the result recorded.

### PR 11: `0.1.0-beta.1`

- Fixes from the pilots.
- The user guide and the migration guide (Microsoft targets, SpdxTool workflows).
- Dogfooding: the released packages of SbomMark carry SBOMs generated by the pinned alpha.
- API reference documentation generated by ApiMark, release notes, then the beta.
- Requirements introduced: the MSBuild dogfooding requirement.

---

## Phase 8: Detectors (delivered in 0.1.0)

Dependency detection becomes an extension point, and the standard detectors arrive one capability at a time (decision
D31); referenced SBOMs are merged, not linked (decision D32). The owner adopted the design of the native-package stories
on 2026-12-11 (decisions D33 to D40), which splits the later PRs into five parts that each deliver one capability.
These PRs followed the alpha (PR 9) and ran in parallel
with the pilots and the beta. The order below was the owner's.

### PR 12: Detector extension point

- The detector interface and the combination rules (identity by purl, conflicts, `sbommark:detector` provenance), the
  selection (MSBuild property, CLI option and API option) and the public plugin interface.
- The `project.assets.json` logic (restore graph and referenced projects, D28) becomes the first standard detector,
  with unchanged output.

### PR 13: Embedded SBOMs

- The detector for the SBOMs in `_manifest/` of dependency packages (SbomMark's CycloneDX and SPDX, and the SPDX 2.2
  of `Microsoft.Sbom.Targets`), with the merge of decision D32: root matching, duplicates, conflicts, provenance
  (`sbommark:sourceSbom`), trust and fallback.
- Delivered: the standard detector `embedded-sbom` (on by default; `EmbeddedSbomDetector` and `EmbeddedSbomMerger`),
  with the rules that the owner accepted on 2026-12-10 (declared licenses only, build-only components left out, the
  evidence of the build wins), the codes SBM3029 to SBM3031, the properties `sbommark:sourceSbom` and
  `sbommark:conflict`, and the implementation note of decision D32 (how build-only components are recognized per format,
  the roots of the manifests of `Microsoft.Sbom.Targets`, the preference order). Requirements introduced: the core
  requirements for embedded SBOMs.

### PR 14a: Native library packages get SBOMs

- A package that is packed by hand (`nuget pack` of a handwritten nuspec) gets an SBOM without an assets file
  (decisions D33 and D34): the `nuspec` standard detector (the dependencies of the produced nuspec, a version range
  resolved to the lowest version present in the trusted package folders), the default detector set of the detectors
  whose evidence exists (`project-assets` is skipped with an information diagnostic when no assets file is given;
  naming it explicitly stays the error SBM3001), and `--nupkg` without `--assets`.
- The small fixes of decisions D39 and D40: the swid root of the SPDX 2.2 of `Microsoft.Sbom.Targets` with the real
  version, static libraries (`!<arch>`, `.lib` and `.a`) recognized as content, `native`, `native0.0` and
  `native,Version=v0.0` as one framework name, the embedded SBOM discovery globs with the standard locations
  preferred, and no supplier in the conflict facts of SBM3027.
- The user guide section "SBOMs of a hand-packed package".

### PR 14b: A firmware application package gets a full SBOM

- The `packages.config` detector (decision D35) for a package, a folder and an installer, and the folder and installer
  generation that honors the detector selection (SBM3028 narrows).
- The linkage vocabulary `static` and `dynamic` with its basis and the inference from package content (decision D36),
  and the reading of `STATIC_LINK` and `DYNAMIC_LINK`.
- Delivered: `--packages-config` (repeatable) and `--packages-dir` (`SbomGenerationOptions.PackagesConfigs` and
  `PackagesDirectory`) for `--nupkg`, `--folder` and `--msi`; the shared `DependencyGraphStage` (a refactor first,
  proved by the unchanged tests and golden documents), the detectors for folders and installers (decision D41); the
  properties `sbommark:linkage` (`static`, `dynamic`, `embedded-source`) and `sbommark:linkageBasis`, written as
  `STATIC_LINK` and `DYNAMIC_LINK` in SPDX and read back; the codes SBM3036 to SBM3040; and the rules that D35 and D36
  leave open (decision D42), among them the extraction of `_manifest/` by a restore. The inference is `static` for
  `.lib` and `.a` below `lib/native`, `dynamic` for a native shared library that equals a payload file, and
  `embedded-source` for headers only; the `declared` basis and the decoration key arrive with PR 14c.

### PR 14c: Vendored code and toolchains are declared once, not typed

- `--input-sbom` with the roles `contained`, `subject`, `depends-on`, `static-link`, `dynamic-link` and `build-tool`,
  and the MSBuild item `SbomMarkInputSbom` (decisions D38 and D43).
- A repeatable `--decoration` and `--variable-file` (a flat JSON object or a VersionMark capture), and the decoration
  key `linkage` with the basis `declared` (decisions D36, D37 and D43); shared toolchain decoration samples and the
  examples for vendored code and a repackaged tool in the user guide.
- Delivered: the detector `input-sbom`, `SbomGenerationOptions.InputSboms` (`SbomInputSbom`) and `Decorations`,
  `SbomDecoration.LoadVariables`, the MSBuild properties `SbomMarkDecorationFile` (a list), `SbomMarkVariableFile` and
  the item `SbomMarkInputSbom`, and the codes SBM3041, SBM3042 and SBM4010.

### PR 14d: A vcxproj build produces its SBOM

- The MSBuild hook for vcxproj and other projects with an output folder and a `packages.config`, the opt-in recording
  of the build engine and the toolchain, and one pilot in a real project.
- Delivered: the target `SbomMarkGeneratePackagesConfig` (after `Build`, on by default for a project that is not
  SDK-style and has a `packages.config`; decision D44) with the properties `SbomMarkPackagesConfigSbom`,
  `SbomMarkPackagesConfig`, `SbomMarkPackagesDirectory`, `SbomMarkPayloadDirectory`, `SbomMarkSubjectName`,
  `SbomMarkSubjectVersion` and `SbomMarkRecordBuildTools`, SBOMs in `$(IntDir)sbommark\` and never in the payload
  (SBM5014), the task parameters `PackagesConfig`, `PackagesDirectory` and `InstallerPayload`, and a package test with a
  stub that has the shape of a vcxproj. Not delivered: the pilot in a real Visual C++ build (see the verification
  document for what is assumed until then).

### PR 15: Folders and installers with restore evidence; native assets

- `--assets` with `--folder` and `--msi` (decision D33), the WiX property for the assets file of the harvested project,
  and the optional project discovery that finds the project and its assets file (vcxproj with `PackageReference`).
  The normalization of the native framework name arrives with PR 14a.
- Delivered (decision D45; **Phase 8 is complete**): `--assets`, `--package-folder`, `--published-project` and
  `--trust-assets-package-folders` with `--folder` and `--msi`, the `project-assets` detector for folders and installers
  through the shared graph stage (a binding without a target framework stands for the only target of the file), the
  classification of a folder by the deps files and by the graph alone when there is no deps file, the information
  SBM3043 for a single-file bundle that is described without an assets file, the WiX properties `SbomMarkMsiAssetsFile`,
  `SbomMarkMsiAssetsTargetFramework`, `SbomMarkMsiAssetsRuntimeIdentifier` and `SbomMarkMsiPackageFolders`, and the use
  of `ProjectAssetsFile` by the hook for projects that are not SDK-style and use `PackageReference`
  (`SbomMarkProjectAssets`, `SbomMarkProjectAssetsFile`, `SbomMarkAssetsTargetFramework`). Not built: the discovery of a
  project and its assets file (a named file is the reliable evidence, decision D45), and the reading of the deps file
  inside a single-file bundle. The pilot of a real vcxproj with `PackageReference` and of a real WiX installer with the
  property is still to do (see the verification document of the MSBuild extension).

### Later PRs: further ecosystems

- Further ecosystems as needed, one detector each: vcpkg and conan first for C and C++, then npm, pip, cargo and
  others; a linker-map reader as stronger evidence for the linkage of decision D36.
- Bring your own SBOM is PR 14c (decision D38): any CycloneDX or SPDX document from another tool (for example
  microsoft/component-detection or CycloneDX Generator) merged as an evidence source by the rules of D32. SbomMark does
  not depend on those tools.

---

## Later

Planned for releases after 0.1.0 (see *The 0.1.0 Delivery Boundary*):

- The `decorate`, `merge` and `diff` commands.
- CycloneDX 1.7 writing.
- An SPDX 3.0.1 writer, for the profiles that require it.
- Signing of SBOMs.
- Fleet roll-out, and SpdxTool and SpdxModel in maintenance mode.

---

## Order and Gates

- PRs 3 to 9 were sequential.
- PRs 12 to 15 (with 14a to 14d) were sequential and started after the alpha; the owner included them in 0.1.0.
- PR 10 ran in parallel with the pilots after PR 9.
- PR 11 waited for the pilots and PR 10.
- The contracts of the Design Decisions document (D1 to D62) are accepted for 0.1.0 (2026-12-14 and 2026-12-15); a
  change to one of them after the release is a new decision.
- **FileScope (owner request, 2026-12-09)**: the core library depends on `DemaConsulting.FileScope` for its `net10.0`
  and `net11.0` builds (decision D12), pinned to a prerelease. A stable SbomMark core package needs FileScope 0.1.0
  stable, because a stable package cannot depend on a prerelease one (NuGet warning NU5104). The beta can ship with the
  prerelease.
