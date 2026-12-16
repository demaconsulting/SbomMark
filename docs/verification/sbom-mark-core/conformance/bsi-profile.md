### BsiProfile

#### Verification Approach

`BsiProfile` is verified with unit tests defined in `BsiProfileTests.cs`. A theory over the codes SBM7201 to SBM7216
checks the conformant sample and the sample with the defect of each rule through `SbomDocument.Check`, and a second
theory checks that each finding cites the clause of the rule. Round trip tests save the conformant sample as CycloneDX
or SPDX and load it, which proves that the rules check what the writer writes and the reader reads back. Further tests
cover the interpretations of the guideline. No mocking is applied. The clause of every rule and the field requirements
were checked against BSI TR-03183-2 v2.1.0 (official PDF) when the rules were written and again by the verification
that corrected them.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The conformant sample has no BSI finding, and each of the sixteen defects gives exactly its own finding, with the
  clause of the rule.
- A conformant document saved as CycloneDX and loaded passes the NTIA, CISA and BSI profiles.
- An SPDX 2.3 document gets SBM7210 and no other BSI finding; CycloneDX 1.5 gets SBM7210 and CycloneDX 1.6 does not.
- Vulnerability data in a loaded CycloneDX document gives SBM7211 with its count.
- A component that does not ship is skipped by the component rules by default and evaluated with the strict option.
- The subject of a generated document without a hash is exempt from SBM7208, and the subject of a loaded document is
  not.
- A project that the build compiled is not reported by SBM7215 for its missing package URL in a generated model, a
  loaded document cannot claim that exemption, and another component without an identifier is reported.
- The source URI is written as a `source-distribution` reference, and a document that has only that reference is read
  with its source repository. The earlier spelling of the effective license property is replaced on save, and a
  reference with members of its own is not lost.
- Embedded content (a component that a contains or derived-from edge reaches from a component with a file, or from
  such content, and that has no file name, hash or contained file) is not examined by SBM7205, SBM7208 and SBM7209
  and is examined by every other rule; a component that states a file name or a hash, a component that is only
  depended on, and a component whose container has no file keep every rule; and the result is the same after a
  CycloneDX round trip (decision D59).

#### Test Scenarios

**BsiProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule**: For each of the sixteen codes, the conformant
sample passes and the sample with the defect reports only that code. This scenario is tested by
`BsiProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule`.

**BsiProfile_ComponentRule_NotShippedComponent_SkippedByDefaultReportedStrict**: For each component rule (SBM7203 to
SBM7209 and SBM7212 to SBM7215), the component with the defect is reported while it ships, skipped with one SBM7307
information when only a build relationship (and then only a development relationship) reaches it, and reported again
with the strict option (decision D54). This scenario is tested by the test of the same name (a theory over the codes).

**BsiProfile_Rule_DeficientSample_CitesClause**: For each code the finding carries the clause of the guideline that the
rule documents (for example `BSI TR-03183-2 v2.1.0, 5.2.2 (Distribution licenses)` for SBM7207). This scenario is tested
by `BsiProfile_Rule_DeficientSample_CitesClause`.

**BsiProfile_RoundTrip_ConformantCycloneDx_PassesAllProfiles**: The conformant sample is saved as CycloneDX and loaded;
it is CycloneDX and passes the three profiles. This scenario is tested by
`BsiProfile_RoundTrip_ConformantCycloneDx_PassesAllProfiles`.

**BsiProfile_Spdx23_ReportsFormatFindingOnly**: The conformant sample is saved as SPDX and loaded; the BSI profile
reports SBM7210, naming SPDX 2.3 and 3.0.1, and nothing else. This scenario is tested by
`BsiProfile_Spdx23_ReportsFormatFindingOnly`.

**BsiProfile_CycloneDxVersion_BeforeOnePointSix_ReportsFormatFinding**: The conformant sample is saved as CycloneDX with
the declared version 1.5 and with 1.6; version 1.5 gives SBM7210 only, and 1.6 gives no finding. This scenario is tested
by `BsiProfile_CycloneDxVersion_BeforeOnePointSix_ReportsFormatFinding`.

**BsiProfile_LoadedCycloneDx_WithVulnerabilities_ReportsSbm7211**: A vulnerability entry is added to the saved CycloneDX
document; after loading, SBM7211 reports `1 vulnerability entries`. This scenario is tested by
`BsiProfile_LoadedCycloneDx_WithVulnerabilities_ReportsSbm7211`.

**BsiProfile_SubjectWithoutHash_GeneratedExemptLoadedFlagged**: A conformant sample whose subject has no hash passes as
a generated document, and as a loaded document SBM7208 names the subject. This scenario is tested by
`BsiProfile_SubjectWithoutHash_GeneratedExemptLoadedFlagged`.

**BsiProfile_Container_UnknownContentCompleteness_ReportsSbm7206**: A component that contains a file and whose content
completeness is unknown is reported by SBM7206. This scenario is tested by
`BsiProfile_Container_UnknownContentCompleteness_ReportsSbm7206`.

