### AssetsDetector

#### Verification Approach

`AssetsDetector` has no unit test class: it needs a package, package folders and assets files, so it is verified through
whole generations. The golden files of the release before detectors are the proof that the move behind the detector
contract changed nothing: `SbomMarkCore_Generate_GoldenFile_MatchesOnAllPlatforms` generates the tool-shaped fixture,
asserts that every dependency records `project-assets`, removes that one property and compares both formats with the
unchanged golden files. The Generation subsystem tests, which were written for the engine, keep proving the restore
graph, the project references and the diagnostics. The restore graph of a folder (decision D45) is verified in
`Generation/FolderAssetsTests.cs` with synthetic fixtures: a framework-dependent publish folder with its assets file, a
single-file publish shape, and the output of a native project with the target `native,Version=v0.0`.

#### Test Environment

N/A - standard test environment. The fixtures are created in a temporary folder.

#### Acceptance Criteria

- All tests pass with zero failures.
- The output without the property `sbommark:detector` equals the output of the release before detectors (the unchanged
  golden files), in both formats.
- Every component that the detector found records `project-assets`, in a CycloneDX property and in an SPDX comment line.
- The graph is the union over the bindings.
- A binding without a target framework gives the only target of a folder's assets file, and the error SBM3002 when
  there is none or several; the packages of a native target are components with the linkage of their content.

#### Test Scenarios

**SbomMarkCore_Generate_GoldenFile_MatchesOnAllPlatforms**: Every dependency has the property, and without it both
formats equal their golden files. This scenario is tested by `SbomMarkCore_Generate_GoldenFile_MatchesOnAllPlatforms`.

**SbomMarkCore_Generate_DetectorProvenance_WrittenInBothFormats**: The CycloneDX file has the property name and the
value and the SPDX file has the line `sbommark:detector=project-assets`. This scenario is tested by
`SbomMarkCore_Generate_DetectorProvenance_WrittenInBothFormats`.

**GenerationSubsystem_MultiTfmAssets_UnionWithTfmProperty** and
**GenerationSubsystem_DetectorSelection_ExplicitStandardDetector_SameBytesAsDefault**: The graph is the union over two
bindings, and naming the detector gives the bytes of the default. These scenarios are tested by the two tests of the
same names.

**FolderAssets_Generate_PublishFolderWithAssets_AddsRestoreGraph**: A publish folder whose deps file lists the packages
gets their licenses and the detector `project-assets` from the restore graph, without a component listed twice, and the
dependencies of a project reference. This scenario is tested by the test of the same name.

**FolderAssets_Generate_BindingWithoutFramework_NeedsOneTarget**: A binding without a framework takes the only target,
the only target of a runtime identifier, and is SBM3002 for a file with several. This scenario is tested by the test of
the same name.

**FolderAssets_Generate_NativeProjectWithPackageReference_ListsNativePackages**: The output of a native build, with an
assets file whose only target is `native,Version=v0.0` (bound by `native`, by the long name and by none): the packages
are runtime dependencies with `static` and `embedded-source` linkage, a development dependency is build-time and can be
left out. This scenario is tested by the test of the same name, in the three forms.

**AssetsDetector_IsSafeEntry_AcceptsOnlyTheFolderOfThePackage**,
**SbomGenerator_Generate_AssetsPathNamesDecoyFolder_NotAttributed** and
**SbomGenerator_Generate_NuspecNamesAnotherPackage_NotAttributed**: A library is accepted only when its name is a
package id, its version a package version and its path, when it has one, exactly `id/version` (any case, normalized
version); a path of another folder, a parent segment, a rooted path, a drive, a backslash, a trailing separator and an
id that is a separator are refused. A path that names a decoy folder of the package cache gives no metadata for the
library (SBM3003) and the description and supplier of the decoy are not used; a folder whose nuspec names another
package, or whose version is another version or is not a package version at all (a version that cannot be parsed never
matches), gives no metadata either. These scenarios are tested by the tests of the same names and by
`SbomGenerator_Generate_NuspecWithWrongOrInvalidVersion_NotAttributed` (class `UntrustedPackageDataTests`).

**FolderAssets_Generate_MissingAssetsFile_ErrorSbm3001**: A file that does not exist is an error. This scenario is
tested by the test of the same name.
