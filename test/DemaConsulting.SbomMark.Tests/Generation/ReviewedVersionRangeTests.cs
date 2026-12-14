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

using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the <c>ReviewedVersionRange</c> class (decision D55), the version or version range of a reviewed
///     license conclusion.
/// </summary>
public class ReviewedVersionRangeTests
{
    /// <summary>
    ///     Parses a range that the test expects to be valid.
    /// </summary>
    /// <param name="text">The version text.</param>
    /// <returns>The range.</returns>
    private static ReviewedVersionRange Parse(string text)
    {
        Assert.True(ReviewedVersionRange.TryParse(text, out var range, out var error), error);
        return range!;
    }

    /// <summary>
    ///     Proves that every NuGet range notation of the decision parses and contains exactly the versions that it
    ///     names: bounds that are inclusive or exclusive, open on either side, and one version in brackets.
    /// </summary>
    /// <param name="text">The version text.</param>
    /// <param name="inside">Versions that are inside the range, separated by spaces.</param>
    /// <param name="outside">Versions that are outside the range, separated by spaces.</param>
    [Theory]
    [InlineData("[1.0.0, 2.0.0)", "1.0.0 1.0 1.9.9 1.99.99.99", "0.9.9 2.0.0 2.0 3.0.0")]
    [InlineData("[1.0.0,2.0.0)", "1.5.0", "2.0.0")]
    [InlineData("  [ 1.0.0 , 2.0.0 )  ", "1.5.0", "2.0.0")]
    [InlineData("(1.0.0, 2.0.0]", "1.0.0.1 2.0.0 2.0", "1.0.0 1.0 2.0.1")]
    [InlineData("(1.0.0, 2.0.0)", "1.5.0", "1.0.0 2.0.0")]
    [InlineData("[1.0,)", "1.0.0 1.0 99.0.0", "0.9.9 0.0.1")]
    [InlineData("(1.0,)", "1.0.1", "1.0.0 1.0")]
    [InlineData("(,2.0]", "0.0.1 1.0.0 2.0.0", "2.0.1 3.0.0")]
    [InlineData("(,2.0)", "1.9.9", "2.0.0")]
    [InlineData("[1.2.3]", "1.2.3 1.2.3.0 1.2.3+build", "1.2.2 1.2.4 1.2.3.1")]
    [InlineData("[1.2.3, 1.2.3]", "1.2.3", "1.2.4")]
    public void ReviewedVersionRange_TryParse_ValidRange_ContainsExactlyTheNamedVersions(string text, string inside, string outside)
    {
        // Arrange / Act
        var range = Parse(text);

        // Assert
        Assert.All(inside.Split(' '), version => Assert.True(range.Contains(version), $"{version} should be inside {text}"));
        Assert.All(outside.Split(' '), version => Assert.False(range.Contains(version), $"{version} should be outside {text}"));
    }

    /// <summary>
    ///     Proves that a bare version means exactly that version, not "that version or higher" as NuGet reads it, and
    ///     that it is compared as a NuGet version.
    /// </summary>
    [Fact]
    public void ReviewedVersionRange_TryParse_BareVersion_IsExactlyThatVersion()
    {
        // Arrange / Act
        var range = Parse("1.2.3");

        // Assert: the one version in any spelling, and no later version
        Assert.True(range.IsExact);
        Assert.True(range.IsBare);
        Assert.True(range.Contains("1.2.3"));
        Assert.True(range.Contains("1.2.3.0"));
        Assert.True(range.Contains("1.2.3+metadata"));
        Assert.False(range.Contains("1.2.4"));
        Assert.False(range.Contains("2.0.0"));
        Assert.False(range.Contains("1.2.2"));
        Assert.Equal("[1.2.3]", range.ToString());
    }

