### ConfinedFiles

#### Verification Approach

`ConfinedFiles` is verified with unit tests in `Generation/ConfinedFilesTests.cs`. The tests use a package cache that
the `PackageFixture` writes in a temporary folder, call the unit directly and through
`PackageMetadataResolver.ReadFileText` and `ReadNoticeText`, and plant links with the platform (a symbolic link, a hard
link with `mklink /H` or `ln`, a junction with `mklink /J`) to prove that a link leading outside the package folder is
not read. The lexical rules are also verified by the `PackageMetadataResolver` tests (see *PackageMetadataResolver
Verification*). Nothing is mocked, except that the file system classification, which no real folder of a test machine
can produce, is forced through the internal test seam `ConfinedFiles.ScopeFactory`.

The link tests of `ConfinedFilesTests`, `UntrustedPackageDataTests` and `PathIdentityTests` run on `net10.0` and
`net11.0`, where FileScope confines the reads and folder identity resolves links (decisions D46 and D52). They skip on a
developer machine that cannot create the link (a symbolic link needs a privilege on Windows; a junction does not); in
continuous integration they fail instead of skipping. FileScope itself is verified by integration tests in
`OtsSoftwareTests` (see *FileScope Verification*), which also lists these scenarios.

#### Test Environment

N/A - standard test environment. The package cache is created in a temporary folder and deleted after the test. A link
test needs the platform to allow the link.

#### Acceptance Criteria

- All unit tests pass with zero failures (a skipped link test is allowed only outside continuous integration).
- A legitimate nested file is read, a missing file and a path that leaves the package folder give null.
- Files at the folder root are listed in ordinal order, and a folder is not listed as a file.
- On `net10.0` and `net11.0`, a symbolic link, a junction or a hard link that leads outside the package folder is not
  read, a package folder that is replaced by a link after it was resolved is not read, and a link that stays inside is
  followed. On every target framework a link that leads outside is not read, listed or entered.
- A path is inside a boundary by physical identity, and two spellings of one folder are one folder.
- A stream above a size limit is refused after one byte more than the limit.
- A UTF-8 byte order mark at the start of a text input is skipped once by the decoder that the readers share.
- A root that FileScope refuses only for its file system classification is read with reduced guarantees and reported
  once as SBM3018, and a link, an escape or a hard link is still refused there.

#### Test Scenarios

**ConfinedFiles_ReadFile_LegitimateFile_ReadsText**: A nested file is read with its text (line endings normalized), and
a missing file and a path that leaves the folder give null. This scenario is tested by
`ConfinedFiles_ReadFile_LegitimateFile_ReadsText`.

**ConfinedFiles_ListFiles_FolderWithFilesAndFolder_ListsFilesInOrdinalOrder**: A package folder holds files and a
folder; the listing names the files in ordinal order, and a missing folder lists nothing. This scenario is tested by
`ConfinedFiles_ListFiles_FolderWithFilesAndFolder_ListsFilesInOrdinalOrder`.

**Link tests**: A symbolic link inside the folder is followed; a file link, a folder link, a hard link and a junction
that lead outside are refused; a nuspec that is a link to an outside file is not read; and a package folder that is
replaced by a link after it was resolved is not read. These scenarios are tested by
`ConfinedFiles_ReadFile_SymbolicLinkInsideFolder_ReadsTarget`,
`ConfinedFiles_ReadFile_FileSymbolicLinkEscapesFolder_Refused`,
`ConfinedFiles_ReadFile_FolderSymbolicLinkEscapesFolder_Refused`,
`PackageMetadataResolver_Resolve_NuspecSymbolicLinkEscapesFolder_NuspecNotRead`,
`ConfinedFiles_ReadFile_HardLinkToOutsideFile_Refused`,
`ConfinedFiles_ReadFile_PackageFolderReplacedByLinkAfterResolve_Refused` and
`ConfinedFiles_ReadFile_FolderJunctionEscapesFolder_Refused`.

**Links (decision D46)**: A junction (a symbolic link where junctions do not exist) in the package
folder that leads outside is not entered, listed or searched, a real file next to it is still read, and a symbolic link
to a file that leads outside is not read as a license or notice text (the
file-link test is skipped where the account cannot create a symbolic link, and fails in continuous integration). These
scenarios are tested by `ConfinedFiles_Links_OutOfPackageFolder_NeverRead` and
`ConfinedFiles_FileLink_OutOfPackageFolder_NeverRead` (class `UntrustedPackageDataTests`).

**Bounded reads (decision D46)**: A stream that states a length of zero and delivers more than the limit is refused
after one byte more than the limit, a stream at the limit is read, a nuspec above 4 MiB is an `XmlException`, and a
license text above 4 MiB is null. These scenarios are tested by
`BoundedReader_ReadBytes_LimitIsEnforcedOnDeliveredBytes`, `NuspecInfo_Parse_AboveLimit_Refused` and
`PayloadReader_ReadText_AboveLimit_Null`.

