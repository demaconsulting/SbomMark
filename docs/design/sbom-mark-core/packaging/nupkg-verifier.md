### NupkgVerifier

![Packaging Structure](PackagingView.svg)

#### Purpose

`NupkgVerifier` reads the SBOMs that a package embeds and checks the payload of the package against them (decision D19,
and the vendor hash list verification that assessors of off-the-shelf software ask for). Its single responsibility is
the comparison; it changes nothing and decides nothing about what to do with a discrepancy. The public entry points
`NupkgSbom.ReadEmbedded` and `NupkgSbom.Verify` (in `Api/NupkgSbom.cs`) forward to it.

The unit is in `NupkgVerifier.cs`, which also holds the data type `EmbeddedSbom`.

#### Data Model

**NupkgVerifier**: `static class`, stateless and thread-safe. It holds the manifest folder `_manifest/`, the hash
algorithms that can be compared (SHA-1, SHA-256 and SHA-512: those that the payload reader computes), and the read
limits of decision D73: `MaxSbomBytes` (16 MiB for one SBOM, `EmbeddedSbomDetector.MaxBytes`), `MaxTotalSbomBytes`
(32 MiB for all the SBOMs of one package, the two SBOMs that SbomMark embeds) and `MaxSbomEntries` (32 SBOMs per
package, `EmbeddedSbomDetector.MaxDiscoveredFiles`).

**EmbeddedSbom**: `sealed record` of the entry name and the loaded `SbomDocument`.

#### Key Methods

**ReadEmbedded**: Reads the SBOM that a package embeds.

- *Parameters*: `string packagePath`.
- *Returns*: the first of `ReadAll`, or `null` when there is none.
- *Errors*: `SbomException` SBM3007 (missing, not a readable zip archive, an SBOM entry larger than 16 MiB, or more
  than 32 SBOMs or 32 MiB of SBOMs to read) and SBM1002 to SBM1004 (invalid SBOM, with the entry name as the location);
  `ArgumentException` for an empty path.

**Verify** (package): Verifies the payload against the embedded SBOMs.

- *Parameters*: `string packagePath`.
- *Returns*: the findings, ordered by code: SBM6001 to SBM6005 and the payload findings of the reader.
- *Postconditions*: The package is unchanged.

The steps are:

1. Read the embedded SBOMs (`ReadAll`). With none, return SBM6001 and stop.
2. Read the payload with `PayloadReader`, which applies the exclusion list and the path rules of decision D12 and
   hashes each file with SHA-1, SHA-256 and SHA-512.
3. For each embedded SBOM, list its files from the model: the path with `\` turned into `/`, a leading `./` or `/`
   removed, and the bookkeeping paths of the exclusion list left out. Compare by path without regard to case. A payload
   file that the SBOM does not list is SBM6003; a listed file whose hashes do not match is SBM6002; a listed file that
   the package lacks is SBM6004. The differences of all SBOMs are united, so a file that both SBOMs get wrong is one
   occurrence.
4. When both owned SBOMs are present, compare them with each other: the subject name and version, and then each file
   (listed by only one, or with different hashes) as SBM6005.
5. Aggregate: one diagnostic per code with the count and up to five paths in ordinal order.

**Verify** (package and document): Verifies the payload against one SBOM that the caller supplies, with steps 2, 3
and 5.

**ReadAll** (internal): Reads the embedded SBOMs. The extractor uses it too. The steps are:

1. Select the entries by name, before any is read (`SelectEntries`): the first owned CycloneDX entry and the first
   owned SPDX entry, in that order; when the package has neither, every other `.cdx.json` and `.spdx.json` entry of
   `_manifest/`, CycloneDX first, in ordinal order. An SBOM that is not used is never read.
2. More than `MaxSbomEntries` (32) selected entries is SBM3007 that names the limit: every entry that is read is also
   loaded, so a flood of small entries is bounded too.
3. Read each selected entry with `BoundedReader.ReadBytes` for at most `MaxSbomBytes` (16 MiB, the limit of the SBOM
   of a dependency package) and at most what remains of `MaxTotalSbomBytes` (32 MiB), checked on the bytes that the
   entry delivers: a package of a few megabytes can hold an entry, or many entries, that expand to gigabytes, which
   would exhaust memory. Beyond either limit is SBM3007 that names the entry and the limit of one SBOM, or the total
   limit (decision D73). The owned SBOMs (at most two of 16 MiB) never reach the total limit.
4. Load every entry that was read. Every entry is read before any is loaded, so a damaged archive is reported before
   an invalid SBOM.

**Matches**: Two hash sets match when they share at least one of the compared algorithms and every shared algorithm is
equal. A pair without a shared algorithm does not match, because the SBOM cannot confirm the file.

#### Interactions

- Calls `PayloadReader` (Generation subsystem) for the payload and for `IsUnreadableArchive`, `BoundedReader` and
  `EmbeddedSbomDetector.MaxBytes` (Generation subsystem) for the bounded read of an embedded SBOM, `SbomDocument.Load`
  (Api and Formats subsystems) for the embedded SBOMs, and `DiagnosticCatalog` and `DiagnosticList` for SBM3007,
  SBM3008, SBM3012 and SBM6001 to SBM6005.
- Every failure of the zip reader while the SBOMs or the payload are read (`PayloadReader.IsUnreadableArchive`) is
  SBM3007 with the reason of the reader, so a damaged or hostile package never escapes as an exception that the API
  does not document (decision D73).
- Is called by `NupkgSbom` and by `NupkgExtractor`, which reads the SBOMs with `ReadAll`.

#### Design Decisions

- Files and hashes never leave the unit: the caller receives diagnostics, so no payload type becomes public.
- A package is read through the same payload reader as at generation, so the rules of what is payload cannot drift
  between generation and verification.
- Paths compare without regard to case because the payload reader already rejects two paths that differ only by case.
- An SBOM entry that is not an SBOM stops the verification with its location, because a verification against a broken
  SBOM would report every file as extra.
