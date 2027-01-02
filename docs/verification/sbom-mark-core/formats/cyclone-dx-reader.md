### CycloneDxReader

#### Verification Approach

`CycloneDxReader` is verified with unit tests defined in `CycloneDxReaderTests.cs`. The tests read the hand-made foreign
fixtures `Fixtures/Foreign/hand-made-14.cdx.json` (CycloneDX 1.4: the legacy tools array, the deprecated `manufacture`
and `author` fields, a named license with text, a lowercase listed id and an invalid license expression) and
`Fixtures/Foreign/hand-made-15.cdx.json` (CycloneDX 1.5: a nested file, a bundled component with the
`sbommark:containedBy` hint and an assembly composition, an excluded build tool, a service and a dependency on a missing
package), and small inline CycloneDX 1.6 documents that isolate one rule. The helper `FormatsTestSupport.ReadCycloneDx`
wraps the text in a `DetectedFormat` of the given version and calls `Read` directly, so the tests do not depend on
`FormatDetector`. The real Model types and SbomMark's own CycloneDX JSON types are used; no mocking or test doubles are
required. The shared helpers of the FormatShared unit that this unit uses (`PropertyNames`, `FormatText` and
`KeyAllocator`) have their own tests (see *FormatShared Verification*) and are also exercised by these unit tests: for
example `CycloneDxReader_Read_DuplicateBomRef_WarnsSbm1102Renamed` checks the key allocation,
`CycloneDxReader_Read_ConcludedLicense_ProvenanceRecorded` the license provenance text, and
`CycloneDxReader_Read_InvalidLicense_WarnsSbm1104NoAssertion` the license parsing.

#### Test Environment

The fixture files under `test/DemaConsulting.SbomMark.Tests/Fixtures/` are copied to the test output folder by the test
project (`CopyToOutputDirectory`), and the tests locate them with `TestSupport.Fixture`. No other setup is required.

#### Acceptance Criteria

- The data that the model has no field for is kept in the extension bags of the document, the component and the file,
  and the data that exists only in CycloneDX 1.7 is counted and not kept.
- All unit tests pass with zero failures.
- The plain text attached to a license with a listed identifier is the text of the component that carries it (its own
  entry, no other component with the identifier has it), a text of another content type is not (decisions D77 and
  D84).
- The CycloneDX 1.4 legacy tools, the deprecated manufacture and author text, the timestamp and the source identity
  are read.
- Nested files become files contained by the subject.
- A dependency on a component with the `sbommark:containedBy` hint of an assembly container reads as contains plus a
  runtime dependency; an excluded component with the build scope reads as a build dependency.
- Compositions set the content and dependency completeness, and unlisted elements stay unknown.
- A named license with text becomes a `LicenseRef-` with an extracted license; concluded licenses keep their
  provenance, and a loaded conclusion without one gets the source provenance.
- Dangling references (SBM1101), duplicate `bom-ref` values (SBM1102) and invalid license expressions (SBM1104) are
  reported, and the model stays consistent.
- A licenses array that mixes license objects with an expression, holds several expressions, or has an entry with both,
  is reported (SBM1107); a component keeps every license; the valid forms are not reported; a file keeps its first
  license and counts the others.
- A component with `scope: excluded` that no relationship reaches gets a build (or development) relationship from the
  subject; other scopes, reached components and the subject get none; an excluded component or file that cannot carry
  the scope is counted.
- Unmapped data is counted, and the BSI and SbomMark properties written by the writer are read back into fields.
- The `sbommark:relationshipComments` property is read back as the comments of the relationships of its component, the
  `sbommark:derivedFrom` properties as derived-from relationships, and a malformed value or a comment for a
  relationship that the document lacks is counted as unmapped (decisions D59 and D60).
- The metadata tools are read as an array or an object; enumerated values are read in any letter case and with a
  hyphen or an underscore; a timestamp with an offset is read as UTC in whole seconds; unknown members are ignored
  without a diagnostic; tools of another shape and enumerated values outside the specification fail the read with a
  `JsonException`, and a timestamp that is not a date with a `FormatException`.
- A waiver is carried through the component properties like any other property, as a record that a check shows and
  never applies; a repeated waiver property with another value is reported as SBM1108 (decision D82).

#### Test Scenarios

