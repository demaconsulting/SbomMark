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


using System.Security.Cryptography;
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Unit tests for the <see cref="DecorationEngine"/> and <see cref="DecorationGlob"/> classes.
/// </summary>
public class DecorationEngineTests
{
    /// <summary>
    ///     The first line of every test decoration.
    /// </summary>
    private const string Header = "schema: sbommark-decoration/1\n";

    /// <summary>
    ///     Creates a generated model with a subject and two files that the subject contains.
    /// </summary>
    /// <returns>The model.</returns>
    internal static SbomModel Package()
    {
        var model = CorpusModels.NewGenerated("Demo.Tool", "1.0.0");
        var subject = model.Subject!.Key;
        CorpusModels.AddFile(model, subject, "win-x64/tool.exe", "windows binary", FileKind.Binary, true);
        CorpusModels.AddFile(model, subject, "readme.md", "readme", FileKind.Text, false);
        return model;
    }

    /// <summary>
    ///     Applies decoration text to a model.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="text">The decoration text after the schema line.</param>
    /// <returns>The warnings.</returns>
    internal static IReadOnlyList<SbomDiagnostic> Apply(SbomModel model, string text) =>
        DecorationEngine.Apply(model, DecorationFileReader.Read(Header + text, "test.yaml", null), "test.yaml");

    /// <summary>
    ///     Proves that a decorated component is added with its values, files and completeness, and that the files
    ///     move from the subject to it.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_Component_AddedWithFilesAndCompleteness()
    {
        // Arrange / Act: add a component that contains the binary
        var model = Package();
        var warnings = Apply(model, """
            components:
              - id: tool
                name: Inner Tool
                version: "2.0"
                kind: application
                supplier: { person: Jane Doe, email: jane@example.com }
                manufacturer: { organization: Doe Inc, url: "https://example.com" }
                license: GPL-2.0-or-later
                concluded-license: GPL-2.0-or-later
                purl: pkg:github/Doe/Inner@2.0
                hashes: { sha256: "0000000000000000000000000000000000000000000000000000000000000001" }
                dependencies-complete: false
                files: [ "win-x64/*.exe" ]
            """);

        // Assert: no warnings, and the component holds the values
        Assert.Empty(warnings);
        var component = model.Components["pkg:github/doe/inner@2.0"];
        Assert.Equal(("Inner Tool", "2.0", ComponentKind.Application), (component.Name, component.Version, component.Kind));
        Assert.Equal(("Jane Doe", PartyKind.Person, ValueSource.Decorated), (component.Supplier!.Name, component.Supplier.Kind, component.Supplier.Source));
        Assert.Equal("Doe Inc", component.Manufacturer!.Name);
        Assert.Equal("GPL-2.0-or-later", component.DeclaredLicense.ToString());
        Assert.Equal(LicenseProvenance.Decoration, component.ConcludedProvenance);
        Assert.Equal(Completeness.Incomplete, component.DependencyCompleteness);
        Assert.Equal("0000000000000000000000000000000000000000000000000000000000000001", component.Hashes[HashAlgorithmId.Sha256]);

        // Assert: the subject contains the component, the component contains the binary, the readme stays
        var subject = model.Subject!.Key;
        Assert.Contains(new Relationship(subject, RelationshipKind.Contains, null, component.Key), model.Relationships);
        Assert.Contains(new Relationship(component.Key, RelationshipKind.Contains, null, "file:win-x64/tool.exe"), model.Relationships);
        Assert.DoesNotContain(new Relationship(subject, RelationshipKind.Contains, null, "file:win-x64/tool.exe"), model.Relationships);
        Assert.Contains(new Relationship(subject, RelationshipKind.Contains, null, "file:readme.md"), model.Relationships);
        Assert.Empty(model.Validate());
    }

    /// <summary>
    ///     Proves that a component without a purl gets the key component:name@version and that a local license gets
    ///     its text.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_ComponentWithoutPurl_KeyAndLicenseText()
    {
        // Act: a component with a local license
        var model = Package();
        Apply(model, "components:\n  - id: a\n    name: A\n    version: '1'\n    license: LicenseRef-acme\n    license-text: Acme terms\n");

        // Assert: the key, and the extracted license with its text
        Assert.True(model.Components.ContainsKey("component:A@1"));
        Assert.Equal("Acme terms", model.ExtractedLicenses["LicenseRef-acme"].Text);
    }

