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


using System.Globalization;
using System.Reflection;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Model;

/// <summary>
///     Declares the collection of tests that change the current culture, which must not run in parallel.
/// </summary>
[CollectionDefinition(ModelSubsystemTests.CultureCollection, DisableParallelization = true)]
public sealed class CultureCollectionDefinition;

/// <summary>
///     Subsystem tests of the Model subsystem: the neutral model, its license expressions, identifiers, identity and
///     canonical order working together.
/// </summary>
[Collection(CultureCollection)]
public class ModelSubsystemTests
{
    /// <summary>
    ///     The name of the collection of tests that change the current culture.
    /// </summary>
    public const string CultureCollection = "Culture";

    /// <summary>
    ///     Proves that describes, contains and depends-on relationships of each scope are held through
    ///     canonicalization.
    /// </summary>
    [Fact]
    public void ModelSubsystem_DependsOn_EachScope_HeldThroughCanonicalization()
    {
        // Arrange: the full package, with runtime, development and build dependencies and a bundled component
        var model = CorpusModels.FullPackage();

        // Act: canonicalize and validate
        ModelOrdering.Canonicalize(model);
        var problems = model.Validate();

        // Assert: every scope and the contains edges are present, and the model is valid
        Assert.Empty(problems);
        Assert.Equal("pkg:nuget/demaconsulting.sample@1.2.3", Assert.Single(model.DescribedKeys));
        foreach (var scope in new[] { DependencyScope.Runtime, DependencyScope.Development, DependencyScope.Build })
        {
            Assert.Contains(model.Relationships, r => r.Kind == RelationshipKind.DependsOn && r.Scope == scope);
        }

        Assert.Contains(model.Relationships, r => r.Kind == RelationshipKind.Contains && model.Components.ContainsKey(r.To));
        Assert.Contains(model.Relationships, r => r.Kind == RelationshipKind.Contains && model.Files.ContainsKey(r.To));
    }

    /// <summary>
    ///     Proves that the text of a listed license belongs to the component that it is set for through canonicalization
    ///     and in the revision digest: the same text for another component is another document, the same text for the
    ///     same component is the same one, and the text of the old shape belongs to no component.
    /// </summary>
    [Fact]
    public void ModelSubsystem_LicenseText_SetForOneComponent_HeldThroughCanonicalizationAndDigest()
    {
        // Arrange: two models of the full package with the text of one MIT component, and a third with the same text for
        // the other component, and a fourth with a text of the old shape
        static SbomModel WithText(string owner)
        {
            var model = CorpusModels.FullPackage();
            foreach (var name in new[] { "First.Library", "Second.Library" })
            {
                CorpusModels.AddPackage(model, name, "1.0.0", name + " Supplier").DeclaredLicense = LicenseValue.Parse("MIT");
            }

            model.SetLicenseText(model.Components.Values.Single(c => c.Name == owner), "MIT", "Copyright (c) Alice");
            ModelOrdering.Canonicalize(model);
            return model;
        }

        // Act
        var first = WithText("First.Library");
        var firstAgain = WithText("First.Library");
        var second = WithText("Second.Library");
        var oldShape = WithText("First.Library");
        oldShape.ExtractedLicenses["MIT"] = new ExtractedLicense { Id = "MIT", Text = "Copyright (c) Alice" };

        // Assert: the text is the first component's and nobody else's
        Assert.Equal("Copyright (c) Alice", first.GetLicenseText(first.Components.Values.Single(c => c.Name == "First.Library"), "MIT"));
        Assert.Null(first.GetLicenseText(first.Components.Values.Single(c => c.Name == "Second.Library"), "MIT"));

        // Assert: the digest tells the owner apart, equal models apart from nothing, and the old shape from the new one
        Assert.Equal(RevisionDigest.Compute(first), RevisionDigest.Compute(firstAgain));
        Assert.NotEqual(RevisionDigest.Compute(first), RevisionDigest.Compute(second));
        Assert.NotEqual(RevisionDigest.Compute(first), RevisionDigest.Compute(oldShape));
    }

