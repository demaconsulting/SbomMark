### SbomGenerator

#### Verification Approach

`SbomGenerator` and the data types of its options and result are verified by the Api subsystem test in
`Api/ApiSubsystemGeneratorTests.cs`, which calls the public `Generate` with options built only from data (a package
path, a list of bindings, a timestamp text and a subject kind) and fixture files from the `PackageFixture` helper. The
real Generation subsystem runs behind it; nothing is mocked. The unit requirements for the folder and installer
behavior, the decoration and the conformance profiles link to tests that call the public `Generate` as well: the folder
tests of `FolderEngineTests.cs` and `FolderGenerationTests.cs` (with the `FolderFixture`), the decoration tests of
`DecorationGenerationTests.cs` and the conformance test of `GenerationIntegrationTests.cs`. The generator is a thin
entry point whose behavior is the behavior of the engines behind it, so the unit requirements link to these tests.

#### Test Environment

N/A - standard test environment. The fixture is created in a unique temporary folder and deleted after the test.

#### Acceptance Criteria

- The tests pass.
- The decorations of a run read the text files that they name from the package or the payload folder of the run, and a
  file that is not there is SBM4012 (decision D77).
- A generated document has the subject of the package and saves as CycloneDX without diagnostics.
- An unknown subject kind throws `ArgumentException` and null options throw `ArgumentNullException`.
- An invalid entry of the project licenses (decision D68) throws `ArgumentException`, and the list is copied when it is
  set.
- A folder is described when the options name a payload folder; an installer evidence gives the SBOM the identity of an
  MSI and labels the evidence, and an undefined evidence is rejected.
- A decoration of the options is applied to the document, and a colliding decoration is rejected with SBM4006.
- The conformance profiles are evaluated on the finished document, none for an empty list, and an unknown profile is
  rejected with SBM7306.
- The component rules skip a build-only package by default, which stays in both SBOM formats, with one SBM7307
  information, and evaluate it when `ConformanceIncludeExcluded` is true.
- The findings that only an upstream SBOM causes are SBM7308 warnings by default, SBM7309 errors or one SBM7310
  information by `UpstreamConformance` (decision D69).
- The result groups the conformance findings by profile in the order of the options, as the same diagnostic objects,
  with counts that match the findings, leaves the diagnostics as they were, and has an empty summary, never null, for an
  empty list of profiles (decision D80).
- `Waivers` is a snapshot, a null list is rejected, an invalid waiver is reported before any input is read, and the
  waivers are recorded after the decorations, so that a waiver can name a component that a decoration added (decision
  D82; the scenarios are those of *Api Verification*).

#### Test Scenarios

**ApiSubsystem_Generate_FromFixtureFiles_Succeeds**: The generator is called with a package, one binding (target
framework `net10.0`, no runtime identifier), a timestamp text and the subject kind `library`; the document has the
subject `Fixture.Lib` and saves as CycloneDX with no diagnostics. A call with the kind `gadget` throws
`ArgumentException`, and a call with null options throws `ArgumentNullException`. This scenario is tested by
`ApiSubsystem_Generate_FromFixtureFiles_Succeeds`.

**ApiSubsystem_Options_ListsChangedAfterCreation_SnapshotUsed**: Options and a binding are created from lists that are
emptied afterwards; they keep their values, the lists that they expose are read-only, and a null list throws
`ArgumentNullException`. The embed options behave the same. This scenario is tested by
`ApiSubsystem_Options_ListsChangedAfterCreation_SnapshotUsed`.

**ApiSubsystem_Generate_InvalidProjectLicense_ThrowsArgumentException**: A project license that is null, has no name (or
only white space), states neither a license nor a license file, or states both is an `ArgumentException` from
`Generate`, before anything is read; a valid list is accepted. The options also keep a snapshot of `ProjectLicenses` and
reject a null list (`ApiSubsystem_Options_ListsChangedAfterCreation_SnapshotUsed`). This scenario is tested by
`ApiSubsystem_Generate_InvalidProjectLicense_ThrowsArgumentException` (decision D68).

