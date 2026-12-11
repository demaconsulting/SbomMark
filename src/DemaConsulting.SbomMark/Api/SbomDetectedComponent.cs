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
///     A dependency that an <see cref="ISbomDetector"/> found, with the edges to the dependencies beneath it.
/// </summary>
/// <remarks>
///     Only the package URL is required. A dependency that a detector reports is a runtime dependency of the package;
///     the build scope, development scope and payload attribution of the standard detectors are not available to
///     plugins. A package URL that is not valid, or a component without one, is skipped with the warning SBM3025.
/// </remarks>
public sealed class SbomDetectedComponent
{
    /// <summary>
    ///     Gets the package URL, for example <c>pkg:nuget/Newtonsoft.Json@13.0.3</c>. It is the identity of the
    ///     component: the package URL is canonicalized, and the same canonical value from several detectors is one
    ///     component.
    /// </summary>
    public string Purl { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the name of the component, or null to take the name from the package URL.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    ///     Gets the version, or null to take it from the package URL.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    ///     Gets the declared license as an SPDX license expression, or null when unknown. An expression that is not
    ///     valid is ignored.
    /// </summary>
    public string? License { get; init; }

    /// <summary>
    ///     Gets the name of the supplier, or null when unknown.
    /// </summary>
    public string? Supplier { get; init; }

    /// <summary>
    ///     Gets the description, or null.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    ///     Gets the home page address, or null.
    /// </summary>
    public string? Homepage { get; init; }

    /// <summary>
    ///     Gets whether the described package depends on this component directly. The default is true. Set it to false
    ///     for a component that only other components of the detection depend on; a component that nothing else
    ///     reaches is attached to the package in any case.
    /// </summary>
    public bool Direct { get; init; } = true;

    /// <summary>
    ///     Gets the package URLs of the components that this component depends on. A package URL that no component of
    ///     the SBOM has is dropped with the warning SBM3025.
    /// </summary>
    public IReadOnlyList<string> DependsOn { get; init; } = [];
}