**WaiverRoundTrip_CycloneDx_WaiversAreComponentProperties** and
**WaiverRoundTrip_CycloneDx_EditedInvalidWaiver_FindingReportedAndRecordNotShown**: The waiver properties of a loaded
CycloneDX document are read into the properties of the component, and a waiver that an edit made invalid is not shown
and changes no finding. These scenarios are tested by the tests of the same names (in
`Formats/WaiverRoundTripTests.cs`).

**WaiverRoundTrip_CycloneDx_DuplicateProperties_ConflictReportedIdenticalAccepted**: A repeated waiver property with
another value is one SBM1108 and the first value is read; an identical repeat is silent. This scenario is tested by the
test of the same name.

**CycloneDxReader_Read_Version14LegacyTools_MapsTools**: The CycloneDX 1.4 fixture is read; the single tool is
`legacy-generator` `2.1.0` from `Legacy Vendor`, the subject's manufacturer is `Legacy Manufacturing Inc.` with its URL
from the deprecated `manufacture`, the subject's single originator is `Legacy Authors` from the deprecated `author`
text, the timestamp is `2025-03-04T05:06:07Z`, and the source identity holds the serial number and version 3. This
scenario is tested by `CycloneDxReader_Read_Version14LegacyTools_MapsTools`.

**CycloneDxReader_Read_NestedFiles_ContainedBySubject**: The CycloneDX 1.5 fixture is read; the single file has the
path `lib/net10.0/Modern.Lib.dll` and its SHA-1 hash, and a *contains* relationship leads from the subject to it. This
scenario is tested by `CycloneDxReader_Read_NestedFiles_ContainedBySubject`.

**CycloneDxReader_Read_AssemblyAndExcludedScope_ContainsAndBuild**: The CycloneDX 1.5 fixture is read; the subject
contains `Bundled.Dep` and depends on it with the runtime scope, and depends on the excluded `Build.Tool` with the
build scope. This scenario is tested by `CycloneDxReader_Read_AssemblyAndExcludedScope_ContainsAndBuild`.

**CycloneDxReader_Read_Compositions_SetCompleteness**: The CycloneDX 1.5 fixture is read; the subject's content
completeness is complete and its dependency completeness unknown, and `Bundled.Dep` has complete dependencies. This
scenario is tested by `CycloneDxReader_Read_Compositions_SetCompleteness`.

**CycloneDxReader_Read_NamedLicenseWithText_LicenseRefWithText**: The CycloneDX 1.4 fixture is read; the declared
license of `lib-14` is `LicenseRef-Custom-Legacy-License`, whose extracted license keeps the name
`Custom Legacy License` and the license text, and the lowercase listed id of the subject is canonicalized to
`Apache-2.0`. This scenario is tested by `CycloneDxReader_Read_NamedLicenseWithText_LicenseRefWithText`.

**CycloneDxReader_Read_ConcludedLicense_ProvenanceRecorded**: An inline document is read with a concluded license
object `MIT` that carries `sbommark:licenseProvenance=declared-copy` and a concluded expression
`MIT OR Apache-2.0` without a provenance; the first component has the provenance `DeclaredCopy`, the second the
provenance `Source` and the concluded expression. This scenario is tested by
`CycloneDxReader_Read_ConcludedLicense_ProvenanceRecorded`.

**CycloneDxReader_Read_SeveralLicenseObjectsPerAcknowledgement_JoinedWithAnd**: An inline document is read with one
declared object `Apache-2.0` and three concluded objects (`Apache-2.0`, `BSD-3-Clause` and the named reference
`LicenseRef-Contoso` with a text); the declared license is `Apache-2.0`, the concluded license is
`Apache-2.0 AND BSD-3-Clause AND LicenseRef-Contoso` (not the first object, not an `OR`), and the reference keeps its
text. This scenario is tested by `CycloneDxReader_Read_SeveralLicenseObjectsPerAcknowledgement_JoinedWithAnd`
(decision D56).

**CycloneDxReader_Read_WriterOutputWithCommentsAndDerivedFrom_RestoresRelationships**: A model in which the subject
contains a data component with a comment, and that component is derived from another data component with a multi-line
comment containing quotes, is written and read back; the contains and derived-from relationships have the same
comments, no depends-on relationship starts at the derived component, both components are of the data kind, no warning
is returned, nothing is counted as unmapped, and no relationship property stays in the component properties. This
scenario is tested by `CycloneDxReader_Read_WriterOutputWithCommentsAndDerivedFrom_RestoresRelationships` (decisions
D59 and D60).

