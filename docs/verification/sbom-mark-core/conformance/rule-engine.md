### RuleEngine

#### Verification Approach

`RuleEngine` is verified with unit tests defined in `RuleEngineTests.cs`. The tests build a deficient model with
`ConformanceFixtures` and call `Evaluate`, `EvaluateForGeneration` and `Aggregate` through the internal interface, and
compare the diagnostics with the expected codes and messages. No mocking is applied.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Profile names match in any letter case, a repeated name counts once, and the findings of several profiles are ordered
  by code.
- An unknown or empty profile name is SBM7306, and no profile gives no finding.
- Evaluation does not change the revision digest of the model.
- A rule that fails for twelve components gives one diagnostic that counts twelve and names five at generation, and
  names all twelve in a check.
- By default every component-level rule of every profile skips a component that does not ship (one that the delivered
  roots do not reach through runtime, unscoped and contains relationships: a build or development dependency that
  nothing else reaches, and what only such a component needs), and the strict option evaluates it; the document-level
  rules are the same in both modes.
- A component that anything that ships contains, that a runtime path from a root reaches (even when a build tool also
  needs it), or that nothing reaches, and the subject, are never skipped; the traversal ends on cycles.
- One SBM7307 information gives the count and at most five names of the skipped components, and there is none when
  nothing was skipped, when the strict option is set, or when the only rule of an SPDX document is the BSI format rule.
- The detailed evaluation lists every profile in the order of the names, attributes each finding to the profile of its
  rule (the upstream findings SBM7308 and SBM7309 too), keeps SBM7307 and SBM7310 as notes that belong to no profile,
  and returns every diagnostic in the order of the flat evaluation (decision D80).
- A component-level finding for a component that a waiver given to the evaluation names leaves the finding (the count
  is the active
  components) and is listed as waived in the profile of its rule, in both passes (first-party and upstream-only); an
  expired waiver keeps the finding and gives SBM7313; a waiver of an evaluated rule that met no failing component gives
  SBM7312; a waiver that the model records is not evaluated and is listed as recorded; the flat evaluation holds no
  waived finding, and a model without a waiver gives what it gave before
  (decision D82).

#### Test Scenarios

**RuleEngine_Evaluate_SeveralProfiles_OrderedByCodeAndDeduplicated**: A model that fails SBM7007, SBM7103 and SBM7202
is evaluated with the profiles `BSI-TR-03183-2`, `cisa-2025`, `ntia-2021` and a repeated `bsi-tr-03183-2`; the
findings are SBM7007, SBM7103 and SBM7202. This scenario is tested by
`RuleEngine_Evaluate_SeveralProfiles_OrderedByCodeAndDeduplicated`.

**RuleEngine_Evaluate_UnknownProfile_ThrowsSbm7306**: The profile `pci-dss` and a blank name each throw an
`SbomException` with SBM7306, whose message names the profile and the known profiles; an empty list gives no finding.
This scenario is tested by `RuleEngine_Evaluate_UnknownProfile_ThrowsSbm7306`.

**RuleEngine_Evaluate_Model_NotModified**: The revision digest of a deficient model is the same before and after
evaluating every profile. This scenario is tested by `RuleEngine_Evaluate_Model_NotModified`.

**RuleEngine_Evaluate_TwelveFailures_OneDiagnosticWithCountAndExamples**: Twelve components without a supplier give one
SBM7001 diagnostic; at generation its message is `12 affected (Anonymous.01, Anonymous.02, Anonymous.03, Anonymous.04,
Anonymous.05, and 7 more)`, and in a check it names `Anonymous.12`. This scenario is tested by
`RuleEngine_Evaluate_TwelveFailures_OneDiagnosticWithCountAndExamples`.

**RuleEngine_Evaluate_BuildOnlyComponent_SkippedByComponentRulesOfEveryProfile**: A build-only analyzer that fails
SBM7001, SBM7102 and SBM7203 is evaluated with each of the three profiles in turn; by default the only finding is
SBM7307, and with the strict option the profile's rule names the analyzer and there is no SBM7307. This scenario is
tested by the test of the same name (a theory over the three profiles).

**RuleEngine_Evaluate_IncludeExcluded_EvaluatesBuildOnlyComponent**: Two build-only components (scopes build and
development) are evaluated with the strict option; SBM7001 counts both and there is no SBM7307. This scenario is tested
by the test of the same name.

