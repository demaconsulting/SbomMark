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
///     What the detectors of one run share: the inputs they read and the places where they record what they found.
/// </summary>
/// <remarks>
///     The restore graph (<see cref="Nodes"/>) is the evidence that the engine classifies (decision D6) and turns into
///     components; the detections of plugins are combined into the model afterwards by
///     <see cref="DetectorCombiner"/>. Mutable while the run builds it; never shared between runs.
/// </remarks>
/// <param name="options">The options of the run.</param>
/// <param name="diagnostics">The diagnostics of the run.</param>
/// <param name="access">The package folders that the run read with reduced file-access guarantees.</param>
/// <param name="nodes">The restore graph by node key.</param>
/// <param name="ownNames">The names of the project's own assemblies.</param>
/// <param name="subject">The package identity of the subject.</param>
internal sealed class DetectionState(
    SbomGenerationOptions options,
    DiagnosticList diagnostics,
    FileAccessReport access,
    SortedDictionary<string, DependencyNode> nodes,
    HashSet<string> ownNames,
    SubjectIdentity subject)
{
    /// <summary>
    ///     Gets the options of the run.
    /// </summary>
    public SbomGenerationOptions Options { get; } = options;

    /// <summary>
    ///     Gets the diagnostics of the run.
    /// </summary>
    public DiagnosticList Diagnostics { get; } = diagnostics;

    /// <summary>
    ///     Gets the package folders that the run read with reduced file-access guarantees.
    /// </summary>
    public FileAccessReport Access { get; } = access;

    /// <summary>
    ///     Gets the restore graph by node key.
    /// </summary>
    public SortedDictionary<string, DependencyNode> Nodes { get; } = nodes;

    /// <summary>
    ///     Gets the names of the project's own assemblies, in any letter case.
    /// </summary>
    public HashSet<string> OwnNames { get; } = ownNames;

    /// <summary>
    ///     Gets the package identity of the subject.
    /// </summary>
    public SubjectIdentity Subject { get; } = subject;

    /// <summary>
    ///     Gets the package id of the subject.
    /// </summary>
    public string SubjectId => Subject.Id;

    /// <summary>
    ///     Gets whether an assets file may be bound without a target framework: a folder or an installer has no
    ///     package whose frameworks name the binding, so the only target of the file is used (decision D45).
    /// </summary>
    public bool InferTargetFramework { get; init; }

    /// <summary>
    ///     Gets or sets the first assets file that was read, for the project name of the subject.
    /// </summary>
    public AssetsFile? FirstAssets { get; set; }

    /// <summary>
    ///     Gets or sets the nuspec of the subject, whose declared dependencies the <c>nuspec</c> detector reads.
    /// </summary>
    public NuspecInfo? Nuspec { get; set; }

    /// <summary>
    ///     Gets or sets the model of the run, which the detectors that run after the classification merge into; null
    ///     while the other detectors run.
    /// </summary>
    public SbomModel? Model { get; set; }

    /// <summary>
    ///     Gets or sets the components of the recorded graph nodes by node key; null while the other detectors run.
    /// </summary>
    public IReadOnlyDictionary<string, Component>? NodeComponents { get; set; }

    /// <summary>
    ///     Gets or sets the operation that adds a relationship to the model once (from, kind, scope, to); null while
    ///     the other detectors run.
    /// </summary>
    public Action<string, RelationshipKind, DependencyScope?, string>? AddEdge { get; set; }

    /// <summary>
    ///     Gets where the detectors that run after the classification write: the model of the run, the diagnostics and the
    ///     operation that adds a relationship once; null while the other detectors run.
    /// </summary>
    public MergeTarget? MergeTarget =>
        Model is { } model && AddEdge is { } addEdge ? new MergeTarget(model, Diagnostics, addEdge) : null;

    /// <summary>
    ///     Gets the names of the detectors that ran so far, in any order.
    /// </summary>
    public HashSet<string> Ran { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets or sets whether the <c>packages-config</c> detector read every file that was named, without a skipped
    ///     entry, so that the list is a complete statement of the packages of the project; null while the detector has
    ///     not run. A detector that ran is not evidence that was read.
    /// </summary>
    public bool? ListEvidenceComplete { get; set; }

    /// <summary>
    ///     Gets the detections of the plugins, in the order in which the detectors ran.
    /// </summary>
    public List<(string Detector, SbomDetection Detection)> Detections { get; } = [];
}

/// <summary>
///     The package identity of the subject of a run: the package that the SBOM describes.
/// </summary>
/// <param name="Id">The package id of the subject, which is the id of its nuspec.</param>
/// <param name="Version">The normalized version of the subject.</param>
/// <param name="Purl">The canonical package URL of the subject.</param>
internal sealed record SubjectIdentity(string Id, string Version, string Purl);
