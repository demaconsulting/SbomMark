---
title: Vendored code, toolchains and variables
summary: Merge the SBOM of vendored code and declare shared toolchain files once.
aliases:
  - vendored
  - toolchain
tags:
  - tutorial
order: 4
see-also:
  - generate
  - packages-config
  - command-line
examples:
  - name: vendored
    kind: snippet
    language: shell
    save-as: generate-vendored.sh
    description: Merge the SBOM that sits next to vendored code; its root becomes a component of the package.
    content: |
      {{tool}} generate --nupkg Contoso.Platform.arm.2.0.0.nupkg --embed --embed-notices \
        --input-sbom "thirdparty/vendor-sdk/manifest.spdx.json;role=contained"
  - name: toolchain
    kind: snippet
    language: shell
    save-as: generate-toolchain.sh
    description: Declare the toolchain once in shared files; the versions come from a VersionMark capture.
    content: |
      versionmark --capture --job-id build --output versions.json
      {{tool}} generate --nupkg Contoso.Firmware.App.1.4.0.nupkg --embed \
        --decoration build-tools/arm-compiler.yaml --decoration build-tools/nuget.yaml \
        --variable-file versions.json
  - name: repackaged
    kind: snippet
    language: shell
    save-as: generate-repackaged.sh
    description: Merge the SBOM that another generator wrote for this very package.
    content: |
      {{tool}} generate --nupkg Contoso.RepackagedTool.3.1.0.nupkg \
        --input-sbom "upstream/tool.spdx.json;role=subject"
---
`--input-sbom <file>[;role=<role>][;scope=<scope>]` (repeatable; quote the value, because `;` ends a shell command)
merges an SBOM that another tool wrote, for `--nupkg`, `--folder` and `--msi`. The role says what the root of that
document is: `contained` (the default: vendored code that the subject contains, with its tree, as [[#vendored]]
shows), `subject` (another SBOM of this very artifact, as [[#repackaged]] shows), `depends-on`, `static-link`,
`dynamic-link` (a dependency with the linkage `declared`) or `build-tool` (scope `build`). `scope=runtime`,
`development` or `build` applies to a dependency role. Only the named file is read, with a size limit; nothing is
discovered. The merge follows the rules of the SBOMs that packages carry: components unify by package URL, what the
build knows wins, declared licenses come in and concluded ones do not, build-only parts stay out, and each component
records `sbommark:sourceSbom`. The role defines the root, so the tool cannot check that the file matches. A file that
cannot be used is `SBM3041`, and `SBM3042` says what was merged.

**Toolchains.** A build tool is not a dependency that any file lists, so a product declares its own. Put the facts of
a toolchain (name, supplier, license) in a decoration file that several products share, with `${name}` for the
version, and repeat `--decoration` for the shared and the product files ([[#toolchain]]): they apply in order, and a
component `id` that two files declare is `SBM4006`. `--variable-file <json>` reads the variables from a flat object of
names to strings or from the `Versions` map of a `versionmark --capture` file, so the versions are never typed; a
later file wins over an earlier one and `--variable name=value` wins over all. The tool never runs a compiler to find
its version.

**Linkage.** The decoration key `linkage` (`static`, `dynamic`, `embedded-source` or `none`) on a component or an
override states how a component is linked, with the basis `declared`; `none` removes a linkage that was inferred.

**Reviewed licenses.** `--conclude-license "id=<id>[&version=<v>][&declared=<spdx>]&license=<spdx>&reason=<text>"`
(repeatable) records the license that a person concluded for one package after reviewing it, with the provenance
`review` and the reason. Percent-encode every value (`;`, `&`, `=` and `%` in a reason become `%3B`, `%26`, `%3D` and
`%25`) and quote the argument, because `&` ends a shell command. The package id ignores letter case; without `version=`
it covers every resolved version. `version=` is a version or a NuGet range (`[1.0.0, 2.0.0)`, `[1.0,)`, `(,2.0]`,
`[1.2.3]`); a bare `1.2.3` means exactly that version, not "or higher" as in NuGet. `declared=` is the license that the
package declared when it was reviewed: the conclusion applies only while the package still declares it, otherwise
`SBM3049`. The license is applied even when it differs from the declared one. A `concluded-license` of a decoration
outranks it, and it outranks the license URL table and `--conclude-from-declared`. A version or range that the graph
does not resolve is `SBM3046` (not applied), a package that is not in it `SBM3047`, and a missing reason, an invalid
license, version or range, a `LicenseRef-` or a repeated package id and version `SBM3048` (an error).
