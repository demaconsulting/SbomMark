### LicenseResolver

#### Verification Approach

`LicenseResolver` is verified with unit tests in `Generation/LicenseResolverTests.cs`, and its version-range helper
`ReviewedVersionRange` with unit tests in `Generation/ReviewedVersionRangeTests.cs`. The tests parse nuspec text with
the real `NuspecInfo`, call the resolver with a real `SbomModel` and `DiagnosticList`, and pass a stub for the license
file reader. The stub is the only test double: it stands for the package folder, which the system and subsystem tests
cover with real files.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- An expression and a `licenses.nuget.org` URL are declared; an unknown URL, an invalid expression and a missing license
  are `NOASSERTION`.
- The diagnostics of one run are exactly SBM1104 (invalid expression) and SBM3004 (unresolved); with reporting off an
  unresolved license is only flagged, and the deferred report gives SBM3004 or SBM3045 by the scope in the model.
- Different license texts get different identifiers.
- A reviewed conclusion is applied to the NuGet components of its package id and version or version range (not the
  subject; a bare version is exactly that version), with the
  review provenance and the one-line reason, over a URL table or declared-copy conclusion and also when it differs from
  the declared license; the most specific conclusion (exact version, range, none) wins; a stale one is SBM3046 (for a
  range "outside the reviewed version range"), an unused one SBM3047, and every invalid one (also an invalid or
  overlapping range and an invalid declared license) is an SBM3048 error.
- A conclusion with a declared license is applied only to a component whose declared license is the same expression
  (letter case, white space and redundant parentheses ignored, operand order not), records it as
  `sbommark:licenseReviewedDeclared`, and otherwise is one SBM3049 warning per component with the two licenses.
- Versions compare as NuGet versions: 1.0 equals 1.0.0, a pre-release is before its release, and the syntax of a range
  is strict.

#### Test Scenarios

**LicenseResolver_Resolve_Rules_DeclaredConcludedAndUnresolved**: Five nuspec texts are resolved: the expression
`MIT OR Apache-2.0` is declared as given; the URL `https://licenses.nuget.org/MIT` is declared as `MIT` with no
provenance; an unknown URL, an invalid expression and a nuspec without license are `NOASSERTION`; the diagnostics are
SBM1104 and SBM3004. This scenario is tested by `LicenseResolver_Resolve_Rules_DeclaredConcludedAndUnresolved`.

**LicenseResolver_LicenseRefId_DependsOnText**: Two texts for one package id give different identifiers, and the
identifier starts with `LicenseRef-sbommark-A.B-`. This scenario is tested by
`LicenseResolver_LicenseRefId_DependsOnText`.

**LicenseResolver_ApplyConclusions_Match_SetsConcludedWithReviewProvenanceAndReason**: A model with two packages gets a
conclusion for one of them, whose reason holds extra white space and a line break; that package has the concluded
license `MIT`, the provenance `Reviewed` and the reason on one line, the other package is untouched, and there is no
warning. This scenario is tested by the test of the same name (decision D54).

**LicenseResolver_ApplyConclusions_ControlCharactersAndBreaks_ReasonOnOneLine**: A theory over reasons with LF, CR, runs
of line breaks, tabs, control characters, the next line character and Unicode line and paragraph separators: each
becomes a reason on one line with single spaces and no padding. This scenario is tested by the test of the same name
(decision D54).

**LicenseResolver_ApplyConclusions_IdCaseInsensitive_Applied**,
**LicenseResolver_ApplyConclusions_VersionMatches_Applied** and
**LicenseResolver_ApplyConclusions_VersionlessItem_CoversEveryResolvedVersion**: The package id `EXAMPLE.library`
matches `Example.Library`; the version `2.1.0.0` matches the resolved `2.1.0` as a NuGet version; a conclusion without a
version covers both resolved versions of a package, and a conclusion with a version replaces it for that version only.
These scenarios are tested by the tests of the same names.

