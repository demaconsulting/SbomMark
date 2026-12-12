### ConfinedFiles

![Generation Structure](GenerationView.svg)

#### Purpose

`ConfinedFiles` reads the files of a package folder whose names come from untrusted data. Its single responsibility is
to make sure that a path from the assets file or from package metadata can never make SbomMark read, hash or report a
file outside the package folder (decision D12).

The unit is in `ConfinedFiles.cs`, which also holds the record struct `PackageFolder`. The helper `FileAccessReport` (in
`FileAccessReport.cs`) collects the folders that were read with reduced guarantees for the SBM3018 diagnostic. The
helpers `PathIdentity` (in `PathIdentity.cs`: the physical identity of a folder path and the link test of every target,
see *PackageFolderTrust Design*) and `BoundedReader` (in `BoundedReader.cs`: reads a stream for at most a limit plus one
byte, so that no file that the unit or its callers read can force an unbounded allocation, decision D46) belong to this
unit, and so does `NativeMethods` (in `NativeMethods.cs`), the one unmanaged call of the library: the Windows-only
`GetLongPathNameW` that expands an 8.3 short name, called only on Windows for an existing path that holds a tilde,
loaded from the system folder, and giving the caller its path back on any failure. The paths that reach the unit are the
package path of the assets file, the nuspec, the license file, the notice file and `.nupkg.metadata`
(`PackageMetadataResolver` reads through it, and so does `DependencyClassifier`, to hash the package files that
attribute payload files).

#### Data Model

**PackageFolder**: `readonly record struct` — `Root` (the trusted package cache folder) and `Relative` (the normalized
path of the package folder below the root, or `.` for the root itself). `FullPath` is derived, and `Of(directory)` makes
a folder that is its own root. The boundary of every read is the root, and the relative path is the part that came from
the untrusted assets file.

**FileAccessReport**: `sealed class` — `Add(root)` records a root that was read with reduced guarantees, and
`Report(diagnostics)` turns the record into one information diagnostic (SBM3018) that names the folders, or nothing when
there is none.

`ConfinedFiles` is a `static class`; it is stateless and thread-safe.

#### Key Methods

**DirectoryExists**: Checks whether a folder inside a root exists and is allowed.

- *Parameters*: `string root`; `string relativePath` (untrusted); `FileAccessReport? report`.
- *Returns*: `bool` — true when the folder exists inside the root and no confinement rule refuses it.

**ReadFile**: Reads a file of a package folder with a reader that runs while the file is open.

- *Parameters*: `PackageFolder folder`; `string relativePath` (untrusted); `Func<Stream, T> read`; `FileAccessReport?
  report`.
- *Returns*: `T?` — the result of the reader, or null when the file is missing, outside the folder or refused.

**ListFiles**: Lists the names of the files directly inside a package folder, in ordinal order, as an empty list when
the folder cannot be listed. A link counts as a file in a listing, and reading it decides.

**ListDirectories**: Lists the names of the folders directly inside a folder of a root (untrusted relative path,
checked lexically first), in ordinal order, as an empty list when the folder is missing, outside the root or refused.
The nuspec detector uses it to find the version folders of a package (decision D34).

**FindFiles**: Finds the files below a folder of a package folder (`.` or an empty path is the package folder itself),
recursively, whose name a predicate accepts, down to a maximum depth and at most a maximum count, as package-relative
paths with `/` separators in ordinal order. The walk itself is bounded (one walk for both targets): it stops as soon as
the maximum count of matches is found or a visit budget of entries is used up (the entries of a folder are read only up
to the budget), and a folder below the depth limit is not entered; `truncated` tells the caller that a limit cut the
search short, and the embedded SBOM detector reports it as SBM3029. On `net10.0` and `net11.0` the scope is opened once
and a link to a folder is not followed; on `netstandard2.0` the lexical check applies and every reparse point (a
symbolic link or a junction, file or folder) is skipped, and the search starts only at a folder that is none and is not
below one. The embedded SBOM detector uses it for the globs of decision D40.

#### Confined Reads

- **Pre-check, every target**: the lexical check `PackageMetadataResolver.ConfinedPath` rejects an empty path, control
  characters, a rooted path, a drive letter and any path that is not strictly inside the folder after normalization.
- **`net10.0` and `net11.0`** (`#if NET10_0_OR_GREATER`): the read then goes through a FileScope `Scope` rooted at the
  trusted package cache folder, not at the package folder, created per call with the `within` link mode and `ReadOnly`.
  The package folder path comes from the untrusted assets file, so a scope rooted at it could be moved by replacing the
  folder with a link between two reads. A link is followed only when its final target lies under the cache folder; a
  hard-linked file, a mount crossing and a path outside the root are refused, and the decision is made on the opened
  file and not on the path text, so a link swapped in after the check cannot redirect the read.
- **`netstandard2.0`**: the target has no FileScope, so the pre-check is joined by a refusal of every link (a reparse
  point: a symbolic link or a junction, file or folder) on the way (decision D46): `ReadFile` returns null for a file
  or a folder below the root that is a link, the listings skip a link and give nothing for a folder that is, or lies
  below, one, and `DirectoryExists` is false for such a folder. The check and the open are close together; the threat
  addressed is a malicious path, not an attacker who races the build, and a link that stays inside the folder is refused
  here although `net10.0` and `net11.0` follow it.

A refusal for a link, an escape or a hard link is reported like a missing file, so the existing diagnostics apply: the
engine reports SBM3003 for a package folder that is refused, the classifier leaves a payload file unattributed
(SBM3016), and a license file that is refused gives no license text (SBM3015 and SBM3010).

A root that FileScope refuses only because its file system is not classified as local (`NetworkRefused`: a network
share, a FUSE file system, the overlay file system of a container) is not a refusal of the data. The scope is created
again with the reduced-guarantees option, still in the `within` mode and read-only, so a build in a container keeps a
complete SBOM, and the folder is recorded in the `FileAccessReport` of the run. The engine turns the report into one
information diagnostic per generation, SBM3018. The reduced scope keeps the native operations, so a link, an escape or a
hard link is still refused in it; only the race and file-system guarantees that a non-local file system cannot give are
lost. The threat that the scope addresses is a malicious path in the assets file or the package data, not an attacker
who races the build. The internal test seam `ConfinedFiles.ScopeFactory` replaces the creation of a scope for the
current asynchronous flow, so that a test can force the refusal by classification; it is null in production.

#### Error Handling

- A path outside the folder, a link or hard link that leads outside it, and a missing file give null, false or an empty
  list; nothing throws for a hostile path.
- A scope that cannot be created (the root does not exist, or a rule other than the classification refuses it) gives the
  same result as a missing file.
- A root on a file system that FileScope cannot identify as local is read with reduced guarantees and reported once as
  SBM3018.

#### Dependencies

- **PackageMetadataResolver** — `ConfinedPath`, the lexical check.
- **FileScope** (OTS, `net10.0` and `net11.0` only) — the confined scope (see *FileScope Design*).
- **.NET BCL** — `Directory`, `File` and `Path`.
- **PathIdentity** and **BoundedReader** — the link test and the bounded read.

#### Callers

- **NuspecDetector** — lists the version folders of a package; **EmbeddedSbomDetector** — finds the SBOM files.
- **PackageMetadataResolver** — checks that a package folder exists and reads the nuspec, `.nupkg.metadata`, the license
  file and the notice file.
- **DependencyClassifier** — hashes the package files that attribute payload files.
- **GenerationEngine** — owns the `FileAccessReport` of the run, passes it to the callers and turns it into SBM3018.
