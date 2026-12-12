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
    public static IReadOnlyList<IDetector> StandardDetectors() => [new AssetsDetector(), new NuspecDetector(), new EmbeddedSbomDetector()];

    /// <summary>
    ///     Gets the names of the standard detectors, in their order of precedence.
    /// </summary>
    public static IReadOnlyList<string> StandardNames { get; } =
        [GenerationProperties.ProjectAssetsDetector, GenerationProperties.NuspecDetector, GenerationProperties.EmbeddedSbomDetector];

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
    /// <param name="diagnostics">Receives SBM3024 for a name that cannot be used.</param>
    /// <returns>The detectors in the order in which they run: the standard detectors, then the plugins.</returns>
    public static IReadOnlyList<IDetector> Select(SbomGenerationOptions options, DiagnosticList diagnostics)
    {
        var standard = StandardDetectors();
        var plugins = new List<IDetector>();
        var known = new HashSet<string>(StandardNames, StringComparer.OrdinalIgnoreCase);
        foreach (var plugin in options.DetectorPlugins ?? [])
        {
            if (plugin == null)
            {
                diagnostics.Add("SBM3024", "a detector plugin is null");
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
                diagnostics.Add("SBM3024", "the detector name '" + name + "' is not valid");
            }
            else if (!known.Add(name))
            {
                diagnostics.Add("SBM3024", "the detector name '" + name + "' is used twice or belongs to a standard detector");
            }
            else
            {
                plugins.Add(new PluginDetector(plugin, name));
            }
        }

        var requested = (options.Detectors ?? [])
            .Select(GenerationEngine.Clean)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (requested.Count == 0)
        {
            // The standard detectors whose evidence exists (decision D34): the restore graph needs an assets file, and
            // the nuspec detector is the fallback when there is none
            var hasAssets = options.Assets.Count > 0;
            if (!hasAssets)
            {
                diagnostics.Add("SBM3034", GenerationProperties.ProjectAssetsDetector + ": no assets file was supplied");
            }

            return
            [
                .. standard.Where(d => d is AssetsDetector ? hasAssets : d is not NuspecDetector || !hasAssets),
                .. plugins,
            ];
        }

        foreach (var name in requested.Where(r => !known.Contains(r)))
        {
            diagnostics.Add("SBM3024", "the detector '" + name + "' is not known; the standard detectors are " + string.Join(", ", StandardNames));
        }

        var selected = new HashSet<string>(requested, StringComparer.OrdinalIgnoreCase);
        return [.. standard.Where(d => selected.Contains(d.Name)), .. plugins.Where(d => selected.Contains(d.Name))];
    }
}
