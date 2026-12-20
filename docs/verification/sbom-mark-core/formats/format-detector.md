### FormatDetector

#### Verification Approach

`FormatDetector` is verified with unit tests defined in `FormatDetectorTests.cs`. The tests call `Detect` directly with
small in-memory byte arrays built from JSON text, so each case isolates one detection rule. The real
`System.Text.Json` parser and the real `DiagnosticCatalog` are used; no mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- CycloneDX 1.5 (with a UTF-8 byte order mark) and SPDX 2.2 documents are detected with their family and version, and
  the returned JSON text does not start with the byte order mark.
- CycloneDX 1.3 and 1.8 and SPDX 3 JSON-LD documents are rejected with SBM1004, and the message names the detected
  format and version.
- JSON that is not an SBOM (an object without markers, an array) is rejected with SBM1003.
- Content that is not JSON, including empty content, is rejected with SBM1002 with error severity.

#### Test Scenarios

**FormatDetector_Detect_CycloneDx15_ReturnsFamilyAndVersion**: A CycloneDX 1.5 document preceded by a UTF-8 byte order
mark is detected; the format is CycloneDX 1.5 and the decoded JSON text starts with `{`. This scenario is tested by
`FormatDetector_Detect_CycloneDx15_ReturnsFamilyAndVersion`.

**FormatDetector_Detect_Spdx22_ReturnsFamilyAndVersion**: A document with `spdxVersion` `SPDX-2.2` is detected; the
format is SPDX 2.2. This scenario is tested by `FormatDetector_Detect_Spdx22_ReturnsFamilyAndVersion`.

**FormatDetector_Detect_Spdx30JsonLd_Sbm1004NamesSpdx30**: A JSON-LD document with the SPDX 3.0.0 context and an empty
`@graph` is detected; an `SbomException` with SBM1004 is thrown, and its message contains `SPDX 3.0.0`. This scenario
is tested by `FormatDetector_Detect_Spdx30JsonLd_Sbm1004NamesSpdx30`.

**FormatDetector_Detect_UnsupportedCycloneDxVersion_Sbm1004**: CycloneDX documents with `specVersion` 1.3 and 1.8 are
detected; each throws SBM1004 whose message contains `CycloneDX 1.3` or `CycloneDX 1.8`. This scenario is tested by
`FormatDetector_Detect_UnsupportedCycloneDxVersion_Sbm1004`.

**FormatDetector_Detect_PlainJson_Sbm1003**: A JSON object without SBOM markers and a JSON array are detected; each
throws SBM1003. This scenario is tested by `FormatDetector_Detect_PlainJson_Sbm1003`.

**FormatDetector_Detect_NotJson_Sbm1002**: The SPDX tag-value text `SPDXVersion: SPDX-2.3`, empty content and the XML
text `<bom/>` are detected; each throws SBM1002 with error severity. This scenario is tested by
`FormatDetector_Detect_NotJson_Sbm1002`.

**FormatDetector_Detect_UnpairedSurrogateEscape_ThrowsSbm1002**: Three documents escape a surrogate without its pair: in
the `bomFormat` value that the detector reads, in the name of a nested component, and in a member name of an SPDX
document. Each is rejected with SBM1002. This scenario is tested by
`FormatDetector_Detect_UnpairedSurrogateEscape_ThrowsSbm1002`.

**FormatDetector_Detect_NullArrayElement_ThrowsSbm1003**: A CycloneDX document whose nested `hashes` array holds a null
element is rejected with SBM1003, and the message says that an array has a null element; a document whose `components`
member is null is detected as CycloneDX 1.6. This scenario is tested by
`FormatDetector_Detect_NullArrayElement_ThrowsSbm1003`.
