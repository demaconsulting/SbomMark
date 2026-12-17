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

using System.Globalization;
using System.Security.Cryptography;
using DemaConsulting.SbomMark.Formats;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The kind of an SBOM that a dependency package carries in its <c>_manifest/</c> folder, which decides what the
///     merge knows about the document (decision D32).
/// </summary>
internal enum EmbeddedSbomKind
{
    /// <summary>The CycloneDX 1.6 document that SbomMark embeds.</summary>
    SbomMarkCycloneDx,

    /// <summary>The SPDX 2.3 document that SbomMark embeds.</summary>
    SbomMarkSpdx,

    /// <summary>The SPDX 2.2 document of Microsoft.Sbom.Targets, which marks no build-only component.</summary>
    MicrosoftSpdx,
}

/// <summary>
///     An embedded SBOM that was read and found to describe the package that carried it.
/// </summary>
/// <param name="Model">The model of the document, as the reader of its format built it (keys of the source document).</param>
/// <param name="Kind">The kind of the document.</param>
/// <param name="Path">The package-relative path of the document.</param>
/// <param name="RootKey">The key of the root component in the model.</param>
/// <param name="Format">The format and version as the provenance writes them, for example <c>cyclonedx-1.6</c>.</param>
/// <param name="Id">
///     The stable identity of the document: its CycloneDX <c>serialNumber</c> or SPDX <c>documentNamespace</c>, or
///     <c>sha256:</c> and the hash of the document when it has neither (decision D63). It holds no timestamp.
/// </param>
/// <param name="RootIsPackage">
///     True when the root of the document names the package that carried it with exactly its id and version (the
///     document makes its statements about this package); false for the placeholder versions that the SPDX 2.2 of
///     Microsoft.Sbom.Targets accepts, and for an input SBOM (decision D63).
/// </param>
internal sealed record EmbeddedSbom(
    SbomModel Model,
    EmbeddedSbomKind Kind,
    string Path,
    string RootKey,
    string Format,
    string Id,
    bool RootIsPackage = false);

/// <summary>
///     The standard detector <c>embedded-sbom</c> (decisions D31 and D32): for each dependency that flows to a
///     consumer, it reads the SBOM that the package carries in its <c>_manifest/</c> folder, checks that the SBOM
///     describes that package, and merges its components beneath the dependency.
/// </summary>
/// <remarks>
///     <para>
///         The detector runs after the classification (<see cref="IPostClassificationDetector"/>): the SBOM of a
///         build-only package is not read, because its parts do not flow to a consumer. It reads only packages whose
///         folder the trusted package folders gave (decision D12, SBM3021), through the confined reads, with a size
///         limit and no external resolution.
///     </para>
///     <para>
///         A package has at most one SBOM used. The SBOMs are looked for with the globs <c>_manifest/**/*.cdx.json</c>
///         and <c>_manifest/**/*.spdx.json</c> (decision D40), and the standard locations are preferred and tried first:
///         SbomMark's CycloneDX 1.6, then SbomMark's SPDX 2.3, then the SPDX 2.2 of Microsoft.Sbom.Targets. The first two
///         carry the scope, the declared licenses and the hashes that SbomMark writes, and the CycloneDX document comes
///         first because it is the richer of the two. The other files follow in path order; the kind of such a document
///         comes from its content (an SPDX 2.2 document is treated like the one of Microsoft.Sbom.Targets). A document
///         that is not usable is reported (SBM3029 or SBM3030) and the next one is tried; when none is usable,
///         generation falls back to the data of the other detectors. Stateless.
///     </para>
/// </remarks>
internal sealed class EmbeddedSbomDetector : IPostClassificationDetector
{
    /// <summary>
    ///     The largest SBOM that is read, in bytes.
    /// </summary>
    internal const long MaxBytes = 16L * 1024 * 1024;

    /// <summary>
    ///     The deepest level of sub-folders of <c>_manifest/</c> that is searched for other SBOMs.
    /// </summary>
    internal const int MaxDiscoveryDepth = 4;

