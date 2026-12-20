### NupkgExtractor

#### Verification Approach

`NupkgExtractor`, reached through its public entry point `NupkgSbom.Extract`, is verified with unit tests in
`Packaging/NupkgExtractorTests.cs`. The tests embed a generated document into a real `.nupkg` file with `VerifyFixture`,
extract into a temporary folder and read the sidecars back with `SbomDocument.Load` and `System.Text.Json`. The tests of
the namespace base embed an SPDX document whose namespace was rewritten with `System.Text.Json.Nodes`, the way that
another tool may have written it. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Both formats are written under the names of the package into a folder that is created, and the subject of each holds
  the SHA-512 of the package file.
- The CycloneDX file has the serial number of the embedded SBOM and version 2, and the SPDX file another namespace.
- The new SPDX namespace is under the base of the embedded namespace (the namespace without its last path segment),
  and under the default base `https://spdx.org/spdxdocs` when the embedded namespace has no valid http or https base.
- A namespace base that the caller gives wins for the SPDX file and leaves the CycloneDX file unchanged; an empty or
  blank base is not given; an invalid base is SBM3011 for any requested format, before the package is read, and
  nothing is written.
- A signed package gives the hash of its signed bytes, and two extractions give identical bytes.
- A format that is not embedded, a missing package, a missing format list or folder name are rejected and nothing is
  written.
- The package is byte-identical after an extraction.

#### Test Scenarios

**NupkgExtractor_Extract_BothFormats_SidecarsCarryPackageSha512**: The two files exist in a nested folder under their
names and each subject has the package hash. This scenario is tested by
`NupkgExtractor_Extract_BothFormats_SidecarsCarryPackageSha512`.

**NupkgExtractor_Extract_Sidecars_AreRevisionsOfEmbeddedSboms**: The CycloneDX serial number is that of the embedded
SBOM and its version goes from 1 to 2, and the SPDX namespace changes. This scenario is tested by
`NupkgExtractor_Extract_Sidecars_AreRevisionsOfEmbeddedSboms`.

**NupkgExtractor_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar**: A package whose SBOMs were generated under
`https://example.com/sbom` is extracted as SPDX; the namespaces of the embedded and the extracted document both start
with `https://example.com/sbom/Fixture.Lib-1.0.0-` and differ. This scenario is tested by
`NupkgExtractor_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar`.

**NupkgExtractor_Extract_ForeignNamespaceShapes_KeepParentBase**: An embedded SPDX document whose namespace is an
SbomMark namespace under a project base, an `sbom-tool` namespace (`{base}/{name}/{version}/{guid}`), a namespace with
a trailing slash, an `http` namespace with one path segment, or an SbomMark namespace under the default base gives a
sidecar namespace that is one segment below the parent of the embedded namespace (the default base for the last case,
as before). This scenario is tested by `NupkgExtractor_Extract_ForeignNamespaceShapes_KeepParentBase`.

**NupkgExtractor_Extract_PercentEncodedNamespace_KeepsBaseVerbatim**: An embedded namespace
`https://example.com/my%20sbom/Name-1.0-{uuid}` gives a sidecar namespace that starts with
`https://example.com/my%20sbom/Fixture.Lib-1.0.0-`; the base is kept as written and `%` is not encoded again (no `%25`).
This scenario is tested by `NupkgExtractor_Extract_PercentEncodedNamespace_KeepsBaseVerbatim`.

**NupkgExtractor_Extract_UnrecoverableNamespace_UsesDefaultBase**: An embedded SPDX document whose namespace has no path
segment (`https://example.com`, `https://example.com/`), is not an http or https URI (`urn:uuid:...`, `ftp://...`), or
has a query or a fragment gives a sidecar namespace under the default base `https://spdx.org/spdxdocs`. This scenario is
tested by `NupkgExtractor_Extract_UnrecoverableNamespace_UsesDefaultBase`.

**NupkgExtractor_Extract_NamespaceBaseOption_OverridesEmbeddedBase**: A package whose SBOMs were generated under
`https://example.com/embedded` is extracted with the namespace base of `SbomExtractOptions`
`https://example.com/release/`, given with surrounding white space and a trailing slash; the SPDX namespace starts with
`https://example.com/release/Fixture.Lib-1.0.0-`, and the CycloneDX file has the same bytes as an extraction without a
base. This scenario is tested by `NupkgExtractor_Extract_NamespaceBaseOption_OverridesEmbeddedBase`.

**NupkgExtractor_Extract_BlankNamespaceBase_KeepsEmbeddedBase**: A null, empty or blank namespace base of
`SbomExtractOptions` gives an SPDX file under the embedded base, with the same bytes as an extraction without the
argument. This scenario is tested by `NupkgExtractor_Extract_BlankNamespaceBase_KeepsEmbeddedBase`.

**NupkgExtractor_Extract_InvalidNamespaceBase_ErrorSbm3011WritesNothing**: An `ftp` base, a relative base, and a base
with a query or a fragment are each SBM3011, an error, for both formats, for CycloneDX alone and for a package that does
not exist (so the base is checked before the package is read); no folder is created and the package is unchanged. This
scenario is tested by `NupkgExtractor_Extract_InvalidNamespaceBase_ErrorSbm3011WritesNothing`.

**NupkgExtractor_Extract_SignedPackage_HashIsOfSignedBytes**: After a signature entry is added, the hash differs from
the hash of the unsigned package and equals that of the signed one. This scenario is tested by
`NupkgExtractor_Extract_SignedPackage_HashIsOfSignedBytes`.

**NupkgExtractor_Extract_Twice_IdenticalBytes**: Two extractions give the same bytes in every file. This scenario is
tested by `NupkgExtractor_Extract_Twice_IdenticalBytes`.

**NupkgExtractor_Extract_FormatNotEmbedded_ErrorSbm6001WritesNothing**: Asking for SPDX from a package that embeds only
CycloneDX is SBM6001 and no folder is created. This scenario is tested by
`NupkgExtractor_Extract_FormatNotEmbedded_ErrorSbm6001WritesNothing`.

**NupkgExtractor_Extract_BadInput_Rejected**: A package without SBOMs, a missing package, an empty format list, an empty
folder name and null arguments are rejected and nothing is written. This scenario is tested by
`NupkgExtractor_Extract_BadInput_Rejected`.

**NupkgExtractor_Extract_UndefinedFormat_RejectedWritesNothing**: A format value that is not defined, alone or mixed
with a defined one, throws `ArgumentOutOfRangeException` (not SBM6001) and nothing is written. This scenario is tested
by `NupkgExtractor_Extract_UndefinedFormat_RejectedWritesNothing`.

**NupkgExtractor_Extract_BothFormatsTwice_PackageBytesUnchanged**: Two extractions of a package into different folders,
one for both formats and one for SPDX only, leave the bytes of the package as they were. This scenario is tested by
`NupkgExtractor_Extract_BothFormatsTwice_PackageBytesUnchanged`.
