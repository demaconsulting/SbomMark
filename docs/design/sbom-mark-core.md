# SbomMarkCore

![SbomMarkCore Structure](SbomMarkCoreView.svg)

## Architecture

SbomMarkCore is the core library of SbomMark, delivered as the `DemaConsulting.SbomMark` NuGet package. It is the one
engine that SbomMarkMsbuild and SbomMarkTool share and that other tools can embed. The library exposes capabilities,
not structure: callers see a small public API (documents, generation, decoration, packaging, diagnostics), and the
neutral SBOM model and the CycloneDX and SPDX format adapters stay internal. The library reads and writes SBOMs in
both formats, generates an SBOM from a produced NuGet package and its restore graph, decorates SBOMs with facts that
the build cannot know, embeds SBOMs into a package atomically, checks SBOMs against conformance profiles, and renders
a Markdown dependency report and the third-party notices from the SBOM.

This document describes the designed state of the system. The design decisions behind it are recorded in the Design
Decisions document (decisions are cited as [D1] to [D30]). The delivery order is in the roadmap; the PR numbers used
below (for example PR 5) refer to that roadmap.

**Implementation state**: all eight subsystems are implemented, and each of their units has its own unit design
document. The library loads CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3, exposes the read-only view, and saves CycloneDX
1.6 and SPDX 2.3 natively from the neutral model. A document that is saved in its own format family keeps the data that
the model does not represent (the extension bag), and a revised document gets a revision identity (the revision digest).
It generates the SBOM of a NuGet package or, from its deps files, of a folder of files, including the administrative
image or the payload of an MSI (`SbomGenerator`, `SbomGenerationOptions.PayloadDirectory` and `InstallerEvidence`); it
loads and applies a decoration file (`SbomDecoration`, `SbomDocument.Apply` and `SbomGenerationOptions.Decoration`); it
checks a document against the NTIA 2021, CISA 2025 draft and BSI TR-03183-2 profiles and a license policy
(`SbomDocument.Check`), and generation reports the aggregated conformance findings of the generated SBOM; it renders the
Markdown dependency report and the third-party notices (`SbomDocument.WriteDependencyReport` and
`WriteThirdPartyNotices`); and `NupkgSbom` embeds SBOMs into a package, reads them back, verifies the payload against
them and extracts them as sidecar files with the package hash.

### Subsystems

SbomMarkCore consists of eight subsystems and one top-level unit, `SbomMarkLibrary`. Every unit has its own unit design
document.

- **Api** (implemented): the public API surface. `SbomDocument`, `ComponentInfo`, `SbomDiagnostic` (with
  `SbomException`, `SbomSeverity`, `SbomFormat` and the internal diagnostic catalog), `SbomGenerator` (with its options,
  binding and result types, and `SbomInstallerEvidence`), `SbomDecoration` and `NupkgSbom` (the public facade of the
  Packaging subsystem). See *Api Design*.
- **Model** (implemented): the internal neutral SBOM model, content hashes, license expressions with the embedded SPDX
  License List, package URLs, identity, canonical ordering, the extension bag and the revision digest. See *Model
  Design*.
- **Formats** (implemented): format detection and the CycloneDX and SPDX readers and writers, with the shared helpers of
  `FormatShared`. See *Formats Design*.
- **Generation** (implemented): payload and restore graph reading, metadata and license resolution, the confined reads
  and the trusted package folders, dependency classification, the generation engine and the folder engine. See
  *Generation Design*.
- **Decoration** (implemented): the decoration file reader and the decoration engine, with their unit design documents.
  See *Decoration Design*.
- **Packaging** (implemented): atomic embedding, verification and extraction of SBOMs in `.nupkg` files. See *Packaging
  Design*.
- **Conformance** (implemented): the rule engine, the NTIA, CISA and BSI profiles, the waiver engine, and the license
  policy; generation
  calls it at the end of the pipeline. See *Conformance Design*.
- **Reporting** (implemented): the Markdown dependency report and the third-party notices, with the escaping of
  untrusted text (`MarkdownText`). See *Reporting Design*.
- **SbomMarkLibrary** (unit): the public static type that reports the informational version of the core library. The
  MSBuild task and the tool print it, and the engines stamp it into the tool version string of the creation information,
  so it is the one source of the library version. It is a unit of the system and belongs to no subsystem. See
  *SbomMarkLibrary Design*.

### Package and target frameworks

