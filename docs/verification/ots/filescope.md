## FileScope Verification

This document provides the verification evidence for the FileScope OTS software item.
Requirements for this OTS item are defined in the FileScope OTS Software Requirements document.

### Required Functionality

FileScope (`SbomMark-OTS-FileScope-Confinement`) shall confine the reads of untrusted package paths to the package
folder on `net10.0` and `net11.0`: a legitimate file is read as before, and a symbolic link, a junction or a hard link
that leads outside the folder is refused.

### Verification Approach

FileScope is a runtime dependency, so it is verified by integration tests in the fixed OTS test project
(`test/OtsSoftwareTests/FileScopeTests.cs`), which call FileScope directly the way the core library uses it: a read-only
`Scope` in the `within` link mode over a temporary root. The tests plant a link that leads outside the root and prove
that the file is not read, while a legitimate file and a link that stays inside are. The same behavior is also proven
through the core library, its only user, by the tests of the `ConfinedFiles` unit (see *ConfinedFiles Verification*),
which build package folders on disk. All of them run in the `net10.0` and `net11.0` test runs; the `net481` run has no
FileScope, and only the lexical tests of the core library apply to it. A symbolic link needs a privilege on Windows, so
those tests skip where it is not held and run on Linux and on the Windows CI agents; in continuous integration they fail
instead of skipping. The hard-link tests create the link with `mklink /H` or `ln` and run everywhere.

### Test Scenarios

**Integration Tests of FileScope**: These scenarios are tested in `FileScopeTests.cs`.

- A scope reads a nested file, lists a folder, reports the kind of an entry, and opens neither a missing file nor a path
  that leaves the root. This scenario is tested by `FileScope_Scope_FilesInsideRoot_ReadListedAndOutsideNotOpened`.
- A symbolic link to a file outside the root is refused and a symbolic link that stays inside is followed. This scenario
  is tested by `FileScope_Scope_SymbolicLinks_OutsideRefusedInsideFollowed`.
- A link to a folder outside the root (a junction on Windows, a symbolic link elsewhere) is not entered. This scenario
  is tested by `FileScope_Scope_FolderLinkOutsideRoot_NotEntered`.
- A hard link to a file outside the root is refused. This scenario is tested by
  `FileScope_Scope_HardLinkToOutsideFile_Refused`.
- A scope that accepts reduced guarantees still refuses a hard link that leads outside the root. This scenario is tested
  by `FileScope_Scope_ReducedGuarantees_HardLinkOutsideStillRefused`.

The scenarios below are tested through the core library.
**Legitimate Files**: A nested file is read with its text, a missing file and a path that leaves the folder give null,
and a missing package folder is not found. This scenario is tested by `ConfinedFiles_ReadFile_LegitimateFile_ReadsText`.

**Link Inside the Folder**: A symbolic link whose target is inside the folder is followed. This scenario is tested by
`ConfinedFiles_ReadFile_SymbolicLinkInsideFolder_ReadsTarget`.

**File Link Out of the Folder**: A license file and a notice file that are symbolic links to a file outside the folder
are not read. This scenario is tested by `ConfinedFiles_ReadFile_FileSymbolicLinkEscapesFolder_Refused`.

**Folder Link Out of the Folder**: A folder link inside the package folder, and a package folder that is itself a link
to a folder outside the cache, are not entered. This scenario is tested by
`ConfinedFiles_ReadFile_FolderSymbolicLinkEscapesFolder_Refused`.

**Nuspec Link**: A nuspec that is a symbolic link to a file outside the folder is not read; the package is found without
a nuspec. This scenario is tested by `PackageMetadataResolver_Resolve_NuspecSymbolicLinkEscapesFolder_NuspecNotRead`.

**Hard Link**: A hard link inside the folder to a file outside it is refused for the license file and the notice file.
This scenario is tested by `ConfinedFiles_ReadFile_HardLinkToOutsideFile_Refused`.

**Package Folder Replaced After Resolve**: A package resolves, and its folder is then replaced by a link (a junction on
Windows, a symbolic link elsewhere) to an outside folder that holds a license and a notice file; the license file, the
notice file and the listing are not read, because the boundary is the package cache folder and not the folder that the
untrusted assets file named. This scenario is tested by
`ConfinedFiles_ReadFile_PackageFolderReplacedByLinkAfterResolve_Refused`.

**Junction**: A Windows junction inside the package folder that points outside it is not entered, and a junction that
stays inside is followed. This scenario is tested by `ConfinedFiles_ReadFile_FolderJunctionEscapesFolder_Refused`.

**Payload Attribution**: A package file that is a hard link or a symbolic link to a file outside the folder does not
attribute the payload file with the same bytes to the package, and the payload file is reported (SBM3016). These
scenarios are tested by `SbomGenerator_Generate_PackageFileIsHardLinkToOutsideFile_NotAttributed` and
`SbomGenerator_Generate_PackageFileIsSymbolicLinkToOutsideFile_NotAttributed`.

**File System Not Classified as Local**: FileScope offers no public seam to force the classification, so the tests
replace the creation of the scope with `ConfinedFiles.ScopeFactory`, which refuses a root with `NetworkRefused` unless
reduced guarantees are accepted, as FileScope does for an overlay file system.

- A legitimate file is then read through the reduced scope, and the folder is recorded and becomes one information
  diagnostic, SBM3018. This scenario is tested by
  `ConfinedFiles_ReadFile_RootRefusedByClassification_ReadsReducedAndReports`.
- A hard link and a symbolic link that lead outside the folder are still refused in the reduced scope. These scenarios
  are tested by `ConfinedFiles_ReadFile_RootRefusedByClassificationAndHardLink_StillRefused` and
  `ConfinedFiles_ReadFile_RootRefusedByClassificationAndSymbolicLink_StillRefused`.
- A whole generation from such a package cache resolves the package, attributes its payload file, reports no SBM3003 or
  SBM3016 and exactly one SBM3018. This scenario is tested by
  `SbomGenerator_Generate_PackageCacheNotClassifiedLocal_CompleteWithOneInformation`.

**Manual Check on a Real Overlay File System**: In a Docker container whose package cache is in the container file
system (not a mounted volume), run `sbommark generate` for a package with dependencies. The SBOM lists every dependency
with its license, and the output holds one SBM3018 information diagnostic that names the cache folder.
