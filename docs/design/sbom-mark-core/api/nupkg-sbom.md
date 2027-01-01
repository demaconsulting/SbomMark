### NupkgSbom

![Api Structure](ApiView.svg)

#### Purpose

`NupkgSbom` is the public facade of the Packaging subsystem. Its single responsibility is to give embedders (the MSBuild
extension, the command-line tool and other tools) one public static entry point for moving SBOMs into NuGet packages and
for reading, verifying and extracting them, while the Packaging units stay internal.

The unit is in `Api/NupkgSbom.cs`, in the root namespace `DemaConsulting.SbomMark`, with the options types
`SbomEmbedOptions` (in `SbomEmbedOptions.cs`) and `SbomExtractOptions` (in `SbomExtractOptions.cs`). It holds no
packaging logic: each method checks its arguments and hands the call to the Packaging unit that does the work (see
*NupkgEmbedder Design*, *NupkgVerifier Design* and *NupkgExtractor Design*). The behavior of each operation, including
the atomic replacement and the diagnostics, is specified there.

#### Data Model

**NupkgSbom**: `public static class`; stateless and thread-safe. Concurrent calls for the same package fail with SBM5009
instead of corrupting it.

**SbomEmbedOptions**: `public sealed class` whose members are `init`-only — `Formats` (the formats to embed, both by
default), `Notices` (an `SbomNoticesOptions`, or null for no notices entry) and `CancellationToken` (a member of the
options so that the method has no optional parameter). `Formats` is copied when it is set, must not be empty and
must hold defined `SbomFormat` values only (`ArgumentOutOfRangeException` otherwise, before the package is touched,
D61). The types are tracked in `PublicAPI.Unshipped.txt` [D15].

**SbomExtractOptions**: `public sealed class` whose member is `init`-only — `NamespaceBase` (the namespace base of the
extracted SPDX file, or null by default for the base of the embedded document). The extraction cleans and checks it
(SBM3011 when it is invalid, before the package is read); it affects the SPDX file only [D72]. The type is tracked in
`PublicAPI.Unshipped.txt` [D15].

#### Key Methods

**Embed**: Embeds the SBOMs of a package, and optionally its third-party notices, into the package itself.

- *Parameters*: `string packagePath`; `SbomDocument document`; `SbomEmbedOptions options`.
- *Returns*: `IReadOnlyList<SbomDiagnostic>` — the diagnostics of the writers and of the embedding.
- *Preconditions*: No argument is null; the path is not empty and does not name a symbol package; the formats are not
  empty.
- *Postconditions*: The package is replaced atomically, or unchanged on a failure or a cancellation.

Forwards to `NupkgEmbedder.Embed`.

**ReadEmbedded**: Reads the SBOM that a package embeds (the CycloneDX one, else the SPDX one, else another SBOM of the
`_manifest/` folder), or null when the package embeds none. The package is only read, so a signed package works.
Forwards to `NupkgVerifier.ReadEmbedded`.

**Verify**: Checks that the SBOMs of a package still describe its payload, against the embedded SBOMs
(`Verify(string)`) or against a document that the caller supplies (`Verify(string, SbomDocument)`). It returns the
findings SBM6001 to SBM6005, and an empty list when the SBOMs describe the package. Forwards to `NupkgVerifier.Verify`.

**Extract**: Writes the embedded SBOMs of a final package as standalone files that carry the SHA-512 of the package, one
file per requested format, into a folder that it creates. The SPDX file gets a new namespace under the namespace base of
the embedded document [D72]. The overload `Extract(string, string, IReadOnlyList<SbomFormat>, SbomExtractOptions)` takes
the extraction options, as `Embed` takes `SbomEmbedOptions`, so a later extraction option is a property and not another
overload: `SbomExtractOptions.NamespaceBase` is the namespace base of the SPDX file, which wins over the base of the
embedded document (null, empty or blank: not given; an invalid base is SBM3011). The three-argument overload passes the
default options, and neither overload has an optional parameter (RS0026, RS0027). Both forward to
`NupkgExtractor.Extract`.

#### Error Handling

- A null argument throws `ArgumentNullException`, and an empty path (or an empty folder name or format list where they
  apply) throws `ArgumentException`, and a format that is not a defined `SbomFormat` throws
  `ArgumentOutOfRangeException`, before the package is touched.
- `SbomException` with SBM3011 when the namespace base of an extraction is invalid, SBM3007 when the package is missing
  or is not a readable zip archive, an embedded SBOM is larger than 16 MiB, or the SBOMs to read are more than 32 files
  or 32 MiB in total, SBM5007 when it is signed (embedding only), SBM5009 when another process holds it, SBM6001 when
  it embeds no SBOM of a requested format (extraction), SBM1002 to SBM1004 when an embedded SBOM is invalid, or SBM9001
  on an internal error.
- A cancelled embedding throws `OperationCanceledException` and leaves the package intact.

#### Dependencies

- **NupkgEmbedder**, **NupkgVerifier** and **NupkgExtractor** (Packaging) — the units that do the work.
- **SbomDocument** — the document that is embedded or checked against (see *SbomDocument Design*).
- **SbomDiagnostic** — `SbomException`, the diagnostics and the catalog.

#### Callers

- **GenerateCommand** (tool) — `Embed` for `generate --embed`.
- **VerifyCommand** and **ExtractCommand** (tool) — `Verify` and `Extract`.
- **Other embedding tools** — all four operations; `ReadEmbedded` has no caller in the tool.
- **MSBuild extension** — embeds through the tool (decisions D47 and D52).