**CycloneDxReader_Read_HintedPair_ExplainedEntryAddsNoDependsOn**: A container contains and is derived from one
component (with comments), is derived from a second, and contains a third; the model is written and read back. The first
pair gives exactly the contains and the derived-from relationship with their comments and no depends-on, the second
exactly the derived-from relationship, and the third the contains relationship plus the runtime depends-on of decision
D14. This scenario is tested by `CycloneDxReader_Read_HintedPair_ExplainedEntryAddsNoDependsOn` (decision D60).

**CycloneDxReader_Read_MalformedOrOrphanRelationshipComments_CountedUnmapped**: An inline document in which the
subject has a relationship-comments property that is not JSON and a component has a comment for a relationship that is
not in the document is read; one `malformed relationship comments` and one `relationship comments` occurrence are
counted and no relationship is invented. This scenario is tested by
`CycloneDxReader_Read_MalformedOrOrphanRelationshipComments_CountedUnmapped` (decision D59).

**CycloneDxReader_Read_DanglingDependency_WarnsSbm1101**: The CycloneDX 1.5 fixture, which depends on the missing
`pkg:nuget/Missing@9.9.9`, is read; exactly one SBM1101 warning names the reference, and no relationship leads to it.
This scenario is tested by `CycloneDxReader_Read_DanglingDependency_WarnsSbm1101`.

**CycloneDxReader_Read_DuplicateBomRef_WarnsSbm1102Renamed**: An inline document with two components with the
`bom-ref` `dup` is read; the first keeps the key `dup`, the second gets `dup#2`, and exactly one SBM1102 warning names
`dup`. This scenario is tested by `CycloneDxReader_Read_DuplicateBomRef_WarnsSbm1102Renamed`.

**CycloneDxReader_Read_InvalidLicense_WarnsSbm1104NoAssertion**: The CycloneDX 1.4 fixture is read; the declared
license of `bad-license-14` is NOASSERTION, and exactly one SBM1104 warning names the component. This scenario is
tested by `CycloneDxReader_Read_InvalidLicense_WarnsSbm1104NoAssertion`.

**CycloneDxReader_Read_MixedLicenseForms_WarnsSbm1107AndKeepsEveryEntry**: An inline component with a declared object
`MIT` and a concluded expression `Apache-2.0 OR BSD-3-Clause` in one `licenses` array is read; exactly one SBM1107
warning names it, and the declared license is `MIT` and the concluded license the expression, so nothing is dropped.
This scenario is tested by `CycloneDxReader_Read_MixedLicenseForms_WarnsSbm1107AndKeepsEveryEntry` (decision D57).

**CycloneDxReader_Read_SeveralExpressions_WarnsSbm1107AndJoinsWithAnd**: A component with the expressions `MIT` and
`Apache-2.0` in one array gives one SBM1107 and the declared license `MIT AND Apache-2.0`. This scenario is tested by
`CycloneDxReader_Read_SeveralExpressions_WarnsSbm1107AndJoinsWithAnd`.

**CycloneDxReader_Read_ValidLicenseForms_NoSbm1107**: Components with two license objects, with one expression and
with one object give no SBM1107 and the licenses they gave before. This scenario is tested by
`CycloneDxReader_Read_ValidLicenseForms_NoSbm1107`.

**CycloneDxReader_Read_FileWithSeveralLicenses_ReportedAndCounted**: A file with an object and an expression gives one
SBM1107 and keeps the first entry as its license, and a second file with two objects; the two entries after the first
are counted as `additional file licenses` and are unrestored. This scenario is tested by
`CycloneDxReader_Read_FileWithSeveralLicenses_ReportedAndCounted`.

**CycloneDxReader_Read_LicenseAndExpressionInOneEntry_WarnsSbm1107KeepsBoth**: A component whose single entry holds a
declared object `MIT` and a concluded expression `Apache-2.0 OR BSD-3-Clause`, and a file whose single entry holds an
object `MIT` and the expression `Apache-2.0`, are read; one SBM1107 counts two occurrences, the component keeps `MIT`
as its declared and the expression as its concluded license, and the file keeps the expression and counts the object as
one `additional file licenses`. This scenario is tested by
`CycloneDxReader_Read_LicenseAndExpressionInOneEntry_WarnsSbm1107KeepsBoth`.

