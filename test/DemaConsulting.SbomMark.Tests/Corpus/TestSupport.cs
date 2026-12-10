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

namespace DemaConsulting.SbomMark.Tests.Corpus;

/// <summary>
///     Helpers shared by the core library tests: fixture paths, saving to bytes, JSON inspection and the corpus export.
/// </summary>
internal static class TestSupport
{
    /// <summary>
    ///     The environment variable that names the folder the validity tests export the corpus to.
    /// </summary>
    public const string CorpusDirVariable = "SBOMMARK_CORPUS_DIR";

    /// <summary>
    ///     Gets the short name of the running target framework (for example <c>net481</c> or <c>net10.0</c>).
    /// </summary>
    public static string TargetFramework
    {
        get
        {
            var name = AppContext.TargetFrameworkName ?? string.Empty;
            var version = name.Substring(name.LastIndexOf('v') + 1);
            return name.StartsWith(".NETFramework", StringComparison.Ordinal)
                ? "net" + version.Replace(".", string.Empty)
                : "net" + version;
        }
    }

    /// <summary>
    ///     Gets the path of a test fixture.
    /// </summary>
    /// <param name="parts">The path parts below the Fixtures folder.</param>
    /// <returns>The full path.</returns>
    public static string Fixture(params string[] parts) =>
        Path.Combine([AppContext.BaseDirectory, "Fixtures", .. parts]);

    /// <summary>
    ///     Wraps a corpus model in a document, as generation will from PR 5.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The document.</returns>
    public static SbomDocument Document(SbomModel model) => new(model, []);

    /// <summary>
    ///     Saves a document to bytes.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="format">The format.</param>
    /// <returns>The bytes and the diagnostics.</returns>
    public static (byte[] Bytes, IReadOnlyList<SbomDiagnostic> Diagnostics) Save(SbomDocument document, SbomFormat format)
    {
        using var stream = new MemoryStream();
        var diagnostics = document.Save(stream, format);
        return (stream.ToArray(), diagnostics);
    }

    /// <summary>
    ///     Saves a model in a format and parses the result.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="format">The format.</param>
    /// <returns>The parsed JSON and the diagnostics.</returns>
    public static (JsonElement Root, IReadOnlyList<SbomDiagnostic> Diagnostics) SaveJson(SbomModel model, SbomFormat format)
    {
        var (bytes, diagnostics) = Save(Document(model), format);
        return (JsonDocument.Parse(bytes).RootElement.Clone(), diagnostics);
    }

    /// <summary>
    ///     Loads a document from bytes.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The document.</returns>
    public static SbomDocument Load(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return SbomDocument.Load(stream);
    }

    /// <summary>
    ///     Gets the codes of diagnostics.
    /// </summary>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The codes.</returns>
    public static List<string> Codes(IEnumerable<SbomDiagnostic> diagnostics) => diagnostics.Select(d => d.Code).ToList();

    /// <summary>
    ///     Gets the elements of a JSON array property, or none.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The array elements.</returns>
    public static IEnumerable<JsonElement> Array(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : [];

    /// <summary>
    ///     Gets a string property, or null.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string, or null.</returns>
    public static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>
    ///     Finds the value of a CycloneDX property of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The values of the properties with the name.</returns>
    public static List<string?> Properties(JsonElement element, string name) =>
        Array(element, "properties").Where(p => Text(p, "name") == name).Select(p => Text(p, "value")).ToList();

    /// <summary>
    ///     Finds a CycloneDX component by bom-ref anywhere in the document (metadata, top level and nested).
    /// </summary>
    /// <param name="root">The document root.</param>
    /// <param name="bomRef">The bom-ref.</param>
    /// <returns>The component.</returns>
    public static JsonElement CdxComponent(JsonElement root, string bomRef) =>
        AllCdxComponents(root).First(c => Text(c, "bom-ref") == bomRef);

    /// <summary>
    ///     Enumerates every CycloneDX component of a document, depth first.
    /// </summary>
    /// <param name="root">The document root.</param>
    /// <returns>The components.</returns>
    public static IEnumerable<JsonElement> AllCdxComponents(JsonElement root)
    {
        var start = Array(root, "components").ToList();
        if (root.TryGetProperty("metadata", out var metadata) && metadata.TryGetProperty("component", out var subject))
        {
            start.Insert(0, subject);
        }

        var stack = new Stack<JsonElement>(Enumerable.Reverse(start));
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            yield return current;
            foreach (var child in Array(current, "components").Reverse())
            {
                stack.Push(child);
            }
        }
    }

    /// <summary>
    ///     Finds an SPDX relationship.
    /// </summary>
    /// <param name="root">The document root.</param>
    /// <param name="from">The source SPDXID, or null for any.</param>
    /// <param name="type">The relationship type.</param>
    /// <param name="to">The target SPDXID, or null for any.</param>
    /// <returns>The matching relationships.</returns>
    public static List<JsonElement> SpdxRelationships(JsonElement root, string? from, string type, string? to) =>
        Array(root, "relationships")
            .Where(r => (from == null || Text(r, "spdxElementId") == from) &&
                        Text(r, "relationshipType") == type &&
                        (to == null || Text(r, "relatedSpdxElement") == to))
            .ToList();

    /// <summary>
    ///     Finds an SPDX package by name.
    /// </summary>
    /// <param name="root">The document root.</param>
    /// <param name="name">The package name.</param>
    /// <returns>The package.</returns>
    public static JsonElement SpdxPackage(JsonElement root, string name) =>
        Array(root, "packages").First(p => Text(p, "name") == name);

    /// <summary>
    ///     Exports a document in both formats to the corpus folder when the corpus variable is set.
    /// </summary>
    /// <remarks>
    ///     The validators of <c>build.ps1 -Validators</c> run over the exported files; each target framework writes
    ///     to its own folder so the script can compare the bytes between frameworks.
    /// </remarks>
    /// <param name="caseName">The case name, used as the file name.</param>
    /// <param name="document">The document.</param>
    public static void Export(string caseName, SbomDocument document)
    {
        var root = Environment.GetEnvironmentVariable(CorpusDirVariable);
        if (string.IsNullOrEmpty(root))
        {
            return;
        }

        var folder = Path.Combine(root, TargetFramework);
        Directory.CreateDirectory(folder);
        document.Save(Path.Combine(folder, caseName + ".cdx.json"), SbomFormat.CycloneDx);
        document.Save(Path.Combine(folder, caseName + ".spdx.json"), SbomFormat.Spdx);
    }
}
