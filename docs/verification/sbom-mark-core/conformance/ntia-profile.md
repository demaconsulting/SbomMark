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
  component that the subject contains counts as included. A component that contains a component passes the rule, and
  one that contains only a file does not, so that CycloneDX (where contents are `dependsOn`) and SPDX (`CONTAINS`)
  give the same finding for one SBOM.
- A component that does not ship is skipped by the component rules by default and evaluated with the strict option; the
  subject is never skipped.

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

**NtiaProfile_KnownUnknowns_ContainedComponent_Passes**: A component of unknown completeness that contains a component
produces no finding, and one that contains only a file is reported as SBM7008. This scenario is tested by
`NtiaProfile_KnownUnknowns_ContainedComponent_Passes`.

**GenerateCommand_Run_DecoratedCompleteness_NtiaAgreesInBothFormats**: The SBOM of the decoration of GitHub issue #97
(`Apache-2.0 WITH LLVM-exception`, `dependencies-complete` false, true or not set, without and with a dependency of its
own) is generated in both formats, and both written files are checked with `--profile ntia-2021`; the SBM7008 lines are
identical for the two files, name the component exactly when its completeness is unknown and it has no dependency, and
both checks have the same exit code. This scenario is tested by the test of the same name (a theory over the six cases).

**NtiaProfile_Relationship_ContainedComponent_CountsAsIncluded**: A component that the subject contains and that nothing
depends on produces no finding. This scenario is tested by
`NtiaProfile_Relationship_ContainedComponent_CountsAsIncluded`.

**NtiaProfile_BuildOnlyComponent_SkippedByDefault**: An analyzer without a supplier and with unknown dependencies that
only a build-scope relationship reaches gives only the SBM7307 information, and the same component as a runtime
dependency gives SBM7001 and SBM7008 (decisions D48 and D54). This scenario is tested by the test of the same name.

**NtiaProfile_BuildOnlyComponent_StrictReportsSupplier**: The same analyzer with a development scope and the strict
option gives SBM7001 and SBM7008, both naming it, and no SBM7307. This scenario is tested by the test of the same name.

**NtiaProfile_ComponentRule_NotShippedComponent_SkippedByDefaultReportedStrict**: For each component rule (SBM7001 to
SBM7004 and SBM7008), the component with the defect is reported while it ships, skipped with one SBM7307 information
when only a build relationship (and then only a development relationship) reaches it, and reported again with the
strict option. This scenario is tested by the test of the same name (a theory over the codes).

**NtiaProfile_SubjectWithBuildEdgeToIt_NotBuildOnly**: The subject is never build-only, even when a component depends on
it with the scope build: without a supplier it still gets SBM7001. This scenario is tested by the test of the same name.
