### CycloneDxReader

#### Verification Approach

`CycloneDxReader` is verified with unit tests defined in `CycloneDxReaderTests.cs`. The tests read the hand-made foreign
fixtures `Fixtures/Foreign/hand-made-14.cdx.json` (CycloneDX 1.4: the legacy tools array, the deprecated `manufacture`
and `author` fields, a named license with text, a lowercase listed id and an invalid license expression) and
`Fixtures/Foreign/hand-made-15.cdx.json` (CycloneDX 1.5: a nested file, a bundled component with the
`sbommark:containedBy` hint and an assembly composition, an excluded build tool, a service and a dependency on a missing
package), and small inline CycloneDX 1.6 documents that isolate one rule. The helper `FormatsTestSupport.ReadCycloneDx`
wraps the text in a `DetectedFormat` of the given version and calls `Read` directly, so the tests do not depend on
`FormatDetector`. The real Model types and the real CycloneDX.Core library are used; no mocking or test doubles are
required. The shared helpers of `FormatShared.cs` that the unit uses (`PropertyNames`, `FormatText` and `KeyAllocator`)
are verified through these unit tests: for example `CycloneDxReader_Read_DuplicateBomRef_WarnsSbm1102Renamed` checks the
key allocation, `CycloneDxReader_Read_ConcludedLicense_ProvenanceRecorded` the license provenance text, and
`CycloneDxReader_Read_InvalidLicense_WarnsSbm1104NoAssertion` the license parsing.

#### Test Environment

The fixture files under `test/DemaConsulting.SbomMark.Tests/Fixtures/` are copied to the test output folder by the test
project (`CopyToOutputDirectory`), and the tests locate them with `TestSupport.Fixture`. No other setup is required.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The CycloneDX 1.4 legacy tools, the deprecated manufacture and author text, the timestamp and the source identity
  are read.
- Nested files become files contained by the subject.
- A dependency on a component with the `sbommark:containedBy` hint of an assembly container reads as contains plus a
  runtime dependency; an excluded component with the build scope reads as a build dependency.
- Compositions set the content and dependency completeness, and unlisted elements stay unknown.
- A named license with text becomes a `LicenseRef-` with an extracted license; concluded licenses keep their
  provenance, and a loaded conclusion without one gets the source provenance.
- Dangling references (SBM1101), duplicate `bom-ref` values (SBM1102) and invalid license expressions (SBM1104) are
  reported, and the model stays consistent.
- Unmapped data is counted, and the BSI and SbomMark properties written by the writer are read back into fields.

#### Test Scenarios

**CycloneDxReader_Read_Version14LegacyTools_MapsTools**: The CycloneDX 1.4 fixture is read; the single tool is
`legacy-generator` `2.1.0` from `Legacy Vendor`, the subject's manufacturer is `Legacy Manufacturing Inc.` with its URL
from the deprecated `manufacture`, the subject's single originator is `Legacy Authors` from the deprecated `author`
text, the timestamp is `2025-03-04T05:06:07Z`, and the source identity holds the serial number and version 3. This
scenario is tested by `CycloneDxReader_Read_Version14LegacyTools_MapsTools`.

**CycloneDxReader_Read_NestedFiles_ContainedBySubject**: The CycloneDX 1.5 fixture is read; the single file has the
path `lib/net10.0/Modern.Lib.dll` and its SHA-1 hash, and a *contains* relationship leads from the subject to it. This
scenario is tested by `CycloneDxReader_Read_NestedFiles_ContainedBySubject`.

**CycloneDxReader_Read_AssemblyAndExcludedScope_ContainsAndBuild**: The CycloneDX 1.5 fixture is read; the subject
contains `Bundled.Dep` and depends on it with the runtime scope, and depends on the excluded `Build.Tool` with the
build scope. This scenario is tested by `CycloneDxReader_Read_AssemblyAndExcludedScope_ContainsAndBuild`.

**CycloneDxReader_Read_Compositions_SetCompleteness**: The CycloneDX 1.5 fixture is read; the subject's content
completeness is complete and its dependency completeness unknown, and `Bundled.Dep` has complete dependencies. This
scenario is tested by `CycloneDxReader_Read_Compositions_SetCompleteness`.

**CycloneDxReader_Read_NamedLicenseWithText_LicenseRefWithText**: The CycloneDX 1.4 fixture is read; the declared
license of `lib-14` is `LicenseRef-Custom-Legacy-License`, whose extracted license keeps the name
`Custom Legacy License` and the license text, and the lowercase listed id of the subject is canonicalized to
`Apache-2.0`. This scenario is tested by `CycloneDxReader_Read_NamedLicenseWithText_LicenseRefWithText`.

**CycloneDxReader_Read_ConcludedLicense_ProvenanceRecorded**: An inline document is read with a concluded license
object `MIT` that carries `sbommark:licenseProvenance=declared-copy` and a concluded expression
`MIT OR Apache-2.0` without a provenance; the first component has the provenance `DeclaredCopy`, the second the
provenance `Source` and the concluded expression. This scenario is tested by
`CycloneDxReader_Read_ConcludedLicense_ProvenanceRecorded`.

**CycloneDxReader_Read_DanglingDependency_WarnsSbm1101**: The CycloneDX 1.5 fixture, which depends on the missing
`pkg:nuget/Missing@9.9.9`, is read; exactly one SBM1101 warning names the reference, and no relationship leads to it.
This scenario is tested by `CycloneDxReader_Read_DanglingDependency_WarnsSbm1101`.

**CycloneDxReader_Read_DuplicateBomRef_WarnsSbm1102Renamed**: An inline document with two components with the
`bom-ref` `dup` is read; the first keeps the key `dup`, the second gets `dup#2`, and exactly one SBM1102 warning names
`dup`. This scenario is tested by `CycloneDxReader_Read_DuplicateBomRef_WarnsSbm1102Renamed`.

**CycloneDxReader_Read_InvalidLicense_WarnsSbm1104NoAssertion**: The CycloneDX 1.4 fixture is read; the declared
license of `bad-license-14` is NOASSERTION, and exactly one SBM1104 warning names the component. This scenario is
tested by `CycloneDxReader_Read_InvalidLicense_WarnsSbm1104NoAssertion`.

**CycloneDxReader_Read_Services_CountedUnmapped**: The CycloneDX 1.5 fixture, which has one service, is read; the
`services` category of `UnmappedCounts` is 1. This scenario is tested by
`CycloneDxReader_Read_Services_CountedUnmapped`.

**CycloneDxReader_Read_BsiAndSbomMarkProperties_RestoreFields**: An inline component with the BSI file name and
classification properties, `sbommark:kind=archive`, `sbommark:supplierSource=inferred`, `sbommark:noticeText` and a
custom property is read; the file name, the classification (not executable, archive, structured), the archive kind,
the inferred supplier and the notice text are set, and the custom property is kept in `Properties`. This scenario is
tested by `CycloneDxReader_Read_BsiAndSbomMarkProperties_RestoreFields`.