**ApiSubsystem_ProjectLicenseDecorations_SnapshotNullListAndNullElement**: The decorations of a project license keep a
read-only snapshot of the caller's list (the default is none), a null list throws `ArgumentNullException` when it is
set, and a null decoration in the list is an `ArgumentException` that names the project from `Generate`, before anything
is generated. This scenario is tested by the test of the same name (decision D68, 0.1.6).

**GenerationSubsystem_Folder_BothFormatsRoundTrip**: A publish folder is described and both formats round trip. This
scenario is tested by `GenerationSubsystem_Folder_BothFormatsRoundTrip`.

**FolderEngine_Generate_SubjectLicenseAndDecorationOverride_DecorationWins**: A folder with `SubjectLicense` MIT, the
package URL and the home page of a tool wrapper, and a decoration override of the subject that states Apache-2.0 as the
declared and the concluded license: the document says Apache-2.0 with the provenance of the decoration, keeps the
package URL and the home page of the options, and reports no SBM3010, SBM3051 or SBM4009 (decision D74). This scenario
is tested by `FolderEngine_Generate_SubjectLicenseAndDecorationOverride_DecorationWins`.

**FolderEngine_Generate_InstalledBytes_HasMsiIdentityAndInstalledContext**,
**FolderEngine_Generate_PayloadFolder_LabelsPayloadEvidence**,
**FolderEngine_Generate_FallbackFolder_LabelsFallbackEvidence** and
**FolderEngine_Generate_UndefinedInstallerEvidence_Rejected**: The installer evidence of the options
(`SbomInstallerEvidence`) gives the identity of an MSI and states in the creation context whether the hashes are those
of the installed bytes, of the payload that is bound into an installer (SBM3023) or of a fallback payload (SBM3022); an
undefined value is rejected. These scenarios are tested by the four tests of the same names.

**DecorationGeneration_Generate_DecorationApplied_WarningsInResult** and
**DecorationGeneration_Generate_CollidingDecoration_ThrowsSbm4006**: The decoration of the options adds a component, a
relationship and an override to the generated document and returns its warnings, and a colliding decoration is the error
SBM4006. These scenarios are tested by the two tests of the same names.

**SbomMarkCore_Generate_ConformanceProfiles_NoneOtherAndUnknown**: No profile gives no conformance finding, the NTIA
profile gives only its findings, and an unknown profile is rejected with SBM7306. This scenario is tested by
`SbomMarkCore_Generate_ConformanceProfiles_NoneOtherAndUnknown`.

**ApiSubsystem_Generate_ConformanceSummary_GroupsDiagnosticsByProfile**: The fixture package is generated with the
profiles `bsi-tr-03183-2` and `ntia-2021`, and with none. The summary lists the two profiles in that order; the errors
and the warnings of each profile equal the findings of that severity; the BSI profile has findings; every finding and
note is one of the diagnostics of the result (the same object), and the SBM7xxx codes of the diagnostics equal those of
the findings and the notes together. With no profile the summary has no profile and no note, and the diagnostics hold no
SBM7xxx code. This scenario is tested by the test of the same name (decision D80).

**SbomMarkCore_Generate_BuildOnlyPackage_ConformanceSkipsItByDefault**: A tool whose restore graph has build-only
analyzers is generated with all three profiles. By default both formats list `SonarAnalyzer.CSharp` (CycloneDX
`scope: excluded`), no warning names the analyzers, and one SBM7307 information names `SonarAnalyzer.CSharp`; with
`ConformanceIncludeExcluded` there is no SBM7307 and SBM7207 names `Microsoft.SourceLink.GitHub`. This scenario is
tested by the test of the same name.

