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
Decisions document (decisions are cited as [D1] to [D27]). The delivery order is in the roadmap; the PR numbers used
below (for example PR 5) refer to that roadmap.

### Subsystems

SbomMarkCore consists of eight subsystems and one top-level placeholder unit. At this design stage the named classes
of each subsystem are *planned units*: they are documented inside the design document of their subsystem, and each
gets its own unit design document in the PR that implements it.

- **Api**: the public API surface (`SbomDocument`, `ComponentInfo`, `SbomGenerator`, `SbomGenerationOptions`,
  `SbomDecoration`, `NupkgSbom`, `SbomDiagnostic`, `SbomException`). See *Api Design*.
- **Model**: the internal neutral SBOM model, identity, canonical ordering and the extension bag. See *Model Design*.
- **Formats**: format detection and the CycloneDX and SPDX readers and writers. See *Formats Design*.
- **Generation**: payload and restore graph reading, metadata and license resolution, dependency classification and
  the generation engine. See *Generation Design*.
- **Decoration**: the decoration file reader and the decoration engine. See *Decoration Design*.
- **Packaging**: atomic embedding, verification and extraction of SBOMs in `.nupkg` files. See *Packaging Design*.
- **Conformance**: the rule engine, the NTIA, CISA and BSI profiles, and the license policy. See *Conformance Design*.
- **Reporting**: the Markdown dependency report and the third-party notices. See *Reporting Design*.
- **SbomMarkLibrary** (placeholder unit): the scaffold type that reports the library version. It stays a top-level unit
  of the system until the core library PR replaces it. See *SbomMarkLibrary Design*.

### Package and target frameworks

The package `DemaConsulting.SbomMark` contains the public API, the neutral model, the format adapters, the generator,
decoration, packaging, conformance and reporting. Its designed target frameworks are `netstandard2.0`, `net10.0` and
`net11.0` [D9]. The Core tests run on the same frameworks and, on the Windows leg, also on `net481`, which exercises
the `netstandard2.0` build at run time. The scaffold still multi-targets `net8.0` and `net9.0`; the core library PR
changes the targets to the designed set.

