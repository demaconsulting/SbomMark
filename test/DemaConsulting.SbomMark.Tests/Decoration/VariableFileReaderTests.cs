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
using DemaConsulting.SbomMark.Tests.Generation;

namespace DemaConsulting.SbomMark.Tests.Decoration;

/// <summary>
///     Tests of <see cref="SbomDecoration.LoadVariables"/> (the <c>VariableFileReader</c> class, decision D37): a flat
///     JSON object and a VersionMark capture.
/// </summary>
public class VariableFileReaderTests
{
    /// <summary>
    ///     Writes a file.
    /// </summary>
    /// <param name="fixture">The fixture whose folder holds the file.</param>
    /// <param name="text">The content.</param>
    /// <returns>The path.</returns>
    private static string Write(PackageFixture fixture, string text)
    {
        var path = Path.Join(fixture.Root, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>
    ///     Proves that a flat object of names to strings is read.
    /// </summary>
    [Fact]
    public void VariableFileReader_FlatObject_ReadsStrings()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var variables = SbomDecoration.LoadVariables(Write(fixture, "{ \"arm\": \"9.60.2\", \"nuget.exe\": \"7.3.1\", \"msvc_toolset\": \"14.44\", \"wix-sdk\": \"6.0.1\" }"));

        // Assert
        Assert.Equal(4, variables.Count);
        Assert.Equal("9.60.2", variables["arm"]);
        Assert.Equal("7.3.1", variables["nuget.exe"]);
        Assert.Equal("14.44", variables["msvc_toolset"]);
        Assert.Equal("6.0.1", variables["wix-sdk"]);
    }

    /// <summary>
    ///     Proves that a VersionMark capture is read through its <c>Versions</c> map and that the job id is ignored.
    /// </summary>
    [Fact]
    public void VariableFileReader_VersionMarkCapture_ReadsVersionsMap()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var variables = SbomDecoration.LoadVariables(Write(fixture, """
            {
              "JobId": "build-windows",
              "Versions": { "arm": "9.60.2.399", "nuget": "7.3.1.1", "msbuild": "17.14.8" }
            }
            """));

        // Assert
        Assert.Equal(["arm", "msbuild", "nuget"], variables.Keys.ToList());
        Assert.Equal("9.60.2.399", variables["arm"]);
        Assert.DoesNotContain("JobId", variables.Keys);
    }

    /// <summary>
    ///     Proves that a capture that starts with a UTF-8 byte order mark is read like the same capture without it:
    ///     VersionMark 2.1.1 writes its capture with the mark, and the mark is not part of the JSON (issue 96).
    /// </summary>
    [Fact]
    public void VariableFileReader_CaptureWithByteOrderMark_ReadsVersionsMap()
    {
        // Arrange: the capture as VersionMark writes it (indented, with the mark), and the same capture without the mark
        using var fixture = new PackageFixture();
        const string capture = "{\n  \"JobId\": \"build-windows\",\n  \"Versions\": {\n    \"doxygen\": \"1.14.0\",\n    \"dotnet\": \"10.0.100\"\n  }\n}\n";
        var withMark = Path.Join(fixture.Root, "with-mark.json");
        File.WriteAllBytes(withMark, [.. new UTF8Encoding(true).GetPreamble(), .. Encoding.UTF8.GetBytes(capture)]);

        // Act
        var variables = SbomDecoration.LoadVariables(withMark);

        // Assert: the same variables as without the mark, and no character of the mark in a name
        Assert.Equal(SbomDecoration.LoadVariables(Write(fixture, capture)), variables);
        Assert.Equal(["dotnet", "doxygen"], variables.Keys.ToList());
        Assert.Equal("1.14.0", variables["doxygen"]);
        Assert.DoesNotContain("JobId", variables.Keys);
    }

