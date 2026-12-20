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
- Owned entries are replaced once and every other entry keeps its bytes; a symbol package is refused and left as it was.
- Verification and extraction never change the package, and a signed package verifies without a finding.
- The extracted sidecars carry the SHA-512 of the package, keep the CycloneDX serial number with an incremented version
  and have a new SPDX namespace under the namespace base of the embedded document, with the same bytes on every run.
- A namespace base that the caller gives places the SPDX sidecar under it, and an invalid one is SBM3011 with nothing
  written.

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

**PackagingSubsystem_Embed_OwnedEntries_ReplacedOnceOthersKeptByteForByte**: A package with a foreign entry is embedded
into twice, the second time with the notices; each owned entry exists once, the notices entry is added, and every other
entry keeps its name, order and bytes. This scenario is tested by
`PackagingSubsystem_Embed_OwnedEntries_ReplacedOnceOthersKeptByteForByte`.

**PackagingSubsystem_Embed_SymbolPackage_Refused**: A copy of the package under the name of a symbol package
(`.snupkg`) is refused with an `ArgumentException` and is byte-identical afterwards. This scenario is tested by
`PackagingSubsystem_Embed_SymbolPackage_Refused`.

**PackagingSubsystem_Verify_PackageBytes_UnchangedAndSignedVerifies**: A package that was signed after the embedding
verifies without a finding; after a file is added it gives SBM6003; neither verification changes the bytes of the
package. This scenario is tested by `PackagingSubsystem_Verify_PackageBytes_UnchangedAndSignedVerifies`.

**PackagingSubsystem_Extract_Sidecars_CarryPackageHashAndRevisionMetadata**: Both sidecars carry the SHA-512 of the
package file as the hash of the subject; the extracted CycloneDX document has the serial number of the embedded one and
its version plus one, and the extracted SPDX document has another namespace. This scenario is tested by
`PackagingSubsystem_Extract_Sidecars_CarryPackageHashAndRevisionMetadata`.

**PackagingSubsystem_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar**: A package whose SBOMs were generated under a
namespace base is extracted twice; the namespaces of the embedded and the extracted SPDX document both start with the
base followed by `/` and differ, the CycloneDX sidecar keeps the serial number of the embedded document, and both runs
give the same bytes (decision D72). This scenario is tested by
`PackagingSubsystem_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar`.

**PackagingSubsystem_Extract_NamespaceBaseOption_SetsBaseOrRejectsInvalid**: A package whose SBOMs were generated under
one base is extracted with the namespace base of `SbomExtractOptions` `https://example.com/releases/1.0.0`; the SPDX
sidecar namespace starts with that base followed by `/Fixture.Lib-1.0.0-` and its subject carries the SHA-512 of the
package. The base `file:///tmp/sbom` is SBM3011 and no folder is created. This scenario is tested by
`PackagingSubsystem_Extract_NamespaceBaseOption_SetsBaseOrRejectsInvalid`.

**PackagingSubsystem_Read_EmbeddedSbomBeyondLimit_RejectedSbm3007**: A package whose SPDX SBOM expands to one byte more
than 16 MiB is read, verified and extracted, also under the namespace base of `SbomExtractOptions`; each operation
fails with one SBM3007 and the extraction writes no folder.
This scenario is tested by `PackagingSubsystem_Read_EmbeddedSbomBeyondLimit_RejectedSbm3007`.

**PackagingSubsystem_Read_UnreadableEntries_RejectedSbm3007**: A package with embedded SBOMs whose entries are marked as
encrypted is read, verified and extracted, also under the namespace base of `SbomExtractOptions`; on .NET 11 each
operation fails with one SBM3007 and the extractions write no folder, and on .NET 10, whose zip reader ignores the flag,
each completes. This scenario is tested by
`PackagingSubsystem_Read_UnreadableEntries_RejectedSbm3007`.

**PackagingSubsystem_Read_ManyEmbeddedSboms_OnlyUsedReadOrRejectedSbm3007**: A package with both owned SBOMs and an SBOM
of another tool that expands beyond 16 MiB is read, verified and extracted without a finding or an error, and a package
without owned SBOMs whose three other SBOMs of 12 MiB each are beyond 32 MiB in total is read, verified and extracted,
also under the namespace base of `SbomExtractOptions`; each operation on it fails with one SBM3007 and the extraction
writes no folder. This scenario is tested by `PackagingSubsystem_Read_ManyEmbeddedSboms_OnlyUsedReadOrRejectedSbm3007`.
