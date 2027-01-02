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
///     Unit tests for the <see cref="PackageUrl"/> class.
/// </summary>
public class PackageUrlTests
{
    /// <summary>
    ///     Proves that a github purl gets a lowercase namespace and name (decision D27).
    /// </summary>
    [Fact]
    public void PackageUrl_Parse_GithubMixedCase_Lowercased()
    {
        // Act: parse a mixed-case github purl
        var purl = PackageUrl.Parse("pkg:GitHub/DemaConsulting/SbomMark@v1.0.0");

        // Assert: lowercase type, namespace and name; the version keeps its case
        Assert.Equal("pkg:github/demaconsulting/sbommark@v1.0.0", purl.ToString());
    }

    /// <summary>
    ///     Proves that equivalent NuGet versions share one identity key.
    /// </summary>
    [Theory]
    [InlineData("1.0", "1.0.0")]
    [InlineData("1.0.0.0", "1.0.0")]
    [InlineData("01.002.0003", "1.2.3")]
    [InlineData("1.2.3+build.5", "1.2.3")]
    [InlineData("1.2.3-BETA.1+x", "1.2.3-beta.1")]
    [InlineData("1", "1.0.0")]
    public void PackageUrl_Key_NuGetEquivalentVersions_Equal(string left, string right)
    {
        // Act: parse the two purls
        var first = PackageUrl.Parse($"pkg:nuget/Pkg@{left}");
        var second = PackageUrl.Parse($"pkg:nuget/Pkg@{right}");

        // Assert: the keys are equal
        Assert.Equal(second.Key, first.Key);
    }

    /// <summary>
    ///     Proves that a version that is not a valid NuGet version is only lowercased in the key, not normalized.
    /// </summary>
    [Theory]
    [InlineData("01.0.0-", "01.0.0-")]
    [InlineData("99999999999.0.0", "99999999999.0.0")]
    [InlineData("1.0.0-RC.", "1.0.0-rc.")]
    public void PackageUrl_Key_NuGetInvalidVersion_OnlyLowercased(string version, string expected)
    {
        // Act
        var key = PackageUrl.Parse($"pkg:nuget/Pkg@{version}").Key;

        // Assert
        Assert.Equal($"pkg:nuget/pkg@{expected}", key);
    }

    /// <summary>
    ///     Proves that distinct NuGet versions keep distinct keys.
    /// </summary>
    [Fact]
    public void PackageUrl_Key_NuGetDistinctVersions_Differ()
    {
        // Assert: a non-zero fourth part and a release label are significant
        Assert.NotEqual(PackageUrl.Parse("pkg:nuget/Pkg@1.0.0.1").Key, PackageUrl.Parse("pkg:nuget/Pkg@1.0.0").Key);
        Assert.NotEqual(PackageUrl.Parse("pkg:nuget/Pkg@1.0.0-rc").Key, PackageUrl.Parse("pkg:nuget/Pkg@1.0.0").Key);
    }

    /// <summary>
    ///     Proves that NuGet case variants keep their case in the purl but share one identity key.
    /// </summary>
    [Fact]
    public void PackageUrl_Key_NuGetCaseVariants_Equal()
    {
        // Act: parse two case variants of a NuGet purl
        var first = PackageUrl.Parse("pkg:nuget/YamlDotNet@16.3.0");
        var second = PackageUrl.Parse("pkg:nuget/yamldotnet@16.3.0");

        // Assert: the purls differ, the keys are equal and lowercase
        Assert.Equal("pkg:nuget/YamlDotNet@16.3.0", first.ToString());
        Assert.NotEqual(first.ToString(), second.ToString());
        Assert.Equal("pkg:nuget/yamldotnet@16.3.0", first.Key);
        Assert.Equal(first.Key, second.Key);
    }

    /// <summary>
    ///     Proves that text that is not a purl fails.
    /// </summary>
    [Fact]
    public void PackageUrl_Parse_Invalid_Fails()
    {
        // Act / Assert: each invalid purl fails
        Assert.False(PackageUrl.TryParse("https://example.com/package", out _));
        Assert.False(PackageUrl.TryParse("pkg:nuget", out _));
        Assert.False(PackageUrl.TryParse("pkg:1bad/name@1.0", out _));
        Assert.False(PackageUrl.TryParse("pkg:nuget/name@", out _));
        Assert.False(PackageUrl.TryParse(null, out _));
        Assert.Throws<FormatException>(() => PackageUrl.Parse("not a purl"));
    }

