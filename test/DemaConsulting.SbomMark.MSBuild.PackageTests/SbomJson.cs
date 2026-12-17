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

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Reads the parts of an embedded CycloneDX SBOM that the package tests assert on.
/// </summary>
internal static class SbomJson
{
    /// <summary>
    ///     The manifest path of the embedded CycloneDX SBOM.
    /// </summary>
    internal const string CycloneDxEntry = "_manifest/cyclonedx_1.6/manifest.cdx.json";

    /// <summary>
    ///     The manifest path of the embedded SPDX SBOM.
    /// </summary>
    internal const string SpdxEntry = "_manifest/spdx_2.3/manifest.spdx.json";

    /// <summary>
    ///     The manifest path of the embedded notices.
    /// </summary>
    internal const string NoticesEntry = "_manifest/notices/THIRD-PARTY-NOTICES.md";

    /// <summary>
    ///     Gets the component that the SBOM describes.
    /// </summary>
    /// <param name="cyclonedx">The CycloneDX document.</param>
    /// <returns>The <c>metadata.component</c> element.</returns>
    internal static JsonElement Subject(JsonDocument cyclonedx) => cyclonedx.RootElement.GetProperty("metadata").GetProperty("component");

    /// <summary>
    ///     Gets the components of the SBOM other than the subject and the files: libraries, applications and
    ///     frameworks, whether packages or first-party components.
    /// </summary>
    /// <param name="cyclonedx">The CycloneDX document.</param>
    /// <returns>The components.</returns>
    internal static List<JsonElement> Components(JsonDocument cyclonedx) =>
        cyclonedx.RootElement.TryGetProperty("components", out var components)
            ? [.. components.EnumerateArray()]
            : [];

    /// <summary>
    ///     Finds a component by name.
    /// </summary>
    /// <param name="cyclonedx">The CycloneDX document.</param>
    /// <param name="name">The component name.</param>
    /// <returns>The component, or null when the SBOM has none of that name.</returns>
    internal static JsonElement? Find(JsonDocument cyclonedx, string name)
    {
        foreach (var component in Components(cyclonedx))
        {
            if (Text(component, "name") == name)
            {
                return component;
            }
        }

        return null;
    }

    /// <summary>
    ///     Lists the concluded licenses of a component: the identifiers (or names) of its license entries with the
    ///     acknowledgement <c>concluded</c>, in order. CycloneDX writes an AND expression as one entry for each license.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The concluded licenses, empty when the component has none.</returns>
    internal static List<string> Concluded(JsonElement component) =>
        component.TryGetProperty("licenses", out var licenses)
            ? [.. licenses.EnumerateArray()
                .Select(l => l.GetProperty("license"))
                .Where(l => Text(l, "acknowledgement") == "concluded")
                .Select(l => Text(l, "id") ?? Text(l, "name") ?? string.Empty)]
            : [];

    /// <summary>
    ///     Reads a <c>sbommark:*</c> property of a CycloneDX component.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value, or null when the component has no such property.</returns>
    internal static string? Property(JsonElement component, string name) =>
        component.TryGetProperty("properties", out var properties)
            ? properties.EnumerateArray().Where(p => Text(p, "name") == name).Select(p => Text(p, "value")).FirstOrDefault()
            : null;

    /// <summary>
    ///     Lists the names of every file that the SBOM records, under the subject or under any component.
    /// </summary>
    /// <param name="cyclonedx">The CycloneDX document.</param>
    /// <returns>The file names, which are package paths.</returns>
    internal static List<string> FileNames(JsonDocument cyclonedx)
    {
        var names = new List<string>();
        Collect(Subject(cyclonedx), names);
        foreach (var component in Components(cyclonedx))
        {
            Collect(component, names);
        }

        return names;
    }

    /// <summary>
    ///     Reads the SHA-256 hash of every file that the SBOM records, under the subject or under any component.
    /// </summary>
    /// <param name="cyclonedx">The CycloneDX document.</param>
    /// <returns>The lower-case hexadecimal hash of each file, by file name.</returns>
    internal static Dictionary<string, string> FileHashes(JsonDocument cyclonedx)
    {
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        CollectHashes(Subject(cyclonedx), hashes);
        foreach (var component in Components(cyclonedx))
        {
            CollectHashes(component, hashes);
        }

        return hashes;
    }

    /// <summary>
    ///     Reads the SHA-256 hash of every file that an SPDX SBOM records.
    /// </summary>
    /// <param name="spdx">The SPDX document.</param>
    /// <returns>The lower-case hexadecimal hash of each file, by file name.</returns>
    internal static Dictionary<string, string> SpdxFileHashes(JsonDocument spdx)
    {
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!spdx.RootElement.TryGetProperty("files", out var files))
        {
            return hashes;
        }

        foreach (var file in files.EnumerateArray())
        {
            foreach (var checksum in file.GetProperty("checksums").EnumerateArray().Where(c => Text(c, "algorithm") == "SHA256"))
            {
                var fileName = Text(file, "fileName")!;
                hashes[fileName.StartsWith("./", StringComparison.Ordinal) ? fileName[2..] : fileName] = Text(checksum, "checksumValue")!.ToLowerInvariant();
            }
        }

        return hashes;
    }

    /// <summary>
    ///     Collects the SHA-256 hashes of the file components under a component.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="hashes">Receives the hash of each file, by file name.</param>
    private static void CollectHashes(JsonElement component, Dictionary<string, string> hashes)
    {
        if (!component.TryGetProperty("components", out var nested))
        {
            return;
        }

        foreach (var child in nested.EnumerateArray())
        {
            if (Text(child, "type") == "file" && child.TryGetProperty("hashes", out var list))
            {
                foreach (var hash in list.EnumerateArray().Where(h => Text(h, "alg") == "SHA-256"))
                {
                    hashes[Text(child, "name")!] = Text(hash, "content")!.ToLowerInvariant();
                }
            }

            CollectHashes(child, hashes);
        }
    }

    /// <summary>
    ///     Gets a text property, or null.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The text, or null when the property is missing.</returns>
    internal static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>
    ///     Collects the names of the file components under a component.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="names">Receives the file names.</param>
    private static void Collect(JsonElement component, List<string> names)
    {
        if (!component.TryGetProperty("components", out var nested))
        {
            return;
        }

        foreach (var child in nested.EnumerateArray())
        {
            if (Text(child, "type") == "file")
            {
                names.Add(Text(child, "name")!);
            }

            Collect(child, names);
        }
    }
}
