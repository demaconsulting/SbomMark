### SbomDocument

#### Verification Approach

`SbomDocument` is verified with unit tests defined in `SbomDocumentTests.cs`. The tests use the real Model and
Formats units, because the unit's behavior is the composition of format detection, reading, canonicalization, identity
and writing; no mocking or test doubles are required. Loaded documents come from the committed foreign SBOM fixtures
of the core test project (`Fixtures/Foreign` and `Fixtures/Unsupported`); generated documents are created from the
shared test corpus `CorpusModels` through the internal constructor, using the `Document` helper of `TestSupport`,
because PR 3 has no public generation. Saved output is parsed with `System.Text.Json` and inspected.

#### Test Environment

N/A - standard test environment. The fixtures are copied to the test output folder by the test project; the tests
that write files use unique names in the temporary folder and delete them afterwards.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A CycloneDX document loads from a stream with its format, version and subject, and the stream stays open.
- A missing file gives SBM1001 with the path as location; content that is not JSON gives SBM1002; JSON that does not
  match the format's object model gives SBM1003.
- A document saves as SPDX 2.3 to a stream that stays open, and as CycloneDX 1.6 to a file path.
- An undefined format value is rejected with `ArgumentOutOfRangeException` before anything is written.
- A same-family save of an SPDX 2.2 or a CycloneDX 1.4 source gives the information diagnostic SBM1103 or SBM1105.
- An SPDX source saved as CycloneDX keeps its first organization creator as the SBOM creator.
- The view lists every component including the subject, and the authors are the organization and person creators.
- A generated document has no format, no format version and no load diagnostics.
- Problems found while reading are reported in `LoadDiagnostics`.
- Checking a document returns the findings of the named profiles and the license policy ordered by code, with the
  clauses, and leaves the document unmodified; no options check nothing; an unknown profile is SBM7306 and a missing
  policy file SBM7305.
- A check skips the components that do not ship by default, with one SBM7307 information, and evaluates them with
  `IncludeExcluded`.
- A check classifies the components that only an upstream SBOM describes from the properties of the document and reports
  them as SBM7308 (the default of `UpstreamConformance`), SBM7309 or one SBM7310 (decision D69).
- `CheckDetailed` returns the findings that `Check` returns, the findings that the waivers of the caller accept, and the
  waivers that the document records without applying them, ordered by
  code and then by component name; `Check` returns the same findings as `CheckDetailed` (decision D82).

#### Test Scenarios

**WaiverConformance_CheckDetailed_SeveralWaived_OrderedAndCheckReturnsTheActiveFindings** and
**WaiverConformance_CheckDetailed_WaivedComponent_LeavesTheFindingAndIsListedWaived**: The waived findings are ordered
by code and then by component name and carry the code, the severity, the component, the reason, the reviewer and the
expiry, and the flat result of `Check` is the `Findings` of `CheckDetailed`. These scenarios are tested by the tests of
the same names (in `Conformance/WaiverConformanceTests.cs`, see *WaiverEngine Verification*).

**SbomDocument_Load_CycloneDxStream_ReturnsDocument**: The CycloneDX 1.6 fixture `dotnet-cyclonedx-16.cdx.json` is
loaded from an open file stream; `Format` is `CycloneDx`, `FormatVersion` is `1.6`, the subject is named `x`, and the
stream can still be read. This scenario is tested by `SbomDocument_Load_CycloneDxStream_ReturnsDocument`.

**SbomDocument_Load_MissingFile_ThrowsSbm1001**: A path in the temporary folder that does not exist is loaded; an
`SbomException` with exactly one diagnostic, SBM1001 with the path as location, is thrown. This scenario is tested by
`SbomDocument_Load_MissingFile_ThrowsSbm1001`.

**SbomDocument_Load_NotJson_ThrowsSbm1002**: The text fixture `not-json.txt` is loaded; an `SbomException` whose first
diagnostic is SBM1002 is thrown. This scenario is tested by `SbomDocument_Load_NotJson_ThrowsSbm1002`.

**SbomDocument_Load_SchemaMismatch_ThrowsSbm1003**: A CycloneDX 1.6 document whose `components` value is a string
instead of an array is loaded from a stream; an `SbomException` whose first diagnostic is SBM1003 is thrown. This
scenario is tested by `SbomDocument_Load_SchemaMismatch_ThrowsSbm1003`.

**SbomDocument_Save_SpdxToStream_WritesSpdx23**: The loaded CycloneDX fixture is saved as SPDX to a memory stream; the
output has `spdxVersion` `SPDX-2.3`, and the stream can still be written. This scenario is tested by
`SbomDocument_Save_SpdxToStream_WritesSpdx23`.

**SbomDocument_Save_ToPath_CreatesFile**: A generated document of the minimal corpus model is saved as CycloneDX to a
temporary file path; the file holds a document with `specVersion` `1.6`. This scenario is tested by
`SbomDocument_Save_ToPath_CreatesFile`.

**SbomDocument_Save_UndefinedFormat_ThrowsArgumentOutOfRange**: A generated document is saved with the undefined
format value 99; `ArgumentOutOfRangeException` is thrown and the stream stays empty. This scenario is tested by
`SbomDocument_Save_UndefinedFormat_ThrowsArgumentOutOfRange`.