    /// <summary>
    ///     The largest number of other SBOM files that a package is searched for.
    /// </summary>
    internal const int MaxDiscoveredFiles = 32;

    /// <summary>
    ///     The largest number of entries (files and folders) that the search for other SBOMs looks at.
    /// </summary>
    internal const int MaxDiscoveryVisited = 2048;

    /// <summary>
    ///     The standard SBOM locations in the order of preference: the path in the package, the kind, and the format
    ///     family and version that the document must have. The first two are the paths that SbomMark embeds, the third is
    ///     the path of Microsoft.Sbom.Targets.
    /// </summary>
    internal static readonly IReadOnlyList<(string Path, EmbeddedSbomKind Kind, FormatFamily Family, string? Version)> Locations =
    [
        ("_manifest/cyclonedx_1.6/manifest.cdx.json", EmbeddedSbomKind.SbomMarkCycloneDx, FormatFamily.CycloneDx, "1.6"),
        ("_manifest/spdx_2.3/manifest.spdx.json", EmbeddedSbomKind.SbomMarkSpdx, FormatFamily.Spdx, "2.3"),
        ("_manifest/spdx_2.2/manifest.spdx.json", EmbeddedSbomKind.MicrosoftSpdx, FormatFamily.Spdx, "2.2"),
    ];

    /// <inheritdoc />
    public string Name => GenerationProperties.EmbeddedSbomDetector;

    /// <inheritdoc />
    public void Detect(DetectionState state)
    {
        if (state.MergeTarget is not { } target || state.NodeComponents is not { } components)
        {
            throw new InvalidOperationException("The detector runs after the classification, with the model of the run.");
        }

        // The packages that the same release publishes: the concluded license of the root of their SBOM is carried
        // (decision D68); the setting that names them is the one for the projects that the release publishes. A
        // malformed entry is reported once by the graph stage, so the diagnostics of this parse are dropped.
        var published = DependencyGraphStage.ParsePublishedProjects(state.Options.PublishedProjects, new DiagnosticList()).Keys
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // The packages in node order, so that the result does not depend on the order of the assets file; a package
        // that no consumer receives, or that this build compiled, is not read, and neither is a development dependency
        // (a tool of the build: its parts never flow to a consumer, whatever its files resemble; decision D48)
        foreach (var node in state.Nodes.Values.Where(n => n.Included && !n.IsProject && n.Metadata != null && n.Scope == DependencyScope.Runtime &&
                                                          !n.DevelopmentDependency && n.Metadata.Nuspec?.DevelopmentDependency != true))
        {
            if (!components.TryGetValue(node.Key, out var dependency))
            {
                continue;
            }

            var sbom = Find(state, node);
            if (sbom == null)
            {
                continue;
            }

            // The package URL without the qualifiers: the feed of the restore (a local path, for example) is not part of it
            var sourcePurl = "pkg:nuget/" + Uri.EscapeDataString(node.Id) + "@" + Uri.EscapeDataString(node.Version);
            var outcome = EmbeddedSbomMerger.Merge(
                target,
                dependency,
                sbom,
                DependencyEvidence.From(node.Metadata!.Nuspec),
                sourcePurl,
                published.Contains(node.Id) ? MergeSettings.EmbeddedPublished : MergeSettings.Embedded);

            // The left-out components, the build-only ones apart from the ones that no edge of the SBOM reaches (decision
            // D69). What was kept and labeled is not counted here: SBM3050 is reported from the final model, because a
            // later detector can produce the same component, which then is no longer asserted by the SBOM alone
            state.Diagnostics.Add("SBM3031", "build-only", outcome.BuildOnly, node.Id);
            state.Diagnostics.Add("SBM3031", "not reached from the root of the SBOM", outcome.Unreached, node.Id);
        }
    }