    /// <summary>
    ///     Proves that known-empty, unknown and incomplete dependency sets are held as distinct statements.
    /// </summary>
    [Fact]
    public void ModelSubsystem_Completeness_KnownEmptyAndUnknown_HeldDistinctly()
    {
        // Arrange: the full package, which has each completeness state
        var model = CorpusModels.FullPackage();

        // Act: canonicalize
        ModelOrdering.Canonicalize(model);

        // Assert: known-empty (complete, no dependencies), unknown and incomplete are distinct
        var yaml = model.Components["pkg:nuget/yamldotnet@16.3.0"];
        var xunit = model.Components["pkg:nuget/xunit.v3@4.0.3"];
        var bundled = model.Components["pkg:nuget/bundled.tool@2.0.0"];
        Assert.Equal(Completeness.Complete, yaml.DependencyCompleteness);
        Assert.DoesNotContain(model.Relationships, r => r.From == yaml.Key && r.Kind == RelationshipKind.DependsOn);
        Assert.Equal(Completeness.Unknown, xunit.DependencyCompleteness);
        Assert.Equal(Completeness.Incomplete, bundled.DependencyCompleteness);
        Assert.Equal(Completeness.Complete, bundled.ContentCompleteness);
    }

    /// <summary>
    ///     Proves that the BSI attributes (creator and manufacturer contacts, file name, classification, deployable
    ///     reference with hashes, source repository and license provenance) are held through canonicalization.
    /// </summary>
    [Fact]
    public void ModelSubsystem_BsiAttributes_AllSet_HeldThroughCanonicalization()
    {
        // Arrange: the BSI-attributed package
        var model = CorpusModels.FullPackage();

        // Act: canonicalize
        ModelOrdering.Canonicalize(model);

        // Assert: each BSI attribute is present
        var subject = model.Subject!;
        var creator = model.Creation.Organizations[0];
        Assert.Equal("https://www.demaconsulting.com", creator.Url);
        Assert.Equal("sbom@demaconsulting.com", creator.Email);
        Assert.Equal("https://www.demaconsulting.com", subject.Manufacturer!.Url);
        Assert.Equal("demaconsulting.sample.1.2.3.nupkg", subject.FileName);
        Assert.Equal((false, true, true), (subject.Classification.Executable, subject.Classification.Archive, subject.Classification.Structured));
        Assert.Equal("https://github.com/demaconsulting/Sample.git", subject.SourceRepository);
        Assert.Equal(LicenseProvenance.FirstParty, subject.ConcludedProvenance);
        var yaml = model.Components["pkg:nuget/yamldotnet@16.3.0"];
        Assert.NotNull(yaml.Distribution!.Url);
        Assert.NotNull(yaml.Distribution.Hashes[HashAlgorithmId.Sha512]);
        Assert.All(model.Files.Values, f => Assert.Equal(3, f.Hashes.Count));
    }

    /// <summary>
    ///     Proves that shuffled input gives the same canonical model and the same identity.
    /// </summary>
    [Fact]
    public void ModelSubsystem_Order_ShuffledInput_SameOutput()
    {
        // Arrange: the same content with reversed relationship and tool lists
        var first = CorpusModels.FullPackage();
        var second = CorpusModels.FullPackage();
        second.Relationships.Reverse();
        second.Creation.Tools.Insert(0, new ToolInfo { Name = "Another" });
        first.Creation.Tools.Add(new ToolInfo { Name = "Another" });

        // Act: canonicalize both and derive their identities
        ModelOrdering.Canonicalize(first);
        ModelOrdering.Canonicalize(second);

        // Assert: the same order and the same identity
        Assert.Equal(first.Relationships, second.Relationships);
        Assert.Equal(first.Creation.Tools.Select(t => t.Name), second.Creation.Tools.Select(t => t.Name));
        Assert.Equal(SbomIdentity.ForGenerated(first), SbomIdentity.ForGenerated(second));
    }

    /// <summary>
    ///     Proves that the canonical order and the identity do not depend on the machine culture (the Turkish
    ///     culture changes the case mapping of 'i').
    /// </summary>
    [Fact]
    public void ModelSubsystem_Order_TurkishCulture_SameOutput()
    {
        // Arrange: a model canonicalized under the invariant culture
        var invariant = CanonicalUnder(CultureInfo.InvariantCulture);

        // Act: the same model canonicalized under the Turkish culture
        var turkish = CanonicalUnder(new CultureInfo("tr-TR"));

        // Assert: the same keys, order and identity
        Assert.Equal(invariant.Components.Keys, turkish.Components.Keys);
        Assert.Equal(invariant.Relationships, turkish.Relationships);
        Assert.Equal(SbomIdentity.ForGenerated(invariant), SbomIdentity.ForGenerated(turkish));
    }

    /// <summary>
    ///     Proves that an invalid license expression is rejected by the model.
    /// </summary>
    [Fact]
    public void ModelSubsystem_License_InvalidExpression_Rejected()
    {
        // Act: parse an expression with an unknown identifier and one with a syntax error
        var unknown = LicenseValue.TryParse("MIT AND Unknown-License-1.0", out _, out var unknownError);
        var syntax = LicenseValue.TryParse("MIT AND (Apache-2.0", out _, out _);

        // Assert: both are rejected
        Assert.False(unknown);
        Assert.False(syntax);
        Assert.NotNull(unknownError);
    }

