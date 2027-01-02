### SpdxReader

#### Verification Approach

`SpdxReader` is verified with unit tests defined in `SpdxReaderTests.cs`. The tests read the foreign fixtures
`Fixtures/Foreign/spdx-annotated-23.spdx.json` (SPDX 2.3: creators of the three kinds, a person supplier, an application
with a binary file, a development tool, a build tool, `DEPENDS_ON NONE` and `DEPENDS_ON NOASSERTION` statements,
annotations, an unsupported checksum algorithm, an unmapped relationship type, an extracted license and a dependency on
a missing package) and `Fixtures/Foreign/microsoft-reqstream.spdx.json` (an SPDX 2.2 manifest without completeness
statements), and small inline SPDX 2.3 documents built with the `FormatsTestSupport` helpers `SpdxDocument`,
`SpdxPackage` and `SpdxRelationship`. The helper `FormatsTestSupport.ReadSpdx` wraps the text in a `DetectedFormat` of
the given version and calls `Read` directly. The real Model types and SbomMark's own SPDX JSON types are used; no
mocking or test doubles are required. The shared helpers of the FormatShared unit that this unit uses (`PropertyNames`,
`FormatText` and `KeyAllocator`) have their own tests (see *FormatShared Verification*) and are also exercised by these
unit tests: for example
`SpdxReader_Read_DuplicateSpdxId_WarnsSbm1102` checks the key allocation, and
`SpdxReader_Read_WriterComments_RestoreFields` the property literals and the license provenance text.

#### Test Environment

The fixture files under `test/DemaConsulting.SbomMark.Tests/Fixtures/` are copied to the test output folder by the test
project (`CopyToOutputDirectory`), and the tests locate them with `TestSupport.Fixture`. No other setup is required.

#### Acceptance Criteria

- The data that the model has no field for is kept in the extension bags of the document, the package and the file,
  including the relationships that the model cannot hold, and a relationship keeps its source type when it differs
  from the derived type.
- All unit tests pass with zero failures.
- An entry `LicenseRef-sbommark-text-`, a listed identifier and the 12 digits of the hash of its text is the text of the
  packages that name it, an entry of the old shape (the prefix and only a listed identifier) is read under the
  identifier, attributed to no component and counted, and other entries (including one whose hash does not match) keep
  their identifiers (decisions D77 and D84).
- The described elements are the union of `documentDescribes`, `DESCRIBES` and `DESCRIBED_BY`.
- Packages, files, creators, actors, purls, download locations, purposes, file types, file lists and extracted
  licenses are mapped.
- `DEV_DEPENDENCY_OF`, `BUILD_TOOL_OF` and `BUILD_DEPENDENCY_OF` read as the development, build and runtime scopes.
- A plain `DEPENDS_ON` to a package with the comment line `sbommark:dependencyScope` reads with the scope of that line,
  a link type keeps the runtime scope, and the line is not kept as a property (decision D70).
- `DEPENDS_ON NONE` reads as known-empty (complete) and `DEPENDS_ON NOASSERTION` as incomplete, with or without other
  dependencies; a component without a statement stays unknown, with or without listed dependencies, in a document with
  or without statements for other components (completeness is never overstated, SPDX clause 11.1); a
  `DEPENDS_ON NONE` next to a `BUILD_TOOL_OF` toward the component reads as complete with the build relationship kept.
- Duplicate SPDXIDs (SBM1102) and dangling references (SBM1101) are reported, and the model stays consistent.
- Annotations, unsupported checksum algorithms and unmapped relationship types are counted.
- The comment lines and the provenance line written by the SPDX writer are read back into fields.
- `DESCENDANT_OF` and `ANCESTOR_OF` read as a derived-from relationship from the derived component to its origin, with
  its comment, and the kind line `sbommark:kind=data` reads as the data kind (decisions D59 and D60).
- Enumerated values are read in any letter case, checksum algorithms and external reference categories with a hyphen
  or an underscore, and a creation time with an offset as UTC in whole seconds; unknown members are ignored without a
  diagnostic; enumerated values outside the specification fail the read with a `JsonException`; the reviews of an SPDX
  2.2 document are counted.