- **Core on `netstandard2.0`**: both CycloneDX libraries ship a `netstandard2.0` build. That build brings
  System.Text.Json and about 20 compatibility packages (the consumers' cost of `netstandard2.0`). Language features
  such as `required`, `init` and the nullable attributes come from the Polyfill package at compile time.
- **MSBuild stays out of process**: SbomMarkMsbuild runs the bundled tool as a separate process. Loading
  System.Text.Json, JsonSchema.Net, protobuf-net and YamlDotNet into the .NET Framework MSBuild of Visual Studio is the
  version conflict to avoid (Microsoft ships separate `net472` binaries for the same reason).
- **Guardrails**: SbomMarkTool and SbomMarkMsbuild use only the public API of SbomMarkCore. `InternalsVisibleTo` names
  only the Core test project. The public API analyzers are active, and the API is preview (everything stays
  Unshipped) until 1.0 [D15].
- **Generated documentation** [D25]: dependency lists, versions and third-party notices are never hand-maintained. The
  Reporting subsystem generates a Markdown dependency report and version-free third-party notices from the SBOM; the
  Tool and MSBuild packages ship the generated notices (`_manifest/notices/THIRD-PARTY-NOTICES.md`), and a CI test
  checks that they were generated from the package's own SBOM.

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
- Only `Formats` references CycloneDX.Core and CycloneDX.Spdx. Only `Decoration` and `Conformance` (the license policy
  file) reference YamlDotNet.
- `Conformance` evaluates the **model plus the CycloneDX projection** (the field placement that the CycloneDX writer
  would produce), so the BSI rules check what is actually written.
- Generation uses no `System.Net.Http` (an architecture test), and the JSON schemas are embedded: the library works
  offline.

### Software items

- **Api**: SbomDocument, ComponentInfo, SbomGenerator, SbomGenerationOptions, SbomDecoration, NupkgSbom,
  SbomDiagnostic and SbomException.
- **Model**: SbomModel, Component, FileEntry, Relationship, Party, HashSet, LicenseValue and LicenseExpression,
  Completeness, SbomIdentity, ExtensionBag, ModelOrdering, CanonicalProjection.
- **Formats**: FormatDetector, CycloneDxWriter, CycloneDxReader, SpdxWriter, SpdxReader, JsonOutput.
- **Generation**: PayloadReader, ContentSniffer, AssetsFileReader, PackageMetadataResolver, LicenseResolver,
  DependencyClassifier, GenerationEngine.
- **Decoration**: DecorationFileReader, DecorationEngine.
- **Packaging**: NupkgEmbedder, NupkgVerifier, NupkgExtractor.
- **Conformance**: RuleEngine, the NTIA, CISA and BSI profiles, LicensePolicy.
- **Reporting**: MarkdownReporter.
- **Diagnostics**: the diagnostic catalog and the aggregation of findings, exposed through the Api subsystem.
- **SbomMarkLibrary**: the scaffold placeholder unit.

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
the input package is identical.

- **Canonical ordering** is applied by the Model subsystem before identity derivation, conformance and writing.
- **JSON bytes** are normalized by the Formats subsystem (LF, a single final newline, UTF-8 without a BOM).
- **Timestamp** [D7]: `SbomMarkTimestamp`, then `DeterministicTimestamp` (when it is a date or epoch value), then
  `SOURCE_DATE_EPOCH`, then the current time. It is in whole seconds UTC, with an epoch range of `[0, 9999999999]`; an
  invalid value gives SBM3009.
- **Zip entries**: the `LastWriteTime` of an embedded entry is copied from the package's `.nuspec` entry, clamped to
  the DOS range (1980-01-01 to 2107-12-31) and rounded down to an even second. Entries are written with
  `CompressionLevel.Optimal` after all existing entries.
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
- *Formats read*: CycloneDX 1.4, 1.5, 1.6 and 1.7 (1.7 only through the extension bag [D24]); SPDX 2.2 and 2.3.
- *Formats written*: CycloneDX 1.6 and SPDX 2.3. The writer never writes below CycloneDX 1.6. SPDX 2.3 does not meet
  BSI TR-03183-2 (which requires SPDX 3.0.1 or later), and the documentation says so.
- *Constraints*: the format is detected from the content, not the file name; output is deterministic; output is UTF-8
  without a BOM.

**Decoration file**: the input that adds facts the build cannot know.

- *Type*: YAML or JSON file (schema `sbommark-decoration/1`), read-only [D3].
- *Constraints*: strict YAML profile; errors carry file, line and column (SBM4001 to SBM4009).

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

The library is the only runtime consumer of the following off-the-shelf (OTS) items. See the OTS design documents for
the integration of each item.

- **CycloneDX.Core**: used by Formats. `Json.Serializer` and `Json.Validator` for CycloneDX 1.6; the library never
  writes below 1.6; output is normalized to LF; it reads 1.7.
- **CycloneDX.Spdx**: used by Formats. The `Models.v2_3` model and `JsonSerializer`; its validator checks the schema
  only (`pyspdxtools` is the real gate); the written version is fixed at 2.3.
- **YamlDotNet**: used by Decoration and Conformance. The node model with marks, under the strict parsing profile [D3].
- **Polyfill**: used by the whole library at compile time. It provides modern language support on `netstandard2.0`.

The Tool and MSBuild systems have their own OTS items (DemaConsulting.TestResults, DemaConsulting.HelpCards and the
Microsoft.Build packages for the task, compile-only); they are described in their system documents.

**OTS tools used at test time** (pinned; Python tools run in CI):

- **spdx-tools** (`pyspdxtools`): the official SPDX validator for the SPDX 2.3 output.
- **sbomqs**: a consumer test of the SBOM quality (PR 3).
- **PublicApiAnalyzers**: tracks the public API files.
- **The template toolchain**: the documentation, review, requirements and lint tools shared by the repository.

## Risk Control Measures

N/A - SbomMarkCore is not safety-classified, and no segregation of items is required for risk control.

## Data Flow

The main flow is generation; the other flows are variations that reuse the same internal pipeline.

1. **Inputs** [D20]: the artifact (a `.nupkg`; a folder from PR 9), the assets files with their TFM/RID bindings and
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
7. **Decoration** (when given): decoration components and overrides are applied.
8. **Canonicalize, identify, check**: the model is put in canonical order, the identity is derived, and the
   conformance profiles run; aggregated findings return as warnings [D22].
9. **Result**: the `SbomDocument` and the diagnostics return to the caller. The caller saves the document (Formats
   writes CycloneDX 1.6 and SPDX 2.3) and, when asked, embeds the files into the package (Packaging).

Other flows:

- **Load, decorate, save**: Formats reads a file into the model, Decoration applies changes, and Formats writes the
  result with a revision identity [D21].
- **Verify and extract**: Packaging reads the embedded SBOMs, compares them with the package content, and extracts
  sidecars.
- **Check and report**: Conformance evaluates the model and the CycloneDX projection; Reporting renders the Markdown.

See the subsystem documents for the detail of each step.

## Design Constraints

- **Platform**: the library targets `netstandard2.0`, `net10.0` and `net11.0` [D9] and must run on Windows, Linux and
  macOS and in the .NET Framework MSBuild host. The scaffold still multi-targets `net8.0` and `net9.0`; the core
  library PR changes the targets.
- **Offline**: no network access in generation or in any other operation; the schemas are embedded.
- **Determinism**: identical inputs and timestamp give byte-identical output (see *Deterministic output* in the
  *Architecture* section).
- **Layering**: the architecture rules in *Core layers* are enforced by an architecture test.
- **Public API discipline**: only the public API types are public; the API analyzers are active; the API is preview
  until 1.0 [D15].
- **Security**: untrusted input is the package payload, SBOM files and the decoration file. Package paths are
  validated (SBM3012), XML DTD processing is prohibited, YAML uses a strict profile without anchors, aliases or tags,
  and the package is replaced atomically.
- **Library facts**: CycloneDX.Core and CycloneDX.Spdx bound the formats (CycloneDX 1.6 write, SPDX 2.3 write);
  JSON properties that a library does not deserialize are lost.
- **Regulatory**: BSI TR-03183-2 v2.1.0 (CycloneDX only), NTIA 2021 and CISA 2025 (draft) are checked as conformance
  profiles; the default generation profile is `bsi-tr-03183-2` [D22].
