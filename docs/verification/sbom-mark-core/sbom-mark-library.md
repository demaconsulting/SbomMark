## SbomMarkLibrary

### Verification Approach

`SbomMarkLibrary` is verified with unit tests defined in `SbomMarkLibraryTests.cs`. The tests read the
property directly and compare it with the attribute of the core library assembly; no test doubles are
needed.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All unit tests pass with zero failures.
- `Version` is not blank and equals the informational version of the core library assembly.

### Test Scenarios

**SbomMarkLibrary_Version_Read_ReturnsInformationalVersion**: `Version` is read and compared with the
`AssemblyInformationalVersionAttribute` of the core library assembly; the two are equal and the version is
not blank. This scenario is tested by `SbomMarkLibrary_Version_Read_ReturnsInformationalVersion`.
