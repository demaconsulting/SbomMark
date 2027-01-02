# SbomMarkMsbuild

![SbomMarkMsbuild Structure](SbomMarkMsbuildView.svg)

## Architecture

SbomMarkMsbuild is the MSBuild extension of SbomMark, delivered as the `DemaConsulting.SbomMark.MSBuild` NuGet
package. It is a single-unit system: the `SbomMarkTask` unit, two MSBuild tasks (`SbomMarkWriteSettings` and
`SbomMarkTask`) with the targets that call them. After `dotnet pack` has produced the packages, the targets write a
settings file and run the bundled `sbommark` tool **out of process** once for each package. The tool uses SbomMarkCore
through its public API, so the extension and the tool share one engine.

Running out of process is deliberate. Loading System.Text.Json and the other assemblies of the core library into the
.NET Framework MSBuild of Visual Studio is the version conflict to avoid (decisions D47 and D52; Microsoft ships
separate `net472` binaries of its own SBOM task for the same reason). The task assembly therefore targets
`netstandard2.0`, references only the MSBuild assemblies, and starts the tool with `dotnet`; the tool targets `net10.0`,
so building a package needs a .NET 10 or later runtime.

### Pack Hook

```text
Pack: ... GenerateNuspec (PackTask writes the .nuspec and the .nupkg)
  AfterTargets="Pack" runs SbomMarkGenerate (the build that runs Pack: the project, or the outer build of a
                                             multi-targeting project)
    _SbomMarkPrepare        takes the packages from _GetOutputItemsFromPack of NuGet, else the package that the
                            nuspec of a NuspecFile project names, else SBM5001; picks the
                            package for the report; warns SBM5002; runs SbomMarkWriteSettings (settings.rsp)
    SbomMarkTask            once per non-symbol .nupkg: dotnet DemaConsulting.SbomMark.Tool.dll generate --nupkg
                            <package> --embed --assets ... @settings.rsp --msbuild-diagnostics
                            (lock, copy to a temporary file, generate, embed, replace; report and notices files
                            for the one package that the report comes from)
    Touch                   the stamp file, after the replace
```

The hook runs after the package is written, because the SBOM must describe what ships. Injecting a file before the
nuspec is generated was rejected (decision D2): it predicts the payload instead of reading it, and cannot see the
payload of a `NuspecFile` pack. The condition of the target is `SbomMarkEnabled` is `true`, `GenerateSBOM` is not
`false`, `IsPackable` is not `false`, and either `IsCrossTargetingBuild` is `true` or `TargetFrameworks` is empty, so
a multi-targeting project is handled once, in the outer build where pack runs. `--no-build` and
`GeneratePackageOnBuild` need nothing more: both reach the `Pack` target.

- **Pack output authority**: the packages come only from the pack output items that NuGet reports
  (`_GetOutputItemsFromPack`, which also covers `NuspecFile` packs and their `NuspecProperties`), and only those that
  exist. A NuGet that does not read the nuspec of a `NuspecFile` project (the one of SDK 10) reports the package after
  `PackageId` and `PackageVersion`, which differ from the nuspec when the project is named after something else; when
  no reported package exists, the targets read the `id` and the `version` of that nuspec (a literal, or a token such as
  `$version$` that `NuspecProperties` gives) and take the package of that name in the pack output folder, if it exists.
  That is the package that the nuspec produced, not a guess from a folder listing. Otherwise no package is SBM5001.
  `.snupkg` and `.symbols.nupkg` are never passed to the tool.
- **Package for the report**: the dependency report and the notices of a project that produces several packages come
  from the package named `$(PackageId).$(PackageVersion)`, else from the first package.
- **Incremental build**: the inputs of the target are the packages, the assets files, the settings file and the task
  and tool assemblies; the outputs are the stamp, plus the sidecar, report and notices files when they are enabled.
  With `SbomMarkOutputName` only the tool knows the names of the sidecar files (decision D79), so the target keeps the
  files that the tool reported (the `Wrote {path}` lines, returned by the task as `WrittenFiles`) in `written.txt` of
  the work folder, which is an output too, and reads that list back as outputs: a deleted sidecar file makes the next
  pack regenerate the SBOMs, and a pack with nothing changed is skipped as before.
  The settings file holds every setting, the effective `SOURCE_DATE_EPOCH` and `DeterministicTimestamp` and the tool
  version, and is rewritten only when its content changes, so a change of any of them regenerates the SBOMs and
  nothing else does. A re-pack that NuGet skips (its own inputs and outputs are unchanged) leaves the embedded package
  in place, and the target is skipped too. The package that a re-pack writes anew is newer than the stamp, so it is
  embedded again. The settings and the stamp live in a folder per runtime identifier, because a RID-specific tool packs
  one package per identifier in builds that share the obj folder and may run at the same time; a shared stamp let one
  build mark the package of another as up to date.
- **Multiple artifacts** (decision D19): every non-symbol package is processed on its own, with the identity of its own
  nuspec. For the RID-specific tool packages (`{id}.{rid}`) the project's assets file serves all of them; binding each
  package to the assets target `{tfm}/{rid}` automatically is not done yet: extra assets files with `TargetFramework`
  and `RuntimeIdentifier` metadata (`@(SbomMarkAssetsFile)`) can do it.
- **Coexistence with `Microsoft.Sbom.Targets`**: SbomMark runs after `Pack` and keeps its `_manifest/spdx_2.2/`
  entries; when the project also references `Microsoft.Sbom.Targets` and `GenerateSBOM` is `true`, SBM5002 warns.
