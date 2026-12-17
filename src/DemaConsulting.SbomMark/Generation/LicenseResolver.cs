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
using System.Text;
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The licenses of one package as resolved from its metadata.
/// </summary>
/// <param name="Declared">The declared (original) license.</param>
/// <param name="Concluded">The concluded (distribution) license; NOASSERTION when no conclusion has a basis.</param>
/// <param name="Provenance">The basis of the concluded license, or null.</param>
/// <param name="Unresolved">
///     True when the nuspec names no license and no usable license URL (an unknown URL or no license information); the
///     caller reports it when the resolver was told not to.
/// </param>
/// <param name="CarriedConclusion">
///     True when the concluded license was carried from the conclusion that a project of the same build states in its own
///     decoration (decision D68), so that the caller marks the component with
///     <see cref="GenerationProperties.ConcludedSource"/>.
/// </param>
internal sealed record LicenseResolution(
    LicenseValue Declared,
    LicenseValue Concluded,
    LicenseProvenance? Provenance,
    bool Unresolved = false,
    bool CarriedConclusion = false);

/// <summary>
///     A license that the resolver could not resolve for a component of the graph; reported after the decoration, when
///     the final scope of the component is known (decision D50).
/// </summary>
/// <param name="ComponentKey">The key of the component in the model.</param>
/// <param name="PackageId">The package id, for the message.</param>
internal sealed record UnresolvedLicense(string ComponentKey, string PackageId);

/// <summary>
///     Resolves the license of a package from its nuspec (decisions D5 and D23): an expression or a
///     <c>licenses.nuget.org</c> URL is declared, a curated URL is concluded with its provenance, a license file
///     becomes a content-hashed <c>LicenseRef</c> with the actual text, and anything else is NOASSERTION.
/// </summary>
/// <remarks>
///     Never uses the network. One resolver serves one generation run: it adds the extracted license texts to the
///     model and the findings to the diagnostics. Not thread-safe.
/// </remarks>
/// <param name="model">The model that receives the extracted license texts.</param>
/// <param name="diagnostics">The diagnostics that receive SBM1104, SBM3004, SBM3005 and SBM3015.</param>
internal sealed class LicenseResolver(SbomModel model, DiagnosticList diagnostics)
{
    /// <summary>
    ///     The file name suffixes that a license URL may carry after the license identifier.
    /// </summary>
    private static readonly string[] UrlSuffixes = [".html", ".txt"];

    /// <summary>
    ///     The curated table of license URLs, by normalized URL (scheme, <c>www.</c> and a trailing slash,
    ///     <c>.html</c> or <c>.txt</c> removed).
    /// </summary>
    private static readonly Dictionary<string, string> UrlTable = new(StringComparer.OrdinalIgnoreCase)
    {
        ["opensource.org/licenses/mit"] = "MIT",
        ["opensource.org/license/mit"] = "MIT",
        ["opensource.org/licenses/apache-2.0"] = "Apache-2.0",
        ["opensource.org/license/apache-2.0"] = "Apache-2.0",
        ["apache.org/licenses/license-2.0"] = "Apache-2.0",
        ["opensource.org/licenses/bsd-2-clause"] = "BSD-2-Clause",
        ["opensource.org/license/bsd-2-clause"] = "BSD-2-Clause",
        ["opensource.org/licenses/bsd-3-clause"] = "BSD-3-Clause",
        ["opensource.org/license/bsd-3-clause"] = "BSD-3-Clause",
        ["opensource.org/licenses/isc"] = "ISC",
        ["opensource.org/licenses/mpl-2.0"] = "MPL-2.0",
        ["creativecommons.org/publicdomain/zero/1.0"] = "CC0-1.0",
        ["unlicense.org"] = "Unlicense",

        // The license URLs of the .NET Foundation repositories whose license file is the MIT license (the package
        // NETStandard.Library declares no other license than this URL)
        ["github.com/dotnet/standard/blob/master/license"] = "MIT",
        ["github.com/dotnet/runtime/blob/main/license"] = "MIT",
    };

