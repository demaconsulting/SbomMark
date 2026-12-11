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
///     Identical inputs and an identical timestamp give a byte-identical document (set
///     <see cref="SbomGenerationOptions.Timestamp"/>; without it the current time is used). Stateless and
///     thread-safe.
///     A package SBOM needs the <c>.nupkg</c> the build produced and at least one <c>project.assets.json</c> file
///     bound to the target frameworks of the package (see <see cref="SbomAssetsBinding"/>); the package identity
///     comes from the nuspec inside the package. The remarks of <see cref="SbomGenerationOptions"/> explain how to
///     get the assets file, what is read from the package folders, and how to describe a package that you did not
///     build. A folder SBOM (see
///     <see cref="SbomGenerationOptions.PayloadDirectory"/>) is described from the <c>*.deps.json</c> files of the
///     folder. Warnings and information are returned in <see cref="SbomGenerationResult.Diagnostics"/>, including
///     the conformance warnings of <see cref="SbomGenerationOptions.ConformanceProfiles"/> (on by default); a
///     missing or invalid input throws an <see cref="SbomException"/> instead.
/// </remarks>
/// <example>
///     Generate the SBOM of a package, save it in both formats and list the warnings.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = "bin/Release/MyLib.1.0.0.nupkg",
///     Assets = [new SbomAssetsBinding { Path = "obj/project.assets.json", TargetFrameworks = ["net10.0"] }],
///     PackageFolders = ["/home/me/.nuget/packages"],
/// });
///
/// result.Document.Save("MyLib.cdx.json", SbomFormat.CycloneDx);
/// result.Document.Save("MyLib.spdx.json", SbomFormat.Spdx);
/// foreach (var diagnostic in result.Diagnostics)
/// {
///     Console.WriteLine(diagnostic); // the code, the message and the location of the finding
/// }
/// </code>
///     Describe a publish folder instead of a package.
///     <code language="csharp">
/// var folder = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PayloadDirectory = "publish",
///     SubjectName = "MyApp",
///     SubjectVersion = "1.0.0",
/// });
/// </code>
///     Describe a package that you did not build: restore a throwaway project that references it
///     (<c>dotnet new classlib -o probe</c> and <c>dotnet add probe package Some.Package --version 1.2.3</c>), bind
///     its assets file, and fix the timestamp for reproducible output.
///     <code language="csharp">
/// var third = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = "some.package.1.2.3.nupkg",
///     Assets = [new SbomAssetsBinding { Path = "probe/obj/project.assets.json", TargetFrameworks = ["net10.0"] }],
///     Timestamp = "2026-01-02T03:04:05Z",
///     ConformanceProfiles = [],
/// });
/// </code>
/// </example>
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
    ///     SBM3011 or SBM3012, SBM3024 or SBM3026 for a detector that cannot be used or fails, SBM4005, SBM4006 or SBM4009 when a decoration cannot be applied, SBM7306 for an unknown
    ///     conformance profile, or SBM9001 on an internal error.
    /// </exception>
    public static SbomGenerationResult Generate(SbomGenerationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        try
        {
            var folder = !string.IsNullOrWhiteSpace(options.PayloadDirectory);
            var (model, diagnostics) = folder
                ? FolderEngine.Run(options)
                : GenerationEngine.Run(options);
            if (folder && (options.Detectors.Count > 0 || options.DetectorPlugins.Count > 0))
            {
                // Detectors describe packages; a folder takes its components from its *.deps.json files
                diagnostics = [.. diagnostics, DiagnosticCatalog.Create("SBM3028", "the detector selection was ignored", null)];
            }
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
