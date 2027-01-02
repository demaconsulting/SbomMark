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


using DemaConsulting.SbomMark.Conformance;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     Applies a validated decoration to a neutral model.
/// </summary>
/// <remarks>
///     <para>
///         The operations run in a fixed order: add the components, apply the <c>files</c> globs, apply the overrides,
///         add the relationships, record the waivers. The checks that can fail (a component that collides with an existing one, a
///         reference that resolves to nothing or to several components, an override license without text, a waiver that differs from the one the
///         component already records) run first and leave the model
///         untouched when they fail, so a rejected decoration changes nothing.
///     </para>
///     <para>
///         Every <c>purl:</c> reference (a relationship end, a waiver component) and every <c>match.purl</c> of an
///         override names a component by its full package URL, with the qualifiers and the subpath; only a reference
///         without both falls back to the identity, and only when exactly one component has it
///         (<see cref="PackageUrl.FindByPurl"/>). A component is never chosen because it comes first (issue 105).
///     </para>
///     <para>
///         The operation is idempotent: a component that a decoration added is recognized by the property
///         <see cref="IdProperty"/> and replaced in place, relationships are added only when absent, and a waiver that
///         the component already records in the same form is recorded again without change. The
///         provenance of a concluded license that a decoration sets is <see cref="LicenseProvenance.Decoration"/>
///         (decision D23). Stateless and thread-safe; the model is not.
///     </para>
/// </remarks>
internal static class DecorationEngine
{
    /// <summary>
    ///     The property that marks a component as added by the decoration component with that local id.
    /// </summary>
    public const string IdProperty = "sbommark:decorationId";

    /// <summary>
    ///     Applies a decoration to a model.
    /// </summary>
    /// <param name="model">The model; changed in place.</param>
    /// <param name="data">The validated decoration.</param>
    /// <param name="sourceName">The name of the decoration source, for diagnostics.</param>
    /// <param name="attributedPaths">Receives the payload paths that a <c>files</c> glob of a component or an override attributed, or null.</param>
    /// <param name="files">
    ///     The package or folder that <c>license-text-file</c> and <c>copyright-file</c> are read from, or null when
    ///     there is none (a component that uses them is SBM4012 then).
    /// </param>
    /// <param name="runTexts">
    ///     The <c>LicenseRef-</c> license texts that the components of the run took from files, by license identifier,
    ///     which several calls share so that two texts of one reference are found (a listed identifier has a text for
    ///     each component, so none is recorded for it); or null for the texts of this call only.
    /// </param>
    /// <param name="appliedWaivers">Receives the waivers of the decoration, resolved to components, or null.</param>
    /// <returns>The warnings: SBM4007 for unmatched overrides and SBM4008 for unmatched globs.</returns>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4005 for a reference that resolves to nothing, SBM4006 for a collision (the same full package URL
    ///     or local id) or for two texts of one <c>LicenseRef-</c> license, SBM4009 for a <c>purl:</c> reference or a
    ///     <c>match.purl</c> that several components match (the message names them) and for an override license that has no
    ///     text, SBM4011 for a hash file that cannot be read and SBM4012 for a license text or copyright file that cannot
    ///     be used; the model is unchanged then.
    /// </exception>
    public static IReadOnlyList<SbomDiagnostic> Apply(
        SbomModel model,
        DecorationData data,
        string sourceName,
        ISet<string>? attributedPaths = null,
        PackageTextFiles? files = null,
        IDictionary<string, string>? runTexts = null,
        ICollection<AppliedWaiver>? appliedWaivers = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(data);

        // Phase 1: plan and check, without touching the model
        var keys = data.Components.ToDictionary(c => c.Id, KeyOf, StringComparer.Ordinal);
        var errors = new List<SbomDiagnostic>();
        CheckCollisions(model, data, keys, sourceName, errors);
        CheckReferences(model, data, keys, sourceName, errors);
        CheckOverrides(model, data, keys, sourceName, errors);
        CheckWaivers(model, data, keys, sourceName, errors);
        CheckOverrideLicenses(model, data, sourceName, errors);
        var fileHashes = ComputeFileHashes(data, sourceName, errors);
        var fileTexts = ReadTextFiles(model, data, files, runTexts ?? new Dictionary<string, string>(StringComparer.Ordinal), sourceName, errors);
        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }

        // Phase 2: apply in the documented order
        var diagnostics = new DiagnosticList();
        foreach (var component in data.Components)
        {
            AddComponent(model, component, keys[component.Id], fileHashes.GetValueOrDefault(component.Id), fileTexts.GetValueOrDefault(component.Id));
        }

        foreach (var component in data.Components)
        {
            ApplyFiles(model, component, keys[component.Id], diagnostics, attributedPaths);
        }

        foreach (var decorationOverride in data.Overrides)
        {
            ApplyOverride(model, decorationOverride, diagnostics, attributedPaths);
        }

        foreach (var relationship in data.Relationships)
        {
            AddRelationship(model, data, relationship, keys);
        }

