### NtiaProfile

#### Verification Approach

`NtiaProfile` is verified with unit tests defined in `NtiaProfileTests.cs`. A theory takes each code SBM7001 to SBM7008,
checks that the conformant sample passes the profile, applies the defect of the rule from `ConformanceFixtures.Defects`
and checks that exactly that rule is reported, through `SbomDocument.Check`. Further tests cover the interpretations of
the known-unknowns and dependency-relationship rules. No mocking is applied.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The conformant sample has no NTIA finding, and each of the eight defects gives exactly its own finding with the NTIA
  clause.
- A component with an incomplete dependency set or with listed dependencies passes the known-unknowns rule, and a
  component that the subject contains counts as included.

#### Test Scenarios

**NtiaProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule**: For each of the eight codes, the conformant
sample passes and the sample with the defect reports only that code (no supplier, no name, no version, no purl or CPE,
a component that nothing includes, no creator, no timestamp, and a component with unknown completeness and no
dependencies). This scenario is tested by `NtiaProfile_Rule_GoodAndDeficientSample_ReportsOnlyTheDeficientRule`.

**NtiaProfile_Rules_AllEight_HaveFixtures**: The fixtures hold a defect for exactly SBM7001 to SBM7008. This scenario is
tested by `NtiaProfile_Rules_AllEight_HaveFixtures`.

**NtiaProfile_KnownUnknowns_IncompleteOrListedDependencies_Pass**: A component with an incomplete dependency set, and
one with unknown completeness and a listed dependency, produce no finding. This scenario is tested by
`NtiaProfile_KnownUnknowns_IncompleteOrListedDependencies_Pass`.

**NtiaProfile_Relationship_ContainedComponent_CountsAsIncluded**: A component that the subject contains and that nothing
depends on produces no finding. This scenario is tested by
`NtiaProfile_Relationship_ContainedComponent_CountsAsIncluded`.

**NtiaProfile_BuildOnlyComponent_NoSupplierOrCompletenessRequired**: An analyzer without a supplier and with unknown
dependencies that only a build-scope relationship reaches produces no finding, and the same component as a runtime
dependency gives SBM7001 and SBM7008 (decision D48). This scenario is tested by the test of the same name.

**NtiaProfile_SubjectWithBuildEdgeToIt_NotBuildOnly**: The subject is never build-only, even when a component depends on
it with the scope build: without a supplier it still gets SBM7001. This scenario is tested by the test of the same name.
