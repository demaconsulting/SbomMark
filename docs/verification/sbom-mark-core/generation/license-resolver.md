### LicenseResolver

#### Verification Approach

`LicenseResolver` is verified with unit tests in `Generation/LicenseResolverTests.cs`. The tests parse nuspec text with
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
- A reviewed conclusion is applied to the NuGet components of its package id and version (not the subject), with the
  review provenance and the one-line reason, over a URL table or declared-copy conclusion and also when it differs from
  the declared license; a stale one is SBM3046, an unused one SBM3047, and every invalid one is an SBM3048 error.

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
