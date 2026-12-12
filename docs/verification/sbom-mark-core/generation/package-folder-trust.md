### PackageFolderTrust

#### Verification Approach

`PackageFolderTrust` is verified with unit tests in `Generation/PackageFolderTrustTests.cs`. The `TrustedFolders` and
`Select` tests call the unit directly with folders in a temporary folder, and the `Generate` tests run a whole
generation with `SbomGenerator.Generate` from a `PackageFixture` whose assets file names a folder that the build did not
configure, so that the effect on the packages that are read is proven. Nothing is mocked. The tests that depend on the
letter case of a path run where the platform decides it (case matters everywhere but Windows).

#### Test Environment

N/A - standard test environment. The package folders and the assets file are created in a temporary folder and deleted
after the test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A folder of the assets file is selected when it is a trusted folder, whatever its spelling, and with the trusted
  spelling.
- A folder that is outside, a subfolder or a parent of a trusted folder is skipped and reported once with SBM3021.
- A value that is not a usable path is skipped and reported with SBM3019.
- The opt-in selects every folder of the assets file.
- The trusted folders are the configured ones, the `NUGET_PACKAGES` folder and the default global packages folder,
  without duplicates.
- A generation whose assets file names only a folder that the build did not configure does not read the package
  metadata, and reports SBM3021 and SBM3003.

#### Test Scenarios

**PackageFolderTrust_Select_TrustedFolder_SelectedWhateverTheSpelling**,
**PackageFolderTrust_Select_UntrustedFolders_SkippedAndReportedOnce**,
**PackageFolderTrust_Select_TrustAssets_SelectsEveryFolder** and
**PackageFolderTrust_TrustedFolders_ConfiguredEnvironmentAndDefault**: A folder of the assets file is selected when it
is a trusted folder, whatever its spelling, and with the trusted spelling; an outside folder, a subfolder and a parent
of a trusted folder are skipped and reported once with SBM3021; the opt-in selects every folder; and the trusted folders
are the configured ones, without duplicates, and the default global packages folder. These scenarios are tested by the
four tests of the same names.

**PackageFolderTrust_Select_LinkAliasOfTrustedFolder_IsTrusted**,
**PackageFolderTrust_Select_LinkToUntrustedFolder_Refused** and
**PackageFolderTrust_Select_ShortNameOfTrustedFolder_IsTrusted**: A link to a trusted folder (the alias of `/var` and
`/private/var`, a junction) is the same folder, so it is selected with the trusted spelling and nothing is reported; a
link to a folder that is not trusted is refused with SBM3021; and on Windows a short name of a trusted folder is the
same folder as its long name (skipped where the volume has no short names). The link tests run on `net10.0` and
`net11.0` (`netstandard2.0` cannot resolve a link), the short-name test on every target, and all are in
`PathIdentityTests`.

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
