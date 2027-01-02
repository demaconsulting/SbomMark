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

using System.Security.Cryptography;
using System.Text;
using DemaConsulting.SbomMark.Tool.Commands;
using NJsonSchema;
using NJsonSchema.Generation;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="SchemaValidator"/> class: the embedded official schemas, their offline loading and
///     the violations that they report.
/// </summary>
public class SchemaValidatorTests
{
    /// <summary>
    ///     The prefix of the logical names of the embedded schema resources.
    /// </summary>
    private const string Prefix = SchemaValidator.ResourcePrefix;

    /// <summary>
    ///     Gets a minimal document of a format version that the schema of that version accepts.
    /// </summary>
    /// <param name="family">The format family name, <c>CycloneDX</c> or <c>SPDX</c>.</param>
    /// <param name="version">The version.</param>
    /// <returns>The JSON text.</returns>
    internal static string MinimalDocument(string family, string version) =>
        family == "CycloneDX"
            ? "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"" + version + "\",\"version\":1,\"components\":[{\"type\":\"library\",\"name\":\"x\"}]}"
            : "{\"spdxVersion\":\"SPDX-" + version + "\",\"dataLicense\":\"CC0-1.0\",\"SPDXID\":\"SPDXRef-DOCUMENT\",\"name\":\"n\"," +
              "\"documentNamespace\":\"https://example.com/n\",\"creationInfo\":{\"created\":\"2026-01-01T00:00:00Z\",\"creators\":[\"Tool: t\"]}}";

    /// <summary>
    ///     Gets the format family of a family name.
    /// </summary>
    /// <param name="family">The family name, <c>CycloneDX</c> or <c>SPDX</c>.</param>
    /// <returns>The family.</returns>
    private static SbomFormat FamilyOf(string family) =>
        family == "SPDX" ? SbomFormat.Spdx : SbomFormat.CycloneDx;

    /// <summary>
    ///     Proves that the list of versions names the six formats that SbomMark reads, in order.
    /// </summary>
    [Fact]
    public void SchemaValidator_Versions_NamesTheSixVersions()
    {
        // Assert: the versions that SbomMark reads
        Assert.Equal(
            ["CycloneDX 1.4", "CycloneDX 1.5", "CycloneDX 1.6", "CycloneDX 1.7", "SPDX 2.2", "SPDX 2.3"],
            SchemaValidator.Versions);
    }

