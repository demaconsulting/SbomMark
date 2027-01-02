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

namespace DemaConsulting.SbomMark;

/// <summary>
///     The inputs of <see cref="SbomGenerator.Generate"/>: data only (paths, strings, bindings and timestamps), so
///     that the MSBuild extension, the tool and other embedders call the same generator.
/// </summary>
/// <remarks>
///     <para>
///         The members are <c>init</c>-only. The package identity always comes from the nuspec inside the package, so
///         there is no name or version option; <see cref="ExpectedName"/> and <see cref="ExpectedVersion"/> only
///         cross-check it.
///     </para>
///     <para>
///         Package workflow. Set <see cref="PackagePath"/> to the <c>.nupkg</c> and bind the
///         <c>project.assets.json</c> file with <see cref="Assets"/> (a package that was packed by hand has none; see
///         below). The assets file is the restore output of the
///         project that was built into the package (<c>obj/project.assets.json</c> after <c>dotnet restore</c> or
///         <c>dotnet build</c>); its <c>targets</c> section for the bound target framework is the dependency graph of
///         the SBOM, so a stale or unrelated file gives a wrong graph. The licenses, suppliers and hashes of the
///         dependencies are read from the restored packages: the folder of the <c>NUGET_PACKAGES</c> environment
///         variable and the default global packages folder of the user are always read, and
///         <see cref="PackageFolders"/> adds the folders of the NuGet configuration of the build (see
///         <c>dotnet nuget locals global-packages --list</c>); a dependency that is in none of them gets the warning
///         SBM3003 and no license. Without an assets file the dependencies come from the nuspec of the package instead
///         (the <c>nuspec</c> detector, for a package that was packed by hand); only a restore graph that
///         <see cref="Detectors"/> names throws SBM3001 without one. With an assets file that does not
///         contain the package's dependencies (for example a restore of an unrelated project) the SBOM has the
///         subject and the nuspec dependencies only, with the warning SBM3014.
///     </para>
///     <para>
///         A package that you did not build. SbomMark describes the package and a restore graph; it never downloads.
///         For a nupkg that you only have as a file, restore a throwaway project that references that package for
///         the target framework you want to describe (a project file with one <c>PackageReference</c>, and no other
///         reference: every extra package or project reference of the probe becomes a dependency of the subject), bind its
///         <c>obj/project.assets.json</c> with that target framework, and make sure the packages folder that the
///         restore filled is read (the default global packages folder is, otherwise add it to
///         <see cref="PackageFolders"/>). The package itself is read from <see cref="PackagePath"/>;
///         its own entry in the graph is skipped. Embedding into a package that is repository-signed (most packages
///         from nuget.org) fails with SBM5007: embed before signing, or test on a copy without the
///         <c>.signature.p7s</c> entry.
///     </para>
///     <para>
///         Folder workflow. Set <see cref="PayloadDirectory"/>, <see cref="SubjectName"/> and
///         <see cref="SubjectVersion"/>; no assets file or package folders are needed. The components come from the
///         <c>*.deps.json</c> files in the folder, and from the <see cref="PackagesConfigs"/> files when some are named
///         (an installer is described the same way). Bind the <c>project.assets.json</c> of the project that the folder
///         was published from with <see cref="Assets"/> to add its restore graph: the licenses, suppliers and hashes of
///         the packages, the scopes and the dependencies between them. A binding needs no target framework when the
///         file has one target (for the runtime identifier of the binding); a publish that has no deps file (a
///         single-file bundle) needs the assets file to list its dependencies at all (SBM3043).
///     </para>
///     <para>
///         Reproducible output. A generated SBOM is a function of its inputs and its timestamp. Set
///         <see cref="Timestamp"/> to get byte-identical SBOMs from identical inputs; when it is not set the
///         timestamp is taken from <see cref="DeterministicTimestamp"/>, then from the <c>SOURCE_DATE_EPOCH</c>
///         environment variable, and finally is the current UTC time, so two runs a second apart differ. The serial
///         number (CycloneDX) and namespace (SPDX) are derived from the content and are stable unless
///         <see cref="RandomIdentity"/> is set.
///     </para>
/// </remarks>
public sealed class SbomGenerationOptions
{
    /// <summary>
    ///     Gets the path of the produced <c>.nupkg</c>. Required unless <see cref="PayloadDirectory"/> is set.
    /// </summary>
    public string? PackagePath { get; init; }