- **Self-hosting** (decision D47): the three packages of this repository embed their own SBOMs with this hook, built
  from the working tree. `src/Directory.Build.props` and `src/Directory.Build.targets` import the shared files of
  `buildCommon/` from the source tree, set `SbomMarkTaskAssembly` and `SbomMarkToolPath` to the `bin` outputs of the
  MSBuild project and of the tool project and set `SbomMarkTaskHost` to `true`. The target `_SbomMarkSelfHostBuild`
  (`BeforeTargets="_SbomMarkPrepare"`) builds the tool (`net10.0`) and the MSBuild project with their `Build` target,
  never `Pack`, before the hook reads them, so the core library, which the tool references, needs no project
  reference to the tool and no pack waits for another pack; with `NoBuild` it is skipped, and `_SbomMarkSelfHostCheck`
  gives an error when an output is missing. The package tests are outside `src/` and consume the packed extension.
- **Task host** (decision D47): with `SbomMarkTaskHost` set to `true` the two `UsingTask` elements use
  `TaskFactory="TaskHostFactory"`, so the tasks run in a process that ends with the build and a reused MSBuild node
  never holds the task assembly. The default is `false`: a consumer loads the assembly from the NuGet cache. The
  test replaces a copy of the task assembly between two parallel packs with node reuse on; that a kept node locks
  the assembly without the task host depends on the operating system and is not asserted.
- **Bundled projects**: a package that ships the output of another project passes the restore data of that project as
  an `@(SbomMarkAssetsFile)` item with `Bundled="true"` (decision D47); the task passes the full path of every file
  item, so a relative `Include` is resolved against the project. The MSBuild package of this repository does
  this for the tool, whose restore data is `..\DemaConsulting.SbomMark.Tool\obj\project.assets.json` bound to `net10.0`,
  and lists the tool and the core library in `SbomMarkPublishedProjects`. The tool package lists the core library.
- **Signing order**: embed before any signing. A package that already has a signature is refused (SBM5007), so a build
  that signs inside `Pack` would have to sign in a later target; the user guide documents the order.

### WiX Installer Hook

A WiX project (`.wixproj` with `OutputType` `Package`) that references the package gets the SBOMs of its MSI. The hook
is part of the same shared targets and runs in the build that produces the installer:

```text
Build (WixToolset.Sdk): ... CoreCompile (wix build: compile, link and bind the MSI)
  BeforeTargets="CoreCompile" SbomMarkMsiPayloadSboms   only with SbomMarkMsiInstallSboms=true
    _SbomMarkMsiPrepare     name, version and payload; writes settings.rsp (no package options); SBM5013, SBM5012
    SbomMarkTask            dotnet DemaConsulting.SbomMark.Tool.dll generate --folder <payload> --msi-payload
                            --subject-name .. --subject-version .. --output obj/.../sbommark/payload @settings.rsp
    _SbomMarkMsiDefineSbomDirectory   adds the define SbomMarkSbomDirectory=<that folder> for the WiX source
  AfterTargets="Build" SbomMarkGenerateMsi
    _SbomMarkMsiFindInstallers   the .msi files of $(TargetPath) that exist (one per culture)
    SbomMarkTask            once per MSI: generate --msi <msi> --fallback-folder <payload> --subject-name ..
                            --subject-version .. --output <folder of the msi> @settings.rsp
```

The evidence of an installer SBOM (decision D30) is the point of the hook:

- **Sidecars next to the MSI** are written after the MSI is bound, from its administrative image (`msiexec /a`), so
  their hashes are those of the bytes that the installer installs. They are named after the MSI, `{msi}.cdx.json` and
  `{msi}.spdx.json`, and are rewritten when the MSI, the settings or the tool change. With `SbomMarkOutputName`
  (decision D79) the tool names them (and the payload SBOMs) by the pattern; the files are then not predicted as
  outputs. A stamp file of each of the two targets in the work folder (`payload.stamp` and `installer.stamp`, never in
  the folder that the installer harvests) is an output, because a target whose outputs are empty is skipped by MSBuild,
  and so is the list of the files that the tool reported in the last run of the target (`payload.txt` and
  `installer.txt`), which is read back as outputs, so that a deleted file is written again.
- **Runtime packs and every other dependency** come from the `*.deps.json` files that the installer installs, as in a
  publish folder: a self-contained application records its `runtimepack` library, which becomes a component with the
  files that it contributes. With `SbomMarkMsiAssetsFile` (PR 15, decision D45) the restore graph of the published
  project adds the licenses, suppliers, scopes and dependencies of its packages to both SBOMs of the installer; the
  hook passes it as `--assets` (the task parameters `AssetsFile`, `TargetFrameworks` and `RuntimeIdentifier`). The
  assets file of a harvested project is not found automatically: a project reference of a WiX project says nothing
  reliable about where the other project restored to.
- **SBOMs in the product** (`SbomMarkMsiInstallSboms`) are generated before binding, because a file cannot hold its own
  hash or that of the installer that contains it. They describe the payload files that the installer is built to
  install, and say so in their creation context (SBM3023); the SBOMs next to the MSI also list them as installed
  files. The WiX source includes them with `$(var.SbomMarkSbomDirectory)`.
- **Fallback**: only Windows can make an administrative image. Elsewhere, or when `msiexec` fails, the folder of
  `SbomMarkMsiPayloadDirectory` is described instead and the SBOM says that its hashes are fallback evidence, not
  verified against the installed bytes (SBM3022). Without a payload folder, a build on another operating system writes
  no SBOM and warns with SBM5012.
- **No installation, but trusted input**: the administrative install extracts the files into a temporary folder. It
  runs without a user interface, registers nothing and needs no elevation. It is not a sandbox: an MSI can carry custom
  actions in its administrative sequence, which run with the rights of the build. The hook therefore runs it only on
  the MSI that the build itself produced, and a project that sets up WiX custom actions that do more than the product
  needs should review them as it reviews its build scripts.

The hook leaves the MSI as the build wrote it and signs nothing. Sign the MSI after the build: the SBOMs are not part
of the MSI signature, and a signature does not change the installed bytes.