    /// <summary>
    ///     Finds the SBOM of a package that is used: the first location, in the order of preference, whose document is
    ///     valid and describes the package.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="node">The package node, which has metadata.</param>
    /// <returns>The SBOM, or null when the package carries none that is usable.</returns>
    private static EmbeddedSbom? Find(DetectionState state, DependencyNode node)
    {
        foreach (var location in Candidates(state, node))
        {
            var raw = ConfinedFiles.ReadFile(node.Metadata!.Folder, location.Path, ReadLimited, state.Access);
            if (raw == null)
            {
                continue;
            }

            var sbom = Load(state, node, location, raw.Content);
            if (sbom != null)
            {
                return sbom;
            }
        }

        return null;
    }

    /// <summary>
    ///     Lists the SBOM files of a package in the order in which they are tried: the standard locations, then the other
    ///     files that the globs <c>_manifest/**/*.cdx.json</c> and <c>_manifest/**/*.spdx.json</c> find, in path order.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="node">The package node, which has metadata.</param>
    /// <returns>
    ///     The locations; the files are found only when the standard locations did not give a usable SBOM (the list is
    ///     lazy), and the kind and the version of such a file come from its content (the version is null).
    /// </returns>
    private static IEnumerable<(string Path, EmbeddedSbomKind Kind, FormatFamily Family, string? Version)> Candidates(
        DetectionState state,
        DependencyNode node)
    {
        foreach (var location in Locations)
        {
            yield return location;
        }

        var standard = new HashSet<string>(Locations.Select(l => l.Path), StringComparer.Ordinal);
        var found = ConfinedFiles.FindFiles(
            node.Metadata!.Folder,
            "_manifest",
            name => name.EndsWith(".cdx.json", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".spdx.json", StringComparison.OrdinalIgnoreCase),
            new WalkLimits(MaxDiscoveryDepth, MaxDiscoveredFiles, MaxDiscoveryVisited),
            out var truncated,
            state.Access);
        if (truncated)
        {
            state.Diagnostics.Add(
                DiagnosticCatalog.DependencySbomNotMerged,
                node.Id + " " + node.Version + " _manifest (the search for SBOM files was cut off at " +
                MaxDiscoveredFiles.ToString(CultureInfo.InvariantCulture) + " files, " +
                MaxDiscoveryDepth.ToString(CultureInfo.InvariantCulture) + " folder levels or " +
                MaxDiscoveryVisited.ToString(CultureInfo.InvariantCulture) + " entries)");
        }
        foreach (var path in found.Where(p => !standard.Contains(p)))
        {
            yield return path.EndsWith(".cdx.json", StringComparison.OrdinalIgnoreCase)
                ? (path, EmbeddedSbomKind.SbomMarkCycloneDx, FormatFamily.CycloneDx, null)
                : (path, EmbeddedSbomKind.SbomMarkSpdx, FormatFamily.Spdx, null);
        }
    }

    /// <summary>
    ///     Reads the content of a stream up to the size limit.
    /// </summary>
    /// <param name="stream">The open stream.</param>
    /// <returns>The content, which is null when the stream is larger than the limit.</returns>
    private static RawContent ReadLimited(Stream stream)
    {
        using var buffer = new MemoryStream();
        var block = new byte[81920];
        int read;
        while ((read = stream.Read(block, 0, block.Length)) > 0)
        {
            buffer.Write(block, 0, read);
            if (buffer.Length > MaxBytes)
            {
                return new RawContent(null);
            }
        }

        return new RawContent(buffer.ToArray());
    }

