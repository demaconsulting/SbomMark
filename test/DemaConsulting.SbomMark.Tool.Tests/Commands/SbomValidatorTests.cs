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
using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="SbomValidator"/> class and the <see cref="SbomValidationResult"/> that it returns.
/// </summary>
public class SbomValidatorTests
{
    /// <summary>
    ///     Gets the path of a test fixture (the fixtures are linked from the core library tests).
    /// </summary>
    /// <param name="parts">The path parts below the Fixtures folder.</param>
    /// <returns>The path.</returns>
    internal static string Fixture(params string[] parts) =>
        Path.Join([AppContext.BaseDirectory, "Fixtures", .. parts]);

    /// <summary>
    ///     Gets a minimal valid document of a format version as bytes.
    /// </summary>
    /// <param name="family">The format family name.</param>
    /// <param name="version">The version.</param>
    /// <returns>The UTF-8 bytes.</returns>
    private static byte[] Bytes(string family, string version) =>
        Encoding.UTF8.GetBytes(SchemaValidatorTests.MinimalDocument(family, version));

    /// <summary>
    ///     Validates bytes through the stream overload.
    /// </summary>
    /// <param name="bytes">The content.</param>
    /// <returns>The result.</returns>
    private static SbomValidationResult ValidateBytes(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return SbomValidator.Validate(stream);
    }

    /// <summary>
    ///     Proves that a valid document of every supported version is valid and reports its format and version.
    /// </summary>
    /// <param name="family">The format family name.</param>
    /// <param name="version">The version.</param>
    [Theory]
    [InlineData("CycloneDX", "1.4")]
    [InlineData("CycloneDX", "1.5")]
    [InlineData("CycloneDX", "1.6")]
    [InlineData("CycloneDX", "1.7")]
    [InlineData("SPDX", "2.2")]
    [InlineData("SPDX", "2.3")]
    public void SbomValidator_Validate_ValidDocument_IsValidWithFormatAndVersion(string family, string version)
    {
        // Act: validate the document as a stream
        var result = ValidateBytes(Bytes(family, version));

        // Assert: valid, with no findings, and the detected format and version
        Assert.True(result.IsValid);
        Assert.Empty(result.Findings);
        Assert.Equal(0, result.ViolationCount);
        Assert.Equal(family == "SPDX" ? SbomFormat.Spdx : SbomFormat.CycloneDx, result.Format);
        Assert.Equal(version, result.FormatVersion);
    }

    /// <summary>
    ///     Proves that a file validates like a stream, and that a byte order mark is accepted.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_File_SameAsStream()
    {
        // Arrange: a valid CycloneDX 1.6 file with a byte order mark
        var directory = Directory.CreateTempSubdirectory("sbommark-validate-");
        try
        {
            var path = Path.Join(directory.FullName, "bom.cdx.json");
            File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, .. Bytes("CycloneDX", "1.6")]);

            // Act: validate the file
            var result = SbomValidator.Validate(path);

            // Assert: valid CycloneDX 1.6
            Assert.True(result.IsValid);
            Assert.Equal("1.6", result.FormatVersion);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>
    ///     Proves that a schema violation makes the document invalid, with one SBM8001 error per violation that names
    ///     the location, the kind and the line, and the detected format.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_SchemaViolation_Sbm8001WithLocationKindAndLine()
    {
        // Arrange: a CycloneDX 1.6 document with a component of an unknown type
        var bytes = Encoding.UTF8.GetBytes(SchemaValidatorTests.MinimalDocument("CycloneDX", "1.6").Replace("\"library\"", "\"gadget\"", StringComparison.Ordinal));

        // Act: validate it
        var result = ValidateBytes(bytes);

        // Assert: invalid, the violation is an SBM8001 error with the location and the kind
        Assert.False(result.IsValid);
        Assert.Equal(SbomFormat.CycloneDx, result.Format);
        Assert.Equal("1.6", result.FormatVersion);
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SBM8001", finding.Code);
        Assert.StartsWith("The document violates its JSON schema: ", finding.Message, StringComparison.Ordinal);
        Assert.Contains("#/components[0].type", finding.Message, StringComparison.Ordinal);
        Assert.Contains("NotInEnumeration", finding.Message, StringComparison.Ordinal);
        Assert.Contains("line 1", finding.Message, StringComparison.Ordinal);
        Assert.Equal(1, result.ViolationCount);
    }