### Project Output Hook (vcxproj and other non-SDK projects)

A project that is not SDK-style has no `Pack`, and its product is the output folder of the build. A Visual C++ project
(`vcxproj`) that installs the extension through `packages.config` imports the `build/` props and targets of the
package like any other, and gets the SBOMs of its output from a hook that runs after `Build` (decision D44):

```text
Build (Microsoft.Cpp.targets: ... Link)
  AfterTargets="Build" SbomMarkGeneratePackagesConfig
    _SbomMarkPackagesConfigPrepare   payload, subject, folders, packages.config files; SBM5013, SBM5014;
                                     writes build-tools.decoration.yaml (only with SbomMarkRecordBuildTools);
                                     runs SbomMarkWriteSettings (settings.rsp); lists the inputs and outputs
    SbomMarkTask            dotnet DemaConsulting.SbomMark.Tool.dll generate --folder <OutDir> --subject-name ..
                            --subject-version .. --packages-config <file> [--packages-dir <dir>]
                            --output <sidecar folder> @settings.rsp --msbuild-diagnostics
    Touch                   the stamp file
```

- **When it runs**: `SbomMarkEnabled` is `true`, `GenerateSBOM` is not `false`, `SbomMarkPackagesConfigSbom` is not
  `false`, the project is not SDK-style (`UsingMicrosoftNETSdk` is not `true`), it is not a `.wixproj`, and a
  `packages.config` exists in the project folder or `SbomMarkPackagesConfig` names files, or (PR 15, decision D45) the
  project uses `PackageReference`: it has no `packages.config` evidence (no file in the project folder, no
  `SbomMarkPackagesConfig`) and its `ProjectAssetsFile` exists at evaluation (a restore ran). The extension is an
  explicit install, so a second opt-in switch would be noise; the SDK-style projects keep the pack hook.
- **Subject**: the payload is `SbomMarkPayloadDirectory` (default `OutDir`), described as it is. The name is
  `SbomMarkSubjectName` (default `TargetName`, then `ProjectName`), the version `SbomMarkSubjectVersion` (default
  `Version`; none is SBM5013) and the kind follows `ConfigurationType` (`Application` is `application`,
  `DynamicLibrary` and `StaticLibrary` are `library`; `SbomMarkSubjectKind` wins). The subject name is identity only:
  `TargetName`, the stem of the real output, is the only assembly name that is passed, so the binary of the project is
  attributed to the subject and is not SBM3016.
- **Evidence**: the packages of `packages.config` (the `packages-config` detector with its linkage inference), the
  restore graph of the assets file of a `PackageReference` project (the `project-assets` detector with the only target
  of the file, which is `native,Version=v0.0` for a vcxproj; `SbomMarkAssetsTargetFramework` names another; the file is
  an input of the incremental build and its path is part of the selection lines; `NuGetPackageFolders` and
  `NuGetPackageRoot` are passed as the package folders),
  decoration, variable and input SBOM files as for the other hooks. `SbomMarkPackagesDirectory` is passed as
  `--packages-dir`; without it the tool finds the folder itself and does not depend on `SolutionDir`, which is empty
  when a project is built alone.
- **Sidecars never inside the payload**: the SBOMs and the work files (settings, stamp) go to
  `$(IntDir)sbommark\`, or to `SbomMarkSidecarDirectory`. A single-project solution often has one folder for `OutDir`
  and `IntDir`; the default then falls back to `obj\sbommark\{Configuration}\{Platform}\` of the project, because a
  file inside the payload would be described by the next build. A sidecar folder, or a work folder after that fallback,
  that is still inside the payload (an `OutDir` that is the project folder or an ancestor of `obj`) is SBM5014. The
  comparison of the path text cannot see links (`/var` and `/private/var` on macOS, junctions, short Windows names), so
  a marker file is also written into the work and sidecar folders, searched for in the payload and deleted again; one
  that is found means the folder is inside the payload.
- **Incremental build**: the inputs are the files of the payload, the `packages.config` files, the decoration, variable
  and input SBOM files (named in the inputs whether or not they exist, so that creating or deleting one regenerates),
  the settings file and the task and tool assemblies; the outputs are the stamp, the two sidecars under the file name
  that the tool gives them (`SbomMarkWriteSettings` returns it as `SidecarBaseName`, made like the tool makes it) and
  the report and notices files when they are named. With `SbomMarkOutputName` the tool computes the names, so the two
  sidecars are not predicted (re-implementing the pattern in MSBuild would duplicate the tool and drift from it;
  decision D79); the stamp, the report and the notices files stay the outputs, and the files that the tool reported in
  the last run (`written.txt` of the work folder) are outputs too. Facts that select what is described
  without being a file that is compared by time stamp (the payload folder, the sorted relative paths of its files, the
  packages folder, the `packages.config` paths, the subject, the output folders) are written into the settings file as
  `# selection:` comment lines, which the task rewrites only when the content changes: a deleted file, another folder or
  an older `packages.config` therefore changes the settings and regenerates the SBOMs. Each configuration has its own
  `OutDir`, so several configurations work without further settings. The content of the packages folder is not an input;
  a changed package set shows in `packages.config`.
- **Recording the build tools** (`SbomMarkRecordBuildTools`, default `false`): writes a decoration with the MSBuild
  version (`MSBuildVersion`) and the toolset (`VCToolsVersion`, else `PlatformToolset`) as build-scope components of
  the subject, using only the properties that the build defines. The file is rewritten only when its content changes.
- **Out of process**: the tool still needs a .NET 10 or later runtime. The task finds the `dotnet` host
  (`DOTNET_HOST_PATH`, `PATH` or `DOTNET_ROOT`) and asks it for its runtimes before it starts the tool; SBM5004 is
  reported when there is no host, and when the host has no `Microsoft.NETCore.App` runtime of version 10 or later (the
  message names the versions that it has). A Visual Studio build image may lack the runtime (decision D62).
