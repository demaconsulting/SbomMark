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
///     Unit tests of the <c>NuspecDetector</c> class (decision D34): the resolution of a version range to the lowest
///     version that the trusted package folders hold.
/// </summary>
public class NuspecDetectorTests
{
    /// <summary>
    ///     Proves that a range is resolved to the lowest version that is present and that the range allows, across the
    ///     bounds and the forms of the range text, with the prerelease order of NuGet.
    /// </summary>
    /// <param name="range">The range text.</param>
    /// <param name="expected">The expected version folder, or null when none applies.</param>
    [Theory]
    [InlineData("[2.0.0-beta.9, )", "2.0.0-beta.9")]
    [InlineData("2.0.0-beta.9", "2.0.0-beta.9")]
    [InlineData("(2.0.0-beta.9, )", "2.0.0")]
    [InlineData("[2.0.0, 3.0.0)", "2.0.0")]
    [InlineData("(2.0.0, 3.0.0)", "2.5.0")]
    [InlineData("[2.5.0]", "2.5.0")]
    [InlineData("[3.0.0, )", "3.0.0")]
    [InlineData("[3.0.1, )", null)]
    [InlineData("(, 2.0.0-beta.8)", null)]
    [InlineData("(, 2.0.0-beta.9]", "2.0.0-beta.8")]
    [InlineData(null, "2.0.0-beta.8")]
    [InlineData("", "2.0.0-beta.8")]
    public void NuspecDetector_LowestPresent_Range_ResolvesToLowestApplicableVersion(string? range, string? expected)
    {
        // Arrange: the cache holds these versions of one package, and a lookalike package that must not be considered
        using var fixture = new PackageFixture();
        foreach (var version in new[] { "3.0.0", "2.0.0", "2.5.0", "2.0.0-beta.9", "2.0.0-beta.8" })
        {
            fixture.AddCachedPackage("Contoso.Lib", version, string.Empty);
        }

        fixture.AddCachedPackage("Contoso.Lib.Extra", "1.0.0", string.Empty);

        // Act
        var found = NuspecDetector.LowestPresent([fixture.Packages], "Contoso.Lib", range);

        // Assert
        Assert.Equal(expected, found?.Directory);
        Assert.Equal(expected == null ? null : fixture.Packages, found?.Folder);
    }

    /// <summary>
    ///     Proves that the lowest version over several folders wins and that the first folder wins a tie, that a folder
    ///     that is not there is skipped, and that a folder name that is not a version is ignored.
    /// </summary>
    [Fact]
    public void NuspecDetector_LowestPresent_SeveralFolders_LowestVersionThenFirstFolder()
    {
        // Arrange
        using var first = new PackageFixture();
        using var second = new PackageFixture();
        first.AddCachedPackage("Contoso.Lib", "2.0.0", string.Empty);
        second.AddCachedPackage("Contoso.Lib", "1.5.0", string.Empty);
        second.AddCachedPackage("Contoso.Lib", "2.0.0", string.Empty);
        Directory.CreateDirectory(Path.Join(first.Packages, "contoso.lib", "not-a-version"));
        var missing = Path.Join(first.Root, "missing");

        // Act
        var lowest = NuspecDetector.LowestPresent([missing, first.Packages, second.Packages], "Contoso.Lib", null);
        var tie = NuspecDetector.LowestPresent([missing, first.Packages, second.Packages], "Contoso.Lib", "[2.0.0, )");

        // Assert
        Assert.Equal(second.Packages, lowest?.Folder);
        Assert.Equal("1.5.0", lowest?.Directory);
        Assert.Equal(first.Packages, tie?.Folder);
        Assert.Equal("2.0.0", tie?.Directory);
    }

    /// <summary>
    ///     Proves that an id that could name a path is never looked up.
    /// </summary>
    /// <param name="id">The id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("../other")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a b")]
    public void NuspecDetector_LowestPresent_IdThatIsNotAPackageId_NotFound(string id)
    {
        // Arrange: a folder that such an id would reach
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("a", "1.0.0", string.Empty);
        fixture.AddCachedPackage("other", "1.0.0", string.Empty);

        // Act / Assert
        Assert.Null(NuspecDetector.LowestPresent([fixture.Packages], id, null));
    }
}
