## Generation

### Verification Approach

The `Generation` subsystem is verified by integration tests defined in `GenerationSubsystemTests.cs`. Each test calls
the public `SbomGenerator.Generate` with the real units of the subsystem behind it (payload reading, assets reading,
package metadata, license resolution, classification and the engine) and inspects the neutral model of the returned
document and its diagnostics. Nothing is mocked: the inputs are real files that the `PackageFixture` helper builds in a
temporary folder:

- a `.nupkg` (a zip file with a nuspec and the payload files), written with a chosen payload and nuspec;
- a package cache: the folders `{id}/{version}` of the restored packages, with their nuspec, `.nupkg.metadata` and
  files;
- a `project.assets.json` of version 3 that lists the libraries, the targets, the direct dependencies and the package
  folders.

The scenarios in `GenerationScenarios.cs` reproduce the fleet shapes that generation must handle: an
**ApiMark.Tool-shaped** tool package that bundles project references (an internal project and the packages that it
brings: Antlr4, FileSystemGlobbing and Mono.Cecil) next to a source-only package (Polyfill) and two build tools (a
SourceLink package and an analyzer); a **Speech.Cli-shaped** package with native onnxruntime and portaudio binaries
under `runtimes/`; and a library whose nuspec declares a dependency with a transitive dependency of its own. The folder
generation is exercised with the `FolderFixture` (a publish folder with its deps file) in `FolderGenerationTests.cs`.
The units of the subsystem are verified in their own documents: see *PayloadReader Verification*, *ContentSniffer
Verification*, *AssetsFile Verification*, *PackageMetadataResolver Verification*, *ConfinedFiles Verification*,
*PackageFolderTrust Verification*, *LicenseResolver Verification*, *DependencyClassifier Verification*,
*GenerationEngine Verification*, *FolderEngine Verification*, *DepsFile Verification*, *DetectorSelection Verification*,
*AssetsDetector Verification*, *NuspecDetector Verification*, *DetectorCombiner Verification*, *EmbeddedSbomDetector
Verification* and *EmbeddedSbomMerger Verification*.

### Test Environment

N/A - standard test environment. Each test creates its fixture in a unique temporary folder and deletes it at the end;
no network access is needed. The test that depends on `SOURCE_DATE_EPOCH` sets and restores the environment variable.

### Acceptance Criteria

- All integration tests pass with zero failures.
- An unbound or invalid input is reported as an `SbomException` with the coded error and nothing is generated.
- The graph is the union over the bindings, and a nuspec dependency that the graph does not hold is recorded with
  unknown completeness and a warning.
- Package metadata, licenses and suppliers come from the package folders, with the documented rules and diagnostics.
- Every package of the restore graph is recorded and classified by the evidence, and every shipped binary maps to a
  component.
- Project references are classified as package dependencies, bundled published components or bundled first-party
  components, and the subject is never its own dependency or a component with the version 0.0.0.
- The timestamp follows the documented precedence.
- Naming the standard detector gives the same bytes as the default; a name that no detector has, a failing plugin and a
  warning of a plugin are reported with SBM3024, SBM3026 and SBM3025; a plugin adds its components, edges and
  provenance; a package that the restore graph and a plugin both found is one component with both detectors, the kept
  data of the restore graph, and the difference reported as SBM3027; selecting only a plugin needs no assets file.
- The SBOM that a dependency carries is merged beneath it (the whole behavior is verified in the units, which are whole
  generations): the three kinds of SBOM, the rules for licenses, build-only components and precedence, the fallback with
  a warning, the trust of the package folder, and the provenance in both formats.
- The SBOM of a folder lists the packages of its deps files, is written and read back in both formats, and takes a
  decoration like any other SBOM (the folder tests of `FolderGenerationTests.cs`).

### Test Scenarios

**GenerationSubsystem_ExtraAssetsWithoutTfm_ErrorSbm3002**: A second assets file is bound without target frameworks; the
generator throws an `SbomException` with SBM3002. This scenario is tested by
`GenerationSubsystem_ExtraAssetsWithoutTfm_ErrorSbm3002`.

**GenerationSubsystem_BoundTargetMissing_ErrorSbm3002**: The binding names `net8.0`, which the assets file does not
hold; the generator throws SBM3002. This scenario is tested by `GenerationSubsystem_BoundTargetMissing_ErrorSbm3002`.

**GenerationSubsystem_MissingAssetsFile_ErrorSbm3001**: The binding names an assets file that does not exist; the
generator throws SBM3001. This scenario is tested by `GenerationSubsystem_MissingAssetsFile_ErrorSbm3001`.

