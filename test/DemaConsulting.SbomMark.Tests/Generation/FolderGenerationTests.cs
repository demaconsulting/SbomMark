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

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     System and subsystem tests of the folder generation of SbomMarkCore, through the public API only.
/// </summary>
public class FolderGenerationTests
{
    /// <summary>
    ///     Proves that the restore graph of an assets file adds the licenses of its packages to the SBOM of a publish
    ///     folder, written in both formats, and that a single-file publish gets the information SBM3043 without the file
    ///     and its packages with it.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_FolderWithAssets_RestoreGraphAndSingleFileInformation()
    {
        // Arrange: a publish folder whose deps file lists a package, a single-file publish of another application, and
        // the assets file and package folder of the project
        using var fixture = new FolderFixture();
        using var packages = new PackageFixture();
        packages.AddCachedPackage(
            "Newtonsoft.Json",
            "13.0.3",
            "<authors>Json Authors</authors><license type=\"expression\">MIT</license>",
            new Dictionary<string, byte[]> { ["lib/net6.0/Newtonsoft.Json.dll"] = PackageFixture.Binary("json") });
        var assets = packages.Assets("MyApp", "net10.0")
            .Package("Newtonsoft.Json", "13.0.3", ["lib/net6.0/Newtonsoft.Json.dll"], direct: true)
            .Write();
        var bundle = Path.Join(packages.Root, "bundle");
        Directory.CreateDirectory(bundle);
        File.WriteAllBytes(Path.Join(bundle, "MyApp.exe"), SingleFileBundleTests.Host(4096));

        SbomGenerationOptions Options(string folder, params SbomAssetsBinding[] bindings) => new()
        {
            PayloadDirectory = folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.2.3",
            Supplier = "Fixture Corp",
            Timestamp = FolderFixture.Timestamp,
            Assets = bindings,
            PackageFolders = [packages.Packages],
        };

        // Act
        var publish = SbomGenerator.Generate(Options(fixture.Folder, new SbomAssetsBinding { Path = assets }));
        var without = SbomGenerator.Generate(Options(bundle));
        var with = SbomGenerator.Generate(Options(bundle, new SbomAssetsBinding { Path = assets }));

        // Assert: the license comes from the restore graph and survives both formats
        Assert.Equal("MIT", publish.Document.Components.Single(c => c.Name == "Newtonsoft.Json").License);
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            using var stream = new MemoryStream();
            publish.Document.Save(stream, format);
            stream.Position = 0;
            Assert.Equal("MIT", SbomDocument.Load(stream).Components.Single(c => c.Name == "Newtonsoft.Json").License);
        }

        // Assert: the single-file publish is reported without the file, and lists the package with it
        Assert.Contains(without.Diagnostics, d => d.Code == "SBM3043" && d.Severity == SbomSeverity.Info);
        Assert.DoesNotContain(without.Document.Components, c => c.Name == "Newtonsoft.Json");
        Assert.DoesNotContain(with.Diagnostics, d => d.Code == "SBM3043");
        Assert.Contains(with.Document.Components, c => c.Name == "Newtonsoft.Json");
    }

    /// <summary>
    ///     Proves that the SBOM of a publish folder lists the packages of its deps file with their versions, and the
    ///     files of the folder.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_PublishFolder_ListsDepsJsonPackages()
    {
        // Arrange
        using var fixture = new FolderFixture();

        // Act
        var document = SbomGenerator.Generate(fixture.Options()).Document;

        // Assert: the subject is the folder, and the packages of the deps file are its components
        Assert.Equal("MyApp", document.Subject!.Name);
        Assert.Equal("1.2.3", document.Subject.Version);
        Assert.Equal(
            ["Lib.Core", "MyApp", "Native.Pkg", "Newtonsoft.Json"],
            document.Components.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
        var json = document.Components.Single(c => c.Name == "Newtonsoft.Json");
        Assert.Equal("13.0.3", json.Version);
        Assert.Contains(json, document.Subject.DependsOn);
    }

    /// <summary>
    ///     Proves that the folder SBOM is written and read back in both formats with the same components, and that the
    ///     identity of a folder differs from that of a package with the same name and version.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Folder_BothFormatsRoundTrip()
    {
        // Arrange
        using var fixture = new FolderFixture();
        var document = SbomGenerator.Generate(fixture.Options()).Document;

        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            // Act: write and read back
            using var stream = new MemoryStream();
            document.Save(stream, format);
            stream.Position = 0;
            var loaded = SbomDocument.Load(stream);

            // Assert
            Assert.Equal(format, loaded.Format);
            Assert.Equal(
                document.Components.Select(c => c.Name),
                loaded.Components.Select(c => c.Name));
            Assert.Equal(document.Subject!.Purl, loaded.Subject!.Purl);
        }
    }

    /// <summary>
    ///     Proves that a decoration applies to a folder SBOM like to any other: the supplier that a folder cannot
    ///     derive from a deps file is set from the decoration.
    /// </summary>
    [Fact]
    public void GenerationSubsystem_Folder_DecorationSetsSupplier()
    {
        // Arrange
        using var fixture = new FolderFixture();
        var decorationPath = Path.Join(fixture.Root, "decoration.yaml");
        File.WriteAllText(
            decorationPath,
            "schema: sbommark-decoration/1\noverrides:\n  - match: { name: Newtonsoft.Json }\n    supplier: { organization: James Newton-King }\n");
        var options = new SbomGenerationOptions
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.2.3",
            Supplier = "Fixture Corp",
            Timestamp = FolderFixture.Timestamp,
            Decoration = SbomDecoration.Load(decorationPath),
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert
        Assert.Equal("James Newton-King", result.Document.Components.Single(c => c.Name == "Newtonsoft.Json").Supplier);
    }
}
