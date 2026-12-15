### NupkgEmbedder

![Packaging Structure](PackagingView.svg)

#### Purpose

`NupkgEmbedder` embeds the SBOMs of a package, and optionally its third-party notices, into the package itself, so that
a failure, a cancellation or a second writer can never damage the package (decisions D1, D7, D19 and D25). Its single
responsibility is the change of one `.nupkg` file; it does not generate SBOMs and does not decide which package to
change.

The unit is in `NupkgEmbedder.cs`. The public entry point `NupkgSbom.Embed` (in `Api/NupkgSbom.cs`) and its options
`SbomEmbedOptions` (in `Api/SbomEmbedOptions.cs`) are the only public types of the subsystem; the Api design lists them.

#### Data Model

**NupkgEmbedder**: `static class`, stateless and thread-safe. Constants: the three owned entry paths
(`_manifest/cyclonedx_1.6/manifest.cdx.json`, `_manifest/spdx_2.3/manifest.spdx.json` and
`_manifest/notices/THIRD-PARTY-NOTICES.md`), the signature entry name `.signature.p7s`, and the DOS time range
(1980-01-01 to 2107-12-31 at two-second resolution).

**SbomEmbedOptions**: `sealed class` with `init`-only members: `Formats` (default CycloneDX and SPDX, never empty,
copied when it is set), `Notices` (`SbomNoticesOptions`, or null for no notices) and `CancellationToken`.

#### Key Methods

**Embed**: Embeds the documents into a package.

- *Parameters*: `string packagePath`; `SbomDocument document`; `SbomEmbedOptions options`; an optional test seam
  `Action? beforeReplace` that runs after the copy is complete and before it replaces the package.
- *Returns*: the diagnostics of the writers, SBM5006 and SBM5010.
- *Preconditions*: The path names an existing zip file that is not a symbol package (`.snupkg` or `.symbols.nupkg`).
- *Postconditions*: The package holds the requested owned entries after all its other entries, which are byte for byte
  what they were; or the package is exactly as it was and no temporary file is left.
- *Errors*: `ArgumentException` for an empty path, a symbol package or an empty format list;
  `ArgumentOutOfRangeException` for a format that is not a defined `SbomFormat` (checked before the package is opened,
  so an undefined value can never replace the package with one that embeds nothing); `SbomException` with
  SBM3007 (missing or not a zip), SBM5007 (signed) or SBM5009 (in use); `OperationCanceledException`.

The steps of `Embed` are:

1. Write every requested document to memory (the writers return their diagnostics), so that a writer that fails never
   touches the package.
2. Open the package with an exclusive lock for the rest of the call (see *Locking*). A sharing violation is SBM5009.
3. Remove the temporary files `{package}.sbommark-*.tmp` that are older than the package, each with SBM5010: a live
   embedder creates its file after the package was last written, so an older file belongs to a killed run.
4. Read the central directory: a `.signature.p7s` entry is SBM5007; the time of the `.nuspec` entry at the package root
   is kept; each other `_manifest/` entry that is not an owned path counts for SBM5006 (one warning with the count and
   up to five examples).
5. Copy the package to `{package}.sbommark-{pid}.tmp` in the same directory, open the copy as a zip archive for update,
   delete the entries of the owned names and add the new entries in the order CycloneDX, SPDX, notices with
   `CompressionLevel.Optimal` and the entry time (see *Entry times*), flush the copy to disk and close it.
6. Run the seam, check the cancellation token, and replace the package with the copy by `File.Replace`.
7. In all cases delete the temporary file that is left.

**Locking**: The package is opened with `FileShare.Delete` on Windows, which excludes every other reader and writer
while still letting the package be replaced by the copy, and with `FileShare.None` elsewhere, which takes an advisory
lock; the replacement there is a rename, which the lock does not prevent. Two embedders for the same package therefore
cannot both hold it: the second gets SBM5009 before it creates a temporary file.

**Entry times**: The new entries take the `LastWriteTime` of the nuspec entry, which holds NuGet's stamp in whatever
mode it ran. The time is clamped to the DOS range and the seconds are rounded down to an even number, as NuGet's own
`ZipFormatMinDate` does. Entries that are not replaced keep their compressed bytes, because the archive copies an entry
that was never opened as it is. Together with the deterministic documents this makes a repeated embedding of the same
document into the same package produce the same bytes.

#### Interactions

- Calls `SbomDocument.Save` and `SbomDocument.WriteThirdPartyNotices` (Api and Reporting subsystems) for the entry
  content, and `DiagnosticCatalog` and `DiagnosticList` for the codes SBM3007, SBM5006, SBM5007, SBM5009 and SBM5010.
- Is called by `NupkgSbom.Embed`, which the `generate --embed` command of the tool calls once per package.

#### Design Decisions

- The documents are written before the package is touched, so a writer failure costs nothing.
- The embedder never adds a `.sha256` file and never changes `[Content_Types].xml`: only a NuGet signature gives the
  package integrity, and an unchanged entry is the rule of the ownership requirement. NuGet reads the owned entries
  without a registered content type, which `dotnet pack` itself relies on for other extensions.
- A package that another process holds is an error, not a retry: two projects that write the same output path are a
  user error that a wait would only hide.
- The cancellation token is a member of the options and not an optional parameter, so that the signature of the public
  method stays free of optional parameters.