**RuleEngine_Evaluate_Skipped_OneInfoWithCountAndNames**: Seven build-only components give one information, SBM7307,
with the message `7 skipped (Analyzer.01, ..., Analyzer.05, and 2 more)` even for a check that lists every name of a
rule, and no other finding. This scenario is tested by the test of the same name.

**RuleEngine_Evaluate_NothingSkipped_NoInfo**: The conformant model, whose dependency is a runtime dependency, gives no
finding and no information. This scenario is tested by the test of the same name.

**RuleEngine_Evaluate_DocumentRules_UnaffectedByScope**: A document without a timestamp and with a build-only component
reports SBM7007 and SBM7202 in both modes, plus SBM7307 by default. This scenario is tested by the test of the same
name.

**RuleEngine_Evaluate_ContainedMixedScopeOrUnreachedComponent_NotSkipped**: A component that the subject contains and a
build edge also reaches, a component that a build edge and a runtime edge from different sources reach, a component
that nothing reaches, and the subject with a build edge to it are all evaluated, and there is no SBM7307. This scenario
is tested by the test of the same name.

**RuleEngine_Evaluate_RuntimeDependencyOfBuildTool_SkippedAndStrictEvaluates**: The subject reaches a build tool by a
build edge, and the tool reaches a library by a runtime edge; both lack a supplier. By default the only finding is
SBM7307 with `2 skipped (Build.Tool, Tool.Library)`, and with the strict option SBM7001 counts both and there is no
SBM7307. This scenario is tested by the test of the same name.

**RuleEngine_Evaluate_DiamondWithOneRuntimePath_LibraryShips**: The same library is also a runtime dependency of a
component that the subject reaches by a runtime edge; only the tool is skipped, and SBM7001 names the library. This
scenario is tested by the test of the same name.

**RuleEngine_NotShipped_SubjectReachedOnlyByBuildEdges_NeverSkipped**: Build edges (one from itself) reach the subject;
it is not in the set of components that do not ship, and SBM7001 reports its missing supplier. This scenario is tested
by the test of the same name.

**RuleEngine_NotShipped_Cycles_TerminateWithCorrectResult**: A runtime cycle that the subject reaches (and that leads
back to it) ships, and a runtime cycle that hangs off a build tool, which only the build edge reaches (and that leads
back to the tool), does not; the computation ends. This scenario is tested by the test of the same name.

**RuleEngine_NotShipped_UnreachedCycle_Evaluated**: A runtime cycle that no root reaches by any path, and a component
that only that cycle reaches, are not in the set of components that do not ship, because there is no positive evidence;
a cycle that hangs off a build tool is. This scenario is tested by the test of the same name.

**RuleEngine_NotShipped_FlatDocumentWithoutRelationships_NothingSkipped**: A document with three components and no
relationship has an empty set of components that do not ship, no SBM7307, and SBM7005 counts the two that are not the
subject. This scenario is tested by the test of the same name.

**RuleEngine_NotShipped_ContainedByShippedOrBuildTool_FollowsTheContainer**: A component that the subject contains
ships, and one that only a build tool contains does not. This scenario is tested by the test of the same name.

**ConformanceSubsystem_DeliveryScope_RuntimeDependencyOfBuildTool_SameDecisionInBothFormats**: The model of the
build-tool scenario gives the same SBM7307 at generation, in a check of the generated document, and in a check of the
document saved as CycloneDX and as SPDX and loaded, and the strict option evaluates both components in each. This
scenario is tested by the test of the same name.

**RuleEngine_Evaluate_SpdxBsi_FormatRuleOnly_NoInfo**: A document with a build-only component, saved as SPDX and
loaded, gets only SBM7210 from the BSI profile (no information, nothing is skipped) and only SBM7307 from the NTIA
profile. This scenario is tested by the test of the same name.

**RuleEngine_Evaluate_UpstreamOnlyComponents_ReportedAsSbm7308WithSourceAttribution** and
**RuleEngine_Evaluate_ManySourceSboms_NamesThreeAndCountsTheRest**: Three components without a supplier whose only
detector is `embedded-sbom` give one SBM7308 warning, not SBM7001, whose message names the rule and its title, the
count, the names and `upstream: <package URL> <path>`, with the clause of the rule; with five source SBOMs the three
first, sorted, are named and two are counted. These scenarios are tested by the tests of the same names.

