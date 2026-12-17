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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The names and values of the <c>sbommark:*</c> component properties that generation records.
/// </summary>
internal static class GenerationProperties
{
    /// <summary>The target frameworks of the bindings that use the component, comma-separated.</summary>
    public const string TargetFrameworks = "sbommark:targetFrameworks";

    /// <summary>How the component is linked into the payload; <see cref="EmbeddedSource"/> for compiled-in code.</summary>
    public const string Linkage = "sbommark:linkage";

    /// <summary>The value of <see cref="Linkage"/> for source that is compiled into the payload.</summary>
    public const string EmbeddedSource = "embedded-source";

    /// <summary>The value of <see cref="Linkage"/> for a static library that is linked into the binary (decision D36).</summary>
    public const string StaticLinkage = "static";

    /// <summary>The value of <see cref="Linkage"/> for a shared library that sits next to the binary (decision D36).</summary>
    public const string DynamicLinkage = "dynamic";

    /// <summary>How the <see cref="Linkage"/> of a component is known (decision D36).</summary>
    public const string LinkageBasis = "sbommark:linkageBasis";

    /// <summary>The value of <see cref="LinkageBasis"/> when a file of the package matches a payload file by hash.</summary>
    public const string BasisPayload = "payload";

    /// <summary>The value of <see cref="LinkageBasis"/> when a decoration states the linkage.</summary>
    public const string BasisDeclared = "declared";

    /// <summary>The value of <see cref="LinkageBasis"/> when the linkage is inferred from what the package holds.</summary>
    public const string BasisPackageContent = "package-content";

    /// <summary>The provenance of a first-party component (decision D28).</summary>
    public const string Provenance = "sbommark:provenance";

    /// <summary>The value of <see cref="Provenance"/> for a component built from source in this build.</summary>
    public const string BuiltFromSource = "built-from-source";

    /// <summary>
    ///     How the completeness statements of a bundled project of this build are known (decision D67): the evidence
    ///     source, written only when the statement was decided on the final graph.
    /// </summary>
    public const string CompletenessSource = "sbommark:completenessSource";

    /// <summary>The value of <see cref="CompletenessSource"/> for a statement that the build makes about its own project.</summary>
    public const string CompletenessFromBuild = "build";

    /// <summary>Where the hashes of a bundled project come from (decision D67): the payload entry of its assembly.</summary>
    public const string HashSource = "sbommark:hashSource";

    /// <summary>The value of <see cref="HashSource"/> for hashes copied from the payload entry of the shipped assembly.</summary>
    public const string HashFromPayload = "payload";

    /// <summary>
    ///     Where a carried concluded license comes from (decisions D23 and D68): written only on a component whose
    ///     concluded license was taken from the conclusion of the project or package itself, and removed by the
    ///     conclusion of the consumer that replaces it.
    /// </summary>
    public const string ConcludedSource = "sbommark:concludedSource";

    /// <summary>The value of <see cref="ConcludedSource"/> for the concluded license that a sibling project states in its own decoration.</summary>
    public const string ConcludedFromSiblingDecoration = "sibling-decoration";

    /// <summary>The value of <see cref="ConcludedSource"/> for the concluded license of the root of the SBOM that a package of the same release carries.</summary>
    public const string ConcludedFromEmbeddedSbom = "embedded-sbom";

    /// <summary>The reason of the reviewed license conclusion of a component (decision D54), on one line.</summary>
    public const string LicenseReason = "sbommark:licenseReason";

    /// <summary>
    ///     The declared license that the package had when its license conclusion was reviewed (decision D55): the
    ///     canonical SPDX expression of the <c>Declared</c> guard, so that an auditor sees what was reviewed.
    /// </summary>
    public const string LicenseReviewedDeclared = "sbommark:licenseReviewedDeclared";

