// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.


using System.Security.Cryptography;

namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     The hash algorithms that the neutral model holds: the intersection of SPDX 2.3 and CycloneDX 1.6.
/// </summary>
/// <remarks>
///     The declaration order is the canonical order of hashes in the output. Algorithms outside the intersection
///     (SPDX: SHA224, MD2, MD4, MD6, ADLER32) are not representable; readers count them as unmapped data.
/// </remarks>
internal enum HashAlgorithmId
{
    /// <summary>MD5.</summary>
    Md5,

    /// <summary>SHA-1.</summary>
    Sha1,

    /// <summary>SHA-256.</summary>
    Sha256,

    /// <summary>SHA-384.</summary>
    Sha384,

    /// <summary>SHA-512.</summary>
    Sha512,

    /// <summary>SHA3-256.</summary>
    Sha3_256,

    /// <summary>SHA3-384.</summary>
    Sha3_384,

    /// <summary>SHA3-512.</summary>
    Sha3_512,

    /// <summary>BLAKE2b-256.</summary>
    Blake2b256,

    /// <summary>BLAKE2b-384.</summary>
    Blake2b384,

    /// <summary>BLAKE2b-512.</summary>
    Blake2b512,

    /// <summary>BLAKE3.</summary>
    Blake3,
}

/// <summary>
///     The content hashes of an element, keyed by algorithm, as lowercase hexadecimal text.
/// </summary>
/// <remarks>
///     <para>
///         The collection keeps at most one value per algorithm and enumerates in the canonical algorithm order, so
///         writers emit hashes deterministically. Values are validated on entry: an invalid value is rejected rather
///         than written into an SBOM that a consumer would refuse.
///     </para>
///     <para>
///         Named <c>ContentHashes</c> (the design's <c>HashSet</c>) to avoid confusion with
///         <see cref="HashSet{T}"/>. Not thread-safe for writes.
///     </para>
/// </remarks>
internal sealed class ContentHashes : IEnumerable<KeyValuePair<HashAlgorithmId, string>>
{
    /// <summary>
    ///     The size of the buffer used when streaming content through the hash algorithms.
    /// </summary>
    private const int BufferSize = 81920;

    /// <summary>
    ///     The values, sorted by the enumeration order of <see cref="HashAlgorithmId"/>.
    /// </summary>
    private readonly SortedDictionary<HashAlgorithmId, string> _values = [];

    /// <summary>
    ///     Gets the number of hashes held.
    /// </summary>
    public int Count => _values.Count;

    /// <summary>
    ///     Gets the hash value for an algorithm, or null when the collection has none.
    /// </summary>
    /// <param name="algorithm">The algorithm to look up.</param>
    /// <returns>The lowercase hexadecimal value, or null.</returns>
    public string? this[HashAlgorithmId algorithm] => _values.TryGetValue(algorithm, out var value) ? value : null;

    /// <summary>
    ///     Computes the SHA-1, SHA-256 and SHA-512 hashes of a stream in one pass.
    /// </summary>
    /// <remarks>
    ///     Payload files always get these three algorithms (the Model design): SPDX 2.x requires SHA-1, and SHA-256
    ///     and SHA-512 make sure SHA-1 is never the only hash. The stream is read to its end and not closed.
    /// </remarks>
    /// <param name="content">The readable stream to hash. Must not be null.</param>
    /// <returns>A new collection with the three hashes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="content"/> is null.</exception>
    public static ContentHashes ComputeFileHashes(Stream content)
    {
        ArgumentNullException.ThrowIfNull(content);

        // Feed every block to the three algorithms, so the content is read only once
#pragma warning disable S4790 // SPDX 2.x requires a SHA-1 checksum of every file; it identifies content, not security
        using var sha1 = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
#pragma warning restore S4790
        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var sha512 = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
        var buffer = new byte[BufferSize];
        int read;
        while ((read = content.Read(buffer, 0, buffer.Length)) > 0)
        {
            sha1.AppendData(buffer, 0, read);
            sha256.AppendData(buffer, 0, read);
            sha512.AppendData(buffer, 0, read);
        }

        // Record the digests as lowercase hexadecimal text
        return new ContentHashes
        {
            { HashAlgorithmId.Sha1, ToHex(sha1.GetHashAndReset()) },
            { HashAlgorithmId.Sha256, ToHex(sha256.GetHashAndReset()) },
            { HashAlgorithmId.Sha512, ToHex(sha512.GetHashAndReset()) },
        };
    }

