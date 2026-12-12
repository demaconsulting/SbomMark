### NuspecDetector

#### Verification Approach

The range resolution is verified directly with `NuspecDetector.LowestPresent` in `Generation/NuspecDetectorTests.cs`
(`NuspecDetector` needs only package folders for that). The detector as a whole is verified with whole generations in
`Generation/NativePackageTests.cs` on synthetic native packages that have the shape of hand-packed packages but invented
names: a Windows static library (a `.lib` and a `.pdb` per configuration, a targets file and a `native0.0` dependency
group on its headers package), an embedded variant (`.a` files and linker scripts) whose SBOM lists vendored code with
`CONTAINS` and the toolchain with `BUILD_TOOL_OF`, a firmware application that depends on it, and a headers-only package
with an empty group. The SBOMs of the packages are SPDX 2.2 documents with a swid root and the real version.

#### Test Environment

N/A - standard test environment. The package folders and packages are created in a temporary folder.

#### Acceptance Criteria

- All tests pass with zero failures.
- A range is resolved to the lowest version that is present and allowed, over the bounds of every range form, several
  folders and pre-release versions.
- The dependency is found, merged with its embedded SBOM and recorded with the provenance `embedded-sbom,nuspec`.
- The dependencies of the subject and of the found dependencies are unknown, and the information says so.

#### Test Scenarios

**NuspecDetector_LowestPresent_Range_ResolvesToLowestApplicableVersion**: Five versions of one package, a lookalike
package, and twelve range texts (minimum, exact, open and closed bounds, no range). This scenario is tested by the test
of the same name.

**NuspecDetector_LowestPresent_SeveralFolders_LowestVersionThenFirstFolder** and
**NuspecDetector_LowestPresent_IdThatIsNotAPackageId_NotFound**: The lowest version over three folders (one missing),
the first folder on a tie, a folder that is not a version, and ids that would name a path. These scenarios are tested by
the tests of the same names.

**NativePackage_PlatformWindows_NuspecDependencyWithEmbeddedSbomAndStaticLibraries**: The cache holds the version below
the range, the one that the range names and a later one; the middle one is found, its SBOM is merged without the build
tool, the four libraries are files of the subject without SBM3016, and SBM3034 and SBM3035 are reported. This scenario
is tested by the test of the same name.

**NativePackage_PlatformArm_StaticArchivesAndLinkerScriptsAreSubjectFiles**: The headers package is not in the cache:
the dependency is reported (SBM3003) and kept with its range. This scenario is tested by the test of the same name.

**NativePackage_FirmwareApp_VendoredComponentsMergedAndBuildToolsExcluded** and
**SbomMarkCore_Generate_NativePackageWithoutAssets_NuspecDependencyMerged**: The library that the application depends on
carries an SBOM with a vendored tree and two build tools; the tree is merged and the tools are not, in both formats.
These scenarios are tested by the tests of the same names.

**NativePackage_HeadersOnly_EmptyGroupIsUnknownUntilDecorationAsserts** and
**NativePackage_WithAssetsFile_DefaultSetUnchanged**: An empty group is unknown until a decoration asserts completeness,
and a run with an assets file reports nothing new. These scenarios are tested by the tests of the same names.

**NativePackage_ExplicitDetectors_RestoreGraphWithoutAssetsFails** and
**NativePackage_NuspecNamedNextToAssets_RestoreGraphWins**: The restore graph named without an assets file is SBM3001;
the nuspec detector named next to an assets file adds nothing for a package that the graph lists. These scenarios are
tested by the tests of the same names.