- A package annotation is read as the waiver properties of the component only in the form that the writer emits (type
  `REVIEW`, an annotator `Tool:`, `Person:` or `Organization:` with a name, a date-time of the form
  `yyyy-MM-ddTHH:mm:ssZ`, and a comment that is one complete waiver: only waiver lines of one rule, with a reason);
  any other annotation (including an incomplete waiver or a comment that mixes waiver lines with other lines), and a
  waiver line in
  the package comment, is not a waiver and is counted and kept as before; a conflicting duplicate is reported as SBM1108
  (decision D82).

#### Test Scenarios

**WaiverRoundTrip_Spdx_ForeignAnnotationNextToWaiver_ReadKeptAndNotDuplicated**: A foreign annotation next to a waiver
annotation is counted as unmapped data and kept, and the waiver is read. This scenario is tested by the test of the same
name (in `Formats/WaiverRoundTripTests.cs`).

**WaiverRoundTrip_Spdx_AnnotationNotInTheRecordedForm_NotReadAndKept**,
**WaiverRoundTrip_Spdx_WaiverLineInPackageComment_NotRead** and
**WaiverRoundTrip_Spdx_DuplicateAnnotations_ConflictReportedIdenticalAccepted**: An annotation of another type, with an
invalid annotator or with an invalid date is not read as a waiver and is kept; a waiver line in a package comment is
not read; two annotations that say different things for one rule are one SBM1108 and an identical repeat is silent.
These scenarios are tested by the tests of the same names.

**SpdxReader_Read_DocumentDescribesAndDescribes_Union**: An inline document describes package A by
`documentDescribes` and by `DESCRIBES`, B by `DESCRIBES` and C by `DESCRIBED_BY`; after canonicalization the described
keys are exactly `SPDXRef-A`, `SPDXRef-B` and `SPDXRef-C`. This scenario is tested by
`SpdxReader_Read_DocumentDescribesAndDescribes_Union`.

**SpdxReader_Read_PackagesAndFiles_Mapped**: The annotated fixture is read; the organization creator has its name and
email, the person creator and the tool with its version are read, the runtime package has a person supplier, its purl
and its download location, the application package has the application kind, its file has the path
`bin/Example.App.dll` and the binary kind and is contained by the application, and the extracted license keeps its text.
This scenario is tested by `SpdxReader_Read_PackagesAndFiles_Mapped`.

**SpdxReader_Read_DevDependencyOf_DevelopmentScope**: The annotated fixture is read; the application depends on the
development tool with the development scope. This scenario is tested by
`SpdxReader_Read_DevDependencyOf_DevelopmentScope`.

**SpdxReader_Read_BuildToolOfAndBuildDependencyOf_Scopes**: An inline document with `Tool BUILD_TOOL_OF App` and
`Lib BUILD_DEPENDENCY_OF App` is read; the application depends on the tool with the build scope and on the library with
the runtime scope. This scenario is tested by `SpdxReader_Read_BuildToolOfAndBuildDependencyOf_Scopes`.

**SpdxReader_Read_DependencyScopeComment_ScopesDependsOn**: An inline document with `Tool BUILD_TOOL_OF App`,
`Tool DEPENDS_ON Lib` where `Lib` has the comment line `sbommark:dependencyScope=build`, and `Tool STATIC_LINK Native`
where `Native` has the line with `development`, is read; the edge from the tool to the library has the build scope, the
link keeps the runtime scope, and the library has neither the property nor a kept comment. This scenario is tested by
`SpdxReader_Read_DependencyScopeComment_ScopesDependsOn`.

**SpdxReader_Read_DependsOnNoneAndNoAssertion_Completeness**: The annotated fixture is read; the runtime package with
`DEPENDS_ON NONE` is complete, the development tool with `DEPENDS_ON NOASSERTION` is incomplete, and the application,
which has no statement but lists dependencies, and the build tool, which has no statement and no dependency, are
unknown. This scenario is tested by
`SpdxReader_Read_DependsOnNoneAndNoAssertion_Completeness`.

**SpdxReader_Read_DependsOnNoAssertion_IncompleteWithOrWithoutDependencies**: An inline document with a component that
has only `DEPENDS_ON NOASSERTION`, one that has the statement and a dependency, a leaf that states `NONE`, an unmarked
component that lists dependencies and an unmarked leaf is read; the first two are incomplete, the leaf is complete, and
both unmarked components are unknown. This scenario is tested by
`SpdxReader_Read_DependsOnNoAssertion_IncompleteWithOrWithoutDependencies`.

