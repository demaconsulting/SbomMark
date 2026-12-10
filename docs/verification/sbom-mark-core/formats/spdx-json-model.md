### SpdxJsonModel

#### Verification Approach

`SpdxJsonModel` is verified with unit tests defined in `SpdxJsonModelTests.cs`. The tests serialize data types built in
the test with `SpdxJsonContext.Default.SpdxJsonDocument` and compare the text with the expected JSON, and deserialize
small inline JSON documents and inspect the data types. One test reads the committed golden files under
`Fixtures/Golden/Corpus` to check that every written JSON property is pinned by them. No mocking or test doubles are
required.

#### Test Environment

The golden files under `test/DemaConsulting.SbomMark.Tests/Fixtures/` are copied to the test output folder by the test
project (`CopyToOutputDirectory`), and the tests locate them with `TestSupport.Fixture`. No other setup is required.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A fully populated document is written with the SPDX property names in the fixed order, null members omitted, empty
  strings kept, and the creation time as `yyyy-MM-ddTHH:mm:ssZ`; non-ASCII and HTML-sensitive characters are escaped as
  upper-case `\uXXXX`.
- The creation time reads as ISO 8601 with an offset, and a missing creation time reads as the default value.
- Enumerated values are read in any letter case (checksum algorithms and reference categories also with a hyphen or an
  underscore) as their specification spelling; other values, integers and a file type list that is not an array are
  rejected with a `JsonException`.
- Unknown members, including the deprecated SPDX 2.2 members, are kept with their raw JSON; counted sections are kept as
  raw JSON whatever their content.
- Every JSON property that the types write appears in at least one golden file.

#### Test Scenarios

**SpdxJsonModel_Serialize_FullDocument_SpecificationNamesAndOrder**: A document that sets every written member of the
document, creation information, extracted license, package, checksum, external reference, verification code, file and
relationship types is serialized; the text equals the expected JSON exactly. This scenario is tested by
`SpdxJsonModel_Serialize_FullDocument_SpecificationNamesAndOrder`.

**SpdxJsonModel_Serialize_HostileText_DefaultEscaping**: A package name with CJK text, `+<>&'"\` and a line separator is
serialized; the text holds the upper-case `\uXXXX` escapes. This scenario is tested by
`SpdxJsonModel_Serialize_HostileText_DefaultEscaping`.

**SpdxJsonModel_Created_IsoReadAndMissingDefault**: The creation times `2025-01-02T03:04:05Z` and
`2025-01-02T03:04:05+02:00` read as the UTC times `03:04:05` and `01:04:05`, and a missing creation time reads as the
default value. This scenario is tested by `SpdxJsonModel_Created_IsoReadAndMissingDefault`.

**SpdxJsonModel_Deserialize_EnumeratedValues_Canonicalized**: The values `operating_system`, `sha3_256`, `Blake2B-512`,
`sha1`, `PACKAGE_MANAGER`, `persistent-id`, `binary`, `Source` and `depends_on` read as `OPERATING_SYSTEM`,
`SHA3-256`, `BLAKE2b-512`, `SHA1`, `PACKAGE-MANAGER`, `PERSISTENT-ID`, `BINARY`, `SOURCE` and `DEPENDS_ON`. This
scenario is tested by `SpdxJsonModel_Deserialize_EnumeratedValues_Canonicalized`.

**SpdxJsonModel_Deserialize_InvalidEnumeratedValue_ThrowsJsonException**: The purpose `GADGET`, the algorithm `SHA999`,
the category `ELSEWHERE`, the file type `HOLOGRAM`, a file type list given as a string, the hyphenated relationship type
`DEPENDS-ON` and the integer relationship type `27` are each rejected with a `JsonException`. This scenario is tested by
`SpdxJsonModel_Deserialize_InvalidEnumeratedValue_ThrowsJsonException`.

**SpdxJsonModel_Deserialize_UnknownMembers_KeptWithRawJson**: An unknown member at the top level and in a package, and
the deprecated `artifactOfs` and `fileDependencies` of a file, are kept with their raw JSON. This scenario is tested by
`SpdxJsonModel_Deserialize_UnknownMembers_KeptWithRawJson`.

**SpdxJsonModel_Deserialize_CountedSections_KeptAsRawJson**: Annotations with an invalid date, reviews, snippets, and a
built date and a numeric release date are kept as raw JSON. This scenario is tested by
`SpdxJsonModel_Deserialize_CountedSections_KeptAsRawJson`.

**SpdxJsonModel_WrittenProperties_AllPinnedByGoldenFiles**: The JSON property names of every type reachable from
`SpdxJsonDocument` (without the members that only the reader uses) each appear in at least one SPDX golden file. This
scenario is tested by `SpdxJsonModel_WrittenProperties_AllPinnedByGoldenFiles`.
