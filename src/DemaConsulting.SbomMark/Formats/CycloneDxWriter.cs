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


using System.Text.Json;
using DemaConsulting.SbomMark.Model;
using ModelComponent = DemaConsulting.SbomMark.Model.Component;
using ModelLifecyclePhase = DemaConsulting.SbomMark.Model.LifecyclePhase;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Writes the neutral model as CycloneDX 1.6 JSON, natively and according to the mapping of the Formats design.
/// </summary>
/// <remarks>
///     <para>
///         The writer builds SbomMark's own CycloneDX JSON types (<see cref="CdxBom"/>, decision D29) from the neutral
///         model and serializes them with <see cref="CycloneDxJsonContext"/>; it never converts from SPDX and always
///         writes 1.6. Files are nested under their container, bundled components stay at top level
///         and appear in their container's dependencies and assembly composition (decision D14), the BSI fields are
///         written as fields and taxonomy properties (decision D22), and completeness becomes compositions (decision
///         D20). Every piece of data that CycloneDX 1.6 cannot carry is reported as a coded warning with a count.
///     </para>
///     <para>
///         The model must be canonical (see <see cref="ModelOrdering"/>); the writer then emits in model order, so
///         identical models give identical text. Stateless and thread-safe; the model is only read.
///     </para>
/// </remarks>
internal static class CycloneDxWriter
{
    /// <summary>
    ///     The content type of embedded license texts.
    /// </summary>
    private const string PlainText = "text/plain";

    /// <summary>
    ///     The acknowledgement of a declared license.
    /// </summary>
    private const string Declared = "declared";

    /// <summary>
    ///     The acknowledgement of a concluded license.
    /// </summary>
    private const string Concluded = "concluded";

    /// <summary>
    ///     Writes a model as CycloneDX 1.6 JSON text.
    /// </summary>
    /// <param name="model">The canonical model. Must not be null.</param>
    /// <param name="identity">The serial number and version to write. Must not be null.</param>
    /// <param name="diagnostics">The list that receives one warning per kind of dropped data. Must not be null.</param>
    /// <returns>The JSON text as the serializer writes it (normalize it with <see cref="JsonOutput"/>).</returns>
    public static string Write(SbomModel model, SbomIdentity identity, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(diagnostics);

        // A save in the family of the source restores the extension bags; a revision removes a signature (decision D21)
        var restore = model.Origin == ModelOrigin.Loaded && model.SourceFormat?.Family == FormatFamily.CycloneDx;
        var graph = new Graph(model, diagnostics, restore, restore && !identity.IsRevision);
        var bom = new CdxBom
        {
            SpecVersion = "1.6",
            SerialNumber = identity.SerialNumber,
            Version = identity.CycloneDxVersion,
            Metadata = WriteMetadata(model, graph, diagnostics),
        };

        // Top-level components: every component except the subject, then the files without a container
        var topLevel = model.Components.Values
            .Where(c => !ReferenceEquals(c, model.Subject))
            .Select(c => WriteComponent(model, c, graph, diagnostics))
            .Concat(model.Files.Values
                .Where(f => !graph.FileParent.ContainsKey(f.Key))
                .Select(f => WriteFile(model, f, null, graph)))
            .ToList();
        bom.Components = topLevel.Count > 0 ? topLevel : null;

        // The dependency graph and the completeness statements
        bom.Dependencies = WriteDependencies(model, graph);
        var compositions = WriteCompositions(model, graph);
        bom.Compositions = compositions.Count > 0 ? compositions : null;
        ApplyDocumentBag(bom, graph);

        // Relationship comments are written as a component property (decision D59)
        FormatText.ReportUnmapped(model, diagnostics, restore);
        return JsonSerializer.Serialize(bom, CycloneDxJsonContext.Default.CdxBom);
    }

    /// <summary>
    ///     Writes the document metadata: timestamp, lifecycle, tools, creators, subject and context.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="graph">The relationship index.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The metadata.</returns>
    private static CdxMetadata WriteMetadata(SbomModel model, Graph graph, DiagnosticList diagnostics)
    {
        var creation = model.Creation;
        var metadata = new CdxMetadata
        {
            Timestamp = model.Timestamp is { } timestamp ? WholeSecondsUtc(timestamp) : null,
            Lifecycles = creation.Lifecycle is { } phase ? [new CdxLifecycle { Phase = MapPhase(phase) }] : null,
        };

        // Tools are application components (the 1.5 and later form; the legacy array is never written)
        if (creation.Tools.Count > 0)
        {
            metadata.Tools = new CdxTools
            {
                Components = creation.Tools.Select(t => new CdxComponent
                {
                    Type = "application",
                    Name = t.Name,
                    Version = t.Version,
                    Manufacturer = t.Vendor == null ? null : new CdxOrganizationalEntity { Name = t.Vendor },
                }).ToList(),
            };
        }

        // The first organization is the BSI SBOM creator; CycloneDX holds one manufacturer
        if (creation.Organizations.Count > 0)
        {
            metadata.Manufacturer = WriteEntity(creation.Organizations[0]);
            diagnostics.Add("SBM2013", null, creation.Organizations.Count - 1, creation.Organizations[creation.Organizations.Count - 1].Name);
        }

        if (creation.Persons.Count > 0)
        {
            metadata.Authors = creation.Persons
                .Select(p => new CdxOrganizationalContact { Name = p.Name, Email = p.Email })
                .ToList();
        }

        // The generation context is a property; the free-text comment has no field
        if (creation.Context != null)
        {
            metadata.Properties = [new CdxProperty { Name = PropertyNames.GenerationContext, Value = creation.Context }];
        }

        if (creation.Comment != null)
        {
            diagnostics.Add("SBM2014", null);
        }

        // The subject is the metadata component; further described elements cannot be marked
        if (model.Subject is { } subject)
        {
            metadata.Component = WriteComponent(model, subject, graph, diagnostics);
            metadata.Supplier = subject.Supplier == null ? null : WriteEntity(subject.Supplier);
        }

        var extraDescribed = model.DescribedKeys.Where(k => model.Subject == null || k != model.Subject.Key).ToList();
        diagnostics.Add("SBM2005", null, extraDescribed.Count, extraDescribed.FirstOrDefault());
        ApplyMetadataBag(metadata, graph);
        return metadata;
    }

