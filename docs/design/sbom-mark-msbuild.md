# SbomMarkMsbuild

![SbomMarkMsbuild Structure](SbomMarkMsbuildView.svg)

## Architecture

SbomMarkMsbuild is the MSBuild extension of SbomMark, delivered as the `DemaConsulting.SbomMark.MSBuild`
NuGet package. It is a single-unit system: `SbomMarkTask`, an MSBuild `ToolTask` that runs after `dotnet pack` has
produced the package and runs the bundled `sbommark` tool **out of process**. The tool uses SbomMarkCore through its
public API, so the extension and the tool share one engine.

Running out of process is deliberate. Loading System.Text.Json, JsonSchema.Net, protobuf-net and YamlDotNet into the
.NET Framework MSBuild of Visual Studio is the version conflict to avoid (Microsoft ships separate `net472` binaries of
its own SBOM task for the same reason). The task assembly therefore targets `netstandard2.0`, references only the
MSBuild assemblies, and starts the tool with `dotnet`; the tool targets `net10.0`.

The scaffold implements only the placeholder behavior: the task reports that SBOM generation is not implemented yet,
using the version of SbomMarkCore. The MSBuild implementation (PR 6, see the roadmap) replaces it with the design
below.

### Pack Hook

```text
Pack: ... GenerateNuspec (PackTask writes the .nuspec and the .nupkg)
  AfterTargets="Pack;GenerateSbomTarget" runs SbomMarkGenerate (outer build only)
    _SbomMarkResolveInputs   needs the .nupkg items of the pack outputs, else SBM5001
    _SbomMarkWriteSettings   writes all SbomMark values, the effective SOURCE_DATE_EPOCH and
                             DeterministicTimestamp and the tool version to a settings file
                             (WriteLinesToFile with WriteOnlyWhenDifferent)
    SbomMarkTask             dotnet exec tools/net10.0/DemaConsulting.SbomMark.Tool.dll generate @rsp
                             for each non-symbol .nupkg: lock, copy to a temporary file, generate,
                             embed (SBOMs, and the notices when requested), replace
    Reports                  when SbomMarkReportFile or SbomMarkNoticesFile is set, the tool's report command
                             writes the dependency report and the third-party notices from the SBOM
    Touch stamp
```

The hook runs after the package is written, because the SBOM must describe what ships. Injecting a file before the
nuspec is generated was rejected (decision D2): it predicts the payload instead of reading it, and cannot see the
payload of a `NuspecFile` pack. The target condition is
`'$(SbomMarkEnabled)' == 'true' and '$(IsPackable)' != 'false'` and either `'$(IsCrossTargetingBuild)' == 'true'` or
`'$(TargetFrameworks)' == ''`.

- **Pack output authority**: the packages come only from the pack output items that NuGet reports. There is no guessed
  path; a missing item fails with SBM5001.
- **Incremental build**: the inputs are the `.nupkg` files, the assets files, the decoration file, the settings file
  and the task and tool assemblies. The outputs are the stamp, plus the sidecar, report and notices files when they are
  enabled. The stamp is touched after the replace.
- **Multiple artifacts** (decision D19): the RID-specific tool packages (`{id}.{rid}`) are bound to `{tfm}/{rid}` by
  matching the RIDs in `ToolPackageRuntimeIdentifiers`. This binding is unverified and is tested in PR 6.
- **Coexistence with `Microsoft.Sbom.Targets`**: SbomMark runs after its target (SBM5002) and keeps its
  `_manifest/spdx_2.2/` entries.

### Package Layout

The package is a development dependency with this layout (the scaffold keeps the task assembly in
`tools/netstandard2.0/`; PR 6 moves it as shown, revises the requirement `SbomMarkMsbuild-System-Package` and its
layout test together):

- `build/` and `buildMultiTargeting/`: `DemaConsulting.SbomMark.MSBuild.targets`, which import the targets of
  `buildCommon/`. The matching props files hold the default values of the SbomMark properties, and the files in
  `buildTransitive/` import those of `build/`.