    /// <summary>
    ///     Proves that qualifiers get lowercase keys in sorted order and that parts are encoded canonically.
    /// </summary>
    [Fact]
    public void PackageUrl_Parse_QualifiersAndEncoding_Canonical()
    {
        // Act: parse a purl with unsorted qualifiers, an empty qualifier and an encoded version
        var purl = PackageUrl.Parse("pkg:nuget/Foo@1.0.0%2B5?Title=hello%20world&arch=&B=2#lib/net10.0");

        // Assert: sorted lowercase keys, empty values dropped, '+' encoded, subpath kept
        Assert.Equal("pkg:nuget/Foo@1.0.0%2B5?b=2&title=hello%20world#lib/net10.0", purl.ToString());
        Assert.Equal("1.0.0+5", purl.Version);
        Assert.Equal("hello world", purl.Qualifiers["title"]);
    }

    /// <summary>
    ///     Proves that a subpath segment that decodes to "." or ".." is discarded like the plain segments, so that the
    ///     canonical text parses again to itself and to the same key.
    /// </summary>
    [Fact]
    public void PackageUrl_TryParse_EncodedDotSubpathSegment_Discarded()
    {
        // Act
        Assert.True(PackageUrl.TryParse("pkg:npm/a@1.0.0#b/%2E/c/%2e%2E/d", out var purl));
        Assert.True(PackageUrl.TryParse(purl!.ToString(), out var again));

        // Assert: the segments that decode to dots are gone, and the canonical text is stable
        Assert.Equal(["b", "c", "d"], purl.Subpath);
        Assert.Equal("pkg:npm/a@1.0.0#b/c/d", purl.ToString());
        Assert.Equal(purl.ToString(), again!.ToString());
        Assert.Equal(purl.Key, again.Key);
    }

    /// <summary>
    ///     Proves that the full purl of an element wins over the elements that only share its base identity, and that
    ///     a full purl that no element has matches nothing by identity.
    /// </summary>
    [Fact]
    public void PackageUrl_FindByPurl_ExactFullPurlWinsOverSharedIdentity()
    {
        // Arrange: the unqualified package and two qualified variants
        (string Key, string? Purl)[] elements =
        [
            ("a", "pkg:generic/tool@3.0.0"),
            ("b", "pkg:generic/tool@3.0.0?os=windows"),
            ("c", "pkg:generic/tool@3.0.0?os=linux"),
        ];

        // Act / Assert: each full purl names its own element
        Assert.Equal(("b", []), PackageUrl.FindByPurl(elements, "pkg:generic/tool@3.0.0?os=windows"), new ResultComparer());
        Assert.Equal(("a", []), PackageUrl.FindByPurl(elements, "pkg:generic/tool@3.0.0"), new ResultComparer());

        // Act / Assert: a qualifier that no element has is not matched by the identity
        var (key, candidates) = PackageUrl.FindByPurl(elements, "pkg:generic/tool@3.0.0?os=mac");
        Assert.Null(key);
        Assert.Empty(candidates);
    }

    /// <summary>
    ///     Proves that a reference without qualifiers and subpath names the one element of that base identity, also
    ///     when the element carries qualifiers, and is ambiguous with the sorted candidates when there are several.
    /// </summary>
    [Fact]
    public void PackageUrl_FindByPurl_UnqualifiedReference_UniqueIdentityOrAmbiguous()
    {
        // Act / Assert: one element of the identity, whose purl has a repository_url
        Assert.Equal(
            ("feed", []),
            PackageUrl.FindByPurl(
                [("feed", "pkg:nuget/Foo@1.0.0?repository_url=https://feed.example/v3/index.json"), ("other", "pkg:nuget/Bar@1.0.0")],
                "pkg:nuget/foo@1.0.0"),
            new ResultComparer());

        // Act: two elements of the identity, none is the reference itself
        var (key, candidates) = PackageUrl.FindByPurl(
            [("w", "pkg:generic/tool@3.0.0?os=windows"), ("l", "pkg:generic/tool@3.0.0?os=linux")],
            "pkg:generic/tool@3.0.0");

        // Assert: ambiguous, with the package URLs in ordinal order
        Assert.Null(key);
        Assert.Equal(["pkg:generic/tool@3.0.0?os=linux", "pkg:generic/tool@3.0.0?os=windows"], candidates);
    }

