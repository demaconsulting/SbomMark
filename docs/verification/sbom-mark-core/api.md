## Api

### Verification Approach

The `Api` subsystem is verified by integration tests defined in `ApiSubsystemTests.cs`. Each test exercises the public
types of the subsystem together (`SbomDocument`, `ComponentInfo`, `SbomDiagnostic`, `SbomException`, `SbomFormat` and
`SbomSeverity`) through the public API, with the real Model and Formats subsystems behind them. No mocking is applied:
the subsystem's behavior is the composition of detection, reading, canonicalization, identity and writing. Inputs are
the committed foreign SBOM fixtures of the core test project and, for generated documents, the shared test corpus
`CorpusModels` wrapped through the `Document` helper of `TestSupport`, because PR 3 has no public generation.

The units are verified in their own documents: see *SbomDocument Verification*, *ComponentInfo Verification* and
*SbomDiagnostic Verification*.

### Test Environment

N/A - standard test environment. The fixtures are copied to the test output folder by the test project; the test that
writes a file uses a unique name in the temporary folder and deletes it afterwards.

### Acceptance Criteria

- All integration tests pass with zero failures.
- The format of a loaded SBOM is detected from the content, not from the file name.
- A save that drops data returns a coded warning naming the dropped data.
- Invalid input is rejected with an `SbomException` that carries one coded error.
- Cyclic dependencies are exposed as references that a caller can traverse to the end by tracking visited views.

### Test Scenarios

**ApiSubsystem_Load_MisnamedCycloneDxFile_Detected**: The CycloneDX 1.5 fixture `hand-made-15.cdx.json` is copied to a
temporary file with the extension `.spdx.json` and loaded by path; `Format` is `CycloneDx` and `FormatVersion` is
`1.5`. This scenario is tested by `ApiSubsystem_Load_MisnamedCycloneDxFile_Detected`.

**ApiSubsystem_Save_DroppedData_ReturnsCodedWarning**: The CycloneDX 1.5 fixture `hand-made-15.cdx.json`, which has a
service, is loaded and saved as SPDX; the result contains exactly one SBM2006 diagnostic whose message names
`services`, with warning severity. This scenario is tested by `ApiSubsystem_Save_DroppedData_ReturnsCodedWarning`.

**ApiSubsystem_Load_InvalidJson_ThrowsCodedException**: The truncated JSON `{"bomFormat": ` is loaded from a stream; an
`SbomException` with exactly one diagnostic, SBM1002 with error severity, is thrown. This scenario is tested by
`ApiSubsystem_Load_InvalidJson_ThrowsCodedException`.

**ApiSubsystem_Components_CyclicDependencies_Exposed**: A generated document of the cyclic corpus model is saved as
CycloneDX and loaded again from the bytes; a depth-first traversal from the subject over `DependsOn`, tracking the
visited views, ends and reaches `Cycle.A`, `Cycle.B` and `Demo.Cycle`. This scenario is tested by
`ApiSubsystem_Components_CyclicDependencies_Exposed`.
