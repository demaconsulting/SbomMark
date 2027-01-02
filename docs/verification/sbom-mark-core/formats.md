## Formats

### Verification Approach

The `Formats` subsystem is verified by integration tests defined in `FormatsSubsystemTests.cs`. Each test exercises the
units of the subsystem together through their internal interfaces, the way `SbomDocument` uses them: a write
canonicalizes the model with `ModelOrdering.Canonicalize`, derives the identity with `SbomIdentity.ForGenerated`, calls
`CycloneDxWriter.Write` or `SpdxWriter.Write` (directly or through the adapters of `FormatRegistry`) and normalizes the
text with `JsonOutput.Normalize`; a read detects the bytes with `FormatDetector.Detect`, calls `CycloneDxReader.Read`
or `SpdxReader.Read` (directly or through the registry) and canonicalizes the model.
Several tests write a model and read the output back, so that a writer and a reader verify each other.

The models are built with the shared test corpus `CorpusModels`: `FullPackage` (a BSI-attributed package with nested
files, a bundled component, the three dependency scopes, every completeness state and a license reference with text),
`EveryDropKind` (a model that holds every kind of data a writer must drop), `Minimal`, and every builder of
`CorpusModels.Cases`. The foreign fixtures `Fixtures/Foreign/hand-made-14.cdx.json` (CycloneDX 1.4 with the legacy
tools array and the deprecated `manufacture` field) and `Fixtures/Foreign/spdx-annotated-23.spdx.json` (SPDX 2.3 with
`DEPENDS_ON NONE` and a `BUILD_TOOL_OF` relationship) are read from files. The JSON helpers of the corpus `TestSupport`
class find components, packages, properties and relationships in the parsed output.

The unit tests of the subsystem use the helper class `FormatsTestSupport`, which calls one writer or reader directly
with a fixed identity (`urn:uuid:00000000-0000-5000-8000-000000000001`, version 1 and an example namespace) and builds
minimal SPDX documents, packages and relationships as JSON text (see the unit verification documents: *FormatDetector*,
*FormatRegistry*, *CycloneDxWriter*, *CycloneDxReader*, *SpdxWriter*, *SpdxReader*, *JsonOutput*, *CycloneDxJsonModel*,
*SpdxJsonModel* and *FormatShared Verification*).

No mocking is applied: the real Model types, SbomMark's own CycloneDX and SPDX JSON types and the real `DiagnosticList`
are used.

### Test Environment

The fixture files under `test/DemaConsulting.SbomMark.Tests/Fixtures/` are copied to the test output folder by the test
project (`CopyToOutputDirectory`), and the tests locate them with `TestSupport.Fixture`. The byte-level test checks the
line endings on the operating system it runs on, so the deterministic output is evidenced by running the suite on every
operating system of the CI build. No other setup is required.

### Acceptance Criteria

- All integration tests pass with zero failures.
- The text that a component has for a listed license identifier survives both formats in both directions and a second
  save in each, stays with that component, and a text of SbomMark 0.4.0 that belongs to no component is kept in SPDX and
  reported on a save as CycloneDX (decisions D77 and D84).
- A CycloneDX component with mixed license forms is reported and keeps every license, and a CycloneDX component with
  `scope: excluded` and no dependency entry is written as excluded in CycloneDX and as `BUILD_TOOL_OF` in SPDX.
- CycloneDX output nests files under their container, keeps bundled components at top level with the container's
  dependency and assembly composition, acknowledges licenses and keeps the concluded license under the one-expression
  rule, writes completeness as compositions, and uses the BSI taxonomy literals including
  `bsi:component:effectiveLicense`.
- SPDX output describes the subject with `DESCRIBES` only, maps the scopes to relationship types that read back to the
  same scopes, writes `DEPENDS_ON NONE` (complete) and `DEPENDS_ON NOASSERTION` (incomplete, and nothing for unknown),
  writes `packageFileName` and the actual extracted
  license text, writes no verification code for packages without files, has a SHA-1 on every file of every corpus
  model, and uses validator-accepted actor and timestamp formats.
