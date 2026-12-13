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
using DemaConsulting.SbomMark.Formats;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The standard detector <c>input-sbom</c> (decisions D31 and D38): it reads the SBOMs that the caller names, each with
///     the role of its root, and merges them into the model of the run.
/// </summary>
/// <remarks>
///     <para>
///         The detector runs after the classification (<see cref="IPostClassificationDetector"/>), so that the components
///         of the SBOM unify with those of the other evidence by canonical package URL. It reads a file only because the
///         caller named it, with a size limit and no external resolution; it never searches for files. The merge is the
///         one of embedded SBOMs (<see cref="EmbeddedSbomMerger"/>), with these differences: the root check does not
///         apply, because the role defines the root, and the source that is recorded is the file name.
///     </para>
///     <para>
///         The role decides where the root goes: <c>contained</c> makes it a component that the subject contains,
///         <c>subject</c> merges it onto the subject, and the dependency roles (<c>depends-on</c>, <c>static-link</c>,
///         <c>dynamic-link</c>, <c>build-tool</c>) make it a dependency of the subject with the scope of the role. The
///         link roles also record the linkage with the basis <c>declared</c>; the components inside a build tool carry
///         the scope of the tool, so that they do not look like shipped code. An entry that cannot be used is the error
///         SBM3041, and the other entries are still read, so that one run reports every problem. Stateless.
///     </para>
/// </remarks>
internal sealed class InputSbomDetector : IPostClassificationDetector
{
    /// <summary>
    ///     The largest SBOM that is read, in bytes.
    /// </summary>
    internal const long MaxBytes = EmbeddedSbomDetector.MaxBytes;

    /// <summary>
    ///     The role of the root of an input SBOM.
    /// </summary>
    internal enum Role
    {
        /// <summary>The root is a part of the subject, such as vendored code.</summary>
        Contained,

        /// <summary>The root is the subject.</summary>
        Subject,

        /// <summary>The root is a dependency of the subject.</summary>
        DependsOn,

        /// <summary>The root is a library that the subject links statically.</summary>
        StaticLink,

        /// <summary>The root is a library that the subject links dynamically.</summary>
        DynamicLink,

        /// <summary>The root is a tool of the build.</summary>
        BuildTool,
    }

    /// <inheritdoc />
    public string Name => GenerationProperties.InputSbomDetector;

