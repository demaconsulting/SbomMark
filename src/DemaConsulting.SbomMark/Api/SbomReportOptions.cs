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
///     How the dependency report groups its components. A grouped table leaves out the column of the grouped-by field,
///     because the group heading already shows it.
/// </summary>
public enum SbomReportGrouping
{
    /// <summary>One table per section.</summary>
    None = 0,

    /// <summary>One table per license expression.</summary>
    License = 1,

    /// <summary>One table per supplier.</summary>
    Supplier = 2,
}

/// <summary>
///     Which dependencies the dependency report lists.
/// </summary>
public enum SbomReportDependencies
{
    /// <summary>The direct dependencies only (the default).</summary>
    Direct = 0,

    /// <summary>The direct and the transitive dependencies.</summary>
    All = 1,
}

/// <summary>
///     The options of <see cref="SbomDocument.WriteDependencyReport"/>.
/// </summary>
/// <remarks>
///     The defaults list the direct, shipped dependencies without grouping, so that the report names what people
///     chose and what ships. The choices are independent of each other.
/// </remarks>
public sealed class SbomReportOptions
{
    /// <summary>
    ///     Gets the heading depth of the document title (1 to 6); all other headings are relative to it. The default
    ///     is 1.
    /// </summary>
    public int Depth { get; init; } = 1;

    /// <summary>
    ///     Gets the title, or null for the default title.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    ///     Gets how the components are grouped. The default is no grouping. The tables of a group leave out the column
    ///     of the grouped-by field.
    /// </summary>
    public SbomReportGrouping GroupBy { get; init; }

    /// <summary>
    ///     Gets whether the subject and the first-party components are left out. The default is false.
    /// </summary>
    public bool ThirdPartyOnly { get; init; }

    /// <summary>
    ///     Gets which dependencies are listed. The default is <see cref="SbomReportDependencies.Direct"/>.
    /// </summary>
    public SbomReportDependencies Dependencies { get; init; }

    /// <summary>
    ///     Gets whether the build-time and development-only components are listed in a separate section after the
    ///     shipped components. The default is false.
    /// </summary>
    public bool IncludeBuildDependencies { get; init; }

    /// <summary>
    ///     Gets whether the tables have a Purl column. The default is false, so that the tables stay short
    ///     (Name, Version, License and Supplier); the package URL stays in the SBOM.
    /// </summary>
    public bool IncludePurl { get; init; }
}

/// <summary>
///     The options of <see cref="SbomDocument.WriteThirdPartyNotices"/>.
/// </summary>
/// <remarks>
///     The notices always cover every redistributed component, whatever the report options say.
/// </remarks>
public sealed class SbomNoticesOptions
{
    /// <summary>
    ///     Gets the heading depth of the document title (1 to 6); all other headings are relative to it. The default
    ///     is 1.
    /// </summary>
    public int Depth { get; init; } = 1;

    /// <summary>
    ///     Gets the title, or null for the default title.
    /// </summary>
    public string? Title { get; init; }
}