    /// <summary>
    ///     Proves that an override with <c>files</c> moves the matched payload files to the first component that it
    ///     matches, from whatever contained them, and warns SBM4008 for a glob that matches no file.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_OverrideFiles_MovesFilesToMatchedComponent()
    {
        // Arrange: a bundle that an input SBOM described, whose binary the subject holds
        var model = Package();
        var wrapper = CorpusModels.AddPackage(model, "Contoso.Wrapper", "1.4.0", "Contoso");
        CorpusModels.Depend(model, model.Subject!.Key, wrapper.Key, DependencyScope.Runtime);

        // Act: attribute the binary, and a glob that matches nothing
        var warnings = Apply(model, """
            overrides:
              - match: { name: Contoso.Wrapper }
                files: [ "win-x64/*.exe", "missing/*.dll" ]
            """);

        // Assert: the component holds the binary alone, the readme stays, and the empty glob warns
        Assert.Contains(new Relationship(wrapper.Key, RelationshipKind.Contains, null, "file:win-x64/tool.exe"), model.Relationships);
        Assert.DoesNotContain(new Relationship(model.Subject.Key, RelationshipKind.Contains, null, "file:win-x64/tool.exe"), model.Relationships);
        Assert.Contains(new Relationship(model.Subject.Key, RelationshipKind.Contains, null, "file:readme.md"), model.Relationships);
        var warning = Assert.Single(warnings);
        Assert.Equal("SBM4008", warning.Code);
        Assert.Contains("missing/*.dll", warning.Message, StringComparison.Ordinal);
        Assert.Empty(model.Validate());
    }

    /// <summary>
    ///     Proves that a file that a component of another component holds moves to the override target: a file has one
    ///     container.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_OverrideFilesFromOtherComponent_FileHasOneContainer()
    {
        // Arrange: another component holds the binary
        var model = Package();
        var holder = CorpusModels.AddPackage(model, "Holder.Package", "1.0.0", "Holder");
        var target = CorpusModels.AddPackage(model, "Target.Package", "1.0.0", "Target");
        model.Relationships.RemoveAll(r => r.To == "file:win-x64/tool.exe");
        model.Relationships.Add(new Relationship(holder.Key, RelationshipKind.Contains, null, "file:win-x64/tool.exe"));

        // Act
        Apply(model, "overrides:\n  - match: { name: Target.Package }\n    files: [ 'win-x64/tool.exe' ]\n");

        // Assert
        Assert.Single(model.Relationships, r => r.Kind == RelationshipKind.Contains && r.To == "file:win-x64/tool.exe");
        Assert.Contains(new Relationship(target.Key, RelationshipKind.Contains, null, "file:win-x64/tool.exe"), model.Relationships);
    }

    /// <summary>
    ///     Proves that the engine reports the paths of the files that a component or an override attributed, and none
    ///     for an override that matches no component, so generation reports only the binaries that stay unattributed
    ///     (SBM3016).
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_AttributedPaths_OnlyFilesThatMoved()
    {
        // Arrange: a component whose glob matches, an override of a component that exists, and one that matches none
        var model = Package();
        CorpusModels.AddFile(model, model.Subject!.Key, "tools/Wrapper.dll", "wrapper", FileKind.Binary, true);
        CorpusModels.AddFile(model, model.Subject.Key, "tools/Other.dll", "other", FileKind.Binary, true);
        CorpusModels.AddPackage(model, "Contoso.Wrapper", "1.0.0", "Contoso");
        var attributed = new HashSet<string>(StringComparer.Ordinal);

        // Act
        var warnings = DecorationEngine.Apply(
            model,
            DecorationFileReader.Read(
                Header + """
                components:
                  - id: tool
                    name: Tool
                    files: [ "win-x64/*.exe" ]
                overrides:
                  - match: { name: Contoso.Wrapper }
                    files: [ "tools/Wrapper.dll" ]
                  - match: { name: Absent.Package }
                    files: [ "tools/Other.dll" ]
                """,
                "test.yaml",
                null),
            "test.yaml",
            attributed);

        // Assert: the unmatched override reports SBM4007 and attributes nothing
        Assert.Equal(["tools/Wrapper.dll", "win-x64/tool.exe"], attributed.OrderBy(p => p, StringComparer.Ordinal));
        Assert.Equal("SBM4007", Assert.Single(warnings).Code);
    }

    /// <summary>
    ///     Proves that supplier and manufacturer overrides set, replace and clear the party, and that overrides match
    ///     by purl and by name glob with an exact version.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_Overrides_SupplierLicenseCompleteness()
    {
        // Arrange: two NuGet packages
        var model = Package();
        CorpusModels.AddPackage(model, "Microsoft.Extensions.Logging", "9.0.0", "unknown org");
        CorpusModels.AddPackage(model, "Other.Package", "1.0.0", "Other");

        // Act: override by name glob and exact version, by purl, and one that matches the wrong version
        var warnings = Apply(model, """
            overrides:
              - match: { name: "Microsoft.*", version: "9.0.0" }
                supplier: { organization: Microsoft Corporation }
                manufacturer: { organization: Microsoft Corporation }
                dependencies-complete: true
              - match: { purl: "pkg:nuget/other.package@1.0.0" }
                supplier: unknown
                concluded-license: MIT
                license: Apache-2.0
              - match: { name: "Microsoft.*", version: "8.0.0" }
                supplier: unknown
            """);

        // Assert: the matched components changed, the unmatched override warns SBM4007
        var microsoft = model.Components["pkg:nuget/microsoft.extensions.logging@9.0.0"];
        Assert.Equal("Microsoft Corporation", microsoft.Supplier!.Name);
        Assert.Equal("Microsoft Corporation", microsoft.Manufacturer!.Name);
        Assert.Equal(Completeness.Complete, microsoft.DependencyCompleteness);
        var other = model.Components["pkg:nuget/other.package@1.0.0"];
        Assert.Null(other.Supplier);
        Assert.Equal(("MIT", LicenseProvenance.Decoration), (other.ConcludedLicense.ToString(), other.ConcludedProvenance!.Value));
        Assert.Equal("Apache-2.0", other.DeclaredLicense.ToString());
        Assert.Equal("SBM4007", Assert.Single(warnings).Code);
    }

