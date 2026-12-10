### GenerationEngine

#### Verification Approach

`GenerationEngine` has no unit test class of its own: it is the composition of all the other units, and it needs a
package, package folders and assets files. It is verified through `SbomGenerator.Generate` by the integration tests of
the Generation subsystem in `GenerationSubsystemTests.cs`, which use the fixtures of the `PackageFixture` helper, and by
the system tests in `GenerationIntegrationTests.cs` (see *SbomMarkCore Verification*). No test double is used. The unit
requirements link to the subsystem tests.

#### Test Environment

N/A - standard test environment. The test of the timestamp precedence sets and restores the environment variable
`SOURCE_DATE_EPOCH`. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All the listed integration tests pass with zero failures.
- A missing assets file, an unbound assets file and a missing target are coded errors.
- The timestamp follows the precedence caller value, `DeterministicTimestamp`, `SOURCE_DATE_EPOCH`, clock, and an
  invalid value is a coded error.
- The subject, the supplier, the manufacturer and the creation information are set as designed, the graph is the union
  over the bindings, and mismatches, unattributed binaries and unresolved versions are warnings.

#### Test Scenarios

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

**GenerationSubsystem_Dependency_SupplierInferredManufacturerUrl** and
**GenerationSubsystem_SupplierEqualsPackageId_WarnsSbm3006**: The supplier and manufacturer rules and SBM3006. These
scenarios are tested by `GenerationSubsystem_Dependency_SupplierInferredManufacturerUrl` and
`GenerationSubsystem_SupplierEqualsPackageId_WarnsSbm3006`.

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
