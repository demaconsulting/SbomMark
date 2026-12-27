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
using System.Text.Json;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     A library of an assets file (a package or a project).
/// </summary>
/// <param name="Name">The package id or project name.</param>
/// <param name="Version">The version text as written in the file.</param>
/// <param name="IsProject">True for a project reference, false for a package.</param>
/// <param name="Sha512">The base64 SHA-512 of the package file, or null.</param>
/// <param name="Path">The package folder path relative to the package folder (<c>id/version</c>), or null.</param>
/// <param name="Files">The package-relative file paths of the package.</param>
internal sealed record AssetsLibrary(
    string Name,
    string Version,
    bool IsProject,
    string? Sha512,
    string? Path,
    IReadOnlyList<string> Files);

/// <summary>
///     An entry of one target of an assets file: a library as it is used by one target framework.
/// </summary>
/// <param name="Name">The library name.</param>
/// <param name="Version">The library version text.</param>
/// <param name="IsProject">True for a project reference.</param>
/// <param name="Dependencies">The dependency ids with their version ranges.</param>
/// <param name="AssemblyFiles">The compile and runtime assembly paths of the library.</param>
/// <param name="CompilesContent">True when the library has content files with the build action Compile.</param>
internal sealed record AssetsTargetEntry(
    string Name,
    string Version,
    bool IsProject,
    IReadOnlyDictionary<string, string> Dependencies,
    IReadOnlyList<string> AssemblyFiles,
    bool CompilesContent);

/// <summary>
///     A parsed <c>project.assets.json</c> (versions 3 and 4): the targets, the libraries, the direct dependencies
///     of the project and the package folders.
/// </summary>
/// <remarks>
///     Read with System.Text.Json into plain data, so the file is not held open and nothing refers to the JSON
///     document afterwards. Immutable after <see cref="Read"/>.
/// </remarks>
internal sealed class AssetsFile
{
    /// <summary>
    ///     The text between the name and the version of a target framework in the key of a target (<c>.NETCoreApp,Version=v8.0</c>).
    /// </summary>
    private const string VersionMarker = ",Version=v";

    /// <summary>
    ///     The name of the property that lists dependencies, in a target entry and in a project framework.
    /// </summary>
    private const string DependenciesProperty = "dependencies";

    /// <summary>
    ///     The sections of a target entry that list its assemblies.
    /// </summary>
    private static readonly string[] AssemblySections = ["compile", "runtime"];

    /// <summary>
    ///     The largest assets file that is read, in bytes (the file of a very large solution is some tens of MiB).
    /// </summary>
    internal const long MaxBytes = 128L * 1024 * 1024;

    /// <summary>
    ///     The targets, by raw key (<c>net10.0</c> or <c>net10.0/win-x64</c>).
    /// </summary>
    private readonly Dictionary<string, List<AssetsTargetEntry>> _targets = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     The direct dependencies per project framework alias.
    /// </summary>
    private readonly Dictionary<string, List<string>> _directPackages = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     The direct packages that the SDK adds (<c>autoReferenced</c>) per project framework alias.
    /// </summary>
    private readonly Dictionary<string, List<string>> _implicitPackages = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     The direct project references per project framework alias.
    /// </summary>
    private readonly Dictionary<string, List<string>> _directProjects = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     Gets the file format version (3 or 4).
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    ///     Gets the name of the project that the file belongs to, or null.
    /// </summary>
    public string? ProjectName { get; private set; }

    /// <summary>
    ///     Gets the path of the project file that the file belongs to as it was restored, or null. The file name of the
    ///     project can differ from <see cref="ProjectName"/>, which is the package id for a packable project.
    /// </summary>
    public string? ProjectPath { get; private set; }

    /// <summary>
    ///     Gets the version of the project that the file belongs to as it was restored (the default <c>0.0.0</c> when
    ///     the restore was not given a version), or null.
    /// </summary>
    public string? ProjectVersion { get; private set; }

    /// <summary>
    ///     Gets the package folders that hold the restored packages.
    /// </summary>
    public List<string> PackageFolders { get; } = [];