    /// <summary>
    ///     Proves that the versions of the schemas are exactly the versions that the core library reads, so that a
    ///     version that SbomMark reads always has a schema: a version is read when loading a document of it is not
    ///     refused with SBM1004 (the public load of the core library).
    /// </summary>
    [Fact]
    public void SchemaValidator_Versions_EqualTheVersionsOfTheReaders()
    {
        // Arrange: the versions of every reader, found through the public load path
        static bool IsRead(string family, string version)
        {
            var text = family == "CycloneDX"
                ? "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"" + version + "\",\"version\":1}"
                : "{\"spdxVersion\":\"SPDX-" + version + "\"}";
            try
            {
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text), false);
                _ = SbomDocument.Load(stream);
                return true;
            }
            catch (SbomException ex)
            {
                return ex.Diagnostics.All(d => d.Code != "SBM1004");
            }
        }

        var read = new[] { "CycloneDX", "SPDX" }
            .SelectMany(family => new[] { "1.3", "1.4", "1.5", "1.6", "1.7", "1.8", "2.1", "2.2", "2.3", "2.4" }
                .Where(version => IsRead(family, version))
                .Select(version => family + " " + version))
            .ToList();

        // Assert: the same set
        Assert.Equal(read.Order(StringComparer.Ordinal), SchemaValidator.Versions.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that the embedded schema resources are exactly the files that <see cref="SchemaValidator"/> lists.
    /// </summary>
    [Fact]
    public void SchemaValidator_ResourceNames_EqualTheEmbeddedResources()
    {
        // Arrange: the schema resources of the assembly
        var embedded = typeof(SchemaValidator).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert: the same set
        Assert.Equal(embedded, SchemaValidator.ResourceNames);
    }

    /// <summary>
    ///     Proves that each embedded schema is the unmodified official file, by its SHA-256.
    /// </summary>
    /// <param name="name">The logical name below the schema prefix.</param>
    /// <param name="sha256">The SHA-256 that <c>Commands/Schemas/README.md</c> records, in hexadecimal.</param>
    [Theory]
    [InlineData("cyclonedx.bom-1.4.schema.json", "51b79463558376e6397802cce4fd792037a941cda89f9a7cc0abd1b5cbeb67b7")]
    [InlineData("cyclonedx.bom-1.5.schema.json", "067f7824b08653839ea050ae9e09ca48375eadc2652b0e2a299476e7db90335b")]
    [InlineData("cyclonedx.bom-1.6.schema.json", "3e92dddbc30cf7f6a02b80f0942b1a4cfd4fb1c26f1dfc4310afa9d613cafb93")]
    [InlineData("cyclonedx.bom-1.7.schema.json", "df472ef4aaf593904c479293723a1a5c191d6672715c93b3c0b5c318f3914221")]
    [InlineData("cyclonedx.cryptography-defs.schema.json", "018ea7f78b5208ec647cfd10f669cc9c26aba6aceb79c4da7f9c0ef4c99b60de")]
    [InlineData("cyclonedx.jsf-0.82.schema.json", "8bae002c25e723db7ee1f26afde680ae1a2b1a8f6b4b4b0fd65dc3becb090aae")]
    [InlineData("cyclonedx.spdx.schema.json", "4b345e2329f209f34e960ae2a8e7cb46a166907e6a45e94978565925dc47b359")]
    [InlineData("spdx-2.2.spdx-schema.json", "c8328d14c33621a6be917569ad4c323d370220412edbaddc37ccf1e93e3ca88a")]
    [InlineData("spdx-2.3.spdx-schema.json", "239208b7ac287b3cf5d9a9af23f9d69863971102a5e1587a27a398b43490b89b")]
    public void SchemaValidator_EmbeddedSchema_IsTheOfficialFile(string name, string sha256)
    {
        // Arrange: the embedded bytes
        using var stream = typeof(SchemaValidator).Assembly.GetManifestResourceStream(Prefix + name);
        Assert.NotNull(stream);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);

        // Act: hash them
        var hash = Convert.ToHexString(SHA256.HashData(buffer.ToArray())).ToLowerInvariant();

        // Assert: the recorded hash (a change of a schema must also change the README)
        Assert.Equal(sha256, hash);
    }

    /// <summary>
    ///     Proves that a valid document of each version validates, which loads the schema of that version with its
    ///     referenced schemas without a network.
    /// </summary>
    /// <param name="family">The format family name, <c>CycloneDX</c> or <c>SPDX</c>.</param>
    /// <param name="version">The version.</param>
    [Theory]
    [InlineData("CycloneDX", "1.4")]
    [InlineData("CycloneDX", "1.5")]
    [InlineData("CycloneDX", "1.6")]
    [InlineData("CycloneDX", "1.7")]
    [InlineData("SPDX", "2.2")]
    [InlineData("SPDX", "2.3")]
    public void SchemaValidator_Validate_ValidDocument_NoViolations(string family, string version)
    {
        // Act: validate a minimal valid document
        var violations = SchemaValidator.Validate(FamilyOf(family), version, MinimalDocument(family, version));

        // Assert: none
        Assert.Empty(violations);
    }

    /// <summary>
    ///     Proves that a document that breaks the schema of each version is rejected with the location and the kind of
    ///     the violation.
    /// </summary>
    /// <param name="family">The format family name, <c>CycloneDX</c> or <c>SPDX</c>.</param>
    /// <param name="version">The version.</param>
    /// <param name="path">The location that the violation names.</param>
    [Theory]
    [InlineData("CycloneDX", "1.4", "#/components[0].type")]
    [InlineData("CycloneDX", "1.5", "#/components[0].type")]
    [InlineData("CycloneDX", "1.6", "#/components[0].type")]
    [InlineData("CycloneDX", "1.7", "#/components[0].type")]
    [InlineData("SPDX", "2.2", "#/name")]
    [InlineData("SPDX", "2.3", "#/name")]
    public void SchemaValidator_Validate_InvalidDocument_ReportsLocationAndKind(string family, string version, string path)
    {
        // Arrange: a CycloneDX document with an unknown component type, or an SPDX document without its name
        var document = family == "SPDX"
            ? MinimalDocument(family, version).Replace("\"name\":\"n\",", string.Empty)
            : MinimalDocument(family, version).Replace("\"library\"", "\"gadget\"");

        // Act: validate it
        var violations = SchemaValidator.Validate(FamilyOf(family), version, document);

        // Assert: the violation names where and what
        var violation = Assert.Single(violations, v => v.Path == path);
        Assert.False(string.IsNullOrEmpty(violation.Kind));
        Assert.True(violation.Line > 0);
    }

    /// <summary>
    ///     Proves that a format and version without an embedded schema is SBM8003.
    /// </summary>
    [Fact]
    public void SchemaValidator_Validate_VersionWithoutSchema_Sbm8003()
    {
        // Act: validate against CycloneDX 1.3, which is not embedded
        var exception = Assert.Throws<SchemaValidationException>(() =>
            SchemaValidator.Validate(SbomFormat.CycloneDx, "1.3", "{}"));

        // Assert: SBM8003 names the version
        Assert.Equal("SBM8003", exception.Code);
        Assert.Contains("CycloneDX 1.3", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document nested deeper than the parser allows is SBM8002.
    /// </summary>
    [Fact]
    public void SchemaValidator_Validate_TooDeeplyNested_Sbm8002()
    {
        // Arrange: a CycloneDX document whose properties are nested 200 levels deep
        var deep = new StringBuilder("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"x\":");
        deep.Append('[', 200).Append(']', 200).Append('}');

        // Act: validate it
        var exception = Assert.Throws<SchemaValidationException>(() =>
            SchemaValidator.Validate(SbomFormat.CycloneDx, "1.6", deep.ToString()));

        // Assert: SBM8002, not a crash
        Assert.Equal("SBM8002", exception.Code);
    }

    /// <summary>
    ///     Proves that the reference resolver refuses a URL reference, so that no schema is fetched from the network.
    /// </summary>
    [Fact]
    public async Task SchemaValidator_Resolver_UrlReference_IsRefused()
    {
        // Arrange: the resolver of the CycloneDX folder
        var resolver = new SchemaValidator.EmbeddedReferenceResolver(
            new JsonSchemaAppender(new JsonSchema(), new DefaultTypeNameGenerator()),
            "cyclonedx");

        // Act and assert: a URL is refused, naming it
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            resolver.ResolveUrlReferenceAsync("https://example.com/schema.json", TestContext.Current.CancellationToken));
        Assert.Contains("https://example.com/schema.json", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the reference resolver serves a file reference from the embedded resources by its file name, and
    ///     that a file that is not embedded is SBM8004, whatever the directory part of the reference says.
    /// </summary>
    [Fact]
    public async Task SchemaValidator_Resolver_FileReference_ServedFromResourcesOrSbm8004()
    {
        // Arrange: the resolver of the CycloneDX folder
        var resolver = new SchemaValidator.EmbeddedReferenceResolver(
            new JsonSchemaAppender(new JsonSchema(), new DefaultTypeNameGenerator()),
            "cyclonedx");

        // Act: resolve an embedded file with a directory part of either kind, and a file that is not embedded
        var byUnixPath = await resolver.ResolveFileReferenceAsync("/somewhere/else/jsf-0.82.schema.json", TestContext.Current.CancellationToken);
        var byWindowsPath = await resolver.ResolveFileReferenceAsync(@"C:\somewhere\else\jsf-0.82.schema.json", TestContext.Current.CancellationToken);
        var exception = await Assert.ThrowsAsync<SchemaValidationException>(() => resolver.ResolveFileReferenceAsync("/etc/passwd", TestContext.Current.CancellationToken));

        // Assert: the embedded schema, and SBM8004 for the other
        Assert.IsType<JsonSchema>(byUnixPath);
        Assert.IsType<JsonSchema>(byWindowsPath);
        Assert.Equal("SBM8004", exception.Code);
    }

    /// <summary>
    ///     Proves that many threads can validate at once against the shared schemas.
    /// </summary>
    [Fact]
    public void SchemaValidator_Validate_SeveralThreads_SameResults()
    {
        // Act: validate a valid and an invalid document on many threads
        var results = Enumerable.Range(0, 24).AsParallel().Select(i =>
            i % 2 == 0
                ? SchemaValidator.Validate(SbomFormat.CycloneDx, "1.6", MinimalDocument("CycloneDX", "1.6")).Count
                : SchemaValidator.Validate(SbomFormat.Spdx, "2.3", "{\"spdxVersion\":\"SPDX-2.3\"}").Count).ToList();

        // Assert: the valid document never has violations and the invalid one always does
        Assert.Equal(12, results.Count(c => c == 0));
        Assert.All(results.Where(c => c != 0), c => Assert.True(c > 0));
    }

    /// <summary>
    ///     Proves that an integer that the schema engine cannot convert is SBM8002 and not an internal error: an
    ///     integer beyond 64 bits (found by the schema fuzz target).
    /// </summary>
    [Fact]
    public void SchemaValidator_Validate_IntegerBeyond64Bits_Sbm8002()
    {
        // Arrange: a CycloneDX document with the number as the version of a component
        const string text = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"components\":[{\"type\":\"library\",\"name\":\"a\",\"version\":123456789012345678901234567890}]}";

        // Act: validate it
        var exception = Assert.Throws<SchemaValidationException>(() => SchemaValidator.Validate(SbomFormat.CycloneDx, "1.6", text));

        // Assert: SBM8002, not an internal error
        Assert.Equal("SBM8002", exception.Code);
    }

    /// <summary>
    ///     Proves that the arguments are checked.
    /// </summary>
    [Fact]
    public void SchemaValidator_Validate_NullArguments_Throw()
    {
        // Act and assert: null arguments
        Assert.Throws<ArgumentNullException>(() => SchemaValidator.Validate(SbomFormat.Spdx, null!, "{}"));
        Assert.Throws<ArgumentNullException>(() => SchemaValidator.Validate(SbomFormat.Spdx, "2.3", null!));
    }
}