- `buildCommon/`: `DemaConsulting.SbomMark.MSBuild.targets`, the shared targets.
- `tasks/netstandard2.0/`: `DemaConsulting.SbomMark.MSBuild.dll`, the task assembly.
- `tools/net10.0/`: a framework-dependent publish of the tool, with the core library and its dependencies.
- `_manifest/notices/THIRD-PARTY-NOTICES.md`: the third-party notices, generated from the package's own SBOM and
  embedded by SbomMark itself (decisions D25 and D16); there is no hand-written notices file.
- `_manifest/`: the SBOMs of the package itself (dogfooding, decision D16).

The package has no `lib/` folder and no NuGet dependencies, so nothing from it is compiled against or flows to the
packages its consumers publish.

## External Interfaces

**Package Reference**: A project turns SbomMark on by referencing the package.

- *Type*: NuGet package (MSBuild props and targets).
- *Role*: Provider.
- *Contract*: NuGet imports the props before and the targets after the project body. The generate target runs after
  `Pack` (see *Pack Hook*) and calls `SbomMarkTask` for each produced package.
- *Constraints*: Needs MSBuild 17.8 or later (Visual Studio 2022 17.8, .NET 8 SDK) and a .NET 10 or later runtime
  to run the bundled tool.

**MSBuild Properties**: Settings a project can override.

- *Type*: MSBuild properties and items.
- *Role*: Consumer.
- *Contract*: See *Properties* below. `SbomMarkEnabled` (default `true` unless `GenerateSBOM` is `false`); `false`
  keeps the target from running.
- *Constraints*: Set before the targets are imported, in the project file or a `Directory.Build.props`.

**Embedded SBOMs**: The result of the task.

- *Type*: Files inside the produced `.nupkg`.
- *Role*: Provider.
- *Contract*: `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`, and the
  notices entry `_manifest/notices/THIRD-PARTY-NOTICES.md` when `SbomMarkEmbedNotices` is `true`, written
  atomically; optional byte copies of the SBOMs in `SbomMarkSidecarDirectory`.
- *Constraints*: Other `_manifest/` entries are kept, symbol packages are never modified, and a signed package is
  refused (SBM5007).

**Build Log**: Messages and diagnostics the task writes.

- *Type*: MSBuild log.
- *Role*: Provider.
- *Contract*: The tool prints diagnostics in the MSBuild canonical format with their SBM codes, which `ToolTask`
  logs as warnings, errors and messages.
- *Constraints*: Human-readable text.

### Properties

- `GenerateSBOM`: unset by default; `false` disables SbomMark. Microsoft's default is `false`, while SbomMark
  generates whenever it is referenced (decision D10).
- `SbomMarkEnabled`: `true` unless `GenerateSBOM` is `false`.
- `SbomMarkFormats`: `CycloneDX;SPDX`.
- Package identity: taken from the produced `.nuspec`. Both spellings of the legacy properties are accepted and only
  cross-checked (SBM5003, decision D10): `SbomGenerationPackageName`, `SbomGenerationPackageVersion` and
  `SbomGenerationPackageSupplier` are the names that Microsoft.Sbom.Targets actually reads, while the template's
  `SBOMPackageName`, `SBOMPackageVersion` and `SBOMPackageSupplier` are dead. A project that still sets a dead name gets
  the warning SBM5011, because those names caused the `1.0.0` and `0.0.0` root versions in fleet SBOMs.
- `SbomMarkSupplier`: defaults to `SbomGenerationPackageSupplier`, then `SBOMPackageSupplier`, then the nuspec
  `authors`; prefixes are parsed.
- `SbomMarkAuthor`, `SbomMarkAuthorUrl`, `SbomMarkAuthorEmail`: the BSI SBOM creator. Defaults: the supplier;
  `PackageProjectUrl`, then `RepositoryUrl`; none (decision D22).
- `SbomMarkManufacturerUrl`: the BSI creator of the subject; defaults to the nuspec `projectUrl`, then the
  repository URL.
