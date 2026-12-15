### NupkgEmbedder

#### Verification Approach

`NupkgEmbedder`, reached through its public entry point `NupkgSbom.Embed`, is verified with unit tests in
`Packaging/NupkgEmbedderTests.cs`. The tests generate a real `SbomDocument` from the `PackageFixture` scenarios with the
helper `EmbedFixture` and embed into real `.nupkg` files in a temporary folder; they read the result back with
`System.IO.Compression`. Nothing is mocked. The failure, locking and determinism behavior as a whole is verified by the
Packaging subsystem tests (see *Packaging Verification*).

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Both SBOMs are added at their fixed paths after the existing entries, which keep their bytes and their order.
- The embedded bytes are those of `SbomDocument.Save`, and the notices are written only when asked.
- The new entries have the time of the nuspec entry rounded down to an even second.
- A symbol package, an empty format list, a missing package and a file that is not a zip archive are rejected, and the
  package is left as it was.
- A stale temporary file is removed with SBM5010 and a fresh one is left alone.
- The changed copy is written beside the package and replaces it; a failure, a cancellation and a lock by another
  process leave the package as it was; entries that are not owned keep their bytes and metadata.

#### Test Scenarios

**NupkgEmbedder_Embed_AddsBothSboms_KeepsOtherEntries**: After embedding, the package has two more entries, the
CycloneDX and the SPDX SBOM in that order, and the original entries have the same names, order and content. This
scenario is tested by `NupkgEmbedder_Embed_AddsBothSboms_KeepsOtherEntries`.

**NupkgEmbedder_Embed_EmbeddedBytes_EqualSavedBytes**: The embedded SPDX entry is byte-identical to the stream that
`SbomDocument.Save` writes. This scenario is tested by `NupkgEmbedder_Embed_EmbeddedBytes_EqualSavedBytes`.

**NupkgEmbedder_Embed_Notices_AddsNoticesEntry**: With `Notices` set, the package has the notices entry, which has no
byte order mark and no carriage return and starts with a level-1 title; without it, the package has none. This scenario
is tested by `NupkgEmbedder_Embed_Notices_AddsNoticesEntry`.

**NupkgEmbedder_Embed_OneFormat_EmbedsOnlyThatFormat**: With only CycloneDX requested, the SPDX entry is not written.
This scenario is tested by `NupkgEmbedder_Embed_OneFormat_EmbedsOnlyThatFormat`.

**NupkgEmbedder_Embed_EntryTime_CopiesNuspecTimeRoundedToTwoSeconds**: With a nuspec entry time of 07:08:09, the new
entries have the time 07:08:08. This scenario is tested by
`NupkgEmbedder_Embed_EntryTime_CopiesNuspecTimeRoundedToTwoSeconds`.

**NupkgEmbedder_Embed_Twice_ReplacesOwnedEntries**: Embedding again replaces the owned entries: each exists once and the
package bytes are those of the first embedding. This scenario is tested by
`NupkgEmbedder_Embed_Twice_ReplacesOwnedEntries`.

**NupkgEmbedder_Embed_SymbolPackage_Refused**: A `.snupkg` and a `.symbols.nupkg` are refused with
`ArgumentException` and keep their bytes. This scenario is tested by `NupkgEmbedder_Embed_SymbolPackage_Refused`.

**NupkgEmbedder_Embed_BadInput_Rejected**: An empty format list and an empty path throw `ArgumentException`, a null
document throws `ArgumentNullException`, and a missing package is SBM3007. This scenario is tested by
`NupkgEmbedder_Embed_BadInput_Rejected`.

**NupkgEmbedder_Embed_UndefinedFormat_RejectedPackageUntouched**: A format value that is not defined, alone or mixed
with a defined one, throws `ArgumentOutOfRangeException` and the package bytes are unchanged; a duplicate of a defined
format is accepted. This scenario is tested by `NupkgEmbedder_Embed_UndefinedFormat_RejectedPackageUntouched`.

**NupkgEmbedder_Embed_NotAZipArchive_ErrorSbm3007**: A text file named `.nupkg` is SBM3007 and is left as it was, with
no temporary file. This scenario is tested by `NupkgEmbedder_Embed_NotAZipArchive_ErrorSbm3007`.

**NupkgEmbedder_Embed_StaleTemporaryFile_RemovedWithInformation**: A temporary file older than the package is deleted
and reported as SBM5010 (information); one newer than the package is left. This scenario is tested by
`NupkgEmbedder_Embed_StaleTemporaryFile_RemovedWithInformation`.

**NupkgEmbedder_Embed_Success_CopyBesidePackageReplacesItLeavingNoTemporaryFile**: The folder is inspected while the
copy is complete and before it replaces the package: one temporary file exists beside the package; afterward none exists
and the package holds the SBOMs. This scenario is tested by
`NupkgEmbedder_Embed_Success_CopyBesidePackageReplacesItLeavingNoTemporaryFile`.

**NupkgEmbedder_Embed_LockedPackage_ErrorSbm5009**: A package that another reader holds without sharing is refused with
SBM5009 and is byte-identical afterwards. This scenario is tested by `NupkgEmbedder_Embed_LockedPackage_ErrorSbm5009`.

**NupkgEmbedder_Embed_FailureOrCancellation_OriginalIntactTempRemoved**: A failure and a cancellation after the copy
exists each leave the package byte-identical and no temporary file. This scenario is tested by
`NupkgEmbedder_Embed_FailureOrCancellation_OriginalIntactTempRemoved`.

**NupkgEmbedder_Embed_UnownedEntries_PreserveBytesAndMetadata**: After the embedding, every original entry is present in
the same order with the same name, time stamp, sizes, attributes; two entries follow. This scenario is tested by
`NupkgEmbedder_Embed_UnownedEntries_PreserveBytesAndMetadata`.
