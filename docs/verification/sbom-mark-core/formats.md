## Formats

### Verification Approach

The `Formats` subsystem is verified by integration tests defined in `FormatsSubsystemTests.cs`. Each test exercises the
units of the subsystem together through their internal interfaces, the way `SbomDocument` uses them: a write
canonicalizes the model with `ModelOrdering.Canonicalize`, derives the identity with `SbomIdentity.ForGenerated`, calls
`CycloneDxWriter.Write` or `SpdxWriter.Write` (directly or through the adapters of `FormatRegistry`) and normalizes the
text with `JsonOutput.Normalize`; a read detects the bytes with `FormatDetector.Detect`, calls `CycloneDxReader.Read`
or `SpdxReader.Read` (directly or through the registry) and canonicalizes the model.
Several tests write a model and read the output back, so that a writer and a reader verify each other.

The models are built with the shared test corpus `CorpusModels`: `FullPackage` (a BSI-attributed package with nested
files, a bundled component, the three dependency scopes, every completeness state and a license reference with text),
`EveryDropKind` (a model that holds every kind of data a writer must drop), `Minimal`, and every builder of
`CorpusModels.Cases`. The foreign fixtures `Fixtures/Foreign/hand-made-14.cdx.json` (CycloneDX 1.4 with the legacy
tools array and the deprecated `manufacture` field) and `Fixtures/Foreign/spdx-annotated-23.spdx.json` (SPDX 2.3 with
`DEPENDS_ON NONE` and a `BUILD_TOOL_OF` relationship) are read from files. The JSON helpers of the corpus `TestSupport`
class find components, packages, properties and relationships in the parsed output.

The unit tests of the subsystem use the helper class `FormatsTestSupport`, which calls one writer or reader directly
with a fixed identity (`urn:uuid:00000000-0000-5000-8000-000000000001`, version 1 and an example namespace) and builds
minimal SPDX documents, packages and relationships as JSON text (see the unit verification documents).

No mocking is applied: the real Model types, SbomMark's own CycloneDX and SPDX JSON types and the real `DiagnosticList`
are used.

### Test Environment

The fixture files under `test/DemaConsulting.SbomMark.Tests/Fixtures/` are copied to the test output folder by the test
project (`CopyToOutputDirectory`), and the tests locate them with `TestSupport.Fixture`. The byte-level test checks the
line endings on the operating system it runs on, so the deterministic output is evidenced by running the suite on every
operating system of the CI build. No other setup is required.

### Acceptance Criteria

- All integration tests pass with zero failures.
- CycloneDX output nests files under their container, keeps bundled components at top level with the container's
  dependency and assembly composition, acknowledges licenses and keeps the concluded license under the one-expression
  rule, writes completeness as compositions, and uses the BSI taxonomy literals including
  `bsi:component:effectiveLicence`.
- SPDX output describes the subject with `DESCRIBES` only, maps the scopes to relationship types that read back to the
  same scopes, writes `DEPENDS_ON NONE` and `DEPENDS_ON NOASSERTION`, writes `packageFileName` and the actual extracted
  license text, writes no verification code for packages without files, has a SHA-1 on every file of every corpus
  model, and uses validator-accepted actor and timestamp formats.
- The CycloneDX reader maps the assembly composition with the containment hint to *contains* and reads the CycloneDX
  1.4 legacy tools and deprecated manufacture; the SPDX reader reads `DEPENDS_ON NONE` as known-empty and
  `BUILD_TOOL_OF` as the build scope.
- The output of both writers has LF line endings, no byte order mark and exactly one final newline.
- Each kind of dropped data gives exactly one warning with its count, with the expected set of codes per format.
- Duplicate input references are reported (SBM1102), and written references are unique in both formats.
- Every readable version is read through the format registry and written back through the registry's writer of its
  family, whose output is detected as the writer's version and reads back with the same components.

### Test Scenarios

**FormatsSubsystem_WriteCycloneDx_FullPackage_NestsFilesUnderContainer**: The full package model is written as
CycloneDX; the bundled component's single file `tools/bundled/bundled-tool.exe` is nested in it, and the metadata
component holds the subject's three files. This scenario is tested by
`FormatsSubsystem_WriteCycloneDx_FullPackage_NestsFilesUnderContainer`.

