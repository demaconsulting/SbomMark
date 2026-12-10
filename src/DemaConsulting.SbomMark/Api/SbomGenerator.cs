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

using DemaConsulting.SbomMark.Conformance;
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark;

/// <summary>
///     Generates SBOMs for NuGet packages from the produced package, its restore data and the local package folders,
///     and for folders of files from their <c>*.deps.json</c> files, without network access.
/// </summary>
/// <remarks>
///     Identical inputs and an identical timestamp give a byte-identical document. Stateless and thread-safe.
/// </remarks>
public static class SbomGenerator
{
    /// <summary>
    ///     Generates the SBOM of a NuGet package, or of a folder when <see cref="SbomGenerationOptions.PayloadDirectory"/>
    ///     is set.
    /// </summary>
    /// <param name="options">The generation inputs.</param>
    /// <returns>
    ///     The generated document and the warnings and information of the run, which include one conformance warning
    ///     per failed rule of <see cref="SbomGenerationOptions.ConformanceProfiles"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <see cref="SbomGenerationOptions.SubjectKind"/> is not known.</exception>
    /// <exception cref="SbomException">
    ///     Thrown when an input is missing or invalid, with the error diagnostics SBM3001, SBM3002, SBM3007, SBM3009,
    ///     SBM3011 or SBM3012, SBM4005, SBM4006 or SBM4009 when a decoration cannot be applied, SBM7306 for an unknown
    ///     conformance profile, or SBM9001 on an internal error.
    /// </exception>
    public static SbomGenerationResult Generate(SbomGenerationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        try
        {
            var (model, diagnostics) = string.IsNullOrWhiteSpace(options.PayloadDirectory)
                ? GenerationEngine.Run(options)
                : FolderEngine.Run(options);
            if (options.Decoration is { } decoration)
            {
                // Step 11 of the pipeline: decorate before the document canonicalizes the model
                var warnings = DecorationEngine.Apply(model, decoration.Data, decoration.SourceName);
                diagnostics = [.. diagnostics, .. warnings];
            }

            var document = new SbomDocument(model, []);

            // The conformance findings of the finished (decorated) model: one warning per failed rule (decision D22)
            var conformance = RuleEngine.EvaluateForGeneration(document.Model, options.ConformanceProfiles);
            return new SbomGenerationResult(document, [.. diagnostics, .. conformance]);
        }
        catch (Exception ex) when (ex is not (SbomException or ArgumentException))
        {
            throw DiagnosticCatalog.Exception("SBM9001", ex.Message, null, ex);
        }
    }
}
