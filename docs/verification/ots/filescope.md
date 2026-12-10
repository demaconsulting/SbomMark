## FileScope Verification

This document provides the verification evidence for the FileScope OTS software item.
Requirements for this OTS item are defined in the FileScope OTS Software Requirements document.

### Required Functionality

FileScope (`SbomMark-OTS-FileScope-Confinement`) shall confine the reads of untrusted package paths to the package
folder on `net10.0` and `net11.0`: a legitimate file is read as before, and a symbolic link, a junction or a hard link
that leads outside the folder is refused.

### Verification Approach

FileScope is a runtime dependency, so it is verified through the core library, which is its only user: the tests build
package folders on disk, plant a link that leads outside, and prove that the file is not read while a legitimate file
and a link that stays inside are. They run in the `net10.0` and `net11.0` test runs; the `net481` run has no FileScope
and only the lexical tests apply to it. A symbolic link needs a privilege on Windows, so those tests skip where it is
not held and run on Linux and on the Windows CI agents. The hard-link tests create the link with `mklink /H` or `ln` and
run everywhere.

### Test Scenarios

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
