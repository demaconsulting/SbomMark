### SpdxLicenseList

#### Verification Approach

`SpdxLicenseList` is verified with unit tests defined in `SpdxLicenseListTests.cs`. The tests call the static lookup
members directly against the real embedded data file, so they also confirm that the resource is embedded and parses;
no mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- License and exception lookups ignore letter case and return the canonical spelling.
- Identifiers that are not on the list, and license identifiers looked up as exceptions, are not found.
- The deprecated flag of a deprecated identifier is reported.
- The list version and the number of license and exception identifiers match the embedded data file.
- Every identifier that real packages are known to declare is on the list, including `WordNet`, so that none of them
  is rejected with SBM3048 or SBM4009.
- The identifiers of the embedded list equal the license enumeration of the vendored official CycloneDX schema.

#### Test Scenarios

**SpdxLicenseList_TryGetLicense_MixedCase_ReturnsCanonicalId**: `aPaChE-2.0` is looked up as a license; it is found
with the canonical spelling `Apache-2.0` and is not deprecated, while `Not-A-License` is not found. This scenario is
tested by `SpdxLicenseList_TryGetLicense_MixedCase_ReturnsCanonicalId`.

**SpdxLicenseList_TryGetException_KnownException_Found**: `classpath-exception-2.0` is looked up as an exception and
found with the canonical spelling `Classpath-exception-2.0`, while the license identifier `MIT` is not found in the
exception table. This scenario is tested by `SpdxLicenseList_TryGetException_KnownException_Found`.

**SpdxLicenseList_TryGetLicense_DeprecatedId_ReportsDeprecated**: The deprecated identifier `GPL-2.0` is looked up as a
license; it is found and reported as deprecated. This scenario is tested by
`SpdxLicenseList_TryGetLicense_DeprecatedId_ReportsDeprecated`.

**SpdxLicenseList_Version_EmbeddedList_Reported**: `Version`, `LicenseCount` and `ExceptionCount` are read; they equal
the SPDX License List version recorded in the data file header and
the number of license and exception entries of the file. This scenario is tested by
`SpdxLicenseList_Version_EmbeddedList_Reported`.

**SpdxLicenseList_TryGetLicense_RequiredIds_FoundNotDeprecated**: Each of `WordNet`, `OFL-1.1-RFN`, `OFL-1.1-no-RFN`,
`MIT-Modern-Variant`, `Unicode-3.0`, `Unicode-DFS-2016`, `W3C-20150513`, `libpng-2.0`, `IJG` and `FTL` is looked up in
lower case; it is found with its canonical spelling and is not deprecated. This scenario is tested by
`SpdxLicenseList_TryGetLicense_RequiredIds_FoundNotDeprecated`.

**SpdxLicenseList_EmbeddedList_EqualsCycloneDxSchemaEnumeration**: The identifiers of the embedded list (licenses and
exceptions) are compared with the `enum` of the vendored `Fixtures/Schemas/cyclonedx/spdx.schema.json`; the sets are
equal, neither has duplicates, and the schema `$comment` names the list version. A list that is ahead of or behind the
schema fails this scenario. This scenario is tested by `SpdxLicenseList_EmbeddedList_EqualsCycloneDxSchemaEnumeration`.

**LicenseResolver_ValidateConclusions_WordNetLicense_Accepted**: Reviewed conclusions whose license is `WordNet` and
`MIT AND WordNet` pass the validation, so SBM3048 is not reported for them. This scenario is tested by
`LicenseResolver_ValidateConclusions_WordNetLicense_Accepted`.

**DecorationFileReader_Read_OverrideConcludedLicenseWordNet_Accepted**: A decoration file with `WordNet` as the
concluded license of an override and `MIT AND WordNet` as the license of a component is read, so SBM4009 is not
reported for them. This scenario is tested by `DecorationFileReader_Read_OverrideConcludedLicenseWordNet_Accepted`.