    /// <summary>
    ///     Writes a component with its nested files.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="component">The component.</param>
    /// <param name="graph">The relationship index.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The CycloneDX component.</returns>
    private static CdxComponent WriteComponent(
        SbomModel model,
        ModelComponent component,
        Graph graph,
        DiagnosticList diagnostics)
    {
        var properties = new List<CdxProperty>();
        var result = new CdxComponent
        {
            Type = MapKind(component.Kind, properties),
            BomRef = component.Key,
            Group = component.Group,
            Name = component.Name,
            Version = component.Version,
            Description = component.Description,
            Copyright = component.Copyright,
            Purl = component.Purl,
            Cpe = component.Cpe,
            Supplier = component.Supplier == null ? null : WriteEntity(component.Supplier),
            Manufacturer = component.Manufacturer == null ? null : WriteEntity(component.Manufacturer),
            Authors = component.Originators.Count == 0
                ? null
                : component.Originators.Select(p => new CdxOrganizationalContact { Name = p.Name, Email = p.Email }).ToList(),
            Licenses = WriteLicenses(model, component, properties, diagnostics),
        };

        // Supplier provenance (decision D11) and kind
        if (component.Supplier != null && FormatText.SupplierSourceText(component.Supplier.Source) is { } supplierSource)
        {
            properties.Add(Prop(PropertyNames.SupplierSource, supplierSource));
        }

        if (component.Supplier?.Kind == PartyKind.Person)
        {
            properties.Add(Prop(PropertyNames.SupplierKind, "person"));
        }

        // Hashes; distribution hashes without an address stay in the component hashes
        var hashes = new ContentHashes();
        hashes.AddMissing(component.Hashes);
        var references = new List<CdxExternalReference>();
        if (component.Distribution is { } distribution)
        {
            if (distribution.Url != null)
            {
                references.Add(new CdxExternalReference
                {
                    Type = "distribution",
                    Url = distribution.Url,
                    Hashes = WriteHashes(distribution.Hashes),
                });
            }
            else
            {
                hashes.AddMissing(distribution.Hashes);
            }
        }

        result.Hashes = WriteHashes(hashes);
        AddReference(references, "vcs", component.SourceRepository);

        // BSI TR-03183-2 v2.1.0 maps the source code URI to a source-distribution reference (decision D22)
        AddReference(references, "source-distribution", component.SourceRepository);
        AddReference(references, "website", component.Homepage);
        ApplyComponentBag(graph, component.Extensions, result, properties, references);

        // A restored reference that equals a written one (a loaded document that already had it) is not repeated
        result.ExternalReferences = references.Count > 0 ? WithoutRepeats(references) : null;

        // BSI taxonomy properties (decision D22) and the SbomMark properties
        AddBsiProperties(properties, component.FileName, component.Classification);
        if (component.ConcludedLicense.IsExpression)
        {
            properties.Add(Prop(PropertyNames.BsiEffectiveLicense, component.ConcludedLicense.ToString()));
        }

        if (component.NoticeText != null)
        {
            properties.Add(Prop(PropertyNames.NoticeText, component.NoticeText));
        }

        AddScope(result, component.Key, graph, properties);
        properties.AddRange(graph.ComponentParents.TryGetValue(component.Key, out var containers)
            ? containers.Select(c => Prop(PropertyNames.ContainedBy, c))
            : []);
        properties.AddRange(graph.Ancestors.TryGetValue(component.Key, out var ancestors)
            ? ancestors.Select(a => Prop(PropertyNames.DerivedFrom, a))
            : []);
        AddRelationshipComments(properties, component.Key, model);

        // The link of the license text is not written: the text itself is on the license object of the component, and
        // the reader links it again (decision D84)
        properties.AddRange(component.Properties
            .Where(p => !string.Equals(p.Key, SbomModel.LicenseTextProperty, StringComparison.Ordinal))
            .Select(p => Prop(p.Key, p.Value)));
        result.Properties = SortProperties(properties);

        // Files contained by this component are nested in it (decision D14)
        var files = graph.FilesOf(component.Key)
            .Select(f => WriteFile(model, model.Files[f], component, graph))
            .ToList();
        result.Components = files.Count > 0 ? files : null;
        return result;
    }