    /// <summary>
    ///     Resolves the license of a package.
    /// </summary>
    /// <param name="nuspec">The nuspec of the package, or null when it is not available.</param>
    /// <param name="packageId">The package id, for the license reference and the messages.</param>
    /// <param name="readLicenseFile">Reads the text of a package-relative license file, or returns null.</param>
    /// <param name="concludeFromDeclared">True to copy the declared license to the concluded one (decision D23).</param>
    /// <param name="reportUnresolved">
    ///     True to report an unresolved license as the warning SBM3004 (the default). False when the caller reports it
    ///     after the decoration, as SBM3004 or SBM3045 by the final scope of the component (decision D50);
    ///     <see cref="LicenseResolution.Unresolved"/> then tells that it is unresolved.
    /// </param>
    /// <returns>The resolved licenses.</returns>
    public LicenseResolution Resolve(
        NuspecInfo? nuspec,
        string packageId,
        Func<string, string?> readLicenseFile,
        bool concludeFromDeclared,
        bool reportUnresolved = true)
    {
        var declared = LicenseValue.NoAssertion;
        var concluded = LicenseValue.NoAssertion;
        LicenseProvenance? provenance = null;
        var unresolved = false;

        if (nuspec is { LicenseType: "expression", License: { } expression })
        {
            if (LicenseValue.TryParse(expression, out var parsed, out _))
            {
                declared = parsed;
            }
            else
            {
                diagnostics.Add("SBM1104", packageId);
            }
        }
        else if (nuspec is { LicenseType: "file", License: { } file })
        {
            declared = ResolveFile(packageId, file, readLicenseFile);
        }
        else if (nuspec?.LicenseUrl is { } url)
        {
            (declared, concluded, provenance, unresolved) = ResolveUrl(packageId, url);
        }
        else if (nuspec != null)
        {
            unresolved = true;
        }

        if (unresolved && reportUnresolved)
        {
            diagnostics.Add("SBM3004", packageId);
        }

        if (!concluded.IsExpression && declared.IsExpression && concludeFromDeclared)
        {
            concluded = declared;
            provenance = LicenseProvenance.DeclaredCopy;
        }

        return new LicenseResolution(declared, concluded, provenance, unresolved);
    }

    /// <summary>
    ///     Resolves the license of a project of the same build from the entry that the caller gave it (decision D68).
    /// </summary>
    /// <param name="projectName">The name of the project, for the license reference and the messages.</param>
    /// <param name="entry">The entry of the project, or null when the caller stated no license for it.</param>
    /// <param name="version">The version of the component of the project, which the overrides of its decoration may match.</param>
    /// <param name="purl">The package URL of the component of the project, which the overrides of its decoration may match.</param>
    /// <returns>
    ///     The licenses: a license expression is declared and, as for the subject, concluded as first-party; a license
    ///     file is declared as a <c>LicenseRef-</c> and not concluded; anything else (no entry, an invalid expression, a
    ///     file that cannot be read) is NOASSERTION and unresolved, for the caller to report after the decoration
    ///     (decision D50). When the entry has decorations and one of them concludes the project, that conclusion replaces
    ///     the concluded license with the provenance of a decoration (see <see cref="CarryConclusion"/>).
    /// </returns>
    public LicenseResolution ResolveProject(string projectName, SbomProjectLicense? entry, string? version = null, string? purl = null)
    {
        var resolved = ResolveProjectDeclared(projectName, entry);

        // Only a project whose own license is resolved carries a conclusion: a project that states no license has none to conclude
        return entry == null || resolved.Unresolved || entry.Decorations.Count == 0
            ? resolved
            : CarryConclusion(resolved, projectName, version, purl, entry);
    }

    /// <summary>
    ///     Resolves the declared license of a project from the entry of the caller, and the concluded license that the
    ///     license itself gives (decision D68).
    /// </summary>
    /// <param name="projectName">The name of the project, for the license reference and the messages.</param>
    /// <param name="entry">The entry of the project, or null.</param>
    /// <returns>The licenses, see <see cref="ResolveProject"/>.</returns>
    private LicenseResolution ResolveProjectDeclared(string projectName, SbomProjectLicense? entry)
    {
        var unresolved = new LicenseResolution(LicenseValue.NoAssertion, LicenseValue.NoAssertion, null, true);
        if (entry == null)
        {
            return unresolved;
        }

        var expression = entry.License?.Trim();
        if (!string.IsNullOrEmpty(expression))
        {
            // A LicenseRef- needs license text, which only a license file gives
            if (!expression.Contains(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal) &&
                LicenseValue.TryParse(expression, out var parsed, out _) && parsed.IsExpression)
            {
                return new LicenseResolution(parsed, parsed, LicenseProvenance.FirstParty);
            }

            diagnostics.Add("SBM1104", projectName);
            return unresolved;
        }

        var file = entry.LicenseFile?.Trim();
        if (string.IsNullOrEmpty(file))
        {
            return unresolved;
        }

        var declared = ResolveFile(projectName, file, ReadProjectLicenseFile);
        return declared.IsExpression
            ? new LicenseResolution(declared, LicenseValue.NoAssertion, null)
            : unresolved;
    }

