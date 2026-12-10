### BsiProfile

#### Verification Approach

`BsiProfile` is verified with unit tests defined in `BsiProfileTests.cs`. A theory over the codes SBM7201 to SBM7213
checks the conformant sample and the sample with the defect of each rule through `SbomDocument.Check`, and a second
theory checks that each finding cites the clause of the rule. Round trip tests save the conformant sample as CycloneDX
or SPDX and load it, which proves that the rules check what the writer writes and the reader reads back. Further tests
cover the interpretations of the guideline. No mocking is applied.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The conformant sample has no BSI finding, and each of the thirteen defects gives exactly its own finding, with the
  clause of the rule.
- A conformant document saved as CycloneDX and loaded passes the NTIA, CISA and BSI profiles.
- An SPDX 2.3 document gets SBM7210 and no other BSI finding; CycloneDX 1.5 gets SBM7210 and CycloneDX 1.6 does not.
- Vulnerability data in a loaded CycloneDX document gives SBM7211 with its count.
- The subject of a generated document without a hash is exempt from SBM7208, and the subject of a loaded document is
  not.

#### Test Scenarios

**BsiProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule**: For each of the thirteen codes, the conformant
sample passes and the sample with the defect reports only that code. This scenario is tested by
`BsiProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule`.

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