    /// <summary>
    ///     Proves that two-part, three-part and four-part spellings of one version are the same version (1.0 equals
    ///     1.0.0), as a bare version, as a single version in brackets and as a bound.
    /// </summary>
    [Fact]
    public void ReviewedVersionRange_Contains_ShortAndLongSpellings_AreTheSameVersion()
    {
        // Arrange
        var bare = Parse("1.0");
        var bracketed = Parse("[1.0.0.0]");
        var bound = Parse("[1.0, 2.0)");

        // Act / Assert
        Assert.True(bare.Contains("1.0.0"));
        Assert.True(bare.Contains("1.0.0.0"));
        Assert.True(bracketed.Contains("1.0"));
        Assert.True(bound.Contains("1.0.0"));
        Assert.False(bound.Contains("2.0.0.0"));
    }

    /// <summary>
    ///     Proves the pre-release edges: a pre-release sorts before its release, so it is below an inclusive lower bound
    ///     of the release and inside a range that ends before the release; a bound that is a pre-release label orders
    ///     the labels as NuGet does, and the lowest pre-release of a version leaves all its pre-releases out.
    /// </summary>
    [Fact]
    public void ReviewedVersionRange_Contains_PreReleases_AreOrderedAsNuGetOrdersThem()
    {
        // Arrange
        var major = Parse("[1.0.0, 2.0.0)");
        var strictEnd = Parse("[1.0.0, 2.0.0-0)");
        var fromBeta = Parse("[1.0.0-beta, 2.0.0)");

        // Act / Assert: the pre-release of the lower bound is below it, the pre-release of the upper bound is inside
        Assert.False(major.Contains("1.0.0-beta"));
        Assert.True(major.Contains("1.0.1-beta"));
        Assert.True(major.Contains("2.0.0-beta"));
        Assert.False(major.Contains("2.0.0"));

        // Assert: ending at the lowest pre-release leaves every pre-release of 2.0.0 out
        Assert.True(strictEnd.Contains("1.9.9"));
        Assert.False(strictEnd.Contains("2.0.0-0"));
        Assert.False(strictEnd.Contains("2.0.0-beta"));
        Assert.False(strictEnd.Contains("2.0.0"));

        // Assert: pre-release labels order numerically and before alphanumeric ones, and ignoring letter case
        Assert.True(fromBeta.Contains("1.0.0-beta"));
        Assert.True(fromBeta.Contains("1.0.0-BETA.2"));
        Assert.True(fromBeta.Contains("1.0.0-rc.1"));
        Assert.False(fromBeta.Contains("1.0.0-alpha"));
        Assert.False(fromBeta.Contains("1.0.0-1"));
    }

    /// <summary>
    ///     Proves that a version of a component that is not a NuGet version, or is missing, is never inside a range.
    /// </summary>
    [Fact]
    public void ReviewedVersionRange_Contains_NotAVersion_IsNeverInside()
    {
        // Arrange
        var range = Parse("[1.0.0, 2.0.0)");

        // Act / Assert
        Assert.False(range.Contains((string?)null));
        Assert.False(range.Contains(string.Empty));
        Assert.False(range.Contains("latest"));
    }

