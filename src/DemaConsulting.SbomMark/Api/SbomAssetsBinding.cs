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
///     Binds a <c>project.assets.json</c> file to the target frameworks (and the optional runtime identifier) whose
///     dependency graph it supplies.
/// </summary>
/// <remarks>
///     The graph must come from explicitly bound inputs, so that a stale or unrelated assets file cannot produce a
///     confident but wrong graph. A binding without target frameworks is an error (SBM3002) for a package; for a folder
///     or an installer it stands for the only target of the file that has the runtime identifier of the binding.
///     The file is the <c>project.assets.json</c> that NuGet restore writes (by default in the <c>obj</c> folder of
///     the project that was built into the package); the dependency components of the SBOM are the entries of its
///     <c>targets</c> section for each bound target framework (and runtime identifier, when given). A framework
///     that the file does not have is the error SBM3002.
/// </remarks>
public sealed class SbomAssetsBinding
{
    /// <summary>
    ///     Gets the path of the assets file.
    /// </summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>
    ///     The snapshot of <see cref="TargetFrameworks"/>.
    /// </summary>
    private IReadOnlyList<string> _targetFrameworks = [];

    /// <summary>
    ///     Gets the target frameworks of the file that the package is built for, for example <c>net10.0</c>. The values
    ///     are copied when the property is set, so a later change of the caller's list has no effect.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> TargetFrameworks
    {
        get => _targetFrameworks;
        init => _targetFrameworks = SbomGenerationOptions.Snapshot(value, nameof(TargetFrameworks));
    }

    /// <summary>
    ///     Gets the runtime identifier of the targets, or null when the targets have none.
    /// </summary>
    public string? RuntimeIdentifier { get; init; }

    /// <summary>
    ///     Gets whether the file is the restore data of a project whose output the package bundles. The default is false.
    /// </summary>
    /// <remarks>
    ///     A package that ships the output of another project (a tool or a task assembly published into
    ///     <c>tools/</c>) has no restore data of its own for it. Bind that project's <c>project.assets.json</c> with this
    ///     flag, and the project becomes a bundled component with its own assemblies, directly under the package,
    ///     with the packages and projects of its restore graph beneath it, so that every shipped file belongs to a
    ///     component (decision D28). The project has the identity of a published project (a NuGet package URL with the
    ///     version of the package) when its name is listed in <see cref="SbomGenerationOptions.PublishedProjects"/>,
    ///     and is a first-party component otherwise.
    /// </remarks>
    public bool Bundled { get; init; }
}