    /// <summary>
    ///     Gets the path of a folder of files (a publish folder, for example) to describe instead of a package, or null.
    ///     The components come from the <c>*.deps.json</c> files in the folder; <see cref="SubjectName"/> and
    ///     <see cref="SubjectVersion"/> are required, and <see cref="PackagePath"/> is not used; <see cref="Assets"/> adds
    ///     the restore graph of the project that the folder was published from.
    /// </summary>
    public string? PayloadDirectory { get; init; }

    /// <summary>
    ///     Gets the name of the subject of a folder SBOM. Required with <see cref="PayloadDirectory"/>; a package takes its
    ///     name from the nuspec.
    /// </summary>
    public string? SubjectName { get; init; }

    /// <summary>
    ///     Gets the version of the subject of a folder SBOM. Required with <see cref="PayloadDirectory"/>; a package takes
    ///     its version from the nuspec.
    /// </summary>
    public string? SubjectVersion { get; init; }

    /// <summary>
    ///     Gets the license of the subject of a folder SBOM (an SPDX license expression), or null. It is the declared and
    ///     the concluded license of the subject (first-party, like the license of a package), so a folder that ships as a
    ///     product can describe itself without a decoration, and the warning SBM3010 is not reported. A decoration
    ///     override that states the license of the subject still wins (decision D51). A value that is not an SPDX license
    ///     expression is the error SBM3051. A package takes its license from the nuspec and ignores this value.
    /// </summary>
    public string? SubjectLicense { get; init; }

    /// <summary>
    ///     Gets the package URL of the subject of a folder SBOM (<c>pkg:type/name@version</c>), or null to use
    ///     <c>pkg:generic</c> with the subject name and version. A value that is not a package URL is the error SBM3051.
    ///     A package takes its package URL from the nuspec and ignores this value.
    /// </summary>
    public string? SubjectPurl { get; init; }

    /// <summary>
    ///     Gets the home page of the subject of a folder SBOM (an absolute http or https URL), or null. It is also the URL
    ///     of the manufacturer and of the SBOM author when neither <see cref="ManufacturerUrl"/> nor
    ///     <see cref="AuthorUrl"/> is set. A value that is not an absolute http or https URL is the error SBM3051. A
    ///     package takes its home page from the nuspec and ignores this value.
    /// </summary>
    public string? SubjectUrl { get; init; }

    /// <summary>
    ///     Gets what <see cref="PayloadDirectory"/> stands for when it describes a Windows Installer (MSI) package: the
    ///     administrative image of the MSI (the installed bytes, <see cref="SbomInstallerEvidence.InstalledBytes"/>), the
    ///     payload that is bound into an installer that is not built yet (<see cref="SbomInstallerEvidence.PayloadFolder"/>,
    ///     SBM3023) or a payload that stands in for an administrative image that could not be made (fallback evidence,
    ///     <see cref="SbomInstallerEvidence.FallbackFolder"/>, SBM3022). The default, <see cref="SbomInstallerEvidence.None"/>,
    ///     is a plain folder. Any other value is an <see cref="ArgumentException"/>. It gives the SBOM the identity of an
    ///     MSI and labels the evidence in its creation context.
    /// </summary>
    public SbomInstallerEvidence InstallerEvidence { get; init; }

