### CycloneDxWriter

#### Verification Approach

`CycloneDxWriter` is verified with unit tests defined in `CycloneDxWriterTests.cs`. The tests build internal models with
the shared test corpus `CorpusModels` (`FullPackage`, a BSI-attributed package with nested files, a bundled component,
the three dependency scopes and every completeness state; `EveryDropKind`, a model that holds every kind of data a
writer must drop; and `Minimal` with added packages). The helper `FormatsTestSupport.WriteCycloneDx` canonicalizes the
model, calls `Write` with a fixed identity, so that the tests do not depend on the identity derivation, and parses the
output; the JSON helpers of the corpus `TestSupport` class find components, properties and array entries. The real Model
types and SbomMark's own CycloneDX JSON types are used; no mocking or test doubles are required. The shared helpers of
the FormatShared unit that this unit uses (`PropertyNames` and `FormatText`) have their own tests (see *FormatShared
Verification*) and are also exercised by these unit tests: for example
`CycloneDxWriter_Write_File_NestedWithContainerVersionAndBsiProperties` checks the property literals,
`CycloneDxWriter_Write_Licenses_AcknowledgedEntriesAndLicenseRefText` the license provenance text, and
`CycloneDxWriter_Write_UnmappedSourceData_WarnsSbm2006` the report of unmapped data.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The text that a component has for a listed license identifier is written as the plain text of the first license
  object of that component that names it, once, and never on another component with the same identifier; the link
  property is not written; a document without such a text is written as before (decisions D77 and D84).
- For a loaded CycloneDX document the data of the extension bags is written again, a signature only when the save is no
  revision.
- The document is CycloneDX 1.6 with the given serial number, the whole-second timestamp, the lifecycle, the tools,
  the creator organization, the generation context and the subject with its supplier.
- Files are nested in their container with the container's version, supplier and manufacturer, three hashes and the
  BSI properties, and never at top level when they have a container.
- Components carry the supplier with its provenance, the hashes and the distribution, source repository and home page
  references; the archive kind is a library with `sbommark:kind=archive`.
- Licenses are acknowledged entries, the concluded one with its provenance, and a single license reference keeps its
  text.
- A conjunction of identifiers on the declared or the concluded side (with both present, no `OR`, `WITH` or `+`) is
  written as one acknowledged license object per identifier without SBM2003, reads back as the same declared and
  concluded expressions, and leaves the BSI original-license rule satisfied; an `OR` or an exception keeps the single
  concluded expression and SBM2003.
- A bundled component stays at top level, is a dependency of its container, its container is an assembly, and it
  carries `sbommark:containedBy`.
- Runtime dependencies are `required`; build and development dependencies are `excluded` with
  `sbommark:dependencyScope`.
- Completeness is written as compositions grouped by aggregate and kind.
- Each kind of dropped data (SBM2003 to SBM2008, SBM2013 to SBM2015) gives exactly one warning naming the data; a
  relationship comment is not dropped but kept in the `sbommark:relationshipComments` property of its source component
  (decision D59).
- The data kind is the type `data` without a kind property, and a derived-from relationship is a dependency entry with
  the `sbommark:derivedFrom` property on the derived component (decisions D59 and D60).
- The waiver properties of a component, the subject's included, are written as component properties with the exact
  names and values (decision D82).

#### Test Scenarios

**WaiverRoundTrip_CycloneDx_WaiversAreComponentProperties**: A model with waivers on the subject and on a component is
written; the waivers are component properties with the exact names and values. This scenario is tested by the test of
the same name (in `Formats/WaiverRoundTripTests.cs`).

**CycloneDxWriter_Write_Document_Spec16IdentityTimestampAndCreators**: The full package model is written;
`specVersion` is `1.6`, `serialNumber` is the given identity, `metadata.timestamp` is `2026-12-01T12:00:00Z`, the
lifecycle phase is `post-build`, the single tool is an application `SbomMark` `0.0.0`, the manufacturer is
`DEMA Consulting`, the generation context property is set, and the metadata component and supplier are the subject's.
This scenario is tested by `CycloneDxWriter_Write_Document_Spec16IdentityTimestampAndCreators`.

