### CisaProfile

#### Verification Approach

`CisaProfile` is verified with unit tests defined in `CisaProfileTests.cs`, in the same way as `NtiaProfile`: a theory
over the codes SBM7101 to SBM7104 checks the conformant sample and the sample with the defect of each rule through
`SbomDocument.Check`, and one test covers the interpretations of the rules. No mocking is applied.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The conformant sample has no CISA finding, and each of the four defects gives exactly its own finding with the CISA
  clause.
- A hash of the distribution reference counts as a hash, a license of NONE is no license, and the context text alone
  records the generation context.

#### Test Scenarios

**CisaProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule**: For each of the four codes, the conformant
sample passes and the sample with the defect (a component without a hash, a component without a license, no tool, no
lifecycle phase and no context) reports only that code. This scenario is tested by
`CisaProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule`.

**CisaProfile_Rules_AllFour_HaveFixtures**: The fixtures hold a defect for exactly SBM7101 to SBM7104. This scenario is
tested by `CisaProfile_Rules_AllFour_HaveFixtures`.

**CisaProfile_Interpretations_DistributionHashNoneLicenseContextText_Apply**: A component whose only hash is in its
distribution reference passes SBM7101, a component with the license NONE is reported by SBM7102, and a document with a
context text but no lifecycle phase passes SBM7104. This scenario is tested by
`CisaProfile_Interpretations_DistributionHashNoneLicenseContextText_Apply`.

**CisaProfile_ComponentRule_NotShippedComponent_SkippedByDefaultReportedStrict**: For SBM7101 and SBM7102, the component
with the defect is reported while it ships, skipped with one SBM7307 information when only a build relationship (and
then only a development relationship) reaches it, and reported again with the strict option. This scenario is tested by
the test of the same name (a theory over the codes).