    /// <summary>
    ///     Proves that an override <c>source</c> and <c>description</c> replace the detected values, that an override
    ///     without a key keeps the value, and that applying the decoration twice gives the same model.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_OverrideSourceAndDescription_ReplaceDetectedValues()
    {
        // Arrange: two packages whose values were detected (for example from the package metadata)
        var model = Package();
        var first = CorpusModels.AddPackage(model, "Contoso.First", "1.0.0", "Detected Author");
        first.SourceRepository = "https://example.com/detected/first";
        first.Description = "Detected description of the first package.";
        var second = CorpusModels.AddPackage(model, "Contoso.Second", "1.0.0", "Detected Author");
        second.SourceRepository = "https://example.com/detected/second";
        second.Description = "Detected description of the second package.";
        const string Text = """
            overrides:
              - match: { name: "Contoso.First" }
                source: https://github.com/contoso/first
                description: A description from the decoration.
              - match: { name: "Contoso.Second" }
                source: https://github.com/contoso/second
            """;

        // Act
        var warnings = Apply(model, Text);
        var firstApplied = (first.SourceRepository, first.Description);
        var secondApplied = (second.SourceRepository, second.Description);
        Apply(model, Text);

        // Assert: replaced, kept where the key is absent, and idempotent
        Assert.Empty(warnings);
        Assert.Equal(("https://github.com/contoso/first", "A description from the decoration."), firstApplied);
        Assert.Equal(("https://github.com/contoso/second", "Detected description of the second package."), secondApplied);
        Assert.Equal(firstApplied, (first.SourceRepository, first.Description));
        Assert.Equal(secondApplied, (second.SourceRepository, second.Description));
    }

    /// <summary>
    ///     Proves that a decoration that sets the concluded license replaces a reviewed conclusion and removes its reason
    ///     (decision D54), so that a stale reason does not remain.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_ConcludedLicenseOverride_ReplacesReviewedConclusionAndRemovesReason()
    {
        // Arrange: a package with a reviewed conclusion
        var model = Package();
        var component = CorpusModels.AddPackage(model, "Example.Library", "2.1.0", "Example Supplier");
        component.ConcludedLicense = LicenseValue.Parse("MIT");
        component.ConcludedProvenance = LicenseProvenance.Reviewed;
        component.Properties["sbommark:licenseReason"] = "Reviewed the license file.";
        component.Properties["sbommark:licenseReviewedDeclared"] = "Apache-2.0";

        // Act
        var warnings = Apply(model, """
            overrides:
              - match: { name: "Example.Library" }
                concluded-license: Apache-2.0
            """);

        // Assert
        Assert.Empty(warnings);
        Assert.Equal(("Apache-2.0", LicenseProvenance.Decoration), (component.ConcludedLicense.ToString(), component.ConcludedProvenance.Value));
        Assert.False(component.Properties.ContainsKey("sbommark:licenseReason"));
        Assert.False(component.Properties.ContainsKey("sbommark:licenseReviewedDeclared"));
    }

    /// <summary>
    ///     Proves that a decoration override that does not set the concluded license leaves a reviewed conclusion and its
    ///     reason as they are.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_OtherOverride_KeepsReviewedConclusion()
    {
        // Arrange
        var model = Package();
        var component = CorpusModels.AddPackage(model, "Example.Library", "2.1.0", "Example Supplier");
        component.ConcludedLicense = LicenseValue.Parse("MIT");
        component.ConcludedProvenance = LicenseProvenance.Reviewed;
        component.Properties["sbommark:licenseReason"] = "Reviewed the license file.";

        // Act
        var warnings = Apply(model, """
            overrides:
              - match: { name: "Example.Library" }
                dependencies-complete: true
            """);

        // Assert
        Assert.Empty(warnings);
        Assert.Equal(("MIT", LicenseProvenance.Reviewed), (component.ConcludedLicense.ToString(), component.ConcludedProvenance.Value));
        Assert.Equal("Reviewed the license file.", component.Properties["sbommark:licenseReason"]);
    }