**CycloneDxWriter_Write_File_NestedWithContainerVersionAndBsiProperties**: The full package model is written; the
subject's file `lib/net10.0/DemaConsulting.Sample.dll` is nested in the metadata component as type `file` with the
version `1.2.3`, `sbommark:versionSource=container`, the supplier `DEMA Consulting`, SHA-1, SHA-256 and SHA-512 hashes,
`bsi:component:filename` = the leaf name and `bsi:component:executable=executable`; no top-level component is a file.
This scenario is tested by `CycloneDxWriter_Write_File_NestedWithContainerVersionAndBsiProperties`.

**CycloneDxWriter_Write_Component_SupplierHashesAndReferences**: The full package model is written; `YamlDotNet` has its
purl, `sbommark:supplierSource=inferred`, one SHA-512 hash and a distribution reference, and the subject has `vcs`,
`source-distribution` and `website` references. This scenario is tested by
`CycloneDxWriter_Write_Component_SupplierHashesAndReferences`.

**CycloneDxWriter_Write_ArchiveKind_LibraryWithKindProperty**: The minimal model gets a package of the archive kind and
is written; the component has the type `library` and the property `sbommark:kind=archive`. This scenario is tested by
`CycloneDxWriter_Write_ArchiveKind_LibraryWithKindProperty`.

**CycloneDxWriter_Write_Licenses_AcknowledgedEntriesAndLicenseRefText**: The full package model is written; the
subject has two license objects acknowledged `declared` and `concluded`, the concluded one with
`sbommark:licenseProvenance=first-party`, and `Bundled.Tool` has one license named `LicenseRef-Bundled-Tool` with its
license text. This scenario is tested by `CycloneDxWriter_Write_Licenses_AcknowledgedEntriesAndLicenseRefText`.

**CycloneDxWriter_Write_BundledComponent_TopLevelDependencyAndAssembly**: The full package model is written;
`Bundled.Tool` is a top-level component, the subject's dependency entry lists it, an `assemblies` composition lists
the subject, and `Bundled.Tool` carries `sbommark:containedBy` with the subject key. This scenario is tested by
`CycloneDxWriter_Write_BundledComponent_TopLevelDependencyAndAssembly`.

**CycloneDxWriter_Write_DependencyScopes_RequiredAndExcluded**: The full package model is written; `YamlDotNet` is
`required`, `Microsoft.SourceLink.GitHub` is `excluded` with `sbommark:dependencyScope=build`, and `xunit.v3` has
`sbommark:dependencyScope=development`. This scenario is tested by
`CycloneDxWriter_Write_DependencyScopes_RequiredAndExcluded`.

**CycloneDxWriter_Write_Completeness_GroupedCompositions**: The full package model is written; `YamlDotNet` is in a
`complete` dependencies composition, `xunit.v3` in an `unknown` one, `Bundled.Tool` in an `incomplete` dependencies
composition and a `complete` assemblies composition, and the dependency entry of the known-empty `YamlDotNet` has no
`dependsOn`. This scenario is tested by `CycloneDxWriter_Write_Completeness_GroupedCompositions`.

**CycloneDxWriter_Write_RelationshipComment_KeptInSourceComponentProperty**: The every-drop model gets a second
commented relationship from the same source; no SBM2002 is returned, the source component has one
`sbommark:relationshipComments` property that is a JSON array of `kind`, `to` and `comment` objects sorted by the key of
the target, and both comments are in it with their kinds. This scenario is tested by
`CycloneDxWriter_Write_RelationshipComment_KeptInSourceComponentProperty` (decision D59).

**CycloneDxWriter_Write_DataKind_TypeDataWithoutKindProperty**: A component of the data kind is written; its type is
`data`, it has no `sbommark:kind` property and no 2xxx diagnostic is returned. This scenario is tested by
`CycloneDxWriter_Write_DataKind_TypeDataWithoutKindProperty` (decision D59).

**CycloneDxWriter_Write_DerivedFrom_DependencyEntryAndProperty**: A subject contains a data component that is derived
from another one; the derived component carries `sbommark:derivedFrom` with the key of its origin, its dependency entry
lists the origin, and the origin is `required`. This scenario is tested by
`CycloneDxWriter_Write_DerivedFrom_DependencyEntryAndProperty` (decision D60).