**GenerationSubsystem_MultiTfmAssets_UnionWithTfmProperty**: One assets file is bound to `net8.0` and `net10.0`; the
graph is the union of both targets, and the component property `sbommark:targetFrameworks` lists the frameworks that use
each package. This scenario is tested by `GenerationSubsystem_MultiTfmAssets_UnionWithTfmProperty`.

**GenerationSubsystem_NuspecDependencyNotInAssets_UnknownAndWarned**: The nuspec declares a dependency that the assets
file does not hold; the SBOM has a component for it with unknown dependency completeness and the property
`sbommark:versionRange`, and the diagnostics hold SBM3014. This scenario is tested by
`GenerationSubsystem_NuspecDependencyNotInAssets_UnknownAndWarned`.

**GenerationSubsystem_NuGetOrgPackage_DistributionUrlAndSha512**: A package from nuget.org has the distribution URL of
the flat container, the SHA-512 of its package file (the base64 of the assets file as hexadecimal) as hash and as
distribution hash, and its file name. This scenario is tested by
`GenerationSubsystem_NuGetOrgPackage_DistributionUrlAndSha512`.

**GenerationSubsystem_PrivateFeedPackage_RepositoryUrlQualifierNoDistributionUrl**: A package from another feed has a
`repository_url` qualifier on its purl and no distribution URL. This scenario is tested by
`GenerationSubsystem_PrivateFeedPackage_RepositoryUrlQualifierNoDistributionUrl`.

**GenerationSubsystem_OpensourceOrgUrl_ConcludedNotDeclared**: A package whose license URL is on opensource.org gets the
concluded license `MIT` with the provenance `url-table`, an unresolved declared license, and the information SBM3005.
This scenario is tested by `GenerationSubsystem_OpensourceOrgUrl_ConcludedNotDeclared`.

**GenerationSubsystem_LicenseFile_TextFromPackageFolder**: A package with a license file gets a `LicenseRef-sbommark-`
license whose text is that of the file in the package folder. This scenario is tested by
`GenerationSubsystem_LicenseFile_TextFromPackageFolder`.

**GenerationSubsystem_LicenseFileMissing_WarnsSbm3015**: The license file that the nuspec names is not in the package
folder; the license is `NOASSERTION` and the diagnostics hold SBM3015. This scenario is tested by
`GenerationSubsystem_LicenseFileMissing_WarnsSbm3015`.

**GenerationSubsystem_ConcludedLicense_OnlyWithBasis**: A third-party package with a declared license has no concluded
license by default, and has the declared license as concluded license with the provenance `declared-copy` when
`ConcludeFromDeclared` is set. This scenario is tested by `GenerationSubsystem_ConcludedLicense_OnlyWithBasis`.

**GenerationSubsystem_ReviewedConclusion_RangeAndDeclaredGuard_AppliedForPackageAndFolder**: A reviewed conclusion for
`Declared.Pkg` with the version range `[1.0.0, 2.0.0)` and the declared license `apache-2.0` (another spelling) is
passed to `SbomGenerator.Generate` for the fixture package and for a payload folder that has the same restore graph;
in both models the package has the concluded license `MIT` with the provenance `review`, the reason and the reviewed
declared license `Apache-2.0`, and none of SBM3046, SBM3047 and SBM3049 is reported. This scenario is tested by
`GenerationSubsystem_ReviewedConclusion_RangeAndDeclaredGuard_AppliedForPackageAndFolder`.

**GenerationSubsystem_ReviewedConclusion_StaleUnusedAndChangedDeclared_WarnAndNotApplied**: Conclusions for a version
that the graph does not resolve, a package that it does not contain and a declared license that the package no longer
declares give one warning each (SBM3046, SBM3047, SBM3049), and nothing is concluded for the stale ones. This scenario
is tested by `GenerationSubsystem_ReviewedConclusion_StaleUnusedAndChangedDeclared_WarnAndNotApplied`.

**GenerationSubsystem_ReviewedConclusion_Precedence_DecorationThenItemThenDeclaredCopy**: The declared copy gives the
provenance `declared-copy`, a reviewed conclusion outranks it (`review`), and a decoration `concluded-license`
outranks both (`decoration`). This scenario is tested by
`GenerationSubsystem_ReviewedConclusion_Precedence_DecorationThenItemThenDeclaredCopy`.

