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


using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using ModelComponent = DemaConsulting.SbomMark.Model.Component;

namespace DemaConsulting.SbomMark.Tests.Conformance;

/// <summary>
///     The good and deficient sample SBOMs of the conformance tests.
/// </summary>
/// <remarks>
///     <see cref="ConformantModel"/> satisfies every rule of the three profiles, so a deficient sample is the
///     conformant model with exactly one defect. <see cref="Defects"/> holds one defect per rule, which the unit
///     and subsystem tests apply to find the rule that reports it. A component defect is applied to an extra
///     component named <see cref="DefectName"/>, so the finding must name it.
/// </remarks>
internal static class ConformanceFixtures
{
    /// <summary>
    ///     The name of the component that carries a component defect.
    /// </summary>
    public const string DefectName = "Defective.Component";

    /// <summary>
    ///     The profile names.
    /// </summary>
    public const string Ntia = "ntia-2021";

    /// <summary>
    ///     The CISA profile name.
    /// </summary>
    public const string Cisa = "cisa-2025";

    /// <summary>
    ///     The BSI profile name.
    /// </summary>
    public const string Bsi = "bsi-tr-03183-2";

    /// <summary>
    ///     Gets one defect per rule: the profile that reports it and the change that causes it.
    /// </summary>
    public static IReadOnlyDictionary<string, (string Profile, Action<SbomModel> Apply)> Defects { get; } =
        new Dictionary<string, (string, Action<SbomModel>)>(StringComparer.Ordinal)
        {
            ["SBM7001"] = (Ntia, m => AddDefective(m, c => c.Supplier = null)),
            ["SBM7002"] = (Ntia, m => AddDefective(m, c => c.Name = string.Empty)),
            ["SBM7003"] = (Ntia, m => AddDefective(m, c => c.Version = null)),
            ["SBM7004"] = (Ntia, m => AddDefective(m, c => c.Purl = null)),
            ["SBM7005"] = (Ntia, m => AddDefective(m, _ => { }, linked: false)),
            ["SBM7006"] = (Ntia, m => m.Creation.Organizations.Clear()),
            ["SBM7007"] = (Ntia, m => m.Timestamp = null),
            ["SBM7008"] = (Ntia, m => AddDefective(m, c => c.DependencyCompleteness = Completeness.Unknown)),
            ["SBM7101"] = (Cisa, m => AddDefective(m, _ => { }, hash: false)),
            ["SBM7102"] = (Cisa, m => AddDefective(m, c =>
            {
                c.DeclaredLicense = LicenseValue.NoAssertion;
                c.ConcludedLicense = LicenseValue.NoAssertion;
                c.ConcludedProvenance = null;
            })),
            ["SBM7103"] = (Cisa, m => m.Creation.Tools.Clear()),
            ["SBM7104"] = (Cisa, m =>
            {
                m.Creation.Lifecycle = null;
                m.Creation.Context = null;
            }
            ),
            ["SBM7201"] = (Bsi, m =>
            {
                m.Creation.Organizations[0].Url = null;
                m.Creation.Organizations[0].Email = null;
            }
            ),
            ["SBM7202"] = (Bsi, m => m.Timestamp = null),
            ["SBM7203"] = (Bsi, m => AddDefective(m, c => c.Manufacturer = null)),
            ["SBM7204"] = (Bsi, m => AddDefective(m, c => c.Version = null)),
            ["SBM7205"] = (Bsi, m => AddDefective(m, c => c.FileName = null)),
            ["SBM7206"] = (Bsi, m => AddDefective(m, c => c.DependencyCompleteness = Completeness.Unknown)),
            ["SBM7207"] = (Bsi, m => AddDefective(m, c =>
            {
                c.ConcludedLicense = LicenseValue.NoAssertion;
                c.ConcludedProvenance = null;
            })),
            ["SBM7208"] = (Bsi, m => AddDefective(m, _ => { }, hash: false)),
            ["SBM7209"] = (Bsi, m => AddDefective(m, c => c.Classification.Structured = null)),
            ["SBM7210"] = (Bsi, m => m.SourceFormat = new FormatId(FormatFamily.Spdx, "2.3")),
            ["SBM7211"] = (Bsi, m => m.CountUnmapped("vulnerabilities", 2)),
            ["SBM7212"] = (Bsi, m => AddDefective(m, c =>
            {
                c.Homepage = "https://github.com/example/defective";
                c.SourceRepository = null;
            })),
            ["SBM7213"] = (Bsi, m => AddDefective(m, c => c.Distribution!.Url = null)),
            ["SBM7214"] = (Bsi, m => AddDefective(m, c => c.DeclaredLicense = LicenseValue.NoAssertion)),
            ["SBM7215"] = (Bsi, m => AddDefective(m, c =>
            {
                c.Purl = null;
                c.Cpe = null;
            })),
            ["SBM7216"] = (Bsi, m =>
            {
                m.Origin = ModelOrigin.Loaded;
                m.SourceFormat = new FormatId(FormatFamily.CycloneDx, "1.6");
                m.SourceIdentity = new SourceIdentity();
            }
            ),
        };

