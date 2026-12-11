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

using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Combines the detections of the plugins into the model by the rules of decision D31: identity by canonical purl,
///     a fixed precedence per fact, a reported conflict, the union of the edges and the provenance of every detector.
/// </summary>
/// <remarks>
///     <para>
///         The components that the standard detectors produced are already in the model when the plugins are combined,
///         so their data wins (it comes from the trusted package folders, decision D20). Among plugins the earlier
///         detector wins. A value that loses and differs from the kept one is the information SBM3027; a gap in the
///         kept component is filled from the other detector; nothing is overwritten silently. Plugin components have
///         unknown dependency completeness: the weakest claim (decision D20). Stateless.
///     </para>
/// </remarks>
internal static class DetectorCombiner
{
    /// <summary>
    ///     Combines the detections into the model.
    /// </summary>
    /// <param name="model">The model, with the subject and the components of the standard detectors.</param>
    /// <param name="subject">The subject component, which a plugin never changes.</param>
    /// <param name="detections">The detections in the order in which the detectors ran.</param>
    /// <param name="diagnostics">Receives SBM3025 and SBM3027.</param>
    /// <param name="addDependsOn">Adds a runtime depends-on edge, once, from a component key to another.</param>
    public static void Combine(
        SbomModel model,
        Component subject,
        IEnumerable<(string Detector, SbomDetection Detection)> detections,
        DiagnosticList diagnostics,
        Action<string, string> addDependsOn)
    {
        // Components of every detection first, so that an edge can name a component that a later detector reports
        var all = new List<(string Detector, SortedDictionary<string, SbomDetectedComponent> Listed)>();
        foreach (var (detector, detection) in detections)
        {
            var listed = new SortedDictionary<string, SbomDetectedComponent>(StringComparer.Ordinal);
            foreach (var source in detection.Components ?? [])
            {
                if (source == null || !PackageUrl.TryParse(source.Purl, out var purl))
                {
                    diagnostics.Add("SBM3025", detector + ": a component has no valid package URL ('" + source?.Purl + "')");
                    continue;
                }

                // The subject is described by the engine; a plugin cannot change it
                if (purl!.Key == subject.Key || !listed.TryAdd(purl.Key, source))
                {
                    continue;
                }

                if (model.Components.TryGetValue(purl.Key, out var existing))
                {
                    Merge(existing, purl, source, detector, diagnostics);
                }
                else
                {
                    model.Components[purl.Key] = Create(purl, source, detector);
                }
            }

            all.Add((detector, listed));
        }

        // Then the edges of every detection, against the components of all of them; a component that a dependency of
        // any detection reaches does not hang off the subject unless its own detection says it is direct
        var reached = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (detector, listed) in all)
        {
            AddEdges(model, subject, detector, listed, reached, diagnostics, addDependsOn);
        }