- The CycloneDX reader maps the assembly composition with the containment hint to *contains* and reads the CycloneDX
  1.4 legacy tools and deprecated manufacture; the SPDX reader reads `DEPENDS_ON NONE` as known-empty,
  `DEPENDS_ON NOASSERTION` as incomplete and `BUILD_TOOL_OF` as the build scope.
- The output of both writers has LF line endings, no byte order mark and exactly one final newline.
- Each kind of dropped data gives exactly one warning with its count, with the expected set of codes per format.
- Duplicate input references are reported (SBM1102), and written references are unique in both formats.
- Loaded SPDX relationships keep their source type while it describes the edge, and relationships that the model cannot
  hold are restored with their original type or dropped with SBM2016 when their element is gone.
- An SPDX 2.2 source is saved as SPDX 2.3 with a new namespace and SBM1103; a CycloneDX 1.7 source is saved as 1.6 with
  SBM1106 and one SBM2006 warning that counts the data that exists only in 1.7.
- A save in the source family reports only the data that no extension bag restores; a save in the other family reports
  every unmapped category.
- Every readable version is read through the format registry and written back through the registry's writer of its
  family, whose output is detected as the writer's version and reads back with the same components.
- No type of the library assembly uses, and the assembly does not reference, NJsonSchema or the libraries it brings
  (the schema validation is a command of the tool, decision D81).
- The conformance waivers of a component are written as component properties in CycloneDX and as one `REVIEW`
  annotation for each waiver in SPDX, read back from both as records, kept through a conversion in both directions, and
  shown by a check and never applied by it: the check of the written SBOM gives the findings of the model without the
  records, and with the waivers of the caller it agrees with the check of the model; a foreign SPDX annotation next to a
  waiver is kept and counted as before; an annotation that is not a `REVIEW` annotation with a valid annotator and date,
  a waiver line in a package comment, and a waiver that an edited SBOM records in an invalid form are not read as
  waivers; conflicting duplicates are reported as SBM1108 (decision D82).

### Test Scenarios

**WaiverRoundTrip_CycloneDx_WaiversAreComponentProperties**: A model with waivers on the subject and on a component is
written as CycloneDX; the waivers are component properties with the exact names and values
(`sbommark:waiver:<rule>`, `:reviewed-by`, `:until`), and the loaded document holds the same waivers. This scenario is
tested by the test of the same name.

**WaiverRoundTrip_Spdx_WaiversAreReviewAnnotationsOfThePackage**: The same model is written as SPDX; the package has one
`REVIEW` annotation for each waiver, with the annotator `Person: <reviewed-by>` or `Tool: SbomMark`, the creation time
of the document as the date and the sorted `name=value` lines as the comment, and the waiver properties are not in the
package comment. This scenario is tested by the test of the same name.

**WaiverRoundTrip_CycloneDx_CheckOfTheWrittenSbomAgreesWithTheModel** and
**WaiverRoundTrip_Spdx_CheckOfTheWrittenSbomAgreesWithTheModel**: The written and loaded document shows the records as
not applied and gives the findings of the model; with the waivers of the caller it gives the same waived findings and
the same findings as the model. These scenarios are tested by the tests of the same names.

**WaiverRoundTrip_CrossFormat_WaiversSurviveBothConversions**: A waiver survives CycloneDX to SPDX to CycloneDX and
back. This scenario is tested by the test of the same name.

**WaiverRoundTrip_Spdx_ForeignAnnotationNextToWaiver_ReadKeptAndNotDuplicated**: A foreign annotation beside a waiver
annotation is counted as unmapped data, kept by a same-family save and not duplicated, while the waiver is read. This
scenario is tested by the test of the same name.

**WaiverRoundTrip_Spdx_AnnotationNotInTheRecordedForm_NotReadAndKept** and
**WaiverRoundTrip_Spdx_WaiverLineInPackageComment_NotRead**: An annotation of another type, with an annotator that is
no SPDX actor or with a date that is no SPDX date-time is not read as a waiver and is kept as a foreign annotation
without a diagnostic, and a waiver line in a package comment is not read. These scenarios are tested by the tests of the
same names (the first is a theory).

**WaiverRoundTrip_Spdx_DuplicateAnnotations_ConflictReportedIdenticalAccepted** and
**WaiverRoundTrip_CycloneDx_DuplicateProperties_ConflictReportedIdenticalAccepted**: Two records of one rule and
component that say different things are one SBM1108 warning, the first is read and the other is kept; an identical
repeat is silent. These scenarios are tested by the tests of the same names.

