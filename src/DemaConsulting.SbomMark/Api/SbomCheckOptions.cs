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


namespace DemaConsulting.SbomMark;

/// <summary>
///     The options of <see cref="SbomDocument.Check(SbomCheckOptions)"/>: the conformance profiles to evaluate and the
///     license policy file.
/// </summary>
/// <remarks>
///     <para>
///         The profile names are <c>ntia-2021</c> (NTIA 2021 minimum elements, including known unknowns),
///         <c>cisa-2025</c> (the four elements that the CISA 2025 draft adds) and <c>bsi-tr-03183-2</c> (BSI TR-03183-2
///         v2.1.0, CycloneDX only). Names are matched without regard to letter case. The default evaluates no profile
///         and no policy.
///     </para>
///     <para>
///         The object is immutable once created and thread-safe.
///     </para>
/// </remarks>
public sealed class SbomCheckOptions
{
    /// <summary>
    ///     The snapshot of the profile names that the caller gave.
    /// </summary>
    private IReadOnlyList<string> _profiles = [];

    /// <summary>
    ///     Gets the names of the profiles to evaluate; an empty list evaluates none. The names are copied when the
    ///     property is set, so a later change of the caller's list has no effect.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> Profiles
    {
        get => _profiles;
        init => _profiles = SbomGenerationOptions.Snapshot(value, nameof(Profiles));
    }

    /// <summary>
    ///     Gets whether the component rules of the profiles also evaluate the components that do not ship. The default
    ///     is false: a component does not ship when it is not the subject and every relationship that reaches it is a
    ///     depends-on relationship with the scope build or development (CycloneDX <c>scope: excluded</c>, SPDX
    ///     <c>BUILD_TOOL_OF</c>, <c>DEV_TOOL_OF</c>, <c>DEV_DEPENDENCY_OF</c>, <c>TEST_DEPENDENCY_OF</c> and
    ///     <c>TEST_TOOL_OF</c>), because the profiles describe the software that is delivered (for BSI TR-03183-2 the
    ///     scope of delivery of 5.1 and 8.1.11). Such components stay in the document, and one SBM7307 information
    ///     gives the count and up to five names. Set true to evaluate every listed component, as a strict reading of
    ///     BSI TR-03183-2 5.2.2 ("each component included in an SBOM") or a consumer who reads every component would.
    ///     The document-level rules and the license policy are not affected.
    /// </summary>
    public bool IncludeExcluded { get; init; }

    /// <summary>
    ///     Gets what the findings do that only the SBOM of a dependency package causes (decision D69): a component rule
    ///     that fails for components that the detector <c>embedded-sbom</c> alone produced gives SBM7308 (a warning, the
    ///     default <see cref="SbomUpstreamConformance.Warn"/>), SBM7309 (an error, <see cref="SbomUpstreamConformance.Error"/>)
    ///     or one SBM7310 information (<see cref="SbomUpstreamConformance.Ignore"/>) instead of the rule code. The
    ///     tool's check does not count SBM7308 as failing. A finding about any other component keeps its rule code, and a
    ///     component that a decoration or another detector completes is not upstream-only. The document-level rules and
    ///     the license policy are not affected.
    /// </summary>
    public SbomUpstreamConformance UpstreamConformance { get; init; }

    /// <summary>
    ///     Gets the path of a license policy file (YAML, schema <c>sbommark-license-policy/1</c>), or null for no
    ///     license policy. A missing or invalid file throws SBM7305. The keys are <c>schema</c> (required),
    ///     <c>allow</c> and <c>deny</c> (lists of SPDX license identifiers, each a single identifier, a <c>+</c>
    ///     form, a <c>WITH</c> exception or a <c>LicenseRef-</c>; with a non-empty <c>allow</c> a license that is not
    ///     listed is SBM7302, a denied one is SBM7301), <c>noassertion</c> (what to do with a component that has no
    ///     license: <c>error</c> gives SBM7303, <c>warning</c> (the default) SBM7304, <c>ignore</c> nothing) and
    ///     <c>exceptions</c> (a list of <c>match</c> and <c>reason</c> pairs that exempt components: <c>match</c> is a
    ///     case-insensitive pattern with <c>*</c> and <c>?</c> that is compared with the name, with
    ///     <c>name@version</c> and with the package URL). The license of a component is its concluded license when it
    ///     has one, else its declared license; an <c>OR</c> expression passes when one branch passes and an
    ///     <c>AND</c> expression when every term passes. The file is read as YAML 1.2 with at most 64 levels of
    ///     nesting and aliases that expand to at most 100,000 nodes; a repeated key, a tag outside the YAML 1.2 Core
    ///     schema, a second document or text that is not valid YAML is SBM7305, whose message names the line and
    ///     column of a YAML error.
    ///     <code language="yaml">
    /// schema: sbommark-license-policy/1
    /// allow: [MIT, Apache-2.0, BSD-3-Clause]
    /// deny: [GPL-3.0-only, AGPL-3.0-only]
    /// noassertion: error
    /// exceptions:
    ///   - match: Legacy.Library
    ///     reason: Reviewed by legal on 2026-01-15
    /// </code>
    /// </summary>
    public string? LicensePolicyPath { get; init; }

    /// <summary>
    ///     Gets the conformance waivers that the caller applies to this check (issue 101); the default is none. Each
    ///     accepts the finding of one component-level conformance rule for one component, with a reason, and optionally a
    ///     reviewer and an expiry date, exactly as <see cref="SbomGenerationOptions.Waivers"/> does for a generation: the
    ///     component is <c>subject</c>, <c>purl:pkg:...</c>, the local id of a decoration component (found in the
    ///     <c>sbommark:decorationId</c> property that a generation recorded) or the unique name of a component. A check
    ///     applies these waivers and the waivers of <see cref="Decorations"/> only; the waivers that the checked SBOM
    ///     records are shown (<see cref="SbomCheckResult.RecordedWaivers"/>) and never applied, because a record in an SBOM
    ///     is the statement of whoever produced it. To reproduce the result of a generation, pass it the same waivers and
    ///     decorations. An invalid waiver or a component that cannot be resolved throws SBM4005, SBM4006 or SBM4009. See
    ///     <see cref="SbomWaiver"/>. The names are copied when the property is set.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomWaiver> Waivers
    {
        get => _waivers;
        init => _waivers = SbomGenerationOptions.Snapshot(value, nameof(Waivers));
    }

    /// <summary>
    ///     The snapshot of <see cref="Waivers"/>.
    /// </summary>
    private IReadOnlyList<SbomWaiver> _waivers = [];

    /// <summary>
    ///     Gets the decorations whose <c>waivers</c> list the caller applies to this check (issue 101); the default is
    ///     none. Only the <c>waivers</c> are used: a check never adds components, changes suppliers or licenses or adds
    ///     relationships, so the same decoration file that a generation used can be passed unchanged. A waiver names
    ///     <c>subject</c>, a <c>purl:</c> reference, or the local id of a component of the decoration; in a loaded SBOM the
    ///     id is found in the <c>sbommark:decorationId</c> property that the generation recorded on the component that the
    ///     decoration added, so an id that the SBOM does not record is SBM4005. The same rule for the same component stated
    ///     by two sources must say the same thing, otherwise it is SBM4006. The decorations are copied when the property
    ///     is set.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomDecoration> Decorations
    {
        get => _decorations;
        init => _decorations = SbomGenerationOptions.Snapshot(value, nameof(Decorations));
    }

    /// <summary>
    ///     The snapshot of <see cref="Decorations"/>.
    /// </summary>
    private IReadOnlyList<SbomDecoration> _decorations = [];
}