**SpdxReader_Read_DependsOnNoneWithBuildTool_CompleteWithBuildEdge**: An inline document with `App DEPENDS_ON NONE`,
`Tool BUILD_TOOL_OF App` and `Tool DEPENDS_ON NOASSERTION` is read; the application has complete dependencies and keeps
the build depends-on relationship to the tool, and the tool is incomplete. This scenario is tested by
`SpdxReader_Read_DependsOnNoneWithBuildTool_CompleteWithBuildEdge`.

**SpdxReader_Read_NoStatements_UnknownCompleteness**: The SPDX 2.2 Microsoft manifest, which states no completeness,
is read; every component has unknown dependency completeness. This scenario is tested by
`SpdxReader_Read_NoStatements_UnknownCompleteness`.

**SpdxReader_Read_DuplicateSpdxId_WarnsSbm1102**: An inline document with two packages with the SPDXID `SPDXRef-A` is
read; the components `SPDXRef-A` and `SPDXRef-A-2` exist, and exactly one SBM1102 warning is reported. This scenario is
tested by `SpdxReader_Read_DuplicateSpdxId_WarnsSbm1102`.

**SpdxReader_Read_DanglingRelationship_WarnsSbm1101**: The annotated fixture, which depends on the missing
`SPDXRef-Package-missing`, is read; exactly one SBM1101 warning names the reference, and no relationship leads to it.
This scenario is tested by `SpdxReader_Read_DanglingRelationship_WarnsSbm1101`.

**SpdxReader_Read_Annotations_CountedUnmapped**: The annotated fixture is read; `UnmappedCounts` holds 2 for
`annotations`, 1 for `hash algorithms` and 1 for `relationship types`. This scenario is tested by
`SpdxReader_Read_Annotations_CountedUnmapped`.

**SpdxReader_Read_WriterComments_RestoreFields**: An inline package with the license comments line
`sbommark:licenseProvenance=declared-copy` and the comment lines `bsi:component:executable=executable`,
`sbommark:kind=platform`, `sbommark:sourceRepository=...`, `sbommark:supplierSource=inferred` and
`sbommark:custom=value` is read; the component is executable, has the platform kind, the source repository, an
inferred supplier and the declared-copy provenance, and keeps `sbommark:custom` in `Properties`. This scenario is
tested by `SpdxReader_Read_WriterComments_RestoreFields`.

**SpdxReader_Read_DataKindComment_RestoresDataKind**: An inline package with the purpose `OTHER` and the comment line
`sbommark:kind=data` is read; the component has the data kind. This scenario is tested by
`SpdxReader_Read_DataKindComment_RestoresDataKind` (decision D59).

**SpdxReader_Read_DescendantOfAndAncestorOf_DerivedFrom**: An inline document with `A DESCENDANT_OF B` and a comment,
and `D ANCESTOR_OF C`, is read; the relationships are derived-from from `A` to `B` with the comment and from `C` to
`D`, the second keeps its source type, and no relationship type is counted as unmapped. This scenario is tested by
`SpdxReader_Read_DescendantOfAndAncestorOf_DerivedFrom` (decision D60).

**SpdxReader_Read_ReferenceCategoryHyphenOrUnderscore_Accepted**: Two packages with purl references of the categories
`PACKAGE_MANAGER` and `PACKAGE-MANAGER` are read; both purls are read. This scenario is tested by
`SpdxReader_Read_ReferenceCategoryHyphenOrUnderscore_Accepted`.

**SpdxReader_Read_ChecksumAlgorithmSpellings_Mapped**: A package with the checksum algorithms `SHA3-256`, `sha256`,
`BLAKE2b_256` and `ADLER32` is read; the first three are mapped, and `ADLER32` counts as an unsupported hash
algorithm. This scenario is tested by `SpdxReader_Read_ChecksumAlgorithmSpellings_Mapped`.

**SpdxReader_Read_CreatedWithOffset_UtcWholeSeconds**: The creation time `2025-01-02T03:04:05.678+02:00` is read as
`2025-01-02T01:04:05Z`. This scenario is tested by `SpdxReader_Read_CreatedWithOffset_UtcWholeSeconds`.

