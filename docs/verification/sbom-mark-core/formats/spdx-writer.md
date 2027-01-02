### SpdxWriter

#### Verification Approach

`SpdxWriter` is verified with unit tests defined in `SpdxWriterTests.cs`. The tests build internal models with the
shared test corpus `CorpusModels` (`FullPackage`, `EveryDropKind` and `Minimal`) or construct small loaded models
directly to exercise `AssignIds`. The helper `FormatsTestSupport.WriteSpdx` canonicalizes the model, calls `Write` with
a fixed identity and parses the output; the JSON helpers of the corpus `TestSupport` class find packages, files and
relationships. `VerificationCode` is used as the oracle for the package verification code. The real Model types and
SbomMark's own SPDX JSON types are used; no mocking or test doubles are required. Checking the output with the official
SPDX validator is outside the scope of these unit tests. The shared helpers of the FormatShared unit that this unit uses
(`PropertyNames` and `FormatText`) have their own tests (see *FormatShared Verification*) and are also exercised by
these unit tests: for example `SpdxWriter_Write_Package_SupplierLicensesRefsAndPurpose` checks the license provenance
comment, and `SpdxWriter_Write_UnsupportedHash_WarnsSbm2009` the report of unmapped data.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The text that a component has for a listed license identifier is written as the entry
  `LicenseRef-sbommark-text-`, the identifier and the hash of the text, which is valid under the schema and the semantic
  rules, once for components with an identical text, with the package comment line that names it, and a document
  without such a text has no such entry; an entry of the old shape that a loaded document holds is written again as it
  was (decisions D77 and D84).
- For a loaded SPDX document the data of the extension bags, the residual relationships and the source relationship
  types are written again.
- The document is SPDX 2.3 with `SPDXRef-DOCUMENT`, the given namespace, the derived name, the creators, the
  whole-second timestamp, the lifecycle and context comment and the `major.minor` license list version.
- The subject is described by a `DESCRIBES` relationship, and `documentDescribes` is not written.
- Packages carry the supplier and originator actors, the licenses with the provenance comment, the purl reference, the
  purpose, the download location, the file name and the BSI comment lines.
- Generated SPDXIDs combine the name, the version and a hash of the key; loaded SPDX keys are kept verbatim; colliding
  ids, including the reserved document id, get unique suffixes.
- A package with files is analyzed, lists its files and has the correct verification code; a package without files is
  not analyzed and has no verification code or file list.
- Files carry the `./` path, three checksums, their types and NOASSERTION defaults.
- The scopes map to `DEPENDS_ON`, `DEV_DEPENDENCY_OF` and `BUILD_TOOL_OF`, contained components to `CONTAINS`, and
  completeness to `DEPENDS_ON NONE` (complete) and `DEPENDS_ON NOASSERTION` (incomplete), with no statement for unknown.
- `BUILD_TOOL_OF` and `DEV_DEPENDENCY_OF` relate a tool only to a component that ships (the subject or a contained
  project); a dependency of a build tool or a development dependency is `DEPENDS_ON` from it, the dependency carries
  `sbommark:dependencyScope` in its package comment, and the SPDX reader reads the scope back (decision D70).
