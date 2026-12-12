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