**GenerationSubsystem_ReviewedConclusion_Invalid_ThrowsSbm3048**: Two invalid conclusions (a license that is not an
SPDX expression, and a missing reason) make the generator throw one SBM3048 error each, for a package and for a folder,
before anything is generated. This scenario is tested by
`GenerationSubsystem_ReviewedConclusion_Invalid_ThrowsSbm3048`.

The system-level tests of the same behavior (`SbomMarkCore_Generate_ReviewedConclusion_*`, in
`GenerationIntegrationTests.cs`) verify the formats and the conformance effect and are linked from the system
requirements; the units are verified in *LicenseResolver Verification*.

**GenerationSubsystem_Dependency_SupplierInferredManufacturerUrl**: A dependency has its authors as supplier (marked as
inferred) and a manufacturer with its project URL. This scenario is tested by
`GenerationSubsystem_Dependency_SupplierInferredManufacturerUrl`.

**GenerationSubsystem_Dependency_CommaSeparatedAuthors_SupplierAndManufacturerJoinedWithCommaSpace**: A dependency whose
nuspec authors are `Contoso,Alexander Rose,graphql-dotnet` has the supplier and the manufacturer
`Contoso, Alexander Rose, graphql-dotnet`, both marked as inferred, the manufacturer keeps the project URL, and both
written formats hold the new text and not the original. This scenario is tested by
`GenerationSubsystem_Dependency_CommaSeparatedAuthors_SupplierAndManufacturerJoinedWithCommaSpace`.

**GenerationSubsystem_Subject_CommaSeparatedAuthors_SupplierJoinedWithCommaSpace**: A subject whose nuspec authors are
`Alpha,Beta` has the supplier and the manufacturer `Alpha, Beta`. This scenario is tested by
`GenerationSubsystem_Subject_CommaSeparatedAuthors_SupplierJoinedWithCommaSpace`.

**GenerationSubsystem_Subject_SupplierOptionWithCommas_Unchanged**: A supplier option `Contoso,Inc.` is used exactly as
given, for the supplier and the manufacturer of the subject. This scenario is tested by
`GenerationSubsystem_Subject_SupplierOptionWithCommas_Unchanged`.

The decoration case (a supplier that a decoration sets is kept as given) is verified in *Decoration Verification*
(`DecorationSubsystem_Supplier_WithCommas_KeptAsGiven`), and the helper in *PackageMetadataResolver Verification*.

**GenerationSubsystem_SupplierEqualsPackageId_WarnsSbm3006**: A subject whose supplier equals its package id gets the
warning SBM3006. This scenario is tested by `GenerationSubsystem_SupplierEqualsPackageId_WarnsSbm3006`.

**GenerationSubsystem_SupplierEqualsAssetsProjectName_WarnsSbm3006**: A subject whose supplier equals the project name
of the assets file, which differs from its package id, gets the warning SBM3006 and the message names the project name.
This scenario is tested by `GenerationSubsystem_SupplierEqualsAssetsProjectName_WarnsSbm3006`.

**GenerationSubsystem_PeFile_Executable**: A payload file that starts with `MZ` is classified as executable. This
scenario is tested by `GenerationSubsystem_PeFile_Executable`.

**GenerationSubsystem_NupkgComponent_ArchiveStructured**: A dependency component and the subject are classified as
archive and structured, and not executable. This scenario is tested by
`GenerationSubsystem_NupkgComponent_ArchiveStructured`.

**GenerationSubsystem_ProjectReferencePackages_ClassifiedLikeOthers**: The packages that a bundled project reference
brings (Antlr4, FileSystemGlobbing and Mono.Cecil) are recorded and classified as shipped like any other package. This
scenario is tested by `GenerationSubsystem_ProjectReferencePackages_ClassifiedLikeOthers`.

**GenerationSubsystem_Analyzer_BuildScope**: An analyzer package that nothing ships is recorded with the Build scope,
and the source-only package (Polyfill) is recorded as embedded source with the property `sbommark:linkage`. This
scenario is tested by `GenerationSubsystem_Analyzer_BuildScope`.

**GenerationSubsystem_DirectVsTransitive_FromGraph**: Direct and transitive dependencies are both recorded, and the
graph (the edges of the subject) tells them apart. This scenario is tested by
`GenerationSubsystem_DirectVsTransitive_FromGraph`.

**GenerationSubsystem_BuildDependencies_DefaultIncluded**: By default the build-time and development-only packages are
in the SBOM. This scenario is tested by `GenerationSubsystem_BuildDependencies_DefaultIncluded`.