- **Builds of one checkout** (decision D62): the projects of one solution are packed in parallel (`-m`). The publish
  step of the self-hosted pack writes a folder of its own (`obj/tool-publish/{guid}/`, deleted after `Pack`) and
  publishes without a build, so it shares nothing with another pack. Two builds of one checkout at the same time are
  not supported: the SDK writes the `obj/` and `bin/` folders of every project, and a lock between the builds was tried
  and deadlocks (a build node runs one project at a time).

### Package Layout

The package is a development dependency with this layout:

- `build/` and `buildMultiTargeting/`: `DemaConsulting.SbomMark.MSBuild.props` and `.targets`, which import the shared
  files. `buildMultiTargeting/` is the outer build of a multi-targeting project, where `dotnet pack` runs. The files in
  `buildTransitive/` import the shared files too, for projects that reference a consumer. Each shared file is imported
  once, guarded by a property, whichever folder reaches the project first.
- `buildCommon/`: the shared `.props` (the default of `SbomMarkEnabled`) and `.targets` (the other defaults, the
  `UsingTask` elements and the targets).
- `tasks/netstandard2.0/`: `DemaConsulting.SbomMark.MSBuild.dll`, the task assembly and its only file.
- `tools/net10.0/`: a framework-dependent publish of the tool (without symbols, which are in the symbol package), with
  the core library and its dependencies. The JSON Schema engine of the tool's `validate` command is left out (decision
  D81): the package has none of NJsonSchema.dll, NJsonSchema.Annotations.dll, Namotion.Reflection.dll and
  Newtonsoft.Json.dll, and none of the `*.deps.json` files, because the dependency manifest of the tool lists those
  assemblies and the .NET host refuses to start a program whose manifest names a missing assembly (without a manifest
  the host resolves the assemblies of the folder, which is all the bundled tool needs). The `PackSbomMarkTool` target
  filters them out of the publish folder. The task runs the tool out of process for the generation commands only, so the
  bundled tool cannot run `validate` (it fails with SBM9001, which names the missing assembly) and runs `generate`,
  `check`, `report`, `verify` and `extract` as before; its self-test (`--validate`) skips the test of the `validate`
  command and records it as not executed, because the schema engine does not load there (see *Validation Design*); the
  extension stays free of the schema engine, as the core library package is. The SBOM of the package lists the
  NJsonSchema family only as excluded (development-scope) evidence of the restore data of the tool, not as shipped.
- `THIRD-PARTY-NOTICES.md`: the hand-written third-party notices, until SbomMark generates the notices of its own
  packages from their SBOMs (decisions D16 and D25; the dogfooding is a later pull request).

The package has no `lib/` folder and no NuGet dependencies, so nothing from it is compiled against or flows to the
packages its consumers publish, as long as the reference is private. `dotnet add package` writes the reference with
`PrivateAssets="all"`, because the package is a development dependency; a reference that is written by hand must carry
the attribute too, because NuGet does not apply it by itself: an ordinary `PackageReference` makes the extension a
dependency of the consumer's package (decision D62).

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
- *Contract*: See *Properties* below. `SbomMarkEnabled` (default `true`) and `GenerateSBOM` (`false` turns SbomMark off)
  keep the target from running.
- *Constraints*: Set before the targets are imported, in the project file or a `Directory.Build.props`; the default of
  every other property is applied when the targets are imported, after the project body.

**Embedded SBOMs**: The result of the task.

- *Type*: Files inside the produced `.nupkg`.
- *Role*: Provider.
- *Contract*: `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`, and the
  notices entry `_manifest/notices/THIRD-PARTY-NOTICES.md` when `SbomMarkEmbedNotices` is `true`, written
  atomically; optional byte copies of the SBOMs in `SbomMarkSidecarDirectory`.
- *Constraints*: Other `_manifest/` entries are kept, symbol packages are never modified, and a signed package is
  refused (SBM5007).

**Generated documents**: The result of the report properties.

- *Type*: Markdown files.
- *Role*: Provider.
- *Contract*: `SbomMarkReportFile` and `SbomMarkNoticesFile`, when set, receive the dependency report and the
  third-party notices during `dotnet pack`, so that the documentation build can include them. The SBOM that they
  come from exists only once the package is written, so they are written by `dotnet pack` and not by `dotnet build`.
- *Constraints*: UTF-8 without a byte order mark, LF line endings, and the folder of the file is created.

**Build Log**: Messages and diagnostics the task writes.

- *Type*: MSBuild log.
- *Role*: Provider.
- *Contract*: The tool prints diagnostics in the MSBuild canonical format with their SBM codes, which `ToolTask`
  logs as warnings and errors; the other messages of the tool are logged as messages. MSBuild applies
  `WarningsAsErrors`, `NoWarn` and `-warnaserror` to these by their codes; `TreatWarningsAsErrors`, which MSBuild
  applies to the compiler only, is applied by the tasks and the targets themselves to the generation and packaging
  codes (`WarningsNotAsErrors` and `NoWarn` exempt a code), and never to the conformance findings `SBM7xxx` (decision
  D49).
- *Constraints*: Human-readable text.

### Properties

- `GenerateSBOM`: unset by default; `false` disables SbomMark. Microsoft's default is `false`, while SbomMark
  generates whenever it is referenced (decision D10).
