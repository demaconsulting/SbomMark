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

using Microsoft.Build.Framework;
using SbomMark.Core;

namespace SbomMark.MSBuild;

/// <summary>
///     MSBuild task that generates the software bills of materials of a project during <c>dotnet pack</c>.
/// </summary>
/// <remarks>
///     This is the scaffold's placeholder task. It proves that the package loads the task and the core library
///     from <c>tools/netstandard2.0/</c> and reports that SBOM generation is not implemented yet. It calls the
///     core library through its public API only.
/// </remarks>
public sealed class SbomMarkTask : Microsoft.Build.Utilities.Task
{
    /// <summary>
    ///     Gets or sets the name of the project whose SBOMs are generated.
    /// </summary>
    [Required]
    public string ProjectName { get; set; } = string.Empty;

    /// <summary>
    ///     Reports that SBOM generation for the project is not implemented yet.
    /// </summary>
    /// <returns><see langword="true"/>, because the placeholder task cannot fail.</returns>
    public override bool Execute()
    {
        Log.LogMessage(
            MessageImportance.High,
            "SbomMark {0}: SBOM generation for '{1}' is not implemented yet.",
            SbomMarkLibrary.Version,
            ProjectName);
        return true;
    }
}