**LicenseResolver_ApplyConclusions_VersionMismatch_NotAppliedWarnsSbm3046** and
**LicenseResolver_ApplyConclusions_UnusedPackage_WarnsSbm3047**: A version that the graph does not resolve is one
SBM3046 warning that names the package, the version and the resolved versions, and the component stays without a
conclusion; a package that is not in the model is one SBM3047 warning. These scenarios are tested by the tests of the
same names.

**LicenseResolver_ApplyConclusions_DiffersFromDeclared_StillApplied** and
**LicenseResolver_ApplyConclusions_OverridesUrlTableAndDeclaredCopy**: A conclusion of `MIT` for a package declared as
`Apache-2.0` is applied and leaves the declared license; it replaces a conclusion with the provenance `UrlTable` and one
with `DeclaredCopy`. These scenarios are tested by the tests of the same names.

**LicenseResolver_ApplyConclusions_SubjectIsNeverConcluded**,
**LicenseResolver_ApplyConclusions_NonNuGetComponent_NotMatched** and
**LicenseResolver_ApplyConclusions_NoItems_ModelUnchanged**: A subject that is a NuGet package named like the conclusion
is not changed (the conclusion is unused); a component with a `pkg:github` purl is not matched by name; no conclusion
leaves the revision digest of the model as it was. These scenarios are tested by the tests of the same names.

**LicenseResolver_ApplyConclusions_ChangesRevisionDigest**: Applying a conclusion, and then another reason, each change
the revision digest of the model, so that a signed document is detected as modified. This scenario is tested by the test
of the same name.

**LicenseResolver_ValidateConclusions_ValidItems_Accepted**: Null, an empty list, a compound expression, and the same id
at several versions and with and without a version pass. This scenario is tested by the test of the same name.

**LicenseResolver_ValidateConclusions_Invalid_ThrowsSbm3048**: A theory over a license that is not an expression,
`NOASSERTION`, a missing license, a missing reason or one of white space and control characters only, a `LicenseRef-`
(alone and inside an expression), a missing package id and a version that is not a package version: each is one SBM3048
error whose message names the problem. This scenario is tested by the test of the same name.

**LicenseResolver_ValidateConclusions_DuplicateIdAndVersion_ThrowsSbm3048** and
**LicenseResolver_ValidateConclusions_SeveralInvalid_OneErrorEach**: The same id and version twice (also in another
letter case and with `2.1.0.0` for `2.1.0`) is SBM3048; several invalid conclusions are one exception that holds one
error for each of them, in order. These scenarios are tested by the tests of the same names.

**ReviewedVersionRange_TryParse_ValidRange_ContainsExactlyTheNamedVersions**: A theory over the NuGet notations
`[1.0.0, 2.0.0)` (also without spaces and with padding), `(1.0.0, 2.0.0]`, `(1.0.0, 2.0.0)`, `[1.0,)`, `(1.0,)`,
`(,2.0]`, `(,2.0)`, `[1.2.3]` and `[1.2.3, 1.2.3]`: each parses, and the versions that are inside it and outside it are
as the bounds say, with 1.0 inside `[1.0.0, 2.0.0)` and 2.0 outside it. This scenario is tested by the test of the same
name (decision D55).

**ReviewedVersionRange_TryParse_BareVersion_IsExactlyThatVersion** and
**ReviewedVersionRange_Contains_ShortAndLongSpellings_AreTheSameVersion**: The bare version `1.2.3` is exact and bare,
contains `1.2.3`, `1.2.3.0` and `1.2.3+metadata`, and contains neither `1.2.4` nor `2.0.0` (so it is not the NuGet
"minimum" reading); its canonical text is `[1.2.3]`; `1.0`, `[1.0.0.0]` and the bound `1.0` are all the version 1.0.0.
These scenarios are tested by the tests of the same names.

