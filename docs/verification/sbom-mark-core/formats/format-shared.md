### FormatShared

#### Verification Approach

`FormatShared` is verified with unit tests in `Formats/FormatSharedTests.cs`, which call `FormatText`, `KeyAllocator`,
`SpdxRelationshipTypes` and `BagJson` directly with small inputs and the real Model types. The property names and the
enumerated string converters are exercised where they are used, so they are verified through the tests of the units that
use them: the writer and reader round trips for `PropertyNames`, and the format model tests for the converters. Nothing
is mocked.

#### Test Environment

N/A - standard test environment. The tests use no file system.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Every license provenance round trips through its text, and an unknown text parses to nothing.
- The supplier sources inferred, embedded SBOM and decoration round trip through the text of
  `sbommark:supplierSource`; the other sources are not written and an unknown text is declared (decision D65).
- An empty loaded license is NOASSERTION without a finding, a valid expression is parsed, and an invalid expression is
  NOASSERTION with SBM1104.
- A loaded time is a UTC timestamp in whole seconds.
- Unmapped data is reported once per category with the code of the category, and a same-family save reports only the
  unrestored categories.
- A repeated reference is renamed deterministically and reported as SBM1102, and a reference resolves to its first
  element.
- The relationship types map onto the kind, scope and direction of decision D6, and a source type describes an edge only
  when it maps onto the same kind and scope.
- Enumerated values are read as their specification spelling in any letter case, and an unknown value is rejected.
- `WaiverAnnotations` (decision D82) is verified through the SPDX reader and writer: the waiver annotations of a package
  are written and read back exactly, a foreign annotation is left alone, and an annotation that is not in the written
  form is not read as a waiver.

#### Test Scenarios

**WaiverRoundTrip_Spdx_WaiversAreReviewAnnotationsOfThePackage** and
**WaiverRoundTrip_Spdx_ForeignAnnotationNextToWaiver_ReadKeptAndNotDuplicated**: `WaiverAnnotations.Append` writes the
annotations and `WaiverAnnotations.Extract` reads them back without touching a foreign annotation. These scenarios are
tested by the tests of the same names (in `Formats/WaiverRoundTripTests.cs`; the helper has no tests of its own).

**FormatShared_FormatText_Provenance_RoundTripsEveryValue**: Every provenance gives a text that parses back to the same
provenance, `UrlTable` gives `url-table`, and an unknown or missing text parses to nothing. This scenario is tested by
`FormatShared_FormatText_Provenance_RoundTripsEveryValue`.

**FormatShared_FormatText_SupplierSource_WrittenSourcesRoundTrip**: `Inferred`, `EmbeddedSbom` and `Decorated` give
`inferred`, `embedded-sbom` and `decoration` and parse back to the same source, `Declared` and `Caller` give no text,
and an unknown or missing text parses as `Declared`. This scenario is tested by
`FormatShared_FormatText_SupplierSource_WrittenSourcesRoundTrip`.

**FormatShared_FormatText_ReadLicense_EmptyValidAndInvalid_ParsesOrReports**: A blank license is NOASSERTION, `MIT` is
parsed, and an invalid expression is NOASSERTION with exactly one SBM1104. This scenario is tested by
`FormatShared_FormatText_ReadLicense_EmptyValidAndInvalid_ParsesOrReports`.

**FormatShared_FormatText_WholeSeconds_DropsFractionAndTakesUnspecifiedAsUtc**: A time of unspecified kind with a
fraction of a second becomes the UTC timestamp without the fraction. This scenario is tested by
`FormatShared_FormatText_WholeSeconds_DropsFractionAndTakesUnspecifiedAsUtc`.

**FormatShared_FormatText_ReportUnmapped_ByCategoryAndFamily_ReportsOnlyUnrestored**: A model with three unmapped
categories reports SBM2001, SBM2006 and SBM2009 for the other family, and only SBM2006 for the unrestored category in
the same family. This scenario is tested by
`FormatShared_FormatText_ReportUnmapped_ByCategoryAndFamily_ReportsOnlyUnrestored`.

**FormatShared_KeyAllocator_DuplicateReference_RenamedReportedAndResolvesToFirst**: A repeated reference gets the next
numbered key and one SBM1102, an element without a reference gets the fallback key, and a reference resolves to the key
of its first element. This scenario is tested by
`FormatShared_KeyAllocator_DuplicateReference_RenamedReportedAndResolvesToFirst`.

**FormatShared_SpdxRelationshipTypes_MapDefaultAndDescribes_FollowDecisionD6**: `DEPENDS_ON`, a reversed runtime type, a
development type and an unknown type map as designed, the default types are derived from the kind and scope, and a
source type describes an edge only for the same kind and scope. This scenario is tested by
`FormatShared_SpdxRelationshipTypes_MapDefaultAndDescribes_FollowDecisionD6`.

**FormatShared_BagJson_StringsStripAndMerge_RoundTripAndCount**: A string and an array of strings round trip, members
are stripped from an array of objects and counted, and a bag member is merged into the extension data as a parsed value.
This scenario is tested by `FormatShared_BagJson_StringsStripAndMerge_RoundTripAndCount`.

**Property names and enumerated values (through the units that use them)**: The BSI taxonomy literals and the SbomMark
properties are written and restored, and enumerated values are canonicalized or rejected. These scenarios are tested by
`FormatsSubsystem_WriteCycloneDx_BsiProperties_TaxonomyLiterals`,
`CycloneDxReader_Read_BsiAndSbomMarkProperties_RestoreFields`,
`CycloneDxJsonModel_Deserialize_EnumeratedValues_Canonicalized`,
`CycloneDxJsonModel_Deserialize_InvalidEnumeratedValue_ThrowsJsonException`,
`SpdxJsonModel_Deserialize_EnumeratedValues_Canonicalized` and
`SpdxJsonModel_Deserialize_InvalidEnumeratedValue_ThrowsJsonException`.

**FormatShared_FormatText_Provenance_RoundTripsEveryValue** (extended by decision D54): every `LicenseProvenance` value
converts to its text and back, `Reviewed` is `review`, and an unknown text and null parse to nothing. This scenario is
tested by the test of the same name.