    /// <summary>
    ///     Applies the conclusion that a project states in its own decoration to the licenses that the project declares
    ///     (decision D68).
    /// </summary>
    /// <remarks>
    ///     The conclusion is the one that the SBOM of the project itself would hold: the last override of the decorations,
    ///     in order, that names the project and sets <c>concluded-license</c> (see
    ///     <see cref="DecorationEngine.FindConcluded"/>). It replaces the conclusion that the declared license gave (the
    ///     first-party conclusion of an expression), exactly as it does in the SBOM of the project, and has the provenance
    ///     <see cref="LicenseProvenance.Decoration"/>. A <c>LicenseRef-</c> in the conclusion needs license text in the
    ///     model: the text of the license file of the project is there already, and a component of the same decoration
    ///     can supply another; a reference without text, or whose text differs from the one that the model holds under the
    ///     same id, means that the conclusion is not carried, silently (the project keeps the conclusion that its declared
    ///     license gave, and the conformance finding about a missing conclusion shows it).
    /// </remarks>
    /// <param name="resolved">The licenses that the entry declares.</param>
    /// <param name="projectName">The name of the project.</param>
    /// <param name="version">The version of the project, or null.</param>
    /// <param name="purl">The package URL of the project, or null.</param>
    /// <param name="entry">The entry, which has decorations.</param>
    /// <returns>The licenses with the carried conclusion, or <paramref name="resolved"/> when none is carried.</returns>
    private LicenseResolution CarryConclusion(
        LicenseResolution resolved,
        string projectName,
        string? version,
        string? purl,
        SbomProjectLicense entry)
    {
        var data = entry.Decorations.Select(d => d.Data).ToList();
        if (DecorationEngine.FindConcluded(data, projectName, version, purl) is not { } concluded)
        {
            return resolved;
        }

        // NOASSERTION clears the conclusion, as it does in the SBOM of the project: nothing is carried
        if (concluded.Kind == LicenseValueKind.NoAssertion)
        {
            return resolved with { Concluded = LicenseValue.NoAssertion, Provenance = null };
        }

        // Every license reference of the conclusion needs a text that the consumer's SBOM can hold
        var texts = new List<ExtractedLicense>();
        foreach (var id in concluded.IsExpression ? concluded.Expression!.GetLicenseRefs().Distinct(StringComparer.Ordinal) : [])
        {
            var supplied = DecorationEngine.FindLicenseText(data, id);
            if (model.ExtractedLicenses.TryGetValue(id, out var present) && !string.IsNullOrWhiteSpace(present.Text))
            {
                if (supplied != null && !string.Equals(supplied, present.Text, StringComparison.Ordinal))
                {
                    return resolved;
                }
            }
            else if (supplied == null)
            {
                return resolved;
            }
            else
            {
                texts.Add(new ExtractedLicense { Id = id, Text = supplied });
            }
        }

        foreach (var text in texts)
        {
            model.ExtractedLicenses[text.Id] = text;
        }

        return resolved with { Concluded = concluded, Provenance = LicenseProvenance.Decoration, CarriedConclusion = true };
    }

    /// <summary>
    ///     Checks the project licenses of the caller before anything is generated (decision D68).
    /// </summary>
    /// <param name="projectLicenses">The entries; null means none.</param>
    /// <exception cref="ArgumentException">
    ///     Thrown for an entry that is null, has no name, has neither a license nor a license file or both, or has a
    ///     null decoration.
    /// </exception>
    public static void ValidateProjectLicenses(IReadOnlyList<SbomProjectLicense>? projectLicenses)
    {
        foreach (var entry in projectLicenses ?? [])
        {
            if (entry == null)
            {
                throw new ArgumentException("A project license is null.", nameof(projectLicenses));
            }

            if (string.IsNullOrWhiteSpace(entry.Name))
            {
                throw new ArgumentException("A project license has no name.", nameof(projectLicenses));
            }

            var hasExpression = !string.IsNullOrWhiteSpace(entry.License);
            var hasFile = !string.IsNullOrWhiteSpace(entry.LicenseFile);
            if (hasExpression == hasFile)
            {
                throw new ArgumentException(
                    $"The project license of '{entry.Name.Trim()}' must state exactly one of License and LicenseFile.",
                    nameof(projectLicenses));
            }

            if (entry.Decorations.Any(d => d == null))
            {
                throw new ArgumentException(
                    $"A decoration of the project license of '{entry.Name.Trim()}' is null.",
                    nameof(projectLicenses));
            }
        }
    }

