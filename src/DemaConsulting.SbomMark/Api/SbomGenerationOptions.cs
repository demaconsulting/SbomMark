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
///     The members are <c>init</c>-only. The package identity always comes from the nuspec inside the package
///     (decision D10), so there is no name or version option.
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
    ///     <see cref="SubjectVersion"/> are required, and <see cref="PackagePath"/> and <see cref="Assets"/> are not used.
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
    ///     Gets what <see cref="PayloadDirectory"/> stands for when it describes a Windows Installer (MSI) package: the
    ///     administrative image of the MSI (the installed bytes, <see cref="SbomInstallerEvidence.InstalledBytes"/>), the
    ///     payload that is bound into an installer that is not built yet (<see cref="SbomInstallerEvidence.PayloadFolder"/>,
    ///     SBM3023) or a payload that stands in for an administrative image that could not be made (fallback evidence,
    ///     <see cref="SbomInstallerEvidence.FallbackFolder"/>, SBM3022). The default, <see cref="SbomInstallerEvidence.None"/>,
    ///     is a plain folder. Any other value is an <see cref="ArgumentException"/>. It gives the SBOM the identity of an
    ///     MSI (decision D8) and labels the evidence in its creation context.
    /// </summary>
    public SbomInstallerEvidence InstallerEvidence { get; init; }

    /// <summary>
    ///     Gets the package id that the caller expects, or null. It is cross-checked against the nuspec only: a
    ///     different value gives the warning SBM5003, and the nuspec id is used either way (decision D10).
    /// </summary>
    public string? ExpectedName { get; init; }

    /// <summary>
    ///     Gets the package version that the caller expects, or null. It is cross-checked against the nuspec only: a
    ///     different value gives the warning SBM5003, and the nuspec version is used either way (decision D10).
    /// </summary>
    public string? ExpectedVersion { get; init; }

    /// <summary>
    ///     Gets the kind of the subject: <c>library</c> (the default for a package; <c>application</c> for a folder),
    ///     <c>application</c>, <c>framework</c>,
    ///     <c>container</c>, <c>file</c> or <c>other</c>, in any letter case.
    /// </summary>
    public string? SubjectKind { get; init; }

    /// <summary>
    ///     Gets the supplier of the subject, or null to take the authors of the nuspec.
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
    ///     or repository URL.
    /// </summary>
    public string? ManufacturerUrl { get; init; }

    /// <summary>
    ///     Gets the assets files with their target framework bindings. At least one is required.
    /// </summary>
    public IReadOnlyList<SbomAssetsBinding> Assets { get; init; } = [];

    /// <summary>
    ///     Gets the package folders of the NuGet configuration of the build: the global packages folder and the
    ///     configured fallback folders (MSBuild gives them as <c>NuGetPackageFolders</c>). Only these folders, the folder
    ///     of the <c>NUGET_PACKAGES</c> environment variable and the default global packages folder of the user are read
    ///     for package files; a package folder that only the assets file names is refused with the warning SBM3021
    ///     unless <see cref="TrustAssetsPackageFolders"/> is set. The default is none.
    /// </summary>
    public IReadOnlyList<string> PackageFolders { get; init; } = [];

    /// <summary>
    ///     Gets whether the package folders that the assets files name are trusted as they are. The default is false:
    ///     an assets file is restore output that can be tampered with, and a folder that it names must come from the NuGet
    ///     configuration (<see cref="PackageFolders"/>). Set this only for an assets file that you control.
    /// </summary>
    public bool TrustAssetsPackageFolders { get; init; }

    /// <summary>
    ///     Gets the names of the output assemblies of the packaged project, without the file extension (the
    ///     <c>AssemblyName</c> of the build, which can differ from the package id and the project name). A shipped
    ///     binary with one of these names is the project's own and is not reported as unattributed (SBM3016). The
    ///     default is none, in which case the package id and the project name of the assets file are used.
    /// </summary>
    public IReadOnlyList<string> AssemblyNames { get; init; } = [];

    /// <summary>
    ///     Gets the package ids of the projects that are published as packages in the same release. A bundled project
    ///     reference with one of these ids keeps its real package identity (decision D28); any other bundled project
    ///     is a first-party component without a NuGet purl.
    /// </summary>
    public IReadOnlyList<string> PublishedProjects { get; init; } = [];

    /// <summary>
    ///     Gets whether build-time and development-only packages are recorded (decision D6). The default is true.
    /// </summary>
    public bool IncludeBuildDependencies { get; init; } = true;

    /// <summary>
    ///     Gets whether the declared license of a third-party package is copied to its concluded license, with the
    ///     provenance <c>declared-copy</c> (decision D23).
    /// </summary>
    public bool ConcludeFromDeclared { get; init; }

    /// <summary>
    ///     Gets the explicit SBOM timestamp (an ISO 8601 date or time, or epoch seconds), or null.
    /// </summary>
    public string? Timestamp { get; init; }

    /// <summary>
    ///     Gets the value of NuGet's <c>DeterministicTimestamp</c>, used when <see cref="Timestamp"/> is not set. The
    ///     values <c>true</c> and <c>false</c> are ignored (decision D7).
    /// </summary>
    public string? DeterministicTimestamp { get; init; }

    /// <summary>
    ///     Gets the base address of the SPDX document namespace, or null for the default (decision D8).
    /// </summary>
    public string? NamespaceBase { get; init; }

    /// <summary>
    ///     Gets whether random identifiers replace the derived serial number and namespace (decision D8).
    /// </summary>
    public bool RandomIdentity { get; init; }

    /// <summary>
    ///     Gets the decoration to apply to the generated document, or null for none. The decoration is applied after
    ///     the document is generated and before it is canonicalized (see the Decoration design), so its warnings
    ///     (SBM4007, SBM4008) are part of <see cref="SbomGenerationResult.Diagnostics"/>. With
    ///     <see cref="IncludeBuildDependencies"/> off, a decoration override that matches a build-only package by purl
    ///     or by name keeps that package in the document, so that the override can reclassify it as shipped (decision
    ///     D6).
    /// </summary>
    public SbomDecoration? Decoration { get; init; }

    /// <summary>
    ///     Gets the names of the conformance profiles that are evaluated on the generated SBOM, whose failed rules are
    ///     returned as warnings, one per rule (decision D22). The default is <c>bsi-tr-03183-2</c>; an empty list
    ///     evaluates none. The names are those of <see cref="SbomCheckOptions.Profiles"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> ConformanceProfiles
    {
        get => _conformanceProfiles;
        init => _conformanceProfiles = new System.Collections.ObjectModel.ReadOnlyCollection<string>(
            [.. value ?? throw new ArgumentNullException(nameof(value))]);
    }

    /// <summary>
    ///     The snapshot of the conformance profile names.
    /// </summary>
    private IReadOnlyList<string> _conformanceProfiles = ["bsi-tr-03183-2"];
}
