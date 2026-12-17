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
using System.Text;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Merges the components and relationships of an SBOM that a dependency carries into the model of the run, beneath
///     the dependency (decision D32).
/// </summary>
/// <remarks>
///     <para>
///         The rules, each with its reason:
///     </para>
///     <list type="bullet">
///         <item><description>
///         <b>Build-only components are not merged</b> (decision D6): a component enters only when the root of the
///         referenced SBOM reaches it through contains edges and runtime depends-on edges. An edge that the SBOM marks
///         build or development (a CycloneDX component with scope <c>excluded</c>, an SPDX <c>BUILD_TOOL_OF</c>,
///         <c>DEV_TOOL_OF</c>, <c>DEV_DEPENDENCY_OF</c>, <c>TEST_DEPENDENCY_OF</c> or <c>TEST_TOOL_OF</c>) is not
///         followed, so everything that only such edges reach is left out. So is a package that the root depends on
///         directly and that the nuspec of the dependency lists with an include or exclude that leaves no compile,
///         runtime or native asset (decision D69; <c>exclude="Build,Analyzers"</c> alone is what NuGet writes on every
///         ordinary dependency and is no evidence). The SPDX 2.2 document of Microsoft.Sbom.Targets carries no mark
///         at all, so there a NuGet package that the root depends on directly and that the nuspec of the dependency
///         does not declare is build-only (a private asset does not flow to a consumer, decision D6), and so is everything
///         only that package reaches. The left-out components are counted and reported in information diagnostics, the
///         build-only ones apart from the ones that no edge of the SBOM reaches at all.
///         </description></item>
///         <item><description>
///         <b>Delivery</b> (decision D69): a component that the nuspec of the dependency lists, or that the model already
///         has, is declared (no label). A component that only the SBOM lists is kept, because nothing proves that it is
///         not delivered, and is labeled <c>sbommark:delivery=upstream-asserted</c>. The label is for an embedded SBOM
///         only, and is dropped on the final graph from a component that another detector also produced.
///         </description></item>
///         <item><description>
///         <b>Supplier from authors</b> (decision D69): a component of an embedded SBOM that states no supplier gets one
///         from its authors, normalized as a comma-and-space list (decision D66) and marked inferred; a supplier that the
///         SBOM states always wins, and none is invented when there is no author.
///         </description></item>
///         <item><description>
///         <b>Licenses</b> (decision D23): the declared license is copied, the concluded license never is; a copied
///         component has no concluded license. The one exception is the root of the SBOM of a package that the same
///         release publishes (decision D68, <see cref="MergeSettings.CarryRootConclusion"/>): the dependency itself takes
///         the concluded license and its provenance from the root, because the SBOM was written by the party that builds
///         the subject.
///         </description></item>
///         <item><description>
///         <b>Precedence</b> (decision D20): the data that the model already has wins, gaps are filled, and a different
///         concrete value is kept in the information SBM3027 and in the property <c>sbommark:conflict</c>. The SBOM is
///         authoritative only for a component that nothing else in the model describes. The first SBOM merged wins
///         against a later one, in node order.
///         </description></item>
///         <item><description>
///         <b>Identity</b>: components are unified by canonical package URL; a component without one by
///         <c>component:{name}@{version}</c>. Keys of the referenced document are never used.
///         </description></item>
///         <item><description>
///         <b>Provenance</b>: every component that the SBOM contributed to records the detector and the source SBOM.
///         </description></item>
///     </list>
///     <para>
///         File entries are not merged (they describe the payload of the dependency), the contents of a component that
///         the SBOM lists are not opened (the SBOM holds the closure already), and properties and extension data of the
///         source are not copied. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class EmbeddedSbomMerger
{
    /// <summary>
    ///     The separator of the entries of a multi-valued property.
    /// </summary>
    private const string EntrySeparator = "; ";

    /// <summary>
    ///     Merges an SBOM beneath the dependency that carried it.
    /// </summary>
    /// <param name="target">The model of the run, the diagnostics (SBM3025 and SBM3027) and the operation that adds an edge.</param>
    /// <param name="dependency">The component of the dependency, which is the root of the SBOM.</param>
    /// <param name="sbom">The SBOM, which describes the dependency.</param>
    /// <param name="evidence">What the nuspec of the dependency says about its dependencies, or null when unknown.</param>
    /// <param name="sourcePurl">The package URL of the dependency, without qualifiers, which names the source SBOM.</param>
    /// <returns>The counts of the left-out and the labeled components.</returns>
    public static MergeOutcome Merge(
        MergeTarget target,
        Component dependency,
        EmbeddedSbom sbom,
        DependencyEvidence? evidence,
        string sourcePurl) =>
        Merge(target, dependency, sbom, evidence, sourcePurl, MergeSettings.Embedded);

    /// <summary>
    ///     Merges an SBOM beneath a component that is its root, with the settings of the caller (decisions D32 and D38).
    /// </summary>
    /// <param name="target">The model of the run, the diagnostics (SBM3025 and SBM3027) and the operation that adds an edge.</param>
    /// <param name="dependency">The component of the root of the SBOM: a dependency, a part of the subject, or the subject.</param>
    /// <param name="sbom">The SBOM, which describes the root.</param>
    /// <param name="evidence">What the nuspec of the dependency says about its dependencies, or null when unknown.</param>
    /// <param name="sourcePurl">The label of the source: the package URL of the dependency, or the file name of an input SBOM.</param>
    /// <param name="settings">What differs between an embedded SBOM and an input SBOM.</param>
    /// <returns>The counts of the left-out and the labeled components.</returns>
    public static MergeOutcome Merge(
        MergeTarget target,
        Component dependency,
        EmbeddedSbom sbom,
        DependencyEvidence? evidence,
        string sourcePurl,
        MergeSettings settings)
    {
        var source = SourceEntry(sourcePurl, sbom);
        var referenced = sbom.Model;
        var keyOf = referenced.Components.Values.ToDictionary(c => c.Key, IdentityOf, StringComparer.Ordinal);
        keyOf[sbom.RootKey] = dependency.Key;

        // The root of an SBOM of the subject is the subject: the edges of the subject are then followed
        var subjectKey = settings.RootIsSubject ? null : target.Model.Subject?.Key;
        var outgoing = FollowedEdges(sbom, dependency, subjectKey, evidence, keyOf);
        var reached = Reach(sbom.RootKey, outgoing);
        var context = new Context(target, dependency, referenced, sourcePurl, settings, evidence);

        // The root is the dependency itself: the model's data wins and gaps are filled
        Enhance(context, dependency, referenced.Components[sbom.RootKey], settings.CopyRootHashes);
        if (settings.CarryRootConclusion)
        {
            CarryRootConclusion(context, dependency, referenced.Components[sbom.RootKey]);
        }

        AddProvenance(dependency, source, settings.DetectorName);

        var map = new Dictionary<string, string>(StringComparer.Ordinal) { [sbom.RootKey] = dependency.Key };
        foreach (var key in reached.Where(k => k != sbom.RootKey).OrderBy(k => keyOf[k], StringComparer.Ordinal))
        {
            var identity = keyOf[key];

            // The dependency listed again (Microsoft.Sbom.Targets lists the package among its own dependencies) is the
            // dependency, and the subject is the generated package: the SBOM cannot change either, and no edge reaches
            // the subject (see FollowedEdges)
            if (identity == dependency.Key ||
                (identity != subjectKey && MergeComponent(context, referenced.Components[key], identity, source)))
            {
                map[key] = identity;
            }
        }

        AddEdges(target, outgoing, keyOf, map, settings.InnerScope);

        // What the SBOM states about the package itself is recorded now and decided when the graph is final (decision D63)
        if (settings.CarryCompleteness && sbom.RootIsPackage)
        {
            RecordCompleteness(dependency, sbom, keyOf);
        }

        // The components that were left out, without the dependency itself: build-only when some edge of the SBOM
        // reaches them but no followed edge does, and unreached when no edge reaches them at all (decision D69)
        var anyReached = Reach(sbom.RootKey, AllEdges(referenced, keyOf, subjectKey));
        var others = referenced.Components.Keys.Where(k => keyOf[k] != dependency.Key && keyOf[k] != subjectKey).ToList();
        return new MergeOutcome(
            others.Count(k => !reached.Contains(k) && anyReached.Contains(k)),
            others.Count(k => !anyReached.Contains(k)),
            context.UpstreamAsserted);
    }

    /// <summary>
    ///     Gets the entry of the property <c>sbommark:sourceSbom</c> for an SBOM (decision D63): the source (the package
    ///     URL of the dependency, or the file name of an input SBOM), the format (<c>cyclonedx-1.6</c>), the path of the
    ///     document in the package and the stable identity of the document, separated by single spaces. No field holds a
    ///     time, so the entry does not change when the document is rebuilt with the same identity.
    /// </summary>
    /// <param name="source">The source label.</param>
    /// <param name="sbom">The SBOM.</param>
    /// <returns>The entry, on one line, without a space or a <c>; </c> inside a field.</returns>
    internal static string SourceEntry(string source, EmbeddedSbom sbom) =>
        string.Join(" ", new[] { source, sbom.Format, sbom.Path, sbom.Id }.Select(EscapeField));

    /// <summary>
    ///     Escapes a field of an entry of <c>sbommark:sourceSbom</c>: the percent sign, white space, controls and the
    ///     semicolon (which separates the entries) are written as percent-encoded UTF-8, one <c>%XX</c> for each byte of
    ///     the character, so that the entry splits on single spaces and <see cref="ParseSourceEntry"/> gives the field
    ///     back. Every other character, whatever its script, stays as it is.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <returns>The escaped field.</returns>
    private static string EscapeField(string field)
    {
        var text = new StringBuilder(field.Length);
        foreach (var rune in field.EnumerateRunes())
        {
            if (rune.Value is '%' or ';' || Rune.IsWhiteSpace(rune) || Rune.IsControl(rune))
            {
                foreach (var b in Encoding.UTF8.GetBytes(rune.ToString()))
                {
                    text.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
                }
            }
            else
            {
                text.Append(rune);
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Reads an entry of <c>sbommark:sourceSbom</c> back into its four fields: the source, the format, the path and the
    ///     identity of the document. The entry is split on single spaces and each field is percent-decoded as UTF-8, the
    ///     inverse of the writer (decision D63). A <c>%</c> that does not start a valid <c>%XX</c> stays as it is.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The fields; fewer than four when the entry has fewer (an entry that 0.1.0 wrote is a sentence).</returns>
    internal static string[] ParseSourceEntry(string entry) =>
        [.. entry.Split(' ').Select(UnescapeField)];

    /// <summary>
    ///     Decodes a field that <see cref="EscapeField"/> wrote.
    /// </summary>
    /// <param name="field">The escaped field.</param>
    /// <returns>The field.</returns>
    private static string UnescapeField(string field)
    {
        var bytes = new List<byte>(field.Length);
        var i = 0;
        while (i < field.Length)
        {
            if (field[i] == '%' && TryHexByte(field, i + 1, out var value))
            {
                bytes.Add(value);
                i += 3;
            }
            else
            {
                // A character that stayed as it is: both halves when it is a surrogate pair (above U+FFFF)
                var length = char.IsHighSurrogate(field[i]) && i + 1 < field.Length && char.IsLowSurrogate(field[i + 1]) ? 2 : 1;
                bytes.AddRange(Encoding.UTF8.GetBytes(field.Substring(i, length)));
                i += length;
            }
        }

        return Encoding.UTF8.GetString([.. bytes]);
    }

    /// <summary>
    ///     Reads two hexadecimal digits.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the first digit.</param>
    /// <param name="value">The byte.</param>
    /// <returns>True when both digits are there.</returns>
    private static bool TryHexByte(string text, int index, out byte value)
    {
        value = 0;
        return index + 1 < text.Length &&
               byte.TryParse(text.AsSpan(index, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    ///     Records the completeness statements that the SBOM makes about its root, the package that carried it, on the
    ///     component of the dependency, to be decided by <see cref="ApplyCarried"/> when the graph is final (decision D63).
    /// </summary>
    /// <remarks>
    ///     The statements are not applied here: a plugin, a later detector or a decoration can still add a dependency or a
    ///     contained component to the dependency, and a <c>complete</c> that the SBOM stated for its own list must not stay
    ///     on a graph that has grown. Only a statement that the SBOM makes (complete or incomplete) is recorded, never an
    ///     unknown. The first SBOM merged for a component wins.
    /// </remarks>
    /// <param name="dependency">The component of the dependency.</param>
    /// <param name="sbom">The SBOM, whose root is the dependency.</param>
    /// <param name="keyOf">The identity of each component of the SBOM by its key.</param>
    private static void RecordCompleteness(Component dependency, EmbeddedSbom sbom, Dictionary<string, string> keyOf)
    {
        var root = sbom.Model.Components[sbom.RootKey];
        if (dependency.Carried != null ||
            (root.DependencyCompleteness == Completeness.Unknown && root.ContentCompleteness == Completeness.Unknown))
        {
            return;
        }

        dependency.Carried = new CarriedCompleteness(
            root.DependencyCompleteness,
            SourceTargets(sbom, RelationshipKind.DependsOn, keyOf),
            root.ContentCompleteness,
            SourceTargets(sbom, RelationshipKind.Contains, keyOf));
    }

    /// <summary>
    ///     Decides the recorded completeness statements on the final graph and applies them (decision D63).
    /// </summary>
    /// <remarks>
    ///     Called once, after every step that can add an edge (the detectors, the plugins and the decorations). A statement
    ///     of the model, whatever it says, is kept and never downgraded (decision D20): a statement is applied only where
    ///     the model still says unknown, so a decoration that states the completeness of the dependency wins. A statement
    ///     of <c>incomplete</c> is applied as it is (a list that is not all there is stays so with more entries). A
    ///     statement of <c>complete</c> is applied only while the graph lists no dependency that the SBOM does not list
    ///     (the SBOM then says that its list is all there is, and the graph has added nothing to it); the same holds for
    ///     the contents with the components that the dependency contains. The files that the build attributed to the
    ///     dependency by their identical bytes are not a list of the contents: they are files of the dependency by hash,
    ///     and the statement of the SBOM about the assemblies stands beside them. The statement of the build about a
    ///     bundled project of its own (decision D67) is decided by the same function, on the same final graph, but its
    ///     list of the contents does include the files, because the files that the build attributed to the project are
    ///     what it says the project consists of; the decision then records the evidence source
    ///     (<see cref="GenerationProperties.CompletenessSource"/>) on the component.
    /// </remarks>
    /// <param name="model">The model with the final graph.</param>
    public static void ApplyCarried(SbomModel model)
    {
        // A component that another detector also produced is not asserted by the upstream SBOM alone: the restore graph,
        // a nuspec or an input SBOM is evidence of its own, whichever detector ran first (decision D69)
        foreach (var properties in model.Components.Values
                     .Select(c => c.Properties)
                     .Where(p => p.ContainsKey(GenerationProperties.Delivery) &&
                                 p.TryGetValue(GenerationProperties.Detector, out var detectors) &&
                                 detectors.Split(',').Any(d => d != GenerationProperties.EmbeddedSbomDetector)))
        {
            properties.Remove(GenerationProperties.Delivery);
        }

        foreach (var component in model.Components.Values.Where(c => c.Carried != null))
        {
            var carried = component.Carried!;
            component.Carried = null;
            var files = carried.CountsFiles ? model.Files : null;
            var dependencies = component.DependencyCompleteness;
            var contents = component.ContentCompleteness;
            component.DependencyCompleteness = Decided(
                dependencies,
                carried.Dependencies,
                () => TargetsOf(model.Relationships, component.Key, RelationshipKind.DependsOn, model.Components, null).IsSubsetOf(carried.ListedDependencies));
            component.ContentCompleteness = Decided(
                contents,
                carried.Contents,
                () => TargetsOf(model.Relationships, component.Key, RelationshipKind.Contains, model.Components, files).IsSubsetOf(carried.ListedContents));
            if (carried.FromBuild &&
                (component.DependencyCompleteness != dependencies || component.ContentCompleteness != contents))
            {
                component.Properties[GenerationProperties.CompletenessSource] = GenerationProperties.CompletenessFromBuild;
            }
        }
    }

    /// <summary>
    ///     Reports the components that only the SBOM of a dependency package lists and that were kept (SBM3050): the
    ///     components of the final model that still carry <c>sbommark:delivery=upstream-asserted</c>, counted for each
    ///     package whose SBOM listed them.
    /// </summary>
    /// <remarks>
    ///     The count is taken from the final model, after <see cref="ApplyCarried"/>, the other detectors and the
    ///     decorations, and not from what a single merge created: a component that another detector also produced, or
    ///     that a later merge found declared, has lost the label by then, and is not counted (decision D69). A component
    ///     is counted once, for the package of the first entry of its source SBOMs. The components are taken in key order,
    ///     so the report does not depend on the order of the detectors. Reads the model and writes the diagnostics only.
    /// </remarks>
    /// <param name="model">The model with the final graph, after <see cref="ApplyCarried"/>.</param>
    /// <param name="diagnostics">Receives one SBM3050 occurrence for each kept component.</param>
    public static void ReportUpstreamAsserted(SbomModel model, DiagnosticList diagnostics)
    {
        foreach (var package in model.Components.Values
                     .Where(c => c.Properties.TryGetValue(GenerationProperties.Delivery, out var delivery) &&
                                 delivery == GenerationProperties.DeliveryUpstreamAsserted)
                     .OrderBy(c => c.Key, StringComparer.Ordinal)
                     .Select(UpstreamPackageOf))
        {
            diagnostics.Add("SBM3050", null, 1, package);
        }
    }

    /// <summary>
    ///     Gets the package that the SBOM of a component belongs to: the name of the package URL of the first source
    ///     entry, or the entry itself when it is not a package URL.
    /// </summary>
    /// <param name="component">The component, which carries the source SBOM property or not.</param>
    /// <returns>The package, or null when the component names no source SBOM.</returns>
    private static string? UpstreamPackageOf(Component component)
    {
        var source = component.Properties.TryGetValue(GenerationProperties.SourceSbom, out var entries)
            ? entries.Split(["; "], StringSplitOptions.RemoveEmptyEntries).Select(e => ParseSourceEntry(e)[0]).FirstOrDefault()
            : null;
        return PackageUrl.TryParse(source, out var parsed) ? parsed!.Name : source;
    }

    /// <summary>
    ///     Decides the completeness of one relation of the dependency: a statement of the model stays, a statement of the
    ///     SBOM replaces an unknown when it is incomplete or when the final graph lists nothing that the SBOM does not.
    /// </summary>
    /// <param name="own">The completeness in the model.</param>
    /// <param name="stated">The completeness that the SBOM states.</param>
    /// <param name="graphAgrees">Checks that the final graph adds nothing to the list of the SBOM.</param>
    /// <returns>The completeness to keep.</returns>
    private static Completeness Decided(Completeness own, Completeness stated, Func<bool> graphAgrees) =>
        own == Completeness.Unknown && stated != Completeness.Unknown && (stated == Completeness.Incomplete || graphAgrees())
            ? stated
            : own;

    /// <summary>
    ///     Gets the components that a component of the model relates to.
    /// </summary>
    /// <param name="relationships">The relationships of the model.</param>
    /// <param name="from">The key of the component.</param>
    /// <param name="kind">The kind of the relationship.</param>
    /// <param name="components">The components of the model; a file or a dangling target is not one of them.</param>
    /// <param name="files">The files of the model, whose keys count as targets too, or null to leave the files out.</param>
    /// <returns>The keys of the targets.</returns>
    private static HashSet<string> TargetsOf(
        IEnumerable<Relationship> relationships,
        string from,
        RelationshipKind kind,
        IDictionary<string, Component> components,
        IDictionary<string, FileEntry>? files) =>
        relationships
            .Where(r => r.From == from && r.Kind == kind && (components.ContainsKey(r.To) || files?.ContainsKey(r.To) == true))
            .Select(r => r.To)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the identities of the components that the root of the SBOM relates to, whatever the scope of the edge:
    ///     what the SBOM states complete covers the build-only entries as well.
    /// </summary>
    /// <param name="sbom">The SBOM.</param>
    /// <param name="kind">The kind of the relationship.</param>
    /// <param name="keyOf">The identity of each component of the SBOM by its key.</param>
    /// <returns>The identities of the targets.</returns>
    private static HashSet<string> SourceTargets(EmbeddedSbom sbom, RelationshipKind kind, Dictionary<string, string> keyOf) =>
        sbom.Model.Relationships
            .Where(r => r.From == sbom.RootKey && r.Kind == kind && keyOf.ContainsKey(r.To))
            .Select(r => keyOf[r.To])
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    ///     Merges one component of the SBOM into the model: it enhances the component of the model that has the same
    ///     identity, or adds a new component.
    /// </summary>
    /// <param name="context">The context of the merge.</param>
    /// <param name="component">The component of the SBOM.</param>
    /// <param name="identity">The identity of the component.</param>
    /// <param name="source">The source of the SBOM, for the provenance.</param>
    /// <returns>True when the model has a component for it afterwards.</returns>
    private static bool MergeComponent(Context context, Component component, string identity, string source)
    {
        if (context.Model.Components.TryGetValue(identity, out var existing))
        {
            Enhance(context, existing, component, true);
            AddProvenance(existing, source, context.Settings.DetectorName);

            // The nuspec of this dependency lists a component that an earlier SBOM only asserted: it is declared now
            if (context.Settings.ClassifyDelivery && IsDeclared(context, component.Purl))
            {
                existing.Properties.Remove(GenerationProperties.Delivery);
            }

            return true;
        }

        if (Create(context, component, identity) is not { } created)
        {
            return false;
        }

        // Delivery (decision D69): the nuspec of the dependency lists the package (declared, the default, no label), or
        // only the SBOM does (upstream-asserted: kept, because nothing proves that it is not delivered)
        if (context.Settings.ClassifyDelivery && !IsDeclared(context, component.Purl))
        {
            created.Properties[GenerationProperties.Delivery] = GenerationProperties.DeliveryUpstreamAsserted;
            context.UpstreamAsserted++;
        }

        context.Model.Components[identity] = created;
        AddProvenance(created, source, context.Settings.DetectorName);
        return true;
    }

    /// <summary>
    ///     Checks whether the nuspec of the dependency lists a component as a NuGet package.
    /// </summary>
    /// <param name="context">The merge in progress.</param>
    /// <param name="purl">The package URL of the component, or null.</param>
    /// <returns>True when the nuspec is known and declares the package.</returns>
    private static bool IsDeclared(Context context, string? purl) =>
        context.Evidence is { } evidence &&
        PackageUrl.TryParse(purl, out var parsed) &&
        string.Equals(parsed!.Type, "nuget", StringComparison.Ordinal) &&
        evidence.DeclaredIds.Contains(parsed.Name);

    /// <summary>
    ///     Adds the edges that the SBOM brings, between the components that it contributed.
    /// </summary>
    /// <param name="target">Receives the edges.</param>
    /// <param name="outgoing">The followed edges of the SBOM by source key.</param>
    /// <param name="keyOf">The identity of each component of the SBOM by key.</param>
    /// <param name="map">The key in the model of each component of the SBOM that the model has.</param>
    /// <param name="innerScope">The scope of the dependency edges.</param>
    private static void AddEdges(
        MergeTarget target,
        Dictionary<string, List<Relationship>> outgoing,
        Dictionary<string, string> keyOf,
        Dictionary<string, string> map,
        DependencyScope innerScope)
    {
        foreach (var (from, edges) in outgoing.OrderBy(o => keyOf[o.Key], StringComparer.Ordinal))
        {
            if (!map.TryGetValue(from, out var fromKey))
            {
                continue;
            }

            foreach (var edge in edges.Where(e => map.TryGetValue(e.To, out var to) && to != fromKey))
            {
                DependencyScope? scope = edge.Kind == RelationshipKind.DependsOn ? innerScope : null;
                target.AddEdge(fromKey, edge.Kind, scope, map[edge.To]);
            }
        }
    }

    /// <summary>
    ///     Gets the identity of a component of the referenced SBOM: its canonical package URL key, else
    ///     <c>component:{name}@{version}</c>.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The identity.</returns>
    internal static string IdentityOf(Component component)
    {
        if (PackageUrl.TryParse(component.Purl, out var purl))
        {
            return purl!.Key;
        }

        var version = component.Version == null ? string.Empty : "@" + component.Version;
        return "component:" + component.Name + version;
    }

    /// <summary>
    ///     Selects the edges that carry a component to a consumer: contains edges and runtime depends-on edges between
    ///     components, without the edges that the nuspec evidence or the Microsoft SPDX rule marks build-only.
    /// </summary>
    /// <param name="sbom">The SBOM.</param>
    /// <param name="dependency">The dependency that carried it.</param>
    /// <param name="subjectKey">The key of the generated subject, which no followed edge touches, or null.</param>
    /// <param name="evidence">What the nuspec declares, or null when unknown.</param>
    /// <param name="keyOf">The identity of every component by its key in the SBOM.</param>
    /// <returns>The followed edges by source key.</returns>
    private static Dictionary<string, List<Relationship>> FollowedEdges(
        EmbeddedSbom sbom,
        Component dependency,
        string? subjectKey,
        DependencyEvidence? evidence,
        Dictionary<string, string> keyOf)
    {
        var referenced = sbom.Model;
        var outgoing = new Dictionary<string, List<Relationship>>(StringComparer.Ordinal);
        foreach (var relationship in referenced.Relationships)
        {
            // Files and dangling references are not components; a depends-on edge that is not runtime is build-only
            if (!referenced.Components.TryGetValue(relationship.From, out _) || !referenced.Components.TryGetValue(relationship.To, out var target) ||
                (relationship.Kind == RelationshipKind.DependsOn && relationship.Scope is { } scope && scope != DependencyScope.Runtime))
            {
                continue;
            }

            // The generated subject is not part of the dependency: an edge from or to it (a cycle back to the consumer)
            // is not followed, so nothing that only it reaches is merged either
            if (subjectKey != null && (keyOf[relationship.From] == subjectKey || keyOf[relationship.To] == subjectKey))
            {
                continue;
            }

            // A package that the root depends on directly, and whose assets do not flow to a consumer as run-time
            // assets (the nuspec of the dependency lists it with an include or exclude that leaves no compile, runtime
            // or native asset), is build-only, whatever kind of SBOM lists it (decision D69)
            if (evidence != null && relationship.From == sbom.RootKey && keyOf[relationship.To] != dependency.Key &&
                IsPackageIn(target, evidence.BuildOnlyIds))
            {
                continue;
            }

            // The SPDX 2.2 of Microsoft.Sbom.Targets marks nothing: a NuGet package that the root depends on, that the
            // dependency does not declare, is a private asset of its build. No other kind of SBOM is judged by what the
            // nuspec leaves out: its closure holds transitive packages that a nuspec never lists, and a component
            // without such evidence is kept and labeled upstream-asserted (decision D69)
            if (sbom.Kind == EmbeddedSbomKind.MicrosoftSpdx && relationship.From == sbom.RootKey &&
                evidence != null && keyOf[relationship.To] != dependency.Key &&
                IsUndeclaredPackage(target, evidence.DeclaredIds))
            {
                continue;
            }

            if (!outgoing.TryGetValue(relationship.From, out var list))
            {
                outgoing[relationship.From] = list = [];
            }

            list.Add(relationship);
        }

        return outgoing;
    }

    /// <summary>
    ///     Selects every edge between components of the SBOM, whatever its kind or scope, without the edges of the
    ///     generated subject: the edges by which anything of the SBOM is reached at all.
    /// </summary>
    /// <param name="referenced">The model of the SBOM.</param>
    /// <param name="keyOf">The identity of every component by its key in the SBOM.</param>
    /// <param name="subjectKey">The key of the generated subject, or null.</param>
    /// <returns>The edges by source key.</returns>
    private static Dictionary<string, List<Relationship>> AllEdges(
        SbomModel referenced,
        Dictionary<string, string> keyOf,
        string? subjectKey)
    {
        var outgoing = new Dictionary<string, List<Relationship>>(StringComparer.Ordinal);
        foreach (var relationship in referenced.Relationships.Where(r =>
                     referenced.Components.ContainsKey(r.From) && referenced.Components.ContainsKey(r.To) &&
                     (subjectKey == null || (keyOf[r.From] != subjectKey && keyOf[r.To] != subjectKey))))
        {
            if (!outgoing.TryGetValue(relationship.From, out var list))
            {
                outgoing[relationship.From] = list = [];
            }

            list.Add(relationship);
        }

        return outgoing;
    }

    /// <summary>
    ///     Checks whether a component is a NuGet package that the nuspec does not declare.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="declaredIds">The package ids that the nuspec declares.</param>
    /// <returns>True for a NuGet package that is not declared.</returns>
    private static bool IsUndeclaredPackage(Component component, ISet<string> declaredIds) =>
        PackageUrl.TryParse(component.Purl, out var purl) &&
        string.Equals(purl!.Type, "nuget", StringComparison.Ordinal) &&
        !declaredIds.Contains(purl.Name);

    /// <summary>
    ///     Checks whether a component is a NuGet package whose id is in a set.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="ids">The package ids.</param>
    /// <returns>True for a NuGet package of the set.</returns>
    private static bool IsPackageIn(Component component, ISet<string> ids) =>
        PackageUrl.TryParse(component.Purl, out var purl) &&
        string.Equals(purl!.Type, "nuget", StringComparison.Ordinal) &&
        ids.Contains(purl.Name);

    /// <summary>
    ///     Finds the keys that the root reaches over the followed edges; a visited set stops cycles.
    /// </summary>
    /// <param name="rootKey">The key of the root.</param>
    /// <param name="outgoing">The followed edges by source key.</param>
    /// <returns>The keys of the root and of everything that it reaches.</returns>
    private static HashSet<string> Reach(string rootKey, Dictionary<string, List<Relationship>> outgoing)
    {
        var reached = new HashSet<string>(StringComparer.Ordinal) { rootKey };
        var queue = new Queue<string>();
        queue.Enqueue(rootKey);
        while (queue.Count > 0)
        {
            if (!outgoing.TryGetValue(queue.Dequeue(), out var edges))
            {
                continue;
            }

            foreach (var edge in edges.Where(e => reached.Add(e.To)))
            {
                queue.Enqueue(edge.To);
            }
        }

        return reached;
    }

    /// <summary>
    ///     Creates the component of a referenced component that nothing else in the model describes: the data of the
    ///     SBOM is authoritative, except for the concluded license (decision D23).
    /// </summary>
    /// <param name="context">The merge in progress.</param>
    /// <param name="source">The referenced component.</param>
    /// <param name="identity">The identity of the component.</param>
    /// <returns>The component, or null when it has no name.</returns>
    private static Component? Create(Context context, Component source, string identity)
    {
        var purl = PackageUrl.TryParse(source.Purl, out var parsed) ? parsed : null;
        var name = GenerationEngine.Clean(source.Name) ?? purl?.Name;
        if (name == null)
        {
            context.Diagnostics.Add("SBM3025", context.Settings.DetectorName + ": a component of the SBOM of " +
                                               context.SourcePurl + " has no name and was skipped");
            return null;
        }

        var component = new Component
        {
            Key = identity,
            Kind = source.Kind,
            Group = source.Group,
            Name = name,
            Version = source.Version ?? purl?.Version,
            Purl = purl?.ToString(),
            Cpe = source.Cpe,
            Description = source.Description,
            Copyright = source.Copyright,
            NoticeText = source.NoticeText,
            FileName = source.FileName,
            SourceRepository = source.SourceRepository,
            Homepage = source.Homepage,
            Supplier = SupplierOf(context.Settings, source),
            Manufacturer = Clone(source.Manufacturer),

            // The completeness is the claim of the referenced SBOM; a missing claim is unknown (decision D20)
            DependencyCompleteness = source.DependencyCompleteness,
            ContentCompleteness = source.ContentCompleteness,
            DeclaredLicense = ImportLicense(context, source.DeclaredLicense, identity, true) ?? LicenseValue.NoAssertion,
        };
        component.Originators.AddRange(source.Originators.Select(Clone).OfType<Party>());
        component.Hashes.AddMissing(source.Hashes);
        component.Classification.Executable = source.Classification.Executable;
        component.Classification.Archive = source.Classification.Archive;
        component.Classification.Structured = source.Classification.Structured;
        if (source.Distribution != null)
        {
            component.Distribution = new DistributionRef { Url = source.Distribution.Url };
            component.Distribution.Hashes.AddMissing(source.Distribution.Hashes);
        }

        return component;
    }

    /// <summary>
    ///     Carries the concluded license of the root of the SBOM onto the component of the dependency, when the dependency
    ///     is a package of the same release (decision D68).
    /// </summary>
    /// <remarks>
    ///     The dependency is published by the same release as the subject, so the conclusion in its SBOM is that of the
    ///     party that also builds the subject, which the rule of decision D23 (never trust the conclusion of another party)
    ///     does not protect against. Only a gap is filled: a concluded license that the model has already (a license
    ///     copied from the declared one on request) is kept, and a <c>LicenseRef-</c> in the conclusion is carried only
    ///     together with a text that the model can hold, silently otherwise. The provenance is the one that the SBOM states
    ///     for the root, else <see cref="LicenseProvenance.Source"/>; the property
    ///     <see cref="GenerationProperties.ConcludedSource"/> marks the license as carried.
    /// </remarks>
    /// <param name="context">The merge in progress.</param>
    /// <param name="dependency">The component of the dependency.</param>
    /// <param name="root">The root of the SBOM.</param>
    private static void CarryRootConclusion(Context context, Component dependency, Component root)
    {
        // A reference is carried only with a text that the SBOM holds: a reference without one is a conclusion that
        // nobody can read
        if (dependency.ConcludedLicense.IsExpression || !root.ConcludedLicense.IsExpression ||
            root.ConcludedLicense.Expression!.GetLicenseRefs().Any(id =>
                !context.Referenced.ExtractedLicenses.TryGetValue(id, out var text) || string.IsNullOrWhiteSpace(text.Text)) ||
            ImportLicense(context, root.ConcludedLicense, dependency.Purl ?? dependency.Key, false) is not { } license)
        {
            return;
        }

        dependency.ConcludedLicense = license;
        dependency.ConcludedProvenance = root.ConcludedProvenance ?? LicenseProvenance.Source;
        dependency.Properties[GenerationProperties.ConcludedSource] = GenerationProperties.ConcludedFromEmbeddedSbom;
    }

    /// <summary>
    ///     Combines a referenced component into a component that the model already has: the model's data wins, gaps are
    ///     filled, and a different concrete value is reported and recorded (decisions D20 and D32). The concluded
    ///     license and the properties of the model are never touched, and neither is the completeness (the statements
    ///     about the dependency itself are recorded and decided on the final graph, see <see cref="ApplyCarried"/>).
    /// </summary>
    /// <param name="context">The merge in progress.</param>
    /// <param name="existing">The component of the model.</param>
    /// <param name="source">The referenced component.</param>
    /// <param name="copyHashes">True to copy the hashes and the distribution of the source.</param>
    private static void Enhance(Context context, Component existing, Component source, bool copyHashes)
    {
        var label = existing.Purl ?? existing.Key;
        var conflicts = new SortedSet<string>(StringComparer.Ordinal);
        existing.Description = Fill(existing.Description, source.Description, "description", label, context, conflicts);
        existing.Copyright = Fill(existing.Copyright, source.Copyright, "copyright", label, context, conflicts);
        existing.Homepage = Fill(existing.Homepage, source.Homepage, "homepage", label, context, conflicts);
        existing.SourceRepository = Fill(existing.SourceRepository, source.SourceRepository, "sourceRepository", label, context, conflicts);
        existing.Cpe ??= source.Cpe;
        existing.NoticeText ??= source.NoticeText;
        existing.FileName ??= source.FileName;

        // A supplier is named differently by every author, so a different one is no conflict (decision D40): only a gap
        // is filled. A supplier that the build only inferred from the authors of the nuspec gives way to the supplier
        // that the SBOM of the package states (decision D63); a supplier of the caller, of a decoration or of a
        // detector is never replaced
        if (GenerationEngine.Clean(source.Supplier?.Name) != null &&
            (existing.Supplier == null || StatedSupplierReplaces(context.Settings, existing.Supplier, source.Supplier!)))
        {
            existing.Supplier = CloneSupplier(source.Supplier, context.Settings);
        }
        else if (existing.Supplier == null && InferSupplier(context.Settings, source) is { } inferred)
        {
            // The SBOM names no supplier of the component but its authors: a gap that the build cannot fill otherwise
            existing.Supplier = inferred;
        }

        existing.Manufacturer ??= Clone(source.Manufacturer);
        if (existing.Originators.Count == 0)
        {
            existing.Originators.AddRange(source.Originators.Select(Clone).OfType<Party>());
        }

        if (ImportLicense(context, source.DeclaredLicense, label, true) is { IsExpression: true } license)
        {
            if (existing.DeclaredLicense.Kind == LicenseValueKind.NoAssertion)
            {
                existing.DeclaredLicense = license;
            }
            else if (existing.DeclaredLicense.IsExpression && !existing.DeclaredLicense.Equals(license))
            {
                Report(context, conflicts, label, "declaredLicense", existing.DeclaredLicense.ToString(), license.ToString());
            }
        }

        foreach (var (algorithm, value) in copyHashes ? source.Hashes : [])
        {
            if (existing.Hashes[algorithm] is not { } kept)
            {
                existing.Hashes.Add(algorithm, value);
            }
            else if (!string.Equals(kept, value, StringComparison.OrdinalIgnoreCase))
            {
                Report(context, conflicts, label, "hash " + algorithm.ToString().ToLowerInvariant(), kept, value);
            }
        }

        existing.Classification.Executable ??= source.Classification.Executable;
        existing.Classification.Archive ??= source.Classification.Archive;
        existing.Classification.Structured ??= source.Classification.Structured;
        if (copyHashes && existing.Distribution == null && source.Distribution != null)
        {
            existing.Distribution = new DistributionRef { Url = source.Distribution.Url };
            existing.Distribution.Hashes.AddMissing(source.Distribution.Hashes);
        }

        RecordConflicts(existing, conflicts);
    }

    /// <summary>
    ///     Keeps a value of the model, fills a gap from the SBOM, and reports a different concrete value.
    /// </summary>
    /// <param name="kept">The value of the model, or null.</param>
    /// <param name="offered">The value of the SBOM, or null.</param>
    /// <param name="fact">The name of the fact.</param>
    /// <param name="label">The component, for the report.</param>
    /// <param name="context">The merge in progress.</param>
    /// <param name="conflicts">Receives the conflict entry of a different value.</param>
    /// <returns>The value to keep.</returns>
    private static string? Fill(string? kept, string? offered, string fact, string label, Context context, SortedSet<string> conflicts)
    {
        var value = GenerationEngine.Clean(offered);
        if (value == null)
        {
            return kept;
        }

        if (GenerationEngine.Clean(kept) == null)
        {
            return value;
        }

        if (!string.Equals(kept!.Trim(), value, StringComparison.Ordinal))
        {
            Report(context, conflicts, label, fact, kept.Trim(), value);
        }

        return kept;
    }

    /// <summary>
    ///     Reports a value of the SBOM that differs from the value that the model keeps.
    /// </summary>
    /// <param name="context">The merge in progress.</param>
    /// <param name="conflicts">Receives the entry of the property.</param>
    /// <param name="label">The component.</param>
    /// <param name="fact">The name of the fact.</param>
    /// <param name="kept">The value that is kept.</param>
    /// <param name="offered">The value of the SBOM.</param>
    private static void Report(Context context, SortedSet<string> conflicts, string label, string fact, string kept, string offered)
    {
        conflicts.Add(fact + "=" + OneLine(offered));
        context.Diagnostics.Add(
            "SBM3027",
            label + ": " + fact + " '" + kept + "' is kept, '" + offered + "' of " + context.Settings.Describe(context.SourcePurl) + " differs");
    }

    /// <summary>
    ///     Records the conflicts of a merge in the property <c>sbommark:conflict</c>, with those of earlier merges.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="conflicts">The new entries.</param>
    private static void RecordConflicts(Component component, SortedSet<string> conflicts)
    {
        if (conflicts.Count > 0)
        {
            AddEntries(component, GenerationProperties.Conflict, conflicts);
        }
    }

    /// <summary>
    ///     Records the detector and the source SBOM on a component that the SBOM contributed to.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="source">The source entry.</param>
    /// <param name="detector">The name of the detector that merged the SBOM.</param>
    private static void AddProvenance(Component component, string source, string detector)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal) { detector };
        if (component.Properties.TryGetValue(GenerationProperties.Detector, out var recorded))
        {
            names.UnionWith(recorded.Split(','));
        }

        component.Properties[GenerationProperties.Detector] = string.Join(",", names);
        AddEntries(component, GenerationProperties.SourceSbom, [OneLine(source)]);
    }

    /// <summary>
    ///     Adds entries to a multi-valued property: the union with the entries that it holds, sorted.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="property">The property name.</param>
    /// <param name="entries">The entries to add.</param>
    private static void AddEntries(Component component, string property, IEnumerable<string> entries)
    {
        var all = new SortedSet<string>(entries, StringComparer.Ordinal);
        if (component.Properties.TryGetValue(property, out var recorded))
        {
            all.UnionWith(recorded.Split([EntrySeparator], StringSplitOptions.RemoveEmptyEntries));
        }

        component.Properties[property] = string.Join(EntrySeparator, all);
    }

    /// <summary>
    ///     Gets a license of a referenced component as a value that the model can hold: a license that refers to a
    ///     license text brings the text along, unless the model has a different text under the same id.
    /// </summary>
    /// <param name="context">The merge in progress.</param>
    /// <param name="license">The declared or concluded license of the referenced component.</param>
    /// <param name="label">The component, for the report.</param>
    /// <param name="report">True to report a license that cannot be copied as SBM3027; false to leave it out silently.</param>
    /// <returns>The license, or null when the source states none or it cannot be copied.</returns>
    private static LicenseValue? ImportLicense(Context context, LicenseValue license, string label, bool report)
    {
        if (!license.IsExpression)
        {
            return null;
        }

        var references = license.Expression!.GetLicenseRefs().Distinct(StringComparer.Ordinal).ToList();
        var texts = new List<ExtractedLicense>();
        foreach (var id in references)
        {
            if (!context.Referenced.ExtractedLicenses.TryGetValue(id, out var text) ||
                (context.Model.ExtractedLicenses.TryGetValue(id, out var present) &&
                 (present.Text != text.Text || present.Name != text.Name)))
            {
                if (report)
                {
                    context.Diagnostics.Add(
                        "SBM3027",
                        label + ": the declared license '" + license + "' of the " + context.Settings.KindText + " is not copied, its license text is missing or differs from the one that the SBOM already has");
                }

                return null;
            }

            texts.Add(text);
        }

        foreach (var text in texts)
        {
            var copy = new ExtractedLicense { Id = text.Id, Name = text.Name, Text = text.Text };
            copy.SeeAlso.AddRange(text.SeeAlso);
            context.Model.ExtractedLicenses.TryAdd(copy.Id, copy);
        }

        return license;
    }

    /// <summary>
    ///     Gets the supplier of a component that is new to the model: the supplier that the SBOM states, else the supplier
    ///     that its authors give (decision D69).
    /// </summary>
    /// <param name="settings">The settings of the merge.</param>
    /// <param name="source">The referenced component.</param>
    /// <returns>The supplier, or null.</returns>
    private static Party? SupplierOf(MergeSettings settings, Component source) =>
        InferSupplier(settings, source) ?? CloneSupplier(source.Supplier, settings);

    /// <summary>
    ///     Infers the supplier of a component from its authors (the CycloneDX 1.6 author objects, or the deprecated
    ///     author text), the way decision D11 infers it from the authors of a nuspec: the names are normalized as a
    ///     comma-and-space list (decision D66), the source is <see cref="ValueSource.Inferred"/>, and nothing is invented
    ///     when the SBOM names no author (decision D69).
    /// </summary>
    /// <param name="settings">The settings of the merge.</param>
    /// <param name="source">The referenced component.</param>
    /// <returns>The supplier; null when the settings do not infer it, the SBOM states a supplier, or no author has a name.</returns>
    private static Party? InferSupplier(MergeSettings settings, Component source)
    {
        if (!settings.InferSupplierFromAuthors || GenerationEngine.Clean(source.Supplier?.Name) != null)
        {
            return null;
        }

        // An author that is only an email address names nobody
        var names = source.Originators
            .Where(o => GenerationEngine.Clean(o.Name) != null && !IsBareEmail(o.Name))
            .Select(o => o.Name);
        return NuspecInfo.NormalizeAuthors(string.Join(",", names)) is { } authors
            ? new Party { Name = authors, Source = ValueSource.Inferred }
            : null;
    }

    /// <summary>
    ///     Checks whether a name is only an email address (one word with an at sign).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True for a bare email address.</returns>
    private static bool IsBareEmail(string name) =>
        name.Contains('@') && !name.Trim().Any(char.IsWhiteSpace);

    /// <summary>
    ///     Copies a party as a declared value.
    /// </summary>
    /// <param name="party">The party, or null.</param>
    /// <returns>The copy, or null.</returns>
    private static Party? Clone(Party? party) => party == null
        ? null
        : new Party { Kind = party.Kind, Name = party.Name, Email = party.Email, Url = party.Url, Source = ValueSource.Declared };

    /// <summary>
    ///     Copies the supplier of an SBOM into the model with the source that says where it came from (decision D63): the
    ///     source of the merge, except that a supplier that the SBOM itself marks as inferred stays inferred, because that
    ///     is what the SBOM states.
    /// </summary>
    /// <param name="supplier">The supplier of the SBOM, or null.</param>
    /// <param name="settings">The settings of the merge.</param>
    /// <returns>The copy, or null.</returns>
    private static Party? CloneSupplier(Party? supplier, MergeSettings settings)
    {
        var copy = Clone(supplier);
        if (copy != null)
        {
            copy.Source = supplier!.Source == ValueSource.Inferred ? ValueSource.Inferred : settings.SupplierSource;
        }

        return copy;
    }

    /// <summary>
    ///     Checks whether the supplier that an SBOM states replaces the supplier that the model has: only for an embedded
    ///     SBOM, only when the model's supplier is inferred, and only when the SBOM does not infer its own (decision D63).
    /// </summary>
    /// <param name="settings">The settings of the merge.</param>
    /// <param name="kept">The supplier of the model.</param>
    /// <param name="offered">The supplier of the SBOM.</param>
    /// <returns>True to replace the supplier of the model.</returns>
    private static bool StatedSupplierReplaces(MergeSettings settings, Party kept, Party offered) =>
        settings.SupplierSource == ValueSource.EmbeddedSbom &&
        kept.Source == ValueSource.Inferred &&
        offered.Source != ValueSource.Inferred;

    /// <summary>
    ///     Puts a value on one line, so that it can be written as a property value in both formats.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value with every line break replaced by a space.</returns>
    private static string OneLine(string value) => value.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');

    /// <summary>
    ///     The merge in progress.
    /// </summary>
    /// <param name="Target">The model of the run, its diagnostics and the operation that adds an edge.</param>
    /// <param name="Dependency">The dependency that carried the SBOM.</param>
    /// <param name="Referenced">The model of the SBOM.</param>
    /// <param name="SourcePurl">The package URL of the dependency, without qualifiers.</param>
    /// <param name="Settings">What differs between an embedded SBOM and an input SBOM.</param>
    /// <param name="Evidence">What the nuspec of the dependency says about its dependencies, or null when unknown.</param>
    private sealed record Context(
        MergeTarget Target,
        Component Dependency,
        SbomModel Referenced,
        string SourcePurl,
        MergeSettings Settings,
        DependencyEvidence? Evidence)
    {
        /// <summary>
        ///     Gets or sets the number of components that this merge created and labeled <c>upstream-asserted</c>.
        /// </summary>
        public int UpstreamAsserted { get; set; }

        /// <summary>
        ///     Gets the model of the run.
        /// </summary>
        public SbomModel Model => Target.Model;

        /// <summary>
        ///     Gets the diagnostics of the run.
        /// </summary>
        public DiagnosticList Diagnostics => Target.Diagnostics;
    }
}

/// <summary>
///     What the nuspec of a dependency says about the packages that its SBOM lists (decision D69).
/// </summary>
/// <param name="DeclaredIds">The package ids that the nuspec declares, in any dependency group, compared without regard to case.</param>
/// <param name="BuildOnlyIds">
///     The declared package ids whose assets do not flow to a consumer as run-time assets: the nuspec leaves none of the
///     compile, runtime or native assets (see <see cref="NuspecDependency.FlowsToConsumer"/>). A subset of
///     <paramref name="DeclaredIds"/>.
/// </param>
internal sealed record DependencyEvidence(ISet<string> DeclaredIds, ISet<string> BuildOnlyIds)
{
    /// <summary>
    ///     Reads the evidence of a nuspec.
    /// </summary>
    /// <param name="nuspec">The nuspec, or null when the package has none.</param>
    /// <returns>The evidence; null when there is no nuspec, because nothing is known then.</returns>
    public static DependencyEvidence? From(NuspecInfo? nuspec) =>
        nuspec == null
            ? null
            : new DependencyEvidence(
                nuspec.Dependencies.Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase),
                nuspec.Dependencies.Where(d => !d.FlowsToConsumer).Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase));
}

/// <summary>
///     What a merge left out and what it labeled (decision D69).
/// </summary>
/// <param name="BuildOnly">
///     The components that some edge of the SBOM reaches but no followed edge does: build or development components, and
///     those that the nuspec evidence cuts.
/// </param>
/// <param name="Unreached">The components that no edge of the SBOM reaches from its root, which are not merged.</param>
/// <param name="UpstreamAsserted">The components that were merged and labeled <c>upstream-asserted</c>.</param>
internal readonly record struct MergeOutcome(int BuildOnly, int Unreached, int UpstreamAsserted);

/// <summary>
///     Where a merge writes: the model of the run, the diagnostics that receive what the merge reports, and the operation
///     that adds a relationship to the model once. The detectors that run after the classification share it.
/// </summary>
/// <param name="Model">The model of the run.</param>
/// <param name="Diagnostics">The diagnostics of the run.</param>
/// <param name="AddEdge">Adds a relationship to the model once (from, kind, scope, to).</param>
internal sealed record MergeTarget(
    SbomModel Model,
    DiagnosticList Diagnostics,
    Action<string, RelationshipKind, DependencyScope?, string> AddEdge);

/// <summary>
///     What differs between the merge of an SBOM that a dependency carries and the merge of an SBOM that the caller names
///     (decisions D32 and D38).
/// </summary>
/// <param name="DetectorName">The detector that is recorded as the provenance.</param>
/// <param name="KindText">The kind of the SBOM in the messages: <c>embedded SBOM</c> or <c>input SBOM</c>.</param>
/// <param name="RootIsSubject">True when the root of the SBOM is the subject, so that the edges of the subject are followed.</param>
/// <param name="CopyRootHashes">True to copy the hashes and the distribution of the root into the component of the root.</param>
/// <param name="InnerScope">The scope of the dependency edges between the components that the SBOM brings.</param>
/// <param name="CarryCompleteness">
///     True to carry the completeness statements about the root onto the component of the root (decision D63).
/// </param>
/// <param name="SupplierSource">
///     The source that a supplier taken from the SBOM gets; <see cref="ValueSource.EmbeddedSbom"/> also lets a stated
///     supplier replace one that the build inferred (decision D63).
/// </param>
/// <param name="ClassifyDelivery">
///     True to label the components that only the SBOM lists <c>upstream-asserted</c> (decision D69); an input SBOM is
///     named by the caller and is not classified.
/// </param>
/// <param name="InferSupplierFromAuthors">
///     True to infer the supplier of a component that states none from its authors (decision D69).
/// </param>
/// <param name="CarryRootConclusion">
///     True to carry the concluded license of the root of the SBOM onto the component of the root when the component has
///     none (decision D68): set only for a package that the same release publishes.
/// </param>
internal sealed record MergeSettings(
    string DetectorName,
    string KindText,
    bool RootIsSubject,
    bool CopyRootHashes,
    DependencyScope InnerScope,
    bool CarryCompleteness = false,
    ValueSource SupplierSource = ValueSource.Declared,
    bool ClassifyDelivery = false,
    bool InferSupplierFromAuthors = false,
    bool CarryRootConclusion = false)
{
    /// <summary>
    ///     Gets the settings of an SBOM that a dependency package carries.
    /// </summary>
    public static MergeSettings Embedded { get; } =
        new(GenerationProperties.EmbeddedSbomDetector, "embedded SBOM", false, true, DependencyScope.Runtime, true, ValueSource.EmbeddedSbom, true, true);

    /// <summary>
    ///     Gets the settings of an SBOM that a package carries that the same release publishes: as
    ///     <see cref="Embedded"/>, and the concluded license of the root is carried (decision D68).
    /// </summary>
    public static MergeSettings EmbeddedPublished { get; } = Embedded with { CarryRootConclusion = true };

    /// <summary>
    ///     Describes the source of an SBOM in a message.
    /// </summary>
    /// <param name="source">The package URL of the dependency, or the file name of an input SBOM.</param>
    /// <returns>The text, for example <c>the embedded SBOM of 'pkg:nuget/A@1'</c>.</returns>
    public string Describe(string source) =>
        DetectorName == GenerationProperties.EmbeddedSbomDetector
            ? "the embedded SBOM of '" + source + "'"
            : "the " + KindText + " '" + source + "'";
}
