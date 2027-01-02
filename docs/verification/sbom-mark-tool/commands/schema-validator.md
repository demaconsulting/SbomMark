### SchemaValidator

#### Verification Approach

`SchemaValidator` is verified with unit tests defined in `SchemaValidatorTests.cs` of the tool tests. The tests call
`Validate` directly with the JSON text of small documents that the tests build (a minimal document of each of the six
versions, and the same document broken in one place), so each case isolates one rule. The real NJsonSchema engine and
the embedded official schemas are used; no mocking or test doubles are required. The resolver of the unit is an internal
nested class, so its two overrides are called directly.

#### Test Environment

N/A - standard test environment. No network is used: the schemas are resources of the tool assembly, and a test proves
that a URL reference is refused. The first validation of a version loads its schema (about half a second for
CycloneDX).

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The list of versions names CycloneDX 1.4, 1.5, 1.6 and 1.7 and SPDX 2.2 and 2.3, and equals the versions that the core
  library reads (its public load does not refuse them with SBM1004).
- The embedded schema resources are exactly the files that the unit lists, and each embedded file has the SHA-256 of the
  official file that the README of the schema folder records.
- A minimal valid document of each version has no violation, and a document with an unknown component type (CycloneDX)
  or without its name (SPDX) has a violation at the member that is wrong, with its kind and a line.
- A URL reference is refused with a message that names the URL; a file reference is served by its file name, whatever
  directory part it has, and a file that is not embedded is SBM8004.
- A document nested 200 levels deep and a document with an integer beyond 64 bits are SBM8002; a version without a
  schema is SBM8003 naming it; a null argument throws.
- Many threads validate against the shared schemas with the same results.

#### Test Scenarios

**SchemaValidator_Versions_NamesTheSixVersions**: The list of versions is compared with the six expected names in order.
This scenario is tested by `SchemaValidator_Versions_NamesTheSixVersions`.

**SchemaValidator_Versions_EqualTheVersionsOfTheReaders**: The versions that the core library reads, found through its
public load (a version is read when loading a minimal document of it is not refused with SBM1004; tried for the versions
1.3 to 1.8 and 2.1 to 2.4 of both families), equal the versions of the unit. This scenario is tested by
`SchemaValidator_Versions_EqualTheVersionsOfTheReaders`.

**SchemaValidator_ResourceNames_EqualTheEmbeddedResources**: The schema resources of the assembly equal the resource
names that the unit lists. This scenario is tested by `SchemaValidator_ResourceNames_EqualTheEmbeddedResources`.

**SchemaValidator_EmbeddedSchema_IsTheOfficialFile**: The SHA-256 of each of the nine embedded files equals the value
that the README records. This scenario is tested by `SchemaValidator_EmbeddedSchema_IsTheOfficialFile`.

**SchemaValidator_Validate_ValidDocument_NoViolations**: A minimal valid document of each of the six versions is
validated; each has no violation, which loads the schema of the version with its referenced schemas. This scenario is
tested by `SchemaValidator_Validate_ValidDocument_NoViolations`.

**SchemaValidator_Validate_InvalidDocument_ReportsLocationAndKind**: A document with an unknown component type
(`#/components[0].type`) or without its name (`#/name`) is validated for each version; exactly one violation names the
location, with a kind and a line. This scenario is tested by
`SchemaValidator_Validate_InvalidDocument_ReportsLocationAndKind`.

**SchemaValidator_Validate_VersionWithoutSchema_Sbm8003**: CycloneDX 1.3 is validated; SBM8003 is thrown and names it.
This scenario is tested by `SchemaValidator_Validate_VersionWithoutSchema_Sbm8003`.

**SchemaValidator_Validate_TooDeeplyNested_Sbm8002**: A CycloneDX document with an array nested 200 levels deep is
validated; SBM8002 is thrown. This scenario is tested by `SchemaValidator_Validate_TooDeeplyNested_Sbm8002`.

**SchemaValidator_Validate_IntegerBeyond64Bits_Sbm8002**: A CycloneDX document with the integer
`123456789012345678901234567890` as the version of a component is validated; SBM8002 is thrown and not an internal
error, as the schema fuzz target found. This scenario is tested by
`SchemaValidator_Validate_IntegerBeyond64Bits_Sbm8002`.

**SchemaValidator_Resolver_UrlReference_IsRefused**: The resolver is asked for a URL; it throws
`InvalidOperationException` naming the URL. This scenario is tested by
`SchemaValidator_Resolver_UrlReference_IsRefused`.

**SchemaValidator_Resolver_FileReference_ServedFromResourcesOrSbm8004**: The resolver is asked for
`jsf-0.82.schema.json` with a Unix and a Windows directory part, and for `/etc/passwd`; the first two return the
embedded schema and the third is SBM8004. This scenario is tested by
`SchemaValidator_Resolver_FileReference_ServedFromResourcesOrSbm8004`.

**SchemaValidator_Validate_SeveralThreads_SameResults**: A valid and an invalid document are validated on 24 parallel
tasks; the valid one never has violations and the invalid one always does. This scenario is tested by
`SchemaValidator_Validate_SeveralThreads_SameResults`.

**SchemaValidator_Validate_NullArguments_Throw**: A null version and a null text throw `ArgumentNullException`. This
scenario is tested by `SchemaValidator_Validate_NullArguments_Throw`.