**FormatsSubsystem_WriteCycloneDx_BundledComponent_TopLevelWithAssembly**: The full package model is written as
CycloneDX; `Bundled.Tool` is a top-level component, the subject's dependency entry lists it, and an `assemblies`
composition lists the subject. This scenario is tested by
`FormatsSubsystem_WriteCycloneDx_BundledComponent_TopLevelWithAssembly`.

**FormatsSubsystem_WriteCycloneDx_Licenses_AcknowledgedWithConcludedPreferred**: The every-drop model is written as
CycloneDX; the subject has one license entry, the expression `MIT AND Apache-2.0` acknowledged as `concluded`, and
SBM2003 is reported. This scenario is tested by
`FormatsSubsystem_WriteCycloneDx_Licenses_AcknowledgedWithConcludedPreferred`.

**FormatsSubsystem_WriteCycloneDx_Completeness_Compositions**: The full package model is written as CycloneDX; the
compositions use the aggregates `complete`, `incomplete` and `unknown`, in that order. This scenario is tested by
`FormatsSubsystem_WriteCycloneDx_Completeness_Compositions`.

**FormatsSubsystem_WriteCycloneDx_BsiProperties_TaxonomyLiterals**: The full package model is written as CycloneDX and
the `bsi:` properties of every component are collected; every executable, archive and structured value is one of the
taxonomy literals, and `bsi:component:filename` and `bsi:component:effectiveLicence` are present. This scenario is
tested by `FormatsSubsystem_WriteCycloneDx_BsiProperties_TaxonomyLiterals`.

**FormatsSubsystem_WriteSpdx_Describes_NoDocumentDescribes**: The full package model is written as SPDX; there is
exactly one `DESCRIBES` relationship from the document, and `documentDescribes` is absent. This scenario is tested by
`FormatsSubsystem_WriteSpdx_Describes_NoDocumentDescribes`.

**FormatsSubsystem_WriteSpdx_Scopes_MapToRelationshipTypes**: The full package model is written as SPDX and read back;
the output has `DEV_DEPENDENCY_OF` and `BUILD_TOOL_OF` relationships, and the subject's *depends-on* relationships
after the round trip have exactly the runtime, development and build scopes. This scenario is tested by
`FormatsSubsystem_WriteSpdx_Scopes_MapToRelationshipTypes`.

**FormatsSubsystem_WriteSpdx_Completeness_NoneAndNoAssertion**: The full package model is written as SPDX; the output
has both `DEPENDS_ON NONE` and `DEPENDS_ON NOASSERTION` relationships. This scenario is tested by
`FormatsSubsystem_WriteSpdx_Completeness_NoneAndNoAssertion`.

**FormatsSubsystem_WriteSpdx_FileName_PackageFileName**: The full package model is written as SPDX; `YamlDotNet` has
the `packageFileName` `yamldotnet.16.3.0.nupkg`. This scenario is tested by
`FormatsSubsystem_WriteSpdx_FileName_PackageFileName`.

**FormatsSubsystem_WriteSpdx_LicenseRef_ExtractedTextIsActualText**: The full package model is written as SPDX; the
single extracted-licensing entry has the actual license text of the model. This scenario is tested by
`FormatsSubsystem_WriteSpdx_LicenseRef_ExtractedTextIsActualText`.

**FormatsSubsystem_WriteSpdx_PackageWithoutFiles_NoVerificationCode**: The full package model is written as SPDX;
every package without `hasFiles` has `filesAnalyzed` false and no verification code. This scenario is tested by
`FormatsSubsystem_WriteSpdx_PackageWithoutFiles_NoVerificationCode`.

**FormatsSubsystem_WriteSpdx_EveryFile_HasSha1**: Every model of `CorpusModels.Cases` is written as SPDX; every file of
every output has a SHA1 checksum. This scenario is tested by `FormatsSubsystem_WriteSpdx_EveryFile_HasSha1`.