**SbomDocument_Save_OlderSourceVersion_UpgradeInformation**: The SPDX 2.2 fixture `microsoft-reqstream.spdx.json` is
saved as SPDX and the CycloneDX 1.4 fixture `hand-made-14.cdx.json` is saved as CycloneDX; the first save returns one
SBM1103 and the second one SBM1105, both with information severity. This scenario is tested by
`SbomDocument_Save_OlderSourceVersion_UpgradeInformation`.

**SbomDocument_Save_SpdxCreatorsZetaThenAlpha_ZetaIsCycloneDxManufacturer**: The SPDX 2.3 fixture
`spdx-annotated-23.spdx.json` is loaded with the organization creators `Zeta Org` then `Alpha Org` placed in front of
its own creators, and saved as CycloneDX; `metadata.manufacturer` (the BSI SBOM creator) is `Zeta Org`, not the
alphabetically first `Alpha Org`, and `Zeta Org` is the first author. This scenario is tested by
`SbomDocument_Save_SpdxCreatorsZetaThenAlpha_ZetaIsCycloneDxManufacturer`.

**SbomDocument_Components_LoadedDocument_ListsEveryComponent**: The SPDX 2.3 fixture `spdx-annotated-23.spdx.json` is
loaded; `Components` holds the four packages `Example.App`, `Example.BuildTool`, `Example.DevTool` and
`Example.Runtime`, and the subject is one of them. This scenario is tested by
`SbomDocument_Components_LoadedDocument_ListsEveryComponent`.

**SbomDocument_Authors_LoadedSpdx_ListsCreators**: The SPDX 2.3 fixture `spdx-annotated-23.spdx.json` is loaded;
`Authors` is the organization `Example Org` followed by the person `John Smith`, and the tool creator is not listed.
This scenario is tested by `SbomDocument_Authors_LoadedSpdx_ListsCreators`.

**SbomDocument_Format_GeneratedDocument_IsNull**: A generated document of the minimal corpus model is created; `Format`
and `FormatVersion` are null, `LoadDiagnostics` is empty, and `Timestamp` is the corpus timestamp. This scenario is
tested by `SbomDocument_Format_GeneratedDocument_IsNull`.

**SbomDocument_LoadDiagnostics_InvalidLicense_Reported**: The CycloneDX 1.4 fixture `hand-made-14.cdx.json`, which
has an invalid license expression and a dangling reference, is loaded; `LoadDiagnostics` contains SBM1104. This
scenario is tested by `SbomDocument_LoadDiagnostics_InvalidLicense_Reported`.

**SbomDocument_IsModified_ComparesRevisionDigests**: A loaded CycloneDX document is saved, a component description is
changed, and then changed back; the document is not modified after the save, modified after the change and not modified
after the change is undone, because only the revision digest counts. This scenario is tested by
`SbomDocument_IsModified_ComparesRevisionDigests`.

**SbomDocument_Check_ProfilesAndPolicy_ReturnsFindingsInCodeOrder**: The CycloneDX 1.4 fixture `hand-made-14.cdx.json`
is checked against the BSI and NTIA profiles and a policy file that allows MIT and treats NOASSERTION as an error; the
findings are ordered by code, include SBM7210 for CycloneDX 1.4, every SBM72xx finding has a clause, and the document is
not modified. This scenario is tested by `SbomDocument_Check_ProfilesAndPolicy_ReturnsFindingsInCodeOrder`.

**SbomDocument_Check_ProfilesChangedAfterCreation_SnapshotUsed**: Options are created from a list of profile names that
is emptied afterwards; the check still evaluates the BSI profile, the options still report it, and a null list of names
throws `ArgumentNullException`. This scenario is tested by
`SbomDocument_Check_ProfilesChangedAfterCreation_SnapshotUsed`.

**SbomDocument_Check_NoOptionsUnknownProfileMissingPolicy_EmptyOrRejected**: Default options give no finding, null
options throw `ArgumentNullException`, the profile `nope` throws an `SbomException` with SBM7306, and a missing policy
file throws one with SBM7305. This scenario is tested by
`SbomDocument_Check_NoOptionsUnknownProfileMissingPolicy_EmptyOrRejected`.

**SbomDocument_Check_Default_SkipsBuildOnlyAndReportsSbm7307**: A loaded CycloneDX document whose only defect (no
supplier) is on a build-only analyzer, checked with the NTIA profile, gives only the SBM7307 information, which counts
`1 skipped (Analyzer.One)`. This scenario is tested by the test of the same name.

**SbomDocument_Check_IncludeExcluded_EvaluatesBuildOnlyComponents**: The same document checked with
`IncludeExcluded = true` gives only the SBM7001 warning naming the analyzer. This scenario is tested by the test of the
same name.

**SbomDocument_Check_UpstreamConformanceModes_ClassifyFromLoadedDocumentProperties**: The generated consumer SBOM of a
package whose embedded SBOM lists components that only it describes is saved as CycloneDX and loaded; checked with the
NTIA profile it gives two SBM7308 warnings (also with the default options), two SBM7309 errors with `Error`, and one
SBM7310 information with `Ignore`, and the first-party SBM7001 names only the package without authors in every mode.
This scenario is tested by the test of the same name (decision D69).
