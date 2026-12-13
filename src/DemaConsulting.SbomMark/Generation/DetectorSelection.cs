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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Chooses the detectors of a run from the options (decision D31): the standard detectors and the plugins, by
///     name.
/// </summary>
/// <remarks>
///     Stateless and thread-safe. A name that no detector has, an invalid plugin name and a duplicate name are the
///     error SBM3024.
/// </remarks>
internal static class DetectorSelection
{
    /// <summary>
    ///     Gets the standard detectors in their order of precedence. Standard detectors need no loading.
    /// </summary>
    /// <returns>New instances of the standard detectors.</returns>
    public static IReadOnlyList<IDetector> StandardDetectors() =>
        [new AssetsDetector(), new PackagesConfigDetector(), new NuspecDetector(), new EmbeddedSbomDetector(), new InputSbomDetector()];

    /// <summary>
    ///     Gets the names of the standard detectors, in their order of precedence.
    /// </summary>
    public static IReadOnlyList<string> StandardNames { get; } =
    [
        GenerationProperties.ProjectAssetsDetector,
        GenerationProperties.PackagesConfigDetector,
        GenerationProperties.NuspecDetector,
        GenerationProperties.EmbeddedSbomDetector,
        GenerationProperties.InputSbomDetector,
    ];

    /// <summary>
    ///     Gets whether a detector name is valid: it starts with a letter or digit and holds only letters, digits,
    ///     <c>.</c>, <c>_</c> and <c>-</c>.
    /// </summary>
    /// <param name="name">The name, or null.</param>
    /// <returns>True when the name is valid.</returns>
    public static bool IsValidName(string? name) =>
        name is { Length: > 0 } &&
        char.IsAsciiLetterOrDigit(name[0]) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

    /// <summary>
    ///     Selects the detectors that run.
    /// </summary>
    /// <param name="options">The options of the run.</param>
    /// <param name="diagnostics">Receives SBM3024 for a name that cannot be used, SBM3028 for a named detector that cannot apply and SBM3034 for a skipped detector.</param>
    /// <param name="folder">True when the subject is a folder or an installer image, which has no nuspec and whose restore graph needs a named assets file.</param>
    /// <returns>The detectors in the order in which they run: the standard detectors, then the plugins.</returns>
    public static IReadOnlyList<IDetector> Select(SbomGenerationOptions options, DiagnosticList diagnostics, bool folder = false)
    {
        var standard = StandardDetectors();
        var known = new HashSet<string>(StandardNames, StringComparer.OrdinalIgnoreCase);
        var plugins = SelectPlugins(options, diagnostics, known);

        var requested = (options.Detectors ?? [])
            .Select(GenerationEngine.Clean)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (requested.Count == 0)
        {
            return [.. SelectDefaultStandard(standard, options, diagnostics, folder), .. plugins];
        }

        foreach (var name in requested.Where(r => !known.Contains(r)))
        {
            diagnostics.Add(DiagnosticCatalog.InvalidDetectorName, "the detector '" + name + "' is not known; the standard detectors are " + string.Join(", ", StandardNames));
        }

        var selected = new HashSet<string>(requested, StringComparer.OrdinalIgnoreCase);
        var chosen = standard.Where(d => selected.Contains(d.Name)).ToList();
        RemoveInapplicable(chosen, options, diagnostics, folder);

        // An SBOM that the caller names is evidence that must not vanish silently: a list that leaves its detector out
        // says so
        if ((options.InputSboms ?? []).Count > 0 && !selected.Contains(GenerationProperties.InputSbomDetector))
        {
            diagnostics.Add("SBM3028", GenerationProperties.InputSbomDetector + ": input SBOMs are named but the detector is not selected, so they are not read");
        }

        // The SBOMs that packages carry are read for the packages that another detector finds; a folder has only the
        // packages that a list or an assets graph names
        if (folder && chosen.Find(d => d is EmbeddedSbomDetector) is { } embedded && !chosen.Exists(d => d is PackagesConfigDetector or AssetsDetector))
        {
            diagnostics.Add("SBM3028", embedded.Name + ": it reads the SBOMs of the packages that " + GenerationProperties.PackagesConfigDetector + " or " +
                                       GenerationProperties.ProjectAssetsDetector + " finds");
            chosen.Remove(embedded);
        }

        return [.. chosen, .. plugins.Where(d => selected.Contains(d.Name))];
    }