The package `DemaConsulting.SbomMark` contains the public API, the neutral model, the format adapters, the generator and
the reporter, the decoration, the packaging and the conformance checks. Its target frameworks are
`net10.0` and `net11.0` [D52, which reverses the `netstandard2.0` target of D9]. The Core tests run on `net10.0` and
`net11.0`.

- **Core on `net10.0` and `net11.0`**: System.Text.Json is part of the framework and every build references the
  SharpYaml and FileScope packages (SharpYaml reads the decoration and license policy files). SbomMark's own CycloneDX
  and SPDX JSON
  types replace third-party SBOM format libraries [D29]. The framework supplies the language features and argument
  guards, so the core uses no polyfill package; the source-only package stays in the `netstandard2.0` MSBuild task.
- **MSBuild stays out of process**: SbomMarkMsbuild runs the bundled tool as a separate process, so the core never
  needs a `netstandard2.0` build. Loading System.Text.Json and SharpYaml into the .NET Framework MSBuild of Visual
  Studio is the version conflict to avoid (Microsoft ships separate `net472` binaries for the same reason). The tool
  needs .NET 10 on the build system, and it builds SBOMs for essentially anything (.NET Framework, native programs,
  firmware, installers).
- **Guardrails**: SbomMarkTool and SbomMarkMsbuild use only the public API of SbomMarkCore. `InternalsVisibleTo` names
  only the Core test project. The public API analyzers are active, and the API is preview (everything stays
  Unshipped) until 1.0 [D15].
- **API reference**: the package ships a gradually disclosed Markdown API reference in its `api/` folder (start at
  `api/api.md`), generated at build time by ApiMark from the XML documentation comments of the public API. The one
  public namespace, `DemaConsulting.SbomMark`, is described by the internal `NamespaceDoc` class (`NamespaceDoc.cs`),
  and `ApiMarkEnforceDocs` fails the build when a public member lacks a summary. ApiMark runs for the core library only:
  the MSBuild extension and the tool are not consumer APIs. See *ApiMark* in the OTS design.
- **Generated documentation** [D25]: dependency lists, versions and third-party notices are never hand-maintained. The
  Reporting subsystem generates a Markdown dependency report and version-free third-party notices from the SBOM; the
  Tool and MSBuild packages ship the generated notices (`_manifest/notices/THIRD-PARTY-NOTICES.md`), and a CI test
  checks that they were generated from the package's own SBOM.
- **Interim notices**: until the generated notices replace it in PR 6, a hand-written, version-free
  `THIRD-PARTY-NOTICES.md` at the repository root is packed at the root of all three packages. It names the Polyfill
  source that the MSBuild task assembly embeds and the SPDX License List identifiers that the core library embeds, and
  the libraries that the Tool package
  redistributes; the exact versions are in the SBOM embedded in each package. `_manifest/notices/` stays reserved for
  the generated notices.

### Core layers

```mermaid
flowchart TB
  subgraph Public["Public API"]
    Doc[SbomDocument / ComponentInfo]
    Gen[SbomGenerator + options]
    Dec[SbomDecoration]
    Pkg[NupkgSbom]
    Diag[SbomDiagnostic]
  end
  subgraph Internal["Internal"]
    Model[Model]
    Formats[Formats: detector, CycloneDX and SPDX readers/writers]
    Generation[Generation: payload, assets, metadata, license, classification, BSI fields]
    Decoration[Decoration]
    Packaging[Packaging: atomic embed, verify, extract]
    Conformance[Conformance: NTIA, CISA, BSI profiles, license policy]
    Reporting[Reporting]
  end
  Doc --> Formats --> Model
  Gen --> Generation --> Model
  Gen --> Conformance
  Dec --> Decoration --> Model
  Pkg --> Packaging --> Formats
  Doc --> Conformance --> Model
  Doc --> Reporting --> Model
```

**Architecture rules** (an architecture test checks them):

- `Model` references no third-party library.
- Only `Formats` knows the CycloneDX and SPDX serializations (its own JSON types [D29]). Only the `YamlLoader` unit of
  `Decoration` references SharpYaml; `Conformance` reads the license policy file through it [D71].
- No type of the library references NJsonSchema or the libraries that it brings (NJsonSchema.Annotations,
  Newtonsoft.Json and Namotion.Reflection): the validation of a document against the official JSON schemas is the
  `validate` command of the tool, so the library package and the MSBuild extension that uses it do not depend on them
  [D81].
- `Conformance` evaluates the **model**, whose fields map one to one to the field placement that the CycloneDX writer
  produces, so the BSI rules check what is actually written (a test round-trips a conformant document through
  CycloneDX).