**GenerationSubsystem_BuildDependenciesOff_NamesThemInSbm3013**: With `IncludeBuildDependencies` off, the build-only
packages are not in the SBOM and one SBM3013 diagnostic names them. This scenario is tested by
`GenerationSubsystem_BuildDependenciesOff_NamesThemInSbm3013`.

**DependencyClassifier_Classify_NoExclusion_RecordsImplicitPackages**,
**DependencyClassifier_Classify_ExcludedPackages_LeavesNamedBuildOnlyPackagesOut** and
**DependencyClassifier_Classify_ExcludeImplicitPackages_LeavesOutTheImplicitClosure**: The pack-only project of a
`netstandard2.0` restore graph (the implicit `NETStandard.Library` with `Microsoft.NETCore.Platforms` beneath it, and a
build tool that the project references itself) lists all three by default; with the named ids, or with the implicit
option, both framework packages are left out and one SBM3013 names them, the build tool stays, and the names that no
package has are not mentioned. These scenarios are tested by the tests of the same names (decision D75; the other
scenarios of the exclusions are in the verification of the *DependencyClassifier* unit).

**GenerationEngine_Run_DotnetToolPackageType_SubjectIsApplication** and
**GenerationEngine_Run_NoDotnetToolPackageType_SubjectStaysLibrary**: The subject of a package is an application when
its nuspec declares the package type `DotnetTool` and the caller names no kind, and a library otherwise (decision D76).
These scenarios are tested by the tests of the same names; the scenarios of the explicit kind and of the reading of the
package types are in the verification of the *GenerationEngine* and *PackageMetadataResolver* units.

**GenerationSubsystem_PackableReference_BuiltVersionNotRange**: A project reference whose id is in the nuspec
dependencies is a package dependency with the version that was built, not the range of the nuspec. This scenario is
tested by `GenerationSubsystem_PackableReference_BuiltVersionNotRange`.

**GenerationSubsystem_BundledInternalProject_FirstPartyProvenanceProperty**: A bundled internal project is a first-party
component with the property `sbommark:provenance=built-from-source`, the release version and the generic purl, not a
NuGet purl. This scenario is tested by `GenerationSubsystem_BundledInternalProject_FirstPartyProvenanceProperty`.

**GenerationSubsystem_SubjectNeverItsOwnDependency**: The subject does not depend on itself and no component has the
version 0.0.0. This scenario is tested by `GenerationSubsystem_SubjectNeverItsOwnDependency`.

**GenerationSubsystem_UnresolvedVersion_WarnsSbm3017**: A published project that was never given a version is written
without a version, not as 0.0.0, and the diagnostics hold SBM3017. This scenario is tested by
`GenerationSubsystem_UnresolvedVersion_WarnsSbm3017`.

**GenerationSubsystem_SiblingSboms_SameIdentityForSameComponent**: Two packages that bundle the same published project
give that component the same purl and key in both SBOMs. This scenario is tested by
`GenerationSubsystem_SiblingSboms_SameIdentityForSameComponent`.

**PayloadOwnership_BundledPublishedLibrary_StatesCompletenessAndCarriesAssemblyHashes**,
**PayloadOwnership_BundledLibrary_BothFormatsCarryHashesAndStatements**,
**PayloadOwnership_BundledLibrary_DecorationChangesTheGraph_ClaimIsRevalidated**,
**PayloadOwnership_BundledPublishedLibrary_LoadedDocumentReportsOnlySbm7213** and
**PayloadOwnership_BundledThirdPartyPackage_StaysUnchanged**: A bundled first-party project of the same build, published
or not, has complete dependencies and contents decided on the final graph (a decoration that adds an unlisted dependency
or file drops the claim, a decoration that states it wins), the three hashes of its shipped assembly with its file name
and classification, and the properties `sbommark:completenessSource=build` and `sbommark:hashSource=payload`, in
CycloneDX and in SPDX; `check` of the written document names it for SBM7213 only; a third-party package, a packable
sibling and a build-only reference are unchanged. These scenarios are tested by the tests of the same names (decision
D67).

**GenerationSubsystem_BundledProjectReferenceDlls_EachMapsToComponent**: Each assembly of the tool package maps to the
component that contains it or to the subject. This scenario is tested by
`GenerationSubsystem_BundledProjectReferenceDlls_EachMapsToComponent`.

**GenerationSubsystem_UnattributedDll_WarnsSbm3016**: A binary that no component and no assembly of the project accounts
for gets the warning SBM3016. This scenario is tested by `GenerationSubsystem_UnattributedDll_WarnsSbm3016`.

