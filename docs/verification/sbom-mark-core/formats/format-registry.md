### FormatRegistry

#### Verification Approach

`FormatRegistry` is verified with unit tests defined in `FormatRegistryTests.cs`. The tests call `FindReader` and
`GetWriter` with supported and unsupported formats, and write and read a corpus model through the adapters of both
families. The adapters delegate to the real reader and writer units, which are documented dependencies; no mocking or
test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- CycloneDX 1.4, 1.5 and 1.6 and SPDX 2.2 and 2.3 have a reader of their family that lists the version; CycloneDX 1.3
  and 1.7, SPDX 2.1 and 3.0.1, and versions of the other family have none.
- `SbomFormat.CycloneDx` and `SbomFormat.Spdx` have writers that write CycloneDX 1.6 and SPDX 2.3; an undefined value
  is rejected with `ArgumentOutOfRangeException`.
- The adapter of each family writes its family and version, and the reader of the written version reads it back.

#### Test Scenarios

**FormatRegistry_FindReader_SupportedVersion_ReturnsReaderOfFamily**: For CycloneDX 1.4, 1.5 and 1.6 and SPDX 2.2 and
2.3, `FindReader` returns a reader of the family whose versions contain the version. This scenario is tested by
`FormatRegistry_FindReader_SupportedVersion_ReturnsReaderOfFamily`.

**FormatRegistry_FindReader_UnsupportedVersion_ReturnsNull**: For CycloneDX 1.3, 1.7 and 2.3 and SPDX 2.1, 3.0.1 and
1.6, `FindReader` returns null. This scenario is tested by `FormatRegistry_FindReader_UnsupportedVersion_ReturnsNull`.

**FormatRegistry_GetWriter_DefinedFormat_WritesLatestVersion**: `GetWriter` returns, for `SbomFormat.CycloneDx`, a
writer of CycloneDX 1.6 and, for `SbomFormat.Spdx`, a writer of SPDX 2.3. This scenario is tested by
`FormatRegistry_GetWriter_DefinedFormat_WritesLatestVersion`.

**FormatRegistry_GetWriter_UndefinedFormat_ThrowsArgumentOutOfRange**: `GetWriter` with the undefined value 42 throws
`ArgumentOutOfRangeException`. This scenario is tested by
`FormatRegistry_GetWriter_UndefinedFormat_ThrowsArgumentOutOfRange`.

**FormatRegistry_Adapters_WriteAndReadTheirFamily**: The minimal corpus model is written by the writer of each format;
the output declares `specVersion` `1.6` or `spdxVersion` `SPDX-2.3`, and the reader of the written version reads it
back with that source format and the subject. This scenario is tested by
`FormatRegistry_Adapters_WriteAndReadTheirFamily`.
