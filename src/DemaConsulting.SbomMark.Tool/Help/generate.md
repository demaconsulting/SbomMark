---
title: Generate SBOMs
summary: Write or embed the CycloneDX and SPDX SBOMs of a .nupkg package.
aliases:
  - sbom
  - nupkg
tags:
  - tutorial
order: 2
see-also:
  - msi
  - report
  - verify
  - extract
  - command-line
examples:
  - name: nupkg
    kind: snippet
    language: shell
    save-as: generate-nupkg.sh
    description: Write both SBOMs of a package into a folder.
    content: |
      {{tool}} generate --nupkg My.Lib.1.0.0.nupkg --output sbom \
        --assets "obj/project.assets.json;tfm=net10.0"
  - name: formats
    kind: snippet
    language: shell
    save-as: generate-spdx.sh
    description: Write only the SPDX SBOM, with a fixed time stamp.
    content: |
      {{tool}} generate --nupkg My.Lib.1.0.0.nupkg --format spdx \
        --assets "obj/project.assets.json;tfm=net10.0" \
        --timestamp 2026-01-01T00:00:00Z
  - name: decoration
    kind: snippet
    language: shell
    save-as: generate-decoration.sh
    description: Add a bundled third-party binary that is declared in a decoration file.
    content: |
      {{tool}} generate --nupkg My.Tool.1.0.0.nupkg --output sbom \
        --assets "obj/project.assets.json;tfm=net10.0" \
        --decoration pandoc.decoration.yaml --variable pandoc-version=3.9
  - name: embed
    kind: snippet
    language: shell
    save-as: generate-embed.sh
    description: Embed both SBOMs and the notices into the package, and write the dependency report.
    content: |
      {{tool}} generate --nupkg My.Lib.1.0.0.nupkg --embed --embed-notices \
        --assets "obj/project.assets.json;tfm=net10.0" \
        --report-file docs/dependencies.md
  - name: folder
    kind: snippet
    language: shell
    save-as: generate-folder.sh
    description: Write the SBOMs of a publish folder, whose packages come from its deps.json files.
    content: |
      dotnet publish -c Release -o publish
      {{tool}} generate --folder publish --subject-name MyApp --subject-version 1.2.3 \
        --supplier "My Company" --output sbom
  - name: firmware
    kind: snippet
    language: shell
    save-as: generate-firmware.sh
    description: Write the SBOMs of a firmware package that was packed by hand, from the packages.config of its project.
    content: |
      nuget pack Firmware.nuspec -Version 1.4.0
      {{tool}} generate --nupkg Firmware.1.4.0.nupkg --kind firmware --supplier "My Company" \
        --packages-config firmware/packages.config --output sbom
  - name: packages-folder
    kind: snippet
    language: shell
    save-as: generate-packages-folder.sh
    description: Write the SBOMs of a build output folder from the packages that its project restored.
    content: |
      {{tool}} generate --folder Release/Exe --subject-name Firmware --subject-version 1.4.0 \
        --kind firmware --supplier "My Company" --packages-config packages.config \
        --packages-dir ../packages --output sbom
  - name: msbuild-format
    kind: command
    language: shell
    description: Print a diagnostic in the MSBuild canonical format. Exits 1.
    content: '{{tool}} generate --msbuild-diagnostics --nupkg missing.nupkg --assets "missing.json;tfm=net10.0"'
    exit: 1
    expect: 'SbomMark : error SBM'
