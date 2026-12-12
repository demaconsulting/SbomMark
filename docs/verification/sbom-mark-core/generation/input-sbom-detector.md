### InputSbomDetector

#### Verification Approach

The detector is verified with whole generations through `SbomGenerator.Generate` in
`Generation/InputSbomDetectorTests.cs` on the hand-packed arm platform package of `Generation/NativePackageScenarios.cs`
(a nuspec with a `native0.0` group that depends on a headers package) and a synthetic SPDX 2.3 document of the shape
that sits next to vendored code (`Generation/InputSbomScenarios.cs`, invented names): a root `VendorSdk` with a package
URL that contains an RTOS and a TCP/IP stack, and a flasher that is a build tool of the root. The role parsing is tested
directly with `InputSbomDetector.ParseRole`; the roles are tested through the model, and the link roles also through the
SPDX writer. The folder case uses the folder fixture. The merge rules are those of `EmbeddedSbomMerger`, which has its
own tests (see *EmbeddedSbomMerger Verification*); this unit tests what it adds: the roles, the settings, the trust
rules and the diagnostics.

#### Test Environment

N/A - standard test environment. The files are created in a unique temporary folder and deleted after each test; the
test of the size limit creates a sparse file of 16 MiB and one byte.

#### Acceptance Criteria

- All tests pass with zero failures.
- The default role contains the root in the subject with its tree, copies declared licenses and no concluded license,
  leaves the build tool out and counts it, records the detector `input-sbom` and the file name with the format and the
  creation time, and reports one SBM3042; both formats write the tree, and two runs give the same bytes.
- The role `subject` adds the tree under the subject without changing its identity or license; the dependency roles
  add a dependency edge with the scope of the role, and the edges inside it take that scope; the link roles add the
  linkage and the basis `declared` and SPDX writes the link type.
- A root that the run knows already keeps its data and records a conflict that names the input SBOM.
- Twelve unusable entries (a missing file, a file that is too large or not an SBOM, no root, several roots, the subject
  as the root, an unknown role, a scope that does not apply and a missing path) are one SBM3041 with their number, and
  each invalid role or scope has its own reason.

#### Test Scenarios

**InputSbomDetector_ContainedRole_AddsRootAndTreeBeneathSubject** and
**InputSbomDetector_ContainedRole_BothFormatsWriteTheTreeDeterministically**: The vendored tree of the default role, its
provenance, the build tool that is left out, SBM3042, both formats and the repeatability. These scenarios are tested by
the tests of the same names.

**InputSbomDetector_SubjectRole_AddsTreeUnderSubject**: An SBOM of this very package from another generator, with a
bundled codec and a license of its own, adds the codec under the subject and leaves the license of the subject. This
scenario is tested by the test of the same name.

**InputSbomDetector_DependencyRoles_AddDependencyWithScope** and
**InputSbomDetector_ParseRole_AppliesDefaultsAndIgnoresCase**: The roles `depends-on` and `build-tool` with and without
a scope, and the parsing of the defaults and of the letter case. These scenarios are tested by the tests of the same
names (a theory with four cases for the first).

**InputSbomDetector_LinkRoles_RecordDeclaredLinkage**: The roles `static-link` and `dynamic-link`. This scenario is
tested by the test of the same name (a theory with both roles).

**InputSbomDetector_KnownRoot_KeepsEvidenceAndRecordsConflict**: The headers package that the nuspec declares keeps its
MIT license when the input SBOM says Apache-2.0, records `declaredLicense=Apache-2.0` and SBM3027 with the file name,
and exists once. This scenario is tested by the test of the same name.

**InputSbomDetector_Folder_MergesTheSbom**: A folder gets the same tree. This scenario is tested by the test of the same
name.

**InputSbomDetector_UnusableEntries_AreErrorsAndAllReported**, **InputSbomDetector_InvalidRoleOrScope_IsSbm3041** and
**InputSbomDetector_RootIsSubject_NeedsSubjectRole**: The errors, one entry at a time and together. These scenarios are
tested by the tests of the same names (a theory with six cases for the second).

**SbomMarkCore_Generate_VendoredCodeAndToolchain_DeclaredOnceNotTyped**: Story A2 end to end: the vendored tree as
contained, a shared toolchain file and a product file combined, the versions from a capture, and SPDX `CONTAINS` and
`BUILD_TOOL_OF`. This scenario is tested by the test of the same name.

**InputSbomDetector_FileAtTheLimit_MergedAndOneByteMoreRefused**: The limit is on the bytes that are read, not on the
length that the file system reports: an SBOM of exactly 16 MiB is merged and one byte more is SBM3041. This scenario is
tested by the test of the same name.
