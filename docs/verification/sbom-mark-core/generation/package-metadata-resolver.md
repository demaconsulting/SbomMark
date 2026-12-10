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
- A package folder that only the assets file names is skipped with SBM3021 and not read, unless the caller passed it as
  a package folder of the NuGet configuration or trusts the assets file explicitly.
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

**PackageFolderTrust_Select_TrustedFolder_SelectedWhateverTheSpelling**,
**PackageFolderTrust_Select_UntrustedFolders_SkippedAndReportedOnce**,
**PackageFolderTrust_Select_TrustAssets_SelectsEveryFolder** and
**PackageFolderTrust_TrustedFolders_ConfiguredEnvironmentAndDefault** (`PackageFolderTrustTests.cs`): A folder of the
assets file is selected when it is a trusted folder, whatever its spelling, and with the trusted spelling; an outside
folder, a subfolder and a parent of a trusted folder are skipped and reported once with SBM3021; the opt-in selects
every folder; and the trusted folders are the configured ones, without duplicates, and the default global packages
folder. These scenarios are tested by the four tests of the same names.

**PackageFolderTrust_Select_InvalidPathValue_SkippedAndReported** and
**PackageFolderTrust_Select_CaseVariantFolder_NotTrustedWhereCaseMatters**: A `packageFolders` value that is not a
usable path is skipped and reported with SBM3019; where letter case matters (everywhere but Windows) a case variant of a
trusted folder is not trusted and is reported on its own, and a relative package path cannot reach the case-variant
sibling of the package folder. These scenarios are tested by the two tests of the same names.

**PackageFolderTrust_Generate_FolderOnlyInAssetsFile_NotReadAndReported**,
**PackageFolderTrust_Generate_ConfiguredFolder_ReadWithoutWarning**,
**PackageFolderTrust_Generate_AssetsNameDecoyFolder_DecoyNotRead** and
**PackageFolderTrust_Generate_TrustAssetsOption_ReadWithoutWarning**: A generation whose assets file names a folder that
the build did not configure reports SBM3021 and SBM3003 and does not read the package metadata; the configured folder
(with a trailing separator) is read without a warning; a decoy folder named by the assets file is refused when another
folder is configured; and the explicit option reads the folder of the assets file. These scenarios are tested by the
four tests of the same names.