    /// <summary>
    ///     Writes a file as a component of type <c>file</c>, inheriting version, supplier and manufacturer from its
    ///     container (decision D22).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="file">The file.</param>
    /// <param name="container">The container, or null.</param>
    /// <param name="graph">The relationship index, which carries the diagnostics.</param>
    /// <returns>The CycloneDX component.</returns>
    private static CdxComponent WriteFile(
        SbomModel model,
        FileEntry file,
        ModelComponent? container,
        Graph graph)
    {
        var diagnostics = graph.Diagnostics;
        var properties = new List<CdxProperty>();
        AddBsiProperties(properties, LeafName(file.Path), file.Classification);
        if (container?.Version != null)
        {
            properties.Add(Prop(PropertyNames.VersionSource, "container"));
        }

        // File kinds have no CycloneDX field
        if (file.Kinds.Count > 0)
        {
            diagnostics.Add("SBM2015", null, 1, file.Path);
        }

        var license = LicenseEntry(model, file.ConcludedLicense, Concluded, null, diagnostics);
        var result = new CdxComponent
        {
            Type = "file",
            BomRef = file.Key,
            Name = file.Path,
            Version = container?.Version,
            Supplier = container?.Supplier == null ? null : WriteEntity(container.Supplier),
            Manufacturer = container?.Manufacturer == null ? null : WriteEntity(container.Manufacturer),
            Hashes = WriteHashes(file.Hashes),
            Copyright = file.Copyright,
            Licenses = license == null ? null : [license],
        };
        var references = new List<CdxExternalReference>();
        ApplyComponentBag(graph, file.Extensions, result, properties, references);
        result.ExternalReferences = references.Count > 0 ? references : null;
        result.Properties = SortProperties(properties);
        return result;
    }

    /// <summary>
    ///     Writes the declared and concluded licenses under the CycloneDX 1.6 rules.
    /// </summary>
    /// <remarks>
    ///     A <c>licenses</c> array holds either license objects or exactly one expression. When both licenses are single
    ///     identifiers or conjunctions of identifiers (<c>AND</c> only, without exceptions), at least one of them a
    ///     conjunction, they are written as license objects, each with its acknowledgement (decision D56). Otherwise,
    ///     when a compound expression would have to share the array, the concluded license is kept and the declared one
    ///     dropped (SBM2003).
    /// </remarks>
    /// <param name="model">The model (for license texts).</param>
    /// <param name="component">The component.</param>
    /// <param name="properties">The component properties, which receive the provenance of a concluded expression.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The license entries, or null when there are none.</returns>
    private static List<CdxLicenseChoice>? WriteLicenses(
        SbomModel model,
        ModelComponent component,
        List<CdxProperty> properties,
        DiagnosticList diagnostics)
    {
        // The text of a listed license identifier is written once per component, on the first entry that names it
        var written = new HashSet<string>(StringComparer.Ordinal);

        // Conjunctions are written as one license object per identifier, so that the declared license survives
        if (TryConjuncts(component.DeclaredLicense, out var declaredIds) &&
            TryConjuncts(component.ConcludedLicense, out var concludedIds) &&
            (declaredIds.Count > 1 || concludedIds.Count > 1))
        {
            return declaredIds
                .Select(id => LicenseEntry(model, LicenseValue.Of(id), Declared, null, diagnostics, written, component)!)
                .Concat(concludedIds.Select(id => LicenseEntry(model, LicenseValue.Of(id), Concluded, component.ConcludedProvenance, diagnostics, written, component)!))
                .ToList();
        }

        var declared = LicenseEntry(model, component.DeclaredLicense, Declared, null, diagnostics, written, component);
        var concluded = LicenseEntry(
            model,
            component.ConcludedLicense,
            Concluded,
            component.ConcludedProvenance,
            diagnostics,
            written,
            component);

        // The provenance of a concluded expression has no place on the expression in 1.6 (decision D23)
        if (concluded?.Expression != null && component.ConcludedProvenance is { } provenance)
        {
            properties.Add(Prop(PropertyNames.LicenseProvenance, FormatText.Provenance(provenance)));
        }

        if (declared != null && concluded != null && (declared.Expression != null || concluded.Expression != null))
        {
            diagnostics.Add("SBM2003", null, 1, component.Key);
            return [concluded];
        }

        var entries = new[] { declared, concluded }.Where(e => e != null).Select(e => e!).ToList();
        return entries.Count > 0 ? entries : null;
    }

    /// <summary>
    ///     Splits a license value into the identifiers of a conjunction that license objects can carry.
    /// </summary>
    /// <remarks>
    ///     A license object holds one listed identifier or one local license reference; it has no operator and no
    ///     exception. So the value must be an expression that is a single listed identifier, a single local
    ///     <c>LicenseRef-</c>, or an <c>AND</c> of such (nested conjunctions are flattened in order). <c>OR</c>,
    ///     <c>WITH</c>, <c>+</c>, a document reference, NONE and NOASSERTION do not split.
    /// </remarks>
    /// <param name="value">The license value.</param>
    /// <param name="identifiers">The identifiers in order when the value splits; otherwise empty.</param>
    /// <returns>True when the value splits into one or more identifiers.</returns>
    private static bool TryConjuncts(LicenseValue value, out List<LicenseExpression> identifiers)
    {
        identifiers = [];
        if (!value.IsExpression || !Collect(value.Expression!, identifiers))
        {
            identifiers = [];
            return false;
        }

        return true;

        // Walk the conjunction depth first and fail on anything that is not an identifier or a conjunction
        static bool Collect(LicenseExpression node, List<LicenseExpression> found)
        {
            switch (node)
            {
                case { IsSingleListedId: true } or { IsSingleLicenseRef: true }:
                    found.Add(node);
                    return true;
                case CompoundExpression { Operator: LicenseOperator.And } compound:
                    return Collect(compound.Left, found) && Collect(compound.Right, found);
                default:
                    return false;
            }
        }
    }