**ReviewedVersionRange_Contains_PreReleases_AreOrderedAsNuGetOrdersThem**: `[1.0.0, 2.0.0)` does not contain
`1.0.0-beta` and contains `1.0.1-beta` and `2.0.0-beta`; `[1.0.0, 2.0.0-0)` contains none of the pre-releases of 2.0.0;
`[1.0.0-beta, 2.0.0)` contains `1.0.0-beta`, `1.0.0-BETA.2` and `1.0.0-rc.1`, and neither `1.0.0-alpha` nor `1.0.0-1`.
This scenario is tested by the test of the same name.

**ReviewedVersionRange_Contains_NotAVersion_IsNeverInside**, **ReviewedVersionRange_TryParse_Null_ReturnsFalse** and
**ReviewedVersionRange_TryParse_InvalidSyntax_ReturnsFalseWithReason**: A component version that is null, empty or
`latest` is never inside a range; a null version, and a theory over 54 invalid texts (empty, unbalanced or misplaced
brackets, a single version in round brackets, `(,)` and `[,]`, an inclusive bracket next to a missing bound, an inverted
or empty range, more than two bounds, a floating `*`, words, white space or a comma in a bare version, five numeric
parts, and malformed labels or metadata such as `1.0.0+`, `1.0.0+build+foo`, `1.0.0-foo?`, `1.0.0-`, `1.0.0-a..b` and
the leading zero of `1.0.0-01`) fail with a reason and no range.
**ReviewedVersionRange_TryParse_ValidLabelsAndMetadata_AcceptedAndHugeNumbersOrdered**: build metadata (also with a
leading zero) is accepted and ignored, `0` and hyphens are valid label identifiers, and in
`[1.0.0-99999999999999999999999, 1.0.0-100000000000000000000000]` the numeric labels beyond 64 bits are ordered as
numbers. These scenarios are tested by the tests of the same names.

**ReviewedVersionRange_ToString_Spellings_HaveOneCanonicalText**, **ReviewedVersionRange_IsExact_OnlyForOneVersion** and
**ReviewedVersionRange_Overlaps_Ranges_ReportsSharedVersions**: Two spellings of one range have one canonical text; only
a bare version, `[v]` and two equal inclusive bounds are exact; two ranges overlap when they share a version (also when
open ended and when they share an included bound) and do not when they only touch at a bound that one of them excludes,
in both orders. These scenarios are tested by the tests of the same names.

**LicenseResolver_ApplyConclusions_VersionRange_AppliesToVersionsInsideOnly**,
**LicenseResolver_ApplyConclusions_VersionRange_OutsideRange_WarnsSbm3046WithRangeMessage** and
**LicenseResolver_ApplyConclusions_BareVersion_IsExactAndNotMinimum**: `[18.0.0, 19.0.0)` concludes 18.0.1 and 18.5.0
and leaves 19.0.0 alone; a package that is only at 19.0.1 is one SBM3046 warning that names the range, the resolved
version and "outside the reviewed version range"; a bare `2.1.0` concludes 2.1.0 and not 2.2.0, and a bare `2.0.0` for a
package at 2.1.0 is SBM3046 without the range wording. These scenarios are tested by the tests of the same names
(decision D55).

**LicenseResolver_ApplyConclusions_VersionRange_NuGetNormalizationAndPreReleaseOrder** and
**LicenseResolver_ApplyConclusions_ExactOverRangeOverVersionless_MostSpecificWins**: `[1.0, 2.0)` contains 1.0.0 and
2.0.0-beta and not 1.0.0-beta; an exact version, a range and a conclusion without a version, listed from the most to the
least specific, conclude 1.5.0, 1.6.0 and 2.5.0 respectively, each with its own license and reason. These scenarios are
tested by the tests of the same names.