    /// <summary>
    ///     Gets the package id that the caller expects, or null. It is cross-checked against the nuspec only: a
    ///     different value gives the warning SBM5003, and the nuspec id is used either way.
    /// </summary>
    public string? ExpectedName { get; init; }

    /// <summary>
    ///     Gets the package version that the caller expects, or null. It is cross-checked against the nuspec only: a
    ///     different value gives the warning SBM5003, and the nuspec version is used either way.
    /// </summary>
    public string? ExpectedVersion { get; init; }

    /// <summary>
    ///     Gets the kind of the subject: <c>library</c> (the default for a package, except <c>application</c> for a
    ///     package whose nuspec declares the <c>DotnetTool</c> package type; <c>application</c> for a folder),
    ///     <c>application</c>, <c>framework</c>,
    ///     <c>container</c>, <c>file</c> or <c>other</c>, in any letter case. A value that is set always wins.
    /// </summary>
    public string? SubjectKind { get; init; }

    /// <summary>
    ///     Gets the supplier of the subject, or null to take the authors of the nuspec. For a folder there is no
    ///     nuspec, so set it. The license of a folder subject
    ///     is set with <see cref="SubjectLicense"/> or a decoration override that matches the subject by name.
    /// </summary>
    public string? Supplier { get; init; }

    /// <summary>
    ///     Gets the name of the SBOM author organization (the BSI SBOM creator), or null to use the supplier.
    /// </summary>
    public string? Author { get; init; }

    /// <summary>
    ///     Gets the URL of the SBOM author, or null to use the project or repository URL.
    /// </summary>
    public string? AuthorUrl { get; init; }

    /// <summary>
    ///     Gets the email of the SBOM author, or null.
    /// </summary>
    public string? AuthorEmail { get; init; }

    /// <summary>
    ///     Gets the URL of the manufacturer of the subject (the BSI component creator), or null to use the project
    ///     or repository URL. It is written as the manufacturer of the subject component in the SBOM; the read-only
    ///     <see cref="ComponentInfo"/> has no manufacturer property, so read it from the saved JSON.
    /// </summary>
    public string? ManufacturerUrl { get; init; }

    /// <summary>
    ///     Gets the assets files with their target framework bindings. The dependency graph of the SBOM is the union of
    ///     the bound targets. Without one the restore graph is skipped (SBM3034) and the nuspec of the package gives the
    ///     dependencies; naming the restore graph in <see cref="Detectors"/> without one is the error SBM3001 for a
    ///     package. A folder or an installer (<see cref="PayloadDirectory"/>) takes the restore graph of the file in
    ///     addition to its <c>*.deps.json</c> files, and a binding without target frameworks stands for the only target of
    ///     the file that has the runtime identifier of the binding (several targets are the error SBM3002). See the remarks
    ///     of the class for how to obtain the file.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomAssetsBinding> Assets
    {
        get => _assets;
        init => _assets = Snapshot(value, nameof(Assets));
    }

    /// <summary>
    ///     The snapshot of <see cref="Assets"/>.
    /// </summary>
    private IReadOnlyList<SbomAssetsBinding> _assets = [];

    /// <summary>
    ///     Gets the package folders of the NuGet configuration of the build: the global packages folder and the
    ///     configured fallback folders (MSBuild gives them as <c>NuGetPackageFolders</c>). Only these folders, the folder
    ///     of the <c>NUGET_PACKAGES</c> environment variable and the default global packages folder of the user are read
    ///     for package files; a package folder that only the assets file names is refused with the warning SBM3021
    ///     unless <see cref="TrustAssetsPackageFolders"/> is set. The default is none.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> PackageFolders
    {
        get => _packageFolders;
        init => _packageFolders = Snapshot(value, nameof(PackageFolders));
    }

    /// <summary>
    ///     The snapshot of <see cref="PackageFolders"/>.
    /// </summary>
    private IReadOnlyList<string> _packageFolders = [];