- Generation uses no network API (a system test checks that the library references no `System.Net` assembly), and the
  JSON schemas are embedded: the library works
  offline.

### Software items

Units (each with its own unit design document):

- **Api**: SbomDocument, ComponentInfo, SbomDiagnostic (with SbomException, SbomSeverity, SbomFormat and the
  internal DiagnosticCatalog and DiagnosticList), SbomGenerator (with SbomGenerationOptions, SbomAssetsBinding,
  SbomGenerationResult, SbomInstallerEvidence, SbomReportOptions and SbomNoticesOptions) and NupkgSbom (with
  SbomEmbedOptions and SbomExtractOptions).
- **Model**: SbomModel (with its data types Component, FileEntry, Relationship, Party and Completeness), ContentHashes
  (with HashAlgorithmId), LicenseExpression (with LicenseValue), SpdxLicenseList, PackageUrl, SbomIdentity (with the
  `Uuid5` helper) and ModelOrdering.
- **Formats**: FormatDetector, FormatRegistry, CycloneDxWriter, CycloneDxReader, SpdxWriter, SpdxReader, JsonOutput,
  CycloneDxJsonModel, SpdxJsonModel and FormatShared.
- **Generation**: PayloadReader, ContentSniffer, AssetsFile (planned as AssetsFileReader; with its helper NuGetVersion),
  PackageMetadataResolver (with its helper NuspecInfo), ConfinedFiles (with FileAccessReport), PackageFolderTrust,
  LicenseResolver, DependencyClassifier, DependencyGraphStage, GenerationEngine (with GenerationProperties),
  FolderEngine, DepsFile, DetectorSelection (with IDetector, DetectionState and PluginDetector), AssetsDetector,
  NuspecDetector, PackagesConfigDetector (with PackagesConfigFile and PackagesFolderLocator), DetectorCombiner,
  EmbeddedSbomDetector, EmbeddedSbomMerger and InputSbomDetector.
- **Decoration**: DecorationFileReader (with DecorationValidator, DecorationData and VariableFileReader),
  DecorationEngine (with DecorationGlob, PackageTextFiles and RtfText) and YamlLoader (with YamlNodes).
- **Packaging**: NupkgEmbedder, NupkgVerifier and NupkgExtractor.
- **Conformance**: RuleEngine, NtiaProfile, CisaProfile, BsiProfile, WaiverEngine and LicensePolicy.
- **Reporting**: MarkdownReporter (with its helpers ReportGraph and StandardLicenseTexts) and MarkdownText.
- **SbomMarkLibrary**: the library version unit.

The diagnostic catalog and the aggregation of findings belong to the Api subsystem; the codes that the implemented
subsystems report are listed in *Api Design*.

### Public API at system level

The public API is the only surface that SbomMarkMsbuild, SbomMarkTool and other callers use. See *Api Design* for the
full sketch, the rules and the diagnostic catalog.

- **SbomDocument** loads an SBOM (CycloneDX or SPDX, detected from the content), exposes a read-only view (timestamp,
  authors, subject, components) and saves it in either format. It also applies a decoration, runs conformance checks
  and writes the Markdown dependency report and the third-party notices (decision D25).
- **ComponentInfo** is the read-only view of a component, with dependencies as references (safe for cyclic graphs).
- **SbomGenerator** with **SbomGenerationOptions** generates a document from a produced package and its restore graph.
  The options are data: no MSBuild type appears in the API.
- **SbomDecoration** loads and parses a decoration file with variables.
- **NupkgSbom** embeds SBOMs into a package atomically, reads the embedded SBOM, verifies it and extracts sidecars.
- **SbomDiagnostic** and **SbomException** carry coded findings (`SBM` plus four digits) with a fixed severity.

### Deterministic output

Identical inputs and timestamp give byte-identical SBOMs on Windows, Linux and macOS, and a byte-identical package when
the input package is identical. The ordering, the JSON bytes, the timestamp precision and sources, and the identity are
implemented.

- **Canonical ordering** is applied by the Model subsystem (`ModelOrdering`) before identity derivation, conformance
  and writing, with ordinal string comparison and the invariant culture.
- **JSON bytes** are normalized by the Formats subsystem (`JsonOutput`: LF, a single final newline, UTF-8 without a
  BOM). Committed golden files are compared on every operating system and target framework.
