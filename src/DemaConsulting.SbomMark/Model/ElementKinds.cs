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
///     Classifies a component of the neutral model.
/// </summary>
/// <remarks>
///     The set is the union of the CycloneDX 1.6 component types and the SPDX 2.3 package purposes, so that both
///     writers can map each kind natively. Kinds that one format lacks are written as the closest kind of that format
///     with a diagnostic (see the Formats design).
/// </remarks>
internal enum ComponentKind
{
    /// <summary>An application (CycloneDX <c>application</c>, SPDX <c>APPLICATION</c>).</summary>
    Application,

    /// <summary>A library (CycloneDX <c>library</c>, SPDX <c>LIBRARY</c>).</summary>
    Library,

    /// <summary>A framework (CycloneDX <c>framework</c>, SPDX <c>FRAMEWORK</c>).</summary>
    Framework,

    /// <summary>A container image (CycloneDX <c>container</c>, SPDX <c>CONTAINER</c>).</summary>
    Container,

    /// <summary>An operating system (CycloneDX <c>operating-system</c>, SPDX <c>OPERATING_SYSTEM</c>).</summary>
    OperatingSystem,

    /// <summary>A hardware device (CycloneDX <c>device</c>, SPDX <c>DEVICE</c>).</summary>
    Device,

    /// <summary>A device driver (CycloneDX <c>device-driver</c>; no SPDX purpose).</summary>
    DeviceDriver,

    /// <summary>Firmware (CycloneDX <c>firmware</c>, SPDX <c>FIRMWARE</c>).</summary>
    Firmware,

    /// <summary>A platform (CycloneDX <c>platform</c>; no SPDX purpose).</summary>
    Platform,

    /// <summary>A machine learning model (CycloneDX <c>machine-learning-model</c>; no SPDX purpose).</summary>
    MachineLearningModel,

    /// <summary>Data (CycloneDX <c>data</c>; no SPDX purpose).</summary>
    Data,

    /// <summary>A cryptographic asset (CycloneDX <c>cryptographic-asset</c>; no SPDX purpose).</summary>
    CryptographicAsset,

    /// <summary>An archive (SPDX <c>ARCHIVE</c>; CycloneDX <c>library</c> plus a property).</summary>
    Archive,

    /// <summary>A file treated as a package (SPDX <c>FILE</c>, CycloneDX <c>file</c>).</summary>
    File,

    /// <summary>Any other kind (SPDX <c>OTHER</c>; CycloneDX <c>library</c> plus a property).</summary>
    Other,
}

/// <summary>
///     Classifies the content of a payload file.
/// </summary>
/// <remarks>
///     The values are the SPDX 2.3 file types that payload files of .NET artifacts use; CycloneDX has no field for
///     them, so the CycloneDX writer reports them as dropped.
/// </remarks>
internal enum FileKind
{
    /// <summary>A compiled binary.</summary>
    Binary,

    /// <summary>Source code.</summary>
    Source,

    /// <summary>Human-readable text.</summary>
    Text,

    /// <summary>An archive.</summary>
    Archive,

    /// <summary>Documentation.</summary>
    Documentation,

    /// <summary>An image.</summary>
    Image,

    /// <summary>An application.</summary>
    Application,

    /// <summary>Any other content.</summary>
    Other,
}

/// <summary>
///     The neutral relationship kinds that the model stores as edges (contains, depends-on and derived-from).
/// </summary>
/// <remarks>
///     The third kind, <em>describes</em>, is held by <see cref="SbomModel.DescribedKeys"/> rather than as an edge,
///     because it always starts at the document.
/// </remarks>
internal enum RelationshipKind
{
    /// <summary>The source component physically includes the target component or file.</summary>
    Contains,

    /// <summary>The source component needs the target component.</summary>
    DependsOn,

    /// <summary>
    ///     The source component was derived from (adapted from, compiled from) the target component; the target
    ///     ships as the origin of the source and carries its own attribution (decision D59).
    /// </summary>
    DerivedFrom,
}

/// <summary>
///     The scope of a depends-on relationship (decision D6).
/// </summary>
internal enum DependencyScope
{
    /// <summary>The dependency ships and is used at run time.</summary>
    Runtime,

    /// <summary>The dependency is used for development or test only.</summary>
    Development,

    /// <summary>The dependency is used to build or package and does not ship.</summary>
    Build,
}

/// <summary>
///     Distinguishes organizations from persons.
/// </summary>
internal enum PartyKind
{
    /// <summary>An organization (SPDX <c>Organization:</c>).</summary>
    Organization,

    /// <summary>A person (SPDX <c>Person:</c>).</summary>
    Person,
}

/// <summary>
///     Records where a party value came from (decision D11).
/// </summary>
internal enum ValueSource
{
    /// <summary>Declared by the component's own metadata or by a loaded document.</summary>
    Declared,

    /// <summary>Inferred by SbomMark (for example a supplier taken from the package authors).</summary>
    Inferred,

    /// <summary>Set by a decoration file.</summary>
    Decorated,

    /// <summary>Set by the caller (MSBuild properties or command-line options).</summary>
    Caller,

    /// <summary>Taken from the SBOM that a dependency package carries (decision D63).</summary>
    EmbeddedSbom,
}

/// <summary>
///     Records the basis of a concluded (distribution) license (decision D23).
/// </summary>
internal enum LicenseProvenance
{
    /// <summary>Concluded by a decoration file.</summary>
    Decoration,

    /// <summary>Concluded from the curated license URL table.</summary>
    UrlTable,

    /// <summary>Concluded for a first-party component, whose licensor is the SBOM author.</summary>
    FirstParty,

    /// <summary>Copied from the declared license on the caller's explicit request.</summary>
    DeclaredCopy,

    /// <summary>Concluded by a person who reviewed the package, with a recorded reason (decision D54).</summary>
    Reviewed,

    /// <summary>Taken from a loaded document, which made the conclusion.</summary>
    Source,
}

/// <summary>
///     The lifecycle phase in which an SBOM was created (the CycloneDX 1.6 lifecycle phases).
/// </summary>
internal enum LifecyclePhase
{
    /// <summary>Design.</summary>
    Design,

    /// <summary>Before the build.</summary>
    PreBuild,

    /// <summary>During the build.</summary>
    Build,

    /// <summary>After the build, from the produced artifact.</summary>
    PostBuild,

    /// <summary>Operations.</summary>
    Operations,

    /// <summary>Discovery.</summary>
    Discovery,

    /// <summary>Decommission.</summary>
    Decommission,
}

/// <summary>
///     The origin state of a model (decision D21).
/// </summary>
internal enum ModelOrigin
{
    /// <summary>The model was generated by SbomMark and has no source format.</summary>
    Generated,

    /// <summary>The model was loaded from a document and keeps its source format and identity.</summary>
    Loaded,
}

/// <summary>
///     The kind of artifact that a generated SBOM describes, which is part of its identity (decision D8).
/// </summary>
internal enum ArtifactType
{
    /// <summary>A NuGet package.</summary>
    Nupkg,

    /// <summary>A Windows Installer package.</summary>
    Msi,

    /// <summary>A folder of files.</summary>
    Folder,
}

/// <summary>
///     The SBOM format families that SbomMark reads and writes.
/// </summary>
internal enum FormatFamily
{
    /// <summary>CycloneDX JSON.</summary>
    CycloneDx,

    /// <summary>SPDX 2.x JSON.</summary>
    Spdx,
}