    /// <inheritdoc />
    public void Detect(DetectionState state)
    {
        if (state.Model is not { } model || state.AddEdge is not { } addEdge)
        {
            throw new InvalidOperationException("The detector runs after the classification, with the model of the run.");
        }

        foreach (var input in state.Options.InputSboms ?? [])
        {
            if (input == null)
            {
                state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, "an input SBOM entry is null");
                continue;
            }

            Merge(state, model, addEdge, input);
        }
    }

    /// <summary>
    ///     Parses the role and the scope of an entry.
    /// </summary>
    /// <param name="roleText">The role text, or null for the default.</param>
    /// <param name="scopeText">The scope text, or null for the default of the role.</param>
    /// <param name="role">Receives the role.</param>
    /// <param name="scope">Receives the scope of the dependency edge, or null for a role without one.</param>
    /// <returns>The reason why the entry is not valid, or null when it is.</returns>
    internal static string? ParseRole(string? roleText, string? scopeText, out Role role, out DependencyScope? scope)
    {
        scope = null;
        role = Role.Contained;
        var roleName = GenerationEngine.Clean(roleText)?.ToLowerInvariant();
        switch (roleName)
        {
            case null:
            case "contained":
                role = Role.Contained;
                break;
            case "subject":
                role = Role.Subject;
                break;
            case "depends-on":
                role = Role.DependsOn;
                break;
            case "static-link":
                role = Role.StaticLink;
                break;
            case "dynamic-link":
                role = Role.DynamicLink;
                break;
            case "build-tool":
                role = Role.BuildTool;
                break;
            default:
                return "the role '" + roleText + "' is not one of contained, subject, depends-on, static-link, dynamic-link, build-tool";
        }

        var scopeName = GenerationEngine.Clean(scopeText)?.ToLowerInvariant();
        DependencyScope? given = null;
        if (scopeName != null)
        {
            given = scopeName switch
            {
                "runtime" => DependencyScope.Runtime,
                "development" => DependencyScope.Development,
                "build" => DependencyScope.Build,
                _ => null,
            };
            if (given == null)
            {
                return "the scope '" + scopeText + "' is not one of runtime, development, build";
            }
        }

        switch (role)
        {
            case Role.Contained:
            case Role.Subject:
                return given == null ? null : "the scope does not apply to the role " + (roleName ?? "contained") + ", which is not a dependency";
            case Role.StaticLink:
            case Role.DynamicLink:
                scope = DependencyScope.Runtime;
                return given is { } linked && linked != DependencyScope.Runtime
                    ? "the role " + roleName + " takes the scope runtime only"
                    : null;
            case Role.BuildTool:
                scope = given ?? DependencyScope.Build;
                return scope == DependencyScope.Runtime ? "the role build-tool takes the scope build or development" : null;
            default:
                scope = given ?? DependencyScope.Runtime;
                return null;
        }
    }

    /// <summary>
    ///     Reads one input SBOM and merges it.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="model">The model of the run.</param>
    /// <param name="addEdge">Adds a relationship to the model once.</param>
    /// <param name="input">The entry.</param>
    private static void Merge(DetectionState state, SbomModel model, Action<string, RelationshipKind, DependencyScope?, string> addEdge, SbomInputSbom input)
    {
        var path = GenerationEngine.Clean(input.Path);
        if (path == null)
        {
            state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, "an input SBOM entry has no path");
            return;
        }

        var name = System.IO.Path.GetFileName(path);
        if (ParseRole(input.Role, input.Scope, out var role, out var scope) is { } invalid)
        {
            state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, path + " (" + invalid + ")");
            return;
        }

        var sbom = Read(state, path, name);
        if (sbom == null)
        {
            return;
        }

        var subject = model.Subject ?? throw new InvalidOperationException("The model of the run has no subject.");
        var root = sbom.Model.Components[sbom.RootKey];
        var rootLabel = root.Name + (root.Version == null ? string.Empty : " " + root.Version);
        var before = model.Components.Count;
        Component? target;
        MergeSettings settings;
        if (role == Role.Subject)
        {
            target = subject;
            settings = new MergeSettings(GenerationProperties.InputSbomDetector, "input SBOM", true, false, DependencyScope.Runtime);
        }
        else
        {
            target = ResolveRootComponent(state, model, path, root, rootLabel);
            if (target == null)
            {
                return;
            }

            settings = new MergeSettings(GenerationProperties.InputSbomDetector, "input SBOM", false, true, scope ?? DependencyScope.Runtime);
            if (role == Role.Contained)
            {
                addEdge(subject.Key, RelationshipKind.Contains, null, target.Key);
            }
            else
            {
                addEdge(subject.Key, RelationshipKind.DependsOn, scope, target.Key);
            }
        }

        var excluded = EmbeddedSbomMerger.Merge(model, target, sbom, null, name, state.Diagnostics, addEdge, settings);
        if (role is Role.StaticLink or Role.DynamicLink)
        {
            // A person declared how the library is linked, which outranks anything that was inferred (decision D43)
            target.Properties[GenerationProperties.Linkage] = role == Role.StaticLink ? GenerationProperties.StaticLinkage : GenerationProperties.DynamicLinkage;
            target.Properties[GenerationProperties.LinkageBasis] = GenerationProperties.BasisDeclared;
        }

        state.Diagnostics.Add(
            "SBM3042",
            name + " (root " + rootLabel + " as " + RoleName(role) + "; " +
            (model.Components.Count - before).ToString(CultureInfo.InvariantCulture) + " components added, " +
            excluded.ToString(CultureInfo.InvariantCulture) + " build-only left out)");
    }

    /// <summary>
    ///     Checks the root of an SBOM that is merged as a dependency or a contained item, and finds or adds its
    ///     component.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="model">The model of the run.</param>
    /// <param name="path">The path of the file, for messages.</param>
    /// <param name="root">The root of the SBOM.</param>
    /// <param name="rootLabel">The name and version of the root, for messages.</param>
    /// <returns>The component, or null when the root cannot be used (SBM3041).</returns>
    private static Component? ResolveRootComponent(DetectionState state, SbomModel model, string path, Component root, string rootLabel)
    {
        var subject = model.Subject ?? throw new InvalidOperationException("The model of the run has no subject.");
        var identity = EmbeddedSbomMerger.IdentityOf(root);
        if (identity == subject.Key)
        {
            state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, path + " (its root " + rootLabel + " is the subject; use the role subject)");
            return null;
        }

        if (GenerationEngine.Clean(root.Name) == null && !PackageUrl.TryParse(root.Purl, out _))
        {
            state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, path + " (its root has no name)");
            return null;
        }

        return FindOrCreateRoot(model, root, identity);
    }

    /// <summary>
    ///     Gets the name of a role as it is written.
    /// </summary>
    /// <param name="role">The role.</param>
    /// <returns>The name.</returns>
    private static string RoleName(Role role) => role switch
    {
        Role.Subject => "subject",
        Role.DependsOn => "depends-on",
        Role.StaticLink => "static-link",
        Role.DynamicLink => "dynamic-link",
        Role.BuildTool => "build-tool",
        _ => "contained",
    };

    /// <summary>
    ///     Finds the component of the root in the model, or adds one that has the facts of the root as the SBOM gives
    ///     them; the merge then fills the rest like it does for a component that the run knows already.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="root">The root of the SBOM.</param>
    /// <param name="identity">The identity of the root.</param>
    /// <returns>The component.</returns>
    private static Component FindOrCreateRoot(SbomModel model, Component root, string identity)
    {
        if (model.Components.TryGetValue(identity, out var existing))
        {
            return existing;
        }

        var purl = PackageUrl.TryParse(root.Purl, out var parsed) ? parsed : null;
        var component = new Component
        {
            Key = identity,
            Kind = root.Kind,
            Group = root.Group,
            Name = GenerationEngine.Clean(root.Name) ?? purl!.Name,
            Version = root.Version ?? purl?.Version,
            Purl = purl?.ToString(),
            DependencyCompleteness = root.DependencyCompleteness,
            ContentCompleteness = root.ContentCompleteness,
            DeclaredLicense = LicenseValue.NoAssertion,
        };
        model.Components[identity] = component;
        return component;
    }

    /// <summary>
    ///     Reads and checks one SBOM file.
    /// </summary>
    /// <param name="state">The state of the run.</param>
    /// <param name="path">The path of the file.</param>
    /// <param name="name">The file name, for messages and provenance.</param>
    /// <returns>The SBOM, or null when it cannot be used (SBM3041).</returns>
    private static EmbeddedSbom? Read(DetectionState state, string path, string name)
    {
        byte[] content;
        try
        {
            if (!File.Exists(path))
            {
                state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, path + " (the file does not exist)");
                return null;
            }

            // Read at most one byte more than the limit, so that a file that grows after it was opened cannot exhaust
            // memory
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var buffer = new MemoryStream();
            var block = new byte[81920];
            int read;
            while (buffer.Length <= MaxBytes && (read = stream.Read(block, 0, (int)Math.Min(block.Length, MaxBytes + 1 - buffer.Length))) > 0)
            {
                buffer.Write(block, 0, read);
            }

            if (buffer.Length > MaxBytes)
            {
                state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, path + " (larger than " + (MaxBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) + " MiB)");
                return null;
            }

            content = buffer.ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, path + " (" + FirstLine(ex.Message) + ")");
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
            // The document is data that the caller supplied: whatever is wrong with it, the entry cannot be used
            state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, path + " (" + FirstLine(ex.Message) + ")");
            return null;
        }

        var roots = model.DescribedKeys.Where(model.Components.ContainsKey).Distinct(StringComparer.Ordinal).ToList();
        if (roots.Count != 1)
        {
            state.Diagnostics.Add(DiagnosticCatalog.InvalidInputSbom, path + " (" + (roots.Count == 0 ? "the SBOM describes no component" : "the SBOM describes several components") + ")");
            return null;
        }

        EmbeddedSbomDetector.ReportReading(state, name, readerDiagnostics, model);
        var isCycloneDx = detected.Format.Family == FormatFamily.CycloneDx;
        var format = (isCycloneDx ? "CycloneDX " : "SPDX ") + detected.Format.Version;
        var created = model.Timestamp?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        return new EmbeddedSbom(
            model,
            isCycloneDx ? EmbeddedSbomKind.SbomMarkCycloneDx : EmbeddedSbomKind.SbomMarkSpdx,
            name,
            roots[0],
            format,
            created);
    }

    /// <summary>
    ///     Gets the first line of a message.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The first line, trimmed.</returns>
    private static string FirstLine(string message)
    {
        var end = message.IndexOfAny(['\r', '\n']);
        return (end < 0 ? message : message[..end]).Trim();
    }
}