    /// <summary>
    ///     Proves that an override with a scope promotes a build-only dependency to shipped, and gives a component that
    ///     nothing depends on an edge from the subject.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_ScopeOverride_ReclassifiesDependency()
    {
        // Arrange: a source generator that is a build-only dependency, and a package nothing depends on
        var model = Package();
        var generator = CorpusModels.AddPackage(model, "Gen.Source", "1.0.0", "Gen");
        CorpusModels.Depend(model, model.Subject!.Key, generator.Key, DependencyScope.Build);
        var loose = CorpusModels.AddPackage(model, "Loose.Package", "1.0.0", "Loose");

        // Act: promote the generator and ship the loose package
        var warnings = Apply(model, """
            overrides:
              - match: { purl: "pkg:nuget/Gen.Source@1.0.0" }
                scope: runtime
              - match: { name: Loose.Package }
                scope: development
            """);

        // Assert: the generator edge is runtime, the loose package gained a development edge
        Assert.Empty(warnings);
        var subject = model.Subject.Key;
        Assert.Contains(new Relationship(subject, RelationshipKind.DependsOn, DependencyScope.Runtime, generator.Key), model.Relationships);
        Assert.DoesNotContain(model.Relationships, r => r.To == generator.Key && r.Scope == DependencyScope.Build);
        Assert.Contains(new Relationship(subject, RelationshipKind.DependsOn, DependencyScope.Development, loose.Key), model.Relationships);
    }

    /// <summary>
    ///     Proves that relationships are added with their scope and comment, by subject, id and purl, and not twice.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_Relationships_ByIdAndPurl()
    {
        // Arrange: a package and a decorated component
        var model = Package();
        var package = CorpusModels.AddPackage(model, "Dep.Package", "1.0.0", "Dep");

        // Act: depend on the component, and the component on the package by purl; the first twice
        Apply(model, """
            components:
              - id: sdk
                name: SDK
                purl: pkg:generic/sdk@1
            relationships:
              - { from: subject, type: depends-on, scope: build, to: sdk, comment: Used to package }
              - { from: subject, type: depends-on, scope: build, to: sdk }
              - { from: sdk, type: depends-on, to: "purl:pkg:nuget/Dep.Package@1.0.0" }
            """);

        // Assert: one edge per relationship, the comment kept, the default scope runtime
        var subject = model.Subject!.Key;
        Assert.Single(model.Relationships, r => r.From == subject && r.To == "pkg:generic/sdk@1");
        Assert.Equal("Used to package", model.Relationships.Single(r => r.To == "pkg:generic/sdk@1").Comment);
        Assert.Contains(new Relationship("pkg:generic/sdk@1", RelationshipKind.DependsOn, DependencyScope.Runtime, package.Key), model.Relationships);
    }

    /// <summary>
    ///     Proves that a derived-from relationship adds an edge with no scope from the derived component to its source,
    ///     with the comment, not twice, and that the data kind is applied (decision D59).
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_DerivedFrom_EdgeWithCommentAndNoScope()
    {
        // Arrange / Act: embedded data contained by the subject and derived from an upstream source; the last entry repeats the second
        var model = Package();
        Apply(model, """
            components:
              - { id: lexicon, name: Contoso.Lexicon, version: "1.0", kind: data, purl: "pkg:generic/contoso.lexicon@1.0" }
              - { id: wordlist, name: Contoso.Wordlist, version: "2024", kind: data, purl: "pkg:generic/contoso.wordlist@2024" }
            relationships:
              - { from: subject, type: contains, to: lexicon, comment: Compiled in as an embedded resource }
              - { from: lexicon, type: derived-from, to: wordlist, comment: Adapted }
              - { from: lexicon, type: derived-from, to: wordlist }
            """);

        // Assert: one derived-from edge that kept the comment, the contains edge with its comment, and the kinds
        var lexicon = "pkg:generic/contoso.lexicon@1.0";
        var wordlist = "pkg:generic/contoso.wordlist@2024";
        Assert.Single(model.Relationships, r => r.Kind == RelationshipKind.DerivedFrom);
        Assert.Contains(new Relationship(lexicon, RelationshipKind.DerivedFrom, null, wordlist, "Adapted"), model.Relationships);
        Assert.Contains(
            new Relationship(model.Subject!.Key, RelationshipKind.Contains, null, lexicon, "Compiled in as an embedded resource"),
            model.Relationships);
        Assert.Equal([ComponentKind.Data, ComponentKind.Data], new[] { lexicon, wordlist }.Select(k => model.Components[k].Kind));
    }

    /// <summary>
    ///     Proves that applying the same decoration twice gives the same model as once.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_Twice_SameModel()
    {
        // Arrange: a decoration with every operation
        const string text = """
            components:
              - id: tool
                name: Inner Tool
                purl: pkg:github/doe/inner@2.0
                license: LicenseRef-x
                license-text: terms
                concluded-license: LicenseRef-x
                files: [ "win-x64/**" ]
            overrides:
              - match: { name: Demo.Tool }
                supplier: { organization: Demo }
            relationships:
              - { from: subject, type: depends-on, scope: build, to: tool, comment: c }
            """;
        var once = Package();
        var twice = Package();

        // Act: apply once and twice, then canonicalize both
        Apply(once, text);
        Apply(twice, text);
        var warnings = Apply(twice, text);
        ModelOrdering.Canonicalize(once);
        ModelOrdering.Canonicalize(twice);

        // Assert: the same digest, no warnings the second time
        Assert.Empty(warnings);
        Assert.Equal(RevisionDigest.Compute(once), RevisionDigest.Compute(twice));
    }

