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
using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Conformance;

/// <summary>
///     The BSI TR-03183-2 v2.1.0 profile (<c>bsi-tr-03183-2</c>): SBOM codes SBM7201 to SBM7216.
/// </summary>
/// <remarks>
///     <para>
///         The profile applies to CycloneDX (decision D22). The writer places each BSI field in a fixed CycloneDX
///         location (the SBOM creator in <c>metadata.manufacturer</c>, the component creator in the component
///         <c>manufacturer</c>, the <c>bsi:component:*</c> properties, the distribution reference with its
///         SHA-512, the source-distribution reference, the concluded and declared licenses and the compositions), and
///         each model field below maps to exactly one of them, so the rules check what the writer writes. An SPDX 2.x
///         input can never conform, because the guideline requires SPDX 3.0.1 or later: only SBM7210 is reported for
///         it. A CycloneDX input before 1.6 is reported by SBM7210 and its other rules are evaluated as for 1.6.
///     </para>
///     <para>
///         Clause numbers are those of TR-03183-2 v2.1.0 (20 August 2025): 4 (formats), 3.1 (no vulnerability data),
///         5.2.1 (required data fields of the SBOM), 5.2.2 (required data fields of each component), 5.2.3
///         (additional data fields of the SBOM) and 5.2.4 (additional data fields of each component, required if they
///         exist). They are verified against BSI TR-03183-2 v2.1.0 (official PDF). Every requirement of these clauses
///         is a MUST; the guideline has no SHOULD among the data fields, so there is no severity difference to map
///         (every finding is a warning, see the severity policy of decision D13). The component rules apply to the
///         components in the scope of delivery (5.1, 8.1.11), so by default a component that does not ship is not
///         examined (decision D54); clause 5.2.2 reads "each component included in an SBOM", so an audit that wants
///         every listed component examined includes the excluded ones.
///     </para>
///     <para>
///         Interpretations, flagged for the owner: (1) the guideline asks whether a dependency list is complete to be
///         indicated clearly, and an <c>unknown</c> statement is not a clear indication, so SBM7206 flags it, although
///         the CycloneDX mapping of the guideline lists <c>unknown</c> among the values of a composition;
///         (2) the "if it exists" fields of 5.2.3 and 5.2.4 are taken as existing as follows: the source URI
///         (SBM7212) when the home page is on a source hosting site (GitHub, GitLab, Bitbucket, Codeberg) and no
///         repository is recorded, the deployable URI (SBM7213) for every component with a SHA-512 of its deployable
///         form, because the hash comes from the downloaded package, the original license (SBM7214) and the other
///         unique identifier (SBM7215) for every component, except that a first-party project that this build compiled
///         has no package identity (decision D28), which only a generated model can claim, and the SBOM URI (SBM7216) for every loaded document, because a
///         generated document always gets one (decision D8); (3) files are payload of their container, carry what the
///         writer inherits, and are not examined; (4) the subject of a generated document, and the subject of an
///         SBOM that a package embeds and that was read from that package, is exempt from SBM7208 and
///         SBM7213, because its hash and address cannot exist before the package does, and a file cannot hold its
///         own hash (decision D19: <c>extract</c> adds them to the sidecar files; decision D48), and a first-party
///         project that this build compiled is exempt from SBM7213 (its hash is the one of its assembly, and it is not
///         distributed on its own; decision D51; this holds for a bundled published project with the hash of its
///         assembly too, decision D67, and only for a generated model, so <c>check</c> of a written SBOM counts such a
///         project for SBM7213, as it always counted a bundled internal one); (5) the logical components of the guideline (3.2.2, which need only the creator,
///         name, version, dependencies, licenses and identifiers) are not told apart from other components, so every
///         component is expected to carry the data of a deployable one; (6) the exception is content that was
///         assembled into a file of another component and has no file of its own (an embedded resource, or the data it
///         was adapted from): clause 3.2.1 says information that is not available because of the way a component is
///         assembled has to be omitted even if required, for example the hash or filename, so SBM7205, SBM7208 and
///         SBM7209 do not examine it (decision D59, see <see cref="RuleText.IsAssembledContent"/>). Stateless and
///         thread-safe.
///     </para>
/// </remarks>
internal static class BsiProfile
{
    /// <summary>
    ///     The clause of the required data fields of the SBOM itself.
    /// </summary>
    private const string SbomFields = "BSI TR-03183-2 v2.1.0, 5.2.1";

