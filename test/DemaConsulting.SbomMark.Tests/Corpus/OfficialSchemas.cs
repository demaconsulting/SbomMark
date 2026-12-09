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


using NJsonSchema;
using NJsonSchema.Generation;
using NJsonSchema.References;

namespace DemaConsulting.SbomMark.Tests.Corpus;

/// <summary>
///     Validates JSON text in process against the official CycloneDX 1.6 and SPDX 2.3 JSON schemas.
/// </summary>
/// <remarks>
///     <para>
///         The schemas are vendored, byte-identical copies of the official files under <c>Fixtures/Schemas</c> (see
///         the README there for their sources, commits and licenses). They are applied with NJsonSchema, a JSON Schema
///         engine that is independent of the code that writes the documents, so the schema tests do not check the
///         writers with their own assumptions.
///     </para>
///     <para>
///         Validation is offline: the relative references of <c>bom-1.6.schema.json</c> (<c>spdx.schema.json</c> and
///         <c>jsf-0.82.schema.json</c>) are resolved from the vendored files, and the reference resolver refuses any
///         URL reference, so a schema is never fetched from the network. Each schema is loaded once per test run and
///         shared; NJsonSchema schemas are safe to use from several threads for validation.
///     </para>
/// </remarks>
internal static class OfficialSchemas
{
    /// <summary>
    ///     The official CycloneDX 1.6 schema with its referenced schemas, loaded on first use.
    /// </summary>
    private static readonly Lazy<Task<JsonSchema>> CycloneDxSchema =
        new(() => LoadAsync("cyclonedx", "bom-1.6.schema.json"));

    /// <summary>
    ///     The official SPDX 2.3 schema, loaded on first use.
    /// </summary>
    private static readonly Lazy<Task<JsonSchema>> SpdxSchema =
        new(() => LoadAsync("spdx-2.3", "spdx-schema.json"));

    /// <summary>
    ///     Validates JSON text against the official CycloneDX 1.6 schema.
    /// </summary>
    /// <param name="json">The JSON text of a CycloneDX document.</param>
    /// <returns>The violations (path and kind), or an empty list when the document is valid.</returns>
    public static async Task<IReadOnlyList<string>> ValidateCycloneDxAsync(string json) =>
        Validate(await CycloneDxSchema.Value, json);

    /// <summary>
    ///     Validates JSON text against the official SPDX 2.3 schema.
    /// </summary>
    /// <param name="json">The JSON text of an SPDX document.</param>
    /// <returns>The violations (path and kind), or an empty list when the document is valid.</returns>
    public static async Task<IReadOnlyList<string>> ValidateSpdxAsync(string json) =>
        Validate(await SpdxSchema.Value, json);

    /// <summary>
    ///     Validates JSON text against a schema and describes the violations.
    /// </summary>
    /// <param name="schema">The schema.</param>
    /// <param name="json">The JSON text.</param>
    /// <returns>One text per violation.</returns>
    private static List<string> Validate(JsonSchema schema, string json) =>
        schema.Validate(json).Select(e => e.ToString()).ToList();

    /// <summary>
    ///     Loads a vendored schema with the offline reference resolver.
    /// </summary>
    /// <param name="folder">The folder below <c>Fixtures/Schemas</c>.</param>
    /// <param name="file">The schema file name.</param>
    /// <returns>The schema.</returns>
    private static Task<JsonSchema> LoadAsync(string folder, string file) =>
        JsonSchema.FromFileAsync(
            TestSupport.Fixture("Schemas", folder, file),
            schema => new OfflineReferenceResolver(new JsonSchemaAppender(schema, new DefaultTypeNameGenerator())));

    /// <summary>
    ///     A reference resolver that resolves file references only and refuses every URL reference.
    /// </summary>
    /// <param name="appender">The schema appender of the schema being loaded.</param>
    private sealed class OfflineReferenceResolver(JsonSchemaAppender appender) : JsonReferenceResolver(appender)
    {
        /// <summary>
        ///     Refuses a URL reference, so that a schema is never fetched from the network.
        /// </summary>
        /// <param name="url">The URL of the reference.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>Never returns.</returns>
        /// <exception cref="InvalidOperationException">Always thrown, naming the URL.</exception>
        public override Task<IJsonReference> ResolveUrlReferenceAsync(string url, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException($"The schema reference '{url}' would be fetched from the network.");
    }
}
