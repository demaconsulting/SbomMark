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
///     A detector: the plugin interface that turns one kind of evidence about the dependencies of a package into
///     components and dependency edges.
/// </summary>
/// <remarks>
///     <para>
///         SbomMark ships the standard detectors <c>project-assets</c> (the restore graph of
///         <c>project.assets.json</c>, with the project references of the packaged project) and <c>embedded-sbom</c>
///         (the SBOMs that dependency packages carry in their <c>_manifest/</c> folder). Library users add their own
///         detectors with <see cref="SbomGenerationOptions.DetectorPlugins"/>; the MSBuild extension and the tool select
///         only the standard detectors by name (<see cref="SbomGenerationOptions.Detectors"/>) and load no other code.
///     </para>
///     <para>
///         A detector reads whatever evidence it knows (a manifest, a lock file, another tool's output) and returns
///         what it found; it decides nothing about formats, classification or licenses of the standard detectors. Each
///         component that it reports is added to the SBOM with the property <c>sbommark:detector</c> naming the
///         detector. A component that another detector (or the standard restore graph) also reports is one component:
///         it is identified by its canonical package URL, the data of the standard detector wins, a detector that comes
///         earlier in <see cref="SbomGenerationOptions.DetectorPlugins"/> wins over a later one, a value that loses
///         and differs is reported as the information SBM3027, a gap is filled from the other detector, and the
///         dependency edges are the union. A detector must read no network, must not change the files it reads and
///         should be deterministic: the same evidence must give the same result, so that the SBOM stays reproducible.
///         An exception that escapes <see cref="Detect"/> stops the generation with SBM3026.
///     </para>
/// </remarks>
/// <example>
///     A detector that reads a flat list of package URLs from a file next to the package.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// public sealed class ThirdPartyListDetector : ISbomDetector
/// {
///     public string Name => "third-party-list";
///
///     public SbomDetection Detect(SbomDetectionContext context)
///     {
///         var path = Path.Join(Path.GetDirectoryName(context.Options.PackagePath), "third-party.txt");
///         if (!File.Exists(path))
///         {
///             return new SbomDetection { Warnings = ["no third-party.txt found"] };
///         }
///
///         var components = File.ReadAllLines(path)
///             .Where(line => line.StartsWith("pkg:", StringComparison.Ordinal))
///             .Select(line => new SbomDetectedComponent { Purl = line.Trim() })
///             .ToList();
///         return new SbomDetection { Components = components };
///     }
/// }
///
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PackagePath = "bin/Release/MyLib.1.0.0.nupkg",
///     Assets = [new SbomAssetsBinding { Path = "obj/project.assets.json", TargetFrameworks = ["net10.0"] }],
///     DetectorPlugins = [new ThirdPartyListDetector()],
/// });
/// </code>
/// </example>
public interface ISbomDetector
{
    /// <summary>
    ///     Gets the name of the detector: the value that components record in <c>sbommark:detector</c> and that
    ///     <see cref="SbomGenerationOptions.Detectors"/> selects. It starts with a letter or digit and holds only
    ///     letters, digits, <c>.</c>, <c>_</c> and <c>-</c>; it must differ (ignoring letter case) from the names of the
    ///     standard detectors and of the other detectors of the run, or the generation stops with SBM3024.
    /// </summary>
    string Name { get; }

    /// <summary>
    ///     Reads the evidence of the detector and returns the components and dependency edges that it found.
    /// </summary>
    /// <param name="context">The package that is described and the options of the run.</param>
    /// <returns>The detection; an empty detection when the detector finds no evidence.</returns>
    SbomDetection Detect(SbomDetectionContext context);
}