    /// <summary>
    ///     Builds a generated model that satisfies every rule of the NTIA 2021, CISA 2025 and BSI profiles.
    /// </summary>
    /// <param name="subjectHash">Whether the subject carries a SHA-512 (a loaded document must; a generated one need not).</param>
    /// <returns>The model.</returns>
    public static SbomModel ConformantModel(bool subjectHash = true)
    {
        var model = CorpusModels.NewGenerated("Demo.Good", "1.0.0");
        var subject = model.Subject!;
        Complete(subject, "demo.good.1.0.0.nupkg");
        subject.SourceRepository = "https://github.com/demaconsulting/demo-good.git";
        subject.ConcludedLicense = LicenseValue.Parse("MIT");
        subject.ConcludedProvenance = LicenseProvenance.FirstParty;
        subject.Supplier = new Party { Name = "DEMA Consulting", Url = "https://www.demaconsulting.com" };
        if (subjectHash)
        {
            var digest = CorpusModels.Digest("demo-good-nupkg", 64);
            subject.Hashes.Add(HashAlgorithmId.Sha512, digest);
            subject.Distribution = new DistributionRef { Url = "https://api.nuget.org/v3-flatcontainer/demo.good/1.0.0/demo.good.1.0.0.nupkg" };
            subject.Distribution.Hashes.Add(HashAlgorithmId.Sha512, digest);
        }

        AddDependency(model, "Good.Dependency", _ => { }, linked: true, hash: true);
        return model;
    }

    /// <summary>
    ///     Adds a component that satisfies every component rule, then applies a defect to it.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="defect">The change to apply, or a no-op.</param>
    /// <param name="linked">Whether the subject depends on the component.</param>
    /// <param name="hash">Whether the component has a SHA-512 and a distribution reference.</param>
    /// <returns>The component.</returns>
    public static ModelComponent AddDefective(SbomModel model, Action<ModelComponent> defect, bool linked = true, bool hash = true) =>
        AddDependency(model, DefectName, defect, linked, hash);

    /// <summary>
    ///     Adds a conformant dependency of the subject.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="id">The package id.</param>
    /// <param name="defect">The change to apply after the component is complete.</param>
    /// <param name="linked">Whether the subject depends on the component.</param>
    /// <param name="hash">Whether the component has a SHA-512 and a distribution reference.</param>
    /// <returns>The component.</returns>
    public static ModelComponent AddDependency(
        SbomModel model,
        string id,
        Action<ModelComponent> defect,
        bool linked,
        bool hash)
    {
        var component = CorpusModels.AddPackage(model, id, "2.0.0", "Example Supplier");
        Complete(component, id.ToLowerInvariant() + ".2.0.0.nupkg");
        component.SourceRepository = "https://github.com/example/" + id.ToLowerInvariant() + ".git";
        component.Homepage = component.SourceRepository;
        component.DeclaredLicense = LicenseValue.Parse("MIT");
        component.ConcludedLicense = LicenseValue.Parse("MIT");
        component.ConcludedProvenance = LicenseProvenance.DeclaredCopy;
        if (hash)
        {
            var digest = CorpusModels.Digest(id + "-nupkg", 64);
            component.Hashes.Add(HashAlgorithmId.Sha512, digest);
            component.Distribution = new DistributionRef
            {
                Url = $"https://api.nuget.org/v3-flatcontainer/{id.ToLowerInvariant()}/2.0.0/{id.ToLowerInvariant()}.2.0.0.nupkg",
            };
            component.Distribution.Hashes.Add(HashAlgorithmId.Sha512, digest);
        }

        if (linked)
        {
            CorpusModels.Depend(model, model.Subject!.Key, component.Key, DependencyScope.Runtime);
        }

        defect(component);
        return component;
    }

    /// <summary>
    ///     Proves that a profile passes the conformant model and that the defect of a rule makes exactly that rule fail,
    ///     with its clause and, for a component rule, the count and the name of the defective component.
    /// </summary>
    /// <param name="code">The code of the rule.</param>
    public static void AssertDefectReported(string code)
    {
        var (profile, apply) = Defects[code];

        // The good sample passes the whole profile
        Xunit.Assert.Empty(Check(ConformantModel(), profile));

        // The deficient sample fails exactly the rule of the code, which cites its clause
        var model = ConformantModel();
        apply(model);
        var finding = Xunit.Assert.Single(Check(model, profile));
        Xunit.Assert.Equal(code, finding.Code);
        Xunit.Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Xunit.Assert.False(string.IsNullOrWhiteSpace(finding.Clause));

        // A rule about the components names the failing one; a document rule reports no count
        if (DocumentRules.Contains(code))
        {
            Xunit.Assert.DoesNotContain("affected", finding.Message, StringComparison.Ordinal);
        }
        else
        {
            Xunit.Assert.Contains("1 affected", finding.Message, StringComparison.Ordinal);
            if (code != "SBM7002")
            {
                Xunit.Assert.Contains(DefectName, finding.Message, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    ///     The codes of the rules about the document as a whole.
    /// </summary>
    private static readonly string[] DocumentRules =
        ["SBM7006", "SBM7007", "SBM7103", "SBM7104", "SBM7201", "SBM7202", "SBM7210", "SBM7211", "SBM7216"];

    /// <summary>
    ///     Evaluates profiles over a model through the public API.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="profiles">The profile names.</param>
    /// <returns>The findings.</returns>
    public static IReadOnlyList<SbomDiagnostic> Check(SbomModel model, params string[] profiles) =>
        TestSupport.Document(model).Check(new SbomCheckOptions { Profiles = profiles });

    /// <summary>
    ///     Sets every field of a component that the three profiles require.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="fileName">The file name of the deployable form.</param>
    private static void Complete(ModelComponent component, string fileName)
    {
        component.Supplier = new Party { Name = "Example Supplier", Url = "https://example.com" };
        component.Manufacturer = new Party { Name = "Example Supplier", Url = "https://example.com" };
        component.FileName = fileName;
        component.Classification.Executable = false;
        component.Classification.Archive = true;
        component.Classification.Structured = true;
        component.DeclaredLicense = LicenseValue.Parse("MIT");
        component.DependencyCompleteness = Completeness.Complete;
        component.ContentCompleteness = Completeness.Complete;
    }
}