**CycloneDxWriter_Write_TwoCompoundLicenses_WarnsSbm2003**: The every-drop model, whose subject has two licenses that
cannot share the licenses array, is written; exactly one SBM2003 warning names `pkg:nuget/demo.drops@3.0.0`. This
scenario is tested by `CycloneDxWriter_Write_TwoCompoundLicenses_WarnsSbm2003`.

**CycloneDxWriter_Write_LicenseRefInCompound_WarnsSbm2004**: The every-drop model is written; exactly one SBM2004
warning names the expression with `LicenseRef-Drops`. This scenario is tested by
`CycloneDxWriter_Write_LicenseRefInCompound_WarnsSbm2004`.

**CycloneDxWriter_Write_ExtraDescribed_WarnsSbm2005**: The every-drop model is written; exactly one SBM2005 warning
names the extra described element `pkg:nuget/other.package@1.0.0`. This scenario is tested by
`CycloneDxWriter_Write_ExtraDescribed_WarnsSbm2005`.

**CycloneDxWriter_Write_UnmappedSourceData_WarnsSbm2006**: The every-drop model is written; exactly one SBM2006 warning
reports `annotations (2 occurrence(s))`. This scenario is tested by
`CycloneDxWriter_Write_UnmappedSourceData_WarnsSbm2006`.

**CycloneDxWriter_Write_TwoContainers_WarnsSbm2007**: The every-drop model is written; exactly one SBM2007 warning
names the file `file:lib/shared.dll`, which has two containers. This scenario is tested by
`CycloneDxWriter_Write_TwoContainers_WarnsSbm2007`.

**CycloneDxWriter_Write_MixedScopes_WarnsSbm2008**: The every-drop model is written; exactly one SBM2008 warning names
`pkg:nuget/other.package@1.0.0`, which is reached with two scopes. This scenario is tested by
`CycloneDxWriter_Write_MixedScopes_WarnsSbm2008`.

**CycloneDxWriter_Write_ExtraOrganizations_WarnsSbm2013**: The every-drop model is written; exactly one SBM2013 warning
names `Second Organization`. This scenario is tested by `CycloneDxWriter_Write_ExtraOrganizations_WarnsSbm2013`.

**CycloneDxWriter_Write_CreationComment_WarnsSbm2014**: The every-drop model is written; exactly one SBM2014 warning
reports `1 occurrence(s)`. This scenario is tested by `CycloneDxWriter_Write_CreationComment_WarnsSbm2014`.

**CycloneDxWriter_Write_FileKinds_WarnsSbm2015**: The every-drop model is written; exactly one SBM2015 warning names
the file path `lib/shared.dll`. This scenario is tested by `CycloneDxWriter_Write_FileKinds_WarnsSbm2015`.

**CycloneDxWriter_Write_EveryHashAlgorithm_SpecificationSpelling**: The minimal model's subject gets a hash of every
neutral algorithm and is written; the hash algorithms are `MD5`, `SHA-1`, `SHA-256`, `SHA-384`, `SHA-512`, `SHA3-256`,
`SHA3-384`, `SHA3-512`, `BLAKE2b-256`, `BLAKE2b-384`, `BLAKE2b-512` and `BLAKE3`, in that order. This scenario is tested
by `CycloneDxWriter_Write_EveryHashAlgorithm_SpecificationSpelling`.

**CycloneDxWriter_Write_RevisionIdentity_RemovesSignatures**: The signed fixture is written with an identity that is no
revision and with a revision identity; the first output holds the document and component signatures, and the second
holds none and returns one SBM2017 warning that counts two occurrences. This scenario is tested by
`CycloneDxWriter_Write_RevisionIdentity_RemovesSignatures`.

**CycloneDxWriter_Write_ReviewedConclusion_AcknowledgementConcludedWithReviewProvenanceAndReason**: A package declared
`Apache-2.0` with a reviewed conclusion of `MIT` is written with a license object acknowledged `concluded` that carries
`sbommark:licenseProvenance=review`, and the component has the property `sbommark:licenseReason` with the reason. This
scenario is tested by the test of the same name (decision D54).