    /// <summary>
    ///     Proves that a flat object that starts with a UTF-8 byte order mark is read, that only one mark is skipped,
    ///     and that a mark alone is not JSON.
    /// </summary>
    [Fact]
    public void VariableFileReader_FlatObjectWithByteOrderMark_ReadsStringsAndSkipsOneMark()
    {
        // Arrange: a flat object with the mark, the same with two marks, and a file that holds only the mark
        using var fixture = new PackageFixture();
        byte[] mark = [0xEF, 0xBB, 0xBF];
        var flat = Path.Join(fixture.Root, "flat.json");
        var twice = Path.Join(fixture.Root, "twice.json");
        var only = Path.Join(fixture.Root, "only.json");
        File.WriteAllBytes(flat, [.. mark, .. "{ \"arm\": \"9.60.2\" }"u8.ToArray()]);
        File.WriteAllBytes(twice, [.. mark, .. mark, .. "{ \"arm\": \"9.60.2\" }"u8.ToArray()]);
        File.WriteAllBytes(only, mark);

        // Act
        var variables = SbomDecoration.LoadVariables(flat);
        var twiceError = Assert.Throws<SbomException>(() => SbomDecoration.LoadVariables(twice));
        var onlyError = Assert.Throws<SbomException>(() => SbomDecoration.LoadVariables(only));

        // Assert: one mark is skipped, and what remains must still be JSON
        Assert.Equal("9.60.2", Assert.Single(variables).Value);
        Assert.Equal("SBM4010", Assert.Single(twiceError.Diagnostics).Code);
        Assert.Equal("SBM4010", Assert.Single(onlyError.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that a flat map may have a variable named <c>Versions</c> when its value is a string.
    /// </summary>
    [Fact]
    public void VariableFileReader_VersionsAsString_IsAFlatVariable()
    {
        // Arrange
        using var fixture = new PackageFixture();

        // Act
        var variables = SbomDecoration.LoadVariables(Write(fixture, "{ \"Versions\": \"1.0\" }"));

        // Assert
        Assert.Equal("1.0", variables["Versions"]);
    }

    /// <summary>
    ///     Proves the errors, each with SBM4010 and a message that says what is wrong.
    /// </summary>
    /// <param name="content">The file content.</param>
    /// <param name="fragment">A fragment of the message.</param>
    [Theory]
    [InlineData("[ \"a\" ]", "the top level must be an object")]
    [InlineData("{ \"a\": ", "not valid JSON")]
    [InlineData("{ \"bad name\": \"1\" }", "is not a valid variable name")]
    [InlineData("{ \"a\": 1 }", "the value of 'a' must be a string")]
    [InlineData("{ \"Versions\": { \"a\": 1 } }", "must be a string (a version)")]
    [InlineData("{ \"Versions\": { \"a\": \"1\", \"a\": \"2\" } }", "appears twice")]
    public void VariableFileReader_Invalid_IsSbm4010(string content, string fragment)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Write(fixture, content);

        // Act
        var ex = Assert.Throws<SbomException>(() => SbomDecoration.LoadVariables(path));

        // Assert
        var diagnostic = Assert.Single(ex.Diagnostics);
        Assert.Equal("SBM4010", diagnostic.Code);
        Assert.Contains(fragment, diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a missing file and a file that is too large are SBM4010, and that a null path is refused.
    /// </summary>
    [Fact]
    public void VariableFileReader_MissingOrTooLarge_IsSbm4010()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var large = Path.Join(fixture.Root, "large.json");
        using (var stream = File.Create(large))
        {
            stream.SetLength(DemaConsulting.SbomMark.Decoration.VariableFileReader.MaxBytes + 1);
        }

        // Act
        var missing = Assert.Throws<SbomException>(() => SbomDecoration.LoadVariables(Path.Join(fixture.Root, "none.json")));
        var tooLarge = Assert.Throws<SbomException>(() => SbomDecoration.LoadVariables(large));

        // Assert
        Assert.Contains("the file was not found", Assert.Single(missing.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("larger than 1024 KiB", Assert.Single(tooLarge.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => SbomDecoration.LoadVariables(null!));
    }

    /// <summary>
    ///     Proves that the variables of a file are the values that a decoration receives.
    /// </summary>
    [Fact]
    public void VariableFileReader_Variables_SubstituteIntoDecoration()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var variables = SbomDecoration.LoadVariables(Write(fixture, "{ \"Versions\": { \"arm\": \"9.60.2\" } }"));

        // Act
        var decoration = SbomDecoration.Parse(
            "schema: sbommark-decoration/1\ncomponents:\n  - id: arm\n    name: Example ARM Compiler\n    version: ${arm}\n",
            "toolchain.yaml",
            variables);

        // Assert
        Assert.Equal("9.60.2", Assert.Single(decoration.Data.Components).Version);
    }

    /// <summary>
    ///     Proves that the limit is on the bytes that are read: a file of exactly the limit is read, and one byte more is
    ///     refused.
    /// </summary>
    [Fact]
    public void VariableFileReader_FileAtTheLimit_ReadAndOneByteMoreRefused()
    {
        // Arrange: valid JSON padded with blanks
        using var fixture = new PackageFixture();
        const string json = "{ \"a\": \"1\" }";
        var limit = (int)DemaConsulting.SbomMark.Decoration.VariableFileReader.MaxBytes;
        var exact = Write(fixture, json + new string(' ', limit - json.Length));
        var over = Write(fixture, json + new string(' ', limit - json.Length + 1));

        // Act
        var variables = SbomDecoration.LoadVariables(exact);
        var ex = Assert.Throws<SbomException>(() => SbomDecoration.LoadVariables(over));

        // Assert
        Assert.Equal("1", variables["a"]);
        Assert.Contains("larger than 1024 KiB", Assert.Single(ex.Diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a name or a value whose escapes hold a surrogate without its pair, which is not text, is SBM4010
    ///     and does not escape as another exception.
    /// </summary>
    /// <param name="content">The file content.</param>
    [Theory]
    [InlineData("{ \"a\\uD800\": \"1\" }")]
    [InlineData("{ \"a\": \"\\uDFFF\" }")]
    [InlineData("{ \"Versions\": { \"a\": \"1\\uD800\" } }")]
    [InlineData("{ \"x\\uD800\": 1, \"Versions\": { \"a\": \"1\" } }")]
    public void VariableFileReader_UnpairedSurrogate_IsSbm4010(string content)
    {
        // Arrange
        using var fixture = new PackageFixture();
        var path = Write(fixture, content);

        // Act
        var ex = Assert.Throws<SbomException>(() => SbomDecoration.LoadVariables(path));

        // Assert
        var diagnostic = Assert.Single(ex.Diagnostics);
        Assert.Equal("SBM4010", diagnostic.Code);
        Assert.Contains("not valid text", diagnostic.Message, StringComparison.Ordinal);
    }
}