- `SbomMarkSubjectKind`: `application` for `PackAsTool` or an executable, otherwise `library`.
- `SbomMarkDecorationFile`, `SbomMarkVariables`: none by default (PR 7).
- `SbomMarkTimestamp`: none by default (decision D7).
- `SbomMarkNamespaceBaseUri`: defaults to `SbomGenerationNamespaceBaseUri`, then `https://spdx.org/spdxdocs`; the
  fleet sets a DEMA base (decision D8).
- `SbomMarkRandomIdentity`: `false` (decision D8).
- `SbomMarkIncludeBuildDependencies`: `true` (decision D6). Build-time and development-only components (analyzers,
  SourceLink, build tools) are in the SBOM, classified as build scope; `false` leaves them out.
- `SbomMarkReportFile`: none; when set, the dependency report is written there during the build, so that the
  documentation build can include it (decision D25).
- `SbomMarkReportDepth`: `1`; `SbomMarkReportGrouping`: `none` (or `license`, `supplier`);
  `SbomMarkReportThirdPartyOnly`: `false`.
- `SbomMarkReportDependencies`: `direct` (or `all`); the report lists direct dependencies only by default.
- `SbomMarkReportIncludeBuildDependencies`: `false`; `true` lists the build-time and development-only components in a
  separate section of the report. It is independent of `SbomMarkIncludeBuildDependencies`, which decides what the SBOM
  holds.
- `SbomMarkNoticesFile`: none; when set, the third-party notices are written there during the build.
- `SbomMarkEmbedNotices`: `false`; `true` embeds the notices into the package as
  `_manifest/notices/THIRD-PARTY-NOTICES.md` (decision D25).
- `SbomMarkConcludeFromDeclared`: `false` (decision D23).
- `SbomMarkConformance`: `bsi-tr-03183-2`; a `;`-separated list or `none` (decision D22).
- `SbomMarkSidecarDirectory`: none; byte copies of the embedded SBOMs without the package hash (decision D19).
- `@(SbomMarkAssetsFile)`: defaults to `$(ProjectAssetsFile)` bound to the project target frameworks. Extra items
  must carry `TargetFramework` metadata, and optionally `RuntimeIdentifier` (decision D20).

**Migration** from `Microsoft.Sbom.Targets`: swap the `PackageReference` to `DemaConsulting.SbomMark.MSBuild`, marked
as a development dependency. The legacy property lines may stay. The user guide documents the NU1403 hazard of a
package that is consumed from a local feed before the SBOMs are embedded (decision D2).

## Dependencies

- **SbomMarkTool**: bundled in the package and run out of process; through it, **SbomMarkCore** is used through its
  public API only, with no `InternalsVisibleTo`. The task itself references SbomMarkCore only for its version in the
  scaffold.
- **Microsoft.Build.Framework** and **Microsoft.Build.Utilities.Core**: compile-only references; the
  MSBuild host provides them at run time.

## Risk Control Measures

N/A - not a safety-classified software item.

## Data Flow

1. `dotnet pack` builds the project, writes the nuspec and the `.nupkg`, and reaches the end of `Pack`.
2. `SbomMarkGenerate` runs when `SbomMarkEnabled` is `true`, resolves the pack outputs and writes the settings file.
3. `SbomMarkTask` runs the tool once per non-symbol package. The tool generates the SBOMs from the package, the
   assets files and the settings, embeds them and replaces the package atomically.
4. The tool's diagnostics reach the build log as MSBuild warnings and errors with SBM codes.
5. The stamp file is touched, so a repeated pack with unchanged inputs skips the target.

## Design Constraints

- Platform: the task targets `netstandard2.0`, which loads in both the .NET Framework MSBuild of Visual Studio and the
  .NET SDK MSBuild on Windows, Linux, and macOS. The bundled tool targets `net10.0`.
- Packaging: the task assembly and the tool are packed from the output folders after the build; symbols are embedded
  in the assembly because a symbol package holds only `lib/` symbols.
- Failure safety: a failed or cancelled build never corrupts a package. `Cancel()` kills the tool process tree, and
  the tool's temporary-file cleanup keeps the original package intact (decision D19).
- Determinism: the settings file carries the environment values, so a change of `SOURCE_DATE_EPOCH` or
  `DeterministicTimestamp` regenerates the SBOMs.
