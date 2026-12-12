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
- The diagnostics of one run are exactly SBM1104 (invalid expression) and SBM3004 (unresolved).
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

**LicenseResolver_Resolve_UnresolvedWhenNotShipped_IsInformationSbm3045**: A nuspec with an unknown license URL and one
without license information are resolved for a component that does not ship: both are `NOASSERTION` and reported as
the information SBM3045; the same nuspec for a component that ships is the warning SBM3004. This scenario is tested by
the test of the same name (decision D50).

**LicenseResolver_Resolve_DotNetFoundationUrls_ConcludedMit**: The license URLs of the `dotnet/standard` and
`dotnet/runtime` repositories are concluded as MIT with the provenance of the table, and the shared Microsoft license
link is not resolved. This scenario is tested by the test of the same name (decision D48).
