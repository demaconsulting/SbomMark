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
using CycloneDX.Json;
using CycloneDX.Models;
using DemaConsulting.SbomMark.Model;
using CdxHashAlgorithm = CycloneDX.Models.Hash.HashAlgorithm;
using LibraryComponent = CycloneDX.Models.Component;
using ModelComponent = DemaConsulting.SbomMark.Model.Component;
using ModelLifecyclePhase = DemaConsulting.SbomMark.Model.LifecyclePhase;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     Reads CycloneDX 1.4, 1.5 and 1.6 JSON into the neutral model.
/// </summary>
/// <remarks>
///     <para>
///         The document is deserialized with CycloneDX.Core and mapped per the Formats design: the metadata component
///         is the subject, nested <c>file</c> components become files of their parent, other nested components are
///         contained by their parent, a dependency edge to a component that carries the <c>sbommark:containedBy</c>
///         hint of a container in an assembly composition reads as contains plus runtime depends-on (decision D14),
///         compositions give completeness (decision D20), licenses keep their acknowledgement and provenance, and the
///         BSI properties fill the BSI fields.
///     </para>
///     <para>
///         Data the model has no field for is counted per category in <see cref="SbomModel.UnmappedCounts"/> and
///         reported on save. Dangling references are dropped (SBM1101), duplicate <c>bom-ref</c> values are renamed
///         (SBM1102), and invalid license expressions become NOASSERTION (SBM1104). Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CycloneDxReader
{
    /// <summary>
    ///     Reads a detected CycloneDX document.
    /// </summary>
    /// <param name="detected">The detected format (CycloneDX 1.4 to 1.6) and the JSON text. Must not be null.</param>
    /// <param name="diagnostics">The list that receives the load diagnostics. Must not be null.</param>
    /// <returns>The loaded model (not yet canonicalized).</returns>
    /// <exception cref="System.Text.Json.JsonException">
    ///     Thrown when the JSON does not match the CycloneDX object model.
    /// </exception>
    public static SbomModel Read(DetectedFormat detected, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var bom = Serializer.Deserialize(detected.Json);
        var model = new SbomModel
        {
            Origin = ModelOrigin.Loaded,
            SourceFormat = detected.Format,
            SourceIdentity = new SourceIdentity { SerialNumber = bom.SerialNumber, CycloneDxVersion = bom.Version },
        };
        var context = new ReadContext(model, diagnostics);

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

        // Compositions first: the assembly compositions decide how dependency edges read
        foreach (var composition in bom.Compositions ?? [])
        {
            context.ReadComposition(composition);
        }

        foreach (var dependency in bom.Dependencies ?? [])
        {
            context.ReadDependency(dependency);
        }

        CountUnmapped(bom, model);
        return model;
    }

    /// <summary>
    ///     Reads the document metadata: timestamp, lifecycle, tools, creators, manufacture, supplier and context.
    /// </summary>
    /// <param name="metadata">The metadata.</param>
    /// <param name="model">The model.</param>
    /// <param name="subjectKey">The subject key, or null.</param>
    private static void ReadMetadata(Metadata metadata, SbomModel model, string? subjectKey)
    {
        var creation = model.Creation;
        model.Timestamp = metadata.Timestamp is { } timestamp ? FormatText.WholeSeconds(timestamp) : null;
        creation.Lifecycle = metadata.Lifecycles?.FirstOrDefault(l => l.Phase != null)?.Phase is { } phase
            ? MapPhase(phase)
            : null;

        // Tools: the legacy array (1.4) and the 1.5 and later components; tool services are unmapped
        var tools = metadata.Tools;
        creation.Tools.AddRange((tools?.Tools ?? [])
            .Where(t => !string.IsNullOrEmpty(t.Name))
            .Select(t => new ToolInfo { Name = t.Name, Version = t.Version, Vendor = t.Vendor }));
        creation.Tools.AddRange((tools?.Components ?? [])
            .Where(c => !string.IsNullOrEmpty(c.Name))
            .Select(c => new ToolInfo
            {
                Name = c.Name,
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
#pragma warning disable CS0618 // The deprecated manufacture field is read on purpose (Formats design)
            subject.Manufacturer ??= ReadParty(metadata.Manufacture, PartyKind.Organization);
#pragma warning restore CS0618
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
    private static void CountUnmapped(Bom bom, SbomModel model)
    {
        model.CountUnmapped("services", bom.Services?.Count ?? 0);
        model.CountUnmapped("vulnerabilities", bom.Vulnerabilities?.Count ?? 0);
        model.CountUnmapped("annotations", bom.Annotations?.Count ?? 0);
        model.CountUnmapped("formulation", bom.Formulation?.Count ?? 0);
        model.CountUnmapped("declarations", bom.Declarations == null ? 0 : 1);
        model.CountUnmapped("definitions", bom.Definitions == null ? 0 : 1);
        model.CountUnmapped("signature", bom.Signature == null ? 0 : 1);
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
    private static Party? ReadParty(OrganizationalEntity? entity, PartyKind kind)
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
    private static ModelLifecyclePhase MapPhase(Lifecycles.LifecyclePhase phase) => phase switch
    {
        Lifecycles.LifecyclePhase.Design => ModelLifecyclePhase.Design,
        Lifecycles.LifecyclePhase.Pre_Build => ModelLifecyclePhase.PreBuild,
        Lifecycles.LifecyclePhase.Post_Build => ModelLifecyclePhase.PostBuild,
        Lifecycles.LifecyclePhase.Operations => ModelLifecyclePhase.Operations,
        Lifecycles.LifecyclePhase.Discovery => ModelLifecyclePhase.Discovery,
        Lifecycles.LifecyclePhase.Decommission => ModelLifecyclePhase.Decommission,
        _ => ModelLifecyclePhase.Build,
    };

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
        ///     The containers that each component names in its <c>sbommark:containedBy</c> properties.
        /// </summary>
        private readonly Dictionary<string, HashSet<string>> _containedByHints = new(StringComparer.Ordinal);

        /// <summary>
        ///     The dependency scope of each component, from its CycloneDX scope and scope property.
        /// </summary>
        private readonly Dictionary<string, DependencyScope> _scopes = new(StringComparer.Ordinal);

        /// <summary>
        ///     The keys listed in assembly compositions.
        /// </summary>
        private readonly HashSet<string> _assemblies = new(StringComparer.Ordinal);

        /// <summary>
        ///     Initializes a new instance of the <see cref="ReadContext"/> class.
        /// </summary>
        /// <param name="model">The model under construction.</param>
        /// <param name="diagnostics">The diagnostics.</param>
        public ReadContext(SbomModel model, DiagnosticList diagnostics)
        {
            _model = model;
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
        public string ReadTree(LibraryComponent component, string? parentKey, string? subjectKey)
        {
            var fallback = (component.Type == LibraryComponent.Classification.File ? "file:" : "component:") +
                           component.Name + (component.Version == null ? string.Empty : "@" + component.Version);
            var key = _keys.Allocate(component.BomRef, fallback);

            // Files belong to their nesting component, or to the subject at top level
            var container = parentKey ?? subjectKey;
            if (component.Type == LibraryComponent.Classification.File)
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
        public void ReadComposition(Composition composition)
        {
            var completeness = composition.Aggregate switch
            {
                Composition.AggregateType.Complete => Completeness.Complete,
                Composition.AggregateType.Unknown or Composition.AggregateType.Not_Specified => Completeness.Unknown,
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

            foreach (var key in Resolve(composition.Dependencies))
            {
                if (_model.Components.TryGetValue(key, out var component))
                {
                    component.DependencyCompleteness = completeness;
                }
            }

            _model.CountUnmapped("vulnerability compositions", composition.Vulnerabilities?.Count ?? 0);
        }

        /// <summary>
        ///     Reads one dependency entry into contains and depends-on relationships.
        /// </summary>
        /// <param name="dependency">The dependency entry.</param>
        public void ReadDependency(Dependency dependency)
        {
            if (!TryResolve(dependency.Ref, out var from))
            {
                return;
            }

            foreach (var target in dependency.Dependencies ?? [])
            {
                if (!TryResolve(target.Ref, out var to))
                {
                    continue;
                }

                // Depends-on never touches a file
                if (_model.Files.ContainsKey(from) || _model.Files.ContainsKey(to))
                {
                    _model.CountUnmapped("file dependencies");
                    continue;
                }

                // A bundled component: the container is an assembly and the target names it (decision D14)
                if (_assemblies.Contains(from) &&
                    _containedByHints.TryGetValue(to, out var containers) && containers.Contains(from))
                {
                    _model.Relationships.Add(new Relationship(from, RelationshipKind.Contains, null, to));
                    _model.Relationships.Add(new Relationship(from, RelationshipKind.DependsOn, DependencyScope.Runtime, to));
                    continue;
                }

                var scope = _scopes.TryGetValue(to, out var s) ? s : DependencyScope.Runtime;
                _model.Relationships.Add(new Relationship(from, RelationshipKind.DependsOn, scope, to));
            }

            _model.CountUnmapped("provides relationships", dependency.Provides?.Count ?? 0);
        }

        /// <summary>
        ///     Reads a component that is not a file.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        /// <param name="key">The allocated key.</param>
        private void ReadComponent(LibraryComponent source, string key)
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
#pragma warning disable CS0618 // The deprecated author text of CycloneDX 1.4 and 1.5 is read on purpose
            if (component.Originators.Count == 0 && !string.IsNullOrWhiteSpace(source.Author))
            {
                component.Originators.Add(new Party { Kind = PartyKind.Organization, Name = source.Author });
            }
#pragma warning restore CS0618

            ReadHashes(source.Hashes, component.Hashes);
            ReadReferences(source.ExternalReferences, component);
            ReadProperties(source, component);
            ReadLicenses(source.Licenses, component);

            // The scope that dependency edges to this component get
            var development = component.Properties.TryGetValue(PropertyNames.DependencyScope, out var text) &&
                              text == "development";
            var excludedScope = development ? DependencyScope.Development : DependencyScope.Build;
            _scopes[key] = source.Scope == LibraryComponent.ComponentScope.Excluded ? excludedScope : DependencyScope.Runtime;
            component.Properties.Remove(PropertyNames.DependencyScope);

            CountComponentUnmapped(source);
        }

        /// <summary>
        ///     Reads a component of type <c>file</c> as a file.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        /// <param name="key">The allocated key.</param>
        private void ReadFile(LibraryComponent source, string key)
        {
            var path = source.Name ?? string.Empty;
            path = (path.StartsWith("./", StringComparison.Ordinal) ? path.Substring(2) : path).TrimStart('/');
            var file = new FileEntry { Key = key, Path = path, Copyright = source.Copyright };
            _model.Files[key] = file;
            ReadHashes(source.Hashes, file.Hashes);

            // A file has one concluded license; the first license entry is taken
            var license = source.Licenses?.FirstOrDefault();
            if (license != null)
            {
                file.ConcludedLicense = ReadLicenseValue(license, key);
            }

            // The classification is read; the file name and version source are derived on write
            var properties = source.Properties ?? [];
            foreach (var property in properties.Where(IsClassification))
            {
                ReadClassification(property, file.Classification);
            }

            _model.CountUnmapped("file properties", properties.Count(p =>
                !IsClassification(p) && p.Name is not (PropertyNames.BsiFilename or PropertyNames.VersionSource)));

            CountComponentUnmapped(source);
        }

        /// <summary>
        ///     Reads the properties of a component into the model fields and the property bag.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        /// <param name="component">The model component.</param>
        private void ReadProperties(LibraryComponent source, ModelComponent component)
        {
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
                    case PropertyNames.BsiEffectiveLicense:
                        // Derived from the concluded license on write
                        break;
                    case PropertyNames.Kind:
                        component.Kind = value == "archive" ? ComponentKind.Archive : ComponentKind.Other;
                        break;
                    case PropertyNames.SupplierSource when component.Supplier != null:
                        component.Supplier.Source = value == "inferred" ? ValueSource.Inferred : ValueSource.Declared;
                        break;
                    case PropertyNames.SupplierKind when component.Supplier != null:
                        component.Supplier.Kind = value == "person" ? PartyKind.Person : PartyKind.Organization;
                        break;
                    case PropertyNames.ContainedBy:
                        if (!_containedByHints.TryGetValue(component.Key, out var hints))
                        {
                            hints = new HashSet<string>(StringComparer.Ordinal);
                            _containedByHints[component.Key] = hints;
                        }

                        hints.Add(value);
                        break;
                    case PropertyNames.LicenseProvenance:
                        component.ConcludedProvenance = FormatText.ParseProvenance(value);
                        break;
                    case PropertyNames.NoticeText:
                        component.NoticeText = value;
                        break;
                    default:
                        // Other properties are carried through; a repeated name keeps the first value
                        if (property.Name == null || component.Properties.ContainsKey(property.Name))
                        {
                            _model.CountUnmapped("repeated properties");
                        }
                        else
                        {
                            component.Properties[property.Name] = value;
                        }

                        break;
                }
            }
        }

        /// <summary>
        ///     Checks whether a property is a BSI classification property.
        /// </summary>
        /// <param name="property">The property.</param>
        /// <returns>True for the executable, archive and structured properties.</returns>
        private static bool IsClassification(Property property) =>
            property.Name is PropertyNames.BsiExecutable or PropertyNames.BsiArchive or PropertyNames.BsiStructured;

        /// <summary>
        ///     Reads a BSI classification property.
        /// </summary>
        /// <param name="property">The property.</param>
        /// <param name="classification">The classification to set.</param>
        private static void ReadClassification(Property property, BsiClass classification)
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
        ///     Reads the licenses of a component into the declared and concluded values.
        /// </summary>
        /// <remarks>
        ///     Entries without an acknowledgement (CycloneDX before 1.6) count as declared. Several entries of one
        ///     acknowledgement are joined with AND, because each of them applies.
        /// </remarks>
        /// <param name="licenses">The license entries, or null.</param>
        /// <param name="component">The model component.</param>
        private void ReadLicenses(List<LicenseChoice>? licenses, ModelComponent component)
        {
            var declared = new List<LicenseValue>();
            var concluded = new List<LicenseValue>();
            foreach (var choice in licenses ?? [])
            {
                var acknowledgement = choice.License?.Acknowledgement ?? choice.Acknowledgement;
                var value = ReadLicenseValue(choice, component.Key);
                (acknowledgement == LicenseAcknowledgementEnumeration.Concluded ? concluded : declared).Add(value);

                // The provenance of a concluded license object (decision D23)
                var provenance = choice.License?.Properties?
                    .FirstOrDefault(p => p.Name == PropertyNames.LicenseProvenance)?.Value;
                if (acknowledgement == LicenseAcknowledgementEnumeration.Concluded && provenance != null)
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
        /// <returns>The value.</returns>
        private LicenseValue ReadLicenseValue(LicenseChoice choice, string location)
        {
            if (choice.Expression != null)
            {
                return FormatText.ReadLicense(choice.Expression, location, _diagnostics);
            }

            var license = choice.License;
            if (license?.Id != null)
            {
                return FormatText.ReadLicense(license.Id, location, _diagnostics);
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
        private void AddExtracted(string id, string? name, AttachedText? text)
        {
            if (_model.ExtractedLicenses.ContainsKey(id))
            {
                return;
            }

            // Base64 texts are decoded; other encodings are kept as written
            var content = text?.Content;
            if (content != null && string.Equals(text!.Encoding, "base64", StringComparison.OrdinalIgnoreCase))
            {
                content = Encoding.UTF8.GetString(Convert.FromBase64String(content));
            }

            _model.ExtractedLicenses[id] = new ExtractedLicense { Id = id, Name = name, Text = content };
        }

        /// <summary>
        ///     Reads the external references of a component.
        /// </summary>
        /// <param name="references">The references, or null.</param>
        /// <param name="component">The model component.</param>
        private void ReadReferences(List<ExternalReference>? references, ModelComponent component)
        {
            foreach (var reference in references ?? [])
            {
                switch (reference.Type)
                {
                    case ExternalReference.ExternalReferenceType.Distribution when component.Distribution == null:
                        component.Distribution = new DistributionRef { Url = reference.Url };
                        ReadHashes(reference.Hashes, component.Distribution.Hashes);
                        break;
                    case ExternalReference.ExternalReferenceType.Vcs when component.SourceRepository == null:
                        component.SourceRepository = reference.Url;
                        break;
                    case ExternalReference.ExternalReferenceType.Website when component.Homepage == null:
                        component.Homepage = reference.Url;
                        break;
                    default:
                        _model.CountUnmapped("external references");
                        break;
                }
            }
        }

        /// <summary>
        ///     Reads hashes; algorithms outside the neutral set and invalid values are counted.
        /// </summary>
        /// <param name="hashes">The CycloneDX hashes, or null.</param>
        /// <param name="target">The model hashes.</param>
        private void ReadHashes(List<Hash>? hashes, ContentHashes target)
        {
            foreach (var hash in hashes ?? [])
            {
                var algorithm = MapAlgorithm(hash.Alg);
                if (algorithm == null)
                {
                    _model.CountUnmapped(FormatText.HashAlgorithms);
                }
                else if (!target.TryAdd(algorithm.Value, hash.Content))
                {
                    _model.CountUnmapped("invalid hashes");
                }
            }
        }

        /// <summary>
        ///     Counts the component data that the model has no field for.
        /// </summary>
        /// <param name="source">The CycloneDX component.</param>
        private void CountComponentUnmapped(LibraryComponent source)
        {
            _model.CountUnmapped("pedigree", source.Pedigree == null ? 0 : 1);
            _model.CountUnmapped("evidence", source.Evidence == null ? 0 : 1);
            _model.CountUnmapped("release notes", source.ReleaseNotes == null ? 0 : 1);
            _model.CountUnmapped("model cards", source.ModelCard == null ? 0 : 1);
            _model.CountUnmapped("crypto properties", source.CryptoProperties == null ? 0 : 1);
            _model.CountUnmapped("component data", source.Data?.Count ?? 0);
            _model.CountUnmapped("swid tags", source.Swid == null ? 0 : 1);
            _model.CountUnmapped("signature", source.Signature == null ? 0 : 1);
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

            return LicenseValue.Of(expressions.Skip(1).Aggregate(
                expressions[0],
                (left, right) => new CompoundExpression(LicenseOperator.And, left, right)));
        }

        /// <summary>
        ///     Maps a CycloneDX type to a model kind.
        /// </summary>
        /// <param name="type">The CycloneDX type.</param>
        /// <returns>The model kind.</returns>
        private static ComponentKind MapKind(LibraryComponent.Classification type) => type switch
        {
            LibraryComponent.Classification.Application => ComponentKind.Application,
            LibraryComponent.Classification.Framework => ComponentKind.Framework,
            LibraryComponent.Classification.Container => ComponentKind.Container,
            LibraryComponent.Classification.Operating_System => ComponentKind.OperatingSystem,
            LibraryComponent.Classification.Device => ComponentKind.Device,
            LibraryComponent.Classification.Device_Driver => ComponentKind.DeviceDriver,
            LibraryComponent.Classification.Firmware => ComponentKind.Firmware,
            LibraryComponent.Classification.Platform => ComponentKind.Platform,
            LibraryComponent.Classification.Machine_Learning_Model => ComponentKind.MachineLearningModel,
            LibraryComponent.Classification.Data => ComponentKind.Data,
            LibraryComponent.Classification.Cryptographic_Asset => ComponentKind.CryptographicAsset,
            LibraryComponent.Classification.File => ComponentKind.File,
            _ => ComponentKind.Library,
        };

        /// <summary>
        ///     Maps a CycloneDX hash algorithm to a neutral one.
        /// </summary>
        /// <param name="algorithm">The CycloneDX algorithm.</param>
        /// <returns>The neutral algorithm, or null outside the neutral set.</returns>
        private static HashAlgorithmId? MapAlgorithm(CdxHashAlgorithm algorithm) => algorithm switch
        {
            CdxHashAlgorithm.MD5 => HashAlgorithmId.Md5,
            CdxHashAlgorithm.SHA_1 => HashAlgorithmId.Sha1,
            CdxHashAlgorithm.SHA_256 => HashAlgorithmId.Sha256,
            CdxHashAlgorithm.SHA_384 => HashAlgorithmId.Sha384,
            CdxHashAlgorithm.SHA_512 => HashAlgorithmId.Sha512,
            CdxHashAlgorithm.SHA3_256 => HashAlgorithmId.Sha3_256,
            CdxHashAlgorithm.SHA3_384 => HashAlgorithmId.Sha3_384,
            CdxHashAlgorithm.SHA3_512 => HashAlgorithmId.Sha3_512,
            CdxHashAlgorithm.BLAKE2b_256 => HashAlgorithmId.Blake2b256,
            CdxHashAlgorithm.BLAKE2b_384 => HashAlgorithmId.Blake2b384,
            CdxHashAlgorithm.BLAKE2b_512 => HashAlgorithmId.Blake2b512,
            CdxHashAlgorithm.BLAKE3 => HashAlgorithmId.Blake3,
            _ => null,
        };
    }
}
