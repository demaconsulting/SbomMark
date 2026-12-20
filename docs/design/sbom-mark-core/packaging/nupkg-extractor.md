### NupkgExtractor

![Packaging Structure](PackagingView.svg)

#### Purpose

`NupkgExtractor` writes the SBOMs that a package embeds as standalone files that carry the SHA-512 of the package
(decision D19). The hash of the deployable component that BSI TR-03183-2 asks for cannot be inside an embedded SBOM,
because it is the hash of the package that holds it, so it is added on extraction from the final, possibly signed,
package. The public entry point `NupkgSbom.Extract` (in `Api/NupkgSbom.cs`) and its options `SbomExtractOptions` (in
`Api/SbomExtractOptions.cs`) forward to the unit.

The unit is in `NupkgExtractor.cs`.

#### Data Model

**NupkgExtractor**: `static class`, stateless and thread-safe. The size of the buffer that streams the package through
the hash.

**SbomExtractOptions**: `sealed class` with the `init`-only member `NamespaceBase` (the caller's base of the SPDX
document, or null by default for the base of the embedded document).

#### Key Methods

**Extract**: Extracts the embedded SBOMs of a package.

- *Parameters*: `string packagePath`; `string outputDirectory`; `IReadOnlyList<SbomFormat> formats`;
  `SbomExtractOptions options` (`NamespaceBase`: the caller's base of the SPDX document; null, empty or blank for the
  base of the embedded document).
- *Returns*: the diagnostics of the writers.
- *Preconditions*: The package exists and is a zip archive; the folder name and the format list are not empty; the
  namespace base, when given, is an absolute http or https URI without a query or a fragment.
- *Postconditions*: The folder holds one file per requested format; the package is unchanged.
- *Errors*: `ArgumentException` for an empty folder name or format list; `ArgumentOutOfRangeException` for a format that
  is not a defined `SbomFormat` (so it is not reported as a missing SBOM); `SbomException` with SBM3011 (invalid
  namespace base, thrown before the package is read), SBM3007 (package missing or not a readable zip archive, an
  embedded SBOM larger than 16 MiB, or more than 32 SBOMs or 32 MiB of SBOMs to read), SBM6001 (no embedded SBOM of a
  requested format) or SBM1002 to SBM1004 (invalid SBOM).

The steps are:

1. Clean `options.NamespaceBase` with `GenerationEngine.Clean` (trimmed; empty means not given) and check it with
   `GenerationEngine.IsValidNamespaceBase`, the rule of the generate command; an invalid base is SBM3011 before the
   package is read [D72]. It is checked for every requested format, also when only CycloneDX is requested.
2. Read the embedded SBOMs with `NupkgVerifier.ReadAll`, and choose for each requested format the SBOM of that family.
   A format without one is SBM6001, thrown before anything is written, so a partial set of release SBOMs is impossible.
3. Compute the SHA-512 of the package file in one streaming pass.
4. Add it to the hashes of the subject of each chosen document. The document is a loaded one, so the model sees that it
   was modified and `Save` writes a revision [D21]: CycloneDX keeps the serial number and writes `version` 2, and SPDX
   gets a new namespace derived from the revision digest. A document that already holds the same hash is not modified,
   so extracting from a package whose SBOM already has the hash keeps the identity.
5. For the SPDX document, set `SbomModel.NamespaceBase` to the caller's base, or else to `NamespaceBaseOf` of the
   embedded namespace (`SourceIdentity.SpdxNamespace`), so the new namespace is under the base of the embedded document
   [D72]. The base is not part of the revision digest, so the UUID of the new namespace does not depend on it.
6. Create the folder and write each document with `SbomDocument.Save`, which writes the deterministic bytes.

**NamespaceBaseOf**: Recovers the namespace base of an SPDX document from its namespace [D72].

- *Parameters*: `string? documentNamespace`, the namespace of the embedded document.
- *Returns*: the namespace without its last path segment, after surrounding white space and trailing slashes are
  removed; null (the default base) when the namespace is missing, is not valid by
  `GenerationEngine.IsValidNamespaceBase` (an absolute http or https URI without a query or a fragment), or has no path
  segment after the authority, or when the parent is not valid by the same check.
- *Algorithm*: SbomMark writes `{base}/{name}-{version}-{uuid}` with the name and version escaped, so they hold no `/`
  and cutting at the last `/` gives exactly the base of the build. A namespace that another tool wrote gives the parent
  of the document. The function is pure.

**SidecarName**: The file name of a sidecar: the package file name without its extension and `.cdx.json` or
`.spdx.json`. The `extract` and `generate` commands use the same convention.

#### Interactions

- Calls `NupkgVerifier.ReadAll` for the embedded SBOMs, `SbomDocument.Save` (Api and Formats subsystems) for the output,
  `GenerationEngine.Clean` and `GenerationEngine.IsValidNamespaceBase` (Generation subsystem) for the caller's namespace
  base and the check of a recovered one, and `DiagnosticCatalog` for SBM1003, SBM3007, SBM3011 and SBM6001.
- Is called by `NupkgSbom.Extract` (both overloads).

#### Design Decisions

- Extraction never converts a format: the revision rules of decision D21 give a document of another family a new
  identity, and a release should publish exactly what the package embeds, plus the hash.
- The SPDX revision keeps the namespace base of the embedded document [D72]: the base is not stored in a document, so it
  is recovered from the embedded namespace, with the same validity check as the base of the generate command. Only the
  extraction does this; a decoration or an upgrade through `SbomDocument.Save` may revise a document that another party
  published, so it keeps the default base.
- A namespace base that the caller gives wins over the recovered one, with the cleaning and the check of the generate
  command, so one value serves both commands. It is checked before the package is read, so an invalid base writes
  nothing and does not depend on the package.
- The package is opened with read sharing only, so a signed package works and nothing is changed.
- The hash is added to the subject component and not to a distribution reference: BSI reads the hash of the deployable
  component, and the subject has no download address that the unit could know.
