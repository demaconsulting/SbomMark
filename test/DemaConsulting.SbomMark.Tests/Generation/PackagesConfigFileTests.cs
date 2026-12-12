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
///     Unit tests of <see cref="PackagesConfigFile"/> (decision D35): the attributes that are read, the entries that are
///     skipped or repeated, and the files that are refused.
/// </summary>
public class PackagesConfigFileTests
{
    /// <summary>
    ///     Proves that the id, version, framework and the two flags of every entry are read, in file order.
    /// </summary>
    [Fact]
    public void PackagesConfigFile_Read_Attributes_ReadInFileOrder()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = FirmwareScenarios.WritePackagesConfig(
            fixture.Root,
            FirmwareScenarios.Entry("Contoso.A", "1.0.0", "native", "developmentDependency=\"true\" userInstalled=\"TRUE\""),
            FirmwareScenarios.Entry("Contoso.B", "2.0.0-beta.1", null),
            "<package id=\"Contoso.C\" version=\"3.0.0\" targetFramework=\"\" allowedVersions=\"[3.0,4.0)\" />");
        var diagnostics = new DiagnosticList();

        // Act
        var file = PackagesConfigFile.Read(path, diagnostics);

        // Assert
        Assert.NotNull(file);
        Assert.Empty(diagnostics.ToList());
        Assert.Equal(["Contoso.A", "Contoso.B", "Contoso.C"], file.Entries.Select(e => e.Id));
        Assert.Equal(new PackagesConfigEntry("Contoso.A", "1.0.0", "native", true, true), file.Entries[0]);
        Assert.Equal(new PackagesConfigEntry("Contoso.B", "2.0.0-beta.1", null, false, false), file.Entries[1]);
        Assert.Null(file.Entries[2].TargetFramework);
    }

    /// <summary>
    ///     Proves that an entry without a usable id or version is reported and skipped, and that an entry that repeats an
    ///     id with another version is reported and the first one wins, while the same version for another framework is
    ///     kept.
    /// </summary>
    [Fact]
    public void PackagesConfigFile_Read_BadAndRepeatedEntries_ReportedAndSkipped()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = FirmwareScenarios.WritePackagesConfig(
            fixture.Root,
            "<package version=\"1.0.0\" />",
            "<package id=\"../evil\" version=\"1.0.0\" />",
            "<package id=\"Contoso.A\" version=\"not-a-version\" />",
            "<package id=\"Contoso.B\" />",
            FirmwareScenarios.Entry("Contoso.D", "1.0.0", "net48"),
            FirmwareScenarios.Entry("Contoso.D", "1.0.0.0", "native"),
            FirmwareScenarios.Entry("Contoso.D", "2.0.0", "native"));
        var diagnostics = new DiagnosticList();

        // Act
        var file = PackagesConfigFile.Read(path, diagnostics);

        // Assert
        Assert.NotNull(file);
        Assert.Equal(["net48", "native"], file.Entries.Select(e => e.TargetFramework));
        var finding = Assert.Single(diagnostics.ToList());
        Assert.Equal("SBM3036", finding.Code);
        Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Assert.Contains("5 occurrence", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file that is missing, not well-formed, too large or carries a document type declaration is
    ///     refused with SBM3036.
    /// </summary>
    /// <param name="content">The content of the file, or null for a missing file.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("<packages><package id=")]
    [InlineData("<!DOCTYPE packages [<!ENTITY x \"y\">]><packages />")]
    public void PackagesConfigFile_Read_UnusableFile_Refused(string? content)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Path.Join(fixture.Root, "packages.config");
        if (content != null)
        {
            File.WriteAllText(path, content);
        }

        var diagnostics = new DiagnosticList();

        // Act
        var file = PackagesConfigFile.Read(path, diagnostics);

        // Assert
        Assert.Null(file);
        Assert.Equal("SBM3036", Assert.Single(diagnostics.ToList()).Code);
    }

    /// <summary>
    ///     Proves that a file larger than the limit is refused without being parsed.
    /// </summary>
    [Fact]
    public void PackagesConfigFile_Read_FileOverTheLimit_Refused()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Path.Join(fixture.Root, "packages.config");
        File.WriteAllText(path, "<packages>" + new string(' ', (int)PackagesConfigFile.MaxBytes) + "</packages>");
        var diagnostics = new DiagnosticList();

        // Act
        var file = PackagesConfigFile.Read(path, diagnostics);

        // Assert
        Assert.Null(file);
        Assert.Contains("larger than", Assert.Single(diagnostics.ToList()).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the characters that a package id may hold: they become folder names, so nothing else is accepted.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="expected">Whether the id is usable.</param>
    [Theory]
    [InlineData("Contoso.Platform-arm_2", true)]
    [InlineData("", false)]
    [InlineData("a/b", false)]
    [InlineData("a\\b", false)]
    [InlineData("a b", false)]
    [InlineData("..", false)]
    public void PackagesConfigFile_IsPackageId_OnlyNuGetCharacters(string id, bool expected) =>
        Assert.Equal(expected, PackagesConfigFile.IsPackageId(id));
}
