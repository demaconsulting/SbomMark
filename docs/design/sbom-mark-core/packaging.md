## Packaging

![Packaging Structure](PackagingView.svg)

### Overview

The `Packaging` subsystem moves SBOMs in and out of NuGet packages. It embeds the CycloneDX and SPDX documents of a
package into the package itself, verifies that an embedded SBOM still describes the package payload, and extracts the
embedded SBOMs as sidecar files, optionally adding the hash of the final artifact. It is the part of SbomMarkCore that
changes a user's build output, so its main design concern is that a failure, a cancellation or a second writer can
never damage a package.

The subsystem holds three units: `NupkgEmbedder`, `NupkgVerifier` and `NupkgExtractor`, each with its own design file
(see *NupkgEmbedder*, *NupkgVerifier* and *NupkgExtractor*). The public static entry point, `NupkgSbom`, belongs to the
Api subsystem (see *NupkgSbom Design*) and forwards to these units. This document covers the library side. The MSBuild
target, the `ToolTask` and the command-line commands that call the subsystem are covered by *SbomMarkMsbuild* and
*SbomMarkTool* design documents.

The subsystem implements decisions D1 (manifest paths), D2 (the pack hook, library side) and D19 (artifact lifecycle),
and the zip entry part of D7 (determinism).

### Interfaces

**NupkgSbom.Embed**: Embeds SBOMs into a package.

- *Type*: In-process .NET static method of the public API (PR 6).
- *Role*: Provider.
- *Contract*: Accepts the package path, an `SbomDocument` and an `SbomEmbedOptions` (the `SbomFormat` values to write,
  optionally `SbomNoticesOptions` to also embed the third-party notices, decision D25, and the cancellation token).
  Writes the document in each format, and the notices, as owned entries, replacing the previous owned entries, and
  returns the diagnostics. The replacement is atomic (see *Atomic embed*).
- *Constraints*: Reports SBM5006 (foreign `_manifest/` entries kept), SBM5007 (signed package, an error), SBM5009
  (package in use, an error) and SBM5010 (stale temporary file removed, information). On any error the original
  package is unchanged.

**NupkgSbom.ReadEmbedded**: Reads the embedded SBOM of a package.