    /// <summary>
    ///     Creates the license entry of one license value.
    /// </summary>
    /// <param name="model">The model (for license texts).</param>
    /// <param name="value">The license value.</param>
    /// <param name="acknowledgement"><c>declared</c> or <c>concluded</c>.</param>
    /// <param name="provenance">The provenance of a concluded value, or null.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <param name="written">
    ///     The listed identifiers whose text an earlier entry of the component carries; the entry adds its own when it
    ///     names a listed identifier of which the component has a text. Null for an entry that never carries a text (a
    ///     file's).
    /// </param>
    /// <param name="owner">The component that carries the entry; only its own text is ever attached (decision D84).</param>
    /// <returns>The entry, or null for NOASSERTION.</returns>
    private static CdxLicenseChoice? LicenseEntry(
        SbomModel model,
        LicenseValue value,
        string acknowledgement,
        LicenseProvenance? provenance,
        DiagnosticList diagnostics,
        ISet<string>? written = null,
        ModelComponent? owner = null)
    {
        var provenanceProperties = provenance is { } p
            ? new List<CdxProperty> { Prop(PropertyNames.LicenseProvenance, FormatText.Provenance(p)) }
            : null;

        switch (value.Kind)
        {
            case LicenseValueKind.NoAssertion:
                return null;

            case LicenseValueKind.None:
                // CycloneDX has no NONE keyword; a named license "NONE" keeps the statement
                return new CdxLicenseChoice
                {
                    License = new CdxLicense { Name = LicenseValue.NoneText, Acknowledgement = acknowledgement },
                };

            default:
                break;
        }

        var expression = value.Expression!;
        if (expression.IsSingleListedId)
        {
            // A listed identifier carries the text that its component has for it, for example one a decoration took
            // from a license file of the package. The text belongs to that component only: another component with the
            // same identifier gets none (decisions D77 and D84)
            var id = expression.ToString();
            var listedText = written != null && owner != null &&
                             model.GetLicenseText(owner, id) is { } own &&
                             written.Add(id)
                ? own
                : null;
            return new CdxLicenseChoice
            {
                License = new CdxLicense
                {
                    Id = id,
                    Text = listedText == null ? null : new CdxAttachedText { Content = listedText, ContentType = PlainText },
                    Acknowledgement = acknowledgement,
                    Properties = provenanceProperties,
                },
            };
        }

        if (expression.IsSingleLicenseRef)
        {
            // A single license reference keeps its text
            var text = model.ExtractedLicenses.TryGetValue(expression.ToString(), out var extracted) ? extracted.Text : null;
            return new CdxLicenseChoice
            {
                License = new CdxLicense
                {
                    Name = expression.ToString(),
                    Text = text == null ? null : new CdxAttachedText { Content = text, ContentType = PlainText },
                    Acknowledgement = acknowledgement,
                    Properties = provenanceProperties,
                },
            };
        }

        // A compound expression cannot carry the texts of its license references
        var lostTexts = expression.GetLicenseRefs()
            .Count(r => model.ExtractedLicenses.TryGetValue(r, out var e) && e.Text != null);
        diagnostics.Add("SBM2004", null, lostTexts, expression.ToString());
        return new CdxLicenseChoice { Expression = expression.ToString(), Acknowledgement = acknowledgement };
    }

    /// <summary>
    ///     Writes one dependency entry per component, including the subject and components without dependencies.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="graph">The relationship index.</param>
    /// <returns>The dependency entries, or null when there are no components.</returns>
    private static List<CdxDependency>? WriteDependencies(SbomModel model, Graph graph)
    {
        var entries = model.Components.Keys.Select(key =>
        {
            // Contained components are dependencies of their container too (decision D14)
            var targets = graph.DependencyTargets(key);
            return new CdxDependency
            {
                Ref = key,
                DependsOn = targets.Count == 0 ? null : targets,
            };
        }).ToList();
        return entries.Count > 0 ? entries : null;
    }

    /// <summary>
    ///     Writes the completeness statements as compositions: one per (aggregate, kind) group (decision D20).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="graph">The relationship index.</param>
    /// <returns>The compositions in the order complete, incomplete, unknown; assemblies before dependencies.</returns>
    private static List<CdxComposition> WriteCompositions(SbomModel model, Graph graph)
    {
        var result = new List<CdxComposition>();
        foreach (var completeness in new[] { Completeness.Complete, Completeness.Incomplete, Completeness.Unknown })
        {
            var aggregate = completeness switch
            {
                Completeness.Complete => "complete",
                Completeness.Incomplete => "incomplete",
                _ => "unknown",
            };

            // Content completeness of containers, and of components with a known content statement
            var assemblies = model.Components.Values
                .Where(c => c.ContentCompleteness == completeness &&
                            (completeness != Completeness.Unknown || graph.IsContainer(c.Key)))
                .Select(c => c.Key)
                .ToList();
            if (assemblies.Count > 0)
            {
                result.Add(new CdxComposition { Aggregate = aggregate, Assemblies = assemblies });
            }

            var dependencies = model.Components.Values
                .Where(c => c.DependencyCompleteness == completeness)
                .Select(c => c.Key)
                .ToList();
            if (dependencies.Count > 0)
            {
                result.Add(new CdxComposition { Aggregate = aggregate, Dependencies = dependencies });
            }
        }

        return result;
    }

    /// <summary>
    ///     Sets the scope of a dependency target from the scopes of the edges that reach it.
    /// </summary>
    /// <remarks>
    ///     A component that any runtime edge (or a contains edge) reaches is <c>required</c>; otherwise it is
    ///     <c>excluded</c> with the property naming build or development. CycloneDX has one scope per component, so
    ///     a component reached with different scopes is reported (SBM2008).
    /// </remarks>
    /// <param name="component">The CycloneDX component.</param>
    /// <param name="key">The component key.</param>
    /// <param name="graph">The relationship index.</param>
    /// <param name="properties">The component properties.</param>
    private static void AddScope(CdxComponent component, string key, Graph graph, List<CdxProperty> properties)
    {
        if (!graph.IncomingScopes.TryGetValue(key, out var scopes))
        {
            return;
        }

        if (scopes.Count > 1)
        {
            graph.Diagnostics.Add("SBM2008", null, 1, key);
        }

        if (scopes.Contains(DependencyScope.Runtime))
        {
            component.Scope = "required";
            return;
        }

        component.Scope = "excluded";
        properties.Add(Prop(
            PropertyNames.DependencyScope,
            scopes.Contains(DependencyScope.Build) ? "build" : "development"));
    }