---
`{{tool}} generate` writes the SBOMs of a package that was already
built, from the package itself, the `project.assets.json` of its
project, and the local NuGet package folders. It needs no network.
[[#nupkg]] shows the common call.

**Inputs.** `--nupkg <file>` names the package. Each `--assets` value
binds a `project.assets.json` to the target frameworks the package is
built for: `<file>;tfm=<tfm>[,<tfm>][;rid=<rid>]`. Repeat the option for
more files. Quote the value, because `;` ends a shell command. A value
without `tfm=` is an error that the tool reports with its code.

**Output.** `--output <folder>` (default: the current folder) receives
`<package>.cdx.json` and `<package>.spdx.json`. `--format cyclonedx`,
`spdx`, or `all` (default) chooses which are written, as [[#formats]]
shows. The same inputs and the same time stamp give identical files.

**Embedding.** `--embed` embeds the SBOMs into the package instead of writing files, as [[#embed]] shows, and
`--embed-notices` adds the third-party notices. The package is replaced atomically; a signed package is refused, so
embed before you sign. `--output` still writes byte copies of the embedded SBOMs. `--report-file` and `--notices-file`
write the dependency report and the notices of the package, with `--report-group`, `--report-dependencies`,
`--report-third-party-only`, `--report-build-dependencies`, `--depth` (the report) and `--notices-depth`.

**Folders.** `--folder <dir>` describes a folder of files instead of a package, such as the output of `dotnet publish`
([[#folder]]); `--subject-name` and `--subject-version` name its subject, and the output files are named
`<name>.<version>.cdx.json` and `.spdx.json`. Every file is hashed, and the components come from the `*.deps.json` files
in it: packages, project references as first-party components, and each file attributed to its component. A deps file
records no license or supplier, so add them with `--decoration`. `--embed` and the options of a package (`--assets`,
`--expected-name`, `--expected-version`, `--published-project`, `--package-folder`) do not apply to a folder,
and `--nupkg` and `--folder` cannot be combined.

**Package lists.** `--packages-config <file>` (repeatable) names the `packages.config` of the project that built the
subject, for a package ([[#firmware]]), a folder ([[#packages-folder]]) and an installer alike. Its entries are the
direct dependencies (only those with `userInstalled="true"` when the file has any), and the dependencies of the packages
come from their nuspec files in the folder that the restore filled: `--packages-dir <folder>` names it, otherwise the
tool looks at the `repositoryPath` of `nuget.config`, the `packages` folder of the solution, and the folders beside the
file, inside the repository only. A package folder is `<id>.<version>` or `<id>` (what `nuget install -x` leaves). A
package that was not installed is reported (`SBM3003`) and recorded without a version. Packages with static libraries
are recorded as statically linked, packages with only headers as embedded source, and `sbommark:linkageBasis` says that
this was inferred from the package content (`SBM3039`).

**Installers.** `--msi <file>` describes a Windows Installer package from its administrative image; see the topic `msi`.

**Subject.** `--kind` (library, application, framework, container, file,
or other), `--supplier`, `--author`, `--author-url`, `--author-email`,
and `--manufacturer-url` describe the package. Without them the tool
takes the values from the nuspec of the package.

**Dependencies.** `--published-project <id>` (repeatable) names projects that are published as packages in the same
release. `--build-dependencies include|exclude` (default `include`) records or leaves out build-time and
development-only packages. `--conclude-from-declared` copies the declared license of a third-party package to its
concluded license. `--assembly-name <name>` (repeatable) names an output assembly that is not the package id (no
`SBM3016`). `--detector <name>` (repeatable) restricts the detectors to `project-assets`, `packages-config`, `nuspec`
and `embedded-sbom`; those with evidence run by default, so `nuspec` replaces `project-assets` without `--assets`, an
unknown name is `SBM3024`, and a name that cannot apply (a package detector for a folder) is ignored with `SBM3028`.

**Package folders.** Package files are read only from `--package-folder
<folder>` (repeatable; MSBuild passes them), `NUGET_PACKAGES` and
`~/.nuget/packages`. A folder that only `project.assets.json` names is
skipped with `SBM3021`; `--trust-assets-package-folders` trusts it.

**Decoration.** `--decoration <file>` applies a decoration file to the
generated document, to add what the build cannot know, such as a bundled
third-party binary or a license conclusion.
`--variable <name>=<value>` (repeatable) gives the `${name}` variables of
the file. [[#decoration]] shows a call. An invalid file is reported with
its `SBM40xx` code.

**Conformance.** `--conformance <profiles>|none` names the profiles that are
evaluated on the generated SBOM, separated by `;` or `,` (default
`bsi-tr-03183-2`). Each failed rule is printed as one warning with the number
of affected components; `none` prints no conformance warning.

**Identity.** `--timestamp` sets the creation time, and
`--deterministic-timestamp` takes the value of NuGet's
`DeterministicTimestamp` when `--timestamp` is not given.
`--namespace-base <uri>` sets the base of the SPDX namespace, and
`--random-identity` uses random identifiers.

**Diagnostics.** Every finding has a code, such as `SBM3016`, and a
severity. The tool prints one line per finding and exits 1 when there is
an error. `--msbuild-diagnostics` prints the lines as
`SbomMark : <severity> <code>: <message>`, which MSBuild logs with their
codes; see [[#msbuild-format]].