- *Type*: In-process .NET static method of the public API (PR 9).
- *Role*: Provider.
- *Contract*: Returns the embedded SBOM as an `SbomDocument`: the CycloneDX SBOM, else the SPDX SBOM, else another SBOM
  of the `_manifest/` folder (for example the manifest of Microsoft's tooling); `null` when the package has none.
- *Constraints*: Does not modify the package. A missing package or a file that is not a zip archive is SBM3007, and an
  invalid SBOM is SBM1002 to SBM1004 with the entry name as the location.

**NupkgSbom.Verify**: Checks an embedded SBOM against the package payload.

- *Type*: In-process .NET static method of the public API (PR 9), with an overload that takes the `SbomDocument` to
  check against instead of the embedded SBOMs.
- *Role*: Provider.
- *Contract*: Returns the diagnostics SBM6001 to SBM6005 (see *Verification*); no error means that the SBOM describes
  the package. Backs the `verify` command.
- *Constraints*: Does not modify the package. Files and hashes never become public types: verify is a Core
  capability so that the caller receives only diagnostics.

**NupkgSbom.Extract**: Writes the embedded SBOMs of a package to a folder.

- *Type*: In-process .NET static method of the public API (PR 9).
- *Role*: Provider.
- *Contract*: Accepts the package path, an output directory, the list of formats and, in a second overload, an
  `SbomExtractOptions` with the namespace base of the SPDX sidecar. Writes one sidecar file per format, named like the
  package with the extension `.cdx.json` or `.spdx.json`. The sidecar contains the artifact's SHA-512 as the hash of the
  subject, which makes it a revision of the embedded SBOM (see *Extraction*); the SPDX sidecar keeps the namespace base
  of the embedded document unless the caller gives one. Backs the `extract` command.
- *Constraints*: Does not modify the package, so it works on a signed package. A requested format that the package does
  not embed is SBM6001, an invalid namespace base is SBM3011, and nothing is written.

**Diagnostics emitted**: SBM3011, SBM5006, SBM5007, SBM5009, SBM5010 and SBM6001 to SBM6005. The Api subsystem's
Diagnostic Catalog holds the complete catalog, including the SBM5xxx codes of the MSBuild layer.

### Design

#### Manifest layout

The embedded SBOMs use the layout that Microsoft's tooling established, with true version numbers [D1]:

```text
_manifest/cyclonedx_1.6/manifest.cdx.json      owned by SbomMark
_manifest/spdx_2.3/manifest.spdx.json          owned by SbomMark
_manifest/notices/THIRD-PARTY-NOTICES.md       owned by SbomMark, only when notices are embedded [D25]
```

- The folder name keeps the `{format}_{version}` convention, and the file names follow the format conventions
  (`*.cdx.json`, `*.spdx.json`). The notices are Markdown generated from the same SBOM (see *Reporting Design*).
- Microsoft's `spdx_2.2/` folder is not written. Existing foreign `_manifest/**` entries are kept (SBM5006).
- There are no `.sha256` files inside the package. Only a NuGet package signature provides integrity; the zip CRC-32
  detects corruption, not tampering.
- NuGet extracts `_manifest/` to the global packages folder but never selects it as an asset, so consumers of the
  package are not affected.

#### Atomic embed

`NupkgEmbedder` follows the artifact lifecycle of D19:

- *Atomic replacement*: the package is copied to `{package}.sbommark-{pid}.tmp` in the same directory, the SBOMs are
  embedded into the copy, the copy is flushed, and then `File.Replace` (or a rename) puts it over the original. On any
  failure the original is untouched and the temporary file is deleted. The temporary file is always in the package's
  own directory, so the replacement stays on one volume.
- *Cancellation*: MSBuild cancellation kills the tool process, and the tool deletes its temporary file on Ctrl+C or
  SIGTERM. A `*.sbommark-*.tmp` file that is older than the package is removed on the next run (SBM5010,
  information). The original package is intact in every case.
- *Concurrency*: the original is opened with `FileShare.None` for the whole read-and-replace. A concurrent writer
  gives SBM5009 ("package is in use"). Two projects that write the same output path are a user error and fail the
  same way.
- *Ownership*: SbomMark owns exactly `_manifest/cyclonedx_1.6/manifest.cdx.json` and
  `_manifest/spdx_2.3/manifest.spdx.json`, plus `_manifest/notices/THIRD-PARTY-NOTICES.md` when notices are embedded,
  and replaces them on every run. Other `_manifest/**` entries are kept
  (SBM5006).
- *Multiple artifacts*: the caller processes every non-symbol `.nupkg` in the pack output independently, each with its
  own nuspec identity (for example the RID-specific tool packages `{id}.{rid}`, bound to the assets target
  `{tfm}/{rid}`). The library embeds into one package per call.
- *Symbol packages*: `.snupkg` and `.symbols.nupkg` are never modified or described.
- *Signing order*: SbomMark runs before signing. A signed input, one that has a `.signature.p7s` entry, gives SBM5007
  (an error). A package test embeds, then runs `dotnet nuget sign`, then `dotnet nuget verify --all`, and then reads
  the package with `PackageArchiveReader`.
- *Sidecars*: the sidecar copies that the MSBuild layer writes (`SbomMarkSidecarDirectory`) are byte copies of the
  embedded SBOMs without the artifact hash, written after embedding. SBOMs that contain the artifact's SHA-512 (the
  BSI deployable hash) are produced only from the final artifact after signing, by extraction.

#### Zip entry determinism

Identical inputs give a byte-identical package [D7]:

- The `LastWriteTime` of the new entries is copied from the package's own `.nuspec` entry, which holds NuGet's stamp
  in whatever mode NuGet ran. It is then clamped to the DOS range (1980-01-01 to 2107-12-31) and rounded down to an
  even second, as NuGet's own `ZipFormatMinDate` does.