**WaiverRoundTrip_RevisionDigest_WaiverAdded_DigestChanges**: Adding a waiver to a loaded document changes its revision
digest, and an identical waiver does not. This scenario is tested by the test of the same name.

**WaiverRoundTrip_CycloneDx_EditedInvalidWaiver_FindingReportedAndRecordNotShown**: A recorded waiver with an
unreadable expiry date is not read, is not shown and the finding is reported. This scenario is tested by the test of the
same name.

**WaiverRoundTrip_ForeignCycloneDx_RecordedWaiverOfItsOwnGap_DoesNotExcuseTheFinding**: A hand-written CycloneDX SBOM
that records a waiver of its own gap is checked: the finding is reported, nothing is waived and the waiver is listed as
recorded. This scenario is tested by the test of the same name (a theory).

**WaiverRoundTrip_Sbm7008_WaivedAndStaleAgreeInBothFormats** and
**WaiverRoundTrip_Sbm7008_CompleteWithDependencyReadsUnknownInSpdx_WaiverStaleInBothFormats**: A waiver of SBM7008
agrees in both formats with the SPDX completeness mapping (an unmarked dependency set reads as unknown): the waiver of a
known unknown holds after a round trip, and the waiver of a component that satisfies the rule is SBM7312 in the model,
in CycloneDX and in SPDX. These scenarios are tested by the tests of the same names.

**FormatsSubsystem_WriteCycloneDx_FullPackage_NestsFilesUnderContainer**: The full package model is written as
CycloneDX; the bundled component's single file `tools/bundled/bundled-tool.exe` is nested in it, and the metadata
component holds the subject's three files. This scenario is tested by
`FormatsSubsystem_WriteCycloneDx_FullPackage_NestsFilesUnderContainer`.

**FormatsSubsystem_WriteCycloneDx_BundledComponent_TopLevelWithAssembly**: The full package model is written as
CycloneDX; `Bundled.Tool` is a top-level component, the subject's dependency entry lists it, and an `assemblies`
composition lists the subject. This scenario is tested by
`FormatsSubsystem_WriteCycloneDx_BundledComponent_TopLevelWithAssembly`.

**FormatsSubsystem_WriteCycloneDx_Licenses_AcknowledgedWithConcludedPreferred**: The every-drop model is written as
CycloneDX; the subject has one license entry, the expression `MIT AND Apache-2.0` acknowledged as `concluded`, and
SBM2003 is reported. This scenario is tested by
`FormatsSubsystem_WriteCycloneDx_Licenses_AcknowledgedWithConcludedPreferred`.

**FormatsSubsystem_WriteCycloneDx_Completeness_Compositions**: The full package model is written as CycloneDX; the
compositions use the aggregates `complete`, `incomplete` and `unknown`, in that order. This scenario is tested by
`FormatsSubsystem_WriteCycloneDx_Completeness_Compositions`.

**FormatsSubsystem_WriteCycloneDx_BsiProperties_TaxonomyLiterals**: The full package model is written as CycloneDX and
the `bsi:` properties of every component are collected; every executable, archive and structured value is one of the
taxonomy literals, and `bsi:component:filename` and `bsi:component:effectiveLicense` are present. This scenario is
tested by `FormatsSubsystem_WriteCycloneDx_BsiProperties_TaxonomyLiterals`.

**FormatsSubsystem_WriteSpdx_Describes_NoDocumentDescribes**: The full package model is written as SPDX; there is
exactly one `DESCRIBES` relationship from the document, and `documentDescribes` is absent. This scenario is tested by
`FormatsSubsystem_WriteSpdx_Describes_NoDocumentDescribes`.

**FormatsSubsystem_WriteSpdx_Scopes_MapToRelationshipTypes**: The full package model is written as SPDX and read back;
the output has `DEV_DEPENDENCY_OF` and `BUILD_TOOL_OF` relationships, and the subject's *depends-on* relationships
after the round trip have exactly the runtime, development and build scopes. This scenario is tested by
`FormatsSubsystem_WriteSpdx_Scopes_MapToRelationshipTypes`.