- `SbomMarkEnabled`: `true`; `false` keeps the target from running.
- `SbomMarkFormats`: `CycloneDX;SPDX`; either one, or both, in any order.
- Package identity: taken from the produced `.nuspec`. Both spellings of the legacy properties are accepted and only
  cross-checked (SBM5003, decision D10): `SbomGenerationPackageName` and `SbomGenerationPackageVersion` are the names
  that Microsoft.Sbom.Targets actually reads, while the template's `SBOMPackageName` and `SBOMPackageVersion` are
  dead and are the fallback of the cross-check. A project that still sets a dead name, including
  `SBOMPackageSupplier`, gets the warning SBM5011, because those names caused the `1.0.0` and `0.0.0` root versions
  in fleet SBOMs; the texts say what holds for each property, with or without Microsoft.Sbom.Targets (the supplier is
  still the fallback of `SbomMarkSupplier`).
- `SbomMarkSupplier`: defaults to `SbomGenerationPackageSupplier`, then `SBOMPackageSupplier`, then the nuspec
  `authors`; an `Organization:` or `Person:` prefix is removed.
- `SbomMarkAuthor`, `SbomMarkAuthorUrl`, `SbomMarkAuthorEmail`: the BSI SBOM creator. Defaults: the supplier; the
  project URL of the nuspec, then its repository URL; none (decision D22).
- `SbomMarkManufacturerUrl`: the BSI creator of the subject; defaults to the project URL of the nuspec, then its
  repository URL.
- `SbomMarkSubjectKind`: `application` for `PackAsTool` or an executable, otherwise `library`. The pack target passes
  the kind through the internal property `_SbomMarkPackKind` (evaluated in `_SbomMarkPrepare`), which is empty when the
  kind is only the `library` fallback (the marker `_SbomMarkKindIsFallback`), so that the library then decides from the
  nuspec: a nuspec that declares the package type `DotnetTool` makes the subject an `application` (decision D76). The
  packages.config target keeps the fallback, because its subject is a folder.
- `SbomMarkDetectors`: the names of the standard detectors that find the dependencies, separated by semicolons; empty
  (the default) runs every standard detector, which is the behavior without the property. `SbomMarkWriteSettings` passes
  each name as `--detector`, so the setting is part of the settings file and a change regenerates the SBOMs. A name that
  no standard detector has fails the pack with SBM3024. The extension loads no third-party detector (decision D31, PR
  12).
- `SbomMarkPublishedProjects`: the package ids of the projects that are published in the same release, separated by
  semicolons (decision D28); a bundled project with one of these ids keeps its package identity, with the version of
  the package, or with the version of an entry of the form `id=version` (decision D47).
- `SbomMarkTaskAssembly` and `SbomMarkToolPath`: the task assembly and the tool assembly
  (`DemaConsulting.SbomMark.Tool.dll`) that the hook runs. The defaults are the files that the package carries
  (`tasks/netstandard2.0` and `tools/net10.0`); SbomMark's own build sets them to its build outputs (decision D47). Set
  them before the shared targets are imported.
- `SbomMarkTaskHost`: `false`; `true` runs the two tasks in a task host process (`TaskFactory="TaskHostFactory"`), so
  that a reused MSBuild node does not keep the task assembly locked (decision D47).
