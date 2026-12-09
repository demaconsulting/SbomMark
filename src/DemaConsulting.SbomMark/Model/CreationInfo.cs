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
///     The creation information of a document: who and what created it, when in the lifecycle, and why.
/// </summary>
/// <remarks>
///     Mutable while the model is built. The first organization is the BSI SBOM creator.
/// </remarks>
internal sealed class CreationInfo
{
    /// <summary>
    ///     Gets the organizations that created the document. The first one is the SBOM creator.
    /// </summary>
    public List<Party> Organizations { get; } = [];

    /// <summary>
    ///     Gets the persons that created the document.
    /// </summary>
    public List<Party> Persons { get; } = [];

    /// <summary>
    ///     Gets the tools that created the document.
    /// </summary>
    public List<ToolInfo> Tools { get; } = [];

    /// <summary>
    ///     Gets or sets the lifecycle phase of the creation, or null when unknown.
    /// </summary>
    public LifecyclePhase? Lifecycle { get; set; }

    /// <summary>
    ///     Gets or sets the generation context (CISA 2025), or null when unknown.
    /// </summary>
    public string? Context { get; set; }

    /// <summary>
    ///     Gets or sets a free-text creation comment, or null when absent.
    /// </summary>
    public string? Comment { get; set; }
}

/// <summary>
///     A tool that created a document.
/// </summary>
internal sealed class ToolInfo
{
    /// <summary>
    ///     Gets or sets the tool name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the tool version, or null when unknown.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    ///     Gets or sets the tool vendor, or null when unknown.
    /// </summary>
    public string? Vendor { get; set; }
}