**LicenseResolver_ApplyConclusions_DeclaredEquivalent_AppliesAndRecordsCanonicalDeclared**: A package that declares
`Apache-2.0 OR MIT` is concluded by a conclusion whose declared license is `apache-2.0 or mit`, the same with tabs and
line breaks, in parentheses, in doubled parentheses and with a parenthesized operand, and the property
`sbommark:licenseReviewedDeclared` is the canonical `Apache-2.0 OR MIT` in each case. This scenario is tested by the
test of the same name (decision D55).

**LicenseResolver_ApplyConclusions_DeclaredDiffers_WarnsSbm3049AndDoesNotApply**: A theory over eight pairs of the
declared license of the package and the reviewed one (another license, a compound against a single, an or-later form, an
exception, another operator, the same operands in another order, and another precedence): each is one SBM3049 warning
"declared license changed since review: was X, now Y" with the canonical licenses, the component is not concluded and
has neither the reason nor the reviewed declared property. This scenario is tested by the test of the same name.

**LicenseResolver_ApplyConclusions_NoDeclaredExpression_WarnsSbm3049**: A package whose declared license is
`NOASSERTION`, and one whose declared license is `NONE`, are not concluded by a conclusion with the declared license
`MIT`; each is an SBM3049 warning that says what the package declares now. This scenario is tested by the test of the
same name.

**LicenseResolver_ApplyConclusions_DeclaredIndependentOfLicense_AppliesBoth**: A package that declares `Apache-2.0` is
concluded as `Apache-2.0 AND BSD-3-Clause` by a conclusion with the declared license `Apache-2.0`; the declared license
of the component is unchanged, and the reviewed declared license and the reason are recorded. This scenario is tested by
the test of the same name.

**LicenseResolver_ApplyConclusions_RangeWithDeclared_SkipsOnlyTheRelicensedVersion** and
**LicenseResolver_ApplyConclusions_WithoutDeclared_NoGuardAndNoReviewedDeclaredProperty**: In a range of two versions
one of which declares another license, one is concluded and the other is one SBM3049 warning, and there is no SBM3046; a
conclusion without a declared license (or with white space) applies whatever the package declares, records no reviewed
declared property, and removes the one that a less specific conclusion of a range had set. These scenarios are tested by
the tests of the same names.

**LicenseResolver_ApplyConclusions_ReviewedDeclared_ChangesRevisionDigest**: Adding the reviewed declared license to an
applied conclusion changes the revision digest of the model. This scenario is tested by the test of the same name.

**LicenseResolver_ApplyConclusions_WinnerFailsGuard_NoFallbackToLessSpecific** and
**LicenseResolver_ApplyConclusions_ExactFailsGuard_BlocksRangeAndVersionless_OthersFallBack**: With an item for every
version, a range item whose declared license (`MIT`) the package at 2.1.0 (`Apache-2.0`) does not declare, and an exact
item for 3.0.0: 2.1.0 is decided by the range, so it is one SBM3049 warning and has no conclusion, no reason and no
reviewed declared property (it does not fall back to the item for every version), while 3.0.0 is concluded by the exact
item that does not match 2.1.0. With an exact item for 1.5.0 whose guard fails, 1.5.0 gets nothing and 1.6.0, which that
item does not match, is concluded by the range that matches it. These scenarios are tested by the tests of the same
names.

**LicenseResolver_ValidateConclusions_RangesAndDeclared_Accepted**,
**LicenseResolver_ValidateConclusions_InvalidVersionRangeOrDeclared_ThrowsSbm3048**,
**LicenseResolver_ValidateConclusions_SameRangeTwice_ThrowsSbm3048** and
**LicenseResolver_ValidateConclusions_OverlappingRanges_ThrowsSbm3048**: Ranges that do not share a version (also
touching ones, and an exact version inside a range), a declared license (also a `LicenseRef-` and white space) pass; an
invalid range, a declared license that is not an expression (`NOASSERTION`, `NONE`, words, an incomplete expression) is
one SBM3048 error that names the package and the problem; two spellings of one range, or of one exact version, are a
duplicate; two ranges that share a version (also open-ended ones) are SBM3048 and the message names both. These
scenarios are tested by the tests of the same names (decision D55).