- Not properties of the project, but passed to the tool by the targets: `NuGetPackageFolders` and `NuGetPackageRoot`
  (the package folders of the NuGet configuration, the only roots that the tool reads package files from) and
  `AssemblyName` (the name of the project's own binary). `SbomMarkTrustAssetsPackageFolders` (default `false`) trusts
  the package folders that `project.assets.json` names as well; without it another folder there is skipped with the
  warning SBM3022.
- `SbomMarkTimestamp`: none by default (decision D7); else NuGet's `DeterministicTimestamp`, then `SOURCE_DATE_EPOCH`.
- `SbomMarkNamespaceBaseUri`: defaults to `SbomGenerationNamespaceBaseUri`, then `https://spdx.org/spdxdocs`; the
  fleet sets a DEMA base (decision D8).
- `SbomMarkRandomIdentity`: `false` (decision D8).
- `SbomMarkIncludeBuildDependencies`: `true` (decision D6). Build-time and development-only components (analyzers,
  SourceLink, build tools) are in the SBOM, classified as build scope; `false` leaves them out.
- `@(SbomMarkExcludePackage)` (decision D75): none; items whose `Include` is the id of a package that is left out of the
  SBOM when it does not ship (letter case ignored; one `Include` may list several ids). A package that ships is kept and
  the tool warns with SBM3052; an id that no package has is ignored, so one list in `Directory.Build.props` is safe for
  many projects. The items apply to a package, an installer and a packages.config project alike.
- `SbomMarkExcludeImplicitPackages`: `true` leaves the implicit framework packages that the SDK adds to the project
  (`NETStandard.Library` and what only it brings, such as `Microsoft.NETCore.Platforms`) out of the SBOM when they do
  not ship, and `false` keeps them (decision D75). Unset, the pack target decides: it is `true` when the project sets
  `NuspecFile` and has no source file, that is, no `Compile` item other than the files that the build generated below
  `BaseIntermediateOutputPath` and `IntermediateOutputPath` (the SDK adds the generated assembly info to a project
  without code, so the plain `@(Compile)` is never empty after a build). The outer build of a multi-targeting project
  has no `Compile` items, so the target `_SbomMarkGetSourceItems` asks the inner project of each target framework. A
  project that sets one of the intermediate paths to an empty value does not exclude it (an empty path would exclude
  every file), so its source still counts. The value is evaluated in
  `_SbomMarkPrepare` and written into the settings file, so a change generates the SBOMs again. The installer and
  packages.config targets use the property only when the project sets it.
- `SbomMarkReportFile`: none; when set, the dependency report is written there during the build, so that the
  documentation build can include it (decision D25).
- `SbomMarkReportDepth`: `1`; `SbomMarkReportGrouping`: `none` (or `license`, `supplier`; a grouped table leaves out
  the grouped-by column, decision D66);
  `SbomMarkReportThirdPartyOnly`: `false`.
- `SbomMarkReportDependencies`: `direct` (or `all`); the report lists direct dependencies only by default.
- `SbomMarkReportIncludeBuildDependencies`: `false`; `true` lists the build-time and development-only components in a
  separate section of the report. It is independent of `SbomMarkIncludeBuildDependencies`, which decides what the SBOM
  holds.
- `SbomMarkReportPurl`: `false`; `true` adds a Purl column to the tables of the report (decision D64).
- `SbomMarkNoticesFile`: none; when set, the third-party notices are written there during the build.
- `SbomMarkNoticesDepth`: `1`; the heading depth of the notices file and of the embedded notices.
- `SbomMarkEmbedNotices`: `false`; `true` embeds the notices into the package as
  `_manifest/notices/THIRD-PARTY-NOTICES.md` (decision D25).
- `SbomMarkConcludeFromDeclared`: `false` (decision D23).
- `SbomMarkSidecarDirectory`: none; byte copies of the embedded SBOMs without the package hash (decision D19).
- `SbomMarkOutputName` (decision D79): none; the pattern of the file names of the sidecar files, passed to the tool as
  `--output-name` (`SbomMarkWriteSettings.OutputName`). The targets pass it only when there is a sidecar folder (the
  tool writes no file otherwise). The same property applies to the installer and project output hooks.
- `@(SbomMarkAssetsFile)`: extra assets files; each must carry `TargetFramework` metadata, and optionally
  `RuntimeIdentifier` (decision D20) and `Bundled="true"` for the restore data of a project whose output the package
  bundles (decision D47). The `project.assets.json` of the project is bound to `$(TargetFrameworks)` or
  `$(TargetFramework)` without a declaration.

- `SbomMarkKeepPackageOnError`: `false`; by default the targets pass `DeletePackageOnFailure` to `SbomMarkTask`, so a
  failed run deletes the package and its symbol package (a signed package stays) with a message, and `true` keeps them
  (decision D51).
- `SbomMarkConformance`: `bsi-tr-03183-2`; the conformance profiles that are evaluated on the generated SBOM, separated
  by semicolons (`ntia-2021`, `cisa-2025`, `bsi-tr-03183-2`), or `none` (decision D22). Each failed rule is one MSBuild
  warning with its `SBM7xxx` code, which does not fail the build unless the project promotes the code with
  `WarningsAsErrors` or `-warnaserror` (`TreatWarningsAsErrors` does not promote conformance findings, decision D49;
  `sbommark check --fail-on` is the gate of a pipeline). An unknown profile name fails the pack with SBM7306.
- `SbomMarkConformanceVerbose` (decision D80): `true`; passed to the tool as `--verbose`, so that the build keeps one
  warning for each finding (without it the tool prints only a summary line for each profile). The default differs from
  the tool's on purpose: `NoWarn`, `WarningsAsErrors` and the analyzer configuration of a project name the code of a
  finding, and a quiet default would change those builds silently. `false` is the quiet build.
- `SbomMarkConformanceFailOn` (decision D80): empty (the tool's `none`, and nothing is passed); `warning` or `error` is
  passed as `--conformance-fail-on`, and a finding at or above the severity fails the pack with the error `SBM7311`
  after the report is written (the package is then deleted like after any failed run, decision D51). The upstream
  warnings `SBM7308` do not count.
- `SbomMarkConformanceReportFile` (decision D80): none; the JSON conformance report. The targets resolve the path
  against the project folder (`NormalizePath`, with no other decision on its text), pass it as `--conformance-report`,
  and list it as an output of the pack, packages.config and installer targets, so that a deleted report regenerates the
  SBOMs. The installer targets share one settings file, so the run for the installer writes the last report.
- `SbomMarkConformanceIncludeExcluded` (decision D54): `false`; the component rules of the profiles skip the components
  that do not ship (the build-only packages that the SBOM records as `scope: excluded`) and one information `SBM7307`
  (a build message, not a warning) gives their count; `true` evaluates every listed component, as a strict reading of
  BSI TR-03183-2 5.2.2 does. It is passed to the tool as `--conformance-include-excluded` in the pack, installer and
  packages.config calls alike.
- `SbomMarkUpstreamConformance` (decision D69): `warn`; what the findings do that only the SBOM of a dependency package
  causes (a component that no other detector produced): `warn` reports each failed rule once as the warning `SBM7308`,
  which `TreatWarningsAsErrors` does not promote (it is a conformance finding), `error` as the error `SBM7309`, which
  fails the pack, and `ignore` as one information `SBM7310`. A finding about the components of the project keeps its
  rule code. It is passed to the tool as `--upstream-conformance` in the pack, installer and packages.config calls
  alike.
- `SbomMarkDecorationFile`: none; the decoration file, relative to the project folder (decision D6), or a list of files
  separated by semicolons that are applied in order, so that a shared toolchain file and a product file combine
  (decision D37). Every file is an input of the incremental build, and an invalid file, or a component id that two files
  declare (SBM4006), fails the pack with its `SBM40xx` code.
- `SbomMarkVariableFile`: none; a JSON file, or a list separated by semicolons, relative to the project folder, that
  gives the `${name}` variables: a flat object of names to strings or a VersionMark capture (its `Versions` map), so
  that the versions of the tools come from the build. A later file wins, and the `SbomMarkDecorationVariables` and the
  items win over the files (decision D37). A file is an input of the incremental build.
- `@(SbomMarkInputSbom)`: none; items that name SBOMs of other tools to merge as evidence (decisions D38 and D43).
  `Include` is the file, relative to the project folder; the `Role` metadata is the role of its root (`contained` by
  default, `subject`, `depends-on`, `static-link`, `dynamic-link` or `build-tool`) and the `Scope` metadata the
  dependency scope of a dependency role. A file is an input of the incremental build, and one that cannot be used fails
  the pack with SBM3041.
- `@(SbomMarkConclude)` (decisions D54 and D55): none; items that record the license that a person concluded for one
  package after reviewing it. `Include` is the package id (letter case ignored); the `Version` metadata is optional (a
  bare version is exactly that version, unlike NuGet; a NuGet version range such as `[18.0.0, 19.0.0)` covers the
  versions inside it; a version or range that the graph does not resolve makes the item stale, the warning SBM3046, and
  it is not applied; without it the item covers every resolved version, so a multi-targeted project needs no
  `TargetFramework` condition, which the outer build does not see); the `Declared` metadata is optional (the SPDX
  expression that the package declared when it was reviewed: the item is applied only while the package still declares
  it, otherwise the warning SBM3049); `License` is the SPDX expression (required; no `LicenseRef-`); `Reason` is what
  was reviewed (required). The task passes the text of the version and of `Declared` on; the range is parsed and matched
  by the library. The conclusion is applied even when it differs from the declared license, with the provenance
  `review`, and it outranks the license URL table and `SbomMarkConcludeFromDeclared` and is outranked by a decoration. A
  package that the graph does not contain is the warning SBM3047 (SBM3046, SBM3047 and SBM3049 are promoted to errors by
  `TreatWarningsAsErrors`, decision D49; the user guide recommends `WarningsNotAsErrors` for `SBM3046;SBM3049` in
  repositories where a bot updates packages, which is not a default), and an invalid item (no license, an invalid
  license, an invalid version range or `Declared`, no reason, overlapping ranges, or the same id and version twice)
  fails the pack with SBM3048 before the engine runs. The items reach the tool through the settings file, which is an
  input of the incremental build, in the pack, installer and packages.config calls alike.
- `@(SbomMarkWaive)` (issue 101, decision D82): none; items that waive one conformance finding of one component and
  record the waiver
  in the SBOMs. `Include` is the component (a package id that names exactly one component, letter case ignored;
  `subject`; the id of a decoration component; or `purl:` and a package URL) and the `Component` metadata replaces it
  when it is set; `Rule` (the code of a component rule, for example `SBM7001`) and `Reason` are required; `ReviewedBy`
  and `Until` (`yyyy-MM-dd`, the last day, compared with the creation time of the SBOM) are optional. The task passes
  the text on as one percent-encoded `--waive` argument per item and the library validates it (SBM4005, SBM4006,
  SBM4009), so an invalid item fails the pack before the engine runs. The items reach the tool through the settings
  file, an input of the incremental build, in the pack, installer and packages.config calls alike. The `waivers` of the
  decoration of a sibling project are not applied (that decoration is read only for the license conclusion of the
  sibling, decision D68), and the tool prints a `waived` line for each waived finding, which MSBuild logs as a message.
  The SBOMs record the waiver as evidence for a reader; a later `sbommark check` of them applies only the waivers that
  it is given itself.
- The licenses of the sibling projects (decision D68) have no property: the pack hook finds them. It evaluates, without
  restoring or building, every project of the restore graph (the projects that the `project.assets.json` of the packaged
  project and every `SbomMarkAssetsFile` list, the project that owns each bound assets file, and the `ProjectReference`
  items of the packaged project) with the target `_SbomMarkProbeProject` of
  `buildCommon/DemaConsulting.SbomMark.MSBuild.ProjectProbe.targets`, injected through the global property
  `CustomAfterMicrosoftCommonTargets` (and `CustomAfterMicrosoftCommonCrossTargetingTargets` for the outer build of a
  multi-targeting project; a file that the project sets itself is imported from the probe file). The target returns the
  package id (else the project name), the project name as alias, `PackageLicenseExpression` and the full path of the
  `PackageLicenseFile` (the `None` or `Content` item with `Pack=true` that packs it, preferably at the package root,
  else a file of that name in the project folder; the first candidate is taken by batching over the items, never by
  joining them into a list that a semicolon in a path would split). The target also returns the decorations of the
  project itself (decision D68, 0.1.6): the metadata `DecorationFile` and `VariableFile` (the existing files that the
  project names in `SbomMarkDecorationFile` and `SbomMarkVariableFile`, as full paths) and `Variables` (the entries of
  `SbomMarkDecorationVariables` and the `SbomMarkDecorationVariable` items as `name=value`), each a semicolon-separated
  list of percent-encoded values whose percent signs are escaped once more (`[MSBuild]::Escape`), because MSBuild gives
  item metadata to a task with the escape sequences resolved; no value is ever split inside. The items go to the task
  parameter `ProjectLicenses`, and the license files, the decorations and the variable files (decoded again for the list
  of inputs) are inputs of the incremental build. A project that cannot be evaluated or declares no license gives no
  item, and the SBOM then states no license for it if it is published in the same release (SBM3004). The sibling need
  not use SbomMark: its properties are read from its project file.
- `SbomMarkDecorationVariables`: none; the `${name}` variables of the decoration file as `name=value` entries separated
  by semicolons. An entry whose value is empty (`name=`, for example from a property that the build leaves unset) is
  skipped, so that the default of the `variables:` section of the decoration file applies; it is skipped in the pack and
  in the probe of the sibling projects alike (decision D76). `@(SbomMarkDecorationVariable)` items give one variable
  each (`Include` is the name, the `Value`
  metadata the value), which is the form for a value that contains a semicolon, and an item with an empty `Value` passes
  the empty value on purpose.

The project output properties (PR 14d, see *Project Output Hook*):

- `SbomMarkPackagesConfigSbom`: on; `false` turns the hook off. `SbomMarkPackagesConfig`: none; names the
  `packages.config` files (a list separated by semicolons, relative to the project folder) instead of the one in the
  project folder, and turns the hook on for a project without one. `SbomMarkPackagesDirectory`: none; the folder of the
  installed packages (`--packages-dir`).
- `SbomMarkPayloadDirectory`: `OutDir`; the folder that is described. `SbomMarkSubjectName`: `TargetName`, then
  `ProjectName`. `SbomMarkSubjectVersion`: `Version`; none is SBM5013. `SbomMarkSubjectKind`: from `ConfigurationType`.
- `SbomMarkSidecarDirectory`: `$(IntDir)sbommark\` for this hook (none for the pack hook); inside the payload is
  SBM5014. `SbomMarkReportFile` and `SbomMarkNoticesFile` work as for the pack hook. `SbomMarkOutputName` (decision D79)
  names the SBOM files; with it the files are not predicted as outputs of the incremental build, and the files that the
  tool reported in the last run (`written.txt`) are the outputs instead.
- `SbomMarkRecordBuildTools`: `false`; records the MSBuild version and the toolset as build-time components.

The installer properties (PR 10, see *WiX Installer Hook*):

- `SbomMarkMsiName` (default `OutputName`) and `SbomMarkMsiVersion` (default `Version`): the name and the version of the
  subject of the installer SBOMs. A missing version is SBM5013.
- `SbomMarkMsiPayloadDirectory`: none; the folder that the installer harvests its files from, for example a publish
  folder. It is the stand-in for the administrative image where none can be made, and the source of the SBOMs that the
  installer carries.
- `SbomMarkMsiInstallSboms`: `false`; `true` also writes SBOMs of the payload before the installer is bound and
  defines `SbomMarkSbomDirectory` for the WiX source, so that the installer carries them.
- `SbomMarkMsiSubjectKind`: `application`. `SbomMarkFormats`, `SbomMarkSupplier`, `SbomMarkAuthor*`,
  `SbomMarkManufacturerUrl`, `SbomMarkTimestamp`, `SbomMarkNamespaceBaseUri`, `SbomMarkRandomIdentity`,
  `SbomMarkIncludeBuildDependencies`, `SbomMarkConcludeFromDeclared`, `SbomMarkConformance`,
  `SbomMarkConformanceIncludeExcluded` and the decoration
  properties apply to installers as they do to packages.
- `SbomMarkMsiAssetsFile` (PR 15, decision D45): none; the `project.assets.json` of the project that the payload was
  published from (relative to the WiX project), whose restore graph is added to the SBOMs next to the MSI and in the
  installer. `SbomMarkMsiAssetsTargetFramework` and `SbomMarkMsiAssetsRuntimeIdentifier`: none; needed only when the
  file has several targets. `SbomMarkMsiPackageFolders`: none; package folders to read in addition to those of NuGet.
  `SbomMarkTrustAssetsPackageFolders` applies as for packages. The file is an input of the incremental build.

The restore graph of a project that is not SDK-style (PR 15, decision D45): `SbomMarkProjectAssets`: on; `false` turns
the automatic use of `ProjectAssetsFile` off. `SbomMarkProjectAssetsFile`: none; another file.
`SbomMarkAssetsTargetFramework`: none; the target of the file when it has several (the native target of a vcxproj is the
only one, and is found).

**Migration** from `Microsoft.Sbom.Targets`: swap the `PackageReference` to `DemaConsulting.SbomMark.MSBuild`, marked
as a development dependency. The legacy property lines may stay; the build log names the dead ones. The user guide
documents the NU1403 hazard of a package that is consumed from a local feed before the SBOMs are embedded (decision D2).

## Dependencies

- **SbomMarkTool**: bundled in the package and run out of process; through it, **SbomMarkCore** is used through its
  public API only, with no `InternalsVisibleTo`. The task assembly itself references no SbomMark assembly.
- **Microsoft.Build.Framework** and **Microsoft.Build.Utilities.Core**: compile-only references; the
  MSBuild host provides them at run time.

## Risk Control Measures

N/A - not a safety-classified software item.

## Data Flow

1. `dotnet pack` builds the project, writes the nuspec and the `.nupkg`, and reaches the end of `Pack`.
2. `SbomMarkGenerate` runs when `SbomMarkEnabled` is `true`, resolves the pack outputs and writes the settings file.
3. `SbomMarkTask` runs the tool once per non-symbol package. The tool generates the SBOMs from the package, the
   assets files and the settings, embeds them and replaces the package atomically, and writes the report and notices
   files that the project asked for.
4. The tool's diagnostics reach the build log as MSBuild warnings and errors with SBM codes.
5. The stamp file is touched, so a repeated pack with unchanged inputs skips the target.

## Design Constraints

- Platform: the task targets `netstandard2.0`, which loads in both the .NET Framework MSBuild of Visual Studio and the
  .NET SDK MSBuild on Windows, Linux, and macOS. Its source uses the Polyfill package for the modern language support
  that `netstandard2.0` lacks (compiled into the task assembly, see *Polyfill* in the OTS design). The bundled tool
  targets `net10.0`; the core library has targeted only `net10.0` and `net11.0` since decision D52.
- Packaging: the task assembly is packed from the build output into `tasks/` (`BuildOutputTargetFolder`) and the tool is
  published and packed by the `PackSbomMarkTool` target, without the four assemblies of the schema engine and without
  the `*.deps.json` of the tool (see the package layout above and decision D81). The package has a `.snupkg` with the
  portable symbols of
  the task assembly, the tool and the core library, at the paths of their assemblies (`PackSymbols` target); they are
  kept out of the `.nupkg`.
- Failure safety: a failed or cancelled build never corrupts a package. `Cancel()` ends the tool process, and the
  tool's temporary-file cleanup keeps the original package intact (decision D19).
- Determinism: the settings file carries the environment values, so a change of `SOURCE_DATE_EPOCH` or
  `DeterministicTimestamp` regenerates the SBOMs.