**SbomGenerator_Generate_NtiaOnConsumerOfFlatSbom_DefaultWarnReportsUpstreamAsWarningsOnly**,
**SbomGenerator_Generate_UpstreamErrorMode_ReturnsSbm7309Errors**,
**SbomGenerator_Generate_UpstreamIgnoreMode_ReturnsNoUpstreamFindings**,
**SbomGenerator_Generate_FirstPartyGapNextToUpstream_StillFailsWithOriginalCode**,
**SbomGenerator_Generate_SupplierDecorationOnUpstreamComponent_ResolvesTheFinding** and
**RuleEngine_Evaluate_DefaultMode_IsWarn**: The generator is called with `UpstreamConformance` at each value, with the
NTIA profile, for a consumer of a package whose embedded SBOM lists components that only it describes: two SBM7308
warnings by default (also the default of the options), two SBM7309 errors, one SBM7310 information; the gap of a
first-party package is SBM7001 in every mode; a supplier that the decoration states resolves the component's finding
(see *Conformance Verification*). These scenarios are tested by the tests of the same names (decision D69).

**SbomMarkCore_Generate_ReviewedConclusion_StaleAndUnusedWarn**: Conclusions for `Declared.Pkg` at the unresolved
version `9.9.9`, for the package `Example.Missing` and for `Declared.Transitive` give one SBM3046 warning (naming
`Declared.Pkg 9.9.9`), one SBM3047 warning (naming `Example.Missing`), no change for `Declared.Pkg` and the review
provenance for `Declared.Transitive`. This scenario is tested by the test of the same name (decision D54).

**SbomMarkCore_Generate_ReviewedConclusion_RangeAndDeclaredGuard_RecordedInBothFormatsOrWarnsSbm3049**: A conclusion for
`Declared.Pkg` (declared `Apache-2.0`) with the range `[1.0.0, 2.0.0)` and the declared license `apache-2.0` is applied
with no SBM3046, SBM3047 or SBM3049; the CycloneDX component has the property `sbommark:licenseReviewedDeclared` with
`Apache-2.0` next to the reason, and the SPDX package comment holds the line
`sbommark:licenseReviewedDeclared=Apache-2.0`. The same conclusion with the declared license `MIT` is one SBM3049
warning "declared license changed since review: was MIT, now Apache-2.0", with no conclusion, no reviewed declared
property and no SBM3046 or SBM3047. This scenario is tested by the test of the same name (decision D55).

**SbomMarkCore_Generate_InvalidConclusion_ThrowsSbm3048BeforeEngine**: Two invalid conclusions (a license that is not an
expression, an empty reason) with a package path that does not exist throw an `SbomException` of two SBM3048 errors, and
not SBM3007, so the validation runs before any input is read. This scenario is tested by the test of the same name.

**SbomMarkCore_Generate_ConclusionNamingSubject_SubjectKeepsFirstPartyConclusion**: A conclusion that names the subject
leaves its first-party conclusion and is reported as unused (SBM3047). This scenario is tested by the test of the same
name.
**GenerationSubsystem_Plugin_AddsComponentsEdgesAndProvenance**,
**GenerationSubsystem_Detectors_Folder_IgnoredWithSbm3028** and **GenerationSubsystem_Detectors_Folder_PluginRuns**: The
detector plugins of the options are run for a package and for a folder, giving the plugin the identity of the subject
and adding its components and edges with the provenance; a package detector that is named for a folder is ignored with
the warning SBM3028. These scenarios are tested by the three tests of the same names (see *Generation Verification*).

**DecorationGeneration_Generate_TextFiles_NoticesAndBothFormatsCarryTheTexts** and
**DecorationGeneration_Generate_TextFilesFromFolder_ReadOrSbm4012**: The generator gives the decorations of a run the
package (or the payload folder) of the run: the text of an RTF license and the copyright line of a copyright file reach
the document, and a license file that the package or folder does not hold is SBM4012 from `Generate` (see *Decoration
Verification*). These scenarios are tested by the two tests of the same names (decision D77).
