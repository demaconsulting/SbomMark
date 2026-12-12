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
///     An SBOM of another tool that the caller names as evidence, with the role of its root (decision D38): the vendored
///     code that a library contains, the SBOM of the subject that another generator wrote, or a library, dependency or
///     tool that the subject uses.
/// </summary>
/// <remarks>
///     <para>
///         The document is read with the readers of the supported formats (CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3) and
///         merged into the generated SBOM by the rules of embedded SBOMs: components are unified by package URL, the
///         data that the generator already has wins and gaps are filled, declared licenses are copied and concluded
///         licenses are not, and components that only build-only edges reach are left out. The root check that embedded
///         SBOMs have does not apply, because <see cref="Role"/> says what the root is: a mismatch between the file and
///         the claimed root is the responsibility of the caller. The merged components record the detector
///         <c>input-sbom</c> and the property <c>sbommark:sourceSbom</c> with the file name.
///     </para>
///     <para>
///         The roles (letter case is ignored): <c>contained</c> (the default: the root becomes a component that the
///         subject contains, with its tree), <c>subject</c> (the root is the subject: the components and edges of the
///         document are added under it), <c>depends-on</c> (the root is a dependency of the subject), <c>static-link</c>
///         and <c>dynamic-link</c> (the root is a library that the subject links; a dependency with the linkage property
///         and the basis <c>declared</c>) and <c>build-tool</c> (the root is a tool of the build: a dependency with the
///         scope <c>build</c>). <see cref="Scope"/> (<c>runtime</c>, <c>development</c> or <c>build</c>) applies to the
///         dependency roles only: <c>depends-on</c> takes any scope, <c>build-tool</c> takes <c>build</c> (the default)
///         or <c>development</c>, and the link roles take <c>runtime</c>. A role or scope that is not allowed, a file
///         that is missing, larger than 16 MiB, not a supported SBOM or without exactly one root is the error SBM3041.
///     </para>
///     <para>
///         Only a file that is named is read; nothing is discovered and nothing is resolved from the network.
///     </para>
/// </remarks>
/// <example>
///     Describe a library that contains vendored code, with the SBOM that sits next to that code.
///     <code language="csharp">
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = "bin/Release/Contoso.Platform.arm.2.0.0.nupkg",
///     InputSboms = [new SbomInputSbom { Path = "thirdparty/vendor-sdk/manifest.spdx.json", Role = "contained" }],
/// });
/// </code>
/// </example>
public sealed class SbomInputSbom
{
    /// <summary>
    ///     Gets the path of the SBOM file (CycloneDX or SPDX JSON).
    /// </summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the role of the root of the document: <c>contained</c>, <c>subject</c>, <c>depends-on</c>,
    ///     <c>static-link</c>, <c>dynamic-link</c> or <c>build-tool</c>; null or empty means <c>contained</c>.
    /// </summary>
    public string? Role { get; init; }

    /// <summary>
    ///     Gets the dependency scope of a dependency role: <c>runtime</c>, <c>development</c> or <c>build</c>; null or
    ///     empty means the default of the role.
    /// </summary>
    public string? Scope { get; init; }
}
