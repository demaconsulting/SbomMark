## Conformance

### Verification Approach

The `Conformance` subsystem is verified by integration tests defined in `ConformanceSubsystemTests.cs`. The tests
build sample SBOMs with `ConformanceFixtures`: a conformant model that satisfies every rule of the three profiles, and
one defect per rule (`ConformanceFixtures.Defects`) that makes exactly that rule fail. The samples are wrapped in
documents through the public `SbomDocument.Check`, saved and loaded as CycloneDX and SPDX, and checked with the rule
engine, the profiles and the license policy working together. No mocking is applied: the subsystem has no external
dependencies beyond the .NET BCL and YamlDotNet, which reads the policy files that the tests write to the temporary
folder.

### Test Environment

N/A - standard test environment of the core test project.

### Acceptance Criteria

- All integration tests pass with zero failures.
- Each of the thirteen BSI rules passes the conformant sample, fails the sample with its defect, and cites its clause.
- Each of the eight NTIA 2021 rules and the four CISA 2025 draft rules passes the conformant sample and fails the sample
  with its defect.
- A model that fails several rules for twelve components each gives one diagnostic per failed rule at generation, with
  the count and at most five names.
- An `OR` license expression with one allowed license passes the policy, and an `AND` expression with a license that is
  not allowed fails it.
- An SPDX 2.3 document gets SBM7210 and no other BSI finding, while the NTIA profile still evaluates its content.

### Test Scenarios

**ConformanceSubsystem_BsiRules_EveryRule_PositiveAndNegativeFixture**: For each of the thirteen BSI rules, the
conformant sample gives no finding and the sample with the defect of the rule gives exactly one finding, with the code
of the rule, the warning severity and a clause; a rule about components names the one defective component. This
scenario is tested by `ConformanceSubsystem_BsiRules_EveryRule_PositiveAndNegativeFixture`.

**ConformanceSubsystem_NtiaCisaRules_EveryRule_PositiveAndNegativeFixture**: The same check for the eight NTIA rules
and the four CISA rules. This scenario is tested by
`ConformanceSubsystem_NtiaCisaRules_EveryRule_PositiveAndNegativeFixture`.

**ConformanceSubsystem_ManyFailures_OneDiagnosticPerRule**: Twelve components without supplier, creator, hash and
license are added to the conformant sample and the three profiles are evaluated as the generation pipeline does; no
code is repeated, SBM7001 reports `12 affected (Bare.01, Bare.02, Bare.03, Bare.04, Bare.05, and 7 more)`, SBM7101,
SBM7102, SBM7203, SBM7207 and SBM7208 are reported once each, and no message names more than five components. This
scenario is tested by `ConformanceSubsystem_ManyFailures_OneDiagnosticPerRule`.

**ConformanceSubsystem_OrExpressionOneAllowed_Passes**: A component licensed `GPL-3.0-only OR MIT` and one licensed
`GPL-3.0-only AND MIT` are checked against a policy that allows MIT; only the `AND` component is reported, as SBM7302.
This scenario is tested by `ConformanceSubsystem_OrExpressionOneAllowed_Passes`.

**ConformanceSubsystem_Spdx23_BsiFormatFindingOnly_NtiaEvaluated**: The conformant sample is saved as SPDX and loaded;
the BSI profile reports SBM7210 only, and the NTIA profile reports nothing. This scenario is tested by
`ConformanceSubsystem_Spdx23_BsiFormatFindingOnly_NtiaEvaluated`.
