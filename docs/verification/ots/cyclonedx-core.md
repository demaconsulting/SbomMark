## CycloneDX.Core Verification

This document provides the verification evidence for the CycloneDX.Core OTS software item.
Requirements for this OTS item are defined in the CycloneDX.Core OTS Software Requirements document.

### Required Functionality

CycloneDX.Core (`SbomMark-OTS-CycloneDxCore-SerializeValidate`) shall serialize and deserialize CycloneDX 1.4 to 1.6
documents and validate 1.6 documents against the embedded schema, on every target framework of the core library,
including `netstandard2.0`.

### Verification Approach

CycloneDX.Core is a runtime library with no self-validation mode, so it is verified by integration tests in
`test/OtsSoftwareTests/CycloneDxCoreTests.cs`, which call the real package directly with the features that the
Formats subsystem uses; nothing is mocked. The test project uses the same package version as the core library and runs
on `net10.0` and `net11.0`, and on Windows also on `net481`, where the `netstandard2.0` build of the package runs on
.NET Framework as it does under the `netstandard2.0` build of the core library. The core library tests add usage
evidence: every CycloneDX document they write is validated with the same validator.

### Test Scenarios

**Round Trip of a 1.6 Document**: A CycloneDX 1.6 document with metadata, a component with hashes, licenses with
acknowledgement and properties, dependencies and compositions is serialized, deserialized back to the same values,
and serialized again to the same text, on `net481`, `net10.0` and `net11.0`. This scenario is tested by
`CycloneDxCore_Serializer_Bom16_RoundTrips`.

**Reading 1.4 to 1.6**: Minimal documents of CycloneDX 1.4, 1.5 and 1.6 deserialize with their versions and their
version-specific fields, including the legacy `tools` array of 1.4. This scenario is tested by
`CycloneDxCore_Serializer_SpecVersions14To16_Deserialize`.

**Schema Validation**: The validator accepts a valid 1.6 document and rejects a document with an unknown component
type with a message, offline. This scenario is tested by `CycloneDxCore_Validator_InvalidBom16_Rejected`.