    /// <summary>
    ///     Gets whether the package folders that the assets files name are trusted as they are. The default is false:
    ///     an assets file is restore output that can be tampered with, and a folder that it names must come from the NuGet
    ///     configuration (<see cref="PackageFolders"/>). Set this only for an assets file that you control.
    /// </summary>
    public bool TrustAssetsPackageFolders { get; init; }

    /// <summary>
    ///     Gets the <c>packages.config</c> files that list the packages of the subject (decision D35); the default is
    ///     none. A file that is named is the evidence for the <c>packages-config</c> detector, for a package, a folder and
    ///     an installer alike (decision D33); a file is never discovered. Every entry that a file lists is a direct
    ///     dependency, unless some entry has <c>userInstalled="true"</c>, and the dependencies of the packages are read
    ///     from their nuspec files in the folder of the restored packages (see <see cref="PackagesDirectory"/>).
    ///     A file that is missing or malformed is the warning SBM3036.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> PackagesConfigs
    {
        get => _packagesConfigs;
        init => _packagesConfigs = Snapshot(value, nameof(PackagesConfigs));
    }

    /// <summary>
    ///     The snapshot of <see cref="PackagesConfigs"/>.
    /// </summary>
    private IReadOnlyList<string> _packagesConfigs = [];

    /// <summary>
    ///     Gets the folder that holds the packages that <see cref="PackagesConfigs"/> lists (the folder that
    ///     <c>nuget install -o</c> or a <c>packages.config</c> restore fills), or null to find it: the
    ///     <c>repositoryPath</c> of the <c>nuget.config</c> above the file, the <c>packages</c> folder next to the
    ///     solution above the file, next to the file, or next to its folder. A folder that is named is trusted because it is
    ///     named; one that is found is trusted only when it lies inside the repository of the file (the folder of its
    ///     solution or <c>.git</c> folder), else it is refused with the warning SBM3021. The folder is read through the
    ///     confined reads and is never written.
    /// </summary>
    public string? PackagesDirectory { get; init; }

    /// <summary>
    ///     Gets the names of the output assemblies of the packaged project, without the file extension (the
    ///     <c>AssemblyName</c> of the build, which can differ from the package id and the project name). A shipped
    ///     binary with one of these names is the project's own and is not reported as unattributed (SBM3016). The
    ///     default is none, in which case the package id and the project name of the assets file are used.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> AssemblyNames
    {
        get => _assemblyNames;
        init => _assemblyNames = Snapshot(value, nameof(AssemblyNames));
    }

    /// <summary>
    ///     The snapshot of <see cref="AssemblyNames"/>.
    /// </summary>
    private IReadOnlyList<string> _assemblyNames = [];

    /// <summary>
    ///     Gets the names of the projects that are published as packages in the same release. An entry is the package id,
    ///     which is also the project name that the restore data records for a packable project, or an alias of a bundled
    ///     project: the name of its project file or its assembly name (the restore data names a packable project by its
    ///     package id, while its file and assembly carry another name). A bundled project reference with one of these
    ///     names keeps its real package identity (the package id); any other bundled project
    ///     is a first-party component with a generic purl (<c>pkg:generic/{name}@{version}</c>) and no NuGet purl. An entry is an id, or <c>id=version</c> to name the version
    ///     that the project is built with: a project that is published in the same release is built with the version of
    ///     the package unless an entry says otherwise, because the version that a restore wrote into an assets file is
    ///     the default <c>0.0.0</c> of a build that was given its version later. A project that the nuspec declares as
    ///     a dependency (a sibling that is packed in the same release) needs no entry: it has the version that the
    ///     nuspec declares for it.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> PublishedProjects
    {
        get => _publishedProjects;
        init => _publishedProjects = Snapshot(value, nameof(PublishedProjects));
    }

    /// <summary>
    ///     The snapshot of <see cref="PublishedProjects"/>.
    /// </summary>
    private IReadOnlyList<string> _publishedProjects = [];

