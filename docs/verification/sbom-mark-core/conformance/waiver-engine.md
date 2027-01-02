### WaiverEngine

#### Verification Approach

`WaiverEngine` is verified with unit tests in `WaiverEngineTests.cs` for its validation, resolution and date logic, and
with model-level tests in `WaiverConformanceTests.cs` that run the rule engine and the waiver logic together through
`SbomDocument.CheckDetailed` and `RuleEngine.EvaluateDetailed`. The tests build models with `ConformanceFixtures` (a
conformant model and one defect per rule) and `CorpusModels`, give waivers through the options or the decorations of
the caller (and record some as properties, to prove that a record is shown and never applied), and
compare the findings, the waived findings, the recorded waivers and the diagnostics with the expected codes and
messages. No mocking is
applied; the unit is stateless and reads only the model and its arguments.

#### Test Environment

N/A - standard test environment of the core test project.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The component-level rules of the three profiles are waivable; the document-level rules, the license policy findings
  SBM7301 to SBM7304, the other codes and text that is not a rule code are not, each with a message that says why.
- An invalid option waiver (no rule, an unknown or non-waivable rule, no component, a blank reason or reviewer, a
  date that is not a real calendar date of the form `yyyy-MM-dd`) is SBM4009 at `SbomGenerationOptions.Waivers[i]` (or
  `SbomCheckOptions.Waivers[i]`); the
  same rule for the same component twice is SBM4006; a null element is reported; every problem of the list is
  reported in one exception.
- A component text resolves to the subject, to a package URL, to the id of a decoration component and to the one
  component of that name, ignoring letter case; a package URL is normalized like a component URL and matches the whole
  URL, with its qualifiers and subpath, and may leave them out only when exactly one component has the base identity;
  no match is SBM4005 and a name or base URL that several components share is SBM4009 that names the candidates and
  the full URL or the decoration id as the remedy; the model is unchanged when any waiver fails; recording the same
  waiver again is accepted and a different waiver for the same rule and component is SBM4006.
- The waivers that a caller supplies (options and decorations) are resolved against a loaded model without recording
  anything: the decoration references `subject`, `purl:` and an id (by `sbommark:decorationId`) are resolved, an id
  that the model does not carry is SBM4005, and the same waiver from two sources is accepted once.
- A waiver that the model records is never applied: it is listed by `Recorded` with its rule, component, reason,
  reviewer and expiry, unless the caller supplied a waiver for the same rule and component, and it changes no finding
  and gives no SBM7312 or SBM7313.
- A waived component leaves the finding (the count is the active components), is listed as waived with the rule, the
  severity the finding would have had, the component, the reason, the reviewer and the expiry, and is not in the flat
  result of `Check`.
- The last day of `until` is included and is compared as the UTC date of the creation time of the SBOM; the wall clock
  is never read; an SBOM without a timestamp treats a waiver with `until` as expired and leaves a waiver without it
  alone.
- An expired waiver leaves the finding in place and gives one SBM7313; a waiver that matches no finding of an evaluated
  rule gives one SBM7312, attributed to the profile of its rule; a waiver of a rule of a profile that is not evaluated
  gives nothing; a waiver on a component that does not ship is stale and says so, and holds with the strict option.
- The waivers of the SBOM of a dependency package are not imported.

#### Test Scenarios

**WaiverEngine_CheckRule_RuleCode_WaivableOrExplained**: The codes SBM7001, SBM7008, SBM7101, SBM7205 and SBM7215 are
waivable and are in `WaivableCodes`; SBM7006 and SBM7210 are refused as rules about the document as a whole, SBM7301
and SBM7304 as license policy findings, SBM7307 and SBM9999 as not component-level rules, and `SBM70` and `foo` as not
rule codes. This scenario is tested by `WaiverEngine_CheckRule_RuleCode_WaivableOrExplained`.

**WaiverEngine_ValidateOptions_ValidWaivers_Accepted**: An empty list, a waiver with a rule, a component and a reason,
and a waiver with a reviewer and an expiry pass the validation. This scenario is tested by
`WaiverEngine_ValidateOptions_ValidWaivers_Accepted`.

**WaiverEngine_ValidateOptions_InvalidWaiver_Sbm4009**: Each of a missing rule, an unknown rule, a document-level rule,
a license policy code, a missing component, an empty or blank reason, a blank reviewer and the dates `2027-02-30` and
`tomorrow` is one SBM4009 at the location `SbomGenerationOptions.Waivers[0]` with a message that names the problem. This
scenario is tested by `WaiverEngine_ValidateOptions_InvalidWaiver_Sbm4009` (a theory).

