# Design Decisions

This document records the contract decisions D1 to D76. They fix file paths, file formats, property names, identity and
defaults, which are expensive to change once `0.1.0` ships. The guiding principle is **start strict and relax
additively**. Every decision is Approved or Accepted: the owner directed and approved the contract decisions during
development, and 0.1.0 is the release that adopts them. The decisions that were still Proposed or Revised on the way
are **Accepted for 0.1.0** as of 2026-12-14 (their status lines keep the earlier label for the history).

The decisions incorporate the owner decisions of 2026-12-09 to 2026-12-14, the two independent design reviews (design
soundness; standards fidelity) and the findings of the pilot rollouts. Statements about a beta, a pilot or a build
order inside a decision are history; the current behavior is the one in the user guide, the design documents and the
requirements.

## Status Legend

- **Approved (owner)**: decided by the owner; the design implements it.
- **Accepted (orchestrator, owner-delegated)**: decided under the authority that the owner delegated, within the owner
  decisions; the design implements it.
- **Accepted for 0.1.0**: a decision that was Proposed (a recommendation, new or unchanged from the original) or
  Revised (changed or extended in response to a review finding) and that the owner approved for the 0.1.0 release on
  2026-12-14.
- **Accepted for 0.1.5**: a decision that the owner approved as a bug fix for the 0.1.5 patch release on 2026-12-17
  (D68).
- **Accepted for 0.1.6**: a decision that the owner approved for the 0.1.6 release on 2026-12-17 (D69).
- **Accepted (owner)**: a decision that the owner accepted when it was recorded, outside a release-wide approval (for
  example D71, 2026-12-19).

## Summary

The summary lists every decision, D1 to D76, in order, each with the status that the decision has now.

- **D1** (**Approved (owner)**, rationale accepted for 0.1.0): Manifest paths in the `.nupkg`. Use
  `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`; no `spdx_2.2`; no in-zip
  `.sha256`.
- **D2** (Accepted for 0.1.0): Pack hook. After `Pack`, embed into the produced `.nupkg`; the pack output item is
  required, with no guessed path.
- **D3** (Accepted for 0.1.0): Decoration file format. YAML (JSON accepted), strict v1 profile, string scalars unless
  the schema types them.
- **D4** (Accepted for 0.1.0): SPDX version string. Always write `SPDX-2.3`; 2.2 to 2.3 is a revision (new namespace,
  information diagnostic).
- **D5** (Accepted for 0.1.0): License from `licenseUrl` or a license file. NuGet's expression URL is declared; other
  table URLs are concluded; license files carry their text and a content-hashed `LicenseRef`.
- **D6** (**Approved (owner)**): Capturing and classifying all dependencies. The SBOM records every dependency (direct
  and transitive, shipped, bundled and build-only) by default; each is classified from shipping evidence, so consumers
  can tell shipped from build-only; including build-time components is configurable (default include); Build maps to
  `BUILD_TOOL_OF`; every shipped binary maps to a component.
- **D7** (Accepted for 0.1.0): Timestamp source. `SbomMarkTimestamp`, then NuGet `DeterministicTimestamp`, then
  `SOURCE_DATE_EPOCH`, then now; zip entry times are copied from NuGet's own entries.
- **D8** (**Approved (owner)**, details accepted for 0.1.0): SBOM identity (CycloneDX `serialNumber`, SPDX namespace).
  UUIDv5 over the artifact type and the package identity including the version; the format is excluded; DEMA sets its
  own namespace base.
- **D9** (**Approved (owner)**, amended by D52): Core target frameworks. Originally `netstandard2.0;net10.0;net11.0`;
  since D52 the core targets `net10.0;net11.0` only. MSBuild still runs the tool out of process.
- **D10** (Accepted for 0.1.0): `Microsoft.Sbom.Targets` properties. The identity comes from the produced nuspec; both
  spellings of the properties (`SbomGeneration*` and the dead `SBOMPackage*`) are accepted, the dead names with a
  warning, and only cross-checked; the supplier properties are honored.
- **D11** (Accepted for 0.1.0): Supplier and manufacturer of dependencies. Supplier from `authors` (marked inferred);
  manufacturer `{authors, projectUrl}`; decorations can correct either or declare it unknown.
- **D12** (Accepted for 0.1.0): Payload entries and path safety. Exclude the OPC parts, the signature, `_manifest/**`
  and directory entries (case-insensitively); reject unsafe or case-colliding paths. Amended 2026-12-09 (owner request):
  confined reads of untrusted package paths through FileScope on `net10.0` and `net11.0`.
- **D13** (Accepted for 0.1.0): Diagnostic code format. `SBM` + 4 digits, grouped by area.
- **D14** (Accepted for 0.1.0): CycloneDX containment. Files nested under their container; bundled components at top
  level and in the container's `dependsOn`, plus `compositions` assemblies.
- **D15** (Accepted for 0.1.0): Public API discipline. Everything stays in `PublicAPI.Unshipped.txt` until 1.0.
- **D16** (Accepted for 0.1.0): Dogfooding bootstrap. The first pre-release was built with the pinned, pilot-proven
  alpha; fresh packages are tested separately.
- **D17** (Accepted for 0.1.0): PR breakdown. 9 SbomMark PRs: Core split in two, generation and MSBuild split in two,
  the pilot alpha after the CLI is complete.
- **D18** (Accepted for 0.1.0): CLI exit codes. 0 pass; 1 error or failed gate; 2 unknown help topic.
- **D19** (Accepted for 0.1.0): Artifact lifecycle. Failure-atomic replace; exclusive lock; SbomMark owns exactly two
  entries (plus the notices entry when requested, D25); no `.snupkg` changes; artifact-hash sidecars only after final
  signing.
- **D20** (Accepted for 0.1.0): Input authority and completeness. One authoritative source per fact; explicit TFM/RID
  binding per assets file; cross-check against the nuspec; unknown and known-empty graphs are distinct.
- **D21** (Accepted for 0.1.0): Revision and preservation. Defined origin and revision states; upgrades and edits are
  revisions; no-op keeps the identity; foreign ids kept; signatures removed on change.
- **D22** (**Approved (owner)**, details accepted for 0.1.0): BSI TR-03183-2 v2.1.0 population and conformance. Populate
  every derivable BSI field always; a BSI check at generation (warnings) and as a `check` profile; CycloneDX only.
- **D23** (**Approved (owner)**): Concluded (distribution) license. Not set for
  third-party packages by default; set from decorations, the URL table, first-party subjects, or an explicit opt-in that
  copies declared with provenance.
- **D24** (Accepted for 0.1.0): CycloneDX 1.7 input. Read 1.7; write 1.6 only, with warnings for 1.7-only data.
- **D25** (**Approved (owner)**; details accepted for 0.1.0): Markdown reports and third-party notices generated from
  the SBOM. Never hand-maintain dependency lists, versions or notices. A dependency report (name, version, license,
  supplier and purl, with grouping and filtering) and third-party notices (names, licenses and the required texts,
  without versions) are generated from the SBOM by the CLI `report` command and by MSBuild at build time; the notices
  can be embedded in the package.
- **D26** (**Approved (owner)**): SBOM signing. No signing in v1 (0.x): embedded SBOMs rely on the NuGet package
  signature; sidecars on release attestations; JSF is revisited later.
- **D27** (Accepted for 0.1.0): Identifier normalization and uniqueness. Canonicalize purls per type; deduplicate NuGet
  ids case-insensitively; normalized versions; `repository_url` for non-nuget.org feeds; enforce unique `bom-ref` and
  SPDXID.
- **D28** (**Approved (owner)**): Multi-project repositories and first-party components. Packable project
  references that become package dependencies are NuGet dependency components; bundled project references are
  contained components with their dependencies; unpublished internal projects are first-party components without a
  NuGet purl; every package's SBOM is self-contained, with the same identity for the same component across sibling
  SBOMs. Cross-links to sibling SBOMs are replaced by merging (D32).
- **D29** (**Approved (owner)**): Format types are SbomMark's own. CycloneDX and SPDX JSON are read and written through
  SbomMark's own internal models of the official schemas; no project references a third-party SBOM format library or
  a package under a fee agreement or EULA; internal format adapters are the extension point for new serializations.
- **D30** (Accepted for 0.1.0, PR 10): Installer SBOMs hash the bytes that the MSI installs, taken from its
  administrative image (`msiexec /a`); anything else is labeled as fallback evidence.
- **D31** (**Approved (owner)**): Detectors. Dependency detection is an extension point of the core library: a
  detector turns one kind of evidence into components, dependency edges and provenance. SbomMark ships standard
  detectors (the `project.assets.json` logic first) and a public plugin interface; each component records the
  detectors that produced it.
- **D32** (**Approved (owner)**): Merge referenced SBOMs. An SBOM that a dependency carries is merged into the
  generated SBOM (its components and relationships, under the dependency), not linked with BOM-Link or
  `externalDocumentRef`; the rules cover matching, duplicates, conflicts, provenance, trust and depth.
- **D33** (**Approved (owner)**, 2026-12-11): Evidence is independent of the subject. Every evidence option works with
  a package, a folder and an installer; no new subject kinds.
- **D34** (**Approved (owner)**, 2026-12-11): The `nuspec` detector and the default detector set. The dependencies that
  a package's own nuspec declares are a standard detector, and the default set is the standard detectors whose
  evidence exists.
- **D35** (**Approved (owner)**, 2026-12-11): `packages.config` reading rules: both folder layouts, a walk into the
  package folder, every listed entry is direct.
- **D36** (**Approved (owner)**, 2026-12-11): Linkage vocabulary `static` and `dynamic`, with the basis of the claim,
  inferred from package content; SPDX `STATIC_LINK` and `DYNAMIC_LINK`.
- **D37** (**Approved (owner)**, 2026-12-11): Build tools are declared, never probed: a repeatable decoration file and
  a variable file that carries the captured versions.
- **D38** (**Approved (owner)**, 2026-12-11): Bring your own SBOM with a role: `contained` (default), `subject` or
  `depends-on` first.
- **D39** (**Approved (owner)**, 2026-12-11): Small fixes that unblock native packages: the root rule of
  Microsoft's SPDX, `STATIC_LINK` and `DYNAMIC_LINK` on reading, static libraries as content, native framework names.
- **D40** (**Approved (owner)**, 2026-12-11): Owner answers that refine D31 and D32: the provenance stays a comma-joined
  list, no third-party detector loading from the tool or MSBuild, the embedded SBOM discovery globs, and no supplier
  in the conflict facts.
- **D41** (**Accepted (orchestrator, owner-delegated)**, 2026-12-11, PR 14b): Folders and installers run the detectors
  through one graph stage that the package engine shares; SBM3028 is only for a named detector that cannot apply.
- **D42** (**Accepted (orchestrator, owner-delegated)**, 2026-12-11, PR 14b): What PR 14b infers (linkage, development
  scope, extraction of `_manifest`, the repository boundary) where D35 and D36 leave it open.
- **D43** (**Accepted (orchestrator, owner-delegated)**, 2026-12-11, PR 14c): Roles of input SBOMs, scopes, declared
  linkage and shared decoration.
- **D44** (**Accepted (orchestrator, owner-delegated)**, 2026-12-12, PR 14d): The MSBuild hook for projects that are
  not SDK-style (on by default, no second opt-in switch).
- **D45** (**Accepted (orchestrator, owner-delegated)**, 2026-12-12, PR 15): The restore graph of a folder or an
  installer (`--assets`), the hooks that pass it (WiX and vcxproj with `PackageReference`), and the information for a
  single-file bundle.
- **D46** (**Accepted (orchestrator, owner-delegated)**, 2026-12-12): Hardening of the reads of untrusted package data
  and the single source of the link type (the Phase 8 review).
- **D47** (**Accepted (owner)**, 2026-12-12): SbomMark embeds its own SBOMs with its own pack hook, built from the
  working tree (self-hosting, in place of Microsoft.Sbom.Targets). The restore data of a bundled project
  (`SbomAssetsBinding.Bundled`) attributes everything that a package ships under `tools/`; a published sibling takes the
  version of the release (`id=version` to name another); the MSBuild tasks can run in a task host process
  (`SbomMarkTaskHost`), which the self-hosted build uses so that MSBuild never locks the task assembly.
- **D48** (**Accepted (orchestrator, owner-delegated)**, 2026-12-12): Ownership of byte-identical payload files (a
  development dependency never owns one; the path of the package file and the graph decide among the others), no SBOM
  of a development dependency is merged, the version of a sibling project comes from the nuspec, a feed never reaches a
  package URL unless it is a web address, `files` in decoration overrides and no SBM3016 for decorated binaries, the
  embedded SBOM exemption of the hash rules, and the NTIA rules for build-only components (the rule-specific NTIA
  exemption is replaced by the general scope of delivery of D54).
- **D49** (**Accepted (orchestrator, owner-delegated)**, 2026-12-12, pilot findings): `TreatWarningsAsErrors` applies to
  the SbomMark warnings, which the tasks and the targets make errors themselves; the package of a `NuspecFile` project
  is found through the nuspec when the NuGet of the SDK reports another name.
- **D50** (**Accepted (orchestrator, owner-delegated)**, 2026-12-12): An unresolved license of a build-only or
  development component is the information SBM3045, not the warning SBM3004, so the repository needs no
  `WarningsNotAsErrors` stopgap; the build scripts fail on a failed pack and stop stale MSBuild nodes first.
- **D51** (**Accepted (orchestrator, owner-delegated)**, 2026-12-12): A bundled tool is found by every name of its
  project (the file name and the `AssemblyName`, not only the package id), an internal project gets a generic package
  URL and the hash of its assembly, SBM3004 is evaluated after the decoration, SBM4007 is information, and a failed
  generation deletes the package that it was given.
- **D52** (**Approved (owner)**, 2026-12-13): The core library targets `net10.0;net11.0` only. `netstandard2.0` is
  dropped from the core (reverses the core target of D9); the MSBuild task stays `netstandard2.0`.
- **D53** (**Accepted (orchestrator, owner-delegated)**, 2026-12-13): The rollout minors: a bundled project owns every
  output named after its assembly (symbols included), `sbommark {command} --help` prints the help of that command,
  SBM3004 and SBM3045 are reported once per package id, and the SBM7213 difference between the pack and `check` is
  by design (D51) and documented.
- **D54** (**Accepted (orchestrator, owner-delegated)**, 2026-12-13): The component rules of every conformance profile
  evaluate the components that ship by default, with a strict opt-in and one `SBM7307` information that counts the
  skipped ones; and a project states reviewed per-package license conclusions with `SbomMarkConclude` items (provenance
  `review`, a required reason, `SBM3046` to `SBM3048`), which rank below a decoration and above the license table and
  `SbomMarkConcludeFromDeclared`.
- **D55** (**Accepted (owner)**, 2026-12-13): The `SbomMarkConclude` item of D54 takes a NuGet version range in
  `Version` (a bare version stays exactly that version, unlike NuGet) and an optional `Declared` license that guards the
  conclusion (`SBM3049` when the package no longer declares it, `sbommark:licenseReviewedDeclared` records it).
- **D56** (**Accepted (orchestrator, owner-delegated)**, 2026-12-13): The CycloneDX writer writes the declared and the
  concluded license as acknowledged license objects, one per identifier, when each is a single identifier or an `AND`
  of identifiers (at least one an `AND`), so that the declared license survives (no `SBM2003`, no `SBM7214`); `OR` and
  `WITH` keep the single expression and `SBM2003`. The reader already joins the objects with `AND`.
- **D57** (**Accepted (orchestrator, owner-delegated)**, 2026-12-14): A CycloneDX `licenses` array that mixes license
  objects with an expression (or holds several expressions, or both in one entry) is invalid; the reader reports it as
  the warning `SBM1107` and still reads every entry of a component (a file keeps its first and counts the rest), so that
  no license is lost and a later save never changes the meaning silently.
- **D58** (**Accepted (orchestrator, owner-delegated)**, 2026-12-14): A CycloneDX component with `scope: excluded` that
  no relationship reaches gets a build (or development) depends-on relationship from the subject when it is read, so the
  conformance rules skip it by default, CycloneDX writes it as excluded again and SPDX as `BUILD_TOOL_OF`; this closes
  the known gap of D54.
- **D59** (**Accepted (orchestrator, owner-delegated)**, 2026-12-14): Embedded data: the `data` kind is written as
  `primaryPackagePurpose` OTHER in SPDX with the kind in the package comment (SBM2019, information), relationship
  comments are kept in CycloneDX in a component property (SBM2002 is no longer raised), and assembled content (a
  component reached by a `contains` or `derived-from` edge, with no file of its own) is exempt from SBM7205, SBM7208
  and SBM7209.
- **D60** (**Accepted (orchestrator, owner-delegated)**, 2026-12-14): A derived-from relationship (SPDX
  `DESCENDANT_OF`, CycloneDX `dependsOn` plus the property `sbommark:derivedFrom`) for data adapted from an upstream
  source; the source ships, so its attribution applies.
- **D61** (**Accepted (orchestrator, owner-delegated)**, 2026-12-14; accepted for 0.1.0): The 0.1.0 readiness review of
  the core library and the tool: seventeen self-validation tests that cover the failure paths, `--results` only with
  `--validate`, `report` reading a package like the other commands (SBM6001, SBM3007), validated format lists,
  snapshots of the option lists, and the truthful text of SBM3006.
- **D62** (**Accepted (orchestrator, owner-delegated)**, 2026-12-14; accepted for 0.1.0): Builds of one checkout: a
  private publish folder per pack, no lock between build processes (parallel packs of one solution are supported, two
  builds of one checkout are not), settings that a response file cannot carry go on the command line, a missing .NET 10
  runtime is SBM5004, real Visual Studio and C++ builds are a known limitation, and the development dependency is not
  private unless the reference says so.
- **D63** (**Accepted (orchestrator, owner-delegated)**, 2026-12-15; for 0.1.1): The quality of the merge of an embedded
  SBOM (refines D32, D40 and D20): the completeness that the SBOM states about its own package is recorded by the merge
  and decided on the final graph, after the plugins and the decorations (a complete statement only while that graph adds
  nothing to the list that it called complete, our own statement never replaced), a supplier that the SBOM states gets
  the supplier source `embedded-sbom` and replaces one that was only inferred, and `sbommark:sourceSbom` is four stable
  fields (source, format, path, document identity; UTF-8 percent-encoded) without the time of the SBOM.
- **D64** (**Accepted (owner)**, 2026-12-15; for 0.1.1): The dependency report table has the columns Name, Version,
  License and Supplier; the Purl column is opt-in (`--purl`, `--report-purl`, `SbomMarkReportPurl`,
  `SbomReportOptions.IncludePurl`).
- **D65** (**Accepted**, 2026-12-15; for 0.1.2): Decoration overrides can set `source` (an absolute http, https or git
  address) and `description`, which replace the detected values (extends D3; no new diagnostic, SBM4009); a supplier
  that a decoration sets is tagged `sbommark:supplierSource=decoration` (extends D11 and D63; fixes the 0.1.1 gap).
- **D66** (**Accepted (owner)**, 2026-12-16; for 0.1.3): The comma-separated nuspec `authors` that D11 infers as the
  supplier and manufacturer are written as a comma-and-space list (one helper, no invisible characters; given values
  unchanged), and the tables of a grouped dependency report leave out the grouped-by column (the Purl column of D64
  stays last).
- **D67** (**Accepted (owner)**, 2026-12-16; for 0.1.4): A first-party project of the same build that ships in the
  package, folder or installer (a bundled published or internal project) states its dependencies and contents
  `complete` on the basis of the root, decided on the final graph by the one function of D63 (a decoration that adds an
  unlisted dependency or file, or a plugin, drops the claim), and carries all hashes of its shipped assembly from the
  payload (the D51 convention extended to published projects, with the assembly's file name and classification);
  provenance `sbommark:completenessSource=build` and `sbommark:hashSource=payload`. Third-party packages,
  build-only references and the embedded-SBOM carry-through are unchanged (refines D28, D51, D53 and D63).
- **D68** (**Accepted for 0.1.5**, 2026-12-17; patch release chosen by the owner): A published project of the same build
  (a package dependency or a bundled published project) carries the license of its own project, as the build states it,
  and `NOASSERTION` with SBM3004 when none is stated, never the license of the package that is built; an internal
  project that is never published keeps the license of the package. The additive input is
  `SbomGenerationOptions.ProjectLicenses` (`SbomProjectLicense`), the tool option `--project-license` and the MSBuild
  task parameter `ProjectLicenses`, which the extension fills by evaluating the projects of the restore graph (fixes
  D28; refines D5, D23, D50, D51 and D54). The decision also records, as not changed, that a runtime package shown as
  excluded with SBM3016 in a pilot was a stale publish folder, not a defect. **Fixed in 0.1.6**: a published sibling
  also carries its own concluded license (and its provenance) from its own decoration, so a bundling or dependent
  package no longer shows it without a conclusion (SBM7207) or needs a per-sibling override keyed on a `LicenseRef-`
  hash.
- **D69** (**Accepted for 0.1.6**, 2026-12-17; owner-approved): The components that the SBOM of a dependency package
  brings are classified by delivery evidence, generically and for no particular upstream: declared (the nuspec of the
  dependency or the restore graph lists the package: unchanged), build-only (positive evidence: an upstream scope of
  `excluded`, or a nuspec dependency whose `include` and `exclude` leave no compile, runtime or native asset: left out,
  as before), and upstream-asserted (neither: kept and labeled `sbommark:delivery=upstream-asserted`). A merged
  component that states no supplier gets one from its authors, marked inferred. A conformance finding that only an
  upstream SBOM causes is reported apart as SBM7308 (warning, the default), SBM7309 (error) or SBM7310 (information,
  ignored) by the gate `SbomMarkUpstreamConformance` (`--upstream-conformance`, `SbomUpstreamConformance`); a finding
  about the project's own components keeps its rule code and the strict gate. SBM3031 counts build-only and unreached
  components apart, and SBM3050 reports the kept components (refines D6, D11, D32, D54 and D63; D67 and D68 unchanged).
- **D70** (**Accepted (orchestrator, owner-delegated)**, 2026-12-19; bug fixes): In SPDX, `BUILD_TOOL_OF` and
  `DEV_DEPENDENCY_OF` relate a tool or development dependency only to a component that ships; a dependency of a
  component that does not ship is `DEPENDS_ON`, and a dependency that only such components reach carries its scope in
  the package comment line `sbommark:dependencyScope`, which the reader gives back to those relationships. A component
  with complete dependencies and no runtime dependency states `DEPENDS_ON NONE` even when tools relate to it, as the
  `complete` composition of CycloneDX does (refines D6 and D20).
- **D71** (**Accepted (owner)**, 2026-12-19): YAML parsing with SharpYaml. The decoration file and the license policy
  file are read with SharpYaml (a plain version; an exact pin until 2026-12-30) instead of YamlDotNet, only through the
  `YamlLoader` unit, within fixed
  bounds: at most 64 levels of nesting, no alias ever expanded in a decoration (the strict profile rejects them from
  the parsing events), at most 100,000 alias-expanded nodes in a license policy (the bounded deserializer, never the
  model loader); text only, positions converted in one place, repeated keys detected by SbomMark, and tags outside the
  YAML 1.2 Core schema rejected in a policy. No new diagnostic code and no public API change (amends D3).
- **D72** (**Accepted (orchestrator, owner-delegated)**, 2026-12-20; bug fix): An extracted SPDX document gets its new
  namespace under the namespace base of the embedded document, the embedded namespace without its last path segment, or
  under the default base when that is not an absolute http or https URI without a query or a fragment;
  `extract --namespace-base` and `SbomExtractOptions.NamespaceBase` of `NupkgSbom.Extract` set the base explicitly
  (SBM3011 when invalid, no file written); the CycloneDX revision is unchanged (refines D19 and D21; D8 unchanged).
- **D73** (**Accepted (orchestrator, owner-delegated)**, 2026-12-20; hostile input): Damaged and hostile input is
  reported with its diagnostic code, and the internal error SBM9001 is always a defect, never a design outcome. Fixed
  limits: a license expression nests at most 64 levels of parentheses (deeper is an invalid expression), and an SBOM
  embedded in a package is read for at most 16 MiB, and at most 32 SBOMs and 32 MiB of them from one package, only the
  SBOMs that are used being read (beyond is SBM3007). Chains of one license operator are balanced
  trees; strings with an unpaired surrogate escape are SBM1002 and a null element of an array that a format defines
  SBM1003 (a member that the format does not define keeps it); every zip reader failure
  is SBM3007; glob and policy patterns are matched by the non-backtracking engine (a pattern too large for it is an
  invalid value); assets and dependency manifest entries without an identity are malformed; purl subpath segments that
  decode to dots are dropped. Readers of untrusted input are fuzz tested with SharpFuzz and libFuzzer. No new diagnostic
  code and no public API change. The direct reads of files that the caller names (an SBOM to load, a decoration or
  license policy file, the dependency manifests of a payload folder) are not size-limited yet (GitHub issue #71).
- **D74** (**Accepted (orchestrator, owner-delegated)**, 2026-12-26; GitHub issue #75): The subject of a folder or an
  MSI SBOM can state its own license, package URL and home page with `generate --subject-license`, `--subject-purl` and
  `--subject-url` (`SbomGenerationOptions.SubjectLicense`, `SubjectPurl` and `SubjectUrl`); a decoration override of the
  license outranks the option, so there is no conflict to report; an invalid value is the error SBM3051; the options
  apply to a folder or an MSI only (a package takes them from its nuspec), and without them the SBOM is unchanged
  (refines D23, D45 and D51).
- **D75** (**Accepted (orchestrator, owner-delegated)**, 2026-12-26; GitHub issue #76): Packages that the SDK adds to a
  project that only packs a nuspec (`NETStandard.Library`, `Microsoft.NETCore.Platforms`) can be left out of the SBOM:
  `SbomMarkExcludePackage` items and `generate --exclude-package` name packages, and `SbomMarkExcludeImplicitPackages`
  (on by default for a project with a `NuspecFile` and no source file) and `generate --exclude-implicit-packages` leave
  out the implicit framework packages; only a package that does not ship is left out, a named package that ships is
  kept with the warning SBM3052, and the SBOM is unchanged when neither is used (refines D6).
- **D76** (**Accepted (orchestrator, owner-delegated)**, 2026-12-26; GitHub issues #77 and #78): The kind of the subject
  of a package follows its nuspec when the caller names none: a nuspec that declares the package type `DotnetTool` makes
  the subject an `application`, otherwise it stays a `library`; a kind that the caller or the project names (`--kind`,
  `SbomMarkSubjectKind`, or the kind that the project's `PackAsTool` or output type gives) always wins. The pack target
  of the MSBuild extension passes the kind through the internal property `_SbomMarkPackKind`, which is empty when the
  project has no kind, so the SBOM of every project that does not declare the package type is unchanged (refines D10).
  Part 2 (#78): a decoration component can take its hashes from a file (`hashes: { sha512-file: <path> }`; SHA-256 and
  SHA-512 computed when the decoration is applied, path relative to the decoration file, read only and never embedded, a
  missing file is SBM4011), and the MSBuild task skips an empty entry of the `SbomMarkDecorationVariables` property, so
  the `variables:` default of the YAML applies (items and `--variable name=` still pass an empty value).
- **D78** (**Accepted (orchestrator, owner-delegated)**, 2027-01-01; GitHub issue #93): `generate` takes the target
  frameworks and the runtime identifier of the assets files as separate options, `--framework <tfm>[,<tfm>]`
  (repeatable) and `--runtime <rid>` (once), that apply to every `--assets` value; the combined value
  `<file>;tfm=..;rid=..;bundled` keeps working unchanged, giving both forms together is an argument error, and either
  option without `--assets` is an argument error. The command line only changes: the library, the MSBuild extension
  and the SBOMs are unchanged (refines D45).
- **D79** (**Accepted (orchestrator, owner-delegated)**, 2027-01-01; GitHub issue #92): `generate` takes
  `--output-name <pattern>` for the file names of the SBOMs it writes, with the fields `{subject}`, `{version}`, `{rid}`
  and `{format}` (`cdx.json` or `spdx.json`); a literal name works, with two formats it needs `{format}`. The name must
  be a file name, checked by its shape: not empty, not rooted, no `/` or `\`, not exactly `.` or `..`, no character
  that a file name cannot hold (`a..b.json` is fine); nothing else is checked, because the host names both the output
  folder and the pattern, and the tool trusts the paths that its host names. The MSBuild property `SbomMarkOutputName`
  passes it for the sidecar files and tracks the files that the tool wrote as outputs of the incremental build
  (refines D19).
- **D80** (**Accepted (orchestrator, owner-delegated)**, 2027-01-01; GitHub issue #94): `generate` prints one summary
  line for each conformance profile instead of every finding; `--verbose` prints the findings,
  `--conformance-report <file>` writes the machine-readable JSON report `sbommark-conformance-report/1` (schema in the
  user guide and embedded in the tool), and `--conformance-fail-on none|warning|error` (default `none`) is the opt-in
  gate that fails the run with `SBM7311`. The default exit code does not change, error findings (`SBM7309`) stay printed
  and failing, and the MSBuild extension keeps one warning for each finding by passing `--verbose` unless
  `SbomMarkConformanceVerbose` is `false`. The library result groups the findings by profile, additively (refines D22,
  D69).
- **D82** (**Accepted (orchestrator, owner-delegated)**, 2027-01-01; GitHub issue #101): a conformance finding that
  cannot be avoided is accepted by a targeted, recorded waiver: one component-level rule for one component, with a
  reason and optionally a reviewer and an expiry date, stated in a decoration (`waivers:`) or in the options
  (`--waive`, the MSBuild item `SbomMarkWaive`) and recorded in the SBOM (CycloneDX component properties, SPDX `REVIEW`
  annotations), so that `check` agrees with `generate`. A waived finding is listed apart, not counted and never fails a
  gate; a stale waiver (SBM7312) and an expired one (SBM7313) are warnings; expiry is compared with the SBOM creation
  time, never the wall clock. The report schema `/1` is extended in place (amends D80).
- **D81** (**Accepted (orchestrator, owner-delegated)**, 2027-01-01; GitHub issue #95): the tool has a `validate`
  command, `sbommark validate <file>... [--profile <name>]...`, that validates CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3
  JSON files against the official JSON schemas, which are embedded in the tool, so that no network is used at run
  time. The logic is in the tool (the internal units `SbomValidator` and `SchemaValidator` of the Commands subsystem;
  SBM8001 to SBM8004, codes of the core catalog that only the tool writes), and NJsonSchema 11.6.2 (MIT) is promoted
  from a test-only tool to a runtime OTS item of the tool. The core library and the MSBuild package stay free of the
  schema engine and of its dependencies (owner correction). `validate` exits with 0 (valid), 1 (invalid) and 2 (usage
  error, including a missing file); every other command keeps exit code 1 for its errors. `validate` is the command
  word and `--validate` stays the self-test flag; the help card of the self-test no longer claims the alias `validate`
  (refines D24, D29, D73).

## Decisions

### D1. Manifest paths inside the `.nupkg`

- **Status**: **Approved (owner)**; rationale Revised. **Accepted for 0.1.0** (2026-12-14): the revised rationale is
  adopted.
- **Options**:
  1. `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`.
  2. Keep `_manifest/spdx_2.2/` (with 2.3 content).
  3. Write both 2.2 and 2.3 paths.
  4. Version-less folders.
- **Recommendation**: **Option 1**, with no `.sha256` files inside the package.
- **Why**: The folder name keeps Microsoft's `{format}_{version}` convention, and the version is true. The file names
  follow the format conventions (`*.cdx.json`, `*.spdx.json`). No fleet consumer reads `_manifest/` inside packages:
  the Repackaged and DotnetToolWrapper workflows read the on-disk `sbom-tool` output or release assets. NuGet extracts
  `_manifest/` to the global packages folder but never selects it as an asset.
- **Corrected rationale**: In-zip checksums add nothing because only a NuGet package signature (author, or nuget.org
  repository) provides integrity. The zip CRC-32 detects corruption, not tampering.

### D2. Hook point in the pack pipeline

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14).
- **Options**:
  1. Post-`Pack`, in place (read the produced `.nupkg`, embed).
  2. Pre-nuspec injection (predict the payload from items).
  3. Pack twice.
  4. Unzip, re-zip.
- **Recommendation**: **Option 1**, with these changes from the reviews:
  1. Embedding is failure-atomic and lock-protected (D19).
  2. The package path comes only from NuGet's pack output items (`_GetOutputItemsFromPack`). **There is no guessed
     `$(PackageId).$(PackageVersion).nupkg` fallback**, because `NuspecFile` packs take the id and version from the
     nuspec and `NuspecProperties`; a missing item is SBM5001.
  3. The incremental inputs include the environment (`SOURCE_DATE_EPOCH`, `DeterministicTimestamp`), the task and tool
     assemblies, all configuration, and the sidecar outputs.
  4. More than one package, symbol packages and signing order are defined in D19.
  5. A package test embeds, then runs `dotnet nuget sign`, then `dotnet nuget verify --all`, then reads the package
     with `PackageArchiveReader`.
  6. The user guide documents the NU1403 hazard (a package consumed from a local feed before embedding has a different
     content hash in lock files).
- **Why**: Unchanged: the SBOM describes what actually ships, for every packing style including `NuspecFile` (all
  Repackaged tools). Both reviews confirmed the target graph and that Microsoft's targets use the same hook.

### D3. Decoration file format

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**: **YAML 1.2 (JSON accepted), with a strict v1 profile**:
  - **Scalar typing**: every scalar is a string, except keys that the v1 schema types as boolean (only `true` and
    `false`) or integer (`[0-9]+`). No YAML core-schema resolution, so `version: 1.10` stays `"1.10"`, and `NO` is not
    `false`.
  - **Rejected**: duplicate keys, anchors and aliases, tags, merge keys (`<<`), complex keys, and more than one
    document.
  - **Variables**: `${name}` is substituted inside **parsed scalar values**, before schema validation, so a variable
    can never inject structure. `$${` escapes.
  - **Identification**: `schema: sbommark-decoration/1`, with a published JSON Schema.
- **Why**: Comments and the fleet's YAML habit (unchanged). The typing and rejection rules remove YAML's ambiguity,
  which the design review flagged.
- **Amended by D71**: The file is parsed by SharpYaml through the `YamlLoader` unit, nested at most 64 levels, and a
  NUL or another control character outside the YAML 1.2 character set is SBM4001 with its position. The profile is
  unchanged: aliases are still rejected, and an alias is never expanded.

### D4. SPDX version string and 2.2 input

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**: Always write `SPDX-2.3` (the library cannot write anything else: experiment E3). **Saving a 2.2
  source is a revision (D21)**: it gets a new `documentNamespace` and an information diagnostic (SBM1103).
- **Why**: SPDX 2.3 clause 6.5 requires a new namespace when a document changes, and the version change is a change.
- **Amended by D29**: The writer is SbomMark's own SPDX 2.3 JSON model, not a library. It writes only `SPDX-2.3`
  because SbomMark writes one SPDX version (D1), not because of a library limit; the recommendation is unchanged.

### D5. License from `licenseUrl` or a license file

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**: Three rules:
  1. **`https://licenses.nuget.org/{expr}`** is NuGet's encoding of an author-declared expression, so it becomes the
     **declared** license.
  2. **Other table URLs** (opensource.org, apache.org, fixed GitHub `LICENSE` URLs) are a determination by SbomMark,
     not a declaration. They become the **concluded** license (provenance `url-table`). The declared license stays
     `NOASSERTION`, and the URL goes into SPDX `licenseComments` (clause 7.13). Unmapped URLs give `NOASSERTION` and
     SBM3004 (warning).
  3. **`<license type="file">`**: read the text from the package folder (the subject's from the payload). The id is
     `LicenseRef-sbommark-{sanitized package id}-{first 12 hex of SHA-256 of the LF-normalized text}`, which is
     content-sensitive, so a changed text in a new version gets a new id. The text goes into SPDX `extractedText`
     (mandatory actual text, clause 10.2) and into CycloneDX `license.text`. A missing file gives `NOASSERTION` and
     SBM3015 (warning).
- **Severity**: "unresolved" is always a warning; "mapped" is always information. Never use the network.
- **Why**: SPDX 7.15: the declared license must originate from the authors. The license text is available offline. BSI
  6.1 expects `LicenseRef-<entity>-...`.

### D6. Capturing and classifying all dependencies

- **Status**: **Approved (owner)** (revised direction of 2026-12-09: nothing is omitted).
- **Owner decision**: The SBOM captures **all** dependencies: direct and transitive, shipped and runtime, bundled
  through `ProjectReference`s, **and** build-time and development-only items (analyzers, SourceLink, build tools).
  Nothing is left out. Every component is classified, so that consumers can tell shipped from build-only.
- **Finding**: `PrivateAssets="All"` controls NuGet dependency **flow**, not whether code ships. Source-only packages
  (Polyfill), bundled tool dependencies and weavers put third-party code into the shipped payload. BSI 3.2.7 counts
  embedded code as a dependency. The ApiMark 0.6.1 finding shows the cost of missing it: Microsoft's tool missed
  Antlr4, FileSystemGlobbing and Mono.Cecil, which were bundled into the package through `ProjectReference`s.
- **Classification**: Each restore-graph package, including those reached through project references, is classified
  from **evidence**:
  1. **Flows**: not `suppressParent: All` gives Runtime.
  2. **Bundled**: one of its asset files (listed in the assets `libraries[].files`, read from the package folder) has
     the same SHA-256 as a payload file. The result is Runtime plus *contains* (that payload file moves under the
     package component).
  3. **Compiled in**: the assets target lists `contentFiles` with `buildAction: Compile`. The result is Runtime plus
     the property `sbommark:linkage=embedded-source`.
  4. **Otherwise build or development only** (analyzers, SourceLink, MSBuild-only packages, test frameworks): the
     component is recorded by default, with Build scope (or Development scope for development-only items).
     Decorations can reclassify a component that SbomMark cannot detect, such as a source generator or weaver that
     ships its output.
- **Configurable (owner refinement)**: Whether build and development components are included in the SBOM is an
  option. **Default: include** (the owner wants all dependencies), classified as above. A project that wants a
  shipped-only SBOM turns it off: MSBuild property `SbomMarkIncludeBuildDependencies` (default `true`), CLI option
  `--build-dependencies include|exclude` (default `include`), and `IncludeBuildDependencies` in the generation
  options (default `true`). When it is off, the excluded packages are named in one information diagnostic (SBM3013).
  The Markdown report has its own, independent options (D25).
- **Mapping**: Shipped runtime components map to CycloneDX `scope: required` and SPDX `DEPENDS_ON`. Build and
  development components map to CycloneDX `scope: excluded` plus `sbommark:dependencyScope=build` or `development`,
  and to SPDX **`BUILD_TOOL_OF`** (clause 11: `BUILD_DEPENDENCY_OF` means Maven compile scope, which ships) or
  `DEV_DEPENDENCY_OF`; a dependency of a build or development component itself is `DEPENDS_ON` (refined by D70).
- **Direct and transitive**: Whether a component is a direct or a transitive dependency of the subject is kept
  internally and derived from the dependency graph (a component is direct when the subject depends on or contains it).
  It is not written as a new field, so it also works for SBOMs from other tools. The dependency report uses it (D25).
- **Payload attribution**: Every binary shipped in the package payload must map to an SBOM component: a dependency
  component that contains it, or the subject for the project's own assemblies. A binary that cannot be attributed
  gives the warning SBM3016. A requirement and a test (an ApiMark-shaped fixture with bundled assemblies) prove it.
- **Why**: Evidence-based classification is exact for the bundled and compiled-in cases. It never silently
  under-reports, and consumers get the complete graph with an honest shipped or build-only label for each component.

### D7. Timestamp source

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14).
- **Precedence**: `SbomMarkTimestamp`, then NuGet `DeterministicTimestamp` (when it is a date or epoch value, not
  `true` or `false`), then `SOURCE_DATE_EPOCH`, then now. Values are whole seconds UTC; the accepted epoch range is
  `[0, 9999999999]`.
- **Zip entry times**: New entries copy the `LastWriteTime` of the package's own `.nuspec` entry, which is NuGet's
  stamp in whatever mode it ran. Then they are clamped to the DOS range (1980-01-01 to 2107-12-31) at 2-second
  resolution, as NuGet's `ZipFormatMinDate` does.
- **Incremental build**: The effective values of `SOURCE_DATE_EPOCH` and `DeterministicTimestamp` are written to the
  settings file, so that a change triggers regeneration.
- **Corrected claim**: Roslyn does not read `SOURCE_DATE_EPOCH`, and the SDK 11.0.100 pack targets do not map it
  either. NuGet's accepted 2026 design maps it to `DeterministicTimestamp` in .NET 11, which is still in progress.
  SbomMark honors both and is tested on the CI SDKs.

### D8. SBOM identity

- **Status**: **Approved (owner)**; details Revised. **Accepted for 0.1.0** (2026-12-14): the revised details are
  adopted.
- **Owner decision**: The CycloneDX `serialNumber` is deterministic and derived from the package identity,
  **including the version**. The SPDX `documentNamespace` follows the same principle.
- **Derivation**:
  - `uuid = UUIDv5(ns = 8353effb-aadd-4ae3-96fd-7d19cf1ad532, name = UTF-8("sbommark-identity/1\n" + artifactType +
    "\n" + identityPurl))` (RFC 9562 section 5.5).
  - `artifactType` is one of `nupkg`, `msi` or `folder`.
  - `identityPurl` is the canonical purl with the **lowercased** name and normalized version:
    `pkg:nuget/demaconsulting.reqstream@2.0.0` (NuGet ids and release labels compare case-insensitively), or
    `pkg:generic/{name}@{version}` for MSI and folder artifacts.
  - CycloneDX: `serialNumber = urn:uuid:{uuid}`, `version = 1`.
  - SPDX: `documentNamespace = {base}/{uriEscape(name)}-{uriEscape(version)}-{uuid}`.
- **Format excluded**: The format is **not** part of the name, so the CycloneDX and SPDX files of one artifact share
  the UUID and are visibly a pair. They cannot collide, because one is a `urn:uuid` and the other an `https` URI.
- **Trade-off**: Rebuilding the same id and version gives the same serial and namespace **even if the content
  changed**. This deviates from the CycloneDX SHOULD ("unique serial number, even if the contents ... have not
  changed"), with precedent in cyclonedx-maven-plugin#603, and from SPDX 6.5 ("a new URI ... if updated") for
  unreleased rebuilds. It is acceptable because a published NuGet id and version is immutable (nuget.org forbids
  re-publishing), so the colliding documents are local or CI rebuilds that never ship together. Consumers that cache by
  serial may show stale content for a re-pushed pre-release on a private feed.
- **Opt-out**: `SbomMarkRandomIdentity=true` uses UUIDv4 (non-reproducible). The deviation is stated in the user guide.
- **Revisions**: The identity of a revision (decorated foreign document, upgrade, sidecar with artifact hash) follows
  D21.
- **Base URL (Revised)**: Default `https://spdx.org/spdxdocs`, which SPDX 6.5 allows "if the creator does not own their
  own website". **The DEMA fleet sets `SbomMarkNamespaceBaseUri` to a DEMA URI** in a shared `Directory.Build.props`,
  and so does SbomMark's dogfooding. A base with a query or fragment is rejected (SBM3011).

### D9. Core target frameworks

- **Status**: **Approved (owner)**.
- **Owner decision**: Core targets **`netstandard2.0;net10.0;net11.0`**, assuming the CycloneDX libraries support
  `netstandard2.0`.
- **Verified (experiment E16)**: `CycloneDX.Core` and `CycloneDX.Spdx` ship `lib/netstandard2.0`, `lib/net8.0`
  and `lib/net10.0` (no `net11.0`; `net11.0` resolves to the `net10.0` assets). A probe project with
  `netstandard2.0;net10.0;net11.0` that references both libraries and YamlDotNet builds with 0 warnings, using
  `IncrementalHash`, `ZipArchive` and the YamlDotNet node model. **No gap.**
- **Consequences**:
  - The `netstandard2.0` closure brings 24 packages (System.Text.Json 10.x, Microsoft.Bcl.AsyncInterfaces,
    System.Memory, System.Reflection.Emit for protobuf-net, Humanizer.Core, JsonSchema.Net and its siblings). This is
    the consumers' cost of `netstandard2.0`.
  - Language features (`required`, `init`, nullable attributes) need the Polyfill package already used in the fleet.
  - Core tests also run on `net481` (a Windows CI leg) to exercise the `netstandard2.0` build at run time.
  - **The MSBuild task still runs the tool out of process** (the design review agreed): the `netstandard2.0` Core
    makes in-process loading possible in the future, but loading System.Text.Json 10 into Visual Studio's MSBuild
    remains the conflict to avoid.
- **Amended by D29**: The CycloneDX libraries are removed, so the target frameworks no longer depend on their
  support. The `netstandard2.0` closure is now System.Text.Json and its compatibility packages
  (System.Text.Encodings.Web, Microsoft.Bcl.AsyncInterfaces, System.Buffers, System.Memory, System.Numerics.Vectors,
  System.Runtime.CompilerServices.Unsafe, System.Threading.Tasks.Extensions, System.IO.Pipelines), all under the MIT
  license; protobuf-net, Humanizer.Core and JsonSchema.Net and its siblings are gone. The target frameworks and the
  out-of-process MSBuild rationale are unchanged.
- **Amended by D52 (2026-12-13)**: The core library no longer targets `netstandard2.0`; it targets `net10.0;net11.0`
  only. The `netstandard2.0` build, its Polyfill language support, its `System.Text.Json` package reference, its
  lexical-only confinement and the `net481` test leg of the core are gone. The MSBuild task assembly stays
  `netstandard2.0` and still runs the tool out of process.

### D10. `Microsoft.Sbom.Targets` migration properties

- **Status**: Revised (the review disagreed); extended by the verified finding below. **Accepted for 0.1.0**
  (2026-12-14).
- **Recommendation**: **The subject identity (id, version) comes from the produced package's `.nuspec`**
  (authoritative, and correct for `NuspecFile` and `NuspecProperties`).
  - `SBOMPackageName`, `SBOMPackageVersion`, `SbomGenerationPackageName` and `SbomGenerationPackageVersion` are only
    **cross-checked**: a value that differs from the nuspec gives SBM5003 (warning, naming both values), and the
    nuspec wins. There are no SbomMark name or version overrides for packages.
  - `SBOMPackageSupplier` and `SbomGenerationPackageSupplier` are honored as supplier overrides.
  - **Verified finding (ApiMark PR 97)**: `Microsoft.Sbom.Targets` 4.1.13 actually reads
    `SbomGenerationPackageName`, `SbomGenerationPackageVersion` and `SbomGenerationPackageSupplier`. The `SBOMPackage*`
    properties that the DEMA template sets are dead: they have no effect, which caused the `1.0.0` and `0.0.0` root
    versions in fleet SBOMs. SbomMark accepts **both spellings** (the `SbomGeneration*` names are the live ones) and
    gives a warning (SBM5011) naming each dead `SBOMPackage*` property that a project still sets, so migrating
    projects find and remove them.
  - `GenerateSBOM=false` disables SbomMark.
  - **Migration note**: Microsoft's `GenerateSBOM` defaults to `false`, while SbomMark generates whenever it is
    referenced. This is harmless for the fleet, which sets `true`.
  - The SDK defaults `Authors` to `$(AssemblyName)`, so the supplier is never empty. SBM3006 warns when the supplier
    equals the assembly name or the package id.
- **Why**: One authoritative source for the identity, and conflicts are visible instead of silently resolved. This also
  delivers the owner's identity rule (D8).

### D11. Supplier and manufacturer of NuGet dependencies

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**:
  - **Supplier** = `Organization: {authors}` with property `sbommark:supplierSource=inferred` (SPDX: noted in the
    package `comment`).
  - **Manufacturer** (the BSI component creator) = `{name: authors, url: [projectUrl, else repository url]}`.
  - Decoration `overrides` can set either to a person or an organization, or declare it `unknown` (an explicit
    `NOASSERTION`, which suppresses SBM3006).
  - No built-in vendor table.
- **Why**: NTIA: the supplier is "the originator or manufacturer". SPDX 7.5 requires an `Organization:` or `Person:`
  prefix. BSI needs a creator email or URL, and `projectUrl` provides one offline. The `inferred` mark is honest about
  the guess.

### D12. Payload entries and path safety

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14).
- **Excluded** (compared `OrdinalIgnoreCase`, as NuGet's `PackageHelper` does): `[Content_Types].xml`, `_rels/**`,
  `package/**`, `.signature.p7s`, `_manifest/**` and directory entries (names that end in `/`). The `.nuspec` is
  included.
- **Rejected (SBM3012, error)**: rooted paths, `..` segments, drive letters, NUL or control characters, and
  **case-only collisions**, which extract ambiguously on case-insensitive file systems.
- **Ownership**: SbomMark owns exactly its two manifest entries, and the embedded notices entry when requested (D19,
  D25).
- **Amended (owner request, 2026-12-09), confined reads of untrusted paths**: the paths of package files that come from
  untrusted data (the package path and file names of the assets file, the nuspec, the license file, the notice file)
  are read through FileScope (`DemaConsulting.FileScope`, MIT) on every target of the core library (since D52 `net10.0`
  and `net11.0`; FileScope targets nothing older).
  - *How*: a read-only `Scope` rooted at the trusted package cache folder (not at the package folder, whose path came
    from the untrusted assets file), in the `within` mode, so a symbolic link, a junction or a hard link that leads
    outside the cache is refused, and the decision is made on the opened file, so swapping the package folder for a
    link after it was checked cannot move the boundary. The lexical `ConfinedPath` check stays as the pre-check, and
    keeps each path inside its package folder.
  - *MSBuild*: generation driven by MSBuild runs in the bundled `net10.0` or `net11.0` tool, out of process (D9), so
    FileScope applies there; the `netstandard2.0` task assembly only launches the tool.
  - *Refusals* are reported like a missing file, so the existing diagnostics apply (SBM3003, SBM3015, SBM3016) for
    links, escapes and hard links; the only new code is SBM3018 (information).
  - *Payload entries* are read in memory from the zip archive and never extracted, so they stay under the lexical rules
    above.
  - *Release*: the dependency was a prerelease, so a stable SbomMark core package needed a stable FileScope release
    (NuGet NU5104; see the roadmap). Resolved 2026-12-15: SbomMark 0.1.0 depends on the stable FileScope 0.1.0.
  - *Non-local file systems*: FileScope accepts only roots on a file system it identifies as local. A root refused only
    for that reason (a network share, FUSE, the overlay file system of a container) is opened again with its
    reduced-guarantees option, still `within` and read-only, so container builds keep complete SBOMs, and one
    information diagnostic, SBM3018, names the folders. Links, escapes and hard links stay refused. The threat is a
    malicious path in the assets or package data, not a race against the build.

### D13. Diagnostic code format

- **Status**: Proposed (unchanged). **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**: `SBM` + 4 digits, grouped by area (1xxx read, 2xxx write, 3xxx generate, 4xxx decoration, 5xxx
  MSBuild and packaging, 6xxx verify, 7xxx conformance, 9xxx internal). This matches the MSBuild convention for
  `NoWarn`.

### D14. CycloneDX containment

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**:
  - **Files**: nested in the `components` of their container (`metadata.component.components` for the subject's own
    files). This is standard assembly nesting, and graph tools do not need files at top level.
  - **Bundled components** (Pandoc, a bundled NuGet package): at **top level** (visible to Dependency-Track and similar
    tools), **and** listed in the container's `dependencies[].dependsOn` (BSI counts contained components as
    dependencies), **and** in a `compositions[{aggregate, assemblies}]` entry of the container.
  - `sbommark:containedBy` remains only as an SbomMark round-trip hint, and is **documented as invisible to other
    consumers**.
- **Reader rule**: An edge A to B where B is in A's assembly composition reads as *contains* plus *depends-on*
  Runtime. The limit (a pure "contains" without "depends-on" does not round-trip through CycloneDX) is documented.
- **Verification**: Downstream-consumer tests in PR 3 (official schema, `sbomqs`) and a recorded Dependency-Track
  import during the pilot.

### D15. Public API release discipline

- **Status**: Proposed (unchanged). **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**: Everything stays in `PublicAPI.Unshipped.txt` until 1.0. The analyzer still forces every API
  change into the diff.

### D16. Dogfooding bootstrap

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14). The bootstrap is historical: 0.1.0 itself is built with
  the pinned, pilot-proven pre-release (D47), as this decision records.
- **Recommendation**: The first pre-release's own packages are built with the **pinned, pilot-proven `0.1.0-alpha`** of
  `DemaConsulting.SbomMark.MSBuild`. Before the alpha, the SbomMark repository keeps `Microsoft.Sbom.Targets`.
  Separately, CI **tests the freshly built distributed packages**: the package tests consume the produced `.nupkg`
  files from a local feed and run the validators on the result.

### D17. PR breakdown

- **Status**: Revised. **Accepted for 0.1.0** (2026-12-14). The breakdown is historical; ROADMAP.md records what 0.1.0
  delivers.
- **Recommendation**: Nine SbomMark PRs (see ROADMAP.md at the repository root):
  1. PR 3, Core native dual-format.
  2. PR 4, Core foreign round trip and revision.
  3. PR 5, Generation, a `generate` CLI, and the Markdown dependency report and notices (`report`).
  4. PR 6, MSBuild embedding, and the generation of the report and notices during the build.
  5. PR 7, Decoration.
  6. PR 8, Conformance and `check`.
  7. PR 9, `verify`, `extract` and folder generation (**then the pilot alpha**).
  8. PR 10, MSI, verified against the actual installed bytes.
  9. PR 11, beta.
- **Pilot**: There are also three pilot PRs in fleet repositories, between the alpha and the beta. The pilot alpha
  requires CI validators and post-embedding package-consumption tests to be green.

### D18. CLI exit codes

- **Status**: Proposed (unchanged). **Accepted for 0.1.0** (2026-12-14): the owner directed and approved this exit-code
  contract during development, and 0.1.0 is the release that adopts it (`check --fail-on` and the help exit code 2
  implement it).
- **Recommendation**: 0 = pass; 1 = error or failed gate; 2 = unknown help topic.
- **Implementation (PR 8)**: `check` exits 1 when a finding reaches the severity of `--fail-on` (`warning` by default,
  so that any finding fails the gate; `error` fails only on errors), and when the input, a profile name or the policy
  file is invalid. Rule findings are warnings; the license policy's denied and not-allowed licenses are errors.
  **Implementation (PR 9)**: `verify` exits 1 on any finding, because SBM6001 to SBM6005 are errors, and `extract` exits
  1 when the package has no SBOM of a requested format.

### D19. Artifact lifecycle

- **Status**: Proposed (new; blocking in review). **Accepted for 0.1.0** (2026-12-14).
- **Atomic replacement**: Copy the package to `{package}.sbommark-{pid}.tmp` **in the same directory**, embed into the
  copy, flush, then `File.Replace` or rename over the original. On any failure the original is untouched and the
  temporary file is deleted.
- **Cancellation**: MSBuild cancellation kills the tool process. The tool deletes its temporary file on Ctrl+C and
  SIGTERM. Any `*.sbommark-*.tmp` older than the package is removed on the next run (SBM5010, information).
- **Concurrency**: The original is opened with `FileShare.None` for the whole read-and-replace. A concurrent writer
  gives SBM5009 (error, "package is in use"). Two projects that write the same output path are a user error and fail
  the same way.
- **Ownership**: SbomMark owns exactly `_manifest/cyclonedx_1.6/manifest.cdx.json` and
  `_manifest/spdx_2.3/manifest.spdx.json`, plus `_manifest/notices/THIRD-PARTY-NOTICES.md` when notices are embedded
  (D25), and replaces them on every run. Other `_manifest/**` entries are kept (SBM5006).
- **Multiple artifacts**: Every non-symbol `.nupkg` in the pack output items is processed independently, with its own
  nuspec identity (for example the RID-specific tool packages `{id}.{rid}`, bound to the assets target `{tfm}/{rid}`,
  D20).
- **Symbol packages**: `.snupkg` and `.symbols.nupkg` are never modified or described.
- **Signing order**: SbomMark runs before signing. A signed input gives SBM5007 (error).
- **Sidecars**: Sidecars from MSBuild (`SbomMarkSidecarDirectory`) are byte copies of the embedded SBOMs, without the
  artifact hash, written after embedding. **SBOMs that contain the artifact's SHA-512 (BSI deployable hash) are produced
  only from the final artifact after signing**, by `sbommark extract <nupkg> --output <dir>` (a revision per D21:
  CycloneDX `version: 2`, new SPDX namespace under the base of the embedded document, refined by D72).

### D20. Input authority and completeness

- **Status**: Proposed (new; blocking in review). **Accepted for 0.1.0** (2026-12-14).
- **Authoritative sources**:
  - **Payload files, hashes, file names**: the produced artifact.
  - **Subject id, version, declared license, description, project URL, repository**: the `.nuspec` inside the produced
    package.
  - **Dependency graph**: assets files, each bound to explicit target frameworks (and RIDs).
  - **Package metadata**: the package folders named in the assets file.
  - **Supplier override, SBOM author, namespace base, timestamp**: caller properties (MSBuild, CLI).
  - **Bundled third-party facts**: the decoration file.
- **Binding**: The project's own assets file binds to `$(TargetFrameworks)` or `$(TargetFramework)` (and to
  `RuntimeIdentifier` when it is set). Every additional `SbomMarkAssetsFile` item **must** carry `TargetFramework` (and
  optionally `RuntimeIdentifier`) metadata; otherwise SBM3002 (error). A bound target that is missing from the file is
  SBM3002.
- **Staleness and missing data**:
  - Each `.nuspec` dependency of each group must match a non-private direct dependency in the bound assets target, with
    a resolved version inside the range. A mismatch gives SBM3014 (warning, "assets do not match the packed nuspec:
    restore is stale or the nuspec is hand-written"). The unmatched nuspec dependency is recorded with completeness
    **Unknown** and its range in `sbommark:versionRange`.
  - A package missing from the cache keeps its graph (from the assets file) but has `NOASSERTION` metadata (SBM3003).
- **Completeness states**: Per component (its direct dependencies) and per container (its contents): **Complete**
  (restore graph and payload: the restore graph is a full transitive closure), **Incomplete**, and **Unknown**
  (decoration components unless they declare `dependencies-complete: true`; foreign components without completeness
  data). Known-empty (a complete component with no dependencies) is distinct from unknown:
  - **CycloneDX**: known-empty is an empty `dependsOn` under a `complete` composition; unknown is
    `compositions[{aggregate: unknown}]`.
  - **SPDX**: known-empty is `X DEPENDS_ON NONE`; incomplete is `X DEPENDS_ON NOASSERTION`, the explicit SPDX statement
    of known unknowns (clause 11.1); unknown is no statement at all (refined by GitHub issue #97, which wrote
    `NOASSERTION` for unknown too, so that an SPDX document stated what nobody had stated and a reader could not tell
    the two apart). Known-empty means no runtime dependency: a `BUILD_TOOL_OF` or `DEV_DEPENDENCY_OF` toward X does not
    prevent `DEPENDS_ON NONE` (refined by D70).
  - **Mapping** (the same three states in both formats, read and written; issue #97):
    - **Complete**: the CycloneDX composition `complete` (of the dependencies); in SPDX `X DEPENDS_ON NONE` when X has
      no runtime dependency.
    - **Incomplete**: a CycloneDX composition `incomplete` (on reading, any aggregate other than `complete`, `unknown`
      and `not_specified`); in SPDX `X DEPENDS_ON NOASSERTION`, with or without other dependencies.
    - **Unknown**: the CycloneDX composition `unknown` (or `not_specified`, or no composition at all); in SPDX no
      statement.
    The SPDX reader reads `NONE` as Complete and `NOASSERTION` as Incomplete, and **never overstates completeness**: a
    component without either statement is Unknown in every case (clause 11.1: omitting `NONE` and `NOASSERTION` asserts
    neither the presence nor the absence of more relationships), whether or not it lists `DEPENDS_ON` dependencies and
    whether or not the document states completeness for other components. SPDX has no statement for "the listed
    dependencies are complete", so one cell does not round-trip, in the safe direction: a Complete component with
    dependencies is written as its bare relationships and reads back as Unknown (an Unknown component with
    dependencies reads back as Unknown, as it was written). The NTIA known-unknowns rule (SBM7008) is unaffected,
    because a component with a dependency is never reported, while a completeness check that wants Complete (BSI
    `SBM7206`) reports such a component in the SPDX form, where the source did not state it.
    A component that contains a component counts as having a dependency for SBM7008 in both formats, because
    CycloneDX lists contents in `dependsOn`, where SPDX has `CONTAINS`.

### D21. Revision and preservation

- **Status**: Proposed (new; blocking in review). **Accepted for 0.1.0** (2026-12-14).
- **Origin state**: A model is either **Generated** (no source format; `SbomDocument.Format` is null until saved) or
  **Loaded** (source family and version, and source identity: serial and version, or namespace).
- **Revision triggers**: Any of: a decoration applied; a version upgrade (2.2 to 2.3, 1.4/1.5/1.7 to 1.6); an artifact
  hash added (`extract`); any other model change.
- **Revision identity**:
  - CycloneDX: keep `serialNumber`, `version` + 1.
  - SPDX: new namespace
    `{base}/{name}-{version}-{UUIDv5(ns, "sbommark-revision/1\n" + sourceNamespace + "\n" + revisionDigest)}`, where
    `revisionDigest` is the SHA-256 of the RFC 8785 (JCS) canonical JSON of the canonical model projection,
    **including the extension payloads**. Different content gives a different namespace, and the same edit is
    deterministic. The extraction writes the namespace under the base of the embedded document (refined by D72).
- **No-op**: A same-format save with no trigger keeps the identity (the bytes may still be normalized: LF, order).
  `IsModified` is computed by comparing the revision digests, not by tracking calls.
- **Foreign references**: Loaded `bom-ref`s and SPDXIDs are kept verbatim. Generated ids never collide with them
  (suffixes). `externalDocumentRefs` and references to other BOMs (`urn:cdx:` BOM-links) are kept. A new SPDX
  namespace intentionally breaks inbound references to the old document (clause 6.5).
- **Signatures**: A CycloneDX `signature` (JSF) on a loaded document is kept only on a no-op save. On any revision it
  is **removed**, with SBM2017 (warning, "signature invalidated by modification"). SPDX 2.3 has no embedded signature.
  NuGet package signatures: D19 (refuse).
- **Implementation (PR 4)**: `SbomIdentity.ForLoaded` and `RevisionDigest` implement the rules above (see the Model
  design). A same-family save is a revision when the digest differs from the digest at load time or the output version
  differs from the source version (an upgrade); a cross-family save derives the identity from the source identity,
  and from the digest as well when the document was modified. The digest numbers follow RFC 8785 (the ECMAScript
  serialization of the double; a number beyond the range of a double is laid out from its decimal digits). The extension
  bag keeps the data per element as compact JSON text of the source format, and a
  CycloneDX signature of a component or file is removed together with the one of the document.

### D22. BSI TR-03183-2 v2.1.0 population and conformance

- **Status**: **Approved (owner)**; details Proposed. **Accepted for 0.1.0** (2026-12-14): the details below are
  adopted.
- **Owner decision**:
  - Populate every BSI-required field that can be derived.
  - Check conformance both as build diagnostics during generation and as a `check` profile.
  - The check applies to CycloneDX; SPDX 2.3 can never conform, because BSI requires SPDX 3.0.1 or later.
- **Details (accepted for 0.1.0)**:
  - **Always or opt-in**: **Always** write the BSI fields and `bsi:*` properties. BSI section 3.1 permits additional
    data, and a single output shape is simpler.
  - **SBOM creator**: `metadata.manufacturer {name, url, contact.email}`: `SbomMarkAuthor` (default: the supplier),
    `SbomMarkAuthorUrl` (default: nuspec `projectUrl`, then `repository/@url`), and `SbomMarkAuthorEmail` (optional).
  - **Component creator**: `components[].manufacturer` per D11. The subject uses `SbomMarkManufacturerUrl` (default:
    the nuspec `projectUrl`).
  - **`bsi:component:filename`**: Packages: `{id}.{version}.nupkg` (lowercase, as in the package folder). Files: the
    leaf name. Subject: the artifact file name.
  - **`bsi:component:executable`, `archive` and `structured`**: Content sniffing over the first bytes, which is
    deterministic and offline: PE (`MZ`), ELF, Mach-O and `#!` mean executable; zip, gzip, tar, cab and MSI (CFB) mean
    archive; archives with a defined manifest (`.nupkg`, `.msi`, `.jar`/OPC) mean structured. The exact property
    literals come from the BSI CycloneDX property taxonomy and are confirmed in PR 3.
  - **Deployable hash**: NuGet packages: the SHA-512 from the assets `sha512`, written both to `hashes` and to
    `externalReferences[{type: distribution, url, hashes}]`. The URL is derived from `.nupkg.metadata` `source` (the
    nuget.org flat-container URL). On other feeds, no URL can be derived offline, so only `hashes` is written and the
    check flags it (decorations can add the URL). The subject's own hash exists only in `extract` sidecars (D19).
  - **Files**: Version is the containing component's version, with the property `sbommark:versionSource=container`.
    Supplier and manufacturer are inherited from the container. This satisfies NTIA checkers that iterate every
    component.
  - **Licenses**: Declared becomes `acknowledgement: declared`; concluded (distribution) becomes
    `acknowledgement: concluded` (D23). When only one expression fits (the CycloneDX 1.6 single-expression rule), the
    **concluded** expression is kept and the declared one is dropped (SBM2003).
  - **Completeness**: `compositions` per D20.
  - **Source URI**: Nuspec `repository/@url` becomes `externalReferences[{type: vcs}]` and, as the BSI mapping asks,
    `externalReferences[{type: source-distribution}]` with the same address (the reader takes a `source-distribution`
    reference as the repository when the document has no `vcs` reference). A decoration with a source archive can
    add a further `source-distribution` reference.
  - **Build diagnostics**: Generation evaluates the profiles in `SbomMarkConformance` (default `bsi-tr-03183-2`) on the
    CycloneDX output. It reports **one warning per failed rule, with a count and up to five component names**
    (SBM72xx), so the output is not flooded. Users can escalate with `WarningsAsErrors`.
  - **`check` profile**: `bsi-tr-03183-2` (the same rules), plus NTIA 2021 and CISA 2025 (draft). The rule tables, with
    TR clause references, are in the Conformance design.
- **Confirmed in PR 3, spelling corrected by the verification against the official PDF**: The property literals come
  from the BSI CycloneDX property taxonomy: `bsi:component:filename`, `bsi:component:executable` (`executable`,
  `non-executable`), `bsi:component:archive` (`archive`, `no archive`), `bsi:component:structured` (`structured`,
  `unstructured`) and `bsi:component:effectiveLicense`. The guideline spells the last one with an *s* (an earlier
  version of this decision wrote the British spelling of the last word). It is written with the concluded expression
  only when one exists (D23); it is never derived from the declared license.
- **Implemented in PR 8**: the rule tables with clause references are in the Conformance design. The rules examine the
  model, whose fields map one to one to the CycloneDX writer's placement (a round trip test pins this); an SPDX document
  gets only SBM7210; rule findings are warnings. The generation-time call runs in `SbomGenerator.Generate`, and its
  warnings are in the generation result; surfacing them as MSBuild warnings is the MSBuild PR.
- **Verified against BSI TR-03183-2 v2.1.0 (official PDF)**: every rule, clause number and requirement level was
  checked against the document. The clause numbers (4, 3.1, 5.2.1 and 5.2.2) and the field requirements were
  confirmed; the clauses are all MUST (3.1 is a MUST NOT), the guideline has no SHOULD among the data fields, and every
  rule keeps the warning severity of D13. The verification added SBM7214 (original license), SBM7215 (other unique
  identifier) and SBM7216 (SBOM URI), which are the remaining MUST fields "if they exist" of clauses 5.2.3 and 5.2.4,
  and corrected the writer in two places: the source URI is also written as a `source-distribution` reference, and the
  effective license property is spelled `effectiveLicense`. Interpretations that stay with the owner: the unknown
  completeness of SBM7206, the "if it exists" tests of SBM7212 to SBM7216, files not examined, the subject of a
  generated document exempt from SBM7208 and SBM7213, and logical components not told apart. Fields that the generator
  cannot yet populate: the file name, hash and classification of a project reference, and the source and
  deployable URIs of a package from a feed other than nuget.org (see *Generation Design*).

### D23. Concluded (distribution) license

- **Status**: **Approved (owner)**.
- **Problem**: BSI requires the distribution license, mapped to CycloneDX `acknowledgement: "concluded"`. A conclusion
  asserts that the SBOM creator determined the license. SbomMark cannot honestly do that for third-party code (SPDX
  7.13: `NOASSERTION` when no conclusion was made).
- **Options**:
  1. Concluded equals declared everywhere, with a provenance note.
  2. **Set concluded only where it has a basis; otherwise leave it unset and let the BSI check flag it.** The bases
     are: a decoration (`concluded-license`), the curated URL table (D5), first-party components (the subject, and
     components whose supplier is the SBOM author organization, because the creator is the licensor), and an explicit
     opt-in `SbomMarkConcludeFromDeclared=true` that copies declared to concluded for third-party packages with the
     provenance `declared-copy`.
  3. Never set concluded.
- **Recommendation**: **Option 2.**
- **Provenance**: Every concluded value records its basis: CycloneDX
  `license.properties[{name: "sbommark:licenseProvenance", value: decoration | url-table | first-party |
  declared-copy}]`; SPDX `licenseComments` (for example "Concluded license copied from the declared license in the
  package metadata by SbomMark; not independently reviewed").
- **Why**: Option 1 makes every SBOM assert a review that never happened, which defeats the purpose of the field and
  could mislead an auditor. Option 2 is honest by default, and BSI conformance stays one property away for an
  organization that accepts the policy "we redistribute dependencies under their declared license". Because of the
  provenance, that choice is visible in every SBOM. Option 3 blocks BSI even for first-party code, where the conclusion
  is certain.
- **Fleet suggestion**: After DEMA's own review of the policy, set `SbomMarkConcludeFromDeclared=true` in the fleet's
  shared props. Until then, the BSI check reports SBM7207 for third-party packages.

### D24. CycloneDX 1.7 input

- **Status**: Proposed (new; review finding M3). **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**: Read CycloneDX 1.7 (the library models it, BSI accepts "1.6 or higher", and dotnet-CycloneDX
  writes 1.7 by default). Write 1.6 only. Saving a 1.7 source is a revision (D21) with SBM1106 (information), and
  1.7-only data (for example Streebog hashes, `expressionDetails`) is reported with SBM2006. Writing 1.7 is a later
  decision.
- **Amended by D29**: No library models 1.7 for SbomMark any more. Reading 1.7 means extending SbomMark's own
  CycloneDX JSON model and registering 1.7 with its format adapter; the recommendation is unchanged.
- **Implementation (PR 4)**: 1.7 is read through the 1.6 types. The data that 1.6 cannot hold (the top-level `citations`
  and `formulation`, `metadata.distributionConstraints`, the component members `isExternal`, `versionRange`,
  `patentAssertions` and `cryptoProperties`, `patentAssertions` of services, `definitions.patents`, the patent and
  citation external references, `expressionDetails` and `licensing` of license expressions, and the Streebog hashes)
  is counted in the category `CycloneDX 1.7 only data` (SBM2006) or `hash algorithms` (SBM2009) and not kept. The
  formulation and the cryptographic properties are dropped as a whole because 1.7 adds values to them that 1.6 lacks.

### D25. Markdown reports and third-party notices generated from the SBOM

- **Status**: **Approved (owner)** (new direction of 2026-12-09); details Proposed. Originally review finding M4.
  **Accepted for 0.1.0** (2026-12-14): the details below are adopted.
- **Owner decision**: SbomMark produces Markdown from an SBOM for inclusion in documentation, so that DEMA never
  hand-maintains dependency lists, versions or third-party notices again. A hand-written notices file with versions was
  invalidated by the next Dependabot bump, and an SBOM is always current. Two documents are generated, both from the
  CLI (`report`) and from MSBuild during the build, so that the documentation build and the package can include them:
  - **Dependency report**: a Markdown table of components with name, version, license, supplier and purl, with options
    for the heading depth, grouping (by license or supplier) and filtering. It is suitable for OTS design documents,
    user guides and release notes. Two independent options control what is listed (details below).
  - **Third-party notices**: the names, licenses and required notice or license texts of the redistributed components,
    **without versions**, referring to the embedded SBOMs for the exact versions. Because the document has no
    versions, a dependency update does not invalidate it.
- **Why**: The Tool and MSBuild packages redistribute CycloneDX.Core and CycloneDX.Spdx (Apache-2.0, with an upstream
  `NOTICE`), protobuf-net, JsonSchema.Net, Humanizer.Core, YamlDotNet and others. Apache-2.0 section 4(d) and the MIT
  notice requirement need the license texts and any upstream `NOTICE` content to travel with the redistribution.
- **Amended by D29**: After D29 the packages no longer redistribute CycloneDX.Core, CycloneDX.Spdx, protobuf-net,
  JsonSchema.Net or Humanizer.Core; the list above is the motivating example as of the decision date. The need for
  generated notices is unchanged.
- **Report options (owner refinement; explicit and documented in the API, the MSBuild properties and the CLI)**:
  1. **Direct or transitive**: `Dependencies` lists direct dependencies only (`direct`) or direct and transitive
     dependencies (`all`). **Recommended default: `direct`**, because the report in a design document or user guide
     should name the dependencies that people chose; the complete list is always in the SBOM, and `all` is one option
     away. Whether a dependency is direct comes from the dependency graph (D6).
  2. **Build and development components**: `IncludeBuildDependencies` lists the build-time and development-only
     components (analyzers, SourceLink, build tools) **in a separate section** after the shipped components.
     **Recommended default: off**, so the default report lists what ships. This is independent of the option that
     decides whether the SBOM contains them (D6, default include), so one SBOM can serve both kinds of report.
  3. The options are independent: for example `all` with build components listed gives the full graph in two sections.
  4. The third-party notices ignore these options: they always cover every redistributed component, direct and
     transitive, because redistributed code needs its notice whatever its depth.
- **Details (accepted for 0.1.0)**:
  1. The report generator is a Core capability (the Reporting subsystem) with a public entry point on `SbomDocument`
     that takes an options object. The CLI `report` command, the MSBuild generation and other embedders all use it.
  2. The notice and license texts come from the SBOM itself: the generator records the text of each package's license
     file and any `NOTICE` file that the package folder holds (offline), and the notices generator adds the standard
     text of an SPDX-listed license when no package text exists, and the standard text of each license exception of a
     `WITH` expression (for example `LLVM-exception` of `Apache-2.0 WITH LLVM-exception`; GitHub issue #98: the
     exception is part of the terms of redistribution), as its own subsection with its own list of users. The exception
     texts are embedded from the same SPDX License List release as the identifiers. The notices therefore need no
     network access.
  3. MSBuild writes both documents to configured files during the build (so the documentation build can include them)
     and, when requested, embeds the notices into the package as the entry
     `_manifest/notices/THIRD-PARTY-NOTICES.md` (an owned entry, see D19). The packages of SbomMark itself do so.
  4. The notices cover the components that the package redistributes (those it contains, plus embedded source), not
     the packages it merely declares as NuGet dependencies, and exclude first-party components (the subject and the
     components of the SBOM author organization, D23). The `ThirdPartyOnly` report filter uses the same
     classification.
  5. A CI check of SbomMark verifies that the package notices were generated from the package SBOM, so a new
     dependency without a notice cannot ship.
- **Phasing**: The report generator and the CLI `report` command arrive with generation (PR 5), because the fleet
  documentation needs them early; the MSBuild generation and the embedded notices arrive with the MSBuild embedding
  (PR 6).

### D26. SBOM signing

- **Status**: **Approved (owner)** (review finding M8). No SBOM signing in v1; a later option.
- **Recommendation**: BSI section 8.1.15 says SBOMs "should" be signed. For 0.x:
  - Embedded SBOMs rely on the NuGet package signature (the nuget.org repository signature or an author signature),
    which covers every entry.
  - Sidecars rely on the release pipeline's attestations (GitHub artifact attestations).
  - SbomMark adds no CycloneDX JSF signing in 0.x. It is revisited when a buyer asks.

### D27. Identifier normalization and uniqueness

- **Status**: Proposed (new; review findings M6 and M7). **Accepted for 0.1.0** (2026-12-14).
- **Recommendation**:
  - **Purls** are canonicalized per type: `github` lowercases the namespace and name; `nuget` preserves case but keys
    are deduplicated case-insensitively across assets files, using the NuGet-normalized version. `repository_url` is
    added when the `.nupkg.metadata` source is not nuget.org. Invalid purls in decorations give SBM4009.
  - **`bom-ref` and SPDXID uniqueness** is enforced by the writers (the schemas do not enforce it). Duplicates in input
    give SBM1102.

### D28. Multi-project repositories and first-party components

- **Status**: **Approved (owner)** (new direction of 2026-12-09).
- **Problem**: A repository such as SbomMark packs several packages from several projects that reference each other. A
  project reference can become a NuGet dependency, can be bundled into the package, or can be an internal project that
  is never published. Microsoft's tool treated these inconsistently (the ApiMark 0.6.1 finding), and sibling SBOMs of
  one release must agree with each other.
- **Packable project references that NuGet turns into package dependencies** (library to library): they are listed as
  normal NuGet dependency components, with `pkg:nuget/<Id>@<built version>` and `DEPENDS_ON`, and their transitive
  dependencies are included. The version recorded is the version actually built against, even when the nuspec range
  is `>=`.
- **Bundled project references** (tool, MSBuild and MSI packages that ship the referenced DLLs): they are listed as
  **contained** components (SPDX `CONTAINS`, CycloneDX nested components) plus all their dependencies, marked as
  shipped (D6).
  - If the referenced project is also published as a package in the same release, it uses its real identity
    (`pkg:nuget/<Id>@<version>`), so that it matches that package's own SBOM.
  - If it is internal and never published (for example ApiMark.Core), it is a **first-party component**: supplier
    DEMA, the repository license, the release version, and **no NuGet purl**.
- **Self-contained SBOMs**: each package's SBOM repeats its dependencies and does not rely on sibling SBOMs.
- **Same identity everywhere**: the same component has the same purl and `bom-ref` in all sibling SBOMs of a release.
- **Optional cross-links** (deferred item, **replaced by D32**, 2026-12-10): a CycloneDX BOM-Link external reference
  to a sibling SBOM, and an SPDX `externalDocumentRef` only when the checksum can be obtained, were planned. They are
  not written and no option for them is planned: external references do not transport well, so a referenced SBOM is
  merged (D32). Siblings are treated as follows. A sibling that is a project reference is described by the rules of
  this decision from the restore graph, and no sibling SBOM is read, so that there is no build-order dependency
  between packages and the identities still agree (D8, D27). A sibling that is consumed as a package, with an SBOM
  inside it, is merged like any other referenced SBOM (D32). The original wording follows for the record: the targets
  were to be computed from the deterministic serial number and namespace (D8); the folder generation of PR 9 uses
  the project reference rules of this decision.
- **Provenance**: first-party components carry the property `sbommark:provenance=built-from-source` (built from source
  in this build), so that they are not mistaken for downloaded components.
- **Edge cases**:
  - Projects with differing versions in one repository: each component uses the version of its own build.
  - A bundled DLL whose target framework differs from the target framework set of the published package: the contained
    component records the framework of the DLL that is actually shipped (`sbommark:targetFrameworks`), not the
    published package's set.
  - Internal non-packable projects are first-party components when bundled, and are not listed otherwise.
  - No self-referencing entry and no `0.0.0` version: the subject never appears as its own dependency, and a component
    without a resolvable version is reported (SBM3017) instead of being written with `0.0.0` (the ApiMark 0.6.1 defect).
- **Worked example**: SbomMark's own three packages:

  | Package | Dependency components | Contained (shipped) components |
  | --- | --- | --- |
  | Core | CycloneDX.Core, CycloneDX.Spdx, YamlDotNet | Polyfill (embedded source) |
  | Tool | none from sibling packages | Core, the Core dependencies |
  | MSBuild | none from sibling packages | Tool, Core, the Core dependencies |

  Core is published as `DemaConsulting.SbomMark`, so wherever the Tool and MSBuild SBOMs contain it they use
  `pkg:nuget/DemaConsulting.SbomMark@<version>`, the identity in the Core SBOM. The Tool project is also published,
  so the MSBuild SBOM uses its real identity too. Each of the three SBOMs lists the third-party components that it
  ships, so none depends on another.
- **Verification**: a package test builds a fixture repository with a library-to-library reference, a bundled
  published project, a bundled internal project and a bundled DLL with a different framework, and checks the
  identities across the sibling SBOMs. SbomMark's own three packages serve as the dogfood test (D16), and the pilots
  check the real repositories.
- **Amended by D29**: In the worked example the Core row's dependency components are now System.Text.Json (for
  `netstandard2.0` only) and YamlDotNet (from PR 5), not CycloneDX.Core and CycloneDX.Spdx. The rules are unchanged.
- **Fixed in 0.1.5 (D68)**: the license of a project component. A published sibling (a package dependency or a bundled
  published project) has the license of its own project, as stated by the build, and `NOASSERTION` when none is stated;
  only an internal project that is never published keeps the license of the package, as this decision always said.
  **Fixed in 0.1.6 (D68)**: a published sibling also carries its own concluded license, from its own decoration.

### D29. Format types are SbomMark's own; no third-party SBOM format libraries

- **Status**: **Approved (owner)** (2026-12-09).
- **Problem**: CycloneDX.Core and CycloneDX.Spdx 12.1.2 depend on JsonSchema.Net 9.3.0 or later, which, together with
  JsonPointer.Net 7.x and Json.More.Net 3.x, is distributed under the json-everything Open Source Maintenance Fee
  (OSMF) EULA adopted on 2026-02-01 (license file `OSMFEULA.txt`, license acceptance required). Inside the libraries
  only their schema validators use JsonSchema.Net; SbomMark uses only their serializers. Shipping or building against
  such a package would place obligations on DEMA and on every consumer of the core package.
- **Decision**:
  1. SbomMark reads CycloneDX 1.4 to 1.7 JSON (D24) and writes CycloneDX 1.6 JSON, and it reads SPDX 2.2 and 2.3 JSON
     and writes SPDX 2.3 JSON, through its own internal models. The models are authored from the specifications and the
     official JSON schemas: CycloneDX `bom-1.6.schema.json` (CycloneDX/specification commit
     `55343ba19dee1785acf1ce9191540d5fd7b590db`) and SPDX `schemas/spdx-schema.json` (spdx/spdx-spec tag `v2.3`). They
     are serialized with System.Text.Json source generation.
  2. The output is byte-identical to the output of the library implementation, and every schema-valid document reads
     to the same model with the same diagnostics. Golden files generated on the library implementation prove it on
     `net481`, `net10.0` and `net11.0`.
  3. Members that the models do not type are retained (with their raw JSON) for the preservation work of PR 4 (D21).
  4. Internal format adapters behind a registry are the extension point for new serializations (CycloneDX XML, SPDX
     3.0.1 JSON-LD later): a new serialization is one adapter over the same neutral model. Reading needs no public API
     change; writing needs one additive `SbomFormat` member. This decision changes no public API.
  5. No project, including the tests, references a package under a fee agreement or a EULA. Schema conformance is
     proven in process by NJsonSchema (MIT) against vendored copies of the official schemas, and in CI by pyspdxtools,
     Python jsonschema and sbomqs. A license allow-list check guards the shipped dependency closure.
- **Alternatives considered**:
  1. Pin CycloneDX.Core and CycloneDX.Spdx 11.0.0 with the last MIT versions of json-everything (JsonSchema.Net 8.0.5,
     JsonPointer.Net 6.0.1, Json.More.Net 2.2.0). Rejected: it freezes specification tracking and security fixes on an
     old line and keeps the dependency that caused the problem.
  2. Accept the EULA. Rejected: it places obligations on DEMA and on every consumer of the core package.
- **Consequences**:
  - No CycloneDX XML or protobuf support comes from a library; XML becomes an adapter when it is needed.
  - SbomMark tracks specification updates itself: reading CycloneDX 1.7 (D24) extends the own model.
  - SbomMark owns the format types and their tests (unit tests, golden files and schema validation).
  - Fewer dependencies: the Tool no longer bundles eight third-party assemblies, and the `netstandard2.0` closure is
    System.Text.Json and its compatibility packages only (D9).
  - Simpler third-party notices (D25).
  - Unknown members and the raw JSON are available for the PR 4 round trip (D21).
  - The intended deviations from the library behavior concern schema-invalid input only (numeric enumeration values
    are rejected; invalid content inside sections that SbomMark only counts is accepted; the SBM1003 detail names
    SbomMark's own types) and are documented in the Formats design.

### D30. Installer SBOMs and the evidence of an MSI

- **Status**: Revised in PR 10, after the spike that the roadmap requires. **Accepted for 0.1.0** (2026-12-14).
- **Problem**: An MSI holds its files in cabinets, and a build may compress, split or sign them. A hash that is not
  that of the installed bytes is misleading evidence, and a document cannot hold its own hash or that of the installer
  that carries it.
- **Spike** (a sample WiX 6.0.2 project of the package tests, built on Windows with `WixToolset.Sdk`, whose payload is a
  publish-shaped folder: a deps file with a package and a `runtimepack` library, managed and native binaries, a loose
  file and a nested folder): `msiexec /a SampleInstaller.msi TARGETDIR=<temp> /qn` exits 0 without elevation, writes
  every file of the File table under the directory names of the installer (`PFiles64\SampleInstaller\...`) and a copy of
  the MSI, and installs nothing (the sample has no custom actions). The SHA-256 of every extracted file equals that of
  its source file, with an embedded cabinet and with an external one (which the image does not copy). So the bytes that
  WiX binds are the bytes that the installer installs, and the administrative image is the authority. The package tests
  repeat the proof on every Windows build: they make their own administrative image and compare it, file by file, with
  both SBOMs.
- **Decision**:
  1. The SBOMs next to the MSI are generated after the MSI is bound, from its administrative image, with the identity
     of an MSI (D8: artifact type `msi`, `pkg:generic/{name}@{version}`), the components of the `*.deps.json` files in
     the image (packages and runtime packs) and every file hashed. The creation context says that the hashes are those
     of the installed bytes. Paths are those of the image.
  2. Only Windows makes an administrative image. When none can be made and a payload folder is known, that folder is
     described instead and the document says so in its creation context and with the warning SBM3022: **fallback
     evidence**, hashes of the payload that the installer is built to install, not verified against the installed bytes.
     Without a payload folder there is no SBOM and a warning (SBM5012). `verify` does not claim an MSI payload
     verification.
  3. The optional SBOMs inside the product are generated before binding from the payload folder. They carry the evidence
     of the payload (SBM3023) and cannot list themselves; the sidecar lists them as installed files and is the
     authority.
  4. The tool and library API grow by one option, `SbomGenerationOptions.InstallerEvidence` (`None`, `InstalledBytes`,
     `PayloadFolder`, `FallbackFolder`), and the tool by `--msi`, `--fallback-folder` and `--msi-payload`.
- **Alternatives considered**:
  1. Hash the payload folder always. Rejected: it proves what was meant to be installed, not what is installed, and
     says nothing about a stage that changes files.
  2. Read the File, Component and Directory tables with the Windows Installer API and hash the sources. Rejected: it
     needs the same Windows host, still trusts the mapping of the binder, and needs cabinet extraction to prove the
     bytes, which the administrative install does.
- **Consequences**:
  - A build of an installer needs Windows for the full evidence; the hook runs `msiexec /a` on the build machine (no
    elevation, no user interface, no installation).
  - `msiexec /a` is not a sandbox: an MSI can carry custom actions in its administrative sequence, which run with the
    rights of the caller. The input is therefore trusted: the hook runs it only on the MSI that the build produced, and
    the tool and the user guide say that `--msi` is for installers that the user built or trusts.
  - Files that an installer creates in other ways (custom actions, registry data) are not files of the image and are not
    listed.
  - An MSI with uncompressed files that sit next to it cannot be extracted without those files; it falls back.

### D31. Detectors: dependency detection as an extension point

- **Status**: **Approved (owner)** (2026-12-10). Item 2 is implemented by PR 12 (the interface, the selection, the
  combination rules and the `project-assets` detector); the names are fixed: the interface `ISbomDetector` with
  `SbomDetectionContext`, `SbomDetection` and `SbomDetectedComponent`, the selection `SbomGenerationOptions.Detectors`
  with the plugins in `SbomGenerationOptions.DetectorPlugins`, the CLI option `--detector` and the MSBuild property
  `SbomMarkDetectors`, the provenance value (the sorted detector names, comma-separated, in one property), and the codes
  SBM3024 to SBM3028 (see the *PR 12 implementation note* in the consequences). The standard detectors of item 3 follow
  in the roadmap order. **Refined 2026-12-11** by D33 (evidence independent of the subject), D34 (the `nuspec` detector
  joins the standard detectors; the default set is the detectors whose evidence exists, which makes item 4 concrete),
  D35 (`packages.config`, item 3.2), D38 (bring your own SBOM, item 3.5, with roles) and D40 (the answers on the
  provenance, the plugin loading and the embedded SBOM discovery).
- **Problem**: Today the dependencies of a package come from one kind of evidence: `project.assets.json` (and the assets
  of referenced projects, D28), with metadata from the local NuGet package folders. The MSBuild extension describes the
  package or packages that NuGet reports as the pack output (D2), and `generate` takes `--nupkg` with `--assets`,
  `--folder` (`*.deps.json`) or `--msi`. Other projects have other evidence (`packages.config` in a vcxproj or an IAR
  project, vcpkg and conan manifests, SBOMs that dependency packages carry, SBOMs of other tools). Each would otherwise
  be a special case in the generation engine.
- **Decision**:
  1. A **detector** is an extension point of the core library. It turns one kind of evidence into components,
     dependency edges and provenance in the neutral model (Model subsystem), plus diagnostics. It reads no network and
     reads package folders only through the trusted, confined reads of D12 and SBM3021. It decides nothing about
     formats: the writers (D29) are unchanged.
  2. SbomMark **ships a set of standard detectors** for common formats and keeps a **public plugin interface** for
     others. The interface is public API, so it is added additively to `PublicAPI.Unshipped.txt` (D15) and its names
     are fixed with the code. The existing `project.assets.json` logic (restore graph, D20 binding and D28 project
     references) becomes the first standard detector, with unchanged output.
  3. The planned standard detectors, in roadmap order:
     1. **Embedded SBOMs**: the SBOMs in the `_manifest/` folder of dependency packages (SbomMark's CycloneDX and
        SPDX, and the SPDX 2.2 of `Microsoft.Sbom.Targets`), merged as D32 says.
     2. **`packages.config`** (vcxproj, IAR and any project type): the file is a flat list, so the edges are rebuilt
        from the nuspec files in the `packages/` folder.
     3. **vcxproj with `PackageReference`**: the assets file exists; the detector needs project discovery (finding
        the project and its assets file).
     4. **Further ecosystems as needed**: vcpkg and conan first for C and C++, then npm, pip, cargo and others.
     5. **Bring your own SBOM**: any CycloneDX or SPDX document that another tool produced (for example
        microsoft/component-detection or CycloneDX Generator) is read by the existing readers (D29) and merged as an
        evidence source, by the rules of D32 with the document's root matched to the subject. SbomMark does not
        depend on those tools and does not run them.
  4. **Selection**: planned names are the MSBuild property `SbomMarkDetectors`, the CLI option `--detector` (repeatable)
     and `SbomGenerationOptions.Detectors`. By default the standard detectors whose evidence exists run, so a project
     that has an assets file behaves as today; naming detectors explicitly restricts the set. The SBOM of another tool
     (item 5) is never discovered: it runs only when its file is named. How the tool and the MSBuild extension load
     third-party detectors is decided with the plugin interface; standard detectors need no loading.
  5. **Combining detectors**: components are identified by canonical purl (D27). The same component from several
     detectors is one component whose data is combined by a fixed precedence per fact (D20): metadata read from the
     trusted package folder wins over the claims of an SBOM, and the data of a more specific detector wins over that
     of a less specific one. A value that loses and differs is reported as a diagnostic; nothing is overwritten
     silently. Edges are the union. Completeness is the weakest of the contributing graphs (D20): a flat list such as
     `packages.config` rebuilt from nuspec files is Complete only for the edges that the nuspec files name.
  6. **Provenance**: each component records every detector that produced it, in the property `sbommark:detector`
     (one value per detector, sorted), mapped like the other `sbommark:` properties (formats design). A component
     that came out of a merged SBOM also records the source SBOM (D32).
- **Alternatives considered**:
  1. Keep one hard-wired restore-graph reader and tell other project types to produce an SBOM elsewhere and use
     `decorate` or `merge` (a later command). Rejected: vcxproj and IAR projects need dependency capture in the same
     build step, and a second tool run would be needed for every project.
  2. Run other tools (component-detection, CycloneDX Generator) and import their results automatically. Rejected: it
     adds dependencies and a process to every build; reading their documents (item 5) gives the same result without
     them.
  3. A plugin interface only, with no standard detectors. Rejected: the common formats should work without extra
     packages, and the first plugins would be written by DEMA anyway.
- **Consequences**:
  - `GenerationEngine` becomes the orchestrator of detectors; the restore graph step (step 3 of the pipeline) moves
    into the first detector. Classification (D6), licenses, suppliers and payload attribution stay in the engine and
    work on the combined model.
  - The public API grows by the plugin interface and the detector selection (D15); the tool and MSBuild extension grow
    by the selection options.
  - Each standard detector needs its own requirements, tests and verification when it is built; the order is in the
    roadmap. The reading of `*.deps.json` (folder and MSI generation, D30) is evidence of the same kind and can move
    behind the interface when the interface exists; this decision does not require it.
  - Detectors that run on untrusted files (an SBOM, a manifest) are bound by the confined reads and the trust rules of
    D12 and D32.
- **PR 12 implementation note**: the loading of third-party detectors, which item 4 left to the plugin interface, is
  decided as follows: plugins are supplied through the API (`SbomGenerationOptions.DetectorPlugins`) only. The tool and
  the MSBuild extension select standard detectors by name and load no assembly, because loading foreign code into a
  build or a tool run is a trust decision of its own (a later PR can add it, for example a plugin folder or an assembly
  option, if the owner wants it). A component property holds one value in both formats, so `sbommark:detector` holds the
  sorted detector names separated by commas instead of several values; a name is limited to letters, digits, `.`, `_`
  and `-`, so the list is unambiguous. The subject and the components that the engine adds for an unmatched nuspec
  dependency (SBM3014) are not produced by a detector and carry none. A folder SBOM uses no detectors (its `*.deps.json`
  reading can move behind the interface later) and ignores the selection with SBM3028. A conflict is reported as the
  information SBM3027; D32 adds the property `sbommark:conflict` when it is implemented.

### D32. Merge referenced SBOMs; do not link them

- **Status**: **Approved (owner)** (2026-12-10). Implemented by PR 13, as item 1 of D31 (see the *PR 13 implementation
  note* in the consequences). Refined 2026-12-11 by D39 (the root rule of Microsoft's SPDX) and D40 (the discovery
  globs, the supplier). Refined 2026-12-15 by D63 (the completeness and the supplier of the dependency itself, and the
  stable form of `sbommark:sourceSbom`).
- **Problem**: A dependency package can carry its own SBOM (`_manifest/`), and that SBOM knows what NuGet cannot: the
  components that the dependency bundles (native binaries, embedded or vendored code, repackaged tools). A BOM-Link or
  an SPDX `externalDocumentRef` to it would leave that knowledge outside the generated document. External references
  do not transport well: consumers rarely resolve them, and documents travel alone.
- **Precedent**: the owner's SpdxTool command `copy-package` (and SpdxModel `Enhance`) copies a package and, with
  `recursive`, the packages reachable through its relationships from one SPDX document into another. A package that
  the destination already has (same name and version, not the same SPDX ID) is enhanced, not duplicated: a concrete
  value fills a missing one (absent, empty or `NOASSERTION`), arrays such as checksums and external references are
  merged without duplicates, and the ID is reconciled. Relationships are added idempotently, a visited set stops
  cycles, and files are copied only on request (the copy is marked as not analyzed so that the document does not claim
  file data it lacks; the file ID list is not merged because the IDs are document-scoped).
- **Decision**: when a dependency carries an SBOM, SbomMark **merges** the components and relationships of that SBOM
  into the generated SBOM. It writes no BOM-Link and no `externalDocumentRef`. The rules, analogous to `copy-package`
  with `recursive` and extended for identity, trust and provenance:
  1. **Root matching**: the root of the referenced SBOM (CycloneDX `metadata.component`; the target of the SPDX
     DESCRIBES relationship) is matched to the dependency component by canonical purl (D27), else by package id and
     normalized version (the `copy-package` key is name and version). No match, or several roots, gives a warning
     diagnostic and the SBOM is not merged. Where the SBOM lists file hashes, they are checked against the files of the
     dependency in the trusted package folder (the check that `verify` does); a mismatch is the same warning. The
     package hash itself cannot be inside the package's own SBOM (D19, D30), so it is checked only for a sidecar that
     carries it.
  2. **Structure**: the components of the referenced SBOM are added beneath the matched dependency (CONTAINS or
     `dependsOn`, as the source says), with their relationships; they enter the model, so each writer places them
     like any other component (D14). Cycles are guarded by a visited set. File entries of the referenced SBOM are not
     merged: they describe the dependency's payload, not ours (the `files` flag of `copy-package` is off).
  3. **Duplicates**: components are unified by canonical purl (D27), the way `copy-package` unifies by name and
     version. A dependency that the restore graph found and the referenced SBOM lists again is one component with the
     union of the edges. The `bom-ref` and SPDXID are those of our document (D27, D28: derived from the purl), never
     the ones of the source document, because they are document-scoped.
  4. **Conflicts**: the rule has two cases, with the reason.
     - A component that the generator also knows from its own evidence (the dependency itself, anything found by the
       restore graph): the generator's data stays and gaps are filled from the referenced SBOM, as `Enhance` fills
       missing fields, because that data comes from the package folders that this build actually restored. A different
       concrete value, for example another declared license, is kept as an information diagnostic and as the property
       `sbommark:conflict` of the component, with the value from the SBOM.
     - A component that only the referenced SBOM lists (the dependency's bundled parts): the data of the referenced
       SBOM is authoritative for that subtree, including declared licenses, suppliers and hashes, because the
       dependency's author built that package and nothing else in this build describes those parts.
     - The concluded license of a referenced SBOM is not copied (D23: a conclusion is not set for third-party
       components from another document); the declared license is. Scope follows the flow to consumers (D6): the
       components that the referenced SBOM marks as shipped (Runtime) are merged; its build-only and development-only
       components do not flow to a consumer of the dependency and are left out, counted in one information diagnostic.
     - Completeness comes from the referenced SBOM's own claim (D20); a missing claim is Unknown.
  5. **Provenance**: each merged component records the source SBOM: the property `sbommark:sourceSbom` (the purl of the
     dependency whose SBOM it came from, plus the format and the creation time of the document), written like every
     other component property: a CycloneDX `properties` entry, and in SPDX a `name=value` line of the package `comment`
     (`sbommark:sourceSbom={value}`, formats design). It
     also records the detector `embedded-sbom` (D31). A component that exists in both the generator's evidence and the
     SBOM records both sources.
  6. **Trust**: SBOMs are merged only from packages in the trusted package folders (D12, SBM3021), read through the
     confined reads, with a size limit and no external resolution. A malformed, unsupported or mismatched SBOM (no
     matching root, hash mismatch) gives a warning diagnostic, and generation falls back to the detector data, as if
     the dependency carried no SBOM. Signatures on a referenced SBOM are not verified (D26) and not carried over. For
     bring-your-own SBOMs (D31, item 5) the trust is the explicit naming of the file.
  7. **Depth**: recursive by nature. A referenced SBOM already holds the transitive closure of its dependency, so one
     merge per dependency is enough and the merge does not open the SBOMs of the components inside it. A package that
     the restore graph also lists as a dependency is merged on its own, as a dependency. A package merges at most
     once per generation.
- **Alternatives considered**:
  1. Link with BOM-Link and `externalDocumentRef` (the optional cross-links of D28). Rejected: consumers rarely resolve
     them and documents travel alone; the SPDX form also needs the checksum of the other document.
  2. Merge only when the dependency is not otherwise described. Rejected: the dependency is always described by the
     restore graph, and the value of the merge is the bundled parts that NuGet cannot see.
  3. Let the referenced SBOM win everywhere. Rejected: an SBOM is a claim; the restored package folder is evidence
     that this build used, and SBOMs from other tools have no standing to override it.
- **Consequences**:
  - The generated SBOM is larger and self-contained; the siblings and the dependencies need no other document to be
    understood. The report and notices (D25) see the merged components without change.
  - The merge needs a Model operation that adds a sub-graph under a component with identity unification, tested on
    both formats, and the readers of D29 (CycloneDX 1.4 to 1.7, SPDX 2.2 and 2.3).
  - D28 changes: its optional cross-links are replaced by the merge (see the update in D28). Siblings built in the same
    run are not merged: their SBOMs do not exist yet and the build order stays free; they follow the project
    reference rules of D28.
  - Property names (`sbommark:detector`, `sbommark:sourceSbom`, `sbommark:conflict`) and the diagnostic codes are fixed
    with the implementation (D13).
- **PR 13 implementation note** (the owner accepted rules a to c on 2026-12-10; the rest is fixed with the code):
  - **Detector and selection**: the standard detector is `embedded-sbom` (D31, item 3.1). It is on by default, because
    D31 item 4 runs the standard detectors whose evidence exists by default: a package without an SBOM in `_manifest/`
    gives the bytes of a run that names only `project-assets`. Naming detectors restricts the set (`--detector`,
    `SbomMarkDetectors`); it reads the packages that `project-assets` finds, so naming it alone warns with SBM3025. It
    runs after the dependencies are classified, so the SBOM of a package that does not flow to a consumer (build-only,
    development-only) is never read, and a package merges at most once.
  - **Which SBOM** (one per package, in this order of preference): SbomMark's CycloneDX 1.6
    (`_manifest/cyclonedx_1.6/manifest.cdx.json`), SbomMark's SPDX 2.3 (`_manifest/spdx_2.3/manifest.spdx.json`), the
    SPDX 2.2 of Microsoft.Sbom.Targets (`_manifest/spdx_2.2/manifest.spdx.json`). The first two are what `NupkgEmbedder`
    writes and carry the scope, the declared license and the hashes; CycloneDX comes first because it is the richer of
    the two. A document that is not usable is reported and the next is tried. The detection is by path and the format
    family and version are checked against it; the size limit is 16 MiB.
  - **Rule a (licenses)**: the declared license is copied (with the text of a `LicenseRef`, unless the model has another
    text under the id); the concluded license is never copied (D23).
  - **Rule b (build-only)**: a component is merged only when the root of the SBOM reaches it through contains edges and
    runtime depends-on edges. An edge that the SBOM marks build or development is not followed: CycloneDX scope
    `excluded`, and the SPDX types `BUILD_TOOL_OF`, `DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF` and
    `TEST_TOOL_OF` (what the readers of D29 already map onto the build and development scopes). The SPDX 2.2 of
    Microsoft.Sbom.Targets marks nothing (every package is `DEPENDS_ON`, build tools such as `Microsoft.Sbom.Targets`
    and `Microsoft.NET.ILLink.Tasks` included), so for that document a NuGet package that the root depends on directly
    and that the nuspec of the dependency does not declare is build-only: a private asset does not flow to a consumer
    (D6). What only such a package reaches is left out with it. The nuspec comes from the trusted package folder; when
    it is missing nothing is left out by this rule. A bundled package that the SBOM lists and the nuspec does not
    declare is left out too: the SBOM does not say it is bundled. The left-out components are counted in one information
    diagnostic (SBM3031).
  - **Rule c (precedence)**: the data that the model already has wins (D20): the dependency itself and everything the
    restore graph found, but also a component of an earlier merged SBOM. A gap is filled (an absent or empty value, a
    declared license that is `NOASSERTION`, a hash algorithm that is missing); a different concrete value for the
    description, copyright, home page, source repository, supplier, declared license or a hash is kept as is, reported
    as the information SBM3027 and recorded in `sbommark:conflict`. A component that nothing else describes takes the
    data of the SBOM (declared licenses, suppliers, hashes, the completeness claim, unknown when absent), except for the
    concluded license. The completeness, the concluded license and the properties of an existing component are not
    touched.
  - **Root matching and checks** (a mismatch is the warning SBM3030 and the next document is tried): exactly one
    described component, the root, which must be the dependency. A root with a package URL is identified by it: a NuGet
    URL must name the package (id and normalized version), and any other URL (or an invalid one) is a mismatch; only a
    root without one is matched by name and normalized version (review of PR 24: a valid `pkg:generic` root must not
    pass by its display name). The SPDX 2.2 of Microsoft.Sbom.Targets needs more: its root has a swid package URL, which
    is no identity, and the tool writes it before the version of the build is final (the real manifest of
    DemaConsulting.TestResults 1.5.0 has the root version `0.0.0`, the packages of coverlet `1.0.0`). For that document
    a root without a package URL or with the swid URL, whose name is the package id, is accepted when its version is
    `0.0.0` or `1.0.0` (the MSBuild defaults) or when the SBOM lists the package itself, by its NuGet package URL and
    the version of the package, among the dependencies of the root (the tool does this). A SHA-512 on the root must
    equal the hash of the restored package; every file of the SBOM whose hash (SHA-512, else SHA-256, else SHA-1)
    differs from the file of the package folder is a mismatch, while a file that the folder does not have is none (NuGet
    does not extract the OPC parts and the SBOM lists them). The nuspec that NuGet extracts is byte-identical to the one
    that the manifest hashes.
  - **Identity**: components are unified by canonical package URL; a component without a valid one by
    `component:{name}@{version}`. The package that a Microsoft manifest lists among its own dependencies is the
    dependency, not a second component. Files are not merged; the properties and the extension data of the source are
    not copied.
  - **Provenance** (every component that the SBOM contributed to, including the dependency): `sbommark:detector` gains
    `embedded-sbom` (sorted, comma-separated); `sbommark:sourceSbom` holds one entry per source SBOM, sorted and
    separated by `; `: the package URL of the dependency without qualifiers, then the format and the creation time in
    parentheses (`pkg:nuget/Vendor.Lib@2.0.0 (CycloneDX 1.6, 2026-01-02T03:04:05Z)`); `sbommark:conflict` holds the
    entries `fact=value` with the value of the SBOM, sorted and separated by `; `. Like every `sbommark:` property they
    are a CycloneDX property and an SPDX `name=value` line.
  - **Codes**: SBM3029 (warning: the SBOM is not valid, not of the format its path says, or too large), SBM3030
    (warning: it does not describe the package), SBM3031 (information: build-only components left out, counted),
    SBM3032 (warning) and SBM3033 (information): what the format reader reported while reading a used SBOM and the kinds
    of data that the model has no place for (review of PR 24); a component without a name is skipped with SBM3025 and a
    conflict is SBM3027.
  - **Refined by D34 and D40** (2026-12-11): the embedded SBOM is also read for a package that the `nuspec` detector
    found, not only for one of the restore graph; the SBOM is looked for by the globs of D40, with the three standard
    locations above preferred; a supplier that differs is no longer a conflict fact; and the root rule for the SPDX 2.2
    of `Microsoft.Sbom.Targets` also accepts a swid root with the real version (D39).

### D33. Evidence is independent of the subject

- **Status**: **Approved (owner)** (2026-12-11). The contract holds for all of Phase 8; PR 14a is the first part that
  uses it (a package without an assets file), the options arrive with the PRs that implement them.
- **Problem**: A package that is packed by hand (`nuget pack` of a handwritten nuspec, an IAR or Make build) has its
  dependencies in a file that is not the package: a `packages.config`, an assets file of a project beside it, a
  decoration, an SBOM of vendored code. If each kind of evidence belonged to one kind of subject, such a package could
  not be described, and every combination would be a special case.
- **Decision**: The subject (a `.nupkg`, a folder with `--folder`, an installer with `--msi`) says what is described;
  the evidence says what is known about it. `--packages-config`, `--packages-dir`, `--assets`, `--input-sbom`,
  `--decoration` and `--variable-file` work with all three subjects. The engine builds one graph of nodes and edges from
  all evidence and one payload view (entries of the package, the folder or the image), then classifies once (D6). No
  new subject kinds are added (no `--file`, no archive, no "dependency list only" subject): an archive is described
  through the folder that it contains and its hash is the job of release attestation (D26).
- **Alternatives considered**: One option set per subject, with the others refused. Rejected: it makes the hand-packed
  package impossible and doubles the tests.
- **Consequences**: Options that today apply to one subject only (`--assets` with a package, for example) lose that
  restriction one PR at a time; each PR states which combinations it opens. Trust is unchanged: a named file is
  trusted because it is named, a discovered file only inside the repository boundary (D12).

### D34. The `nuspec` detector and the default detector set

- **Status**: **Approved (owner)** (2026-12-11). Implemented by PR 14a (see the implementation note).
- **Problem**: Without an assets file generation fails with SBM3001, so no hand-packed package can get an SBOM. Its
  nuspec already declares its dependencies (D6: declared dependencies flow to consumers), and the cross-check of
  decision D20 knows them, but only as components without a version.
- **Decision**:
  1. **`nuspec` is a standard detector.** The dependencies of all dependency groups of the produced nuspec, each
     package id once, become Runtime dependencies of the subject. A version range is resolved to **the lowest version
     present** in the trusted package folders (NuGet resolves a range to its lowest applicable version), so that the
     package folder, its metadata and its embedded SBOM (D32) can be found. A dependency that no trusted folder holds
     with an applicable version is the existing component without a version, with its range (SBM3017 does not apply
     to a component that has one), and SBM3003.
  2. **The default set is the standard detectors whose evidence exists** (D31, item 4). `project-assets` needs an
     assets file; when none is supplied it is skipped with one information diagnostic. `nuspec` runs only when no
     assets file is supplied: the restore graph already lists the declared dependencies with exact versions. Naming a
     detector restricts the set: `--detector project-assets` without an assets file stays the error SBM3001, and
     `--detector nuspec` runs it also next to an assets file (it adds only what the graph lacks). `embedded-sbom` runs
     for the packages that either detector found.
  3. **Completeness is honest.** The nuspec lists what the author declared, not what is inside (vendored headers are
     common, and an empty dependency group is no proof). A package described from its nuspec alone has the dependency
     completeness Unknown (no SPDX completeness statement, refined by issue #97), and so has each of its
     dependencies, unless the decoration asserts `dependencies-complete: true`.
- **Alternatives considered**: (a) Keep the error and tell the user to restore a throwaway project. Rejected: a
  hand-packed native package has no restore. (b) Run `nuspec` always, next to the assets file. Rejected: two sources
  for the same fact, with possibly different versions.
- **Consequences**: `--nupkg` no longer needs `--assets`. The MSBuild pack hook always passes the assets file, so
  SDK-style projects see no change. The warning SBM3025 for `embedded-sbom` without `project-assets` applies only when
  neither detector of the dependencies runs.
- **PR 14a implementation note**: the nodes of the `nuspec` detector are the nodes of the restore graph (same
  classification and merge); a dependency is looked up under `{folder}/{lowercase id}/{version}` in every trusted
  folder and the lowest applicable version wins, ties going to the first folder. The SBM3014 cross-check of the nuspec
  with the graph is made only when `project-assets` ran. SBM3034 is the information for a skipped detector.

### D35. `packages.config` reading rules

- **Status**: **Approved (owner)** (2026-12-11). Implemented by PR 14b.
- **Problem**: The file is a flat list of what the project asked for. `nuget install` also installs the dependencies
  of those packages, which the file does not list, and an IAR project installs with `-x`, which leaves
  `packages/{id}` without the version in the folder name. The file has no `userInstalled` attribute in the real
  projects.
- **Decision**: (1) The package folder is tried as `{id}.{version}`, then as `{id}`, accepted only when its nuspec
  version equals the listed one (else a mismatch diagnostic), then by a case-insensitive scan of the folder names.
  (2) The edges are rebuilt from the nuspec files, walking each dependency into the packages folder, including packages
  that are installed but not listed; a dependency that is not installed is the component without a version (SBM3003).
  (3) If any entry has `userInstalled="true"`, those entries are direct; otherwise every listed entry is direct.
  (4) The folder is found in this order: the explicit `--packages-dir`, the `repositoryPath` of `nuget.config`, the
  folder of the solution above the file, the folder beside the file, its parent. (5) The detector works with every
  subject (D33).
- **Alternatives considered**: "Roots are direct" as in a restore graph. Rejected: headers packages are listed and also
  depended on by the library packages, and the file does not say which entries were typed by a person.
- **Consequences**: The completeness of a package found this way is the weakest of the contributing graphs (D31,
  item 5): Complete only for the edges that its nuspec names.
- **PR 14b implementation note**: the detector is `PackagesConfigDetector` (`packages-config`, run when a file is named,
  after `project-assets` and before `nuspec`). The nodes are the nodes of the restore graph, so the classification
  (D6) and the merge of the embedded SBOMs (D32) are those of the other detectors. A package is Complete when its nuspec
  has a group for the framework of the entry (`native`, `native0.0` and `native,Version=v0.0` are one name) or
  dependencies outside any group and each of its dependencies is installed; when no group matches, the groups are
  combined (SBM3038) and the package is Unknown; a dependency that is not installed is a component without a version
  (SBM3003) and makes its dependent Unknown. The subject is Complete when the list was read and every recorded package
  could be read. A folder that holds another version than the file lists is SBM3037 and is not used. The files that
  the restore extracted are listed (at most 50 000 per package) for the payload match and the linkage (D36). See D42 for
  the rules that were chosen where this decision is silent.

### D36. Linkage vocabulary

- **Status**: **Approved (owner)** (2026-12-11). Implemented by PR 14b.
- **Problem**: Static linking is the normal case for native packages, and SbomMark has only `embedded-source`. The
  SBOMs that are made by hand today say `STATIC_LINK`.
- **Decision**: The values of the component property `sbommark:linkage` are `static`, `dynamic` and `embedded-source`.
  The new property `sbommark:linkageBasis` says how the claim is known: `payload` (a file of the package matches a
  payload file by hash), `declared` (a decoration) or `package-content` (inferred). The inference from package content
  is: static libraries (`.lib`, `.a`) under `lib/native` and no payload match give `static`; a shared library with a
  matching payload file gives `dynamic`; only headers give `embedded-source`; only `build/`, `tools/` or `analyzers/`
  is a build tool (unchanged). A decoration can set or remove the linkage (`static`, `dynamic`, `embedded-source`,
  `none`). SPDX writes `STATIC_LINK` and `DYNAMIC_LINK` instead of `DEPENDS_ON` on the edge; CycloneDX writes
  `dependsOn` and the property. Inference is on and visible: one information diagnostic counts the inferred packages.
- **Alternatives considered**: Leaving the linkage unset (honest, but loses the one fact that SPDX can express and the
  old SBOMs carry). Reading linker maps or project files: better evidence, vendor specific, later.
- **Consequences**: The edge type of the SPDX writer depends on a component property (small, inside the format
  shared code). A static library in a package that the project does not link would be marked `static`; the basis, the
  information message and the decoration `linkage: none` are the mitigation.
- **PR 14b implementation note**: the property, the basis, the inference and the SPDX link types are implemented; the
  decoration key `linkage` (and so the basis `declared`) arrives with PR 14c. The inference is `DependencyClassifier`
  and the information is SBM3039. D42 states exactly what is inferred.
- **PR 14c implementation note**: the decoration key `linkage` (`static`, `dynamic`, `embedded-source`, `none`) on
  components and overrides, and the link roles of D38, record the basis `declared`; D43 says that a declaration outranks
  every inference.

### D37. Build tools are declared, never probed

- **Status**: **Approved (owner)** (2026-12-11). Implemented by PR 14c.
- **Problem**: A compiler, a packager or a build engine is not a dependency of anything that SbomMark can read, and D32
  correctly leaves the build tools of a dependency out. Every product SBOM must therefore declare its own tools.
- **Decision**: The facts of a tool (name, supplier, license, package URL) are static and live in a decoration file
  (D3); the versions are never typed: they come from a capture. `--decoration` and the MSBuild decoration property
  become repeatable (files are applied in order; a duplicate `id` is the existing SBM4006), so that a shared
  toolchain file and a product file can be combined. `--variable-file` (and its MSBuild property) reads a flat JSON
  object or a VersionMark capture (its `Versions` map) into decoration variables; `--variable` wins. SbomMark never
  runs a tool to find its version and has no built-in catalog of tools.
- **Alternatives considered**: A catalog with probes (`--build-tool iar` runs the compiler). Rejected: it executes
  tools from the SBOM generator, needs a hand-kept catalog and breaks reproducibility offline. Taking the tools from
  the SBOMs of dependencies: rejected by D32.
- **Consequences**: Shared toolchain files are samples in the user guide, copied by the repositories.
- **PR 14c implementation note**: `--decoration`, `--variable-file` and the MSBuild properties `SbomMarkDecorationFile`
  and `SbomMarkVariableFile` (lists) are implemented; the library reads a variable file with
  `SbomDecoration.LoadVariables` and applies several decorations with `SbomGenerationOptions.Decorations`. D43 states
  the rules that this decision leaves open.

### D38. Bring your own SBOM with a role

- **Status**: **Approved (owner)** (2026-12-11). Implemented by PR 14c.
- **Problem**: Item 5 of D31 says that an SBOM of another tool is an evidence source when its file is named. The root
  of such a document can be the subject itself, a part inside it (vendored code) or a dependency, and the merge
  needs to know which.
- **Decision**: `--input-sbom <file>[;role=<role>]` (repeatable; the MSBuild item `SbomMarkInputSbom` with the metadata
  `Role`), detector name `input-sbom`. The roles: `contained` (the default: the root becomes a component contained in
  the subject, with its tree), `subject` (the root is the subject: its components and edges are added under it) and
  `depends-on` (the root is a runtime dependency). The link roles and `build-tool` follow with D36. The merge rules
  are those of D32 except that the root check of item 1 does not apply, because the role defines the root; the
  property `sbommark:sourceSbom` names the file and the creation time. Trust is the explicit naming of the file, a
  confined read, a size limit and no external resolution; nothing is discovered.
- **Alternatives considered**: Copying the data into a decoration by hand. Rejected: it duplicates data that already
  has an SBOM and drifts.
- **Consequences**: A wrong role gives a wrong edge, so the diagnostics name the file and the root and the user guide
  shows an example per role.
- **PR 14c implementation note**: the detector `input-sbom`, all six roles (`contained`, `subject`, `depends-on`,
  `static-link`, `dynamic-link`, `build-tool`), the scope, `SbomGenerationOptions.InputSboms` with `SbomInputSbom`, the
  CLI option `--input-sbom` and the MSBuild item `SbomMarkInputSbom` (metadata `Role` and `Scope`) are implemented.
  D43 states the rules that this decision leaves open.

### D39. Small fixes that unblock native packages

- **Status**: **Approved (owner)** (2026-12-11). The root rule and the static libraries are implemented by PR 14a, the
  mapping of the link types by PR 14b (`STATIC_LINK` and `DYNAMIC_LINK` are read as a runtime dependency whose target
  has the linkage `static` or `dynamic`, and no longer counted as dropped), the framework names by PR 14a.
- **Decision**:
  1. **Root of the SPDX 2.2 of `Microsoft.Sbom.Targets`** (refines D32): a root whose name is the package id and whose
     package URL is a swid URL or absent names the package when its normalized version equals the version of the
     package. The earlier acceptance of the placeholder versions `0.0.0` and `1.0.0` and of a listed package stays. The
     checks of the hashes stay.
  2. **Reading `STATIC_LINK` and `DYNAMIC_LINK`**: both map to a runtime dependency with the linkage property of D36
     (today they are dropped and counted).
  3. **Static libraries**: a file that starts with `!<arch>` (a COFF `.lib`, a Unix `.a`) is recognized as a static
     library: a binary file type, not an executable, not an archive. It belongs to the subject like any payload file
     (or to a component that the decoration names); SBM3016 reports one only when it lies outside the `lib/` folder of
     a package and nothing names it.
  4. **Native framework names**: `native`, `native0.0` and `native,Version=v0.0` are one name, `native`, so that a
     binding to the assets file of a native project matches.
- **Consequences**: Item 1 weakens the root check of D32 only by what the name and the version already prove.

### D40. Owner answers of 2026-12-11 that refine D31 and D32

- **Status**: **Approved (owner)** (2026-12-11). The discovery globs and the supplier rule are implemented by PR 14a.
- **Decision**:
  1. `sbommark:detector` stays one comma-joined list of the sorted detector names (D31, item 6).
  2. No third-party detector is loaded by the tool or the MSBuild extension: plugins are API only. The command-line
     route for "something else knows the dependencies" is a bring-your-own SBOM (D38).
  3. **Embedded SBOM discovery** (refines D32): the SBOMs of a package are looked for with the globs
     `_manifest/**/*.cdx.json` and `_manifest/**/*.spdx.json`. The three standard locations (CycloneDX 1.6, SPDX 2.3,
     SPDX 2.2 of `Microsoft.Sbom.Targets`) are preferred and tried first, in that order; the other files follow in
     path order. One SBOM is used per package: the first that is valid and describes the package.
  4. **Supplier** is dropped from the conflict facts of SBM3027 everywhere, for embedded SBOMs and for the detections of
     plugins alike: a supplier is named differently by every author, so a difference is no information. A gap is still
     filled from the SBOM or the detector.
- **Consequences**: The format family of a discovered file comes from its extension and its version from the
  document; a version that no reader supports is SBM3029.

### D41. Folders and installers run the detectors through one graph stage

- **Status**: **Accepted (orchestrator, owner-delegated)** (2026-12-11). Implemented by PR 14b.
- **Problem**: D33 makes the evidence independent of the subject. Until PR 14b only the package engine could classify a
  graph and turn it into components; the folder engine read `*.deps.json` files inline and ignored the detector
  selection (SBM3028).
- **Decision**: (1) The classification of the graph, the components of packages, projects and unresolved
  dependencies, the payload files with their owners, the relationships, the attribution of binaries (SBM3016), the
  merge of the detectors that run after the classification and the combination of the plugin detections are one stage
  (`DependencyGraphStage`) that the package engine and the folder engine both call; each engine reads its own subject
  and runs its own detectors. (2) For a folder and an installer the default set is `packages-config` when a file is
  named, `embedded-sbom` with it, and every plugin; `*.deps.json` stays inline and its components unify with those of
  the detectors by canonical package URL. (3) SBM3028 is only for a detector that the selection names and that cannot
  apply: `project-assets` and `nuspec` for a folder, `packages-config` without a file, and `embedded-sbom` for a folder
  without `packages-config`. (4) A static library in a folder is an ordinary file of the folder and is not reported as
  SBM3016 (a build writes them next to its binaries), unlike a package, where one outside `lib/` is.
- **Alternatives considered**: Running the detectors inside `FolderEngine` with its own copy of the graph code.
  Rejected: it doubles the classification and drifts. Moving the `*.deps.json` reading behind the detector interface
  now. Deferred (D31 allows it later).
- **Consequences**: The refactor was proved by the unchanged tests and golden documents of the package and folder
  engines before any new behavior was added. Plugins now run for folders and installers. `--assets` stays refused with a
  folder until PR 15 (lifted by D45).

### D42. What PR 14b infers, and the rules that D35 and D36 leave open

- **Status**: **Accepted (orchestrator, owner-delegated)** (2026-12-11). Implemented by PR 14b. Accepted with it: a
  managed assembly in the payload gets no linkage, a development dependency is Development scope (not Build), and the
  SPDX link type follows the linkage property of the target.
- **Decision**:
  1. **Extraction.** A `packages.config` restore and `nuget install` (also with `-x`) extract a package with the save
     mode `Defaultv2` of NuGet (`Nupkg | Files`): the nuspec, every file of the package except the parts of the package
     format (`_rels`, `package`, `[Content_Types].xml`), and the retained `{id}.{version}.nupkg`; no `.nupkg.metadata`
     is written. So `_manifest/` is in the folder of the package and the embedded SBOM is read from there; no fallback
     to the retained package is built. The behavior is taken from the NuGet source, not from a run of `nuget.exe`;
     the package URL has no feed qualifier because the feed is not recorded.
  2. **Linkage.** `dynamic` (basis `payload`) needs a shared library (`.dll`, `.so`, `.dylib`) of a native folder
     (`lib/native`, `native`, `build/native` or `runtimes/{rid}/native`) that matches a payload file by hash; a
     managed assembly that is copied to the payload gets no linkage, because the runtime loads it and that is what a
     dependency is. `static` (basis `package-content`) needs a `.lib` or `.a` below `lib/native` and no payload match.
     `embedded-source` (basis `package-content`) needs headers (`.h`, `.hpp`, `.hh`, `.hxx`, `.inl`, `.ipp`) and nothing
     compiled (no library, object, executable or shared library). Only a package that ships (Runtime) is inferred.
     A package that compiles content files keeps `embedded-source` without a basis, as before.
  3. **SPDX edge.** Every runtime dependency edge to a component with the linkage `static` or `dynamic` is written as
     `STATIC_LINK` or `DYNAMIC_LINK`, whoever the source is; a build or development edge never is.
  4. **Development.** An entry or a nuspec that marks a package as a development dependency makes it Development (not
     Build), unless the payload shows that it ships or a dependent that ships reaches it.
  5. **Repository boundary.** A discovered packages folder is trusted inside the nearest ancestor of the file that has a
     `.git` entry, else the nearest that has a solution (`*.sln` or `*.slnx`), else the parent of the folder of the
     file. A `nuget.config` is read only from the folders of the file up to that boundary, only for `repositoryPath`,
     and a value with a macro or an environment variable is not used.
  6. **Package lists.** Several files are merged by package; the same package in several files ships when one of them
     says that it ships; an id that is listed with two versions keeps the first (SBM3036).
- **Consequences**: Each rule is covered by a test and is cheap to change; a wrong inference is visible in the basis
  and in SBM3039.

### D43. What PR 14c decides: roles, scopes, declared linkage and shared decoration

- **Status**: **Accepted (orchestrator, owner-delegated)** (2026-12-11). Implemented by PR 14c.
- **Problem**: D37 and D38 fix the vocabulary of input SBOMs, repeatable decoration and variable files, and leave the
  rules of their corners open.
- **Decision**:
  1. **Roles and scopes.** The roles are `contained` (default), `subject`, `depends-on`, `static-link`, `dynamic-link`
     and `build-tool`; role and scope ignore letter case. The scope (`runtime`, `development`, `build`) applies to the
     dependency roles only: `depends-on` takes any scope (default `runtime`), `build-tool` takes `build` (default) or
     `development`, the link roles take `runtime`. The roles `contained` and `subject` are not dependencies and take no
     scope. A value that is not allowed is SBM3041.
  2. **Where the root goes.** `contained`: the subject contains the root (a component with the identity of its package
     URL, else `component:{name}@{version}`), which brings its tree; `subject`: the root is the subject, so its
     components and edges are added under it, and its hashes and distribution are not copied into the subject; the
     dependency roles: a dependency edge from the subject with the scope of the role. The link roles also set
     `sbommark:linkage` (`static`, `dynamic`) and `sbommark:linkageBasis` `declared`. A root that is the subject under
     another role is SBM3041 (the user means `subject`).
  3. **Inside a dependency role** the dependency edges between the merged components take the scope of the role, so the
     parts of a build tool do not look like shipped code; contains edges stay.
  4. **A named SBOM is evidence, not a fallback.** An embedded SBOM that cannot be used falls back to the other
     detectors with a warning (D32), because the package did not promise it. An input SBOM that is missing, larger than
     16 MiB, not a supported SBOM, without exactly one root or with an invalid role is the error SBM3041 and generation
     stops, because a release must not silently lack the code that the caller declared. All entries are checked before
     the error is reported. SBM3042 (information) says what each merge added.
  5. **Merge.** The rules are those of D32 (unification by package URL, own evidence wins and gaps are filled, declared
     licenses come in and concluded ones do not, build-only parts stay out, `sbommark:conflict` and SBM3027 for a
     different concrete value); the source that is recorded is the file name, without its folder, with the format and
     the creation time. The detector runs after `embedded-sbom`. It is a standard detector: it runs when SBOMs are
     named, a `Detectors` list that leaves it out gives SBM3028 for the SBOMs that it does not read, and naming it
     without an SBOM is SBM3028.
  6. **A declaration outranks every inference.** A decoration `linkage` and a link role replace what generation
     inferred, also a linkage with the basis `payload` (D36 lists the payload above a declaration; the decision here is
     that a person who states the linkage knows the build, and the basis `declared` stays visible). `none` removes the
     linkage and its basis. The decoration runs after generation, so it sees the components of input SBOMs.
  7. **Several decorations.** The files apply in order; `SbomGenerationOptions.Decoration` first, then `Decorations`. A
     component `id` is one namespace across the files (SBM4006 names both files, also for a file that is named twice);
     a relationship refers to a component of another file by its `purl:`, because an `id` is local to its file; an
     override of a later file sees the components that an earlier file added. Every file gets the same variables.
  8. **Variable files.** A flat JSON object of names to strings, or a VersionMark capture
     (`{"JobId": "...", "Versions": {...}}`: the members of `Versions` are the variables and `JobId` is ignored; an
     object with a member `Versions` that is a string is flat). Names have letters, digits, `.`, `_` and `-`; every
     value is a string; a file larger than 1 MiB, invalid JSON, a repeated name or another shape is SBM4010. Several
     files merge with the later one winning, and `--variable` wins over every file. A variable option without
     `--decoration` is an error. The tool never runs a tool to find a version.
  9. **API.** `SbomInputSbom` (`Path`, `Role`, `Scope` as strings, like the other options),
     `SbomGenerationOptions.InputSboms` and `Decorations`, and `SbomDecoration.LoadVariables`.
- **Alternatives considered**: Warning and fallback for an unusable input SBOM, as for embedded ones (rejected, see 4);
  roles as an enumeration in the API (rejected: the options are data, like the subject kind); a variable file that
  accepts numbers and booleans (rejected: decoration scalars are strings, D3); a scope on every role (rejected: a scope
  on a part that the subject contains has no edge to carry it).
- **Consequences**: A wrong role gives a wrong edge, as D38 says; the messages name the file and the root. The shared
  toolchain files live in the repositories and the user guide shows samples.

### D44. What PR 14d decides: the MSBuild hook for projects that are not SDK-style

- **Status**: **Accepted (orchestrator, owner-delegated)** (2026-12-12). Implemented by PR 14d. Owner decision O5 of the
  PR 14 plan (on by default, no second opt-in switch) is adopted.
- **Problem**: A Visual C++ project (and any other project that is not SDK-style) has no `Pack`; its product is the
  output folder of the build, and the extension is installed through `packages.config`. D33 to D43 describe such an
  output through the tool, but nothing ran the tool from the build.
- **Decision**:
  1. **Hook.** The target `SbomMarkGeneratePackagesConfig` runs after `Build` when `SbomMarkEnabled` is `true`,
     `GenerateSBOM` is not `false`, `SbomMarkPackagesConfigSbom` is not `false`, `UsingMicrosoftNETSdk` is not `true`,
     the project is not a `.wixproj`, and a `packages.config` exists in the project folder or `SbomMarkPackagesConfig`
     names files. It runs the tool on the output folder with the `packages-config` detector; the extension is an
     explicit install, so there is no other opt-in.
  2. **Subject.** The payload is `SbomMarkPayloadDirectory` (default `OutDir`). The identity is `SbomMarkSubjectName`
     (default `TargetName`, then `ProjectName`, then the project file name) and `SbomMarkSubjectVersion` (default
     `Version`; none is the error SBM5013, and so is no payload folder). The kind is `SbomMarkSubjectKind`, else
     `application` for `ConfigurationType` `Application` and `library` for `DynamicLibrary` and `StaticLibrary`, else
     the rule of the pack hook (`OutputType`), else `library`. `TargetName` is passed as the assembly name, so the
     binary of the project is the subject's own and not SBM3016.
  3. **Sidecars outside the payload.** The SBOMs and the settings and stamp files go to `$(IntDir)sbommark\`, or to
     `SbomMarkSidecarDirectory`. When that default lies inside the payload (one folder for `OutDir` and `IntDir`, as a
     single-project Visual Studio solution often has), the work folder is `obj\sbommark\{Configuration}\{Platform}\` of
     the project instead. A sidecar folder, or a work folder after that fallback, that is still inside the payload is
     the error SBM5014 (new): it would be hashed by the next build. The check compares the path text and also looks in
     the payload for a marker file (with a unique name, so that a file of the user is never overwritten) that is written
     into those folders and deleted again, so that links (`/var` and
     `/private/var` on macOS, junctions) do not hide the overlap. An installer project harvests from the sidecar
     folder by property.
  4. **Incremental build.** Inputs: the files of the payload, the `packages.config` files, the decoration, variable and
     input SBOM files (as items whether or not they exist, the lesson of PR 14c: creating or deleting one must
     regenerate), the settings file and the task and tool assemblies. Outputs: the stamp, the sidecars under the file
     name that the tool gives them (the task computes it like the tool), and the report and notices files. What selects
     the described content without being compared by time stamp (the payload folder and its sorted relative file paths,
     the packages folder, the `packages.config` paths, the subject, the output folders) is written into the settings
     file as comment lines, rewritten only on a change, so that a deleted file or an older `packages.config`
     regenerates. The content of the packages folder is not an input; a changed package set shows in `packages.config`.
  5. **Evidence and options.** The decoration, variable, input SBOM, supplier, timestamp, report and conformance
     properties are those of the other hooks. The package-only options (`--expected-*`, `--embed*`) are not passed; the
     restore graph options (`--assets`, `--package-folder`, `--published-project`) are passed since PR 15 (D45).
     `SbomMarkPackagesDirectory` is passed as
     `--packages-dir`; without it the tool finds the folder itself and does not use `SolutionDir`.
  6. **`PayloadFolder` of the task.** `SbomMarkTask.PayloadFolder` is the payload of an installer only with the new
     `InstallerPayload`; without it the folder is the output of a project and `--msi-payload` is not passed. The WiX
     target sets it.
  7. **Recording the build tools** (`SbomMarkRecordBuildTools`, off by default): the MSBuild version
     (`MSBuildVersion`) and the toolset (`VCToolsVersion`, else `PlatformToolset`) become build-scope components of the
     subject through a generated decoration with only the properties that the build defines; the file is rewritten
     only when it changes. Properties that a build does not define record nothing.
- **Alternatives considered**: A second opt-in switch for the hook (rejected, see 1); hooking `Link` (rejected: not
  every non-SDK project links); excluding the work folder from the payload in the tool (rejected: the tool describes a
  folder as it is); a component for each of `MSBuildVersion`, `PlatformToolset` and `VCToolsVersion` (rejected: the
  toolset is one component whose description names the platform toolset).
- **Consequences**: The hook is proven with a stub that has the shape of a vcxproj, not with Visual Studio: the behavior
  of `OutDir`, `IntDir`, `TargetName`, `ConfigurationType`, `VCToolsVersion` and `PlatformToolset` in a real C++ build,
  the import order of the NuGet-installed props and targets, and a build image without .NET 10 stay unverified until the
  pilot (see the verification document).

### D45. What PR 15 decides: the restore graph of a folder or an installer

- **Status**: **Accepted (orchestrator, owner-delegated)** (2026-12-12). Implemented by PR 15; it completes Phase 8.
- **Problem**: D33 makes every evidence option work with every subject, but a folder or an installer (a publish folder
  harvested by WiX, the output of a vcxproj with `PackageReference`) could not take the restore graph: `--assets` was
  refused and the `project-assets` detector was ignored (SBM3028). A deps file records no license, supplier or scope,
  a single-file publish has no deps file on disk at all, and a native project has neither.
- **Decision**:
  1. **Detector.** `--assets` and `SbomGenerationOptions.Assets` apply to a folder and an installer. The standard
     `project-assets` detector runs for them when an assets file is named, and `embedded-sbom` runs with it for the
     packages that it finds. `project-assets` named without an assets file for a folder is SBM3028 ("no assets file was
     named"); for a package it stays SBM3001. `--package-folder`, `--published-project` and
     `--trust-assets-package-folders` apply to a folder too, because they feed the same graph; `--embed*` and
     `--expected-*` stay package-only.
  2. **No target framework needed.** A folder has no nuspec whose groups name the frameworks, so a binding without
     `tfm=` stands for the only target of the file that has the runtime identifier of the binding (without one: the
     targets without a runtime identifier). No target or several is the error SBM3002. A package keeps the strict rule.
  3. **Classification.** The graph goes through the same classification as for a package (D6). The packages that the
     deps files of the folder list as direct dependencies of the application are the declared dependencies, so they are
     runtime; a package that the project references and no payload file or deps file shows is build-only, left out by
     `--build-dependencies exclude` (SBM3013). When the folder has no deps file (a single-file bundle, the output of a
     native project), the graph is the only statement of what ships, so a direct package that is not a development
     dependency ships by declaration, as an entry of a `packages.config` does (D35), and its dependencies with it.
     A component of the graph replaces the component of the deps file with the same package URL; the edges are kept
     once.
  4. **Native assets.** The target `native,Version=v0.0` of a native restore is the framework `native` (D39); the
     linkage inference of D36 applies to the packages of such a graph by their content, which the assets file lists.
  5. **MSBuild.** WiX: `SbomMarkMsiAssetsFile` (the assets file of the project that the payload was published from, a
     path relative to the WiX project), `SbomMarkMsiAssetsTargetFramework`, `SbomMarkMsiAssetsRuntimeIdentifier` and
     `SbomMarkMsiPackageFolders`; the assets file is an input of the incremental build and the selection is written to
     the settings file. SbomMark does not find the assets file of a harvested project by itself: a project reference of
     a WiX project says nothing reliable about where another project restored to. Projects that are not SDK-style: the
     hook of D44 also runs for a project without a `packages.config` whose `ProjectAssetsFile` exists
     (`PackageReference`), and passes that file (`SbomMarkProjectAssets=false` turns it off, `SbomMarkProjectAssetsFile`
     names another file, `SbomMarkAssetsTargetFramework` names the target when the file has several). The task
     parameters `AssetsFile`, `TargetFrameworks` and `RuntimeIdentifier` now apply to every input. The optional
     discovery of a project and its assets file by `--project` is not built: the property names the file, and a path
     guessed from a project file is a stale graph waiting to happen.
  6. **Single-file bundles.** `dotnet publish -p:PublishSingleFile=true` leaves only the host executable (and its
     symbols): the deps file is embedded in the bundle. A folder engine that reads `*.deps.json` therefore loses the
     dependencies. The host carries a 32-byte signature preceded by the offset of the bundle header, which is 0 for a
     host that was never bundled; an executable of the folder (`.exe`, or no extension) that has it with a non-zero
     offset is a bundle. A bundle without an assets file is reported as the information SBM3043, which names the
     executable and the remedy (the `project.assets.json` of the project). The embedded deps file is not read.
- **Alternatives considered**: Reading the deps file out of the bundle (rejected for now: the format has several
  versions and compression, and the assets file is the better evidence, with licenses; it can follow); treating every
  graph package as shipping when no deps file exists (rejected: analyzers and build tools would become runtime
  dependencies; the direct, non-development rule is the one of `packages.config`); requiring `tfm=` for a folder
  (rejected: the file of a project has one target in the common case, and a WiX property that needs the framework
  too is easy to get wrong); a new detector for single-file bundles (rejected: the evidence is the assets file).
- **Consequences**: A stale assets file gives a wrong graph for a folder exactly as for a package (D20: the graph comes
  from explicitly named inputs); the
  SBOM says which detector found each component. The pilot of a real vcxproj with `PackageReference` and of a real
  WiX installer with the property is still to do: the package tests use a stub with the shape of a native project (the
  properties of the generated `nuget.g.props`) and a WiX project that harvests a prebuilt folder, and the behavior of
  `ProjectAssetsFile` in a real C++ build and the name of the native target are assumptions until then (see the
  verification documents). Multi-targeting applications need `tfm=` (or the property), because the assets file has
  several targets.

### D46. What the Phase 8 review changes: hardening of the reads of untrusted package data and the single source of the link type

- **Status**: **Accepted (orchestrator, owner-delegated)** (2026-12-12). Implemented by the Phase 8 review fixes of the
  core library; it refines D12, D35, D36 and D45.
- **Problem**: The formal review of Phase 8 found that the data that D12, D35 and D45 treat as untrusted was still read
  in ways that let it do harm: the assets file was read without a limit and its I/O failures escaped; the
  `netstandard2.0` fallback followed file links out of a package folder; the ids, versions and paths of an assets file
  could make a run attribute another folder of the package cache to a package; the repository of a `packages.config`
  file was tested by path text, which a link can fool, and the trusted package folders were compared by text, so two
  spellings of one folder were two folders; the nuspec, `packages.config` and license text readers were not bounded by
  the bytes that the opened stream delivers; and a link type that a loaded SPDX document carried was written again after
  a decoration had changed the linkage.
- **Decision**:
  1. **Bounded reads.** A file that a caller or the package cache names is read through the opened stream, at most one
     byte more than a limit, and never by a size that was looked at before the open: the assets file (128 MiB), the
     nuspec, the `packages.config` file and a license or notice text (4 MiB each), `nuget.config` and
     `.nupkg.metadata`. A file above its limit is refused like malformed data (SBM3001, SBM3036, no nuspec, no text). An
     input or output failure on the assets file is SBM3001, never an exception.
  2. **Physical identity.** One helper decides containment and equality of folders by their physical identity. Every
     segment is resolved to its final target (through chains and through the parents of a
     target) and on Windows a short name is expanded to its long name (amended by D52: the `netstandard2.0` build, which
     could not resolve a link and refused any link below the boundary, no longer exists).
     The packages folder that a `packages.config` file finds must be inside the repository by identity (SBM3021
     otherwise), and the package folders of the assets file are the same folder as a trusted one when they have the same
     identity, so `/var` and `/private/var`, a junction and a short name no longer make a trusted folder look untrusted.
  3. **Links.** The confinement of FileScope refuses a link that leaves the cache folder (D52 removed the
     `netstandard2.0` rule that refused every link).
  4. **Assets entries.** The id of a package library must be a package id, its version a package version, and its path,
     when it has one, exactly `id/version` (any case, the version normalized); anything else keeps the dependency in the
     graph without package metadata and is reported as SBM3003. The nuspec of the folder, when it names an id or a
     version, must name the library, or the metadata is not used.
  5. **The linkage is the single source of the SPDX link type.** The writer writes the type of a runtime dependency from
     the `sbommark:linkage` of the target as it is when the document is written (`STATIC_LINK`, `DYNAMIC_LINK`, or
     `DEPENDS_ON`). The relationship type that was loaded is restored only when it is not a link type and the target has
     no linkage, so a decoration (applied after the load, last one wins) always decides: `linkage: none` removes a
     loaded link type, and `linkage: static` replaces a loaded `DYNAMIC_LINK` or `RUNTIME_DEPENDENCY_OF`.
- **Alternatives considered**: A race-free confinement of the `netstandard2.0` reads with native handles (rejected: no
  portable API, and the target is the fallback of the build on .NET Framework; the check and open are close together and
  the threat is a malicious path, not a racing attacker, as in D12); clearing the loaded source type in the decoration
  engine (rejected: the writer must also be right for a model that was changed in another way); a new diagnostic
  for an oversize file (rejected: the existing codes already say that the file cannot be used).
- **Consequences**: A trusted folder on a case-insensitive volume or behind a link is now found; a repository whose
  `packages` folder is a link to another place is refused where it was used before (SBM3021, with the remedy of naming
  the folder). A package whose nuspec does not match its folder is reported instead of silently attributed. Windows
  short names are expanded only when the volume has them.

### D47. SbomMark embeds its own SBOMs (self-hosting), bundled projects are attributed, and the task can run in a task host

- **Status**: **Accepted (owner)** (2026-12-12: "if it works we go with it", after the spike of the branch
  `spike/self-host`). It applies D2, D9 and D28 to the repository itself and amends D28 and D45.
- **Problem**: The three packages of this repository carried SBOMs from Microsoft.Sbom.Targets: SPDX 2.2 only, a second
  root with the version `0.0.0`, no resolved licenses, and for the tool and MSBuild packages no components for the
  bundled core library, YamlDotNet, FileScope and (MSBuild) the tool itself, which is the ApiMark 0.6.1 problem that
  D28 was written for. The repository is the first customer of its own hook, and it cannot use a released copy of
  it: a defect would be fixed in the package that has the defect.
- **Decision**:
  1. **Self-hosting.** `src/Directory.Build.props` imports `buildCommon/DemaConsulting.SbomMark.MSBuild.props` and
     `src/Directory.Build.targets` imports `buildCommon/DemaConsulting.SbomMark.MSBuild.targets` from the source
     tree, for the three packable projects only (the test projects, and with them the fixtures of the package tests,
     live outside `src/` and keep consuming the packed extension). The hook runs the task assembly and the tool that
     this working tree builds: two documented properties, `SbomMarkTaskAssembly` and `SbomMarkToolPath` (defaults: the
     files that the package carries, so a consumer changes nothing), name them, and the repository sets them to the
     `bin` outputs of the MSBuild project and the tool project. The three projects no longer reference
     Microsoft.Sbom.Targets or set `GenerateSBOM` and `SBOMPackage*`; `SbomMarkSupplier` is their supplier.
  2. **Build order without a cycle.** The core library cannot reference the tool (the tool references the core library),
     so no project reference is added. The hook target `_SbomMarkSelfHostBuild` runs before the hook
     (`BeforeTargets="_SbomMarkPrepare"`, skipped with `NoBuild`) and calls the `Build` target (never `Pack`) of the
     tool project (`TargetFramework=net10.0`) and of the MSBuild project. `Build` of the tool needs only `Build` of the
     core library, so no pack waits for another pack. With `dotnet pack --no-build` (the CI build and `build.ps1`) the
     outputs of the earlier build are used, and an error names a missing one. A solution `dotnet pack` of a clean tree
     works too, with MSBuild deduplicating the nested builds. A clean checkout that packs one project has no assets file
     for the tool and the task projects: the hook restores them first (only when an assets file is missing, with a
     restore session of its own) and builds them with one more global property, so that the build evaluates them after
     the restore.
  3. **Task host.** `SbomMarkTaskHost=true` loads `SbomMarkWriteSettings` and `SbomMarkTask` with
     `TaskFactory="TaskHostFactory"`, in a process that ends with the build. A reused MSBuild node keeps a task assembly
     loaded and so locks the file, and the self-hosted build rebuilds that assembly between two builds (MSB3026 on the
     build after a pack); the task host is the MSBuild remedy and replaces the spike's setting that turned node reuse
     off. It is a property, off by default, and the repository turns it on: a consumer loads the assembly from the
     immutable NuGet cache, where there is no rebuild to block, and pays for no extra process (a process start for each
     of the two tasks on every pack). A consumer that does hit the lock (a task assembly of a project reference that is
     rebuilt) sets it.
  4. **Bundled projects are components (amends D28 and D45).** A package that ships the output of another project (the
     MSBuild package ships the tool under `tools/net10.0`, the tool ships the core library) has no restore graph for it:
     the project reference that orders the build has `ReferenceOutputAssembly="false"`, and NuGet records nothing for
     it. The restore data of that project is the evidence. `SbomAssetsBinding.Bundled`
     (`--assets <file>;tfm=<tfm>;bundled`, the item metadata `Bundled="true"` of `SbomMarkAssetsFile`) marks an assets
     file as that of a bundled project: the project becomes a project node that the subject contains, it owns the
     assemblies of its name (`name.dll`, `name.exe`, the apphost without an extension) and the manifests next to the
     assemblies it owns (`.deps.json`, `.runtimeconfig.json`, `.xml`), and the packages and projects that its restore
     graph references directly hang beneath it (the graph is not direct for the subject). Everything below the project
     is classified by the rules of D6 and D28 as before: a package whose file is byte-identical to a shipped file is
     bundled and owns it, a project reference with assemblies is a published or a first-party component, build-only
     packages are build-scope. An assets file bound this way does not name the subject's own assemblies. The bound
     target frameworks are the ones that the package ships (`net10.0` for the tool, not `net11.0`).
  5. **Published siblings have the version of the release (amends D28).** `PublishedProjects` entries are an id or
     `id=version`. The restore of a CI build runs before the version is known, so the assets file says `0.0.0`
     for every project; a bundled project that is published in the same release has the version that the entry
     names, else the version in the assets file unless that is `0.0.0`, else the version of the package, because the
     projects of one release are built with one version. It gets `pkg:nuget/<id>@<version>`, the file name of the
     package, the archive classification and the license and supplier of the subject, and the same identity in every
     sibling SBOM. This is also what the first run of the spike showed to be wrong: `SbomMarkPublishedProjects` without
     a resolvable version gave SBM3017 and SBM7204.
  6. **A document at the root of a package is the package's own.** A non-binary file without a folder (the icon, the
     readme, the notices) is never matched by hash to a dependency, because two packages of one vendor share their icon,
     which attributed the icon of the MSBuild package to FileScope.
  7. **Checks of the built packages.** The CI build runs the tool of the build on the three packages after packing:
     `sbommark verify` (the package still matches its embedded SBOMs), `sbommark check --profile ntia-2021` (no
     finding allowed) and `sbommark check --profile bsi-tr-03183-2 --fail-on error` (warnings are logged). `build.ps1`
     does the same for the package that it packs for the package tests.
- **Alternatives considered**: A solution-level build dependency or a project reference from the core library to
  the tool (a cycle, or a package that cannot be packed alone); a published project with its version read from the
  referenced project by a query of its `_GetProjectVersion` target (rejected for now: it needs every project of the
  closure, not only the direct references, and the single-version rule covers the repositories that this hook is
  written for; the `id=version` entry is the escape); reading the `deps.json` of the bundled tool from the package
  (rejected: it names packages without their `sha512` evidence of the package folder, and gives no graph for projects);
  disabling MSBuild node reuse in the scripts (the spike; rejected: it fixes `build.ps1` only and not a developer's
  `dotnet build` and `dotnet pack`).
- **Consequences**: The SBOMs of the three packages are CycloneDX 1.6 and SPDX 2.3 with one root of the real version;
  the MSBuild package has 31 CycloneDX components (the spike had 25), the tool package 13, the core package 23; the tool
  and MSBuild SBOMs meet the NTIA profile. A defect of the hook in a branch is visible in that branch's own packages and
  is caught by `verify`, `check` and the package tests before a release; the package tests keep consuming a packed
  extension, so they do not depend on the self-hosting. The conformance warnings of the BSI profile (missing concluded
  licenses of third-party packages, no SHA-512 for the bundled siblings, which exist only after the sibling is packed)
  remain visible in every pack. The bundled projects of an assets file must be restored (`obj` exists) when the package
  is packed; a missing assets file is SBM3001.

### D48. Ownership of identical files, development dependencies, and the fixes of the pre-beta pilots

- **Status**: **Accepted (orchestrator, owner-delegated)** (2026-12-12). It refines D6, D22, D28 and D47 and amends
  D32 (which packages are read).
- **Problem**: Six pilots (a tool, an MSBuild package, a library family and a repackaged binary tool) found that the
  evidence "a payload file is byte-identical to a file of the package" has more than one answer. A build extension that
  is a `DevelopmentDependency` and bundles another tool ships a copy of an assembly (and the icon) that the packaged
  project ships too; the first package in name order owned the file, so the development dependency became `required`,
  its embedded SBOM was merged and its whole tree became shipped components. Two runtime-identifier packages that ship
  the same native bytes had the same effect (the file of `osx-x64` belonged to the `osx-arm64` package). The same pilots
  showed a sibling project without a version, a local feed path in a package URL, an unattributed-binary warning for
  binaries that a decoration attributes, a conformance rule that an embedded SBOM can never satisfy, and the rules of
  the NTIA profile for tools of the build.
- **Decision**:
  1. **Ownership of identical files.** A payload file that is byte-identical to files of several packages belongs to one
     of them by these rules, in order: (a) a package that is a development dependency (its nuspec says
     `developmentDependency`, or the evidence that found it does) never owns a payload file; (b) the package whose file
     has the path of the payload file, compared at the end of the payload path at a folder boundary (the file below
     `runtimes/osx-x64/native` is the one of the package that has exactly that path); (c) a package that the nuspec
     declares; (d) the package nearest to the packaged project in the dependency graph; (e) the node key, so that the
     result never depends on the order of the input. A project's assemblies are claimed first, by name. A file that is
     not a binary (an icon, a license, a readme) is a package's only when the paths agree, or when the package owns a
     binary in the same payload folder (the documentation or symbol file next to an assembly): a document that two
     packages share stays with the subject. A development dependency that owns no file is classified by the later rules
     (build or development), so its scope is never `required`.
  2. **No SBOM of a development dependency is merged** (amends D32). The detector of embedded SBOMs skips a package that
     is a development dependency even when it is shipped by declaration. The classification order of D6 (declared,
     bundled, compiled in, build-only) stays; only the owner of an identical file changed.
  3. **A bundled project owns its own assemblies** (D47). Verified with the shape of a documentation task package that
     bundles its tool (`Contoso.Docs.Tool`, with the apphost, the manifest and two first-party libraries), also with the
     published-project entries that the pilot tried: the pilot had run with a build that predates D47.
  4. **A sibling project takes the version of the nuspec.** A project reference that the nuspec declares as a dependency
     and whose restore recorded the unset `0.0.0` has the lower bound of the range that the nuspec declares for it,
     unless an entry of the published projects names a version (the order is: entry, restore, nuspec, version of the
     subject for a published project). The comparison with the nuspec (SBM3014) excuses the unset version, and only
     that.
  5. **The feed of a package.** `repository_url` is a qualifier of the package URL only when the source of the package
     is an `https` address that is not nuget.org (a nuget.org host is the default source whatever the scheme, and a
     plain `http` address is not recorded), and then without credentials, query and fragment. A folder, a file URI and a
     share give no qualifier.
  6. **SBM3016 and decorations.** A binary that a `files` glob of a decoration component or override moved to a
     component is attributed by the decoration and not reported; an override that matches no component moves nothing
     (SBM4007), so its binary is still reported. The engines hand the unattributed binaries to the generator, which
     reports SBM3016 after the decoration. An override gains the key `files` (relative globs with `/`): the
     matched payload files move to the first component that the override matches, from whatever contained them, which
     also holds for the `files` of a component. The schema, the reader, the engine, the guide and the design are
     updated.
  7. **Conformance.** The subject of an SBOM that was read from the package that embeds it is exempt from SBM7208 and
     SBM7213 (BSI) and SBM7101 (CISA), as the subject of a generated document is: a package cannot contain its own hash,
     and `extract` writes the sidecars that carry it, which are checked in full. The exemption is a mark that only the
     reader of a package sets (`NupkgSbom.ReadEmbedded`, `verify`, `extract`, and `check` of a `.nupkg`); an SBOM file
     is never exempt. The NTIA rules SBM7001 (supplier) and SBM7008 (known unknowns) do not apply to a build-only
     component, one that only depends-on relationships with the scope build or development reach and nothing contains:
     the minimum elements describe the software that is delivered, and the maker of a build tool that another SBOM lists
     is not known (the supplier is not invented from the authors, which would be a guess). *Amended by D54:* the
     rule-specific exemption of SBM7001 and SBM7008 is removed; the scope of delivery that D54 applies to the component
     rules of every profile replaces it, with the same definition of a build-only component and without a second
     mechanism.
  8. **Build tools of the subject are edges with a scope, not runtime edges.** The graph of D6 keeps them as depends-on
     relationships with the scope build or development (CycloneDX `scope: excluded` with the property
     `sbommark:dependencyScope`, SPDX `BUILD_TOOL_OF` or `DEV_DEPENDENCY_OF`). That is the intent of D6 and is
     unchanged: a reader that ignores the scope sees the edges, and the documentation says so. The license table gains
     the license files of the .NET Foundation repositories `dotnet/standard` and `dotnet/runtime` (MIT), which resolves
     the `NETStandard.Library` license; the shared Microsoft license link of older packages is not an open source
     license and stays unresolved.
- **Alternatives considered**: Excluding every package that sorts after the owner (rejected: the order of names carries
  no evidence); taking the supplier of a build-only component from its nuspec authors (rejected for components that come
  from another SBOM, which have no nuspec, and an inferred value there would be a guess); dropping the edges of the
  development dependencies from the CycloneDX dependency list (rejected: the reader rebuilds the scope from the edges,
  so the information would be lost); an option on `SbomCheckOptions` for the embedded exemption (rejected: the caller of
  a public API would have to know, and the tool and the library would differ).
- **Consequences**: The owner of an identical file can differ from the former first-in-name-order result for packages
  that were not development dependencies: the package whose path matches now wins. A shipped file is owned by exactly
  one package. The embedded exemption changes the default `check` of a package from a warning that nobody could fix to a
  clean result, and `verify` and the sidecars are unchanged.

### D49. What the pilots change in the MSBuild extension: TreatWarningsAsErrors, and the package of a NuspecFile project

- **Status**: **Accepted (orchestrator, owner-delegated)** (2026-12-12). It applies D2 and D10.
- **Problem**: Six pilot migrations of the fleet found two defects of the hook. (1) A project that sets
  `TreatWarningsAsErrors=true` packed with SbomMark warnings and exit code 0: MSBuild applies `WarningsAsErrors`,
  `NoWarn` and `-warnaserror` to the warnings of a task, but `TreatWarningsAsErrors` only to the compiler, so the
  project believed that its warnings were gates. (2) On an SDK whose NuGet does not read the nuspec of a `NuspecFile`
  project (SDK 10), the pack output items name the package after `PackageId` and `PackageVersion`; for a project that
  is named after something else than its nuspec id, the item does not exist and the hook failed with SBM5001 although
  the package had been written.
- **Decision**:
  1. **`TreatWarningsAsErrors` applies to generation and packaging warnings.** The targets pass
     `TreatWarningsAsErrors`, `WarningsNotAsErrors` and `NoWarn` to both tasks. A warning of the tool with a code
     `SBM1xxx` to `SBM6xxx` (a real problem with the SBOM: an unresolved license, a stale restore, a dead property) is
     logged as an error (the word `warning` of the canonical line becomes `error`; the origin, code and text stay) when
     `TreatWarningsAsErrors` is `true` and the code is in neither list; the code lists are read in any letter case,
     separated by semicolons, commas or white space. `NoWarn` exempts a code because MSBuild turns it into a message.
     `SbomMarkWriteSettings` applies the rule to SBM5011, and the targets to SBM5002 and SBM5012. The task fails when
     it logged an error, also when the tool succeeded (the package is complete then, as embedding is atomic: D19).
     `WarningsAsErrors`, `NoWarn` and `-warnaserror` stay with MSBuild, which already maps them by code. The engine
     property `MSBuildTreatWarningsAsErrors` is not set from `TreatWarningsAsErrors`, because that would turn the
     warnings of every other task of the project into errors.
  2. **Conformance findings are not promoted by it.** `SBM7xxx` judges the SBOM against a profile (D22). The gate of a
     finding is the profile setting (`SbomMarkConformance`, `none` turns the evaluation off) and, for the pipeline,
     `sbommark check --fail-on` (default `warning`: any finding fails; `--fail-on error` fails only on errors). A
     project that sets `TreatWarningsAsErrors` for its compiler must not fail its pack on the default profile, which
     prints findings that the project cannot always fix. `WarningsAsErrors` and `-warnaserror` still promote a named
     code, because MSBuild applies them to every warning. The repository itself shows why: its self-hosted pack under
     `TreatWarningsAsErrors` failed on the findings about its bundled dependencies.
  3. **The nuspec names the package when NuGet does not.** When no reported package exists and the project has a
     `NuspecFile`, the hook reads the `id` and the `version` of the nuspec (a literal, or a token such as `$version$`
     that `NuspecProperties` gives) and takes the package of that name in the pack output folder, if it exists. This
     keeps D2: the package that the nuspec produced is named, and no path is guessed from a folder listing. Otherwise
     SBM5001 stays.
  4. **SBM5011 says what holds, per property.** The text no longer says that Microsoft.Sbom.Targets ignores the
     property. For `SBOMPackageName` and `SBOMPackageVersion` it says that the name does not set the identity
     (Microsoft.Sbom.Targets reads the `SbomGenerationPackage*` name, and SbomMark takes the identity from the nuspec
     and only compares it); for `SBOMPackageSupplier` it says that Microsoft.Sbom.Targets does not read it but SbomMark
     still uses it as the supplier when `SbomMarkSupplier` is not set. Both hold before and after the migration.
  5. **The repository's own pack.** The three packages treat warnings as errors, so the self-hosted pack follows rule 1.
     The license of `Microsoft.NETCore.Platforms` 1.1.0, a build-time component of the netstandard2.0 builds whose
     nuspec names only the shared Microsoft .NET Library license link, cannot be resolved: a decoration cannot resolve
     it (the resolver reports it before the decoration applies, and an override cannot carry the text of a
     `LicenseRef-` license), and no license is concluded for terms that are not open source. D50 makes that finding
     information, so the repository needs no exemption.
- **Alternatives considered**: Setting `MSBuildTreatWarningsAsErrors` in the targets (rejected: it changes every other
  task of the project); promoting the conformance findings too (rejected: see rule 2); a change in the tool so that it
  escalates itself (rejected: the project properties are MSBuild's, and the CLI has `--fail-on`); finding the package by
  the newest `.nupkg` of the output folder (rejected: a guess, D2); `NoWarn` for SBM3004 in the repository (rejected: it
  would hide the warning in the log).
- **Consequences**: A project with `TreatWarningsAsErrors=true` fails its pack on the generation warnings of its SBOM
  (an unresolved license, a stale restore), which are real problems, but not on conformance findings. It exempts a
  code with `WarningsNotAsErrors` or `NoWarn` (see the chapter *Migrating to SbomMark*). The warnings are logged when
  the SBOMs are generated, so an up-to-date pack stays silent and does not fail.

### D50. A license that is unresolved for a component that does not ship is information

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-12.
- **Context**: Common netstandard2.0 libraries pull in `Microsoft.NETCore.Platforms`, whose nuspec names only the shared
  Microsoft .NET Library license link, which the URL table cannot map. The package is a build-time component and nothing
  of it ships, but SBM3004 was a warning, so every project with `TreatWarningsAsErrors` failed its pack on it (D49).
- **Decision**:
  1. The license resolver flags an unresolved license (an unknown URL or no license information) and the dependency
     graph stage records it with the key of the component; the generator reports it after the decoration, by the scope
     that the model then gives the component. A component ships when a contains relationship or a runtime depends-on
     relationship points at it, or nothing does; build and development scope do not ship, whether or not the build
     dependencies are kept in the SBOM. A decoration that promotes a package to runtime makes its finding a warning.
  2. An unresolved license of a component that ships stays the warning SBM3004. For a component that does not ship it is
     the information SBM3045. The declared and the concluded license stay `NOASSERTION` in both cases: no license is
     concluded for terms that are not open source. The subject of a package reports SBM3004 at once.
  3. The repository needs no `WarningsNotAsErrors` for SBM3004 any more: its self-hosted pack passes under
     `TreatWarningsAsErrors`.
  4. `build.ps1` fails on any failed pack or build step, and stops the MSBuild build servers before the self-hosted
     pack, so that a reused node cannot hold an older task assembly (the symptom is MSB4064).
- **Alternatives considered**: Keeping the warning and exempting it in each project (rejected: every fleet build would
  need it); a decoration that sets the license (rejected: the resolver reports before the decoration applies);
  silencing the finding (rejected: the information stays in the log and in the diagnostics of the API).
- **Consequences**: A tool that parses the log for SBM3004 no longer sees the unresolved licenses of build-only
  components; it finds them under SBM3045.

### D51. A bundled tool is found by its file name, internal projects get a generic identity, and what the second pilot round changes

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-12. It applies D28, D48, D49 and D50.
- **Problem**: The second pilot round found one major and five smaller defects. (1) The tool that an MSBuild-extension
  package bundles (`Bundled` assets file, D47) was not a component and its own `ApiMark.Tool.dll` and apphost were
  reported as SBM3016, which fails the pack under `TreatWarningsAsErrors`, although a synthetic test passed. The cause:
  the restore data names a packable project by its **package id** (`project.restore.projectName` is
  `DemaConsulting.ApiMark.Tool`), while the project file and the assembly are named `ApiMark.Tool`. The node of the
  bundled project owned the files `DemaConsulting.ApiMark.Tool.*`, matched no payload file, became an unlisted project
  and was dropped, and the real assemblies stayed unattributed. The synthetic fixture had used one name for all three.
  (2) A bundled internal project had no identifier, so the NTIA profile failed (SBM7004). (3) An SBM3004 of the
  subject was reported at once, before the decoration, so a decoration license could not resolve it, and it was
  logged twice. (4) A shared decoration file warned (SBM4007) wherever one of its overrides matched nothing. (5) A failed
  generation left the package in the output folder.
- **Decision**:
  1. **A bundled project owns its assemblies under every name it has.** Besides the project name of the restore data,
     the names are the file name of the project (`project.restore.projectPath`) and the `AssemblyName` of the project
     file, which is read from the file of that name in the folder above the `obj` folder of the bound assets file (the
     recorded path is never followed: the assets file is untrusted; only a plain `AssemblyName` of a file of at most
     1 MiB is read). For each name the node owns `{name}.dll`, `{name}.exe` and the apphost. A published-project setting
     names the project by the project name or by any of these names; the package id stays the identity.
  2. **An internal project has a generic identity and the hash of its assembly.** A bundled or referenced first-party
     project that is not a published package gets the package URL `pkg:generic/{name}@{version}` (the version of the
     release, which is the subject's) and the key of that URL, in a package and in a folder; a published project keeps
     `pkg:nuget`. The component carries the hashes of its assembly when it owns exactly one `.dll`, or several that are
     identical (a tool built for two frameworks that copies one library assembly into both folders); a library that is
     built per framework owns different assemblies, so its files keep their hashes as file nodes only (amended after
     the final pilot round). SBM7213 (URI of the deployable form) does not apply to such a project: it is not
     distributed on its own, which only a generated model trusts, so `check` on a loaded SBOM still counts it.
  3. **SBM3004 is evaluated after the decoration for every component, the subject included.** The subject's unresolved
     license is recorded like that of any dependency. After the decoration a component is resolved when its declared or
     its concluded license is an expression, or when the decoration removed it; so a decoration `license` or
     `concluded-license` override resolves SBM3004, and the diagnostic is reported once, in one place. SBM3010 (the
     subject declares no license) is dropped when the decoration gave the subject a declared license.
  4. **SBM4007 is information.** An override that matches nothing is legitimate in a decoration file that several
     projects share. SBM4008 (a glob that matches no file) stays a warning.
  5. **A failed generation does not leave a package.** When the SbomMark task fails (any error, including a warning that
     `TreatWarningsAsErrors` promoted), it deletes the package that it was given and its `.snupkg` and `.symbols.nupkg`,
     with a message that says so, because a pipeline that ignores the exit code would publish a package without SBOMs.
     `SbomMarkKeepPackageOnError=true` keeps it. A signed package is never deleted: it is a finished artifact and the
     failure (SBM5007) is that SbomMark refused to change it. A failure before the tool starts (SBM5001, SBM5002, and
     SBM5005 or SBM5004 from the task) leaves the package, which generation has not touched.
  6. **SBM3004 says where the license is stated.** The message names the decoration files that were applied, or says
     that a decoration file is the place when there are none (amended after the final pilot round).
- **Alternatives considered**: Following `projectPath` to read the project file (rejected: untrusted input; the folder
  next to the `obj` folder is where the restore wrote it); taking the assembly name from the deployment manifest of the
  payload (rejected: it cannot tell which project a manifest belongs to); a `NuGet` purl for an internal project
  (rejected: the package does not exist); deleting in a target with `OnError` (rejected: it cannot tell a signed package
  from one without SBOMs); promoting SBM4007 to an error (rejected: see rule 4).
- **Consequences**: The migration of a package that bundles a tool needs no setting for the tool beyond the `Bundled`
  assets file. An internal library appears with a `pkg:generic` URL, which a consumer of the SBOM must not look up in a
  feed. A consumer that matched `component:{name}@{version}` keys of an internal project sees the URL key. A pack that
  fails no longer leaves a package to inspect unless the property says so.

### D52. The core library targets `net10.0;net11.0` only

- **Status**: **Approved (owner)**, 2026-12-13. It reverses the core target of D9 and simplifies D12, D29 and D46.
- **Context**: D9 gave the core `netstandard2.0` so that a .NET Framework or in-process MSBuild consumer could use the
  library. Nothing uses it that way: the MSBuild task stays `netstandard2.0`, so that the .NET Framework MSBuild of
  Visual Studio can load it, but it does not use the core library in process: it runs the `net10.0` or `net11.0` tool
  out of process (D9, D47). There is no downstream consumer of a `netstandard2.0` core, and the target held back
  language and runtime features (it needed Polyfill, a lexical-only confinement fallback, a second link rule and a
  `net481` test leg).
- **Decision**:
  1. **Targets.** `DemaConsulting.SbomMark` targets `net10.0;net11.0`. The MSBuild task assembly stays
     `netstandard2.0` (not changed); the tool stays `net10.0;net11.0`.
  2. **One code path.** The `#if NET10_0_OR_GREATER` branches are removed: every read of untrusted package data goes
     through FileScope (D12), and folder identity resolves links everywhere (D46). The `netstandard2.0` link-refusal
     walk and its helpers are removed. The lexical `ConfinedPath` check stays as the pre-check on the untrusted relative
     path, which FileScope does not replace (it normalizes the path and rejects rooted paths and control characters
     before the scope sees them). The Windows `GetLongPathNameW` call stays, because no managed API of .NET 10 expands
     an 8.3 short name; it is now a `LibraryImport`.
  3. **Dependencies.** The core no longer references Polyfill (the framework has every language support type it needs)
     or `System.Text.Json` as a package (it is part of the framework). The package dependency groups are `net10.0` and
     `net11.0`, each with FileScope and YamlDotNet. Polyfill stays where `netstandard2.0` is still compiled, the MSBuild
     task; the tool and the test projects no longer reference it.
  4. **Tests.** The core test project drops its `net481` leg (it existed only to run the `netstandard2.0` build); the
     tests that proved the `netstandard2.0` fallbacks are removed or run on the one path, and their requirement links
     stay on the tests of that path. The OTS test project keeps its `net481` leg for Polyfill alone, because the task
     assembly that uses Polyfill runs on .NET Framework in Visual Studio.
  5. **Modern APIs.** The analyzer suggestions that needed `#if` before are adopted: source-generated regular
     expressions (the regex source generator suggestion), span-based `Substring` and `Concat` (CA1845, CA1846),
     `Regex.Count` (CA1875) and `LibraryImport` for the native call (the interop source generator suggestion).
  6. **Documentation.** .NET 10 is needed on the build system to run the tool, but SbomMark builds SBOMs for
     essentially anything: .NET Framework and native programs, firmware, installers and more. The README and the user
     guide say so.
- **Alternatives considered**: Keeping `netstandard2.0` for a possible .NET Framework API consumer (rejected: none
  exists, and a consumer can still run the `sbommark` tool); loading the core in the task process (rejected, as in D9:
  System.Text.Json 10 in Visual Studio's MSBuild is the conflict to avoid).
- **Consequences**: The core package is smaller and has one behavior on every target. A .NET Framework or .NET 8 project
  can no longer reference the core library as a package (it never had a consumer); it uses the tool or the MSBuild
  extension. A stable SbomMark core package waited for a stable FileScope release (NU5104); resolved 2026-12-15 by
  FileScope 0.1.0.

### D53. Rollout minors: every output of a bundled project, command help, one SBM3004 per package, and the explained SBM7213 difference

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-13. It applies D48 and D51 and changes no scoping
  of the BSI profile rules.
- **Context**: The rollout of 0.1.0-beta.2 to the CI tools found small defects: the symbol file of a bundled project
  belonged to the packaged project, `sbommark verify --help` printed the usage of the whole tool, and a package that was
  reached twice counted twice in SBM3004.
- **Decision**:
  1. **A bundled project owns every output that is named after its assembly.** The files that describe an assembly and
     sit next to it follow it (D48): the manifest (`.deps.json`), the runtime configuration (`.runtimeconfig.json` and
     `.runtimeconfig.dev.json`), the documentation (`.xml`), the symbols (`.pdb`) and the configuration of the assembly
     (`.dll.config`, `.exe.config`). The rule is the exact stem plus a known suffix, never a prefix of the stem, so a
     sibling whose name starts with the same text (`Contoso.Docs` and `Contoso.Docs.Tool`) keeps its own files.
  2. **A command has its own help.** `sbommark {command} --help` (or `-h`, `-?`) prints the help card of that command,
     the text of `sbommark help {command}`, through the output of the context (silent flag and log file apply). Without
     a command the usage of the tool is printed as before.
  3. **SBM3004 and SBM3045 are one finding per package id.** The unresolved licenses that the engine recorded are
     reported once for each code and package id, however often the graph reaches the package (the versions that several
     target frameworks restore). A package that a project packs next to another package gets its own pack, and so its
     own report.
  4. **SBM7213 differs between the pack and `check` by design (D51), and the guide says why.** The pack evaluates the
     model it generated and trusts the `built-from-source` provenance; `check` reads a document, where a property is
     not trusted. Making the two equal would let any document exempt a component by a property, which D51 rejected.
  5. **File-type licenses and per-framework hashes need no change.** CycloneDX records a file-type NuGet license as a
     license object named after the `LicenseRef` of SPDX with the text attached, and every file entry carries the SHA-1,
     SHA-256 and SHA-512 of its bytes, whatever the number of copies; tests pin both.
- **Alternatives considered**: Claiming every file of the same folder that starts with the stem (rejected: it takes the
  files of a sibling); a short usage per command in the code (rejected: a second text that can differ from the help
  card); trusting the provenance of an embedded SBOM in `check` (rejected: see rule 4).
- **Consequences**: A package of a tool that bundles its libraries attributes their symbol files to them. The help of a
  command is as long as its card.

### D54. Conformance rules evaluate what ships by default, and reviewed license conclusions in the project

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-13. It refines D6, D22, D23 and D48 (it amends item
  7 of D48) and applies D32, D49 and D50.
- **Context**: Two findings of the rollout fit together. (1) Build-only packages (analyzers, SourceLink, the SbomMark
  MSBuild extension) are recorded as CycloneDX `scope: excluded` or SPDX `BUILD_TOOL_OF` (D6) and do not ship, yet the
  component rules of the profiles (SBM7206, SBM7207, SBM7212 and the others of BSI, SBM7001 to SBM7005 and SBM7008 of
  NTIA, SBM71xx of CISA) fired for them, so the first pack of every project listed packages that are not part of the
  delivered software. (2) The only ways to give a shipped dependency the distribution (concluded) license that BSI asks
  for (SBM7207) were a decoration file and `SbomMarkConcludeFromDeclared`, which copies the declared license of every
  package without any review (option 2 of D23).
- **Decision 1, the scope of delivery**:
  1. **Default.** The component-level rules of every profile (`ntia-2021`, `cisa-2025`, `bsi-tr-03183-2`) evaluate only
     the components that ship. Document-level rules are not affected. Rule codes and clauses do not change, and the
     components that do not ship stay in the SBOM unchanged.
  2. **Not shipped, one definition.** Skipping requires positive evidence: a component is not shipped when the
     delivered roots reach it through some path, but through no runtime path. The roots are the described components
     (the subject first) and every component that no relationship reaches (so that a flat document without
     relationships skips nothing). A runtime path follows, from a component that ships, the depends-on relationships
     with a runtime or no scope (`BUILD_DEPENDENCY_OF` stays runtime) and the contains relationships, from the
     dependent to the dependency and from the container to the contained. A depends-on relationship with the scope
     build or development is not on a runtime path: in CycloneDX this is `scope: excluded` (with the property
     `sbommark:dependencyScope` `build` or `development`) on a component that an entry of `dependencies` reaches; in
     SPDX it is `BUILD_TOOL_OF`, `DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF` or `TEST_TOOL_OF`. A path of
     any kind follows every relationship of every kind and scope, from every component that it reaches, including
     one that does not ship. A component that a build tool needs at run time is therefore not shipped when only that
     tool reaches it (the subject depends on a build tool with the scope build, and the tool depends on a library with
     no scope: neither ships), and neither is a component that only a build tool contains, while a component that any
     runtime path from a root also reaches ships (a component of mixed scope, SBM2008, ships). A component that no
     root reaches at all, for example a runtime cycle that nothing reaches, has no positive evidence and is evaluated,
     whereas a cycle that hangs off a build tool and is reachable only through the build edge is skipped. Visited
     sets end cycles. This is the build-only test of D48 (extended to what only a build tool reaches), computed in one
     pass (`RuleText.NotShipped`); both readers
     normalize the direction of every relationship to dependent to dependency, so the pack of a generated model and
     `check` of a loaded model give the same answer in both formats.
  3. **Visible.** When a profile with component rules ran and at least one component was skipped, one information
     `SBM7307` gives the count and up to five names. It reaches the build log, the `check` output and report and the
     result of the API; it does not count as a finding (the summary of `check` counts warnings and errors, and "No
     findings." means none of those). An SPDX 2.x document checked against BSI applies only the format rule, so nothing
     is skipped and no line is added.
  4. **Strict opt-in.** `SbomMarkConformanceIncludeExcluded` (default `false`), `--conformance-include-excluded` of
     `generate`, `--include-excluded` of `check`, `SbomGenerationOptions.ConformanceIncludeExcluded` and
     `SbomCheckOptions.IncludeExcluded` evaluate every listed component and give no `SBM7307`.
  5. **D48 amended.** The rule-specific `!IsBuildOnly` terms of SBM7001 and SBM7008 are removed: by default the
     general skip contains every component they exempted, and in strict mode the user asked for every component, so
     one mechanism replaces two.
  6. **Known gap.** The model keeps the scope on relationships, never on a component. A CycloneDX component with
     `scope: excluded` that no `dependencies` entry reaches has no relationship in the model, is not recognized as not
     shipped and is evaluated. Fixing it needs a model field and changes of the reader, the writers and the revision
     digest; it is recorded as a follow-up and not part of D54. The strict mode is not affected. *Amended by D58:* the
     CycloneDX reader gives such a component a build or development relationship from the subject, so it is recognized
     and no model field is needed.
- **Rationale and sources (scope)**: BSI TR-03183-2 v2.1.0 (20 August 2025): 5.1 requires the recursive resolution of
  dependencies "for each component included in the scope of delivery ... at least up to and including the first
  component that is outside the scope of delivery"; 8.1.11 defines the scope of delivery as "all parts of software ...
  that are delivered with the software product", and parts that have to be acquired or obtained separately are not
  included; 8.4.3 classifies build SBOMs. **The caveat that makes the opt-in necessary:** 5.2.2 says "For each
  component included in an SBOM" the listed fields MUST be provided, and BSI defines no exemption for CycloneDX
  `scope: excluded` or SPDX `BUILD_TOOL_OF`. A strict reading, which a conformance audit or a consumer that reads every
  listed component may take, therefore applies the component rules to every listed component. The default is an
  interpretation (5.1 and 8.1.11 describe what is delivered), not a statement of the guideline; SbomMark makes it
  visible in every run through `SBM7307` and keeps the strict reading one option away. CycloneDX 1.6 defines
  `scope: excluded` as a component used for "test and other non-runtime purposes" that is "not reachable within a call
  graph at runtime"; SPDX 2.3 11.1 defines `BUILD_TOOL_OF` as "used when SPDXRef-A is used to build SPDXRef-B"; the NTIA
  2021 minimum elements and the CISA 2025 draft describe the components of the delivered target. Industry practice is
  split, which is why both modes exist: an online BSI checker (<https://shipmark.eu/tools/sbom-checker/>) does not count
  components marked `scope: excluded` ("not shipped, such as development tools"; its page, checked on 2026-12-13);
  CycloneDX for .NET records development dependencies as `scope: excluded` by default (its README, checked on
  2026-12-13); sbomqs checks every component of a BSI v2.1 SBOM without a scope guard, the CycloneDX generator for
  Node.js (its `--required-only` option) can restrict the output to required components, and
  Dependency-Track treats the scope as metadata. **Not re-verified:** the sbomqs, Node.js generator and
  Dependency-Track statements and the CycloneDX and SPDX wording above come from the research summary of 2026-12-13
  (an internal research note); verify them before they are quoted outside this document.
- **Decision 2, reviewed license conclusions**:
  1. **Item.** `SbomMarkConclude` items of the project: `Include` is the package id (letter case ignored), the
     metadata are `Version` (optional), `License` (required, an SPDX license expression) and `Reason` (required, not
     empty). The core API is `SbomLicenseConclusion` (`PackageId`, `Version`, `License`, `Reason`) in
     `SbomGenerationOptions.LicenseConclusions`; the tool takes the repeatable `--conclude-license
     "id=<id>[&version=<v>]&license=<expr>&reason=<text>"` with every value percent-encoded (a reason holds `;`, so the
     `;key=value` form of `--input-sbom` cannot carry it). The MSBuild task writes one such argument per item into the
     settings file, so a changed item regenerates the SBOMs, in all three call sites of the targets (pack, MSI and
     `packages.config`).
  2. **Provenance and reason.** The component gets the concluded license with the provenance `review` (the new
     `LicenseProvenance.Reviewed`, which uses the existing `sbommark:licenseProvenance` mechanism in both formats) and
     the reason in the property `sbommark:licenseReason` (one line: every run of white space, line break and other
     control character becomes one space, and the text is trimmed). The one-line form is made by one helper,
     `GenerationProperties.NormalizeLicenseReason`, wherever the property is filled: `ApplyConclusions` (so the item and
     `--conclude-license` give the same value) and both readers (a CycloneDX property or an SPDX package comment line of
     a loaded document), so that the line-based SPDX `licenseComments` and package comment hold the reason that the
     CycloneDX property does and a round trip keeps it. A reason that is empty after this (white space and control
     characters only) is a missing reason, `SBM3048`; a reason with line breaks is not rejected. In SPDX the reason is
     also
     the sentence "Concluded license reviewed by the SBOM creator: {reason}" in `licenseComments`; in CycloneDX the
     license is `acknowledgement: concluded`. The value `declared-copy` stays "not independently reviewed".
  3. **Match.** The conclusion applies to the components whose package URL type is `nuget` and whose name equals the id,
     except the subject, in the finished model of any engine (packages, folders, installers and merged SBOMs). Without
     `Version` it covers every resolved version; with it only that version, compared as a NuGet version (`16.3.0`
     equals `16.3.0.0`), and a version-specific item wins over a versionless one. It is applied even when the license
     differs from the declared one: that is the purpose of a review, and the reason holds the explanation.
  4. **Diagnostics.** `SBM3046` (warning): the item names a version that the graph does not resolve; it is not applied
     and the message names the resolved versions. `SBM3047` (warning): the package is not in the graph. `SBM3048`
     (error, thrown before anything is generated): no package id, no license, a license that is not an SPDX expression
     or is a `LicenseRef-` (which needs license text; use a decoration `license-text`), no reason, a version that is not
     a package version, or a repeated package id and version. Under `TreatWarningsAsErrors`, D49 promotes SBM3046 and
     SBM3047 to errors, as it does the other generation warnings.
  5. **Order of application.** After the engine and before the decoration, as a static step of `LicenseResolver`
     (no new software item). The precedence of the concluded license is therefore **decoration, then `SbomMarkConclude`
     item, then the license URL table (D5), then `SbomMarkConcludeFromDeclared` (D23), then none**; a decoration that
     sets or removes `concluded-license` replaces the reviewed conclusion and removes its reason, and a decoration
     that sets another property leaves it alone. The first-party subject keeps its own conclusion. SBM3004 is
     evaluated after the decoration (D51), so a reviewed conclusion resolves it.
  6. **`SbomMarkConcludeFromDeclared` stays** and is documented as a policy assertion ("we redistribute our
     dependencies under their declared licenses"), not as an independent review; the reviewed item is the
     recommendation for BSI SBM7207.
- **Rationale and sources (conclusions)**: SPDX 2.3 7.13 defines the concluded license as "the license the SPDX Document
  creator has concluded as governing the package", reached by analyzing the license information in the package and
  "other objective information, e.g., COPYING file, together with the results from any scanning tools, to arrive at a
  reasonably objective conclusion"; when it differs from the declared license an explanation SHOULD be given in the
  Comments on License field (`licenseComments`), which is why the reason is mandatory and written there. 7.15 defines
  the declared license as "the licenses that have been declared by the authors of the package". CycloneDX 1.6
  `licenses[].acknowledgement` is `declared` (the intent of the authors) or `concluded` (verified after analysis). BSI
  TR-03183-2 v2.1.0 maps the distribution license (5.2.2) to SPDX `hasConcludedLicense` and CycloneDX
  `acknowledgement: concluded` (Appendix, Table 9) and the original license (5.2.4) to the declared one, so SBM7207 is
  correct for a shipped component, and a copy of the declared license without a review does not say more than the
  declared license. Practice: Syft and the ScanCode SPDX writer leave `licenseConcluded` as `NOASSERTION`, and the
  Microsoft `sbom-tool` fills licenses from ClearlyDefined (research summary, not re-verified). The policy that the
  research finds defensible, and that the item supports: conclude per package after a review of the license evidence
  of that package (the nuspec expression and the license file), record the reason, and never conclude automatically for
  a URL-only or missing license, a `LicenseRef` without text, conflicting notices or embedded third-party code; keep a
  dual license (`A OR B`) unless a choice was made.
- **Alternatives considered**: A separate field `sbommark:concludedBy` for the provenance (rejected: the reader, the
  writers, the revision digest and `FormatShared` already carry the provenance in both formats, a second mechanism would
  duplicate each of them); applying the items inside `DependencyGraphStage` (rejected: it would miss merged and folder
  components and the order against the decoration); a silent unused conclusion (rejected: a stale or dead review is a
  real problem of the SBOM, hence SBM3046 and SBM3047); `;`-separated metadata like `--input-sbom` (rejected: a reason
  holds semicolons); keeping the D48 exemption of SBM7001 and SBM7008 in strict mode (rejected: strict would no longer
  mean every component, and two mechanisms would overlap); a profile switch instead of a scope filter (rejected: the
  rule codes and the clauses stay the same and the skip is visible); dropping the components that do not ship from the
  SBOM (rejected, D6: the information is kept).
- **Consequences**: The first pack of a project prints fewer SBM72xx warnings, because the build-only packages leave
  their lists, and one `SBM7307` information instead; a log parser that looked for a build-only package in an SBM72xx
  list finds it under strict mode only. A project reaches a clean BSI output for the shipped components by reviewing
  them, not by copying; a copy stays available as a policy. A stale or unused review is a warning, and an error under
  `TreatWarningsAsErrors`; a `Directory.Build.props` that lists reviews for several projects gives SBM3047 in a
  project that does not use a package (list the items per project, or use `NoWarn`). The items must not be conditioned
  on `TargetFramework`, which the outer build of a multi-targeted project does not see.

### D55. Version ranges and a declared-license guard for reviewed license conclusions

- **Status**: **Accepted (owner)**, 2026-12-13. It extends D54 (decision 2, reviewed license conclusions) and applies
  D27 and D49.
- **Context**: A reviewed conclusion of D54 names one exact version, so every routine update by a dependency bot makes
  the review stale (`SBM3046`) although the license of a package usually changes with a major version, not with a patch
  or a minor version. A range of versions would keep a review valid across those updates, but a license does change in
  minor versions too, and a range that covers such a release would conclude a license that nobody reviewed.
- **Decision 1, version ranges**:
  1. **Notation.** `Version` (`SbomLicenseConclusion.Version`, the `version=` part of `--conclude-license`) accepts
     NuGet's notation: `[1.0.0, 2.0.0)`, `[1.0,)`, `(,2.0]`, `[1.2.3]` and the other bracket forms, with white space
     allowed around the bounds.
  2. **A bare version is exactly that version.** In NuGet a bare version in a range means "that version or higher"
     (`1.2.3` is `[1.2.3, )`); here `1.2.3` is `[1.2.3]`, as it was in D54. This deliberately differs from NuGet,
     because a review of one version must not silently extend to every later one; the user guide says so prominently and
     writes `[1.2.3,)` for "or higher".
  3. **Comparison.** As NuGet compares versions (the in-house `NuGetVersion` of D27): `1.0` equals `1.0.0`, build
     metadata is ignored, a pre-release sorts before its release. A range is therefore plain comparison, and
     `2.0.0-beta` is inside `[1.0.0, 2.0.0)`; `[1.0.0, 2.0.0-0)` leaves the pre-releases of 2.0.0 out.
  4. **Strict syntax.** Where NuGet is lenient, an error is better than a guess, because a conclusion that covers more
     than its author meant is worse than a rejected one: a floating `*`, no bound at all (`(,)`), an inclusive bracket
     next to a missing bound (`[,2.0]`), a lower bound above the upper bound, a range that holds no version
     (`[1.0, 1.0)`), a single version in round brackets (invalid in NuGet too), more than two bounds, and text outside
     the brackets are `SBM3048`. Each version is also checked completely before it is normalized, as SemVer 2.0 and
     NuGet define it: one `+` at most, build metadata and release labels that are non-empty dot-separated identifiers of
     ASCII letters, digits and hyphens, and no leading zero in a numeric release label (`1.0.0-01`; NuGet refuses it
     too, checked with NuGet.Versioning on 2026-12-13). This check is local to `ReviewedVersionRange`: the shared
     `NuGetVersion` parser also reads package versions from restore graphs, nuspec files and folders, where being
     lenient keeps a real-world package in the SBOM, so it is not tightened. The shared comparison does compare numeric
     release labels of any length as numbers.
  5. **Specificity and overlap.** For each component the single winning conclusion is selected first, among the
     conclusions that match its package id and version: an exact version (a bare version or `[v]`) wins over a range,
     and that over no version. A more specific conclusion whose version does not match the component is not a
     candidate, so the less specific one that matches applies (normal precedence). The guard is checked on the winner
     only: a winner whose `Declared` license fails gives `SBM3049` and nothing is applied, and the component never
     falls back to a less specific conclusion, because the most specific statement about this version could not be
     applied as reviewed. Two ranges of one
     package id that share a version are `SBM3048` ("the version ranges overlap"), because the winner would depend on
     the order of the items; an exact version inside a range is allowed and wins. The duplicate check uses the identity
     text of the range (labels in lower case, numeric labels without leading zeros, as the comparison sees them), so
     `2.1.0`, `2.1.0.0` and `[2.1.0]` are one version, and so are `[1.0.0-beta]` and `[1.0.0-BETA]`.
  6. **Diagnostics.** `SBM3046` is raised when no component of the package is inside the version or range, and its
     message says "outside the reviewed version range" when a range was given. A package at several versions of which
     some are inside the range is not stale: the others are not concluded and are not reported, as for D54's exact
     version.
  7. **Where.** The parser and the matching are in the core library (`ReviewedVersionRange`, part of the
     `LicenseResolver` unit); the MSBuild task passes the text through, percent-encoded like the other values, and does
     not parse it (it targets `netstandard2.0` and has no NuGet dependency).
- **Decision 2, the declared-license guard**:
  1. **Attribute.** `Declared` (`SbomLicenseConclusion.Declared`, the `declared=` part of `--conclude-license`, the
     `Declared` metadata of the item) is the SPDX expression that the package declared when it was reviewed. It is
     optional; white space is the same as none. It is independent of `License`: a review may conclude
     `Apache-2.0 AND BSD-3-Clause` for a package that declares `Apache-2.0`.
  2. **Rule.** When it is given, the conclusion applies to a component only if the declared license of the component
     (the one that the package metadata gave, before the decoration) is the same expression. Both are parsed and the
     canonical texts compared, so white space, the letter case of identifiers and operators and redundant parentheses do
     not matter, and the order of the operands does: `MIT OR Apache-2.0` is different from `Apache-2.0 OR MIT`, and an
     exception, an or-later `+`, another operator and another grouping are different. When in doubt the licenses are
     treated as different, because a skipped review is a visible warning and a wrongly applied one is not.
  3. **`SBM3049`** (warning): the conclusion was not applied to a component because its declared license differs, or the
     package declares no license expression: "declared license changed since review: was X, now Y". It is one warning
     per component, and the other components of a range are concluded. It is not `SBM3046` and not `SBM3047`: the
     package is in the graph at a version that the item covers.
  4. **`SBM3048`**: a `Declared` license that is not an SPDX expression (`NOASSERTION` and `NONE` included) is invalid.
     A `LicenseRef-` is allowed, because a package with a license file declares a content-hashed `LicenseRef-` (D5), so
     a changed license text changes it; this differs from `License`, which refuses a `LicenseRef-` for lack of license
     text.
  5. **Record.** The component gets the property `sbommark:licenseReviewedDeclared` with the canonical `Declared`
     expression, next to `sbommark:licenseReason`, in both formats (CycloneDX component property, SPDX package comment
     line), so that an auditor sees what the review was based on; it travels through the writers, the readers and the
     revision digest like the reason, a decoration that sets `concluded-license` removes it with the reason, and a more
     specific conclusion without `Declared` removes the one that a less specific conclusion had set.
- **Decision 3, warnings as errors.** `SBM3049` is a generation warning, so D49 promotes it under
  `TreatWarningsAsErrors` as it does `SBM3046`. The user guide recommends, for a repository where Dependabot or another
  bot bumps packages, `<WarningsNotAsErrors>$(WarningsNotAsErrors);SBM3046;SBM3049</WarningsNotAsErrors>`, so that a
  stale review is a visible warning in the pull request and not a failed bump. That is a recommendation and not a
  default: a repository that wants every review current at every build keeps the strict behavior.
- **Decision 4, dependency.** The core library does not reference `NuGet.Versioning`, and it already has the
  `NuGetVersion` of D27 for parsing, normalization and ordering; `ReviewedVersionRange` adds a small parser on top of it
  (the grammar, the strictness, the overlap test) and is tested against the NuGet rules. Adding `NuGet.Versioning` to
  the core would add a package, a license review and a version to track for a comparison that the repository already
  owns, and would not give the strictness or the bare-version meaning (its range parser reads a bare version as a
  minimum and accepts floating versions), which would be code on top of it anyway. The MSBuild task passes strings
  through and references nothing.
- **Rationale and sources**: A license usually changes with a major version, so a major-version range keeps a review
  valid across routine updates and ends it when the next major version has to be reviewed again. Minor-version
  relicensing does happen, which is why `Declared` exists: Elasticsearch and Kibana moved from Apache-2.0 to SSPL and
  the Elastic License with 7.11 (Elastic, "FAQ on Software Licensing", <https://www.elastic.co/pricing/faq/licensing>,
  checked on 2026-12-13), and HashiCorp moved Terraform to the Business Source License from 1.6 (HashiCorp announcement
  of 2023-08-10; **not re-verified** in this session). NuGet documents a bare version in a range as "that version and
  above", `(1.0)` as invalid, 1.0 and 1.0.0 as equal, build metadata as removed and pre-release labels as compared
  without regard to case (<https://learn.microsoft.com/nuget/concepts/package-versioning>, checked on 2026-12-13); SPDX
  2.3 Annex D defines the license expression grammar, in which the operators are case-insensitive and parentheses only
  group.
- **Alternatives considered**: `NuGet.Versioning` (rejected, see decision 4); a bare version that means "or higher" as
  in NuGet (rejected: a review would silently extend to later versions, which is the failure that this decision guards
  against); a later item winning over an earlier one for overlapping ranges (rejected: the order of items in MSBuild is
  not a reliable statement of intent across imports); treating the operands of `OR` and `AND` as unordered when
  comparing the declared license (rejected for now: it is correct for these operators, but "when in doubt, different"
  costs a visible warning, while an equivalence that is wrong in one corner case would apply an unreviewed license; it
  can be relaxed additively); a `Declared` that defaults to the first license seen (rejected: a guard that nobody wrote
  is not a review); matching the declared license by the decoration-changed value (rejected: the guard is about what the
  package declares, and a decoration is the creator's own statement).
- **Consequences**: A major-version review survives patch and minor updates, and a relicensed minor version is a warning
  that names both licenses; an update of the major version is `SBM3046` (the next range has to be reviewed and added;
  the old range can stay for the versions that other projects still use). A repository that uses a range without
  `Declared` accepts that a minor relicensing goes unnoticed, which the user guide says. Two ranges of one package must
  not overlap, so a team that wants one license for `[1.0, 2.0)` and another for `[1.5, 3.0)` writes `[1.0, 1.5)` and
  `[1.5, 3.0)`. The new property is in the SBOM of every project that uses `Declared`, which changes its revision digest
  only for them.

### D56. A conjunction of licenses is written as acknowledged license objects in CycloneDX

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-13. It refines the license rows of the CycloneDX
  mapping (D22, D23) and the single-expression rule that D23 reports as `SBM2003`.
- **Context**: CycloneDX 1.6 `licenses` is either an array of `license` objects (each with an `acknowledgement`) or an
  array of exactly one `expression` object (`licenseChoice`, checked against `bom-1.6.schema.json`). The writer put a
  compound expression into the single `expression` form and, when the component also had a declared license, dropped
  the declared one with `SBM2003`. A reviewed conclusion such as `Apache-2.0 AND BSD-3-Clause` for a package that
  declares `Apache-2.0` (a conclusion that D54 and D55 explicitly allow) therefore lost its declared license in the
  CycloneDX SBOM, which also made the BSI rule `SBM7214` (no original license) fire, and repositories worked around it
  by listing `SBM2003` in `WarningsNotAsErrors`.
- **Decision**:
  1. **When.** The declared and the concluded value are both expressions, each is a single listed identifier, a single
     local `LicenseRef-` or a conjunction (`AND` only, nested conjunctions flattened in order) of those, and at least
     one of them is a conjunction. Then `licenses` is an array of `license` objects: first one object per declared
     identifier with `acknowledgement: declared`, then one per concluded identifier with `acknowledgement: concluded`
     (and the provenance of D23 as a `license.properties` entry on each concluded object, so the reader finds it). A
     listed identifier is `license.id`; a `LicenseRef-` is `license.name` with its `text`, as a single reference was
     already written, so the text of a reference in a conjunction is no longer lost (no `SBM2004` for it).
  2. **An identifier that is both declared and concluded** is written twice, once per acknowledgement. The schema has
     no `uniqueItems` rule and no field for a second acknowledgement on one object, and one object per acknowledgement
     is what the writer already did for two single identifiers (`MIT` declared and concluded). A reader that groups by
     acknowledgement (as the SbomMark reader does) then gets each side complete. Collapsing to one object would make
     the declared or the concluded side look incomplete.
  3. **What cannot be written this way** keeps today's behavior, a single concluded `expression` and `SBM2003` when a
     declared license exists: any `OR`, any `WITH` (a `license` object has only `id`, an identifier from the SPDX
     license enumeration of `spdx.schema.json`, and no exception, so `Apache-2.0 WITH LLVM-exception` cannot be said
     as an object), an or-later `+`, a `DocumentRef-` reference, and a missing or `NONE` declared or concluded
     license. A conclusion with `AND` and no declared license (NOASSERTION) is also unchanged: it is the single
     expression, and there is nothing to drop.
  4. **Reader.** `CycloneDxReader.ReadLicenses` already collects the objects of each acknowledgement and joins them with
     `AND` (`Combine`); it does not take the first or join with `OR`. The conjunction therefore reads back as the
     `AND` of its identifiers in the order written, and `ToString` of the model expression equals the text that was
     written for a conjunction without redundant parentheses. No reader change was needed (a test proves it).
  5. **SPDX** is unchanged: it has `licenseDeclared` and `licenseConcluded`.
  6. **`SBM7214`** reads the declared license of the model, which the round trip now keeps, so it does not fire for
     these components.
- **Consequences for output and digests**: The revision digest is computed from the model, which is the same, so a
  document that is loaded and saved again keeps its digest and identity and `verify` (hashes and the subject, not
  license text) is unaffected. The CycloneDX bytes of a component whose declared and concluded licenses meet the rule
  (conjunction on at least one side, both present) change from one `expression` to license objects, and the
  `bsi:component:effectiveLicense` property keeps the concluded expression as before. Components whose licenses
  are single identifiers, an `OR`, a `WITH`, or only one side present are written exactly as before. A document
  generated by an earlier version is read as before, and an SBOM that was embedded by an earlier version differs from a
  regenerated one only in the license entries of such components.
- **Alternatives considered**: writing the declared license as a component property when only the expression fits
  (rejected: readers and the BSI profile look at the `licenses` entries, and the data would stay hidden); writing every
  compound expression as objects (impossible for `OR`, where objects mean `AND`, and for exceptions); one object with
  the identifier for an identifier that is both declared and concluded (rejected, see 2); dropping the declared
  license and removing the warning (rejected: loses the original license that BSI TR-03183-2 asks for).
- **Rationale and sources**: CycloneDX 1.6 JSON schema `licenseChoice` and `license` (the copy in
  `test/DemaConsulting.SbomMark.Tests/Fixtures/Schemas/cyclonedx/`, checked on 2026-12-13); the semantics of several
  license objects as a conjunction follow the reader of this repository (D23); that a list of objects means `AND` is
  SbomMark's reading, **not verified** against a CycloneDX specification statement in this session, while `OR` can
  only be expressed with an `expression`.

### D57. A CycloneDX licenses array that mixes license objects with an expression is read whole and reported (SBM1107)

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-14. It refines D22, D23 and D56.
- **Context**: CycloneDX 1.6 `licenses` is either an array of `license` objects or an array of exactly one `expression`
  (D56). The reader accepted any array silently. A document from another tool that mixes the forms (for example a
  declared `MIT` object next to a concluded `A OR B` expression) was loaded, and a later save, which has to choose a
  valid form, wrote the single concluded expression with `SBM2003` and dropped `MIT`, so the meaning of the document
  changed after the user had never been told that the source was not valid.
- **Decision**:
  1. **Detect.** On reading a component or a file, an array with more than one entry and at least one `expression` (a
     mix, or several expressions), or an entry that holds both a `license` object and an `expression` (the schema
     allows one of the two in an entry), is reported as the new warning **SBM1107** ("CycloneDX licenses were not in a
     valid form ...; a component keeps every license and a file keeps its first") in the load diagnostics, naming the
     component, in the family of the other load warnings of a source that is not valid (SBM1101, SBM1102 and SBM1104
     are warnings too).
  2. **Load faithfully, do not reject.** Every entry of a component is read as before: the entries of one
     acknowledgement are joined with `AND` (D56), an entry without an acknowledgement is declared (as CycloneDX before
     1.6 reads), and an entry with both a license object and an expression counts as two entries (the expression with
     the acknowledgement of the entry, the object with its own). The model
     therefore holds the whole information, so `check` (license policy, BSI SBM7207 and SBM7214) and `verify` see the
     licenses that the document states, and a conversion to SPDX keeps declared and concluded. Rejecting the
     licenses (NOASSERTION, as SBM1104 does for a license that cannot be parsed) would make `check` report a missing
     license that the document has and would make `verify` and the license rules meaningless for the component;
     rejecting the document (an error) would make every file of such a producer unusable, although the information is
     recoverable. The warning, which fails `TreatWarningsAsErrors` builds that load such input, is the notice.
  3. **A later save** writes a valid form: license objects when D56 applies, otherwise the single concluded expression,
     with the existing `SBM2003` when a declared license cannot also be written. Nothing is changed without a
     diagnostic any more: the load warning says that the source is not valid, and the save warning says what could not
     be written.
  4. **Not affected.** Objects only, and exactly one expression, are valid and give no diagnostic.
  5. **Files.** A file of the model has one license, so the reader takes the first entry of a file (as before, after an
     entry with both is split in two, so the expression comes first); the
     entries after the first are now counted as `additional file licenses` (unrestored: every save reports them under
     SBM2006) instead of being dropped without a word, and an invalid file array gets SBM1107. So SBM1107 does not
     promise that every entry of a file was read.
- **Alternatives considered**: reject the licenses of the component (rejected, see 2); an error that fails the load
  (rejected, see 2); a new family 2xxx code (rejected: it is a property of the input, which the 1xxx family describes);
  taking only the expression or only the objects (rejected: it picks one side by a guess).
- **Consequences**: A document with a mixed array loads with a warning instead of silently; the license information of
  the model is the same as before this decision. The SBM1107 title and the list of load diagnostics in the user guide
  and the API documentation name the code. A new catalog entry is added.

### D58. A component-level `scope: excluded` that no relationship reaches is kept as a build relationship from the subject

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-14. It closes the known gap of D54 (decision 1,
  item 6) and refines D6 and D54.
- **Context**: D54 decides that a component is not shipped from the relationships of the model (a depends-on with the
  scope build or development). The model keeps the scope on relationships, never on a component, so a CycloneDX
  component that another generator marks `scope: excluded`, but that no `dependencies` entry reaches, had no
  relationship, was a root of the delivery traversal and was evaluated as shipped by the conformance rules, in
  contradiction with the evidence in the document.
- **Decision**:
  1. **Synthesize, do not add a field.** After the dependency entries are read, the CycloneDX reader gives every
     component with `scope: excluded` that no relationship reaches one `depends-on` relationship from the subject with
     the scope the component would have had on an edge (`Build`, or `Development` with the property
     `sbommark:dependencyScope`). No model field, no change of the revision digest and no change of the conformance
     rules were needed: `RuleText.NotShipped` (D54), the report, the license resolver and both writers already treat
     such a relationship as "not shipped".
  2. **Why this and not a component field.** A field would have to be honored by the rules, the report, the decoration
     engine (which reclassifies scope on relationships), both writers and the digest, and SPDX would have to turn it
     into a relationship anyway because SPDX has no component-level scope. The relationship is also what SPDX needs.
  3. **Round trip.** CycloneDX writes the component as `scope: excluded` (with the scope property) and adds it to the
     dependencies of the subject, which a second read finds already in place, so the result is stable. The first save
     of a document that had no entry for the component adds that entry, as every save normalizes the graph (the
     digest is of the model, which is the same after the load).
  4. **CycloneDX to SPDX.** SPDX has no component scope; the relationship is written as `BUILD_TOOL_OF` (or
     `DEV_DEPENDENCY_OF`) from the component to the subject, so the meaning ("not part of what is delivered") survives
     the conversion and SPDX `check` gives the same decision (a test proves it).
  5. **Positive evidence only (D54).** Only `excluded` is evidence. `optional` means "may not be installed", not that
     the component is outside the delivery, and stays runtime, as does a missing scope and `required`. A component
     that any dependency entry already reaches keeps the scope that the entry gives it. The subject is never given a
     relationship to itself.
  6. **Where no relationship can carry the scope**, the scope is not dropped silently: a document without a subject,
     an excluded component that is only contained by another component (a contained component ships with its
     container, D54), and a `file` component marked excluded (a file of the model has no depends-on relationship, and
     a file is never evaluated by the component rules), are counted as `component scope` (unrestored, so every save
     reports it in SBM2006), and the element is evaluated as before.
  7. **SbomMark's own output is unchanged**: it always has a dependency entry for every edge, so no component gets a
     synthesized relationship (a test of the existing corpus covers it).
  8. **D54 amended**: the known gap of D54 is closed for CycloneDX; the strict mode is not affected.
- **Alternatives considered**: a `Scope` field on `Component` (rejected, see 2); synthesizing the relationship from the
  document root without a subject (rejected: there is no component to depend on it, and inventing one would be a
  guess); treating `optional` as not shipped (rejected: not positive evidence); reporting each synthesized relationship
  with a diagnostic (rejected: it is the intended reading of the source, not a loss).
- **Consequences**: A document with a build tool in `components`, marked `excluded`, and no `dependencies` is no longer
  evaluated against the component rules by default; one `SBM7307` names it, and `--include-excluded` evaluates it. A
  saved copy of such a document has a dependency entry that the source lacked. CycloneDX to SPDX conversion writes
  a `BUILD_TOOL_OF` relationship for it.
- **Rationale and sources**: The CycloneDX 1.6 JSON schema (the copy in
  `test/DemaConsulting.SbomMark.Tests/Fixtures/Schemas/cyclonedx/`, checked on 2026-12-14) defines `excluded` as
  "components that ... document component usage for test and other non-runtime purposes" that "are not reachable within
  a call graph at runtime", and `optional` as "optional at runtime", "not capable of being called due to them not being
  installed or otherwise accessible by any means". An optional component is one that a deployment may or may not
  install, so it can be part of what is delivered; that is why `optional` is not treated as positive evidence of not
  shipping (D54), while `excluded` states that the component is for non-runtime purposes. SPDX 2.3 11.1 defines
  `BUILD_TOOL_OF` (D54).

### D59. Embedded data: the data kind in SPDX, relationship comments in CycloneDX, and BSI rules for content without a file

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-14. Pre-0.1.0 cleanup PR B, from the adoption by a
  library that compiles two data files into its assembly as embedded resources. It refines the kind and relationship
  rows of the format mappings (D6, D14, D22), the dropped-data reports of D21, the BSI interpretations of D22 and the
  scope of delivery of D54. PR A took D57 (SBM1107) and D58 (`scope: excluded` read as a build relationship), so this PR
  is numbered D59 and D60.
- **Context**: The adopter models the files as components that the package contains, with upstream source components,
  in a decoration file. It hit three gaps. (1) The documented decoration kind `data` failed the pack under
  `TreatWarningsAsErrors` with SBM2018, because SPDX 2.3 has no data purpose, so the adopter used `other`, and
  CycloneDX then said `library`. (2) A decoration relationship `comment` failed the pack with SBM2002: the decoration
  accepted it (the validator and the JSON Schema both do), the model holds it, SPDX writes it as the relationship
  `comment`, and the CycloneDX writer dropped it with a warning, because a CycloneDX dependency has no comment field.
  (3) The BSI rules SBM7203, SBM7205, SBM7208 and SBM7209 named the embedded components.
- **Decision 1, the data kind.** CycloneDX writes the type `data` (it already did; 1.6 allows a `data` component with
  only the common fields, and the optional `data` array of a component is not required, so the output stays valid
  against the 1.6 schema). SPDX writes `primaryPackagePurpose: OTHER` and the package comment line
  `sbommark:kind=data`, which the SPDX reader maps back, so the round trip through both readers keeps `data`. The
  diagnostic is the **information** SBM2019, not the warning SBM2018. `OTHER` was chosen over `FILE` (SPDX 2.3: a
  single file that can be distributed independently) and `ARCHIVE` (a bundle of files): an embedded resource is
  neither, and `FILE` would read back as the `file` kind and not as data. The loss of the purpose is inherent in the
  format and the kind is kept, so nothing is lost, which is what an information means (`SbomSeverity.Info`: nothing was
  lost). The other CycloneDX-only kinds (`device-driver`, `platform`, `machine-learning-model`,
  `cryptographic-asset`) stay the warning SBM2018: the adopter did not need them, and changing them is outside this
  PR; they have the same round trip, so a later decision may treat them alike.
- **Decision 2, relationship comments.** A decoration relationship `comment` is supported. SPDX keeps writing it as the
  relationship `comment`. CycloneDX has no field for it (`dependency` has `ref`, `dependsOn` and `provides`), so the
  writer puts the comments of the relationships that start at a component into one property of that component,
  `sbommark:relationshipComments`, a JSON array of `{kind, to, comment}` objects in the order of target key, kind and
  comment (deterministic), and the reader applies them to the matching relationships after the dependency entries are
  read. A malformed value, or a comment for an edge that the document does not have, is counted as unmapped data
  (`malformed relationship comments`, `relationship comments`) and kept in the bag, so nothing disappears silently.
  SBM2002 is not raised any more and the code is reserved (the catalog and the public documentation say so); the
  golden files of the corpus changed accordingly (the property is in the CycloneDX output of a converted SPDX document
  that had relationship comments, and the SBM2002 line is gone).
- **Decision 3, BSI rules for content without a file.** BSI TR-03183-2 v2.1.0 (official PDF, clause 3.2.1): "For
  components that comprise multiple components in a manner that the original components cannot be determined the
  original components SHOULD be listed with the appropriate information according to sections 5.2.2, 5.2.4 and 5.2.5.
  Information that is not available due to the way a component is assembled has to be omitted even if it is specified as
  a required data field, e.g. the hash or filename of the component." Components are "a logical component, a single
  executable file or an archive file" (3.2.1); the file-level fields (file name 5.2.2, hash of the deployable
  component, the executable, archive and structured properties) describe a file. **Assembled content** is therefore
  exempt from SBM7205, SBM7208 and SBM7209: a component with no own-file evidence (a file name, any hash of itself or of
  its distribution, or a contained file) that a `contains` or `derived-from` edge reaches from a component with own-file
  evidence or from such content (`RuleText.IsAssembledContent`; a visited set ends cycles). The evidence is positive and
  structural, as in D54: an edge from a container that demonstrably has a file is required, so a component that only a
  `depends-on` reaches, or whose container has no file itself, is evaluated in full. It is not restricted to a
  generated model, as the provenance property exemptions of D28 are, because it uses no property: the edges and the
  missing hash survive a CycloneDX round trip, and `check` of the saved SBOM must give the answer that the pack gave (a
  test proves it). SBM7203 is **not** exempt (the entity that created the data is known to the author, and 3.2.2 asks
  the creator even of a logical component), nor are the rules about completeness, licenses and identifiers. **The
  strict path**: a component that states `filename` or `hashes` in its decoration claims a file of its own and every
  rule applies, including SBM7208 and SBM7209 (there is no decoration key for the classification; adding one is
  recorded below). There is no new switch, and `--include-excluded` keeps its meaning (D54).
- **Alternatives considered**: giving the embedded data the file name and hash of the containing file (rejected: it
  would state a hash of something that is not the component, which is false evidence); a decoration marker such as
  `embedded: true` (rejected: the structure already says it, and a marker could be set without a containing file);
  exempting every component with no hash (rejected: that hides a package whose hash could not be resolved, SBM3003);
  `FILE` or `ARCHIVE` for the SPDX purpose (see decision 1); keeping SBM2002 as a warning and listing it in
  `WarningsNotAsErrors` (rejected: the information is kept elsewhere, so it is not a loss); demoting SBM2002 to an
  information (rejected: a comment of a foreign SPDX document would then be dropped for CycloneDX with only an
  information).
- **Consequences**: A decoration can say `kind: data` and add `comment` to any relationship and pack under
  `TreatWarningsAsErrors`. A converted SPDX document with relationship comments now carries them in CycloneDX properties
  (the revision digest is computed from the model, so a loaded and saved document keeps it). Embedded content stops
  producing three BSI warnings; every other component is evaluated exactly as before. Follow-up (not done): a decoration
  key for the executable, archive and structured properties, so that a component that claims a file can satisfy
  SBM7209; the same information treatment for the other CycloneDX-only kinds.
- **Rationale and sources**: BSI TR-03183-2 v2.1.0 clauses 3.2.1, 3.2.2, 5.2.2 (the copy read with DocDown in the
  research folder of the project, clause numbers as in D22); SPDX 2.3 specification, package purpose values
  (APPLICATION, FRAMEWORK, LIBRARY, CONTAINER, OPERATING-SYSTEM, DEVICE, FIRMWARE, SOURCE, ARCHIVE, FILE, INSTALL,
  OTHER); CycloneDX 1.6 schema (`component` type `data`, `dependency`, `pedigree`), the copy in
  `test/DemaConsulting.SbomMark.Tests/Fixtures/Schemas/`.

### D60. A derived-from relationship, and what a derived-from source means for scope

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-14. Pre-0.1.0 cleanup PR B. It extends D6 and D54
  and D59.
- **Context**: A reviewer of the embedded-data model noted that `contains` says that the source physically includes the
  target, which misstates data that was adapted into a different form: the upstream word list is not in the file, but
  the file derives from it, and the attribution of the list applies.
- **Decision**: A decoration relationship `type: derived-from` (from the derived component to its origin, no `scope`,
  optional `comment`) adds a neutral edge `RelationshipKind.DerivedFrom`.
  1. **SPDX 2.3** has no `DERIVED_FROM` (that name is SPDX 3). `DESCENDANT_OF` ("A is a descendant of B": same lineage
     but postdates) states a derivative work in the direction of the edge, so the writer writes
     `{derived} DESCENDANT_OF {origin}`. The reader maps `DESCENDANT_OF`, and `ANCESTOR_OF` from the other side (its
     type is kept in `SourceType`, so a same-family save writes it again), to derived-from. `GENERATED_FROM` is not
     mapped: it is the output of a generator and also describes a binary and its sources, so reading it as derived-from
     would pull sources into scope; `VARIANT_OF` leaves the order open. Both stay unmapped and are kept as before.
  2. **CycloneDX 1.6** has `pedigree.ancestors`, whose members are full components. A component that is also at top
     level cannot repeat its `bom-ref` (they are unique), and a copy of the origin would split its identity, so
     pedigree is not used. The writer lists the origin in the `dependsOn` of the derived component (so that tools
     which read only the graph see it, and it is `required`) and writes the property `sbommark:derivedFrom` with the
     key of the origin on the derived component; the reader turns an edge with that property back into derived-from.
     This is the same shape as `contains` (D14).
  3. **Shipped.** A derived-from source carries an attribution obligation, so it ships: a derived-from edge is on the
     runtime path of the scope of delivery (D54), the reports treat the source as redistributed like a contained
     component, the license resolution counts the edge as shipping, and a merged input SBOM keeps the edge. Skipping
     the source would hide a missing license of third-party data that is part of what is delivered. Its file-level BSI
     fields follow D59 (it is assembled content when the derived component is).
  4. **Model.** Like `depends-on`, a derived-from edge never touches a file (`Validate`, both readers). The canonical
     order puts it after `depends-on`.
- **Alternatives considered**: `GENERATED_FROM` for SPDX (see 1); `VARIANT_OF` (no direction); `pedigree.ancestors` for
  CycloneDX (see 2); a `contains` edge with a note (rejected: it is the misstatement that the reviewer found); leaving
  the source out of scope (rejected, see 3).
- **Consequences**: `schema` of the decoration stays `sbommark-decoration/1` (a new enumeration value of `type`; a file
  without it reads as before). A foreign SPDX document with `DESCENDANT_OF` or `ANCESTOR_OF` is no longer an unmapped
  relationship type: SBM2001 is not reported for it, and it is read as derived-from. The digest of such a loaded
  document is computed from a model that now holds the edge.

### D61. The 0.1.0 readiness review of the core library and the tool: qualification evidence and input contracts

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-14. Fixes the findings of the 0.1.0 readiness
  reviews of the core library and the tool, except the prerelease FileScope dependency, which stays an owner decision.
  **Accepted for 0.1.0** (2026-12-15): the owner directed and approved this decision, and 0.1.0 adopts it.
- **Context**: The reviews found that `--validate` ran seven happy paths, which is thin evidence for qualifying the
  installed tool in a regulated environment, that a few inputs were accepted or ignored without a word (an undefined
  `SbomFormat`, `--results` without `--validate`, option lists that the caller still owned), and that two messages did
  not tell the truth (SBM3006, and the error of `report` for a package without an SBOM, which had no code).
- **Decision**:
  1. **Self-validation covers the failure paths.** Ten tests join the seven: each format alone, a package whose file
     was replaced or removed after the embedding (`verify` exits 1), the extraction round trip (the package verifies
     against each extracted file), a package without an embedded SBOM (SBM6001 from `verify`, `check`, `report` and
     `extract`, and no file from `extract`), a `check` that fails on a denied license (SBM7301, exit 1) and one that
     passes (exit 0), bad input to `check` (SBM1001, SBM7306, SBM7305), `check` and `report` of both formats, and the
     usage errors. Each is generated in its own temporary folder from a fixture that the tool writes (no input files),
     takes milliseconds, and is a result of the TRX file under a stable name that starts with `SbomMarkTool_`. A failure
     test checks the exit code and the code of the error that the run logged, so a command that fails for another reason
     does not pass. Folder generation, the MSI fallback, response files and the help-card catalog stay covered by the
     tool tests of the repository; the self-validation does not duplicate them (a regulated user who needs them cites
     the test suite).
  2. **`--results` needs `--validate`.** Only self-validation writes a results file, so naming one without `--validate`
     (also with `--help` or `--version`) is an argument error: `Error: --results (--result) can only be used with
     --validate`, exit code 1, and nothing else runs. The check is in `Program.Run`, not in `Context.Create`, so that
     the parser stays a parser. The short help lists the alias as `--results, --result <file>`: the alias is accepted
     and documented, the DEMA tools that came after the first generation show it the same way (YamlLint, ApiMark,
     NuGetInstaller), and a tool that has no installed base does not need to hide a legacy spelling.
  3. **`report` reads a package like the other commands.** It uses `NupkgSbom.ReadEmbedded`, so a missing or broken
     package is SBM3007 and a package without an embedded SBOM is SBM6001 (exit code 1), the codes of `verify` and
     `extract`. The tool writes the SBM6001 line itself (`Context.WriteCodedError`, with the MSBuild origin when
     requested) because the public API gives it no diagnostic object for a null result; `check` uses the same method.
  4. **Format lists are validated.** `NupkgSbom.Embed` and `NupkgSbom.Extract` throw `ArgumentOutOfRangeException` for
     a value that is not a defined `SbomFormat`, before the package is touched, as `SbomDocument.Save` and the format
     registry already do. A duplicate of a defined format is harmless.
  5. **Options are snapshots.** The list properties of `SbomGenerationOptions`, `SbomEmbedOptions` and
     `SbomAssetsBinding.TargetFrameworks` copy the list into a read-only collection when they are set (as
     `SbomCheckOptions.Profiles` already did), and a null list is an `ArgumentNullException` at that point. The property
     types stay `IReadOnlyList<T>` and every initializer (a collection expression or a list) still compiles, so the API
     is source-compatible; only the later change of the caller's list stops having an effect. The elements are not
     copied: `SbomDecoration`, `SbomInputSbom` and the other element types are immutable or init-only data.
  6. **SBM3006 says what it checks.** The title now reads "the supplier is missing or repeats the package id or the
     project name of the assets file", which is what the generator compares (the SDK defaults the authors to the
     assembly name, which is usually one of the two).
- **Alternatives considered**: Narrowing the qualification claim instead of widening the suite (rejected: the claim is
  the point of `--validate`); a warning instead of an error for `--results` alone (rejected: a pipeline that expects
  evidence must fail); removing the `--result` alias (rejected: it is documented and tested, and removing it is a
  breaking change for no gain); exposing the options as immutable collection types (rejected: it breaks source
  compatibility for callers that assign a `List<T>`).
- **Consequences**: `Validation.Run` reports 17 tests; requirements that cite the self-validation results by platform
  (`SbomMarkTool-Platform-*`) cite the new tests too. The text of SBM3006 and the exceptions of `Embed` and `Extract`
  are part of the 0.1.0 contract. `report` on a package no longer reads a non-standard manifest layout that the
  library does not know: it reads what `NupkgSbom.ReadEmbedded` reads, as the other commands do.

### D62. Builds of one checkout: isolate the publish step, no cross-process lock; settings that a response file cannot carry go on the command line

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-14. The 0.1.0 readiness review of the MSBuild
  extension (B-01, S-01 to S-06). **Accepted for 0.1.0** (2026-12-15): the owner directed and approved this decision,
  and 0.1.0 adopts it.
- **Context**: Two findings concern the pack. (a) Two `dotnet pack` runs against one checkout shared the folder
  `obj/tool-publish/`, which `PackSbomMarkTool` emptied and filled with a publish of the tool that also rebuilt the
  tool; a run could remove the folder under the other one (observed: "Could not find a part of the path", and a pack
  that stayed running in the review). (b) The settings file is a response file of the tool, which drops a line that
  starts with `#` and reads a line that starts with `@` as another response file, and ends an argument at a line break.
- **Decision**:
  1. **The publish step is private to a build.** `PackSbomMarkTool` publishes the tool into `obj/tool-publish/{guid}/`
     and publishes it with `NoBuild=true`: the project reference already built the tool, so the step only reads the
     build outputs and writes its own folder. The folder is deleted after `Pack` (`_RemoveToolPublish`).
  2. **No lock between build processes.** A lock was built and tried: an exclusive open of a lock file around the
     self-host build, released by the operating system when its process ends, with `Yield` while waiting. It made the
     solution pack hang, even within one build: a build node runs one project at a time, and the section that holds
     the lock builds projects that other projects, waiting for the lock, are part of. A lock that can wait for a
     project that waits for it cannot be made safe without restructuring the self-host build, so the support
     statement is narrower instead: the projects of one solution are packed in parallel (`-m`) and that is tested
     (`SbomMarkMsbuild_Pack_SolutionInParallel_CompletesWithEveryPackageEmbedded`); two builds of one checkout at
     the same time are not supported, because the SDK itself writes the shared `obj/` and `bin/` folders of each
     project (the nuspec, the API report of the core library) and fails with a file error when two builds meet.
     Use one checkout per build (a CI job has one).
  3. **A setting that a response file cannot carry** is written as a comment line, `#!literal {option} {value}` with
     the option and the value percent-encoded, and the task puts the pair on the command line after the response
     file. The values are those that start with `#` or hold a line break. A value that starts with `@` is written
     with the escape `@@` that the tool has, and so is a value of the task itself. The tool needs no change.
  4. **A missing .NET 10 runtime is SBM5004**, as the documentation said: the task asks the host for its runtimes
     (`dotnet --list-runtimes`) and rejects it, before it starts the tool, when none is a `Microsoft.NETCore.App` of
     version 10 or later. A host that cannot answer is not rejected: the tool is started, and its failure is SBM5005.
  5. **Real Visual Studio and C++ builds** are a known limitation of 0.1.0: the `vcxproj` support (`packages.config`,
     `PackageReference`, `OutDir`, `IntDir`, `ConfigurationType`) is verified with stub projects only, and a pilot
     confirms it. No test with Visual Studio is built for 0.1.0.
  6. **The development dependency is not automatically private.** An ordinary `PackageReference` written by hand
     makes the extension a dependency of the package that is packed; `dotnet add package` writes
     `PrivateAssets="all"`, and a hand-written reference must too. The package tests cover both.
- **Alternatives considered**: a lock around the whole pack (rejected for the deadlock in 2, and a failed build would
  leave the lock to a reused node); a lock only around the publish (rejected: the publish no longer shares anything);
  escaping `#` in the tool's response file parser (rejected for this review: it is a change of the tool and of its
  contract; the command line carries the value as well).
- **Consequences**: the settings file of a project whose setting starts with `#` or holds a line break has a literal
  line, and the incremental build sees it as any other change. The node reuse of MSBuild with `SbomMarkTaskHost` is
  tested with a copy of the task assembly that the next build replaces; without the task host the assembly stays
  locked in a kept node, which depends on the operating system and is not asserted.

### D63. What an embedded SBOM states about its own package is carried, and the provenance is stable

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-15, for the 0.1.1 patch release. It refines D32
  (the merge), D40 (the supplier) and D20 (completeness). No public API changes: the new `ValueSource` member, the
  `EmbeddedSbom` record and the merger settings are internal, and D63 adds nothing to `PublicAPI.Unshipped.txt`.
- **Context**: The first transitive pilot (five tools that pack against two libraries which embed SbomMark 0.1.0 SBOMs)
  showed three weaknesses of the merge. (1) The embedded SBOMs of the libraries state `complete` for their dependencies
  and assemblies, but the merged library component stayed `unknown`, so BSI `SBM7206` persisted. (2) The supplier source
  stayed `inferred` although the embedded SBOM states the supplier. (3) `sbommark:sourceSbom` was a sentence with the
  creation time of the source SBOM, so it changed on every upstream rebuild even when nothing else did.
- **Decision**:
  1. **Completeness of the dependency itself.** The statements that the embedded SBOM makes about its root are carried
     onto the component of the dependency, separately for the dependencies (CycloneDX
     `compositions` with `dependencies`; SPDX known-empty and `NOASSERTION` relationships) and the contents
     (CycloneDX `assemblies`; SPDX has no equivalent, so nothing is carried there). The rule:
     - **Decided on the final graph.** The merge only *records* the statements on the component (the internal
       `Component.Carried`); `SbomGenerator.Generate` decides them once, after the engine (the detectors, the plugins of
       D31) and the decorations (D13 and following) have added every edge, by `EmbeddedSbomMerger.ApplyCarried`. A
       decision at merge time would keep a `complete` on a component that a plugin, a later detector or a decoration
       then gives another dependency or part (found by the review of PR 57). A decoration that states the completeness
       of the dependency (`dependencies-complete`) wins over the recorded statement, whichever way it says.
     - It applies only when the root of the SBOM names the package with exactly its id and version (the strict root
       match of D32, not the placeholder-version leniency of the SPDX 2.2 of Microsoft.Sbom.Targets: such a root says
       nothing about this version), and not to an input SBOM (D38). The version is compared by NuGet equality, not by
       text: `1.0.0-beta.01`, `1.0.0-BETA.1` and `1.0.0-beta.1` are one version, and so are `1.0.0+build` and `1.0.0.0`
       and `1.0.0`.
     - **Positive evidence only** (the care of D54): only a statement is carried; an unknown (a missing claim, a
       `not_specified` aggregate) carries nothing.
     - **Our statement wins** (D20, D32): a completeness that the model holds at the end (complete or incomplete, from
       the restore graph, a decoration or a detector) is never replaced and never downgraded. In practice the restore
       graph makes the dependencies of a package complete already, so the dependency statement matters for the flows
       whose graph is unknown (the nuspec detector, `packages.config`), and the contents statement matters in every
       flow.
     - **An incomplete statement is carried as it is**: a list that the SBOM calls incomplete stays incomplete with more
       entries, so no check is needed.
     - **A complete statement is carried only while our final graph adds nothing to the list it called complete.**
       In the final model, every dependency (depends-on edge to a component) of the dependency must be a
       direct dependency of the root of the SBOM, whatever the scope of that edge (the SBOM's complete list includes its
       build-only entries, which we do not merge); for the contents, every component that the dependency contains must
       be a component that the root contains. The merge adds the edges of the SBOM, so the graph is a superset of the
       SBOM's list: the check fails exactly when we hold evidence of a dependency or part that the SBOM does not list.
       "Complete" means that the list is all there is, and our extra entry shows that it is not for this build (another
       resolved version, an assets file or a decoration that adds something): the component stays unknown, which is the
       safe answer, and a person can state it in a decoration. Files are not compared: the files that the build
       attributed to the dependency by identical bytes (D48) are files of the dependency, not a list of its contents,
       and the assemblies statement stands beside them (without this exception a tool that bundles a library could never
       carry it, which is the case that the pilot showed).
  2. **Supplier source.** The vocabulary of `sbommark:supplierSource` was `inferred` (a guess from the authors) and, by
     omission, declared. It gains **`embedded-sbom`** (the model's `ValueSource.EmbeddedSbom`), written and read in both
     formats. A supplier that is taken from an embedded SBOM gets it, for a created component and for the dependency.
     Precedence: a supplier of the caller, of a decoration or declared by a detector is never replaced (D40: a missing
     supplier is filled, a different one is no conflict); a supplier of the model that was only **inferred** is replaced
     by the supplier that the SBOM states, because a stated supplier is stronger than the authors of the nuspec; a
     supplier that the SBOM itself marks as inferred stays `inferred` and replaces nothing (the SBOM is the source but
     its own statement is a guess). An input SBOM keeps the source declared and replaces nothing. D65 adds the value
     `decoration` for a supplier that a decoration file set; it is never replaced either.
  3. **Provenance.** `sbommark:sourceSbom` keeps its name and its multi-value form (entries sorted and separated by
     `; `), and **changes its value**: each entry is four fields on single spaces, `{source} {format} {path} {id}`: the
     package URL of the dependency (the file name of an input SBOM), the format token (`cyclonedx-1.6`, `spdx-2.3`,
     `spdx-2.2`), the path of the document in the package (the file name of an input SBOM), and the stable identity of
     the document: its CycloneDX `serialNumber` or SPDX `documentNamespace`, else `sha256:` and the hash of its bytes. A
     document that SbomMark wrote derives its identity from the artifact type and the package identity (D8), so a
     rebuild keeps it. There is no timestamp. A space, a semicolon, a percent sign or a control character inside a field
     is written as percent-encoded UTF-8, exactly `%XX` for each byte of the character (a no-break space is `%C2%A0`;
     other characters, accented letters and characters above U+FFFF included, stay as they are), and a reader decodes
     the same way (`EmbeddedSbomMerger.ParseSourceEntry`). Example:
     `pkg:nuget/Contoso.Widgets@1.2.0 cyclonedx-1.6 _manifest/cyclonedx_1.6/manifest.cdx.json urn:uuid:5b1d...`. Both
     writers write it as before (a CycloneDX property, a `name=value` line of the SPDX package comment) and both readers
     read it back as a component property.
  4. **Per-field attribution is future work.** A property that lists which fields of a component came from the SBOM
     needs the merge to record, for every fill, what it filled; the two statements that matter for conformance
     (the supplier and the completeness) are attributed by `supplierSource` and by the completeness itself, so a
     per-field list is left for a later release.
- **Change of a documented value**: the format of the value of `sbommark:sourceSbom` changes from the sentence of 0.1.0
  (`{purl} ({format} {version}, {created})`) to the four fields. It is a component property, not public API, so a patch
  release may change it; the change is documented in the user guide, and a reader that parsed the sentence must read
  the four fields. Documents that 0.1.0 wrote are read as before (the property is carried as text: neither the readers
  nor `check` and `verify` parse it, and a test reads, verifies and rewrites a document that holds the sentence), and
  the next merge writes the new form.
- **Alternatives considered**: carrying `complete` without the graph check (rejected: it would assert a list that our
  own evidence contradicts); carrying only a statement that agrees exactly with our own, or never when our graph has a
  dependency of its own (rejected for files: the files that the build attributed by hash are why the pilot's libraries
  were containers); carrying `unknown` or making `unknown` explicit (rejected: no evidence); keeping the creation time
  in a separate property (rejected: it churns exactly as the sentence did, and the identity says which document it was);
  a new property for each field of the provenance (`sbommark:sourceSbomFormat`, and so on: rejected, parallel
  multi-valued properties cannot be matched per entry); a hash of every document as its identity (rejected as the
  default: a hash changes with the timestamp inside the document, which is the churn that this decision removes).
- **Consequences**: A package that consumes SbomMark-built libraries no longer reports `SBM7206` for them when they
  state their completeness (a library built with an older SbomMark that states it does too). The SBOM of a consumer
  changes with the upgrade: the supplier source of the merged components and the form of `sbommark:sourceSbom`; the
  bytes of a consumer differ from 0.1.0 and are reproducible again for a given set of dependencies. A dependency that
  carries no SBOM, or an SBOM that states nothing, is unchanged.

### D64. The dependency report has no Purl column by default

- **Status**: **Accepted (owner)**, 2026-12-15, for the 0.1.1 patch release. It changes the default of the table of
  decision D25.
- **Context**: The table of the dependency report had the columns Name, Version, License, Supplier and Purl. The
  report is included in build-notes PDFs, where the long purls make the table wide, and anyone who needs the purl of
  a component can read the SBOM, which always has it.
- **Decision**: The default table has the columns Name, Version, License and Supplier. The Purl column is added only
  when asked: `sbommark report --purl`, `sbommark generate --report-purl`, the MSBuild property `SbomMarkReportPurl`
  (default `false`, the task setting `ReportPurl`) and the report option `SbomReportOptions.IncludePurl` (default
  `false`). The option is independent of the other report options, applies to every table (also the grouped ones and
  the build-time section) and writes the purl as a code span, as before. The SBOM and the notices are not affected.
- **Alternatives considered**: dropping the column without an option (rejected: documents that list the purls, such
  as security reviews, lose it); an option that removes it (rejected: the short table is what most documents want, so
  it is the default).
- **Consequences**: `SbomReportOptions.IncludePurl` is added to `PublicAPI.Unshipped.txt` (an addition, no change of
  a shipped member). A document that includes the report with the old five columns changes when it is generated
  again; it passes `--purl` or sets `SbomMarkReportPurl` to keep them.

### D65. Decoration overrides can set the source repository and the description

- **Status**: **Accepted**, 2026-12-15, for the 0.1.2 patch release. It extends the override keys of D3 (additive; the
  schema stays `sbommark-decoration/1`).
- **Context**: A source-only package such as Polyfill has the nuspec author `Polyfill` and no repository metadata, so
  the BSI profile reports SBM7212. An adopter has to credit the real author and say how the package is used, but the
  override keys (match, supplier, manufacturer, license, concluded-license, dependencies-complete, linkage, scope and
  files) cannot set the source repository or the description, while the components of a decoration can.
- **Decision**: (1) An override `source` (an absolute http, https or git address; SBM4009 otherwise) sets the source
  repository of the component, and an override `description` (not empty after trimming; SBM4009 otherwise) sets its
  description. (2) The override replaces the detected value, as `supplier` does; an override without the key leaves the
  value, so that applying the decoration twice gives the same document. (3) The output does not change: CycloneDX
  writes the `vcs` and `source-distribution` references (D22) and the `description`; SPDX writes the package
  `description` and the comment line `sbommark:sourceRepository=` (SPDX 2.3 has no VCS reference type, and
  `downloadLocation` stays the distribution address). (4) There is no provenance property for `source` and
  `description`, because only the supplier (`sbommark:supplierSource`) and the concluded license have one, so none is
  added. (5) There is no new diagnostic:
  SBM4009 is the code of every invalid decoration value. (6) **Supplier provenance (a fix of a 0.1.1 gap).** The model
  already marked a supplier that a decoration sets (an override or a component) as `ValueSource.Decorated`, but the
  writers dropped it, because the vocabulary of `sbommark:supplierSource` knew only `inferred` (D11) and
  `embedded-sbom` (D63). It gains **`decoration`**, written and read in both formats like the two others (a CycloneDX
  property, a `sbommark:supplierSource=decoration` line of the SPDX package comment). It follows D63: a decorated
  supplier is never replaced by the supplier of an embedded SBOM (only an inferred one is), and a document that is
  loaded again keeps it. Only the supplier has the property; the manufacturer and the other values of an override have
  no source mark, and an older reader treats the unknown value as declared.
- **Alternatives considered**: a new SBM40xx code (rejected: SBM4009 covers invalid values, with file, line and
  column); writing the source to SPDX `downloadLocation` or `sourceInfo` (rejected: other meaning, and it would change
  D22); tightening the `source` of a decoration component to the same schemes (rejected here: it could reject files
  that load today; possible later); a provenance property (rejected: a new format contract without a consumer).
- **Consequences**: An adopter clears SBM7212 for a source-only package from the decoration file. A file that uses the
  keys on an override is rejected with SBM4003 by SbomMark 0.1.1 and older. A `git@host:path` address is not absolute
  and is rejected; the form `git://host/path` or the https address of the repository is used. No public API changes.

### D66. Comma-and-space author lists, and no grouped-by column in a grouped report

- **Status**: **Accepted (owner)**, 2026-12-16, for the 0.1.3 patch release. It amends D11 (the text of the inferred
  supplier and manufacturer) and D25 (the columns of a grouped table), and keeps the opt-in Purl column of D64. Both
  changes are small polish of the generated text that the owner approved together.
- **Context**: NuGet writes the `authors` of a nuspec as one comma-separated string, usually without a space after the
  comma (for example `Contoso,Alexander Rose,graphql-dotnet`). D11 used the string as the supplier and the manufacturer
  as written, so the supplier cell of the dependency report had no break opportunity after the comma and wrapped in the
  middle of a name in a narrow table. A grouped report (`--group license` or `--group supplier`) repeated the
  grouped-by value, which the group heading already shows, in a column of every row.
- **Decision**: (1) **Authors.** Where D11 infers the supplier and the manufacturer from the nuspec `authors` (a
  dependency and the subject), the text is split on commas, each name is trimmed, empty names are dropped, and the
  names are joined with a comma and one space (`Contoso, Alexander Rose, graphql-dotnet`). One internal helper,
  `NuspecInfo.NormalizeAuthors`, does it for both readers. A single author, with or without inner spaces, is unchanged;
  a text without a name (`,,`) gives no supplier, as a missing authors element does (the subject then warns SBM3006).
  The text is plain ASCII with an ordinary space: no zero-width, non-breaking or other invisible character is added.
  The inner white space of a name and semicolons are not touched. (2) **Not changed.** A supplier that a decoration, an
  embedded SBOM, an input SBOM, the MSBuild properties or `--supplier` gives is kept exactly as given; only the
  inference from the nuspec authors is normalized. (3) **Grouped report.** The tables of a grouped dependency report
  leave out the column of the grouped-by field: no License column when grouped by license, no Supplier column when
  grouped by supplier. The group heading shows the value. An ungrouped report keeps the columns Name, Version, License
  and Supplier. The opt-in Purl column (D64) stays the last column in both modes. The rule covers every grouping field
  (a test enumerates the grouping values, so a new field fails until its column is handled), the shipped and the
  build-time sections, and every path to the report (`report --group`, `generate --report-group`, the MSBuild
  property `SbomMarkReportGrouping` and the public `SbomReportOptions.GroupBy`).
- **Alternatives considered**: a zero-width space or a non-breaking character after the comma to allow a break
  (rejected: invisible characters break search, copying, spell-checking and text comparison, and the document would
  look the same as one without them); leaving the authors verbatim and fixing the wrap in the document tool (rejected:
  the SBOM text would stay hard to read, and every consumer would repeat the fix); normalizing every supplier, also
  the ones that a person gave (rejected: a given value is the owner's statement and stays as given); splitting on
  semicolons too (rejected: NuGet documents the comma; a semicolon can be part of a name); keeping the grouped-by
  column and adding an option to remove it (rejected: the repeated column helps nobody, and the short table is what
  documents want, as in D64).
- **Consequences**: The supplier and manufacturer text in the CycloneDX and SPDX files of a package whose authors have
  commas changes (with a space after each comma), and so do the supplier group headings of a report grouped by
  supplier; SBOMs that are committed or compared change when they are generated again (a decoration fixes a value
  that should stay as it was). A report grouped by license or supplier has one column less; a document that includes
  one changes when it is generated again. The ungrouped report, the notices and the SBOM structure are unchanged. No
  public API changes (`WriteTable` is private and the helper is internal).

### D67. Bundled project components state completeness and carry the hashes of their assembly

- **Status**: **Accepted (owner)**, 2026-12-16, for the 0.1.4 patch release. It refines D28 (the project components),
  D51 (the hash of a first-party assembly), D53 (the exemptions of a generated model) and D63 (the final-graph decision
  of a completeness statement). No public API changes: `Component`, `CarriedCompleteness`, `GenerationProperties` and
  the stage are internal, and D67 adds nothing to `PublicAPI.Unshipped.txt`.
- **Context**: The pilot of a tool that bundles a sibling library of the same build (`DemaConsulting.TextLint.Tool`
  bundles `DemaConsulting.TextLint` through a `ProjectReference` and lists it in `SbomMarkPublishedProjects`) showed two
  findings of the BSI profile that nobody could fix from the outside: `SBM7206` (the library does not state whether its
  contents are complete, because the package contents of a project component stayed `unknown`) and `SBM7208` (the
  library has no SHA-512 of its deployable form, because the hash convention of D51 was applied only to a bundled
  internal project, and a published project was described as its own, separately built `.nupkg`, which is not the
  bytes that this package ships). SbomMark's own packages have the same shape (the MSBuild extension bundles the tool
  and the core library; the tool package bundles the core library).
- **Decision**:
  1. **Scope.** A component that is a project of the same build (a restore graph node that is a project, or a project
     of the `*.deps.json` files of a folder or an installer), that **owns at least one file of the payload** (the role
     `BundledPublished` or `BundledInternal`; it ships), and that is `built-from-source` (D28). Not in scope, and
     unchanged: a third-party NuGet package, a packable sibling project (it is a NuGet dependency and does not ship in
     this package), a project that owns no payload file (a build-only reference: it is not a component), a component of
     a decoration or a plugin, and the carry-through of an embedded SBOM (D63).
  2. **Completeness, on the basis of the root.** The root of a package states its dependencies `complete` from the
     restore graph, and its contents `complete` because the produced package is the authority of the payload: every file
     has an owner and every binary that nobody owns is reported (SBM3016). A bundled project states the same on the
     same basis: its **dependencies** `complete` when the node's own dependency completeness is `complete` (the restore
     graph; the `packages.config` flow and any other unknown stays unknown), and its **contents** `complete`, because
     the files of the project are those that the build attributed to it by exact name (D51, D53, and, new here, its
     satellite assemblies: a `{name}.resources.dll` in a culture folder directly below the folder of its assembly). Only
     a file in a single folder named like a culture (for example `de` or `fr-CA`) whose parent folder holds the
     assembly of the project is a satellite; a file of that name anywhere else (at the root, beside the assembly, in
     an unrelated folder or deeper) is not the project's and stays with its other owner or the subject. The two
     statements are **recorded, not applied** when the component
     is created: the stage stores them on the component as a `CarriedCompleteness` (the record of D63, with the listed
     dependencies and the listed contents of that moment, and two flags: `CountsFiles` and `FromBuild`), and sets the
     component to `unknown`.
  3. **Decided on the final graph by the same function.** `SbomGenerator.Generate` decides every recorded statement
     once, after the detectors, the plugins (D31) and the decorations, by `EmbeddedSbomMerger.ApplyCarried`: there is
     no second decision function. The rules of D63 hold unchanged: a statement of the model, whatever it says, wins (a
     decoration that states `dependencies-complete`, true or false, is kept); a `complete` statement is applied only
     while the final graph adds nothing beyond the listed set (a decoration relationship, a plugin edge or a later
     detector that gives the project a dependency drops the dependency claim; a component that the final graph adds to
     its contents drops the contents claim). The one difference is the list of the contents: for a statement of the
     build (`CountsFiles`) the list includes **the files**, because the files that the build attributed to the project
     are exactly what it says the project consists of (a decoration `files` glob that moves a file into the project
     drops the contents claim; a file that moves out keeps it true, because nothing was added). The statement of an
     embedded SBOM keeps ignoring files, as D63 explains. A statement that was not applied (the decoration decided, the
     graph disagreed, or the node was unknown) leaves the component `unknown` and writes no provenance. SPDX has no
     contents equivalent of the CycloneDX `assemblies` composition; as in D63 the dependency statement is written as
     `DEPENDS_ON NONE` (a known-empty list) or as the relationships and nothing is written for the contents.
  4. **Hash convention (D51, extended).** The deployable form of a bundled project in a package is **the shipped
     assembly**: the one `.dll` whose exact file name is an assembly name of the project (the exact name, case
     insensitive; the satellite assemblies, the documentation, the symbols, the `*.deps.json` and runtime
     configuration files and the apphost `.exe` are not the deployable form and stay file entries with their own
     hashes). If the payload has one such `.dll`, or several byte-identical copies (a tool that rolls forward copies
     the one assembly into each target framework folder), the component carries **every hash of that payload entry**
     (SHA-1, SHA-256 and SHA-512, as the files do) in `Component.Hashes`: CycloneDX `hashes`, SPDX package
     `checksums`. When the copies differ (one build per target framework), the component carries no hash, as D51
     decided, and `SBM7208` stays for it, but `SBM7206` does not. The hash of the sibling `.nupkg` is **not** used (that
     package is built separately, may not exist yet, and would be the hash of other bytes). The convention applies to
     a bundled published project, which had no hash before, as it did to a bundled internal project, and to the
     deps-file projects of a folder or an installer.
  5. **File name and classification.** A component that carries the hash of its assembly also gets the file name of that
     assembly (`DemaConsulting.TextLint.dll`) and the classification of the payload entry (executable, not an archive,
     not structured), so that the file name and the hash that the BSI profile pairs (5.2.2) describe the same bytes. A
     published project without a hash keeps the name and classification of its `.nupkg`. The identity of the component
     (the purl) is unchanged. As a side effect `SBM7205` and `SBM7209` no longer report a bundled internal project,
     which had no file name before.
  6. **Provenance.** Two component properties record where the statements come from, `sbommark:completenessSource`
     and `sbommark:hashSource`; they are written and read generically in both formats (a
     CycloneDX property, a `name=value` line of the SPDX package comment), so no writer or reader changes:

     - `sbommark:completenessSource` with the value `build`: written when the final-graph decision applied at least
       one statement of the build (dependencies or contents) to the component; never when a decoration decided, when the
       graph disagreed, or for a component outside the scope.
     - `sbommark:hashSource` with the value `payload`: written when the hashes were copied from the payload entry of
       the shipped assembly.
     `sbommark:provenance=built-from-source` stays the identity of the first-party component. A property of a loaded
     document is text and is not trusted for any rule (D51, D53).
  7. **Conformance.** The generated model of a bundled project is no finding of `SBM7206` and `SBM7208` (when it has a
     hash) at generation. `SBM7213` (a deployable form without a distribution URI) stays exempt for a generated model
     by the provenance (D51, D53); a loaded document is not trusted for a property, so `sbommark check` of the written
     package counts a bundled project that now has a SHA-512 for `SBM7213`, exactly as it always counted a bundled
     internal project. The pack gate (a warning, not an error) stays clean.
- **Alternatives considered**: using the hash of the sibling `.nupkg` for a published project (rejected: other bytes
  than this package ships, may not exist at pack time, and would be paired with the assembly's file name or with a
  name that is not in the payload); hashing every file of the project, or one hash per target framework copy
  (rejected: a component has one deployable form, and D51 already decided that different copies have none); deciding
  the statements when the component is created (rejected: it would keep a `complete` that a plugin, a later detector
  or a decoration then falsifies, the weakness that D63 found); a second decision function for the build (rejected:
  one function, two flags); stating the contents `complete` for every project, also a build-only reference (rejected:
  a project that ships nothing is not a component); widening the `SBM7213` exemption to trust the provenance of a
  loaded document (rejected, as D51 rejected it: a loaded document can carry any property); a new software item (not
  needed: the logic sits in the dependency graph stage, the folder engine, the classifier and the embedded SBOM merger).
- **Consequences**: A package that bundles a sibling project no longer reports `SBM7206` or `SBM7208` for it, so the
  `SbomMarkPublishedProjects` setting no longer costs a finding. The SBOM of every bundling package changes
  (properties, a `complete` assemblies composition for the project, the hashes, the file name and classification of
  the bundled project, and the satellite assemblies of a project move from the subject to the project); a committed or
  compared SBOM differs when it is generated again. The third-party packages that a package ships (for example
  YamlDotNet) are still `SBM7206` findings: their contents are not the build's to state, and the decoration of the
  adopter (`dependencies-complete`) or an embedded SBOM of the package (D63) does. SbomMark's own packages benefit:
  the MSBuild extension no longer reports its tool and its core library for `SBM7206` and `SBM7208`; the tool package
  no longer reports its core library for `SBM7206`, but `SBM7208` stays for it because the core library is built
  once per target framework (`net10.0` and `net11.0`), the different copies that D51 leaves without a hash. `check`
  of such a package lists the bundled projects under `SBM7213`, the documented difference between generation and
  `check`.
- **Fixed in 0.1.5 (D68)**: the component of a bundled published project no longer takes the license of the package; D67
  is not the cause of that defect (it copies no license), and its statements about completeness and hashes are
  unchanged.

### D68. A published project of the same build carries the license of its own project, never the license of the package

- **Status**: **Accepted for 0.1.5**, 2026-12-17. The owner decided that this is a bug fix and ships as the 0.1.5
  patch release, the additive public API included (no minor release). It fixes a defect of
  D28 (the license of the project components; present since the first generation, so in every release from
  `0.1.0-beta.*` to `0.1.4`) and refines D5, D23, D28, D50, D51 and D54. It adds one public type (`SbomProjectLicense`)
  and one options property (`SbomGenerationOptions.ProjectLicenses`), both additive and listed in
  `PublicAPI.Unshipped.txt`, one tool option (`--project-license`) and one MSBuild task parameter; no existing behavior
  of the API, the tool options or the properties of a project changes except the license of a published sibling project.
- **Context**: A repository whose projects have different licenses (a code library under MIT next to libraries that ship
  data under a license file of several licenses) showed that the SBOM of a tool or of a library gave every sibling
  project of the same build the license of the package that is built. `DependencyGraphStage.CreateProjectComponent`
  copied the declared license, the concluded license and its provenance from the subject to the component of **every**
  project node of the restore graph, whatever its role (`Packable`, `BundledPublished` and `BundledInternal`). That is
  right for a `BundledInternal` project (D28: an internal project that is never published is part of this package, so it
  is licensed with it), and wrong for the two roles that are packages of their own (D28: they use their real identity so
  that they match the SBOM of that package, which states the real license). The engine had no source for the license of
  a sibling at all: it reads the nuspec of the package that is built, the assets file records only the name, the version
  and the relative path of a project, and the assets file is untrusted input (SbomMark does not follow a recorded
  project path). D67 is not the cause: it adds completeness and hashes to these components and copies nothing about
  licenses. A sibling that the package consumes as a **restored package** (a feed that the same run built) was never
  affected: its license is read from the nuspec of the restored package.
- **Decision**:
  1. **Which license a project component has.** A `BundledInternal` project keeps the supplier, the repository and the
     license of the package that contains it (D28 unchanged), unless the caller states a license for it (below). A
     `Packable` project (a package dependency) and a `BundledPublished` project (listed in `SbomMarkPublishedProjects`)
     have the license of **their own project**: a license expression is declared and, as for the subject (D23),
     concluded as first-party; a license file becomes a `LicenseRef-sbommark-{name}-{hash}` with its text as the
     declared license and is concluded only by a reviewed conclusion (D54) or a decoration, as for a package with a
     license file; a project with no stated license, an invalid expression (SBM1104) or a license file that cannot be
     read (SBM3015) has `NOASSERTION`, which is reported as SBM3004 (SBM3045 when it does not ship) after the decoration
     (D50), never the license of the package. A missing license is better than a wrong one.
  2. **Where the license comes from.** A new additive input, `SbomGenerationOptions.ProjectLicenses` (a snapshot list of
     `SbomProjectLicense`: `Name`, optional `Alias`, and exactly one of `License` and `LicenseFile`), the tool option
     `--project-license "name=<id>[&alias=<name>]&license=<spdx>"` (or `&file=<path>`; percent-encoded values,
     repeatable, parsed as strictly as `--conclude-license`) and the MSBuild task parameter `ProjectLicenses` of
     `SbomMarkWriteSettings` (one `--project-license` argument per item that states a license or a license file). An
     entry is matched to a graph node by its package id or one of its other names (the project file name and the
     assembly name of a bundled project), ignoring letter case. A null entry, an entry without a name and an entry that
     has neither or both of a license and a license file are an `ArgumentException` before anything is generated; the
     diagnostic catalog is unchanged.
  3. **The MSBuild extension supplies the licenses.** The license of a project is a property of its project file, which
     only MSBuild can evaluate (`Directory.Build.props`, conditions, computed properties), so the pack hook probes the
     projects of the restore graph. `_SbomMarkPrepare` collects the projects that the assets files list (the
     `project.assets.json` of the packaged project and every `SbomMarkAssetsFile`, read with the NuGet task that NuGet
     itself uses for the versions of the project references of a package), the project that owns each bound assets file
     (the restore graph does not list the project that it belongs to, so a tool that the package bundles without its
     output is found through the project path that the restore recorded in its assets file) and the project references
     of the packaged project, and evaluates each, without restoring or building it, with the target
     `_SbomMarkProbeProject` of `buildCommon/DemaConsulting.SbomMark.MSBuild.ProjectProbe.targets`, which the MSBuild
     task call injects through `CustomAfterMicrosoftCommonTargets` (and
     `CustomAfterMicrosoftCommonCrossTargetingTargets` for the outer build of a multi-targeting project; a file that the
     project sets itself is imported from the probe file). The target returns the package id (else the project name),
     the project name as alias, the `PackageLicenseExpression`, and the full path of the `PackageLicenseFile` (the item
     that packs it, preferably at the package root, else a file of that name in the project folder). A project that is
     not an SDK-style project, or that declares no license, gives no item. The license files are inputs of the
     incremental build, so a changed license file regenerates the SBOMs, and a changed expression changes the settings
     file. The sibling need not use SbomMark.
  4. **Not changed**: the supplier, the manufacturer, the homepage and the source repository of a project component
     still come from the package that is built (the same class of defect, in a case that is rarer: siblings of one
     organization usually agree); the probe can carry `Authors`, `PackageProjectUrl` and `RepositoryUrl` in a later
     change. A package that consumes a sibling as a restored package is unchanged. The folder engine needs no change:
     its subject has no license, and its project components get the same behavior from the shared stage.
- **Alternatives considered**: reading the sibling `.csproj` in the engine (rejected: the path comes from an untrusted
  assets file, and a project file cannot be evaluated without MSBuild); stating the license of a sibling only with
  `SbomMarkConclude` items (rejected: it sets the concluded license but leaves the wrong declared license, and warns
  SBM3047 for a package that the graph does not hold as a package); relying on the SBOM or the `.nupkg` of a sibling
  (rejected in D28 and D67: a build-order dependency and other bytes); adding a new diagnostic for an invalid entry
  (rejected: each case has a code or is an argument error); reading the nuspec of the sibling package for a license
  (rejected: the package may not exist when this one is packed).
- **Consequences**: The SBOM of a tool or a library whose published siblings have a license of their own now states it.
  A package whose sibling projects all declare one license (the common case, including SbomMark's own three packages) is
  unchanged except that the license of a sibling now comes from its project; a sibling that declares none (or an invalid
  one, or a standalone `sbommark generate` call that passes no `--project-license`) now has `NOASSERTION` and the
  warning SBM3004 where it used to inherit a license, so a build with warnings as errors states the license of the
  project, or concludes it with `SbomMarkConclude` or a decoration. No released package is known to carry a wrong
  sibling license: a scan of the repositories that were available found sibling projects with different licenses only in
  one tool repository whose SbomMark migration had not been released; a published package of a repository that was not
  scanned cannot be excluded, so the statement is that a repository whose sibling projects have different licenses was
  affected in every release up to 0.1.4.
- **Not changed (a second finding of the same pilot)**: the SBOM of that tool also showed one package, a runtime
  dependency, as `scope: excluded` with SBM3016. It is **not a defect of SbomMark** and nothing is changed for it. The
  embedded SBOM of that package (a legacy SPDX 2.2 manifest) was never read for it: the detectors skip a package whose
  scope is not runtime, and the scope was decided before, by D6 and D48: the package was not declared, owned no payload
  file and was not embedded, so it classified as a development dependency. It owned no payload file because the DLL that
  shipped was not byte-identical to any file of the restored package (D48 matches by SHA-256): the publish folder was
  stale, because the copy of the publish step keeps a file of the same size with an older time stamp, so a publish
  folder left from a build that had restored another version of the package kept the other version's DLL after the
  version was moved back. A pack with a fresh publish folder is clean, with the package as `required` and the legacy
  manifest read. SBM3016 correctly reported a real discrepancy (the package contained a DLL that the build had not
  restored), and the decoration that masked it in that repository can be removed. Idea for a later diagnostic
  enhancement (a candidate for 0.2.0, not part of this fix): when a payload binary has the same file name as a file of a
  restored package but another hash, report it as "same name as a file of package X, different content: stale or
  modified build output" instead of the generic SBM3016. The hash-identity rule of D48 does not change: it keeps a
  modified or merged binary from being credited to a package.
- **Fixed in 0.1.6 (D68)**: a published sibling carries its own **concluded** license, not only its declared one.
  Status: **Accepted for 0.1.6** (the same-run package rule below, which widens D23 for listed ids, was accepted by
  the owner's delegate on 2026-12-17, consistent with D32: the producer's own statement); the public API stays additive
  (`SbomProjectLicense.Decorations`, listed in `PublicAPI.Unshipped.txt`).
  - **Symptom**: D68 gave each same-build sibling its own declared license and dropped its concluded one (an expression
    was concluded as first-party, a license file was never concluded), so the SBOM of a bundling or dependent package
    showed the sibling with no conclusion and the BSI profile reported `SBM7207`. A consumer worked around it with one
    fragile decoration override per sibling, keyed on the `LicenseRef-sbommark-{name}-{hash}` that the build made from
    the license file (a hash that changes with every edit of the file).
  - **Where a conclusion comes from** (what concludes a subject in SbomMark): a license **expression** is concluded
    automatically as first-party; a **license file** root only through a decoration override on the root
    (`overrides: - match: { name | purl } concluded-license: ...`, provenance `decoration`); `SbomMarkConclude` items
    conclude the dependencies of a project and never its own root (naming the root is SBM3047). So the conclusion of a
    sibling is read from **its own decoration**, nowhere else. The sibling needs no new property and no second source of
    truth: the decoration that it already uses for its own pack is the statement.
  - **Mechanism** (the D68 probe is reused): the probe also returns the sibling's `SbomMarkDecorationFile` and
    `SbomMarkVariableFile` (the existing files, full paths) and its variables (`SbomMarkDecorationVariables` and the
    `SbomMarkDecorationVariable` items), each value percent-encoded; they become the parts `decoration=`,
    `variable-file=` and `variable=` of `--project-license` and are inputs of the incremental build. The tool loads
    each decoration with the variables of the sibling (the rules of the run's own variables) and gives it to the
    additive property `SbomProjectLicense.Decorations`; a decoration that cannot be loaded is an error that names the
    file (the sibling's own pack would fail on it too). The core reads **only** the overrides that name the sibling and
    set `concluded-license`, exactly as the SBOM of the sibling would: the decorations in order, the overrides in order,
    the last match wins (a purl match or a name pattern with an optional exact version; `NOASSERTION` clears). The
    result is carried over the D68 result with the provenance `decoration` and the component property
    `sbommark:concludedSource=sibling-decoration`. An AND (or any) expression is carried as it is. A sibling with no
    declared license (no entry, an invalid expression, an unreadable file) carries no conclusion.
  - **`LicenseRef-` rule**: a reference in the conclusion is carried only when its text is known: the text of the
    sibling's own license file is in the model already (the id is the hash of the text), and a component of the same
    decoration can supply the text of another reference (the decoration rule). A reference without a text, or with a
    text that differs from the one the model holds under the same id, means that the conclusion is **not carried**,
    silently: the component keeps what its declared license gave, and `SBM7207` still shows it. No diagnostic is added
    (the catalog and its documents do not change).
  - **Precedence**: carried conclusion < the consumer's `SbomMarkConclude` (`ApplyConclusions`) < the consumer's
    decoration (`SetConcluded`). Both of the later steps remove the marker, so a consumer's own conclusion never leaves
    a stale `sbommark:concludedSource`. An existing per-sibling override of a consumer therefore still wins and keeps
    working; it only becomes unnecessary.
  - **A package of the same release restored from a feed** (the `EmbeddedMerge` shape: libraries packed into a local
    feed in the same run, the consumer restores them as packages): such a package is an ordinary package node, so no
    probe item exists for it, and the embedded SBOM that it carries is merged beneath it by D32, which by D23 never
    copies a concluded license. The only declared input for "published in the same release" is
    `SbomMarkPublishedProjects` (`SbomGenerationOptions.PublishedProjects`), so a package whose id is listed there takes
    the **concluded license and the provenance of the root of its own embedded SBOM** when the component has no
    concluded expression yet (`MergeSettings.CarryRootConclusion`, set only by the `embedded-sbom` detector for such
    packages; an input SBOM and every package that is not listed keep D23 unchanged), with
    `sbommark:concludedSource=embedded-sbom`. The trust is that the SBOM was written by the party that builds the
    subject, which is what D23 protects against for other parties. The same `LicenseRef-` rule applies (text in the
    SBOM, or not carried, silently). The owner accepted this widening of D23 for the listed ids.
  - **Alternatives rejected**: a new MSBuild property for the concluded license of a sibling (a second source of truth
    next to the decoration that the sibling already uses); reading the SBOM or the `.nupkg` of a sibling for the
    ProjectReference path (a build-order dependency, rejected in D28, D67 and D68); treating any package of a local feed
    as one of the same run (a third-party package from a corporate feed would be trusted); a new diagnostic for a
    conclusion that cannot be carried (a catalog and documentation ripple; `SBM7207` already shows it); applying the
    whole decoration of a sibling to the consumer (it would add the data components of the sibling to the consumer's
    SBOM).
  - **Not changed**: the supplier, the manufacturer, the homepage and the source repository of a project component
    (point 4 of D68), the identity of the components, and a sibling that states no conclusion (its expression stays
    concluded as first-party, its license file stays not concluded).

### D69. The components that an embedded SBOM brings are classified by delivery evidence, and the gaps that only upstream data causes are their own class

- **Status**: **Accepted for 0.1.6**, 2026-12-17 (owner-approved). It refines D6 (what is build-only), D11 (the supplier
  inferred from authors), D32 (the merge of an embedded SBOM), D54 (the scope of delivery of the conformance rules) and
  D63 (supplier of an embedded SBOM); it leaves D63's completeness, D67 and D68 alone. It adds one public enum
  (`SbomUpstreamConformance`) and one property on each of `SbomGenerationOptions` and `SbomCheckOptions`
  (`UpstreamConformance`), one tool option (`--upstream-conformance`) on `generate` and `check`, one MSBuild property
  (`SbomMarkUpstreamConformance`), one component property (`sbommark:delivery`) and the codes SBM3050, SBM7308, SBM7309
  and SBM7310; the catalog title of SBM3031 changes.
- **Context**: A study of the SBOM that a large UI toolkit package embeds (a flat CycloneDX 1.7 document: the root's
  `dependsOn` lists every component, nothing is marked `excluded`) showed that SbomMark trusted such a document too much
  and described it too little. The 47 components of that SBOM were all merged as runtime components. The 38 NuGet
  components have authors but no supplier, and the 9 npm components have neither, so a consumer's NTIA check failed on
  SBM7001 and SBM7008 for components that the consumer cannot change, and a consumer's only way out was to discard the
  embedded SBOM (`SbomMarkDetectors=project-assets`), which also discards what the SBOM states correctly. Reading the
  package showed that some of the listed components are not delivered (legacy packages with no file in the package,
  build and design-time tools), and that the SBOM cannot say which: no scope, no property, no composition marks them.
  SbomMark cannot prove from the payload that a component is absent (a bundled JavaScript resource lists its packages
  only in a source map), so dropping on a guess would drop what ships. The SBM3031 count also mixed two different
  things: components that an edge of the SBOM marks build-only, and components that no edge reaches at all (the shipped
  `binary:` entries of a flat document).
- **Decision**:
  1. **Classify what an embedded SBOM brings by delivery evidence.** *Declared*: the nuspec of the dependency lists the
     package, or the model already has the component (the restore graph, another detector): no label, as before.
     *Build-only*: there is positive evidence that it does not flow to a consumer as a run-time component: an upstream
     scope that is not runtime (CycloneDX `excluded`, SPDX build and development relationships, D58), or a package that
     the root depends on directly and whose nuspec dependency leaves no compile, runtime or native asset (its `include`
     and `exclude`); everything that only a build-only component reaches is build-only too. Such components are left
     out, as before, and are skipped by the conformance rules by D54 when they are kept. *Upstream-only*: neither. The
     component is **kept**, because nothing proves that it is not delivered, and is labeled
     `sbommark:delivery=upstream-asserted` ("the upstream SBOM asserts it; no nuspec and no restore graph confirms
     it"). `declared` is the default and is not written, like the other label properties. The label is for an embedded
     SBOM only; an input SBOM that the caller names (D38) is not classified. On the final graph the label is removed
     from a component that another detector also produced (the detector order does not matter).
  2. **Nuspec evidence is generic, and `exclude="Build,Analyzers"` is not evidence.** NuGet writes
     `exclude="Build,Analyzers"` on every ordinary dependency, so that attribute alone says nothing. A nuspec dependency
     is build-only only when its `include` and `exclude` leave none of the asset types `Compile`, `Runtime` and `Native`
     (`exclude="All"`, or the three excluded, or an `include` without them); a package that two dependency groups list
     flows when any group says so. The inference of D6 that a NuGet package that the root depends on directly and that
     the nuspec does not list is build-only stays **specific to the SPDX 2.2 document of Microsoft.Sbom.Targets**: for
     every other kind of SBOM the closure legitimately holds transitive packages that a nuspec never lists, so "not
     declared" is exactly the upstream-only state, kept and labeled.
  3. **A supplier from the authors.** A component of an embedded SBOM that states no supplier gets one from its authors
     (the CycloneDX 1.6 and 1.7 author objects, or the deprecated `author` text; the reader already maps both to the
     originators), normalized as a comma-and-space list exactly like the authors of a nuspec (D66), marked
     `ValueSource.Inferred` and written as `sbommark:supplierSource=inferred` (D11, D63). An author that is only an
     email address names nobody. No supplier is ever invented: a component without authors keeps none. A supplier that
     the SBOM states wins over the authors, a supplier of the model is kept (only a gap is filled), and a later SBOM
     that states the supplier replaces one that was inferred (D63). An input SBOM infers nothing.
  4. **Upstream findings are a class of their own.** A component rule that fails for the components that **only** an
     embedded SBOM describes (the detector `embedded-sbom` is the only detector that produced them, and they name their
     source SBOM) is evaluated apart and reported as one finding for each failed rule under a code of the 73xx range:
     SBM7308 (warning, the default), SBM7309 (error) or SBM7310 (one information, the findings are not reported). The
     message names the rule and its title, the number and the names of the components, and the source as
     `upstream: <package URL> <path>` (three sources at most, the rest counted); the clause of the rule stays the clause
     of the diagnostic. Everything else keeps its rule code, so the first-party gate stays strict. The classification
     uses only properties of the model, so `check` classifies a loaded document or a package the same way as generation
     does. The findings are evaluated on the final, decorated model, so a decoration (or another detector) that fills
     the gap resolves the finding in every mode, and the scope of delivery (D54) applies first. The document-level rules
     and the license policy are not affected.
  5. **The gate.** `SbomMarkUpstreamConformance` (MSBuild, default `warn`), `--upstream-conformance <warn|error|ignore>`
     on `generate` and `check`, and `SbomGenerationOptions.UpstreamConformance` and
     `SbomCheckOptions.UpstreamConformance` (`SbomUpstreamConformance`, default `Warn`). `warn` reports SBM7308 warnings
     that **do not fail** the check: the tool's `check` leaves SBM7308 out of the findings that reach `--fail-on` and
     names them apart in its summary, so an NTIA check of a consumer passes with `--fail-on warning` and prints the gaps
     as warnings. `error` reports SBM7309 errors, which fail `check`, `generate` (an error diagnostic exits 1) and the
     pack. `ignore` reports one SBM7310 information with the number of findings and the rules, so nothing is dropped
     without a trace. `TreatWarningsAsErrors` still does not promote SBM7xxx (only `WarningsAsErrors=SBM7308` does).
  6. **SBM3031 and SBM3050.** The merge returns the numbers apart: SBM3031 is raised twice per package, for the
     build-only components and for the components that no edge of the SBOM reaches from its root (never merged, as
     before), and its catalog title says so; SBM3050 (information) counts the components that were kept and labeled. The
     message of SBM3042 for an input SBOM gives both counts.
- **Rule**: nothing in the code, the tests or the documents is specific to an upstream. The fixture of the tests is a
  flat CycloneDX document with neutral names, and the classification, the supplier inference and the findings follow
  from evidence, not from a package name.
- **Alternatives considered**: reconciling the SBOM with the payload (rejected: absence cannot be proved, a bundled
  JavaScript resource lists its packages only in a source map, and it would drop shipped components); treating
  `exclude="Build,Analyzers"` as build-only evidence (rejected: it is NuGet's default on runtime dependencies); judging
  every SBOM by what the nuspec does not list (rejected: wrong for a closure; kept Microsoft-only); a flag on
  `SbomDiagnostic` for the class (rejected: it adds a public member, and the MSBuild task sees only the text line and
  `WarningsAsErrors=SBM7001` would promote both classes); a parallel range of codes for every rule (rejected: dozens of
  catalog entries, each with a warning and an error variant); a decoration keyed by `sourceSbom` (rejected: it
  asks the consumer to repeat the data that the upstream lacks); dropping `upstream-asserted` components (rejected:
  nothing proves them absent).
- **Consequences**: The output of 0.1.6 changes for every consumer of an embedded SBOM: components that only the SBOM
  lists carry the property `sbommark:delivery`, components with authors get an inferred supplier, SBM3031 is worded and
  counted differently, and a gap that only upstream data causes is SBM7308 instead of SBM7001 and the like (a `NoWarn`
  or `WarningsAsErrors` for one rule code no longer reaches it: the three-way setting is the control, and the message
  names the rule). A consumer that set `SbomMarkDetectors=project-assets` only to avoid these findings can remove it.
- **Not changed**: the completeness that an embedded SBOM states about its package (D63), the completeness and hashes of
  bundled projects (D67), and the licenses of published projects (D68).

### D70. SPDX relationships of what does not ship: a tool's own dependencies are `DEPENDS_ON`, and tools do not hide `DEPENDS_ON NONE`

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-19. Bug fixes of GitHub issues #64 and #63, found in
  the SBOMs that SbomMark.MSBuild 0.1.3 wrote for a library with `SbomMarkConformance=ntia-2021`. It refines the SPDX
  mapping of D6 and D20; the model, CycloneDX and the conformance rules are unchanged.
- **Context**: The model keeps the scope on the depends-on relationship, and the restore graph gives every edge the
  scope of its target: a library that only a build tool needs (`System.IO.Hashing` under `Microsoft.Build.Tasks.Git`)
  is itself build-only, so the edge from the tool to it has the scope `Build`. The SPDX writer derived the type from
  that scope alone and wrote `System.IO.Hashing BUILD_TOOL_OF Microsoft.Build.Tasks.Git`, which says that the library
  is used to build the tool. CycloneDX, which has the scope on the component (`scope: excluded`) and a plain
  `dependsOn` for the edge, was right. The same library had no runtime dependency, and CycloneDX stated its
  dependencies `complete`, but the SPDX root had no `DEPENDS_ON NONE`: the writer omitted the statement for every
  component with any depends-on, including the build tools that are written as `BUILD_TOOL_OF` toward it, so an SPDX
  consumer could not tell "no dependencies" from "not known", and the formats disagreed.
- **Decision**:
  1. **The tool types need a dependent that ships.** SPDX 2.3 11.1 defines `BUILD_TOOL_OF` as "used when SPDXRef-A is
     used to build SPDXRef-B" and `DEV_DEPENDENCY_OF` as a development dependency of B; both describe the component
     that is built and delivered: the subject, a contained project, a published sibling. A build or development
     depends-on whose dependent does not ship (some relationship reaches it and every relationship that reaches it is
     a build or development depends-on, the rule by which CycloneDX writes `scope: excluded`) is what that tool needs
     to run and is written as `A DEPENDS_ON B`. A component that no relationship reaches ships, so the tools of the
     subject stay `BUILD_TOOL_OF`.
  2. **The scope stays in the document.** SPDX has no scope on a package, and a `DEPENDS_ON` reads as runtime, so a
     library that only tools reach would read back as shipped (the CycloneDX conversion would write it `required`, and
     the dependency report would list it as shipped). When the target of such a relationship does not ship either, its
     package comment gets the line `sbommark:dependencyScope=build` (or `development` when no such edge is a build edge,
     the precedence of the CycloneDX writer), the property that CycloneDX writes on the excluded component. The SPDX
     reader gives that scope to every plain `DEPENDS_ON` (no link type, no other source type) that reaches the component
     and does not keep the line as a property, so a generated model reads back with the same scopes. A target that
     ships gets no line, because the reader applies it to every `DEPENDS_ON` that reaches the target.
  3. **A loaded type is still kept** while it describes the edge (D21) and, for a tool type, while its dependent ships:
     rule 1 comes first, so a foreign `DEV_TOOL_OF`, `TEST_DEPENDENCY_OF` or `TEST_TOOL_OF` toward a component that
     does not ship is written as `DEPENDS_ON` from that component too. A document from another tool without the line
     reads as before.
  4. **Known-empty is about what the component depends on.** A component with complete dependencies gets
     `DEPENDS_ON NONE` unless a written relationship states a dependency of it (`DEPENDS_ON`, a link type, or a kept
     runtime type such as `DEPENDENCY_OF`). `BUILD_TOOL_OF` and `DEV_DEPENDENCY_OF` toward it are not its dependencies,
     so they no longer hide the statement. This applies to every complete component, not only to the subject, because
     the CycloneDX writer lists every complete component in its `complete` composition and the SPDX statement is the
     same fact (D20). The reader already reads `DEPENDS_ON NONE` as complete and keeps the tool relationships as build
     and development depends-on, so the model round-trips.
- **Alternatives considered**: giving the edges of the restore graph the runtime scope (rejected: the scope of the edge
  is the scope of the target in the model, so CycloneDX would write the library `required`); inferring the scope in
  the reader from reachability alone (rejected: it cannot tell build from development, and a component that ships but
  that only a tool depends on would read as build-only); writing the scope in the relationship comment (rejected: the
  comment is model data, D59).
- **Consequences**: The SPDX output of a package whose build tools or development dependencies have dependencies
  changes: those edges are `DEPENDS_ON` from the tool, and the libraries that only tools need have the line
  `sbommark:dependencyScope`. A complete component without runtime dependencies, such as a library whose only
  dependencies are its build tools, now has `DEPENDS_ON NONE`. Reading an older SbomMark SPDX file gives the same model
  as before, and saving it writes the corrected relationships.

### D71. YAML parsing with SharpYaml, within fixed bounds

- **Status**: **Accepted (owner)**, 2026-12-19. It amends D3 (the parser of the decoration file and its bounds) and
  changes the third-party notices of D25 (SharpYaml replaces YamlDotNet). It adds no diagnostic code and changes no
  public API.
- **Context**: Decoration files and license policy files may come from authors that the caller does not control (a
  shared toolchain repository, a pull request). YamlDotNet, the parser until now, has crash classes found by fuzzing
  (YamlDotNet issues 1180, a stack overflow, and 541). With it, a decoration nested 100,000 levels deep and a license
  policy nested a few thousand levels deep ended the process with a stack overflow, which cannot be caught. SharpYaml
  is the YAML library that the organization chose; it takes a nesting limit in its event parser and in its
  deserializer, and an alias expansion limit in its deserializer.
- **Decision**:
  1. **One library, one unit.** SharpYaml replaces YamlDotNet as a package reference of the core library (an exact
     pin when this decision was accepted; amended 2026-12-30 by the owner's plain-versions decision: a plain, minimum
     version like the other packages, with the behavior proved by the OTS tests, not by a version check). Only the
     `YamlLoader` unit of the Decoration subsystem references it (an architecture test checks the compiled
     library); no SharpYaml type leaves the unit, and the license policy of the Conformance subsystem reads its file
     through it.
  2. **Fixed limits, stated in the code.** The nesting limit is 64 levels of mappings and sequences, on the event
     parser and on the deserializer; the alias expansion limit of the deserializer is 100,000 nodes; the schema is the
     YAML 1.2 Core schema. The limits are constants, never the defaults of the library.
  3. **Two read paths.** A decoration is read from the parsing events under the strict profile of D3: every anchor,
     alias, tag, merge key, complex key, repeated key and later document is reported with its position, and an alias is
     replaced by an empty placeholder and **never expanded**. A license policy, which may reuse values through anchors
     and aliases, is read in two passes: an events pass over the whole text (syntax, limits and characters in every
     document, an alias that names no earlier anchor of its document, the number of documents), then the bounded
     `YamlSerializer.Deserialize<YamlElement>` of the first document. The model loader of SharpYaml (`YamlStream.Load`),
     which has no expansion limit, is never used.
  4. **Why the decoration does not use the deserializer.** The rule that untrusted YAML is loaded only through the
     bounded deserializer exists to cap alias expansion. The strict decoration read rejects every alias at the event
     level and expands none, which is stronger than a cap of 100,000 nodes; an expanded alias is a copy that carries the
     position of its anchor, so the positions of aliases and anchors can only be reported from the events (the policy
     path makes an events pass for the same reason). The event parser enforces the same nesting limit of 64 as the
     deserializer, so both paths have the same bound.
  5. **Text, positions and keys.** The text is parsed from a string, never from a stream (the stream overloads decode
     strictly; SbomMark's file reads replace a byte that is not UTF-8 with U+FFFD). SharpYaml's zero-based marks become
     the 1-based positions of SbomMark's messages in one place. SharpYaml loads a mapping with a repeated key and then
     throws on every keyed lookup, so the loader detects a repeated key itself and mappings are read by enumeration. A
     text that cannot be read is returned as data (the reason and the position), so callers never handle a SharpYaml
     exception.
  6. **Diagnostics.** No new code: a failure of a decoration is SBM4001 with its position and the reason of the parser,
     a construct outside the profile is SBM4003 as before, and a failure of a policy is SBM7305 whose message ends with
     `(line L, column C)`. In a policy, a repeated key, a key that is not a scalar and a tag outside the Core schema are
     failures. The existing messages and positions are unchanged.
- **Alternatives considered**: keeping YamlDotNet with a depth check of SbomMark's own (rejected: the crashes are inside
  the library, and the organization chose SharpYaml); reading decorations with the bounded deserializer (rejected: it
  hides aliases and anchors and their positions, and a bounded expansion is weaker than none); an internal exception
  type for the failures (rejected: the static analysis requires exceptions to be public, and a public type would change
  the public API); a version range instead of an exact pin (rejected when accepted: the bounds and the lenient places
  that SbomMark guards are pinned by tests, and a new version must be reviewed on purpose; since the amendment of
  2026-12-30 the reference is a plain version, and a new release that changes one of them fails those tests).
- **Consequences**: A decoration or policy file nested deeper than 64 levels is now SBM4001 or SBM7305 with its
  position (before, it was accepted, and a file nested a few thousand levels deep ended the process). A control
  character outside the YAML 1.2 character set, quoted or not, is now SBM4001 or SBM7305 (a NUL was already rejected).
  In a policy, a tag outside the Core schema and aliases that expand beyond 100,000 nodes are now SBM7305. The reason
  text of a YAML syntax error comes from SharpYaml and can differ from before, and SBM7305 messages for YAML errors
  name the line and column. A decoration text given to `SbomDecoration.Parse` that starts with a byte order mark is
  now read (before, the mark became part of the first key). The reference (an exact pin until the amendment of
  2026-12-30, a plain version since) is a package dependency of
  `DemaConsulting.SbomMark`. The YAML 1.1 typing changes of YAML 1.2 (`yes`, `no`, `on`, `off`, octal `010`) do not
  apply: SbomMark reads every value as text.
- **Not changed**: the strict profile of D3, the JSON Schema of decoration files, the diagnostic codes, and the public
  API.

### D72. An extracted SPDX document keeps the namespace base of the embedded document, and extract can set the base

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-20. Bug fix of GitHub issue #65, and the option
  that the issue asks for. It refines D19 and D21; D8 is unchanged. The options type of item 4 is an owner decision of
  2026-12-20.
- **Context**: The embedded SPDX namespace uses the namespace base of the build (`SbomMarkNamespaceBaseUri`,
  `generate --namespace-base`, D8). `sbommark extract` loads the embedded document and adds the SHA-512 of the package,
  which makes a revision (D21) whose namespace is `{base}/{name}-{version}-{uuid}`. The base of a loaded model was never
  known, because the base is a generation option and is not stored in the document, so the default
  `https://spdx.org/spdxdocs` applied. The sidecar was unique, but it left the publisher's address space and no longer
  matched the embedded document.
- **Decision**:
  1. **The sidecar keeps a new namespace.** SPDX 2.3 clause 6.5 requires a new URI for an updated document, and the
     sidecar differs from the embedded document (it adds the subject SHA-512). The UUID rule of D21 is unchanged:
     `UUIDv5(ns, "sbommark-revision/1\n" + embeddedNamespace + "\n" + revisionDigest)`.
  2. **The base comes from the embedded document.** The base is the embedded `documentNamespace` without its last path
     segment, after surrounding white space and trailing slashes are removed. SbomMark writes
     `{base}/{uriEscape(name)}-{uriEscape(version)}-{uuid}`, and the escaped name and version hold no `/`, so for an
     SbomMark document this is exactly the base of the build: the embedded
     `https://github.com/demaconsulting/FileScope/sbom/DemaConsulting.FileScope-1.2.3-{uuid}` gives a sidecar under
     `https://github.com/demaconsulting/FileScope/sbom`. For a namespace that another tool wrote, the sidecar goes under
     the parent of the embedded document (`{base}/{name}/{version}/{guid}` gives `{base}/{name}/{version}`), in the same
     address space.
  3. **Fallback to the default base.** The default `https://spdx.org/spdxdocs` applies when the embedded namespace is
     missing, is not an absolute http or https URI, has a query or a fragment, or has no path segment after the
     authority (`https://host` or `https://host/`), or when the recovered base fails the validity rule of
     `generate --namespace-base` (the rule behind SBM3011). A recovered base never raises SBM3011: the fallback is
     silent, because the result is valid and clause 6.5 allows the default base.
  4. **Explicit option.** `extract --namespace-base <uri>` and `SbomExtractOptions.NamespaceBase` set the base
     explicitly and win over the embedded base. The option has the name and the validation of
     `generate --namespace-base`: the value is trimmed, an empty or blank value means "not set" (the embedded base
     applies), and an invalid value (not an absolute http or https URI, or with a query or a fragment) is SBM3011,
     thrown after the argument checks and before the package is read, so no file is written. The option affects SPDX
     only; it is validated also when only CycloneDX is requested, as `generate` does.
     `NupkgSbom.Extract(packagePath, outputDirectory, formats, options)` takes the base as
     `SbomExtractOptions.NamespaceBase`: an options type, as `NupkgSbom.Embed` takes `SbomEmbedOptions`, keeps the two
     package operations alike and lets a later extraction option be a property instead of another overload (owner
     decision, 2026-12-20). The three-argument overload stays and extracts with the default options.
  5. **Determinism**: the base comes from the embedded bytes or from the caller, and the base is not part of the
     revision digest, so the same package and options give the same bytes. An embedded namespace under the default
     base gives the default base, so the sidecar of a package that was built without a namespace base has the same
     bytes as before.
  6. **MSBuild**: nothing changes. The extension never extracts; its sidecars (`SbomMarkSidecarDirectory`) are byte
     copies of the embedded SBOMs and keep the embedded namespace.
  7. **Scope**: only the extraction. Decorations and upgrades through `SbomDocument.Save` keep the default base for a
     revision, because they may revise a document that another party published, under an address space that the
     reviser does not own; the extraction revises the publisher's own embedded SBOM.
- **Alternatives considered**: keeping the embedded namespace verbatim (rejected: clause 6.5, and two different
  documents under one URI); always using the default base (rejected: this is the issue); storing the base in the
  document, for example in a creator comment (rejected: it changes every generated document for information that the
  namespace already carries); applying the derived base to every revision of a loaded document (rejected: decorations
  and upgrades may revise a document that another party published); requiring the option (rejected: the default case of
  the issue would stay wrong); a `string? namespaceBase` overload of `NupkgSbom.Extract` (rejected by the owner: it
  differs from `Embed` and would need another overload for every later extraction option).
- **Consequences**: The SPDX sidecar of a package built with a namespace base carries that base. A package built with
  the default base gives the same bytes as before. CycloneDX sidecars are unchanged: they keep the serial number and
  increment the version. `extract --namespace-base` lets a release move the SPDX sidecar to another base, for example
  the address of the release assets.

### D73. Hostile input: containment, fixed limits and fuzz testing

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-20. It refines D12 (the reads of untrusted package
  data), D19 (the reading, verification and extraction of embedded SBOMs) and D71 (the bounds of untrusted input). It
  adds no diagnostic code and changes no public API.
- **Context**: SbomMark reads files that its caller does not control: the SBOMs and packages of suppliers, the restore
  files of a build, and decoration, variable and license policy files. A fuzz campaign with SharpFuzz and libFuzzer
  (see `fuzz/README.md`) over sixteen targets found inputs that ended the process with a stack overflow (a license
  expression nested twenty thousand levels deep, and a chain of ten thousand licenses whose rendering recursed once per
  term), inputs that escaped the API as an undocumented exception (an escaped surrogate without its pair in a variable
  file; an entry that the zip reader of .NET 11 refuses with `NotSupportedException`; an SBOM entry of a package that
  expands beyond 2 GiB, which exhausts a `MemoryStream`), and inputs that ended in the internal error SBM9001 (a null
  array element and an unpaired surrogate in an SBOM, a CycloneDX timestamp that is not a date, a glob or policy
  pattern whose backtracking match timed out, and an assets file or dependency manifest whose library has no name or
  no version, which made an invalid package URL). The final campaign found two more: a glob or policy pattern with
  about a thousand wildcards, which the non-backtracking engine of item 5 cannot compile, and a package URL subpath
  segment `%2E`, whose canonical text was not stable.
- **Decision**:
  1. **SBM9001 is a defect.** The safety nets of the public API that turn an unexpected exception into SBM9001 stay,
     but no input may reach them by design: every damaged or hostile input is reported with the code of its problem.
     The fuzz targets treat SBM9001, and any exception that the API does not document, as a crash.
  2. **License expressions.** Parentheses nest at most 64 levels, the nesting limit of the JSON and YAML inputs (D71);
     a deeper expression is invalid, which every caller already reports (an SBOM replaces it by NOASSERTION with
     SBM1104, a decoration or a policy refuses it). A chain of one operator is built as a balanced tree, by the parser
     and by the CycloneDX reader that joins a list of licenses, so every recursive walk over a tree is as deep as the
     logarithm of its terms. The canonical text is unchanged: operands of one operator are never parenthesized.
  3. **Values that no SBOM format admits.** Before any reader runs, the format detector refuses a string or a name
     that escapes a surrogate without its pair (SBM1002, as text that is not valid). The readers refuse a null element
     of an array that the format types define (SBM1003): their read type descriptions check every list that the types
     define, so the refusal stays where the schema applies. A null element in a member that the types do not define
     (an extension of another tool) is kept in the extension bag and written back by the same-family writer (amended
     2026-12-20 after review: the detector first refused a null element of any array, extensions included). A
     CycloneDX timestamp that is not a date and time is a value of the wrong type (SBM1003). The variable file reader
     reports an unpaired surrogate as SBM4010.
  4. **Archives.** Every failure of the zip reader on a damaged archive (`InvalidDataException`, and the
     `NotSupportedException` and `EndOfStreamException` of an entry that cannot be decoded) is SBM3007 for the
     generation, the reading, the verification and the extraction. The SBOM entries of the manifest folder of a package
     are selected by name before any is read: the owned CycloneDX and SPDX SBOMs when the package has either, else the
     other SBOMs of the folder. An SBOM is read for at most 16 MiB, the limit of an SBOM that a dependency package
     carries (D32), and at most 32 SBOMs and 32 MiB of SBOMs in total are read from one package, all checked on the
     bytes that the entries deliver; beyond a limit is SBM3007 that names the limit (and the entry, for one SBOM). The
     owned SBOMs never reach the package limits (amended 2026-12-20 after review: every SBOM entry of the folder was
     read before the selection, so a package of many SBOMs just under the limit could exhaust memory).
  5. **Patterns.** Decoration globs and license policy exception patterns are matched with the non-backtracking regular
     expression engine, in time linear in the text; their timeouts stay as a second guard. The engine bounds the size of
     its automaton, so a pattern with so many wildcards that it cannot be compiled is an invalid value when the file is
     read: SBM4009 in a decoration, SBM7305 in a license policy.
  6. **Restore files.** An assets file whose library key is not `name/version` (a name or a version that is empty or
     white space), or whose dependency has no id, is malformed (SBM3001); a dependency manifest whose library has no
     name is not read (SBM3019). NuGet never writes either, and no component can be identified from them.
  7. **Package URLs.** A subpath segment that decodes to `.` or `..` is dropped like the plain segments, so the
     canonical text of a package URL parses again to itself (D27).
  8. **Fuzz testing.** The readers of untrusted input are fuzz tested by a harness (outside the solution when this
     decision was accepted; in `SbomMark.slnx` since 2026-12-30, so that the one Dependabot NuGet entry updates it, but
     outside the project roots of `build.ps1`, so the tests never run it), a scheduled
     workflow, and a replay of every committed seed in the normal test run; every finding is kept as a regression seed
     and a unit test.
  9. **Scope.** The size limits cover the reads from packages and trusted package folders, the restore files, the
     variable files and the input SBOMs (D71, D73), and the parsers bound the structure of every JSON and YAML text and
     of license expressions. The direct reads of files that the caller names are not size-limited: `SbomDocument.Load`
     (a path or a stream), `SbomDecoration.Load`, `LicensePolicy.Load`, and `DepsFile.Read` for the dependency
     manifests of a payload folder read the whole file. Bounding them, and the time of the reference view of a loaded
     SBOM (`SbomDocument.BuildView`), which grows with the square of the number of elements, is tracked in GitHub issue
     #71, after 0.2.0 (amended 2026-12-20 after review: the first text claimed that every read of untrusted input is
     bounded).
- **Alternatives considered**: catching `InvalidOperationException` and `NullReferenceException` in the readers
  (rejected: it would hide real defects; the values are refused before the readers instead); a limit on the number of
  terms of a license expression (rejected: balanced trees make any number of terms safe, and real SBOMs join hundreds of
  licenses); a new diagnostic code for an oversize embedded SBOM (rejected: SBM3007, an unreadable payload source, names
  the entry and the limit, and the code that callers already handle stays the same); iterative walks of the license
  tree (rejected: five walkers would change, where balanced construction changes two places).
- **Consequences**: An SBOM with a null element in an array that its format defines, an unpaired surrogate escape or a
  CycloneDX timestamp that is not a date is now SBM1003 or SBM1002 instead of SBM9001, while a null element in an
  extension member is kept; a license expression nested deeper than 64 levels is an invalid
  license; an embedded SBOM larger than 16 MiB, and a package with more than 32 SBOMs or 32 MiB of SBOMs to read, is
  SBM3007, while an SBOM that is not used is no longer read; a package whose entries the zip reader cannot decode is
  SBM3007 instead of an undocumented exception; a variable file with an unpaired surrogate is SBM4010; an assets file or
  dependency manifest whose library has no identity is SBM3001 or SBM3019 instead of SBM9001. A pattern with many
  wildcards no longer times out, and one with about a thousand wildcards is SBM4009 or SBM7305. The tree shape of a
  parsed license expression changes; its text does not. A package URL whose subpath has a segment `%2E` or `%2E%2E`
  loses that segment. A file that the caller names directly can still be as large as the memory of the process allows
  until GitHub issue #71 bounds it; the user guide says so.
- **Not changed**: the diagnostic codes and their texts, the public API, the canonical text of license expressions, and
  every limit of D71.

### D74. Subject license, package URL and home page of a folder or an MSI

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-26 (GitHub issue #75). It refines D23 (the
  first-party license of the subject), D45 (the folder and MSI subject) and D51 (a decoration outranks what generation
  derived). It adds SBM3051 and three properties of `SbomGenerationOptions`, and changes no output when they are not
  used.
- **Context**: A product that ships as a folder or a zip (a tool wrapper that is released for each framework, with
  `IsPackable=false`) has no nuspec, so the subject of its SBOM has no license (SBM3010, then SBM7207 and SBM7214 on
  conformance), the purl `pkg:generic`, and no home page, unless a decoration override is written for it. Other
  packages that wrap native tools merge this SBOM, so its subject must be complete. The decoration has no key for the
  package URL or the home page.
- **Decision**:
  1. **Options.** `--subject-license <SPDX expression>`, `--subject-purl <purl>` and `--subject-url <url>` of
     `generate`, and `SbomGenerationOptions.SubjectLicense`, `SubjectPurl` and `SubjectUrl`. They apply to `--folder`
     and `--msi`; with `--nupkg` the command rejects them like `--subject-name` ("applies only with --folder or --msi"),
     and the library ignores them for a package, which takes the license, the package URL and the home page from its
     nuspec.
  2. **Effect.** The license is the declared and the concluded license of the subject with first-party provenance, as
     for a package (D23), and SBM3010 is not reported. The purl replaces `pkg:generic/<name>@<version>` and is the
     identity of the subject (its key, and the subject identity that the detectors see). The URL is the home page of the
     subject, and the URL of its manufacturer and of the SBOM author when `--manufacturer-url` and `--author-url` are
     not given, as the project URL of a nuspec is for a package.
  3. **Precedence: the decoration wins.** The decoration is applied after generation and outranks what generation
     derived (D51), so a decoration override of the license of the subject replaces the option, without a diagnostic. A
     conflict is not reported: an error would break a script that passes a default license that a per-product decoration
     refines, and a warning would be noise that nobody reads. The package URL and the home page have no decoration key,
     so they cannot conflict. An override that states only `license` changes the declared license and leaves the
     concluded license of the option, so a decoration should state both, as for a package.
  4. **Validation.** A license that is not an SPDX license expression (the keywords NOASSERTION and NONE are not
     expressions), a purl that `PackageUrl` does not parse, or a URL that is not an absolute http or https URL is the
     error SBM3051, which names the option and the value; nothing is generated. A blank value is the same as no value.
  5. **Several frameworks.** `--assets` already takes a list of target frameworks (`tfm=net8.0,net10.0`) and repeats,
     and a folder ingests every named framework of every binding; one assets file with several targets needs the
     frameworks named (SBM3002 otherwise). Tests confirm both forms; no behavior changes.
- **Alternatives considered**: a conflict error or warning when both an option and a decoration state the license
  (rejected: see 3); a decoration key for the package URL and the home page (rejected: the options serve the case, and
  the decoration schema stays as it is); the option wins over the decoration (rejected: it breaks D51 and would make a
  decoration unable to correct the subject); accepting `NOASSERTION` as a license (rejected: not stating a license is
  the default, and the option exists to state one).
- **Consequences**: A folder SBOM generated with the three options passes `check --profile ntia-2021` with no finding
  and no decoration file. A build that does not use the options sees no change. An invalid value now stops the run with
  SBM3051, where no such value could be given before.
- **Not changed**: the decoration schema, the output when the options are not used, and the package SBOM.

### D75. Leaving packages out of the SBOM: named packages and the implicit framework packages

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-26 (GitHub issue #76). It refines D6 (the
  classification of build-only packages). It adds SBM3052, two properties of `SbomGenerationOptions`, one item and one
  property of the MSBuild extension and two options of `generate`, and changes no output when they are not used.
- **Context**: A project that only points at a nuspec (a repackaged tool with a native component) has no source file,
  yet the SDK restores `NETStandard.Library` and, beneath it, `Microsoft.NETCore.Platforms` for it. D6 records every
  package of the restore graph, so both appear in its SBOM as build tools, although they are no part of what the package
  ships. The workaround (`DisableImplicitFrameworkReferences` and `GenerateAssemblyInfo=false`) compiles an empty
  assembly and warns (CS2008, CS8021).
- **Decision**:
  1. **Named packages.** `SbomMarkExcludePackage` items (`Include` is an id) of the MSBuild extension,
     `--exclude-package <id>` (repeatable) of `generate`, and `SbomGenerationOptions.ExcludedPackages`. Ids are compared
     without regard to letter case.
  2. **Only what does not ship.** A named package is left out only when the classifier finds it build-only (D6: the
     nuspec does not declare it or reach it, and no payload file belongs to it, and it compiles no content files). It
     is then named in the information SBM3013, like a package that `IncludeBuildDependencies=false` leaves out. A named
     package that ships is kept and named in the warning SBM3052, because shipped content must not vanish from an SBOM
     through a list entry. A name that no package of the graph has is ignored without a diagnostic, so one list in a
     `Directory.Build.props` is safe for projects that do not all have the package.
  3. **Implicit packages.** `SbomGenerationOptions.ExcludeImplicitPackages`, `generate --exclude-implicit-packages` and
     the property `SbomMarkExcludeImplicitPackages`. The evidence of an implicit package is the mark `autoReferenced:
     true` of a direct dependency in `project.frameworks.<tfm>.dependencies` of the assets file, which is what the SDK
     writes for the packages that it adds. The packages that go are the closure of the marked packages that no
     framework lists as a reference of the project itself, minus everything that the other direct packages and projects
     reach: the closure is needed because `Microsoft.NETCore.Platforms` is no direct dependency and has no mark, and the
     subtraction keeps a package that a build tool of the project needs too. The rule of point 2 applies (only
     non-shipping packages), and the automatic skip reports no SBM3052 because no package was named. An exclusion also
     outranks a decoration that names the package to keep it (D6): the caller asked for its absence explicitly.
  4. **Automatic default.** `SbomMarkExcludeImplicitPackages` is `true` when the property is not set, the project sets
     `NuspecFile` and has no source file. The source files are the `Compile` items without the files that the build
     generated below `BaseIntermediateOutputPath` and `IntermediateOutputPath` (the SDK adds the generated assembly
     info to a project without code, so `@(Compile)` itself is never empty after a build). The outer build of a
     multi-targeting project has no `Compile` items, so the pack target evaluates the target `_SbomMarkGetSourceItems`
     in the inner project of each target framework. A project that sets the property decides for itself. An
     intermediate path that is empty is not excluded (the exclusion would be `**` and remove every file), so a project
     that sets one to an empty value keeps its source files in the probe.
  5. **Where it applies.** The library and the command line apply the options to a package, a folder and an MSI; the
     MSBuild extension passes the items to the pack, the installer and the packages.config calls, and the property to
     the pack call (computed) and the other two (only when the project sets it).
- **Alternatives considered**: leaving out by `PrivateAssets` or by the `suppressParent` mark (rejected: D6 says that it
  controls dependency flow and not shipping); leaving out only the direct implicit package and keeping its
  dependencies (rejected: `Microsoft.NETCore.Platforms` would stay, which the issue names); a warning when the named
  package is not in the graph (rejected: it breaks a shared list); removing a named package that ships (rejected: see
  2); computing the default in the tool from the assets file alone (rejected: the assets file cannot tell a project
  without source from a project with source, whereas the build can).
- **Consequences**: The SBOM of a project that only packs a nuspec has no implicit framework package and needs no
  workaround property. The SBOM of a project with source files, or of any call that does not use the options, is
  unchanged. A project that has no source file and a `NuspecFile` but wants the implicit packages in its SBOM sets
  `SbomMarkExcludeImplicitPackages` to `false`.
- **Not changed**: the classification rules, the decoration schema, and the package SBOM of a project with source.

### D76. The kind of a package subject follows the package type DotnetTool

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-26 (GitHub issue #77). It refines D10 (the identity
  and kind of the subject come from the produced nuspec). It adds no option, no property for the project to set, no
  diagnostic and no public API, and changes the SBOM of a package only when its nuspec declares the package type.
- **Context**: A .NET tool that is packed from a `.nuspec` (a repackaged tool) declares itself a tool through
  `<packageTypes><packageType name="DotnetTool" /></packageTypes>` and has no `PackAsTool` property. The MSBuild
  extension inferred the kind `application` only from `PackAsTool` or an executable output type, so such a package got
  CycloneDX type `library` and SPDX `primaryPackagePurpose` `LIBRARY`. The workaround was
  `SbomMarkSubjectKind=application`. The extension also always wrote a kind (`library` as the last fallback), so the
  engine could not tell an explicit `library` from no kind at all.
- **Decision**:
  1. **Rule.** The kind of a package subject is the kind that the caller names; else `application` when the nuspec of
     the produced package declares the package type `DotnetTool` (the name is compared without regard to letter case);
     else `library`. The engine reads the package types as `NuspecInfo.PackageTypes` (the `name` of each `packageType`
     in `metadata/packageTypes`, trimmed, each once) and decides after the payload is read. An unknown explicit kind is
     still an argument error before any input is read.
  2. **Explicit wins.** `--kind`, `SbomGenerationOptions.SubjectKind` and `SbomMarkSubjectKind` outrank the package
     type, so a tool that wants `library` keeps it. A blank value names no kind.
  3. **No record.** The inference leaves no property in the SBOM: the kind is the fact, and the nuspec in the package
     is the evidence.
  4. **MSBuild.** The pack target passes `SubjectKind="$(_SbomMarkPackKind)"`. The property is evaluated in
     `_SbomMarkPrepare` and holds `SbomMarkSubjectKind`, except that it is empty when the kind is only the `library`
     fallback that the targets file sets when the project body and its defaults (`ConfigurationType`, `PackAsTool` and
     the output type) leave no kind (the internal marker `_SbomMarkKindIsFallback`). An ordinary library project then
     passes no `--kind`; the engine default for a package is `library`, so its SBOM is byte-identical. The fallback of
     `SbomMarkSubjectKind` stays for the packages.config target, whose subject is a folder (a folder is an application
     by default, so removing the fallback would change it), and the installer target has its own property.
  5. **Where it applies.** Only a package (`--nupkg`) is inferred. A folder and an installer have no nuspec; their
     defaults are unchanged.
- **Alternatives considered**: a new property `SbomMarkInferKind` (rejected: the issue asks for no extra property, and a
  tool that declares `DotnetTool` is an application); a property in the SBOM that records the inference (rejected: see
  3); removing the `library` fallback of `SbomMarkSubjectKind` (rejected: it changes the kind of folder and installer
  SBOMs, and a project that reads the property would see it unset); reading the package type of a dependency (rejected:
  it describes the dependency, not the subject).
- **Consequences**: A nuspec-packed `DotnetTool` gets an application subject without a property of the project. A
  package without the package type, and every other call, is unchanged. A project that sets `SbomMarkSubjectKind` to
  `library` in a file that is imported after the SbomMark targets, on a nuspec that declares `DotnetTool`, is not told
  from the fallback; set it in the project body or on the command line.
- **Not changed**: the kind of a folder or an installer subject, the kinds that the caller can name, and the decoration
  `kind` override of a component.

#### D76, part 2: a decoration takes hashes from a file, and an empty variable falls back to the YAML default (GitHub issue #78)

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-26 (GitHub issue #78), the second part of D76. It
  extends the decoration schema `sbommark-decoration/1` with one optional key (a decoration file without it is read
  and applied as before, so the schema version stays 1), adds the error SBM4011, and changes one rule of the MSBuild
  extension for empty variable entries.
- **Context**: The `hashes` of a decoration component must be typed as literals, so the CI of a repackaged tool had to
  hash the upstream archive itself and pass the digests in as `SbomMarkDecorationVariables`. Separately,
  `SbomMarkDecorationVariables` passed every `name=value` entry, also when the MSBuild property behind it was not
  set, so the `variables:` defaults of the YAML never applied and an unset property forced an empty value.
- **Decision**:
  1. **Key.** `hashes: { sha512-file: <path> }` names a file. The SHA-256 and the SHA-512 of its content become the
     `sha256` and `sha512` hashes of the component, in one streaming pass (`ContentHashes.ComputeFileHashes`; the SHA-1
     of that pass is not recorded for a component). The key cannot be combined with `sha256` or `sha512` in the same
     component (SBM4009 at load: the file gives both, and a literal next to it would be a second source that could
     disagree). The name is the one that the issue proposes; one file gives both digests because SPDX and CycloneDX
     consumers compare either one and the BSI profile reads SHA-512.
  2. **Path.** `${name}` variables are substituted in the path like in any other scalar. A relative path is resolved
     against the folder of the decoration file when the decoration comes from `SbomDecoration.Load` (the tool and the
     MSBuild extension always load files), and against the current folder for `SbomDecoration.Parse`, which has no
     file. An absolute path and `..` are allowed: the file is read only, never embedded, never listed as a payload file
     and never added to the document, and it may lie outside the package (the downloads folder of the build). The full
     path is stored when the file is loaded.
  3. **When.** The file is read when the decoration is applied (`DecorationEngine.Apply`, once per generation), not when
     it is loaded. Loading stays free of file access, so a decoration that is loaded only to read the concluded
     licenses of a sibling project hashes nothing, and a decoration object stays immutable and thread-safe.
  4. **Error.** A path that does not exist, is a folder, or cannot be read is the new error SBM4011, which names the
     component id and the resolved path. It belongs to the phase-1 checks of the engine, so the model is unchanged
     (the rule of every error of the engine). The pack fails with the code, as for any other decoration error.
  5. **Empty variables.** The MSBuild task skips an entry of the `SbomMarkDecorationVariables` **property** whose value
     is empty (`name=`), so the default of the `variables:` section of the YAML applies. The probe that returns the
     variables of a sibling project applies the same rule, so the sibling's decoration is read with the same values.
     An `SbomMarkDecorationVariable` item and `--variable name=` on the command line still pass an explicit empty value:
     that is the documented way to set a variable to the empty string.
- **Alternatives considered**: document the current behavior only (rejected: the owner's proposal is to skip, and a
  property that a build leaves unset is the usual way a default is wanted); skip empty values for items and the command
  line too (rejected: an empty value is then impossible to state); hash at load time (rejected: see 3); a
  `sha256-file` key and separate keys per algorithm (rejected: one file yields both digests, and one key is easier to
  read); embed or copy the file (rejected: the issue says read only and never embedded); require the file inside the
  package folder (rejected: the downloads of a build are outside it).
- **Consequences**: A decoration with `sha512-file` gives the same hashes as computing them in CI, and CI no longer
  passes them. A decoration without the key, and every existing project, is unchanged. **Behavior change**: a property
  entry that is empty and has no YAML default is now the error SBM4004 (the variable is not defined) instead of an
  empty substitution; a project that relied on the empty substitution sets an item with an empty `Value`, or gives the
  variable the default `""` in the YAML. The fuzz target for decorations only parses a decoration that names a hash
  file and does not apply it, so fuzzing never opens a path that its input names.
- **Not changed**: the other decoration keys, the schema version, `SbomMarkDecorationVariable` items, the
  `--variable` option, and the hashes of payload files.

### D77. A decoration takes the license text and the copyright from files of the package

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2026-12-26 (GitHub issue #79). It extends the decoration
  schema `sbommark-decoration/1` with four optional component keys (a decoration file without them is read and applied
  as before, so the schema version stays 1), adds the error SBM4012, and stores the text of a listed license
  identifier in both SBOM formats. It adds no public API.
- **Context**: A package that redistributes a GPL program, such as a .NET tool that wraps Pandoc, must carry the license
  text. `copyright` and `license-text` are literals, the notices say only "the text is at spdx.org" for
  `GPL-2.0-or-later`, and a hand-typed copyright year goes stale when the upstream file changes. The Windows download of
  Pandoc ships `COPYING.rtf` and `COPYRIGHT.txt`.
- **Decision**:
  1. **Keys.** `license-text-file` and `copyright-file`, with the optional `copyright-pattern` or `copyright-line`. Each
     path is a literal package-relative path with `/` separators (a leading `./` is dropped; no wildcard, no `..` or
     empty segment, no backslash, not rooted, no drive). `license-text-file` excludes `license-text` and needs exactly
     one license identifier in `license` and `concluded-license`: one `LicenseRef-` license (as `license-text` does) or
     one listed SPDX identifier that both fields share (the Pandoc case); an expression with an operator or an exception
     is not accepted, so the text cannot belong to the wrong license. `copyright-file` excludes `copyright`.
     `copyright-pattern` (a regular expression of at most 256 characters, run by the non-backtracking engine, so a
     hostile text cannot make it slow, and without look-around assertions and back-references) and `copyright-line` (a
     whole number from 1) need `copyright-file` and exclude each other. The copyright is the first line that matches the
     pattern, matched against the line without its surrounding blanks, or the numbered line, trimmed; with neither key
     the whole file is the copyright (at most 16 384 characters: a license file named by mistake is an error, not a
     copyright). Every breach is SBM4009 at load, with its position.
  2. **The files must be in the package.** The file is a payload file that the document lists (a `.nupkg` entry or a
     file of the payload folder of a folder SBOM), so it is hashed like every payload file. It is read after the engine
     has read the package, by a helper that opens the package (or folder) again, reads at most 4 MiB, and uses the text
     only when the SHA-256 of the bytes it read equals the SHA-256 that the document records for the file: the text
     that reaches the SBOM is the text of the hashed file, even when the package changes between the two reads (the
     same containment as D12 and D73). A path that the document does not list (also the packaging bookkeeping under
     `_manifest/`), a file that differs from its hash, one that is too large or not text (a NUL byte), RTF that cannot
     be read, an empty text, a pattern that matches no line and a line that does not exist are SBM4012 with the
     component, the key, the path and the reason. The check is a phase-1 check of the engine, so the model is unchanged.
     `SbomDocument.Apply` has no package: a component that uses the keys is SBM4012 there. The decoration of a sibling
     project (read only for its concluded licenses) never reads the files.
  3. **RTF is stripped to text.** A file whose first non-blank bytes are `{\rtf` (a byte order mark is allowed),
     whatever its name, is converted by `RtfText`; any other file is UTF-8 with a byte order mark honored and LF line
     ends. RTF is converted and not rejected because the Pandoc Windows download ships `COPYING.rtf` and the notices
     are better with the text than with a diagnostic. The converter is one iterative loop over the bytes with an
     explicit group stack (the nesting is limited to 64 groups as D71 limits YAML, so no input can overflow the call
     stack), never produces more characters than it reads bytes, and reports an unbalanced or truncated document and
     too deep nesting as a message (SBM4012), never as an exception. It keeps the visible text: `\par`, `\line`,
     `\sect`, `\page` and `\column` become line feeds, `\tab` a tab, `\~` a space, `\_` a hyphen, `\\ \{ \}` their
     characters, `\'hh` the Windows-1252 character (a table, so no code page provider is needed), `\uN` the UTF-16 code
     unit (signed 16 bit, the fallback characters that `\ucN` announces are skipped, a lone surrogate becomes U+FFFD),
     and the common typographic words (`\emdash`, `\endash`, the quotation marks, `\bullet`). Skipped as a whole are the
     groups that start with `\*` and the font, color, style, list, information, header, footer, footnote, picture,
     object and field-instruction groups, and the data of `\bin N`. The structure was modeled on the real
     `COPYING.rtf` of Pandoc (font and color tables, paragraphs in groups with `\par`, `\line`, `{\b 0.}`, `\u8217'`
     and `\u8211-`); the fixtures use synthetic text with the same control words, not the license.
  4. **Where the text goes.** The copyright is the copyright of the component, already stored by both formats. The text
     of a `LicenseRef-` license is stored as before. The text of a listed identifier is stored in
     `SbomModel.ExtractedLicenses` under the identifier (the notices already look it up there before the five embedded
     texts and the link), and both formats persist and restore it, so `report --notices` of a package, which reads the
     embedded SBOM, sees it and not only the in-memory document of `--embed-notices`:
     - CycloneDX: the `license` object of a listed identifier carries `text` (`contentType` `text/plain`). The text is
       written once per component, on the first license object that names the identifier (the declared one). The
       official schema allows `text` next to `id`. The reader keeps the `text` of an `id` license when its content type
       is absent or `text/plain` (base64 is decoded); a foreign document that does this now keeps the text too.
     - SPDX 2.3 has no place for the text of a license that is on the license list: an entry of
       `hasExtractedLicensingInfos` has to be a `LicenseRef-`. The text is therefore carried by the entry
       `LicenseRef-sbommark-text-<identifier>` (valid `LicenseRef-` syntax) with the identifier as its `name`, that no
       package refers to. The reader maps that prefix back to the listed identifier, so the text survives a revision.
       The entry is validated: the official 2.3 JSON schema, the semantic rules of the test suite and pyspdxtools (the
       exported corpus of `build.ps1 -Validators`) accept an entry that no package references. The documented fallback
       that the plan kept (attribution text with a marker) was not needed.
     Two components of a run that take different texts for one license identifier are SBM4006 (within a decoration and
     across the decorations of a run). **Superseded by D84 (issue 104):** for a listed identifier the text belongs to
     the component that names it, each distinct text is its own entry `LicenseRef-sbommark-text-<identifier>-<hash>`
     that the package of the component names, and two texts of one listed identifier are no longer an error; only a
     `LicenseRef-` identifier with two texts stays SBM4006.
  5. **Public surface.** `DecorationEngine.Apply` and `ApplyAll` (internal) take the package or folder as an optional
     parameter; `SbomGenerator` creates it from `PackagePath` or `PayloadDirectory`. No public member changes.
- **Alternatives considered**: reject RTF with a diagnostic (rejected: see 3); keep the text only in memory
  (rejected: `report --notices` of a package would not see it); a marker in `attributionTexts` for SPDX (kept as the
  fallback only, not needed); a glob for the paths (rejected: one file is meant, and a wildcard could match a wrong
  license); read the files from disk next to the decoration (rejected: the issue says the files must be in the package,
  so that they are hashed and the text is the shipped text); a library for RTF (rejected: a small bounded converter has
  no dependency and a fixed attack surface); a fuzz target for the converter (not added: the converter is covered by the
  nesting, truncation and binary tests, and the `decoration` target already reaches the validator; adding it is a
  follow-up).
- **Consequences**: The notices of a package that redistributes a GPL program contain the license text that the package
  ships, and the copyright cannot drift from the shipped file. A decoration without the keys, and every existing
  document, is unchanged byte for byte. A foreign CycloneDX document with `license.text` next to a listed `id` keeps
  that text when it is saved again.
- **Not changed**: the other decoration keys, the schema version, the override keys (an override has no text keys), and
  the notices code (it already looked up the text by identifier).

### D78. The target frameworks and the runtime of the assets files are separate options

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2027-01-01 (GitHub issue #93). It adds two options of
  `generate` and no diagnostic code, public API or output change.
- **Context**: The `tfm=` and `rid=` parts of an `--assets` value must be quoted (`;` ends a shell command), and a call
  that repeats `--assets` repeats them too. Continuous integration scripts want to name the framework and the runtime
  once, in a variable.
- **Decision**:
  1. **Options.** `--framework <tfm>[,<tfm>]` names target frameworks; `,` and `;` separate the values of one use and
     the option may be repeated. `--runtime <rid>` names the runtime identifier and may be given once. Both apply to
     every `--assets` value and produce exactly the `SbomAssetsBinding` that the same `tfm=` and `rid=` parts produce.
  2. **One form.** The combined value keeps working, with the `bundled` part, which has no separate option. Giving
     `--framework` or `--runtime` together with a `tfm=` or `rid=` part of any `--assets` value is an argument error
     (the strict rule, even `--framework` with `rid=`, gives one clear message instead of rules about which part wins),
     and so is either option without `--assets`, a second `--runtime`, and an empty value or list element. The checks
     run before any work, with the other option checks of `generate`. No check compares path text.
  3. **Scope.** The MSBuild extension has a framework for each assets file and stays on the combined form.
- **Alternatives considered**: let the separate options fill only the parts that a value leaves out (rejected: two
  sources for one fact); one option value with both (rejected: that is the combined form).
- **Consequences**: A script writes `--assets obj/project.assets.json --framework net10.0 --runtime win-x64`. Every
  existing command line is unchanged.
- **Not changed**: the library, the MSBuild extension, the SBOMs, and the error SBM3002 for several targets without a
  framework.

### D79. The file names of the SBOMs that generate writes are a pattern

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2027-01-01 (GitHub issue #92). It adds one option of
  `generate` and one MSBuild property, and no diagnostic code, public API or output change.
- **Context**: `generate` names the files after the package file (`My.Lib.1.0.0.cdx.json`) or the subject of a folder
  (`MyApp.1.2.3.cdx.json`). A release script that wants `myapp-1.2.3-win-x64.cdx.json` generated into a temporary folder
  and renamed the files, and the MSBuild extension, which writes its sidecar files through the tool, had no way to
  choose the names.
- **Decision**:
  1. **Option.** `--output-name <pattern>` names the files that `generate` writes into the `--output` folder. The
     pattern is literal text and the fields `{subject}` and `{version}` (the name and version of the subject: for a
     package those of the document, for a folder or an MSI the subject options), `{rid}` (`--runtime`, else the `rid=`
     of the first `--assets` value that has one) and `{format}` (`cdx.json` or `spdx.json`). The field names are not
     case sensitive. An unknown field, a `{` without a `}` and a `}` without a `{` are errors that list the fields.
     There is no escape: a brace has no other use in a file name here. The option does not rename the report and the
     notices files (`--report-file` and `--notices-file` name them) and does not apply to `extract`.
  2. **Literal names.** A pattern without fields is the file name as given. Because two formats are written by
     default, a name without `{format}` for two formats is an error before any work: give `--format` or put `{format}`
     in the name. `{rid}` without a known runtime identifier is an error (never an empty text that would leave `..` or
     a trailing dot), and so is `--output-name` with `--embed` and no `--output`, because no file is written.
  3. **The name is a file name, checked by its structure.** The pattern is checked before any work, with each field
     standing for a harmless text, and the expansion is checked again before anything is embedded or written, because
     the subject comes from the input. A name is rejected when it is empty or blank, rooted, contains `/` or `\` (on
     every platform, so a script that works on Windows works on Linux), contains a character that a file name cannot
     hold (the invalid characters of the platform and NUL), or is **exactly** `.` or `..`, the names of the folder
     itself and of its parent. Only those two names and the separators are refused: a name that merely contains dots,
     such as `a..b.json`, `..a` or `{subject}..{format}`, is a file name and is accepted. The values of the fields get
     `_` for those characters first, so a subject `a/b` gives `a_b`, and a subject `../../x` gives `.._.._x`, which is
     accepted inside a larger name; a subject `..` with the pattern `{subject}` expands to exactly `..` and is rejected.
     The written path is the name joined to the output folder, as for the default names; **no check compares the text of
     the output folder or of the written path, and none follows links or probes the file system**.
  4. **Host trust.** The `--output` folder and the pattern (the MSBuild property `SbomMarkOutputName`, or the command
     line of the script) are both named by the host that runs the tool, and the owner's file-access contract trusts the
     paths that the host names. The name check is therefore only about the shape of the name, so that a subject that
     comes from the input cannot add a separator to it. Whether the folder holds a link that leads elsewhere is not the
     tool's concern for a file that the host asked for by name, so the tool neither checks that the file lands inside
     the folder nor refuses a link at its place, and it creates no probe file. The first draft did probe the folder (a
     marker file compared the folder that holds the file with the output folder by identity); it is removed, because it
     guarded against a threat that the contract excludes and it was not atomic with the write. Reading untrusted package
     data through FileScope is unchanged (D12), and the adoption of FileScope for the files that the tool writes is the
     subject of issue #89, not of this decision.
  5. **MSBuild.** The property `SbomMarkOutputName` (empty by default, so the tool's names apply) is written to the
     settings file as `--output-name` and applies to the sidecar files of the package, installer and native-output
     hooks, and to the payload SBOMs of the installer. It has no meaning without a sidecar folder and is not passed then
     (the tool writes no file). The tool computes the names, and computing them in MSBuild as well would duplicate the
     logic, so the targets do not predict the sidecar files as outputs of the incremental build when the property is
     set. They track them instead: `SbomMarkTask` returns the files of the `Wrote {path}` lines of the tool as its
     output `WrittenFiles`, the target writes them to a list file in its work folder (`written.txt`; `payload.txt` and
     `installer.txt` for the two installer targets), and the prepare target reads the list back as outputs of the next
     build. The list file is an output too. The existing outputs remain (the stamp, the report and the notices), and the
     two installer targets, which had none, also get a stamp file of their own in the work folder (an empty list of
     outputs would make MSBuild skip the target). A change of the pattern changes the settings file and regenerates the
     files, and a deleted sidecar file regenerates the SBOMs with the next pack (the files of the list are missing
     outputs, and an entry that cannot be made into a path stays missing and only makes the target run, which is the
     safe direction).
- **Alternatives considered**: a fixed set of templates (rejected: the fields are the whole need); escaping a brace
  (rejected: no use); rejecting every name that contains `..` (rejected: `a..b.json` is a file name, and only the
  exact names `.` and `..` mean a folder); checking by the identity of the folders that the file lands inside the output
  folder (rejected by the owner: the host names the folder and the pattern, see item 4); disabling the incremental skip
  when a pattern is set (rejected: it would embed into the package again on every build); computing the names in
  MSBuild as well (rejected: it would duplicate the logic and drift from the tool); silently ignoring the option with
  `--embed` and no `--output` (rejected: an option that does not apply must not be ignored silently).
- **Consequences**: A script writes `--output-name "{subject}-{version}-{rid}.{format}"` and needs no rename step. The
  default names are unchanged, so every existing command line and project is unchanged. A value that only differs in
  a separator is not distinguished from one with `_` (two subjects `a/b` and `a_b` name one file), as for the default
  names of a folder.
- **Not changed**: the library, the SBOMs, the report and notices names, and the names inside an embedded package.

### D80. Conformance reporting: a summary line, a JSON report and an opt-in gate

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2027-01-01 (GitHub issue #94). It adds three options of
  `generate`, three MSBuild properties, the diagnostic code SBM7311 and additive public API, and changes what `generate`
  prints by default; the exit code of a run does not change. **Amended in place by D82 (issue #101)**: the summary
  line, the JSON report and the library result also carry the findings that waivers accept (see item 6).
- **Context**: `generate` printed one warning for every failed rule of every profile (about six lines for the default
  profile, many more with three), which buries the lines of the run that matter, and it offered a pipeline no way to
  read the result except to parse those lines or to run `check` in a second step. Findings never changed the exit code
  (only the error finding SBM7309 does, through `WriteDiagnostic`).
- **Decision**:
  1. **Quiet by default.** For each evaluated profile `generate` writes one line to the standard output:
     `Conformance <profile>: N finding(s): E error(s), W warning(s).` (or `No findings.`), with a hint where the
     findings are. The counts follow `check` (decision D69): warnings and errors only, information not counted, and the
     upstream data-quality warnings (SBM7308) named apart in the line
     (`M upstream data-quality warning(s) (SBM7308) do not count.`), never counted as a warning or toward a gate. The
     warnings and the information of the conformance evaluation (SBM7001 to SBM7310, SBM7307, SBM7308, SBM7310) are not
     printed one by one unless `--verbose` is given. **Errors stay loud**: an error finding (SBM7309,
     `--upstream-conformance error`) is written as before, through `WriteDiagnostic`, and exits 1. Every other
     diagnostic of a run (SBM1xxx to SBM5xxx) is printed as before.
  2. **The default exit code does not change.** `--conformance-fail-on none` is the default, and then the exit code is
     that of earlier versions: 0 with warnings, 1 with an error finding. `warning` fails the run when any profile has a
     warning or an error finding and `error` only on an error finding, the upstream warnings not counted, with
     `error SBM7311: Conformance failed: N finding(s) at or above <severity>.` SBM7311 is written by the tool (it is in
     the catalog, documented in the remarks of `SbomDiagnostic`, and not returned by the library). The gate does not
     stop the command: the report and the SBOMs are written, as they are for any other error finding, and the exit code
     is 1. `--conformance none` evaluates nothing, so a report or a gate with it is an argument error (a report would
     list no profile and a gate could never fail), which the tool reports before any work.
  3. **The report.** `--conformance-report <file>` writes `sbommark-conformance-report/1`, a JSON object with the tool,
     the subject, the options of the run, the findings of every profile with a `pass` or `fail` result, the notes that
     belong to no profile (SBM7307, SBM7310) and the totals. It has no time stamp, its members are in a fixed order and
     it is written with `Utf8JsonWriter` (UTF-8 without a byte order mark, two-space indentation, LF), so the same
     inputs give the same bytes. `summary.failed` is the result of the opt-in gate only; an error finding that fails the
     run by default does not set it. The JSON Schema (draft-07, `additionalProperties: false`) is embedded in the tool
     as a resource and documented in the user guide, and the tests validate generated reports against it. A change that
     is not compatible is the schema `/2`. The report is written before the gate decides. **The path of the report is
     used as it is**: the folder is created and the file written, and no decision depends on comparing its text.
  4. **Library.** `SbomGenerationResult.Conformance` (an `SbomConformanceSummary` with an `SbomProfileResult` for each
     profile, and the notes) groups the same `SbomDiagnostic` objects that `Diagnostics` holds, which is unchanged in
     content and order. The profile of a finding cannot be derived from its code, because the upstream findings carry
     SBM7308 to SBM7310 whatever the rule, so `RuleEngine.EvaluateDetailed` attributes them through the rule that
     produced them and `Evaluate` returns the flat list that it always did.
  5. **MSBuild.** The properties `SbomMarkConformanceVerbose`, `SbomMarkConformanceFailOn` and
     `SbomMarkConformanceReportFile` pass `--verbose`, `--conformance-fail-on` and `--conformance-report`. **The
     extension keeps its warnings by default**: `SbomMarkConformanceVerbose` is `true` unless the project sets it,
     because a build user names a code in `NoWarn`, `WarningsAsErrors` or an analyzer configuration, which works on the
     warning of each finding, and a build that lost them would change silently. The report file is resolved against the
     project folder and is an output of the incremental build; an installer writes its report in the run for the
     installer, after that of its payload.
  6. **Waived findings** (amended by D82, issue #101). The findings that waivers accept are not findings: the summary
     line ends with `, K waived.` (`No findings, K waived.` when nothing else is reported; a run without a waiver prints
     the text that it always did), the report lists them, and the library result lists them in
     `SbomProfileResult.Waived`. They never count toward `--conformance-fail-on` and `summary.failed`. The schema
     `sbommark-conformance-report/1` is **extended in place, additively, and not given the number `/2`**, because it had
     never been released when waivers were added (no tag contained the change that introduced it, and its user guide
     example still named the next version), so no consumer holds a `/1` file. The new members are required, like the
     others, so that the output stays deterministic: `profiles[].waived` and `profiles[].waivedFindings` (after
     `findings`), `summary.waived` (after `upstreamWarnings`), and a `waivedFinding` definition (`code`, `severity`,
     `message`, `clause`, `component`, `reason`, `reviewedBy`, `until`). The rule "a change that is not compatible is
     the schema `/2`" stands for every release from here on.
- **Alternatives considered**: a quiet default for the extension too (rejected: it would remove the warnings that
  `NoWarn` and `WarningsAsErrors` address; one default flips it); making `--conformance-fail-on warning` the default
  (rejected: a change of the exit code of every existing build, which the owner excluded); a line per finding with
  `--verbose` and no summary (rejected: the counts are the point of a quiet default); a report of the findings that
  `check` writes (rejected: `check` has the Markdown report for people, and the tool's JSON report needs the run's
  context, such as the upstream setting); printing SBM7307 in the quiet default (rejected: it is information that the
  report and `--verbose` carry).
- **Consequences**: A CI step reads one line, or the JSON report, and opts in to a gate. A build log of the tool has
  fewer lines, and a script that grepped the tool's output for `warning SBM72` adds `--verbose`. The summary line
  contains the word `error(s)`, as the summary of `check` does, so a script that searches for `error` in the whole
  output must search for the line start `error SBM` instead. The MSBuild build is unchanged apart from one added message
  line for each profile.
- **Not changed**: the SBOMs, the conformance rules, the codes of the findings, the exit code of a default run, `check`
  and its options.

### D81. The validate command: the official schemas, embedded, with a three-valued exit code

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2027-01-01 (GitHub issue #95). It adds a command, the codes
  SBM8001 to SBM8004 to the catalog, the embedded official schemas, one runtime dependency closure of the tool
  and one fuzz target; it adds no public API, and the behavior of every existing command is unchanged. The first version
  of this decision put the
  validator in the core library; the owner ruled that the core library and the MSBuild package must stay free of the
  dependency tree of the schema engine, and the decision was corrected accordingly.
- **Context**: SbomMark writes CycloneDX 1.6 and SPDX 2.3 and reads CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3, and its
  own tests already prove that what it writes is valid against the official schemas with an independent engine
  (NJsonSchema, a test-only tool). A release pipeline and a consumer of an SBOM had no way to ask the same question of a
  file: `check` evaluates conformance profiles, not the schema, and a file that the readers accept can still violate the
  schema. The issue asks for a command that is offline, says which versions it validates, and tells a document that does
  not conform from a wrong call. The schema engine brings Newtonsoft.Json, Namotion.Reflection and
  NJsonSchema.Annotations with it, and the consumers of the library, which read and write SBOMs, do not need them.
- **Decision**:
  1. **The command.** `sbommark validate <file>... [--profile <name>]...` validates each file (JSON, not a `.nupkg`).
     The format and version come from the content (decision D24). It prints one line per file on the standard output and
     one indented line for each finding: SBM8001 for a schema violation with the location (`#/components[0].type`), the
     kind and the line, at most 100 for a file and then the number of the others; SBM1002 to SBM1004 when the content is
     not a supported SBOM (SBM1004 names the versions that are validated); SBM8002 when the file is larger than 16 MiB
     (the limit of every SBOM that SbomMark reads, decision D73), the engine cannot parse it or it cannot convert a
     number (an integer beyond 64 bits). `--profile` (the
     profiles of `check`, repeated or separated by `;` or `,`) also checks a valid document with `SbomDocument.Check`; a
     finding of warning severity or higher makes it invalid, except the upstream warning SBM7308 (decision D69); a
     document that does not conform to its schema is not checked, and the output says so. The options and the policy of
     `check` are not repeated: a gate with a fail-on threshold or a license policy is `check`.
  2. **Exit codes.** 0 when every file is valid (and clean for every profile), 1 when at least one file is invalid
     (not JSON, not an SBOM, an unsupported version, a schema violation, a profile finding), 2 for a usage error: no
     file, an unknown option, an unknown or blank profile name, a file that does not exist or cannot be read. The
     usage errors are found before any file is validated, so a usage error prints no result. `Program.Main` maps every
     expected failure to 2 when the command word of the arguments (`Context.TryFindCommand`, which follows global
     options and response files and never fails) is `validate`, and to 1 for every other command, the self-test flag and
     arguments that name no command. **The choice rests on the command word and never on a path or an option value.**
     This is the one exception to the tool-wide exit code 1 of decision D18; `help` keeps 2 for an unknown topic.
  3. **`validate` and `--validate`.** `--validate` is the global self-test flag and stays so. The command word and the
     flag are kept apart in the help (the card `validate`, a sentence in `command-line`, `self-validation` and the
     source card), the user guide and the tests. The help card `self-validation` had the alias `validate`; it is now
     `self-test`, because `sbommark help validate` must show the command. This changes what `sbommark help validate`
     prints.
  4. **Where the logic lives.** In the tool, in the Commands subsystem, and not in the core library (the owner's
     correction): the internal classes `SbomValidator` and `SchemaValidator`, with `SbomValidationResult` (`Format`,
     `FormatVersion`, `IsValid`, `Findings`, `ViolationCount`) and the exception `SchemaValidationException`, none of
     them public API. `Findings` are `ValidationFinding` records (code, message, location) of errors only, because the
     public API cannot construct a `SbomDiagnostic`. A document that does not conform is a result and never an
     exception; a missing file is a `FileNotFoundException` (a usage error of the command), and SBM8004 and SBM9001 are
     thrown as `SchemaValidationException`. The tool uses only the public API of the core library (the core has no
     `InternalsVisibleTo` for the tool), so it repeats the few detection rules of the internal `FormatDetector` locally
     (SBM1002 not JSON, SBM1003 not an SBOM, SBM1004 unsupported version, the last with the validated versions named);
     `--profile` still uses the public `SbomDocument.Load` and `Check`. The unit `SchemaValidator` is the only code of
     the tool that references the schema engine (the architecture test
     `CommandsSubsystem_NJsonSchema_ReferencedOnlyBySchemaValidator`), and a core test
     (`FormatsSubsystem_NJsonSchema_NotReferencedByTheCoreLibrary`) proves that the core assembly references none of
     NJsonSchema, NJsonSchema.Annotations, Newtonsoft.Json and Namotion.Reflection. The codes SBM8001 to SBM8004 stay in
     the diagnostic catalog of the core library, like SBM7311: a code that the tool writes and the library never
     returns. The fuzz target `schema` applies the validator to arbitrary bytes: its source is in the harness under
     `ToolTargets/`, the harness sees the internals of the tool through `InternalsVisibleTo`, and the tool tests compile
     and replay it (the core tests replay the other 16 targets). The replay found an integer beyond 64 bits that made
     the schema engine throw an `InvalidCastException`, reported as SBM9001; it is now SBM8002.
  5. **The schemas.** The official files are embedded, byte-identical, in the tool assembly under
     `Commands/Schemas/`: CycloneDX 1.4, 1.5, 1.6 and 1.7 with `jsf-0.82`, `spdx` and (for 1.7) `cryptography-defs`, and
     SPDX 2.2 (tag `v2.2.2`) and 2.3 (tag `v2.3`). The README of the folder records the source, the commit or tag, the
     SHA-256 and the license of each file, and a test compares the SHA-256 of each embedded file. They are the files
     that the schema tests and `build.ps1 -Validators` already used (moved with their history; the core test project
     links the same files as fixtures, not duplicated). CycloneDX 1.3 and older and SPDX 3 are not embedded: SbomMark
     neither reads nor writes them. The schemas are Apache-2.0 (CycloneDX) and CC-BY-3.0 (SPDX), and
     `THIRD-PARTY-NOTICES.md` says so.
  6. **No network.** A schema that is loaded from text has no folder, so NJsonSchema resolves its relative references
     against the current folder; the resolver of `SchemaValidator` overrides `ResolveFileReferenceAsync` to serve the
     file from the embedded resources by its file name (the references come from the embedded schemas only) and
     `ResolveUrlReferenceAsync` to refuse every URL. A test proves both. The schemas are parsed once per process on
     first use (about half a second for CycloneDX) and shared across threads.
  7. **The OTS item.** NJsonSchema 11.6.2 is promoted to a runtime OTS item of the tool system (`SbomMarkTool`) with a
     plain version (no range). It was evaluated against the alternatives: JsonSchema.Net 9.7.3 is under the Open Source
     Maintenance Fee EULA, which decision D29 forbids and the license allow-list of `lint.ps1` rejects;
     Corvus.Json.Validator 5.8.20 (Apache-2.0) generates and compiles C# at run time with Roslyn and a far larger
     dependency closure; Python `jsonschema` cannot ship in a .NET tool and stays the build-time cross-check.
     NJsonSchema and its dependencies (NJsonSchema.Annotations, Namotion.Reflection and Newtonsoft.Json) are MIT. Its
     requirement IDs stay `SbomMark-OTS-NJsonSchema-*`; its requirements, design and verification move from the OTS
     tools to the runtime OTS items, with requirements for the validation, the reference handling and the limits, and
     integration tests in `test/OtsSoftwareTests`. The core tests keep a test-only reference to NJsonSchema, as before
     this decision, for the independent proof that what the writers write is valid; it is a dependency of no package.
  8. **The packages.** The nuspec of `DemaConsulting.SbomMark` lists only DemaConsulting.FileScope and SharpYaml. The
     tool package `DemaConsulting.SbomMark.Tool` bundles NJsonSchema.dll, NJsonSchema.Annotations.dll,
     Namotion.Reflection.dll and Newtonsoft.Json.dll under `tools/net10.0/any` and `tools/net11.0/any`. The MSBuild
     package bundles the published tool under `tools/net10.0/` because its task runs the tool out of process (decision
     D9); its pack target leaves out those four assemblies and the `*.deps.json` of the tool, which lists them and
     would make the .NET host refuse to start (without a manifest the host resolves the assemblies of the folder). The
     bundled tool of the MSBuild package therefore cannot run `validate` (it fails with SBM9001 that names the missing
     assembly) and runs `generate`, `check`, `report`, `verify` and `extract` as before; the SBOM of the package lists
     the NJsonSchema family only as excluded (development-scope) evidence of the restore data of the tool, not as
     shipped.
- **Alternatives considered**: the validator in the core library (decided first and rejected by the owner: it gives the
  library package the engine, its three dependencies and 0.9 MB of schemas, which every consumer of the library and of
  the MSBuild package would carry although only the command needs them; its advantages were a thin command, the reach
  of the existing fuzz harness and library callers, and the harness now reaches the tool through
  `InternalsVisibleTo`); a public API for validation in the tool (rejected: the tool is not a library); keeping the
  `*.deps.json` and the four assemblies in the MSBuild bundle (rejected: it ships the engine in the extension for a
  command that the task never runs); exit code 1 for a usage error as for every other command
  (rejected: the issue asks a pipeline to tell a document that does not conform from a wrong call); validating `.nupkg`
  files (out of scope, a follow-up: the embedded SBOMs of a package are `verify` and `check`); policy and `--fail-on`
  options for `validate` (rejected: that is `check`); reporting only the first violation (rejected: the list is the
  point, capped at 100 for a log); fetching the schemas at run time (rejected: the tools run in pipelines without
  network, and a schema that changes under a document is not a validation).
- **Consequences**: The core library package and the MSBuild package gain no dependency and no schema; the tool package
  gains four MIT assemblies (about 1.0 MB, 0.4 MB compressed) and 0.9 MB of schemas inside the tool assembly; the
  notices, the SBOM and the license lint cover them. The detection rules exist twice (in the core and in the tool), and
  the tests of the tool keep them equal to the documented behavior. NJsonSchema parses with Newtonsoft.Json and the
  readers with System.Text.Json, which differ in corner cases (comments, repeated names, very large numbers), so a
  document that the schema accepts can still be refused by a reader; `validate --profile` reports that with the code of
  the load. The first validation of a process takes about half a second. A script that called `sbommark help validate`
  for the self-test now reads the command card. A build that wants `validate` in a pipeline uses the tool package, not
  the MSBuild package.
- **Not changed**: the SBOMs, the readers and writers, the public API of the core library, the conformance rules,
  `check` and its options, the exit codes of every other command, the self-test flag.

### D82. Conformance waivers: targeted, recorded, expiring exceptions

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2027-01-01 (GitHub issue #101). It adds the decoration key
  `waivers`, the option `--waive`, the MSBuild item `SbomMarkWaive`, the diagnostic codes SBM7312, SBM7313 and SBM1108,
  additive public API (`SbomWaiver`, `SbomWaivedFinding`, `SbomRecordedWaiver`, `SbomCheckResult`,
  `SbomDocument.CheckDetailed`, `SbomCheckOptions.Waivers` and `Decorations`, `SbomGenerationOptions.Waivers`,
  `SbomProfileResult.Waived`, `SbomConformanceSummary.RecordedWaivers`), the internal unit `WaiverEngine`, and it amends
  D80 in place (the report schema `sbommark-conformance-report/1`). The exit code of a run without a waiver does not
  change. **Amended 2027-01-01 (owner decisions after the formal review)**: items 1 to 5 say what changed (a check never
  applies a waiver that the SBOM records; a package URL reference matches the full package URL; the SPDX reader accepts
  only the recorded form). The first form of this decision, in which `check` honored the waivers of any SBOM it read,
  was never released.
- **Context**: some conformance findings cannot be fixed. A packaged native tool that bundles a system library whose
  supplier nobody can identify fails the supplier rule (SBM7001) for ever, so a `--conformance-fail-on` gate
  (decision D80) is either off or red. The ways out that existed were all too broad: a lower fail-on level, `NoWarn`
  for the code (every component, every build), or a decoration that states a supplier that is not true. The issue asks
  for an exception that names one finding, says why, stays visible, and can expire. (The issue names SBM7004 for an
  unidentifiable supplier; the supplier rule is SBM7001, and SBM7004 is the unique identifier rule.)
- **Decision**:
  1. **Targeted.** A waiver names one rule and one component: the fields are `rule`, `component`, `reason` (required)
     and `reviewed-by` and `until` (optional). There is no wildcard, no list and no global waiver. The waivable rules
     are the component-level rules of the three profiles (decision D54 calls them component rules); the document-level
     rules (SBM7006, SBM7007, SBM7103, SBM7104, SBM7201, SBM7202, SBM7210, SBM7211, SBM7216) name no component, and the
     license policy findings (SBM7301 to SBM7304) have the `exceptions` of the policy file, so a waiver for one of them
     is the error SBM4009. The component is `subject`, the local id of a decoration component, or `purl:` and a
     package URL; an option waiver also takes a decoration id or a name that exactly one component has, ignoring
     letter case, which is the package id of a NuGet package. A `purl:` reference names a component by its **full**
     canonical package URL (the type, namespace and name in the case that the type prescribes, the version, the
     qualifiers sorted by key, the subpath), so two components that differ only in a qualifier or a subpath are two
     components; a reference that leaves out the qualifiers and the subpath is accepted only when exactly one component
     has that base identity, and a reference (a package URL without its qualifiers, or a package id) that several
     components match is refused as SBM4009, naming the candidates and the way out (the full package URL, or the
     decoration id), because a waiver that is applied to the first match could excuse the wrong component. An invalid
     waiver is an error before anything is generated: SBM4009 (value, or an ambiguous reference), SBM4005 (no such
     component), SBM4006 (the same rule and component twice, also across a decoration and an option; recording the same
     waiver again is not an error), SBM4003 (an unknown key in a decoration entry). Values are put on one line, so that
     a reason cannot start a line of the SPDX comment, the console or a Markdown cell.
  2. **Recorded in the SBOM.** A waiver is recorded on the component it excuses as component properties
     `sbommark:waiver:<rule>` (the reason), `sbommark:waiver:<rule>:reviewed-by` and `sbommark:waiver:<rule>:until`
     (`yyyy-MM-dd`). CycloneDX writes them as component properties, the subject's included, with no special code. SPDX
     has no component property, so the writer records each waiver as one `REVIEW` annotation of the package (the
     annotator is `Person: <reviewed-by>` or `Tool: SbomMark`, the date is the creation time of the SBOM, and the
     comment holds the `name=value` lines). The reader accepts an annotation as a recorded waiver only in that form: the
     type `REVIEW`, an annotator that is a `Tool:`, `Person:` or `Organization:` with a name, a date of the SPDX form
     `yyyy-MM-ddTHH:mm:ssZ`, and a comment that starts with the waiver prefix; any other annotation (an `OTHER`
     annotation whose comment starts with the prefix, a bad annotator or date) is an ordinary foreign annotation that
     is counted, kept and restored exactly as before, and a waiver line in a package comment is not a waiver either. Two
     records of one rule and component that say different things are the load warning SBM1108: the first is read and the
     other is kept as unmapped data (identical repeats are silent). The waivers of the SBOM of a dependency package are
     never imported. A waiver that a hand-edited SBOM records in an invalid form is not read.
  3. **Recorded is not applied: `check` applies only the caller's waivers.** A waiver recorded in an SBOM is the
     statement of whoever produced it, not a decision of the party that checks it; honoring it would let a foreign or
     hand-edited SBOM excuse its own gaps and pass a gate. So the rule engine evaluates only the waivers that the caller
     supplies: `generate` applies the waivers of its decorations and options (and records them), and `check` applies
     `--waive` and the `waivers` of `--decoration` files (the library: `SbomCheckOptions.Waivers` and `Decorations`).
     The waivers that a loaded SBOM records are read and shown, in the summary, the verbose output, the Markdown report
     and the JSON report, as **recorded in the SBOM, not applied**, with the rule, component, reason, reviewer and
     expiry; they change no finding, do not affect a gate and are never stale or expired (they are not evaluated). A
     recorded waiver for which the caller supplied a waiver of the same rule for the same component is not listed,
     because the caller's waiver is the one that applies. To reproduce the result of a generation, give `check` the same
     decoration and `--waive` options (and the `--variable` options that the decoration needs). There is no trust flag,
     and no signing: a reviewer who wants a recorded waiver to count states it again where the check runs. `check`
     resolves a decoration waiver against the loaded SBOM: `subject`; `purl:` by the rule of item 1; and a decoration
     component id by the property `sbommark:decorationId`, which generation records on the component that the decoration
     added and which both formats carry (an id that the SBOM does not record is SBM4005). Of a decoration file only the
     `waivers` are used; the rest is validated and ignored, so the file that generated the SBOM can be passed
     unchanged. The same waiver from two sources (two decorations, or a decoration and an option) is accepted once;
     a different waiver for the same rule and component is SBM4006.
  4. **Reporting and the gate.** A waived finding leaves the finding (the count of affected components is the active
     ones), is listed as waived with its reason, reviewer and expiry, and is not counted: not in the summary counts
     (`, 1 waived`), not toward `--conformance-fail-on` or `check --fail-on`. The one-line summary of `check` adds
     `, 2 recorded waiver(s) not applied` after the waived part; each part is present only when its count is not zero.
     Waived findings are not diagnostics, because a diagnostic has one fixed severity per code and every consumer counts
     them; they are `SbomWaivedFinding` objects, and the records are `SbomRecordedWaiver` objects. A supplied waiver
     that matches no finding of an evaluated rule is the warning **SBM7312** (stale), and one that has expired the
     warning **SBM7313**, and the finding it excused is reported again, so an expired waiver counts twice (documented).
     Both are ordinary warnings, so they show in the summary and fail a `warning` gate (waivers cannot pile up), and,
     like every SBM7xxx code, they are never promoted by `TreatWarningsAsErrors`. A waiver for a rule of a profile that
     the run does not evaluate is not considered, so one decoration serves several profiles; a waiver for a component
     that is not evaluated because it does not ship is stale, and the message says so. After the completeness change of
     decision D20 (PR 100), a waiver for the known-unknowns rule SBM7008 should rarely be needed, because
     `dependencies-complete: false` already satisfies it, and a waiver for a component that states completeness is
     stale.
  5. **Expiry by the SBOM timestamp.** A waiver holds while the UTC date of the creation time of the SBOM is not after
     its `until` (the day itself is included). At generation that time is the resolved timestamp of decision D7
     (`--timestamp`, `DeterministicTimestamp`, `SOURCE_DATE_EPOCH`, else the time of generation); in a loaded SBOM it
     is the recorded time. The wall clock is never read by the waiver logic, so the same inputs give the same result on
     every day. An SBOM without a timestamp cannot show that a waiver with an `until` is current, so it is expired
     (fail safe); a waiver without `until` never expires. A waiver that expires after an SBOM was created still holds
     for that SBOM when it is checked later; regenerating the SBOM, as every CI build does, enforces the expiry.
  6. **Report schema.** `sbommark-conformance-report/1` is extended in place (see D80, item 6), not replaced by `/2`,
     because it had never been released. The new members are `recordedWaivers` (an array) and `summary.recordedWaivers`
     (its count). The report is written by `generate`, whose own waivers are all applied, so the array is empty there;
     the members keep the shape of the report the same for every run.
  7. **Options.** `--waive "rule=<r>&component=<c>&reason=<t>[&reviewed-by=<n>][&until=<d>]"` is repeatable and
     percent-encoded like `--conclude-license`, on `generate` and on `check`; `check` also takes `--decoration`,
     `--variable` and `--variable-file` like `generate` (the parsing is shared code of the two commands). The MSBuild
     item `SbomMarkWaive` has `Include` (the component) or the
     `Component` metadata, and the metadata `Rule`, `Reason`, `ReviewedBy` and `Until`, and is passed as one `--waive`
     each. The tool prints a `waived` line for each waived finding with `--verbose`, and `check` always, and `check`
     prints a `recorded waiver, not applied` line for each record that it shows.
  8. **A dependency cycle inside one assembly.** `WaiverEngine` (Conformance) reads `DecorationEngine.IdProperty`, and
     `DecorationEngine` calls `WaiverEngine`; `WaiverEngine` reads the profile names of `RuleEngine`, and `RuleEngine`
     calls `WaiverEngine`. The cycles use constants and static methods only. They are accepted and listed in the design
     documents of all four units, rather than moving the constants to a fifth unit.
- **Alternatives considered**: lowering `--conformance-fail-on`, or `NoWarn` for the rule (rejected: it hides the
  finding for every component and every build, with no reason recorded); an external suppression list (rejected: it
  would have to be carried beside the SBOM, and a record in the SBOM is still needed to show a reviewer what the
  producer decided); honoring the waivers that a checked SBOM records (the first form of this decision; rejected after
  the formal review: a foreign or hand-edited SBOM could excuse its own gaps and pass a gate); a trust flag such as
  `--trust-recorded-waivers`, or signed waivers (rejected for now: a flag is one more way to turn the gate off without
  a reason, and signing is a larger design; the caller states the waivers again where the check runs); wildcard or
  global waivers (rejected: they are the way to lower the bar silently; the issue asks for targeted waivers); a
  waiver by component name in a decoration (rejected: a name is ambiguous across versions; decoration waivers use ids
  and `purl:`); matching a `purl:` reference by the base identity, first match wins (rejected after the review: two
  components that differ in a qualifier or a subpath would be confused); expiry by the wall clock (rejected: the same
  SBOM would check differently on different days, and
  reproducible builds would break); a separate `waived` status inside `findings` (rejected: every existing consumer
  would count it); a new report schema `/2` (rejected: `/1` is unreleased); making the document-level rules and the
  license policy findings waivable (rejected: they name no component, and the policy has its own `exceptions`);
  importing the waivers of a dependency's SBOM (rejected: a consumer would accept a supplier's exception without
  review).
- **Consequences**: a build can keep `--conformance-fail-on warning` and still carry a reviewed, expiring exception that
  shows in the summary, the report and `check`, provided that `check` is given the same waiver. Stale and expired
  waivers fail a `warning` gate, which is the intended pressure. A reviewer can read the reason, the reviewer and the
  date in the SBOM itself. An expired waiver counts twice, and a waiver that the SBOM recorded still holds for the
  generation that wrote it after its date passes. A `check` of an SBOM without the waivers of the build fails on the
  findings that the generation waived, and names the records as not applied; a pipeline that checks the written SBOM
  passes the decoration and `--waive` options of the build to `check` as well. Anyone who edits an SBOM can add a record
  to it, and it changes nothing, but it is listed in every output. The waiver properties change the revision digest of
  a loaded SBOM, like any property.
- **Not changed**: the conformance rules and the profile files, the upstream mechanism (D69), the gate code, the
  license policy and its `exceptions`, the embedded SBOM merger, the CycloneDX writer code, `validate`,
  `report`, `extract`, `verify`, and the exit code of every run without a waiver.

### D83. One rule for every `purl:` reference of a decoration, and collisions by full package URL

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2027-01-02 (GitHub issue #105, the fix for 0.4.0). It
  changes the behavior of the decoration for a relationship end and an override `match.purl` that named a component by
  a purl whose qualifiers or subpath other components share, and for the collision of a decoration component with an
  existing one. It adds no public API member. It amends D82 item 1 (the rule of the waivers is now the rule of every
  `purl:` reference) and D27 (the purl identity).
- **Context**: the user guide says that a `purl:` reference names a component by its full package URL, with the
  qualifiers and the subpath, and that a reference that several components match is SBM4009. Waivers did that (D82),
  but the relationship ends and the `match.purl` of an override used `PackageUrl.SameIdentity`, which cuts the
  qualifiers and the subpath off, and took the first match. A generated decoration that attached about 200 packages to
  `pkg:github/jgm/pandoc@3.15?arch=x86_64&os=windows` and `...&os=linux` put all of them on the unqualified Pandoc
  component, with no message (PandocTool issue 35). The component collision test had the same flaw in the other
  direction: `tool@3.0.0?os=windows` collided with `tool@3.0.0?os=linux`.
- **Decision**:
  1. **One resolver.** `PackageUrl.FindByPurl` (the resolver that D82 put in `WaiverEngine`, moved unchanged) is the
     only place that matches a `purl:` reference: an exact full package URL wins; only a reference without qualifiers
     and subpath may fall back to the identity, and only when exactly one component has it; otherwise the reference is
     ambiguous, and `PackageUrl.AmbiguousReference` builds the SBM4009 text with the candidates. The decoration uses it
     for the relationship ends, the waiver component and the `match.purl` of an override; a relationship end or an
     override that names several components is SBM4009 before the model is changed. An override whose `match.purl`
     matches nothing stays the information SBM4007 (D51), and a reference that no component has is SBM4005.
  2. **Collision by full package URL.** A decoration component collides (SBM4006) with an element whose key it has, or
     whose purl parses to its full package URL; a purl that differs in a qualifier or the subpath is another package.
  3. **`Names` keeps the identity comparison** (generation's decision to keep a build-only package, D6): it compares
     with a purl that generation constructs and only keeps a package. The later resolution applies the full rule.
  4. **Nothing is chosen by position in the decoration's purl resolution.** Not changed, on purpose, and listed for the
     owner: the `files` of an override that a name pattern matches go to the first component that matches (D48), and
     the copyright pattern selects the first matching line (D77). Both are documented behaviors of a pattern, not the
     resolution of a reference.
- **Alternatives considered**: keeping the identity match for relationship ends and only warning (rejected: the edge
  still lands on the wrong component and a warning is not read); taking the exact match and falling back to the first
  identity match (rejected: the first match is the bug); a new diagnostic code for an ambiguous reference (rejected:
  SBM4009 is what the user guide and D82 already say); leaving the identity clause in the collision test (rejected:
  two archives that differ in a qualifier are two packages).
- **Consequences**: a decoration that relied on a relationship end naming the first of several same-identity components
  now fails with SBM4009 naming them, and the fix is the full package URL or the decoration id. A decoration component
  no longer collides with a generated component that has the same identity and other qualifiers (for example
  `pkg:nuget/Foo@1.0.0` beside a generated `pkg:nuget/Foo@1.0.0?repository_url=...`): both exist then, and a
  relationship that names the unqualified purl is resolved by the exact match.
- **Not changed**: the decoration file format, the diagnostic codes and their severities, the public API, and the
  waiver behavior.

### D84. A license text belongs to the component that names it

- **Status**: **Accepted (orchestrator, owner-delegated)**, 2027-01-02 (GitHub issue #104, the fix for 0.4.0). It
  changes where the text of `license-text-file` goes for a listed SPDX identifier, the SPDX entry name and the way the
  notices group texts, and it removes the SBM4006 for two different texts of one listed identifier. It adds no public
  API member. It supersedes D77 item 4 (storage and the two-texts rule for a listed identifier).
- **Context**: D77 stored the text of a listed identifier once for the whole identifier. A `license-text-file` of one
  component then appeared as the text of every component with that identifier, the subject included: the MIT text of
  one author, with that author's copyright line, was stated for unrelated components (VSWhereTool issue 13, SbomMark
  issue 104). Two MIT components that each ship their own text could not both be stated, because two texts of one
  identifier were SBM4006. The copyright line of an MIT or BSD text is variable text under the SPDX matching
  guidelines, so the text is still the license MIT, and only the attribution is wrong.
- **Decision**:
  1. **The identifier stays as written.** A license expression is never rewritten to a `LicenseRef-` to carry a text:
     the declared and concluded license of the component are still `MIT`, so every check on the identifier (the
     allow-list and deny-list of the license policy, the conformance rules) sees `MIT`.
  2. **The text belongs to the component that names it.** A component that names a `license-text-file` gets the text
     through the component property `sbommark:licenseText` (`SbomModel.LicenseTextProperty`), whose value is the id of
     an `ExtractedLicense` entry,
     `LicenseRef-sbommark-text-<identifier>-<first 12 hex digits of the SHA-256 of the text>`
     (`SbomModel.LicenseTextEntryId`; the hash convention of the license files of packages, now one function,
     `ContentHashes.TextDigest`). The listed identifier is parsed back from the id, so the model stores it nowhere else.
     Components with an identical text and identifier share one entry. A component that does not name a text has none,
     and the other components keep the standard text of the identifier.
  3. **CycloneDX** writes `license.text` only on the license object of the component that has the text (once per
     component, on the first object that names the identifier) and does not write the property. The reader derives
     the text and the entry from the `license.text` of each component, so CycloneDX to SPDX to CycloneDX is exact.
  4. **SPDX 2.3** writes one extracted-licensing entry for each distinct text that a component references (named as in
     item 2, `name` the listed identifier, sorted with the other entries by `licenseId`) and the package of the
     component records `sbommark:licenseText=<entry id>` in its comment lines, the mechanism of every other SbomMark
     property. An entry that no component references is not written. The reader takes an entry of this shape as the
     text of the packages that name it only when the hash in the name is the hash of the text; an entry whose hash
     does not match stays a foreign entry.
  5. **SBM4006 for two texts** stays only for a `LicenseRef-` identifier, which names one entry in both formats. It is
     removed for a listed identifier.
  6. **Notices.** For each license identifier the components are grouped by the text they use, and each distinct text is
     printed once, followed by `Used by:` its components. The heading is the identifier when there is one group, so a
     document without per-component texts reads as before; with several groups it is `<identifier> (<components>)`.
     Groups are ordered by their first component name in ordinal order.
  7. **Documents of SbomMark 0.4.0.** The SPDX entry `LicenseRef-sbommark-text-<identifier>` (no hash, no link from a
     package) is read under the identifier as before, and given to no component, because the document does not say which
     component the text belongs to. The notices print it once under its identifier, marked `(text not attributed to
     a component)`, without components, and the components of the identifier keep the standard text. An SPDX save writes
     the entry again unchanged; a CycloneDX save, which has no place for a text without a component, reports it as
     SBM2006 (`license texts without a component`). A CycloneDX document of 0.4.0 carries the text on the license object
     of every component it was copied to; the reader attributes each to the component that carries it, as the document
     says.
  8. **A replaced decoration component** releases its old entry when no other component has it
     (`SbomModel.ReleaseLicenseText`), so applying a decoration again with another file leaves one text.
  9. **A text applies only while it is true** (review findings of the pull request of issue 104). The model decides, in
     one place (`SbomModel.GetLicenseText`, `GetLicenseTextEntryId`), whether a component has a text, and every
     output asks it, so CycloneDX, SPDX and the notices agree: the entry named by the property must be of the
     identifier, its hash must be the hash of its text (a foreign entry of the shape stays foreign, as for the SPDX
     reader), and the declared or the concluded license of the component must be exactly that single listed
     identifier. A text whose license an override replaced is therefore neither written nor printed, and is also dropped
     from the model (`SbomModel.DropStaleLicenseText`, called after an override). A compound expression (for example
     `MIT OR Apache-2.0`) carries no text in any output, where an earlier draft printed it in the notices and kept the
     SPDX entry while CycloneDX dropped it silently; a decoration cannot produce it (a `license-text-file` needs one
     identifier), so only an override or a loaded document can. `LicenseTextEntryId` itself validates and
     canonicalizes the identifier (one identifier of the SPDX License List, so an unknown identifier that fits the
     character set is rejected with `ArgumentException` before anything is stored), so the entry that `SetLicenseText`
     stores is one that `TryGetListedTextId` reads back.
- **Alternatives considered**: replacing the identifier by a `LicenseRef-` for the component with a text (rejected: the
  policy would no longer see `MIT`, and the SPDX license list text would be hidden); one `LicenseRef-` per identifier
  that lists the users (rejected: the text still would not say whose it is); storing the identifier in the
  `ExtractedLicense` (rejected: it is in the id, and the name cannot drift from it); keeping SBM4006 and adding a
  warning (rejected: two MIT components with their own notices are the ordinary case).
- **Consequences**: a generated SPDX document names the text as `LicenseRef-sbommark-text-<identifier>-<hash>` where
  0.4.0 wrote `LicenseRef-sbommark-text-<identifier>`, and the package that has the text carries a comment line. A
  document of 0.4.0 loads and saves unchanged in SPDX. A document that needs two MIT texts is now valid.
- **Not changed**: the decoration file format, the diagnostic codes and severities (SBM4006 keeps its title), the
  public API, the conformance rules and the license policy, and the embedded SBOM merger (it copies `LicenseRef-`
  entries that expressions name, as before).

## Review Disposition

Every finding of the two independent design reviews was accepted or modified, with the reason given. No finding was
rejected. Each entry lists the finding, its disposition and where it was addressed.

### Design Soundness Review

- **D2**: failure-atomic embedding; environment, tool and configuration inputs; sidecar outputs; multiple-package,
  symbol and signing order.
  - Disposition: Accepted
  - How: D2, D19
- **D3**: scalar typing; duplicate keys and unsupported constructs; substitute parsed scalars before validation.
  - Disposition: Accepted
  - How: D3
- **D4**: an upgrade is a revision (new namespace, information diagnostic).
  - Disposition: Accepted
  - How: D4, D21
- **D5**: version- and content-sensitive `LicenseRef`; cached license text; standard fallback severity.
  - Disposition: Accepted (modified)
  - How: Content-hash ids (a changed text gets a new id, so the version is not needed in the id)
- **D6** (the reviewer disagreed): separate `PrivateAssets` flow from runtime and native asset use and bundled payload.
  - Disposition: Accepted
  - How: D6, evidence-based classification
- **D7**: deterministic zip time range and precision; effective `SOURCE_DATE_EPOCH` in the incremental inputs.
  - Disposition: Accepted
  - How: D7
- **D8**: unambiguous canonical encoding including extension data; reject namespace fragments.
  - Disposition: Accepted (modified)
  - How: The owner moved the identity to the package identity (D8). The canonical encoding (JCS, with extensions) is
    used for revisions and no-op detection (D21). Fragments and queries are rejected.
- **D9**: approval for .NET 10-only consumers, or multi-target; keep out of process.
  - Disposition: Superseded by the owner
  - How: `netstandard2.0;net10.0;net11.0`, still out of process (the core target is `net10.0;net11.0` since D52)
- **D10** (the reviewer disagreed): identity from the produced nuspec; diagnose conflicts.
  - Disposition: Accepted
  - How: D10
- **D11**: mark inferred suppliers; decoration corrections; allow unknown.
  - Disposition: Accepted
  - How: D11
- **D12**: reserved-path ownership; exclude directory entries; reject unsafe and ambiguous paths.
  - Disposition: Accepted
  - How: D12, D19
- **D14**: document the limits of property containment; test consumers; standard nesting where practical.
  - Disposition: Accepted
  - How: D14
- **D16**: build the beta with the pinned alpha; test fresh packages separately.
  - Disposition: Accepted
  - How: D16
- **D17**: split Core and generation/MSBuild; pilot alpha after the commands exist.
  - Disposition: Accepted
  - How: D17, ROADMAP.md at the repository root
- **Missing: artifact lifecycle**
  - Disposition: Accepted
  - How: D19
- **Missing: input authority and completeness**
  - Disposition: Accepted
  - How: D20
- **Missing: revision and preservation**
  - Disposition: Accepted
  - How: D21
- **Roadmap**: alpha after report and verify; CI validators and package-consumption tests.
  - Disposition: Accepted
  - How: Roadmap PR 9 gate
- **Roadmap**: MSI proven against the installed bytes; label fallback evidence.
  - Disposition: Accepted
  - How: Roadmap PR 10; D30; Design document section 16

### Standards Fidelity Review

- **D1**: CRC does not give integrity.
  - Disposition: Accepted
  - How: D1 rationale
- **D2**: sign/verify test; NuGet entry times; no guessed `NuspecFile` fallback; NU1403 hazard.
  - Disposition: Accepted
  - How: D2, D7
- **D5**: non-NuGet URLs are concluded; license files carry text; `LicenseRef-<entity>-...`.
  - Disposition: Accepted
  - How: D5
- **D6**: "does not ship" is false for source-only and embedding packages; `BUILD_TOOL_OF`.
  - Disposition: Accepted
  - How: D6
- **D7**: the ecosystem claim is false; honor `DeterministicTimestamp`; clamp zip times.
  - Disposition: Accepted
  - How: D7
- **D8**: fleet sets a DEMA base.
  - Disposition: Accepted
  - How: D8
- **D10**: `GenerateSBOM` defaults to false; the supplier is never empty.
  - Disposition: Accepted
  - How: D10
- **D11**: manufacturer with URL for BSI; Organization is a guess.
  - Disposition: Accepted
  - How: D11, D22
- **D12**: `OrdinalIgnoreCase` exclusions.
  - Disposition: Accepted
  - How: D12
- **D14**: `containedBy` is invisible; add `dependsOn` and `compositions`; nest files.
  - Disposition: Accepted
  - How: D14
- **Design 4.1**: CycloneDX carries license text (SBM2004 not needed).
  - Disposition: Accepted (modified)
  - How: SBM2004 is kept only for LicenseRefs inside compound expressions, whose text CycloneDX 1.6 cannot carry
- **Design 4.1**: contradictory LicenseRef rows.
  - Disposition: Accepted
  - How: Single gives `license{name, text}`; compound gives `expression`
- **Design 4.1**: "top-level = subject" is not a CycloneDX rule.
  - Disposition: Accepted
  - How: Removed; D14
- **Design 4.1**: prefer concluded under the one-expression limit.
  - Disposition: Accepted
  - How: D22
- **Design 4.1**: missing 1.6 component types.
  - Disposition: Accepted
  - How: Neutral kinds extended
- **Design 4.2**: `metadata.manufacture` is the subject's manufacturer.
  - Disposition: Accepted
  - How: Reader table
- **Design 5.1**: `documentDescribes` deprecated.
  - Disposition: Accepted
  - How: Write only DESCRIBES; read both
- **Design 5.1**: `extractedText` must be the actual text.
  - Disposition: Accepted
  - How: D5
- **Design 5.1**: Build maps to `BUILD_TOOL_OF`.
  - Disposition: Accepted
  - How: D6
- **Design 5.1**: lifecycle maps to generation context in `creationInfo.comment`.
  - Disposition: Accepted
  - How: Writer table
- **Design 5.1**: `downloadLocation` from `.nupkg.metadata`.
  - Disposition: Accepted
  - How: Generator step 4
- **Design 6**: Streebog is not in 1.6.
  - Disposition: Accepted
  - How: Removed; 1.7 only (D24)
- **Design 6**: BSI deployable hash in `externalReferences[distribution]`.
  - Disposition: Accepted
  - How: D22
- **Design 7**: deterministic serial deviates from the CycloneDX SHOULD; state it; offer random.
  - Disposition: Accepted
  - How: D8 trade-off; `SbomMarkRandomIdentity`
- **Design 8**: DOS time clamping.
  - Disposition: Accepted
  - How: D7
- **Design 9.6 and 11.4**: the subject supplier is never missing.
  - Disposition: Accepted
  - How: D10 (SBM3006 for the assembly-name default)
- **Design 10**: CRC rationale.
  - Disposition: Accepted
  - How: D1
- **Design 11.2**: fallback path.
  - Disposition: Accepted
  - How: D2
- **Design 12**: github purls must be lowercase.
  - Disposition: Accepted
  - How: D27; example fixed
- **Design 18**: `bom-ref` uniqueness is not schema-enforced.
  - Disposition: Accepted
  - How: D27
- **Requirements, HashPayloadFiles**: BSI SHA-512 is for the deployable component.
  - Disposition: Accepted
  - How: Requirement rationale and D22
- **Requirements, WriteCycloneDx**: the CRA prescribes no format; conformance needs fields.
  - Disposition: Accepted
  - How: Rationale corrected; BSI requirements added
- **Requirements, NtiaMinimumElements**: known unknowns; file components.
  - Disposition: Accepted
  - How: D20, D22
- **Requirements, SpdxValidity**: DESCRIBES relationship; actual `extractedText`; PVC optional.
  - Disposition: Accepted
  - How: Requirement reworded
- **Requirements, StableIdentity**: state the deviation.
  - Disposition: Accepted
  - How: Requirement reworded
- **Requirements, RejectUnsupportedInput**: CycloneDX 1.7.
  - Disposition: Accepted (modified)
  - How: Read 1.7 (D24); still reject CycloneDX below 1.4, SPDX below 2.2 and SPDX 3
- **Requirements, ExcludeDevelopmentDependencies**: wrong rationale.
  - Disposition: Accepted
  - How: Replaced by evidence-based classification
- **Requirements, LicenseFallback**: split declared and concluded.
  - Disposition: Accepted
  - How: D5
- **Requirements, MigrationProperties**: `GenerateSBOM` default.
  - Disposition: Accepted
  - How: D10
- **Requirements, OTS**: third-party notices.
  - Disposition: Accepted
  - How: D25
- **M1**: BSI-ready model.
  - Disposition: Accepted (owner)
  - How: D22
- **M2**: completeness.
  - Disposition: Accepted
  - How: D20
- **M3**: CycloneDX 1.7.
  - Disposition: Accepted
  - How: D24
- **M4**: notices.
  - Disposition: Accepted; extended by the owner (generated notices and dependency report)
  - How: D25
- **M5**: compiled-in private packages.
  - Disposition: Accepted
  - How: D6
- **M6**: uniqueness.
  - Disposition: Accepted
  - How: D27
- **M7**: purl normalization.
  - Disposition: Accepted
  - How: D27
- **M8**: signing.
  - Disposition: Accepted (as a decision: no signing in 0.x)
  - How: D26
- **M9**: `DeterministicTimestamp`.
  - Disposition: Accepted
  - How: D7
- **Rejected findings**: none.
  - Disposition: Each finding was accepted or modified, with the reason given.