- **Timestamp precision**: timestamps are written in whole seconds UTC; fractions of a loaded timestamp are truncated.
- **Timestamp** [D7] (implemented by generation): `SbomMarkTimestamp`, then `DeterministicTimestamp` (when it is a date
  or epoch value), then `SOURCE_DATE_EPOCH`, then the current time. It is in whole seconds UTC, with an epoch range of
  `[0, 9999999999]`; an invalid value gives SBM3009.
- **Identity of generated documents** [D8]: the CycloneDX serial number and the SPDX document namespace share one
  UUIDv5 derived from the artifact type and the package identity, including its version; a caller opt-in requests
  random identifiers (UUIDv4). This deliberately deviates from the CycloneDX recommendation of a unique serial number
  per generated BOM. See *Model Design*.
- **Identity of loaded documents** [D21]: a save in the same format family and version without a change keeps the
  source identity; a revision (a modified or version-upgraded document) keeps the CycloneDX serial number and
  increments its version, or derives a new SPDX document namespace from the source namespace and the revision digest;
  a save in the other family derives a new identity from the source identity (and the digest, when modified). See
  *Model Design*.
- **Zip entries**: the `LastWriteTime` of an embedded entry is copied from the package's
  `.nuspec` entry, clamped to the DOS range (1980-01-01 to 2107-12-31) and rounded down to an even second. Entries are
  written with `CompressionLevel.Optimal` after all existing entries.
- **Tool version string**: `SbomMark-{package version without build metadata}`.
- No absolute paths, user names or machine names appear anywhere in the output.

## External Interfaces

**Public API** (`DemaConsulting.SbomMark`): the library's programming interface.

- *Type*: .NET class library API.
- *Role*: Provider (SbomMarkMsbuild, SbomMarkTool and other tools consume it).
- *Constraints*: no optional parameters (options objects carry growth); the API is tracked by the public API
  analyzers and is preview until 1.0 [D15]; documents, options and diagnostics are the only public concepts.

**SBOM files**: the documents that the library reads and writes.

- *Type*: JSON files, read and written.
- *Formats read*: CycloneDX 1.4 to 1.7, and SPDX 2.2 and 2.3. CycloneDX 1.7 is read and written as 1.6 (SBM1106), and
  data that exists only in 1.7 is reported [D24].
- *Formats written*: CycloneDX 1.6 and SPDX 2.3. The writer never writes below CycloneDX 1.6. SPDX 2.3 does not meet
  BSI TR-03183-2 (which requires SPDX 3.0.1 or later), and the documentation says so.
- *Constraints*: the format is detected from the content, not the file name; output is deterministic; output is UTF-8
  without a BOM. Source data that the neutral model does not carry is kept in the extension bag and restored by a save
  in the same format family; a save in the other family counts it per kind and reports it (SBM2006, with SBM2001 for
  relationship types and SBM2009 for hash algorithms) [D21].

**Decoration file**: the input that adds facts the build cannot know.

- *Type*: YAML or JSON file (schema `sbommark-decoration/1`), read-only [D3].
- *Constraints*: strict YAML profile; errors carry file, line and column (SBM4001 to SBM4010 when it is read; SBM4011
  and SBM4012 when it is applied, for the files that it takes hashes, license texts and copyrights from).

**Embedded `_manifest/` entries**: the SBOMs stored inside a package.

- *Type*: entries in the `.nupkg` zip, read and written.
- *Layout*: `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`, owned by SbomMark
  [D1, D19]. Foreign `_manifest/**` entries are kept (SBM5006).
- *Constraints*: atomic replacement of the package; signed packages are refused (SBM5007).

**License policy file**: the input of the license policy check.

- *Type*: YAML file (schema `sbommark-license-policy/1`), read-only, evaluated by the Conformance subsystem.
- *Content*: `allow`, `deny`, `noassertion` and `exceptions`. See *Conformance Design*.

**Diagnostics**: the findings that operations report.

- *Type*: coded findings returned with results (or carried by `SbomException`).
- *Format*: `SBM` plus four digits [D13], with a fixed severity per code. See *Api Design*.

## Dependencies

The library is the only runtime consumer of the following dependencies. See the OTS design documents for the
integration of each off-the-shelf (OTS) item; System.Text.Json is a .NET platform library and has none.

- **System.Text.Json** (.NET platform library, MIT): the serializer and source generator of the Formats JSON
  types, which read CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3 and write CycloneDX 1.6 and SPDX 2.3 [D29]. It is part
  of the framework.
- **SharpYaml**: used only by the `YamlLoader` unit of Decoration, which reads the decoration file (parsing events with
  marks under the strict profile [D3]) and the license policy file (the bounded node tree) within fixed limits [D71];
  it is a package dependency of the library and listed in the third-party notices.
