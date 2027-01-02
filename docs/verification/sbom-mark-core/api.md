## Api

### Verification Approach

The `Api` subsystem is verified by integration tests defined in `ApiSubsystemTests.cs` and
`ApiSubsystemGeneratorTests.cs`. Each test exercises the public types of the subsystem together (`SbomDocument`,
`ComponentInfo`, `SbomDiagnostic`, `SbomException`, `SbomFormat`, `SbomSeverity` and `SbomGenerator` with its options
and result) through the public API, with the real Model, Formats and Generation subsystems behind them. No mocking is
applied: the subsystem's behavior is the composition of detection, reading, generation, canonicalization, identity and
writing. Inputs are the committed foreign SBOM fixtures of the core test project, the shared test corpus `CorpusModels`
wrapped through the `Document` helper of `TestSupport` for generated documents, and, for the generator, fixture files
that the `PackageFixture` helper builds (a package, a package cache and an assets file).

The units are verified in their own documents: see *SbomDocument Verification*, *ComponentInfo Verification*,
*SbomDiagnostic Verification*, *SbomGenerator Verification* and *NupkgSbom Verification*.

### Test Environment

N/A - standard test environment. The fixtures are copied to the test output folder by the test project; the test that
writes a file uses a unique name in the temporary folder and deletes it afterwards.

### Acceptance Criteria

- All integration tests pass with zero failures.
- The format of a loaded SBOM is detected from the content, not from the file name.
- A save that drops data returns a coded warning naming the dropped data.
- Invalid input is rejected with an `SbomException` that carries one coded error.
- Cyclic dependencies are exposed as references that a caller can traverse to the end by tracking visited views.
- The generator takes only data as inputs and generates a document from fixture files.
- The package entry point embeds both SBOMs of a document at their fixed paths, reads the embedded SBOM back (and
  returns nothing when there is none), reports a changed payload as a coded error, writes one file per requested format
  and rejects a bad call without touching the package.
- The package entry point writes the SPDX file under a namespace base that the caller gives, and rejects an invalid base
  with SBM3011 without writing a file.
- The waivers of the options are validated before anything is read (SBM4009, SBM4006), recorded on the components after
  the decorations (SBM4005 for a component that is not found), listed in `SbomProfileResult.Waived` without being
  counted, reported as stale (SBM7312) or expired (SBM7313) by the run, compared with the timestamp of the SBOM and
  never the wall clock, and the same inputs give byte-identical documents; the records that a run writes are shown by
  a later `CheckDetailed` as not applied, and that check agrees with the run when it is given the same waivers or the
  same decoration (decision D82).

### Test Scenarios

**ApiSubsystem_Generate_ThenCheckOfTheWrittenSbom_RecordedNotAppliedAndSameWaiversAgree**: The SBOM that a run with
waivers wrote, in both formats and for a waiver that holds and one that expired, is loaded and checked: without the
waivers the record is listed and the finding stays, and with the same waivers in `SbomCheckOptions.Waivers` the waived
findings and the findings are those of the run. This scenario is tested by the test of the same name (a theory).

**ApiSubsystem_Generate_ThenCheckWithTheSameDecoration_Agree**: A check that is given the decoration of the run in
`SbomCheckOptions.Decorations` applies its `waivers` alone and gives the waived findings of the run, in both formats.
This scenario is tested by the test of the same name (a theory).

**ApiSubsystem_Generate_WaiversOption_WaivedFindingsListedAndNotCounted**: Waivers of the options that name components
by name and by package URL are recorded; the waived findings leave the summary and the diagnostics, are listed as waived
and are not in the counts. This scenario is tested by the test of the same name (in `Api/ApiSubsystemWaiverTests.cs`).

**ApiSubsystem_Generate_WaiverUntil_ComparedWithTheSbomTimestamp**: A waiver holds on the day it names and expires on
the day after, judged by the timestamp of the SBOM, and a date that is long before the wall clock but after the
timestamp still holds. This scenario is tested by the test of the same name.

**ApiSubsystem_Generate_WaiverWithoutFinding_Sbm7312**: A waiver that matches no finding is SBM7312 in the result of the
run. This scenario is tested by the test of the same name.

**ApiSubsystem_Generate_WaiverInDecorationAndOptions_BothAppliedDuplicateIsSbm4006**: A waiver of a decoration and a
waiver of the options are both applied, and the same rule for the same component from both is SBM4006. This scenario is
tested by the test of the same name.

**ApiSubsystem_Generate_InvalidWaiver_ThrownBeforeAnythingIsRead**: An invalid waiver stops the run before the package
is read, and a component that is not found is SBM4005. This scenario is tested by the test of the same name.

**ApiSubsystem_Options_Waivers_SnapshotAndNull**: The waivers of the options are a snapshot and a null list is
rejected. This scenario is tested by the test of the same name.

