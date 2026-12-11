### AssetsDetector

#### Verification Approach

`AssetsDetector` has no unit test class: it needs a package, package folders and assets files, so it is verified through
whole generations. The golden files of the release before detectors are the proof that the move behind the detector
contract changed nothing: `SbomMarkCore_Generate_GoldenFile_MatchesOnAllPlatforms` generates the tool-shaped fixture,
asserts that every dependency records `project-assets`, removes that one property and compares both formats with the
unchanged golden files. The Generation subsystem tests, which were written for the engine, keep proving the restore
graph, the project references and the diagnostics.

#### Test Environment

N/A - standard test environment. The fixtures are created in a temporary folder.

#### Acceptance Criteria

- All tests pass with zero failures.
- The output without the property `sbommark:detector` equals the output of the release before detectors (the unchanged
  golden files), in both formats.
- Every component that the detector found records `project-assets`, in a CycloneDX property and in an SPDX comment line.
- The graph is the union over the bindings.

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