    /// <summary>
    ///     Proves that an SPDX document that breaks its schema is invalid, for both supported versions.
    /// </summary>
    /// <param name="version">The SPDX version.</param>
    [Theory]
    [InlineData("2.2")]
    [InlineData("2.3")]
    public void SbomValidator_Validate_SpdxViolation_Sbm8001(string version)
    {
        // Arrange: an SPDX document without its name and with a creator that is not a string
        var text = SchemaValidatorTests.MinimalDocument("SPDX", version).Replace("\"name\":\"n\",", string.Empty, StringComparison.Ordinal).Replace("\"Tool: t\"", "5", StringComparison.Ordinal);

        // Act: validate it
        var result = ValidateBytes(Encoding.UTF8.GetBytes(text));

        // Assert: invalid SPDX, with the required member and the creator among the violations
        Assert.False(result.IsValid);
        Assert.Equal(SbomFormat.Spdx, result.Format);
        Assert.All(result.Findings, f => Assert.Equal("SBM8001", f.Code));
        Assert.Contains(result.Findings, f => f.Message.Contains("#/name", StringComparison.Ordinal));
        Assert.Contains(result.Findings, f => f.Message.Contains("#/creationInfo.creators", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that at most <see cref="SbomValidator.MaxReportedViolations"/> violations are listed while the count
    ///     is the total.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_ManyViolations_ListIsCappedAndCountIsTotal()
    {
        // Arrange: a CycloneDX document with 150 components of an unknown type
        var components = string.Join(",", Enumerable.Range(0, 150).Select(i => "{\"type\":\"gadget\",\"name\":\"x" + i + "\"}"));
        var text = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"components\":[" + components + "]}";

        // Act: validate it
        var result = ValidateBytes(Encoding.UTF8.GetBytes(text));

        // Assert: 100 are listed and the total is 150
        Assert.Equal(SbomValidator.MaxReportedViolations, result.Findings.Count);
        Assert.Equal(150, result.ViolationCount);
        Assert.False(result.IsValid);
    }

    /// <summary>
    ///     Proves that a document of an unsupported format or version is invalid with SBM1004, which names the versions
    ///     that are validated.
    /// </summary>
    /// <param name="text">The JSON text.</param>
    /// <param name="detected">The format and version that the message names.</param>
    [Theory]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.3\"}", "CycloneDX 1.3")]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.8\"}", "CycloneDX 1.8")]
    [InlineData("{\"@context\":\"https://spdx.org/rdf/3.0.1/spdx-context.jsonld\",\"@graph\":[]}", "SPDX 3.0.1")]
    [InlineData("{\"spdxVersion\":\"SPDX-2.1\"}", "SPDX 2.1")]
    public void SbomValidator_Validate_UnsupportedVersion_Sbm1004NamesTheValidatedVersions(string text, string detected)
    {
        // Act: validate it
        var result = ValidateBytes(Encoding.UTF8.GetBytes(text));

        // Assert: invalid, SBM1004 names the detected version and the versions that have a schema
        Assert.False(result.IsValid);
        Assert.Null(result.Format);
        Assert.Null(result.FormatVersion);
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SBM1004", finding.Code);
        Assert.Contains(detected, finding.Message, StringComparison.Ordinal);
        foreach (var version in SbomValidator.SchemaVersions)
        {
            Assert.Contains(version, finding.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that content that is not JSON is SBM1002, and JSON that is not an SBOM is SBM1003.
    /// </summary>
    /// <param name="text">The content.</param>
    /// <param name="code">The code of the finding.</param>
    [Theory]
    [InlineData("this is not json", "SBM1002")]
    [InlineData("", "SBM1002")]
    [InlineData("{\"bomFormat\":", "SBM1002")]
    [InlineData("[1,2,3]", "SBM1003")]
    [InlineData("{\"name\":\"x\"}", "SBM1003")]
    public void SbomValidator_Validate_NotASupportedDocument_ReturnsTheLoadCode(string text, string code)
    {
        // Act: validate it
        var result = ValidateBytes(Encoding.UTF8.GetBytes(text));

        // Assert: invalid with the code that SbomDocument.Load throws for it
        Assert.False(result.IsValid);
        Assert.Null(result.Format);
        Assert.Equal(code, Assert.Single(result.Findings).Code);
        Assert.Equal(0, result.ViolationCount);
    }

    /// <summary>
    ///     Proves that a document larger than 16 MiB is SBM8002 without being parsed.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_LargerThanLimit_Sbm8002()
    {
        // Arrange: 16 MiB and one byte of blanks
        var bytes = new byte[(16 * 1024 * 1024) + 1];
        System.Array.Fill(bytes, (byte)' ');

        // Act: validate it
        var result = ValidateBytes(bytes);

        // Assert: invalid, SBM8002 names the limit
        Assert.False(result.IsValid);
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SBM8002", finding.Code);
        Assert.Contains("16 MiB", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document that is exactly 16 MiB is still read.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_ExactlyTheLimit_IsRead()
    {
        // Arrange: a valid document padded with blanks to exactly 16 MiB
        var document = Bytes("CycloneDX", "1.6");
        var bytes = new byte[16 * 1024 * 1024];
        System.Array.Fill(bytes, (byte)' ');
        document.CopyTo(bytes, 0);

        // Act: validate it
        var result = ValidateBytes(bytes);

        // Assert: valid
        Assert.True(result.IsValid);
    }

    /// <summary>
    ///     Proves that a document nested too deeply for the parsers is invalid and never crashes the validation.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_TooDeeplyNested_IsInvalid()
    {
        // Arrange: a CycloneDX document with an array nested 200 levels deep
        var text = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"x\":" + new string('[', 200) + new string(']', 200) + "}";

        // Act: validate it
        var result = ValidateBytes(Encoding.UTF8.GetBytes(text));

        // Assert: invalid with a code of the document, not an exception
        Assert.False(result.IsValid);
        Assert.Contains(Assert.Single(result.Findings).Code, new[] { "SBM1002", "SBM8002" });
    }

    /// <summary>
    ///     Proves that a file that does not exist is a <see cref="FileNotFoundException"/> (a usage error of the
    ///     command), and that a folder counts as missing.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_MissingFile_ThrowsFileNotFound()
    {
        // Act and assert: a missing file and a folder
        var missing = Path.Join(Path.GetTempPath(), "sbommark-missing-" + Guid.NewGuid().ToString("N") + ".json");
        var exception = Assert.Throws<FileNotFoundException>(() => SbomValidator.Validate(missing));
        Assert.Throws<FileNotFoundException>(() => SbomValidator.Validate(Path.GetTempPath()));
        Assert.Contains(missing, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <see cref="SbomValidator.ReadFile"/> enforces the 16 MiB limit on the bytes that it reads: a file of
    ///     exactly the limit is returned, a file of one byte more is null (SBM8002 when it is validated), and a file
    ///     that is locked is an <see cref="IOException"/>, never a result.
    /// </summary>
    [Fact]
    public void SbomValidator_ReadFile_BoundsTheBytesAndReportsReadFailures()
    {
        // Arrange: files of exactly the limit and one byte more, and a locked file
        const int limit = 16 * 1024 * 1024;
        var directory = Directory.CreateTempSubdirectory("sbommark-readfile-");
        try
        {
            var atLimit = Path.Join(directory.FullName, "at-limit.json");
            var overLimit = Path.Join(directory.FullName, "over-limit.json");
            var locked = Path.Join(directory.FullName, "locked.json");
            File.WriteAllBytes(atLimit, new byte[limit]);
            File.WriteAllBytes(overLimit, new byte[limit + 1]);
            File.WriteAllBytes(locked, Bytes("CycloneDX", "1.6"));

            // Act and assert: the bound, the result of validating the null content, and the read failure
            Assert.Equal(limit, SbomValidator.ReadFile(atLimit)!.Length);
            Assert.Null(SbomValidator.ReadFile(overLimit));
            var tooLarge = SbomValidator.ValidateContent(SbomValidator.ReadFile(overLimit), overLimit);
            Assert.Equal("SBM8002", Assert.Single(tooLarge.Findings).Code);
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.ThrowsAny<IOException>(() => SbomValidator.ReadFile(locked));
            }
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>
    ///     Proves that a null argument is refused.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_NullArguments_Throw()
    {
        // Act and assert: null path and null stream
        Assert.Throws<ArgumentNullException>(() => SbomValidator.Validate((string)null!));
        Assert.Throws<ArgumentNullException>(() => SbomValidator.Validate((Stream)null!));
    }

    /// <summary>
    ///     Proves that the list of schema versions names the six formats and equals the list of the schema unit.
    /// </summary>
    [Fact]
    public void SbomValidator_SchemaVersions_NamesTheSixVersions()
    {
        // Assert: the six versions that SbomMark reads
        Assert.Equal(
            ["CycloneDX 1.4", "CycloneDX 1.5", "CycloneDX 1.6", "CycloneDX 1.7", "SPDX 2.2", "SPDX 2.3"],
            SbomValidator.SchemaVersions);
        Assert.Equal(SchemaValidator.Versions, SbomValidator.SchemaVersions);
    }

    /// <summary>
    ///     Proves that the foreign documents of the fixtures that conform to their own version validate: SbomMark's own
    ///     re-saved documents are not the only ones that the schemas accept.
    /// </summary>
    /// <param name="name">The fixture file name.</param>
    /// <param name="version">The version that the validation must detect.</param>
    [Theory]
    [InlineData("dotnet-cyclonedx-16.cdx.json", "1.6")]
    [InlineData("signed-cyclonedx-16.cdx.json", "1.6")]
    [InlineData("spdx-annotated-23.spdx.json", "2.3")]
    public void SbomValidator_Validate_ConformingForeignFixture_IsValid(string name, string version)
    {
        // Act: validate the file
        var result = SbomValidator.Validate(Fixture("Foreign", name));

        // Assert: the version is the declared one and the official schema accepts the document
        Assert.Equal(version, result.FormatVersion);
        Assert.True(result.IsValid, string.Join("; ", result.Findings.Select(f => f.Message)));
    }

    /// <summary>
    ///     Proves that the foreign documents of the fixtures that do not conform to their own version are invalid and
    ///     name the member that breaks the schema. The violations were cross-checked with a second engine (Python
    ///     jsonschema 4.26.0, the validator that <c>build.ps1 -Validators</c> uses), which finds the same members.
    /// </summary>
    /// <param name="name">The fixture file name.</param>
    /// <param name="version">The version that the validation must detect.</param>
    /// <param name="location">A location that a violation names.</param>
    [Theory]
    [InlineData("hand-made-14.cdx.json", "1.4", "#/metadata.component.licenses[0].license.id")]
    [InlineData("hand-made-15.cdx.json", "1.5", "#/metadata.tools")]
    [InlineData("dotnet-cyclonedx-17.cdx.json", "1.7", "#/components[0]")]
    [InlineData("microsoft-reqstream.spdx.json", "2.2", "#/packages[0].externalRefs[0].referenceCategory")]
    [InlineData("spdxtool-pandoc.spdx.json", "2.2", "#/packages[0].externalRefs[0].referenceCategory")]
    public void SbomValidator_Validate_NonConformingForeignFixture_NamesTheMember(string name, string version, string location)
    {
        // Act: validate the file
        var result = SbomValidator.Validate(Fixture("Foreign", name));

        // Assert: invalid, with the declared version and the location among the violations
        Assert.False(result.IsValid);
        Assert.Equal(version, result.FormatVersion);
        Assert.All(result.Findings, f => Assert.Equal("SBM8001", f.Code));
        Assert.Contains(result.Findings, f => f.Message.Contains(location + ":", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the unsupported fixtures are reported with the codes of the load.
    /// </summary>
    /// <param name="name">The fixture file name.</param>
    /// <param name="code">The expected code.</param>
    [Theory]
    [InlineData("cyclonedx-13.cdx.json", "SBM1004")]
    [InlineData("cyclonedx-18.cdx.json", "SBM1004")]
    [InlineData("spdx-30.spdx.json", "SBM1004")]
    [InlineData("not-json.txt", "SBM1002")]
    [InlineData("plain.json", "SBM1003")]
    public void SbomValidator_Validate_UnsupportedFixture_ReturnsTheLoadCode(string name, string code)
    {
        // Act: validate the file
        var result = SbomValidator.Validate(Fixture("Unsupported", name));

        // Assert: invalid with the code, and the file as the location
        Assert.False(result.IsValid);
        var finding = Assert.Single(result.Findings);
        Assert.Equal(code, finding.Code);
        Assert.Equal(code == "SBM1004", finding.Location != null);
    }

    /// <summary>
    ///     Proves that everything the core library writes validates against the official schemas, whatever the input:
    ///     every foreign fixture and the golden document, loaded and saved again in both formats (CycloneDX 1.6 and
    ///     SPDX 2.3), is valid, and a tampered copy of a written document of each format is reported with SBM8001. The
    ///     fixtures are loaded and saved through the public API only.
    /// </summary>
    [Fact]
    public void SbomValidator_Validate_SavedDocuments_ValidAndTamperedInvalid()
    {
        // Arrange: the documents of the fixtures that the core library loads
        var paths = new[] { "Foreign", "Golden" }
            .SelectMany(folder => Directory.EnumerateFiles(Fixture(folder), "*.json"))
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.NotEmpty(paths);

        foreach (var path in paths)
        {
            var document = SbomDocument.Load(path);
            foreach (var (format, version) in new[] { (SbomFormat.CycloneDx, "1.6"), (SbomFormat.Spdx, "2.3") })
            {
                // Act: write the document and validate the bytes
                using var buffer = new MemoryStream();
                document.Save(buffer, format);
                buffer.Position = 0;
                var result = SbomValidator.Validate(buffer);

                // Assert: valid, in the version that the library writes
                Assert.True(result.IsValid, $"{Path.GetFileName(path)} {format}: {string.Join("; ", result.Findings.Select(f => f.Message))}");
                Assert.Equal(format, result.Format);
                Assert.Equal(version, result.FormatVersion);
            }
        }

        // Act and assert: a tampered CycloneDX and a tampered SPDX document are reported with a schema violation
        var golden = SbomDocument.Load(Fixture("Foreign", "dotnet-cyclonedx-16.cdx.json"));
        foreach (var (format, original, tampered) in new[]
                 {
                     (SbomFormat.CycloneDx, "\"type\": \"library\"", "\"type\": \"gadget\""),
                     (SbomFormat.Spdx, "\"dataLicense\": \"CC0-1.0\"", "\"dataLicense\": 5"),
                 })
        {
            using var buffer = new MemoryStream();
            golden.Save(buffer, format);
            var text = Encoding.UTF8.GetString(buffer.ToArray());
            Assert.Contains(original, text, StringComparison.Ordinal);
            var result = ValidateBytes(Encoding.UTF8.GetBytes(text.Replace(original, tampered, StringComparison.Ordinal)));
            Assert.False(result.IsValid);
            Assert.Contains(result.Findings, f => f.Code == "SBM8001");
        }
    }

    /// <summary>
    ///     Proves that a <see cref="SchemaValidationException"/> builds its message from the title of its code, and
    ///     refuses a code that is not one of the validation.
    /// </summary>
    [Fact]
    public void SchemaValidationException_Describe_TitleAndDetail()
    {
        // Act: a message with and without a detail, and an exception
        var withDetail = SchemaValidationException.Describe("SBM8003", "CycloneDX 1.3");
        var withoutDetail = SchemaValidationException.Describe("SBM8004", null);
        var exception = new SchemaValidationException("SBM9001", "boom", new InvalidOperationException("boom"));

        // Assert: title, colon and detail, or title and period; the code and the cause are kept
        Assert.Equal("No JSON schema is embedded for the format or version: CycloneDX 1.3", withDetail);
        Assert.Equal("An embedded JSON schema resource is missing.", withoutDetail);
        Assert.Equal("SBM9001", exception.Code);
        Assert.Equal("An internal error occurred: boom", exception.Message);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Throws<ArgumentException>(() => SchemaValidationException.Describe("SBM0000", null));
    }
}
