---
title: Verify a package against its SBOM
summary: Check that the SBOMs embedded in a package still describe its files.
aliases:
  - verification
  - tamper
tags:
  - reference
order: 5
see-also:
  - generate
  - extract
  - command-line
examples:
  - name: no-input
    kind: command
    language: shell
    description: The command needs one input. Without it the tool exits 1.
    content: '{{tool}} verify'
    exit: 1
    expect: 'verify requires one input'
  - name: verify
    kind: snippet
    language: shell
    save-as: verify.sh
    description: Verify a package against its embedded SBOMs, as a release pipeline step.
    content: '{{tool}} verify My.Lib.1.0.0.nupkg'
  - name: sidecar
    kind: snippet
    language: shell
    save-as: verify-sidecar.sh
    description: Verify a package against a standalone SBOM file instead of the embedded SBOMs.
    content: '{{tool}} verify My.Lib.1.0.0.nupkg --sbom release/My.Lib.1.0.0.cdx.json'
---
`{{tool}} verify <nupkg>` checks that the SBOMs embedded in a package still describe the package. It compares every
payload file of the package with the files that the SBOM lists, by SHA-1, SHA-256 and SHA-512, and reports every
difference as an error with its code, so a consumer or a release pipeline can use it as the vendor hash list
verification: [[#verify]] shows the call.

| Code | Finding |
| --- | --- |
| `SBM6001` | The package embeds no SBOM. |
| `SBM6002` | The hash of a file does not match the SBOM. |
| `SBM6003` | The package contains files that the SBOM does not list. |
| `SBM6004` | The SBOM lists files that the package does not contain. |
| `SBM6005` | The embedded CycloneDX and SPDX SBOMs disagree. |

Each finding names the number of files and up to five of them. The payload is every entry of the package except the
OPC parts, the signature and `_manifest/**`, so a signed package verifies like any other. The exit code is 0 when
nothing differs and 1 on any error ([[#no-input]]).

`--sbom <file>` checks the payload against that SBOM file, for example a sidecar from [[extract]], instead of the
embedded SBOMs ([[#sidecar]]). The package is never modified.