**Byte order mark (issue 96)**: The decoder of the UTF-8 text inputs skips one byte order mark at the start of a
content, leaves a second mark, a partial mark and a mark inside the content as they are, and decodes an empty content
and a content that holds only the mark to an empty text. These scenarios are tested by
`Utf8Text_Decode_LeadingByteOrderMark_SkippedOnce` and `Utf8Text_ByteOrderMarkLength_MarkedPartialAndEmpty` (class
`Utf8TextTests`).

**Identity (decision D46)**: A folder below a boundary, the boundary itself and a missing folder below it are contained
and a sibling with the same name prefix is not; a folder that is a link out of the boundary, and a folder below such a
link, are not contained, on every target; two spellings of one folder are the same, and a short name of a Windows folder
is the same as its long name. These scenarios are tested by `PathIdentity_IsContained_PlainFolders_ByPath`,
`PathIdentity_IsContained_LinkLeadsOut_NotContained`, `PathIdentity_Same_SpellingsOfOneFolder` and
`PackageFolderTrust_Select_ShortNameOfTrustedFolder_IsTrusted` (class `PathIdentityTests`).

**Payload attribution**: A package file that is a hard link or a symbolic link to a file outside the folder does not
attribute the payload file with the same bytes to the package, and the payload file is reported (SBM3016). These
scenarios are tested by `SbomGenerator_Generate_PackageFileIsHardLinkToOutsideFile_NotAttributed` and
`SbomGenerator_Generate_PackageFileIsSymbolicLinkToOutsideFile_NotAttributed`.

**ConfinedFiles_ReadFile_RootRefusedByClassification_ReadsReducedAndReports**: A legitimate file is read through the
reduced scope, and the folder is recorded and becomes one information diagnostic, SBM3018. This scenario is tested by
`ConfinedFiles_ReadFile_RootRefusedByClassification_ReadsReducedAndReports`.

**ConfinedFiles_ReadFile_RootRefusedByClassificationAndHardLink_StillRefused** and
**ConfinedFiles_ReadFile_RootRefusedByClassificationAndSymbolicLink_StillRefused**: A hard link and a symbolic link that
lead outside the folder are still refused in the reduced scope. These scenarios are tested by the two tests of the same
names.

**SbomGenerator_Generate_PackageCacheNotClassifiedLocal_CompleteWithOneInformation**: A whole generation from a package
cache that is not classified as local resolves the package, attributes its payload file, reports no SBM3003 or SBM3016
and exactly one SBM3018. This scenario is tested by
`SbomGenerator_Generate_PackageCacheNotClassifiedLocal_CompleteWithOneInformation`.

**ConfinedFiles_ListDirectories_VersionFolders_ListedInOrdinalOrder**: The version folders of a package are listed in
ordinal order, a file next to them is not, and a missing folder, a path that leaves the root and a rooted path give
nothing. This scenario is tested by `ConfinedFiles_ListDirectories_VersionFolders_ListedInOrdinalOrder`.

**ConfinedFiles_FindFiles_RecursiveWithLimits_FindsMatchingFilesInOrder**: The files that a predicate accepts are found
at every depth below the folder, as package-relative paths in ordinal order; a lower depth limit leaves out the deeper
file, a count limit cuts the list, a cut is reported as truncated (and an exact fit is not), and a missing folder or a
path that leaves the package folder gives nothing. This scenario is tested by
`ConfinedFiles_FindFiles_RecursiveWithLimits_FindsMatchingFilesInOrder`.

**ConfinedFiles_FindFiles_HostileTree_StopsAtTheBudget**: A folder with 300 files and a chain of 20 folders is not
scanned beyond the visit budget or the depth limit, and the cut is reported. This scenario is tested by
`ConfinedFiles_FindFiles_HostileTree_StopsAtTheBudget`.

**ConfinedFiles_FindFiles_WholePackageFolder_RootFilesAndLimits**: `.` and an empty path search the package folder
itself; the files at the root are found without a leading separator, and the count limit applies to them. This scenario
is tested by `ConfinedFiles_FindFiles_WholePackageFolder_RootFilesAndLimits`.

**ConfinedFiles_FindFiles_FolderLinkBelowFolder_NotFollowed**: A junction (a symbolic link where junctions do not exist)
below the searched folder that points outside the package folder is not followed;
the test is skipped where a link cannot be created, and fails in continuous integration. This scenario is tested by
`ConfinedFiles_FindFiles_FolderLinkBelowFolder_NotFollowed`.

**ConfinedFiles_ListSubfolders_DirectFoldersOnly_OrdinalOrder**: The folders directly inside a folder of packages are
listed in ordinal order, without files and without deeper folders, and a missing folder lists nothing. This scenario is
tested by the test of the same name (in `ConfinedFilesSubfolderTests`).
