### PackageMetadataResolver

#### Verification Approach

`PackageMetadataResolver` and its helper `NuspecInfo` are verified with unit tests in `GenerationUnitTests.cs`. The
tests use a package cache that the `PackageFixture` writes (a package folder with a nuspec and a `.nupkg.metadata`), and
the real `NuspecInfo`. The nuspec parser is also exercised by every other test that reads a nuspec. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The package cache is created in a temporary folder and deleted after the test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A cached package resolves with its nuspec and source feed; a package that is not in any folder resolves to nothing.
- The distribution URL and the file name are in the lowercase flat container form.
- A file path that leaves the package folder is not read.
- On `net10.0` and `net11.0`, a symbolic link, a junction or a hard link inside the package folder that leads outside it
  is not read either.

#### Test Scenarios

The scenarios of `ConfinedFilesTests.cs` are listed under *FileScope* in the OTS verification documents; the link tests
skip where the platform cannot create a symbolic link.

**ConfinedFiles_ListFiles_FolderWithFilesAndFolder_ListsFilesInOrdinalOrder**: A package folder holds two files and a
folder; the listing names the two files in ordinal order, and a missing folder lists nothing. This scenario is tested by
`ConfinedFiles_ListFiles_FolderWithFilesAndFolder_ListsFilesInOrdinalOrder`.
**PackageMetadataResolver_Resolve_CachedPackage_ReadsNuspecAndSource**: A package `Some.Pkg` from a private feed is
resolved; its nuspec authors are `Someone`, it is not from nuget.org, a library with another path resolves to null, the
file name is `some.pkg.1.2.3.nupkg` and the distribution URL is
`https://api.nuget.org/v3-flatcontainer/some.pkg/1.2.3/some.pkg.1.2.3.nupkg`. This scenario is tested by
`PackageMetadataResolver_Resolve_CachedPackage_ReadsNuspecAndSource`.

**PackageMetadataResolver_ReadFileText_PathOutsideFolder_ReturnsNull**: A file `secret.txt` exists above the package
folder; reading `../../secret.txt` from the package folder returns null. This scenario is tested by
`PackageMetadataResolver_ReadFileText_PathOutsideFolder_ReturnsNull`.