    /// <summary>
    ///     Proves that the subpath is part of the full purl and that a reference with a subpath is never matched by
    ///     the identity alone.
    /// </summary>
    [Fact]
    public void PackageUrl_FindByPurl_Subpath_PartOfTheFullPurl()
    {
        // Arrange
        (string Key, string? Purl)[] elements =
        [
            ("release", "pkg:github/doxygen/doxygen@Release_1_19_0"),
            ("parser", "pkg:github/doxygen/doxygen@Release_1_19_0#deps/parser"),
        ];

        // Act / Assert: the subpath names its element, the reference without one the release
        Assert.Equal(("parser", []), PackageUrl.FindByPurl(elements, "pkg:github/doxygen/doxygen@Release_1_19_0#deps/parser"), new ResultComparer());
        Assert.Equal(("release", []), PackageUrl.FindByPurl(elements, "pkg:github/doxygen/doxygen@Release_1_19_0"), new ResultComparer());

        // Act / Assert: another subpath matches nothing
        Assert.Null(PackageUrl.FindByPurl(elements, "pkg:github/doxygen/doxygen@Release_1_19_0#deps/hasher").Key);
    }

    /// <summary>
    ///     Proves that an element without a valid purl matches nothing, and that an element that occurs twice under
    ///     one key counts once.
    /// </summary>
    [Fact]
    public void PackageUrl_FindByPurl_NullOrInvalidPurlOrRepeatedKey_HandledWithoutMatch()
    {
        // Act / Assert: no purl, and a text that is not a purl
        Assert.Null(PackageUrl.FindByPurl([("a", null), ("b", "not a purl")], "pkg:generic/x@1").Key);
        Assert.Empty(PackageUrl.FindByPurl([("a", null), ("b", "not a purl")], "pkg:generic/x@1").Candidates);

        // Act / Assert: one key twice is one element, so the reference is not ambiguous
        Assert.Equal(("a", []), PackageUrl.FindByPurl([("a", "pkg:generic/x@1?k=v"), ("a", "pkg:generic/x@1?k=v")], "pkg:generic/x@1"), new ResultComparer());
    }

    /// <summary>
    ///     Proves the text of the ambiguity error: the reference, the number of candidates, the candidates and the way
    ///     out.
    /// </summary>
    [Fact]
    public void PackageUrl_AmbiguousReference_NamesReferenceCandidatesAndWayOut()
    {
        // Act
        var text = PackageUrl.AmbiguousReference("purl:pkg:generic/x@1", ["pkg:generic/x@1?a=1", "pkg:generic/x@1?a=2"]);

        // Assert
        Assert.Equal(
            "'purl:pkg:generic/x@1' matches 2 components (pkg:generic/x@1?a=1, pkg:generic/x@1?a=2); " +
            "use the full package URL with its qualifiers and subpath, or the decoration id of the component",
            text);
    }

    /// <summary>
    ///     Compares the results of <see cref="PackageUrl.FindByPurl"/> by key and candidates.
    /// </summary>
    private sealed class ResultComparer : IEqualityComparer<(string? Key, IReadOnlyList<string> Candidates)>
    {
        /// <inheritdoc />
        public bool Equals((string? Key, IReadOnlyList<string> Candidates) x, (string? Key, IReadOnlyList<string> Candidates) y) =>
            x.Key == y.Key && x.Candidates.SequenceEqual(y.Candidates);

        /// <inheritdoc />
        public int GetHashCode((string? Key, IReadOnlyList<string> Candidates) obj) => obj.Key?.GetHashCode(StringComparison.Ordinal) ?? 0;
    }
}
