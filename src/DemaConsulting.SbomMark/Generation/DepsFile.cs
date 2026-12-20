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

using System.Text.Json;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     A library of a <c>*.deps.json</c> file.
/// </summary>
/// <param name="Name">The library name.</param>
/// <param name="Version">The library version text.</param>
/// <param name="Type">The library type: <c>package</c>, <c>project</c>, <c>reference</c> or <c>runtimepack</c>.</param>
/// <param name="Sha512">The SHA-512 of the package file as lowercase hexadecimal text, or null.</param>
internal sealed record DepsLibrary(string Name, string Version, string Type, string? Sha512);

/// <summary>
///     A library of the selected target of a <c>*.deps.json</c> file.
/// </summary>
/// <param name="Library">The library.</param>
/// <param name="Dependencies">The names of the libraries that it depends on.</param>
/// <param name="Files">
///     The paths of the files that it contributes to the folder, relative to the folder of the <c>*.deps.json</c> file.
/// </param>
internal sealed record DepsEntry(DepsLibrary Library, IReadOnlyList<string> Dependencies, IReadOnlyList<string> Files);

/// <summary>
///     The parsed <c>*.deps.json</c> file of an application: the libraries of its selected runtime target and the files
///     that each of them contributes (decision D28).
/// </summary>
/// <remarks>
///     Immutable. The file is data from the folder that is described, so the reader accepts JSON comments and trailing
///     commas, ignores what it does not know and never throws for a malformed file.
/// </remarks>
internal sealed class DepsFile
{
    /// <summary>
    ///     The prefix of the hash text of a library.
    /// </summary>
    private const string HashPrefix = "sha512-";

    /// <summary>
    ///     Initializes a new instance of the <see cref="DepsFile"/> class.
    /// </summary>
    /// <param name="applicationName">The name of the application: the file name without <c>.deps.json</c>.</param>
    /// <param name="entries">The libraries of the selected target.</param>
    /// <param name="projectNames">The names of the libraries of type <c>project</c>.</param>
    private DepsFile(string applicationName, IReadOnlyList<DepsEntry> entries, IReadOnlyList<string> projectNames)
    {
        ApplicationName = applicationName;
        Entries = entries;
        ProjectNames = projectNames;
    }

    /// <summary>
    ///     Gets the name of the application: the file name without <c>.deps.json</c>.
    /// </summary>
    public string ApplicationName { get; }

    /// <summary>
    ///     Gets the libraries of the selected target, in file order.
    /// </summary>
    public IReadOnlyList<DepsEntry> Entries { get; }

    /// <summary>
    ///     Gets the names of the libraries of type <c>project</c>.
    /// </summary>
    public IReadOnlyList<string> ProjectNames { get; }

    /// <summary>
    ///     Reads a <c>*.deps.json</c> file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The parsed file, or null when it is not readable JSON of the expected shape (including a library key without a name).</returns>
    public static DepsFile? Read(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var document = JsonDocument.Parse(
                stream,
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return Parse(Path.GetFileName(path), document.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Parses the root element of a <c>*.deps.json</c> file.
    /// </summary>
    /// <param name="fileName">The file name.</param>
    /// <param name="root">The root element.</param>
    /// <returns>The parsed file, or null when the root is not an object.</returns>
    private static DepsFile? Parse(string fileName, JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var applicationName = fileName.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase)
            ? fileName.Substring(0, fileName.Length - ".deps.json".Length)
            : fileName;
        var libraries = ReadLibraries(root);
        var entries = new List<DepsEntry>();
        if (SelectTarget(root) is { } target)
        {
            foreach (var item in target.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Object))
            {
                if (!libraries.TryGetValue(item.Name, out var library))
                {
                    var (name, version) = Split(item.Name);
                    library = new DepsLibrary(name, version, "package", null);
                }

                entries.Add(new DepsEntry(library, ReadDependencies(item.Value), ReadFiles(item.Value)));
            }
        }

        var projects = libraries.Values
            .Where(l => string.Equals(l.Type, "project", StringComparison.OrdinalIgnoreCase))
            .Select(l => l.Name)
            .ToList();
        return new DepsFile(applicationName, entries, projects);
    }

    /// <summary>
    ///     Reads the <c>libraries</c> object.
    /// </summary>
    /// <param name="root">The root element.</param>
    /// <returns>The libraries by their <c>name/version</c> key.</returns>
    private static Dictionary<string, DepsLibrary> ReadLibraries(JsonElement root)
    {
        var result = new Dictionary<string, DepsLibrary>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("libraries", out var libraries) || libraries.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var item in libraries.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Object))
        {
            var (name, version) = Split(item.Name);
            var type = item.Value.TryGetProperty("type", out var typeElement) && typeElement.ValueKind == JsonValueKind.String
                ? typeElement.GetString() ?? "package"
                : "package";
            string? hash = null;
            if (item.Value.TryGetProperty("sha512", out var hashElement) && hashElement.ValueKind == JsonValueKind.String)
            {
                hash = HexOf(hashElement.GetString());
            }

            result[item.Name] = new DepsLibrary(name, version, type, hash);
        }

