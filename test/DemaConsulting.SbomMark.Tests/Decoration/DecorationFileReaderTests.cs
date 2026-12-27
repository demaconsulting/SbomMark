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


using System.Text;
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Unit tests for the <see cref="DecorationFileReader"/> class and the <see cref="SbomDecoration"/> entry points.
/// </summary>
public class DecorationFileReaderTests
{
    /// <summary>
    ///     The first line of every valid test file.
    /// </summary>
    private const string Header = "schema: sbommark-decoration/1\n";

    /// <summary>
    ///     Reads a decoration text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="variables">The caller's variables, or null.</param>
    /// <returns>The data.</returns>
    private static DecorationData Read(string text, IReadOnlyDictionary<string, string>? variables = null) =>
        DecorationFileReader.Read(text, "test.yaml", variables);

    /// <summary>
    ///     Reads a text that must fail and returns the diagnostics.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="variables">The caller's variables, or null.</param>
    /// <returns>The diagnostics of the exception.</returns>
    private static IReadOnlyList<SbomDiagnostic> Fail(string text, IReadOnlyDictionary<string, string>? variables = null) =>
        Assert.Throws<SbomException>(() => Read(text, variables)).Diagnostics;

    /// <summary>
    ///     Proves that an unquoted version such as 1.10 stays the string "1.10" (no YAML core-schema typing).
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_VersionScalar110_StaysString()
    {
        // Act: read a component whose version looks like a float
        var data = Read(Header + "components:\n  - id: tool\n    name: Tool\n    version: 1.10\n");

        // Assert: the version is the text as written
        Assert.Equal("1.10", Assert.Single(data.Components).Version);
    }

    /// <summary>
    ///     Proves that only the plain scalars true and false are accepted as booleans, so NO is not false.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_BooleanKey_OnlyPlainTrueAndFalse()
    {
        // Act: the two accepted values
        var yes = Read(Header + "components:\n  - id: a\n    name: A\n    dependencies-complete: true\n");
        var no = Read(Header + "components:\n  - id: a\n    name: A\n    dependencies-complete: false\n");

        // Assert: typed values, and NO, a quoted "true" and a number are rejected with SBM4009
        Assert.True(Assert.Single(yes.Components).DependenciesComplete);
        Assert.False(Assert.Single(no.Components).DependenciesComplete);
        foreach (var bad in new[] { "NO", "\"true\"", "1", "yes" })
        {
            var diagnostics = Fail(Header + $"components:\n  - id: a\n    name: A\n    dependencies-complete: {bad}\n");
            Assert.Equal("SBM4009", Assert.Single(diagnostics).Code);
        }
    }

