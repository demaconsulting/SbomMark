### NupkgSbom

#### Verification Approach

`NupkgSbom` is verified with unit tests in `Api/NupkgSbomTests.cs`. The tests call the four public methods of the facade
on real `.nupkg` files in a temporary folder, which the `EmbedFixture` and `VerifyFixture` helpers of the Packaging
tests create from the fixture package of the Generation tests, with the real writers and the real file system. They
prove that each method does its work through the facade and that the facade checks its arguments; the behavior behind
each method (atomic replacement, comparison rules, sidecar contents) is verified by the tests of the Packaging units
(see *NupkgEmbedder Verification*, *NupkgVerifier Verification* and *NupkgExtractor Verification*), which reach the
units through this facade as well. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted at the end of each
test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A package without an embedded SBOM reads as null, and after `Embed` the embedded document is read back with the same
  subject.
- A consistent package verifies without findings against its embedded SBOMs and against a supplied document, and a
  changed payload file is reported by both forms.
- `Extract` writes one file per requested format into a folder that it creates, and passes the namespace base of
  `SbomExtractOptions` to the extraction; default options extract as without options.
- Every method rejects a null argument with `ArgumentNullException` and an empty package path with `ArgumentException`,
  before it touches the package.

#### Test Scenarios

**NupkgSbom_EmbedAndReadEmbedded_EmbeddedDocument_ReadBack**: A package that embeds nothing reads as null; after `Embed`
the embedded SBOM reads back as a document of the same subject, and the embedding reports no error. This scenario is
tested by `NupkgSbom_EmbedAndReadEmbedded_EmbeddedDocument_ReadBack`.

**NupkgSbom_Verify_EmbeddedAndSuppliedDocument_ReportsNoFindingsThenTamper**: A package that embeds its SBOMs has no
findings, either against its embedded SBOMs or against a supplied document; after a payload file is replaced, both forms
report SBM6002. This scenario is tested by `NupkgSbom_Verify_EmbeddedAndSuppliedDocument_ReportsNoFindingsThenTamper`.

**NupkgSbom_Extract_BothFormats_WritesOneFilePerFormat**: Extracting both formats into a folder that does not exist
writes a `.cdx.json` file and a `.spdx.json` file. This scenario is tested by
`NupkgSbom_Extract_BothFormats_WritesOneFilePerFormat`.

**NupkgSbom_Extract_NamespaceBase_WritesSpdxUnderBase**: Extracting SPDX with `SbomExtractOptions.NamespaceBase`
`https://example.com/facade` writes one file whose namespace starts with that base followed by `/`. This scenario is
tested by `NupkgSbom_Extract_NamespaceBase_WritesSpdxUnderBase`.

**NupkgSbom_Extract_DefaultOptions_SameBytesAsWithoutOptions**: Default `SbomExtractOptions` have no namespace base, and
extracting both formats of a package embedded under `https://example.com/embedded` with them writes the same bytes as
the overload without options; the SPDX namespace stays under the embedded base. This scenario is tested by
`NupkgSbom_Extract_DefaultOptions_SameBytesAsWithoutOptions`.

**NupkgSbom_Methods_NullAndEmptyArguments_Rejected**: Every null argument of `Embed`, `ReadEmbedded`, `Verify` (both
overloads) and `Extract` (both overloads, and a null `SbomExtractOptions`) throws `ArgumentNullException`, and an empty
package path throws `ArgumentException`. This scenario is tested by `NupkgSbom_Methods_NullAndEmptyArguments_Rejected`.
