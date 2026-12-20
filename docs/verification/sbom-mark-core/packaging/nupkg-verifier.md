### NupkgVerifier

#### Verification Approach

`NupkgVerifier`, reached through its public entry points `NupkgSbom.ReadEmbedded` and `NupkgSbom.Verify`, is verified
with unit tests in `Packaging/NupkgVerifierTests.cs`. The tests generate a real `SbomDocument`, embed it into a real
`.nupkg` file in a temporary folder with the helper `VerifyFixture`, tamper with the package with
`System.IO.Compression` and verify again. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- An untouched package, and a signed one, have no findings.
- A changed, an extra and a missing file are SBM6002, SBM6003 and SBM6004, each naming the file, and a file that both
  embedded SBOMs get wrong is one occurrence.
- Two embedded SBOMs that list different hashes are SBM6005.
- A package without an SBOM is SBM6001; a supplied SBOM is compared with the payload; a foreign manifest is read when
  the owned entries are absent.
- A missing package, a file that is not a zip archive, an empty path and an invalid embedded SBOM are rejected.
- Many files of one kind of difference are one finding that gives their number and names five of them, and the package
  is byte-identical after a verification.

#### Test Scenarios

**NupkgVerifier_Verify_UntouchedPackage_NoFindings**: A package that embeds its SBOMs is verified without a finding.
This scenario is tested by `NupkgVerifier_Verify_UntouchedPackage_NoFindings`.

**NupkgVerifier_Verify_ProvenanceSentenceOf010_NoFindingsAndReadBackUnchanged**: A package whose embedded SBOM holds the
`sbommark:sourceSbom` sentence that SbomMark 0.1.0 wrote is verified without a finding, and the readers of both formats
give the sentence back unchanged (decision D63: the property is text, not parsed). This scenario is tested by
`NupkgVerifier_Verify_ProvenanceSentenceOf010_NoFindingsAndReadBackUnchanged`.

**NupkgVerifier_Verify_ChangedFile_ErrorSbm6002NamesFile**: After a file is replaced, one SBM6002 error names the file.
This scenario is tested by `NupkgVerifier_Verify_ChangedFile_ErrorSbm6002NamesFile`.

**NupkgVerifier_Verify_ChangedFile_ReportedOnceForBothSboms**: The changed file is counted once, although both embedded
SBOMs are wrong. This scenario is tested by `NupkgVerifier_Verify_ChangedFile_ReportedOnceForBothSboms`.

**NupkgVerifier_Verify_ExtraFile_ErrorSbm6003**: An entry added after embedding is SBM6003 and names the entry. This
scenario is tested by `NupkgVerifier_Verify_ExtraFile_ErrorSbm6003`.

**NupkgVerifier_Verify_MissingFile_ErrorSbm6004**: A deleted entry is SBM6004 and names the entry. This scenario is
tested by `NupkgVerifier_Verify_MissingFile_ErrorSbm6004`.

**NupkgVerifier_Verify_NoSbom_ErrorSbm6001**: A package without an embedded SBOM gives SBM6001 and nothing else, and
`ReadEmbedded` gives null. This scenario is tested by `NupkgVerifier_Verify_NoSbom_ErrorSbm6001`.

**NupkgVerifier_Verify_SbomsDisagree_ErrorSbm6005**: After the SPDX SBOM records other hashes for a file, SBM6005 names
the file. This scenario is tested by `NupkgVerifier_Verify_SbomsDisagree_ErrorSbm6005`.

**NupkgVerifier_Verify_SignedPackage_NoFindings**: A package with a signature entry verifies, because the signature is
not payload. This scenario is tested by `NupkgVerifier_Verify_SignedPackage_NoFindings`.

**NupkgVerifier_Verify_SuppliedDocument_ComparesPayload**: A document that the caller supplies matches the package, and
no longer does after an entry is added. This scenario is tested by
`NupkgVerifier_Verify_SuppliedDocument_ComparesPayload`.

**NupkgVerifier_Verify_BadInput_Rejected**: A null or empty path, a missing package, a file that is not a zip archive
and an embedded entry that is not an SBOM are rejected, the last with the entry as location. This scenario is tested by
`NupkgVerifier_Verify_BadInput_Rejected`.

**NupkgVerifier_ReadEmbedded_Package_ReturnsCycloneDx**: The embedded SBOM that is read back is the CycloneDX one and
describes the package. This scenario is tested by `NupkgVerifier_ReadEmbedded_Package_ReturnsCycloneDx`.

**NupkgVerifier_ReadEmbedded_ForeignManifestOnly_ReturnsThatSbom**: With only a foreign manifest entry, that SBOM is
read and verified against. This scenario is tested by `NupkgVerifier_ReadEmbedded_ForeignManifestOnly_ReturnsThatSbom`.

**NupkgVerifier_Verify_ManyExtraFiles_OneFindingWithFiveExamples**: Eight files that the SBOMs do not list give one
SBM6003 finding whose message gives the number 8 and names the first five files in order, and not the sixth. This
scenario is tested by `NupkgVerifier_Verify_ManyExtraFiles_OneFindingWithFiveExamples`.

**NupkgVerifier_Verify_PackageBytes_UnchangedAfterVerification**: The bytes of the package are compared before and after
a verification that finds nothing and one that finds an extra file; both are identical. This scenario is tested by
`NupkgVerifier_Verify_PackageBytes_UnchangedAfterVerification`.

**NupkgVerifier_UnreadableEntries_ThrowSbm3007**: A package with embedded SBOMs whose entries are then marked as
encrypted is read, verified against its own SBOMs and against a supplied document, and extracted. On .NET 11, whose zip
reader refuses an encrypted entry with `NotSupportedException`, each operation fails with one SBM3007 and no output
folder is written; on .NET 10, whose zip reader ignores the flag, each operation completes. This scenario is tested by
`NupkgVerifier_UnreadableEntries_ThrowSbm3007`.

**NupkgVerifier_ReadEmbedded_SbomLargerThanLimit_ThrowsSbm3007**: A package whose only SBOM entry expands to one byte
more than 16 MiB is read and verified; each fails with one SBM3007 whose message names the entry and the limit of 16
MiB. This scenario is tested by `NupkgVerifier_ReadEmbedded_SbomLargerThanLimit_ThrowsSbm3007`.

**NupkgVerifier_ReadEmbedded_OwnedSbomsWithOversizeOther_ReadsOwnedOnly**: A package with both owned SBOMs and an SBOM
of another tool that expands to one byte more than 16 MiB is read, verified and extracted; each succeeds, the
verification has no finding and the extraction writes both files, because the other SBOM is never read. This scenario is
tested by `NupkgVerifier_ReadEmbedded_OwnedSbomsWithOversizeOther_ReadsOwnedOnly`.

**NupkgVerifier_ReadEmbedded_OtherSbomsBeyondTotalLimit_ThrowsSbm3007**: A package without owned SBOMs whose three other
SBOMs expand to 12 MiB each is read and verified; each fails with one SBM3007 whose message names the total limit of
32 MiB. This scenario is tested by `NupkgVerifier_ReadEmbedded_OtherSbomsBeyondTotalLimit_ThrowsSbm3007`.

**NupkgVerifier_ReadEmbedded_TooManyOtherSboms_ThrowsSbm3007**: A package without owned SBOMs with 33 small other SBOMs,
which are not valid SBOMs, is read and verified; each fails with one SBM3007 whose message names the limit of 32 SBOMs,
not with the error of an invalid SBOM. This scenario is tested by
`NupkgVerifier_ReadEmbedded_TooManyOtherSboms_ThrowsSbm3007`.
