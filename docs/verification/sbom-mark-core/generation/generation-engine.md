### GenerationEngine

#### Verification Approach

`GenerationEngine` is the composition of all the other units, and it needs a package, package folders and assets files,
so it has two kinds of evidence. Its validation and parsing helpers (`Run` with invalid inputs, `ResolveTimestamp`,
`ParseKind`, `IsValidNamespaceBase` and `Clean`) are verified with unit tests in `Generation/GenerationEngineTests.cs`,
which call the engine directly. The pipeline as a whole is verified through `SbomGenerator.Generate` by the integration
tests of the Generation subsystem in `GenerationSubsystemTests.cs`, which use the fixtures of the `PackageFixture`
helper, and by the system tests in `GenerationIntegrationTests.cs` (see *SbomMarkCore Verification*). No test double is
used. The unit requirements link to both kinds of test.

#### Test Environment

N/A - standard test environment. The test of the timestamp precedence sets and restores the environment variable
`SOURCE_DATE_EPOCH`. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All the listed unit and integration tests pass with zero failures.
- A missing assets file, an unbound assets file and a missing target are coded errors.
- The subject is an application when the nuspec declares the package type `DotnetTool` and the caller names no kind; a
  kind that the caller names wins, and every other package is a library (decision D76).
- The timestamp follows the precedence caller value, `DeterministicTimestamp`, `SOURCE_DATE_EPOCH`, clock, and an
  invalid value is a coded error.
- The subject, the supplier, the manufacturer and the creation information are set as designed, the graph is the union
  over the bindings, and mismatches, unattributed binaries and unresolved versions are warnings.

#### Test Scenarios

**GenerationEngine_Run_InvalidInputs_ThrowsEveryInputError**: Options with a package that does not exist, an invalid
namespace base and an assets binding without a target framework give one `SbomException` that holds SBM3007, SBM3011
and SBM3002, before any file is read. This scenario is tested by
`GenerationEngine_Run_InvalidInputs_ThrowsEveryInputError`.

**GenerationEngine_ResolveTimestamp_ExplicitDeterministicAndInvalid_ChoosesByPrecedence**: The explicit timestamp wins
over the deterministic one and loses its fraction, a deterministic number is used, and an invalid value is SBM3009 with
the epoch. This scenario is tested by
`GenerationEngine_ResolveTimestamp_ExplicitDeterministicAndInvalid_ChoosesByPrecedence`.

**GenerationEngine_ParseKind_NamesAndUnknown_ParsesOrThrows** and
**GenerationEngine_IsValidNamespaceBase_AddressForms_AcceptsOnlyPlainHttpAddresses**: The subject kind accepts every
kind name in any letter case, gives a library for no value and rejects an unknown kind; the namespace base must be an
absolute http or https address without a query or a fragment. These scenarios are tested by the two tests of the same
names.

**GenerationEngine_Run_DotnetToolPackageType_SubjectIsApplication**,
**GenerationEngine_Run_DotnetToolPackageTypeWithExplicitKind_ExplicitWins** and
**GenerationEngine_Run_NoDotnetToolPackageType_SubjectStaysLibrary**: A package whose nuspec declares the package type
`DotnetTool` (in either letter case, alone or beside `Template`) gets an application subject when the caller names no
kind, and the subject has no property that records the inference. A kind that the caller names (`library`, `FRAMEWORK`)
wins, a blank kind names none, and an unknown kind is still an `ArgumentException`. A nuspec without package types, with
an empty element, or with other package types stays a library, and an explicit `application` is kept. These scenarios
are tested by the three tests of the same names (decision D76).

**GenerationSubsystem_ExtraAssetsWithoutTfm_ErrorSbm3002**, **GenerationSubsystem_BoundTargetMissing_ErrorSbm3002** and
**GenerationSubsystem_MissingAssetsFile_ErrorSbm3001**: The three input errors are thrown as an `SbomException` with
the coded error. These scenarios are tested by `GenerationSubsystem_ExtraAssetsWithoutTfm_ErrorSbm3002`,
`GenerationSubsystem_BoundTargetMissing_ErrorSbm3002` and `GenerationSubsystem_MissingAssetsFile_ErrorSbm3001`.

**GenerationSubsystem_DeterministicTimestampEpoch_UsedBeforeSourceDateEpoch**: The deterministic timestamp wins over
`SOURCE_DATE_EPOCH`. This scenario is tested by
`GenerationSubsystem_DeterministicTimestampEpoch_UsedBeforeSourceDateEpoch`.

**GenerationSubsystem_InvalidTimestamp_ErrorSbm3009**: An invalid timestamp is the error SBM3009. This scenario is
tested by `GenerationSubsystem_InvalidTimestamp_ErrorSbm3009`.

**GenerationSubsystem_MultiTfmAssets_UnionWithTfmProperty**: The graph is the union over two target frameworks, with the
frameworks recorded per package. This scenario is tested by `GenerationSubsystem_MultiTfmAssets_UnionWithTfmProperty`.

**GenerationSubsystem_NuspecDependencyNotInAssets_UnknownAndWarned**: A nuspec dependency that the graph lacks has
unknown completeness and SBM3014. This scenario is tested by
`GenerationSubsystem_NuspecDependencyNotInAssets_UnknownAndWarned`.

