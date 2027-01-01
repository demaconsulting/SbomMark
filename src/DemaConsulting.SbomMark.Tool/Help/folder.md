---
title: SBOMs of a folder
summary: Write the SBOMs of a folder or zip, with its license, purl and home page.
aliases:
  - publish
  - zip
tags:
  - tutorial
order: 3
see-also:
  - generate
  - msi
  - command-line
examples:
  - name: subject
    kind: snippet
    language: shell
    save-as: generate-folder-subject.sh
    description: Describe a product that ships as a folder or a zip, for two target frameworks.
    content: |
      {{tool}} generate --folder publish --subject-name DotnetToolWrapper --subject-version 1.0.0 \
        --supplier "DEMA Consulting" --subject-license MIT \
        --subject-purl pkg:github/demaconsulting/dotnettoolwrapper@1.0.0 \
        --subject-url https://github.com/demaconsulting/DotnetToolWrapper \
        --assets "obj/project.assets.json;tfm=net8.0,net10.0" --output sbom
  - name: framework-runtime
    kind: snippet
    language: shell
    save-as: generate-folder-framework.sh
    description: Give the target frameworks and the runtime identifier to the assets file with separate options.
    content: |
      {{tool}} generate --folder publish --subject-name MyApp --subject-version 1.2.3 \
        --assets obj/project.assets.json --framework net8.0,net10.0 --runtime win-x64 --output sbom
  - name: framework-without-assets
    kind: command
    language: shell
    description: Name a framework without an assets file, which is an error. Exits 1.
    content: '{{tool}} generate --folder missing --subject-name MyApp --subject-version 1.2.3 --framework net10.0'
    exit: 1
    expect: '--framework requires --assets'
  - name: output-name
    kind: snippet
    language: shell
    save-as: generate-folder-output-name.sh
    description: Name the files after the subject, the version and the runtime identifier, for a release script.
    content: |
      {{tool}} generate --folder publish --subject-name MyApp --subject-version 1.2.3 \
        --assets obj/project.assets.json --runtime win-x64 \
        --output-name "{subject}-{version}-{rid}.{format}" --output sbom
  - name: output-name-path
    kind: command
    language: shell
    description: Give a path instead of a file name, which is an error. Exits 1.
    content: '{{tool}} generate --folder missing --subject-name MyApp --subject-version 1.2.3 --output-name "a/{subject}.{format}"'
    exit: 1
    expect: 'has a path separator'
---
`{{tool}} generate --folder <dir>` describes a folder of files instead of a package, such as the output of
`dotnet publish`, or the unpacked zip of a product with no nuspec. `--subject-name` and `--subject-version` name the
subject, and the files are named `<name>.<version>.cdx.json` and `.spdx.json`. Every file is hashed, and the
components come from its `*.deps.json` files, which record no license or supplier.

**Subject.** A folder has no nuspec, so describe its subject with options ([[#subject]]), not a decoration file:
`--supplier`, `--subject-license <SPDX expression>` (the declared and concluded license; no `SBM3010`),
`--subject-purl <purl>` (instead of `pkg:generic`, the identity of the subject) and `--subject-url <url>` (the home
page; also the manufacturer and author URL unless `--manufacturer-url` and `--author-url` are given). They apply to
`--folder` and `--msi`, never `--nupkg`. A decoration override of the license wins over `--subject-license`, with no
message; state `license` and `concluded-license` both. An invalid value is `SBM3051`. Without them the SBOM is
unchanged. With a supplier and its dependencies the SBOM passes `check --profile ntia-2021`.

**Restore graph.** `--assets <file>` adds the packages of the project that the folder was published from, with their
licenses; a single-file publish needs it for its dependencies (`SBM3043`). A project for several frameworks has one
target for each in its `project.assets.json`: name them in one value, `"obj/project.assets.json;tfm=net8.0,net10.0"`, or
repeat `--assets` once for each framework; the SBOM lists the packages of every named target. Several targets without
`tfm=` are `SBM3002`. `--framework net8.0,net10.0` and `--runtime <rid>` are the same information as separate options
([[#framework-runtime]]): they apply to every `--assets` value and replace `tfm=` and `rid=` (use one form; both
together are an error, and so is either option without `--assets`).

**File names.** `--output-name <pattern>` names the SBOM files instead of `<name>.<version>.<extension>`
([[#output-name]]). The fields are `{subject}`, `{version}`, `{rid}` (from `--runtime`, or the `rid=` of an `--assets`
value; without one it is an error) and `{format}` (`cdx.json` or `spdx.json`). Other text is kept, so a name without
fields is a literal one. Two formats need `{format}` in the name; with `--format cyclonedx` or `spdx` a literal name
works. Values that hold a path separator get `_`. The name must be a file name: empty, rooted, with `/` or `\`, exactly
`.` or `..`, or with a character that a file name cannot hold, is an error ([[#output-name-path]]); `a..b.json` is fine.
A file that would land outside `--output` (a link that leads out) is refused too. It applies to `--output`, also
for a package or an installer.

`--embed`, `--expected-name` and `--expected-version` do not apply to a folder. See the topic `generate` for the rest.