    /// <summary>
    ///     Adds the BSI taxonomy properties for the known values.
    /// </summary>
    /// <param name="properties">The properties.</param>
    /// <param name="fileName">The file name, or null.</param>
    /// <param name="classification">The classification.</param>
    private static void AddBsiProperties(List<CdxProperty> properties, string? fileName, BsiClass classification)
    {
        if (fileName != null)
        {
            properties.Add(Prop(PropertyNames.BsiFilename, fileName));
        }

        if (classification.Executable is { } executable)
        {
            properties.Add(Prop(PropertyNames.BsiExecutable, executable ? PropertyNames.Executable : PropertyNames.NonExecutable));
        }

        if (classification.Archive is { } archive)
        {
            properties.Add(Prop(PropertyNames.BsiArchive, archive ? PropertyNames.Archive : PropertyNames.NoArchive));
        }

        if (classification.Structured is { } structured)
        {
            properties.Add(Prop(PropertyNames.BsiStructured, structured ? PropertyNames.Structured : PropertyNames.Unstructured));
        }
    }

    /// <summary>
    ///     Maps a model kind to a CycloneDX type, adding the kind property where the type differs.
    /// </summary>
    /// <param name="kind">The model kind.</param>
    /// <param name="properties">The properties.</param>
    /// <returns>The CycloneDX type in its specification spelling.</returns>
    private static string MapKind(ComponentKind kind, List<CdxProperty> properties)
    {
        switch (kind)
        {
            case ComponentKind.Archive:
                properties.Add(Prop(PropertyNames.Kind, "archive"));
                return "library";
            case ComponentKind.Other:
                properties.Add(Prop(PropertyNames.Kind, "other"));
                return "library";
            default:
                return kind switch
                {
                    ComponentKind.Application => "application",
                    ComponentKind.Framework => "framework",
                    ComponentKind.Container => "container",
                    ComponentKind.OperatingSystem => "operating-system",
                    ComponentKind.Device => "device",
                    ComponentKind.DeviceDriver => "device-driver",
                    ComponentKind.Firmware => "firmware",
                    ComponentKind.Platform => "platform",
                    ComponentKind.MachineLearningModel => "machine-learning-model",
                    ComponentKind.Data => "data",
                    ComponentKind.CryptographicAsset => "cryptographic-asset",
                    ComponentKind.File => "file",
                    _ => "library",
                };
        }
    }

    /// <summary>
    ///     Maps a lifecycle phase.
    /// </summary>
    /// <param name="phase">The model phase.</param>
    /// <returns>The CycloneDX phase in its specification spelling.</returns>
    internal static string MapPhase(ModelLifecyclePhase phase) => phase switch
    {
        ModelLifecyclePhase.Design => "design",
        ModelLifecyclePhase.PreBuild => "pre-build",
        ModelLifecyclePhase.PostBuild => "post-build",
        ModelLifecyclePhase.Operations => "operations",
        ModelLifecyclePhase.Discovery => "discovery",
        ModelLifecyclePhase.Decommission => "decommission",
        _ => "build",
    };

    /// <summary>
    ///     Maps the hashes of a collection, in the canonical algorithm order.
    /// </summary>
    /// <param name="hashes">The hashes.</param>
    /// <returns>The CycloneDX hashes, or null when there are none.</returns>
    private static List<CdxHash>? WriteHashes(ContentHashes hashes) =>
        hashes.Count == 0
            ? null
            : hashes.Select(h => new CdxHash { Alg = MapAlgorithm(h.Key), Content = h.Value }).ToList();

    /// <summary>
    ///     Maps a neutral hash algorithm (every neutral algorithm exists in CycloneDX 1.6).
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>The CycloneDX algorithm in its specification spelling.</returns>
    private static string MapAlgorithm(HashAlgorithmId algorithm) => algorithm switch
    {
        HashAlgorithmId.Md5 => "MD5",
        HashAlgorithmId.Sha1 => "SHA-1",
        HashAlgorithmId.Sha256 => "SHA-256",
        HashAlgorithmId.Sha384 => "SHA-384",
        HashAlgorithmId.Sha512 => "SHA-512",
        HashAlgorithmId.Sha3_256 => "SHA3-256",
        HashAlgorithmId.Sha3_384 => "SHA3-384",
        HashAlgorithmId.Sha3_512 => "SHA3-512",
        HashAlgorithmId.Blake2b256 => "BLAKE2b-256",
        HashAlgorithmId.Blake2b384 => "BLAKE2b-384",
        HashAlgorithmId.Blake2b512 => "BLAKE2b-512",
        _ => "BLAKE3",
    };
    /// <summary>
    ///     Writes a party as an organizational entity with its URL and email contact.
    /// </summary>
    /// <param name="party">The party.</param>
    /// <returns>The entity.</returns>
    private static CdxOrganizationalEntity WriteEntity(Party party) => new()
    {
        Name = party.Name,
        Url = party.Url == null ? null : [party.Url],
        Contact = party.Email == null ? null : [new CdxOrganizationalContact { Email = party.Email }],
    };

    /// <summary>
    ///     Adds an external reference when the address is known.
    /// </summary>
    /// <param name="references">The references.</param>
    /// <param name="type">The reference type.</param>
    /// <param name="url">The address, or null.</param>
    private static void AddReference(List<CdxExternalReference> references, string type, string? url)
    {
        if (url != null)
        {
            references.Add(new CdxExternalReference { Type = type, Url = url });
        }
    }

