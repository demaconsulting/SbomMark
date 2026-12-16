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


namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     A component of the neutral model: a package, application, library or other unit of software.
/// </summary>
/// <remarks>
///     Mutable while the model is built. The fields are the union of what CycloneDX 1.6 and SPDX 2.3 carry for a
///     component, including the BSI TR-03183-2 attributes (decision D22), so both writers produce their format from
///     the same content.
/// </remarks>
internal sealed class Component
{
    /// <summary>
    ///     Gets or sets the element key, unique across components and files (decision D27).
    /// </summary>
    /// <remarks>
    ///     Generated keys are the canonical purl, <c>component:{name}@{version}</c> without a purl; loaded keys are the
    ///     source <c>bom-ref</c> or SPDXID verbatim (decision D21).
    /// </remarks>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the component kind.
    /// </summary>
    public ComponentKind Kind { get; set; } = ComponentKind.Library;

    /// <summary>
    ///     Gets or sets the group (namespace) of the component, or null.
    /// </summary>
    public string? Group { get; set; }

    /// <summary>
    ///     Gets or sets the component name. Never empty in a canonical model.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the component version, or null when unknown.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    ///     Gets or sets the supplier, or null for NOASSERTION.
    /// </summary>
    public Party? Supplier { get; set; }

    /// <summary>
    ///     Gets or sets the manufacturer (the BSI component creator), or null when unknown.
    /// </summary>
    public Party? Manufacturer { get; set; }

    /// <summary>
    ///     Gets the originators (authors) of the component.
    /// </summary>
    public List<Party> Originators { get; } = [];

    /// <summary>
    ///     Gets or sets the package URL, or null.
    /// </summary>
    public string? Purl { get; set; }

    /// <summary>
    ///     Gets or sets the CPE name, or null.
    /// </summary>
    public string? Cpe { get; set; }

    /// <summary>
    ///     Gets the content hashes (for NuGet packages, the SHA-512 of the package file).
    /// </summary>
    public ContentHashes Hashes { get; } = [];

    /// <summary>
    ///     Gets or sets the deployable form (BSI), or null when unknown.
    /// </summary>
    public DistributionRef? Distribution { get; set; }

    /// <summary>
    ///     Gets or sets the source code repository address, or null.
    /// </summary>
    public string? SourceRepository { get; set; }

    /// <summary>
    ///     Gets or sets the home page address, or null.
    /// </summary>
    public string? Homepage { get; set; }

    /// <summary>
    ///     Gets or sets the description, or null.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    ///     Gets or sets the copyright text, or null.
    /// </summary>
    public string? Copyright { get; set; }

    /// <summary>
    ///     Gets or sets the text of the component's NOTICE file, or null (decision D25).
    /// </summary>
    public string? NoticeText { get; set; }

    /// <summary>
    ///     Gets or sets the file name of the deployable form (BSI <c>bsi:component:filename</c>, SPDX
    ///     <c>packageFileName</c>), or null.
    /// </summary>
    public string? FileName { get; set; }

    /// <summary>
    ///     Gets the BSI classification (executable, archive, structured).
    /// </summary>
    public BsiClass Classification { get; } = new();

    /// <summary>
    ///     Gets or sets the declared (original) license.
    /// </summary>
    public LicenseValue DeclaredLicense { get; set; } = LicenseValue.NoAssertion;

    /// <summary>
    ///     Gets or sets the concluded (distribution) license. It is an expression only when
    ///     <see cref="ConcludedProvenance"/> is set (decision D23).
    /// </summary>
    public LicenseValue ConcludedLicense { get; set; } = LicenseValue.NoAssertion;

    /// <summary>
    ///     Gets or sets the basis of the concluded license, or null when no conclusion was made.
    /// </summary>
    public LicenseProvenance? ConcludedProvenance { get; set; }

    /// <summary>
    ///     Gets or sets whether the component's direct depends-on set is complete (decision D20).
    /// </summary>
    public Completeness DependencyCompleteness { get; set; } = Completeness.Unknown;

    /// <summary>
    ///     Gets or sets whether the component's contains set is complete (decision D20).
    /// </summary>
    public Completeness ContentCompleteness { get; set; } = Completeness.Unknown;