**GenerationSubsystem_NativeBinaries_MapToTheirPackages**: In the Speech.Cli-shaped package, the native onnxruntime and
portaudio binaries (PE and ELF) belong to the packages that contain them. This scenario is tested by
`GenerationSubsystem_NativeBinaries_MapToTheirPackages`.

**GenerationSubsystem_LicenseFileAndNoticeFile_TextsRecorded**: The license file text and the `NOTICE` text of a
redistributed package are recorded from the package folder. This scenario is tested by
`GenerationSubsystem_LicenseFileAndNoticeFile_TextsRecorded`.

**GenerationSubsystem_DeterministicTimestampEpoch_UsedBeforeSourceDateEpoch**: With no caller timestamp, an epoch value
of `DeterministicTimestamp` is used even when `SOURCE_DATE_EPOCH` is set. This scenario is tested by
`GenerationSubsystem_DeterministicTimestampEpoch_UsedBeforeSourceDateEpoch`.

**GenerationSubsystem_InvalidTimestamp_ErrorSbm3009**: A timestamp that is not a date is rejected with SBM3009. This
scenario is tested by `GenerationSubsystem_InvalidTimestamp_ErrorSbm3009`.

**GenerationSubsystem_CreationInfo_AuthorUrlAndContext**: The creation information has the author organization with its
URL and email, SbomMark as the tool, the build lifecycle and the generation context. This scenario is tested by
`GenerationSubsystem_CreationInfo_AuthorUrlAndContext`.

**GenerationSubsystem_Folder_BothFormatsRoundTrip**: The SBOM of the fixture publish folder, which the folder engine
reads from its deps file, is written in CycloneDX and SPDX and read back; both give the same components and the same
subject purl. This scenario is tested by `GenerationSubsystem_Folder_BothFormatsRoundTrip`.

**GenerationSubsystem_Folder_DecorationSetsSupplier**: A decoration file that overrides the supplier of a package of the
deps file is applied to the folder SBOM like to a package SBOM. This scenario is tested by
`GenerationSubsystem_Folder_DecorationSetsSupplier`.

**GenerationSubsystem_DetectorSelection_ExplicitStandardDetector_SameBytesAsDefault**: The fixture tool package is
generated by default and with `Detectors = ["Project-Assets"]`; both formats are byte-identical. This scenario is tested
by `GenerationSubsystem_DetectorSelection_ExplicitStandardDetector_SameBytesAsDefault`.

**NativePackage_PlatformWindows_NuspecDependencyWithEmbeddedSbomAndStaticLibraries**,
**NativePackage_PlatformArm_StaticArchivesAndLinkerScriptsAreSubjectFiles**,
**NativePackage_FirmwareApp_VendoredComponentsMergedAndBuildToolsExcluded** and
**NativePackage_HeadersOnly_EmptyGroupIsUnknownUntilDecorationAsserts**: Four synthetic packages with the shape of
packages that are packed by hand and have no assets file, with invented names: a Windows static library whose nuspec
declares its headers package in a `native0.0` group, an embedded variant with `.a` files, a firmware application that
depends on it and an embedded library whose SPDX 2.2 lists vendored code with `CONTAINS` and the toolchain with
`BUILD_TOOL_OF`, and a headers-only package with an empty group. Each is described from its nuspec, the dependencies are
at the lowest version that the range allows, the vendored tree is merged and the tools are not, and the dependencies are
unknown until a decoration asserts them. These scenarios are tested by the tests of the same names (see *NuspecDetector
Verification*).

**GenerationSubsystem_Plugin_AddsComponentsEdgesAndProvenance**: A plugin lists a native library with a dependency that
only it reaches; the plugin is called once with the identity of the package, the SBOM holds both components, the subject
depends on the first and not on the second, the first depends on the second, and the SPDX file holds
`sbommark:detector=native-list`. This scenario is tested by
`GenerationSubsystem_Plugin_AddsComponentsEdgesAndProvenance`.

**GenerationSubsystem_Plugin_SamePackageAsRestoreGraph_OneComponentWithBothDetectors**: A plugin lists a package that
the restore graph also found, with another license and a description that the package lacks; there is one component,
which keeps the Apache-2.0 license of the package folder, takes the description, records `project-assets,vendor-list`
and gives the information SBM3027. This scenario is tested by
`GenerationSubsystem_Plugin_SamePackageAsRestoreGraph_OneComponentWithBothDetectors`.