        // The waivers go last, so that one can name a component that this decoration added (issue 101). They are recorded
        // on the component and handed back as the waivers that the caller applied
        foreach (var waiver in data.Waivers)
        {
            var key = Resolve(model, data, keys, waiver.Component, out _)!;
            var record = new WaiverRecord(waiver.Rule, waiver.Reason, waiver.ReviewedBy, waiver.Until);
            WaiverEngine.Attach(model, key, record);
            appliedWaivers?.Add(new AppliedWaiver(key, record));
        }

        return diagnostics.ToList();
    }

    /// <summary>
    ///     Applies several decorations in order (decision D37).
    /// </summary>
    /// <param name="model">The model; changed in place.</param>
    /// <param name="decorations">The validated decorations with their source names, in the order of application.</param>
    /// <param name="attributedPaths">Receives the payload paths that a <c>files</c> glob of a component or an override attributed, or null.</param>
    /// <param name="files">The package or folder that the license text and copyright files are read from, or null.</param>
    /// <param name="appliedWaivers">Receives the waivers of the decorations, resolved to components, or null.</param>
    /// <returns>The warnings of every decoration.</returns>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4006 when two decorations declare the same local id, and otherwise as for
    ///     <see cref="Apply(SbomModel, DecorationData, string, ISet{string}, PackageTextFiles, IDictionary{string, string}, ICollection{AppliedWaiver})"/>.
    /// </exception>
    public static IReadOnlyList<SbomDiagnostic> ApplyAll(
        SbomModel model,
        IReadOnlyList<(DecorationData Data, string SourceName)> decorations,
        ISet<string>? attributedPaths = null,
        PackageTextFiles? files = null,
        ICollection<AppliedWaiver>? appliedWaivers = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(decorations);

        // The local ids are one namespace across the files of a run: a duplicate is an error, as it is within a file
        var errors = new List<SbomDiagnostic>();
        var declaredBy = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < decorations.Count; index++)
        {
            foreach (var id in decorations[index].Data.Components.Select(c => c.Id))
            {
                if (declaredBy.TryGetValue(id, out var first))
                {
                    errors.Add(DiagnosticCatalog.Create(
                        "SBM4006",
                        $"the component id '{id}' is declared by {decorations[first].SourceName} and by {decorations[index].SourceName}",
                        decorations[index].SourceName));
                }
                else
                {
                    declaredBy[id] = index;
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new SbomException(errors, null);
        }

        var diagnostics = new List<SbomDiagnostic>();
        var runTexts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (data, sourceName) in decorations)
        {
            diagnostics.AddRange(Apply(model, data, sourceName, attributedPaths, files, runTexts, appliedWaivers));
        }

        return diagnostics;
    }

    /// <summary>
    ///     Checks whether a decoration explicitly names a NuGet package, so that generation keeps the package in the
    ///     SBOM even when it leaves out build-only packages (decision D6).
    /// </summary>
    /// <remarks>
    ///     An override names a package by its purl, or by a name (and optional version) when it sets a scope; a
    ///     relationship names it by a <c>purl:</c> reference. An override that only changes a supplier or a license by
    ///     a name pattern does not keep a package, so a broad pattern cannot undo the exclusion. The purl is compared
    ///     by its identity (type, namespace, name and version) on purpose: generation has no model yet, the purl that
    ///     it constructs for the package cannot carry the qualifiers of the feed, and the comparison only keeps a
    ///     package and never attributes anything to it. The reference is then resolved by its full package URL like
    ///     every other reference, so a reference that names a package the model does not have, or several of them, is
    ///     reported as SBM4005 or SBM4009 (issue 105).
    /// </remarks>
    /// <param name="data">The decoration.</param>
    /// <param name="id">The NuGet package id.</param>
    /// <param name="version">The package version.</param>
    /// <returns>True when the decoration names the package.</returns>
    public static bool Names(DecorationData data, string id, string version)
    {
        ArgumentNullException.ThrowIfNull(data);
        var purl = "pkg:nuget/" + Uri.EscapeDataString(id) + "@" + Uri.EscapeDataString(version);
        return data.Overrides.Any(o => o.MatchPurl != null
                   ? PackageUrl.SameIdentity(purl, o.MatchPurl)
                   : o.Scope != null && Matches(o, id, version)) ||
               data.Relationships.SelectMany(r => new[] { r.From, r.To }).Any(r => r.Purl != null && PackageUrl.SameIdentity(purl, r.Purl));
    }

    /// <summary>
    ///     Computes the model key of a decoration component: the identity key of its purl, or <c>component:</c> with
    ///     the name and version (decision D27).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The key.</returns>
    private static string KeyOf(DecoratedComponent component)
    {
        if (component.Purl != null)
        {
            return PackageUrl.Parse(component.Purl).Key;
        }

        return component.Version == null ? "component:" + component.Name : $"component:{component.Name}@{component.Version}";
    }

    /// <summary>
    ///     Reports the components that collide with an existing element or with each other.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="keys">The planned keys by local id.</param>
    /// <param name="sourceName">The source name.</param>
    /// <param name="errors">The errors.</param>
    private static void CheckCollisions(
        SbomModel model,
        DecorationData data,
        Dictionary<string, string> keys,
        string sourceName,
        List<SbomDiagnostic> errors)
    {
        foreach (var duplicate in keys.GroupBy(k => k.Value, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add(DiagnosticCatalog.Create(
                "SBM4006",
                $"the components {string.Join(", ", duplicate.Select(d => d.Key))} have the same identity {duplicate.Key}",
                sourceName));
        }

        foreach (var id in data.Components.Select(c => c.Id))
        {
            var key = keys[id];
            var clash = model.Files.ContainsKey(key) ||
                        (model.Components.TryGetValue(key, out var existing) && !IsAddedBy(existing, id)) ||
                        model.Components.Values.Any(other =>
                            other.Key != key && !IsAddedBy(other, id) && HasPackageUrl(other, key));
            if (clash)
            {
                errors.Add(DiagnosticCatalog.Create(
                    "SBM4006",
                    $"the component '{id}' ({key}) collides with an element of the document",
                    sourceName));
            }
        }
    }

    /// <summary>
    ///     Reports the relationship references that resolve to nothing or to several components.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="keys">The planned keys by local id.</param>
    /// <param name="sourceName">The source name.</param>
    /// <param name="errors">The errors.</param>
    private static void CheckReferences(
        SbomModel model,
        DecorationData data,
        Dictionary<string, string> keys,
        string sourceName,
        List<SbomDiagnostic> errors)
    {
        foreach (var reference in data.Relationships.SelectMany(r => new[] { r.From, r.To }))
        {
            if (Resolve(model, data, keys, reference, out var candidates) == null)
            {
                errors.Add(ReferenceError(model, reference, candidates, sourceName));
            }
        }
    }

    /// <summary>
    ///     Reports the overrides whose <c>match.purl</c> several components match, so that none of them is chosen by
    ///     its position. An override that matches nothing is not an error (SBM4007, decision D51).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="keys">The planned keys by local id.</param>
    /// <param name="sourceName">The source name.</param>
    /// <param name="errors">The errors.</param>
    private static void CheckOverrides(
        SbomModel model,
        DecorationData data,
        Dictionary<string, string> keys,
        string sourceName,
        List<SbomDiagnostic> errors)
    {
        foreach (var purl in data.Overrides.Select(o => o.MatchPurl).Where(p => p != null).Distinct(StringComparer.Ordinal))
        {
            var (key, candidates) = PackageUrl.FindByPurl(PurlElements(model, data, keys), purl!);
            if (key == null && candidates.Count > 0)
            {
                errors.Add(DiagnosticCatalog.Create(
                    DiagnosticCatalog.InvalidDecorationValue,
                    "the override with match.purl " + PackageUrl.AmbiguousReference(purl!, candidates),
                    sourceName));
            }
        }
    }

    /// <summary>
    ///     Lists the elements that a <c>purl:</c> reference is resolved against: the components that the decoration adds,
    ///     with their planned keys, and the components of the model.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="keys">The planned keys by local id.</param>
    /// <returns>The keys and package URL texts; an element that occurs under one key twice counts once when resolved.</returns>
    private static IEnumerable<(string Key, string? Purl)> PurlElements(
        SbomModel model,
        DecorationData data,
        Dictionary<string, string> keys) =>
        data.Components.Select(c => (keys[c.Id], c.Purl)).Concat(model.Components.Values.Select(c => (c.Key, c.Purl)));

    /// <summary>
    ///     Creates the error for a reference that resolved to nothing or to several components.
    /// </summary>
    /// <param name="model">The model, which tells whether a document without a subject is the reason.</param>
    /// <param name="reference">The reference.</param>
    /// <param name="candidates">The package URLs that an ambiguous reference matches, else empty.</param>
    /// <param name="sourceName">The source name.</param>
    /// <returns>SBM4009 naming the candidates when the reference is ambiguous, else SBM4005.</returns>
    private static SbomDiagnostic ReferenceError(
        SbomModel model,
        DecorationRef reference,
        IReadOnlyList<string> candidates,
        string sourceName) =>
        candidates.Count > 0
            ? DiagnosticCatalog.Create(
                DiagnosticCatalog.InvalidDecorationValue,
                PackageUrl.AmbiguousReference(reference.ToString(), candidates),
                sourceName)
            : DiagnosticCatalog.Create("SBM4005", NoComponentText(model, reference), sourceName);

    /// <summary>
    ///     Reports the waivers that name no component, several components, or would record a rule twice for one
    ///     component: two references of the file that resolve to the same component, or a component of the document that
    ///     already records the waiver (another decoration of the run, or an SBOM that was loaded).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="keys">The planned keys by local id.</param>
    /// <param name="sourceName">The source name.</param>
    /// <param name="errors">The errors.</param>
    private static void CheckWaivers(
        SbomModel model,
        DecorationData data,
        Dictionary<string, string> keys,
        string sourceName,
        List<SbomDiagnostic> errors)
    {
        var seen = new HashSet<(string Key, string Rule)>();
        foreach (var waiver in data.Waivers)
        {
            var key = Resolve(model, data, keys, waiver.Component, out var candidates);
            if (key == null)
            {
                errors.Add(ReferenceError(model, waiver.Component, candidates, sourceName));
                continue;
            }
            var record = new WaiverRecord(waiver.Rule, waiver.Reason, waiver.ReviewedBy, waiver.Until);
            if (WaiverEngine.Conflicts(model, key, record) || !seen.Add((key, waiver.Rule)))
            {
                errors.Add(DiagnosticCatalog.Create(
                    "SBM4006",
                    $"{waiver.Rule} is already waived for '{waiver.Component}'",
                    sourceName));
            }
        }
    }

    /// <summary>
    ///     Reports the licenses of overrides that need a <c>LicenseRef-</c> text that the document does not have.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="sourceName">The source name.</param>
    /// <param name="errors">The errors.</param>
    private static void CheckOverrideLicenses(SbomModel model, DecorationData data, string sourceName, List<SbomDiagnostic> errors)
    {
        var known = new HashSet<string>(model.ExtractedLicenses.Keys, StringComparer.Ordinal);
        known.UnionWith(data.Components.Where(c => c.LicenseText != null || c.LicenseTextFile != null)
            .SelectMany(c => LicenseRefs(c.License).Concat(LicenseRefs(c.ConcludedLicense))));
        foreach (var missing in data.Overrides
                     .SelectMany(o => LicenseRefs(o.License).Concat(LicenseRefs(o.ConcludedLicense)))
                     .Where(id => !known.Contains(id))
                     .Distinct(StringComparer.Ordinal))
        {
            errors.Add(DiagnosticCatalog.Create(
                DiagnosticCatalog.InvalidDecorationValue,
                $"an override uses the license {missing}, whose text neither the document nor a decoration component supplies",
                sourceName));
        }
    }

    /// <summary>
    ///     Gets the local license references of a license value.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The references.</returns>
    private static IEnumerable<string> LicenseRefs(LicenseValue? value) =>
        value is { IsExpression: true } ? value.Expression!.GetLicenseRefs() : [];

    /// <summary>
    ///     Checks whether a component was added by the decoration component with a local id.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="id">The local id.</param>
    /// <returns>True when the marker names the id.</returns>
    private static bool IsAddedBy(Component component, string id) =>
        component.Properties.TryGetValue(IdProperty, out var marker) && string.Equals(marker, id, StringComparison.Ordinal);

    /// <summary>
    ///     Checks whether a component has a package URL with a full key.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="key">The key of a package URL: the canonical purl, with the qualifiers and the subpath.</param>
    /// <returns>True when the purl of the component parses and its full key equals the key.</returns>
    private static bool HasPackageUrl(Component component, string key) =>
        PackageUrl.TryParse(component.Purl, out var purl) && string.Equals(purl!.Key, key, StringComparison.Ordinal);

    /// <summary>
    ///     Creates the text of the SBM4005 error for a reference that matches no component.
    /// </summary>
    /// <param name="model">The model, which tells whether a document without a subject is the reason.</param>
    /// <param name="reference">The reference.</param>
    /// <returns>The text.</returns>
    private static string NoComponentText(SbomModel model, DecorationRef reference) =>
        reference.Subject && model.Subject == null
            ? "'subject' is used but the document has no subject"
            : $"'{reference}' matches no component of the document";

    /// <summary>
    ///     Resolves a reference to an element key.
    /// </summary>
    /// <remarks>
    ///     <c>subject</c> resolves to the subject and a local id to the component of this file. A <c>purl:</c> reference is
    ///     compared with the full package URL of the components of the document and of the components that the file adds,
    ///     and is refused when it leaves out qualifiers or a subpath that several components differ in (see
    ///     <see cref="PackageUrl.FindByPurl"/>): a relationship, an override or a waiver must not change a component
    ///     that it did not name, and no component is chosen by its position.
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="keys">The planned keys by local id.</param>
    /// <param name="reference">The reference.</param>
    /// <param name="candidates">Receives the package URLs of the components that an ambiguous reference matches, else empty.</param>
    /// <returns>The key, or null when the reference matches nothing or several components.</returns>
    private static string? Resolve(
        SbomModel model,
        DecorationData data,
        Dictionary<string, string> keys,
        DecorationRef reference,
        out IReadOnlyList<string> candidates)
    {
        candidates = [];
        if (reference.Subject)
        {
            return model.Subject?.Key;
        }

        if (reference.Id != null)
        {
            return keys.TryGetValue(reference.Id, out var planned) ? planned : null;
        }

        if (reference.Purl == null)
        {
            return null;
        }

        var (key, found) = PackageUrl.FindByPurl(PurlElements(model, data, keys), reference.Purl);
        candidates = found;
        return key;
    }

    /// <summary>
    ///     Computes the SHA-256 and SHA-512 of the file that each component names in <c>hashes.sha512-file</c>.
    /// </summary>
    /// <remarks>
    ///     The files are read here, when the decoration is applied, and only read: nothing is written and nothing is
    ///     added to the payload. A file that is missing, is a folder or cannot be read is SBM4011.
    /// </remarks>
    /// <param name="data">The decoration.</param>
    /// <param name="sourceName">The source name.</param>
    /// <param name="errors">The errors.</param>
    /// <returns>The hashes by local id of the component; only components that name a file have an entry.</returns>
    private static Dictionary<string, ContentHashes> ComputeFileHashes(DecorationData data, string sourceName, List<SbomDiagnostic> errors)
    {
        var result = new Dictionary<string, ContentHashes>(StringComparer.Ordinal);
        foreach (var component in data.Components.Where(c => c.HashFile != null))
        {
            var path = component.HashFile!;
            try
            {
                if (Directory.Exists(path))
                {
                    throw new IOException("the path is a folder");
                }

                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                result[component.Id] = ContentHashes.ComputeFileHashes(stream);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                errors.Add(DiagnosticCatalog.Create(
                    DiagnosticCatalog.HashFileUnreadable,
                    $"the file '{path}' that the component '{component.Id}' reads its hashes from (hashes.sha512-file) cannot be read: {ex.Message}",
                    sourceName));
            }
        }

        return result;
    }

    /// <summary>
    ///     The texts that a component takes from the files of the package.
    /// </summary>
    /// <param name="LicenseText">The license text, or null.</param>
    /// <param name="Copyright">The copyright, or null.</param>
    private sealed record FileTexts(string? LicenseText, string? Copyright);

    /// <summary>
    ///     Reads the license text and the copyright that components take from the files of the package
    ///     (<c>license-text-file</c>, <c>copyright-file</c>).
    /// </summary>
    /// <remarks>
    ///     The file must be a payload file of the model and is checked against its recorded SHA-256 (see
    ///     <see cref="PackageTextFiles"/>). Without a package (<paramref name="files"/> is null) every such component is
    ///     SBM4012. Two components of the run that take different texts for one <c>LicenseRef-</c> license are SBM4006;
    ///     for a listed identifier each component keeps its own text, so that is not an error (decision D84).
    /// </remarks>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="files">The package or folder, or null.</param>
    /// <param name="runTexts">The <c>LicenseRef-</c> license texts taken from files so far in the run, by identifier; receives this decoration's.</param>
    /// <param name="sourceName">The source name.</param>
    /// <param name="errors">The errors.</param>
    /// <returns>The texts by local id of the component; only components that name a file have an entry.</returns>
    private static Dictionary<string, FileTexts> ReadTextFiles(
        SbomModel model,
        DecorationData data,
        PackageTextFiles? files,
        IDictionary<string, string> runTexts,
        string sourceName,
        List<SbomDiagnostic> errors)
    {
        var result = new Dictionary<string, FileTexts>(StringComparer.Ordinal);
        foreach (var component in data.Components.Where(c => c.LicenseTextFile != null || c.CopyrightFile != null))
        {
            string? licenseText = null;
            string? copyright = null;
            if (component.LicenseTextFile != null &&
                TryRead(component, "license-text-file", component.LicenseTextFile, out var text))
            {
                licenseText = text;

                // One LicenseRef- names one text in both formats, so a second, different text for it is an error. The
                // text of a listed identifier belongs to the component that names it, so two components may give one
                // identifier different texts (decision D84)
                var id = component.LicenseTextId!;
                if (id.StartsWith(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal))
                {
                    if (runTexts.TryGetValue(id, out var other) && !string.Equals(other, text, StringComparison.Ordinal))
                    {
                        errors.Add(DiagnosticCatalog.Create(
                            "SBM4006",
                            $"the license {id} gets two different texts: the file '{component.LicenseTextFile}' of the component '{component.Id}' differs from the text that another component took from its file",
                            sourceName));
                    }
                    else
                    {
                        runTexts[id] = text;
                    }
                }
            }

            if (component.CopyrightFile != null &&
                TryRead(component, "copyright-file", component.CopyrightFile, out var fileText))
            {
                if (PackageTextFiles.TrySelectCopyright(fileText, component.CopyrightPattern, component.CopyrightLine, out var selected, out var problem))
                {
                    copyright = selected;
                }
                else
                {
                    errors.Add(DiagnosticCatalog.Create(
                        DiagnosticCatalog.TextFileUnusable,
                        $"the file '{component.CopyrightFile}' that the component '{component.Id}' takes its copyright from (copyright-file) cannot be used: {problem}",
                        sourceName));
                }
            }

            result[component.Id] = new FileTexts(licenseText, copyright);
        }

        return result;

        // Reads one file, reporting SBM4012 when it cannot be used
        bool TryRead(DecoratedComponent component, string key, string path, out string text)
        {
            string? problem;
            if (files == null)
            {
                text = string.Empty;
                problem = "the decoration is applied without a package, and the file is read from the package while the SBOM is generated";
            }
            else if (files.TryReadText(model, path, out text, out problem))
            {
                return true;
            }

            errors.Add(DiagnosticCatalog.Create(
                DiagnosticCatalog.TextFileUnusable,
                $"the file '{path}' that the component '{component.Id}' takes its {(key == "license-text-file" ? "license text" : "copyright")} from ({key}) cannot be used: {problem}",
                sourceName));
            return false;
        }
    }

    /// <summary>
    ///     Adds a component, or replaces the one that an earlier application added.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="source">The decoration component.</param>
    /// <param name="key">The planned key.</param>
    /// <param name="fileHashes">The hashes that were computed from <c>sha512-file</c>, or null.</param>
    /// <param name="fileTexts">The license text and copyright that were read from files of the package, or null.</param>
    private static void AddComponent(SbomModel model, DecoratedComponent source, string key, ContentHashes? fileHashes, FileTexts? fileTexts)
    {
        var component = new Component
        {
            Key = key,
            Kind = source.Kind,
            Name = source.Name,
            Version = source.Version,
            Supplier = ToParty(source.Supplier?.Party),
            Manufacturer = ToParty(source.Manufacturer),
            Purl = source.Purl,
            Cpe = source.Cpe,
            SourceRepository = source.Source,
            Homepage = source.Homepage,
            Description = source.Description,
            Copyright = fileTexts?.Copyright ?? source.Copyright,
            FileName = source.FileName,
            DeclaredLicense = source.License ?? LicenseValue.NoAssertion,
            DependencyCompleteness = ToCompleteness(source.DependenciesComplete) ?? Completeness.Unknown,
        };
        if (source.Originator != null)
        {
            component.Originators.Add(ToParty(source.Originator)!);
        }

        foreach (var hash in source.Hashes)
        {
            component.Hashes.Add(hash.Key, hash.Value);
        }

        // A file gives SHA-256 and SHA-512; its SHA-1 is not recorded for a component
        if (fileHashes != null)
        {
            component.Hashes.Add(HashAlgorithmId.Sha256, fileHashes[HashAlgorithmId.Sha256]!);
            component.Hashes.Add(HashAlgorithmId.Sha512, fileHashes[HashAlgorithmId.Sha512]!);
        }

        if (source.Download != null)
        {
            component.Distribution = new DistributionRef { Url = source.Download };
        }

        SetConcluded(component, source.ConcludedLicense);
        SetLinkage(component, source.Linkage);
        component.Properties[IdProperty] = source.Id;
        var replaced = model.Components.GetValueOrDefault(key);
        model.Components[key] = component;

        // The text of a license goes with the component that supplies it: the local license of license-text, or the
        // license of license-text-file, which may also be a listed SPDX identifier (decision D77). A local license
        // reference has one text in the document; the text of a listed identifier is the component's own, so it does
        // not reach the other components with that identifier (decision D84)
        var licenseText = source.LicenseText ?? fileTexts?.LicenseText;
        if (licenseText != null)
        {
            var id = source.LicenseTextId ?? LicenseRefs(source.License).Concat(LicenseRefs(source.ConcludedLicense)).First();
            if (id.StartsWith(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal))
            {
                if (!model.ExtractedLicenses.TryGetValue(id, out var extracted))
                {
                    extracted = new ExtractedLicense { Id = id };
                    model.ExtractedLicenses[id] = extracted;
                }

                extracted.Text = licenseText;
            }
            else
            {
                model.SetLicenseText(component, id, licenseText);
            }
        }

        // A component that an earlier application added is replaced: its old text goes unless another component has it
        if (replaced != null)
        {
            model.ReleaseLicenseText(replaced);
        }
    }

    /// <summary>
    ///     Sets the concluded license of a component with the provenance of a decoration (decision D23).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="value">The value, or null to leave the component as it is.</param>
    private static void SetConcluded(Component component, LicenseValue? value)
    {
        if (value == null)
        {
            return;
        }

        component.ConcludedLicense = value;
        component.ConcludedProvenance = value.Kind == LicenseValueKind.NoAssertion ? null : LicenseProvenance.Decoration;

        // The decoration replaces a reviewed conclusion (decisions D54 and D55), so the reason and the reviewed declared
        // license of that review go with it, and so does the marker of a conclusion that was carried from a sibling (D68)
        component.Properties.Remove(Generation.GenerationProperties.LicenseReason);
        component.Properties.Remove(Generation.GenerationProperties.LicenseReviewedDeclared);
        component.Properties.Remove(Generation.GenerationProperties.ConcludedSource);
    }

    /// <summary>
    ///     Sets or removes the linkage of a component with the basis <c>declared</c> (decision D36): a person states how
    ///     the component is linked, which outranks every inference; <c>none</c> removes the linkage and its basis. The
    ///     property is the single source of the SPDX link type of the edges that point at the component: a link type
    ///     that was loaded with an edge is not restored over it (see the SPDX writer).
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="linkage">The linkage, <c>none</c> to remove it, or null to leave the component as it is.</param>
    private static void SetLinkage(Component component, string? linkage)
    {
        if (linkage == null)
        {
            return;
        }

        if (linkage == "none")
        {
            component.Properties.Remove(Generation.GenerationProperties.Linkage);
            component.Properties.Remove(Generation.GenerationProperties.LinkageBasis);
            return;
        }

        component.Properties[Generation.GenerationProperties.Linkage] = linkage;
        component.Properties[Generation.GenerationProperties.LinkageBasis] = Generation.GenerationProperties.BasisDeclared;
    }

    /// <summary>
    ///     Converts a decoration party to a model party.
    /// </summary>
    /// <param name="party">The party, or null.</param>
    /// <returns>The model party, or null.</returns>
    private static Party? ToParty(DecorationParty? party) =>
        party == null
            ? null
            : new Party { Kind = party.Kind, Name = party.Name, Email = party.Email, Url = party.Url, Source = ValueSource.Decorated };

    /// <summary>
    ///     Converts a completeness statement.
    /// </summary>
    /// <param name="complete">True, false, or null for no statement.</param>
    /// <returns>The completeness, or null.</returns>
    private static Completeness? ToCompleteness(bool? complete)
    {
        if (complete == null)
        {
            return null;
        }

        return complete.Value ? Completeness.Complete : Completeness.Incomplete;
    }

    /// <summary>
    ///     Moves the files that match the globs of a component from the subject to the component.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The decoration component.</param>
    /// <param name="key">The component key.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <param name="attributedPaths">Receives the paths of the files that moved, or null.</param>
    private static void ApplyFiles(
        SbomModel model,
        DecoratedComponent component,
        string key,
        DiagnosticList diagnostics,
        ISet<string>? attributedPaths)
    {
        if (component.Files.Count == 0)
        {
            return;
        }

        var subject = model.Subject?.Key;
        if (subject != null && subject != key)
        {
            AddRelationship(model, new Relationship(subject, RelationshipKind.Contains, null, key));
        }

        foreach (var glob in component.Files)
        {
            MoveFiles(model, key, glob, component.Id, diagnostics, attributedPaths);
        }
    }

    /// <summary>
    ///     Moves the files that match a glob to a component: whatever contained them (the subject or another
    ///     component) no longer does.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="key">The key of the component that receives the files.</param>
    /// <param name="glob">The glob.</param>
    /// <param name="label">The text that names the source of the glob in SBM4008.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <param name="attributedPaths">Receives the paths of the files that moved, or null.</param>
    private static void MoveFiles(
        SbomModel model,
        string key,
        string glob,
        string label,
        DiagnosticList diagnostics,
        ISet<string>? attributedPaths)
    {
        var pattern = DecorationGlob.ToRegex(glob);
        var matches = model.Files.Values.Where(f => pattern.IsMatch(f.Path)).Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
        if (matches.Count == 0)
        {
            diagnostics.Add("SBM4008", $"{label}: {glob}");
            return;
        }

        model.Relationships.RemoveAll(r => r.Kind == RelationshipKind.Contains && r.From != key && matches.Contains(r.To));
        foreach (var file in matches.OrderBy(f => f, StringComparer.Ordinal))
        {
            AddRelationship(model, new Relationship(key, RelationshipKind.Contains, null, file));
            attributedPaths?.Add(model.Files[file].Path);
        }
    }

    /// <summary>
    ///     Applies one override to the component that its <c>match.purl</c> names, or to every component that its name
    ///     pattern matches.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="decorationOverride">The override.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <param name="attributedPaths">Receives the paths of the files that the override moved, or null.</param>
    private static void ApplyOverride(
        SbomModel model,
        DecorationOverride decorationOverride,
        DiagnosticList diagnostics,
        ISet<string>? attributedPaths)
    {
        var targets = FindTargets(model, decorationOverride);
        if (targets.Count == 0)
        {
            diagnostics.Add("SBM4007", decorationOverride.Describe());
            return;
        }

        foreach (var target in targets)
        {
            if (decorationOverride.Supplier != null)
            {
                target.Supplier = ToParty(decorationOverride.Supplier.Party);
            }

            target.Manufacturer = decorationOverride.Manufacturer != null ? ToParty(decorationOverride.Manufacturer) : target.Manufacturer;
            target.DeclaredLicense = decorationOverride.License ?? target.DeclaredLicense;
            SetConcluded(target, decorationOverride.ConcludedLicense);

            // A text that the component had for its old license does not belong to the new one (decision D84)
            model.DropStaleLicenseText(target);
            SetLinkage(target, decorationOverride.Linkage);
            target.SourceRepository = decorationOverride.Source ?? target.SourceRepository;
            target.Description = decorationOverride.Description ?? target.Description;
            target.DependencyCompleteness = ToCompleteness(decorationOverride.DependenciesComplete) ?? target.DependencyCompleteness;
            if (decorationOverride.Scope is { } scope)
            {
                Reclassify(model, target.Key, scope);
            }
        }

        // The files go to the first component that matches, the one that a name pattern names first (decision D48; a
        // purl names one component). This is the documented order of the pattern, not a purl resolution
        foreach (var glob in decorationOverride.Files)
        {
            MoveFiles(model, targets[0].Key, glob, decorationOverride.Describe(), diagnostics, attributedPaths);
        }
    }

    /// <summary>
    ///     Finds the components that an override applies to: the one component that <c>match.purl</c> names by its full
    ///     package URL (see <see cref="PackageUrl.FindByPurl"/>; none when it matches nothing, and none when it is
    ///     ambiguous, which the checks before the model is changed have already refused), or else every component
    ///     whose name matches the pattern and the optional exact version.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="decorationOverride">The override.</param>
    /// <returns>The targets.</returns>
    private static List<Component> FindTargets(SbomModel model, DecorationOverride decorationOverride)
    {
        if (decorationOverride.MatchPurl == null)
        {
            return [.. model.Components.Values.Where(c => Matches(decorationOverride, c.Name, c.Version))];
        }

        var (key, _) = PackageUrl.FindByPurl(model.Components.Values.Select(c => (c.Key, c.Purl)), decorationOverride.MatchPurl);
        return key == null ? [] : [model.Components[key]];
    }

    /// <summary>
    ///     Checks whether an override matches a component that is given by its name, version and package URL: by the
    ///     package URL when the override has one (the full package URL, or the identity when the override states no
    ///     qualifiers and no subpath; the one candidate cannot be ambiguous), else by the name pattern and the optional
    ///     exact version.
    /// </summary>
    /// <param name="decorationOverride">The override.</param>
    /// <param name="name">The name.</param>
    /// <param name="version">The version, or null.</param>
    /// <param name="purl">The package URL, or null.</param>
    /// <returns>True when it matches.</returns>
    private static bool Matches(DecorationOverride decorationOverride, string name, string? version, string? purl) =>
        decorationOverride.MatchPurl != null
            ? PackageUrl.FindByPurl([("candidate", purl)], decorationOverride.MatchPurl).Key != null
            : Matches(decorationOverride, name, version);

    /// <summary>
    ///     Checks whether the name match of an override matches a name and a version.
    /// </summary>
    /// <param name="decorationOverride">The override, matched by name.</param>
    /// <param name="name">The name.</param>
    /// <param name="version">The version, or null.</param>
    /// <returns>True when it matches.</returns>
    private static bool Matches(DecorationOverride decorationOverride, string name, string? version) =>
        DecorationGlob.ToRegex(decorationOverride.MatchName!).IsMatch(name) &&
        (decorationOverride.MatchVersion == null ||
         string.Equals(version, decorationOverride.MatchVersion, StringComparison.Ordinal));

    /// <summary>
    ///     Finds the concluded license that the overrides of some decorations state for one component, exactly as an
    ///     application of the decorations to a document that has the component would leave it (decision D68): the
    ///     decorations in order, the overrides of each in order, and the last override that matches the component and
    ///     sets <c>concluded-license</c> wins.
    /// </summary>
    /// <param name="decorations">The validated decorations, in the order of application.</param>
    /// <param name="name">The name of the component.</param>
    /// <param name="version">The version of the component, or null.</param>
    /// <param name="purl">The package URL of the component, or null.</param>
    /// <returns>The concluded license (possibly NOASSERTION, which clears a conclusion), or null when no override concludes it.</returns>
    public static LicenseValue? FindConcluded(IEnumerable<DecorationData> decorations, string name, string? version, string? purl)
    {
        LicenseValue? found = null;
        foreach (var decorationOverride in decorations.SelectMany(d => d.Overrides)
                     .Where(o => o.ConcludedLicense != null && Matches(o, name, version, purl)))
        {
            found = decorationOverride.ConcludedLicense;
        }

        return found;
    }

    /// <summary>
    ///     Finds the license text that a component of a decoration supplies for a license reference.
    /// </summary>
    /// <param name="decorations">The validated decorations.</param>
    /// <param name="id">The license reference id.</param>
    /// <returns>The text, or null when no component of the decorations supplies one for the reference.</returns>
    public static string? FindLicenseText(IEnumerable<DecorationData> decorations, string id) =>
        decorations.SelectMany(d => d.Components)
            .Where(c => c.LicenseText != null &&
                        LicenseRefs(c.License).Concat(LicenseRefs(c.ConcludedLicense)).Contains(id, StringComparer.Ordinal))
            .Select(c => c.LicenseText)
            .FirstOrDefault();

    /// <summary>
    ///     Changes the scope of every depends-on edge that points at a component; a component that nothing depends on
    ///     gets an edge from the subject with the scope.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="key">The component key.</param>
    /// <param name="scope">The new scope.</param>
    private static void Reclassify(SbomModel model, string key, DependencyScope scope)
    {
        var found = false;
        for (var i = 0; i < model.Relationships.Count; i++)
        {
            var relationship = model.Relationships[i];
            if (relationship.Kind == RelationshipKind.DependsOn && relationship.To == key)
            {
                model.Relationships[i] = relationship with { Scope = scope };
                found = true;
            }
        }

        var subject = model.Subject?.Key;
        if (!found && subject != null && subject != key)
        {
            AddRelationship(model, new Relationship(subject, RelationshipKind.DependsOn, scope, key));
        }
    }

    /// <summary>
    ///     Adds a decoration relationship.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="data">The decoration.</param>
    /// <param name="relationship">The decoration relationship.</param>
    /// <param name="keys">The planned keys by local id.</param>
    private static void AddRelationship(
        SbomModel model,
        DecorationData data,
        DecorationRelationship relationship,
        Dictionary<string, string> keys)
    {
        // The references were checked before the model was changed, so both resolve
        var from = Resolve(model, data, keys, relationship.From, out _)!;
        var to = Resolve(model, data, keys, relationship.To, out _)!;
        AddRelationship(model, new Relationship(from, relationship.Kind, relationship.Scope, to, relationship.Comment));
    }

    /// <summary>
    ///     Adds a relationship unless the model already has the same edge; the comment of an existing edge is
    ///     replaced.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="relationship">The relationship.</param>
    private static void AddRelationship(SbomModel model, Relationship relationship)
    {
        var index = model.Relationships.FindIndex(r =>
            r.From == relationship.From && r.Kind == relationship.Kind && r.Scope == relationship.Scope && r.To == relationship.To);
        if (index < 0)
        {
            model.Relationships.Add(relationship);
        }
        else if (relationship.Comment != null)
        {
            model.Relationships[index] = model.Relationships[index] with { Comment = relationship.Comment };
        }
    }
}
