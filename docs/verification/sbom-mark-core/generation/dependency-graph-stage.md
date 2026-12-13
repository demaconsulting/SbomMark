### DependencyGraphStage

#### Verification Approach

The stage is verified through the two engines that call it. It was extracted from `GenerationEngine` in a refactor that
changed no behavior, and that is the first thing that the tests prove: the golden documents and the tests of the package
and the folder engines (`Generation/GenerationIntegrationTests.cs`, `Generation/FolderGenerationTests.cs` and
`Generation/FolderEngineTests.cs`) passed unchanged before any new behavior was added. The new behavior that the stage
carries (the components of unresolved dependencies, the linkage property and the notices of a linked package) is
verified with the whole generations of `Generation/PackagesConfigDetectorTests.cs`.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All tests pass with zero failures, and the golden documents of the package engine are byte-identical.
- A folder, an installer payload and a package get the same kinds of components, files and relationships from the same
  graph.
- A binary that nothing attributes is SBM3016.
- A dependency that no folder holds is a component without a version with its range, and is not reported as SBM3017.

#### Test Scenarios

**SbomMarkCore_Generate_GoldenFile_MatchesOnAllPlatforms**: The generated package document is byte-identical to the
golden file. This scenario is tested by the test of the same name.

**GenerationSubsystem_Folder_BothFormatsRoundTrip** and **FolderEngine_Generate_UnclaimedBinary_WarnsSbm3016**: A folder
is described through the stage, and a binary that no component owns is reported. These scenarios are tested by the tests
of the same names.

**PackagesConfigDetector_FolderAndInstallerSubjects_ListThePackages**: The packages of a list are components of a folder
and of an installer, with their files, edges and linkage. This scenario is tested by the test of the same name.

**PackagesConfigDetector_UninstalledDependency_UnmatchedComponentWithUnknownCompleteness**: The component without a
version of a dependency that is not installed. This scenario is tested by the test of the same name.

**PayloadOwnership_SiblingProjectWithUnsetRestoreVersion_TakesVersionOfNuspecDependency** and
**PayloadOwnership_SiblingProjectWithRealVersionOutsideRange_StillWarns**: A sibling project whose restore recorded
`0.0.0` has the version that the nuspec declares for it, a purl, and no SBM3014, SBM3017 or SBM7204; a restore that
recorded a real version outside the range is still SBM3014. These scenarios are tested by the tests of the same names
(decision D48).

**PayloadOwnership_FeedOfPackage_OnlyWebFeedIsRepositoryUrl**: Packages from a folder, a file URI, a share, nuget.org
and a web feed with credentials: only the web feed is a `repository_url`, without credentials, query and fragment. This
scenario is tested by the test of the same name.

**PayloadOwnership_BundledInternalLibrary_HasGenericPurlAndHash**,
**PayloadOwnership_BundledInternalLibraryInTwoFrameworkFolders_HasHashOfIdenticalCopies** and
**PayloadOwnership_BundledInternalLibraryWithDifferentFrameworkCopies_HasNoHash**: A bundled first-party library that is
not published has the purl `pkg:generic/{name}@{version}` and the release version. It has the SHA-512 of its assembly
when the payload holds one `.dll` of it, or identical copies in the folders of two target frameworks; when the copies
differ it has no component hash (SBM7208 stays). These scenarios are tested by the tests of the same names.
: A binary that the `files` glob of a component
or of an override moves to a component is not reported, while a binary that no decoration names, or that only an
override that matches no component names, still is. These scenarios are tested by
`DecorationGeneration_Generate_FilesAttributedByDecoration_NoSbm3016` and
`DecorationGeneration_Generate_OverrideMatchingNothing_StillSbm3016`.
