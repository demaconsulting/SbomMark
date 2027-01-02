### SbomDiagnostic

#### Verification Approach

The `SbomDiagnostic` unit is verified with unit tests defined in `SbomDiagnosticTests.cs`, which cover
`SbomDiagnostic`, `SbomException`, the internal `DiagnosticCatalog` and the internal `DiagnosticList`. The tests call
the internal catalog and list directly (the test project has access to the internals), iterate every catalog code, and
compare the created diagnostics and messages with the documented formats. No mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Every catalog code has the form `SBM` plus four digits, its fixed severity, a message ending with the detail, and
  the given location; SBM1004 and SBM9001 are errors, SBM1103 is information and SBM2006 is a warning; an unknown code
  is rejected with `ArgumentException`.
- Repeated findings are aggregated into one diagnostic per code and subject, with the count and at most five examples,
  ordered by code.
- `SbomException` exposes its diagnostics and uses the formatted first diagnostic as its message; the standard
  constructors create an exception without diagnostics.
- `ToString` gives `CODE: message`, followed by the location in parentheses when there is one.
- A conformance finding carries the clause of its rule, and any other diagnostic has none.
- SBM7312 and SBM7313 are warnings with the titles that name a stale and an expired waiver (decision D82).
- SBM1108 is a load warning that names conflicting recorded waivers (decision D82).

#### Test Scenarios

**SbomDiagnostic_Catalog_UpstreamAndDeliveryCodes_HaveFixedSeverities**: Besides the upstream and delivery codes,
SBM7312 and SBM7313 are warnings whose titles say `stale` and `expired`. This scenario is tested by the test of the same
name.

**SbomDiagnostic_Catalog_EveryCode_FormattedWithFixedSeverity**: A diagnostic with the detail `detail` and the location
`location` is created for every catalog code; each code matches `^SBM[0-9]{4}$`, has the catalog severity, has a
message ending with `: detail` and has the location `location`. SBM1004 and SBM9001 are errors, SBM1103 is
information and SBM2006 is a warning, and the unknown code `SBM0000` throws `ArgumentException`. This scenario is
tested by `SbomDiagnostic_Catalog_EveryCode_FormattedWithFixedSeverity`.

**SbomDiagnostic_List_RepeatedFinding_AggregatedWithCountAndExamples**: Seven SBM2015 findings with the examples
`file1` to `file7` and three SBM2006 occurrences with the subject `services` are added to a list; the result is SBM2006
then SBM2015, the first message contains `services (3 occurrence(s))`, and the second ends with
`7 occurrence(s), for example file1, file2, file3, file4, file5`. This scenario is tested by
`SbomDiagnostic_List_RepeatedFinding_AggregatedWithCountAndExamples`.

**SbomException_Diagnostics_Constructed_ExposesDiagnosticsAndMessage**: The catalog exception of SBM1001 is created,
along with exceptions from the three standard constructors; the catalog exception has the single diagnostic SBM1001
and its message equals the diagnostic's `ToString`, the standard constructors give no diagnostics, and the message
constructor keeps its message. This scenario is tested by
`SbomException_Diagnostics_Constructed_ExposesDiagnosticsAndMessage`.

**SbomDiagnostic_ToString_WithLocation_IncludesCodeMessageAndLocation**: SBM1101 diagnostics are formatted with the
detail `ref` and the location `file.json`, and without a detail or location; the results are
`SBM1101: Dangling references were dropped: ref (file.json)` and `SBM1101: Dangling references were dropped.`. This
scenario is tested by `SbomDiagnostic_ToString_WithLocation_IncludesCodeMessageAndLocation`.

**SbomDiagnostic_Clause_ConformanceFinding_CarriesClause**: An SBM7207 diagnostic is created with the clause
`BSI TR-03183-2 v2.1.0, 5.2.2`; it carries the clause and the warning severity, its `ToString` is
`SBM7207: Components have no distribution (concluded) license: 1 affected (A)`, and an SBM1101 diagnostic has no clause.
This scenario is tested by `SbomDiagnostic_Clause_ConformanceFinding_CarriesClause`.

**SbomDiagnostic_Catalog_UpstreamAndDeliveryCodes_HaveFixedSeverities**: SBM3050 and SBM7310 are information, SBM7308 is
a warning and SBM7309 an error (decision D69), SBM3031 is information, and its title says that it counts the components
that the root of the SBOM does not reach. This scenario is tested by
`SbomDiagnostic_Catalog_UpstreamAndDeliveryCodes_HaveFixedSeverities`.