**CycloneDxReader_Read_ExcludedWithoutDependencyEntry_BuildRelationshipFromSubject**: An inline document with two
excluded components that no `dependencies` entry reaches, one with the property `sbommark:dependencyScope` of
`development`, is read; the subject depends on them with the build and the development scope, no other relationship
exists, nothing is counted as unmapped and there is no diagnostic. This scenario is tested by
`CycloneDxReader_Read_ExcludedWithoutDependencyEntry_BuildRelationshipFromSubject` (decision D58).

**CycloneDxReader_Read_ScopeOtherCases_NoRelationshipAdded**: An excluded component that a dependency entry reaches,
and components that are `required`, `optional` and unscoped, are read; the only relationship is the one of the entry,
with the build scope. This scenario is tested by `CycloneDxReader_Read_ScopeOtherCases_NoRelationshipAdded`.

**CycloneDxReader_Read_ExcludedWithoutPlaceForScope_CountedUnmapped**: An excluded component nested in a library, and
an excluded component in a document without a subject, are read; each is counted as `component scope` (unrestored) and
no depends-on relationship is added. This scenario is tested by
`CycloneDxReader_Read_ExcludedWithoutPlaceForScope_CountedUnmapped`.

**CycloneDxReader_Read_ExcludedFile_CountedUnmapped**: A top-level `file` component and a `file` component nested in a
library, both `scope: excluded`, are read; both are counted as `component scope` (unrestored) and no depends-on
relationship is added. This scenario is tested by `CycloneDxReader_Read_ExcludedFile_CountedUnmapped`.

**CycloneDxReader_Read_Services_CountedUnmapped**: The CycloneDX 1.5 fixture, which has one service, is read; the
`services` category of `UnmappedCounts` is 1. This scenario is tested by
`CycloneDxReader_Read_Services_CountedUnmapped`.

**CycloneDxReader_Read_BsiAndSbomMarkProperties_RestoreFields**: An inline component with the BSI file name and
classification properties, `sbommark:kind=archive`, `sbommark:supplierSource=inferred`, `sbommark:noticeText` and a
custom property is read; the file name, the classification (not executable, archive, structured), the archive kind,
the inferred supplier and the notice text are set, and the custom property is kept in `Properties`. This scenario is
tested by `CycloneDxReader_Read_BsiAndSbomMarkProperties_RestoreFields`.

**CycloneDxReader_Read_ToolsArrayAndObject_BothMapped**: A CycloneDX 1.4 document with the legacy tools array and a
CycloneDX 1.6 document with the tools object (a component with a manufacturer, and a service) are read; each gives its
tool with name, version and vendor, and the service is counted as `tool services`. This scenario is tested by
`CycloneDxReader_Read_ToolsArrayAndObject_BothMapped`.

**CycloneDxReader_Read_ToolsOfWrongShape_ThrowsJsonException**: A document whose tools are a string fails the read with
a `JsonException`. This scenario is tested by `CycloneDxReader_Read_ToolsOfWrongShape_ThrowsJsonException`.

**CycloneDxReader_Read_TimestampWithOffset_UtcWholeSeconds**: The timestamp `2025-01-02T03:04:05.678+02:00` is read as
`2025-01-02T01:04:05Z`. This scenario is tested by `CycloneDxReader_Read_TimestampWithOffset_UtcWholeSeconds`.

**CycloneDxReader_Read_InvalidTimestamp_ThrowsJsonException**: A timestamp that is not a date fails the read with a
`JsonException` (which the document API reports as SBM1003). This scenario is tested by
`CycloneDxReader_Read_InvalidTimestamp_ThrowsJsonException`.

**CycloneDxReader_Read_NullArrayElement_ThrowsJsonException**: Six documents each hold a null element in an array that
the CycloneDX types define: the top-level `components`, the `hashes` of a component, the `dependsOn` of a dependency
(strings), the `services` (opaque elements), the legacy `metadata.tools` array and the `components` of the tools
object. Each fails the read with a `JsonException` (which the document API reports as SBM1003). This scenario is tested
by `CycloneDxReader_Read_NullArrayElement_ThrowsJsonException`.

**CycloneDxReader_Read_ExtensionArrayWithNull_KeptInBag**: A document with the unknown member `"x-top":[null]` and a
component with the unknown member `"x-foo":[null,1]` is read; the document bag holds `[null]` and the component bag
`[null,1]`. This scenario is tested by `CycloneDxReader_Read_ExtensionArrayWithNull_KeptInBag`.