**WaiverEngine_ValidateOptions_DuplicateAndNull_AllProblemsReported**: A duplicate (the component compared ignoring
letter case), a null element and an unknown rule in one list give SBM4006, SBM4009 and SBM4009 in one exception, the
first located at `Waivers[1]`. This scenario is tested by
`WaiverEngine_ValidateOptions_DuplicateAndNull_AllProblemsReported`.

**WaiverEngine_ApplyOptions_ReferenceForms_RecordedOnTheComponent**: The references `subject`,
`purl:pkg:nuget/some.package@1.2.3`, the id `added-tool` of a decoration component and the name `SOME.package`
resolve to their components and the waivers are recorded with their fields; a reason with a line break is recorded on
one line. This scenario is tested by `WaiverEngine_ApplyOptions_ReferenceForms_RecordedOnTheComponent`.

**WaiverEngine_ApplyOptions_NotFoundOrAmbiguous_ErrorsAndModelUnchanged**: A name that no component has and a purl that
no component has are SBM4005, a text that is not a purl is SBM4009, and the name of a package with two versions is
SBM4009 that lists the two purls and says to use a full `purl:` reference; the valid waiver in the same call is not
recorded. This scenario is tested by `WaiverEngine_ApplyOptions_NotFoundOrAmbiguous_ErrorsAndModelUnchanged`.

**WaiverEngine_ApplyOptions_FullPurlWithQualifiers_NamesTheExactComponent**: Of components that differ only in a
qualifier or the subpath, a full purl reference records its waiver on that component alone. This scenario is tested by
the test of the same name.

**WaiverEngine_ApplyOptions_PurlWithoutQualifiersOfSeveral_Sbm4009WithCandidates**: A purl that leaves out the
qualifiers of two components (in any letter case) is SBM4009 that names both candidates and says to use the full
package URL or the decoration id, and nothing is recorded. This scenario is tested by the test of the same name (a
theory).

**WaiverEngine_ApplyOptions_PurlOmittingQualifiers_AcceptedOnlyWhenUnique**: The qualifiers may be left out when one
component has the base identity, the exact component wins when it is one of several, and a qualifier that no component
has is SBM4005. This scenario is tested by the test of the same name. The resolver itself, `PackageUrl.FindByPurl`,
which the decoration shares with the waivers since decision D83, is verified directly by the scenarios of *PackageUrl
Verification*.

**WaiverEngine_ApplyOptions_PurlReference_NormalizedBeforeMatching**: A reference with another letter case of the type
and the name, an unsorted qualifier order, a trailing zero of a NuGet version or a PyPI name with an underscore matches
the component of the canonical URL. This scenario is tested by the test of the same name (a theory).

**WaiverEngine_ApplyOptions_NameOfSeveralComponents_Sbm4009WithCandidates**: A name that several components share is
SBM4009 with the candidates, whatever the letter case. This scenario is tested by the test of the same name.

**WaiverEngine_ApplyOptions_SameRuleTwice_Sbm4006UnlessIdentical**: A waiver that the component already records is
accepted again when it is identical, a different reason is SBM4006, and two waivers of one rule that name the same
component by its name and by its purl are SBM4006. This scenario is tested by
`WaiverEngine_ApplyOptions_SameRuleTwice_Sbm4006UnlessIdentical`.

**WaiverEngine_Supplied_OptionsAndDecorations_ResolvedAndNothingRecorded**: The waivers of the options and of the
decorations of a caller are resolved against a loaded model by the subject, a purl, a decoration id (the property
`sbommark:decorationId`), a name, and the model is left unchanged. This scenario is tested by the test of the same name.

**WaiverEngine_Supplied_DecorationReferenceNotResolvable_Errors**: A decoration id that the model does not carry and a
purl that no component has are SBM4005 with the decoration as the location. This scenario is tested by the test of the
same name.

**WaiverEngine_Supplied_SameRuleAndComponent_IdenticalFromTwoSourcesAcceptedOtherwiseSbm4006**: The same waiver from the
options and from a decoration is accepted once, and a different waiver for the same rule and component is SBM4006. This
scenario is tested by the test of the same name.

**WaiverEngine_Recorded_SuppliedOnesLeftOutOthersOrdered**: The waivers that a model records are listed ordered by
component and rule, and those for which the caller supplied the same rule and component are left out. This scenario is
tested by the test of the same name.

**WaiverEngine_AsOf_CreationTime_UtcDate**: A creation time of 22:00 at UTC-5 on 30 June is 1 July as a UTC date, and a
model without a timestamp gives no date. This scenario is tested by `WaiverEngine_AsOf_CreationTime_UtcDate`.