    /// <summary>
    ///     Reads and checks one SBOM of a package, and reports why it is not used.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="node">The package node.</param>
    /// <param name="location">The location that was read.</param>
    /// <param name="content">The content, or null when the file is larger than the limit.</param>
    /// <returns>The SBOM, or null when it is not usable.</returns>
    private static EmbeddedSbom? Load(
        DetectionState state,
        DependencyNode node,
        (string Path, EmbeddedSbomKind Kind, FormatFamily Family, string? Version) location,
        byte[]? content)
    {
        var label = node.Id + " " + node.Version + " " + location.Path;
        if (content == null)
        {
            state.Diagnostics.Add(DiagnosticCatalog.DependencySbomNotMerged, label + " (larger than " + (MaxBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) + " MiB)");
            return null;
        }

        SbomModel model;
        DetectedFormat detected;
        var readerDiagnostics = new DiagnosticList();
        try
        {
            detected = FormatDetector.Detect(content);
            var reader = FormatRegistry.FindReader(detected.Format) ??
                         throw new InvalidOperationException("No reader is registered for " + detected.Format + ".");
            model = reader.Read(detected, readerDiagnostics);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The document is data of a package: whatever is wrong with it, the run falls back to the other evidence
            state.Diagnostics.Add(DiagnosticCatalog.DependencySbomNotMerged, label + " (" + FirstLine(ex.Message) + ")");
            return null;
        }

        if (detected.Format.Family != location.Family || (location.Version != null && detected.Format.Version != location.Version))
        {
            state.Diagnostics.Add(
                DiagnosticCatalog.DependencySbomNotMerged,
                label + " (the document is " + detected.Format.Family + " " + detected.Format.Version + ", not " + location.Family + " " + (location.Version ?? "of this extension") + ")");
            return null;
        }

        // A file that the globs found has the kind that its content says: SPDX 2.2 is what Microsoft.Sbom.Targets writes
        var kind = location.Kind;
        if (location.Version == null && detected.Format.Family == FormatFamily.Spdx && detected.Format.Version == "2.2")
        {
            kind = EmbeddedSbomKind.MicrosoftSpdx;
        }

        var problem = Check(state, node, model, kind, out var rootKey);
        if (problem != null)
        {
            state.Diagnostics.Add("SBM3030", label + " (" + problem + ")");
            return null;
        }

        ReportReading(state, label, readerDiagnostics, model);
        var root = model.Components[rootKey];
        return new EmbeddedSbom(
            model,
            kind,
            location.Path,
            rootKey,
            FormatToken(detected.Format),
            DocumentIdentity(model, content),
            RootMatches(root, node));
    }

    /// <summary>
    ///     Gets the format of a document as the provenance writes it: the family and the version in lowercase, for
    ///     example <c>cyclonedx-1.6</c> or <c>spdx-2.3</c> (decision D63).
    /// </summary>
    /// <param name="format">The format of the document.</param>
    /// <returns>The text.</returns>
    internal static string FormatToken(FormatId format) =>
        (format.Family == FormatFamily.CycloneDx ? "cyclonedx-" : "spdx-") + format.Version;

    /// <summary>
    ///     Gets the stable identity of a document: its CycloneDX <c>serialNumber</c> or SPDX <c>documentNamespace</c>,
    ///     else <c>sha256:</c> and the hash of its bytes. The identity holds no timestamp, so a rebuild of the document
    ///     that SbomMark wrote keeps it (a generated document derives it from the artifact type and the package
    ///     identity, decision D8) (decision D63).
    /// </summary>
    /// <param name="model">The model of the document.</param>
    /// <param name="content">The bytes of the document.</param>
    /// <returns>The identity.</returns>
    internal static string DocumentIdentity(SbomModel model, byte[] content)
    {
        var declared = model.SourceIdentity?.SerialNumber ?? model.SourceIdentity?.SpdxNamespace;
        return string.IsNullOrWhiteSpace(declared)
            ? "sha256:" + ContentHashes.ToHex(CryptographicOperations.HashData(HashAlgorithmName.SHA256, content))
            : declared.Trim();
    }

    /// <summary>
    ///     Reports what the reader found in an SBOM that is used: its warnings (SBM3032) and information and the kinds
    ///     of data that the model has no place for and that are therefore not merged (SBM3033), so that nothing the
    ///     reader found is lost without a trace.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="label">The package and path of the SBOM.</param>
    /// <param name="readerDiagnostics">The diagnostics of the reader.</param>
    /// <param name="model">The model of the SBOM.</param>
    internal static void ReportReading(DetectionState state, string label, DiagnosticList readerDiagnostics, SbomModel model)
    {
        foreach (var finding in readerDiagnostics.ToList())
        {
            state.Diagnostics.Add(finding.Severity == SbomSeverity.Warning || finding.Severity == SbomSeverity.Error ? "SBM3032" : "SBM3033", label + ": " + finding.Code + " " + finding.Message);
        }

        if (model.UnmappedCounts.Count > 0)
        {
            state.Diagnostics.Add(
                "SBM3033",
                label + ": " + string.Join(", ", model.UnmappedCounts.Select(c => c.Key + " (" + c.Value.ToString(CultureInfo.InvariantCulture) + ")")) + " not merged");
        }
    }