    /// <summary>
    ///     Gets the names of the detectors that find the dependencies of a package, or an empty list for the default.
    ///     The standard detectors are <c>project-assets</c> (the restore graph of the bound assets files, with the
    ///     project references of the packaged project), <c>packages-config</c> (the packages that the
    ///     <see cref="PackagesConfigs"/> files list, with the dependencies that their nuspec files declare; for a package,
    ///     a folder or an installer), <c>nuspec</c> (the dependencies that the nuspec of the package
    ///     declares, at the lowest version that the package folders hold) and <c>embedded-sbom</c> (the SBOMs that
    ///     dependency packages carry in <c>_manifest/</c>, merged beneath the dependencies; it needs
    ///     <c>project-assets</c>, <c>packages-config</c> or <c>nuspec</c> for the packages to read) and <c>input-sbom</c>
    ///     (the SBOMs of <see cref="InputSboms"/>, which run whenever some are named); the names of <see cref="DetectorPlugins"/> are accepted too. Names are compared ignoring letter case.
    ///     The default (an empty list) runs the standard detectors whose evidence exists and every detector of
    ///     <see cref="DetectorPlugins"/>: the restore graph when an assets file is bound, the <c>packages-config</c>
    ///     detector when a file is named, else for a package the <c>nuspec</c> detector, and for a dependency that carries an SBOM, its merge. A list names exactly the detectors that run: leave <c>project-assets</c> out and the restore graph is
    ///     not read (no assets file is then required); leave <c>embedded-sbom</c> out and no SBOM of a dependency is
    ///     merged. A name that no detector has is the error SBM3024. A named detector that cannot apply (<c>nuspec</c> for
    ///     a folder, <c>project-assets</c> for a folder without an assets file, or <c>packages-config</c> without a file)
    ///     is ignored with the warning SBM3028.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> Detectors
    {
        get => _detectors;
        init => _detectors = Snapshot(value, nameof(Detectors));
    }

    /// <summary>
    ///     The snapshot of <see cref="Detectors"/>.
    /// </summary>
    private IReadOnlyList<string> _detectors = [];

    /// <summary>
    ///     Gets the detectors that library users add to the standard ones (see <see cref="ISbomDetector"/>). They run
    ///     after the standard detectors, in this order; the data of an earlier detector wins over that of a later one.
    ///     The MSBuild extension and the tool never load plugins: they select standard detectors by name only. The
    ///     default is none.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<ISbomDetector> DetectorPlugins
    {
        get => _detectorPlugins;
        init => _detectorPlugins = Snapshot(value, nameof(DetectorPlugins));
    }

    /// <summary>
    ///     The snapshot of <see cref="DetectorPlugins"/>.
    /// </summary>
    private IReadOnlyList<ISbomDetector> _detectorPlugins = [];

    /// <summary>
    ///     Gets whether build-time and development-only packages are recorded. The default is true.
    /// </summary>
    public bool IncludeBuildDependencies { get; init; } = true;

    /// <summary>
    ///     Gets the ids of the packages that are left out of the SBOM when they do not ship (decision D75); the default
    ///     is none. Ids are compared without regard to letter case. A named package that is build-only (a restore
    ///     dependency of the build that the nuspec does not declare and that no payload file belongs to) is left out and
    ///     reported with the information SBM3013, like a build-only package of <see cref="IncludeBuildDependencies"/>
    ///     off. A named package that ships (the nuspec declares it, or the payload holds its files) is kept and
    ///     reported with the warning SBM3052, because shipped content must not vanish from the SBOM. A name that matches
    ///     no package of the dependency graph is ignored, so one list can be shared by several projects.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> ExcludedPackages
    {
        get => _excludedPackages;
        init => _excludedPackages = Snapshot(value, nameof(ExcludedPackages));
    }

