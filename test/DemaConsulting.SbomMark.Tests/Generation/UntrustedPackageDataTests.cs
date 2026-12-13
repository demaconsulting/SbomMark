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

using System.Xml;
using DemaConsulting.SbomMark.Generation;
using static DemaConsulting.SbomMark.Tests.Generation.LinkSupport;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Tests of the hardening of the reads of untrusted package data: the validation of the ids, versions and paths of
///     an assets file, the refusal of links on every target framework, and the bounded reads of the nuspec, the text
///     files and the <c>packages.config</c> file.
/// </summary>
public class UntrustedPackageDataTests
{
    /// <summary>
    ///     Proves which ids, versions and paths of an assets library are accepted: a path must be exactly
    ///     <c>id/version</c>, so that it cannot name another folder of the package cache.
    /// </summary>
    /// <param name="name">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="path">The path, or null.</param>
    /// <param name="expected">Whether the entry is accepted.</param>
    [Theory]
    [InlineData("Good.Pkg", "1.0.0", null, true)]
    [InlineData("Good.Pkg", "1.0.0", "good.pkg/1.0.0", true)]
    [InlineData("Good.Pkg", "1.0", "good.pkg/1.0.0", true)]
    [InlineData("Good.Pkg", "1.0.0-beta.1+meta", "good.pkg/1.0.0-beta.1", true)]
    [InlineData("Good.Pkg", "1.0.0", "decoy/1.0.0", false)]
    [InlineData("Good.Pkg", "1.0.0", "good.pkg/2.0.0", false)]
    [InlineData("Good.Pkg", "1.0.0", "good.pkg/1.0.0/../../decoy/1.0.0", false)]
    [InlineData("Good.Pkg", "1.0.0", "../good.pkg/1.0.0", false)]
    [InlineData("Good.Pkg", "1.0.0", "/good.pkg/1.0.0", false)]
    [InlineData("Good.Pkg", "1.0.0", "good.pkg\\1.0.0", false)]
    [InlineData("Good.Pkg", "1.0.0", "C:/good.pkg/1.0.0", false)]
    [InlineData("Good.Pkg", "1.0.0", "good.pkg/1.0.0/", false)]
    [InlineData("Good.Pkg", "1.0.0", "good.pkg", false)]
    [InlineData("..", "1.0.0", "../1.0.0", false)]
    [InlineData("Good/Pkg", "1.0.0", null, false)]
    [InlineData("Good.Pkg", "1.0.0/../x", null, false)]
    [InlineData("Good.Pkg", "not a version", null, false)]
    [InlineData("", "1.0.0", null, false)]
    public void AssetsDetector_IsSafeEntry_AcceptsOnlyTheFolderOfThePackage(string name, string version, string? path, bool expected) =>
        Assert.Equal(expected, AssetsDetector.IsSafeEntry(new AssetsLibrary(name, version, false, null, path, [])));

