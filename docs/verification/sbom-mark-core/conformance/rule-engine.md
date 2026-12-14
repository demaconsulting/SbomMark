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