**RuleEngine_Evaluate_FirstPartyGap_KeepsTheRuleCode** and **RuleEngine_Evaluate_MixedDetectors_ComponentIsFirstParty**:
A component without a supplier that no upstream SBOM alone describes, one that another detector also produced, and one
that names no source SBOM keep the code SBM7001 in the same run that reports the upstream gap as SBM7308. These
scenarios are tested by the tests of the same names.

**RuleEngine_Evaluate_UpstreamError_ReportsSbm7309Errors**,
**RuleEngine_Evaluate_UpstreamIgnore_SuppressedWithOneSbm7310** and **RuleEngine_Evaluate_DefaultMode_IsWarn**: `Error`
gives SBM7309 with the message and the clause of SBM7308; `Ignore` gives one SBM7310 information with the number of
findings and the rule codes (`4 finding(s) of SBM7001, SBM7008 were not reported`) and leaves the first-party finding
alone; the omitted setting equals `Warn`, which is also the default of the options of the check and of the generation.
These scenarios are tested by the tests of the same names.

**RuleEngine_Evaluate_UpstreamGapFilledByDecoration_NoFinding**,
**RuleEngine_Evaluate_DocumentLevelRules_NotAffectedByUpstream** and
**RuleEngine_Evaluate_UpstreamNotShipped_SkippedByScopeAsBefore**: An upstream component with a supplier gives no
finding in any mode; a document without a timestamp gives SBM7007 next to the upstream finding in every mode; an
upstream component that only a build relationship reaches is skipped by the scope of delivery (SBM7307) and evaluated,
as SBM7308, with the strict option. These scenarios are tested by the tests of the same names.

**RuleEngine_EvaluateDetailed_SeveralProfiles_FindingsAttributedToTheirProfile**: A model that fails SBM7007, SBM7103
and SBM7202 is evaluated in detail with the profiles `BSI-TR-03183-2`, `cisa-2025`, `ntia-2021` and a repeated
`bsi-tr-03183-2`; the profiles are `bsi-tr-03183-2`, `cisa-2025` and `ntia-2021`, with SBM7202, SBM7103 and SBM7007 in
their own lists, there is no note, and the flat list has the codes and messages of `Evaluate`, in the same order, with
the same objects as the lists of the profiles. This scenario is tested by the test of the same name (decision D80).

**RuleEngine_EvaluateDetailed_SkippedComponents_NoteBelongsToNoProfile**: A conformant model with a build-only component
is evaluated for generation with every profile; each of the three profiles is listed with no finding, and SBM7307 is the
only note and the only diagnostic. This scenario is tested by the test of the same name.

**RuleEngine_EvaluateDetailed_NoProfile_IsEmptyAndUnknownProfileThrows**: An empty list of profiles gives no profile, no
note and no diagnostic, and an unknown profile throws SBM7306. This scenario is tested by the test of the same name.

**RuleEngine_EvaluateDetailed_UpstreamFindings_AttributedToProfileOrNote**: An upstream component without a supplier is
evaluated with the profiles `cisa-2025` and `ntia-2021`: with `Warn` the SBM7308 finding is in the list of the NTIA
profile and the CISA profile has none, with `Error` it is SBM7309 in the same list, and with `Ignore` both lists are
empty and SBM7310 is the only note and the only diagnostic. This scenario is tested by the test of the same name.

**RuleEngine_EvaluateDetailed_Waivers_AttributedToTheProfileOfTheRule**: A model is evaluated in detail with waivers for
rules of the NTIA and the CISA profile; each waived finding and each warning about a waiver (SBM7312, SBM7313) is in
the list of the profile of its rule, and the flat list holds no waived finding. This scenario is tested by the test of
the same name (decision D82).

**RuleEngine_EvaluateDetailed_NoWaivers_NothingWaived**: A model without waivers gives the findings that it gave before
and no waived finding. This scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_UpstreamOnlyComponent_WaivedInTheUpstreamPass**: Of components that only an upstream
SBOM describes, the waived one is listed as waived, and the SBM7308 finding counts the other components. This scenario
is tested by the test of the same name; the waiver scenarios of the rule engine are described in *WaiverEngine
Verification*.
