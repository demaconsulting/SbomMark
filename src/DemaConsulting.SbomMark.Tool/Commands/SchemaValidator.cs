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


using System.Collections.Concurrent;
using System.Globalization;
using Newtonsoft.Json;
using NJsonSchema;
using NJsonSchema.Generation;
using NJsonSchema.References;
using NJsonSchema.Validation;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     One violation of a JSON schema that a document has.
/// </summary>
/// <param name="Path">The location in the document, as NJsonSchema writes it, for example <c>#/components[0].type</c>.</param>
/// <param name="Kind">The kind of violation, for example <c>NotInEnumeration</c>.</param>
/// <param name="Line">The line in the document text, or 0 when it is not known.</param>
internal sealed record SchemaViolation(string Path, string Kind, int Line);

/// <summary>
///     Validates the JSON text of an SBOM against the official JSON schema of its format and version, which the
///     tool assembly embeds, without network access.
/// </summary>
/// <remarks>
///     <para>
///         The only unit that references NJsonSchema (decision D81), and a unit of the tool: the core library and the
///         MSBuild extension do not contain or depend on it. The schemas are the unmodified official files of
///         CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3 (<c>Commands/Schemas/README.md</c> records the source, commit,
///         SHA-256 and license of each), embedded as resources and loaded from memory on first use. The relative
///         references between the schema files (<c>spdx.schema.json</c>, <c>jsf-0.82.schema.json</c> and, for CycloneDX
///         1.7, <c>cryptography-defs.schema.json</c>) are resolved from the same embedded folder, and a reference to
///         a URL is refused, so nothing is ever fetched. A schema is parsed once per process and then shared, because
///         an NJsonSchema schema is safe to validate with from several threads.
///     </para>
///     <para>
///         NJsonSchema parses the document with Newtonsoft.Json (nesting limit 64), which differs from the
///         System.Text.Json parse of the core library in corner cases (comments, duplicate names, big numbers); a
///         document that the Newtonsoft parse refuses, or that holds a number that the engine cannot convert (an
///         integer beyond 64 bits), is reported as SBM8002. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class SchemaValidator
{
    /// <summary>
    ///     The prefix of the logical names of the embedded schema resources.
    /// </summary>
    internal const string ResourcePrefix = "DemaConsulting.SbomMark.Tool.Commands.Schemas.";

    /// <summary>
    ///     The schemas that are validated against: family, version, resource folder and file name of the root schema.
    /// </summary>
    private static readonly (SbomFormat Family, string Version, string Folder, string File)[] Schemas =
    [
        (SbomFormat.CycloneDx, "1.4", "cyclonedx", "bom-1.4.schema.json"),
        (SbomFormat.CycloneDx, "1.5", "cyclonedx", "bom-1.5.schema.json"),
        (SbomFormat.CycloneDx, "1.6", "cyclonedx", "bom-1.6.schema.json"),
        (SbomFormat.CycloneDx, "1.7", "cyclonedx", "bom-1.7.schema.json"),
        (SbomFormat.Spdx, "2.2", "spdx-2.2", "spdx-schema.json"),
        (SbomFormat.Spdx, "2.3", "spdx-2.3", "spdx-schema.json"),
    ];

    /// <summary>
    ///     The loaded schemas by resource name; each is loaded once.
    /// </summary>
    private static readonly ConcurrentDictionary<string, Lazy<JsonSchema>> Loaded = new(StringComparer.Ordinal);

    /// <summary>
    ///     Gets a value that tells whether the schema engine (the NJsonSchema assembly) can be loaded by this copy of the
    ///     tool.
    /// </summary>
    /// <remarks>
    ///     The tool package has the engine. The copy of the tool that the MSBuild package bundles leaves it out (decision
    ///     D81), so <c>validate</c> cannot run there and the self-test of that copy skips its test of the command. The
    ///     probe loads the assembly by its name, so that the missing file is a <see cref="FileNotFoundException"/> here,
    ///     in a method that names no type of the engine, and never a type-load failure inside another method. The answer
    ///     is decided once per process and is never derived from a path.
    /// </remarks>
    public static bool IsEngineAvailable => EngineAvailable.Value;

    /// <summary>
    ///     The answer of <see cref="IsEngineAvailable"/>, probed once.
    /// </summary>
    private static readonly Lazy<bool> EngineAvailable = new(ProbeEngine);

    /// <summary>
    ///     Tries to load the schema engine assembly by its simple name.
    /// </summary>
    /// <returns>True when the assembly loads; false when the tool has no copy of it.</returns>
    private static bool ProbeEngine()
    {
        try
        {
            _ = System.Reflection.Assembly.Load(new System.Reflection.AssemblyName("NJsonSchema"));
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Gets the formats and versions that have an embedded schema, as <c>CycloneDX 1.4</c>, in order.
    /// </summary>
    public static IReadOnlyList<string> Versions { get; } =
        [.. Schemas.Select(s => FamilyName(s.Family) + " " + s.Version)];

    /// <summary>
    ///     Gets the logical names of the embedded schema resources that the validation can read: the root schemas and
    ///     the schemas that they reference.
    /// </summary>
    public static IReadOnlyList<string> ResourceNames { get; } =
        [.. Schemas.Select(s => ResourcePrefix + s.Folder + "." + s.File)
            .Concat(
            [
                ResourcePrefix + "cyclonedx.jsf-0.82.schema.json",
                ResourcePrefix + "cyclonedx.spdx.schema.json",
                ResourcePrefix + "cyclonedx.cryptography-defs.schema.json",
            ])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    /// <summary>
    ///     Validates JSON text against the schema of a format and version.
    /// </summary>
    /// <param name="family">The detected format family.</param>
    /// <param name="version">The detected format version, as the document declares it (for example <c>1.6</c>).</param>
    /// <param name="json">The JSON text of the document.</param>
    /// <returns>The violations in the order that the schema engine reports them; empty when the document is valid.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="version"/> or <paramref name="json"/> is null.</exception>
    /// <exception cref="SchemaValidationException">
    ///     Thrown with SBM8002 when the schema engine cannot parse the text (for example it is nested too deeply), SBM8003
    ///     when no schema is embedded for the format or version, and SBM8004 when an embedded schema resource is missing.
    /// </exception>
    public static IReadOnlyList<SchemaViolation> Validate(SbomFormat family, string version, string json)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(json);

        var entry = Schemas.FirstOrDefault(s => s.Family == family && string.Equals(s.Version, version, StringComparison.Ordinal));
        if (entry.Folder == null)
        {
            throw new SchemaValidationException("SBM8003", FamilyName(family) + " " + version);
        }

        var schema = Load(entry.Folder, entry.File);
        try
        {
            return [.. schema.Validate(json).SelectMany(Flatten)];
        }
        catch (JsonReaderException ex)
        {
            throw new SchemaValidationException("SBM8002", ex.Message, ex);
        }
        catch (InvalidCastException ex)
        {
            // A number that the schema engine cannot convert (an integer beyond the range of a 64-bit integer) is a
            // property of the document, not a failure of the tool
            throw new SchemaValidationException("SBM8002", ex.Message, ex);
        }
    }

    /// <summary>
    ///     Gets the display name of a format family.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <returns><c>CycloneDX</c> or <c>SPDX</c>.</returns>
    internal static string FamilyName(SbomFormat family) => family == SbomFormat.CycloneDx ? "CycloneDX" : "SPDX";

    /// <summary>
    ///     Reports a violation at the place where the document breaks the schema.
    /// </summary>
    /// <remarks>
    ///     The engine wraps the violations inside an array item or an object property that has one schema to satisfy in
    ///     an error of the item (<c>ArrayItemNotValid</c>), which names the item and not the member that is wrong; those
    ///     wrappers are replaced by the violations they hold. A choice between several schemas (<c>anyOf</c>,
    ///     <c>oneOf</c>) stays one violation at the place of the choice, because no branch is the one that was meant.
    ///     The nesting is bounded by the nesting of the document.
    /// </remarks>
    /// <param name="error">The validation error of the schema engine.</param>
    /// <returns>The violations.</returns>
    private static IEnumerable<SchemaViolation> Flatten(ValidationError error) =>
        error is ChildSchemaValidationError { Errors.Count: 1 } child && child.Errors.Values.Single().Count > 0
            ? child.Errors.Values.Single().SelectMany(Flatten)
            : [Describe(error)];

    /// <summary>
    ///     Describes a violation.
    /// </summary>
    /// <param name="error">The validation error of the schema engine.</param>
    /// <returns>The violation.</returns>
    private static SchemaViolation Describe(ValidationError error) =>
        new(error.Path ?? "#", error.Kind.ToString(), error.HasLineInfo ? error.LineNumber : 0);

    /// <summary>
    ///     Gets a schema, loading it on first use.
    /// </summary>
    /// <param name="folder">The resource folder.</param>
    /// <param name="file">The schema file name.</param>
    /// <returns>The loaded schema.</returns>
    /// <exception cref="SchemaValidationException">Thrown with SBM8004 when a schema resource is missing.</exception>
    private static JsonSchema Load(string folder, string file) =>
        Loaded.GetOrAdd(folder + "/" + file, _ => new Lazy<JsonSchema>(() => LoadFromResources(folder, file))).Value;

    /// <summary>
    ///     Loads a schema and the schemas that it references from the embedded resources.
    /// </summary>
    /// <param name="folder">The resource folder.</param>
    /// <param name="file">The schema file name.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="SchemaValidationException">Thrown with SBM8004 when a schema resource is missing.</exception>
    private static JsonSchema LoadFromResources(string folder, string file)
    {
        // The loading is asynchronous in the engine only because it can read files; every read here is in memory
        return Task.Run(() => LoadAsync(folder, file, CancellationToken.None)).GetAwaiter().GetResult();
    }

    /// <summary>
    ///     Loads a schema document from its embedded text.
    /// </summary>
    /// <param name="folder">The resource folder.</param>
    /// <param name="file">The schema file name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="SchemaValidationException">Thrown with SBM8004 when the resource is missing.</exception>
    private static Task<JsonSchema> LoadAsync(string folder, string file, CancellationToken cancellationToken) =>
        JsonSchema.FromJsonAsync(
            ReadResource(folder, file),
            file,
            schema => new EmbeddedReferenceResolver(new JsonSchemaAppender(schema, new DefaultTypeNameGenerator()), folder),
            cancellationToken);

    /// <summary>
    ///     Reads the text of an embedded schema resource.
    /// </summary>
    /// <param name="folder">The resource folder.</param>
    /// <param name="file">The schema file name.</param>
    /// <returns>The schema text.</returns>
    /// <exception cref="SchemaValidationException">Thrown with SBM8004 when the resource is missing.</exception>
    private static string ReadResource(string folder, string file)
    {
        var name = ResourcePrefix + folder + "." + file;
        using var stream = typeof(SchemaValidator).Assembly.GetManifestResourceStream(name) ??
                           throw new SchemaValidationException("SBM8004", name);
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>
    ///     A reference resolver that serves file references from the embedded resources of one folder and refuses every
    ///     URL reference, so that a schema is never read from the file system or fetched from the network.
    /// </summary>
    /// <param name="appender">The schema appender of the schema being loaded.</param>
    /// <param name="folder">The resource folder that relative references are resolved in.</param>
    internal sealed class EmbeddedReferenceResolver(JsonSchemaAppender appender, string folder) : JsonReferenceResolver(appender)
    {
        /// <summary>
        ///     Resolves a file reference from the embedded resources of the folder, by file name.
        /// </summary>
        /// <remarks>
        ///     The engine passes the reference combined with the current folder; only the file name selects the
        ///     resource, and a name that is not an embedded resource is SBM8004. The references come from the embedded
        ///     schemas alone, never from a document that is validated.
        /// </remarks>
        /// <param name="filePath">The path that the engine built from the reference.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The referenced schema.</returns>
        /// <exception cref="SchemaValidationException">Thrown with SBM8004 when the resource is missing.</exception>
        public override async Task<IJsonReference> ResolveFileReferenceAsync(string filePath, CancellationToken cancellationToken = default)
        {
            var separator = filePath.LastIndexOfAny(['/', '\\']);
            var file = separator < 0 ? filePath : filePath[(separator + 1)..];
            return await LoadAsync(folder, file, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        ///     Refuses a URL reference, so that a schema is never fetched from the network.
        /// </summary>
        /// <param name="url">The URL of the reference.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>Never returns.</returns>
        /// <exception cref="InvalidOperationException">Always thrown, naming the URL.</exception>
        public override Task<IJsonReference> ResolveUrlReferenceAsync(string url, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, "The schema reference '{0}' would be fetched from the network.", url));
    }
}
