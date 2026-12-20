---
title: Extract SBOMs from a package
summary: Write the SBOMs of a final package as files that carry its hash.
aliases:
  - sidecar
  - sidecars
tags:
  - reference
order: 6
see-also:
  - generate
  - verify
  - command-line
examples:
  - name: no-output
    kind: command
    language: shell
    description: The command needs an output folder. Without it the tool exits 1.
    content: '{{tool}} extract My.Lib.1.0.0.nupkg'
    exit: 1
    expect: 'extract requires --output'
  - name: invalid-base
    kind: command
    language: shell
    description: A namespace base that is not an absolute http or https URI is an error, and no file is written.
    content: '{{tool}} extract My.Lib.1.0.0.nupkg --output release --namespace-base ftp://example.com/sbom'
    exit: 1
    expect: 'SBM3011'
  - name: extract
    kind: snippet
    language: shell
    save-as: extract.sh
    description: Sign the package, write its SBOM files for the release, and an SPDX file under another base.
    content: |
      dotnet nuget sign My.Lib.1.0.0.nupkg --certificate-path cert.pfx
      {{tool}} extract My.Lib.1.0.0.nupkg --output release
      {{tool}} extract My.Lib.1.0.0.nupkg --output site --format spdx --namespace-base https://example.com/sbom
---
`{{tool}} extract <nupkg> --output <folder>` writes the SBOMs that a package embeds as standalone files, named like the
package (`My.Lib.1.0.0.cdx.json` and `My.Lib.1.0.0.spdx.json`), and adds the SHA-512 of the package as the hash of its
subject. That is the hash of the deployable component that BSI TR-03183-2 asks for and that an embedded SBOM cannot
contain. [[#extract]] shows the call, after signing.

Each file is a revision of the embedded SBOM: a CycloneDX file keeps its serial number and increments its version, and
an SPDX file gets a new namespace under the namespace base of the embedded SBOM (its namespace without the last path
segment), so a package built with `generate --namespace-base` or `SbomMarkNamespaceBaseUri` keeps that base. An embedded
namespace without a valid http or https base gives the default base `https://spdx.org/spdxdocs`.
`--namespace-base <uri>` sets the base of the SPDX file instead, for example the address of the release assets; it has
the name and the rule of `generate --namespace-base` (an absolute http or https URI without a query or a fragment), an
empty value keeps the base of the embedded SBOM, and it does not change a CycloneDX file. An invalid base is an error
(`SBM3011`), checked before the package is read, so no file is written ([[#invalid-base]]). `--format cyclonedx`, `spdx`
or `all` (default) chooses the files. A requested format that the package does not embed is an error (`SBM6001`), and no
file is written. The package is only read, so run the command after signing and the hash is that of the signed package
([[#no-output]] shows the error without a folder).
