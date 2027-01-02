### SbomValidator

#### Verification Approach

`SbomValidator` is verified with unit tests defined in `SbomValidatorTests.cs` of the tool tests. The tests validate
in-memory streams built from JSON text (a minimal document of each version, and the same document broken in one place),
files that the tests write to a temporary folder, the fixtures of other tools under `Fixtures/Foreign` and
`Fixtures/Unsupported` (linked from the core library tests), and the documents that the public API of the core library
saves from the foreign fixtures and the golden document (`SbomDocument.Load` and `Save`). The real schema validator with
the embedded official schemas and the real core library are used; no mocking or test doubles are required. The
violations of the foreign fixtures were also cross-checked with a second engine (Python `jsonschema` 4.26.0, the
validator that `build.ps1 -Validators` uses), which finds the same members.

#### Test Environment

N/A - standard test environment. The tests that need a file create it in a unique temporary folder and delete it. The
test of the size limit allocates 16 MiB.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A valid document of each of the six versions is valid with its format and version and no finding; a file gives the
  same result as a stream, with or without a byte order mark.
- A schema violation is an SBM8001 error whose message names the location, the kind and the line; at most 100 are listed
  while the count is the total.
- An unsupported format or version is an invalid result with SBM1004 that names the detected version and every validated
  version, and carries the file as its location; content that is not JSON is SBM1002 and JSON that is not an SBOM is
  SBM1003; none of them throws.
- A document of more than 16 MiB is SBM8002 and a document of exactly 16 MiB is read; a document nested too deeply is
  invalid and never crashes; `ReadFile` returns null for more than the limit and exactly the bytes for the limit, and
  reports a file that is locked as an `IOException`.
- A file that does not exist, or a folder, is a `FileNotFoundException`, and a null argument throws.
- The foreign fixtures that conform validate, and the ones that do not name the member that breaks the schema; what the
  library saves from the foreign fixtures and the golden document validates in both formats.
- The exception that carries a code of the validation builds its message from the title of the code.

#### Test Scenarios

**SbomValidator_Validate_ValidDocument_IsValidWithFormatAndVersion**: A minimal valid document of each version is
validated as a stream. This scenario is tested by `SbomValidator_Validate_ValidDocument_IsValidWithFormatAndVersion`.

**SbomValidator_Validate_File_SameAsStream**: A valid CycloneDX 1.6 file with a byte order mark is validated by path.
This scenario is tested by `SbomValidator_Validate_File_SameAsStream`.

**SbomValidator_Validate_SchemaViolation_Sbm8001WithLocationKindAndLine**: A component of an unknown type gives one
SBM8001 error with `#/components[0].type`, `NotInEnumeration` and the line. This scenario is tested by
`SbomValidator_Validate_SchemaViolation_Sbm8001WithLocationKindAndLine`.

**SbomValidator_Validate_SpdxViolation_Sbm8001**: An SPDX 2.2 and an SPDX 2.3 document without a name and with a creator
that is not a string have violations at `#/name` and `#/creationInfo.creators`. This scenario is tested by
`SbomValidator_Validate_SpdxViolation_Sbm8001`.

**SbomValidator_Validate_ManyViolations_ListIsCappedAndCountIsTotal**: 150 components of an unknown type give 100 listed
findings and a count of 150. This scenario is tested by
`SbomValidator_Validate_ManyViolations_ListIsCappedAndCountIsTotal`.

**SbomValidator_Validate_UnsupportedVersion_Sbm1004NamesTheValidatedVersions**: CycloneDX 1.3 and 1.8, SPDX 2.1 and an
SPDX 3 JSON-LD document give SBM1004 with the detected version and the six validated versions. This scenario is tested
by `SbomValidator_Validate_UnsupportedVersion_Sbm1004NamesTheValidatedVersions`.