**LicenseResolver_ValidateConclusions_EquivalentPreReleaseSpellings_ThrowsSbm3048**: `[1.0.0-beta]` and `[1.0.0-BETA]`,
`1.0.0-Beta.1` and `[1.0.0-beta.1]`, and `[1.0.0-Alpha, 2.0.0-RC.1)` and `[1.0.0-alpha, 2.0.0-rc.1)` are each one
duplicate (SBM3048, "listed twice"), while `[1.0.0-beta]` and `[1.0.0-beta.2]` pass. This scenario is tested by the test
of the same name.

The concluded licenses (the curated URL table and the opt-in copy) and the license file are proven through the
generator by `GenerationSubsystem_OpensourceOrgUrl_ConcludedNotDeclared`,
`GenerationSubsystem_ConcludedLicense_OnlyWithBasis`, `GenerationSubsystem_LicenseFile_TextFromPackageFolder` and
`GenerationSubsystem_LicenseFileMissing_WarnsSbm3015` (see *Generation Verification*).

**LicenseResolver_Resolve_Unresolved_FlaggedAndReportedOnlyWhenAsked**: An unknown license URL and a nuspec without
license information are resolved: both are `NOASSERTION` and flagged `Unresolved`, a nuspec with a license is not. With
reporting on, the three occurrences are one SBM3004 warning that counts two (the diagnostics aggregate by code); with
reporting off the diagnostics stay empty. This scenario is tested by the test of the same name (decision D50).

**LicenseResolver_ReportUnresolved_ScopeOfRelationshipsDecidesSeverity**: Unresolved licenses of a build-only, a
development, a mixed (build and runtime), a contained and an unrelated component: the first two are the information
SBM3045, the other three the warning SBM3004. This scenario is tested by the test of the same name (decision D50).

**DecorationGeneration_Generate_UnresolvedLicense_SeverityFollowsDecoratedScope**: Two build-only packages whose nuspec
names only the shared Microsoft license link are SBM3045 information and no warning; a decoration that promotes one to
the runtime scope makes that one the warning SBM3004 and leaves the other information. This scenario is tested by the
test of the same name in `Decoration/DecorationGenerationTests.cs`.

**LicenseResolver_ReportUnresolved_LicenseFromDecoration_IsResolved**: After the decoration, a component with a declared
license expression, one with a concluded license expression, and one that the decoration removed are not reported,
while the one that is still unresolved is the warning SBM3004. This scenario is tested by the test of the same name
(decision D51).

**LicenseResolver_ReportUnresolved_SamePackageTwice_IsReportedOnce**: Two components of one package id and one
component that is recorded twice are one finding of the warning SBM3004, so the message counts two occurrences for two
distinct packages. This scenario is tested by the test of the same name (decision D53).

**GenerationSubsystem_FileLicense_RecordedInBothFormats**: A file-type NuGet license of a build-only package is the
`LicenseRef` of SPDX and, in CycloneDX, a license object of the same name with the license text attached. This scenario
is tested by the test of the same name in `Generation/GenerationSubsystemTests.cs` (decision D53).

**DecorationGeneration_Generate_SubjectLicenseFromDecoration_ResolvesSbm3004**: A package without a license gives one
SBM3004 for the subject and the warning SBM3010; a decoration override that states the license gives neither, and one
that states only the concluded license resolves SBM3004 and leaves SBM3010. This scenario is tested by the test of the
same name in `Decoration/DecorationGenerationTests.cs` (decision D51).

**LicenseResolver_Resolve_DotNetFoundationUrls_ConcludedMit**: The license URLs of the `dotnet/standard` and
`dotnet/runtime` repositories are concluded as MIT with the provenance of the table, and the shared Microsoft license
link is not resolved. This scenario is tested by the test of the same name (decision D48).
