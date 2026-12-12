---
title: SBOMs from a packages.config
summary: Describe a package, folder or installer from a packages.config.
aliases:
  - firmware
  - native
tags:
  - tutorial
order: 3
see-also:
  - generate
  - msi
  - command-line
examples:
  - name: firmware
    kind: snippet
    language: shell
    save-as: generate-firmware.sh
    description: Write the SBOMs of a firmware package that was packed by hand, from the packages.config of its project.
    content: |
      nuget pack Firmware.nuspec -Version 1.4.0
      {{tool}} generate --nupkg Firmware.1.4.0.nupkg --kind firmware --supplier "My Company" \
        --packages-config firmware/packages.config --output sbom
  - name: folder
    kind: snippet
    language: shell
    save-as: generate-packages-folder.sh
    description: Write the SBOMs of a build output folder from the packages that its project restored.
    content: |
      {{tool}} generate --folder Release/Exe --subject-name Firmware --subject-version 1.4.0 \
        --kind firmware --supplier "My Company" --packages-config packages.config \
        --packages-dir ../packages --output sbom
  - name: msi
    kind: snippet
    language: shell
    save-as: generate-packages-msi.sh
    description: Write the SBOMs of an installer whose native part has a packages.config (Windows).
    content: |
      {{tool}} generate --msi bin/Release/My.Tool.msi --subject-name My.Tool --subject-version 1.2.3 \
        --packages-config src/Native/packages.config --supplier "My Company" --output bin/Release
---
A firmware application is often shipped as a content package that has no dependencies in its nuspec; its libraries
are linked into the images at build time, and the project that built it lists them in a `packages.config`.
`--packages-config <file>` (repeatable) names that file for a package ([[#firmware]]), a folder ([[#folder]]) or an
installer ([[#msi]]); nothing is discovered. Every listed entry is a direct dependency (only those with
`userInstalled="true"` when the file has any), and the dependencies of the packages come from their nuspec files in the
folder that the restore filled, also for packages that are installed but not listed.

**Packages folder.** `--packages-dir <folder>` names it. Otherwise the tool looks at the `repositoryPath` of the nearest
`nuget.config`, the `packages` folder of the solution, and the folders beside the file, inside the repository only
(`SBM3040` says which one it used). A package is in `<id>.<version>` or in `<id>` (what `nuget install -x` leaves).
A package that is missing is `SBM3003`: it stays a component with the listed version (normalized), without package
content or dependencies, and its completeness is unknown. A dependency that no folder holds is a component without a
version, with its range.

**Linkage.** Packages with static libraries below `lib/native` are recorded as statically linked, packages with only
headers as embedded source, and a native shared library that equals a file of the output as dynamic. SPDX writes
`STATIC_LINK` and `DYNAMIC_LINK`; `sbommark:linkageBasis` says that the claim was inferred from the content (`SBM3039`).
The SBOMs that the packages carry are merged beneath them, and the build tools are declared in a decoration.
