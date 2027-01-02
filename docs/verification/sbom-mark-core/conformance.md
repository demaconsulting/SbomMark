## Conformance

### Verification Approach

The `Conformance` subsystem is verified by integration tests defined in `ConformanceSubsystemTests.cs`. The tests
build sample SBOMs with `ConformanceFixtures`: a conformant model that satisfies every rule of the three profiles, and
one defect per rule (`ConformanceFixtures.Defects`) that makes exactly that rule fail. The samples are wrapped in
documents through the public `SbomDocument.Check`, saved and loaded as CycloneDX and SPDX, and checked with the rule
engine, the profiles and the license policy working together. No mocking is applied: the subsystem has no external
dependencies beyond the .NET BCL and SharpYaml, which the YamlLoader unit uses to read the policy files that the tests
write to the temporary folder.

### Test Environment

N/A - standard test environment of the core test project.

### Acceptance Criteria

- All integration tests pass with zero failures.
- Each of the sixteen BSI rules passes the conformant sample, fails the sample with its defect, and cites its clause.
- Each of the eight NTIA 2021 rules and the four CISA 2025 draft rules passes the conformant sample and fails the sample
  with its defect.
- A model that fails several rules for twelve components each gives one diagnostic per failed rule at generation, with
  the count and at most five names.
- An `OR` license expression with one allowed license passes the policy, and an `AND` expression with a license that is
  not allowed fails it.
- A policy file nested deeper than 64 levels, an alias bomb, a repeated key and a tag outside the YAML 1.2 Core schema
  each make the check throw SBM7305 that names the reason and a line and column, while a policy that shares values
  through anchors and aliases within the bound is evaluated.
- An SPDX 2.3 document gets SBM7210 and no other BSI finding, while the NTIA profile still evaluates its content.
- By default every profile skips a component that does not ship, in generation and in a check, with one SBM7307
  information; a CycloneDX `scope: excluded` component and an SPDX `BUILD_TOOL_OF`, `DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`,
  `TEST_DEPENDENCY_OF` or `TEST_TOOL_OF` component give the same decision, `BUILD_DEPENDENCY_OF` ships, and the strict
  option evaluates every listed component.
- A CycloneDX component with `scope: excluded` that no `dependencies` entry reaches gets the same decision, in the
  loaded document and in its CycloneDX and SPDX copies.
- The findings of a rule that fail only for components that an upstream SBOM alone describes are SBM7308 warnings by
  default, SBM7309 errors or one SBM7310 information by the setting, at generation and in a check of a saved and loaded
  document, with the rule and the source SBOM in the message; a gap in any other component keeps its rule code in every
  mode, and a gap that a decoration fills is resolved (decision D69).
- The detailed evaluation keeps the findings of each profile apart, attributes the upstream findings to the profile of
  the rule that failed, and keeps SBM7307 and SBM7310 as notes that belong to no profile (decision D80; the scenarios
  are those of *RuleEngine Verification*).
- A finding for a component that a waiver of the caller names leaves the finding and is listed as waived, in a check and
  at generation; an expired waiver returns the finding with SBM7313, and a waiver that matches no finding is SBM7312 in
  the profile of its rule; a waiver that the SBOM records is listed as recorded and is never applied, stale or expired,
  so that a hand-written SBOM cannot excuse its own gaps; the result of a check of the SBOM that a run wrote, in
  CycloneDX and in SPDX, agrees with the run when the check is given the waivers of the run; a waiver of a profile that
  is not evaluated is not considered (decision D82; the scenarios are those of *WaiverEngine Verification*).

### Test Scenarios

**ConformanceSubsystem_BsiRules_EveryRule_PositiveAndNegativeFixture**: For each of the sixteen BSI rules, the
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

**ConformanceSubsystem_HostilePolicyYaml_RejectedSbm7305WithPosition**: A conformant document is checked through
`SbomDocument.Check` against a policy file nested 65 levels deep, an alias bomb, a policy with `allow` twice and a
policy with a `!custom` tag; each throws one SBM7305 located at the policy file whose message names the reason and
`(line L, column C)`. This scenario is tested by `ConformanceSubsystem_HostilePolicyYaml_RejectedSbm7305WithPosition`.

**ConformanceSubsystem_PolicyAliasesWithinBound_Evaluated**: A GPL dependency is checked against a policy whose deny
list is anchored and whose two exceptions share a reason through an alias; the one finding is SBM7301 for the GPL
dependency. This scenario is tested by `ConformanceSubsystem_PolicyAliasesWithinBound_Evaluated`.

**ConformanceSubsystem_Spdx23_BsiFormatFindingOnly_NtiaEvaluated**: The conformant sample is saved as SPDX and loaded;
the BSI profile reports SBM7210 only, and the NTIA profile reports nothing. This scenario is tested by
`ConformanceSubsystem_Spdx23_BsiFormatFindingOnly_NtiaEvaluated`.

**ConformanceSubsystem_DeliveryScope_EveryProfile_SkipsExcludedByDefault**: A model with a build-only analyzer that
fails a rule of each profile is evaluated with all three profiles, as generation and as a check of the document; by
default the only finding is SBM7307, and with the strict option SBM7001, SBM7102, SBM7203, SBM7207 and SBM7214 name the
analyzer and there is no SBM7307. This scenario is tested by the test of the same name.