    /// <summary>
    ///     Checks that an SBOM describes the package: one root that matches the package, a package hash that agrees
    ///     where the SBOM has one, and file hashes that agree with the files of the package folder.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="node">The package node.</param>
    /// <param name="model">The model of the SBOM.</param>
    /// <param name="kind">The kind of the SBOM.</param>
    /// <param name="rootKey">Receives the key of the root component.</param>
    /// <returns>The reason why the SBOM does not describe the package, or null when it does.</returns>
    private static string? Check(DetectionState state, DependencyNode node, SbomModel model, EmbeddedSbomKind kind, out string rootKey)
    {
        rootKey = string.Empty;
        var roots = model.DescribedKeys.Where(model.Components.ContainsKey).Distinct(StringComparer.Ordinal).ToList();
        if (roots.Count == 0)
        {
            return "the SBOM describes no component";
        }

        if (roots.Count > 1)
        {
            return "the SBOM describes several components";
        }

        rootKey = roots[0];
        var root = model.Components[rootKey];
        if (!RootMatches(root, node) && !(kind == EmbeddedSbomKind.MicrosoftSpdx && MicrosoftRootNamesPackage(model, rootKey, node)))
        {
            return "the root is " + (root.Purl ?? root.Name + (root.Version == null ? string.Empty : "@" + root.Version)) + ", not the package";
        }

        // The package hash: an SBOM cannot hold the hash of its own package, but a sidecar or a decorated document can
        if (root.Hashes[HashAlgorithmId.Sha512] is { } sha512 &&
            GenerationEngine.HexOfBase64(node.Library.Sha512) is { } expected &&
            !string.Equals(sha512, expected, StringComparison.OrdinalIgnoreCase))
        {
            return "the SHA-512 of the root differs from the package that was restored";
        }

        return FirstFileMismatch(state, node, model) is { } path ? "the hash of " + path + " differs from the file of the package" : null;
    }

    /// <summary>
    ///     Checks whether the root of an SBOM is the package. A root that has a package URL is identified by it: a NuGet
    ///     package URL must name the package (id and normalized version), and any other package URL is a different
    ///     identity (the swid URL of Microsoft.Sbom.Targets is handled by its own rule). Only a root without a package
    ///     URL is matched by name and normalized version.
    /// </summary>
    /// <param name="root">The root component.</param>
    /// <param name="node">The package node, whose version is normalized.</param>
    /// <returns>True when the root is the package.</returns>
    internal static bool RootMatches(Component root, DependencyNode node)
    {
        string? name = root.Name;
        var version = root.Version;
        if (!string.IsNullOrWhiteSpace(root.Purl))
        {
            // Any package URL is the identity of the root: a NuGet one is compared, another one (or one that is not valid)
            // names something else than the NuGet package
            if (!PackageUrl.TryParse(root.Purl, out var purl) || !string.Equals(purl!.Type, "nuget", StringComparison.Ordinal))
            {
                return false;
            }

            name = purl.Name;
            version = purl.Version;
        }

        return string.Equals(name, node.Id, StringComparison.OrdinalIgnoreCase) &&
               version != null &&
               NuGetVersion.AreEqual(version, node.Version);
    }

