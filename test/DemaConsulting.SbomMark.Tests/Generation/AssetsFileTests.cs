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
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the <c>AssetsFile</c> and <c>NuGetVersion</c> classes.
/// </summary>
public class AssetsFileTests
{
    /// <summary>
    ///     Proves that versions normalize to NuGet's form: three parts, a fourth only when it is not zero, no build
    ///     metadata.
    /// </summary>
    /// <param name="text">The version text.</param>
    /// <param name="expected">The normalized version.</param>
    [Theory]
    [InlineData("1.0", "1.0.0")]
    [InlineData("1.2.3.0", "1.2.3")]
    [InlineData("1.2.3.4", "1.2.3.4")]
    [InlineData("1.0.0+abc", "1.0.0")]
    [InlineData("1.0.0-Beta.1", "1.0.0-Beta.1")]
    [InlineData("not a version", "not a version")]
    public void NuGetVersion_Normalize_GivesNuGetForm(string text, string expected) =>
        Assert.Equal(expected, NuGetVersion.Normalize(text));

    /// <summary>
    ///     Proves the version range rules: lower bound, exact, bounded and exclusive forms.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="version">The version.</param>
    /// <param name="expected">Whether the version is in the range.</param>
    [Theory]
    [InlineData("1.0.0", "1.0.0", true)]
    [InlineData("1.0.0", "0.9.0", false)]
    [InlineData("[1.0.0]", "1.0.1", false)]
    [InlineData("[1.0.0, 2.0.0)", "2.0.0", false)]
    [InlineData("[1.0.0, 2.0.0)", "1.9.9", true)]
    [InlineData("(1.0.0, )", "1.0.0", false)]
    [InlineData("1.0.0-beta", "1.0.0", true)]
    [InlineData("1.0.*", "0.1.0", true)]
    public void NuGetVersion_Satisfies_FollowsRangeRules(string range, string version, bool expected)
    {
        Assert.True(NuGetVersion.TryParse(version, out var parsed));
        Assert.Equal(expected, NuGetVersion.Satisfies(range, parsed));
    }

