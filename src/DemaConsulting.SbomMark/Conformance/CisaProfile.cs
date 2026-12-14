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


namespace DemaConsulting.SbomMark.Conformance;

/// <summary>
///     The CISA 2025 draft minimum elements profile (<c>cisa-2025</c>): SBOM codes SBM7101 to SBM7104.
/// </summary>
/// <remarks>
///     <para>
///         The draft "Minimum Elements for a Software Bill of Materials" (CISA, 2025) keeps the NTIA 2021 data fields
///         and adds four: component hash, license, tool name and generation context. This profile holds only the four
///         additions; a caller that wants the whole draft names <c>ntia-2021</c> as well. The profile name changes
///         when the final version differs from the draft.
///     </para>
///     <para>
///         Interpretations: a license counts when the component has a declared or a concluded license expression
///         (<c>NOASSERTION</c> and <c>NONE</c> are not a license); the generation context is the lifecycle phase or
///         the context text of the creation information. The component rules examine the components that ship only
///         (decision D54). Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CisaProfile
{
    /// <summary>
    ///     Gets the rules of the profile, in code order.
    /// </summary>
    public static IReadOnlyList<ConformanceRule> Rules { get; } =
    [
        ConformanceRule.ForComponents(
            "SBM7101",
            "CISA 2025 draft, Minimum Elements: Component Hash",
            (model, component) => !RuleText.IsSubjectWithoutOwnHash(model, component) && component.Hashes.Count == 0 &&
                                  (component.Distribution == null || component.Distribution.Hashes.Count == 0)),
        ConformanceRule.ForComponents(
            "SBM7102",
            "CISA 2025 draft, Minimum Elements: License",
            (_, component) => !component.DeclaredLicense.IsExpression && !component.ConcludedLicense.IsExpression),
        ConformanceRule.ForDocument(
            "SBM7103",
            "CISA 2025 draft, Minimum Elements: Tool Name",
            model => model.Creation.Tools.All(tool => RuleText.IsBlank(tool.Name)) ? string.Empty : null),
        ConformanceRule.ForDocument(
            "SBM7104",
            "CISA 2025 draft, Minimum Elements: Generation Context",
            model => model.Creation.Lifecycle == null && RuleText.IsBlank(model.Creation.Context) ? string.Empty : null),
    ];
}