    /// <summary>
    ///     The clause of the required data fields of each component.
    /// </summary>
    private const string ComponentFields = "BSI TR-03183-2 v2.1.0, 5.2.2";

    /// <summary>
    ///     The clause of the additional data fields of the SBOM itself.
    /// </summary>
    private const string AdditionalSbomFields = "BSI TR-03183-2 v2.1.0, 5.2.3";

    /// <summary>
    ///     The clause of the additional data fields of each component.
    /// </summary>
    private const string AdditionalFields = "BSI TR-03183-2 v2.1.0, 5.2.4";

    /// <summary>
    ///     The source hosting sites on which a home page counts as a source repository address.
    /// </summary>
    private static readonly string[] SourceHosts = ["github.com", "gitlab.com", "bitbucket.org", "codeberg.org"];

    /// <summary>
    ///     The categories of unmapped data that the readers count for vulnerability data.
    /// </summary>
    private static readonly string[] VulnerabilityCategories = ["vulnerabilities", "vulnerability compositions"];

    /// <summary>
    ///     The rule that reports a format or version that the guideline does not accept.
    /// </summary>
    private static readonly ConformanceRule FormatRule = ConformanceRule.ForDocument(
        "SBM7210",
        "BSI TR-03183-2 v2.1.0, 4",
        FormatProblem);