    /// <summary>
    ///     The snapshot of <see cref="ExcludedPackages"/>.
    /// </summary>
    private IReadOnlyList<string> _excludedPackages = [];

    /// <summary>
    ///     Gets whether the implicit framework packages of the project (the packages that the SDK adds, such as
    ///     <c>NETStandard.Library</c> and what only it depends on, which the restore data marks as auto-referenced) are
    ///     left out of the SBOM when they do not ship (decision D75). The default is false. A package that another
    ///     reference of the project also reaches stays. It applies to what the restore data lists, so it has no effect
    ///     without an assets file. What it leaves out is reported with the information SBM3013, and a package that ships
    ///     is never left out.
    /// </summary>
    public bool ExcludeImplicitPackages { get; init; }

    /// <summary>
    ///     Gets whether the declared license of a third-party package is copied to its concluded license, with the
    ///     provenance <c>declared-copy</c>.
    /// </summary>
    public bool ConcludeFromDeclared { get; init; }

    /// <summary>
    ///     Gets the explicit SBOM timestamp (an ISO 8601 date or time such as <c>2026-01-02T03:04:05Z</c>, or epoch
    ///     seconds), or null. Set it for byte-identical output; when it is not set, <see cref="DeterministicTimestamp"/>,
    ///     then the <c>SOURCE_DATE_EPOCH</c> environment variable (epoch seconds), and finally the current UTC time
    ///     (whole seconds) are used. An invalid value throws SBM3009.
    /// </summary>
    public string? Timestamp { get; init; }

    /// <summary>
    ///     Gets the value of NuGet's <c>DeterministicTimestamp</c>, used when <see cref="Timestamp"/> is not set. The
    ///     values <c>true</c> and <c>false</c> are ignored.
    /// </summary>
    public string? DeterministicTimestamp { get; init; }

    /// <summary>
    ///     Gets the base address of the SPDX document namespace, or null for the default.
    /// </summary>
    public string? NamespaceBase { get; init; }

    /// <summary>
    ///     Gets whether random identifiers replace the derived serial number and namespace.
    /// </summary>
    public bool RandomIdentity { get; init; }

    /// <summary>
    ///     Gets the decoration to apply to the generated document, or null for none. The decoration is applied after
    ///     the document is generated and before it is canonicalized, so its warnings
    ///     (SBM4007, SBM4008) are part of <see cref="SbomGenerationResult.Diagnostics"/>. With
    ///     <see cref="IncludeBuildDependencies"/> off, a decoration override that matches a build-only package by purl
    ///     or by name keeps that package in the document, so that the override can reclassify it as shipped (decision
    ///     D6).
    /// </summary>
    public SbomDecoration? Decoration { get; init; }

    /// <summary>
    ///     Gets more decorations that are applied, in this order, after <see cref="Decoration"/>; the default is none. A
    ///     shared decoration (the build tools of a toolchain, for example) and the decoration of a product can be
    ///     combined this way. The local <c>id</c> of an added component must be unique across all the decorations
    ///     (SBM4006 otherwise); a relationship refers to a component of another decoration by its <c>purl:</c>, because
    ///     an <c>id</c> is local to its file. An override of a later decoration sees the components that an earlier one
    ///     added.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomDecoration> Decorations
    {
        get => _decorations;
        init => _decorations = Snapshot(value, nameof(Decorations));
    }

    /// <summary>
    ///     The snapshot of <see cref="Decorations"/>.
    /// </summary>
    private IReadOnlyList<SbomDecoration> _decorations = [];

    /// <summary>
    ///     Gets the SBOMs of other tools that are named as evidence, each with the role of its root (decision D38): the
    ///     vendored code that a library contains, the SBOM of the subject that another generator wrote, or a dependency
    ///     or tool of the subject; the default is none. They are read by the <c>input-sbom</c> detector for a package, a
    ///     folder and an installer alike, and merged by the rules of embedded SBOMs. A file that is named but cannot be
    ///     used is the error SBM3041. See <see cref="SbomInputSbom"/> for the roles.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomInputSbom> InputSboms
    {
        get => _inputSboms;
        init => _inputSboms = Snapshot(value, nameof(InputSboms));
    }