**CycloneDxReader_Read_EnumeratedValuesAnyCase_Mapped**: A document with the lifecycle phase `Post_Build`, the type
`OPERATING-SYSTEM`, the scope `EXCLUDED`, the hash algorithms `sha-256`, `SHA3_512` and `Streebog-256`, the reference
types `VCS` and `Build_Meta`, the acknowledgement `CONCLUDED`, the aggregates `COMPLETE`,
`incomplete_first_party_only` and `Not_Specified`, and a component without a type is read; each value maps as its
specification spelling would, Streebog counts as an unsupported hash algorithm, the build-meta reference counts as
unmapped, and the component without a type is a library. This scenario is tested by
`CycloneDxReader_Read_EnumeratedValuesAnyCase_Mapped`.

**CycloneDxReader_Read_UnknownEnumeratedValue_ThrowsJsonException**: A component with the type `gadget`, the scope
`sometimes`, the hash algorithm `SHA-999`, the reference type `homepage` or the acknowledgement `assumed` fails the read
with a `JsonException`. This scenario is tested by `CycloneDxReader_Read_UnknownEnumeratedValue_ThrowsJsonException`.

**CycloneDxReader_Read_UnknownDocumentEnumeratedValue_ThrowsJsonException**: A document with the composition aggregate
`partial` or the lifecycle phase `never` fails the read with a `JsonException`. This scenario is tested by
`CycloneDxReader_Read_UnknownDocumentEnumeratedValue_ThrowsJsonException`.

**CycloneDxReader_Read_UnknownMembers_IgnoredWithoutDiagnostic**: A document with unknown members at the top level, in
the metadata, in the subject and in a nested component is read; both components exist, and there are no diagnostics
and no unmapped counts. This scenario is tested by `CycloneDxReader_Read_UnknownMembers_IgnoredWithoutDiagnostic`.

**CycloneDxReader_Read_NullSections_NotCounted**: A document whose services, declarations, signature and component SWID
tag, pedigree and data are JSON null is read; nothing is counted as unmapped. This scenario is tested
by `CycloneDxReader_Read_NullSections_NotCounted`.

**CycloneDxReader_Read_UnmappedData_KeptInExtensionBags**: An inline document with a service, a signature, an unknown
member and a component with a pedigree, repeated properties and an issue-tracker reference is read; the document bag
holds `services`, `signature` and the unknown member, the component bag holds `externalReferences`, `pedigree` and
`properties` (with the repeated property), and no category is unrestored. This scenario is tested by
`CycloneDxReader_Read_UnmappedData_KeptInExtensionBags`.

**CycloneDxReader_Read_Version17_Counts17OnlyData**: The CycloneDX 1.7 fixture is read; seven items of 1.7-only data are
counted in the category `CycloneDX 1.7 only data`, which and the `hash algorithms` are unrestored, the pedigree is kept,
and the 1.7-only members, the citation reference, the `citations` section and the patent assertions of the service are
not in the bags. This scenario is tested by `CycloneDxReader_Read_Version17_Counts17OnlyData`.

**CycloneDxReader_Read_ManyLicenses_ReadsWholeConjunction**: A component with 20,000 license entries of `MIT` is read;
its license renders as one conjunction of the 20,000 identifiers, without overflowing the stack. This scenario is tested
by `CycloneDxReader_Read_ManyLicenses_ReadsWholeConjunction`.

**CycloneDxReader_Read_ListedLicenseWithPlainText_KeptUnderTheIdentifier**: A document with four components, whose
licenses are listed identifiers with a plain text, an HTML text, a base64 plain text and no text, is read. Each plain
text, and the decoded one, is the text of the component that carries it (read with `GetLicenseText`), the other two
components have none, and the model holds the two entries named by the identifier and the hash of their texts and
nothing else. This scenario is tested by the test of the same name (decisions D77 and D84).

**CycloneDxReader_Read_SameListedLicenseOnSeveralComponents_EachKeepsItsOwnText**: Two MIT components carry different
plain texts, a third carries none, and a fourth carries a foreign `sbommark:licenseText` property. Each of the first two
has its own text, the others have none, the model holds two entries, and the foreign property is not read. This
scenario is tested by the test of the same name (decision D84).