**BsiProfile_SourceUri_OnlyWhenHomePageIsSourceHost_Reported**: A component with a company home page and no repository
passes SBM7212, and one with a GitHub home page and no repository is reported. This scenario is tested by
`BsiProfile_SourceUri_OnlyWhenHomePageIsSourceHost_Reported`.

**BsiProfile_CompiledProject_WithoutPackageUrl_IsNotReportedBySbm7215**: A compiled first-party project without a
package URL is not reported by SBM7215, while a component without any identifier is. This scenario is tested by
`BsiProfile_CompiledProject_WithoutPackageUrl_IsNotReportedBySbm7215`.

**BsiProfile_LoadedDocument_ClaimingCompiledProvenance_IsStillReportedBySbm7215**: A saved and loaded document whose
component has no identifier but carries the provenance `built-from-source` is still reported by SBM7215, because only
a generated model is trusted for that property. This scenario is tested by
`BsiProfile_LoadedDocument_ClaimingCompiledProvenance_IsStillReportedBySbm7215`.

**BsiProfile_LoadedDocument_EarlierPropertySpellingAndExtendedReference_Preserved**: A document with the earlier
spelling of the effective license property and a second `source-distribution` reference that has a member of its own is
loaded and saved; the output has only the spelling of the guideline, and both `source-distribution` references. This
scenario is tested by `BsiProfile_LoadedDocument_EarlierPropertySpellingAndExtendedReference_Preserved`.

**BsiProfile_SourceUri_WrittenAsSourceDistribution_AndReadBack**: The conformant sample is saved as CycloneDX, and a
component has a `source-distribution` reference with its repository address. After the `vcs` reference is removed, the
loaded document still has the source repository, so a source hosting home page raises no SBM7212. This scenario is
tested by `BsiProfile_SourceUri_WrittenAsSourceDistribution_AndReadBack`.

**BsiProfile_SourceUri_SetByDecorationOverride_NoSbm7212**: A component with a GitHub home page and no repository
gives SBM7212; after a decoration override sets its `source`, the same check gives no finding and the application gives
no warning. This scenario is tested by `BsiProfile_SourceUri_SetByDecorationOverride_NoSbm7212` (decision D65).

**BsiProfile_SubjectWithoutHash_EmbeddedDocumentExempt**: A loaded document whose subject has no SHA-512 gets SBM7208,
and the same document marked as the SBOM that a package embeds gets nothing, as does the generated subject under the
CISA profile (SBM7101). This scenario is tested by the test of the same name (decision D48).

**BsiProfile_EmbeddedContent_ContainedWithoutFile_ExemptFromFileLevelRules**: A data component without a file name,
hash or classification, contained by the conformant subject (which has a file name and a hash), gives no BSI finding,
also with the strict option, because it ships. This scenario is tested by
`BsiProfile_EmbeddedContent_ContainedWithoutFile_ExemptFromFileLevelRules` (decision D59).

**BsiProfile_EmbeddedContent_OnlyDependedOn_ReportedByFileLevelRules**: The same component, depended on instead of
contained, gives SBM7205, SBM7208 and SBM7209. This scenario is tested by
`BsiProfile_EmbeddedContent_OnlyDependedOn_ReportedByFileLevelRules`.

**BsiProfile_EmbeddedContent_ContainerWithoutFile_NotExempt**: A container with no file name, hash or contained file
contains the component; both are reported by the three rules, so the finding counts two. This scenario is tested by
`BsiProfile_EmbeddedContent_ContainerWithoutFile_NotExempt`.

**BsiProfile_EmbeddedContent_StatesFileNameOrHash_EvaluatedInFull**: Three contained components state a file name, a
SHA-512 with a download address, and only a SHA-256; the one with a file name is reported for the hash and the
properties, the one with the SHA-512 for the file name and the properties, and the one with the weaker hash for the
file name, the hash and the properties. This scenario is tested by
`BsiProfile_EmbeddedContent_StatesFileNameOrHash_EvaluatedInFull`.

**BsiProfile_EmbeddedContent_CreatorAndLicenseMissing_StillReported**: Embedded content without a creator, a
distribution license and a package URL gives SBM7203, SBM7207 and SBM7215 and none of the file rules. This scenario is
tested by `BsiProfile_EmbeddedContent_CreatorAndLicenseMissing_StillReported`.

**BsiProfile_DerivedFromSource_OfEmbeddedContent_ExemptFromFileLevelRules**: A source that embedded content is derived
from, with no file of its own, gives no BSI finding, also with the strict option. This scenario is tested by
`BsiProfile_DerivedFromSource_OfEmbeddedContent_ExemptFromFileLevelRules` (decision D60).

**BsiProfile_EmbeddedContent_AfterCycloneDxRoundTrip_StillExempt**: The model with embedded content and its source is
saved as CycloneDX and loaded; the loaded document gives no BSI finding. This scenario is tested by
`BsiProfile_EmbeddedContent_AfterCycloneDxRoundTrip_StillExempt`.
