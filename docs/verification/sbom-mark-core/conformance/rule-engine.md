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