**ConformanceSubsystem_DeliveryScope_CycloneDxExcludedAndSpdxBuildToolOf_SameDecision**: The model is saved as CycloneDX
and as SPDX with a build and a development scope, and the SPDX text is rewritten with each of `BUILD_TOOL_OF`,
`DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF`, `TEST_TOOL_OF` and `BUILD_DEPENDENCY_OF`; every document that
the first five describe skips the analyzer by default (only SBM7307) and reports it when strict (SBM7001 and SBM7102),
and the document with `BUILD_DEPENDENCY_OF` evaluates it in both modes. This scenario is tested by the test of the same
name.

**ConformanceSubsystem_DeliveryScope_IncludeExcluded_EvaluatesAll**: A loaded CycloneDX document with a build-only
analyzer has only information findings by default, and SBM7001 and SBM7203 name the analyzer with the strict option.
This scenario is tested by the test of the same name.

**ConformanceSubsystem_DeliveryScope_ExcludedWithoutDependencyEntry_SkippedByDefaultEvaluatedStrict**: A CycloneDX
document from another generator marks a library `scope: excluded` and has no `dependencies` entry that reaches it. In
the loaded document, in its CycloneDX copy and in its SPDX copy, the NTIA and CISA check skips the library with one
SBM7307 and no other finding names it, and the strict option gives SBM7001 for it and no SBM7307. The CycloneDX copy
has `scope: excluded` on the library, and the SPDX copy has `BUILD_TOOL_OF` (decision D58). This scenario is tested by
the test of the same name.

**SbomGenerator_Generate_NtiaOnConsumerOfFlatSbom_DefaultWarnReportsUpstreamAsWarningsOnly**,
**SbomGenerator_Generate_UpstreamErrorMode_ReturnsSbm7309Errors**,
**SbomGenerator_Generate_UpstreamIgnoreMode_ReturnsNoUpstreamFindings**,
**SbomGenerator_Generate_FirstPartyGapNextToUpstream_StillFailsWithOriginalCode**,
**SbomGenerator_Generate_SupplierDecorationOnUpstreamComponent_ResolvesTheFinding** and
**SbomDocument_Check_UpstreamConformanceModes_ClassifyFromLoadedDocumentProperties**: The generation of the consumer of
a package whose embedded SBOM is flat (`Generation/UpstreamDeliveryTests.cs`, see *Generation Verification*) with the
NTIA profile. With the default setting the only findings are two SBM7308 warnings (the supplier rule for the four
components without a supplier, and the known unknowns), each with
`upstream: pkg:nuget/Acme.Toolkit@1.2.0 _manifest/cyclonedx/bom.cdx.json`, and no SBM7001 or SBM7008; `Error` gives two
SBM7309 errors; `Ignore` gives one SBM7310 information naming SBM7001 and SBM7008; a first-party package without authors
gives SBM7001 for it alone in every mode; a supplier that a decoration states removes the component from the finding;
and the saved and loaded CycloneDX document gives the same findings in a check, next to the first-party SBM7001. These
scenarios are tested by the tests of the same names (and, for the rules on hand-built models, see *RuleEngine
Verification*).

**ConformanceSubsystem_PolicyPattern_ManyWildcards_CheckedWithoutTimeout**: The conformant model, whose components get a
200-letter name, is checked with a license policy file whose exception pattern has fifteen wildcards; the check
completes and reports no internal error. A policy file whose exception pattern has a thousand wildcards is refused with
SBM7305. This scenario is tested by `ConformanceSubsystem_PolicyPattern_ManyWildcards_CheckedWithoutTimeout`.

**WaiverConformance_CheckDetailed_WaivedComponent_LeavesTheFindingAndIsListedWaived** and the other
`WaiverConformance_CheckDetailed_*` scenarios (decision D82): A finding that a waiver of the caller accepts is listed as
waived and is not a finding, a partial waiver counts the other components, the boundary of `until` is inclusive by the
UTC date of the creation time, an expired waiver returns the finding with SBM7313, a waiver that matches nothing is
SBM7312, a waiver of a profile that is not evaluated gives nothing, and a waiver that the document records is listed as
recorded and changes no finding. The scenarios are those of *WaiverEngine
Verification*.

**WaiverRoundTrip_CycloneDx_CheckOfTheWrittenSbomAgreesWithTheModel** and
**WaiverRoundTrip_Spdx_CheckOfTheWrittenSbomAgreesWithTheModel**: The SBOM that a model with waivers was saved as, in
CycloneDX and in SPDX, and loaded again, shows the records as not applied and keeps every finding, and with the waivers
of the caller it gives the same waived findings, reasons, reviewers and dates and the same findings as the model, so
that `check` agrees with `generate`. These scenarios are tested by the tests of the same
names (see *Formats Verification*).

**ConformanceSubsystem_Waivers_AcceptedExpiredAndStale_ReportedFromTheCreationTime**: Through the subsystem, a valid
waiver of the caller takes its component out of the finding and lists it as waived, a waiver that has expired at the
creation time of
the SBOM returns the finding with SBM7313, and a waiver that matches no finding is SBM7312, whatever the date of today
is. This scenario is tested by the test of the same name.
