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
using DemaConsulting.SbomMark.Formats;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Helpers for the Formats tests: call one writer or reader directly and inspect the result.
/// </summary>
internal static class FormatsTestSupport
{
    /// <summary>
    ///     A fixed identity, so that writer tests do not depend on the identity derivation.
    /// </summary>
    public static readonly SbomIdentity Identity =
        new("urn:uuid:00000000-0000-5000-8000-000000000001", 1, "https://example.com/spdx/test-1");

    /// <summary>
    ///     Canonicalizes a model and writes it with the CycloneDX writer.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The parsed output and the diagnostics.</returns>
    public static (JsonElement Root, IReadOnlyList<SbomDiagnostic> Diagnostics) WriteCycloneDx(SbomModel model)
    {
        ModelOrdering.Canonicalize(model);
        var diagnostics = new DiagnosticList();
        var json = CycloneDxWriter.Write(model, Identity, diagnostics);
        return (JsonDocument.Parse(json).RootElement.Clone(), diagnostics.ToList());
    }

    /// <summary>
    ///     Canonicalizes a model and writes it with the SPDX writer.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The parsed output and the diagnostics.</returns>
    public static (JsonElement Root, IReadOnlyList<SbomDiagnostic> Diagnostics) WriteSpdx(SbomModel model)
    {
        ModelOrdering.Canonicalize(model);
        var diagnostics = new DiagnosticList();
        var json = SpdxWriter.Write(model, Identity, diagnostics);
        return (JsonDocument.Parse(json).RootElement.Clone(), diagnostics.ToList());
    }

    /// <summary>
    ///     Reads CycloneDX JSON text with the CycloneDX reader.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="version">The detected version.</param>
    /// <returns>The model and the diagnostics.</returns>
    public static (SbomModel Model, IReadOnlyList<SbomDiagnostic> Diagnostics) ReadCycloneDx(string json, string version = "1.6")
    {
        var diagnostics = new DiagnosticList();
        var model = CycloneDxReader.Read(new DetectedFormat(new FormatId(FormatFamily.CycloneDx, version), json), diagnostics);
        return (model, diagnostics.ToList());
    }

    /// <summary>
    ///     Reads SPDX JSON text with the SPDX reader.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="version">The detected version.</param>
    /// <returns>The model and the diagnostics.</returns>
    public static (SbomModel Model, IReadOnlyList<SbomDiagnostic> Diagnostics) ReadSpdx(string json, string version = "2.3")
    {
        var diagnostics = new DiagnosticList();
        var model = SpdxReader.Read(new DetectedFormat(new FormatId(FormatFamily.Spdx, version), json), diagnostics);
        return (model, diagnostics.ToList());
    }

    /// <summary>
    ///     Builds minimal SPDX 2.3 JSON around packages, files and relationships.
    /// </summary>
    /// <param name="packages">The JSON of the packages array content.</param>
    /// <param name="relationships">The JSON of the relationships array content.</param>
    /// <param name="files">The JSON of the files array content.</param>
    /// <param name="extra">Extra document properties, each ending with a comma.</param>
    /// <returns>The document text.</returns>
    public static string SpdxDocument(string packages, string relationships, string files = "", string extra = "") =>
        "{\"spdxVersion\":\"SPDX-2.3\",\"dataLicense\":\"CC0-1.0\",\"SPDXID\":\"SPDXRef-DOCUMENT\"," +
        "\"name\":\"Test\",\"documentNamespace\":\"https://example.com/test\"," + extra +
        "\"creationInfo\":{\"created\":\"2025-01-01T00:00:00Z\",\"creators\":[\"Tool: test\"]}," +
        "\"packages\":[" + packages + "],\"files\":[" + files + "],\"relationships\":[" + relationships + "]}";

    /// <summary>
    ///     Builds the JSON of a minimal SPDX package.
    /// </summary>
    /// <param name="id">The SPDXID suffix (after <c>SPDXRef-</c>).</param>
    /// <param name="extra">Extra package properties, each starting with a comma.</param>
    /// <returns>The package JSON.</returns>
    public static string SpdxPackage(string id, string extra = "") =>
        "{\"SPDXID\":\"SPDXRef-" + id + "\",\"name\":\"" + id + "\",\"versionInfo\":\"1.0\"," +
        "\"downloadLocation\":\"NOASSERTION\"" + extra + "}";

    /// <summary>
    ///     Builds the JSON of an SPDX relationship.
    /// </summary>
    /// <param name="from">The source SPDXID suffix, or a full id.</param>
    /// <param name="type">The relationship type.</param>
    /// <param name="to">The target SPDXID suffix, or a full id or keyword.</param>
    /// <returns>The relationship JSON.</returns>
    public static string SpdxRelationship(string from, string type, string to) =>
        "{\"spdxElementId\":\"" + Id(from) + "\",\"relationshipType\":\"" + type + "\",\"relatedSpdxElement\":\"" + Id(to) + "\"}";

    /// <summary>
    ///     Gets a valid hexadecimal value of the digest length of an algorithm (64 digits for BLAKE3).
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>The hexadecimal value.</returns>
    public static string HexOfAlgorithm(HashAlgorithmId algorithm) => new('a', algorithm switch
    {
        HashAlgorithmId.Md5 => 32,
        HashAlgorithmId.Sha1 => 40,
        HashAlgorithmId.Sha384 or HashAlgorithmId.Sha3_384 or HashAlgorithmId.Blake2b384 => 96,
        HashAlgorithmId.Sha512 or HashAlgorithmId.Sha3_512 or HashAlgorithmId.Blake2b512 => 128,
        _ => 64,
    });

    /// <summary>
    ///     Collects the JSON property names of a type and of the types of its properties, recursively.
    /// </summary>
    /// <param name="context">The serialization context.</param>
    /// <param name="root">The root type.</param>
    /// <returns>The property names.</returns>
    public static SortedSet<string> PropertyNames(System.Text.Json.Serialization.JsonSerializerContext context, Type root)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<Type>();
        var pending = new Stack<Type>([root]);
        while (pending.Count > 0)
        {
            var type = pending.Pop();
            if (!visited.Add(type) || context.GetTypeInfo(type) is not { } info)
            {
                continue;
            }

            // Properties without a getter are ignored members (never written); extension data has no fixed name
            foreach (var property in info.Properties.Where(p => p.Get != null && !p.IsExtensionData))
            {
                names.Add(property.Name);
                var propertyType = property.PropertyType;
                pending.Push(propertyType.IsGenericType ? propertyType.GetGenericArguments()[0] : propertyType);
            }
        }

        return names;
    }

    /// <summary>
    ///     Expands an SPDXID suffix unless it is a full id or a keyword.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The SPDXID or keyword.</returns>
    private static string Id(string value) =>
        value is "NONE" or "NOASSERTION" || value.StartsWith("SPDXRef-", StringComparison.Ordinal) ||
        value.StartsWith("DocumentRef-", StringComparison.Ordinal)
            ? value
            : "SPDXRef-" + value;
}