    /// <summary>
    ///     Finds the entry of a project: the first entry whose name or alias is one of the names of the project, trying
    ///     the names in the order given (letter case is ignored).
    /// </summary>
    /// <param name="projectLicenses">The entries of the caller.</param>
    /// <param name="names">The names of the project, the most specific first.</param>
    /// <returns>The entry, or null when none names the project.</returns>
    public static SbomProjectLicense? FindProjectLicense(IReadOnlyList<SbomProjectLicense> projectLicenses, IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            var found = projectLicenses.FirstOrDefault(e =>
                string.Equals(e.Name.Trim(), name, StringComparison.OrdinalIgnoreCase) ||
                (e.Alias != null && string.Equals(e.Alias.Trim(), name, StringComparison.OrdinalIgnoreCase)));
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    ///     Reads the license file of a project: a file of at most four megabytes, as UTF-8 text with LF line endings.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The text, or null when the file is missing, cannot be read or is too large.</returns>
    private static string? ReadProjectLicenseFile(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return PayloadReader.ReadText(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Checks the reviewed license conclusions of the caller before anything is generated (decision D54).
    /// </summary>
    /// <param name="conclusions">The conclusions; null means none.</param>
    /// <exception cref="SbomException">
    ///     Thrown with one SBM3048 error per invalid conclusion: an entry that is null, without a package id, with a
    ///     version that is neither a NuGet version nor a NuGet version range (decision D55), without a license, with a
    ///     license that is not an SPDX expression or that names a <c>LicenseRef-</c>, with a declared license that is not
    ///     an SPDX expression, without a reason (one that is empty once its white space and control characters are
    ///     removed), that repeats the package id and version (range) of another entry, or whose version range overlaps
    ///     the range of another entry for the same package.
    /// </exception>
    public static void ValidateConclusions(IReadOnlyList<SbomLicenseConclusion>? conclusions)
    {
        var errors = new List<SbomDiagnostic>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var ranges = new List<(string Id, ReviewedVersionRange Range, string Name)>();
        foreach (var conclusion in conclusions ?? [])
        {
            if (conclusion == null)
            {
                errors.Add(InvalidConclusion("an entry is null"));
                continue;
            }

            var id = conclusion.PackageId?.Trim() ?? string.Empty;
            var name = id.Length == 0 ? "an entry without a package id" : id;
            var problem = FindConclusionProblem(conclusion, id);
            if (problem != null)
            {
                errors.Add(InvalidConclusion(name + ": " + problem));
            }
            else if (!seen.Add(ConclusionKey(conclusion)))
            {
                errors.Add(InvalidConclusion(name + ": the package id and version are listed twice"));
            }
            else if (ParseVersion(conclusion) is { IsExact: false } range)
            {
                // Two ranges of one package that share a version would make the winner depend on the order of the items
                var overlapping = ranges
                    .Where(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase) && r.Range.Overlaps(range))
                    .Select(r => r.Name)
                    .FirstOrDefault();
                if (overlapping != null)
                {
                    errors.Add(InvalidConclusion(
                        name + ": the version ranges " + conclusion.Version!.Trim() + " and " + overlapping + " overlap; " +
                        "a version needs one range (an exact version may sit inside a range and wins)"));
                }
                else
                {
                    ranges.Add((id, range, conclusion.Version!.Trim()));
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }
    }

    /// <summary>
    ///     Applies the reviewed license conclusions to the components of a finished model, before the decoration
    ///     (decisions D54 and D55).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="conclusions">The conclusions, already validated by <see cref="ValidateConclusions"/>.</param>
    /// <returns>
    ///     The warnings: SBM3046 for a conclusion whose version or version range no component of the package has (it is
    ///     not applied), SBM3047 for a conclusion whose package is not in the model and SBM3049 for a component whose
    ///     declared license is not the one that the conclusion names as reviewed (it is not applied to that component).
    /// </returns>
    /// <remarks>
    ///     A conclusion applies to every NuGet component of the package id (letter case ignored) except the subject. One
    ///     with a version applies to the components inside that version range, and a bare version is exactly that
    ///     version (see <see cref="ReviewedVersionRange"/>). For each component the one winning conclusion is selected
    ///     first, among the conclusions that match its package id and version: an exact version wins over a version
    ///     range, and that over a conclusion without a version. A more specific conclusion whose version does not match
    ///     the component is not a candidate, so the less specific one that matches applies (normal precedence). A
    ///     conclusion with a <see cref="SbomLicenseConclusion.Declared"/> license applies to a component only when the
    ///     declared license of the component, as the package metadata gave it before any decoration, is the same
    ///     expression; if the winner fails that guard nothing is applied to the component (SBM3049) and the component
    ///     never falls back to a less specific conclusion, because the review that the guard protects was the most
    ///     specific statement about this version. The comparison is on the canonical text of the parsed expressions, so
    ///     letter case of the identifiers and of the operators, white space and redundant parentheses do not matter,
    ///     and the order of the operands does (when in doubt the licenses are different, because a skipped review is a
    ///     visible warning and a wrongly applied one is not). The license, the provenance
    ///     <see cref="LicenseProvenance.Reviewed"/>, the reason and the reviewed declared license replace whatever the
    ///     engine concluded (a license URL table, a declared copy, a merged document), even when the license differs
    ///     from the declared one.
    /// </remarks>
    public static IReadOnlyList<SbomDiagnostic> ApplyConclusions(
        SbomModel model,
        IReadOnlyList<SbomLicenseConclusion> conclusions)
    {
        var warnings = new List<SbomDiagnostic>();
        if (conclusions.Count == 0)
        {
            return warnings;
        }

        var subject = model.Subject;
        var packages = model.Components.Values
            .Where(c => !ReferenceEquals(c, subject) && PackageUrl.TryParse(c.Purl, out var purl) &&
                        string.Equals(purl!.Type, "nuget", StringComparison.OrdinalIgnoreCase))
            .ToList();

        // No version first, then a version range, then an exact version (stable within one rank)
        var ordered = conclusions.OrderBy(Specificity).ToList();

        // Select the winning conclusion of every component before anything is applied: the last one that matches it, which
        // is the most specific. A guard that fails later never hands the component to a less specific conclusion.
        var winners = new Dictionary<Component, SbomLicenseConclusion>(ReferenceEqualityComparer.Instance);
        foreach (var conclusion in ordered)
        {
            foreach (var component in Matching(conclusion, packages))
            {
                winners[component] = conclusion;
            }
        }

        foreach (var conclusion in ordered)
        {
            var id = conclusion.PackageId.Trim();
            var named = packages.Where(c => string.Equals(c.Name, id, StringComparison.OrdinalIgnoreCase)).ToList();
            if (named.Count == 0)
            {
                warnings.Add(DiagnosticCatalog.Create(
                    "SBM3047",
                    id + " (a package that the dependency graph does not contain)",
                    null));
                continue;
            }

            // The components that the version, or the version range, covers
            var matched = Matching(conclusion, packages);
            if (matched.Count == 0)
            {
                var version = conclusion.Version?.Trim();
                var resolved = string.Join(", ", named.Select(c => c.Version ?? "no version").Distinct(StringComparer.Ordinal));
                warnings.Add(DiagnosticCatalog.Create(
                    "SBM3046",
                    ParseVersion(conclusion)!.IsBare
                        ? id + " " + version + " (the graph resolves " + resolved + ")"
                        : id + " " + version + " (the graph resolves " + resolved + ", outside the reviewed version range)",
                    null));
                continue;
            }

            var license = LicenseValue.Parse(conclusion.License.Trim());
            var reason = GenerationProperties.NormalizeLicenseReason(conclusion.Reason);
            var reviewedDeclared = ParseDeclared(conclusion);
            foreach (var component in matched)
            {
                // A more specific conclusion decides this component
                if (!ReferenceEquals(winners[component], conclusion))
                {
                    continue;
                }

                // A package whose declared license is not the reviewed one was not reviewed in its present form
                if (reviewedDeclared != null && !component.DeclaredLicense.Equals(reviewedDeclared))
                {
                    warnings.Add(DiagnosticCatalog.Create(
                        "SBM3049",
                        id + " " + component.Version + ": declared license changed since review: was " + reviewedDeclared +
                        ", now " + component.DeclaredLicense,
                        null));
                    continue;
                }

                component.ConcludedLicense = license;
                component.ConcludedProvenance = LicenseProvenance.Reviewed;
                component.Properties[GenerationProperties.LicenseReason] = reason;

                // The conclusion of the consumer replaces one that was carried from a sibling or a package of the release
                component.Properties.Remove(GenerationProperties.ConcludedSource);
                if (reviewedDeclared == null)
                {
                    component.Properties.Remove(GenerationProperties.LicenseReviewedDeclared);
                }
                else
                {
                    component.Properties[GenerationProperties.LicenseReviewedDeclared] = reviewedDeclared.ToString();
                }
            }
        }

        return warnings;
    }

    /// <summary>
    ///     Finds the components that a conclusion covers: those of its package id (letter case ignored) whose version is
    ///     inside its version or version range, or all of them when it names no version.
    /// </summary>
    /// <param name="conclusion">A valid conclusion.</param>
    /// <param name="packages">The NuGet components of the model, the subject excepted.</param>
    /// <returns>The covered components, possibly none.</returns>
    private static List<Component> Matching(SbomLicenseConclusion conclusion, List<Component> packages)
    {
        var id = conclusion.PackageId.Trim();
        var version = conclusion.Version?.Trim();
        var range = ParseVersion(conclusion);
        return
        [
            .. packages.Where(c => string.Equals(c.Name, id, StringComparison.OrdinalIgnoreCase) &&
                                   (range == null || range.Contains(c.Version) ||
                                    (range.IsBare && string.Equals(c.Version, version, StringComparison.OrdinalIgnoreCase)))),
        ];
    }

    /// <summary>
    ///     Reports the licenses that were left unresolved for the components of a finished (decorated) model: the warning
    ///     SBM3004 for a component that ships and the information SBM3045 for one that does not (decision D50).
    /// </summary>
    /// <param name="model">The model after the decoration, whose relationships carry the final scopes.</param>
    /// <param name="unresolved">The unresolved licenses that the engine recorded.</param>
    /// <returns>The diagnostics, ordered by code.</returns>
    /// <remarks>
    ///     A component ships when it is contained, or some depends-on relationship that points at it has the runtime
    ///     scope or none, or nothing points at it; it does not ship when every relationship that points at it has the
    ///     build or development scope.
    /// </remarks>
    public static IReadOnlyList<SbomDiagnostic> ReportUnresolved(SbomModel model, IEnumerable<UnresolvedLicense> unresolved) =>
        ReportUnresolved(model, unresolved, []);

    /// <summary>
    ///     Reports the licenses that were left unresolved, as <see cref="ReportUnresolved(SbomModel, IEnumerable{UnresolvedLicense})"/>
    ///     does, and tells where the license is stated: the warning SBM3004 names the decoration files in use, or says
    ///     that a decoration file is the place when there are none.
    /// </summary>
    /// <param name="model">The model after the decoration, whose relationships carry the final scopes.</param>
    /// <param name="unresolved">The unresolved licenses that the engine recorded.</param>
    /// <param name="decorationFiles">The names of the decoration files that were applied; may be empty.</param>
    /// <returns>The diagnostics, ordered by code.</returns>
    public static IReadOnlyList<SbomDiagnostic> ReportUnresolved(
        SbomModel model,
        IEnumerable<UnresolvedLicense> unresolved,
        IReadOnlyList<string> decorationFiles)
    {
        var list = new DiagnosticList();
        // Package ids are case-insensitive in NuGet, so the same id in another letter case is the same package
        var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in unresolved)
        {
            // A component that the decoration gave a license expression is resolved, and one that it removed is not reported
            if (!model.Components.TryGetValue(item.ComponentKey, out var component) ||
                component.DeclaredLicense.IsExpression ||
                component.ConcludedLicense.IsExpression)
            {
                continue;
            }

            var incoming = model.Relationships.Where(r => r.To == item.ComponentKey).ToList();
            var ships = incoming.Count == 0 ||
                        incoming.Any(r => r.Kind != RelationshipKind.DependsOn || r.Scope is null or DependencyScope.Runtime);
            var code = ships ? "SBM3004" : "SBM3045";

            // One finding per code and package id: the same package that the graph reaches twice (the versions of
            // several target frameworks, or an entry that a second detector repeats) is one finding, not two
            if (reported.Add(code + "|" + item.PackageId))
            {
                list.Add(code, item.PackageId);
            }
        }

        var hint = decorationFiles.Count == 0
            ? " State the license in a decoration file (SbomMarkDecorationFile, or --decoration)."
            : " State the license in an override of the decoration file in use: " + string.Join(", ", decorationFiles) + ".";
        return
        [
            .. list.ToList().Select(d => d.Code == "SBM3004"
                ? new SbomDiagnostic(d.Code, d.Severity, d.Message + hint, d.Location, d.Clause)
                : d),
        ];
    }

    /// <summary>
    ///     Creates the SBM3048 diagnostic of an invalid conclusion.
    /// </summary>
    /// <param name="detail">What is wrong, with the name of the conclusion.</param>
    /// <returns>The diagnostic.</returns>
    private static SbomDiagnostic InvalidConclusion(string detail) =>
        DiagnosticCatalog.Create(DiagnosticCatalog.InvalidLicenseConclusion, detail, null);

    /// <summary>
    ///     Finds what is wrong with one reviewed conclusion, other than a duplicate.
    /// </summary>
    /// <param name="conclusion">The conclusion.</param>
    /// <param name="id">The trimmed package id.</param>
    /// <returns>The problem, or null when the conclusion is valid.</returns>
    private static string? FindConclusionProblem(SbomLicenseConclusion conclusion, string id)
    {
        if (id.Length == 0)
        {
            return "the package id is missing";
        }

        var version = conclusion.Version?.Trim();
        if (!string.IsNullOrEmpty(version) && !ReviewedVersionRange.TryParse(version, out _, out var versionError))
        {
            return "'" + version + "' is not a package version or a NuGet version range" +
                   (versionError == null ? string.Empty : " (" + versionError + ")");
        }

        var license = conclusion.License?.Trim();
        if (string.IsNullOrEmpty(license))
        {
            return "the License is missing";
        }

        if (license.Contains(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal))
        {
            return "'" + license + "' names a LicenseRef-, which needs license text; state it in a decoration instead";
        }

        if (!LicenseValue.TryParse(license, out var value, out var error) || !value.IsExpression)
        {
            return "'" + license + "' is not an SPDX license expression" + (error == null ? string.Empty : " (" + error + ")");
        }

        // The declared license that was reviewed is checked like any expression; it may be a LicenseRef-, which is what
        // a package with a license file declares
        var declared = conclusion.Declared?.Trim();
        if (!string.IsNullOrEmpty(declared) &&
            (!LicenseValue.TryParse(declared, out var declaredValue, out var declaredError) || !declaredValue.IsExpression))
        {
            return "the Declared license '" + declared + "' is not an SPDX license expression" +
                   (declaredError == null ? string.Empty : " (" + declaredError + ")");
        }

        // A reason of nothing but white space and control characters is empty once it is on one line
        return string.IsNullOrEmpty(conclusion.Reason) ||
               GenerationProperties.NormalizeLicenseReason(conclusion.Reason).Length == 0
            ? "the Reason is missing"
            : null;
    }

    /// <summary>
    ///     Gets the identity of a conclusion for the duplicate check: the package id and the version range.
    /// </summary>
    /// <param name="conclusion">A valid conclusion.</param>
    /// <returns>The lower-case package id and the canonical version range, or none.</returns>
    private static string ConclusionKey(SbomLicenseConclusion conclusion) =>
        conclusion.PackageId.Trim().ToLowerInvariant() + "|" + (ParseVersion(conclusion)?.ToIdentityString() ?? string.Empty);

    /// <summary>
    ///     Parses the version of a conclusion.
    /// </summary>
    /// <param name="conclusion">A conclusion whose version is valid or empty.</param>
    /// <returns>The version range, or null for a conclusion without a version.</returns>
    private static ReviewedVersionRange? ParseVersion(SbomLicenseConclusion conclusion) =>
        ReviewedVersionRange.TryParse(conclusion.Version, out var range, out _) ? range : null;

    /// <summary>
    ///     Parses the reviewed declared license of a conclusion.
    /// </summary>
    /// <param name="conclusion">A conclusion whose declared license is valid or empty.</param>
    /// <returns>The declared license, or null for a conclusion without one.</returns>
    private static LicenseValue? ParseDeclared(SbomLicenseConclusion conclusion) =>
        string.IsNullOrWhiteSpace(conclusion.Declared) ? null : LicenseValue.Parse(conclusion.Declared.Trim());

    /// <summary>
    ///     Ranks a conclusion by how specific its version is, so that the more specific one is applied last and wins.
    /// </summary>
    /// <param name="conclusion">A valid conclusion.</param>
    /// <returns>0 without a version, 1 for a version range, 2 for one exact version.</returns>
    private static int Specificity(SbomLicenseConclusion conclusion)
    {
        var range = ParseVersion(conclusion);
        if (range == null)
        {
            return 0;
        }

        return range.IsExact ? 2 : 1;
    }

    /// <summary>
    ///     Creates the license reference id of a license file text.
    /// </summary>
    /// <param name="packageId">The package id.</param>
    /// <param name="text">The text with LF line endings.</param>
    /// <returns><c>LicenseRef-sbommark-{sanitized id}-{first 12 hex of the SHA-256 of the text}</c>.</returns>
    internal static string LicenseRefId(string packageId, string text)
    {
        var sanitized = new string(packageId.Select(c => char.IsLetterOrDigit(c) && c < 128 || c == '.' ? c : '-').ToArray());
        var hash = ContentHashes.ToHex(CryptographicOperations.HashData(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(text)));
        return string.Concat("LicenseRef-sbommark-", sanitized, "-", hash.AsSpan(0, 12));
    }

    /// <summary>
    ///     Resolves a license file.
    /// </summary>
    /// <param name="packageId">The package id.</param>
    /// <param name="file">The package-relative file path.</param>
    /// <param name="readLicenseFile">Reads the file text.</param>
    /// <returns>The declared license.</returns>
    private LicenseValue ResolveFile(string packageId, string file, Func<string, string?> readLicenseFile)
    {
        var text = readLicenseFile(file);
        if (text is null || text.Trim().Length == 0)
        {
            diagnostics.Add("SBM3015", packageId);
            return LicenseValue.NoAssertion;
        }

        var id = LicenseRefId(packageId, text);
        model.ExtractedLicenses[id] = new ExtractedLicense { Id = id, Name = "License of " + packageId, Text = text };
        return LicenseValue.Parse(id);
    }

    /// <summary>
    ///     Resolves the deprecated license URL.
    /// </summary>
    /// <param name="packageId">The package id.</param>
    /// <param name="url">The URL.</param>
    /// <returns>The declared and concluded licenses, the provenance, and whether the license is unresolved.</returns>
    private (LicenseValue Declared, LicenseValue Concluded, LicenseProvenance? Provenance, bool Unresolved) ResolveUrl(
        string packageId,
        string url)
    {
        var normalized = url.Trim();
        var scheme = normalized.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
        {
            normalized = normalized.Substring(scheme + 3);
        }

        if (normalized.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized.Substring(4);
        }

        // NuGet's own encoding of an author-declared expression is a declaration
        const string nugetPrefix = "licenses.nuget.org/";
        if (normalized.StartsWith(nugetPrefix, StringComparison.OrdinalIgnoreCase) &&
            LicenseValue.TryParse(Uri.UnescapeDataString(normalized.AsSpan(nugetPrefix.Length)), out var declared, out _) &&
            declared.IsExpression)
        {
            return (declared, LicenseValue.NoAssertion, null, false);
        }

        normalized = normalized.TrimEnd('/');
        var suffix = Array.Find(UrlSuffixes, s => normalized.EndsWith(s, StringComparison.OrdinalIgnoreCase));
        if (suffix != null)
        {
            normalized = normalized.Substring(0, normalized.Length - suffix.Length);
        }

        if (UrlTable.TryGetValue(normalized, out var identifier))
        {
            diagnostics.Add("SBM3005", packageId + " (" + url + ")");
            return (LicenseValue.NoAssertion, LicenseValue.Parse(identifier), LicenseProvenance.UrlTable, false);
        }

        return (LicenseValue.NoAssertion, LicenseValue.NoAssertion, null, true);
    }
}
