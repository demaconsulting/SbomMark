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
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;
using static DemaConsulting.SbomMark.Tests.Generation.GenerationScenarios;
using static DemaConsulting.SbomMark.Tests.Generation.InputSbomScenarios;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Tests of the <c>InputSbomDetector</c> class (decisions D31 and D38): the SBOMs of other tools that the caller
///     names, each with the role of its root. The vendor SBOM is a synthetic SPDX 2.3 document of the shape that sits
///     next to vendored code.
/// </summary>
public class InputSbomDetectorTests
{
    /// <summary>
    ///     Generates the SBOM of the hand-packed arm platform package with input SBOMs.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="inputs">The input SBOMs.</param>
    /// <returns>The result.</returns>
    private static SbomGenerationResult Generate(PackageFixture fixture, params SbomInputSbom[] inputs)
    {
        NativePackageScenarios.AddHeadersPackage(fixture, withSbom: false);
        var package = NativePackageScenarios.PlatformArm(fixture);
        var options = NativePackageScenarios.Options(fixture, package);
        return SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            PackageFolders = options.PackageFolders,
            Timestamp = options.Timestamp,
            InputSboms = inputs,
        });
    }

    /// <summary>
    ///     Gets the edges of a kind from a component to another one.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="from">The source component.</param>
    /// <param name="kind">The relationship kind.</param>
    /// <param name="to">The target component.</param>
    /// <returns>The edges.</returns>
    private static List<Relationship> Edges(SbomModel model, Component from, RelationshipKind kind, Component to) =>
        [.. model.Relationships.Where(r => r.From == from.Key && r.Kind == kind && r.To == to.Key)];

    /// <summary>
    ///     Proves the default role: the root of the vendor SBOM becomes a component that the subject contains, with its
    ///     tree; the declared licenses come in and the concluded licenses do not; a build tool is left out and counted;
    ///     the provenance names the file; and one information message says what was merged.
    /// </summary>
    [Fact]
    public void InputSbomDetector_ContainedRole_AddsRootAndTreeBeneathSubject()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Write(fixture, VendorSdk());

        // Act
        var result = Generate(fixture, new SbomInputSbom { Path = path });
        var model = ModelOf(result);

        // Assert: the tree is contained, the subject contains the root
        var subject = SubjectOf(model);
        var root = Find(model, "VendorSdk");
        var rtos = Find(model, "Vendored RTOS");
        var net = Find(model, "Vendored TCP-IP Stack");
        Assert.Equal("pkg:generic/vendor-sdk@" + VendorVersion, root.Purl);
        Assert.Single(Edges(model, subject, RelationshipKind.Contains, root));
        Assert.Single(Edges(model, root, RelationshipKind.Contains, rtos));
        Assert.Single(Edges(model, root, RelationshipKind.Contains, net));
        Assert.DoesNotContain(model.Relationships, r => r.To == root.Key && r.Kind == RelationshipKind.DependsOn);

        // Declared licenses are copied, concluded ones are not
        Assert.Equal("BSD-3-Clause", root.DeclaredLicense.ToString());
        Assert.Equal("MIT", rtos.DeclaredLicense.ToString());
        Assert.All([root, rtos, net], c => Assert.False(c.ConcludedLicense.IsExpression));
        Assert.Equal("Contoso Ltd.", rtos.Supplier?.Name);

        // Provenance: the detector and the file name with the format and the time of the document
        Assert.All([root, rtos, net], c =>
        {
            Assert.Equal("input-sbom", c.Properties["sbommark:detector"]);
            Assert.Equal(VendorSource, c.Properties["sbommark:sourceSbom"]);
        });

        // The build tool does not ship
        Assert.DoesNotContain(model.Components.Values, c => c.Name == "Example Flasher");
        var info = Assert.Single(result.Diagnostics, d => d.Code == "SBM3042");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains(VendorFileName + " (root VendorSdk " + VendorVersion + " as contained; 3 components added, 1 build-only and 0 not reached from the root left out)", info.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity >= SbomSeverity.Warning && d.Code.StartsWith("SBM30", StringComparison.Ordinal) && d.Code != "SBM3035");
    }

    /// <summary>
    ///     Proves that both formats write the contained tree and that the result does not depend on the run.
    /// </summary>
    [Fact]
    public void InputSbomDetector_ContainedRole_BothFormatsWriteTheTreeDeterministically()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Write(fixture, VendorSdk());

        // Act
        var first = ModelOf(Generate(fixture, new SbomInputSbom { Path = path, Role = "CONTAINED" }));
        var (spdx, _) = SaveJson(first, SbomFormat.Spdx);
        var (cdx, _) = SaveJson(first, SbomFormat.CycloneDx);
        var second = Save(Generate(fixture, new SbomInputSbom { Path = path }).Document, SbomFormat.Spdx).Bytes;

        // Assert
        string? Id(string name) => Text(SpdxPackage(spdx, name), "SPDXID");
        Assert.Single(SpdxRelationships(spdx, Id("Contoso.Platform.arm"), "CONTAINS", Id("VendorSdk")));
        Assert.Single(SpdxRelationships(spdx, Id("VendorSdk"), "CONTAINS", Id("Vendored RTOS")));
        Assert.Contains(AllCdxComponents(cdx), c => Text(c, "name") == "Vendored TCP-IP Stack");
        Assert.Equal(Convert.ToBase64String(Save(Generate(fixture, new SbomInputSbom { Path = path }).Document, SbomFormat.Spdx).Bytes), Convert.ToBase64String(second));
    }

    /// <summary>
    ///     Proves the role <c>subject</c>: the root is the subject, so its components and edges are added under it and
    ///     the subject keeps its own identity, license and hashes.
    /// </summary>
    [Fact]
    public void InputSbomDetector_SubjectRole_AddsTreeUnderSubject()
    {
        // Arrange: another generator described this very package, with a bundled component and a different description
        using var fixture = new PackageFixture();
        var document = Document(
            [
                Package("Contoso.Platform.arm", "SPDXRef-Root", NativePackageScenarios.PackageVersion, "Apache-2.0", "pkg:nuget/Contoso.Platform.arm@" + NativePackageScenarios.PackageVersion),
                Package("Bundled Codec", "SPDXRef-Codec", "4.1.0", "MIT", "pkg:github/contoso/bundled-codec@4.1.0"),
            ],
            [Relationship("SPDXRef-Root", "CONTAINS", "SPDXRef-Codec")]);
        var path = Write(fixture, document, "other-generator.spdx.json");

        // Act
        var result = Generate(fixture, new SbomInputSbom { Path = path, Role = "subject" });
        var model = ModelOf(result);

        // Assert
        var subject = SubjectOf(model);
        var codec = Find(model, "Bundled Codec");
        Assert.Single(Edges(model, subject, RelationshipKind.Contains, codec));
        Assert.Equal("MIT", subject.DeclaredLicense.ToString());
        Assert.Equal("input-sbom", codec.Properties["sbommark:detector"]);
        Assert.Contains("input-sbom", subject.Properties["sbommark:detector"], StringComparison.Ordinal);
        Assert.Equal(1, model.Components.Values.Count(c => c.Name == "Contoso.Platform.arm"));
        Assert.Contains("as subject; 1 components added", Assert.Single(result.Diagnostics, d => d.Code == "SBM3042").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the dependency roles: the root is a dependency of the subject with the scope of the role, and the
    ///     scope metadata overrides the default.
    /// </summary>
    [Theory]
    [InlineData("depends-on", null, "Runtime")]
    [InlineData("depends-on", "development", "Development")]
    [InlineData("build-tool", null, "Build")]
    [InlineData("build-tool", "development", "Development")]
    public void InputSbomDetector_DependencyRoles_AddDependencyWithScope(string role, string? scope, string expectedScope)
    {
        var expected = Enum.Parse<DependencyScope>(expectedScope);
        // Arrange: the root depends on the RTOS; inside a tool the tree takes the scope of the tool
        using var fixture = new PackageFixture();
        var document = Document(
            [
                Package("Example Tool", "SPDXRef-Root", "3.0.0", "MIT", "pkg:generic/example-tool@3.0.0"),
                Package("Tool Runtime Lib", "SPDXRef-Lib", "1.0.0", "MIT", "pkg:generic/tool-lib@1.0.0"),
            ],
            [Relationship("SPDXRef-Root", "DEPENDS_ON", "SPDXRef-Lib")]);
        var path = Write(fixture, document, "tool.spdx.json");

        // Act
        var model = ModelOf(Generate(fixture, new SbomInputSbom { Path = path, Role = role, Scope = scope }));

        // Assert
        var subject = SubjectOf(model);
        var tool = Find(model, "Example Tool");
        var lib = Find(model, "Tool Runtime Lib");
        Assert.Equal(expected, Assert.Single(Edges(model, subject, RelationshipKind.DependsOn, tool)).Scope);
        Assert.Equal(expected, Assert.Single(Edges(model, tool, RelationshipKind.DependsOn, lib)).Scope);
        Assert.DoesNotContain(model.Relationships, r => r.From == subject.Key && r.Kind == RelationshipKind.Contains && r.To == tool.Key);
    }

    /// <summary>
    ///     Proves the link roles: the root is a runtime dependency with the linkage and the basis <c>declared</c>, and the
    ///     SPDX document writes the link type.
    /// </summary>
    [Theory]
    [InlineData("static-link", "static", "STATIC_LINK")]
    [InlineData("dynamic-link", "dynamic", "DYNAMIC_LINK")]
    public void InputSbomDetector_LinkRoles_RecordDeclaredLinkage(string role, string linkage, string spdxType)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Write(fixture, VendorSdk());

        // Act
        var model = ModelOf(Generate(fixture, new SbomInputSbom { Path = path, Role = role }));
        var (spdx, _) = SaveJson(model, SbomFormat.Spdx);

        // Assert
        var root = Find(model, "VendorSdk");
        Assert.Equal(linkage, root.Properties["sbommark:linkage"]);
        Assert.Equal("declared", root.Properties["sbommark:linkageBasis"]);
        Assert.Equal(DependencyScope.Runtime, Assert.Single(Edges(model, SubjectOf(model), RelationshipKind.DependsOn, root)).Scope);
        string? Id(string name) => Text(SpdxPackage(spdx, name), "SPDXID");
        Assert.Single(SpdxRelationships(spdx, Id("Contoso.Platform.arm"), spdxType, Id("VendorSdk")));
    }

    /// <summary>
    ///     Proves precedence: a root that the run knows already (the headers package that the nuspec declares) keeps its
    ///     data, a gap is filled, and a different declared license is kept as information and as the property
    ///     <c>sbommark:conflict</c> that names the input SBOM.
    /// </summary>
    [Fact]
    public void InputSbomDetector_KnownRoot_KeepsEvidenceAndRecordsConflict()
    {
        // Arrange: the nuspec of the headers package says MIT, the input SBOM says Apache-2.0
        using var fixture = new PackageFixture();
        var document = Document(
            [Package("Contoso.Platform.headers", "SPDXRef-Root", NativePackageScenarios.PackageVersion, "Apache-2.0", "pkg:nuget/Contoso.Platform.headers@" + NativePackageScenarios.PackageVersion)],
            []);
        var path = Write(fixture, document, "headers.spdx.json");

        // Act
        var result = Generate(fixture, new SbomInputSbom { Path = path, Role = "depends-on" });
        var model = ModelOf(result);

        // Assert
        var headers = Find(model, "Contoso.Platform.headers");
        Assert.Equal("MIT", headers.DeclaredLicense.ToString());
        Assert.Equal("declaredLicense=Apache-2.0", headers.Properties["sbommark:conflict"]);
        Assert.Equal("input-sbom,nuspec", headers.Properties["sbommark:detector"]);
        var info = Assert.Single(result.Diagnostics, d => d.Code == "SBM3027");
        Assert.Contains("'Apache-2.0' of the input SBOM 'headers.spdx.json' differs", info.Message, StringComparison.Ordinal);
        Assert.Equal(1, model.Components.Values.Count(c => c.Name == "Contoso.Platform.headers"));
    }

    /// <summary>
    ///     Proves that an input SBOM works for a folder and an installer image, whose evidence is independent of the
    ///     subject (decision D33).
    /// </summary>
    [Fact]
    public void InputSbomDetector_Folder_MergesTheSbom()
    {
        // Arrange
        using var folder = new FolderFixture();
        var path = Path.Join(folder.Root, VendorFileName);
        File.WriteAllBytes(path, VendorSdk());

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = folder.Folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.2.3",
            Supplier = "Contoso Ltd.",
            Timestamp = Timestamp,
            InputSboms = [new SbomInputSbom { Path = path }],
        });
        var model = ModelOf(result);

        // Assert
        Assert.Single(Edges(model, SubjectOf(model), RelationshipKind.Contains, Find(model, "VendorSdk")));
        Assert.Equal(VendorSource, Find(model, "Vendored RTOS").Properties["sbommark:sourceSbom"]);
    }

    /// <summary>
    ///     Proves the errors: a file that is missing, too large, not an SBOM or without one root, a role or scope that is
    ///     not allowed, and a root that is the subject, are all SBM3041, reported together.
    /// </summary>
    [Fact]
    public void InputSbomDetector_UnusableEntries_AreErrorsAndAllReported()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var good = Write(fixture, VendorSdk());
        var text = Write(fixture, Encoding.UTF8.GetBytes("not an sbom"), "text.json");
        var tooLarge = Path.Join(fixture.Root, "large.spdx.json");
        using (var stream = File.Create(tooLarge))
        {
            stream.SetLength(InputSbomDetector.MaxBytes + 1);
        }

        var noRoot = Write(fixture, Encoding.UTF8.GetBytes("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"components\":[{\"type\":\"library\",\"name\":\"x\"}]}"), "no-root.cdx.json");
        var severalRoots = Write(
            fixture,
            Document([Package("A", "SPDXRef-Root", "1.0.0", "MIT", null), Package("B", "SPDXRef-B", "1.0.0", "MIT", null)], [], "SPDXRef-Root", "SPDXRef-B"),
            "several.spdx.json");
        var self = Write(
            fixture,
            Document([Package("Contoso.Platform.arm", "SPDXRef-Root", NativePackageScenarios.PackageVersion, "MIT", "pkg:nuget/Contoso.Platform.arm@" + NativePackageScenarios.PackageVersion)], []),
            "self.spdx.json");

        // Act
        var ex = Assert.Throws<SbomException>(() => Generate(
            fixture,
            new SbomInputSbom { Path = good },
            new SbomInputSbom { Path = Path.Join(fixture.Root, "missing.spdx.json") },
            new SbomInputSbom { Path = text },
            new SbomInputSbom { Path = tooLarge },
            new SbomInputSbom { Path = noRoot },
            new SbomInputSbom { Path = severalRoots },
            new SbomInputSbom { Path = self },
            new SbomInputSbom { Path = good, Role = "vendored" },
            new SbomInputSbom { Path = good, Scope = "build" },
            new SbomInputSbom { Path = good, Role = "static-link", Scope = "build" },
            new SbomInputSbom { Path = good, Role = "build-tool", Scope = "runtime" },
            new SbomInputSbom { Path = good, Role = "depends-on", Scope = "later" },
            new SbomInputSbom { Path = " " }));

        // Assert: one SBM3041 with examples (the aggregate names up to five) and nothing else fails
        Assert.All(ex.Diagnostics, d => Assert.Equal("SBM3041", d.Code));
        var message = Assert.Single(ex.Diagnostics).Message;
        Assert.Contains("12 occurrence(s)", message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves each reason with its own message, one entry at a time.
    /// </summary>
    /// <param name="role">The role.</param>
    /// <param name="scope">The scope.</param>
    /// <param name="fragment">A fragment of the message.</param>
    [Theory]
    [InlineData("vendored", null, "is not one of contained, subject")]
    [InlineData(null, "build", "does not apply to the role contained")]
    [InlineData("subject", "runtime", "does not apply to the role subject")]
    [InlineData("static-link", "build", "takes the scope runtime only")]
    [InlineData("build-tool", "runtime", "takes the scope build or development")]
    [InlineData("depends-on", "later", "is not one of runtime, development, build")]
    public void InputSbomDetector_InvalidRoleOrScope_IsSbm3041(string? role, string? scope, string fragment)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Write(fixture, VendorSdk());

        // Act
        var ex = Assert.Throws<SbomException>(() => Generate(fixture, new SbomInputSbom { Path = path, Role = role, Scope = scope }));

        // Assert
        var diagnostic = Assert.Single(ex.Diagnostics);
        Assert.Equal("SBM3041", diagnostic.Code);
        Assert.Contains(fragment, diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the root that is the subject needs the role subject, and the message says so.
    /// </summary>
    [Fact]
    public void InputSbomDetector_RootIsSubject_NeedsSubjectRole()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Write(
            fixture,
            Document([Package("Contoso.Platform.arm", "SPDXRef-Root", NativePackageScenarios.PackageVersion, "MIT", "pkg:nuget/Contoso.Platform.arm@" + NativePackageScenarios.PackageVersion)], []));

        // Act
        var ex = Assert.Throws<SbomException>(() => Generate(fixture, new SbomInputSbom { Path = path }));

        // Assert
        Assert.Contains("is the subject; use the role subject", Assert.Single(ex.Diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the detector selection: the detector runs when SBOMs are named; a list of detectors that leaves it out,
    ///     or names it without an SBOM, warns with SBM3028.
    /// </summary>
    [Fact]
    public void InputSbomDetector_Selection_RunsByDefaultAndWarnsWhenListedInconsistently()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Write(fixture, VendorSdk());
        NativePackageScenarios.AddHeadersPackage(fixture, withSbom: false);
        var package = NativePackageScenarios.PlatformArm(fixture);

        // Act
        var omitted = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Timestamp = Timestamp,
            Detectors = ["nuspec"],
            InputSboms = [new SbomInputSbom { Path = path }],
        });
        var unused = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Timestamp = Timestamp,
            Detectors = ["nuspec", "input-sbom"],
        });

        // Assert
        Assert.Contains("the detector is not selected", Assert.Single(omitted.Diagnostics, d => d.Code == "SBM3028").Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ModelOf(omitted).Components.Values, c => c.Name == "VendorSdk");
        Assert.Contains("no input SBOM was named", Assert.Single(unused.Diagnostics, d => d.Code == "SBM3028").Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the parsing of the role and the scope: the defaults, the letter case and the scope of each role.
    /// </summary>
    [Fact]
    public void InputSbomDetector_ParseRole_AppliesDefaultsAndIgnoresCase()
    {
        // Act and assert
        Assert.Null(InputSbomDetector.ParseRole(null, null, out var role, out var scope));
        Assert.Equal(InputSbomDetector.Role.Contained, role);
        Assert.Null(scope);
        Assert.Null(InputSbomDetector.ParseRole(" Build-Tool ", null, out role, out scope));
        Assert.Equal(InputSbomDetector.Role.BuildTool, role);
        Assert.Equal(DependencyScope.Build, scope);
        Assert.Null(InputSbomDetector.ParseRole("DEPENDS-ON", "Development", out _, out scope));
        Assert.Equal(DependencyScope.Development, scope);
        Assert.Null(InputSbomDetector.ParseRole("dynamic-link", "runtime", out role, out scope));
        Assert.Equal(InputSbomDetector.Role.DynamicLink, role);
        Assert.Equal(DependencyScope.Runtime, scope);
    }

    /// <summary>
    ///     Proves at system level that vendored code and toolchains are declared once, not typed (story A2): the SBOM of
    ///     the vendored code is merged as contained, the shared toolchain file and the product file are combined, and the
    ///     versions of the tools come from a VersionMark capture; both formats say it.
    /// </summary>
    [Fact]
    public void SbomMarkCore_Generate_VendoredCodeAndToolchain_DeclaredOnceNotTyped()
    {
        // Arrange: a capture, a shared toolchain file with variables and a product file that corrects the license text
        using var fixture = new PackageFixture();
        var vendor = Write(fixture, VendorSdk());
        var capture = Path.Join(fixture.Root, "versions.json");
        File.WriteAllText(capture, "{ \"JobId\": \"build\", \"Versions\": { \"arm\": \"9.60.2\", \"nuget\": \"7.3.1\" } }");
        var variables = SbomDecoration.LoadVariables(capture);
        var toolchain = SbomDecoration.Parse(
            "schema: sbommark-decoration/1\n" +
            "components:\n" +
            "  - id: arm-compiler\n    name: Example ARM Compiler\n    version: ${arm}\n    supplier: { organization: Example Tools AB }\n" +
            "  - id: nuget\n    name: NuGet\n    version: ${nuget}\n" +
            "relationships:\n" +
            "  - { from: subject, type: depends-on, to: arm-compiler, scope: build }\n" +
            "  - { from: subject, type: depends-on, to: nuget, scope: build }\n",
            "arm-toolchain.yaml",
            variables);
        var product = SbomDecoration.Parse(
            "schema: sbommark-decoration/1\noverrides:\n  - { match: { name: Vendored RTOS }, license: Apache-2.0, concluded-license: Apache-2.0 }\n",
            "product.yaml",
            null);
        NativePackageScenarios.AddHeadersPackage(fixture, withSbom: false);
        var package = NativePackageScenarios.PlatformArm(fixture);
        var options = NativePackageScenarios.Options(fixture, package);

        // Act
        var result = SbomGenerator.Generate(new SbomGenerationOptions
        {
            PackagePath = options.PackagePath,
            PackageFolders = options.PackageFolders,
            Timestamp = options.Timestamp,
            InputSboms = [new SbomInputSbom { Path = vendor, Role = "contained" }],
            Decorations = [toolchain, product],
        });
        var model = ModelOf(result);
        var (spdx, _) = SaveJson(model, SbomFormat.Spdx);
        var (cdx, _) = SaveJson(model, SbomFormat.CycloneDx);
        string? Id(string name) => Text(SpdxPackage(spdx, name), "SPDXID");

        // Assert: SPDX holds the vendored tree and the toolchain as build tools of the subject
        Assert.Single(SpdxRelationships(spdx, Id("Contoso.Platform.arm"), "CONTAINS", Id("VendorSdk")));
        Assert.Single(SpdxRelationships(spdx, Id("VendorSdk"), "CONTAINS", Id("Vendored TCP-IP Stack")));
        Assert.Single(SpdxRelationships(spdx, Id("Example ARM Compiler"), "BUILD_TOOL_OF", Id("Contoso.Platform.arm")));
        Assert.Single(SpdxRelationships(spdx, Id("NuGet"), "BUILD_TOOL_OF", Id("Contoso.Platform.arm")));

        // The versions come from the capture; the product file corrected a vendored component
        Assert.Equal("9.60.2", Find(model, "Example ARM Compiler").Version);
        Assert.Equal("7.3.1", Find(model, "NuGet").Version);
        Assert.Equal("Apache-2.0", Find(model, "Vendored RTOS").DeclaredLicense.ToString());
        Assert.Contains(AllCdxComponents(cdx), c => Text(c, "name") == "Vendored RTOS");
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == SbomSeverity.Error);
    }

    /// <summary>
    ///     Proves that the size limit is on the bytes that are read: an SBOM of exactly 16 MiB (padded with blanks) is
    ///     merged, and one byte more is SBM3041.
    /// </summary>
    [Fact]
    public void InputSbomDetector_FileAtTheLimit_MergedAndOneByteMoreRefused()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var document = VendorSdk();
        var exact = Enumerable.Repeat((byte)' ', (int)InputSbomDetector.MaxBytes).ToArray();
        document.CopyTo(exact, 0);
        var over = Enumerable.Repeat((byte)' ', exact.Length + 1).ToArray();
        document.CopyTo(over, 0);
        var exactPath = Write(fixture, exact, "exact.spdx.json");
        var overPath = Write(fixture, over, "over.spdx.json");

        // Act
        var model = ModelOf(Generate(fixture, new SbomInputSbom { Path = exactPath }));
        var ex = Assert.Throws<SbomException>(() => Generate(fixture, new SbomInputSbom { Path = overPath }));

        // Assert
        Assert.Contains(model.Components.Values, c => c.Name == "VendorSdk");
        Assert.Contains("larger than 16 MiB", Assert.Single(ex.Diagnostics).Message, StringComparison.Ordinal);
    }
}
