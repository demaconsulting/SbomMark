### PackagesConfigDetector

#### Verification Approach

The detector is verified with whole generations through `SbomGenerator.Generate` in
`Generation/PackagesConfigDetectorTests.cs` on synthetic fixtures with the shape of a firmware application that is
shipped as a content-only package (`Generation/FirmwareScenarios.cs`, invented names): a package with flash images and
scripts and no dependencies in its nuspec, a `packages.config` that lists four native packages with the framework
`native` and no `userInstalled`, platform packages that hold static libraries (`.a`) and a nuspec group `native0.0` on
their headers packages, headers packages that hold only headers, and the SPDX 2.2 SBOM of one platform package (a swid
root with the real version, vendored code as `CONTAINS`, the toolchain as `BUILD_TOOL_OF`). The packages are installed
in a `packages` folder beside the file in both layouts (`{id}` as `nuget install -x` leaves them, and `{id}.{version}`);
the repository has a `.git` folder. The file reader and the folder locator have their own unit tests
(`PackagesConfigFileTests.cs` and `PackagesFolderLocatorTests.cs`); the choice of the dependency group is tested
directly with `PackagesConfigDetector.SelectDependencies`.

#### Test Environment

N/A - standard test environment. The files and folders are created in a unique temporary folder and deleted after each
test. The test of the repository boundary needs no `.git` or solution above the temporary folder for the case that it
creates itself; no test depends on the absence of one elsewhere.

#### Acceptance Criteria

- All tests pass with zero failures.
- Every listed entry is a direct dependency of the subject, the edges are the dependencies of the nuspec of the platform
  packages, and the SBOM of the platform package is merged beneath it without its build tools.
- The platform packages are `static`, the headers packages `embedded-source`, both with the basis `package-content`, and
  SBM3039 counts four packages.
- A folder that holds another version than the file lists is SBM3037 and is not used; an installed package that is not
  listed is walked and is not direct; a dependency that is not installed is a component without a version with its
  range, and its dependent and the subject are unknown.
- With `userInstalled` entries only those are direct; a development dependency is development and is left out when build
  dependencies are off.
- A folder and an installer payload give the same packages and the identity of their own kind.
- A shared library of a native package that equals a payload file is `dynamic` with the basis `payload`.
- The detector does not run without a named file, and naming it without one is SBM3028.

#### Test Scenarios

**PackagesConfigDetector_FirmwarePackage_VersionlessLayout_FullSbom** and
**SbomMarkCore_Generate_FirmwarePackageWithPackagesConfig_FullSbomInBothFormats**: Story B end to end, in the model and
in both formats (SPDX `STATIC_LINK` from the subject to the platform packages and `DEPENDS_ON` to the headers, CycloneDX
properties). These scenarios are tested by the tests of the same names.

**PackagesConfigDetector_VersionedLayout_SameGraphAsVersionless**: The layout `{id}.{version}` gives the same components
and relationships. This scenario is tested by the test of the same name.

**PackagesConfigDetector_FolderAndInstallerSubjects_ListThePackages**: A folder and the payload of an installer are
described from the same list. This scenario is tested by the test of the same name (a theory with both subjects).

**PackagesConfigDetector_VersionlessFolderWithOtherVersion_MismatchReported**,
**PackagesConfigDetector_UnlistedInstalledDependency_WalkedFromNuspec**,
**PackagesConfigDetector_UninstalledDependency_UnmatchedComponentWithUnknownCompleteness** and
**PackagesConfigDetector_ListedVersionOutsideRange_ReportedAndEdgeKept**: The folder of another version, the walk into
the packages that are installed but not listed, the dependency that is not installed, and the version outside the range
of its dependent. These scenarios are tested by the tests of the same names.

**PackagesConfigDetector_UserInstalledEntries_AreTheDirectDependencies** and
**PackagesConfigDetector_DevelopmentDependency_DevelopmentScope**: The direct entries and the development scope. These
scenarios are tested by the tests of the same names.

**PackagesConfigDetector_NodeOfTheRestoreGraph_DependenciesStillRead** and
**PackagesConfigDetector_SameVersionForSeveralFrameworks_GroupsOfEachFrameworkRead**: The dependencies of a package that
the restore graph already made are read from the packages folder, and an id and version that is listed for two
frameworks has the edges of both groups, each once. These scenarios are tested by the tests of the same names.