- **NJsonSchema** is not used by the library: it is an OTS item of the tool, which validates documents against the
  embedded official schemas for its `validate` command [D81] (see *SbomMarkTool Design*). The library tests use it only
  to apply the official schemas to everything that SbomMark writes; it is not a dependency of the package.
- **FileScope** (`DemaConsulting.FileScope`): used by the `ConfinedFiles` unit of the
  Generation subsystem, to confine the reads of untrusted package paths to the package cache folder [D12]. It is a
  package dependency of the library and listed in the third-party notices; no FileScope type is public.

The Tool and MSBuild systems have their own OTS items (DemaConsulting.TestResults, DemaConsulting.HelpCards and the
Microsoft.Build packages for the task, compile-only); they are described in their system documents.

**OTS tools used at test time** (pinned in `build.ps1`; the Python tools run in CI):

- **spdx-tools** (`pyspdxtools`): the official SPDX validator for the SPDX 2.3 output.
- **Python `jsonschema`**: applies the official CycloneDX 1.6 JSON schema files to the CycloneDX output, independently
  of the library that wrote it.
- **sbomqs**: a downstream consumer of the CycloneDX output that reports its quality score.
- **PublicApiAnalyzers**: tracks the public API files.
- **The template toolchain**: the documentation, review, requirements and lint tools shared by the repository.

The three SBOM validators run through the opt-in `build.ps1 -Validators` switch: the core library tests export the
test corpus, the validators check every document and reject negative controls, and FileAssert checks their logs in the
Ubuntu build job as evidence.

## Risk Control Measures

N/A - SbomMarkCore is not safety-classified, and no segregation of items is required for risk control.

## Data Flow

The main flow is generation; the other flows are variations that reuse the same internal pipeline.

1. **Inputs** [D20]: the artifact (a `.nupkg`, or a folder of files, see *Generation Design*), the assets files with
   their TFM/RID bindings and
   the caller options. A missing input gives SBM3001 or SBM3007; a missing binding gives SBM3002.
2. **Payload**: the package entries are enumerated, unsafe paths are rejected, each entry is hashed (SHA-1, SHA-256 and
   SHA-512), its content is classified, and the `.nuspec` is read.
3. **Restore graph**: the assets files give direct dependencies and the transitive closure per binding.
4. **Package metadata and licenses**: the local package folders give authors, license, description and the
   distribution URL for each package; licenses are resolved to expressions.
5. **Classification**: each package is classified as Runtime, Build or excluded; bundled packages move the matching
   payload files under the package.
6. **Subject and creation**: the subject component, the creator organization, the tool and the generation context are
   set.
7. **Decoration** (when given): decoration components and overrides are applied, and the waivers of the decoration and
   of the options are applied and recorded on the components [D82].
8. **Canonicalize, identify, check**: the model is put in canonical order, the identity is derived, and the
   conformance profiles run; aggregated findings return as warnings [D22], and the findings that the waivers of the run
   accept are returned apart. A waiver that the model records and the run did not apply is never evaluated.
9. **Result**: the `SbomDocument` and the diagnostics return to the caller. The caller saves the document (Formats
   writes CycloneDX 1.6 and SPDX 2.3) and, when asked, embeds the files into the package (Packaging).

Other flows:

- **Load and save**: Formats detects the format from the content and reads the file into the model (load
  diagnostics SBM1101 to SBM1104), the model is put in canonical order, and a save derives the identity (the revision
  rules for loaded documents) and writes the target format with one diagnostic per kind of dropped data.
- **Load, decorate, save**: Formats reads a file into the model, Decoration applies changes, and Formats writes the
  result with a revision identity [D21].
- **Verify and extract**: Packaging reads the embedded SBOMs, compares them with the package content, and extracts
  sidecars that carry the SHA-512 of the package.
- **Check and report**: Conformance evaluates the model and the CycloneDX projection; Reporting renders the Markdown.

See the subsystem documents for the detail of each step.

## Design Constraints

- **Platform**: the library targets `net10.0` and `net11.0` [D52] and must run on Windows, Linux and macOS.
- **Offline**: no network access in generation or in any other operation; the schemas are embedded.
- **Determinism**: identical inputs and timestamp give byte-identical output (see *Deterministic output* in the
  *Architecture* section).
- **Layering**: the architecture rules in *Core layers* are enforced by an architecture test.
- **Public API discipline**: only the public API types are public; the API analyzers are active; the API is preview
  until 1.0 [D15].
