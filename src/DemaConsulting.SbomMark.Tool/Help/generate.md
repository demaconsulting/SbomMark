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
  - input-sbom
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
  - name: msbuild-format
    kind: command
    language: shell
    description: Print a diagnostic in the MSBuild canonical format. Exits 1.
    content: '{{tool}} generate --msbuild-diagnostics --nupkg missing.nupkg --assets "missing.json;tfm=net10.0"'
    exit: 1
    expect: 'SbomMark : error SBM'
---
`{{tool}} generate` writes the SBOMs of a package that was already
built, from the package itself, its `project.assets.json`, and the local NuGet package folders.
[[#nupkg]] shows the common call.

**Inputs.** `--nupkg <file>` names the package. Each `--assets` value
binds a `project.assets.json` to the target frameworks the package is
built for: `<file>;tfm=<tfm>[,<tfm>][;rid=<rid>][;bundled]`. Repeat the option for more files and quote the value
(`;` ends a shell command). `--framework <tfm>[,<tfm>]` and `--runtime <rid>` replace the `tfm=` and `rid=` parts (topic
`folder`); use one form.

**Output.** `--output <folder>` (default: the current folder) receives
`<package>.cdx.json` and `<package>.spdx.json`. `--format cyclonedx`,
`spdx`, or `all` (default) chooses which are written. `--output-name <pattern>` names the files (topic `folder`).
The same inputs and time stamp give identical files.

**Embedding.** `--embed` embeds the SBOMs into the package instead of writing files ([[#embed]]), and `--embed-notices`
adds the third-party notices. A signed package is refused: embed before you sign. `--report-file` and `--notices-file`
write the dependency report and the notices, with the `--report-*` options
`group`, `dependencies`, `third-party-only`, `build-dependencies` and `purl`, `--depth` (the report) and
`--notices-depth`.

**Folders.** `--folder <dir>` describes a folder of files instead of a package, such as the output of `dotnet publish`
([[#folder]]); `--subject-name` and `--subject-version` name its subject, and the output files are named
`<name>.<version>.cdx.json` and `.spdx.json`. The components come from its `*.deps.json` files,
which record no license or supplier (the topic `folder` sets the subject). `--assets <file>` adds the restore graph of
its project (`SBM3043`).
`--embed`, `--expected-name` and `--expected-version` do not apply to a folder.

**Installers.** `--msi <file>` describes a Windows Installer package (topic `msi`).

**Subject.** `--kind` (library, application, framework, container, file, or other), `--supplier`, `--author`,
`--author-url`, `--author-email` and `--manufacturer-url` describe the package; the nuspec gives the defaults
(`DotnetTool` package: application).

**Dependencies.** `--published-project <id>[=<version>]` (repeatable) names the projects published in the same
release. `--build-dependencies include|exclude` (default `include`) records or leaves out build-time and
development-only packages. `--exclude-package <id>` (repeatable) and `--exclude-implicit-packages` leave out
packages that do not ship. `--conclude-from-declared` copies the declared license of a third-party package to its
concluded license. Reviewed: `--conclude-license`, `declared=` (`input-sbom`).
`--project-license "name=<id>[&alias=<name>]&license=<spdx>"` (or `file=<path>`; repeatable, percent-encoded) states the
license of a project of the build that is published in the release (else `SBM3004`); add `&decoration=<path>` for its
own `concluded-license`.
`--assembly-name <name>` (repeatable) names an output assembly that is not the package id. `--detector <name>`
(repeatable) restricts the detectors to `project-assets`, `packages-config`, `nuspec` and `embedded-sbom`; an unknown
name is `SBM3024`.

**Package folders.** Package files are read only from `--package-folder <folder>` (repeatable),
`NUGET_PACKAGES` and `~/.nuget/packages`. A folder that only `project.assets.json` names is skipped (`SBM3021`);
`--trust-assets-package-folders` trusts it.

**Decoration.** `--decoration <file>` (repeatable) adds what the build cannot know, such as a bundled binary;
`hashes: { sha512-file: <path> }` hashes a file; `license-text-file` and `copyright-file` read package files.
`--variable <name>=<value>` and `--variable-file <json>` (both repeatable) give its `${name}` variables; [[#decoration]]
shows a call. `--input-sbom <file>[;role=<role>][;scope=<scope>]` merges another tool's SBOM (topic `input-sbom`).

**Conformance.** `--conformance <profiles>|none` evaluates profiles on the generated SBOM, separated by `;` or `,`
(default `bsi-tr-03183-2`); each failed rule is one warning.
Components that do not ship are skipped (`SBM7307`; `--conformance-include-excluded` evaluates them).
`--upstream-conformance warn|error|ignore`: the gate of upstream findings (see `check`).

**Identity.** `--timestamp` sets the creation time; `--deterministic-timestamp` takes NuGet's `DeterministicTimestamp`
when `--timestamp` is not given. `--namespace-base <uri>` sets the SPDX namespace base, `--random-identity` uses random
ids.

**Diagnostics.** Every finding has a code and a severity; an error exits 1. `--msbuild-diagnostics`
prints `SbomMark : <severity> <code>: <message>`.
