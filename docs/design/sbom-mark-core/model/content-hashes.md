### ContentHashes

![Model Structure](ModelView.svg)

#### Purpose

`ContentHashes` holds the content hashes of one element of the model, keyed by hash algorithm, as lowercase
hexadecimal text. Its single responsibility is to keep at most one valid value per algorithm, to enumerate the values
in the canonical algorithm order so that the writers emit hashes deterministically, and to compute the SHA-1, SHA-256
and SHA-512 hashes of payload content in one streaming pass.

The unit is in `ContentHashes.cs`, which also holds the `HashAlgorithmId` enumeration. The design names `HashSet` and
`HashAlgorithm` were changed to `ContentHashes` and `HashAlgorithmId` to avoid confusion with
`System.Collections.Generic.HashSet<T>` and `System.Security.Cryptography.HashAlgorithm`.

#### Data Model

**HashAlgorithmId**: `enum` — the hash algorithms that the neutral model holds, the intersection of SPDX 2.3 and
CycloneDX 1.6: `Md5`, `Sha1`, `Sha256`, `Sha384`, `Sha512`, `Sha3_256`, `Sha3_384`, `Sha3_512`, `Blake2b256`,
`Blake2b384`, `Blake2b512` and `Blake3`. The declaration order is the canonical order of hashes in the output.
Algorithms outside the intersection (SPDX: SHA224, MD2, MD4, MD6, ADLER32) are not representable; the readers count
them as unmapped data (see *SbomModel Design*).

**BufferSize**: `const int` — 81920, the size of the buffer used to stream content through the hash algorithms.

**_values**: `SortedDictionary<HashAlgorithmId, string>` — the values, sorted by the enumeration order of
`HashAlgorithmId`.

**Count**: `int` (derived) — the number of hashes held.

**Indexer** `this[HashAlgorithmId]`: `string?` (derived) — the value of an algorithm, or null when the collection has
none.

Invariants:

- At most one value is held per algorithm.
- Every value is lowercase hexadecimal text with the digest length of its algorithm: 32 digits for MD5, 40 for SHA-1,
  64 for SHA-256, SHA3-256 and BLAKE2b-256, 96 for SHA-384, SHA3-384 and BLAKE2b-384, and 128 for SHA-512, SHA3-512 and
  BLAKE2b-512. BLAKE3 has a variable output length, so its value has an even number of at least 64 digits.

The class is not thread-safe for writes.

#### Key Methods

**ComputeFileHashes**: Computes the SHA-1, SHA-256 and SHA-512 hashes of a stream in one pass.

- *Parameters*: `Stream content` — the readable stream to hash.
- *Returns*: `ContentHashes` — a new collection with the three hashes.
- *Preconditions*: `content` is not null and readable.
- *Postconditions*: The stream is read to its end and is not closed.

Three `IncrementalHash` instances are created; every block read from the stream is appended to all three, so the
content is read only once. The digests are recorded as lowercase hexadecimal text. Payload files always get these
three algorithms: SPDX 2.x requires SHA-1, and SHA-256 and SHA-512 make sure SHA-1 is never the only hash.

**ToHex**: Converts bytes to lowercase hexadecimal text.

- *Parameters*: `byte[] bytes` — the bytes to convert.
- *Returns*: `string` — two lowercase hexadecimal digits per byte.
- *Preconditions*: `bytes` is not null.
- *Postconditions*: None (pure function).

**TextDigest**: Computes the short digest that names a license text (decision D84).

- *Parameters*: `string text` — the text as the model holds it.
- *Returns*: `string` — the first 12 lowercase hexadecimal digits of the SHA-256 of the UTF-8 bytes of the text.
- *Preconditions*: `text` is not null.
- *Postconditions*: None (pure function). It is the one convention for the names of license texts: the license file of
  a package (`LicenseRef-sbommark-{id}-{digest}`) and the text of a component (`SbomModel.LicenseTextEntryId`) use it.

**Add**: Adds or replaces the hash of an algorithm.

- *Parameters*: `HashAlgorithmId algorithm`; `string value` — the hexadecimal value in any letter case.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: The trimmed, lowercased value is stored for the algorithm, replacing any previous value.

Delegates to `TryAdd` and throws when `TryAdd` rejects the value.

**TryAdd**: Adds or replaces the hash of an algorithm when the value is valid.

- *Parameters*: `HashAlgorithmId algorithm`; `string? value` — the hexadecimal value in any letter case.
- *Returns*: `bool` — true when the value was valid and stored; false otherwise.
- *Preconditions*: None.
- *Postconditions*: On true, the trimmed, lowercased value is stored; on false, the collection is unchanged.

The value is trimmed and lowercased with the invariant culture and then checked against the length rule of the
algorithm and the hexadecimal digit set. The readers use this method so that an invalid hash in a foreign document is
skipped instead of failing the load.

**AddMissing**: Adds every hash of another collection that this collection does not hold yet.

- *Parameters*: `ContentHashes other` — the collection to merge.
- *Returns*: `void`.
- *Preconditions*: `other` is not null.
- *Postconditions*: Existing values are kept; the values of the other algorithms are copied (they are already valid).

**GetEnumerator**: Enumerates the (algorithm, value) pairs in the canonical algorithm order, whatever the insertion
order.

#### Error Handling

- `ComputeFileHashes` throws `ArgumentNullException` when `content` is null; exceptions of the stream propagate to the
  caller.
- `Add` throws `ArgumentException` (parameter `value`) with the message "The value is not a valid {algorithm} hash
  (hexadecimal of the expected length)." for a value that is not hexadecimal or has the wrong length.
- `TryAdd` never throws; it returns false for a null or invalid value. The readers count a rejected value in the
  `invalid hashes` category of `UnmappedCounts`.

#### Dependencies

- **.NET BCL** — `IncrementalHash` and `HashAlgorithmName` from `System.Security.Cryptography`, `Stream` and
  `SortedDictionary<TKey, TValue>`.

The unit uses no other unit and no third-party library.

#### Callers

- **SbomModel** — `Component.Hashes`, `FileEntry.Hashes` and `DistributionRef.Hashes` are `ContentHashes`.
- **Formats** — `CycloneDxReader` and `SpdxReader` fill the hashes with `TryAdd`; `CycloneDxWriter` and `SpdxWriter`
  enumerate them; `SpdxWriter` also uses `ToHex` for the package verification code and the key hash of the SPDXIDs
  (see *Formats Design*).
- **SbomIdentity** — `Uuid5` formats the UUID bytes with `ToHex`.
- **Generation** — `PayloadReader` computes the payload file hashes with `ComputeFileHashes` (see *PayloadReader
  Design*), `GenerationEngine` and `DependencyClassifier` compare and record them, and `LicenseResolver` uses
  `TextDigest` for the license identifier hash.
- **SbomModel** also uses `TextDigest` for the names of the license texts of components.