    /// <summary>
    ///     The snapshot of <see cref="InputSboms"/>.
    /// </summary>
    private IReadOnlyList<SbomInputSbom> _inputSboms = [];

    /// <summary>
    ///     Gets the reviewed license conclusions of single packages (decisions D54 and D55); the default is none. Each is
    ///     applied to the NuGet components of that package id (and the version or version range, when named, and when the
    ///     declared license is still the reviewed one, when named) after the dependency graph is built and
    ///     before the decoration, with the provenance <c>review</c> and its reason. The precedence of the concluded
    ///     license is: a decoration <c>concluded-license</c>, then a reviewed conclusion, then the license URL table, then
    ///     <see cref="ConcludeFromDeclared"/>, then none. An invalid conclusion is the error SBM3048 (thrown before
    ///     anything is generated); a stale one is the warning SBM3046, an unused one the warning SBM3047 and one whose
    ///     declared license changed the warning SBM3049. See <see cref="SbomLicenseConclusion"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomLicenseConclusion> LicenseConclusions
    {
        get => _licenseConclusions;
        init => _licenseConclusions = Snapshot(value, nameof(LicenseConclusions));
    }

    /// <summary>
    ///     The snapshot of <see cref="LicenseConclusions"/>.
    /// </summary>
    private IReadOnlyList<SbomLicenseConclusion> _licenseConclusions = [];

    /// <summary>
    ///     Gets the conformance waivers of the run (issue 101); the default is none. Each accepts the finding of one
    ///     component-level conformance rule for one component, with a reason, and optionally a reviewer and an expiry date.
    ///     The waivers are recorded on the components after the decorations are applied (a decoration can state the same
    ///     waivers in its <c>waivers</c> list), and are written into the SBOM (CycloneDX component properties, an SPDX
    ///     package annotation) as a record; <see cref="SbomDocument.CheckDetailed"/> shows such a record and never applies
    ///     it, so a check of the written SBOM applies a waiver only when its caller gives it again
    ///     (<see cref="SbomCheckOptions.Waivers"/> or <see cref="SbomCheckOptions.Decorations"/>). A waived finding is listed in
    ///     <see cref="SbomProfileResult.Waived"/> and does not count; a waiver that matches no finding is the warning
    ///     SBM7312 and one that has expired the warning SBM7313. An invalid waiver is the error SBM4009 (or SBM4006 for a
    ///     duplicate, SBM4005 for a component that is not found), thrown before anything is generated, or after the
    ///     decorations for a component that is not found. See <see cref="SbomWaiver"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomWaiver> Waivers
    {
        get => _waivers;
        init => _waivers = Snapshot(value, nameof(Waivers));
    }

    /// <summary>
    ///     The snapshot of <see cref="Waivers"/>.
    /// </summary>
    private IReadOnlyList<SbomWaiver> _waivers = [];

    /// <summary>
    ///     Gets the licenses of the projects of the same build that the subject references (decision D68); the default is
    ///     none. A project that is published in the same release (a package that the subject depends on, or a project of
    ///     <see cref="PublishedProjects"/> that the subject bundles) has the license that its entry states; with no entry
    ///     its license is NOASSERTION and the warning SBM3004 (or the information SBM3045) reports it, never the license of
    ///     the subject. A project that ships inside the subject and is published nowhere else keeps the license of the
    ///     subject. An entry that is null, has no name, or has neither or both of a license and a license file is an
    ///     <see cref="ArgumentException"/> when the SBOM is generated; an invalid expression is the warning SBM1104, and a
    ///     license file that cannot be read the warning SBM3015. An entry that states the decorations of the project
    ///     (<see cref="SbomProjectLicense.Decorations"/>) lets its own concluded license reach the SBOM, replaced by the
    ///     reviewed conclusions and the decorations of the subject. See <see cref="SbomProjectLicense"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomProjectLicense> ProjectLicenses
    {
        get => _projectLicenses;
        init => _projectLicenses = Snapshot(value, nameof(ProjectLicenses));
    }