    /// <summary>
    ///     Proves that the lowest version of a range is its inclusive lower bound, and nothing for a range without one.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="expected">The lowest version, or null.</param>
    [Theory]
    [InlineData("1.0.0-pilot.1", "1.0.0-pilot.1")]
    [InlineData("[1.0.0-pilot.1, )", "1.0.0-pilot.1")]
    [InlineData("[1.0.0, 2.0.0)", "1.0.0")]
    [InlineData("[1.0.0]", "1.0.0")]
    [InlineData("(1.0.0, )", null)]
    [InlineData("(, 2.0.0]", null)]
    [InlineData("1.*", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void NuGetVersion_MinimumOf_InclusiveLowerBound(string? range, string? expected) =>
        Assert.Equal(expected, NuGetVersion.MinimumOf(range));

    /// <summary>
    ///     Proves that a stable version is greater than its pre-release and that numeric labels compare numerically.
    /// </summary>
    [Fact]
    public void NuGetVersion_CompareTo_PrereleaseBeforeStable()
    {
        Assert.True(NuGetVersion.TryParse("1.0.0-beta.2", out var beta2));
        Assert.True(NuGetVersion.TryParse("1.0.0-beta.10", out var beta10));
        Assert.True(NuGetVersion.TryParse("1.0.0", out var stable));
        Assert.True(beta2.CompareTo(beta10) < 0);
        Assert.True(beta10.CompareTo(stable) < 0);
    }

    /// <summary>
    ///     Proves that the version identity text agrees with equality: two spellings that compare equal (label case,
    ///     leading zeros of numeric labels, a zero fourth part, build metadata) have one text, and versions that differ
    ///     have different texts.
    /// </summary>
    [Theory]
    [InlineData("1.0.0-Beta.01+abc", "1.0.0-beta.1")]
    [InlineData("1.0.0.0-BETA.1", "1.0.0-beta.1")]
    [InlineData("1.0-RC.000", "1.0.0-rc.0")]
    [InlineData("1.2.3.4", "1.2.3.4")]
    [InlineData("2.0", "2.0.0")]
    [InlineData("1.0.0-99999999999999999999999.A-b", "1.0.0-99999999999999999999999.a-b")]
    public void NuGetVersion_ToIdentityString_EqualVersions_HaveOneText(string text, string expected)
    {
        Assert.True(NuGetVersion.TryParse(text, out var version));
        Assert.Equal(expected, version.ToIdentityString());
        Assert.True(NuGetVersion.TryParse(expected, out var canonical));
        Assert.True(version == canonical);
    }

    /// <summary>
    ///     Proves that numeric release labels of any length compare as numbers: labels beyond the range of a 64-bit
    ///     integer are ordered by length and then digit by digit, leading zeros do not matter, and equal versions have
    ///     equal hash codes.
    /// </summary>
    [Theory]
    [InlineData("1.0.0-9223372036854775807", "1.0.0-9223372036854775808", -1)]
    [InlineData("1.0.0-99999999999999999999998", "1.0.0-99999999999999999999999", -1)]
    [InlineData("1.0.0-99999999999999999999999", "1.0.0-100000000000000000000000", -1)]
    [InlineData("1.0.0-100000000000000000000000", "1.0.0-99999999999999999999999", 1)]
    [InlineData("1.0.0-alpha.99999999999999999999999", "1.0.0-alpha.99999999999999999999999", 0)]
    [InlineData("1.0.0-000000000000000000000000012", "1.0.0-12", 0)]
    [InlineData("1.0.0-99999999999999999999999", "1.0.0-alpha", -1)]
    public void NuGetVersion_CompareTo_HugeNumericLabels_CompareAsNumbers(string left, string right, int expected)
    {
        Assert.True(NuGetVersion.TryParse(left, out var first));
        Assert.True(NuGetVersion.TryParse(right, out var second));
        Assert.Equal(expected, Math.Sign(first.CompareTo(second)));
        Assert.Equal(-expected, Math.Sign(second.CompareTo(first)));
        if (expected == 0)
        {
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
        }
    }

    /// <summary>
    ///     Proves that the version is an <see cref="IComparable{T}"/> and <see cref="IEquatable{T}"/> whose equality
    ///     and hash code agree with the comparison: build metadata, trailing zeros and label case do not matter.
    /// </summary>
    [Fact]
    public void NuGetVersion_Equals_AgreesWithCompareTo()
    {
        Assert.True(NuGetVersion.TryParse("1.0.0-Beta.01+abc", out var left));
        Assert.True(NuGetVersion.TryParse("1.0.0.0-beta.1", out var right));
        Assert.True(NuGetVersion.TryParse("1.0.0-beta.2", out var other));
        Assert.Equal(0, CompareThroughInterface(left, right));
        Assert.True(left.Equals(right));
        Assert.True(left.Equals((object)right));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.False(left.Equals(other));
        Assert.False(left.Equals(null));
        object unrelated = "1.0.0-beta.1";
        Assert.False(left.Equals(unrelated));
        Assert.True(CompareThroughInterface(left, other) < 0);
        Assert.True(left == right);
        Assert.True(left != other);
        Assert.True(left < other);
        Assert.True(left <= right);
        Assert.True(other > left);
        Assert.True(right >= left);
        Assert.False(left >= other);
        var equalsNull = left == null;
        Assert.False(equalsNull);
        Assert.True(null < left);
        NuGetVersion? absent = null;
        NuGetVersion? alsoAbsent = null;
        var absentEqual = absent == alsoAbsent;
        Assert.True(absentEqual);
    }

    /// <summary>
    ///     Compares two versions through the <see cref="IComparable{T}"/> interface.
    /// </summary>
    /// <param name="left">The version that is compared.</param>
    /// <param name="right">The version that it is compared with.</param>
    /// <returns>The result of <c>CompareTo</c>.</returns>
    private static int CompareThroughInterface<T>(T left, T right)
        where T : IComparable<T> => left.CompareTo(right);

    /// <summary>
    ///     Proves that the assets file reader reads libraries, targets, direct dependencies and package folders, and
    ///     finds targets by long and short framework names.
    /// </summary>
    [Fact]
    public void AssetsFile_Read_Version3_ReadsGraphAndFindsTargets()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (_, path) = GenerationScenarios.ToolBundlingProjectReferences(fixture);

        // Act
        var diagnostics = new DiagnosticList();
        var file = AssetsFile.Read(path, diagnostics);

        // Assert
        Assert.NotNull(file);
        Assert.True(diagnostics.IsEmpty);
        Assert.Equal(3, file.Version);
        Assert.Equal("DemaConsulting.Fixture.Tool", file.ProjectName);
        Assert.Equal(["Microsoft.SourceLink.GitHub", "Polyfill", "SonarAnalyzer.CSharp"], file.DirectPackages("net10.0").OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(["Fixture.Core"], file.DirectProjects("net10.0"));
        var target = file.FindTarget("net10.0", null);
        Assert.NotNull(target);
        Assert.True(target.Single(e => e.Name == "Fixture.Core").IsProject);
        Assert.True(target.Single(e => e.Name == "Polyfill").CompilesContent);
        Assert.Null(file.FindTarget("net8.0", null));
        Assert.Equal("netstandard2.0", AssetsFile.NormalizeFramework(".NETStandard,Version=v2.0"));
        Assert.Equal("net8.0", AssetsFile.NormalizeFramework(".NETCoreApp,Version=v8.0"));
        Assert.Equal("net48", AssetsFile.NormalizeFramework(".NETFramework,Version=v4.8"));
    }

    /// <summary>
    ///     Proves decision D75: the assets file reader lists the direct dependencies that the restore data marks
    ///     <c>autoReferenced</c> as implicit packages of their framework, a subset of the direct packages, and nothing
    ///     for a framework that the file does not have or a mark that is not a JSON true.
    /// </summary>
    [Fact]
    public void AssetsFile_Read_AutoReferenced_ListedAsImplicitPackages()
    {
        // Arrange: a netstandard2.0 style file whose only auto-referenced package is NETStandard.Library (the package that
        // it depends on is not a direct dependency), one package of the project and one with a mark that is not true
        using var fixture = new PackageFixture();
        var path = fixture.Assets("Fixture.Native", "netstandard2.0")
            .Package("NETStandard.Library", "2.0.3", dependencies: new Dictionary<string, string> { ["Microsoft.NETCore.Platforms"] = "1.1.0" }, direct: true, autoReferenced: true)
            .Package("Microsoft.NETCore.Platforms", "1.1.0")
            .Package("Contoso.Tool", "1.0.0", direct: true)
            .Write();
        var text = File.ReadAllText(path).Replace(
            "\"Contoso.Tool\":{",
            "\"Contoso.Tool\":{\"autoReferenced\":\"true\",",
            StringComparison.Ordinal);
        File.WriteAllText(path, text);

        // Act
        var file = AssetsFile.Read(path, new DiagnosticList());

        // Assert
        Assert.NotNull(file);
        Assert.Equal(["NETStandard.Library"], file.ImplicitPackages("netstandard2.0"));
        Assert.Equal(["Contoso.Tool", "NETStandard.Library"], file.DirectPackages("netstandard2.0").OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(["NETStandard.Library"], file.ImplicitPackages(".NETStandard,Version=v2.0"));
        Assert.Empty(file.ImplicitPackages("net10.0"));
    }

    /// <summary>
    ///     Proves decision D39: the native framework has one name whether it is written as <c>native</c>, as the nuspec
    ///     group <c>native0.0</c> or as the assets target <c>native,Version=v0.0</c>, and a target of that name is found by
    ///     the short name; a name that only starts with the same letters is not the native framework.
    /// </summary>
    [Theory]
    [InlineData("native", "native")]
    [InlineData("native0.0", "native")]
    [InlineData("Native,Version=v0.0", "native")]
    [InlineData("native,Version=v0.0,Profile=x", "native")]
    [InlineData("native,Version=v1.0", "native")]
    [InlineData("natively", "natively")]
    [InlineData("native0.0.x", "native0.0.x")]
    public void AssetsFile_NormalizeFramework_NativeSpellings_AreOneName(string framework, string expected)
    {
        Assert.Equal(expected, AssetsFile.NormalizeFramework(framework));
    }

    /// <summary>
    ///     Proves that a missing, malformed or unsupported assets file is reported with SBM3001.
    /// </summary>
    [Fact]
    public void AssetsFile_Read_MissingMalformedOrUnsupported_ReportsSbm3001()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var malformed = Path.Join(fixture.Root, "bad.json");
        File.WriteAllText(malformed, "{ not json");
        var unsupported = Path.Join(fixture.Root, "v2.json");
        File.WriteAllText(unsupported, "{\"version\": 2, \"targets\": {}}");

        // Act / Assert
        foreach (var path in new[] { Path.Join(fixture.Root, "none.json"), malformed, unsupported })
        {
            var diagnostics = new DiagnosticList();
            Assert.Null(AssetsFile.Read(path, diagnostics));
            Assert.Equal(["SBM3001"], diagnostics.ToList().Select(d => d.Code));
        }
    }

    /// <summary>
    ///     Proves that the read of an assets file is bounded and that input and output failures are SBM3001 and never
    ///     escape: a file above the limit, a folder where the file should be, and (on Windows) a file that another
    ///     process holds exclusively.
    /// </summary>
    [Fact]
    public void AssetsFile_Read_OversizeUnreadableOrFolder_ReportsSbm3001()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var valid = Path.Join(fixture.Root, "valid.json");
        File.WriteAllText(valid, "{\"version\": 3, \"targets\": {}}");
        var folder = Directory.CreateDirectory(Path.Join(fixture.Root, "folder.json")).FullName;

        // Act: the limit is one byte below the size, so the file is refused, and at the size it is read
        var oversize = new DiagnosticList();
        var exact = new DiagnosticList();
        var refused = AssetsFile.Read(valid, oversize, new FileInfo(valid).Length - 1);
        var accepted = AssetsFile.Read(valid, exact, new FileInfo(valid).Length);
        var asFolder = new DiagnosticList();

        // Assert
        Assert.Null(refused);
        Assert.Contains("larger than", Assert.Single(oversize.ToList()).Message, StringComparison.Ordinal);
        Assert.NotNull(accepted);
        Assert.Empty(exact.ToList());
        Assert.Null(AssetsFile.Read(folder, asFolder));
        Assert.Equal(["SBM3001"], asFolder.ToList().Select(d => d.Code));
        Assert.Equal(128L * 1024 * 1024, AssetsFile.MaxBytes);

        if (OperatingSystem.IsWindows())
        {
            using var held = new FileStream(valid, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var locked = new DiagnosticList();
            Assert.Null(AssetsFile.Read(valid, locked));
            Assert.Contains("cannot be read", Assert.Single(locked.ToList()).Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that valid JSON of the wrong shape (targets that are not objects, an unexpected version kind) is
    ///     reported as a malformed assets file (SBM3001), not as an internal error, and that non-string file entries
    ///     are ignored.
    /// </summary>
    [Fact]
    public void AssetsFile_Read_WrongJsonKinds_ReportsSbm3001AndIgnoresNonStringFiles()
    {
        // Arrange
        using var fixture = new PackageFixture();
        string[] malformed =
        [
            "{\"version\": 3, \"targets\": []}",
            "{\"version\": 3, \"targets\": null}",
            "{\"version\": 3, \"targets\": {\"net10.0\": 5}}",
            "{\"version\": \"3\", \"targets\": {}}",
            "{\"version\": 99999999999, \"targets\": {}}",
            "[]",
        ];

        // Act / Assert: every malformed shape gives SBM3001 and nothing is thrown
        foreach (var text in malformed)
        {
            var path = Path.Join(fixture.Root, "shape.json");
            File.WriteAllText(path, text);
            var diagnostics = new DiagnosticList();
            Assert.Null(AssetsFile.Read(path, diagnostics));
            Assert.Equal(["SBM3001"], diagnostics.ToList().Select(d => d.Code));
        }

        // A numeric, an object and a null file entry are ignored; a library that is not an object is skipped
        var tolerant = Path.Join(fixture.Root, "tolerant.json");
        File.WriteAllText(
            tolerant,
            "{\"version\": 3, \"targets\": {\"net10.0\": {\"A/1.0.0\": {\"type\": \"package\"}, \"B/1.0.0\": 7}}," +
            "\"libraries\": {\"A/1.0.0\": {\"type\": \"package\", \"files\": [\"lib/a.dll\", 5, {}, null, \"dir/\"]}, \"B/1.0.0\": 3}}");
        var file = AssetsFile.Read(tolerant, new DiagnosticList());
        Assert.NotNull(file);
        Assert.Equal(["lib/a.dll"], file.Libraries["A/1.0.0"].Files);
        Assert.Single(file.Libraries);
        Assert.Equal(["A"], file.FindTarget("net10.0", null)!.Select(e => e.Name));
    }

    /// <summary>
    ///     Proves that an assets file with a library key that is not <c>name/version</c>, or with a dependency without
    ///     an id, is malformed (SBM3001), since such an entry cannot identify a package.
    /// </summary>
    /// <param name="libraryKey">The key of the library, in the libraries and the target.</param>
    /// <param name="dependencyId">The id of the dependency of the library.</param>
    [Theory]
    [InlineData("Fuzz.Dep", "Other")]
    [InlineData("Fuzz.Dep/", "Other")]
    [InlineData("/1.0.0", "Other")]
    [InlineData("Fuzz.Dep/1.0.0", "")]
    [InlineData("Fuzz.Dep/ ", "Other")]
    [InlineData("Fuzz.Dep/1.0.0", " ")]
    public void AssetsFile_Read_LibraryWithoutIdentity_ReportsSbm3001(string libraryKey, string dependencyId)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Path.Join(fixture.Root, "project.assets.json");
        File.WriteAllText(
            path,
            "{\"version\":3,\"targets\":{\"net10.0\":{\"" + libraryKey + "\":{\"type\":\"package\",\"dependencies\":{\"" + dependencyId +
            "\":\"1.0.0\"}}}},\"libraries\":{\"" + libraryKey + "\":{\"type\":\"package\",\"path\":\"fuzz.dep/1.0.0\"}}}");
        var diagnostics = new DiagnosticList();

        // Act
        var file = AssetsFile.Read(path, diagnostics);

        // Assert
        Assert.Null(file);
        var diagnostic = Assert.Single(diagnostics.ToList());
        Assert.Equal("SBM3001", diagnostic.Code);
        Assert.Contains("malformed", diagnostic.Message, StringComparison.Ordinal);
    }
}
