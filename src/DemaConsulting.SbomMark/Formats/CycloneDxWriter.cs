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


using CycloneDX;
using CycloneDX.Json;
using CycloneDX.Models;
using DemaConsulting.SbomMark.Model;
using CdxHashAlgorithm = CycloneDX.Models.Hash.HashAlgorithm;
using LibraryComponent = CycloneDX.Models.Component;
using ModelComponent = DemaConsulting.SbomMark.Model.Component;
using ModelLifecyclePhase = DemaConsulting.SbomMark.Model.LifecyclePhase;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Writes the neutral model as CycloneDX 1.6 JSON, natively and according to the mapping of the Formats design.
/// </summary>
/// <remarks>
///     <para>
///         The writer builds a CycloneDX.Core object model from the neutral model and serializes it with the library;
///         it never converts from SPDX and never writes below 1.6 (the library drops data silently when it
///         downgrades, experiment E7). Files are nested under their container, bundled components stay at top level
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
    ///     Writes a model as CycloneDX 1.6 JSON text.
    /// </summary>
    /// <param name="model">The canonical model. Must not be null.</param>
    /// <param name="identity">The serial number and version to write. Must not be null.</param>
    /// <param name="diagnostics">The list that receives one warning per kind of dropped data. Must not be null.</param>
    /// <returns>The JSON text as the library writes it (normalize it with <see cref="JsonOutput"/>).</returns>
    public static string Write(SbomModel model, SbomIdentity identity, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var graph = new Graph(model, diagnostics);
        var bom = new Bom
        {
            SpecVersion = SpecificationVersion.v1_6,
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
                .Select(f => WriteFile(model, f, null, diagnostics)))
            .ToList();
        bom.Components = topLevel.Count > 0 ? topLevel : null;

        // The dependency graph and the completeness statements
        bom.Dependencies = WriteDependencies(model, graph);
        var compositions = WriteCompositions(model, graph);
        bom.Compositions = compositions.Count > 0 ? compositions : null;

        // Comments on relationships have no CycloneDX field
        diagnostics.Add("SBM2002", null, model.Relationships.Count(r => r.Comment != null), null);
        FormatText.ReportUnmapped(model, diagnostics);
        return Serializer.Serialize(bom);
    }

    /// <summary>
    ///     Writes the document metadata: timestamp, lifecycle, tools, creators, subject and context.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="graph">The relationship index.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The metadata.</returns>
    private static Metadata WriteMetadata(SbomModel model, Graph graph, DiagnosticList diagnostics)
    {
        var creation = model.Creation;
        var metadata = new Metadata
        {
            Timestamp = model.Timestamp is { } timestamp ? WholeSecondsUtc(timestamp) : null,
            Lifecycles = creation.Lifecycle is { } phase ? [new Lifecycles { Phase = MapPhase(phase) }] : null,
        };

        // Tools are application components (the 1.5 and later form; the legacy array is never written)
        if (creation.Tools.Count > 0)
        {
            metadata.Tools = new ToolChoices
            {
                Components = creation.Tools.Select(t => new LibraryComponent
                {
                    Type = LibraryComponent.Classification.Application,
                    Name = t.Name,
                    Version = t.Version,
                    Manufacturer = t.Vendor == null ? null : new OrganizationalEntity { Name = t.Vendor },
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
                .Select(p => new OrganizationalContact { Name = p.Name, Email = p.Email })
                .ToList();
        }

        // The generation context is a property; the free-text comment has no field
        if (creation.Context != null)
        {
            metadata.Properties = [new Property { Name = PropertyNames.GenerationContext, Value = creation.Context }];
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
    private static LibraryComponent WriteComponent(
        SbomModel model,
        ModelComponent component,
        Graph graph,
        DiagnosticList diagnostics)
    {
        var properties = new List<Property>();
        var result = new LibraryComponent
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
                : component.Originators.Select(p => new OrganizationalContact { Name = p.Name, Email = p.Email }).ToList(),
            Licenses = WriteLicenses(model, component, properties, diagnostics),
        };

        // Supplier provenance (decision D11) and kind
        if (component.Supplier?.Source == ValueSource.Inferred)
        {
            properties.Add(Prop(PropertyNames.SupplierSource, "inferred"));
        }

        if (component.Supplier?.Kind == PartyKind.Person)
        {
            properties.Add(Prop(PropertyNames.SupplierKind, "person"));
        }

        // Hashes; distribution hashes without an address stay in the component hashes
        var hashes = new ContentHashes();
        hashes.AddMissing(component.Hashes);
        var references = new List<ExternalReference>();
        if (component.Distribution is { } distribution)
        {
            if (distribution.Url != null)
            {
                references.Add(new ExternalReference
                {
                    Type = ExternalReference.ExternalReferenceType.Distribution,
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
        AddReference(references, ExternalReference.ExternalReferenceType.Vcs, component.SourceRepository);
        AddReference(references, ExternalReference.ExternalReferenceType.Website, component.Homepage);
        result.ExternalReferences = references.Count > 0 ? references : null;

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
        properties.AddRange(component.Properties.Select(p => Prop(p.Key, p.Value)));
        result.Properties = SortProperties(properties);

        // Files contained by this component are nested in it (decision D14)
        var files = graph.FilesOf(component.Key)
            .Select(f => WriteFile(model, model.Files[f], component, diagnostics))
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
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The CycloneDX component.</returns>
    private static LibraryComponent WriteFile(
        SbomModel model,
        FileEntry file,
        ModelComponent? container,
        DiagnosticList diagnostics)
    {
        var properties = new List<Property>();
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

        var license = LicenseEntry(model, file.ConcludedLicense, LicenseAcknowledgementEnumeration.Concluded, null, diagnostics);
        return new LibraryComponent
        {
            Type = LibraryComponent.Classification.File,
            BomRef = file.Key,
            Name = file.Path,
            Version = container?.Version,
            Supplier = container?.Supplier == null ? null : WriteEntity(container.Supplier),
            Manufacturer = container?.Manufacturer == null ? null : WriteEntity(container.Manufacturer),
            Hashes = WriteHashes(file.Hashes),
            Copyright = file.Copyright,
            Licenses = license == null ? null : [license],
            Properties = SortProperties(properties),
        };
    }

    /// <summary>
    ///     Writes the declared and concluded licenses under the CycloneDX 1.6 rules.
    /// </summary>
    /// <remarks>
    ///     A <c>licenses</c> array holds either license objects or exactly one expression. When a compound expression
    ///     would have to share the array, the concluded license is kept and the declared one dropped (SBM2003).
    /// </remarks>
    /// <param name="model">The model (for license texts).</param>
    /// <param name="component">The component.</param>
    /// <param name="properties">The component properties, which receive the provenance of a concluded expression.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The license entries, or null when there are none.</returns>
    private static List<LicenseChoice>? WriteLicenses(
        SbomModel model,
        ModelComponent component,
        List<Property> properties,
        DiagnosticList diagnostics)
    {
        var declared = LicenseEntry(model, component.DeclaredLicense, LicenseAcknowledgementEnumeration.Declared, null, diagnostics);
        var concluded = LicenseEntry(
            model,
            component.ConcludedLicense,
            LicenseAcknowledgementEnumeration.Concluded,
            component.ConcludedProvenance,
            diagnostics);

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
    ///     Creates the license entry of one license value.
    /// </summary>
    /// <param name="model">The model (for license texts).</param>
    /// <param name="value">The license value.</param>
    /// <param name="acknowledgement">Declared or concluded.</param>
    /// <param name="provenance">The provenance of a concluded value, or null.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The entry, or null for NOASSERTION.</returns>
    private static LicenseChoice? LicenseEntry(
        SbomModel model,
        LicenseValue value,
        LicenseAcknowledgementEnumeration acknowledgement,
        LicenseProvenance? provenance,
        DiagnosticList diagnostics)
    {
        var provenanceProperties = provenance is { } p
            ? new List<Property> { Prop(PropertyNames.LicenseProvenance, FormatText.Provenance(p)) }
            : null;

        switch (value.Kind)
        {
            case LicenseValueKind.NoAssertion:
                return null;

            case LicenseValueKind.None:
                // CycloneDX has no NONE keyword; a named license "NONE" keeps the statement
                return new LicenseChoice
                {
                    License = new License { Name = LicenseValue.NoneText, Acknowledgement = acknowledgement },
                };

            default:
                break;
        }

        var expression = value.Expression!;
        if (expression.IsSingleListedId)
        {
            return new LicenseChoice
            {
                License = new License
                {
                    Id = expression.ToString(),
                    Acknowledgement = acknowledgement,
                    Properties = provenanceProperties,
                },
            };
        }

        if (expression.IsSingleLicenseRef)
        {
            // A single license reference keeps its text
            var text = model.ExtractedLicenses.TryGetValue(expression.ToString(), out var extracted) ? extracted.Text : null;
            return new LicenseChoice
            {
                License = new License
                {
                    Name = expression.ToString(),
                    Text = text == null ? null : new AttachedText { Content = text, ContentType = PlainText },
                    Acknowledgement = acknowledgement,
                    Properties = provenanceProperties,
                },
            };
        }

        // A compound expression cannot carry the texts of its license references
        var lostTexts = expression.GetLicenseRefs()
            .Count(r => model.ExtractedLicenses.TryGetValue(r, out var e) && e.Text != null);
        diagnostics.Add("SBM2004", null, lostTexts, expression.ToString());
        return new LicenseChoice { Expression = expression.ToString(), Acknowledgement = acknowledgement };
    }

    /// <summary>
    ///     Writes one dependency entry per component, including the subject and components without dependencies.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="graph">The relationship index.</param>
    /// <returns>The dependency entries, or null when there are no components.</returns>
    private static List<Dependency>? WriteDependencies(SbomModel model, Graph graph)
    {
        var entries = model.Components.Keys.Select(key =>
        {
            // Contained components are dependencies of their container too (decision D14)
            var targets = graph.DependencyTargets(key);
            return new Dependency
            {
                Ref = key,
                Dependencies = targets.Count == 0 ? null : targets.Select(t => new Dependency { Ref = t }).ToList(),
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
    private static List<Composition> WriteCompositions(SbomModel model, Graph graph)
    {
        var result = new List<Composition>();
        foreach (var completeness in new[] { Completeness.Complete, Completeness.Incomplete, Completeness.Unknown })
        {
            var aggregate = completeness switch
            {
                Completeness.Complete => Composition.AggregateType.Complete,
                Completeness.Incomplete => Composition.AggregateType.Incomplete,
                _ => Composition.AggregateType.Unknown,
            };

            // Content completeness of containers, and of components with a known content statement
            var assemblies = model.Components.Values
                .Where(c => c.ContentCompleteness == completeness &&
                            (completeness != Completeness.Unknown || graph.IsContainer(c.Key)))
                .Select(c => c.Key)
                .ToList();
            if (assemblies.Count > 0)
            {
                result.Add(new Composition { Aggregate = aggregate, Assemblies = assemblies });
            }

            var dependencies = model.Components.Values
                .Where(c => c.DependencyCompleteness == completeness)
                .Select(c => c.Key)
                .ToList();
            if (dependencies.Count > 0)
            {
                result.Add(new Composition { Aggregate = aggregate, Dependencies = dependencies });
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
    private static void AddScope(LibraryComponent component, string key, Graph graph, List<Property> properties)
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
            component.Scope = LibraryComponent.ComponentScope.Required;
            return;
        }

        component.Scope = LibraryComponent.ComponentScope.Excluded;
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
    private static void AddBsiProperties(List<Property> properties, string? fileName, BsiClass classification)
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
    /// <returns>The CycloneDX type.</returns>
    private static LibraryComponent.Classification MapKind(ComponentKind kind, List<Property> properties)
    {
        switch (kind)
        {
            case ComponentKind.Archive:
                properties.Add(Prop(PropertyNames.Kind, "archive"));
                return LibraryComponent.Classification.Library;
            case ComponentKind.Other:
                properties.Add(Prop(PropertyNames.Kind, "other"));
                return LibraryComponent.Classification.Library;
            default:
                return kind switch
                {
                    ComponentKind.Application => LibraryComponent.Classification.Application,
                    ComponentKind.Framework => LibraryComponent.Classification.Framework,
                    ComponentKind.Container => LibraryComponent.Classification.Container,
                    ComponentKind.OperatingSystem => LibraryComponent.Classification.Operating_System,
                    ComponentKind.Device => LibraryComponent.Classification.Device,
                    ComponentKind.DeviceDriver => LibraryComponent.Classification.Device_Driver,
                    ComponentKind.Firmware => LibraryComponent.Classification.Firmware,
                    ComponentKind.Platform => LibraryComponent.Classification.Platform,
                    ComponentKind.MachineLearningModel => LibraryComponent.Classification.Machine_Learning_Model,
                    ComponentKind.Data => LibraryComponent.Classification.Data,
                    ComponentKind.CryptographicAsset => LibraryComponent.Classification.Cryptographic_Asset,
                    ComponentKind.File => LibraryComponent.Classification.File,
                    _ => LibraryComponent.Classification.Library,
                };
        }
    }

    /// <summary>
    ///     Maps a lifecycle phase.
    /// </summary>
    /// <param name="phase">The model phase.</param>
    /// <returns>The CycloneDX phase.</returns>
    private static Lifecycles.LifecyclePhase MapPhase(ModelLifecyclePhase phase) => phase switch
    {
        ModelLifecyclePhase.Design => Lifecycles.LifecyclePhase.Design,
        ModelLifecyclePhase.PreBuild => Lifecycles.LifecyclePhase.Pre_Build,
        ModelLifecyclePhase.PostBuild => Lifecycles.LifecyclePhase.Post_Build,
        ModelLifecyclePhase.Operations => Lifecycles.LifecyclePhase.Operations,
        ModelLifecyclePhase.Discovery => Lifecycles.LifecyclePhase.Discovery,
        ModelLifecyclePhase.Decommission => Lifecycles.LifecyclePhase.Decommission,
        _ => Lifecycles.LifecyclePhase.Build,
    };

    /// <summary>
    ///     Maps the hashes of a collection, in the canonical algorithm order.
    /// </summary>
    /// <param name="hashes">The hashes.</param>
    /// <returns>The CycloneDX hashes, or null when there are none.</returns>
    private static List<Hash>? WriteHashes(ContentHashes hashes) =>
        hashes.Count == 0
            ? null
            : hashes.Select(h => new Hash { Alg = MapAlgorithm(h.Key), Content = h.Value }).ToList();

    /// <summary>
    ///     Maps a neutral hash algorithm (every neutral algorithm exists in CycloneDX 1.6).
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>The CycloneDX algorithm.</returns>
    private static CdxHashAlgorithm MapAlgorithm(HashAlgorithmId algorithm) => algorithm switch
    {
        HashAlgorithmId.Md5 => CdxHashAlgorithm.MD5,
        HashAlgorithmId.Sha1 => CdxHashAlgorithm.SHA_1,
        HashAlgorithmId.Sha256 => CdxHashAlgorithm.SHA_256,
        HashAlgorithmId.Sha384 => CdxHashAlgorithm.SHA_384,
        HashAlgorithmId.Sha512 => CdxHashAlgorithm.SHA_512,
        HashAlgorithmId.Sha3_256 => CdxHashAlgorithm.SHA3_256,
        HashAlgorithmId.Sha3_384 => CdxHashAlgorithm.SHA3_384,
        HashAlgorithmId.Sha3_512 => CdxHashAlgorithm.SHA3_512,
        HashAlgorithmId.Blake2b256 => CdxHashAlgorithm.BLAKE2b_256,
        HashAlgorithmId.Blake2b384 => CdxHashAlgorithm.BLAKE2b_384,
        HashAlgorithmId.Blake2b512 => CdxHashAlgorithm.BLAKE2b_512,
        _ => CdxHashAlgorithm.BLAKE3,
    };

    /// <summary>
    ///     Writes a party as an organizational entity with its URL and email contact.
    /// </summary>
    /// <param name="party">The party.</param>
    /// <returns>The entity.</returns>
    private static OrganizationalEntity WriteEntity(Party party) => new()
    {
        Name = party.Name,
        Url = party.Url == null ? null : [party.Url],
        Contact = party.Email == null ? null : [new OrganizationalContact { Email = party.Email }],
    };

    /// <summary>
    ///     Adds an external reference when the address is known.
    /// </summary>
    /// <param name="references">The references.</param>
    /// <param name="type">The reference type.</param>
    /// <param name="url">The address, or null.</param>
    private static void AddReference(List<ExternalReference> references, ExternalReference.ExternalReferenceType type, string? url)
    {
        if (url != null)
        {
            references.Add(new ExternalReference { Type = type, Url = url });
        }
    }

    /// <summary>
    ///     Creates a property.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The property.</returns>
    private static Property Prop(string name, string value) => new() { Name = name, Value = value };

    /// <summary>
    ///     Orders properties by name, then value.
    /// </summary>
    /// <param name="properties">The properties.</param>
    /// <returns>The ordered properties, or null when there are none.</returns>
    private static List<Property>? SortProperties(List<Property> properties) =>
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
        public Graph(SbomModel model, DiagnosticList diagnostics)
        {
            _model = model;
            Diagnostics = diagnostics;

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
        ///     Gets the diagnostics.
        /// </summary>
        public DiagnosticList Diagnostics { get; }

        /// <summary>
        ///     Gets the container of each contained file.
        /// </summary>
        public Dictionary<string, string> FileParent { get; } = new(StringComparer.Ordinal);

        /// <summary>
        ///     Gets the containers of each contained component, in ordinal order.
        /// </summary>
        public Dictionary<string, SortedSet<string>> ComponentParents { get; } = new(StringComparer.Ordinal);

        /// <summary>
        ///     Gets the scopes of the edges that reach each component.
        /// </summary>
        public Dictionary<string, SortedSet<DependencyScope>> IncomingScopes { get; } = new(StringComparer.Ordinal);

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
        ///     Gets the dependency targets of a component: its depends-on targets and contained components.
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
                set = new SortedSet<string>(StringComparer.Ordinal);
                map[key] = set;
            }

            set.Add(value);
        }
    }
}