    /// <summary>
    ///     Gets the rules of the profile for a CycloneDX document, in code order.
    /// </summary>
    public static IReadOnlyList<ConformanceRule> Rules { get; } =
    [
        ConformanceRule.ForDocument(
            "SBM7201",
            SbomFields + " (Creator of the SBOM)",
            model => RuleText.HasContact(model.Creation.Organizations.FirstOrDefault()) ? null : string.Empty),
        ConformanceRule.ForDocument(
            "SBM7202",
            SbomFields + " (Timestamp)",
            model => model.Timestamp == null ? string.Empty : null),
        ConformanceRule.ForComponents(
            "SBM7203",
            ComponentFields + " (Component creator)",
            (_, component) => !RuleText.HasContact(component.Manufacturer)),
        ConformanceRule.ForComponents(
            "SBM7204",
            ComponentFields + " (Component name, Component version)",
            (_, component) => RuleText.IsBlank(component.Name) || RuleText.IsBlank(component.Version)),
        ConformanceRule.ForComponents(
            "SBM7205",
            ComponentFields + " (Filename of the component)",
            (model, component) => RuleText.IsBlank(component.FileName) && !RuleText.IsAssembledContent(model, component)),
        ConformanceRule.ForComponents(
            "SBM7206",
            ComponentFields + " (Dependencies on other components)",
            (model, component) => component.DependencyCompleteness == Completeness.Unknown ||
                                  (component.ContentCompleteness == Completeness.Unknown && IsContainer(model, component))),
        ConformanceRule.ForComponents(
            "SBM7207",
            ComponentFields + " (Distribution licenses)",
            (_, component) => !component.ConcludedLicense.IsExpression),
        ConformanceRule.ForComponents(
            "SBM7208",
            ComponentFields + " (Hash value of the deployable component)",
            (model, component) => !IsExemptSubject(model, component) && Sha512Of(component) == null &&
                                  !RuleText.IsAssembledContent(model, component)),
        ConformanceRule.ForComponents(
            "SBM7209",
            ComponentFields + " (Executable, Archive and Structured properties)",
            (model, component) => (component.Classification.Executable == null ||
                                   component.Classification.Archive == null ||
                                   component.Classification.Structured == null) &&
                                  !RuleText.IsAssembledContent(model, component)),
        FormatRule,
        ConformanceRule.ForDocument(
            "SBM7211",
            "BSI TR-03183-2 v2.1.0, 3.1",
            model => VulnerabilityCount(model) is var count and > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0} vulnerability entries", count)
                : null),
        ConformanceRule.ForComponents(
            "SBM7212",
            AdditionalFields + " (Source code URI)",
            (_, component) => RuleText.IsBlank(component.SourceRepository) && IsSourceHost(component.Homepage)),
        ConformanceRule.ForComponents(
            "SBM7213",
            AdditionalFields + " (URI of the deployable form of the component)",
            (model, component) => !IsExemptSubject(model, component) &&
                                  !IsExemptProject(model, component) &&
                                  Sha512Of(component) != null &&
                                  RuleText.IsBlank(component.Distribution?.Url)),
        ConformanceRule.ForComponents(
            "SBM7214",
            AdditionalFields + " (Original licenses)",
            (_, component) => !component.DeclaredLicense.IsExpression),
        ConformanceRule.ForComponents(
            "SBM7215",
            AdditionalFields + " (Other unique identifiers)",
            (model, component) => RuleText.IsBlank(component.Purl) && RuleText.IsBlank(component.Cpe) &&
                                   !IsExemptProject(model, component)),
        ConformanceRule.ForDocument(
            "SBM7216",
            AdditionalSbomFields + " (SBOM-URI)",
            model => model.Origin == ModelOrigin.Loaded && RuleText.IsBlank(model.SourceIdentity?.SerialNumber) ? string.Empty : null),
    ];

    /// <summary>
    ///     Gets the rules that apply to a document: all rules for a CycloneDX or generated document, and only the
    ///     format rule for an SPDX document.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The rules.</returns>
    public static IReadOnlyList<ConformanceRule> RulesFor(SbomModel model) =>
        model.SourceFormat is { Family: FormatFamily.Spdx } ? [FormatRule] : Rules;

    /// <summary>
    ///     Describes why the format of a loaded document is not accepted.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The detail, or null when the format is accepted or the document has no source format.</returns>
    private static string? FormatProblem(SbomModel model)
    {
        if (model.SourceFormat is not { } format)
        {
            return null;
        }

        if (format.Family == FormatFamily.Spdx)
        {
            return $"SPDX {format.Version}; the guideline requires CycloneDX 1.6 or later or SPDX 3.0.1 or later, and an SPDX 2.x document cannot conform";
        }

        return Version.TryParse(format.Version, out var version) && version < new Version(1, 6)
            ? $"CycloneDX {format.Version}; the guideline requires CycloneDX 1.6 or later"
            : null;
    }

    /// <summary>
    ///     Gets the number of vulnerability entries that the source document carried.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The count.</returns>
    private static int VulnerabilityCount(SbomModel model) =>
        VulnerabilityCategories.Sum(category => model.UnmappedCounts.TryGetValue(category, out var count) ? count : 0);

    /// <summary>
    ///     Gets the SHA-512 of the deployable form of a component, from the component or from its distribution.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The hash, or null.</returns>
    private static string? Sha512Of(Component component) =>
        component.Distribution?.Hashes[HashAlgorithmId.Sha512] ?? component.Hashes[HashAlgorithmId.Sha512];

    /// <summary>
    ///     Checks whether a component is a first-party project that this build compiled, which has no package identity
    ///     (decision D28) and therefore no package URL.
    /// </summary>
    /// <remarks>
    ///     Only a generated model is trusted for the provenance property: a loaded document can carry any property, so
    ///     there it never exempts a component.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>True for a component of a generated model with the provenance <c>built-from-source</c>.</returns>
    private static bool IsExemptProject(SbomModel model, Component component) =>
        model.Origin == ModelOrigin.Generated &&
        component.Properties.TryGetValue(GenerationProperties.Provenance, out var provenance) &&
        string.Equals(provenance, GenerationProperties.BuiltFromSource, StringComparison.Ordinal);

    /// <summary>
    ///     Checks whether a component is the subject of a generated document, which is exempt from the rules about
    ///     its own hash and address.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>True for the subject of a generated model.</returns>
    private static bool IsExemptSubject(SbomModel model, Component component) =>
        RuleText.IsSubjectWithoutOwnHash(model, component);

    /// <summary>
    ///     Checks whether a component contains other elements.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <returns>True when a contains relationship starts at the component.</returns>
    private static bool IsContainer(SbomModel model, Component component) =>
        model.Relationships.Any(r => r.Kind == RelationshipKind.Contains && r.From == component.Key);

    /// <summary>
    ///     Checks whether an address is on a source hosting site.
    /// </summary>
    /// <param name="address">The address, or null.</param>
    /// <returns>True when the address is a web address on one of the sites.</returns>
    private static bool IsSourceHost(string? address)
    {
        if (RuleText.IsBlank(address) || !Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host.Substring(4) : uri.Host;
        return SourceHosts.Contains(host, StringComparer.OrdinalIgnoreCase);
    }
}
