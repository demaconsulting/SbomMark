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

using System.Text;
using System.Text.Json;
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <see cref="FolderEngine"/>, reached through <see cref="SbomGenerator"/>, against real folders.
/// </summary>
public class FolderEngineTests
{
    /// <summary>
    ///     Proves that the packages of the deps file become components with their package hash, and that each file is
    ///     contained by the component that contributes it.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_PublishFolder_ListsDepsJsonPackages()
    {
        // Arrange
        using var fixture = new FolderFixture();

        // Act
        var result = SbomGenerator.Generate(fixture.Options());

        // Assert: the subject is a generic application and the packages are NuGet components with the package hash
        var model = ModelOf(result);
        var subject = SubjectOf(model);
        Assert.Equal("pkg:generic/myapp@1.2.3", subject.Purl, ignoreCase: true);
        Assert.Equal(ComponentKind.Application, subject.Kind);
        var json = Find(model, "Newtonsoft.Json");
        Assert.Equal("pkg:nuget/newtonsoft.json@13.0.3", json.Purl, ignoreCase: true);
        Assert.Equal(FolderFixture.JsonPackageSha512, json.Hashes[HashAlgorithmId.Sha512]);
        var native = Find(model, "Native.Pkg");
        Assert.Equal(FolderFixture.NativePackageSha512, native.Hashes[HashAlgorithmId.Sha512]);

        // Assert: the application and the reference assemblies of the deps file are not components
        Assert.Equal(["Lib.Core", "MyApp", "Native.Pkg", "Newtonsoft.Json"], model.Components.Values.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));

        // Assert: the files belong to the component that contributes them, and the rest to the subject
        Assert.True(ContainsFile(model, json, "Newtonsoft.Json.dll"));
        Assert.True(ContainsFile(model, json, "de/Newtonsoft.Json.resources.dll"));
        Assert.True(ContainsFile(model, native, "runtimes/win/native/native.dll"));
        Assert.True(ContainsFile(model, subject, "MyApp.dll"));
        Assert.True(ContainsFile(model, subject, "MyApp.deps.json"));
        Assert.True(ContainsFile(model, subject, "readme.txt"));
        Assert.Equal(8, model.Files.Count);

        // Assert: every file has the three hashes
        Assert.All(model.Files.Values, file => Assert.Equal(3, file.Hashes.Count));

        // Assert: every binary is attributed
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that the direct dependencies hang off the subject, a project reference is contained as a first-party
    ///     component without a NuGet purl, and transitive packages hang off their parent.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_Relationships_FollowDepsGraph()
    {
        using var fixture = new FolderFixture();

        var model = ModelOf(SbomGenerator.Generate(fixture.Options()));

        var subject = SubjectOf(model);
        var json = Find(model, "Newtonsoft.Json");
        var library = Find(model, "Lib.Core");
        var native = Find(model, "Native.Pkg");
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.DependsOn && r.To == json.Key && r.Scope == DependencyScope.Runtime);
        Assert.Contains(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.Contains && r.To == library.Key);
        Assert.Contains(model.Relationships, r => r.From == library.Key && r.Kind == RelationshipKind.DependsOn && r.To == native.Key);
        Assert.DoesNotContain(model.Relationships, r => r.From == subject.Key && r.To == native.Key);

