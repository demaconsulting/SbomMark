### CycloneDxJsonModel

#### Verification Approach

`CycloneDxJsonModel` is verified with unit tests defined in `CycloneDxJsonModelTests.cs`. The tests serialize data
types built in the test with `CycloneDxJsonContext.Default.CdxBom` and compare the text with the expected JSON, and
deserialize small inline JSON documents and inspect the data types. The shared converter bases of the FormatShared unit
(`EnumeratedStringConverter` and `EnumeratedStringListConverter`) are exercised by these tests (see *FormatShared
Verification*). One test reads the
committed golden files under `Fixtures/Golden/Corpus` to check that every written JSON property is pinned by them. No
mocking or test doubles are required.

#### Test Environment

The golden files under `test/DemaConsulting.SbomMark.Tests/Fixtures/` are copied to the test output folder by the test
project (`CopyToOutputDirectory`), and the tests locate them with `TestSupport.Fixture`. No other setup is required.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A fully populated document is written with the CycloneDX property names in the specification order, `bomFormat`
  first, null members omitted, empty strings kept, and the timestamp as `yyyy-MM-ddTHH:mm:ssZ`.
- Non-ASCII and HTML-sensitive characters are escaped as upper-case `\uXXXX`.
- The legacy tools array and the tools object are read; tools of another shape are rejected.
- Enumerated values are read in any letter case and with a hyphen or an underscore (not for aggregates) as their
  specification spelling; other values and non-string values are rejected with a `JsonException`.
- Unknown members are kept with their raw JSON at every level and written back; counted sections are kept as raw JSON,
  and a JSON null reads as an absent section.
- Every JSON property that the types write appears in at least one golden file.

#### Test Scenarios

**CycloneDxJsonModel_Serialize_FullDocument_SpecificationNamesAndOrder**: A document that sets every written member of
the document, metadata, tools, component, license, hash, external reference, dependency and composition types is
serialized; the text equals the expected JSON exactly. This scenario is tested by
`CycloneDxJsonModel_Serialize_FullDocument_SpecificationNamesAndOrder`.

**CycloneDxJsonModel_Serialize_HostileText_DefaultEscaping**: A component name with `Café`, `+<>&'"\`, a control
character and an emoji is serialized; the text holds the upper-case `\uXXXX` escapes. This scenario is tested by
`CycloneDxJsonModel_Serialize_HostileText_DefaultEscaping`.

**CycloneDxJsonModel_Deserialize_ToolsArrayAndObject_BothRead**: A legacy tools array and a tools object are read; the
legacy tool keeps its vendor, name and version, the object gives its component and its raw service. This scenario is
tested by `CycloneDxJsonModel_Deserialize_ToolsArrayAndObject_BothRead`.

**CycloneDxJsonModel_Deserialize_ToolsString_ThrowsJsonException**: Tools given as a string are rejected with a
`JsonException`. This scenario is tested by `CycloneDxJsonModel_Deserialize_ToolsString_ThrowsJsonException`.

**CycloneDxJsonModel_Timestamp_OffsetReadAsUtcAndWrittenWithZ**: The timestamp `2025-01-02T03:04:05+02:00` reads as
the UTC time `01:04:05`, and a UTC time writes as `2025-01-02T01:04:05Z`. This scenario is tested by
`CycloneDxJsonModel_Timestamp_OffsetReadAsUtcAndWrittenWithZ`.

**CycloneDxJsonModel_Deserialize_EnumeratedValues_Canonicalized**: The values `PRE_BUILD`, `Operating_System`,
`Excluded`, `sha3_256`, `blake2B-256`, `ISSUE_TRACKER`, `Declared`, `CONCLUDED` and `INCOMPLETE_FIRST_PARTY_ONLY` read
as `pre-build`, `operating-system`, `excluded`, `SHA3-256`, `BLAKE2b-256`, `issue-tracker`, `declared`, `concluded` and
`incomplete_first_party_only`. This scenario is tested by
`CycloneDxJsonModel_Deserialize_EnumeratedValues_Canonicalized`.

**CycloneDxJsonModel_Deserialize_InvalidEnumeratedValue_ThrowsJsonException**: The component type `gadget` and the
number `3`, the scope `sometimes`, the algorithm `SHA-999`, the reference type `homepage`, the acknowledgement
`assumed`, the hyphenated aggregate `incomplete-first-party-only` and the phase `never` are each rejected with a
`JsonException`. This scenario is tested by `CycloneDxJsonModel_Deserialize_InvalidEnumeratedValue_ThrowsJsonException`.

**CycloneDxJsonModel_Deserialize_UnknownMembers_KeptWithRawJson**: Unknown members at the top level, in the metadata,
in a nested component (`mime-type`) and in a hash are kept with their raw JSON, and the nested component writes its
kept member back. This scenario is tested by `CycloneDxJsonModel_Deserialize_UnknownMembers_KeptWithRawJson`.

**CycloneDxJsonModel_Deserialize_CountedSections_KeptAsRawJson**: Services with a non-object element, declarations, a
signature, a SWID tag and data entries are kept as raw JSON. This scenario is tested by
`CycloneDxJsonModel_Deserialize_CountedSections_KeptAsRawJson`.

**CycloneDxJsonModel_Deserialize_NullSections_Absent**: Null services, declarations and SWID tag read as absent. This
scenario is tested by `CycloneDxJsonModel_Deserialize_NullSections_Absent`.

**CycloneDxJsonModel_WrittenProperties_AllPinnedByGoldenFiles**: The JSON property names of every type reachable from
`CdxBom` (without the members that only the reader uses) each appear in at least one CycloneDX golden file. This
scenario is tested by `CycloneDxJsonModel_WrittenProperties_AllPinnedByGoldenFiles`.
