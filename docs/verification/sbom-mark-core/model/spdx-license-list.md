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
the SPDX License List version recorded in the data file header (the version used by the CycloneDX library schema) and
the number of license and exception entries of the file. This scenario is tested by
`SpdxLicenseList_Version_EmbeddedList_Reported`.