        foreach (var (_, listed) in all)
        {
            foreach (var key in listed.Where(l => l.Value.Direct || !reached.Contains(l.Key)).Select(l => l.Key))
            {
                addDependsOn(subject.Key, key);
            }
        }
    }

    /// <summary>
    ///     Adds the dependency edges of one detection between the components of the model and records which components
    ///     they reach.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="subject">The subject.</param>
    /// <param name="detector">The name of the detector.</param>
    /// <param name="listed">The components of the detection by key.</param>
    /// <param name="reached">Receives the keys that a dependency reaches.</param>
    /// <param name="diagnostics">Receives SBM3025 for a dependency that no component has.</param>
    /// <param name="addDependsOn">Adds a runtime depends-on edge, once.</param>
    private static void AddEdges(
        SbomModel model,
        Component subject,
        string detector,
        SortedDictionary<string, SbomDetectedComponent> listed,
        HashSet<string> reached,
        DiagnosticList diagnostics,
        Action<string, string> addDependsOn)
    {
        foreach (var (key, source) in listed)
        {
            foreach (var target in source.DependsOn ?? [])
            {
                if (!PackageUrl.TryParse(target, out var targetPurl) || !model.Components.ContainsKey(targetPurl!.Key) || targetPurl.Key == subject.Key)
                {
                    diagnostics.Add("SBM3025", detector + ": the dependency '" + target + "' of '" + source.Purl + "' is not a component of the SBOM");
                    continue;
                }

                reached.Add(targetPurl.Key);
                addDependsOn(key, targetPurl.Key);
            }
        }
    }

    /// <summary>
    ///     Creates the component of a detected component that the model does not have.
    /// </summary>
    /// <param name="purl">The parsed package URL.</param>
    /// <param name="source">The detected component.</param>
    /// <param name="detector">The name of the detector.</param>
    /// <returns>The component.</returns>
    private static Component Create(PackageUrl purl, SbomDetectedComponent source, string detector)
    {
        var component = new Component
        {
            Key = purl.Key,
            Name = GenerationEngine.Clean(source.Name) ?? purl.Name,
            Version = GenerationEngine.Clean(source.Version) ?? purl.Version,
            Purl = purl.ToString(),
            Description = GenerationEngine.Clean(source.Description),
            Homepage = GenerationEngine.Clean(source.Homepage),
            DependencyCompleteness = Completeness.Unknown,
        };
        if (GenerationEngine.Clean(source.Supplier) is { } supplier)
        {
            component.Supplier = new Party { Name = supplier, Source = ValueSource.Declared };
        }

        if (ParseLicense(source.License) is { } license)
        {
            component.DeclaredLicense = license;
        }

        component.Properties[GenerationProperties.Detector] = detector;
        return component;
    }

    /// <summary>
    ///     Combines a detected component into a component that the model already has: the kept data wins, gaps are
    ///     filled, differing values are reported and the detector is recorded.
    /// </summary>
    /// <param name="existing">The component of the model.</param>
    /// <param name="purl">The parsed package URL of the detected component.</param>
    /// <param name="source">The detected component.</param>
    /// <param name="detector">The name of the detector.</param>
    /// <param name="diagnostics">Receives SBM3027 for each value that loses and differs.</param>
    private static void Merge(Component existing, PackageUrl purl, SbomDetectedComponent source, string detector, DiagnosticList diagnostics)
    {
        var label = existing.Purl ?? existing.Key;
        // The key collapses equivalent spellings of a NuGet version, so the spelling of the detector is a fact like the others
        existing.Version = Combine(existing.Version, GenerationEngine.Clean(source.Version) ?? purl.Version, "version", label, detector, diagnostics);
        existing.Description = Combine(existing.Description, source.Description, "description", label, detector, diagnostics);
        existing.Homepage = Combine(existing.Homepage, source.Homepage, "homepage", label, detector, diagnostics);

        // A supplier is named differently by every author, so a different one is no conflict (decision D40): only a gap
        // is filled
        if (existing.Supplier == null && GenerationEngine.Clean(source.Supplier) is { } supplier)
        {
            existing.Supplier = new Party { Name = supplier, Source = ValueSource.Declared };
        }

        if (ParseLicense(source.License) is { } license)
        {
            if (existing.DeclaredLicense.IsExpression)
            {
                Combine(existing.DeclaredLicense.ToString(), license.ToString(), "license", label, detector, diagnostics);
            }
            else
            {
                existing.DeclaredLicense = license;
            }
        }

        // The provenance is every detector that produced the component, sorted
        var names = new SortedSet<string>(StringComparer.Ordinal) { detector };
        if (existing.Properties.TryGetValue(GenerationProperties.Detector, out var recorded))
        {
            foreach (var name in recorded.Split(','))
            {
                names.Add(name);
            }
        }

        existing.Properties[GenerationProperties.Detector] = string.Join(",", names);
    }

    /// <summary>
    ///     Keeps the value of the model, fills a gap from the detector, and reports a value that differs.
    /// </summary>
    /// <param name="kept">The value of the model, or null.</param>
    /// <param name="offered">The value of the detector, or null.</param>
    /// <param name="fact">The name of the fact, for the report.</param>
    /// <param name="label">The component, for the report.</param>
    /// <param name="detector">The name of the detector.</param>
    /// <param name="diagnostics">Receives SBM3027.</param>
    /// <returns>The value to keep.</returns>
    private static string? Combine(string? kept, string? offered, string fact, string label, string detector, DiagnosticList diagnostics)
    {
        var value = GenerationEngine.Clean(offered);
        if (value == null)
        {
            return kept;
        }

        if (kept == null)
        {
            return value;
        }

        if (!string.Equals(kept, value, StringComparison.Ordinal))
        {
            diagnostics.Add("SBM3027", label + ": " + fact + " '" + kept + "' is kept, '" + value + "' of the detector '" + detector + "' differs");
        }

        return kept;
    }

    /// <summary>
    ///     Parses the declared license of a detected component.
    /// </summary>
    /// <param name="text">The license expression, or null.</param>
    /// <returns>The license, or null when the text is empty, not valid or refers to a license text (LicenseRef).</returns>
    private static LicenseValue? ParseLicense(string? text)
    {
        if (GenerationEngine.Clean(text) is not { } clean ||
            !LicenseValue.TryParse(clean, out var value, out _) ||
            !value.IsExpression ||
            value.Expression!.GetLicenseRefs().Any())
        {
            return null;
        }

        return value;
    }
}