    /// <summary>
    ///     The number of hexadecimal digits of the SHA-256 of a text that name a license text (see <see cref="TextDigest"/>).
    /// </summary>
    public const int TextDigestLength = 12;

    /// <summary>
    ///     Computes the short digest that names a license text: the first 12 lowercase hexadecimal digits of the SHA-256
    ///     of the UTF-8 bytes of the text.
    /// </summary>
    /// <remarks>
    ///     The one convention for the names of license texts, shared by the license file of a package
    ///     (<c>LicenseRef-sbommark-{id}-{digest}</c>) and the text that a decoration gives to one component
    ///     (<c>LicenseRef-sbommark-text-{id}-{digest}</c>), so that equal text always has the same name and a name can be
    ///     checked against its text. The digest names content, it is not a security control.
    /// </remarks>
    /// <param name="text">The text, in the form the document holds it. Must not be null.</param>
    /// <returns>The 12 digits.</returns>
    public static string TextDigest(string text) =>
        ToHex(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..TextDigestLength];

    /// <summary>
    ///     Converts bytes to lowercase hexadecimal text.
    /// </summary>
    /// <param name="bytes">The bytes to convert. Must not be null.</param>
    /// <returns>Two lowercase hexadecimal digits per byte.</returns>
    public static string ToHex(byte[] bytes)
    {
        const string digits = "0123456789abcdef";
        var chars = new char[bytes.Length * 2];
        for (var i = 0; i < bytes.Length; i++)
        {
            chars[2 * i] = digits[bytes[i] >> 4];
            chars[(2 * i) + 1] = digits[bytes[i] & 0xF];
        }

        return new string(chars);
    }

    /// <summary>
    ///     Adds or replaces the hash of an algorithm.
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <param name="value">The hexadecimal value, in any letter case.</param>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="value"/> is not hexadecimal or has the wrong length for the algorithm.
    /// </exception>
    public void Add(HashAlgorithmId algorithm, string value)
    {
        if (!TryAdd(algorithm, value))
        {
            throw new ArgumentException(
                $"The value is not a valid {algorithm} hash (hexadecimal of the expected length).",
                nameof(value));
        }
    }

    /// <summary>
    ///     Adds or replaces the hash of an algorithm when the value is valid.
    /// </summary>
    /// <remarks>
    ///     Readers use this method so that an invalid hash in a foreign document is skipped instead of failing the
    ///     load.
    /// </remarks>
    /// <param name="algorithm">The algorithm.</param>
    /// <param name="value">The hexadecimal value, in any letter case; null is rejected.</param>
    /// <returns>True when the value was valid and stored; otherwise false.</returns>
    public bool TryAdd(HashAlgorithmId algorithm, string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        if (normalized == null || !IsValid(algorithm, normalized))
        {
            return false;
        }

        _values[algorithm] = normalized;
        return true;
    }

    /// <summary>
    ///     Adds every hash of another collection that this collection does not hold yet.
    /// </summary>
    /// <param name="other">The collection to merge. Must not be null.</param>
    public void AddMissing(ContentHashes other)
    {
        foreach (var pair in other.Where(pair => !_values.ContainsKey(pair.Key)))
        {
            _values[pair.Key] = pair.Value;
        }
    }

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<HashAlgorithmId, string>> GetEnumerator() => _values.GetEnumerator();

    /// <inheritdoc/>
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    ///     Checks that a lowercase value is hexadecimal with the length of the algorithm's digest.
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <param name="value">The lowercase candidate value.</param>
    /// <returns>True when the value is valid.</returns>
    private static bool IsValid(HashAlgorithmId algorithm, string value)
    {
        // BLAKE3 has a variable output length; the others have a fixed digest size
        var lengthValid = algorithm == HashAlgorithmId.Blake3
            ? value.Length >= 64 && value.Length % 2 == 0
            : value.Length == ExpectedLength(algorithm);
        return lengthValid && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    }

    /// <summary>
    ///     Gets the number of hexadecimal digits of a fixed-size digest.
    /// </summary>
    /// <param name="algorithm">The algorithm (not BLAKE3).</param>
    /// <returns>The number of hexadecimal digits.</returns>
    private static int ExpectedLength(HashAlgorithmId algorithm) => algorithm switch
    {
        HashAlgorithmId.Md5 => 32,
        HashAlgorithmId.Sha1 => 40,
        HashAlgorithmId.Sha256 or HashAlgorithmId.Sha3_256 or HashAlgorithmId.Blake2b256 => 64,
        HashAlgorithmId.Sha384 or HashAlgorithmId.Sha3_384 or HashAlgorithmId.Blake2b384 => 96,
        _ => 128,
    };
}
