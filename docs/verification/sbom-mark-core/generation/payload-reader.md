### PayloadReader

#### Verification Approach

`PayloadReader` is verified with unit tests in `Generation/PayloadReaderTests.cs`. The tests read real packages that the
`PackageFixture` helper writes to a temporary folder, with the real `ContentSniffer`, `ContentHashes` and `NuspecInfo`
behind the reader. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The fixture package is created in a temporary folder and deleted after the test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The payload holds the nuspec and the library of the package and no OPC part, and every entry has three hashes.
- The identity and the dependencies are read from the nuspec.
- A package with no file besides its nuspec is reported with SBM3008.

#### Test Scenarios

**PayloadReader_Read_Package_ExcludesPartsHashesAndReadsNuspec**: A package with a library and a declared dependency is
read; the entries are the nuspec and the library only, each with three hashes, the nuspec yields the id `Fixture.Lib`
and the dependency `Declared.Pkg`, and no diagnostic is reported. This scenario is tested by
`PayloadReader_Read_Package_ExcludesPartsHashesAndReadsNuspec`.

**PayloadReader_Read_OnlyNuspec_WarnsEmptyPayload**: A package that holds only its nuspec is read; the diagnostics hold
exactly SBM3008. This scenario is tested by `PayloadReader_Read_OnlyNuspec_WarnsEmptyPayload`.

The rejection of unsafe and case-colliding paths (SBM3012) and the exclusion of the packer entries are proven through
the generator by the system tests `SbomMarkCore_Generate_Package_ExcludesOpcPartsAndManifest` and
`SbomMarkCore_Generate_CaseCollidingEntries_Rejected` (see *SbomMarkCore Verification*).
