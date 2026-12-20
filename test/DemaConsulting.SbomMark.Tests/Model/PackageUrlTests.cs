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
}
