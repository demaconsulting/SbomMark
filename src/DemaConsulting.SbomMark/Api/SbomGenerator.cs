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
///     and for folders of files from their <c>*.deps.json</c> files and the <c>packages.config</c> files that name their packages, without network access.
/// </summary>
/// <remarks>
///     Identical inputs and an identical timestamp give a byte-identical document (set
///     <see cref="SbomGenerationOptions.Timestamp"/>; without it the current time is used). Stateless and
///     thread-safe.
///     A package SBOM needs the <c>.nupkg</c> the build produced; its dependencies come from the
///     <c>project.assets.json</c> file bound to the target frameworks of the package (see <see cref="SbomAssetsBinding"/>),
///     the <c>packages.config</c> files that <see cref="SbomGenerationOptions.PackagesConfigs"/> names, or the nuspec; the package identity
///     comes from the nuspec inside the package. The remarks of <see cref="SbomGenerationOptions"/> explain how to
///     get the assets file, what is read from the package folders, and how to describe a package that you did not
///     build. A folder SBOM (see
///     <see cref="SbomGenerationOptions.PayloadDirectory"/>) is described from the <c>*.deps.json</c> files of the
///     folder and the packages lists. Warnings and information are returned in <see cref="SbomGenerationResult.Diagnostics"/>, including
///     the conformance warnings of <see cref="SbomGenerationOptions.ConformanceProfiles"/> (on by default), which
///     <see cref="SbomGenerationResult.Conformance"/> also groups by profile; a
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
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="SbomGenerationOptions.SubjectKind"/> is not known, or an entry of
    ///     <see cref="SbomGenerationOptions.ProjectLicenses"/> is null, has no name, does not state exactly one of a
    ///     license and a license file, or has a null element in <see cref="SbomProjectLicense.Decorations"/>.
    /// </exception>
    /// <exception cref="SbomException">
    ///     Thrown when an input is missing or invalid, with the error diagnostics SBM3001, SBM3002, SBM3007, SBM3009,
    ///     SBM3011 or SBM3012, SBM3051 for an invalid subject license, package URL or home page of a folder, SBM3024 or SBM3026 for a detector that cannot be used or fails, SBM3048 for an invalid reviewed
    ///     license conclusion, SBM4005, SBM4006, SBM4009, SBM4011 or SBM4012 when a decoration or a waiver cannot be applied, SBM7306 for an unknown
    ///     conformance profile, or SBM9001 on an internal error.
    /// </exception>
    public static SbomGenerationResult Generate(SbomGenerationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        try
        {
            var folder = !string.IsNullOrWhiteSpace(options.PayloadDirectory);

            // A reviewed conclusion that is not valid stops the run before anything is read (decision D54), and so does a
            // waiver that is not valid (issue 101)
            LicenseResolver.ValidateConclusions(options.LicenseConclusions);
            LicenseResolver.ValidateProjectLicenses(options.ProjectLicenses);
            WaiverEngine.ValidateOptions(options.Waivers);
            var (model, diagnostics, unattributed, unresolvedLicenses) = folder
                ? FolderEngine.Run(options)
                : GenerationEngine.Run(options);

            // The reviewed conclusions outrank the license URL table and the declared copy of the engine, and the
            // decoration outranks them (decision D54)
            foreach (var warning in LicenseResolver.ApplyConclusions(model, options.LicenseConclusions ?? []))
            {
                var at = diagnostics.ToList().FindIndex(d => IsAfter(d, warning.Code));
                var merged = diagnostics.ToList();
                merged.Insert(at < 0 ? merged.Count : at, warning);
                diagnostics = merged;
            }

            var decorations = options.GetAllDecorations();
            var attributed = new HashSet<string>(StringComparer.Ordinal);

            // The waivers that this run applies: those of its decorations and of its options, and nothing else. Whatever an
            // input SBOM or a dependency records as a waiver is never applied here, and is not imported either
            var applied = new List<AppliedWaiver>();
            if (decorations.Count > 0)
            {
                // Step 11 of the pipeline: decorate before the document canonicalizes the model
                var warnings = DecorationEngine.ApplyAll(
                    model,
                    [.. decorations.Select(d => (d.Data, d.SourceName))],
                    attributed,
                    PackageTextFiles.Create(options.PackagePath, options.PayloadDirectory),
                    applied);
                diagnostics = [.. diagnostics, .. warnings];
            }

            // The waivers that the options state are recorded on the components after the decorations have added theirs,
            // so that a waiver can name a component that a decoration added (issue 101)
            if (options.Waivers.Count > 0)
            {
                applied.AddRange(WaiverEngine.ApplyOptions(model, options.Waivers));
            }

            // The completeness that an embedded SBOM stated for its package, and the completeness that the build states for
            // a bundled project of its own, are decided on the final graph: the detectors, the plugins and the decorations
            // have added their edges, and a decoration that states it wins (decisions D63 and D67)
            EmbeddedSbomMerger.ApplyCarried(model);

            // The components that only the SBOM of a dependency package lists and that were kept (SBM3050) are counted on
            // the same final graph: a component that a later detector also produced has lost its label by now (decision D69)
            var asserted = new DiagnosticList();
            EmbeddedSbomMerger.ReportUpstreamAsserted(model, asserted);
            foreach (var info in asserted.ToList())
            {
                var at = diagnostics.ToList().FindIndex(d => IsAfter(d, info.Code));
                var merged = diagnostics.ToList();
                merged.Insert(at < 0 ? merged.Count : at, info);
                diagnostics = merged;
            }

            // The binaries that no component accounts for, except those that a decoration moved to a component
            // (decision D48), in the place of the engine's diagnostics that their code gives them
            var stray = new DiagnosticList();
            foreach (var path in unattributed.Where(p => !attributed.Contains(p)))
            {
                stray.Add("SBM3016", path);
            }

            diagnostics = [.. diagnostics.Where(d => !IsAfter(d, "SBM3016")), .. stray.ToList(), .. diagnostics.Where(d => IsAfter(d, "SBM3016"))];

            // The licenses that no rule resolved: the warning SBM3004 for a component that ships, the information SBM3045 for
            // one that does not, by the scope that the decoration left (decision D50)
            // A decoration can state the license of any component, the subject included; the one that it states is resolved
            // (decision D51), and so is the subject's undeclared license (SBM3010) when it states the declared one
            if (model.Subject?.DeclaredLicense.IsExpression == true)
            {
                diagnostics = [.. diagnostics.Where(d => d.Code != "SBM3010")];
            }

            foreach (var license in LicenseResolver.ReportUnresolved(model, unresolvedLicenses, [.. decorations.Select(d => d.SourceName)]))
            {
                var at = diagnostics.ToList().FindIndex(d => IsAfter(d, license.Code));
                var merged = diagnostics.ToList();
                merged.Insert(at < 0 ? merged.Count : at, license);
                diagnostics = merged;
            }

            var document = new SbomDocument(model, []);

            // The conformance findings of the finished (decorated) model: one warning per failed rule (decision D22)
            var conformance = RuleEngine.EvaluateForGenerationDetailed(
                document.Model,
                options.ConformanceProfiles,
                options.ConformanceIncludeExcluded,
                options.UpstreamConformance,
                applied);
            var summary = new SbomConformanceSummary(
                [.. conformance.Profiles.Select(p => new SbomProfileResult(p.Profile, p.Findings, p.Waived))],
                conformance.Notes,
                conformance.RecordedWaivers);
            return new SbomGenerationResult(document, [.. diagnostics, .. conformance.All], summary);
        }
        catch (Exception ex) when (ex is not (SbomException or ArgumentException))
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InternalError, ex.Message, null, ex);
        }
    }

    /// <summary>
    ///     Checks whether a diagnostic sorts after a code.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    /// <param name="code">The code.</param>
    /// <returns>True when the code of the diagnostic is greater in ordinal order.</returns>
    private static bool IsAfter(SbomDiagnostic diagnostic, string code) => string.CompareOrdinal(diagnostic.Code, code) > 0;
}