- **Security**: untrusted input is the package payload, SBOM files and the decoration file. Package paths are
  validated (SBM3012), the files of a package folder that untrusted paths name are read through a read-only FileScope
  scope (with the lexical check as the pre-check) [D12],
  XML DTD processing is prohibited, YAML uses a strict profile without anchors, aliases or tags,
  and the package is replaced atomically.
- **Hostile input** [D73]: a damaged or hostile input is reported with the diagnostic code of its problem, never with
  the internal error SBM9001, which the safety nets of the public API keep for defects. An unpaired surrogate escape,
  which no SBOM format admits, is refused by the format detector before any reader runs; a null element of an array
  that the format types define is refused by the readers (SBM1003), while a null element in a member that the types do
  not define is kept in the extension bag; every failure of the zip reader is SBM3007; chains of one license operator
  are balanced trees, so the recursive walks over a license expression stay shallow; glob and policy patterns are
  matched by the non-backtracking engine.
  The readers of untrusted input are fuzz tested (SharpFuzz and libFuzzer, see `fuzz/README.md`); every finding is a
  regression seed that the core library tests replay. The RTF converter of the license text files (`RtfText`) has no
  fuzz target yet: the `decoration` target skips the hash and text files because the model it applies to has no package,
  so the converter is covered by unit tests and its bounded, iterative design only (a follow-up of D77).
- **Fixed limits**: the reads from a package and from a trusted package folder, the restore files, the variable files
  and the input SBOMs are bounded by fixed, non-configurable limits, enforced on the bytes actually read, and the
  parsers bound the structure of every JSON and YAML text (nesting, alias expansion) and of license expressions; input
  beyond a limit is reported as an ordinary diagnostic (see the table). The direct reads of files that the caller names
  (`SbomDocument.Load`, `SbomDecoration.Load`, `LicensePolicy.Load`, and `DepsFile.Read` for the dependency manifests
  of a payload folder) read the whole file and are not size-limited yet; only their structure is bounded (GitHub issue
  #71, decision D73):

  | Limit | Value | Owner | Beyond the limit |
  | :---- | :---- | :---- | :--------------- |
  | JSON nesting | 64 levels | FormatDetector, AssetsFile, DepsFile | SBM1002, SBM3001, SBM3019 |
  | YAML nesting | 64 levels | YamlLoader [D71] | SBM4001, SBM7305 |
  | Policy alias expansion | 100,000 nodes | YamlLoader [D71] | SBM7305 |
  | License expression nesting | 64 levels | LicenseExpression [D73] | invalid (SBM1104) |
  | Variable file | 1 MiB | DecorationFileReader | SBM4010 |
  | Assets file | 128 MiB | AssetsFile | SBM3001 |
  | Nuspec | 4 MiB | PackageMetadataResolver, PayloadReader | treated as missing; SBM3007 for the package of the run |
  | `packages.config` | 4 MiB | PackagesConfigDetector | SBM3036 |
  | License or notice text | 4 MiB | PackageTextFiles, PayloadReader | treated as absent; SBM4012 (decoration) |
  | Dependency SBOM | 16 MiB | EmbeddedSbomDetector | SBM3029 |
  | Input SBOM | 16 MiB | InputSbomDetector | SBM3041 |
  | Embedded SBOM read back | 16 MiB | NupkgVerifier [D73] | SBM3007 |
  | SBOMs read back from one package | 32 files, 32 MiB in total | NupkgVerifier [D73] | SBM3007 |
  | Glob match | 5 s, linear time | DecorationEngine [D73] | not reached |
  | Policy pattern match | 1 s, linear time | LicensePolicy [D73] | not reached |

  JSON nesting applies to SBOMs, assets files and dependency manifests, and YAML nesting to decoration and license
  policy files. The embedded SBOM limits apply when the SBOMs of a package are read, verified or extracted; the SBOMs
  are selected by name before any is read, so an SBOM that is not used is never read.
- **Format facts**: SbomMark's own JSON types bound the formats (CycloneDX 1.6 write, SPDX 2.3 write) [D29]. JSON
  members the types do not model are kept in the extension bags and written back by the same-family writer. The readers
  count the data they cannot map, so that the loss is reported, never silent.
- **Regulatory**: BSI TR-03183-2 v2.1.0 (CycloneDX only), NTIA 2021 and CISA 2025 (draft) are checked as conformance
  profiles; the default generation profile is `bsi-tr-03183-2` [D22].