**ApiSubsystem_Generate_WithWaivers_ByteIdenticalForTheSameInputs**: The same inputs and timestamp give byte-identical
documents with waivers in both formats. This scenario is tested by the test of the same name.

**ApiSubsystem_Load_MisnamedCycloneDxFile_Detected**: The CycloneDX 1.5 fixture `hand-made-15.cdx.json` is copied to a
temporary file with the extension `.spdx.json` and loaded by path; `Format` is `CycloneDx` and `FormatVersion` is
`1.5`. This scenario is tested by `ApiSubsystem_Load_MisnamedCycloneDxFile_Detected`.

**ApiSubsystem_Save_DroppedData_ReturnsCodedWarning**: The CycloneDX 1.5 fixture `hand-made-15.cdx.json`, which has a
service, is loaded and saved as SPDX; the result contains exactly one SBM2006 diagnostic whose message names
`services`, with warning severity. This scenario is tested by `ApiSubsystem_Save_DroppedData_ReturnsCodedWarning`.

**ApiSubsystem_Load_InvalidJson_ThrowsCodedException**: The truncated JSON `{"bomFormat": ` is loaded from a stream; an
`SbomException` with exactly one diagnostic, SBM1002 with error severity, is thrown. This scenario is tested by
`ApiSubsystem_Load_InvalidJson_ThrowsCodedException`.

**ApiSubsystem_Components_CyclicDependencies_Exposed**: A generated document of the cyclic corpus model is saved as
CycloneDX and loaded again from the bytes; a depth-first traversal from the subject over `DependsOn`, tracking the
visited views, ends and reaches `Cycle.A`, `Cycle.B` and `Demo.Cycle`. This scenario is tested by
`ApiSubsystem_Components_CyclicDependencies_Exposed`.

**ApiSubsystem_Generate_FromFixtureFiles_Succeeds**: The generator is called with options that hold only data (a package
path, one assets binding, a timestamp text and the subject kind) and fixture files; the document has the subject of the
package and saves as CycloneDX without diagnostics, an unknown subject kind throws `ArgumentException`, and null options
throw `ArgumentNullException`. This scenario is tested by `ApiSubsystem_Generate_FromFixtureFiles_Succeeds`.

**ApiSubsystem_Options_ListsChangedAfterCreation_SnapshotUsed**: The generation, embed and binding options keep a
read-only snapshot of the lists that the caller gave, and reject a null list. This scenario is tested by
`ApiSubsystem_Options_ListsChangedAfterCreation_SnapshotUsed`.

**ApiSubsystem_Package_Embed_AddsBothSbomsToPackage**: `NupkgSbom.Embed` is called on a generated package with its
document; no error diagnostic is returned and the package holds the CycloneDX and the SPDX entry under `_manifest/`.
This scenario is tested by `ApiSubsystem_Package_Embed_AddsBothSbomsToPackage`.

**ApiSubsystem_Package_ReadEmbedded_ReturnsDocumentOrNothing**: `NupkgSbom.ReadEmbedded` returns null for a package that
embeds nothing and the document of the package after the embedding. This scenario is tested by
`ApiSubsystem_Package_ReadEmbedded_ReturnsDocumentOrNothing`.

**ApiSubsystem_Package_Verify_ReportsDifferences**: `NupkgSbom.Verify` returns no finding for a package that embeds its
SBOMs and an SBM6003 error after a file that the SBOMs do not list is added. This scenario is tested by
`ApiSubsystem_Package_Verify_ReportsDifferences`.

**ApiSubsystem_Package_Extract_WritesOneFilePerFormat**: `NupkgSbom.Extract` with one requested format writes exactly
one `.cdx.json` file into the folder that the caller names. This scenario is tested by
`ApiSubsystem_Package_Extract_WritesOneFilePerFormat`.

**ApiSubsystem_Package_Extract_NamespaceBase_WritesSpdxUnderBase**: `NupkgSbom.Extract` with
`SbomExtractOptions.NamespaceBase` `https://example.com/api` writes one SPDX file whose namespace starts with that base
followed by `/`, and the base `https://example.com/api?x` throws an `SbomException` with SBM3011 and creates no folder.
This scenario is tested by `ApiSubsystem_Package_Extract_NamespaceBase_WritesSpdxUnderBase`.

**ApiSubsystem_Package_InvalidCall_RejectedWithoutTouchingPackage**: A null document throws `ArgumentNullException`, an
empty package path throws `ArgumentException` in `Embed`, `Verify` and `ReadEmbedded`, and the package is byte-identical
afterwards. This scenario is tested by `ApiSubsystem_Package_InvalidCall_RejectedWithoutTouchingPackage`.

**ApiSubsystem_Package_Verify_SuppliedDocument_ReportsDifferences**: `NupkgSbom.Verify` with a document that the caller
supplies returns no finding for the package that the document describes and an SBM6003 error after a file that the
document does not list is added. This scenario is tested by
`ApiSubsystem_Package_Verify_SuppliedDocument_ReportsDifferences`.