    /// <summary>
    ///     Gets the libraries by <c>name/version</c> in any letter case.
    /// </summary>
    public Dictionary<string, AssetsLibrary> Libraries { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     Reads an assets file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="diagnostics">The diagnostics that receive SBM3001.</param>
    /// <param name="maxBytes">The largest accepted file size, in bytes.</param>
    /// <returns>
    ///     The parsed file, or null when it is missing, cannot be read, is larger than <paramref name="maxBytes"/>, is
    ///     not JSON or is of an unsupported version.
    /// </returns>
    /// <remarks>
    ///     The path is chosen by the caller, so the read is bounded: the opened stream is read for at most one byte
    ///     more than the limit (a size that was looked at before opening could change), and an input or output failure
    ///     is reported as SBM3001 and never escapes.
    /// </remarks>
    public static AssetsFile? Read(string path, DiagnosticList diagnostics, long maxBytes = MaxBytes)
    {
        byte[]? bytes;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            bytes = BoundedReader.ReadBytes(stream, maxBytes);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            diagnostics.Add(DiagnosticCatalog.InvalidAssetsFile, path + " (not found)");
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            diagnostics.Add(DiagnosticCatalog.InvalidAssetsFile, path + " (cannot be read: " + ex.Message + ")");
            return null;
        }

        if (bytes == null)
        {
            var limit = maxBytes >= 1024 * 1024
                ? (maxBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) + " MiB"
                : maxBytes.ToString(CultureInfo.InvariantCulture) + " bytes";
            diagnostics.Add(DiagnosticCatalog.InvalidAssetsFile, path + " (larger than " + limit + ")");
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            var version = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("version", out var versionElement) &&
                          versionElement.ValueKind == JsonValueKind.Number && versionElement.TryGetInt32(out var number)
                ? number
                : 0;
            if (version is not (3 or 4))
            {
                diagnostics.Add(DiagnosticCatalog.InvalidAssetsFile, path + " (unsupported version " + version.ToString(CultureInfo.InvariantCulture) + ")");
                return null;
            }

            // The sections that the reader walks must have the JSON kind that it expects; anything else is malformed
            if (!root.TryGetProperty("targets", out var targets) || targets.ValueKind != JsonValueKind.Object ||
                targets.EnumerateObject().Any(t => t.Value.ValueKind != JsonValueKind.Object))
            {
                diagnostics.Add(DiagnosticCatalog.InvalidAssetsFile, path + " (malformed: targets is not an object of objects)");
                return null;
            }

            var file = new AssetsFile { Version = version };
            file.ReadLibraries(root);
            file.ReadTargets(root);
            file.ReadProject(root);
            return file;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            // Valid JSON of the wrong shape surfaces as InvalidOperationException; both are a malformed file
            diagnostics.Add(DiagnosticCatalog.InvalidAssetsFile, path + " (malformed: " + ex.Message + ")");
            return null;
        }
    }