    /// <summary>
    ///     Removes the source-distribution reference that the writer adds when a restored one repeats it.
    /// </summary>
    /// <param name="references">The references.</param>
    /// <returns>The references without repeats, in their order.</returns>
    private static List<CdxExternalReference> WithoutRepeats(List<CdxExternalReference> references)
    {
        // Only the source-distribution reference that the writer adds can repeat a restored one; any other reference,
        // and a reference with hashes, a comment or members that the type does not declare, is kept as it is
        var seen = new HashSet<string?>();
        return references
            .Where(r => r.Type != "source-distribution" || r.Hashes != null || r.Comment != null || r.Extensions != null || seen.Add(r.Url))
            .ToList();
    }

    /// <summary>
    ///     Creates a property.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The property.</returns>
    private static CdxProperty Prop(string name, string value) => new() { Name = name, Value = value };

    /// <summary>
    ///     Adds the <c>sbommark:relationshipComments</c> property for the relationships that start at a component and
    ///     have a comment (decision D59): a CycloneDX dependency has no comment field.
    /// </summary>
    /// <remarks>
    ///     The value is a JSON array of objects with the members <c>kind</c>, <c>to</c> and <c>comment</c>, in the
    ///     order of the target key, kind and comment, so identical models give identical text.
    /// </remarks>
    /// <param name="properties">The component properties, extended in place.</param>
    /// <param name="key">The component key.</param>
    /// <param name="model">The model.</param>
    private static void AddRelationshipComments(List<CdxProperty> properties, string key, SbomModel model)
    {
        var commented = model.Relationships
            .Where(r => r.From == key && r.Comment != null)
            .Select(r => (r.To, Kind: FormatText.RelationshipKindText(r.Kind), Comment: r.Comment!))
            .Distinct()
            .OrderBy(r => r.To, StringComparer.Ordinal)
            .ThenBy(r => r.Kind, StringComparer.Ordinal)
            .ThenBy(r => r.Comment, StringComparer.Ordinal)
            .ToList();
        if (commented.Count == 0)
        {
            return;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartArray();
            foreach (var (to, kind, comment) in commented)
            {
                writer.WriteStartObject();
                writer.WriteString("kind", kind);
                writer.WriteString("to", to);
                writer.WriteString("comment", comment);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        properties.Add(Prop(PropertyNames.RelationshipComments, System.Text.Encoding.UTF8.GetString(stream.ToArray())));
    }

    /// <summary>
    ///     Orders properties by name, then value.
    /// </summary>
    /// <param name="properties">The properties.</param>
    /// <returns>The ordered properties, or null when there are none.</returns>
    private static List<CdxProperty>? SortProperties(List<CdxProperty> properties) =>
        properties.Count == 0
            ? null
            : properties
                .OrderBy(p => p.Name, StringComparer.Ordinal)
                .ThenBy(p => p.Value, StringComparer.Ordinal)
                .ToList();

    /// <summary>
    ///     Converts a timestamp to a UTC <see cref="DateTime"/> in whole seconds.
    /// </summary>
    /// <param name="timestamp">The timestamp.</param>
    /// <returns>The truncated UTC time.</returns>
    internal static DateTime WholeSecondsUtc(DateTimeOffset timestamp)
    {
        var ticks = timestamp.UtcTicks;
        return new DateTime(ticks - (ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
    }

    /// <summary>
    ///     Gets the last segment of a package-relative path.
    /// </summary>
    /// <param name="path">The path with '/' separators.</param>
    /// <returns>The leaf name.</returns>
    internal static string LeafName(string path) => path.Substring(path.LastIndexOf('/') + 1);

    /// <summary>
    ///     The schema address that a restored <c>$schema</c> member gets, because the writer always writes 1.6.
    /// </summary>
#pragma warning disable S5332 // The CycloneDX schema address is an identifier, not a request address
    private const string SchemaAddress = "http://cyclonedx.org/schema/bom-1.6.schema.json";
#pragma warning restore S5332

    /// <summary>
    ///     Restores the extension bag of a component or file into its CycloneDX object (decision D21).
    /// </summary>
    /// <remarks>
    ///     The unmapped properties and external references join the written ones; every other member is restored as
    ///     it was. A signature is kept only when the save leaves the document unchanged (SBM2017 otherwise).
    /// </remarks>
    /// <param name="graph">The relationship index, which says whether bags are restored.</param>
    /// <param name="bag">The bag of the element, or null.</param>
    /// <param name="target">The CycloneDX object being written.</param>
    /// <param name="properties">The properties of the object, extended in place.</param>
    /// <param name="references">The external references of the object, extended in place.</param>
    private static void ApplyComponentBag(
        Graph graph,
        ExtensionBag? bag,
        CdxComponent target,
        List<CdxProperty> properties,
        List<CdxExternalReference> references)
    {
        if (!graph.Restore || bag == null)
        {
            return;
        }

        var members = new List<KeyValuePair<string, string>>();
        foreach (var member in bag.Members)
        {
            switch (member.Key)
            {
                case "properties":
                    properties.AddRange(BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxProperty) ?? []);
                    break;
                case "externalReferences":
                    references.AddRange(BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxExternalReference) ?? []);
                    break;
                case FormatText.Signature when !graph.KeepSignature:
                    graph.Diagnostics.Add("SBM2017", target.BomRef);
                    break;
                default:
                    members.Add(member);
                    break;
            }
        }

        target.Extensions = BagJson.Merge(members, target.Extensions);
    }

    /// <summary>
    ///     Restores the <c>metadata/</c> members of the document bag into the metadata (decision D21).
    /// </summary>
    /// <param name="metadata">The metadata being written.</param>
    /// <param name="graph">The relationship index, which says whether bags are restored.</param>
    private static void ApplyMetadataBag(CdxMetadata metadata, Graph graph)
    {
        if (!graph.Restore || graph.Model.Extensions == null)
        {
            return;
        }

        const string prefix = "metadata/";
        const string toolsPrefix = "metadata/tools/";
        foreach (var member in graph.Model.Extensions.Members.Where(m => m.Key.StartsWith(prefix, StringComparison.Ordinal)))
        {
            var name = member.Key.Substring(prefix.Length);
            if (member.Key.StartsWith(toolsPrefix, StringComparison.Ordinal))
            {
                ApplyToolsMember(metadata, member.Key.Substring(toolsPrefix.Length), member.Value);
                continue;
            }

            switch (name)
            {
                case "licenses":
                    metadata.Licenses = BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxLicenseChoice);
                    break;
                case "supplier":
                    ApplyMetadataSupplier(metadata, member.Value, graph);
                    break;
                case "properties":
                    metadata.Properties = (metadata.Properties ?? [])
                        .Concat(BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxProperty) ?? [])
                        .ToList();
                    break;
                case "lifecycles":
                    metadata.Lifecycles = (metadata.Lifecycles ?? [])
                        .Concat(BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxLifecycle) ?? [])
                        .ToList();
                    break;
                default:
                    metadata.Extensions = BagJson.Merge([new KeyValuePair<string, string>(name, member.Value)], metadata.Extensions);
                    break;
            }
        }
    }

    /// <summary>
    ///     Restores one <c>metadata/tools/</c> member of the document bag into the tools of the metadata.
    /// </summary>
    /// <param name="metadata">The metadata being written.</param>
    /// <param name="toolsMember">The member name below <c>metadata/tools/</c>.</param>
    /// <param name="value">The kept JSON of the member.</param>
    private static void ApplyToolsMember(CdxMetadata metadata, string toolsMember, string value)
    {
        if (toolsMember == "components" && metadata.Tools?.Components == null)
        {
            return;
        }

        metadata.Tools ??= new CdxTools();
        if (toolsMember == "services")
        {
            metadata.Tools.Services = BagJson.Element(value).EnumerateArray().ToList();
        }
        else if (toolsMember == "components")
        {
            // A tool that is still in the model gets its source component back
            var sources = BagJson.Deserialize(value, CycloneDxJsonContext.Default.ListCdxComponent) ?? [];
            metadata.Tools.Components = (metadata.Tools.Components ?? [])
                .Select(t => sources.Find(s => s.Name == t.Name && s.Version == t.Version) ?? t)
                .ToList();
        }
        else
        {
            metadata.Tools.Extensions = BagJson.Merge([new KeyValuePair<string, string>(toolsMember, value)], metadata.Tools.Extensions);
        }
    }

    /// <summary>
    ///     Restores the kept <c>metadata/supplier</c> entity while it still describes the subject supplier.
    /// </summary>
    /// <param name="metadata">The metadata being written.</param>
    /// <param name="value">The kept JSON of the supplier.</param>
    /// <param name="graph">The relationship index, which holds the model.</param>
    private static void ApplyMetadataSupplier(CdxMetadata metadata, string value, Graph graph)
    {
        // The source entity replaces the written one while it still describes the subject supplier
        var source = BagJson.Deserialize(value, CycloneDxJsonContext.Default.CdxOrganizationalEntity);
        var supplier = graph.Model.Subject?.Supplier;
        var read = supplier == null ? null : CycloneDxReader.ReadParty(source, supplier.Kind);
        if (read != null && read.Name == supplier!.Name && read.Url == supplier.Url && read.Email == supplier.Email)
        {
            metadata.Supplier = source;
        }
    }

    /// <summary>
    ///     Restores the document-level members of the document bag into the document (decision D21).
    /// </summary>
    /// <remarks>
    ///     The residual compositions are appended and the residual dependency entries are merged into the written
    ///     entry of the same reference; an entry whose component is gone is dropped (SBM2016). The signature is kept
    ///     only when the save leaves the document unchanged (SBM2017 otherwise), and a <c>$schema</c> member names the
    ///     1.6 schema.
    /// </remarks>
    /// <param name="bom">The document being written.</param>
    /// <param name="graph">The relationship index, which says whether bags are restored.</param>
    private static void ApplyDocumentBag(CdxBom bom, Graph graph)
    {
        var bag = graph.Model.Extensions;
        if (!graph.Restore || bag == null)
        {
            return;
        }

        var members = new List<KeyValuePair<string, string>>();
        foreach (var member in bag.Members.Where(m => !m.Key.StartsWith("metadata/", StringComparison.Ordinal)))
        {
            switch (member.Key)
            {
                case "properties":
                    bom.Properties = BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxProperty);
                    break;
                case "externalReferences":
                    bom.ExternalReferences = BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxExternalReference);
                    break;
                case "compositions":
                    bom.Compositions = (bom.Compositions ?? [])
                        .Concat(BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxComposition) ?? [])
                        .ToList();
                    break;
                case "dependencies":
                    MergeDependencies(bom, BagJson.Deserialize(member.Value, CycloneDxJsonContext.Default.ListCdxDependency) ?? [], graph);
                    break;
                case FormatText.Signature when !graph.KeepSignature:
                    graph.Diagnostics.Add("SBM2017", "document");
                    break;
                case "$schema":
                    members.Add(new KeyValuePair<string, string>(member.Key, "\"" + SchemaAddress + "\""));
                    break;
                default:
                    members.Add(member);
                    break;
            }
        }

        bom.Extensions = BagJson.Merge(members, bom.Extensions);
    }

    /// <summary>
    ///     Merges the residual dependency entries (provided elements and extra members) into the written entries.
    /// </summary>
    /// <param name="bom">The document being written.</param>
    /// <param name="residual">The residual entries.</param>
    /// <param name="graph">The relationship index, which carries the diagnostics.</param>
    private static void MergeDependencies(CdxBom bom, List<CdxDependency> residual, Graph graph)
    {
        foreach (var entry in residual)
        {
            var written = bom.Dependencies?.Find(d => d.Ref == entry.Ref);
            if (written == null)
            {
                graph.Diagnostics.Add("SBM2016", null, 1, entry.Ref);
                continue;
            }

            written.Provides = entry.Provides;
            written.Extensions = entry.Extensions;
        }
    }
    /// <summary>
    ///     An index of the model relationships that the writer needs.
    /// </summary>
    private sealed class Graph
    {
        /// <summary>
        ///     The model.
        /// </summary>
        private readonly SbomModel _model;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Graph"/> class.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <param name="diagnostics">The diagnostics.</param>
        /// <param name="restore">True when the extension bags are restored.</param>
        /// <param name="keepSignature">True when a signature in the bags is kept.</param>
        public Graph(SbomModel model, DiagnosticList diagnostics, bool restore, bool keepSignature)
        {
            _model = model;
            Diagnostics = diagnostics;
            Restore = restore;
            KeepSignature = keepSignature;

            // Files nest under their first container; a further container is reported (SBM2007)
            foreach (var group in model.Relationships
                         .Where(r => r.Kind == RelationshipKind.Contains && model.Files.ContainsKey(r.To))
                         .GroupBy(r => r.To, StringComparer.Ordinal))
            {
                var containers = group.Select(r => r.From).Distinct(StringComparer.Ordinal).ToList();
                FileParent[group.Key] = containers[0];
                if (containers.Count > 1)
                {
                    diagnostics.Add("SBM2007", null, 1, group.Key);
                }
            }

            // Components that a component contains (bundled components, decision D14)
            foreach (var r in model.Relationships.Where(r =>
                         r.Kind == RelationshipKind.Contains && model.Components.ContainsKey(r.To)))
            {
                Add(ComponentParents, r.To, r.From);
            }

            // The components that a component is derived from; each is also a dependency entry (decision D59)
            foreach (var r in model.Relationships.Where(r =>
                         r.Kind == RelationshipKind.DerivedFrom && model.Components.ContainsKey(r.To)))
            {
                Add(Ancestors, r.From, r.To);
            }

            // The scopes of the edges that reach each component; a contains edge ships the target
            foreach (var r in model.Relationships.Where(r => model.Components.ContainsKey(r.To)))
            {
                var scope = r.Kind == RelationshipKind.Contains ? DependencyScope.Runtime : r.Scope ?? DependencyScope.Runtime;
                if (!IncomingScopes.TryGetValue(r.To, out var scopes))
                {
                    scopes = [];
                    IncomingScopes[r.To] = scopes;
                }

                scopes.Add(scope);
            }
        }

        /// <summary>
        ///     Gets the model.
        /// </summary>
        public SbomModel Model => _model;

        /// <summary>
        ///     Gets the diagnostics.
        /// </summary>
        public DiagnosticList Diagnostics { get; }

        /// <summary>
        ///     Gets whether the extension bags are restored (a save in the family of the source).
        /// </summary>
        public bool Restore { get; }

        /// <summary>
        ///     Gets whether a signature in the bags is kept (an unchanged save).
        /// </summary>
        public bool KeepSignature { get; }

        /// <summary>
        ///     Gets the container of each contained file.
        /// </summary>
        public Dictionary<string, string> FileParent { get; } = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     Gets the containers of each contained component, in ordinal order.
        /// </summary>
        public Dictionary<string, SortedSet<string>> ComponentParents { get; } = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     Gets the components that each component is derived from, in ordinal order.
        /// </summary>
        public Dictionary<string, SortedSet<string>> Ancestors { get; } = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     Gets the scopes of the edges that reach each component.
        /// </summary>
        public Dictionary<string, SortedSet<DependencyScope>> IncomingScopes { get; } = [with(StringComparer.Ordinal)];

        /// <summary>
        ///     Gets the keys of the files nested in a component, in ordinal order.
        /// </summary>
        /// <param name="key">The component key.</param>
        /// <returns>The file keys.</returns>
        public IEnumerable<string> FilesOf(string key) =>
            FileParent.Where(p => p.Value == key).Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal);

        /// <summary>
        ///     Checks whether a component contains anything.
        /// </summary>
        /// <param name="key">The component key.</param>
        /// <returns>True when a contains edge starts at the component.</returns>
        public bool IsContainer(string key) =>
            _model.Relationships.Exists(r => r.Kind == RelationshipKind.Contains && r.From == key);

        /// <summary>
        ///     Gets the dependency targets of a component: its depends-on targets, contained components and the
        ///     components it is derived from.
        /// </summary>
        /// <param name="key">The component key.</param>
        /// <returns>The target keys in ordinal order.</returns>
        public List<string> DependencyTargets(string key) =>
            _model.Relationships
                .Where(r => r.From == key && _model.Components.ContainsKey(r.To))
                .Select(r => r.To)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToList();

        /// <summary>
        ///     Adds a value to a set in a dictionary.
        /// </summary>
        /// <param name="map">The dictionary.</param>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        private static void Add(Dictionary<string, SortedSet<string>> map, string key, string value)
        {
            if (!map.TryGetValue(key, out var set))
            {
                set = [with(StringComparer.Ordinal)];
                map[key] = set;
            }

            set.Add(value);
        }
    }
}