**FormatsSubsystem_WriteSpdx_Completeness_NoneAndNoAssertion**: The full package model is written as SPDX; the output
has both `DEPENDS_ON NONE` and `DEPENDS_ON NOASSERTION` relationships. This scenario is tested by
`FormatsSubsystem_WriteSpdx_Completeness_NoneAndNoAssertion`.

**FormatsSubsystem_Completeness_ThreeStates_RoundTripInBothFormats**: A component of each of the three completeness
states, without and with a dependency of its own, is written in CycloneDX and SPDX and read back; CycloneDX gives every
state back, SPDX gives every state back except a complete component with a dependency (read as unknown, the one state
that SPDX cannot hold; no case reads as more complete than it was written), and the SBM7008 findings of the two read
models are the same, given exactly for an unknown component without a dependency (GitHub issue #97). This scenario is
tested by the test of the same name (a theory over the six cases).

**FormatsSubsystem_WriteSpdx_FileName_PackageFileName**: The full package model is written as SPDX; `YamlDotNet` has
the `packageFileName` `yamldotnet.16.3.0.nupkg`. This scenario is tested by
`FormatsSubsystem_WriteSpdx_FileName_PackageFileName`.

**FormatsSubsystem_WriteSpdx_LicenseRef_ExtractedTextIsActualText**: The full package model is written as SPDX; the
single extracted-licensing entry has the actual license text of the model. This scenario is tested by
`FormatsSubsystem_WriteSpdx_LicenseRef_ExtractedTextIsActualText`.

**FormatsSubsystem_WriteSpdx_PackageWithoutFiles_NoVerificationCode**: The full package model is written as SPDX;
every package without `hasFiles` has `filesAnalyzed` false and no verification code. This scenario is tested by
`FormatsSubsystem_WriteSpdx_PackageWithoutFiles_NoVerificationCode`.

**FormatsSubsystem_WriteSpdx_EveryFile_HasSha1**: Every model of `CorpusModels.Cases` is written as SPDX; every file of
every output has a SHA1 checksum. This scenario is tested by `FormatsSubsystem_WriteSpdx_EveryFile_HasSha1`.

**FormatsSubsystem_WriteSpdx_SupplierAndTimestamp_ValidatorFormats**: The full package model gets the person supplier
`Jane Doe` with an email and a timestamp with a fraction of a second, and is written as SPDX; the subject's supplier is
`Person: Jane Doe (jane@example.com)` and `created` is `2026-12-01T12:00:00Z`. This scenario is tested by
`FormatsSubsystem_WriteSpdx_SupplierAndTimestamp_ValidatorFormats`.

**FormatsSubsystem_ReadCycloneDx_AssemblyComposition_MappedToContains**: The full package model is written as
CycloneDX and read back; the model has the *contains* relationship from the subject to `Bundled.Tool`. This scenario
is tested by `FormatsSubsystem_ReadCycloneDx_AssemblyComposition_MappedToContains`.

**FormatsSubsystem_ReadCycloneDx_LegacyToolsAndManufacture_Mapped**: The CycloneDX 1.4 fixture is detected and read;
the single tool is `legacy-generator`, the subject's manufacturer is `Legacy Manufacturing Inc.`, and the source format
is CycloneDX 1.4. This scenario is tested by `FormatsSubsystem_ReadCycloneDx_LegacyToolsAndManufacture_Mapped`.

**FormatsSubsystem_ReadCycloneDx_MixedLicenseForms_ReportedAndNeverSilentlyChanged**: A CycloneDX document whose
library has a declared object `MIT` and a concluded expression `Apache-2.0 OR BSD-3-Clause` in one `licenses` array is
loaded: one SBM1107 warning is in the load diagnostics. Saved as SPDX it has `licenseDeclared` `MIT` and
`licenseConcluded` the expression; saved as CycloneDX it has the one concluded expression and the warning SBM2003, which
says that the declared license cannot be written there. This scenario is tested by
`FormatsSubsystem_ReadCycloneDx_MixedLicenseForms_ReportedAndNeverSilentlyChanged` (decision D57).

**FormatsSubsystem_ReadCycloneDx_ExcludedWithoutDependencyEntry_WrittenInBothFormats**: A CycloneDX document with an
excluded library and no dependencies is read; the model has a build relationship from the subject to it, the written
CycloneDX has `scope: excluded` and lists the library in the dependencies of the subject, and the written SPDX has one
`BUILD_TOOL_OF` relationship. This scenario is tested by
`FormatsSubsystem_ReadCycloneDx_ExcludedWithoutDependencyEntry_WrittenInBothFormats` (decision D58).

**FormatsSubsystem_ReadSpdx_DependsOnNone_KnownEmpty**: The annotated SPDX fixture is detected and read; the runtime
package has complete dependency completeness and no *depends-on* relationship. This scenario is tested by
`FormatsSubsystem_ReadSpdx_DependsOnNone_KnownEmpty`.

**FormatsSubsystem_ReadSpdx_BuildToolOf_BuildScope**: The annotated SPDX fixture is detected and read; the application
depends on the build tool with the build scope. This scenario is tested by
`FormatsSubsystem_ReadSpdx_BuildToolOf_BuildScope`.

**FormatsSubsystem_Write_OnAnyOs_LfOnlyNoBom**: The full package model is written in both formats and normalized; the
bytes contain no carriage return, start with `{` (no byte order mark), and end with exactly one newline. This scenario
is tested by `FormatsSubsystem_Write_OnAnyOs_LfOnlyNoBom`.

**FormatsSubsystem_Save_EveryDropKind_OneWarningPerKindWithCount**: The every-drop model is written in both formats;
the CycloneDX codes are exactly SBM2001 to SBM2009, SBM2013, SBM2014 and SBM2015, the SPDX codes exactly SBM2001,
SBM2006, SBM2009, SBM2010, SBM2011, SBM2012 and SBM2018, every message states its occurrence count, and no CycloneDX
message repeats. This scenario is tested by `FormatsSubsystem_Save_EveryDropKind_OneWarningPerKindWithCount`.

**FormatsSubsystem_ReadCycloneDx_DuplicateBomRef_WarnsSbm1102**: A CycloneDX 1.6 document with two components with the
`bom-ref` `x` is detected and read; the model has two components, and SBM1102 is reported. This scenario is tested by
`FormatsSubsystem_ReadCycloneDx_DuplicateBomRef_WarnsSbm1102`.

**FormatsSubsystem_WriteSpdx_CollidingIds_MadeUnique**: The minimal model gets the components `A B` and `A-B` with the
same version, whose names sanitize to the same text, and is written in both formats; the SPDXIDs of the packages are
unique, and the `bom-ref` values of all CycloneDX components are unique. This scenario is tested by
`FormatsSubsystem_WriteSpdx_CollidingIds_MadeUnique`.

**FormatsSubsystem_Registry_EveryReadableVersion_RoundTripsThroughWriter**: Each foreign fixture (CycloneDX 1.4, 1.5 and
1.6; SPDX 2.2 and 2.3) is detected, read by the registry's reader of its format, written by the registry's writer of its
family and detected again; the output is detected as the writer's version (CycloneDX 1.6 or SPDX 2.3), and the reader
of that version reads back the same number of components. This scenario is tested by
`FormatsSubsystem_Registry_EveryReadableVersion_RoundTripsThroughWriter`.

**FormatsSubsystem_SpdxRoundTrip_BuildToolOf_Preserved**: An SPDX document with `BUILD_TOOL_OF`,
`BUILD_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF` and `CONTAINED_BY` relationships is read and written in the same family;
every relationship is written with its source type and direction and nothing is reported as SBM2001. After the scope of
the build dependency is changed, the source type no longer describes the edge and `DEV_DEPENDENCY_OF` is written. This
scenario is tested by `FormatsSubsystem_SpdxRoundTrip_BuildToolOf_Preserved`.

**FormatsSubsystem_SpdxRoundTrip_RestoredRelationshipOfRemovedElement_Sbm2016**: An SPDX document with a
`GENERATED_FROM` relationship is written unchanged and then without the package it refers to; the relationship is
restored in the first output and dropped with an SBM2016 warning in the second. This scenario is tested by
`FormatsSubsystem_SpdxRoundTrip_RestoredRelationshipOfRemovedElement_Sbm2016`.

**FormatsSubsystem_SaveSpdx22_WritesSpdx23NewNamespace**: The SPDX 2.2 manifest of the ReqStream package is loaded and
saved as SPDX; the output is SPDX 2.3, its namespace differs from the source namespace, and SBM1103 is returned. This
scenario is tested by `FormatsSubsystem_SaveSpdx22_WritesSpdx23NewNamespace`.

**FormatsSubsystem_SaveCycloneDx17_Writes16WithWarnings**: A CycloneDX 1.7 document with 1.7-only data is detected as
1.7, loaded and saved as CycloneDX; the output is 1.6, SBM1106 is returned, and one SBM2006 warning counts seven
occurrences of `CycloneDX 1.7 only data`. This scenario is tested by
`FormatsSubsystem_SaveCycloneDx17_Writes16WithWarnings`.

**FormatsSubsystem_Save_OtherFamily_ReportsWhatSameFamilyRestores**: A CycloneDX document with a service is saved as
CycloneDX and as SPDX; the CycloneDX save reports no SBM2006 warning and the SPDX save reports the services. This
scenario is tested by `FormatsSubsystem_Save_OtherFamily_ReportsWhatSameFamilyRestores`.

**FormatsSubsystem_Read_UnreadableValues_Refused**: An SPDX document with an unpaired surrogate escape in a package name
is refused with SBM1002; an SPDX document with a null package and a CycloneDX document whose timestamp is `tomorrow`
are detected and then fail the read of their readers with a JSON error (which the document API reports as SBM1003).
This scenario is tested by `FormatsSubsystem_Read_UnreadableValues_Refused`.

**FormatsSubsystem_ExtensionArrayWithNull_RoundTrips**: A CycloneDX and an SPDX document, each with the unknown document
member `"x-top":[null]` and a component or package with the unknown member `"x-foo":[null,1]`, are read through the
registry readers and written with the writer of the same family; the output has both members with their null elements,
and it reads again with the document member in the bag. This scenario is tested by
`FormatsSubsystem_ExtensionArrayWithNull_RoundTrips`.

**FormatsSubsystem_ReadCycloneDx_ManyLicenses_WrittenWhole**: A CycloneDX component with 20,000 license entries of
`Apache-2.0` is loaded; its license is the conjunction of the 20,000 identifiers, and the document written as SPDX and
as CycloneDX reads back to the same license. This scenario is tested by
`FormatsSubsystem_ReadCycloneDx_ManyLicenses_WrittenWhole`.

**FormatsSubsystem_RoundTrip_ListedLicenseText_EachComponentKeepsItsOwnInBothFormats**: The full-package model gets four
components with the identifier of its subject: two with different texts, a third with the text of the first, and a
fourth with none. The model is written as CycloneDX and as SPDX, and each is read back and written in the other format
and back (CycloneDX to SPDX to CycloneDX, SPDX to CycloneDX to SPDX). Every read-back model gives each component its own
text or none, gives the subject none, and holds exactly two text entries; the SPDX text has the two entries named by the
identifier and the hash of each text. This scenario is tested by the test of the same name (decisions D77 and D84).

**FormatsSubsystem_RoundTrip_OldShapeListedLicenseText_AttributedToNoComponentAndReported**: A model with a text under
the bare identifier is written as SPDX, as SbomMark 0.4.0 did, and read back. The text is under the identifier and no
component has it; an SPDX save writes the entry `LicenseRef-sbommark-text-{identifier}` again, and a CycloneDX save has
the text nowhere and reports SBM2006 for `license texts without a component`. This scenario is tested by the test of
the same name (decision D84).

**FormatsSubsystem_NJsonSchema_NotReferencedByTheCoreLibrary**: The library assembly is examined for a reference to
NJsonSchema, NJsonSchema.Annotations, Newtonsoft.Json or Namotion.Reflection, in its list of referenced assemblies and,
for every type, in its base type, interfaces, fields, properties, signatures and the member references of its compiled
code; none is referenced and no type uses one of them. The test project references NJsonSchema itself (to apply the
official schemas to what the writers write), so the assemblies can be loaded and the check is on the library. This
scenario is tested by the test of the same name (decision D81).
