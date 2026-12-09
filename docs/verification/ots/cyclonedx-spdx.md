## CycloneDX.Spdx Verification

This document provides the verification evidence for the CycloneDX.Spdx OTS software item.
Requirements for this OTS item are defined in the CycloneDX.Spdx OTS Software Requirements document.

### Required Functionality

CycloneDX.Spdx (`SbomMark-OTS-CycloneDxSpdx-Model23`) shall serialize and deserialize SPDX 2.3 documents, and read
SPDX 2.2 documents, with their checksums, relationships, creators and suppliers.

### Verification Approach

CycloneDX.Spdx is a runtime library with no self-validation mode, so it is verified by integration tests in
`test/OtsSoftwareTests/CycloneDxSpdxTests.cs`, which use the real SPDX 2.3 model (`Models.v2_3`) and its JSON
serializer (`Serialization.JsonSerializer`) as the Formats subsystem does; the conversion package is not used and
nothing is mocked. The test project uses the same package version as the core library and runs on `net10.0` and
`net11.0`, and on Windows also on `net481`, where the `netstandard2.0` build of the package runs on .NET Framework.

### Test Scenarios

**Round Trip of a 2.3 Document**: An SPDX 2.3 document with one package is serialized, deserialized back to the same
values (version, namespace and `filesAnalyzed`), written with a whole-second timestamp, and serialized again to the
same text, on `net481`, `net10.0` and `net11.0`. This scenario is tested by
`CycloneDxSpdx_Serializer_Document23_RoundTrips`.

**Reading 2.2**: A minimal SPDX 2.2 document deserializes into the 2.3 model with its name, package and creator. This
scenario is tested by `CycloneDxSpdx_Serializer_Document22_Deserializes`.

**Mapped Fields**: A round trip preserves every field that the SPDX writer maps: the creators, the prefixed supplier,
the primary package purpose, the files of a package, the SHA-1 and SHA-512 checksums of a file, a `BUILD_TOOL_OF`
relationship to `NONE` with its comment, and the text of an extracted license. This scenario is tested by
`CycloneDxSpdx_Model_ChecksumsRelationshipsCreatorsSuppliers_Preserved`.