        // The project reference is a first-party component: the generic purl (decision D51), built from source, the version of the subject
        Assert.Equal("pkg:generic/Lib.Core@1.2.3", library.Purl);
        Assert.Equal("1.2.3", library.Version);
        Assert.NotNull(library.Hashes[HashAlgorithmId.Sha512]);
        Assert.Equal(library.Hashes[HashAlgorithmId.Sha256], model.Files["file:Lib.Core.dll"].Hashes[HashAlgorithmId.Sha256]);
        Assert.Equal(GenerationProperties.BuiltFromSource, library.Properties[GenerationProperties.Provenance]);
        Assert.Equal("Fixture Corp", library.Supplier!.Name);
    }

    /// <summary>
    ///     Proves decision D67 for a folder or an installer: a first-party project of the deps files that owns its assembly
    ///     states its dependencies and contents complete (decided on the final graph), carries the three hashes of the
    ///     shipped assembly under its file name, records the evidence sources, and is no finding of SBM7206 or SBM7208.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_DepsProjectLibrary_StatesCompletenessAndCarriesHashes()
    {
        // Arrange and act
        using var fixture = new FolderFixture();
        var result = SbomGenerator.Generate(fixture.Options());
        var model = ModelOf(result);
        var library = Find(model, "Lib.Core");
        var file = model.Files["file:Lib.Core.dll"];

        // Assert: the statements are decided, with the build as the source
        Assert.Equal((Completeness.Complete, Completeness.Complete), (library.DependencyCompleteness, library.ContentCompleteness));
        Assert.Equal(GenerationProperties.CompletenessFromBuild, library.Properties[GenerationProperties.CompletenessSource]);

        // Assert: every hash of the payload entry, the file name and the classification of the assembly, from the payload
        foreach (var algorithm in new[] { HashAlgorithmId.Sha1, HashAlgorithmId.Sha256, HashAlgorithmId.Sha512 })
        {
            Assert.NotNull(library.Hashes[algorithm]);
            Assert.Equal(file.Hashes[algorithm], library.Hashes[algorithm]);
        }

        Assert.Equal("Lib.Core.dll", library.FileName);
        Assert.Equal(true, library.Classification.Executable);
        Assert.Equal(GenerationProperties.HashFromPayload, library.Properties[GenerationProperties.HashSource]);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM7206" or "SBM7208" && d.Message.Contains("Lib.Core", StringComparison.Ordinal));

        // Assert: the packages that the deps file lists are the build's evidence about the packages, not about the project
        Assert.False(Find(model, "Newtonsoft.Json").Properties.ContainsKey(GenerationProperties.CompletenessSource));
    }

    /// <summary>
    ///     Proves that a binary that no component contains and that is not an assembly of the folder's own projects
    ///     is reported as SBM3016.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_UnclaimedBinary_WarnsSbm3016()
    {
        using var fixture = new FolderFixture();
        fixture.WriteFile("Stray.Thing.dll", PackageFixture.Binary("stray"));

        var result = SbomGenerator.Generate(fixture.Options());

        var warning = Assert.Single(result.Diagnostics, d => d.Code == "SBM3016");
        Assert.Contains("Stray.Thing.dll", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an assembly of the folder's own application whose name is neither the subject name nor named by
    ///     a deps file is attributed when the caller passes its assembly name, and is reported when it does not.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_CustomAssemblyName_OwnBinaryAttributed()
    {
        using var fixture = new FolderFixture();
        fixture.WriteFile("Custom.Cli.dll", PackageFixture.Binary("custom"));

        var without = SbomGenerator.Generate(fixture.Options());
        var optionsWith = fixture.Options();
        var with = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = optionsWith.PayloadDirectory,
            SubjectName = optionsWith.SubjectName,
            SubjectVersion = optionsWith.SubjectVersion,
            Supplier = optionsWith.Supplier,
            Timestamp = optionsWith.Timestamp,
            AssemblyNames = ["Custom.Cli"],
        });

        Assert.Contains(without.Diagnostics, d => d.Code == "SBM3016" && d.Message.Contains("Custom.Cli.dll", StringComparison.Ordinal));
        Assert.DoesNotContain(with.Diagnostics, d => d.Code == "SBM3016");
    }

    /// <summary>
    ///     Proves that package names from the deps file of a folder, which are untrusted data, reach the dependency
    ///     report as inert text: no raw HTML, no unescaped pipe and no extra heading.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_HostileDepsFileNames_ReportIsInertText()
    {
        // Arrange: a folder whose deps file names a package with Markdown and HTML in its name
        var folder = Path.Join(Path.GetTempPath(), "sbommark-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllBytes(Path.Join(folder, "Hostile.dll"), PackageFixture.Binary("hostile"));
            File.WriteAllText(
                Path.Join(folder, "Hostile.deps.json"),
                """
                {
                  "runtimeTarget": { "name": ".NETCoreApp,Version=v10.0" },
                  "targets": { ".NETCoreApp,Version=v10.0": {
                    "Hostile/1.0.0": { "dependencies": { "Evil|<b>x</b>[l](javascript:alert(1))": "1.0.0" }, "runtime": { "Hostile.dll": {} } },
                    "Evil|<b>x</b>[l](javascript:alert(1))/1.0.0": { }
                  } },
                  "libraries": {
                    "Hostile/1.0.0": { "type": "project", "sha512": "" },
                    "Evil|<b>x</b>[l](javascript:alert(1))/1.0.0": { "type": "package", "sha512": "" }
                  }
                }
                """);

            // Act
            var document = SbomGenerator.Generate(new SbomGenerationOptions
            {
                PayloadDirectory = folder,
                SubjectName = "Hostile",
                SubjectVersion = "1.0.0",
                Supplier = "Fixture Corp",
                Timestamp = Timestamp,
            }).Document;
            using var writer = new StringWriter();
            document.WriteDependencyReport(writer, new SbomReportOptions());
            var report = writer.ToString();

            // Assert: the name is escaped, and nothing of it is markup
            Assert.Contains("Evil\\|\\<b\\>x\\</b\\>\\[l\\](javascript:alert(1))", report, StringComparison.Ordinal);
            Assert.DoesNotContain("<b>", report, StringComparison.Ordinal);
            Assert.Single(report.Split('\n'), l => l.StartsWith('#') && !l.StartsWith("##", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Proves that two runs give byte-identical documents in both formats and that the identity is that of a folder.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_Twice_IdenticalDocumentsWithFolderIdentity()
    {
        // Arrange and act
        using var fixture = new FolderFixture();
        var first = Save(SbomGenerator.Generate(fixture.Options()).Document, SbomFormat.CycloneDx);
        var second = Save(SbomGenerator.Generate(fixture.Options()).Document, SbomFormat.CycloneDx);
        var spdx = Save(SbomGenerator.Generate(fixture.Options()).Document, SbomFormat.Spdx);

        // Assert: the bytes are identical and the serial number is derived from the folder identity (decision D8)
        Assert.Equal(first, second);
        using var json = JsonDocument.Parse(first);
        var expected = "urn:uuid:" + Uuid5.Create(
            SbomIdentity.Namespace,
            SbomIdentity.DerivationName(ArtifactType.Folder, "MyApp", "1.2.3"));
        Assert.Equal(expected, json.RootElement.GetProperty("serialNumber").GetString());
        Assert.Contains(expected.Substring("urn:uuid:".Length), Encoding.UTF8.GetString(spdx), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a folder without a deps file has only the subject, with unknown dependencies.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_NoDepsFile_OnlySubjectWithUnknownDependencies()
    {
        // Arrange
        using var fixture = new FolderFixture();
        File.Delete(Path.Join(fixture.Folder, "MyApp.deps.json"));

        // Act
        var model = ModelOf(SbomGenerator.Generate(fixture.Options()));

        // Assert
        Assert.Single(model.Components);
        Assert.Equal(Completeness.Unknown, SubjectOf(model).DependencyCompleteness);
        Assert.Equal(Completeness.Complete, SubjectOf(model).ContentCompleteness);
    }

    /// <summary>
    ///     Proves that a deps file that is not valid JSON is a warning and that its components are missing.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_InvalidDepsFile_WarnsSbm3019()
    {
        using var fixture = new FolderFixture();
        fixture.WriteFile("MyApp.deps.json", PackageFixture.Text("{ not json"));

        var result = SbomGenerator.Generate(fixture.Options());

        Assert.Equal("SBM3019", Assert.Single(result.Diagnostics, d => d.Code == "SBM3019").Code);
        Assert.Single(ModelOf(result).Components);
    }

    /// <summary>
    ///     Proves that a subject without a supplier is reported, and that the license of a folder is never guessed.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_NoSupplier_WarnsSbm3006AndSbm3010()
    {
        using var fixture = new FolderFixture();
        var options = new SbomGenerationOptions
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.2.3",
            Timestamp = FolderFixture.Timestamp,
        };

        var result = SbomGenerator.Generate(options);

        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3006");
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3010");
    }

    /// <summary>
    ///     Proves that an empty folder is a warning and not an error.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_EmptyFolder_WarnsSbm3008()
    {
        using var fixture = new FolderFixture();
        var empty = Path.Join(fixture.Root, "empty");
        Directory.CreateDirectory(empty);

        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = empty,
            SubjectName = "Empty",
            SubjectVersion = "1.0.0",
            Supplier = "Fixture Corp",
            Timestamp = FolderFixture.Timestamp,
        });

        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3008");
        Assert.Empty(ModelOf(result).Files);
    }

    /// <summary>
    ///     Proves that a missing folder, a missing name or version, both a package and a folder, and a bad namespace
    ///     base or timestamp are rejected with their codes, and that an unknown kind is an argument error.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_BadInput_Rejected()
    {
        using var fixture = new FolderFixture();
        var valid = fixture.Options();

        Assert.Equal("SBM3007", Code(new SbomGenerationOptions { PayloadDirectory = Path.Join(fixture.Root, "missing"), SubjectName = "A", SubjectVersion = "1" }));
        Assert.Equal("SBM3007", Code(new SbomGenerationOptions { PayloadDirectory = fixture.Folder, SubjectVersion = "1" }));
        Assert.Equal("SBM3007", Code(new SbomGenerationOptions { PayloadDirectory = fixture.Folder, SubjectName = "A" }));
        Assert.Equal("SBM3007", Code(new SbomGenerationOptions { PayloadDirectory = fixture.Folder, SubjectName = "A", SubjectVersion = "1", PackagePath = "x.nupkg" }));
        Assert.Equal("SBM3011", Code(new SbomGenerationOptions { PayloadDirectory = fixture.Folder, SubjectName = "A", SubjectVersion = "1", NamespaceBase = "https://example.org/x?y" }));
        Assert.Equal("SBM3009", Code(new SbomGenerationOptions { PayloadDirectory = fixture.Folder, SubjectName = "A", SubjectVersion = "1", Timestamp = "not a time" }));
        Assert.Throws<ArgumentException>(() => SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = valid.PayloadDirectory,
            SubjectName = "A",
            SubjectVersion = "1",
            SubjectKind = "gadget",
        }));
    }

    /// <summary>
    ///     Proves that the subject kind can be chosen and defaults to an application.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_SubjectKind_ChosenOrApplication()
    {
        using var fixture = new FolderFixture();

        var chosen = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.2.3",
            SubjectKind = "framework",
            Supplier = "Fixture Corp",
            Timestamp = FolderFixture.Timestamp,
        });

        Assert.Equal(ComponentKind.Framework, SubjectOf(ModelOf(chosen)).Kind);
    }

    /// <summary>
    ///     Proves that the subject license, package URL and home page of the options describe a folder that ships as a
    ///     product (a per-framework zip of a tool wrapper): the license is the declared and the concluded license, first
    ///     party, without SBM3010; the purl replaces <c>pkg:generic</c>; the home page is the URL of the subject and the
    ///     fallback of the manufacturer and author URLs.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_SubjectOptions_SetLicensePurlAndHomepage()
    {
        // Arrange: a wrapper folder with a bundled native tool, no deps file and no decoration
        using var fixture = new FolderFixture();
        fixture.WriteFile("pandoc.exe", PackageFixture.Binary("pandoc"));

        // Act
        var result = SbomGenerator.Generate(WrapperOptions(fixture));

        // Assert: the license, the purl and the home page come from the options
        var model = ModelOf(result);
        var subject = SubjectOf(model);
        Assert.Equal("MIT", subject.DeclaredLicense.ToString());
        Assert.Equal("MIT", subject.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.FirstParty, subject.ConcludedProvenance);
        Assert.Equal("pkg:github/demaconsulting/dotnettoolwrapper@1.0.0", subject.Purl);
        Assert.Equal("pkg:github/demaconsulting/dotnettoolwrapper@1.0.0", subject.Key);
        Assert.Equal("https://github.com/demaconsulting/DotnetToolWrapper", subject.Homepage);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3010");

        // Assert: the home page is the URL of the manufacturer and of the author, which no option gives
        Assert.Equal("https://github.com/demaconsulting/DotnetToolWrapper", subject.Manufacturer!.Url);
        Assert.Equal("https://github.com/demaconsulting/DotnetToolWrapper", Assert.Single(model.Creation.Organizations).Url);
    }

    /// <summary>
    ///     Proves that the manufacturer URL and the author URL that the caller gives outrank the home page of the subject,
    ///     which is only their fallback.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_SubjectUrlWithManufacturerAndAuthorUrl_TheirOptionsWin()
    {
        using var fixture = new FolderFixture();
        var options = new SbomGenerationOptions
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "DotnetToolWrapper",
            SubjectVersion = "1.0.0",
            SubjectUrl = "https://github.com/demaconsulting/DotnetToolWrapper",
            Supplier = "DEMA Consulting",
            ManufacturerUrl = "https://demaconsulting.com",
            AuthorUrl = "https://demaconsulting.com/sbom",
            Timestamp = FolderFixture.Timestamp,
        };

        var model = ModelOf(SbomGenerator.Generate(options));

        Assert.Equal("https://github.com/demaconsulting/DotnetToolWrapper", SubjectOf(model).Homepage);
        Assert.Equal("https://demaconsulting.com", SubjectOf(model).Manufacturer!.Url);
        Assert.Equal("https://demaconsulting.com/sbom", Assert.Single(model.Creation.Organizations).Url);
    }

    /// <summary>
    ///     Proves that the change is additive: without the subject options, or with blank ones, the folder is described as
    ///     before (a generic purl, no license, no home page, the warning SBM3010) and both documents are byte-identical.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_NoSubjectOptions_OutputUnchanged()
    {
        // Arrange
        using var fixture = new FolderFixture();
        var blank = new SbomGenerationOptions
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.2.3",
            Supplier = "Fixture Corp",
            Timestamp = FolderFixture.Timestamp,
            SubjectLicense = " ",
            SubjectPurl = string.Empty,
            SubjectUrl = "  ",
        };

        // Act
        var plain = SbomGenerator.Generate(fixture.Options());
        var withBlank = SbomGenerator.Generate(blank);

        // Assert: the subject is described as before
        var subject = SubjectOf(ModelOf(plain));
        Assert.Equal("pkg:generic/MyApp@1.2.3", subject.Purl);
        Assert.Null(subject.Homepage);
        Assert.False(subject.DeclaredLicense.IsExpression);
        Assert.Contains(plain.Diagnostics, d => d.Code == "SBM3010");

        // Assert: blank values change nothing in either format
        Assert.Equal(Save(plain.Document, SbomFormat.CycloneDx), Save(withBlank.Document, SbomFormat.CycloneDx));
        Assert.Equal(Save(plain.Document, SbomFormat.Spdx), Save(withBlank.Document, SbomFormat.Spdx));
    }

    /// <summary>
    ///     Proves that a subject license that is not an SPDX license expression (also a keyword such as NOASSERTION), a
    ///     subject purl that is not a package URL and a home page that is not an absolute http or https URL are the error
    ///     SBM3051 that names the option, and that nothing is generated.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_InvalidSubjectOptions_ErrorSbm3051()
    {
        using var fixture = new FolderFixture();

        AssertSbm3051(fixture, new SbomGenerationOptions { SubjectLicense = "Not-A-License" }, "SubjectLicense");
        AssertSbm3051(fixture, new SbomGenerationOptions { SubjectLicense = "NOASSERTION" }, "SubjectLicense");
        AssertSbm3051(fixture, new SbomGenerationOptions { SubjectPurl = "github/demaconsulting/dotnettoolwrapper" }, "SubjectPurl");
        AssertSbm3051(fixture, new SbomGenerationOptions { SubjectUrl = "demaconsulting/DotnetToolWrapper" }, "SubjectUrl");
        AssertSbm3051(fixture, new SbomGenerationOptions { SubjectUrl = "ftp://example.org/wrapper" }, "SubjectUrl");
    }

    /// <summary>
    ///     Proves that a decoration override of the subject license outranks <c>SubjectLicense</c> (decision D74), while
    ///     the purl and the home page of the options stay, and that no diagnostic reports the difference.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_SubjectLicenseAndDecorationOverride_DecorationWins()
    {
        // Arrange: the option says MIT, the decoration says Apache-2.0 for both licenses
        using var fixture = new FolderFixture();
        var options = new SbomGenerationOptions
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "DotnetToolWrapper",
            SubjectVersion = "1.0.0",
            SubjectLicense = "MIT",
            SubjectPurl = "pkg:github/demaconsulting/dotnettoolwrapper@1.0.0",
            SubjectUrl = "https://github.com/demaconsulting/DotnetToolWrapper",
            Supplier = "DEMA Consulting",
            Timestamp = FolderFixture.Timestamp,
            Decoration = SbomDecoration.Parse(
                "schema: sbommark-decoration/1\noverrides:\n  - match: { name: DotnetToolWrapper }\n    license: Apache-2.0\n    concluded-license: Apache-2.0\n",
                "wrapper.decoration.yaml",
                null),
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: the decoration states both licenses, and the rest of the subject is from the options
        var subject = SubjectOf(ModelOf(result));
        Assert.Equal("Apache-2.0", subject.DeclaredLicense.ToString());
        Assert.Equal("Apache-2.0", subject.ConcludedLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, subject.ConcludedProvenance);
        Assert.Equal("pkg:github/demaconsulting/dotnettoolwrapper@1.0.0", subject.Purl);
        Assert.Equal("https://github.com/demaconsulting/DotnetToolWrapper", subject.Homepage);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "SBM3010" or "SBM3051" or "SBM4009");
    }

    /// <summary>
    ///     Proves that a link in the folder is neither followed nor listed, and is reported as SBM3020.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_Symlink_NotFollowedWarnsSbm3020()
    {
        // Arrange: a link to a file outside the folder; creating a link can need a privilege that the machine lacks
        using var fixture = new FolderFixture();
        var outside = Path.Join(fixture.Root, "outside.txt");
        File.WriteAllText(outside, "secret");
        try
        {
            File.CreateSymbolicLink(Path.Join(fixture.Folder, "link.txt"), outside);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            Assert.Skip("Symbolic links cannot be created here: " + ex.Message);
        }

        // Act
        var result = SbomGenerator.Generate(fixture.Options());

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3020" && d.Message.Contains("link.txt", StringComparison.Ordinal));
        Assert.DoesNotContain(ModelOf(result).Files.Values, f => f.Path == "link.txt");
    }

    /// <summary>
    ///     Proves that the administrative image of an installer gets the identity of an MSI (decision D8) and a creation
    ///     context that says that the hashes are those of the installed bytes, without the fallback warning.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_InstalledBytes_HasMsiIdentityAndInstalledContext()
    {
        // Arrange
        using var fixture = new FolderFixture();

        // Act
        var result = SbomGenerator.Generate(fixture.Options(SbomInstallerEvidence.InstalledBytes));

        // Assert: the identity is that of an MSI, which is not that of a folder of the same name and version
        var cyclonedx = Save(result.Document, SbomFormat.CycloneDx);
        using var json = JsonDocument.Parse(cyclonedx);
        var expected = "urn:uuid:" + Uuid5.Create(
            SbomIdentity.Namespace,
            SbomIdentity.DerivationName(ArtifactType.Msi, "MyApp", "1.2.3"));
        Assert.Equal(expected, json.RootElement.GetProperty("serialNumber").GetString());
        var folderSerial = "urn:uuid:" + Uuid5.Create(
            SbomIdentity.Namespace,
            SbomIdentity.DerivationName(ArtifactType.Folder, "MyApp", "1.2.3"));
        Assert.NotEqual(folderSerial, expected);

        // Assert: the context states the evidence, in both formats, and no warning calls it a fallback
        Assert.Contains("administrative install", Encoding.UTF8.GetString(cyclonedx), StringComparison.Ordinal);
        Assert.Contains("those of the installed bytes", Encoding.UTF8.GetString(Save(result.Document, SbomFormat.Spdx)), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3022");
    }

    /// <summary>
    ///     Proves that the payload that is bound into an installer is labeled as such, with the message SBM3023 and not
    ///     the warning of a fallback.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_PayloadFolder_LabelsPayloadEvidence()
    {
        // Arrange
        using var fixture = new FolderFixture();

        // Act
        var result = SbomGenerator.Generate(fixture.Options(SbomInstallerEvidence.PayloadFolder));

        // Assert
        var info = Assert.Single(result.Diagnostics, d => d.Code == "SBM3023");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM3022");
        Assert.Contains("bound into the installer", Encoding.UTF8.GetString(Save(result.Document, SbomFormat.CycloneDx)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the payload that stands in for an administrative image is labeled as fallback evidence in the
    ///     document and with the warning SBM3022.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_FallbackFolder_LabelsFallbackEvidence()
    {
        // Arrange
        using var fixture = new FolderFixture();

        // Act
        var result = SbomGenerator.Generate(fixture.Options(SbomInstallerEvidence.FallbackFolder));

        // Assert
        var warning = Assert.Single(result.Diagnostics, d => d.Code == "SBM3022");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        var text = Encoding.UTF8.GetString(Save(result.Document, SbomFormat.CycloneDx));
        Assert.Contains("fallback evidence", text, StringComparison.Ordinal);
        Assert.Contains("not verified against the installed bytes", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an installer evidence that is not one of the defined values is rejected, so that no document has
    ///     the identity of an MSI with the evidence of a plain folder.
    /// </summary>
    [Fact]
    public void FolderEngine_Generate_UndefinedInstallerEvidence_Rejected()
    {
        using var fixture = new FolderFixture();

        Assert.Throws<ArgumentException>(() => SbomGenerator.Generate(fixture.Options((SbomInstallerEvidence)99)));
    }

    /// <summary>
    ///     Creates the options of a tool wrapper folder that describes itself with the subject options.
    /// </summary>
    /// <param name="fixture">The folder fixture.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions WrapperOptions(FolderFixture fixture) =>
        new()
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "DotnetToolWrapper",
            SubjectVersion = "1.0.0",
            SubjectLicense = "MIT",
            SubjectPurl = "pkg:github/demaconsulting/dotnettoolwrapper@1.0.0",
            SubjectUrl = "https://github.com/demaconsulting/DotnetToolWrapper",
            Supplier = "DEMA Consulting",
            Timestamp = FolderFixture.Timestamp,
        };

    /// <summary>
    ///     Asserts that the wrapper options with one invalid subject option are the error SBM3051 that names the option.
    /// </summary>
    /// <param name="fixture">The folder fixture.</param>
    /// <param name="invalid">The options that hold only the invalid value.</param>
    /// <param name="option">The name of the option that the message must hold.</param>
    private static void AssertSbm3051(FolderFixture fixture, SbomGenerationOptions invalid, string option)
    {
        var options = new SbomGenerationOptions
        {
            PayloadDirectory = fixture.Folder,
            SubjectName = "DotnetToolWrapper",
            SubjectVersion = "1.0.0",
            Supplier = "DEMA Consulting",
            Timestamp = FolderFixture.Timestamp,
            SubjectLicense = invalid.SubjectLicense,
            SubjectPurl = invalid.SubjectPurl,
            SubjectUrl = invalid.SubjectUrl,
        };
        var diagnostic = Assert.Single(Assert.Throws<SbomException>(() => SbomGenerator.Generate(options)).Diagnostics);
        Assert.Equal("SBM3051", diagnostic.Code);
        Assert.Contains(option, diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Generates with options that must fail and returns the first error code.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The code of the first diagnostic of the exception.</returns>
    private static string Code(SbomGenerationOptions options) =>
        Assert.Throws<SbomException>(() => SbomGenerator.Generate(options)).Diagnostics[0].Code;

    /// <summary>
    ///     Saves a document to bytes.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="format">The format.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Save(SbomDocument document, SbomFormat format)
    {
        using var stream = new MemoryStream();
        document.Save(stream, format);
        return stream.ToArray();
    }
}