- The entries are written with `CompressionLevel.Optimal` after all existing entries.
- The SBOM content is itself deterministic (see *Model Design* and *Formats Design*), so a repeated embed of the same
  document into the same package produces the same bytes.

#### Verification

`NupkgVerifier` reads the package and compares its payload with the file entries of each embedded SBOM. The payload is
defined as in *Generation Design*: the OPC parts, the signature, `_manifest/**` and directory entries are not part of
it, so a signed package verifies like any other. A file matches when the SBOM holds at least one of SHA-1, SHA-256 and
SHA-512 for it and every one that both hold is equal; an SBOM that holds none of them for a file (SHA-384 only, for
example) cannot confirm the file, which is a mismatch. The findings are:

- SBM6001: the package has no SBOM.
- SBM6002: a file's hash does not match the SBOM (hash mismatch).
- SBM6003: the package contains a file that the SBOM does not list (extra).
- SBM6004: the SBOM lists a file that the package does not contain (missing).
- SBM6005: the embedded CycloneDX and SPDX documents disagree: another subject name or version, a file that only one
  lists, or a file with different hashes.

All of these are errors. Each finding is aggregated: one diagnostic per code with the number of files and up to five of
them in path order, and a file that both embedded SBOMs get wrong is counted once. The command is
`sbommark verify <nupkg> [--sbom <file>]`; with `--sbom` the payload is compared with that SBOM file (for example a
sidecar from `extract`) instead of the embedded SBOMs, and SBM6001 and SBM6005 cannot occur. The payload findings of
the reader (SBM3008, SBM3012) are reported too. When MSI evidence is hashed from the payload folder instead of the
installed bytes (PR 10), `verify` does not claim MSI payload verification.

#### Extraction

`NupkgExtractor` reads the embedded SBOMs and writes them to a folder, adding the SHA-512 of the artifact as the hash of
the subject [D19]. This is a revision of the embedded SBOM [D21]: a CycloneDX document keeps its serial number and
increments `version` (so `version: 2` for a first revision), and an SPDX document gets a new namespace. The new SPDX
namespace is under the namespace base of the embedded document [D72]: the embedded namespace without its last path
segment, which for an SbomMark document is exactly the base of the build (`SbomMarkNamespaceBaseUri`,
`generate --namespace-base`). When the embedded namespace has no valid http or https base (missing, another scheme, a
query or a fragment, or no path segment), the default base `https://spdx.org/spdxdocs` applies. A namespace base that
the caller gives (`extract --namespace-base`, `NupkgSbom.Extract` with `SbomExtractOptions.NamespaceBase`) wins over
both, with the rule of the generate command; an invalid one is SBM3011 before the package is read. The files are named
like the package (`{package}.cdx.json` and `{package}.spdx.json`). The command is
`sbommark extract <nupkg> --output <dir> [--format cyclonedx|spdx|all] [--namespace-base <uri>]`. Because extraction
reads the final bytes, running it after signing gives a sidecar whose hash equals the signed package. Extraction does
not convert: a requested format that the package does not embed is an error (SBM6001), checked before any file is
written. A separate checksum file is not written; the hash is part of the SBOM.

#### Units

Each unit has its own design file.

- **NupkgEmbedder** (see its design file): implements the atomic embed lifecycle (temporary file, exclusive
  lock, atomic replace, cleanup and stale-file removal), the ownership rules for `_manifest/`, the refusal of signed
  packages, and the deterministic entry times. It asks the *Formats* subsystem to write each requested format and
  reports SBM5006, SBM5007, SBM5009 and SBM5010.
- **NupkgVerifier** (see its design file): reads the embedded SBOMs through the *Formats* subsystem, hashes the package
  payload with the *Generation* payload reader, and reports SBM6001 to SBM6005. It also provides `ReadEmbedded`.
- **NupkgExtractor** (see its design file): reads the embedded SBOMs, adds the artifact SHA-512 to the subject as a
  revision, keeps the namespace base of the embedded SPDX document with the namespace-base check of the *Generation*
  engine, and writes the sidecars through the *Formats* subsystem.