    /// <summary>
    ///     Gets the additional properties (<c>sbommark:*</c> and properties read through from a source), by name.
    /// </summary>
    public SortedDictionary<string, string> Properties { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets or sets the data of the loaded source component that the model has no field for, or null (decision
    ///     D21).
    /// </summary>
    public ExtensionBag? Extensions { get; set; }

    /// <summary>
    ///     Gets or sets the completeness statements that an embedded SBOM made about this component, which is its root,
    ///     or that the build makes about a bundled project of its own (decision D67), until the graph is final and they
    ///     are decided (decision D63), or null. Not part of the document: the writers never see it, because the
    ///     generator decides it before the document is made.
    /// </summary>
    public CarriedCompleteness? Carried { get; set; }
}

/// <summary>
///     What an SBOM states about the dependencies and the contents of its own root (decision D63), or what the build
///     states about a bundled project of its own (decision D67), kept until the merged graph is final, when it is
///     decided whether the statements hold for that graph.
/// </summary>
/// <param name="Dependencies">The statement about the dependencies; unknown when there is none.</param>
/// <param name="ListedDependencies">The identities of the components that the root depends on, whatever the scope.</param>
/// <param name="Contents">The statement about the contents; unknown when there is none.</param>
/// <param name="ListedContents">The identities of the components that the root contains (and the files, see <paramref name="CountsFiles"/>).</param>
/// <param name="CountsFiles">
///     True when the files that the component contains are part of the list that the statement makes (the statement of
///     the build: the files that the build attributed to the project are its contents); false for the statement of an
///     embedded SBOM, which lists components only (decision D63).
/// </param>
/// <param name="FromBuild">True for a statement that the build makes (decision D67); the decision then records its source.</param>
internal sealed record CarriedCompleteness(
    Completeness Dependencies,
    IReadOnlySet<string> ListedDependencies,
    Completeness Contents,
    IReadOnlySet<string> ListedContents,
    bool CountsFiles = false,
    bool FromBuild = false);

/// <summary>
///     A payload file of the neutral model.
/// </summary>
/// <remarks>
///     The version, supplier and manufacturer of a file are those of its container and are resolved by the writers
///     (decision D22).
/// </remarks>
internal sealed class FileEntry
{
    /// <summary>
    ///     Gets or sets the element key, unique across components and files.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the package-relative path, with <c>/</c> separators and no leading <c>./</c>.
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    ///     Gets the content hashes (generated files: SHA-1, SHA-256 and SHA-512).
    /// </summary>
    public ContentHashes Hashes { get; } = [];

    /// <summary>
    ///     Gets the content kinds of the file.
    /// </summary>
    public SortedSet<FileKind> Kinds { get; } = [];

    /// <summary>
    ///     Gets the BSI classification.
    /// </summary>
    public BsiClass Classification { get; } = new();

    /// <summary>
    ///     Gets or sets the concluded license of the file.
    /// </summary>
    public LicenseValue ConcludedLicense { get; set; } = LicenseValue.NoAssertion;

    /// <summary>
    ///     Gets or sets the copyright text, or null.
    /// </summary>
    public string? Copyright { get; set; }

    /// <summary>
    ///     Gets or sets the data of the loaded source file that the model has no field for, or null (decision D21).
    /// </summary>
    public ExtensionBag? Extensions { get; set; }
}

/// <summary>
///     A contains, depends-on or derived-from edge between two elements of the model.
/// </summary>
/// <remarks>
///     Immutable. Relationships are compared by (From, Kind, Scope, To) for the canonical order.
/// </remarks>
/// <param name="From">The key of the source element.</param>
/// <param name="Kind">The relationship kind.</param>
/// <param name="Scope">The dependency scope; null for contains and derived-from (and for depends-on of unknown scope).</param>
/// <param name="To">The key of the target element.</param>
/// <param name="Comment">A free-text comment, or null.</param>
/// <param name="SourceType">
///     The SPDX relationship type of a loaded SPDX relationship when it differs from the type that the SPDX writer
///     derives from the kind and scope (for example <c>BUILD_DEPENDENCY_OF</c>), or null. A same-family save writes it
///     again (decision D21).
/// </param>
internal sealed record Relationship(
    string From,
    RelationshipKind Kind,
    DependencyScope? Scope,
    string To,
    string? Comment = null,
    string? SourceType = null);
