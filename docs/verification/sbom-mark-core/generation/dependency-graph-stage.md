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
- A project that is published in the same release has the license of its own project, or no license, and never the
  license of the package that is built; an internal project keeps the license of the package (decision D68).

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
not published has the purl `pkg:generic/{name}@{version}` and the release version. It has the SHA-1, SHA-256 and SHA-512
of its assembly, the file name and classification of that assembly and the properties
`sbommark:completenessSource=build` and `sbommark:hashSource=payload` when the payload holds one `.dll` of it, or
identical copies in the folders of two target frameworks; when the copies differ it has no component hash and no hash
source (SBM7208 stays), while its completeness is stated all the same. These scenarios are tested by the tests of the
same names (decisions D51 and D67).

**PayloadOwnership_BundledPublishedLibrary_StatesCompletenessAndCarriesAssemblyHashes**: A library that the package
bundles and that is published in the same release keeps its package identity, has complete dependencies and contents,
the three hashes of the assembly in the payload under the file name of the assembly, and the two provenance properties,
and SBM7206 and SBM7208 do not name it. This scenario is tested by the test of the same name (decision D67).

**PayloadOwnership_BundledLibraryWithDocsSymbolsAndSatellite_HashesTheAssemblyOnly**: The documentation, the symbols and
a satellite assembly of the library belong to the library and not to the subject, its contents stay complete, and its
hash is that of the assembly only. This scenario is tested by the test of the same name.

**PayloadOwnership_ProjectReferencesThatDoNotShip_AreUnaffected** and
**PayloadOwnership_BundledThirdPartyPackage_StaysUnchanged**: A build-only project reference is not a component, a
packable sibling has no hash, no statement and no property, and a third-party package keeps its unknown contents, its
package file name and its SBM7206 finding. These scenarios are tested by the tests of the same names.

**PayloadOwnership_BundledLibrary_DecorationChangesTheGraph_ClaimIsRevalidated** and
**PayloadOwnership_BundledLibrary_PluginAddsDependency_NoDependencyClaim**: A decoration relationship that gives the
library a dependency drops the claim about its dependencies only; a decoration `files` glob that moves a file into the
library drops the claim about its contents only; a decoration that states `dependencies-complete` wins in both
directions; a plugin that gives the library a dependency drops the dependency claim. These scenarios are tested by the
tests of the same names.

**PayloadOwnership_BundledLibrary_BothFormatsCarryHashesAndStatements** and
**PayloadOwnership_BundledPublishedLibrary_LoadedDocumentReportsOnlySbm7213**: CycloneDX has the hashes, the properties
and the `complete` compositions, SPDX has the package checksums, the file name and the comment lines, both are read back
with the properties, and `check` of the written document names the library for SBM7213 (a loaded document is not
trusted for the provenance) but no longer for SBM7206 and SBM7208. These scenarios are tested by the tests of the same
names.
: A binary that the `files` glob of a component
or of an override moves to a component is not reported, while a binary that no decoration names, or that only an
override that matches no component names, still is. These scenarios are tested by
`DecorationGeneration_Generate_FilesAttributedByDecoration_NoSbm3016` and
`DecorationGeneration_Generate_OverrideMatchingNothing_StillSbm3016`.

**ProjectLicense_PackableSiblingsWithDifferentLicenses_EachCarriesItsOwn**: A library (BSD-3-Clause) that depends on
three sibling projects of its build, whose licenses are an `MIT` expression, an `Apache-2.0` expression and a license
file: each sibling declares and (for an expression) concludes its own license as first-party, the file is a `LicenseRef`
with the LF-normalized text and is not concluded, none carries the license of the library, and no SBM3004, SBM3015 or
SBM1104 is reported. This scenario is tested by the test of the same name (decision D68).

**ProjectLicense_SamePackageSiblingsWithDifferentLicenses_EachCarriesItsOwn**: The same siblings consumed as restored
packages (an expression and a license file in the package folder) each have the license of their own nuspec, so the
package path never took the license of the library. This scenario is tested by the test of the same name.

**ProjectLicense_BundledPublishedSiblingInTool_CarriesItsOwnLicense**: A library that a tool bundles and the build
publishes, with an expression or a license file, has its own license under its package purl while the tool keeps `MIT`.
This scenario is tested by the test of the same name.