**CycloneDxWriter_Write_AndConclusionWithSingleDeclared_LicenseObjectsWithoutSbm2003**: A package declared
`Apache-2.0` with a reviewed conclusion `Apache-2.0 AND BSD-3-Clause` is written; `licenses` has three license objects
and no `expression`: `Apache-2.0` declared, `Apache-2.0` concluded and `BSD-3-Clause` concluded, the concluded ones with
`sbommark:licenseProvenance=review` and the declared one without; there is no SBM2003 and no SBM2004. This scenario is
tested by the test of the same name (decision D56).

**CycloneDxWriter_Write_AndDeclaredAndConcluded_LicenseObjectsWithLicenseRefText**: A package declared
`MIT AND Apache-2.0` and concluded `MIT AND Apache-2.0 AND LicenseRef-Contoso` is written; five license objects follow
in the order declared `MIT`, declared `Apache-2.0`, concluded `MIT`, concluded `Apache-2.0` and concluded
`LicenseRef-Contoso`, the last by name with its text, and no SBM2003 or SBM2004. This scenario is tested by the test of
the same name.

**CycloneDxWriter_Write_OrConclusion_KeepsSingleExpressionAndWarnsSbm2003** and
**CycloneDxWriter_Write_AndConclusionWithException_KeepsSingleExpressionAndWarnsSbm2003**: Packages declared
`Apache-2.0` and concluded `MIT OR BSD-3-Clause`, or `Apache-2.0 WITH LLVM-exception AND MIT`, are written with one
concluded `expression` and exactly one SBM2003 warning. These scenarios are tested by the tests of the same names.

**FormatsSubsystem_CycloneDxRoundTrip_AndConclusion_ReconstructsConcludedAndDeclared**: The document of the first
scenario (in the full package) is read back: the declared license is `Apache-2.0`, the concluded license is
`Apache-2.0 AND BSD-3-Clause`, the provenance is review and the reason property is kept; writing the read model again
gives the same component. This scenario is tested by the test of the same name in `Formats/FormatsSubsystemTests.cs`.

**FormatsSubsystem_CycloneDxRoundTrip_AndDeclaredAndConcluded_ReconstructsBothWithLicenseRefText**: A declared and a
concluded conjunction with a license reference with a text are written and read back as the same two expressions with
the text of the reference. This scenario is tested by the test of the same name.

**FormatsSubsystem_CycloneDxRoundTrip_AndConclusion_BsiOriginalLicensePresent**: The BSI profile is evaluated on the
document of the first scenario after it was read back; SBM7214 does not name the component, and its declared license
is `Apache-2.0`. This scenario is tested by the test of the same name.

**FormatsSubsystem_CycloneDxRoundTrip_ReviewedConclusion_KeepsReviewProvenanceAndReason**: The document of the
reviewed-conclusion scenario above (`CycloneDxWriter_Write_ReviewedConclusion_...`, in the full package) is read back:
the component has the concluded license `MIT`, the provenance review and the reason property, and
writing the read model again gives the same component. This scenario is tested by the test of the same name in
`Formats/FormatsSubsystemTests.cs`.

**FormatsSubsystem_CycloneDxToSpdx_MultiLineReason_ReadsBackNormalizedInBothFormats**: A CycloneDX document whose reason
property holds line breaks and control characters is read with the reason on one line, and the SPDX and CycloneDX
documents written from the model read back with that same reason (see *SpdxWriter Verification*). This scenario is
tested by the test of the same name (decision D54).

**CycloneDxWriter_Write_ListedLicenseText_OnFirstEntryOnlyAndAbsentWithoutIt**: The full-package model, whose subject is
declared and concluded under one listed identifier, is written without a text for the identifier: no license object
has a `text`. With a text for the subject, and another component with the same identifier and no text, the declared
license object of the subject has the text as plain text, its concluded object has none, the other component has none,
and no component has the property `sbommark:licenseText`; the document is valid under the official CycloneDX 1.6
schema. This scenario is tested by the test of the same name (decisions D77 and D84).

**CycloneDxWriter_Write_ListedLicenseTextOfAReplacedLicense_NotWritten**: Three MIT packages have a text, the license of
the first is replaced by Apache-2.0 afterwards (its property remains), and the third names an entry whose hash is not
the hash of its text. Only the second package has a license text in the document. This scenario is tested by the test of
the same name (decision D84).