**SbomValidator_Validate_NotASupportedDocument_ReturnsTheLoadCode**: Text that is not JSON, empty content, truncated
JSON, an array and an object without SBOM markers give SBM1002 or SBM1003 without throwing. This scenario is tested by
`SbomValidator_Validate_NotASupportedDocument_ReturnsTheLoadCode`.

**SbomValidator_Validate_LargerThanLimit_Sbm8002**: 16 MiB and one byte give SBM8002 that names 16 MiB. This scenario is
tested by `SbomValidator_Validate_LargerThanLimit_Sbm8002`.

**SbomValidator_Validate_ExactlyTheLimit_IsRead**: A valid document padded to exactly 16 MiB is valid. This scenario is
tested by `SbomValidator_Validate_ExactlyTheLimit_IsRead`.

**SbomValidator_ReadFile_BoundsTheBytesAndReportsReadFailures**: Files of exactly 16 MiB and of one byte more are read
with `ReadFile` (the bytes, and null, which `ValidateContent` turns into SBM8002), and a file that another handle holds
open without sharing is an `IOException`. This scenario is tested by
`SbomValidator_ReadFile_BoundsTheBytesAndReportsReadFailures`.

**SbomValidator_Validate_TooDeeplyNested_IsInvalid**: A document with an array nested 200 levels deep is invalid with a
code of the document. This scenario is tested by `SbomValidator_Validate_TooDeeplyNested_IsInvalid`.

**SbomValidator_Validate_MissingFile_ThrowsFileNotFound**: A missing file and a folder throw `FileNotFoundException`.
This scenario is tested by `SbomValidator_Validate_MissingFile_ThrowsFileNotFound`.

**SbomValidator_Validate_NullArguments_Throw**: A null path and a null stream throw `ArgumentNullException`. This
scenario is tested by `SbomValidator_Validate_NullArguments_Throw`.

**SbomValidator_SchemaVersions_NamesTheSixVersions**: The list names the six versions and equals the list of the
`SchemaValidator` unit. This scenario is tested by `SbomValidator_SchemaVersions_NamesTheSixVersions`.

**SbomValidator_Validate_ConformingForeignFixture_IsValid**: The CycloneDX 1.6 documents of other tools and an SPDX 2.3
document of another tool validate. This scenario is tested by `SbomValidator_Validate_ConformingForeignFixture_IsValid`.

**SbomValidator_Validate_NonConformingForeignFixture_NamesTheMember**: The hand-made CycloneDX 1.4 and 1.5 documents,
the CycloneDX 1.7 document and the two SPDX 2.2 documents of other tools that do not conform are invalid and name the
member that breaks their schema (a license identifier, the tools member, the component, the reference category). This
scenario is tested by `SbomValidator_Validate_NonConformingForeignFixture_NamesTheMember`.

**SbomValidator_Validate_UnsupportedFixture_ReturnsTheLoadCode**: The unsupported fixtures (CycloneDX 1.3 and 1.8, SPDX
3, not JSON, plain JSON) give SBM1004, SBM1002 or SBM1003, and only SBM1004 names the file. This scenario is tested by
`SbomValidator_Validate_UnsupportedFixture_ReturnsTheLoadCode`.

**SbomValidator_Validate_SavedDocuments_ValidAndTamperedInvalid**: Every foreign fixture and the golden document is
loaded and saved through the public API of the core library in both formats, and the bytes are validated: each is valid,
with the version that the library writes (CycloneDX 1.6 and SPDX 2.3). A copy of a saved CycloneDX document with a
component of an unknown type and a copy of a saved SPDX document with a data license that is not a string are invalid
with SBM8001. This scenario is tested by `SbomValidator_Validate_SavedDocuments_ValidAndTamperedInvalid`.

**SchemaValidationException_Describe_TitleAndDetail**: The message of a code is its title, a colon and the detail, or
the title and a period; the code and the cause are kept; a code that is not one of the validation is refused. This
scenario is tested by `SchemaValidationException_Describe_TitleAndDetail`.