**GenerationSubsystem_Plugin_OnlyPluginSelected_NoAssetsNeeded**: With only the plugin named and no assets file the
generation succeeds without SBM3001, holds the plugin component, leaves out the restore graph (the analyzer package is
absent) and records the nuspec dependency with unknown completeness. This scenario is tested by
`GenerationSubsystem_Plugin_OnlyPluginSelected_NoAssetsNeeded`.

**GenerationSubsystem_Detectors_UnknownFailingAndWarning_AreReported**: An unknown name throws SBM3024, a plugin that
throws makes SBM3026 naming it, and a warning of a plugin is the warning SBM3025. This scenario is tested by
`GenerationSubsystem_Detectors_UnknownFailingAndWarning_AreReported`.

**GenerationSubsystem_Detectors_Folder_IgnoredWithSbm3028** and **GenerationSubsystem_Detectors_Folder_PluginRuns**: A
folder SBOM that names a package detector without evidence (the `nuspec` detector, or `project-assets` without an assets
file) warns SBM3028 and nothing else, and a plugin runs for a folder SBOM and is
given its subject. These scenarios are tested by the tests of the same names. The restore graph of a folder is verified
by the tests of `FolderAssetsTests` (see *FolderEngine Verification* and *AssetsDetector Verification*).

**SbomMarkCore_Generate_FolderWithAssets_RestoreGraphAndSingleFileInformation**: Through the public API only, a publish
folder with an assets file gets the license of its package from the restore graph in the document and in both written
formats; a folder that holds only a single-file host gets the information SBM3043 and no package without the file, and
the package as a component with it. This scenario is tested by the test of the same name. The other scenarios of the
restore graph of a folder are those of *FolderEngine Verification* and *AssetsDetector Verification*.

**PackagesConfigDetector_FirmwarePackage_VersionlessLayout_FullSbom**,
**PackagesConfigDetector_VersionedLayout_SameGraphAsVersionless** and
**SbomMarkCore_Generate_FirmwarePackageWithPackagesConfig_FullSbomInBothFormats**: The firmware package of story B (a
content-only package with flash images and scripts, a `packages.config` with four native entries and no `userInstalled`,
platform packages with static libraries and a `native0.0` group on their headers packages, one platform SBOM with a
vendored tree) gets a full SBOM in both layouts of the packages folder, with the same graph; SPDX writes `STATIC_LINK`.
These scenarios are tested by the tests of the same names (see *PackagesConfigDetector Verification*).

**GenerationSubsystem_Generate_InputSbom_VendoredCodeInPackageAndFolder**: The SBOM of a vendor bundle that is named
with the default role is merged for a package and for a folder: the root is contained in the subject with its RTOS and
TCP/IP stack, each component records the file as its source, and the flasher that is a build tool of the bundle is left
out. This scenario is tested by the test of the same name (see *InputSbomDetector Verification*).

**SbomGenerator_Generate_FlatUpstreamSbom_ClassifiesLabelsAndInfersSuppliers** and
**SbomGenerator_Generate_FlatUpstreamSbom_Sbm3031AndSbm3050CountsMatch**: The consumer of a package whose embedded SBOM
is a flat CycloneDX 1.7 document (`Fixtures/Embedded/flat-upstream-1.2.0.cdx.json` with the nuspec
`flat-upstream-1.2.0.nuspec`, neutral names; see *EmbeddedSbomMerger Verification*): the components that the nuspec
declares or the restore graph knows have no label; the seven that only the SBOM lists (four NuGet packages, three npm
packages) are kept with `sbommark:delivery=upstream-asserted`; the package without run-time assets and the component
with the scope `excluded` are left out as build-only, and the two entries that no edge reaches are counted apart;
suppliers come from the authors (a comma list normalized, an email-only author ignored) and are written as
`sbommark:supplierSource=inferred` in both formats, the npm packages keep none, and the supplier of the restore graph
wins. These scenarios are tested by the tests of the same names.

**GenerationSubsystem_HostileInput_ReportedWithTheirCodes**: The generation of a package whose assets file has a
dependency with an empty id fails with SBM3001; the generation of a folder whose dependency manifest has a library key
without a name succeeds with the warning SBM3019; and the generation of a package whose entries are marked as encrypted
fails with SBM3007 on .NET 11 (on .NET 10, whose zip reader ignores the flag, it completes). This scenario is tested by
`GenerationSubsystem_HostileInput_ReportedWithTheirCodes`.