    /// <summary>
    ///     Proves that text that is not valid syntax is rejected with a reason: a missing or unbalanced bracket, a
    ///     range without a bound, a square bracket next to an empty bound, an inverted or empty range, a floating
    ///     version, a bound that is not a version, more than two bounds, and anything after the closing bracket.
    /// </summary>
    /// <param name="text">The version text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[")]
    [InlineData("[]")]
    [InlineData("()")]
    [InlineData("[1.0.0")]
    [InlineData("1.0.0]")]
    [InlineData("(1.0.0")]
    [InlineData("[1.0.0, 2.0.0")]
    [InlineData("1.0.0, 2.0.0)")]
    [InlineData("[1.0.0, 2.0.0) x")]
    [InlineData("x [1.0.0, 2.0.0)")]
    [InlineData("(1.0.0)")]
    [InlineData("[1.0.0)")]
    [InlineData("(1.0.0]")]
    [InlineData("(,)")]
    [InlineData("[,]")]
    [InlineData("[,2.0.0]")]
    [InlineData("(,2.0.0")]
    [InlineData("[1.0.0,]")]
    [InlineData("[2.0.0, 1.0.0]")]
    [InlineData("(1.0.0, 1.0.0)")]
    [InlineData("[1.0.0, 1.0.0)")]
    [InlineData("(1.0.0, 1.0.0]")]
    [InlineData("[1.0.0, 2.0.0, 3.0.0]")]
    [InlineData("[1.*, 2.0.0)")]
    [InlineData("[1.0.*,)")]
    [InlineData("*")]
    [InlineData("1.*")]
    [InlineData("abc")]
    [InlineData("[abc]")]
    [InlineData("[1.0.0, abc)")]
    [InlineData("1.0.0 2.0.0")]
    [InlineData("1.0.0,2.0.0")]
    [InlineData("1.0.0-beta test")]
    [InlineData("1.2.3.4.5")]
    [InlineData("1.-2")]
    [InlineData("1.0.0+")]
    [InlineData("1.0.0+build+foo")]
    [InlineData("1.0.0+a..b")]
    [InlineData("1.0.0+a_b")]
    [InlineData("1.0.0-")]
    [InlineData("1.0.0-foo?")]
    [InlineData("1.0.0-a_b")]
    [InlineData("1.0.0-a..b")]
    [InlineData("1.0.0-.a")]
    [InlineData("1.0.0-a.")]
    [InlineData("1.0.0-01")]
    [InlineData("1.0.0-alpha.007")]
    [InlineData("1.0.0-a+")]
    [InlineData("1.0.0-é")]
    [InlineData("[1.0.0+, 2.0.0)")]
    [InlineData("[1.0.0, 2.0.0-foo?)")]
    [InlineData("[1.0.0-01]")]
    public void ReviewedVersionRange_TryParse_InvalidSyntax_ReturnsFalseWithReason(string text)
    {
        // Act
        var parsed = ReviewedVersionRange.TryParse(text, out var range, out var error);

        // Assert
        Assert.False(parsed);
        Assert.Null(range);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    /// <summary>
    ///     Proves that valid release labels and build metadata are accepted, with the metadata ignored and a zero or a
    ///     hyphen as an identifier, and that numeric release labels beyond 64 bits are ordered as numbers.
    /// </summary>
    [Fact]
    public void ReviewedVersionRange_TryParse_ValidLabelsAndMetadata_AcceptedAndHugeNumbersOrdered()
    {
        // Arrange / Act
        var withMetadata = Parse("1.0.0+01.build-5");
        var zeroLabel = Parse("[1.0.0-0, 2.0.0-0)");
        var hyphenLabel = Parse("1.0.0-a-b.c--");
        var huge = Parse("[1.0.0-99999999999999999999999, 1.0.0-100000000000000000000000]");

        // Assert
        Assert.Equal("[1.0.0]", withMetadata.ToString());
        Assert.True(withMetadata.Contains("1.0.0"));
        Assert.True(zeroLabel.Contains("1.0.0-0.1"));
        Assert.True(hyphenLabel.Contains("1.0.0-A-B.c--"));
        Assert.True(huge.Contains("1.0.0-99999999999999999999999"));
        Assert.True(huge.Contains("1.0.0-100000000000000000000000"));
        Assert.True(huge.Contains("1.0.0-99999999999999999999999.1"));
        Assert.False(huge.Contains("1.0.0-99999999999999999999998"));
        Assert.False(huge.Contains("1.0.0-100000000000000000000001"));
    }

    /// <summary>
    ///     Proves that a null version is rejected like an empty one.
    /// </summary>
    [Fact]
    public void ReviewedVersionRange_TryParse_Null_ReturnsFalse()
    {
        // Act / Assert
        Assert.False(ReviewedVersionRange.TryParse(null, out var range, out _));
        Assert.Null(range);
    }

    /// <summary>
    ///     Proves that the canonical text normalizes the versions and the layout, so that two spellings of one range have
    ///     one text.
    /// </summary>
    /// <param name="text">The version text.</param>
    /// <param name="expected">The canonical text.</param>
    [Theory]
    [InlineData("[1.0,2.0)", "[1.0.0, 2.0.0)")]
    [InlineData("  [ 1.0.0.0 ,2.0.0+meta )", "[1.0.0, 2.0.0)")]
    [InlineData("(1.0, 2.0.1]", "(1.0.0, 2.0.1]")]
    [InlineData("[1.0,)", "[1.0.0, )")]
    [InlineData("(,2.0]", "(, 2.0.0]")]
    [InlineData("1.2.3", "[1.2.3]")]
    [InlineData("1.2", "[1.2.0]")]
    [InlineData("[1.2.3]", "[1.2.3]")]
    [InlineData("[1.2.3.0, 1.2.3]", "[1.2.3]")]
    [InlineData("[1.0.0-Beta.1]", "[1.0.0-Beta.1]")]
    public void ReviewedVersionRange_ToString_Spellings_HaveOneCanonicalText(string text, string expected)
    {
        // Arrange / Act
        var range = Parse(text);

        // Assert
        Assert.Equal(expected, range.ToString());
    }

    /// <summary>
    ///     Proves which forms are exact: a bare version and a version in square brackets, also written as two equal
    ///     inclusive bounds, but no range.
    /// </summary>
    [Fact]
    public void ReviewedVersionRange_IsExact_OnlyForOneVersion()
    {
        // Arrange / Act / Assert
        Assert.True(Parse("1.0.0").IsExact);
        Assert.True(Parse("[1.0.0]").IsExact);
        Assert.True(Parse("[1.0.0, 1.0.0]").IsExact);
        Assert.False(Parse("[1.0.0]").IsBare);
        Assert.False(Parse("[1.0.0, 2.0.0)").IsExact);
        Assert.False(Parse("[1.0.0,)").IsExact);
        Assert.False(Parse("(,1.0.0]").IsExact);
    }

    /// <summary>
    ///     Proves when two ranges can hold the same version: they overlap when the intersection is not empty, also when
    ///     one is open ended, and they do not when they only touch at a bound that one of them excludes.
    /// </summary>
    /// <param name="left">The first range.</param>
    /// <param name="right">The second range.</param>
    /// <param name="expected">Whether they overlap.</param>
    [Theory]
    [InlineData("[1.0, 2.0)", "[1.5, 3.0)", true)]
    [InlineData("[1.0, 3.0)", "[1.5, 2.0)", true)]
    [InlineData("[1.0, 2.0)", "[2.0, 3.0)", false)]
    [InlineData("[1.0, 2.0]", "[2.0, 3.0)", true)]
    [InlineData("[1.0, 2.0)", "(2.0, 3.0)", false)]
    [InlineData("[1.0, 2.0)", "[3.0, 4.0)", false)]
    [InlineData("[1.0,)", "[5.0, 6.0)", true)]
    [InlineData("[1.0,)", "(,0.5]", false)]
    [InlineData("(,2.0)", "(,3.0)", true)]
    [InlineData("[1.0,)", "[0.5,)", true)]
    [InlineData("(,2.0]", "[2.0,)", true)]
    [InlineData("(,2.0)", "[2.0,)", false)]
    [InlineData("[1.5]", "[1.0, 2.0)", true)]
    [InlineData("[2.5]", "[1.0, 2.0)", false)]
    public void ReviewedVersionRange_Overlaps_Ranges_ReportsSharedVersions(string left, string right, bool expected)
    {
        // Arrange
        var first = Parse(left);
        var second = Parse(right);

        // Act / Assert: the relation is symmetric
        Assert.Equal(expected, first.Overlaps(second));
        Assert.Equal(expected, second.Overlaps(first));
    }
}
