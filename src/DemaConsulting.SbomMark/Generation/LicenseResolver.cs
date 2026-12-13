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
internal sealed record LicenseResolution(LicenseValue Declared, LicenseValue Concluded, LicenseProvenance? Provenance, bool Unresolved = false);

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
    ///     Checks the reviewed license conclusions of the caller before anything is generated (decision D54).
    /// </summary>
    /// <param name="conclusions">The conclusions; null means none.</param>
    /// <exception cref="SbomException">
    ///     Thrown with one SBM3048 error per invalid conclusion: an entry that is null, without a package id, with a
    ///     version that is not a NuGet version, without a license, with a license that is not an SPDX expression or that
    ///     names a <c>LicenseRef-</c>, without a reason, or that repeats the package id and version of another entry.
    /// </exception>
    public static void ValidateConclusions(IReadOnlyList<SbomLicenseConclusion>? conclusions)
    {
        var errors = new List<SbomDiagnostic>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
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
        }

        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }
    }

    /// <summary>
    ///     Applies the reviewed license conclusions to the components of a finished model, before the decoration
    ///     (decision D54).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="conclusions">The conclusions, already validated by <see cref="ValidateConclusions"/>.</param>
    /// <returns>
    ///     The warnings: SBM3046 for a conclusion whose version no component of the package has (it is not applied) and
    ///     SBM3047 for a conclusion whose package is not in the model.
    /// </returns>
    /// <remarks>
    ///     A conclusion applies to every NuGet component of the package id (letter case ignored) except the subject; one
    ///     with a version applies to the components of that version only (compared as NuGet versions). A conclusion with
    ///     a version is applied after one without, so the specific one wins. The license, the provenance
    ///     <see cref="LicenseProvenance.Reviewed"/> and the reason replace whatever the engine concluded (a license URL
    ///     table, a declared copy, a merged document), even when the license differs from the declared one.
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

        foreach (var conclusion in conclusions.OrderBy(c => string.IsNullOrWhiteSpace(c.Version) ? 0 : 1))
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

            var version = conclusion.Version?.Trim();
            var matched = string.IsNullOrEmpty(version) ? named : named.Where(c => SameVersion(c.Version, version)).ToList();
            if (matched.Count == 0)
            {
                warnings.Add(DiagnosticCatalog.Create(
                    "SBM3046",
                    id + " " + version + " (the graph resolves " +
                    string.Join(", ", named.Select(c => c.Version ?? "no version").Distinct(StringComparer.Ordinal)) + ")",
                    null));
                continue;
            }

            var license = LicenseValue.Parse(conclusion.License.Trim());
            var reason = CollapseWhiteSpace(conclusion.Reason);
            foreach (var component in matched)
            {
                component.ConcludedLicense = license;
                component.ConcludedProvenance = LicenseProvenance.Reviewed;
                component.Properties[GenerationProperties.LicenseReason] = reason;
            }
        }

        return warnings;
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
        if (!string.IsNullOrEmpty(version) && !NuGetVersion.TryParse(version, out _))
        {
            return "'" + version + "' is not a package version";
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

        return string.IsNullOrWhiteSpace(conclusion.Reason) ? "the Reason is missing" : null;
    }

    /// <summary>
    ///     Gets the identity of a conclusion for the duplicate check: the package id and the version.
    /// </summary>
    /// <param name="conclusion">A valid conclusion.</param>
    /// <returns>The lower-case package id and the normalized version, or none.</returns>
    private static string ConclusionKey(SbomLicenseConclusion conclusion)
    {
        var version = conclusion.Version?.Trim();
        return conclusion.PackageId.Trim().ToLowerInvariant() + "|" +
               (string.IsNullOrEmpty(version) ? string.Empty : NuGetVersion.Normalize(version).ToLowerInvariant());
    }

    /// <summary>
    ///     Compares a component version with the version of a conclusion as NuGet versions.
    /// </summary>
    /// <param name="componentVersion">The version of the component, or null.</param>
    /// <param name="conclusionVersion">The version of the conclusion.</param>
    /// <returns>True when both name the same version.</returns>
    private static bool SameVersion(string? componentVersion, string conclusionVersion) =>
        NuGetVersion.TryParse(componentVersion, out var left) && NuGetVersion.TryParse(conclusionVersion, out var right)
            ? left.Equals(right)
            : string.Equals(componentVersion, conclusionVersion, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Replaces every run of white space (line breaks included) with one space and trims the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text on one line.</returns>
    private static string CollapseWhiteSpace(string text) =>
        string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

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
