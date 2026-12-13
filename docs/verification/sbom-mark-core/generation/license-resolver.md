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

#### Test Scenarios

**LicenseResolver_Resolve_Rules_DeclaredConcludedAndUnresolved**: Five nuspec texts are resolved: the expression
`MIT OR Apache-2.0` is declared as given; the URL `https://licenses.nuget.org/MIT` is declared as `MIT` with no
provenance; an unknown URL, an invalid expression and a nuspec without license are `NOASSERTION`; the diagnostics are
SBM1104 and SBM3004. This scenario is tested by `LicenseResolver_Resolve_Rules_DeclaredConcludedAndUnresolved`.

**LicenseResolver_LicenseRefId_DependsOnText**: Two texts for one package id give different identifiers, and the
identifier starts with `LicenseRef-sbommark-A.B-`. This scenario is tested by
`LicenseResolver_LicenseRefId_DependsOnText`.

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