**ProjectLicense_BundledInternalProject_KeepsPackageLicense**: An internal library that is published nowhere else has
the license of the tool, declared and concluded as first-party, with the generic purl (decision D28), and a license that
the caller states for it wins. This scenario is tested by the test of the same name.

**ProjectLicense_SiblingWithoutProjectLicense_NoAssertionAndSbm3004**,
**ProjectLicense_SiblingLicenseFileMissing_NoAssertion** and
**ProjectLicense_SiblingInvalidExpression_NoAssertionAndSbm1104**: A sibling with no entry is `NOASSERTION`, is reported
by name as SBM3004 and never takes the license of the library; a license file that is missing or empty is SBM3015 (and
SBM3004) with `NOASSERTION`; an invalid expression and a `LicenseRef-` without text are SBM1104 with `NOASSERTION`.
These scenarios are tested by the tests of the same names.

**ProjectLicense_SiblingLicenseFile_ConcludedByReviewedConclusion**: A reviewed conclusion concludes the license of a
sibling that declares a license file, with the provenance `review`, as it does for a package. This scenario is tested by
the test of the same name.

**ProjectLicense_FindProjectLicense_NameOrAliasIgnoringCase** and
**ProjectLicense_ResolveProject_ExpressionFileOrNothing**: The lookup finds an entry by its name or alias ignoring
letter case, trying the names in order; the resolver declares and concludes an expression, declares a file without
concluding it, reports a file larger than the limit as unreadable and gives no entry an unresolved license. These
scenarios are tested by the tests of the same names.

**ProjectLicense_SiblingConcludedByOwnDecoration_AndExpression_Carried**: A sibling that declares `MIT` and concludes
`MIT AND OFL-1.1-RFN` in its own decoration has that conclusion carried, with the provenance `decoration` and the
property `sbommark:concludedSource=sibling-decoration`, while a sibling without a decoration keeps its first-party
conclusion without the property and the library is unchanged. This scenario is tested by the test of the same name
(decision D68, 0.1.6).

**ProjectLicense_SiblingLicenseFileRoot_ConcludedByAndExpression_Carried** and
**ProjectLicense_SiblingLicenseFileRoot_ConcludedByOwnLicenseRef_Carried**: A sibling that declares a license file (a
`LicenseRef-sbommark-` with its text) is concluded by an AND expression, or by the exact reference of its own file, with
the license text in the model once. These scenarios are tested by the tests of the same names.

**ProjectLicense_SiblingLicenseRef_CarriedOnlyWhenItsTextIsKnown**: A `LicenseRef-` in the conclusion is carried when a
component of the same decoration supplies its text (which joins the model); a reference with no text, and a text that
differs from the one that the model holds under the same id, leave the sibling as its declared license gave it, with no
property, no exception and no diagnostic. This scenario is tested by the test of the same name.

**ProjectLicense_BundledPublishedSiblingInTool_ConcludedCarried** and
**ProjectLicense_BundledInternalProjectWithEntry_ConcludedCarried**: A bundled published project and an internal project
that the caller gave an entry for carry the conclusion of their decoration like a dependency does. These scenarios are
tested by the tests of the same names.

**ProjectLicense_ConsumerConclusion_WinsOverCarriedAndRemovesMarker**: The decoration of the consumer replaces a carried
conclusion (provenance `decoration`), a reviewed conclusion of the consumer replaces another one (provenance `review`,
with its reason), and neither leaves the marker. This scenario is tested by the test of the same name.

**ProjectLicense_SiblingWithoutMatchingOverride_Unchanged**: An override of another package, one of another exact
version and one that sets only the declared license conclude nothing (an expression stays first-party, a license file
stays not concluded); a sibling whose declared license is invalid carries no conclusion. This scenario is tested by the
test of the same name.

**ProjectLicense_SiblingOverrides_LastMatchWinsAndNoAssertionClears**: Over several decorations the last override that
matches (by name pattern or by purl) wins, and `NOASSERTION` clears the conclusion without a marker. This scenario is
tested by the test of the same name.

**ProjectLicense_SiblingDecoration_LoadedWithItsOwnVariables_Carried**: A conclusion that names a variable of the
sibling is the value that the caller loaded the decoration with. This scenario is tested by the test of the same name.

**ProjectLicense_ConcludedSourceProperty_RoundTripsInBothFormats**: The marker is written as a CycloneDX property and an
SPDX comment line, and a document that is read back keeps it, the concluded license and its provenance. This scenario
is tested by the test of the same name.
