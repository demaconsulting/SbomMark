## FileScope

This document describes the integration and usage design for the `FileScope` OTS software item (the NuGet package
`DemaConsulting.FileScope`, a DEMA Consulting library for safe file access).

### Purpose

FileScope confines the reads of paths that come from untrusted data to a folder (decision D12). SbomMarkCore uses it
for the files of a restored package folder that the assets file, the nuspec and the package contents name: the package
folder, the nuspec, the license file, the notice file and the files that are hashed to attribute payload files to a
package. The lexical check of `PackageMetadataResolver.ConfinedPath` cannot see a symbolic link, a junction or a hard
link inside the folder that leads outside it; FileScope decides on the file that was opened instead of on the path text.

### Features Used

- **Contained scope**: `Scope.Create` with the `within` link mode, one root (the trusted package cache folder), and
  `ReadOnly`, so that nothing can be written. A link is followed only when its final target lies under the root.
- **Reads**: `TryOpenRead`, `TryGetInfo` (to tell a folder from a file) and `TryList` (to find the first `NOTICE` and
  `*.nuspec` file), all of which return the refusal as a decision instead of throwing.
- **Refusals**: a link out of the folder, a hard-linked file, a mount crossing, a folder that is not on a local file
  system (`NetworkRefused`) and a path outside the root.

### Integration Pattern

The core library references `DemaConsulting.FileScope` with a conditional `PackageReference` for `net10.0` and
`net11.0` only, because the package targets nothing older. The pinned version is a prerelease, so a stable SbomMark
package cannot ship before FileScope has a stable release (NuGet warning NU5104; see the roadmap). The `netstandard2.0`
build does not reference it and keeps the lexical confinement. The MSBuild extension needs nothing more: its task runs
the bundled `net10.0` or `net11.0` tool out of process (decision D9), and the tool carries FileScope.

The internal helper `ConfinedFiles` is the only code that calls FileScope, behind `#if NET10_0_OR_GREATER`. It applies
`ConfinedPath` first, as a pre-check that works on every target, and then reads through a short-lived scope rooted at
the trusted package cache folder (not at the package folder, whose path came from the untrusted assets file). A refusal
for a link, an escape or a hard link, and a root that FileScope cannot use, give the same result as a missing file
(null, false or an empty list), so the existing diagnostics apply: SBM3003 when the package folder is refused, SBM3016
when a payload file cannot be attributed, SBM3015 and SBM3010 when a license cannot be read. The one new diagnostic is
SBM3018 (information), for a root that is refused only because of its file system classification (see *Known Gaps*).
No type of FileScope appears in the public API of the core library. The integration tests of the package are in the
fixed OTS test project (`test/OtsSoftwareTests/FileScopeTests.cs`), which references the package at the same version
(for `net10.0` and `net11.0` only) and calls the scope directly.

The payload of the `.nupkg` is read in memory from the zip archive and is never extracted to disk, so the entry paths
of decision D12 need no scope; they stay under the lexical rules (SBM3012).

### Known Gaps

- FileScope accepts a root only on a file system that it positively identifies as local. A package cache on a network
  share, a FUSE file system or the overlay file system of a container is refused with `NetworkRefused`. Dropping those
  packages would quietly degrade the SBOMs of container builds, so `ConfinedFiles` opens such a root again with
  `AcceptReducedGuarantees` (still `within` and read-only) and the run reports one information diagnostic, SBM3018.
  Nothing else is accepted that way: a link, an escape or a hard link stays refused, and so does a platform without
  race-safe operations. FileScope has no public seam to force the classification, so the tests replace the creation of
  the scope through the internal test seam `ConfinedFiles.ScopeFactory`; on a real overlay file system the behavior is
  checked by hand (see the verification document).
- FileScope has no read-only link mode of its own; the closest supported combination is the `within` mode with
  `ReadOnly`, which is what is used.