    /// <summary>
    ///     Puts a license reason on one line: every run of white space, line breaks and other control characters
    ///     becomes one space, and the text is trimmed (decision D54). The result is empty when nothing else is left.
    /// </summary>
    /// <param name="reason">The reason, from a conclusion of the caller or a property of a loaded document.</param>
    /// <returns>The reason on one line.</returns>
    /// <remarks>
    ///     Every place that fills <see cref="LicenseReason"/> uses this, so that the SPDX license comment and package
    ///     comment, which are line-based, hold the same reason that the CycloneDX property does.
    /// </remarks>
    public static string NormalizeLicenseReason(string reason)
    {
        var text = new StringBuilder(reason.Length);
        var pendingSpace = false;
        foreach (var c in reason)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = text.Length > 0;
            }
            else
            {
                if (pendingSpace)
                {
                    text.Append(' ');
                    pendingSpace = false;
                }

                text.Append(c);
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Gets the value of a loaded component property as the model holds it: the reason of a license conclusion on
    ///     one line (see <see cref="NormalizeLicenseReason"/>), any other value as it is.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The property value of the loaded document.</param>
    /// <returns>The value for the model.</returns>
    public static string NormalizeLoadedValue(string name, string value) =>
        string.Equals(name, LicenseReason, StringComparison.Ordinal) ? NormalizeLicenseReason(value) : value;

    /// <summary>The nuspec version range of a dependency that the restore graph does not satisfy.</summary>
    public const string VersionRange = "sbommark:versionRange";

    /// <summary>
    ///     The detectors that produced the component (decision D31): their names, sorted and comma-separated. The value
    ///     is one string because a component property holds one value in both formats.
    /// </summary>
    public const string Detector = "sbommark:detector";

    /// <summary>The name of the standard detector of the restore graph and the project references.</summary>
    public const string ProjectAssetsDetector = "project-assets";

    /// <summary>The name of the standard detector of the SBOMs that dependency packages carry (decision D32).</summary>
    public const string EmbeddedSbomDetector = "embedded-sbom";

    /// <summary>The name of the standard detector of the dependencies that the nuspec of the package declares (decision D34).</summary>
    public const string NuspecDetector = "nuspec";

    /// <summary>The name of the standard detector of the <c>packages.config</c> files that the caller names (decision D35).</summary>
    public const string PackagesConfigDetector = "packages-config";

    /// <summary>The name of the standard detector of the SBOMs that the caller names, with a role (decision D38).</summary>
    public const string InputSbomDetector = "input-sbom";

    /// <summary>
    ///     The SBOMs that a merged component came from (decisions D32, D38 and D63): one entry per source, sorted and
    ///     separated by <c>; </c>, each four fields separated by single spaces: the package URL of the dependency that
    ///     carried the SBOM (or the file name of an input SBOM), the format (<c>cyclonedx-1.6</c>, <c>spdx-2.3</c>), the
    ///     path of the document inside the package, and the stable identity of the document (its serial number or
    ///     namespace, else <c>sha256:</c> and its hash). No field holds a time. A space, a semicolon, a percent sign or a
    ///     control character inside a field is written as <c>%XX</c>.
    /// </summary>
    public const string SourceSbom = "sbommark:sourceSbom";

    /// <summary>
    ///     The values of an embedded SBOM that differ from the concrete value that the component keeps (decision D32):
    ///     the entries <c>fact=value</c> with the value from the SBOM, sorted and separated by <c>; </c>.
    /// </summary>
    public const string Conflict = "sbommark:conflict";

    /// <summary>
    ///     How the delivery of a component that an embedded SBOM brought is known (decision D69). Only the value
    ///     <see cref="DeliveryUpstreamAsserted"/> is written: a component that the nuspec of the dependency or the
    ///     restore graph also lists is <c>declared</c>, which is the default and is not written.
    /// </summary>
    public const string Delivery = "sbommark:delivery";

    /// <summary>
    ///     The value of <see cref="Delivery"/> for a component that only the SBOM of a dependency package lists: it is
    ///     kept, because nothing proves that it is not delivered, and it is asserted by the upstream SBOM alone
    ///     (decision D69).
    /// </summary>
    public const string DeliveryUpstreamAsserted = "upstream-asserted";
}