    /// <summary>
    ///     Checks the root of an SPDX 2.2 SBOM of Microsoft.Sbom.Targets whose version is not that of the package. The
    ///     tool writes the root before the version of the build is final: the version of the root is the placeholder
    ///     <c>0.0.0</c> or <c>1.0.0</c> (the defaults of MSBuild), or the real version of the package when the tool was run
    ///     with it, and the root has a swid package URL, which is not an identity. The root names the package when its
    ///     name is the package id and its version is such a placeholder or the normalized version of the package, or the
    ///     SBOM lists the package itself, by its NuGet package URL with the version of the package, among the
    ///     dependencies of the root.
    /// </summary>
    /// <param name="model">The model of the SBOM.</param>
    /// <param name="rootKey">The key of the root.</param>
    /// <param name="node">The package node, whose version is normalized.</param>
    /// <returns>True when the root names the package.</returns>
    private static bool MicrosoftRootNamesPackage(SbomModel model, string rootKey, DependencyNode node)
    {
        var root = model.Components[rootKey];

        // The rule is for a root without a package URL or with the swid URL that the tool writes; any other package URL
        // is an identity that has been compared already (and did not match)
        if (!string.Equals(root.Name, node.Id, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(root.Purl) &&
             !(PackageUrl.TryParse(root.Purl, out var rootPurl) && string.Equals(rootPurl!.Type, "swid", StringComparison.Ordinal))))
        {
            return false;
        }

        if (root.Version is null or "0.0.0" or "1.0.0")
        {
            return true;
        }

        // The tool is also run with the real version of the build, which leaves a root with a swid package URL and the
        // version of the package (decision D39)
        if (NuGetVersion.TryParse(root.Version, out _) && NuGetVersion.AreEqual(root.Version, node.Version))
        {
            return true;
        }

        return model.Relationships.Any(r => r.From == rootKey &&
                                            r.Kind == RelationshipKind.DependsOn &&
                                            model.Components.TryGetValue(r.To, out var listed) &&
                                            PackageUrl.TryParse(listed.Purl, out var purl) &&
                                            string.Equals(purl!.Type, "nuget", StringComparison.Ordinal) &&
                                            purl.Version != null &&
                                            string.Equals(purl.Name, node.Id, StringComparison.OrdinalIgnoreCase) &&
                                            NuGetVersion.AreEqual(purl.Version, node.Version));
    }

    /// <summary>
    ///     Finds the first file of the SBOM, in path order, whose recorded hash differs from the file of the package
    ///     folder; a file that the folder does not have is not a mismatch (NuGet does not extract every part).
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="node">The package node.</param>
    /// <param name="model">The model of the SBOM.</param>
    /// <returns>The path of the file, or null when every file that exists agrees.</returns>
    private static string? FirstFileMismatch(DetectionState state, DependencyNode node, SbomModel model)
    {
        foreach (var file in model.Files.Values.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            var algorithm = new[] { HashAlgorithmId.Sha512, HashAlgorithmId.Sha256, HashAlgorithmId.Sha1 }
                .Cast<HashAlgorithmId?>()
                .FirstOrDefault(a => file.Hashes[a!.Value] != null);
            if (algorithm == null || file.Path.Length == 0)
            {
                continue;
            }

            // The path is data of the SBOM: it is confined to the package folder like every name of untrusted data
            var actual = ConfinedFiles.ReadFile(node.Metadata!.Folder, file.Path, ContentHashes.ComputeFileHashes, state.Access);
            if (actual != null && !string.Equals(actual[algorithm.Value], file.Hashes[algorithm.Value], StringComparison.OrdinalIgnoreCase))
            {
                return file.Path;
            }
        }

        return null;
    }

    /// <summary>
    ///     Gets the first line of a message, shortened to a length that a diagnostic can carry.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The first line, at most 160 characters.</returns>
    private static string FirstLine(string message)
    {
        var line = message.Replace("\r\n", "\n").Split('\n')[0].Trim();
        return line.Length <= 160 ? line : line.Substring(0, 160);
    }

    /// <summary>
    ///     The content of a file that was read up to the size limit.
    /// </summary>
    /// <param name="Content">The content, or null when the file is larger than the limit.</param>
    private sealed record RawContent(byte[]? Content);
}