    /// <summary>
    ///     Proves that a glob that matches no file is SBM4008 and an override that matches nothing is SBM4007.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_NoMatch_WarnsSbm4007AndSbm4008()
    {
        // Act: a glob in the wrong case, and an override for an absent package
        var model = Package();
        var warnings = Apply(model, """
            components:
              - id: tool
                name: Tool
                files: [ "WIN-X64/**", "missing/*" ]
            overrides:
              - match: { name: Absent }
                supplier: unknown
            """);

        // Assert: the unmatched override is information (a decoration shared by several projects matches in some only,
        // decision D51) and the unmatched glob a warning, with the offending pattern named
        Assert.Equal(["SBM4007", "SBM4008"], warnings.Select(w => w.Code).ToArray());
        Assert.Equal(SbomSeverity.Info, warnings[0].Severity);
        Assert.Equal(SbomSeverity.Warning, warnings[1].Severity);
        Assert.Contains("WIN-X64/**", warnings[1].Message);
    }

    /// <summary>
    ///     Proves that a collision with an existing component, an unknown purl reference and a subject reference in a
    ///     document without a subject are errors that leave the model unchanged.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_Errors_LeaveModelUnchanged()
    {
        // Arrange: a model with a package
        var model = Package();
        CorpusModels.AddPackage(model, "Taken.Package", "1.0.0", "T");
        var before = RevisionDigest.Compute(model);

        // Act / Assert: a collision (SBM4006)
        var collision = Assert.Throws<SbomException>(() => Apply(model, "components:\n  - id: x\n    name: X\n    purl: pkg:nuget/taken.PACKAGE@1.0.0\n"));
        Assert.Equal("SBM4006", Assert.Single(collision.Diagnostics).Code);

        // Act / Assert: a purl reference that matches nothing (SBM4005), together with a component that is not added
        var reference = Assert.Throws<SbomException>(() => Apply(model, """
            components:
              - id: y
                name: Y
            relationships:
              - { from: subject, type: depends-on, to: "purl:pkg:nuget/Nope@1" }
            """));
        Assert.Equal("SBM4005", Assert.Single(reference.Diagnostics).Code);
        Assert.False(model.Components.ContainsKey("component:Y"));

        // Act / Assert: an override license whose text nobody supplies (SBM4009)
        var text = Assert.Throws<SbomException>(() => Apply(model, "overrides:\n  - match: { name: Taken.Package }\n    license: LicenseRef-none\n"));
        Assert.Equal("SBM4009", Assert.Single(text.Diagnostics).Code);

        // Assert: nothing changed
        Assert.Equal(before, RevisionDigest.Compute(model));

        // Act / Assert: no subject
        var noSubject = new SbomModel();
        var orphan = Assert.Throws<SbomException>(() => Apply(noSubject, "relationships:\n  - { from: subject, type: depends-on, to: 'purl:pkg:nuget/A@1' }\n"));
        Assert.Contains(orphan.Diagnostics, d => d.Code == "SBM4005" && d.Message.Contains("no subject"));
    }

    /// <summary>
    ///     Proves that two components of one decoration with the same purl collide.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_SameIdentityTwice_Sbm4006()
    {
        // Act / Assert: two ids, one purl
        var exception = Assert.Throws<SbomException>(() => Apply(
            Package(),
            "components:\n  - id: a\n    name: A\n    purl: pkg:generic/x@1\n  - id: b\n    name: B\n    purl: pkg:generic/x@1\n"));
        Assert.Equal("SBM4006", exception.Diagnostics[0].Code);
    }

    /// <summary>
    ///     Writes a file of test content in a new temporary folder.
    /// </summary>
    /// <param name="folder">Receives the folder, which the caller deletes.</param>
    /// <param name="content">The content.</param>
    /// <returns>The full path of the file.</returns>
    private static string WriteDownload(out string folder, byte[] content)
    {
        folder = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Join(folder, "pandoc-3.9-windows-x86_64.zip");
        File.WriteAllBytes(path, content);
        return path;
    }