    /// <summary>
    ///     Proves that a duplicate key is rejected with SBM4003 at its line.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_DuplicateKey_RejectedWithPosition()
    {
        // Act: a component with the key name twice
        var diagnostics = Fail(Header + "components:\n  - id: a\n    name: A\n    name: B\n");

        // Assert: SBM4003, naming the key and the position
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("SBM4003", diagnostic.Code);
        Assert.Contains("duplicate", diagnostic.Message);
        Assert.Equal("test.yaml(5,5)", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that anchors, aliases, tags, merge keys, complex keys and a second document are each rejected with
    ///     SBM4003.
    /// </summary>
    /// <param name="text">The body after the schema line.</param>
    /// <param name="fragment">A fragment of the expected message.</param>
    [Theory]
    [InlineData("components:\n  - &x\n    id: a\n    name: A\n", "anchor")]
    [InlineData("components:\n  - id: a\n    name: *x\n", "alias")]
    [InlineData("components:\n  - id: a\n    name: !!str A\n", "tag")]
    [InlineData("components:\n  - id: a\n    <<: {name: A}\n", "merge key")]
    [InlineData("components:\n  - id: a\n    ? [x]\n    : y\n    name: A\n", "complex")]
    [InlineData("components: []\n---\ncomponents: []\n", "second YAML document")]
    public void DecorationFileReader_Read_ForbiddenConstruct_RejectedSbm4003(string text, string fragment)
    {
        // Act: read a file with the construct
        var diagnostics = Fail(Header + text);

        // Assert: every finding is SBM4003, and one names the construct
        Assert.All(diagnostics, d => Assert.Equal("SBM4003", d.Code));
        Assert.Contains(diagnostics, d => d.Message.Contains(fragment));
    }

    /// <summary>
    ///     Proves that unknown keys are rejected at every level with SBM4003.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_UnknownKeys_RejectedSbm4003()
    {
        // Act: unknown keys at the top level, in a component and in a party
        var diagnostics = Fail(Header +
                               "extra: 1\ncomponents:\n  - id: a\n    name: A\n    color: red\n    supplier: { organization: X, fax: 1 }\n");

        // Assert: one SBM4003 per unknown key
        Assert.Equal(3, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal("SBM4003", d.Code));
    }

    /// <summary>
    ///     Proves that a missing, unsupported or foreign schema identifier is SBM4002.
    /// </summary>
    /// <param name="text">The file text.</param>
    [Theory]
    [InlineData("components: []\n")]
    [InlineData("schema: sbommark-decoration/2\n")]
    [InlineData("schema: other/1\n")]
    public void DecorationFileReader_Read_SchemaVersion_UnsupportedSbm4002(string text)
    {
        // Act / Assert: the single diagnostic is SBM4002
        Assert.Equal("SBM4002", Assert.Single(Fail(text)).Code);
    }

    /// <summary>
    ///     Proves that invalid YAML is SBM4001 with the position, and an empty file too.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_InvalidYaml_Sbm4001WithPosition()
    {
        // Act: a flow mapping that is not closed, and an empty text
        var broken = Assert.Single(Fail(Header + "components: [\n  - id: a\n"));
        var empty = Assert.Single(Fail(string.Empty));
        var explicitEmpty = Assert.Single(Fail("---\n"));

        // Assert: SBM4001 with a position
        Assert.Equal("SBM4001", broken.Code);
        Assert.StartsWith("test.yaml(", broken.Location);
        Assert.Equal("SBM4001", empty.Code);
        Assert.Equal("SBM4001", explicitEmpty.Code);
    }

    /// <summary>
    ///     Proves that a file nested deeper than 64 levels is SBM4001 at the level that exceeds the limit, so that a
    ///     hostile file fails cleanly instead of overflowing the stack.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_NestingBeyondLimit_RejectedSbm4001WithPosition()
    {
        // Act: a top-level value of 64 nested flow sequences (65 levels with the top-level mapping)
        var diagnostic = Assert.Single(Fail(Header + "x: " + YamlLoaderTests.Nested(64) + "\n"));

        // Assert: SBM4001 at the 64th bracket, naming the limit
        Assert.Equal("SBM4001", diagnostic.Code);
        Assert.Equal("test.yaml(2,67)", diagnostic.Location);
        Assert.Contains("maximum nesting depth of 64", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file nested exactly 64 levels is read and reaches the validation of its keys.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_NestingAtLimit_ReachesValidation()
    {
        // Act: a top-level value of 63 nested flow sequences (64 levels with the top-level mapping)
        var diagnostic = Assert.Single(Fail(Header + "x: " + YamlLoaderTests.Nested(63) + "\n"));

        // Assert: the YAML is read, and the unknown key is the finding
        Assert.Equal("SBM4003", diagnostic.Code);
        Assert.Contains("unknown key 'x'", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a control character that YAML 1.2 does not allow is SBM4001 at its position, even in a quoted
    ///     value.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_ControlCharacter_RejectedSbm4001WithPosition()
    {
        // Act: a component name with the control character U+0001
        var diagnostic = Assert.Single(Fail(Header + "components:\n  - id: a\n    name: \"A\u0001\"\n"));

        // Assert: SBM4001 at the character
        Assert.Equal("SBM4001", diagnostic.Code);
        Assert.Equal("test.yaml(4,13)", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that an alias bomb is SBM4003 for every anchor and alias, and that no alias is expanded.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_AliasBomb_RejectedSbm4003WithoutExpansion()
    {
        // Act: the alias bomb after the schema line
        var diagnostics = Fail(Header + YamlLoaderTests.AliasBomb());

        // Assert: 7 anchors and 54 aliases, each SBM4003 with its position, and nothing else
        Assert.Equal(61, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal("SBM4003", d.Code));
        Assert.Equal(54, diagnostics.Count(d => d.Message.Contains("an alias is not allowed", StringComparison.Ordinal)));
        Assert.Equal("test.yaml(8,50)", diagnostics[^1].Location);
    }

    /// <summary>
    ///     Proves that a JSON decoration whose members are indented with tabs is accepted (tabs are white space
    ///     between JSON tokens).
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_JsonWithTabs_Accepted()
    {
        // Act: a JSON decoration indented with tabs
        var data = Read("{\n\t\"schema\": \"sbommark-decoration/1\",\n\t\"components\": [\n\t\t{ \"id\": \"a\",\t\"name\": \"A\" }\n\t]\n}\n");

        // Assert: read like the YAML form
        Assert.Equal("A", Assert.Single(data.Components).Name);
    }

    /// <summary>
    ///     Proves that a decoration text that starts with a byte order mark is read, so that text read without a
    ///     decoder that removes the mark is not rejected for a key it cannot see.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_LeadingByteOrderMark_Accepted()
    {
        // Act: a decoration text with a leading U+FEFF
        var data = Read(char.ConvertFromUtf32(0xFEFF) + Header + "components:\n  - id: a\n    name: A\n");

        // Assert: the schema key is found and the component is read
        Assert.Equal("A", Assert.Single(data.Components).Name);
    }

    /// <summary>
    ///     Proves that a decoration file with a byte that is not UTF-8 is read with the replacement character instead
    ///     of failing.
    /// </summary>
    [Fact]
    public void SbomDecoration_Load_InvalidUtf8_ReadWithReplacementCharacters()
    {
        // Arrange: a file whose description holds the byte 0xFF
        var path = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".yaml");
        var head = Encoding.UTF8.GetBytes(Header + "components:\n  - id: a\n    name: A\n    description: x");
        File.WriteAllBytes(path, [.. head, 0xFF, (byte)'y', (byte)'\n']);
        try
        {
            // Act: load it
            var decoration = SbomDecoration.Load(path);

            // Assert: the byte became the replacement character
            Assert.Equal("x" + char.ConvertFromUtf32(0xFFFD) + "y", decoration.Data.Components[0].Description);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that variable names are ASCII letters, digits, dot, underscore and hyphen, as in the JSON Schema.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_VariableName_AsciiOnly()
    {
        // Act: a valid name, and a name with a non-ASCII letter
        var valid = Read(Header + "variables: { a.b_c-1: x }\ncomponents:\n  - id: a\n    name: ${a.b_c-1}\n");
        var invalid = Assert.Single(Fail(Header + "variables: { \"caf\u00e9\": x }\n"));

        // Assert: the first is read, the second is SBM4009
        Assert.Equal("x", valid.Components[0].Name);
        Assert.Equal("SBM4009", invalid.Code);
    }

    /// <summary>
    ///     Proves that a missing file is SBM4001 and names the path.
    /// </summary>
    [Fact]
    public void SbomDecoration_Load_MissingFile_ThrowsSbm4001()
    {
        // Act: load a path that does not exist
        var path = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".yaml");
        var exception = Assert.Throws<SbomException>(() => SbomDecoration.Load(path));

        // Assert: SBM4001 at the path
        Assert.Equal("SBM4001", Assert.Single(exception.Diagnostics).Code);
        Assert.Equal(path, exception.Diagnostics[0].Location);
    }

    /// <summary>
    ///     Proves that a decoration loads from a file and reports its schema version.
    /// </summary>
    [Fact]
    public void SbomDecoration_Load_File_ReportsSchemaVersion()
    {
        // Arrange: a file with a variable default and a caller override
        var path = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".yaml");
        File.WriteAllText(path, Header + "variables: { v: \"1\" }\ncomponents:\n  - id: a\n    name: A\n    version: ${v}\n");
        try
        {
            // Act: load it with and without the caller's value
            var defaulted = SbomDecoration.Load(path);
            var overridden = SbomDecoration.Load(path, new Dictionary<string, string> { ["v"] = "2" });

            // Assert: the schema version, and the caller's value wins
            Assert.Equal(1, defaulted.SchemaVersion);
            Assert.Equal("1", defaulted.Data.Components[0].Version);
            Assert.Equal("2", overridden.Data.Components[0].Version);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that the parser entry point rejects null arguments.
    /// </summary>
    [Fact]
    public void SbomDecoration_Parse_NullArguments_Throw()
    {
        // Act / Assert: null content, null source name and null path
        Assert.Throws<ArgumentNullException>(() => SbomDecoration.Parse(null!, "x", null));
        Assert.Throws<ArgumentNullException>(() => SbomDecoration.Parse(Header, null!, null));
        Assert.Throws<ArgumentNullException>(() => SbomDecoration.Load(null!));
    }

    /// <summary>
    ///     Proves that a variable value that looks like YAML structure is only text.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_VariableWithYamlSyntax_NotInterpretedAsStructure()
    {
        // Arrange: a value with a newline, a mapping and an anchor
        var variables = new Dictionary<string, string> { ["v"] = "1\n    extra: &a [x]\n  - id: b" };

        // Act: use it as a version
        var data = Read(Header + "components:\n  - id: a\n    name: A\n    version: ${v}\n", variables);

        // Assert: still one component, and the version is the literal text
        var component = Assert.Single(data.Components);
        Assert.Equal("1\n    extra: &a [x]\n  - id: b", component.Version);
    }

    /// <summary>
    ///     Proves that an undefined variable is SBM4004 with the name and position, that $${ escapes, and that an open
    ///     reference is SBM4009.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_Variables_UndefinedEscapedAndOpen()
    {
        // Act / Assert: undefined
        var undefined = Assert.Single(Fail(Header + "components:\n  - id: a\n    name: A\n    version: ${nope}\n"));
        Assert.Equal("SBM4004", undefined.Code);
        Assert.Contains("nope", undefined.Message);
        Assert.Equal("test.yaml(5,14)", undefined.Location);

        // Act / Assert: the escape gives a literal ${
        var escaped = Read(Header + "components:\n  - id: a\n    name: A\n    description: cost $${x}\n");
        Assert.Equal("cost ${x}", escaped.Components[0].Description);

        // Act / Assert: an open reference
        var open = Assert.Single(Fail(Header + "components:\n  - id: a\n    name: A\n    version: ${x\n"));
        Assert.Equal("SBM4009", open.Code);
    }

    /// <summary>
    ///     Proves that variables are not substituted in keys or in the variables section itself.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_VariablesSection_ValuesAreLiteral()
    {
        // Act: a default that mentions another variable, used once
        var data = Read(Header + "variables: { a: \"${b}\", b: x }\ncomponents:\n  - id: t\n    name: T\n    version: ${a}\n");

        // Assert: the value of a is the literal text, substituted once and not recursively
        Assert.Equal("${b}", data.Components[0].Version);
    }

    /// <summary>
    ///     Proves that JSON is accepted as a decoration file.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_Json_Accepted()
    {
        // Act: a JSON decoration with a boolean
        var data = Read("""
            {
              "schema": "sbommark-decoration/1",
              "components": [ { "id": "a", "name": "A", "version": "1.0", "dependencies-complete": true } ]
            }
            """);

        // Assert: read like the YAML form
        var component = Assert.Single(data.Components);
        Assert.Equal("1.0", component.Version);
        Assert.True(component.DependenciesComplete);
    }

    /// <summary>
    ///     Proves that invalid values (purl, license expression, hash, kind, address, file glob, id) are SBM4009.
    /// </summary>
    /// <param name="line">The component line that holds the invalid value.</param>
    [Theory]
    [InlineData("purl: not-a-purl")]
    [InlineData("license: GPL-2.0-or-later AND")]
    [InlineData("hashes: { sha256: abc }")]
    [InlineData("kind: gadget")]
    [InlineData("homepage: not an address")]
    [InlineData("cpe: other")]
    [InlineData("cpe: 'cpe:2.3:'")]
    [InlineData("cpe: 'cpe:2.3:a:vendor'")]
    [InlineData("cpe: 'cpe:2.3:x:v:p:1:*:*:*:*:*:*:*'")]
    [InlineData("cpe: 'cpe:2.3:a::p:1:*:*:*:*:*:*:*'")]
    [InlineData("cpe: 'cpe:2.3:a:vendor name:product:1:*:*:*:*:*:*:*'")]
    [InlineData("cpe: 'cpe:2.3:a:ven*dor:product:1:*:*:*:*:*:*:*'")]
    [InlineData("cpe: 'cpe:2.3:a:vendor:product:1:*:*:zz9:*:*:*:*'")]
    [InlineData("cpe: 'cpe:2.3:a:vendor:product:1:*:*:*:*:*:*:*:*'")]
    [InlineData("cpe: 'cpe:2.3:a:vendor:prod\\uct:1:*:*:*:*:*:*:*'")]
    [InlineData("files: [ /abs/path ]")]
    [InlineData("files: [ 'a\\b' ]")]
    [InlineData("supplier: nobody")]
    [InlineData("manufacturer: { organization: X, person: Y }")]
    [InlineData("license: LicenseRef-x")]
    public void DecorationFileReader_Read_InvalidValue_RejectedSbm4009(string line)
    {
        // Act: a component with the invalid line
        var diagnostics = Fail(Header + "components:\n  - id: a\n    name: A\n    " + line + "\n");

        // Assert: SBM4009 only
        Assert.All(diagnostics, d => Assert.Equal("SBM4009", d.Code));
        Assert.NotEmpty(diagnostics);
    }

    /// <summary>
    ///     Proves that an override accepts <c>files</c>, counts it as a value to set, and rejects an absolute glob.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_OverrideFiles_AcceptedAndValidated()
    {
        // Act
        var data = Read(Header + "overrides:\n  - match: { name: Wrapper }\n    files: [ 'tools/**/Wrapper.dll', 'docs/*' ]\n");
        var invalid = Fail(Header + "overrides:\n  - match: { name: Wrapper }\n    files: [ /abs ]\n");
        var onlyMatch = Fail(Header + "overrides:\n  - match: { name: Wrapper }\n");

        // Assert
        Assert.Equal(["tools/**/Wrapper.dll", "docs/*"], Assert.Single(data.Overrides).Files);
        Assert.All(invalid, d => Assert.Equal("SBM4009", d.Code));
        Assert.NotEmpty(invalid);
        Assert.NotEmpty(onlyMatch);
    }

    /// <summary>
    ///     Proves that an override accepts <c>source</c> (http, https and git, in any case of the scheme) and
    ///     <c>description</c>, keeps their values, and counts each as a value to set.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_OverrideSourceAndDescription_AcceptedAndKept()
    {
        // Act: a Polyfill-style override with a folded description, a git and an upper-case HTTPS source, and an
        // override with only a source and one with only a description
        var data = Read(Header + """
            overrides:
              - match: { name: "Polyfill" }
                supplier: { organization: Contoso Source Authors }
                source: https://github.com/contoso/Polyfill
                description: >-
                  Source-only package that
                  adds newer APIs.
              - match: { name: "GitWidgets" }
                source: git://example.com/contoso/GitWidgets.git
              - match: { name: "UpperLib" }
                source: HTTPS://example.com/contoso/upperlib
              - match: { name: "OnlyDescription" }
                description: Only a description
            """);

        // Assert: the values are kept and each key alone is something to set
        Assert.Equal(4, data.Overrides.Count);
        Assert.Equal("https://github.com/contoso/Polyfill", data.Overrides[0].Source);
        Assert.Equal("Source-only package that adds newer APIs.", data.Overrides[0].Description);
        Assert.Equal("git://example.com/contoso/GitWidgets.git", data.Overrides[1].Source);
        Assert.Null(data.Overrides[1].Description);
        Assert.Equal("HTTPS://example.com/contoso/upperlib", data.Overrides[2].Source);
        Assert.Null(data.Overrides[3].Source);
        Assert.Equal("Only a description", data.Overrides[3].Description);
    }

    /// <summary>
    ///     Proves that an override <c>source</c> that is not an absolute http, https or git address is SBM4009 at the
    ///     position of the value.
    /// </summary>
    /// <param name="value">The YAML text of the value.</param>
    [Theory]
    [InlineData("Polyfill")]
    [InlineData("github.com/x/y")]
    [InlineData("/rel/path")]
    [InlineData("ftp://example.com/x")]
    [InlineData("file:///c/x")]
    [InlineData("mailto:a@b.example")]
    [InlineData("git@github.com:x/y.git")]
    [InlineData("\"https://a b\"")]
    public void DecorationFileReader_Read_OverrideSource_NotAbsoluteHttpHttpsOrGit_RejectedSbm4009WithPosition(string value)
    {
        // Act: an override with the invalid source
        var diagnostics = Fail(Header + "overrides:\n  - match: { name: A }\n    source: " + value + "\n");

        // Assert: SBM4009 only, at the value, naming the key
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("SBM4009", diagnostic.Code);
        Assert.Contains("overrides[0].source must be an absolute http, https or git address", diagnostic.Message);
        Assert.Equal("test.yaml(4,13)", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that an empty or blank override <c>description</c> is SBM4009 (and not an unknown key).
    /// </summary>
    /// <param name="line">The description line.</param>
    [Theory]
    [InlineData("description: \"\"")]
    [InlineData("description: \"   \"")]
    [InlineData("description:")]
    public void DecorationFileReader_Read_OverrideDescription_EmptyOrBlank_RejectedSbm4009(string line)
    {
        // Act: an override with the empty description
        var diagnostics = Fail(Header + "overrides:\n  - match: { name: A }\n    " + line + "\n");

        // Assert: SBM4009 only
        Assert.NotEmpty(diagnostics);
        Assert.All(diagnostics, d => Assert.Equal("SBM4009", d.Code));
        Assert.Contains(diagnostics, d => d.Message.Contains("overrides[0].description must be a non-empty string"));
    }

    /// <summary>
    ///     Proves the CPE 2.3 formatted string rules per attribute: logical values, quoted punctuation (including a
    ///     value that ends in an escaped backslash), and unquoted special characters only at the ends of a value.
    /// </summary>
    /// <param name="cpe">The CPE.</param>
    /// <param name="valid">Whether it is a valid formatted string.</param>
    [Theory]
    [InlineData("cpe:2.3:a:acme:component_framework:-:*:*:*:*:*:*:*", true)]
    [InlineData("cpe:2.3:*:acme:widget:1.0.2:*:*:en-US:*:*:*:*", true)]
    [InlineData("cpe:2.3:a:ven\\:dor:prod\\\\:1:*:*:*:*:*:*:*", true)]
    [InlineData("cpe:2.3:a:vend*:*dor:1.0:?:*:*:*:*:*:*", false)]
    [InlineData("cpe:2.3:a:vend*:??dor:1.0:*:*:*:*:*:*:*", true)]
    [InlineData("cpe:2.3:a:vendor name:product:1:*:*:*:*:*:*:*", false)]
    [InlineData("cpe:2.3:a:ven*dor:product:1:*:*:*:*:*:*:*", false)]
    [InlineData("cpe:2.3:a:vendor:product\\:1:*:*:*:*:*:*:*", false)]
    [InlineData("cpe:2.3:a:vendor:product:1:*:*:*:*:*:*", false)]
    [InlineData("cpe:2.3:a:vendor:product:1:*:*:*:*:*:*:*\n", false)]
    public void DecorationValidator_IsCpe23_Attributes_FollowFormattedStringBinding(string cpe, bool valid) =>
        Assert.Equal(valid, DecorationValidator.IsCpe23(cpe));

    /// <summary>
    ///     Proves that component ids must be lowercase and unique, with SBM4009 and SBM4006.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_ComponentIds_SyntaxAndDuplicates()
    {
        // Act / Assert: a bad id and the reserved id
        Assert.Equal("SBM4009", Assert.Single(Fail(Header + "components:\n  - id: Bad_Id\n    name: A\n")).Code);
        Assert.Equal("SBM4009", Assert.Single(Fail(Header + "components:\n  - id: subject\n    name: A\n")).Code);

        // Act / Assert: the same id twice
        var duplicate = Assert.Single(Fail(Header + "components:\n  - id: a\n    name: A\n  - id: a\n    name: B\n"));
        Assert.Equal("SBM4006", duplicate.Code);
    }

    /// <summary>
    ///     Proves that purls are canonicalized per type and an unknown relationship reference is SBM4005.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_PurlsAndReferences_CanonicalAndChecked()
    {
        // Act: a GitHub purl in mixed case, and relationships by id and by purl
        var data = Read(Header + """
            components:
              - id: pandoc
                name: Pandoc
                purl: pkg:GitHub/JGM/Pandoc@3.1
            relationships:
              - { from: subject, type: depends-on, to: pandoc }
              - { from: subject, type: contains, to: "purl:pkg:nuget/Foo@1.0" }
            """);

        // Assert: lowercase GitHub purl, default runtime scope, and a canonical purl reference
        Assert.Equal("pkg:github/jgm/pandoc@3.1", data.Components[0].Purl);
        Assert.Equal(DependencyScope.Runtime, data.Relationships[0].Scope);
        Assert.Null(data.Relationships[1].Scope);
        Assert.Equal("pkg:nuget/Foo@1.0", data.Relationships[1].To.Purl);

        // Act / Assert: a relationship to an id that the file does not define
        var unknown = Assert.Single(Fail(Header + "relationships:\n  - { from: subject, type: depends-on, to: ghost }\n"));
        Assert.Equal("SBM4005", unknown.Code);
    }

    /// <summary>
    ///     Proves that the relationship type <c>derived-from</c> and the data kind are accepted, that a comment is kept
    ///     on every relationship type, and that a scope on contains or derived-from and an unknown type are SBM4009,
    ///     with a message that lists the three types (decision D59).
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_DerivedFromCommentAndDataKind_AcceptedAndChecked()
    {
        // Act: data components, and one relationship of every type with a comment
        var data = Read(Header + """
            components:
              - { id: lexicon, name: Contoso.Lexicon, kind: data }
              - { id: wordlist, name: Contoso.Wordlist, kind: data }
            relationships:
              - { from: subject, type: contains, to: lexicon, comment: Compiled in as an embedded resource }
              - { from: lexicon, type: derived-from, to: wordlist, comment: Adapted }
              - { from: subject, type: depends-on, to: wordlist, comment: Needed }
            """);

        // Assert: kinds, relationship kinds, no scope on contains and derived-from, and the comments
        Assert.All(data.Components, c => Assert.Equal(ComponentKind.Data, c.Kind));
        Assert.Equal(
            [RelationshipKind.Contains, RelationshipKind.DerivedFrom, RelationshipKind.DependsOn],
            data.Relationships.Select(r => r.Kind));
        Assert.Equal([null, null, DependencyScope.Runtime], data.Relationships.Select(r => r.Scope));
        Assert.Equal(["Compiled in as an embedded resource", "Adapted", "Needed"], data.Relationships.Select(r => r.Comment));

        // Act / Assert: a scope on derived-from, and an unknown type
        const string components = "components:\n  - { id: a, name: A }\n  - { id: b, name: B }\n";
        var scope = Assert.Single(Fail(Header + components + "relationships:\n  - { from: a, type: derived-from, to: b, scope: build }\n"));
        Assert.Equal("SBM4009", scope.Code);
        Assert.Contains("scope applies only to depends-on", scope.Message, StringComparison.Ordinal);
        var type = Assert.Single(Fail(Header + components + "relationships:\n  - { from: a, type: adapted-from, to: b }\n"));
        Assert.Contains("contains, depends-on, derived-from", type.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the JSON Schema lists the three relationship types and the data kind, and says in its own words
    ///     how a relationship comment is written in each format.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Schema_RelationshipTypesCommentAndDataKind_Documented()
    {
        // Act: read the embedded schema as JSON
        using var schema = System.Text.Json.JsonDocument.Parse(ReadEmbeddedSchema());
        var definitions = schema.RootElement.GetProperty("definitions");
        var relationship = definitions.GetProperty("relationship").GetProperty("properties");
        var kinds = definitions.GetProperty("component").GetProperty("properties").GetProperty("kind");

        // Assert
        Assert.Equal(
            ["contains", "depends-on", "derived-from"],
            relationship.GetProperty("type").GetProperty("enum").EnumerateArray().Select(e => e.GetString()));
        Assert.Contains("sbommark:relationshipComments", relationship.GetProperty("comment").GetProperty("description").GetString(), StringComparison.Ordinal);
        Assert.Contains("data", kinds.GetProperty("enum").EnumerateArray().Select(e => e.GetString()));
        Assert.Contains("SBM2019", kinds.GetProperty("description").GetString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a LicenseRef license needs its text, and that the text needs exactly one LicenseRef.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_LicenseRef_NeedsText()
    {
        // Act / Assert: no text
        Assert.Equal("SBM4009", Assert.Single(Fail(Header + "components:\n  - id: a\n    name: A\n    license: LicenseRef-x\n")).Code);

        // Act / Assert: text without a LicenseRef
        Assert.Equal(
            "SBM4009",
            Assert.Single(Fail(Header + "components:\n  - id: a\n    name: A\n    license: MIT\n    license-text: hi\n")).Code);

        // Act: both
        var data = Read(Header + "components:\n  - id: a\n    name: A\n    license: LicenseRef-x\n    license-text: hi\n");

        // Assert: the text is kept
        Assert.Equal("hi", data.Components[0].LicenseText);
    }

    /// <summary>
    ///     Proves that an override needs a match by purl or by name, and something to set.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_Overrides_MatchAndActions()
    {
        // Act: a name match with a version and a scope, and a purl match
        var data = Read(Header + """
            overrides:
              - match: { name: "Microsoft.*", version: "1.0" }
                supplier: { organization: Microsoft Corporation }
                scope: build
              - match: { purl: "pkg:nuget/Foo@1.0" }
                concluded-license: MIT
                supplier: unknown
            """);

        // Assert: the matches and values
        Assert.Equal("Microsoft.*", data.Overrides[0].MatchName);
        Assert.Equal("1.0", data.Overrides[0].MatchVersion);
        Assert.Equal(DependencyScope.Build, data.Overrides[0].Scope);
        Assert.Equal("pkg:nuget/Foo@1.0", data.Overrides[1].MatchPurl);
        Assert.Null(data.Overrides[1].Supplier!.Party);

        // Act / Assert: no match, a mixed match and no action are rejected
        Assert.NotEmpty(Fail(Header + "overrides:\n  - supplier: unknown\n"));
        Assert.NotEmpty(Fail(Header + "overrides:\n  - match: { purl: 'pkg:nuget/A@1', name: A }\n    supplier: unknown\n"));
        Assert.NotEmpty(Fail(Header + "overrides:\n  - match: { name: A }\n"));
    }

    /// <summary>
    ///     Proves that a concluded license override with an identifier of the SPDX License List that older snapshots
    ///     lacked (WordNet, added in release 3.28.0) is read, so that no SBM4009 is reported.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_OverrideConcludedLicenseWordNet_Accepted()
    {
        // Act: an override with WordNet as the concluded license, and a component with WordNet in an expression
        var data = Read(Header + """
            components:
              - id: a
                name: A
                license: MIT AND WordNet
            overrides:
              - match: { name: "Example.*" }
                concluded-license: WordNet
            """);

        // Assert: both are read, with the canonical identifier
        Assert.Equal("WordNet", Assert.Single(data.Overrides).ConcludedLicense!.ToString());
        Assert.Equal("MIT AND WordNet", Assert.Single(data.Components).License!.ToString());
    }

    /// <summary>
    ///     Proves that the embedded JSON Schema resource exists and is the schema of version 1.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Schema_EmbeddedResource_IsVersion1()
    {
        // Act: read the embedded schema
        var text = ReadEmbeddedSchema();

        // Assert: it names the v1 schema identifier
        Assert.Contains("sbommark-decoration/1", text);
    }

    /// <summary>
    ///     Reads the embedded JSON Schema.
    /// </summary>
    /// <returns>The schema text.</returns>
    internal static string ReadEmbeddedSchema()
    {
        using var stream = typeof(SbomDecoration).Assembly.GetManifestResourceStream(
            "DemaConsulting.SbomMark.Decoration.sbommark-decoration-1.schema.json");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    ///     Proves that a files glob and a name pattern with so many wildcards that the matcher cannot compile them are
    ///     invalid values (SBM4009) at their positions, while a pattern with five hundred wildcards is accepted.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_PatternWithTooManyWildcards_IsSbm4009()
    {
        // Arrange: patterns of a thousand wildcards, and one of five hundred
        var tooMany = string.Concat(Enumerable.Repeat("*a", 1000));
        var accepted = string.Concat(Enumerable.Repeat("*a", 500));

        // Act
        var diagnostics = Fail(Header +
            "components:\n  - id: a\n    name: A\n    files: [\"" + tooMany + "\"]\n" +
            "overrides:\n  - match: { name: \"" + tooMany + "\" }\n    supplier: { organization: X }\n");
        var read = Read(Header + "overrides:\n  - match: { name: \"" + accepted + "\" }\n    supplier: { organization: X }\n");

        // Assert: one SBM4009 for each pattern, with its line
        Assert.Equal(2, diagnostics.Count(d => d.Code == "SBM4009" && d.Message.Contains("too many wildcards", StringComparison.Ordinal)));
        Assert.Single(read.Overrides);
    }

    /// <summary>
    ///     Proves that <c>hashes.sha512-file</c> is stored as a full path without opening the file: variables are
    ///     substituted in the path, a relative path is resolved against the base directory (the folder of the
    ///     decoration file) and an absolute path is kept.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_HashFile_StoredAsFullPathWithoutReadingIt()
    {
        // Arrange: a base folder that does not exist, and a variable in the path
        var folder = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "decoration");
        var absolute = Path.GetFullPath(Path.Join(Path.GetTempPath(), "elsewhere", "pandoc.zip"));
        var text = Header + "variables: { v: '3.9' }\ncomponents:\n" +
                   "  - id: a\n    name: A\n    hashes: { sha512-file: '../downloads/pandoc-${v}.zip' }\n" +
                   "  - id: b\n    name: B\n    hashes: { sha512-file: '" + absolute + "' }\n";

        // Act: read it, which must not need the file
        var data = DecorationFileReader.Read(text, "test.yaml", null, folder);

        // Assert: the relative path is resolved against the base folder, with the variable substituted, and no hash is set
        Assert.Equal(Path.GetFullPath(Path.Join(folder, "..", "downloads", "pandoc-3.9.zip")), data.Components[0].HashFile);
        Assert.Equal(absolute, data.Components[1].HashFile);
        Assert.All(data.Components, c => Assert.Empty(c.Hashes));
    }

    /// <summary>
    ///     Proves that without a base directory a relative <c>sha512-file</c> path is relative to the current folder
    ///     (the rule of <see cref="SbomDecoration.Parse"/>), and that <see cref="SbomDecoration.Load(string)"/> uses the
    ///     folder of the decoration file instead.
    /// </summary>
    [Fact]
    public void SbomDecoration_ParseAndLoad_HashFile_RelativeToCurrentFolderAndToDecorationFolder()
    {
        // Arrange: a decoration file in a folder of its own
        var folder = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Join(folder, "native.decoration.yaml");
        var text = Header + "components:\n  - id: a\n    name: A\n    hashes: { sha512-file: payload.zip }\n";
        File.WriteAllText(path, text);
        try
        {
            // Act
            var parsed = SbomDecoration.Parse(text, "native.decoration.yaml", null);
            var loaded = SbomDecoration.Load(path);

            // Assert: Parse uses the current folder, Load the folder of the file
            Assert.Equal(Path.GetFullPath("payload.zip"), parsed.Data.Components[0].HashFile);
            Assert.Equal(Path.Join(folder, "payload.zip"), loaded.Data.Components[0].HashFile);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    ///     Proves that <c>sha512-file</c> cannot be combined with a literal <c>sha256</c> or <c>sha512</c> (SBM4009),
    ///     and that an empty path is invalid too.
    /// </summary>
    /// <param name="hashes">The hashes mapping.</param>
    [Theory]
    [InlineData("{ sha512-file: a.zip, sha256: \"0000000000000000000000000000000000000000000000000000000000000001\" }")]
    [InlineData("{ sha512-file: a.zip, sha512: \"" + "00000000000000000000000000000000000000000000000000000000000000010000000000000000000000000000000000000000000000000000000000000001" + "\" }")]
    [InlineData("{ sha512-file: \"\" }")]
    public void DecorationFileReader_Read_HashFileCombinedOrEmpty_RejectedSbm4009(string hashes)
    {
        // Act: read a component with the hashes
        var diagnostics = Fail(Header + "components:\n  - id: a\n    name: A\n    hashes: " + hashes + "\n");

        // Assert: one SBM4009 that names the key
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("SBM4009", diagnostic.Code);
        Assert.Contains("sha512-file", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the embedded JSON Schema describes <c>sha512-file</c> and forbids combining it with the literal
    ///     hashes.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Schema_HashFile_DescribedAndNotCombinable()
    {
        // Act: the schema of the hashes of a component
        using var schema = System.Text.Json.JsonDocument.Parse(ReadEmbeddedSchema());
        var hashes = schema.RootElement.GetProperty("definitions").GetProperty("component").GetProperty("properties").GetProperty("hashes");

        // Assert: the key is a non-empty string, and the combination is refused
        var file = hashes.GetProperty("properties").GetProperty("sha512-file");
        Assert.Equal("string", file.GetProperty("type").GetString());
        Assert.Equal(1, file.GetProperty("minLength").GetInt32());
        Assert.False(hashes.GetProperty("additionalProperties").GetBoolean());
        var combination = hashes.GetProperty("not");
        Assert.Equal("sha512-file", Assert.Single(combination.GetProperty("required").EnumerateArray()).GetString());
        Assert.Equal(2, combination.GetProperty("anyOf").GetArrayLength());
    }

    /// <summary>
    ///     Proves that the keys that take the license text and the copyright from files are stored without opening a
    ///     file: the path loses a leading <c>./</c> and has its variables substituted, the license identifier is the
    ///     listed identifier or the <c>LicenseRef-</c> one, and the pattern is a working expression.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_TextFiles_StoredWithoutReadingThem()
    {
        // Act: a listed license, a local license without a text (the file gives it), and the copyright forms
        var data = Read(
            Header + """
            variables: { folder: docs }
            components:
              - id: listed
                name: Listed
                license: GPL-2.0-or-later
                concluded-license: GPL-2.0-or-later
                license-text-file: ./${folder}/COPYING.rtf
                copyright-file: ${folder}/COPYRIGHT.txt
                copyright-pattern: "^Copyright \\(C\\) [0-9]{4}"
              - id: local
                name: Local
                license: LicenseRef-acme
                license-text-file: ${folder}/acme.txt
                copyright-file: ${folder}/COPYRIGHT.txt
                copyright-line: 3
              - id: whole
                name: Whole
                copyright-file: ${folder}/COPYRIGHT.txt
            """);

        // Assert
        var listed = data.Components[0];
        Assert.Equal("docs/COPYING.rtf", listed.LicenseTextFile);
        Assert.Equal("GPL-2.0-or-later", listed.LicenseTextId);
        Assert.Equal("docs/COPYRIGHT.txt", listed.CopyrightFile);
        Assert.Matches(listed.CopyrightPattern!, "Copyright (C) 2024 X");
        Assert.DoesNotMatch(listed.CopyrightPattern!, "Copyrighted");
        Assert.Null(listed.CopyrightLine);
        Assert.Null(listed.LicenseText);
        Assert.Equal("LicenseRef-acme", data.Components[1].LicenseTextId);
        Assert.Equal(3, data.Components[1].CopyrightLine);
        Assert.Null(data.Components[1].CopyrightPattern);
        Assert.Null(data.Components[2].LicenseTextFile);
        Assert.Equal("docs/COPYRIGHT.txt", data.Components[2].CopyrightFile);
        Assert.Null(data.Components[2].CopyrightPattern);
        Assert.Null(data.Components[2].CopyrightLine);
    }

    /// <summary>
    ///     Proves the rules of the text file keys: each rule that is broken is one SBM4009 that names the key, with its
    ///     position.
    /// </summary>
    /// <param name="component">The keys of the component after its name.</param>
    /// <param name="expected">The key that the message names, and a part of the reason.</param>
    [Theory]
    [InlineData("license: LicenseRef-a\n    license-text: x\n    license-text-file: a.txt", "license-text-file cannot be combined with license-text")]
    [InlineData("copyright: x\n    copyright-file: a.txt", "copyright-file cannot be combined with copyright")]
    [InlineData("copyright-pattern: x", "copyright-pattern needs copyright-file")]
    [InlineData("copyright-line: 2", "copyright-line needs copyright-file")]
    [InlineData("copyright-file: a.txt\n    copyright-pattern: x\n    copyright-line: 2", "copyright-line cannot be combined with copyright-pattern")]
    [InlineData("copyright-file: a.txt\n    copyright-line: 0", "copyright-line must be a whole number from 1")]
    [InlineData("copyright-file: a.txt\n    copyright-line: two", "copyright-line must be a whole number from 1")]
    [InlineData("copyright-file: a.txt\n    copyright-line: \"-1\"", "copyright-line must be a whole number from 1")]
    [InlineData("copyright-file: a.txt\n    copyright-pattern: \"(\"", "copyright-pattern is not a valid regular expression")]
    [InlineData("copyright-file: a.txt\n    copyright-pattern: \"(?=Copyright)Copy\"", "copyright-pattern is not a valid regular expression")]
    [InlineData("copyright-file: a.txt\n    copyright-pattern: \"(a)\\\\1\"", "copyright-pattern is not a valid regular expression")]
    [InlineData("license: MIT\n    license-text-file: docs/*.txt", "license-text-file must be a literal path")]
    [InlineData("license: MIT\n    license-text-file: ../COPYING", "license-text-file must be a literal path")]
    [InlineData("license: MIT\n    license-text-file: /COPYING", "license-text-file must be a literal path")]
    [InlineData("license: MIT\n    license-text-file: docs\\\\COPYING", "license-text-file must be a literal path")]
    [InlineData("license: MIT\n    license-text-file: \"C:/COPYING\"", "license-text-file must be a literal path")]
    [InlineData("license: MIT\n    license-text-file: docs/", "license-text-file must be a literal path")]
    [InlineData("license: MIT\n    license-text-file: docs//COPYING", "license-text-file must be a literal path")]
    [InlineData("copyright-file: docs/./COPYRIGHT", "copyright-file must be a literal path")]
    [InlineData("license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: MIT OR Apache-2.0\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: MIT\n    concluded-license: Apache-2.0\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: GPL-2.0-only WITH Classpath-exception-2.0\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: NOASSERTION\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: MIT\n    concluded-license: LicenseRef-vendor\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: LicenseRef-vendor\n    concluded-license: MIT\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: MIT AND LicenseRef-vendor\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: LicenseRef-a\n    concluded-license: LicenseRef-b\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: MIT\n    concluded-license: MIT+\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    [InlineData("license: LicenseRef-a OR DocumentRef-x:LicenseRef-b\n    license-text-file: a.txt", "license-text-file needs exactly one license identifier")]
    public void DecorationFileReader_Read_TextFileRulesBroken_RejectedSbm4009(string component, string expected)
    {
        // Act
        var diagnostics = Fail(Header + "components:\n  - id: a\n    name: A\n    " + component + "\n");

        // Assert: the first diagnostic is the SBM4009 of the rule, with a position
        var diagnostic = diagnostics[0];
        Assert.Equal("SBM4009", diagnostic.Code);
        Assert.Contains(expected, diagnostic.Message, StringComparison.Ordinal);
        Assert.StartsWith("test.yaml", diagnostic.Location, StringComparison.Ordinal);
        Assert.NotEqual("test.yaml", diagnostic.Location);
    }

    /// <summary>
    ///     Proves that <c>license-text-file</c> is accepted for exactly one distinct atomic identifier across
    ///     <c>license</c> and <c>concluded-license</c>, however often it is repeated: the one listed identifier or the
    ///     one <c>LicenseRef-</c> license, also with parentheses, a repeated operand or an exception on the reference.
    /// </summary>
    /// <param name="keys">The license keys of the component.</param>
    /// <param name="expectedId">The identifier that the text file belongs to.</param>
    [Theory]
    [InlineData("license: MIT", "MIT")]
    [InlineData("license: MIT\n    concluded-license: MIT", "MIT")]
    [InlineData("concluded-license: Apache-2.0", "Apache-2.0")]
    [InlineData("license: LicenseRef-vendor", "LicenseRef-vendor")]
    [InlineData("license: LicenseRef-vendor\n    concluded-license: LicenseRef-vendor", "LicenseRef-vendor")]
    [InlineData("license: LicenseRef-vendor OR LicenseRef-vendor", "LicenseRef-vendor")]
    [InlineData("license: (LicenseRef-vendor)\n    concluded-license: LicenseRef-vendor", "LicenseRef-vendor")]
    public void DecorationFileReader_Read_LicenseTextFileOneIdentifier_Accepted(string keys, string expectedId)
    {
        // Act
        var data = Read(Header + "components:\n  - id: a\n    name: A\n    " + keys + "\n    license-text-file: a.txt\n");

        // Assert
        Assert.Equal("a.txt", data.Components[0].LicenseTextFile);
        Assert.Equal(expectedId, data.Components[0].LicenseTextId);
    }

    /// <summary>
    ///     Proves that a pattern of 257 characters is refused and one of 256 accepted.
    /// </summary>
    [Fact]
    public void DecorationFileReader_Read_CopyrightPatternLength_LimitedTo256()
    {
        // Act / Assert
        var accepted = Read(Header + "components:\n  - id: a\n    name: A\n    copyright-file: a.txt\n    copyright-pattern: \"" + new string('a', 256) + "\"\n");
        Assert.NotNull(accepted.Components[0].CopyrightPattern);
        var diagnostics = Fail(Header + "components:\n  - id: a\n    name: A\n    copyright-file: a.txt\n    copyright-pattern: \"" + new string('a', 257) + "\"\n");
        Assert.Contains("longer than 256", Assert.Single(diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the embedded JSON Schema describes the keys that take texts from files and refuses the same
    ///     combinations as the reader: both a text and a file, a pattern without a file, a pattern with a line, a path
    ///     that is not literal, and a line below 1, while a line is accepted as a number or a plain whole number.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DecorationFileReader_Schema_TextFiles_DescribedAndExclusive()
    {
        // Arrange
        var schema = await NJsonSchema.JsonSchema.FromJsonAsync(ReadEmbeddedSchema(), TestContext.Current.CancellationToken);
        static string Document(string component) =>
            "{ \"schema\": \"sbommark-decoration/1\", \"components\": [ { \"id\": \"a\", \"name\": \"A\", " + component + " } ] }";

        // Act / Assert: valid forms, the line as a number and as a string
        Assert.Empty(schema.Validate(Document("\"license\": \"GPL-2.0-or-later\", \"license-text-file\": \"docs/COPYING.rtf\", \"copyright-file\": \"docs/COPYRIGHT.txt\", \"copyright-pattern\": \"^Copyright\"")));
        Assert.Empty(schema.Validate(Document("\"copyright-file\": \"docs/COPYRIGHT.txt\", \"copyright-line\": 3")));
        Assert.Empty(schema.Validate(Document("\"copyright-file\": \"docs/COPYRIGHT.txt\", \"copyright-line\": \"3\"")));
        Assert.Empty(schema.Validate(Document("\"copyright-file\": \"COPYRIGHT\"")));

        // Act / Assert: the negative controls fail
        Assert.NotEmpty(schema.Validate(Document("\"license-text\": \"x\", \"license-text-file\": \"a.txt\"")));
        Assert.NotEmpty(schema.Validate(Document("\"copyright\": \"x\", \"copyright-file\": \"a.txt\"")));
        Assert.NotEmpty(schema.Validate(Document("\"copyright-pattern\": \"x\"")));
        Assert.NotEmpty(schema.Validate(Document("\"copyright-line\": 2")));
        Assert.NotEmpty(schema.Validate(Document("\"copyright-file\": \"a.txt\", \"copyright-pattern\": \"x\", \"copyright-line\": 2")));
        Assert.NotEmpty(schema.Validate(Document("\"copyright-file\": \"a.txt\", \"copyright-line\": 0")));
        Assert.NotEmpty(schema.Validate(Document("\"copyright-file\": \"a.txt\", \"copyright-line\": \"two\"")));
        foreach (var path in new[] { "docs/*.txt", "../a.txt", "/a.txt", "docs\\\\a.txt", "docs/", "docs//a.txt", "docs/../docs/a.txt", "docs/./a.txt", "docs/a.txt/.", ".", "././a.txt", "" })
        {
            Assert.NotEmpty(schema.Validate(Document("\"copyright-file\": \"" + path + "\"")));
        }
    }
}
