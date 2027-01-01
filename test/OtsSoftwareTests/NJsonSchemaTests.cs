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

#if NET10_0_OR_GREATER
using System.Reflection;
using Newtonsoft.Json;
using NJsonSchema;
using NJsonSchema.Generation;
using NJsonSchema.References;
using NJsonSchema.Validation;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the NJsonSchema behaviors that the tool relies on to validate SBOMs against the
///     official CycloneDX and SPDX JSON schemas, without network access.
/// </summary>
/// <remarks>
///     <para>
///         The tool applies the schemas only through its SchemaValidator unit (the <c>validate</c> command): it loads a
///         schema from memory with a reference resolver that serves the relative file references from its own
///         resources and refuses every URL reference, and it validates the text of a document. These tests pin,
///         directly against the library, the behaviors that SbomMark's own tests cannot show on their own:
///         draft-07 validation with the location and kind
///         of each violation, the resolution of a relative file reference through <c>ResolveFileReferenceAsync</c>, the
///         refusal of a URL reference through <c>ResolveUrlReferenceAsync</c>, the nesting limit of the parser, the
///         <c>format</c> keyword and the thread safety of a loaded schema. A release of the library that changes one of
///         them fails here first.
///     </para>
///     <para>
///         NJsonSchema is used by the tool only, which targets <c>net10.0</c> and <c>net11.0</c> (the core library
///         and the MSBuild extension do not use it), so this class compiles to nothing on <c>net481</c>.
///     </para>
/// </remarks>
public class NJsonSchemaTests
{
    /// <summary>
    ///     A small draft-07 schema with a required member, an enumeration, an array of objects and a relative reference.
    /// </summary>
    private const string RootSchema = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#",
          "type": "object",
          "required": ["name"],
          "additionalProperties": false,
          "properties": {
            "name": { "type": "string" },
            "kind": { "enum": ["library", "application"] },
            "items": { "type": "array", "items": { "$ref": "item.schema.json#/definitions/item" } },
            "when": { "type": "string", "format": "date-time" }
          }
        }
        """;

    /// <summary>
    ///     The schema that <see cref="RootSchema"/> refers to by a relative file name.
    /// </summary>
    private const string ItemSchema = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#",
          "definitions": {
            "item": { "type": "object", "required": ["id"], "properties": { "id": { "type": "integer", "minimum": 1 } } }
          }
        }
        """;

    /// <summary>
    ///     Loads the root schema from memory, with a resolver that serves <c>item.schema.json</c> from memory and refuses
    ///     every URL reference.
    /// </summary>
    /// <param name="requestedFiles">Receives the file names that the engine asked the resolver for.</param>
    /// <param name="requestedUrls">Receives the URLs that the engine asked the resolver for.</param>
    /// <returns>The loaded schema.</returns>
    private static Task<JsonSchema> LoadAsync(List<string> requestedFiles, List<string> requestedUrls) =>
        JsonSchema.FromJsonAsync(
            RootSchema,
            "root.schema.json",
            schema => new MemoryResolver(new JsonSchemaAppender(schema, new DefaultTypeNameGenerator()), requestedFiles, requestedUrls));

    /// <summary>
    ///     Proves that the assembly is the NJsonSchema package, whatever its version: the behavior that SbomMark relies on
    ///     is proved by the other tests of this class, which fail when a release changes it.
    /// </summary>
    [Fact]
    public void NJsonSchema_Assembly_IsTheExpectedPackage()
    {
        // Arrange: the assembly of the library
        var assembly = typeof(JsonSchema).Assembly;

        // Act: read its name and its informational version
        var name = assembly.GetName().Name;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        // Assert: the package is NJsonSchema, and it reports a version
        Assert.Equal("NJsonSchema", name);
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Proves that a draft-07 schema loaded from memory accepts a conforming document and rejects violations with the
    ///     location, the kind and the line of each, including the violation inside an item of a referenced schema.
    /// </summary>
    [Fact]
    public async Task NJsonSchema_Validate_Draft07FromMemory_ReportsLocationKindAndLine()
    {
        // Arrange: the schema from memory, and a conforming and a violating document
        var schema = await LoadAsync([], []);
        const string valid = """{"name":"n","kind":"library","items":[{"id":1}]}""";
        var invalid = "{\n  \"kind\": \"gadget\",\n  \"items\": [ {\"id\": 0} ]\n}";

        // Act: validate both
        var none = schema.Validate(valid);
        var errors = schema.Validate(invalid);

        // Assert: none for the valid one; the required member, the enumeration and the item are reported at their places
        Assert.Empty(none);
        Assert.Contains(errors, e => e.Kind == ValidationErrorKind.PropertyRequired && e.Path == "#/name");
        Assert.Contains(errors, e => e.Kind == ValidationErrorKind.NotInEnumeration && e.Path == "#/kind" && e.LineNumber == 2 && e.HasLineInfo);
        Assert.Contains(errors, e => e.Kind == ValidationErrorKind.ArrayItemNotValid && e.Path == "#/items[0]");
    }

    /// <summary>
    ///     Proves that the violation inside an array item is a child error whose single schema holds the violation at the
    ///     place that is wrong, which the tool reports instead of the wrapper.
    /// </summary>
    [Fact]
    public async Task NJsonSchema_Validate_ArrayItemViolation_IsChildErrorWithLeafPath()
    {
        // Arrange: a document with an item that has an id below the minimum
        var schema = await LoadAsync([], []);

        // Act: validate it
        var error = Assert.Single(schema.Validate("""{"name":"n","items":[{"id":0}]}"""));

        // Assert: the wrapper names the item, and its one schema holds the error of the member
        var child = Assert.IsType<ChildSchemaValidationError>(error);
        Assert.Equal(ValidationErrorKind.ArrayItemNotValid, child.Kind);
        var leaf = Assert.Single(Assert.Single(child.Errors.Values));
        Assert.Equal("#/items[0].id", leaf.Path);
        Assert.Equal(ValidationErrorKind.NumberTooSmall, leaf.Kind);
    }

    /// <summary>
    ///     Proves that a relative file reference reaches <c>ResolveFileReferenceAsync</c> and not the file system or the
    ///     network, so that an override that serves the text from memory resolves it, and that no URL is asked for.
    /// </summary>
    [Fact]
    public async Task NJsonSchema_Load_RelativeFileReference_ReachesResolveFileReferenceAsyncOnly()
    {
        // Arrange and act: load the schema with a recording resolver, and validate an item through the reference
        var files = new List<string>();
        var urls = new List<string>();
        var schema = await LoadAsync(files, urls);
        var errors = schema.Validate("""{"name":"n","items":[{"id":"x"}]}""");

        // Assert: the reference was served by file name, no URL was asked for, and the referenced schema applied
        Assert.Contains(files, file => file.EndsWith("item.schema.json", StringComparison.Ordinal));
        Assert.Empty(urls);
        Assert.NotEmpty(errors);
    }

    /// <summary>
    ///     Proves that a URL reference reaches <c>ResolveUrlReferenceAsync</c>, so that the override that throws keeps a
    ///     schema from being fetched from the network.
    /// </summary>
    [Fact]
    public async Task NJsonSchema_Load_UrlReference_ReachesResolveUrlReferenceAsync()
    {
        // Arrange: a schema that refers to another by URL
        const string text = """{"type":"object","properties":{"x":{"$ref":"https://example.com/other.schema.json"}}}""";
        var urls = new List<string>();

        // Act: load it with the recording resolver that refuses URLs
        var exception = await Record.ExceptionAsync(() => JsonSchema.FromJsonAsync(
            text,
            "root.schema.json",
            schema => new MemoryResolver(new JsonSchemaAppender(schema, new DefaultTypeNameGenerator()), [], urls),
            TestContext.Current.CancellationToken));

        // Assert: the resolver was asked for the URL, and its refusal reached the caller
        Assert.Equal(["https://example.com/other.schema.json"], urls);
        Assert.NotNull(exception);
    }

    /// <summary>
    ///     Proves that the parser that reads the document refuses a document nested deeper than 64 levels with a
    ///     <see cref="JsonReaderException"/>, which the tool reports as SBM8002.
    /// </summary>
    [Fact]
    public async Task NJsonSchema_Validate_NestingBeyondSixtyFour_ThrowsJsonReaderException()
    {
        // Arrange: a loaded schema and documents nested 60 and 200 levels deep
        var schema = await LoadAsync([], []);
        var shallow = "{\"name\":\"n\",\"x\":" + new string('[', 60) + new string(']', 60) + "}";
        var deep = "{\"name\":\"n\",\"x\":" + new string('[', 200) + new string(']', 200) + "}";

        // Act and assert: 60 levels are parsed (and violate the schema), 200 are refused
        Assert.NotEmpty(schema.Validate(shallow));
        Assert.Throws<JsonReaderException>(() => schema.Validate(deep));
    }

    /// <summary>
    ///     Proves that text that is not JSON is refused with a <see cref="JsonReaderException"/>.
    /// </summary>
    [Fact]
    public async Task NJsonSchema_Validate_NotJson_ThrowsJsonReaderException()
    {
        // Arrange: a loaded schema
        var schema = await LoadAsync([], []);

        // Act and assert: text that is not JSON is refused
        Assert.Throws<JsonReaderException>(() => schema.Validate("{\"name\":"));
    }

    /// <summary>
    ///     Proves that the <c>format</c> keyword is checked for <c>date-time</c>, which the SPDX schemas rely on for the
    ///     creation time, and that a valid time passes.
    /// </summary>
    [Fact]
    public async Task NJsonSchema_Validate_DateTimeFormat_IsChecked()
    {
        // Arrange: a loaded schema
        var schema = await LoadAsync([], []);

        // Act: validate a valid and an invalid time
        var valid = schema.Validate("""{"name":"n","when":"2026-01-01T00:00:00Z"}""");
        var invalid = schema.Validate("""{"name":"n","when":"yesterday"}""");

        // Assert: the invalid one is a date-time violation at its place
        Assert.Empty(valid);
        Assert.Contains(invalid, e => e.Kind == ValidationErrorKind.DateTimeExpected && e.Path == "#/when");
    }

    /// <summary>
    ///     Proves that a loaded schema validates correctly from many threads at once.
    /// </summary>
    [Fact]
    public async Task NJsonSchema_Validate_SeveralThreads_SameResults()
    {
        // Arrange: a loaded schema
        var schema = await LoadAsync([], []);

        // Act: validate a valid and an invalid document on many threads
        var counts = Enumerable.Range(0, 32).AsParallel()
            .Select(i => schema.Validate(i % 2 == 0 ? """{"name":"n"}""" : """{"kind":"gadget"}""").Count)
            .ToList();

        // Assert: the valid document never has violations, and the invalid one always has the same two
        Assert.Equal(16, counts.Count(c => c == 0));
        Assert.Equal(16, counts.Count(c => c == 2));
    }

    /// <summary>
    ///     A reference resolver that serves <c>item.schema.json</c> from memory, records what it is asked for, and refuses
    ///     every URL reference.
    /// </summary>
    /// <param name="appender">The schema appender of the schema being loaded.</param>
    /// <param name="files">Receives the requested file paths.</param>
    /// <param name="urls">Receives the requested URLs.</param>
    private sealed class MemoryResolver(JsonSchemaAppender appender, List<string> files, List<string> urls) : JsonReferenceResolver(appender)
    {
        /// <summary>
        ///     Serves the referenced schema from memory.
        /// </summary>
        /// <param name="filePath">The path that the engine built from the reference.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The referenced schema.</returns>
        public override async Task<IJsonReference> ResolveFileReferenceAsync(string filePath, CancellationToken cancellationToken = default)
        {
            files.Add(filePath);
            return await JsonSchema.FromJsonAsync(
                ItemSchema,
                "item.schema.json",
                schema => new MemoryResolver(new JsonSchemaAppender(schema, new DefaultTypeNameGenerator()), files, urls),
                cancellationToken);
        }

        /// <summary>
        ///     Records and refuses a URL reference.
        /// </summary>
        /// <param name="url">The URL of the reference.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>Never returns.</returns>
        /// <exception cref="InvalidOperationException">Always thrown.</exception>
        public override Task<IJsonReference> ResolveUrlReferenceAsync(string url, CancellationToken cancellationToken = default)
        {
            urls.Add(url);
            throw new InvalidOperationException($"The schema reference '{url}' would be fetched from the network.");
        }
    }
}
#endif