**SpdxReader_Read_EnumeratedValuesAnyCase_Mapped**: The purpose `application`, the file type `binary` and the
relationship type `depends_on` are read as the application kind, the binary file kind and a runtime dependency. This
scenario is tested by `SpdxReader_Read_EnumeratedValuesAnyCase_Mapped`.

**SpdxReader_Read_UnknownEnumeratedValue_ThrowsJsonException**: A package with the purpose `GADGET`, the checksum
algorithm `SHA999` or the reference category `ELSEWHERE`, or a relationship of the type `DESCRIBES_SOMETHING`, fails the
read with a `JsonException`. This scenario is tested by `SpdxReader_Read_UnknownEnumeratedValue_ThrowsJsonException`.

**SpdxReader_Read_UnknownFileType_ThrowsJsonException**: A file with the type `HOLOGRAM` fails the read with a
`JsonException`. This scenario is tested by `SpdxReader_Read_UnknownFileType_ThrowsJsonException`.

**SpdxReader_Read_Spdx22Reviews_CountedUnmapped**: An SPDX 2.2 document with one review is read; `UnmappedCounts` holds
1 for `reviews`. This scenario is tested by `SpdxReader_Read_Spdx22Reviews_CountedUnmapped`.

**SpdxReader_Read_UnknownMembers_IgnoredWithoutDiagnostic**: A document with unknown members at the top level, in the
creation information and in a package is read; the package exists, and there are no diagnostics and no unmapped
counts. This scenario is tested by `SpdxReader_Read_UnknownMembers_IgnoredWithoutDiagnostic`.

**SpdxReader_Read_UnmappedData_KeptInExtensionBags**: An inline package with a summary, a free comment line and a
SHA224 checksum, a `GENERATED_FROM` relationship and a document comment are read; the package bag holds `checksums`,
`comment` and `summary`, the document bag holds `comment` and `relationships`, and no category is unrestored. This
scenario is tested by `SpdxReader_Read_UnmappedData_KeptInExtensionBags`.

**SpdxReader_Read_NullArrayElement_ThrowsJsonException**: Four documents each hold a null element in an array that the
SPDX types define: the `packages`, the `creators` of the creation information, the `snippets` (opaque elements) and the
`checksums` of a package. Each fails the read with a `JsonException` (which the document API reports as SBM1003). This
scenario is tested by `SpdxReader_Read_NullArrayElement_ThrowsJsonException`.

**SpdxReader_Read_ExtensionArrayWithNull_KeptInBag**: A document with the unknown member `"x-top":[null]` and a package
with the unknown member `"x-foo":[null,1]` is read; the document bag holds `[null]` and the package bag `[null,1]`. This
scenario is tested by `SpdxReader_Read_ExtensionArrayWithNull_KeptInBag`.

**SpdxLinkType_Read_StaticAndDynamicLink_RuntimeDependencyWithLinkage**: An inline document with `App STATIC_LINK Lib`
and `App DYNAMIC_LINK Shared` is read; both are runtime dependencies, `Lib` has the linkage `static` and `Shared` has
`dynamic`, no relationship type is counted as unmapped, and a save writes `STATIC_LINK` and `DYNAMIC_LINK` again. This
scenario is tested by the test of the same name.

**SpdxReader_Read_OldShapeListedLicenseText_ReadUnderTheIdentifierAndAttributedToNoComponent**: A document of SbomMark
0.4.0 with three MIT packages and the entries `LicenseRef-sbommark-text-MIT`, `LicenseRef-Foreign` and
`LicenseRef-sbommark-text-` is read. The first is the text of `MIT` without a name and no component has it (neither by
`GetLicenseText` nor by the property), it is counted as `license texts without a component`; the other two keep their
own identifiers and the name of the second. This scenario is tested by the test of the same name (decisions D77 and
D84).

**SpdxReader_Read_ListedLicenseTextEntry_TextOfTheNamingPackageOnly**: A document in which package A names the entry
of its text in its comment line, package B has the same license and names none, and a second entry has the right form
with a hash that does not match its text. A has the text, B has none, nothing is counted as unattributed, the entry is
stored under its own name without a name of the license, and the entry with the wrong hash keeps its identifier as a
foreign entry. This scenario is tested by the test of the same name (decision D84).