    /// <summary>
    ///     Wraps the plugins whose names can be used, in the order of the options.
    /// </summary>
    /// <param name="options">The options of the run.</param>
    /// <param name="diagnostics">Receives SBM3024 for a name that cannot be used and SBM3026 for a name that cannot be read.</param>
    /// <param name="known">The names in use; receives the names of the accepted plugins.</param>
    /// <returns>The accepted plugins.</returns>
    private static List<IDetector> SelectPlugins(SbomGenerationOptions options, DiagnosticList diagnostics, HashSet<string> known)
    {
        var plugins = new List<IDetector>();
        foreach (var plugin in options.DetectorPlugins ?? [])
        {
            if (plugin == null)
            {
                diagnostics.Add(DiagnosticCatalog.InvalidDetectorName, "a detector plugin is null");
                continue;
            }

            string? name;
            try
            {
                name = plugin.Name;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The name of a plugin comes from foreign code; only a failure of the process itself is not caught
                diagnostics.Add("SBM3026", plugin.GetType().Name + ": " + ex.Message);
                continue;
            }

            if (!IsValidName(name))
            {
                diagnostics.Add(DiagnosticCatalog.InvalidDetectorName, "the detector name '" + name + "' is not valid");
            }
            else if (!known.Add(name))
            {
                diagnostics.Add(DiagnosticCatalog.InvalidDetectorName, "the detector name '" + name + "' is used twice or belongs to a standard detector");
            }
            else
            {
                plugins.Add(new PluginDetector(plugin, name));
            }
        }

        return plugins;
    }

    /// <summary>
    ///     Selects the standard detectors whose evidence exists, for a run that names no detectors.
    /// </summary>
    /// <param name="standard">The standard detectors.</param>
    /// <param name="options">The options of the run.</param>
    /// <param name="diagnostics">Receives SBM3034 for the skipped assets detector.</param>
    /// <param name="folder">True when the subject is a folder or an installer image.</param>
    /// <returns>The detectors that apply, in their order of precedence.</returns>
    private static List<IDetector> SelectDefaultStandard(IReadOnlyList<IDetector> standard, SbomGenerationOptions options, DiagnosticList diagnostics, bool folder)
    {
        // The standard detectors whose evidence exists (decision D34): the restore graph needs an assets file, the
        // packages.config detector a file that is named, and the nuspec detector is the fallback of a package that
        // has no assets file. A folder has no nuspec; its restore graph is the evidence of an assets file that is
        // named (decision D45), and it reads embedded SBOMs only for the packages that a graph or a list names.
        var hasAssets = options.Assets.Count > 0;
        var hasPackagesConfig = options.PackagesConfigs.Count > 0;
        var hasInputSboms = (options.InputSboms ?? []).Count > 0;
        if (!folder && !hasAssets)
        {
            diagnostics.Add("SBM3034", GenerationProperties.ProjectAssetsDetector + ": no assets file was supplied");
        }

        return
        [
            .. standard.Where(d => d switch
            {
                AssetsDetector => hasAssets,
                PackagesConfigDetector => hasPackagesConfig,
                NuspecDetector => !folder && !hasAssets,
                EmbeddedSbomDetector => !folder || hasPackagesConfig || hasAssets,
                InputSbomDetector => hasInputSboms,
                _ => true,
            }),
        ];
    }

    /// <summary>
    ///     Removes the named detectors that cannot apply, and says so with SBM3028.
    /// </summary>
    /// <param name="chosen">The named standard detectors; the detectors that cannot apply are removed.</param>
    /// <param name="options">The options of the run.</param>
    /// <param name="diagnostics">Receives SBM3028 for each removed detector.</param>
    /// <param name="folder">True when the subject is a folder or an installer image.</param>
    private static void RemoveInapplicable(List<IDetector> chosen, SbomGenerationOptions options, DiagnosticList diagnostics, bool folder)
    {
        // A detector that is named but cannot apply is ignored, and the run says so (the restore graph of a package is
        // not one of them: without an assets file it is the error SBM3001)
        foreach (var detector in chosen.ToList())
        {
            var reason = detector switch
            {
                AssetsDetector when folder && options.Assets.Count == 0 => "no assets file was named",
                NuspecDetector when folder => "it reads the nuspec of a package",
                PackagesConfigDetector when options.PackagesConfigs.Count == 0 => "no packages.config file was named",
                InputSbomDetector when (options.InputSboms ?? []).Count == 0 => "no input SBOM was named",
                _ => null,
            };
            if (reason != null)
            {
                diagnostics.Add("SBM3028", detector.Name + ": " + reason);
                chosen.Remove(detector);
            }
        }
    }
}
