---
title: SBOMs of an installer
summary: Write the SBOMs of an MSI from the bytes that it installs.
aliases:
  - installer
  - wix
tags:
  - tutorial
order: 3
see-also:
  - generate
  - command-line
examples:
  - name: msi
    kind: snippet
    language: shell
    save-as: generate-msi.sh
    description: Write the SBOMs of an installer next to it, from its administrative image (Windows).
    content: |
      {{tool}} generate --msi bin/Release/MyApp.msi --subject-name MyApp --subject-version 1.2.3 \
        --supplier "My Company" --output bin/Release
  - name: payload
    kind: snippet
    language: shell
    save-as: generate-msi-payload.sh
    description: Describe the payload before the installer is built, for SBOMs that the installer carries itself.
    content: |
      {{tool}} generate --folder publish --msi-payload --subject-name MyApp --subject-version 1.2.3 \
        --supplier "My Company" --output obj/sboms
---
`{{tool}} generate --msi <file>` describes a Windows Installer package ([[#msi]]). It makes the administrative image of
the installer with `msiexec /a`, which extracts the files without a user interface and installs nothing on the
machine, and hashes those files, so the hashes are those of the bytes that the installer installs. It is not a
sandbox: custom actions of the administrative sequence of an MSI run with your rights, so use it only on an installer
that you built or trust. `--subject-name` and
`--subject-version` name the subject; the output files are named after the installer, `<installer>.cdx.json` and
`.spdx.json`, and the file paths are those of the image. The deps files in the image give the components, the runtime
packs of a self-contained application among them. `--assets <file>` adds the restore graph of the project that the
installer packages (its `obj/project.assets.json`), as it does for a folder, and the MSBuild property
`SbomMarkMsiAssetsFile` passes it from a WiX project. `--subject-license`, `--subject-purl` and `--subject-url` give the
subject its license, package URL and home page, as they do for a folder (topic `folder`).

Only Windows can make the image. When it cannot, `--fallback-folder <dir>` names the payload folder that the installer
was built from, and the tool describes it instead; the SBOM then says that its hashes are fallback evidence (`SBM3022`).
`--folder <dir> --msi-payload` ([[#payload]]) describes a payload before the installer is built, for the SBOMs that the
installer carries itself (`SBM3023`).