- A component with complete dependencies and no runtime dependency has `DEPENDS_ON NONE` even when build tools or
  development dependencies relate to it; a component with incomplete dependencies has `DEPENDS_ON NOASSERTION`, with or
  without dependencies; a component with unknown dependencies has neither statement (GitHub issue #97).
- A used license reference gets an extracted-licensing entry with its actual text.
- SBM2009, SBM2010, SBM2011, SBM2012 and SBM2018 are reported for the corresponding drops; the data kind, which SPDX
  2.3 has no purpose for, is written as `OTHER` with a kind comment line and only the information SBM2019 (decision
  D59); a derived-from relationship is `DESCENDANT_OF` (decision D60).
- The waivers of a component are written after the restored annotations as one `REVIEW` annotation for each rule, and
  are not written to the package comment (decision D82).

#### Test Scenarios

**WaiverRoundTrip_Spdx_WaiversAreReviewAnnotationsOfThePackage**: A model with waivers is written; each waiver is one
`REVIEW` annotation with the annotator, the creation time as the date and the sorted lines as the comment, and the
package comment has no waiver property. This scenario is tested by the test of the same name (in
`Formats/WaiverRoundTripTests.cs`).

**SpdxWriter_Write_Document_NamespaceCreatorsAndWholeSecondTimestamp**: The full package model with a timestamp that
has 750 milliseconds is written; `spdxVersion` is `SPDX-2.3`, the SPDXID is `SPDXRef-DOCUMENT`, the namespace is the
given one, the name is `DemaConsulting.Sample 1.2.3`, `created` is `2026-12-01T12:00:00Z`, the creators are the
organization with its email and `Tool: SbomMark-0.0.0`, the comment holds the lifecycle and context lines, and the
license list version has two components. This scenario is tested by
`SpdxWriter_Write_Document_NamespaceCreatorsAndWholeSecondTimestamp`.

**SpdxWriter_Write_DescribedSubject_DescribesWithoutDocumentDescribes**: The full package model is written; exactly one
`DESCRIBES` relationship leads from the document to the subject package, and `documentDescribes` is absent. This
scenario is tested by `SpdxWriter_Write_DescribedSubject_DescribesWithoutDocumentDescribes`.

**SpdxWriter_Write_Package_SupplierLicensesRefsAndPurpose**: The full package model is written; the subject has the
supplier and originator `Organization: DEMA Consulting`, the concluded license `MIT` with
`sbommark:licenseProvenance=first-party` in the license comments, the purpose `LIBRARY`, the package file name and the
comment line `bsi:component:archive=archive`; `YamlDotNet` has the declared license `MIT OR Apache-2.0`, the concluded
license `NOASSERTION`, a NuGet download location and one `PACKAGE-MANAGER` purl reference. This scenario is tested by
`SpdxWriter_Write_Package_SupplierLicensesRefsAndPurpose`.

**SpdxWriter_AssignIds_GeneratedAndLoaded_DerivedOrVerbatim**: SPDXIDs are assigned for the minimal generated model
and for a loaded SPDX model with the key `SPDXRef-Package-Kept`; the generated id matches
`SPDXRef-Package-Demo.Minimal-1.0.0-` followed by eight lowercase hexadecimal digits, and the loaded key is kept
verbatim. This scenario is tested by `SpdxWriter_AssignIds_GeneratedAndLoaded_DerivedOrVerbatim`.

**SpdxWriter_AssignIds_CollidingIds_Suffixed**: SPDXIDs are assigned for a loaded SPDX model with a component keyed
`SPDXRef-DOCUMENT` and a file keyed `SPDXRef-DOCUMENT-2`; the component gets `SPDXRef-DOCUMENT-2`, the file gets
`SPDXRef-DOCUMENT-2-2`, and every id is unique. This scenario is tested by
`SpdxWriter_AssignIds_CollidingIds_Suffixed`.

**SpdxWriter_Write_PackageWithFiles_FilesAnalyzedWithVerificationCode**: The full package model is written; the subject
has `filesAnalyzed` true, three `hasFiles` entries, and a verification code equal to `VerificationCode` over the SHA-1
checksums of those files. This scenario is tested by
`SpdxWriter_Write_PackageWithFiles_FilesAnalyzedWithVerificationCode`.

**SpdxWriter_Write_PackageWithoutFiles_NoVerificationCode**: The full package model is written; `YamlDotNet` has
`filesAnalyzed` false and neither a verification code nor `hasFiles`. This scenario is tested by
`SpdxWriter_Write_PackageWithoutFiles_NoVerificationCode`.

**SpdxWriter_Write_Files_PathChecksumsAndTypes**: The full package model is written; the file `./README.md` has the
SHA1, SHA256 and SHA512 checksums, the file type `TEXT` and the concluded license `NOASSERTION`. This scenario is
tested by `SpdxWriter_Write_Files_PathChecksumsAndTypes`.

**SpdxWriter_Write_Scopes_DependsOnDevDependencyAndBuildTool**: The full package model is written; there is exactly
one `DEPENDS_ON` from the subject to `YamlDotNet`, one `DEV_DEPENDENCY_OF` from `xunit.v3` to the subject, one
`BUILD_TOOL_OF` from `Microsoft.SourceLink.GitHub` to the subject, and one `CONTAINS` from the subject to
`Bundled.Tool`. This scenario is tested by `SpdxWriter_Write_Scopes_DependsOnDevDependencyAndBuildTool`.

**SpdxWriter_Write_BuildToolDependency_DependsOnFromToolWithScopeLine**: A model whose subject has the build tool
`Microsoft.Build.Tasks.Git`, which has the build dependency `System.IO.Hashing` (the shape of GitHub issue #64), is
written; there is exactly one `BUILD_TOOL_OF` from the tool to the subject and one `DEPENDS_ON` from the tool to the
library, no `BUILD_TOOL_OF` from the library, and only the library has the comment line
`sbommark:dependencyScope=build`. This scenario is tested by
`SpdxWriter_Write_BuildToolDependency_DependsOnFromToolWithScopeLine`.

**SpdxWriter_Write_DevelopmentDependencyDependency_DependsOnWithScopeLine**: A model whose subject has the development
dependency `xunit.v3`, which has the development dependency `xunit.v3.core`, is written; `xunit.v3` is
`DEV_DEPENDENCY_OF` the subject and `DEPENDS_ON` its core package, the core package is no `DEV_DEPENDENCY_OF`
anything, and it has the comment line `sbommark:dependencyScope=development`. This scenario is tested by
`SpdxWriter_Write_DevelopmentDependencyDependency_DependsOnWithScopeLine`.

**SpdxWriter_Write_BuildToolOfContainedComponent_BuildToolOf**: A model whose subject contains a project that a build
tool builds is written; the tool is `BUILD_TOOL_OF` the contained project, because a contained project ships, and it
has no scope line. This scenario is tested by `SpdxWriter_Write_BuildToolOfContainedComponent_BuildToolOf`.

**SpdxWriter_Write_BuildToolDependency_ReadsBackWithBuildScope**: The model of the build tool with a dependency is
written and read back with the SPDX reader; both the edge from the subject to the tool and the edge from the tool to the
library are build depends-on relationships again, and the scope line is not kept as a property. This scenario is tested
by `SpdxWriter_Write_BuildToolDependency_ReadsBackWithBuildScope`.

**SpdxWriter_Write_LoadedToolTypeOfBuildOnlyComponent_DependsOn**: A foreign SPDX document with
`Tool BUILD_TOOL_OF App`, `Lib DEV_TOOL_OF Tool` and `Test TEST_DEPENDENCY_OF App` is read and written in the same
family; the tool, which does not ship, has `DEPENDS_ON Lib` instead of the loaded `DEV_TOOL_OF`, the library has the
comment line `sbommark:dependencyScope=development`, and `TEST_DEPENDENCY_OF` toward the application, which ships, is
kept. This scenario is tested by `SpdxWriter_Write_LoadedToolTypeOfBuildOnlyComponent_DependsOn`.

**SpdxWriter_Write_Completeness_NoneAndNoAssertion**: The full package model is written; the known-empty `YamlDotNet`
has `DEPENDS_ON NONE`, the incomplete `Bundled.Tool` has `DEPENDS_ON NOASSERTION`, the unknown `xunit.v3` has neither,
and the subject, which has dependencies, has no `DEPENDS_ON NONE`. This scenario is tested by
`SpdxWriter_Write_Completeness_NoneAndNoAssertion`.

**SpdxWriter_Write_CompleteWithOnlyToolRelationships_DependsOnNone**: A model whose complete subject has no runtime
dependency, only a complete development dependency and a complete build tool that has a library of its own (the shape
of GitHub issue #63), is written; the subject, the development dependency and the library have `DEPENDS_ON NONE`, the
tool, which depends on the library, has none, and the subject has no `DEPENDS_ON NOASSERTION`. This scenario is tested
by `SpdxWriter_Write_CompleteWithOnlyToolRelationships_DependsOnNone`.

**SpdxWriter_Write_UnknownWithOnlyToolRelationships_NoStatement**: A model whose subject has unknown
dependency completeness and only a build tool is written; the subject has neither `DEPENDS_ON NOASSERTION` nor
`DEPENDS_ON NONE`. This scenario is tested by `SpdxWriter_Write_UnknownWithOnlyToolRelationships_NoStatement`.

**SpdxWriter_Write_CompletenessStates_NoAssertionOnlyForIncomplete**: A component of each of the three completeness
states, without and with a dependency of its own, is written; only the incomplete component has
`DEPENDS_ON NOASSERTION`, in both cases. This scenario is tested by the test of the same name (a theory over the six
cases).

**SpdxWriter_Write_LicenseRef_ExtractedTextWritten**: The full package model is written; the single extracted-licensing
entry has the id `LicenseRef-Bundled-Tool`, the name `Bundled Tool License` and the license text of the model. This
scenario is tested by `SpdxWriter_Write_LicenseRef_ExtractedTextWritten`.

**SpdxWriter_Write_ExtraOriginators_WarnsSbm2010**: The every-drop model is written; exactly one SBM2010 warning names
`pkg:nuget/other.package@1.0.0`. This scenario is tested by `SpdxWriter_Write_ExtraOriginators_WarnsSbm2010`.

**SpdxWriter_Write_FileWithoutSha1_WarnsSbm2011AndSbm2012**: The every-drop model, which has the file
`lib/no-sha1.dll` without SHA-1, is written; one SBM2011 warning names the file, one SBM2012 warning names its
container `pkg:nuget/platform.package@1.0.0`, the file is absent from `files`, and `Platform.Package` has
`filesAnalyzed` false. This scenario is tested by `SpdxWriter_Write_FileWithoutSha1_WarnsSbm2011AndSbm2012`.

**SpdxWriter_Write_PlatformKind_WarnsSbm2018Other**: The every-drop model is written; `Platform.Package` has the
purpose `OTHER`, the comment line `sbommark:kind=platform`, and one SBM2018 warning is reported. This scenario is tested
by `SpdxWriter_Write_PlatformKind_WarnsSbm2018Other`.

**SpdxWriter_Write_DataKind_OtherWithKindCommentAndInformationOnly**: A component of the data kind is written; it has
the purpose `OTHER` and the comment line `sbommark:kind=data`, and the only 2xxx diagnostic is one information SBM2019
that names its key, with no warning. This scenario is tested by
`SpdxWriter_Write_DataKind_OtherWithKindCommentAndInformationOnly` (decision D59).

**SpdxWriter_Write_DerivedFromWithComment_DescendantOfWithComment**: A derived-from relationship with a comment is
written; one `DESCENDANT_OF` relationship leads from the derived package to its origin with the comment, and no warning
is returned. This scenario is tested by `SpdxWriter_Write_DerivedFromWithComment_DescendantOfWithComment` (decision
D60).

**SpdxWriter_Write_UnsupportedHash_WarnsSbm2009**: The every-drop model, whose unmapped counts hold one hash algorithm
outside the neutral set, is written; exactly one SBM2009 warning reports `hash algorithms (1 occurrence(s))`. This
scenario is tested by `SpdxWriter_Write_UnsupportedHash_WarnsSbm2009`.

**SpdxWriter_Write_EveryHashAlgorithm_SpecificationSpelling**: The minimal model's subject gets a hash of every neutral
algorithm and is written; the checksum algorithms are `MD5`, `SHA1`, `SHA256`, `SHA384`, `SHA512`, `SHA3-256`,
`SHA3-384`, `SHA3-512`, `BLAKE2b-256`, `BLAKE2b-384`, `BLAKE2b-512` and `BLAKE3`, in that order. This scenario is tested
by `SpdxWriter_Write_EveryHashAlgorithm_SpecificationSpelling`.

**SpdxWriter_Write_RestoredData_RelationshipsCommentsAndNone**: A package with a free comment line and a download
location of `NONE` that depends on a package of another document is read and written in the same family; the
relationship to the other document, the comment lines and `NONE` are written again, and no SBM2001 or SBM2006 warning
is returned. This scenario is tested by `SpdxWriter_Write_RestoredData_RelationshipsCommentsAndNone`.

**SpdxLinkType_Write_LinkageDecidesTheRelationshipType** and
**SpdxLinkType_WriteCycloneDx_DependsOnAndLinkageProperties**: A model whose runtime dependencies point at components
with the linkage `static`, `dynamic`, `embedded-source` and none, and a build dependency on a component with the linkage
`static`, is written; the first two are `STATIC_LINK` and `DYNAMIC_LINK` and the others `DEPENDS_ON`, the build
dependency is `BUILD_TOOL_OF` from the tool's side, and CycloneDX keeps `dependsOn` and writes `sbommark:linkage` and
`sbommark:linkageBasis`. These scenarios are tested by the tests of the same names (the class `SpdxLinkTypeTests`).

**SpdxLinkType_LoadDecorateSave_DecorationLinkageWinsOverLoadedLinkType** and
**SpdxLinkType_Write_StaleLoadedLinkTypeIsNotRestored_OtherTypesAre**: An SPDX document with `STATIC_LINK`,
`DYNAMIC_LINK` and `RUNTIME_DEPENDENCY_OF` edges is read, decorated (`linkage: none` on the static one, `static` on the
dynamic one, `dynamic` on the runtime dependency of the other direction) and written; the first is `DEPENDS_ON`, the
second `STATIC_LINK`, the third `DYNAMIC_LINK` from the subject, and an untouched `DYNAMIC_LINK` is written again. A
loaded link type whose linkage was removed is written as `DEPENDS_ON`, and a loaded `RUNTIME_DEPENDENCY_OF` of a
component without linkage is kept. These scenarios are tested by the tests of the same names.

**SpdxWriter_Write_ReviewedConclusion_ConcludedWithLicenseCommentsReason**: A package declared `Apache-2.0` with a
reviewed conclusion of `MIT` is written with `licenseConcluded` `MIT`, the license comments
`Concluded license reviewed by the SBOM creator: {reason}` and the line `sbommark:licenseProvenance=review`, and the
reason as the package comment line `sbommark:licenseReason={reason}`. This scenario is tested by the test of the same
name (decision D54).

**FormatsSubsystem_SpdxRoundTrip_ReviewedConclusion_KeepsReviewProvenanceAndReason**: The document of the previous
scenario is read back: the sentence of the license comments is dropped and regenerated, the provenance and the reason
come back, and writing the read model again gives the same package. This scenario is tested by the test of the same name
in `Formats/FormatsSubsystemTests.cs`.

**FormatsSubsystem_CycloneDxToSpdx_MultiLineReason_ReadsBackNormalizedInBothFormats**: A CycloneDX document whose
`sbommark:licenseReason` holds line breaks, a tab, a control character, a Unicode line separator and padding is read;
the model holds the reason on one line, the SPDX document written from it has the license comments of two lines (the
sentence with the reason, and the provenance line) and one package comment line with the reason, and reading the SPDX
and the CycloneDX documents written from the model gives the same one-line reason (decision D54). This scenario is
tested by the test of the same name.

**FormatsSubsystem_SpdxRead_ReasonWithSeparatorsAndControlCharacters_NormalizedToOneLine**: An SPDX document whose
package comment line `sbommark:licenseReason=` holds a Unicode line separator, a control character and trailing white
space is read, and the model holds the reason on one line. This scenario is tested by the test of the same name.

**SpdxWriter_Write_ListedLicenseText_EntryPerDistinctTextNamedByItsComponents**: The full-package model is written once
without a text, which gives one extracted-licensing entry (`LicenseRef-Bundled-Tool`), and once with the identifier of
its subject and two more packages: two of the three components have the same text, the third another one, and an entry
that no component names is in the model. The document has one entry for the shared text and one for the other, each
named by the identifier and the hash of its text and with the identifier as its name, in the order of the identifiers,
none for the unused text, the packages name their own entry in their comment lines, and they still declare the listed
identifier. The document is valid under the official SPDX 2.3 schema and satisfies the semantic rules of the suite. This
scenario is tested by the test of the same name (decisions D77 and D84).

**SpdxWriter_Write_ListedLicenseTextOfAReplacedLicense_NeitherEntryNorMarker**: Three MIT packages have a text, the
license of the first is replaced by Apache-2.0 afterwards (its property remains), and the third names an entry whose
hash is not the hash of its text. The document has one text entry, the text of the second package, and only that package
has the `sbommark:licenseText` comment line. This scenario is tested by the test of the same name (decision D84).

**SpdxWriter_Write_OldShapeListedLicenseText_WrittenUnchangedAndNamedByNoPackage**: The full-package model holds a text
under the bare identifier `GPL-2.0-or-later` (the old shape of a loaded 0.4.0 document). The entry
`LicenseRef-sbommark-text-GPL-2.0-or-later` is written with the identifier as its name and the text, after
`LicenseRef-Bundled-Tool`, and no package comment names a text. This scenario is tested by the test of the same name
(decision D84).