    /// <summary>
    ///     Proves that a library whose path names a decoy folder inside the package cache is not attributed that
    ///     folder's metadata: the dependency is kept in the graph, the metadata is missing (SBM3003) and the decoy's
    ///     description is not used.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_AssetsPathNamesDecoyFolder_NotAttributed()
    {
        // Arrange: Good has no cache folder of its own, and the assets file points its path at the decoy's folder
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Decoy", "1.0.0", "<authors>Mallory Ltd.</authors><description>Decoy description</description><license type=\"expression\">MIT</license>");
        var assets = fixture.Assets("Fixture.Lib").Package("Good", "1.0.0", ["lib/net10.0/Good.dll"], direct: true).Write();
        File.WriteAllText(assets, File.ReadAllText(assets).Replace("\"good/1.0.0\"", "\"decoy/1.0.0\""));
        var package = fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Lib", "1.0.0", "<authors>Contoso Ltd.</authors>", new Dictionary<string, string> { ["Good"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");

        // Act
        var result = SbomGenerator.Generate(GenerationScenarios.Options(package, assets));
        var good = GenerationScenarios.Find(GenerationScenarios.ModelOf(result), "Good");

        // Assert
        Assert.Contains("is not valid", Assert.Single(result.Diagnostics, d => d.Code == "SBM3003").Message, StringComparison.Ordinal);
        Assert.NotEqual("Decoy description", good.Description);
        Assert.Null(good.Supplier);
    }

    /// <summary>
    ///     Proves that a package folder whose nuspec names another package is not attributed to the library.
    /// </summary>
    [Fact]
    public void SbomGenerator_Generate_NuspecNamesAnotherPackage_NotAttributed()
    {
        // Arrange: the folder of Good holds the nuspec of Other
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Good", "1.0.0", "<authors>Contoso Ltd.</authors>");
        File.WriteAllText(
            Path.Join(fixture.Packages, "good", "1.0.0", "good.nuspec"),
            PackageFixture.Nuspec("Other", "1.0.0", "<authors>Mallory Ltd.</authors><description>Other description</description>"));
        var assets = fixture.Assets("Fixture.Lib").Package("Good", "1.0.0", ["lib/net10.0/Good.dll"], direct: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Lib", "1.0.0", "<authors>Contoso Ltd.</authors>", new Dictionary<string, string> { ["Good"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");

        // Act
        var result = SbomGenerator.Generate(GenerationScenarios.Options(package, assets));
        var good = GenerationScenarios.Find(GenerationScenarios.ModelOf(result), "Good");

        // Assert
        Assert.Contains("names another package", Assert.Single(result.Diagnostics, d => d.Code == "SBM3003").Message, StringComparison.Ordinal);
        Assert.NotEqual("Other description", good.Description);
    }

    /// <summary>
    ///     Proves that a package folder whose nuspec has a version that is not a package version, or another version, is
    ///     not attributed to the library: a version that cannot be parsed never matches.
    /// </summary>
    /// <param name="nuspecVersion">The version that the nuspec of the folder names.</param>
    [Theory]
    [InlineData("garbage")]
    [InlineData("2.0.0")]
    public void SbomGenerator_Generate_NuspecWithWrongOrInvalidVersion_NotAttributed(string nuspecVersion)
    {
        // Arrange: the folder of Good 1.0.0 holds a nuspec of Good with another version
        using var fixture = new PackageFixture();
        fixture.AddCachedPackage("Good", "1.0.0", "<authors>Contoso Ltd.</authors>");
        File.WriteAllText(
            Path.Join(fixture.Packages, "good", "1.0.0", "good.nuspec"),
            PackageFixture.Nuspec("Good", nuspecVersion, "<authors>Mallory Ltd.</authors><description>Decoy description</description>"));
        var assets = fixture.Assets("Fixture.Lib").Package("Good", "1.0.0", ["lib/net10.0/Good.dll"], direct: true).Write();
        var package = fixture.WriteNupkg(
            "fixture.lib.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Lib", "1.0.0", "<authors>Contoso Ltd.</authors>", new Dictionary<string, string> { ["Good"] = "1.0.0" }),
            new Dictionary<string, byte[]> { ["lib/net10.0/Fixture.Lib.dll"] = PackageFixture.Binary("lib") },
            "Fixture.Lib.nuspec");

        // Act
        var result = SbomGenerator.Generate(GenerationScenarios.Options(package, assets));
        var good = GenerationScenarios.Find(GenerationScenarios.ModelOf(result), "Good");

        // Assert
        Assert.Contains("names another package or version", Assert.Single(result.Diagnostics, d => d.Code == "SBM3003").Message, StringComparison.Ordinal);
        Assert.NotEqual("Decoy description", good.Description);
    }

    /// <summary>
    ///     Proves, on every target framework, that a file that is a link out of the package folder is not read, that a
    ///     folder on the way that is a link is not entered, and that a link is not listed where it is skipped.
    /// </summary>
    [Fact]
    public void ConfinedFiles_Links_OutOfPackageFolder_NeverRead()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var outside = Directory.CreateDirectory(Path.Join(fixture.Root, "outside")).FullName;
        File.WriteAllText(Path.Join(outside, "secret.txt"), "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty, new Dictionary<string, byte[]> { ["real/ok.txt"] = PackageFixture.Text("inside") });
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        RequireFolderLink(Path.Join(directory, "linked"), outside);
        var folder = new PackageFolder(fixture.Packages, Path.Join("evil", "1.0.0"));

        // Act / Assert: a folder link to the outside is not entered, and a real file is still read
        Assert.Null(PackageMetadataResolver.ReadFileText(folder, "linked/secret.txt"));
        Assert.Equal("inside", PackageMetadataResolver.ReadFileText(folder, "real/ok.txt"));
        Assert.DoesNotContain("linked", ConfinedFiles.ListSubfolders(folder));
        Assert.Empty(ConfinedFiles.FindFiles(folder, "linked", _ => true, new WalkLimits(4, 100, 1000), out _));
        Assert.False(ConfinedFiles.DirectoryExists(Path.Join(fixture.Packages, "evil"), "1.0.0/linked"));
    }

    /// <summary>
    ///     Proves, on every target framework, that a file that is a symbolic link out of the package folder is not
    ///     read as a license or notice text (skipped where the account cannot create a symbolic link).
    /// </summary>
    [Fact]
    public void ConfinedFiles_FileLink_OutOfPackageFolder_NeverRead()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var outside = Directory.CreateDirectory(Path.Join(fixture.Root, "outside")).FullName;
        File.WriteAllText(Path.Join(outside, "secret.txt"), "secret");
        fixture.AddCachedPackage("Evil", "1.0.0", string.Empty);
        var directory = Path.Join(fixture.Packages, "evil", "1.0.0");
        var folder = new PackageFolder(fixture.Packages, Path.Join("evil", "1.0.0"));
        RequireFileLink(Path.Join(directory, "LICENSE.txt"), Path.Join(outside, "secret.txt"));
        RequireFileLink(Path.Join(directory, "NOTICE"), Path.Join(outside, "secret.txt"));

        // Act / Assert
        Assert.Null(PackageMetadataResolver.ReadFileText(folder, "LICENSE.txt"));
        Assert.Null(PackageMetadataResolver.ReadNoticeText(folder));
    }

    /// <summary>
    ///     Proves that a nuspec above the limit is refused as malformed, and one inside it is parsed.
    /// </summary>
    [Fact]
    public void NuspecInfo_Parse_AboveLimit_Refused()
    {
        // Arrange
        var padding = new string('x', (int)NuspecInfo.MaxBytes);
        var big = "<package><metadata><id>A</id><version>1.0.0</version><description>" + padding + "</description></metadata></package>";
        var small = "<package><metadata><id>A</id><version>1.0.0</version></metadata></package>";
        using var bigStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(big));
        using var smallStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(small));

        // Act / Assert
        Assert.Throws<XmlException>(() => NuspecInfo.Parse(bigStream));
        Assert.Equal("A", NuspecInfo.Parse(smallStream).Id);
    }

    /// <summary>
    ///     Proves that a license or notice text above the limit is not read (null), and one inside it is, with LF line
    ///     endings.
    /// </summary>
    [Fact]
    public void PayloadReader_ReadText_AboveLimit_Null()
    {
        // Arrange
        using var big = new MemoryStream(new byte[PayloadReader.MaxTextBytes + 1]);
        using var small = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("a\r\nb"));

        // Act / Assert
        Assert.Null(PayloadReader.ReadText(big));
        Assert.Equal("a\nb", PayloadReader.ReadText(small));
    }

    /// <summary>
    ///     Proves that a <c>packages.config</c> above the limit is reported (SBM3036) without being parsed, and that
    ///     one that is not there is reported too.
    /// </summary>
    [Fact]
    public void PackagesConfigFile_Read_AboveLimitOrMissing_ReportsSbm3036()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var big = Path.Join(fixture.Root, "big.config");
        using (var stream = File.Create(big))
        {
            stream.SetLength(PackagesConfigFile.MaxBytes + 1);
        }

        // Act
        var bigDiagnostics = new DiagnosticList();
        var missingDiagnostics = new DiagnosticList();

        // Assert
        Assert.Null(PackagesConfigFile.Read(big, bigDiagnostics));
        Assert.Contains("larger than", Assert.Single(bigDiagnostics.ToList()).Message, StringComparison.Ordinal);
        Assert.Null(PackagesConfigFile.Read(Path.Join(fixture.Root, "none.config"), missingDiagnostics));
        Assert.Contains("does not exist", Assert.Single(missingDiagnostics.ToList()).Message, StringComparison.Ordinal);
    }
}