    /// <summary>
    ///     Proves that NOASSERTION and NONE stay distinct on a component.
    /// </summary>
    [Fact]
    public void ModelSubsystem_License_NoAssertionAndNone_Distinct()
    {
        // Arrange: one component without a determination and one without a license
        var model = CorpusModels.Minimal("1.0.0");
        var other = CorpusModels.AddPackage(model, "Unlicensed", "1.0.0", "Someone");
        other.DeclaredLicense = LicenseValue.Parse("NONE");

        // Act: canonicalize
        ModelOrdering.Canonicalize(model);

        // Assert: the two values are kept apart
        Assert.Equal(LicenseValueKind.NoAssertion, model.Subject!.DeclaredLicense.Kind);
        Assert.Equal(LicenseValueKind.None, other.DeclaredLicense.Kind);
    }

    /// <summary>
    ///     Proves that NuGet ids that differ only in case become one component.
    /// </summary>
    [Fact]
    public void ModelSubsystem_Canonicalize_NuGetIdCaseVariants_OneComponent()
    {
        // Arrange: two case variants with keys of a foreign source
        var model = CorpusModels.Minimal("1.0.0");
        model.Components["ref-a"] = new Component { Key = "ref-a", Name = "Example.Json", Purl = "pkg:nuget/Example.Json@13.0.3" };
        model.Components["ref-b"] = new Component { Key = "ref-b", Name = "example.json", Purl = "pkg:nuget/example.json@13.0.3" };

        // Act: canonicalize
        ModelOrdering.Canonicalize(model);

        // Assert: one Example.Json component remains
        Assert.Single(model.Components.Values, c => c.Name.Equals("Example.Json", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Proves that a github purl is canonicalized to lowercase.
    /// </summary>
    [Fact]
    public void ModelSubsystem_Purl_GithubMixedCase_Lowercased()
    {
        // Arrange: a component with a mixed-case github purl
        var model = CorpusModels.Minimal("1.0.0");
        var tool = CorpusModels.AddPackage(model, "Tool", "1.0.0", "Someone");
        tool.Purl = "pkg:github/Example/Project@v2.0";

        // Act: canonicalize
        ModelOrdering.Canonicalize(model);

        // Assert: the purl is lowercase
        Assert.Equal("pkg:github/example/project@v2.0", tool.Purl);
    }

    /// <summary>
    ///     Proves the architecture rule that the Model subsystem references no third-party library.
    /// </summary>
    [Fact]
    public void ModelSubsystem_Types_AllSignatures_ReferenceNoThirdPartyTypes()
    {
        // Arrange: the types of the Model namespace
        var assembly = typeof(SbomModel).Assembly;
        var types = assembly.GetTypes().Where(t => t.Namespace == typeof(SbomModel).Namespace).ToList();

        // Act: collect the assemblies of every field, property and method signature type
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                   BindingFlags.Static | BindingFlags.DeclaredOnly;
        var referenced = types.SelectMany(t =>
                t.GetFields(flags).Select(f => f.FieldType)
                    .Concat(t.GetProperties(flags).Select(p => p.PropertyType))
                    .Concat(t.GetMethods(flags).SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))))
            .SelectMany(t => t.IsGenericType ? t.GetGenericArguments().Append(t) : [t])
            .Select(t => t.Assembly.GetName().Name ?? string.Empty)
            .Distinct()
            .ToList();

        // Assert: only the core library and the framework are referenced
        Assert.NotEmpty(types);
        Assert.DoesNotContain(referenced, n => n.StartsWith("CycloneDX", StringComparison.Ordinal));
        Assert.All(referenced, n => Assert.True(
            n == assembly.GetName().Name || n is "mscorlib" or "netstandard" or "System" or "System.Private.CoreLib" ||
            n.StartsWith("System.", StringComparison.Ordinal),
            $"The Model subsystem references {n}"));
    }

    /// <summary>
    ///     Builds and canonicalizes a model with mixed-case names under a culture.
    /// </summary>
    /// <param name="culture">The culture to run under.</param>
    /// <returns>The canonical model.</returns>
    private static SbomModel CanonicalUnder(CultureInfo culture)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = culture;
            var model = CorpusModels.FullPackage();
            CorpusModels.AddPackage(model, "Iİıi.Package", "1.0.0-BETA-i", "Iİıi");
            CorpusModels.AddPackage(model, "IIII.Package", "1.0.0", "IIII");
            ModelOrdering.Canonicalize(model);
            return model;
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    ///     Proves that the extension bag belongs to its element: removing a loaded component drops its bag, and the
    ///     data of a remaining component is restored by the writer of the source family.
    /// </summary>
    [Fact]
    public void ModelSubsystem_ExtensionBag_RemovedElement_BagDropped()
    {
        // Arrange: a loaded CycloneDX document whose two components both carry a pedigree
        const string json = """
            {"bomFormat":"CycloneDX","specVersion":"1.6","version":1,
             "metadata":{"component":{"type":"application","bom-ref":"app","name":"App","version":"1"}},
             "components":[
               {"type":"library","bom-ref":"a","name":"A","version":"1","pedigree":{"notes":"kept note"}},
               {"type":"library","bom-ref":"b","name":"B","version":"1","pedigree":{"notes":"dropped note"}}]}
            """;
        var document = TestSupport.Load(System.Text.Encoding.UTF8.GetBytes(json));
        Assert.NotNull(document.Model.Components["b"].Extensions);

        // Act: remove one component and save in the source family
        document.Model.Components.Remove("b");
        var text = System.Text.Encoding.UTF8.GetString(TestSupport.Save(document, SbomFormat.CycloneDx).Bytes);

        // Assert: the remaining bag is restored, and the removed one is gone with its element
        Assert.Contains("kept note", text, StringComparison.Ordinal);
        Assert.DoesNotContain("dropped note", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the revision digest changes with any content, including the extension data that the model does
    ///     not interpret, and does not change with the identity.
    /// </summary>
    [Fact]
    public void ModelSubsystem_RevisionDigest_ExtensionChange_DigestChanges()
    {
        // Arrange: a loaded model with a component bag
        var model = CorpusModels.FullPackage();
        model.Origin = ModelOrigin.Loaded;
        var component = model.Components.Values.First();
        component.Extensions = new ExtensionBag(FormatFamily.CycloneDx);
        component.Extensions.Set("pedigree", "{\"notes\":\"a\"}");
        ModelOrdering.Canonicalize(model);
        var original = RevisionDigest.Compute(model);

        // Act: change only the extension payload, then only the identity, then an interpreted field
        component.Extensions.Set("pedigree", "{\"notes\":\"b\"}");
        var extensionChanged = RevisionDigest.Compute(model);
        component.Extensions.Set("pedigree", "{\"notes\":\"a\"}");
        model.SourceIdentity = new SourceIdentity { SerialNumber = "urn:uuid:11111111-2222-3333-4444-555555555555" };
        model.SourceFormat = new FormatId(FormatFamily.CycloneDx, "1.5");
        var identityChanged = RevisionDigest.Compute(model);
        component.Description = "changed";
        var fieldChanged = RevisionDigest.Compute(model);

        // Assert: the digest follows the content only
        Assert.Equal(64, original.Length);
        Assert.NotEqual(original, extensionChanged);
        Assert.Equal(original, identityChanged);
        Assert.NotEqual(original, fieldChanged);
    }

    /// <summary>
    ///     Proves that the model refuses a license expression nested deeper than 64 levels of parentheses as an invalid
    ///     license value, and accepts one at the limit.
    /// </summary>
    [Fact]
    public void ModelSubsystem_LicenseExpression_NestedBeyondLimit_Invalid()
    {
        // Arrange
        var atLimit = new string('(', 64) + "Apache-2.0" + new string(')', 64);
        var beyond = "(" + atLimit + ")";

        // Act
        var accepted = LicenseExpression.TryParse(atLimit, out var expression, out _);
        var refused = LicenseExpression.TryParse(beyond, out _, out var error);

        // Assert
        Assert.True(accepted);
        Assert.Equal("Apache-2.0", expression!.ToString());
        Assert.False(refused);
        Assert.Contains("nested deeper than 64", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the model holds, renders and walks a license expression of many thousands of terms, in the
    ///     order of its terms, without ending the process.
    /// </summary>
    [Fact]
    public void ModelSubsystem_LicenseExpression_ManyTerms_RenderedInOrder()
    {
        // Arrange: 25,000 license references joined by OR inside a conjunction
        var text = "MIT AND (" + string.Join(" OR ", Enumerable.Range(0, 25000).Select(i => "LicenseRef-" + i)) + ")";

        // Act
        var expression = LicenseExpression.Parse(text);
        var references = expression.GetLicenseRefs().ToList();

        // Assert
        Assert.Equal(text, expression.ToString());
        Assert.Equal(25000, references.Count);
        Assert.Equal("LicenseRef-24999", references[^1]);
    }
}