**WaiverConformance_CheckDetailed_WaivedComponent_LeavesTheFindingAndIsListedWaived**: A component that fails SBM7001
and has a waiver of it from the caller gives no finding for the rule, and the waived finding has the code, the severity,
the
component, the reason, the reviewer and the expiry. This scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_OneOfFiveWaived_FindingCountsTheOtherFour**: Five components fail a rule and one is
waived; the finding says `4 affected`, and a waiver without a reviewer and an expiry lists none. This scenario is tested
by the test of the same name.

**WaiverConformance_CheckDetailed_SeveralWaived_OrderedAndCheckReturnsTheActiveFindings**: The waived findings are
ordered by code and then by component name, and `Check` returns exactly the `Findings` of `CheckDetailed`. This
scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_ExpiredWaiver_FindingReturnsWithSbm7313**: A waiver that expired before the creation
date of the SBOM leaves the finding in place and gives one SBM7313 with the expiry date and the creation date. This
scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_UntilBoundary_InclusiveByUtcDate**: An SBOM created in the last second of the `until`
day is waived, the first second of the next day is expired, and a local offset does not move the boundary. This
scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_CreationTimeNotWallClock_Deterministic**: An SBOM created in the past keeps a waiver
whose date is long gone, an SBOM created in the far future expires a waiver that is far ahead of today, and the same
input always gives the same result. This scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_NoTimestamp_ExpiryFailsSafeAndNoExpiryHolds**: An SBOM without a timestamp expires a
waiver that has an `until` (with the message that the SBOM has no timestamp) and leaves a waiver without one valid. This
scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_WaiverWithoutFinding_Sbm7312**: A waiver for a rule that the component passes gives
one SBM7312 in the profile of the rule, naming the reviewer and the reason. This scenario is tested by the test of the
same name.

**WaiverConformance_CheckDetailed_Sbm7008Waived_LeavesTheFindingAndIsListedWaived**: A component that lists no
dependency and states no completeness is waived for SBM7008, the finding leaves the result, and the waived finding has
the severity of the rule. This scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_Sbm7008WaiverAndDependenciesComplete_StaleWhenTheRuleIsSatisfied**: A waiver for
SBM7008 holds for a component whose completeness is unknown and that lists nothing; it is SBM7312 (the only finding)
when the component states `dependencies-complete` true or false, or contains another component, because the rule is
then satisfied (after PR #100 such a component needs no waiver). This scenario is tested by the test of the same name (a
theory over four cases).

**WaiverConformance_CheckDetailed_RuleOfUnevaluatedProfile_NotConsidered**: A waiver of the CISA rule SBM7101 on a
component that has a hash gives nothing when only the NTIA profile is evaluated, and SBM7312 when the CISA profile is
evaluated. This scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_RecordedWaiver_ShownAndNotApplied**,
**WaiverConformance_Check_RecordedWaiver_ChangesNoFinding** and
**WaiverConformance_CheckDetailed_CallerWaiverAndRecordedWaiver_CallerWinsAndRecordListedOtherwise**: A component that
fails SBM7001 and records a waiver of it is listed in `RecordedWaivers` with its reason, reviewer and expiry, the
finding stays, nothing is waived, and there is no SBM7312 or SBM7313 (also for a record that has expired or matches no
finding); `Check` returns the same findings as for a model without the record; a waiver that the caller supplies for
the same rule and component applies and the record is not listed, and a record for another component is still listed.
These scenarios are tested by the tests of the same names.

**WaiverConformance_CheckDetailed_RecordedWaiverOfDocumentRule_ShownAndNotApplied**: A waiver for the document rule
SBM7006 that the subject records is shown and not applied: the finding stays, nothing is waived, and there is no
SBM7312. This scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_ComponentThatDoesNotShip_StaleUnlessIncluded**: A waiver on a build-only component is
SBM7312 that says the component is not evaluated, and with the strict option the component is evaluated and the waiver
holds. This scenario is tested by the test of the same name.

**WaiverConformance_CheckDetailed_UpstreamOnlyComponent_WaivedInTheUpstreamPass**: Of components that only an upstream
SBOM describes, a waived one is listed as waived and the SBM7308 finding counts the others. This scenario is tested by
the test of the same name.

**EmbeddedSbomMerger_Merge_UpstreamWaivers_NotImported**: A waiver that a dependency's own SBOM records is not in the
properties of the merged component. This scenario is tested by the test of the same name.
