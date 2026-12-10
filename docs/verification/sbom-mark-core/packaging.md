## Packaging

### Verification Approach

The `Packaging` subsystem is verified by integration tests defined in `PackagingSubsystemTests.cs`. Each test generates
a real SBOM document from the fixture package of the Generation tests with the helper `EmbedFixture` and embeds into
real `.nupkg` files in a temporary folder, with the real writers and the real file system. The tests that need a failure
after the copy is complete use the test seam of the embedder, which runs between the copy and the replacement. Nothing
is mocked. Verification and extraction are exercised the same way in `PackagingVerifyExtractSubsystemTests.cs`, with the
`VerifyFixture` (a package that embeds its SBOMs and helpers that tamper with it). The units are verified in their own
documents: see *NupkgEmbedder Verification*, *NupkgVerifier Verification* and *NupkgExtractor Verification*, and the
public facade in *NupkgSbom Verification*; the system behavior is verified in the system tests (see *SbomMarkCore
Verification*).

### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted at the end of each
test. Windows and Linux differ in how a file is locked; both are exercised in CI.

### Acceptance Criteria

- All integration tests pass with zero failures.
- A package that another process holds is refused with SBM5009 and is left as it was, with no temporary file.
- A failure or a cancellation after the copy is complete leaves the original package byte-identical and no temporary
  file.
- Two embeddings of the same document into copies of one package give identical package bytes.
- Foreign `_manifest/` entries are kept with one SBM5006 warning; a signed package is refused with SBM5007.
- A package that was changed, extended and reduced after embedding gives one SBM6002, SBM6003 and SBM6004 finding, and
  one that was not changed gives none (the verify tests of `PackagingVerifyExtractSubsystemTests.cs`).
- An extraction leaves the package as it was and gives sidecars that load, save and verify again.

### Test Scenarios

**PackagingSubsystem_Embed_LockedPackage_ErrorSbm5009**: Another reader holds the package without sharing; embedding
fails with exactly SBM5009, and the package is as it was. This scenario is tested by
`PackagingSubsystem_Embed_LockedPackage_ErrorSbm5009`.

**PackagingSubsystem_Embed_ConcurrentEmbed_SecondRefusedWhileFirstHoldsLock**: The first embedding pauses before it
replaces the package; a second embedding fails with SBM5009; the first then completes and the package holds the SBOM.
This scenario is tested by `PackagingSubsystem_Embed_ConcurrentEmbed_SecondRefusedWhileFirstHoldsLock`.

**PackagingSubsystem_Embed_Cancelled_OriginalIntactTempRemoved**: The token is cancelled after the copy is complete;
`OperationCanceledException` is thrown, the package is as it was and no temporary file is left. This scenario is tested
by `PackagingSubsystem_Embed_Cancelled_OriginalIntactTempRemoved`.

**PackagingSubsystem_Embed_FailureBeforeReplace_OriginalIntactTempRemoved**: A failure while the temporary file exists
(which the test asserts) leaves the package as it was and removes the file. This scenario is tested by
`PackagingSubsystem_Embed_FailureBeforeReplace_OriginalIntactTempRemoved`.

**PackagingSubsystem_Embed_Twice_IdenticalPackageBytes**: Two copies of one package, embedded with the SBOMs and the
notices, have identical bytes. This scenario is tested by `PackagingSubsystem_Embed_Twice_IdenticalPackageBytes`.

**PackagingSubsystem_ExistingSpdx22Manifest_KeptWithWarning**: A package with the SPDX 2.2 manifest of Microsoft's
tooling and its `.sha256` file keeps both entries byte for byte, gets the SbomMark entries, and one SBM5006 warning
counts the two foreign entries. This scenario is tested by `PackagingSubsystem_ExistingSpdx22Manifest_KeptWithWarning`.

**PackagingSubsystem_SignedPackage_ErrorSbm5007**: A package with a `.signature.p7s` entry is refused with SBM5007 and
is as it was. This scenario is tested by `PackagingSubsystem_SignedPackage_ErrorSbm5007`.

**PackagingSubsystem_Verify_ChangedExtraAndMissingFile_OneFindingEach**: Defined in
`PackagingVerifyExtractSubsystemTests.cs`. After embedding, the nuspec is replaced, a file is removed and one is added;
the findings are SBM6002, SBM6003 and SBM6004, each once and each an error. This scenario is tested by
`PackagingSubsystem_Verify_ChangedExtraAndMissingFile_OneFindingEach`.

**PackagingSubsystem_Verify_EmbeddedTwice_NoFindings**: After a second embedding with the notices, the package still
verifies. This scenario is tested by `PackagingSubsystem_Verify_EmbeddedTwice_NoFindings`.

**PackagingSubsystem_Extract_Sidecars_PackageUnchangedAndSidecarsRoundTrip**: After an extraction, the package bytes are
as they were and every sidecar loads and saves to the same bytes. This scenario is tested by
`PackagingSubsystem_Extract_Sidecars_PackageUnchangedAndSidecarsRoundTrip`.
