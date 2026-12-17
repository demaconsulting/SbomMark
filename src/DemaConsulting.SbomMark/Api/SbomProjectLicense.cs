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
///     The license of one project of the same build that the subject references, as that project declares it
///     (decision D68).
/// </summary>
/// <remarks>
///     <para>
///         A project reference of the build is a first-party component of the SBOM. When the project is published in the
///         same release (a package that the subject depends on, or a project listed in
///         <see cref="SbomGenerationOptions.PublishedProjects"/> that the subject bundles), it has a license of its own,
///         which can differ from the license of the subject: the SBOM states that license, never the one of the subject.
///         The license of a project is a property of its project file, which only the build can evaluate, so the caller
///         (the MSBuild extension does this) states it here. A project that ships inside the subject and is not
///         published elsewhere has the license of the subject and needs no entry (decision D28).
///     </para>
///     <para>
///         The entry is matched to a project of the restore graph by <see cref="Name"/> or <see cref="Alias"/> (letter
///         case is ignored), each compared with the name that the restore data gives the project (its package id), its
///         project file name and its assembly name. Exactly one of <see cref="License"/> and <see cref="LicenseFile"/> is
///         set. A license expression is the declared license of the component and, as for the subject, its concluded
///         license (a first-party component is licensed by its author). A license file becomes a <c>LicenseRef-</c> with
///         the text of the file as the declared license; it is not concluded, as for a package with a license file, until
///         a reviewed conclusion (<see cref="SbomGenerationOptions.LicenseConclusions"/>) or a decoration states the
///         license. A published project with no entry has no license (NOASSERTION, and the warning SBM3004).
///     </para>
///     <para>
///         The concluded license of the project is its own conclusion, not that of the subject (decision D68, extended in
///         0.1.6). A project concludes its own license through the decorations that it uses itself: an override of its
///         decoration that names the project and sets <c>concluded-license</c> (the reviewed conclusions of a build,
///         <see cref="SbomLicenseConclusion"/>, never conclude the license of the project itself, only that of its
///         dependencies). The caller loads those decorations with the variables of the project and states them in
///         <see cref="Decorations"/>; the generator carries the conclusion with the provenance of a decoration. A project
///         with no declared license (no entry, or an entry that cannot be resolved) carries no conclusion. A conclusion
///         that names a <c>LicenseRef-</c> is carried only when its text is known, from the license file of the project
///         or from a component of the same decoration; otherwise the project stays without a conclusion, silently. The
///         reviewed conclusions and the decorations of the subject itself replace a carried conclusion.
///     </para>
/// </remarks>
/// <example>
///     State the licenses of two projects of the build.
///     <code language="csharp">
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = "bin/Release/Contoso.Widgets.1.0.0.nupkg",
///     ProjectLicenses =
///     [
///         new SbomProjectLicense { Name = "Contoso.Widgets.Core", License = "Apache-2.0" },
///         new SbomProjectLicense { Name = "Contoso.Widgets.Data", LicenseFile = "src/Data/LICENSE.md" },
///     ],
/// });
/// </code>
/// </example>
public sealed class SbomProjectLicense
{
    /// <summary>
    ///     Gets the name of the project: its package id (which is what the restore data names a packable project), or its
    ///     project name. Compared ignoring letter case.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    ///     Gets another name of the same project, or null for none: its project file name when <see cref="Name"/> is the
    ///     package id, for example. Compared ignoring letter case.
    /// </summary>
    public string? Alias { get; init; }

    /// <summary>
    ///     Gets the SPDX license expression that the project declares (<c>PackageLicenseExpression</c>), or null or white
    ///     space when <see cref="LicenseFile"/> is set. A <c>LicenseRef-</c> needs license text, so state it with
    ///     <see cref="LicenseFile"/>.
    /// </summary>
    public string? License { get; init; }

    /// <summary>
    ///     Gets the path of the license file that the project declares (<c>PackageLicenseFile</c>), or null or white space
    ///     when <see cref="License"/> is set. The file is read as UTF-8 text of at most four megabytes; a file that is
    ///     missing, empty or larger is the warning SBM3015 and the license of the component is NOASSERTION.
    /// </summary>
    public string? LicenseFile { get; init; }

    /// <summary>
    ///     Gets the decorations of the project itself, loaded by the caller with the variables of the project (see
    ///     <see cref="SbomDecoration.LoadVariables(string)"/> and <see cref="SbomDecoration.Load(string, IReadOnlyDictionary{string, string}?)"/>);
    ///     the default is none. The generator reads only the overrides that name this project and set
    ///     <c>concluded-license</c>, and the license text of the <c>LicenseRef-</c> of the conclusion that a component
    ///     of the same decoration supplies; nothing else of these decorations reaches the SBOM. The overrides apply in
    ///     the order of the decorations, and the last override that matches wins, as in the SBOM of the project itself.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SbomDecoration> Decorations
    {
        get => _decorations;
        init => _decorations = SbomGenerationOptions.Snapshot(value, nameof(Decorations));
    }

    /// <summary>
    ///     The snapshot of <see cref="Decorations"/>.
    /// </summary>
    private IReadOnlyList<SbomDecoration> _decorations = [];
}