**PackagesConfigDetector_ListWithoutEvidence_SubjectCompletenessUnknown** and
**PackagesConfigDetector_ExcludedUnresolvedEntry_SubjectCompletenessStaysUnknown**: A missing, malformed or unusable
file leaves the dependencies of a package and of a folder unknown, and a listed package that the options leave out of
the output and whose folder is missing still does. These scenarios are tested by the tests of the same names.

**PackagesConfigDetector_ListingCutOffInSubfolder_UnknownCompletenessAndReported** and
**PackagesConfigDetector_ListingCutOffAtRoot_LimitAppliesToEveryLevel**: A limit on the files of a package applies to
the root and to the sub-folders; a cut-off listing is SBM3036 and the package is unknown, one within the limit is not.
These scenarios are tested by the tests of the same names.

**PackagesConfigDetector_SelectDependencies_ExactThenUngroupedThenUnion** and
**PackagesConfigDetector_NoMatchingGroup_CombinedWithSbm3038AndUnknownCompleteness**: The exact group (with the native
names as one), the dependencies outside any group, the union with SBM3038 and unknown completeness, and the empty
matching group. These scenarios are tested by the tests of the same names.

**PackagesConfigDetector_BadFileAndMissingFolder_ReportedAndRunContinues**,
**PackagesConfigDetector_NamedPackagesDirectory_IsUsed** and
**PackagesConfigDetector_NoFileNamed_DoesNotRunAndNamedIsIgnored**: A missing, a malformed and a folderless file, a
named packages folder (and one that does not exist), and no named file. These scenarios are tested by the tests of the
same names.

**PackagesConfigDetector_SharedLibraryInPayload_DynamicWithPayloadBasis**: The payload evidence of a shared library and
the SBM3016 report of a binary that nothing attributes. This scenario is tested by the test of the same name.

**PackagesConfigFile_Read_Attributes_ReadInFileOrder**,
**PackagesConfigFile_Read_BadAndRepeatedEntries_ReportedAndSkipped**, **PackagesConfigFile_Read_UnusableFile_Refused**,
**PackagesConfigFile_Read_FileOverTheLimit_Refused**, **PackagesConfigFile_Read_AboveLimitOrMissing_ReportsSbm3036**
and **PackagesConfigFile_IsPackageId_OnlyNuGetCharacters**: The
reader, with the size limit enforced on the bytes of the opened stream (decision D46). These scenarios are tested by the
tests of the same names.

**PackagesFolderLocator_Locate_NamedFolder_WinsAndMissingIsReported**, **PackagesFolderLocator_Locate_DiscoveryOrder**,
**PackagesFolderLocator_Locate_NuGetConfig_NearestWinsMacrosAndOutsideIgnored**,
**PackagesFolderLocator_Locate_CandidateOutsideRepository_RefusedWithSbm3021** and
**PackagesFolderLocator_Boundary_GitThenSolution**: The discovery order, the nearest `nuget.config`, a macro that is not
expanded, a candidate outside the repository (SBM3021) and the repository boundary. These scenarios are tested by the
tests of the same names.

**PackagesFolderLocator_Locate_PackagesFolderIsLinkOutOfRepository_RefusedWithSbm3021** and
**PackagesFolderLocator_Locate_RepositoryPathThroughLinkOut_Refused**: A `packages` folder that is a link out of the
repository, and a `repositoryPath` that goes through a link out of it, are refused with SBM3021 although their paths are
inside the repository; the search goes on to the next candidate (decision D46). These scenarios are tested by the tests
of the same names (class `PathIdentityTests`; the junction needs no privilege on Windows, the symbolic link on Linux and
macOS needs none either).

**NuspecInfo_Parse_DependencyGroups_KeptInFileOrder**: The groups of a nuspec in file order, an empty group, and the
dependencies outside a group as one group. This scenario is tested by the test of the same name (in
`ConfinedFilesSubfolderTests`).

#### Extraction of `_manifest` by a restore

A `packages.config` restore and `nuget install` extract every file of a package except the parts of the package format
and keep the package file (the save mode `Defaultv2` of NuGet is `Nupkg | Files`), so the embedded SBOM is read from the
package folder and no fallback to the retained package is implemented (decision D42). This was settled from the NuGet
source, not by a run of `nuget.exe`; the fixtures reproduce that layout. A real restore of a package that carries
`_manifest/` is the check that the pilot of PR 14d makes.