**GenerationSubsystem_Dependency_SupplierInferredManufacturerUrl**,
**GenerationSubsystem_SupplierEqualsPackageId_WarnsSbm3006** and
**GenerationSubsystem_SupplierEqualsAssetsProjectName_WarnsSbm3006**: The supplier and manufacturer rules and SBM3006
(a supplier equal to the package id or to the project name of the assets file). These
scenarios are tested by `GenerationSubsystem_Dependency_SupplierInferredManufacturerUrl`,
`GenerationSubsystem_SupplierEqualsPackageId_WarnsSbm3006` and
`GenerationSubsystem_SupplierEqualsAssetsProjectName_WarnsSbm3006`.

**GenerationSubsystem_Dependency_CommaSeparatedAuthors_SupplierAndManufacturerJoinedWithCommaSpace** and
**GenerationSubsystem_Subject_CommaSeparatedAuthors_SupplierJoinedWithCommaSpace**: Comma-separated nuspec authors give
a supplier and a manufacturer that are a comma-and-space list, for a dependency and for the subject (decision D66).
These scenarios are tested by
`GenerationSubsystem_Dependency_CommaSeparatedAuthors_SupplierAndManufacturerJoinedWithCommaSpace` and
`GenerationSubsystem_Subject_CommaSeparatedAuthors_SupplierJoinedWithCommaSpace`.

**GenerationSubsystem_SubjectNeverItsOwnDependency**, **GenerationSubsystem_UnresolvedVersion_WarnsSbm3017** and
**GenerationSubsystem_SiblingSboms_SameIdentityForSameComponent**: The subject is never its own dependency, an
unresolved version is SBM3017, and the same component has the same identity in sibling SBOMs. These scenarios are tested
by `GenerationSubsystem_SubjectNeverItsOwnDependency`, `GenerationSubsystem_UnresolvedVersion_WarnsSbm3017` and
`GenerationSubsystem_SiblingSboms_SameIdentityForSameComponent`.

**GenerationSubsystem_UnattributedDll_WarnsSbm3016**: A binary that nothing accounts for is SBM3016. This scenario is
tested by `GenerationSubsystem_UnattributedDll_WarnsSbm3016`.

**GenerationSubsystem_CustomAssemblyName_OwnBinaryAttributed**: A package whose binary and satellite assembly are named
after neither the package id nor the project gives SBM3016 without the assembly name of the build and none with it, and
the binary stays under the subject. This scenario is tested by
`GenerationSubsystem_CustomAssemblyName_OwnBinaryAttributed`.

**GenerationSubsystem_BundledProjectWithCustomAssemblyName_Attributed**: A bundled project reference that is built as
another assembly name is attributed with the assembly names of its restore entry, without an option. This scenario is
tested by `GenerationSubsystem_BundledProjectWithCustomAssemblyName_Attributed`.

**GenerationSubsystem_CreationInfo_AuthorUrlAndContext**: The creation information is as designed. This scenario is
tested by `GenerationSubsystem_CreationInfo_AuthorUrlAndContext`.

**NativePackage_PlatformWindows_NuspecDependencyWithEmbeddedSbomAndStaticLibraries**,
**NativePackage_PlatformArm_StaticArchivesAndLinkerScriptsAreSubjectFiles**,
**NativePackage_PlatformWindows_BothFormatsAreWritten**,
**NativePackage_HeadersOnly_EmptyGroupIsUnknownUntilDecorationAsserts**,
**NativePackage_ExplicitDetectors_RestoreGraphWithoutAssetsFails**, **NativePackage_WithAssetsFile_DefaultSetUnchanged**
and **NativePackage_StaticLibraryOutsideLib_ReportedUnlessNamedLikeTheProject**: A package without an assets file is
described from its nuspec with unknown completeness of its dependencies and the information that says so; the restore
graph named without an assets file is SBM3001; a run with an assets file reports nothing new; a static library under
`lib/` is a file of the subject, and one elsewhere that nothing names is SBM3016. These scenarios are tested by the
tests of the same names (see *NuspecDetector Verification* for the fixtures).

**PackagesConfigDetector_FirmwarePackage_VersionlessLayout_FullSbom**,
**PackagesConfigDetector_VersionlessFolderWithOtherVersion_MismatchReported** and
**PackagesConfigDetector_UninstalledDependency_UnmatchedComponentWithUnknownCompleteness**: A package that is described
from a `packages.config` has complete dependencies when every package could be read, without the information that its
dependencies come from the nuspec alone, and unknown dependencies, in the subject and in the package that needs it, when
a folder holds another version or a dependency is not installed. These scenarios are tested by the tests of the same
names (see *PackagesConfigDetector Verification*).

**GenerationEngine_Run_UnreadableEntries_ReportsSbm3007**: A package whose entries are marked as encrypted is given to
the engine; on .NET 11, whose zip reader refuses them, the run fails with SBM3007 that names the package, and on .NET
10, whose zip reader ignores the flag, the run completes. This scenario is tested by
`GenerationEngine_Run_UnreadableEntries_ReportsSbm3007`.
