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
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using DemaConsulting.SbomMark.Model;
using ModelComponent = DemaConsulting.SbomMark.Model.Component;
using ModelLifecyclePhase = DemaConsulting.SbomMark.Model.LifecyclePhase;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Reads CycloneDX 1.4, 1.5, 1.6 and 1.7 JSON into the neutral model.
/// </summary>
/// <remarks>
///     <para>
///         The document is deserialized into SbomMark's own CycloneDX JSON types (<see cref="CdxBom"/>, decision D29)
///         and mapped per the Formats design: the metadata component
///         is the subject, nested <c>file</c> components become files of their parent, other nested components are
///         contained by their parent, a dependency edge to a component that carries the <c>sbommark:containedBy</c>
///         hint of a container in an assembly composition reads as contains plus runtime depends-on (decision D14),
///         compositions give completeness (decision D20), licenses keep their acknowledgement and provenance, and the
///         BSI properties fill the BSI fields.
///     </para>
///     <para>
///         Data the model has no field for is counted per category in <see cref="SbomModel.UnmappedCounts"/> and
///         reported on save. Dangling references are dropped (SBM1101), duplicate <c>bom-ref</c> values are renamed
///         (SBM1102), invalid license expressions become NOASSERTION (SBM1104), and a licenses array that mixes license
///         objects with an expression, several expressions, or an entry with both is read (a component whole, a file
///         by its first license) and reported (SBM1107). Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CycloneDxReader
{
    /// <summary>
    ///     The acknowledgement of a concluded license.
    /// </summary>
    private const string Concluded = "concluded";

    /// <summary>
    ///     The unmapped-data category of a component-level <c>scope: excluded</c> that no relationship can carry.
    /// </summary>
    private const string ComponentScopeCategory = "component scope";

    /// <summary>
    ///     The read type description of the document, which refuses a null element in every array that the CycloneDX
    ///     types define (decision D73).
    /// </summary>
    private static readonly JsonTypeInfo<CdxBom> ReadType = ModeledArrays.ReadTypeInfo<CdxBom>(CycloneDxJsonContext.Default);

    /// <summary>
    ///     Reads a detected CycloneDX document.
    /// </summary>
    /// <param name="detected">The detected format (CycloneDX 1.4 to 1.7) and the JSON text. Must not be null.</param>
    /// <param name="diagnostics">The list that receives the load diagnostics. Must not be null.</param>
    /// <returns>The loaded model (not yet canonicalized).</returns>
    /// <exception cref="JsonException">
    ///     Thrown when the JSON does not match the CycloneDX JSON types (a value of the wrong kind, an enumerated value
    ///     outside the specification, or a null element in an array that the CycloneDX types define).
    /// </exception>
    /// <exception cref="FormatException">Thrown when the metadata timestamp is not a date and time.</exception>
    public static SbomModel Read(DetectedFormat detected, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var bom = JsonSerializer.Deserialize(detected.Json, ReadType) ?? throw new JsonException();
        var model = new SbomModel
        {
            Origin = ModelOrigin.Loaded,
            SourceFormat = detected.Format,
            SourceIdentity = new SourceIdentity { SerialNumber = bom.SerialNumber, CycloneDxVersion = bom.Version },
        };
        var is17 = detected.Format.Version == "1.7";
        var context = new ReadContext(model, diagnostics, is17);

        // The subject and its nested elements, then the top-level components
        var metadata = bom.Metadata;
        string? subjectKey = null;
        if (metadata?.Component is { } subject)
        {
            subjectKey = context.ReadTree(subject, null, null);
            model.DescribedKeys.Add(subjectKey);
        }

        foreach (var component in bom.Components ?? [])
        {
            context.ReadTree(component, null, subjectKey);
        }

        if (metadata != null)
        {
            ReadMetadata(metadata, model, subjectKey);
        }

        // The tool components keep only name, version and vendor; further tool data is reported
        KeepMetadata(metadata, model, is17);

        // Compositions first: the assembly compositions decide how dependency edges read
        foreach (var composition in bom.Compositions ?? [])
        {
            context.ReadComposition(composition);
        }

        foreach (var dependency in bom.Dependencies ?? [])
        {
            context.ReadDependency(dependency);
        }

        // Derived-from edges and relationship comments (decisions D59 and D60), before the scopes: an edge that reaches
        // a component also decides whether the component is still unreached
        context.Finish();

        // A component marked excluded that no relationship reaches still does not ship (decision D58)
        context.ApplyComponentScopes(subjectKey);

        CountUnmapped(bom, model);
        KeepDocument(bom, model, is17);
        KeepGraph(bom, model);
        return model;
    }

    /// <summary>
    ///     Reads the document metadata: timestamp, lifecycle, tools, creators, manufacture, supplier and context.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <param name="model">The model.</param>
    /// <param name="subjectKey">The subject key, or null.</param>
    private static void ReadMetadata(CdxMetadata metadata, SbomModel model, string? subjectKey)
    {
        var creation = model.Creation;
        model.Timestamp = metadata.Timestamp is { } timestamp ? FormatText.WholeSeconds(timestamp) : null;
        creation.Lifecycle = metadata.Lifecycles?.FirstOrDefault(l => l.Phase != null)?.Phase is { } phase
            ? MapPhase(phase)
            : null;

        // Tools: the legacy array (1.4) and the 1.5 and later components; tool services are unmapped
        var tools = metadata.Tools;
        creation.Tools.AddRange((tools?.LegacyTools ?? [])
            .Where(t => !string.IsNullOrEmpty(t.Name))
            .Select(t => new ToolInfo { Name = t.Name!, Version = t.Version, Vendor = t.Vendor }));
        creation.Tools.AddRange((tools?.Components ?? [])
            .Where(c => !string.IsNullOrEmpty(c.Name))
            .Select(c => new ToolInfo
            {
                Name = c.Name!,
                Version = c.Version,
                Vendor = c.Manufacturer?.Name ?? c.Supplier?.Name ?? c.Group,
            }));
        model.CountUnmapped("tool services", tools?.Services?.Count ?? 0);

        // The manufacturer is the SBOM creator organization; authors are persons
        if (ReadParty(metadata.Manufacturer, PartyKind.Organization) is { } manufacturer)
        {
            creation.Organizations.Add(manufacturer);
        }

        creation.Persons.AddRange((metadata.Authors ?? [])
            .Select(a => new Party { Kind = PartyKind.Person, Name = a.Name ?? a.Email ?? string.Empty, Email = a.Email })
            .Where(p => p.Name.Length > 0));

        // The deprecated manufacture is the subject's manufacturer; the metadata supplier fills a missing supplier
        if (subjectKey != null && model.Components.TryGetValue(subjectKey, out var subject))
        {
            subject.Manufacturer ??= ReadParty(metadata.Manufacture, PartyKind.Organization);
            subject.Supplier ??= ReadParty(metadata.Supplier, PartyKind.Organization);
        }

        // The generation context is the only metadata property the model carries
        foreach (var property in metadata.Properties ?? [])
        {
            if (property.Name == PropertyNames.GenerationContext)
            {
                creation.Context = property.Value;
            }
            else
            {
                model.CountUnmapped("metadata properties");
            }
        }

        model.CountUnmapped("metadata licenses", metadata.Licenses?.Count ?? 0);
    }

    /// <summary>
    ///     Counts the document-level data that the model has no field for.
    /// </summary>
    /// <param name="bom">The document.</param>
    /// <param name="model">The model.</param>
    private static void CountUnmapped(CdxBom bom, SbomModel model)
    {
        model.CountUnmapped("services", bom.Services?.Count ?? 0);
        model.CountUnmapped("vulnerabilities", bom.Vulnerabilities?.Count ?? 0);
        model.CountUnmapped("annotations", bom.Annotations?.Count ?? 0);
        model.CountUnmapped("formulation", bom.Formulation?.Count ?? 0);
        model.CountUnmapped("declarations", Present(bom.Declarations));
        model.CountUnmapped("definitions", Present(bom.Definitions));
        model.CountUnmapped(FormatText.Signature, Present(bom.Signature));
        model.CountUnmapped("document external references", bom.ExternalReferences?.Count ?? 0);
        model.CountUnmapped("document properties", bom.Properties?.Count ?? 0);
        model.CountUnmapped("citations", bom.Citations?.Count ?? 0);
    }

    /// <summary>
    ///     Reads an organizational entity as a party.
    /// </summary>
    /// <param name="entity">The entity, or null.</param>
    /// <param name="kind">The party kind.</param>
    /// <returns>The party, or null when there is no named entity.</returns>
    internal static Party? ReadParty(CdxOrganizationalEntity? entity, PartyKind kind)
    {
        var name = entity?.Name ?? entity?.Contact?.FirstOrDefault(c => c.Name != null)?.Name;
        if (entity == null || name is null || name.Trim().Length == 0)
        {
            return null;
        }

        return new Party
        {
            Kind = kind,
            Name = name,
            Url = entity.Url?.FirstOrDefault(u => !string.IsNullOrWhiteSpace(u)),
            Email = entity.Contact?.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.Email))?.Email,
        };
    }

    /// <summary>
    ///     Maps a CycloneDX lifecycle phase.
    /// </summary>
    /// <param name="phase">The CycloneDX phase.</param>
    /// <returns>The model phase.</returns>
    private static ModelLifecyclePhase MapPhase(string phase) => phase switch
    {
        "design" => ModelLifecyclePhase.Design,
        "pre-build" => ModelLifecyclePhase.PreBuild,
        "post-build" => ModelLifecyclePhase.PostBuild,
        "operations" => ModelLifecyclePhase.Operations,
        "discovery" => ModelLifecyclePhase.Discovery,
        "decommission" => ModelLifecyclePhase.Decommission,
        _ => ModelLifecyclePhase.Build,
    };

    /// <summary>
    ///     Counts a section that SbomMark only counts: present when it holds a value other than JSON null.
    /// </summary>
    /// <param name="section">The section as raw JSON, or null when absent.</param>
    /// <returns>1 when the section is present; otherwise 0.</returns>
    private static int Present(JsonElement? section) =>
        section is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } ? 1 : 0;

    /// <summary>
    ///     The external reference types that exist only in CycloneDX 1.7.
    /// </summary>
    private static readonly string[] ExternalReferenceTypes17 = ["patent", "patent-family", "patent-assertion", "citation"];

    /// <summary>
    ///     The component members that exist only in CycloneDX 1.7.
    /// </summary>
    private static readonly string[] ComponentMembers17 = ["isExternal", "patentAssertions", "versionRange"];

    /// <summary>
    ///     Counts data that exists only in CycloneDX 1.7 and cannot be written as 1.6 (decision D24).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="count">The number of occurrences.</param>
    private static void Count17(SbomModel model, int count)
    {
        model.CountUnmapped(FormatText.Cdx17Data, count);
        if (count > 0)
        {
            model.UnrestoredCategories.Add(FormatText.Cdx17Data);
        }
    }

    /// <summary>
    ///     Writes JSON elements as a compact JSON array.
    /// </summary>
    /// <param name="items">The elements.</param>
    /// <returns>The JSON array text.</returns>
    private static string ArrayOf(IEnumerable<JsonElement> items) => "[" + string.Join(",", items.Select(BagJson.Compact)) + "]";

    /// <summary>
    ///     Keeps a raw section in a bag unless it is absent or JSON null; CycloneDX 1.7 members that 1.6 lacks are
    ///     removed and counted.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="bag">The bag.</param>
    /// <param name="name">The member name.</param>
    /// <param name="json">The JSON text, or null when the section is absent.</param>
    /// <param name="is17">Whether the source is CycloneDX 1.7.</param>
    /// <param name="only17">The members that exist only in 1.7, removed from the object or from every array item.</param>
    private static void KeepJson(SbomModel model, ExtensionBag bag, string name, string? json, bool is17, params string[] only17)
    {
        if (json == null || json == "null")
        {
            return;
        }

        if (is17 && only17.Length > 0)
        {
            json = BagJson.Strip(json, only17, out var removed);
            Count17(model, removed);
        }

        bag.Set(name, json);
    }

    /// <summary>
    ///     Keeps the document-level data that the model has no field for in the document bag (decision D21).
    /// </summary>
    /// <param name="bom">The document.</param>
    /// <param name="model">The model.</param>
    /// <param name="is17">Whether the source is CycloneDX 1.7.</param>
    private static void KeepDocument(CdxBom bom, SbomModel model, bool is17)
    {
        var bag = model.Extensions ?? new ExtensionBag(FormatFamily.CycloneDx);
        KeepJson(model, bag, "services", bom.Services is { Count: > 0 } ? ArrayOf(bom.Services) : null, is17, "patentAssertions");
        KeepJson(model, bag, "vulnerabilities", bom.Vulnerabilities is { Count: > 0 } ? ArrayOf(bom.Vulnerabilities) : null, false);
        KeepJson(model, bag, "annotations", bom.Annotations is { Count: > 0 } ? ArrayOf(bom.Annotations) : null, false);
        KeepJson(model, bag, "declarations", bom.Declarations is { } declarations ? BagJson.Compact(declarations) : null, false);
        KeepJson(model, bag, "definitions", bom.Definitions is { } definitions ? BagJson.Compact(definitions) : null, is17, "patents");
        KeepJson(model, bag, FormatText.Signature, bom.Signature is { } signature ? BagJson.Compact(signature) : null, false);

        // CycloneDX 1.7 adds data to the formulation, and citations exist only there: both are reported, not kept
        if (is17)
        {
            Count17(model, (bom.Formulation?.Count ?? 0) + (bom.Citations?.Count ?? 0));
        }
        else
        {
            KeepJson(model, bag, "formulation", bom.Formulation is { Count: > 0 } ? ArrayOf(bom.Formulation) : null, false);
            KeepJson(model, bag, "citations", bom.Citations is { Count: > 0 } ? ArrayOf(bom.Citations) : null, false);
        }

        KeepReferences(model, bag, "externalReferences", bom.ExternalReferences, is17);
        if (bom.Properties is { Count: > 0 })
        {
            bag.Set("properties", BagJson.Serialize(bom.Properties, CycloneDxJsonContext.Default.ListCdxProperty));
        }

        foreach (var member in bom.Extensions ?? [])
        {
            KeepJson(model, bag, member.Key, BagJson.Compact(member.Value), false);
        }

        if (!bag.IsEmpty)
        {
            model.Extensions = bag;
        }
    }

    /// <summary>
    ///     Keeps external references in a bag; CycloneDX 1.7 references of 1.7-only types are counted, not kept, and
    ///     the 1.7-only <c>properties</c> of a reference is removed.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="bag">The bag.</param>
    /// <param name="name">The member name.</param>
    /// <param name="references">The references, or null.</param>
    /// <param name="is17">Whether the source is CycloneDX 1.7.</param>
    private static void KeepReferences(SbomModel model, ExtensionBag bag, string name, List<CdxExternalReference>? references, bool is17)
    {
        var kept = (references ?? []).Where(r => !is17 || !ExternalReferenceTypes17.Contains(r.Type)).ToList();
        Count17(model, (references?.Count ?? 0) - kept.Count);
        if (kept.Count > 0)
        {
            KeepJson(
                model,
                bag,
                name,
                BagJson.Serialize(kept, CycloneDxJsonContext.Default.ListCdxExternalReference),
                is17,
                "properties");
        }
    }

    /// <summary>
    ///     Keeps the metadata that the model has no field for in the document bag, and counts tool details that the
    ///     tool list cannot hold (decision D21).
    /// </summary>
    /// <param name="metadata">The metadata, or null.</param>
    /// <param name="model">The model.</param>
    /// <param name="is17">Whether the source is CycloneDX 1.7.</param>
    private static void KeepMetadata(CdxMetadata? metadata, SbomModel model, bool is17)
    {
        if (metadata == null)
        {
            return;
        }

        var bag = model.Extensions ?? new ExtensionBag(FormatFamily.CycloneDx);
        if (metadata.Licenses is { Count: > 0 })
        {
            KeepJson(
                model,
                bag,
                "metadata/licenses",
                BagJson.Serialize(metadata.Licenses, CycloneDxJsonContext.Default.ListCdxLicenseChoice),
                is17,
                "expressionDetails",
                "licensing");
        }

        // The metadata supplier fills the subject supplier or repeats it; the whole entity is kept for the writer
        if (metadata.Supplier != null)
        {
            bag.Set("metadata/supplier", BagJson.Serialize(metadata.Supplier, CycloneDxJsonContext.Default.CdxOrganizationalEntity));
        }

        var otherProperties = (metadata.Properties ?? []).Where(p => p.Name != PropertyNames.GenerationContext).ToList();
        if (otherProperties.Count > 0)
        {
            bag.Set("metadata/properties", BagJson.Serialize(otherProperties, CycloneDxJsonContext.Default.ListCdxProperty));
        }

        // The first lifecycle with a phase is read into the model; the others, and custom lifecycles, are kept
        var chosen = metadata.Lifecycles?.FirstOrDefault(l => l.Phase != null);
        var otherLifecycles = (metadata.Lifecycles ?? []).Where(l => !ReferenceEquals(l, chosen)).ToList();
        if (otherLifecycles.Count > 0)
        {
            bag.Set("metadata/lifecycles", BagJson.Serialize(otherLifecycles, CycloneDxJsonContext.Default.ListCdxLifecycle));
        }

        if (metadata.Tools?.Services is { Count: > 0 } toolServices)
        {
            KeepJson(model, bag, "metadata/tools/services", ArrayOf(toolServices), is17, "patentAssertions");
        }

        foreach (var member in metadata.Tools?.Extensions ?? [])
        {
            bag.Set("metadata/tools/" + member.Key, BagJson.Compact(member.Value));
        }

        foreach (var member in metadata.Extensions ?? [])
        {
            if (is17 && member.Key == "distributionConstraints")
            {
                Count17(model, 1);
            }
            else
            {
                bag.Set("metadata/" + member.Key, BagJson.Compact(member.Value));
            }
        }

        KeepToolComponents(metadata, model, bag);

        if (!bag.IsEmpty)
        {
            model.Extensions = bag;
        }
    }

    /// <summary>
    ///     Keeps the tool components of the metadata whole and reports the details of the legacy tools.
    /// </summary>
    /// <remarks>
    ///     The tool list keeps name, version and vendor; the tool components are restored for the tools that remain,
    ///     and only the details of the legacy tools of CycloneDX 1.4 are reported.
    /// </remarks>
    /// <param name="metadata">The metadata.</param>
    /// <param name="model">The model.</param>
    /// <param name="bag">The document bag.</param>
    private static void KeepToolComponents(CdxMetadata metadata, SbomModel model, ExtensionBag bag)
    {
        if (metadata.Tools?.Components is { Count: > 0 } toolComponents)
        {
            bag.Set("metadata/tools/components", BagJson.Serialize(toolComponents, CycloneDxJsonContext.Default.ListCdxComponent));
        }

        var toolDetails = (metadata.Tools?.LegacyTools ?? []).Count(t =>
            t.Hashes != null || t.ExternalReferences != null || t.Extensions != null);
        model.CountUnmapped("tool details", toolDetails);
        if (toolDetails > 0)
        {
            model.UnrestoredCategories.Add("tool details");
        }
    }

    /// <summary>
    ///     Keeps the parts of the compositions and dependency entries that the model has no field for.
    /// </summary>
    /// <param name="bom">The document.</param>
    /// <param name="model">The model.</param>
    private static void KeepGraph(CdxBom bom, SbomModel model)
    {
        var bag = model.Extensions ?? new ExtensionBag(FormatFamily.CycloneDx);

        // A composition about vulnerabilities, or with extra members, is restored without its assemblies and
        // dependencies, which the completeness statements of the model are rewritten from
        var compositions = (bom.Compositions ?? [])
            .Where(c => c.Vulnerabilities is { Count: > 0 } || c.Extensions is { Count: > 0 })
            .Select(c => new CdxComposition { Aggregate = c.Aggregate, Vulnerabilities = c.Vulnerabilities, Extensions = c.Extensions })
            .ToList();
        if (compositions.Count > 0)
        {
            bag.Set("compositions", BagJson.Serialize(compositions, CycloneDxJsonContext.Default.ListCdxComposition));
        }

        // A dependency entry with provided elements or extra members is restored under its reference
        var dependencies = (bom.Dependencies ?? [])
            .Where(d => d.Provides is { Count: > 0 } || d.Extensions is { Count: > 0 })
            .Select(d => new CdxDependency { Ref = d.Ref, Provides = d.Provides, Extensions = d.Extensions })
            .ToList();
        if (dependencies.Count > 0)
        {
            bag.Set("dependencies", BagJson.Serialize(dependencies, CycloneDxJsonContext.Default.ListCdxDependency));
        }

        if (!bag.IsEmpty)
        {
            model.Extensions = bag;
        }
    }
    /// <summary>
    ///     The state of one read: the model under construction, the key allocator and the read-through hints.
    /// </summary>
    private sealed class ReadContext
    {
        /// <summary>
        ///     The model under construction.
        /// </summary>
        private readonly SbomModel _model;

        /// <summary>
        ///     The diagnostics.
        /// </summary>
        private readonly DiagnosticList _diagnostics;

        /// <summary>
        ///     The key allocator.
        /// </summary>
        private readonly KeyAllocator _keys;

        /// <summary>
        ///     Whether the source is CycloneDX 1.7, whose 1.7-only data cannot be written as 1.6.
        /// </summary>
        private readonly bool _is17;

        /// <summary>
        ///     The containers that each component names in its <c>sbommark:containedBy</c> properties.
        /// </summary>
        private readonly Dictionary<string, HashSet<string>> _containedByHints = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The ancestors that each component names in its <c>sbommark:derivedFrom</c> properties (decision D59).
        /// </summary>
        private readonly Dictionary<string, HashSet<string>> _derivedFromHints = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The relationship comments that components name in their <c>sbommark:relationshipComments</c> properties
        ///     (source key, kind, target reference, comment), applied by <see cref="Finish"/> (decision D59).
        /// </summary>
        private readonly List<(string From, RelationshipKind Kind, string To, string Comment)> _pendingComments = [];

        /// <summary>
        ///     The dependency scope of each component, from its CycloneDX scope and scope property.
        /// </summary>
        private readonly Dictionary<string, DependencyScope> _scopes = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     The keys listed in assembly compositions.
        /// </summary>
        private readonly HashSet<string> _assemblies = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     Initializes a new instance of the <see cref="ReadContext"/> class.
        /// </summary>
        /// <param name="model">The model under construction.</param>
        /// <param name="diagnostics">The diagnostics.</param>
        /// <param name="is17">Whether the source is CycloneDX 1.7.</param>
        public ReadContext(SbomModel model, DiagnosticList diagnostics, bool is17)
        {
            _model = model;
            _is17 = is17;
            _diagnostics = diagnostics;
            _keys = new KeyAllocator(diagnostics, "#");
        }

        /// <summary>
        ///     Reads a component and its nested components.
        /// </summary>
        /// <param name="component">The CycloneDX component.</param>
        /// <param name="parentKey">The key of the nesting component, or null at top level.</param>
        /// <param name="subjectKey">The subject key, which contains top-level files; or null.</param>
        /// <returns>The key of the element.</returns>
        public string ReadTree(CdxComponent component, string? parentKey, string? subjectKey)
        {
            var fallback = (component.Type == "file" ? "file:" : "component:") +
                           component.Name + (component.Version == null ? string.Empty : "@" + component.Version);
            var key = _keys.Allocate(component.BomRef, fallback);

            // Files belong to their nesting component, or to the subject at top level
            var container = parentKey ?? subjectKey;
            if (component.Type == "file")
            {
                ReadFile(component, key);
                if (container != null)
                {
                    _model.Relationships.Add(new Relationship(container, RelationshipKind.Contains, null, key));
                }

                // Elements nested in a file belong to the file's container
                foreach (var nested in component.Components ?? [])
                {
                    ReadTree(nested, container, null);
                }

                return key;
            }

            ReadComponent(component, key);
            if (parentKey != null)
            {
                _model.Relationships.Add(new Relationship(parentKey, RelationshipKind.Contains, null, key));
            }

            foreach (var nested in component.Components ?? [])
            {
                ReadTree(nested, key, null);
            }

            return key;
        }

        /// <summary>
        ///     Reads a composition into completeness statements.
        /// </summary>
        /// <param name="composition">The composition.</param>
        public void ReadComposition(CdxComposition composition)
        {
            var completeness = composition.Aggregate switch
            {
                "complete" => Completeness.Complete,
                null or "unknown" or "not_specified" => Completeness.Unknown,
                _ => Completeness.Incomplete,
            };

            foreach (var key in Resolve(composition.Assemblies))
            {
                _assemblies.Add(key);
                if (_model.Components.TryGetValue(key, out var component))
                {
                    component.ContentCompleteness = completeness;
                }
            }

            foreach (var component in Resolve(composition.Dependencies)
                         .Select(key => _model.Components.TryGetValue(key, out var found) ? found : null)
                         .OfType<Component>())
            {
                component.DependencyCompleteness = completeness;
            }

            _model.CountUnmapped("vulnerability compositions", composition.Vulnerabilities?.Count ?? 0);
        }

        /// <summary>
        ///     Reads one dependency entry into contains and depends-on relationships.
        /// </summary>
        /// <param name="dependency">The dependency entry.</param>
        public void ReadDependency(CdxDependency dependency)
        {
            if (!TryResolve(dependency.Ref, out var from))
            {
                return;
            }

            foreach (var target in dependency.DependsOn ?? [])
            {
                if (!TryResolve(target, out var to))
                {
                    continue;
                }

                // Depends-on never touches a file
                if (_model.Files.ContainsKey(from) || _model.Files.ContainsKey(to))
                {
                    _model.CountUnmapped("file dependencies");
                    _model.UnrestoredCategories.Add("file dependencies");
                    continue;
                }

                // The hints that explain the entry: derived-from is added by Finish from the property, and its dependency
                // entry only makes the ancestor visible to CycloneDX tools (decision D60)
                var derived = _derivedFromHints.TryGetValue(from, out var ancestors) &&
                              ancestors.Any(a => TryResolve(a, out var ancestor) && ancestor == to);

                // A bundled component: the container is an assembly and the target names it (decision D14). The
                // runtime depends-on of that rule stands for an entry that nothing else explains, so an entry that a
                // derived-from hint explains too is not read as a further dependency
                if (_assemblies.Contains(from) &&
                    _containedByHints.TryGetValue(to, out var containers) && containers.Contains(from))
                {
                    _model.Relationships.Add(new Relationship(from, RelationshipKind.Contains, null, to));
                    if (!derived)
                    {
                        _model.Relationships.Add(new Relationship(from, RelationshipKind.DependsOn, DependencyScope.Runtime, to));
                    }

                    continue;
                }

                if (derived)
                {
                    continue;
                }

                var scope = _scopes.TryGetValue(to, out var s) ? s : DependencyScope.Runtime;
                _model.Relationships.Add(new Relationship(from, RelationshipKind.DependsOn, scope, to));
            }

            _model.CountUnmapped("provides relationships", dependency.Provides?.Count ?? 0);
        }

        /// <summary>
        ///     Keeps the component-level <c>scope: excluded</c> that no relationship carries (decision D58).
        /// </summary>
        /// <remarks>
        ///     The model keeps the scope on relationships, so the scope of a component reaches the model only through
        ///     the dependency entries that point at it. A component that is excluded and that no relationship reaches
        ///     (typical for a document from a generator that lists the build tools in <c>components</c> without
        ///     <c>dependencies</c>) gets one build or development depends-on relationship from the subject, which is
        ///     what the conformance rules (<c>RuleText.NotShipped</c>), the report and both writers already
        ///     understand: CycloneDX writes <c>scope: excluded</c> again and SPDX writes <c>BUILD_TOOL_OF</c> or
        ///     <c>DEV_DEPENDENCY_OF</c>. A document without a subject, and a component that a contains relationship
        ///     reaches (a contained component ships with its container), has no relationship that could carry the
        ///     scope, so it is counted as unmapped data instead of being dropped without a word. <c>optional</c> is not
        ///     evidence that a component does not ship and stays runtime.
        /// </remarks>
        /// <param name="subjectKey">The subject key, or null when the document has no subject.</param>
        public void ApplyComponentScopes(string? subjectKey)
        {
            var reached = _model.Relationships.Select(r => r.To).ToHashSet(StringComparer.Ordinal);
            var hasSubject = subjectKey != null && _model.Components.ContainsKey(subjectKey);
            foreach (var key in _model.Components.Keys.ToList())
            {
                // Edges that name the component already carry its scope
                if (key == subjectKey || !_scopes.TryGetValue(key, out var scope) || scope == DependencyScope.Runtime ||
                    _model.Relationships.Exists(r => r.To == key && r.Kind == RelationshipKind.DependsOn))
                {
                    continue;
                }

                if (!hasSubject || reached.Contains(key))
                {
                    _model.CountUnmapped(ComponentScopeCategory);
                    _model.UnrestoredCategories.Add(ComponentScopeCategory);
                    continue;
                }

                _model.Relationships.Add(new Relationship(subjectKey!, RelationshipKind.DependsOn, scope, key));
            }
        }

        /// <summary>
        ///     Reads a component that is not a file.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        /// <param name="key">The allocated key.</param>
        private void ReadComponent(CdxComponent source, string key)
        {
            var component = new ModelComponent
            {
                Key = key,
                Kind = MapKind(source.Type),
                Group = source.Group,
                Name = source.Name ?? string.Empty,
                Version = source.Version,
                Description = source.Description,
                Copyright = source.Copyright,
                Purl = source.Purl,
                Cpe = source.Cpe,
                Supplier = ReadParty(source.Supplier, PartyKind.Organization),
                Manufacturer = ReadParty(source.Manufacturer, PartyKind.Organization),
            };
            _model.Components[key] = component;

            // Originators: the 1.6 authors, or the deprecated author text
            component.Originators.AddRange((source.Authors ?? [])
                .Select(a => new Party { Kind = PartyKind.Person, Name = a.Name ?? a.Email ?? string.Empty, Email = a.Email })
                .Where(p => p.Name.Length > 0));
            if (component.Originators.Count == 0 && source.Author is { } author && author.Trim().Length > 0)
            {
                component.Originators.Add(new Party { Kind = PartyKind.Organization, Name = author });
            }

            ReadHashes(source.Hashes, component.Hashes);
            var unmappedReferences = ReadReferences(source.ExternalReferences, component);
            var unmappedProperties = ReadProperties(source, component);
            ReadLicenses(source.Licenses, component);

            // The scope that dependency edges to this component get
            var development = component.Properties.TryGetValue(PropertyNames.DependencyScope, out var text) &&
                              text == "development";
            var excludedScope = development ? DependencyScope.Development : DependencyScope.Build;
            _scopes[key] = source.Scope == "excluded" ? excludedScope : DependencyScope.Runtime;
            component.Properties.Remove(PropertyNames.DependencyScope);

            component.Extensions = KeepData(source, unmappedProperties, unmappedReferences);
            CountComponentUnmapped(source);
        }

        /// <summary>
        ///     Reads a component of type <c>file</c> as a file.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        /// <param name="key">The allocated key.</param>
        private void ReadFile(CdxComponent source, string key)
        {
            var path = source.Name ?? string.Empty;
            path = (path.StartsWith("./", StringComparison.Ordinal) ? path.Substring(2) : path).TrimStart('/');
            var file = new FileEntry { Key = key, Path = path, Copyright = source.Copyright };
            _model.Files[key] = file;
            ReadHashes(source.Hashes, file.Hashes);

            // A file has one concluded license; the first license entry is taken and the others are counted, not
            // dropped silently (a file of the model has no place for them)
            CheckLicenseForm(source.Licenses, key);
            var entries = SplitCombined(source.Licenses);
            if (entries.Count > 0)
            {
                file.ConcludedLicense = ReadLicenseValue(entries[0], key);
            }

            if (entries.Count > 1)
            {
                _model.CountUnmapped("additional file licenses", entries.Count - 1);
                _model.UnrestoredCategories.Add("additional file licenses");
            }

            // The model keeps the scope on relationships, which a file cannot have: a file that is marked excluded is
            // counted, not dropped silently (decision D58)
            if (source.Scope == "excluded")
            {
                _model.CountUnmapped(ComponentScopeCategory);
                _model.UnrestoredCategories.Add(ComponentScopeCategory);
            }

            // The classification is read; the file name and version source are derived on write
            var properties = source.Properties ?? [];
            foreach (var property in properties.Where(IsClassification))
            {
                ReadClassification(property, file.Classification);
            }

            var unmappedProperties = properties.Where(p =>
                !IsClassification(p) && p.Name is not (PropertyNames.BsiFilename or PropertyNames.VersionSource)).ToList();
            _model.CountUnmapped("file properties", unmappedProperties.Count);

            file.Extensions = KeepData(source, unmappedProperties, []);
            CountComponentUnmapped(source);
        }

        /// <summary>
        ///     Reads the properties of a component into the model fields and the property bag.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        /// <param name="component">The model component.</param>
        /// <returns>The properties that the model cannot hold: repeated and unnamed ones.</returns>
        private List<CdxProperty> ReadProperties(CdxComponent source, ModelComponent component)
        {
            var unmapped = new List<CdxProperty>();
            foreach (var property in source.Properties ?? [])
            {
                var value = property.Value ?? string.Empty;
                switch (property.Name)
                {
                    case PropertyNames.BsiExecutable or PropertyNames.BsiArchive or PropertyNames.BsiStructured:
                        ReadClassification(property, component.Classification);
                        break;
                    case PropertyNames.BsiFilename:
                        component.FileName = value;
                        break;
                    case PropertyNames.BsiEffectiveLicense or PropertyNames.BsiEffectiveLicenseEarlier:
                        // Derived from the concluded license on write; the earlier spelling is upgraded by that
                        break;
                    case PropertyNames.Kind:
                        component.Kind = value == "archive" ? ComponentKind.Archive : ComponentKind.Other;
                        break;
                    case PropertyNames.SupplierSource when component.Supplier != null:
                        component.Supplier.Source = FormatText.ParseSupplierSource(value);
                        break;
                    case PropertyNames.SupplierKind when component.Supplier != null:
                        component.Supplier.Kind = value == "person" ? PartyKind.Person : PartyKind.Organization;
                        break;
                    case PropertyNames.ContainedBy:
                        AddContainedByHint(component, value);
                        break;
                    case PropertyNames.DerivedFrom:
                        AddHint(_derivedFromHints, component.Key, value);
                        break;
                    case PropertyNames.RelationshipComments:
                        ReadRelationshipComments(component, property, unmapped);
                        break;
                    case PropertyNames.LicenseProvenance:
                        component.ConcludedProvenance = FormatText.ParseProvenance(value);
                        break;
                    case PropertyNames.NoticeText:
                        component.NoticeText = value;
                        break;
                    case SbomModel.LicenseTextProperty:
                        // The link of a license text is derived from the text on the license object, never read
                        break;
                    default:
                        CarryThroughProperty(property, value, component, unmapped);
                        break;
                }
            }

            return unmapped;
        }

        /// <summary>
        ///     Records a hint that the component is contained by another component.
        /// </summary>
        /// <param name="component">The model component.</param>
        /// <param name="value">The hint value.</param>
        private void AddContainedByHint(ModelComponent component, string value) =>
            AddHint(_containedByHints, component.Key, value);

        /// <summary>
        ///     Adds a value to the hint set of a component.
        /// </summary>
        /// <param name="hints">The hints by component key.</param>
        /// <param name="key">The component key.</param>
        /// <param name="value">The hint value.</param>
        private static void AddHint(Dictionary<string, HashSet<string>> hints, string key, string value)
        {
            if (!hints.TryGetValue(key, out var set))
            {
                set = [with(StringComparer.Ordinal)];
                hints[key] = set;
            }

            set.Add(value);
        }

        /// <summary>
        ///     Reads the <c>sbommark:relationshipComments</c> property of a component into pending comments, which
        ///     <see cref="Finish"/> applies to the relationships once they exist (decision D59).
        /// </summary>
        /// <param name="component">The model component that the relationships start at.</param>
        /// <param name="property">The property.</param>
        /// <param name="unmapped">The properties that the model cannot hold, which receives a malformed value.</param>
        private void ReadRelationshipComments(ModelComponent component, CdxProperty property, List<CdxProperty> unmapped)
        {
            try
            {
                using var document = JsonDocument.Parse(property.Value ?? string.Empty);
                var entries = document.RootElement.EnumerateArray()
                    .Select(e => (
                        Kind: e.GetProperty("kind").GetString(),
                        To: e.GetProperty("to").GetString(),
                        Comment: e.GetProperty("comment").GetString()))
                    .ToList();
                if (entries.Exists(e => FormatText.ParseRelationshipKind(e.Kind) == null || e.To == null || e.Comment == null))
                {
                    throw new JsonException();
                }

                _pendingComments.AddRange(entries.Select(e => (component.Key, FormatText.ParseRelationshipKind(e.Kind)!.Value, e.To!, e.Comment!)));
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException)
            {
                // A value that is not the array that the writer writes stays in the property bag
                _model.CountUnmapped("malformed relationship comments");
                unmapped.Add(property);
            }
        }

        /// <summary>
        ///     Finishes the read once every component and dependency entry is known: adds the derived-from edges that
        ///     the <c>sbommark:derivedFrom</c> properties name and applies the relationship comments (decision D59).
        /// </summary>
        public void Finish()
        {
            foreach (var (from, targets) in _derivedFromHints.OrderBy(h => h.Key, StringComparer.Ordinal))
            {
                foreach (var to in targets.OrderBy(t => t, StringComparer.Ordinal)
                             .Select(t => TryResolve(t, out var resolved) ? resolved : null)
                             .OfType<string>()
                             .Where(t => _model.Components.ContainsKey(t) && t != from))
                {
                    _model.Relationships.Add(new Relationship(from, RelationshipKind.DerivedFrom, null, to));
                }
            }

            foreach (var (fromRef, kind, toRef, comment) in _pendingComments)
            {
                var found = false;
                for (var i = 0; i < _model.Relationships.Count; i++)
                {
                    var relationship = _model.Relationships[i];
                    if (relationship.Kind == kind && relationship.From == fromRef &&
                        TryResolve(toRef, out var to) && relationship.To == to)
                    {
                        _model.Relationships[i] = relationship with { Comment = ModelOrdering.Clean(comment) };
                        found = true;
                    }
                }

                if (!found)
                {
                    // The comment names an edge that the document does not have
                    _model.CountUnmapped("relationship comments");
                    _model.UnrestoredCategories.Add("relationship comments");
                }
            }
        }

        /// <summary>
        ///     Carries a property through to the component; a repeated name keeps the first value.
        /// </summary>
        /// <param name="property">The property.</param>
        /// <param name="value">The value of the property.</param>
        /// <param name="component">The model component.</param>
        /// <param name="unmapped">The properties that the model cannot hold, to add a repeated or unnamed one to.</param>
        private void CarryThroughProperty(CdxProperty property, string value, ModelComponent component, List<CdxProperty> unmapped)
        {
            if (property.Name == null || component.Properties.ContainsKey(property.Name))
            {
                _model.CountUnmapped("repeated properties");
                unmapped.Add(property);

                // A repeated waiver property that says something else than the first is a conflict of recorded waivers
                if (property.Name != null &&
                    WaiverProperties.IsWaiverProperty(property.Name) &&
                    component.Properties[property.Name] != Generation.GenerationProperties.NormalizeLoadedValue(property.Name, value))
                {
                    _diagnostics.Add("SBM1108", component.Name + " " + property.Name.Substring(WaiverProperties.Prefix.Length).Split(':')[0]);
                }
            }
            else
            {
                component.Properties[property.Name] = Generation.GenerationProperties.NormalizeLoadedValue(property.Name, value);
            }
        }

        /// <summary>
        ///     Checks whether a property is a BSI classification property.
        /// </summary>
        /// <param name="property">The property.</param>
        /// <returns>True for the executable, archive and structured properties.</returns>
        private static bool IsClassification(CdxProperty property) =>
            property.Name is PropertyNames.BsiExecutable or PropertyNames.BsiArchive or PropertyNames.BsiStructured;

        /// <summary>
        ///     Reads a BSI classification property.
        /// </summary>
        /// <param name="property">The property.</param>
        /// <param name="classification">The classification to set.</param>
        private static void ReadClassification(CdxProperty property, BsiClass classification)
        {
            switch (property.Name)
            {
                case PropertyNames.BsiExecutable:
                    classification.Executable = property.Value == PropertyNames.Executable;
                    break;
                case PropertyNames.BsiArchive:
                    classification.Archive = property.Value == PropertyNames.Archive;
                    break;
                case PropertyNames.BsiStructured:
                    classification.Structured = property.Value == PropertyNames.Structured;
                    break;
                default:
                    break;
            }
        }

        /// <summary>
        ///     Reports a <c>licenses</c> array that CycloneDX 1.6 does not allow (decision D57).
        /// </summary>
        /// <remarks>
        ///     The schema allows either an array of <c>license</c> objects or an array of exactly one
        ///     <c>expression</c>, and each entry is a <c>license</c> object or an <c>expression</c>, never both. A
        ///     document from another tool can mix them, hold several expressions, or put both in one entry. The
        ///     entries of a component are still read whole (never dropped), because dropping some would silently
        ///     change the license information that <c>check</c> and <c>verify</c> work on; a file keeps its first
        ///     license and counts the others (see <see cref="ReadFile"/>). The warning SBM1107 says that the source is
        ///     not valid, so that nobody trusts the written form of such a component without looking.
        /// </remarks>
        /// <param name="licenses">The license entries, or null.</param>
        /// <param name="key">The element key, for the diagnostic.</param>
        private void CheckLicenseForm(List<CdxLicenseChoice>? licenses, string key)
        {
            if (licenses != null &&
                (licenses.Exists(choice => choice.License != null && choice.Expression != null) ||
                 (licenses.Count > 1 && licenses.Exists(choice => choice.Expression != null))))
            {
                _diagnostics.Add("SBM1107", key);
            }
        }

        /// <summary>
        ///     Splits an entry that holds both a license object and an expression into two entries, so that neither
        ///     is dropped.
        /// </summary>
        /// <remarks>
        ///     The expression keeps the acknowledgement of the entry and the 1.7 extension members; the license object
        ///     keeps its own acknowledgement, else the one of the entry. Valid entries are returned as they are.
        /// </remarks>
        /// <param name="licenses">The license entries, or null.</param>
        /// <returns>The entries, each with a license object or an expression, in document order.</returns>
        private static List<CdxLicenseChoice> SplitCombined(List<CdxLicenseChoice>? licenses)
        {
            var result = new List<CdxLicenseChoice>();
            foreach (var choice in licenses ?? [])
            {
                if (choice.License != null && choice.Expression != null)
                {
                    result.Add(new CdxLicenseChoice
                    {
                        Expression = choice.Expression,
                        Acknowledgement = choice.Acknowledgement,
                        Extensions = choice.Extensions,
                    });
                    result.Add(new CdxLicenseChoice { License = choice.License, Acknowledgement = choice.Acknowledgement });
                }
                else
                {
                    result.Add(choice);
                }
            }

            return result;
        }

        /// <summary>
        ///     Reads the licenses of a component into the declared and concluded values.
        /// </summary>
        /// <remarks>
        ///     Entries without an acknowledgement (CycloneDX before 1.6) count as declared. Several entries of one
        ///     acknowledgement are joined with AND, because each of them applies; this is how the writer's license
        ///     objects for a conjunction come back as the declared and the concluded expression (decision D56). A
        ///     mixed array (license objects with an expression, several expressions, or an entry with both) is not
        ///     valid CycloneDX; it is read the same way, an entry with both counting as two entries, and reported as
        ///     SBM1107 (decision D57).
        /// </remarks>
        /// <param name="licenses">The license entries, or null.</param>
        /// <param name="component">The model component.</param>
        private void ReadLicenses(List<CdxLicenseChoice>? licenses, ModelComponent component)
        {
            CheckLicenseForm(licenses, component.Key);
            var declared = new List<LicenseValue>();
            var concluded = new List<LicenseValue>();
            foreach (var choice in SplitCombined(licenses))
            {
                if (_is17 && choice.Extensions is { } extensions &&
                    (extensions.ContainsKey("expressionDetails") || extensions.ContainsKey("licensing")))
                {
                    Count17(_model, 1);
                }

                var acknowledgement = choice.License?.Acknowledgement ?? choice.Acknowledgement;
                var value = ReadLicenseValue(choice, component.Key, component);
                (acknowledgement == Concluded ? concluded : declared).Add(value);

                // The provenance of a concluded license object (decision D23)
                var provenance = choice.License?.Properties?
                    .FirstOrDefault(p => p.Name == PropertyNames.LicenseProvenance)?.Value;
                if (acknowledgement == Concluded && provenance != null)
                {
                    component.ConcludedProvenance = FormatText.ParseProvenance(provenance);
                }
            }

            component.DeclaredLicense = Combine(declared);
            component.ConcludedLicense = Combine(concluded);

            // A concluded expression always records a basis; a loaded one was concluded by its source
            if (component.ConcludedLicense.IsExpression)
            {
                component.ConcludedProvenance ??= LicenseProvenance.Source;
            }
            else
            {
                component.ConcludedProvenance = null;
            }
        }

        /// <summary>
        ///     Reads one license entry as a license value.
        /// </summary>
        /// <param name="choice">The entry.</param>
        /// <param name="location">The element key, for diagnostics.</param>
        /// <param name="owner">The component that carries the entry, or null for a file, whose license text is not kept.</param>
        /// <returns>The value.</returns>
        private LicenseValue ReadLicenseValue(CdxLicenseChoice choice, string location, ModelComponent? owner = null)
        {
            if (choice.Expression != null)
            {
                return FormatText.ReadLicense(choice.Expression, location, _diagnostics);
            }

            var license = choice.License;
            if (license?.Id != null)
            {
                var listed = FormatText.ReadLicense(license.Id, location, _diagnostics);

                // A listed identifier with an attached plain text is the text of the component that carries it, for the
                // notices; the first text of a component wins, and no other component gets it (decisions D77 and D84)
                if (owner != null && listed.Expression?.IsSingleListedId == true && license.Text is { Content.Length: > 0 } attached &&
                    (attached.ContentType == null || string.Equals(attached.ContentType, "text/plain", StringComparison.OrdinalIgnoreCase)) &&
                    !owner.Properties.ContainsKey(SbomModel.LicenseTextProperty) &&
                    DecodeText(attached) is { } content)
                {
                    _model.SetLicenseText(owner, listed.Expression.ToString(), content);
                }

                return listed;
            }

            var name = license?.Name?.Trim();
            if (license is null || name is null || name.Length == 0)
            {
                return LicenseValue.NoAssertion;
            }

            // The keywords and license references written by name
            if (name is LicenseValue.NoneText or LicenseValue.NoAssertionText ||
                name.StartsWith(LicenseExpression.LicenseRefPrefix, StringComparison.Ordinal))
            {
                var value = FormatText.ReadLicense(name, location, _diagnostics);
                if (value.Expression?.IsSingleLicenseRef == true)
                {
                    AddExtracted(name, null, license.Text);
                }

                return value;
            }

            // Any other named license becomes a license reference with its text
            var id = LicenseExpression.LicenseRefPrefix + new string(name.Select(c =>
                c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '-' ? c : '-').ToArray());
            AddExtracted(id, name, license.Text);
            return LicenseValue.Of(LicenseExpression.Parse(id));
        }

        /// <summary>
        ///     Records the text of a license reference.
        /// </summary>
        /// <param name="id">The <c>LicenseRef-</c> identifier.</param>
        /// <param name="name">The license name, or null.</param>
        /// <param name="text">The attached text, or null.</param>
        private void AddExtracted(string id, string? name, CdxAttachedText? text)
        {
            if (_model.ExtractedLicenses.ContainsKey(id))
            {
                return;
            }

            _model.ExtractedLicenses[id] = new ExtractedLicense { Id = id, Name = name, Text = DecodeText(text) };
        }

        /// <summary>
        ///     Gets the content of an attached text.
        /// </summary>
        /// <remarks>
        ///     Base64 texts are decoded; other encodings are kept as written.
        /// </remarks>
        /// <param name="text">The attached text, or null.</param>
        /// <returns>The content, or null when there is no text.</returns>
        private static string? DecodeText(CdxAttachedText? text)
        {
            var content = text?.Content;
            if (content != null && string.Equals(text!.Encoding, "base64", StringComparison.OrdinalIgnoreCase))
            {
                content = Encoding.UTF8.GetString(Convert.FromBase64String(content));
            }

            return content;
        }

        /// <summary>
        ///     Reads the external references of a component.
        /// </summary>
        /// <param name="references">The references, or null.</param>
        /// <param name="component">The model component.</param>
        /// <returns>The references that the model has no field for.</returns>
        private List<CdxExternalReference> ReadReferences(List<CdxExternalReference>? references, ModelComponent component)
        {
            var unmapped = new List<CdxExternalReference>();
            var hasRepository = (references ?? []).Any(r => r.Type == "vcs");
            foreach (var reference in references ?? [])
            {
                switch (reference.Type)
                {
                    case "distribution" when component.Distribution == null:
                        component.Distribution = new DistributionRef { Url = reference.Url };
                        ReadHashes(reference.Hashes, component.Distribution.Hashes);
                        break;
                    case "vcs" when component.SourceRepository == null:
                        component.SourceRepository = reference.Url;
                        break;
                    case "source-distribution" when component.SourceRepository == null &&
                                                    !hasRepository:
                        // The BSI source code URI (TR-03183-2 v2.1.0, 5.2.4) when no repository reference exists
                        component.SourceRepository = reference.Url;
                        break;
                    case "website" when component.Homepage == null:
                        component.Homepage = reference.Url;
                        break;
                    default:
                        _model.CountUnmapped("external references");
                        unmapped.Add(reference);
                        break;
                }
            }

            return unmapped;
        }

        /// <summary>
        ///     Reads hashes; algorithms outside the neutral set and invalid values are counted.
        /// </summary>
        /// <param name="hashes">The CycloneDX hashes, or null.</param>
        /// <param name="target">The model hashes.</param>
        private void ReadHashes(List<CdxHash>? hashes, ContentHashes target)
        {
            foreach (var hash in hashes ?? [])
            {
                var algorithm = MapAlgorithm(hash.Alg);
                if (algorithm == null)
                {
                    _model.CountUnmapped(FormatText.HashAlgorithms);
                    _model.UnrestoredCategories.Add(FormatText.HashAlgorithms);
                }
                else if (!target.TryAdd(algorithm.Value, hash.Content))
                {
                    _model.CountUnmapped("invalid hashes");
                    _model.UnrestoredCategories.Add("invalid hashes");
                }
            }
        }

        /// <summary>
        ///     Keeps the data of a component or file that the model has no field for (decision D21).
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        /// <param name="properties">The properties that the model did not take.</param>
        /// <param name="references">The external references that the model did not take.</param>
        /// <returns>The bag, or null when nothing is kept.</returns>
        private ExtensionBag? KeepData(CdxComponent source, List<CdxProperty> properties, List<CdxExternalReference> references)
        {
            var bag = new ExtensionBag(FormatFamily.CycloneDx);
            KeepComponentObjects(source, bag);
            if (!string.IsNullOrEmpty(source.Publisher))
            {
                bag.Set("publisher", BagJson.String(source.Publisher));
            }

            // The cryptographic properties of 1.7 use values that 1.6 lacks, so they are reported, not kept
            if (_is17)
            {
                Count17(_model, Present(source.CryptoProperties));
            }
            else
            {
                KeepJson(_model, bag, "cryptoProperties", source.CryptoProperties is { } crypto ? BagJson.Compact(crypto) : null, false);
            }

            foreach (var member in source.Extensions ?? [])
            {
                if (_is17 && ComponentMembers17.Contains(member.Key))
                {
                    Count17(_model, 1);
                }
                else
                {
                    bag.Set(member.Key, BagJson.Compact(member.Value));
                }
            }

            if (properties.Count > 0)
            {
                bag.Set("properties", BagJson.Serialize(properties, CycloneDxJsonContext.Default.ListCdxProperty));
            }

            KeepReferences(_model, bag, "externalReferences", references, _is17);
            return bag.IsEmpty ? null : bag;
        }

        /// <summary>
        ///     Keeps the whole objects of a component that the model has no field for, other than the cryptographic
        ///     properties.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        /// <param name="bag">The bag to keep them in.</param>
        private void KeepComponentObjects(CdxComponent source, ExtensionBag bag)
        {
            KeepJson(_model, bag, "pedigree", source.Pedigree is { } pedigree ? BagJson.Compact(pedigree) : null, false);
            KeepJson(_model, bag, "evidence", source.Evidence is { } evidence ? BagJson.Compact(evidence) : null, false);
            KeepJson(_model, bag, "releaseNotes", source.ReleaseNotes is { } notes ? BagJson.Compact(notes) : null, false);
            KeepJson(_model, bag, "modelCard", source.ModelCard is { } card ? BagJson.Compact(card) : null, false);
            KeepJson(_model, bag, "swid", source.Swid is { } swid ? BagJson.Compact(swid) : null, false);
            KeepJson(_model, bag, FormatText.Signature, source.Signature is { } signature ? BagJson.Compact(signature) : null, false);
            KeepJson(_model, bag, "data", source.Data is { Count: > 0 } data ? ArrayOf(data) : null, false);
        }

        /// <summary>
        ///     Counts the component data that the model has no field for.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        private void CountComponentUnmapped(CdxComponent source)
        {
            _model.CountUnmapped("pedigree", Present(source.Pedigree));
            _model.CountUnmapped("evidence", Present(source.Evidence));
            _model.CountUnmapped("release notes", Present(source.ReleaseNotes));
            _model.CountUnmapped("model cards", Present(source.ModelCard));
            _model.CountUnmapped("crypto properties", Present(source.CryptoProperties));
            _model.CountUnmapped("component data", source.Data?.Count ?? 0);
            _model.CountUnmapped("swid tags", Present(source.Swid));
            _model.CountUnmapped(FormatText.Signature, Present(source.Signature));
            _model.CountUnmapped("publisher", string.IsNullOrEmpty(source.Publisher) ? 0 : 1);
        }

        /// <summary>
        ///     Resolves references, dropping dangling ones with SBM1101.
        /// </summary>
        /// <param name="references">The references, or null.</param>
        /// <returns>The resolved keys.</returns>
        private List<string> Resolve(List<string>? references) =>
            (references ?? []).Select(r => TryResolve(r, out var key) ? key : null)
                .Where(k => k != null)
                .Select(k => k!)
                .ToList();

        /// <summary>
        ///     Resolves one reference; a dangling one is reported (SBM1101).
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="key">The key when resolved.</param>
        /// <returns>True when resolved.</returns>
        private bool TryResolve(string? reference, out string key)
        {
            if (_keys.TryResolve(reference, out var found))
            {
                key = found!;
                return true;
            }

            _diagnostics.Add("SBM1101", reference);
            key = string.Empty;
            return false;
        }

        /// <summary>
        ///     Joins several license values with AND; NOASSERTION entries are skipped.
        /// </summary>
        /// <param name="values">The values.</param>
        /// <returns>The combined value.</returns>
        private static LicenseValue Combine(List<LicenseValue> values)
        {
            var expressions = values.Where(v => v.IsExpression).Select(v => v.Expression!).ToList();
            if (expressions.Count == 0)
            {
                return values.Exists(v => v.Kind == LicenseValueKind.None) ? LicenseValue.None : LicenseValue.NoAssertion;
            }

            return LicenseValue.Of(LicenseExpression.Join(LicenseOperator.And, expressions));
        }

        /// <summary>
        ///     Maps a CycloneDX type to a model kind.
        /// </summary>
        /// <param name="type">The CycloneDX type.</param>
        /// <returns>The model kind.</returns>
        private static ComponentKind MapKind(string? type) => type switch
        {
            "application" => ComponentKind.Application,
            "framework" => ComponentKind.Framework,
            "container" => ComponentKind.Container,
            "operating-system" => ComponentKind.OperatingSystem,
            "device" => ComponentKind.Device,
            "device-driver" => ComponentKind.DeviceDriver,
            "firmware" => ComponentKind.Firmware,
            "platform" => ComponentKind.Platform,
            "machine-learning-model" => ComponentKind.MachineLearningModel,
            "data" => ComponentKind.Data,
            "cryptographic-asset" => ComponentKind.CryptographicAsset,
            "file" => ComponentKind.File,
            _ => ComponentKind.Library,
        };

        /// <summary>
        ///     Maps a CycloneDX hash algorithm to a neutral one.
        /// </summary>
        /// <param name="algorithm">The CycloneDX algorithm.</param>
        /// <returns>The neutral algorithm, or null outside the neutral set.</returns>
        private static HashAlgorithmId? MapAlgorithm(string? algorithm) => algorithm switch
        {
            "MD5" => HashAlgorithmId.Md5,
            "SHA-1" => HashAlgorithmId.Sha1,
            "SHA-256" => HashAlgorithmId.Sha256,
            "SHA-384" => HashAlgorithmId.Sha384,
            "SHA-512" => HashAlgorithmId.Sha512,
            "SHA3-256" => HashAlgorithmId.Sha3_256,
            "SHA3-384" => HashAlgorithmId.Sha3_384,
            "SHA3-512" => HashAlgorithmId.Sha3_512,
            "BLAKE2b-256" => HashAlgorithmId.Blake2b256,
            "BLAKE2b-384" => HashAlgorithmId.Blake2b384,
            "BLAKE2b-512" => HashAlgorithmId.Blake2b512,
            "BLAKE3" => HashAlgorithmId.Blake3,
            _ => null,
        };
    }
}
