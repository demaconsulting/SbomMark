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


using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Model;

/// <summary>
///     Unit tests for the <see cref="ContentHashes"/> class.
/// </summary>
public class ContentHashesTests
{
    /// <summary>
    ///     Proves that the file hashes of known bytes match the published reference digests of "abc".
    /// </summary>
    [Fact]
    public void ContentHashes_ComputeFileHashes_KnownBytes_MatchReferenceDigests()
    {
        // Arrange: the FIPS 180 test message "abc"
        using var stream = new MemoryStream("abc"u8.ToArray());

        // Act: compute the file hashes
        var hashes = ContentHashes.ComputeFileHashes(stream);

        // Assert: SHA-1, SHA-256 and SHA-512 match the reference digests
        Assert.Equal(3, hashes.Count);
        Assert.Equal("a9993e364706816aba3e25717850c26c9cd0d89d", hashes[HashAlgorithmId.Sha1]);
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hashes[HashAlgorithmId.Sha256]);
        Assert.Equal(
            "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd" +
            "454d4423643ce80e2a9ac94fa54ca49f",
            hashes[HashAlgorithmId.Sha512]);
    }

    /// <summary>
    ///     Proves that a value with the wrong length for its algorithm is rejected.
    /// </summary>
    [Fact]
    public void ContentHashes_Add_WrongLength_Rejected()
    {
        // Arrange: an empty collection
        var hashes = new ContentHashes();

        // Act / Assert: a SHA-256 value of SHA-1 length is rejected and not stored
        Assert.Throws<ArgumentException>(() => hashes.Add(HashAlgorithmId.Sha256, "a9993e364706816aba3e25717850c26c9cd0d89d"));
        Assert.False(hashes.TryAdd(HashAlgorithmId.Sha1, new string('z', 40)));
        Assert.Equal(0, hashes.Count);
    }

    /// <summary>
    ///     Proves that values are stored in lowercase and enumerate in the canonical algorithm order.
    /// </summary>
    [Fact]
    public void ContentHashes_Enumerate_AnyInsertOrder_CanonicalAlgorithmOrderLowercase()
    {
        // Arrange: hashes added in reverse order with uppercase digits
        var hashes = new ContentHashes
        {
            { HashAlgorithmId.Sha512, new string('A', 128) },
            { HashAlgorithmId.Sha1, new string('B', 40) },
        };

        // Act: enumerate the hashes
        var entries = hashes.ToList();

        // Assert: canonical order and lowercase values
        Assert.Equal([HashAlgorithmId.Sha1, HashAlgorithmId.Sha512], entries.Select(e => e.Key));
        Assert.Equal(new string('b', 40), entries[0].Value);
    }

    /// <summary>
    ///     Proves that the digest that names a license text is the first 12 lowercase hexadecimal digits of the SHA-256 of
    ///     the UTF-8 bytes of the text (the FIPS 180 reference digest of <c>abc</c> starts with <c>ba7816bf8f01</c>), that
    ///     equal texts give one digest, and that a different text gives another.
    /// </summary>
    [Fact]
    public void ContentHashes_TextDigest_KnownText_First12DigitsOfSha256()
    {
        // Act
        var digest = ContentHashes.TextDigest("abc");

        // Assert: the reference digits, stable for equal text, and different for another text
        Assert.Equal("ba7816bf8f01", digest);
        Assert.Equal(digest, ContentHashes.TextDigest("abc"));
        Assert.NotEqual(digest, ContentHashes.TextDigest("abd"));
    }
}
