### EmbeddedSbomMerger

#### Verification Approach

`EmbeddedSbomMerger` is verified with unit tests in `Generation/EmbeddedSbomMergerTests.cs`. Each test builds a real
`SbomModel` for the run (a subject and the dependency) and a real referenced `SbomModel` (a root and the components and
edges that the test needs, with document-scoped keys), calls `Merge`, and inspects the model, the edges that the
test's delegate collected and the `DiagnosticList`. Nothing is mocked. Each rule is proved alone, which the whole
generations of *EmbeddedSbomDetector Verification* cannot do for the combinations.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Rule a: the declared license is copied (a LicenseRef with its text), the concluded license is never copied and a
  created component has none; an existing concluded license is untouched.
- Rule b: components that only build or development edges reach are left out and counted, with everything that only they
  reach, while a component that a runtime edge also reaches stays; for the Microsoft kind a NuGet package that the root
  depends on and the nuspec does not declare is build-only, a package that is not a NuGet package and the package listed
  as itself are not, and the rule does not apply to SbomMark's kinds or without a nuspec.
- Rule c: the model wins on every field, gaps are filled, a different concrete value is SBM3027 and an entry of
  `sbommark:conflict`, an earlier SBOM wins against a later one, and completeness and properties of the model are kept.
- Components are unified by canonical package URL or by name and version, and no key of the source document is used.
- Every contributed component records the detector and the source, sorted and without duplicates.
- An SBOM that lists the subject gets no edge from or to it, and nothing that only the subject reaches is merged.
- Files are not merged, cycles end, self edges are not added, a nameless component is skipped with SBM3025, and the
  order of the SBOM does not change the result.

#### Test Scenarios

**EmbeddedSbomMerger_Merge_RuntimeComponent_AddedBeneathDependencyWithTheDataOfTheSbom**: A component that nothing else
describes gets the supplier, declared license, description, hash, completeness claim and BSI class of the SBOM, the
canonical key, and a runtime edge from the dependency. This scenario is tested by the test of the same name.

**EmbeddedSbomMerger_Merge_ConcludedLicense_NeverCopied** and
**EmbeddedSbomMerger_Merge_LicenseRef_TextCopiedOrRefusedWhenDifferent**: Rule a. These scenarios are tested by the
tests of the same names.

**EmbeddedSbomMerger_Merge_BuildAndDevelopmentEdges_LeaveComponentsOutAndCountThem**,
**EmbeddedSbomMerger_Merge_MicrosoftKind_UndeclaredNuGetPackagesAreBuildOnly** and
**EmbeddedSbomMerger_Merge_MicrosoftKind_WithoutNuspec_KeepsEverythingRuntime**: Rule b for the marks of the formats and
for the document of Microsoft.Sbom.Targets. These scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_KnownComponent_KeepsDataFillsGapsAndRecordsConflicts** and
**EmbeddedSbomMerger_Merge_SecondSbom_DoesNotOverrideTheFirst**: Rule c, for the restore graph and for two SBOMs. These
scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_DifferentSupplier_IsNoConflictAndGapIsFilled**: A supplier that differs from the one of the
model is neither reported nor recorded (decision D40), and a missing supplier is filled. This scenario is tested by the
test of the same name.

**EmbeddedSbomMerger_Merge_Identity_UnifiesByCanonicalPurlAndNameVersion** and
**EmbeddedSbomMerger_IdentityOf_Components_FollowTheRule**: Two spellings of a package URL, a component without a
package URL and an invalid one. These scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_Provenance_DetectorAndSourceOnEveryContributedComponent**: The dependency, a known component
and a new one record `embedded-sbom` (with `project-assets` where present) and the source entry. This scenario is tested
by the test of the same name.

**EmbeddedSbomMerger_Merge_ListingOfTheSubject_NoEdgesAndNothingBehindIt**,
**EmbeddedSbomMerger_Merge_FilesCyclesAndSelfEdges_Guarded**,
**EmbeddedSbomMerger_Merge_ContainsAndNamelessComponents_KeptAndSkipped** and
**EmbeddedSbomMerger_Merge_OrderOfTheSbom_DoesNotChangeTheResult**: The guards and the determinism. These scenarios are
tested by the tests of the same names.