**FormatsSubsystem_WriteSpdx_SupplierAndTimestamp_ValidatorFormats**: The full package model gets the person supplier
`Jane Doe` with an email and a timestamp with a fraction of a second, and is written as SPDX; the subject's supplier is
`Person: Jane Doe (jane@example.com)` and `created` is `2026-12-01T12:00:00Z`. This scenario is tested by
`FormatsSubsystem_WriteSpdx_SupplierAndTimestamp_ValidatorFormats`.

**FormatsSubsystem_ReadCycloneDx_AssemblyComposition_MappedToContains**: The full package model is written as
CycloneDX and read back; the model has the *contains* relationship from the subject to `Bundled.Tool`. This scenario
is tested by `FormatsSubsystem_ReadCycloneDx_AssemblyComposition_MappedToContains`.

**FormatsSubsystem_ReadCycloneDx_LegacyToolsAndManufacture_Mapped**: The CycloneDX 1.4 fixture is detected and read;
the single tool is `legacy-generator`, the subject's manufacturer is `Legacy Manufacturing Inc.`, and the source format
is CycloneDX 1.4. This scenario is tested by `FormatsSubsystem_ReadCycloneDx_LegacyToolsAndManufacture_Mapped`.

**FormatsSubsystem_ReadSpdx_DependsOnNone_KnownEmpty**: The annotated SPDX fixture is detected and read; the runtime
package has complete dependency completeness and no *depends-on* relationship. This scenario is tested by
`FormatsSubsystem_ReadSpdx_DependsOnNone_KnownEmpty`.

**FormatsSubsystem_ReadSpdx_BuildToolOf_BuildScope**: The annotated SPDX fixture is detected and read; the application
depends on the build tool with the build scope. This scenario is tested by
`FormatsSubsystem_ReadSpdx_BuildToolOf_BuildScope`.

**FormatsSubsystem_Write_OnAnyOs_LfOnlyNoBom**: The full package model is written in both formats and normalized; the
bytes contain no carriage return, start with `{` (no byte order mark), and end with exactly one newline. This scenario
is tested by `FormatsSubsystem_Write_OnAnyOs_LfOnlyNoBom`.

**FormatsSubsystem_Save_EveryDropKind_OneWarningPerKindWithCount**: The every-drop model is written in both formats;
the CycloneDX codes are exactly SBM2001 to SBM2009, SBM2013, SBM2014 and SBM2015, the SPDX codes exactly SBM2001,
SBM2006, SBM2009, SBM2010, SBM2011, SBM2012 and SBM2018, every message states its occurrence count, and no CycloneDX
message repeats. This scenario is tested by `FormatsSubsystem_Save_EveryDropKind_OneWarningPerKindWithCount`.

**FormatsSubsystem_ReadCycloneDx_DuplicateBomRef_WarnsSbm1102**: A CycloneDX 1.6 document with two components with the
`bom-ref` `x` is detected and read; the model has two components, and SBM1102 is reported. This scenario is tested by
`FormatsSubsystem_ReadCycloneDx_DuplicateBomRef_WarnsSbm1102`.

**FormatsSubsystem_WriteSpdx_CollidingIds_MadeUnique**: The minimal model gets the components `A B` and `A-B` with the
same version, whose names sanitize to the same text, and is written in both formats; the SPDXIDs of the packages are
unique, and the `bom-ref` values of all CycloneDX components are unique. This scenario is tested by
`FormatsSubsystem_WriteSpdx_CollidingIds_MadeUnique`.

**FormatsSubsystem_Registry_EveryReadableVersion_RoundTripsThroughWriter**: Each foreign fixture (CycloneDX 1.4, 1.5 and
1.6; SPDX 2.2 and 2.3) is detected, read by the registry's reader of its format, written by the registry's writer of its
family and detected again; the output is detected as the writer's version (CycloneDX 1.6 or SPDX 2.3), and the reader
of that version reads back the same number of components. This scenario is tested by
`FormatsSubsystem_Registry_EveryReadableVersion_RoundTripsThroughWriter`.
