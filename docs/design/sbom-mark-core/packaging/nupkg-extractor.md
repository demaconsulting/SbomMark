### NupkgExtractor

![Packaging Structure](PackagingView.svg)

#### Purpose

`NupkgExtractor` writes the SBOMs that a package embeds as standalone files that carry the SHA-512 of the package
(decision D19). The hash of the deployable component that BSI TR-03183-2 asks for cannot be inside an embedded SBOM,
because it is the hash of the package that holds it, so it is added on extraction from the final, possibly signed,
package. The public entry point `NupkgSbom.Extract` (in `Api/NupkgSbom.cs`) forwards to the unit.

The unit is in `NupkgExtractor.cs`.

#### Data Model

**NupkgExtractor**: `static class`, stateless and thread-safe. The size of the buffer that streams the package through
the hash.

#### Key Methods

**Extract**: Extracts the embedded SBOMs of a package.

- *Parameters*: `string packagePath`; `string outputDirectory`; `IReadOnlyList<SbomFormat> formats`.
- *Returns*: the diagnostics of the writers.
- *Preconditions*: The package exists and is a zip archive; the folder name and the format list are not empty.
- *Postconditions*: The folder holds one file per requested format; the package is unchanged.
- *Errors*: `ArgumentException` for an empty folder name or format list; `ArgumentOutOfRangeException` for a format that
  is not a defined `SbomFormat` (so it is not reported as a missing SBOM); `SbomException` with SBM3007 (package missing
  or not a zip archive), SBM6001 (no embedded SBOM of a requested format) or SBM1002 to SBM1004 (invalid SBOM).

The steps are:

1. Read the embedded SBOMs with `NupkgVerifier.ReadAll`, and choose for each requested format the SBOM of that family.
   A format without one is SBM6001, thrown before anything is written, so a partial set of release SBOMs is impossible.
2. Compute the SHA-512 of the package file in one streaming pass.
3. Add it to the hashes of the subject of each chosen document. The document is a loaded one, so the model sees that it
   was modified and `Save` writes a revision [D21]: CycloneDX keeps the serial number and writes `version` 2, and SPDX
   gets a new namespace derived from the revision digest. A document that already holds the same hash is not modified,
   so extracting from a package whose SBOM already has the hash keeps the identity.
4. Create the folder and write each document with `SbomDocument.Save`, which writes the deterministic bytes.

**SidecarName**: The file name of a sidecar: the package file name without its extension and `.cdx.json` or
`.spdx.json`. The `extract` and `generate` commands use the same convention.

#### Interactions

- Calls `NupkgVerifier.ReadAll` for the embedded SBOMs, `SbomDocument.Save` (Api and Formats subsystems) for the output,
  and `DiagnosticCatalog` for SBM1003, SBM3007 and SBM6001.
- Is called by `NupkgSbom.Extract`.

#### Design Decisions

- Extraction never converts a format: the revision rules of decision D21 give a document of another family a new
  identity, and a release should publish exactly what the package embeds, plus the hash.
- The package is opened with read sharing only, so a signed package works and nothing is changed.
- The hash is added to the subject component and not to a distribution reference: BSI reads the hash of the deployable
  component, and the subject has no download address that the unit could know.