    /// <summary>
    ///     The snapshot of <see cref="ProjectLicenses"/>.
    /// </summary>
    private IReadOnlyList<SbomProjectLicense> _projectLicenses = [];

    /// <summary>
    ///     Gets the decorations of the run in the order in which they are applied: <see cref="Decoration"/> first, then
    ///     <see cref="Decorations"/>.
    /// </summary>
    internal IReadOnlyList<SbomDecoration> GetAllDecorations() =>
    [
        .. Decoration == null ? [] : new[] { Decoration },
        .. (Decorations ?? []).Where(d => d != null),
    ];

    /// <summary>
    ///     Gets whether the component rules of <see cref="ConformanceProfiles"/> also evaluate the components that do not
    ///     ship. The default is false: a component does not ship when it is not the subject and every relationship that
    ///     reaches it is a depends-on relationship with the scope build or development (the packages that the SBOM
    ///     records as CycloneDX <c>scope: excluded</c> or SPDX <c>BUILD_TOOL_OF</c>, <c>DEV_DEPENDENCY_OF</c> and the
    ///     like), so analyzers and other build tools do not give conformance warnings, and one SBM7307 information
    ///     gives the count and up to five names. They stay in the SBOM either way. Set true to evaluate every listed
    ///     component (see <see cref="SbomCheckOptions.IncludeExcluded"/>).
    /// </summary>
    public bool ConformanceIncludeExcluded { get; init; }

    /// <summary>
    ///     Gets what the conformance findings do that only the SBOM of a dependency package causes (decision D69): see
    ///     <see cref="SbomCheckOptions.UpstreamConformance"/>. The default is <see cref="SbomUpstreamConformance.Warn"/>:
    ///     one SBM7308 warning for each failed rule. <see cref="SbomUpstreamConformance.Error"/> returns SBM7309 errors,
    ///     <see cref="SbomUpstreamConformance.Ignore"/> one SBM7310 information.
    /// </summary>
    public SbomUpstreamConformance UpstreamConformance { get; init; }

    /// <summary>
    ///     Gets the names of the conformance profiles that are evaluated on the generated SBOM, whose failed rules are
    ///     returned as warnings, one per rule. The default is <c>bsi-tr-03183-2</c>, so a generated SBOM usually comes
    ///     back with several SBM72xx warnings (for example for components that have no hash or distribution URI); set
    ///     an empty list to evaluate none, or add <c>ntia-2021</c> or <c>cisa-2025</c>. The names are those of
    ///     <see cref="SbomCheckOptions.Profiles"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> ConformanceProfiles
    {
        get => _conformanceProfiles;
        init => _conformanceProfiles = Snapshot(value, nameof(ConformanceProfiles));
    }

    /// <summary>
    ///     The snapshot of the conformance profile names.
    /// </summary>
    private IReadOnlyList<string> _conformanceProfiles = ["bsi-tr-03183-2"];

    /// <summary>
    ///     Copies a list that a caller gave into a read-only snapshot, so that a later change of the caller's list
    ///     cannot change an options object that is in use (the options are immutable and thread-safe once created).
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="value">The list that the caller gave.</param>
    /// <param name="name">The name of the property that is set.</param>
    /// <returns>The read-only copy.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    internal static IReadOnlyList<T> Snapshot<T>(IReadOnlyList<T>? value, string name) =>
        new System.Collections.ObjectModel.ReadOnlyCollection<T>([.. value ?? throw new ArgumentNullException(name)]);
}