    /// <summary>
    ///     Proves that <c>sha512-file</c> gives the component the SHA-256 and SHA-512 of the file, equal to the literal
    ///     hashes of the same bytes, that a variable works in the path, and that the file is only read: it is not a file
    ///     of the document, and it is outside the payload.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_Sha512File_ComputesSha256AndSha512()
    {
        // Arrange: a download outside the package with known bytes, and the hashes that CI would compute
        var bytes = Enumerable.Range(0, 300000).Select(i => (byte)(i * 31 % 251)).ToArray();
        var path = WriteDownload(out var folder, bytes);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var sha512 = Convert.ToHexStringLower(SHA512.HashData(bytes));
        try
        {
            var model = Package();
            var filesBefore = model.Files.Keys.ToList();

            // Act: one component hashes the file (the name has a variable), another carries the same hashes as literals
            var data = DecorationFileReader.Read(
                Header + "components:\n" +
                "  - id: zipped\n    name: Zipped\n    hashes: { sha512-file: '" + folder + Path.DirectorySeparatorChar + "pandoc-${v}-windows-x86_64.zip' }\n" +
                "  - id: literal\n    name: Literal\n    hashes: { sha256: \"" + sha256 + "\", sha512: \"" + sha512 + "\" }\n",
                "test.yaml",
                new Dictionary<string, string> { ["v"] = "3.9" });
            Assert.Empty(DecorationEngine.Apply(model, data, "test.yaml"));

            // Assert: both algorithms, equal to the independent computation and to the literal form; no SHA-1
            var zipped = model.Components["component:Zipped"];
            var literal = model.Components["component:Literal"];
            Assert.Equal(sha256, zipped.Hashes[HashAlgorithmId.Sha256]);
            Assert.Equal(sha512, zipped.Hashes[HashAlgorithmId.Sha512]);
            Assert.Null(zipped.Hashes[HashAlgorithmId.Sha1]);
            Assert.Equal(literal.Hashes.ToList(), zipped.Hashes.ToList());
            Assert.True(File.Exists(path));
            Assert.Equal(filesBefore, model.Files.Keys.ToList());
            Assert.DoesNotContain(model.Files.Keys, k => k.Contains("pandoc-3.9", StringComparison.Ordinal));
            Assert.Empty(model.Validate());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Proves that a missing file and a folder in place of the file are SBM4011 that name the component and the
    ///     path, and that the model is unchanged, also when the same decoration adds other components.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_MissingFileOrFolder_Sbm4011_ModelUnchanged()
    {
        // Arrange: a model, a path that does not exist and a folder
        var model = Package();
        var before = RevisionDigest.Compute(model);
        var folder = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var missing = Path.Join(folder, "missing.zip");
        try
        {
            // Act: the decoration also adds a valid component
            var exception = Assert.Throws<SbomException>(() => Apply(model,
                "components:\n  - id: ok\n    name: Ok\n" +
                "  - id: gone\n    name: Gone\n    hashes: { sha512-file: '" + missing + "' }\n" +
                "  - id: dir\n    name: Dir\n    hashes: { sha512-file: '" + folder + "' }\n"));

            // Assert: one SBM4011 for each, naming the component and the path, and nothing was added
            Assert.Equal(2, exception.Diagnostics.Count);
            Assert.All(exception.Diagnostics, d => Assert.Equal("SBM4011", d.Code));
            Assert.Contains(exception.Diagnostics, d => d.Message.Contains("'gone'", StringComparison.Ordinal) && d.Message.Contains(missing, StringComparison.Ordinal));
            Assert.Contains(exception.Diagnostics, d => d.Message.Contains("'dir'", StringComparison.Ordinal));
            Assert.Equal(before, RevisionDigest.Compute(model));
            Assert.False(model.Components.ContainsKey("component:Ok"));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Writes the files of a Pandoc-shaped package (an RTF license, a copyright file with a pattern line) in a new
    ///     temporary folder, and creates a model that lists them with their hashes.
    /// </summary>
    /// <param name="folder">Receives the folder, which the caller deletes.</param>
    /// <returns>The model and the source over the folder.</returns>
    private static (SbomModel Model, PackageTextFiles Files) TextPackage(out string folder)
    {
        folder = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Join(folder, "docs"));
        var rtf = System.Text.Encoding.ASCII.GetBytes(RtfTextTests.PandocShaped);
        var copyright = System.Text.Encoding.UTF8.GetBytes(
            "Pandoc\r\n\r\nCopyright (C) 2006-2024 John Example <jgm at example dot org>\r\nSome other line\r\n");
        File.WriteAllBytes(Path.Join(folder, "docs", "COPYING.rtf"), rtf);
        File.WriteAllBytes(Path.Join(folder, "docs", "COPYRIGHT.txt"), copyright);
        return (PackageTextFilesTests.ModelOf(("docs/COPYING.rtf", rtf), ("docs/COPYRIGHT.txt", copyright)), PackageTextFiles.Create(null, folder)!);
    }

    /// <summary>
    ///     Proves that a component takes its license text and copyright from files of the package: the text of a listed
    ///     license identifier and of a <c>LicenseRef-</c> license go to the license texts of the model, the copyright
    ///     is the first line that matches the pattern, a numbered line or the whole file, and applying again changes
    ///     nothing.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_TextFiles_LicenseTextAndCopyrightFromThePackage()
    {
        // Arrange
        var (model, files) = TextPackage(out var folder);
        try
        {
            var data = DecorationFileReader.Read(
                Header + """
                components:
                  - id: listed
                    name: Listed
                    license: GPL-2.0-or-later
                    concluded-license: GPL-2.0-or-later
                    license-text-file: docs/COPYING.rtf
                    copyright-file: docs/COPYRIGHT.txt
                    copyright-pattern: "^Copyright"
                  - id: local
                    name: Local
                    license: LicenseRef-acme
                    license-text-file: ./docs/COPYING.rtf
                    copyright-file: docs/COPYRIGHT.txt
                    copyright-line: 4
                  - id: whole
                    name: Whole
                    copyright-file: docs/COPYRIGHT.txt
                """,
                "test.yaml",
                null);

            // Act
            Assert.Empty(DecorationEngine.Apply(model, data, "test.yaml", null, files));
            var digest = RevisionDigest.Compute(model);
            DecorationEngine.Apply(model, data, "test.yaml", null, files);

            // Assert: the copyright from the file in the three forms, and the license text under both kinds of identifier
            Assert.Equal("Copyright (C) 2006-2024 John Example <jgm at example dot org>", model.Components["component:Listed"].Copyright);
            Assert.Equal("Some other line", model.Components["component:Local"].Copyright);
            Assert.Equal(
                "Pandoc\n\nCopyright (C) 2006-2024 John Example <jgm at example dot org>\nSome other line",
                model.Components["component:Whole"].Copyright);
            Assert.Equal(RtfTextTests.PandocShapedText, model.ExtractedLicenses["GPL-2.0-or-later"].Text);
            Assert.Equal(RtfTextTests.PandocShapedText, model.ExtractedLicenses["LicenseRef-acme"].Text);
            Assert.Equal(digest, RevisionDigest.Compute(model));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Proves that a file that cannot be used is SBM4012 with the component, the key and the reason, and that the
    ///     model is unchanged even when the same decoration adds a valid component: a path that the package does not
    ///     have, a file that changed after it was hashed, a line that does not exist, and a pattern without a match.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_UnusableTextFiles_Sbm4012_ModelUnchanged()
    {
        // Arrange: the package changed after the document recorded the hash of its copyright file
        var (model, files) = TextPackage(out var folder);
        File.WriteAllText(Path.Join(folder, "docs", "COPYRIGHT.txt"), "Copyright 1999 Somebody Else");
        var before = RevisionDigest.Compute(model);
        try
        {
            // Act
            var exception = Assert.Throws<SbomException>(() => DecorationEngine.Apply(
                model,
                DecorationFileReader.Read(
                    Header + """
                    components:
                      - id: ok
                        name: Ok
                        license: LicenseRef-ok
                        license-text-file: docs/COPYING.rtf
                      - id: absent
                        name: Absent
                        license: MIT
                        license-text-file: docs/NOT-THERE.txt
                      - id: changed
                        name: Changed
                        copyright-file: docs/COPYRIGHT.txt
                    """,
                    "test.yaml",
                    null),
                "test.yaml",
                null,
                files));

            // Assert: one SBM4012 for each unusable file, and nothing was added
            Assert.Equal(2, exception.Diagnostics.Count);
            Assert.All(exception.Diagnostics, d => Assert.Equal("SBM4012", d.Code));
            Assert.Contains(exception.Diagnostics, d => d.Message.Contains("'absent'", StringComparison.Ordinal) &&
                                                         d.Message.Contains("docs/NOT-THERE.txt", StringComparison.Ordinal) &&
                                                         d.Message.Contains("license-text-file", StringComparison.Ordinal) &&
                                                         d.Message.Contains("not a file of the package", StringComparison.Ordinal));
            Assert.Contains(exception.Diagnostics, d => d.Message.Contains("'changed'", StringComparison.Ordinal) &&
                                                         d.Message.Contains("differs from the SHA-256", StringComparison.Ordinal));
            Assert.Equal(before, RevisionDigest.Compute(model));
            Assert.False(model.Components.ContainsKey("component:Ok"));

            // Act / Assert: a line that is out of range and a pattern that matches nothing, in the unchanged package
            var (model2, files2) = TextPackage(out var folder2);
            try
            {
                var failures = Assert.Throws<SbomException>(() => DecorationEngine.Apply(
                    model2,
                    DecorationFileReader.Read(
                        Header + """
                        components:
                          - id: far
                            name: Far
                            copyright-file: docs/COPYRIGHT.txt
                            copyright-line: 9
                          - id: none
                            name: None
                            copyright-file: docs/COPYRIGHT.txt
                            copyright-pattern: "^Licensed"
                        """,
                        "test.yaml",
                        null),
                    "test.yaml",
                    null,
                    files2)).Diagnostics;
                Assert.All(failures, d => Assert.Equal("SBM4012", d.Code));
                Assert.Contains(failures, d => d.Message.Contains("line 9 does not exist", StringComparison.Ordinal));
                Assert.Contains(failures, d => d.Message.Contains("no line matches the pattern", StringComparison.Ordinal));
            }
            finally
            {
                Directory.Delete(folder2, true);
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Proves that a decoration that is applied without a package (<c>files</c> null, as for a loaded document) is
    ///     SBM4012 for every component that names a file, and that components that name none are applied as before.
    /// </summary>
    [Fact]
    public void DecorationEngine_Apply_TextFilesWithoutPackage_Sbm4012()
    {
        // Arrange
        var model = Package();
        var before = RevisionDigest.Compute(model);

        // Act: the license text and the copyright of one component each
        var exception = Assert.Throws<SbomException>(() => Apply(
            model,
            "components:\n  - id: a\n    name: A\n    license: MIT\n    license-text-file: docs/COPYING.txt\n" +
            "  - id: b\n    name: B\n    copyright-file: docs/COPYRIGHT.txt\n  - id: c\n    name: C\n"));

        // Assert
        Assert.Equal(2, exception.Diagnostics.Count);
        Assert.All(exception.Diagnostics, d => Assert.Equal("SBM4012", d.Code));
        Assert.All(exception.Diagnostics, d => Assert.Contains("without a package", d.Message, StringComparison.Ordinal));
        Assert.Equal(before, RevisionDigest.Compute(model));
    }

    /// <summary>
    ///     Proves that two components that take different texts for one license identifier are SBM4006, within one
    ///     decoration and across the decorations of a run, and that the same text twice is accepted.
    /// </summary>
    [Fact]
    public void DecorationEngine_ApplyAll_DifferentTextsForOneLicense_Sbm4006()
    {
        // Arrange: two license files that hold different text, and one that repeats the first
        var (model, _) = TextPackage(out var folder);
        try
        {
            File.WriteAllText(Path.Join(folder, "docs", "OTHER.txt"), "A different license text");
            File.WriteAllText(Path.Join(folder, "docs", "SAME.txt"), "A different license text");
            var other = System.Text.Encoding.UTF8.GetBytes("A different license text");
            model = PackageTextFilesTests.ModelOf(
                ("docs/COPYING.rtf", System.Text.Encoding.ASCII.GetBytes(RtfTextTests.PandocShaped)),
                ("docs/OTHER.txt", other),
                ("docs/SAME.txt", other));
            var files = PackageTextFiles.Create(null, folder)!;
            static DecorationData Read(string components) =>
                DecorationFileReader.Read(Header + "components:\n" + components, "test.yaml", null);
            const string first = "  - id: one\n    name: One\n    license: GPL-2.0-only\n    license-text-file: docs/COPYING.rtf\n";
            const string second = "  - id: two\n    name: Two\n    license: GPL-2.0-only\n    license-text-file: docs/OTHER.txt\n";
            const string same = "  - id: three\n    name: Three\n    license: GPL-2.0-only\n    license-text-file: docs/SAME.txt\n";

            // Act / Assert: within one decoration
            var within = Assert.Throws<SbomException>(() => DecorationEngine.Apply(model, Read(first + second), "test.yaml", null, files));
            Assert.Equal("SBM4006", Assert.Single(within.Diagnostics).Code);
            Assert.Contains("GPL-2.0-only", within.Diagnostics[0].Message, StringComparison.Ordinal);

            // Act / Assert: across two decorations of one run
            var across = Assert.Throws<SbomException>(() => DecorationEngine.ApplyAll(
                model,
                [(Read(first), "a.yaml"), (Read(second), "b.yaml")],
                null,
                files));
            Assert.Equal("SBM4006", Assert.Single(across.Diagnostics).Code);

            // Act / Assert: equal texts from two files are one text
            Assert.Empty(DecorationEngine.ApplyAll(model, [(Read(second), "a.yaml"), (Read(same), "b.yaml")], null, files));
            Assert.Equal("A different license text", model.ExtractedLicenses["GPL-2.0-only"].Text);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Proves the glob semantics: case-sensitive, single star within a folder, double star across folders.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="text">The text.</param>
    /// <param name="expected">Whether it matches.</param>
    [Theory]
    [InlineData("win-x64/**", "win-x64/a/b.exe", true)]
    [InlineData("win-x64/**", "linux-x64/a.exe", false)]
    [InlineData("*.dll", "a.dll", true)]
    [InlineData("*.dll", "dir/a.dll", false)]
    [InlineData("**/a.dll", "a.dll", true)]
    [InlineData("**/a.dll", "x/y/a.dll", true)]
    [InlineData("tools/*/any/Wrapper.*", "tools/net10.0/any/Wrapper.dll", true)]
    [InlineData("tools/*/any/Wrapper.*", "tools/net10.0/x/any/Wrapper.dll", false)]
    [InlineData("a?c", "abc", true)]
    [InlineData("a?c", "a/c", false)]
    [InlineData("A.dll", "a.dll", false)]
    [InlineData("a+b(1).txt", "a+b(1).txt", true)]
    public void DecorationGlob_IsMatch_Semantics(string pattern, string text, bool expected)
    {
        // Act / Assert: the pattern decides
        Assert.Equal(expected, DecorationGlob.IsMatch(pattern, text));
    }

    /// <summary>
    ///     Proves that a glob with many wildcards is matched against a long path without the match timing out: the
    ///     pattern is matched in time linear in the path.
    /// </summary>
    [Fact]
    public void DecorationGlob_IsMatch_ManyWildcardsLongPath_ReturnsWithoutTimeout()
    {
        // Arrange: a path of 200 letters a, which a backtracking match of the pattern would explore exponentially
        var path = new string('a', 200);

        // Act
        var single = DecorationGlob.IsMatch("*a*a*a*a*a*a*a*a*a*a*a*a*a*a*b", path);
        var crossing = DecorationGlob.IsMatch("**a**a**a**a**a**a**a**a**a**a**b", path);

        // Assert: neither matches, and neither times out
        Assert.False(single);
        Assert.False(crossing);
    }
}