        return result;
    }

    /// <summary>
    ///     Selects the target whose libraries the application runs with.
    /// </summary>
    /// <param name="root">The root element.</param>
    /// <returns>The <c>runtimeTarget</c> target; else the last target, which is the runtime-specific one; else null.</returns>
    private static JsonElement? SelectTarget(JsonElement root)
    {
        if (!root.TryGetProperty("targets", out var targets) || targets.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (root.TryGetProperty("runtimeTarget", out var runtimeTarget) &&
            runtimeTarget.ValueKind == JsonValueKind.Object &&
            runtimeTarget.TryGetProperty("name", out var name) &&
            name.ValueKind == JsonValueKind.String &&
            targets.TryGetProperty(name.GetString()!, out var selected) &&
            selected.ValueKind == JsonValueKind.Object)
        {
            return selected;
        }

        JsonElement? last = null;
        foreach (var property in targets.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Object))
        {
            last = property.Value;
        }

        return last;
    }

    /// <summary>
    ///     Reads the names of the dependencies of a target library.
    /// </summary>
    /// <param name="element">The target library.</param>
    /// <returns>The names.</returns>
    private static List<string> ReadDependencies(JsonElement element) =>
        element.TryGetProperty("dependencies", out var dependencies) && dependencies.ValueKind == JsonValueKind.Object
            ? [.. dependencies.EnumerateObject().Select(p => p.Name)]
            : [];

    /// <summary>
    ///     Reads the files that a target library contributes to the folder.
    /// </summary>
    /// <param name="element">The target library.</param>
    /// <returns>The paths relative to the folder of the file, with <c>/</c> separators.</returns>
    /// <remarks>
    ///     A <c>runtime</c> or <c>native</c> asset lands in the root of the folder under its file name, a resource in a
    ///     folder of its locale, and a runtime-specific asset (<c>runtimeTargets</c>) at the path that it names.
    /// </remarks>
    private static List<string> ReadFiles(JsonElement element)
    {
        var files = new List<string>();
        foreach (var kind in new[] { "runtime", "native", "resources", "runtimeTargets" })
        {
            if (!element.TryGetProperty(kind, out var assets) || assets.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var asset in assets.EnumerateObject())
            {
                var path = asset.Name.Replace('\\', '/');
                var fileName = path.Substring(path.LastIndexOf('/') + 1);
                if (kind == "runtimeTargets")
                {
                    files.Add(path);
                }
                else if (kind == "resources" &&
                         asset.Value.ValueKind == JsonValueKind.Object &&
                         asset.Value.TryGetProperty("locale", out var locale) &&
                         locale.ValueKind == JsonValueKind.String &&
                         locale.GetString() is { Length: > 0 } localeName)
                {
                    files.Add(localeName + "/" + fileName);
                }
                else
                {
                    files.Add(fileName);
                }
            }
        }

        return files;
    }

    /// <summary>
    ///     Splits a <c>name/version</c> key at its last slash.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The name, not empty, and the version; the version is empty when the key has no slash.</returns>
    /// <exception cref="FormatException">Thrown when the key has no name, which cannot identify a library.</exception>
    private static (string Name, string Version) Split(string key)
    {
        var slash = key.LastIndexOf('/');
        var (name, version) = slash < 0 ? (key, string.Empty) : (key.Substring(0, slash), key.Substring(slash + 1));
        return string.IsNullOrWhiteSpace(name) ? throw new FormatException("the library key '" + key + "' has no name") : (name, version);
    }

    /// <summary>
    ///     Decodes the hash text of a library.
    /// </summary>
    /// <param name="text">The text, <c>sha512-</c> followed by base64.</param>
    /// <returns>The lowercase hexadecimal hash, or null when the text is not a SHA-512 hash.</returns>
    private static string? HexOf(string? text)
    {
        if (text == null || !text.StartsWith(HashPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            var bytes = Convert.FromBase64String(text.Substring(HashPrefix.Length));
            return bytes.Length == 64 ? ContentHashes.ToHex(bytes) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