    /// <summary>
    ///     Finds a target by framework and optional runtime identifier.
    /// </summary>
    /// <param name="framework">The target framework, for example <c>net10.0</c>.</param>
    /// <param name="runtimeIdentifier">The runtime identifier, or null.</param>
    /// <returns>The entries of the target, or null when the file has no such target.</returns>
    public IReadOnlyList<AssetsTargetEntry>? FindTarget(string framework, string? runtimeIdentifier)
    {
        var wanted = NormalizeFramework(framework) + (string.IsNullOrEmpty(runtimeIdentifier) ? string.Empty : "/" + runtimeIdentifier);
        return _targets
            .Where(pair => string.Equals(NormalizeKey(pair.Key), wanted, StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Value)
            .FirstOrDefault();
    }

    /// <summary>
    ///     Gets the normalized framework of the only target that the file has for a runtime identifier.
    /// </summary>
    /// <param name="runtimeIdentifier">The runtime identifier, or null for the targets without one.</param>
    /// <returns>The short framework name, or null when the file has none or several such targets.</returns>
    public string? SingleFramework(string? runtimeIdentifier)
    {
        var rid = runtimeIdentifier?.Trim() ?? string.Empty;
        var frameworks = _targets.Keys
            .Select(key => (Key: key, Slash: key.IndexOf('/')))
            .Where(t => rid.Length == 0
                ? t.Slash < 0
                : t.Slash >= 0 && string.Equals(t.Key.Substring(t.Slash + 1), rid, StringComparison.OrdinalIgnoreCase))
            .Select(t => NormalizeFramework(t.Slash < 0 ? t.Key : t.Key.Substring(0, t.Slash)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return frameworks.Count == 1 ? frameworks[0] : null;
    }

    /// <summary>
    ///     Gets the ids of the packages that the project references directly for a target framework.
    /// </summary>
    /// <param name="framework">The target framework.</param>
    /// <returns>The package ids; empty when the framework is not in the file.</returns>
    public IReadOnlyList<string> DirectPackages(string framework) => Lookup(_directPackages, framework);

    /// <summary>
    ///     Gets the ids of the direct packages that the SDK adds to the project for a target framework: the
    ///     dependencies that the restore data marks <c>autoReferenced</c> (<c>NETStandard.Library</c> of a
    ///     <c>netstandard2.0</c> project, for example). They are a subset of <see cref="DirectPackages"/>.
    /// </summary>
    /// <param name="framework">The target framework.</param>
    /// <returns>The package ids; empty when the framework is not in the file or the SDK adds none.</returns>
    public IReadOnlyList<string> ImplicitPackages(string framework) => Lookup(_implicitPackages, framework);

    /// <summary>
    ///     Gets the names of the projects that the project references directly for a target framework.
    /// </summary>
    /// <param name="framework">The target framework.</param>
    /// <returns>The project names; empty when none are known.</returns>
    public IReadOnlyList<string> DirectProjects(string framework) => Lookup(_directProjects, framework);

    /// <summary>
    ///     Normalizes a target framework name to its short folder form (<c>net10.0</c>, <c>netstandard2.0</c>).
    /// </summary>
    /// <param name="framework">The long or short framework name.</param>
    /// <returns>The lowercase short name.</returns>
    internal static string NormalizeFramework(string framework)
    {
        var text = framework.Trim();

        // The native frameworks of C and C++ packages (decision D39): `native`, `native0.0` (a nuspec group) and
        // `native,Version=v0.0` (an assets target) are one name
        if (IsNative(text))
        {
            return "native";
        }

        var marker = text.IndexOf(VersionMarker, StringComparison.OrdinalIgnoreCase);
        if (marker < 0)
        {
            return text.ToLowerInvariant();
        }

        var family = text.Substring(0, marker);
        var version = text.Substring(marker + VersionMarker.Length);
        var comma = version.IndexOf(',');
        if (comma >= 0)
        {
            version = version.Substring(0, comma);
        }

        if (family.Equals(".NETStandard", StringComparison.OrdinalIgnoreCase))
        {
            return "netstandard" + version;
        }

        if (family.Equals(".NETFramework", StringComparison.OrdinalIgnoreCase))
        {
            return "net" + version.Replace(".", string.Empty);
        }

        if (family.Equals(".NETCoreApp", StringComparison.OrdinalIgnoreCase))
        {
            return (System.Version.TryParse(version, out var parsed) && parsed.Major >= 5 ? "net" : "netcoreapp") + version;
        }

        return text.ToLowerInvariant();
    }

    /// <summary>
    ///     Checks whether a framework name is the native framework: <c>native</c>, optionally followed by a version
    ///     (<c>native0.0</c>), or in the long form <c>native,Version=v0.0</c>.
    /// </summary>
    /// <param name="text">The trimmed framework name.</param>
    /// <returns>True when the name is a native framework.</returns>
    private static bool IsNative(string text)
    {
        if (!text.StartsWith("native", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = text.Substring("native".Length);
        if (rest.StartsWith(VersionMarker, StringComparison.OrdinalIgnoreCase))
        {
            rest = rest.Substring(VersionMarker.Length);
            var comma = rest.IndexOf(',');
            if (comma >= 0)
            {
                rest = rest.Substring(0, comma);
            }
        }

        return rest.All(c => char.IsAsciiDigit(c) || c == '.');
    }

    /// <summary>
    ///     Normalizes the key of a target (<c>framework</c> or <c>framework/rid</c>).
    /// </summary>
    /// <param name="key">The raw key.</param>
    /// <returns>The normalized key.</returns>
    private static string NormalizeKey(string key)
    {
        var slash = key.IndexOf('/');
        return slash < 0
            ? NormalizeFramework(key)
            : string.Concat(NormalizeFramework(key[..slash]), key.AsSpan(slash));
    }

    /// <summary>
    ///     Looks up a per-framework list by the normalized framework name.
    /// </summary>
    /// <param name="source">The lists by raw framework alias.</param>
    /// <param name="framework">The framework to find.</param>
    /// <returns>The list, or an empty list.</returns>
    private static List<string> Lookup(Dictionary<string, List<string>> source, string framework)
    {
        var wanted = NormalizeFramework(framework);
        return source
            .Where(pair => string.Equals(NormalizeFramework(pair.Key), wanted, StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Value)
            .FirstOrDefault() ?? [];
    }

    /// <summary>
    ///     Splits a <c>name/version</c> key at its last slash.
    /// </summary>
    /// <remarks>
    ///     NuGet writes every library of an assets file as <c>id/version</c>; a key without a name or a version cannot
    ///     identify a package, so the file is malformed.
    /// </remarks>
    /// <param name="key">The key.</param>
    /// <returns>The name and the version, both not empty or white space.</returns>
    /// <exception cref="FormatException">Thrown when the key has no name or no version (empty or white space).</exception>
    private static (string Name, string Version) SplitKey(string key)
    {
        var slash = key.LastIndexOf('/');
        var (name, version) = slash < 0 ? (key, string.Empty) : (key.Substring(0, slash), key.Substring(slash + 1));
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(version))
        {
            throw new FormatException("the library key '" + key + "' is not name/version");
        }

        return (name, version);
    }

    /// <summary>
    ///     Reads the <c>libraries</c> section.
    /// </summary>
    /// <param name="root">The document root.</param>
    private void ReadLibraries(JsonElement root)
    {
        if (!root.TryGetProperty("libraries", out var libraries) || libraries.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var property in libraries.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Object))
        {
            var (name, version) = SplitKey(property.Name);

            // Only string entries are file names; other kinds are ignored
            var files = property.Value.TryGetProperty("files", out var fileArray) && fileArray.ValueKind == JsonValueKind.Array
                ? fileArray.EnumerateArray().Where(f => f.ValueKind == JsonValueKind.String).Select(f => f.GetString())
                    .OfType<string>().Where(f => f.Length > 0 && !f.EndsWith('/')).ToList()
                : [];
            Libraries[property.Name] = new AssetsLibrary(
                name,
                version,
                string.Equals(GetString(property.Value, "type"), "project", StringComparison.OrdinalIgnoreCase),
                GetString(property.Value, "sha512"),
                GetString(property.Value, "path"),
                files);
        }
    }

    /// <summary>
    ///     Reads the <c>targets</c> section.
    /// </summary>
    /// <param name="root">The document root.</param>
    private void ReadTargets(JsonElement root)
    {
        foreach (var target in root.GetProperty("targets").EnumerateObject())
        {
            var entries = target.Value.EnumerateObject()
                .Where(l => l.Value.ValueKind == JsonValueKind.Object)
                .Select(ReadTargetEntry)
                .ToList();

            _targets[target.Name] = entries;
        }
    }

    /// <summary>
    ///     Reads one library entry of a <c>targets</c> framework.
    /// </summary>
    /// <param name="library">The library property, whose value is an object.</param>
    /// <returns>The target entry.</returns>
    private static AssetsTargetEntry ReadTargetEntry(JsonProperty library)
    {
        var (name, version) = SplitKey(library.Name);
        var value = library.Value;
        var assemblies = AssemblySections
            .Where(section => HasObject(value, section))
            .SelectMany(section => value.GetProperty(section).EnumerateObject().Select(f => f.Name))
            .ToList();

        return new AssetsTargetEntry(
            name,
            version,
            string.Equals(GetString(value, "type"), "project", StringComparison.OrdinalIgnoreCase),
            ReadDependencies(value),
            assemblies,
            HasCompileContentFiles(value));
    }

    /// <summary>
    ///     Reads the <c>dependencies</c> object of a target library entry.
    /// </summary>
    /// <param name="value">The library entry.</param>
    /// <returns>The dependency version ranges by package name; non-string ranges are empty.</returns>
    private static Dictionary<string, string> ReadDependencies(JsonElement value)
    {
        var dependencies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!HasObject(value, DependenciesProperty))
        {
            return dependencies;
        }

        foreach (var dependency in value.GetProperty(DependenciesProperty).EnumerateObject())
        {
            // A dependency without an id cannot identify a package, so the file is malformed
            if (string.IsNullOrWhiteSpace(dependency.Name))
            {
                throw new FormatException("a dependency has no id");
            }

            dependencies[dependency.Name] = dependency.Value.ValueKind == JsonValueKind.String
                ? dependency.Value.GetString() ?? string.Empty
                : string.Empty;
        }

        return dependencies;
    }

    /// <summary>
    ///     Checks whether a target library entry has a content file with the <c>Compile</c> build action.
    /// </summary>
    /// <param name="value">The library entry.</param>
    /// <returns>True when a content file is compiled.</returns>
    private static bool HasCompileContentFiles(JsonElement value) =>
        HasObject(value, "contentFiles") &&
        value.GetProperty("contentFiles").EnumerateObject().Any(f =>
            f.Value.ValueKind == JsonValueKind.Object &&
            string.Equals(GetString(f.Value, "buildAction"), "Compile", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Reads the <c>project</c> section and the package folders.
    /// </summary>
    /// <param name="root">The document root.</param>
    private void ReadProject(JsonElement root)
    {
        if (root.TryGetProperty("packageFolders", out var folders) && folders.ValueKind == JsonValueKind.Object)
        {
            PackageFolders.AddRange(folders.EnumerateObject().Select(f => f.Name));
        }

        if (!root.TryGetProperty("project", out var project) || project.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (HasObject(project, "restore"))
        {
            ReadRestore(project);
        }

        if (project.TryGetProperty("frameworks", out var frameworks) && frameworks.ValueKind == JsonValueKind.Object)
        {
            foreach (var framework in frameworks.EnumerateObject()
                         .Where(f => f.Value.ValueKind == JsonValueKind.Object && HasObject(f.Value, DependenciesProperty)))
            {
                _directPackages[framework.Name] = framework.Value.GetProperty(DependenciesProperty).EnumerateObject()
                    .Select(d => d.Name)
                    .ToList();

                // The restore data marks the packages that the SDK adds with autoReferenced (a JSON true; any other
                // value is not a mark)
                _implicitPackages[framework.Name] = framework.Value.GetProperty(DependenciesProperty).EnumerateObject()
                    .Where(d => d.Value.ValueKind == JsonValueKind.Object &&
                                d.Value.TryGetProperty("autoReferenced", out var mark) && mark.ValueKind == JsonValueKind.True)
                    .Select(d => d.Name)
                    .ToList();
            }
        }
    }

    /// <summary>
    ///     Reads the project identity and the direct project references from the <c>restore</c> object.
    /// </summary>
    /// <param name="project">The <c>project</c> object, which has a <c>restore</c> object.</param>
    private void ReadRestore(JsonElement project)
    {
        var restore = project.GetProperty("restore");
        ProjectName = GetString(restore, "projectName");
        ProjectPath = GetString(restore, "projectPath");
        ProjectVersion = GetString(project, "version");
        if (!HasObject(restore, "frameworks"))
        {
            return;
        }

        foreach (var framework in restore.GetProperty("frameworks").EnumerateObject()
                     .Where(f => f.Value.ValueKind == JsonValueKind.Object && HasObject(f.Value, "projectReferences")))
        {
            _directProjects[framework.Name] = framework.Value.GetProperty("projectReferences").EnumerateObject()
                .Select(r => System.IO.Path.GetFileNameWithoutExtension(r.Name.Replace('\\', '/')))
                .ToList();
        }
    }

    /// <summary>
    ///     Checks whether an object has a property that is itself an object.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>True when the property exists and is an object.</returns>
    private static bool HasObject(JsonElement element, string name) =>
        element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Object;

    /// <summary>
    ///     Gets a string property of an object, or null.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string, or null.</returns>
    private static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
