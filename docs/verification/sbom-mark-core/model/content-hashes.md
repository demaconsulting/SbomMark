### ContentHashes

#### Verification Approach

`ContentHashes` is verified with unit tests defined in `ContentHashesTests.cs`. The tests call the class directly;
`ComputeFileHashes` reads an in-memory `MemoryStream` and uses the real .NET `IncrementalHash` algorithms, whose
results are compared with published reference digests. No mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `ComputeFileHashes` returns exactly the SHA-1, SHA-256 and SHA-512 digests, equal to the FIPS 180 reference digests
  of the test message `abc`.
- A value with the wrong length or with non-hexadecimal digits is rejected (`Add` throws `ArgumentException`,
  `TryAdd` returns false) and is not stored.
- The hashes enumerate in the canonical algorithm order whatever the insertion order, with lowercase values.
- The digest that names a license text is the first 12 lowercase hexadecimal digits of the SHA-256 of its UTF-8 bytes
  (decision D84).

#### Test Scenarios

**ContentHashes_ComputeFileHashes_KnownBytes_MatchReferenceDigests**: `ComputeFileHashes` hashes a stream with the
bytes `abc`; the collection holds three hashes, and the SHA-1, SHA-256 and SHA-512 values equal the FIPS 180 reference
digests. This scenario is tested by `ContentHashes_ComputeFileHashes_KnownBytes_MatchReferenceDigests`.

**ContentHashes_Add_WrongLength_Rejected**: `Add` is called for SHA-256 with a value of SHA-1 length and throws
`ArgumentException`; `TryAdd` is called for SHA-1 with 40 non-hexadecimal characters and returns false; the collection
stays empty. This scenario is tested by `ContentHashes_Add_WrongLength_Rejected`.

**ContentHashes_Enumerate_AnyInsertOrder_CanonicalAlgorithmOrderLowercase**: A SHA-512 value and then a SHA-1 value
are added in uppercase digits; the enumeration yields SHA-1 before SHA-512, and the SHA-1 value is in lowercase. This
scenario is tested by `ContentHashes_Enumerate_AnyInsertOrder_CanonicalAlgorithmOrderLowercase`.

**ContentHashes_TextDigest_KnownText_First12DigitsOfSha256**: `TextDigest` of the text `abc` is `ba7816bf8f01`, the
first 12 digits of the FIPS 180 reference SHA-256; the same text gives the same digest and a different text another.
This scenario is tested by `ContentHashes_TextDigest_KnownText_First12DigitsOfSha256` (decision D84).
