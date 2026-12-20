### PayloadReader

![Generation Structure](GenerationView.svg)

#### Purpose

`PayloadReader` reads the payload of a `.nupkg` for generation. Its single responsibility is to enumerate the entries
of the package, drop the packer bookkeeping, reject unsafe paths, hash and classify each remaining file, and read the
package's own nuspec and license file, so that the rest of generation sees the package as a list of described files.

The unit is in `PayloadReader.cs`, which also holds the data types `PayloadEntry` and `PayloadContent`.

#### Data Model

**PayloadEntry**: `sealed record` — one payload file: `Path` (the zip entry name, with `/` separators), `Hashes` (a
`ContentHashes` with SHA-1, SHA-256 and SHA-512) and `Content` (the `ContentClass` that `ContentSniffer` returned).

**PayloadContent**: `sealed class` — what the reader found:

- `Entries`: `List<PayloadEntry>` — the payload files in archive order.
- `Nuspec`: `NuspecInfo?` — the parsed nuspec, or null when the package has none or it is not well-formed.
- `LicenseFileText`: `string?` — the text of the license file that the nuspec names (a `type="file"` license), with LF
  line endings, or null.

Invariants: every entry path is unique when compared without regard to case, is relative, and has no `..` segment.
`PayloadReader` itself is a static class without state; it is thread-safe. The package file is opened read-only.

#### Key Methods

**Read**: Reads a package file.

- *Parameters*: `string packagePath` — the `.nupkg`; `DiagnosticList diagnostics` — receives SBM3008 and SBM3012.
- *Returns*: `PayloadContent`.
- *Preconditions*: The file exists; the caller has checked it.
- *Postconditions*: The package is unchanged and closed.

The reader opens the file as a zip archive and visits each entry in archive order:

1. Entries that end in `/` and the excluded entries are skipped: `[Content_Types].xml`, `.signature.p7s`, `_rels/**`,
   `package/**` and `_manifest/**`, compared without regard to case (decision D12). The nuspec is not excluded.
2. A path that is empty, starts with `/` or `\`, holds a control character, starts with a drive letter, or has a `..`
   segment is unsafe; it is reported as SBM3012 and skipped.
3. A path that equals an earlier path without regard to case is reported as SBM3012 with both names and skipped.
4. Otherwise the entry is hashed in one streaming pass with `ContentHashes.ComputeFileHashes` and classified by
   `ContentSniffer` from its first bytes, and the `PayloadEntry` is added.

Then the root-level `.nuspec` entry is parsed with `NuspecInfo.Parse`; a malformed nuspec leaves `Nuspec` null, which
the engine reports as a missing identity. When the nuspec names a license file that is in the package, its text is
read. A payload of at most one entry (the nuspec alone) is reported as SBM3008.

**ReadText**: Reads a text stream.

- *Parameters*: `Stream stream` — the readable stream.
- *Returns*: `string?` — the text, decoded as UTF-8 (a byte order mark is honored), with `\r\n` and `\r` replaced by
  `\n`; null when the stream holds more than 4 MiB (`MaxTextBytes`), which `BoundedReader` detects by reading one byte
  more than the limit from the stream (decision D46). A refused text is a missing file to the callers.

The same normalization serves the license and notice files that `PackageMetadataResolver` reads, so the texts of the
SBOM do not depend on the platform of the build.

#### Error Handling

- An unsafe or case-colliding path is not an exception: it is reported as the error diagnostic SBM3012, and the engine
  stops after the payload step because an error diagnostic exists.
- A file that is not a zip archive throws `InvalidDataException`, and an entry that cannot be decoded throws
  `NotSupportedException` (an encryption or compression method that the zip reader does not support) or
  `EndOfStreamException`; `IsUnreadableArchive` names these three, and every reader of a package (the generation
  engine, the verifier) converts them to SBM3007 (decision D73).
- A malformed nuspec (`XmlException`) is caught and treated as a missing nuspec.
- I/O errors of the package file propagate to the caller; `SbomGenerator.Generate` wraps them as SBM9001.

#### Dependencies

- **ContentSniffer** — classifies each file.
- **ContentHashes** — hashes each file (see *ContentHashes Design*).
- **NuspecInfo** — parses the nuspec (see *PackageMetadataResolver Design*).
- **.NET BCL** — `ZipArchive`, `StreamReader` and `XmlException`.

#### Callers

- **GenerationEngine** — reads the package of the run.
- **PackageMetadataResolver** — uses `ReadText` for the files of the package folders.
