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
///     Unit tests for the <see cref="ValidateCommand"/> class: the output and the three exit codes (0 valid, 1 invalid,
///     2 usage error) for CycloneDX and SPDX documents.
/// </summary>
[Collection("Sequential")]
public class ValidateCommandTests
{
    /// <summary>
    ///     Gets a minimal valid CycloneDX document.
    /// </summary>
    /// <param name="version">The specification version.</param>
    /// <returns>The JSON text.</returns>
    internal static string CycloneDx(string version = "1.6") =>
        "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"" + version + "\",\"version\":1,\"components\":[{\"type\":\"library\",\"name\":\"x\"}]}";

    /// <summary>
    ///     Gets a minimal valid SPDX document.
    /// </summary>
    /// <param name="version">The specification version.</param>
    /// <returns>The JSON text.</returns>
    internal static string Spdx(string version = "2.3") =>
        "{\"spdxVersion\":\"SPDX-" + version + "\",\"dataLicense\":\"CC0-1.0\",\"SPDXID\":\"SPDXRef-DOCUMENT\",\"name\":\"n\"," +
        "\"documentNamespace\":\"https://example.com/n\",\"creationInfo\":{\"created\":\"2026-01-01T00:00:00Z\",\"creators\":[\"Tool: t\"]}}";

    /// <summary>
    ///     Proves that a valid document of each supported version is valid: one line with the format and version, exit
    ///     code 0, nothing on standard error.
    /// </summary>
    /// <param name="family">The family, <c>CycloneDX</c> or <c>SPDX</c>.</param>
    /// <param name="version">The version.</param>
    [Theory]
    [InlineData("CycloneDX", "1.4")]
    [InlineData("CycloneDX", "1.5")]
    [InlineData("CycloneDX", "1.6")]
    [InlineData("CycloneDX", "1.7")]
    [InlineData("SPDX", "2.2")]
    [InlineData("SPDX", "2.3")]
    public void ValidateCommand_Run_ValidDocument_ExitsZeroWithFormatAndVersion(string family, string version)
    {
        // Arrange: a valid document of the version
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("bom.json", family == "SPDX" ? Spdx(version) : CycloneDx(version));

        // Act: validate it
        var (exitCode, output, error) = CheckCommandTests.Run("validate", file);

        // Assert: valid, exit code 0
        Assert.Equal(0, exitCode);
        Assert.Equal($"{file}: valid ({family} {version})", output.Trim());
        Assert.Equal(string.Empty, error);
    }

    /// <summary>
    ///     Proves that a CycloneDX document that breaks its schema is invalid: exit code 1, the violation with its code,
    ///     location, kind and line on standard output, and the summary on standard error.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_InvalidCycloneDx_ExitsOneWithViolation()
    {
        // Arrange: a component of an unknown type
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("bad.cdx.json", CycloneDx().Replace("\"library\"", "\"gadget\"", StringComparison.Ordinal));

        // Act: validate it
        var (exitCode, output, error) = CheckCommandTests.Run("validate", file);

        // Assert: invalid, with the violation
        Assert.Equal(1, exitCode);
        Assert.Contains($"{file}: invalid (CycloneDX 1.6): 1 violation(s)", output, StringComparison.Ordinal);
        Assert.Contains("  error SBM8001: ", output, StringComparison.Ordinal);
        Assert.Contains("#/components[0].type: NotInEnumeration (line 1)", output, StringComparison.Ordinal);
        Assert.Contains("Validation failed: 1 of 1 file(s) invalid.", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SPDX document that breaks its schema is invalid.
    /// </summary>
    /// <param name="version">The SPDX version.</param>
    [Theory]
    [InlineData("2.2")]
    [InlineData("2.3")]
    public void ValidateCommand_Run_InvalidSpdx_ExitsOneWithViolation(string version)
    {
        // Arrange: an SPDX document without its name
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("bad.spdx.json", Spdx(version).Replace("\"name\":\"n\",", string.Empty, StringComparison.Ordinal));

        // Act: validate it
        var (exitCode, output, _) = CheckCommandTests.Run("validate", file);

        // Assert: invalid SPDX with the required member named
        Assert.Equal(1, exitCode);
        Assert.Contains($"invalid (SPDX {version}): 1 violation(s)", output, StringComparison.Ordinal);
        Assert.Contains("#/name: PropertyRequired", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file that is not JSON, a JSON file that is not an SBOM and a file of an unsupported version are
    ///     invalid with the codes of the load, and that the unsupported version names the versions that are validated.
    /// </summary>
    /// <param name="content">The content of the file.</param>
    /// <param name="code">The code of the finding.</param>
    [Theory]
    [InlineData("this is not json", "SBM1002")]
    [InlineData("{\"name\":\"x\"}", "SBM1003")]
    [InlineData("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.3\"}", "SBM1004")]
    [InlineData("{\"@context\":\"https://spdx.org/rdf/3.0.1/spdx-context.jsonld\",\"@graph\":[]}", "SBM1004")]
    public void ValidateCommand_Run_NotASupportedDocument_ExitsOneWithLoadCode(string content, string code)
    {
        // Arrange: the file
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("other.json", content);

        // Act: validate it
        var (exitCode, output, _) = CheckCommandTests.Run("validate", file);

        // Assert: invalid with the code, and the supported versions for an unsupported one
        Assert.Equal(1, exitCode);
        Assert.Contains($"{file}: invalid", output, StringComparison.Ordinal);
        Assert.Contains($"error {code}: ", output, StringComparison.Ordinal);
        if (code == "SBM1004")
        {
            Assert.Contains("CycloneDX 1.4, CycloneDX 1.5, CycloneDX 1.6, CycloneDX 1.7, SPDX 2.2, SPDX 2.3", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that several files are all validated, in the order given, and that one invalid file makes the run exit
    ///     with 1 while the valid ones are still reported valid.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_SeveralFiles_ReportsEachInOrder()
    {
        // Arrange: a valid CycloneDX file, an invalid one and a valid SPDX file
        using var fixtures = new CheckFixtures();
        var first = fixtures.Write("a.cdx.json", CycloneDx());
        var second = fixtures.Write("b.cdx.json", CycloneDx().Replace("\"library\"", "\"gadget\"", StringComparison.Ordinal));
        var third = fixtures.Write("c.spdx.json", Spdx());

        // Act: validate them together
        var (exitCode, output, error) = CheckCommandTests.Run("validate", first, second, third);

        // Assert: one result per file, in order, and the summary counts the invalid file
        Assert.Equal(1, exitCode);
        var a = output.IndexOf($"{first}: valid (CycloneDX 1.6)", StringComparison.Ordinal);
        var b = output.IndexOf($"{second}: invalid", StringComparison.Ordinal);
        var c = output.IndexOf($"{third}: valid (SPDX 2.3)", StringComparison.Ordinal);
        Assert.True(a >= 0 && a < b && b < c, output);
        Assert.Contains("Validation failed: 1 of 3 file(s) invalid.", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that at most 100 violations are printed per file, followed by the number of the others.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_ManyViolations_PrintsOneHundredAndCountsTheRest()
    {
        // Arrange: 150 components of an unknown type
        using var fixtures = new CheckFixtures();
        var components = string.Join(",", Enumerable.Range(0, 150).Select(i => "{\"type\":\"gadget\",\"name\":\"c" + i + "\"}"));
        var file = fixtures.Write("many.cdx.json", "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1,\"components\":[" + components + "]}");

        // Act: validate it
        var (exitCode, output, _) = CheckCommandTests.Run("validate", file);

        // Assert: the header counts all, 100 are printed and the rest is counted
        Assert.Equal(1, exitCode);
        Assert.Contains("invalid (CycloneDX 1.6): 150 violation(s)", output, StringComparison.Ordinal);
        Assert.Equal(100, output.Split('\n').Count(line => line.Contains("error SBM8001:", StringComparison.Ordinal)));
        Assert.Contains("... and 50 more violation(s) not shown", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a profile that a document passes keeps it valid, and that a finding of warning severity makes the
    ///     document invalid with the findings listed.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_Profile_FindingsMakeTheDocumentInvalid()
    {
        // Arrange: a schema-valid document that has no supplier, version, identifier or author
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("bare.cdx.json", CycloneDx());

        // Act: validate it with a profile, and without
        var withProfile = CheckCommandTests.Run("validate", file, "--profile", "ntia-2021");
        var without = CheckCommandTests.Run("validate", file);

        // Assert: the profile findings make it invalid, and the findings are listed with their codes
        Assert.Equal(1, withProfile.ExitCode);
        Assert.Contains($"{file}: invalid (CycloneDX 1.6): 7 finding(s) for ntia-2021", withProfile.Output, StringComparison.Ordinal);
        Assert.Contains("  warning SBM7001: ", withProfile.Output, StringComparison.Ordinal);
        Assert.Contains("Validation failed: 1 of 1 file(s) invalid.", withProfile.Error, StringComparison.Ordinal);
        Assert.Equal(0, without.ExitCode);
    }

    /// <summary>
    ///     Proves that a document without a finding for any profile stays valid, with a line that names the profiles.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_ProfilesPassed_ExitsZero()
    {
        // Arrange: the good document of the check tests, which has no finding for any of the three profiles
        using var fixtures = new CheckFixtures();
        var file = fixtures.WriteGood();

        // Act: validate it against all three profiles
        var (exitCode, output, error) = CheckCommandTests.Run("validate", file, "--profile", "ntia-2021;cisa-2025;bsi-tr-03183-2");

        // Assert: valid, and the line names every profile
        Assert.Equal(0, exitCode);
        Assert.Contains(": valid (CycloneDX 1.6), no findings for ntia-2021, cisa-2025, bsi-tr-03183-2", output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, error);
    }
    /// <summary>
    ///     Proves that a document that does not conform to its schema is not checked against profiles, and that the
    ///     output says so.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_InvalidDocumentWithProfile_SkipsTheProfiles()
    {
        // Arrange: an invalid document
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("bad.cdx.json", CycloneDx().Replace("\"library\"", "\"gadget\"", StringComparison.Ordinal));

        // Act: validate it with a profile
        var (exitCode, output, _) = CheckCommandTests.Run("validate", file, "--profile", "ntia-2021");

        // Assert: invalid, and no profile finding
        Assert.Equal(1, exitCode);
        Assert.Contains("The profiles were not checked: the document does not conform to its schema.", output, StringComparison.Ordinal);
        Assert.DoesNotContain("SBM7001", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that repeated and separated profile names are all checked.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_ProfileNames_RepeatedAndSeparatedAreAllChecked()
    {
        // Arrange: a schema-valid document with findings
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("bare.cdx.json", CycloneDx());

        // Act: name two profiles in both ways
        var (_, output, _) = CheckCommandTests.Run("validate", file, "--profile", "ntia-2021", "--profile", "cisa-2025;bsi-tr-03183-2");

        // Assert: the line names the three
        Assert.Contains("for ntia-2021, cisa-2025, bsi-tr-03183-2", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a call without a file is a usage error: exit code 2 and a message.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_NoFile_ExitsTwo()
    {
        // Act: validate nothing
        var (exitCode, output, error) = CheckCommandTests.Run("validate");

        // Assert: usage error
        Assert.Equal(2, exitCode);
        Assert.Equal(string.Empty, output);
        Assert.Contains("Error: validate requires at least one SBOM file", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file that does not exist is a usage error, found before any file is validated, so that a valid
    ///     file before it is not reported.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_MissingFile_ExitsTwoBeforeAnyValidation()
    {
        // Arrange: a valid file and a file that does not exist
        using var fixtures = new CheckFixtures();
        var valid = fixtures.Write("a.cdx.json", CycloneDx());
        var missing = Path.Join(fixtures.Directory, "missing.cdx.json");

        // Act: validate both
        var (exitCode, output, error) = CheckCommandTests.Run("validate", valid, missing);

        // Assert: usage error that names the file, and nothing was validated
        Assert.Equal(2, exitCode);
        Assert.Equal(string.Empty, output);
        Assert.Contains($"Error: SBOM file '{missing}' was not found", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a folder in place of a file is a usage error, like a file that does not exist.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_Folder_ExitsTwo()
    {
        // Arrange: a folder
        using var fixtures = new CheckFixtures();

        // Act: validate it
        var (exitCode, _, error) = CheckCommandTests.Run("validate", fixtures.Directory);

        // Assert: usage error
        Assert.Equal(2, exitCode);
        Assert.Contains("was not found", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file that exists but cannot be read is a usage error found before any file is validated, so that
    ///     a valid file before it is not reported (every file is read before any result is printed).
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_UnreadableFile_ExitsTwoBeforeAnyResult()
    {
        // Arrange: a valid file, and a file that another handle holds open without sharing
        using var fixtures = new CheckFixtures();
        var valid = fixtures.Write("a.cdx.json", CycloneDx());
        var locked = fixtures.Write("b.cdx.json", CycloneDx());
        using var hold = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None);

        // Act: validate both, the valid one first
        var (exitCode, output, error) = CheckCommandTests.Run("validate", valid, locked);

        // Assert: usage error, and not even the valid file was reported
        Assert.Equal(2, exitCode);
        Assert.Equal(string.Empty, output);
        Assert.StartsWith("Error: ", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file of more than 16 MiB stays an invalid document (SBM8002, exit code 1) and not a usage
    ///     error, also when profiles are asked for, and that the profiles are then not checked.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_FileLargerThanLimitWithProfile_IsInvalidSbm8002()
    {
        // Arrange: a file of 16 MiB and one byte
        using var fixtures = new CheckFixtures();
        var bytes = new byte[(16 * 1024 * 1024) + 1];
        System.Array.Fill(bytes, (byte)' ');
        var file = Path.Join(fixtures.Directory, "huge.cdx.json");
        File.WriteAllBytes(file, bytes);

        // Act: validate it with a profile
        var (exitCode, output, _) = CheckCommandTests.Run("validate", file, "--profile", "ntia-2021");

        // Assert: invalid with SBM8002, the profiles skipped
        Assert.Equal(1, exitCode);
        Assert.Contains("SBM8002", output, StringComparison.Ordinal);
        Assert.Contains("The profiles were not checked", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an unknown profile name is a usage error, found before any file is read, so that it is reported
    ///     even when the file does not exist.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_UnknownProfile_ExitsTwoBeforeReadingFiles()
    {
        // Act: name an unknown profile and a file that does not exist
        var (exitCode, output, error) = CheckCommandTests.Run("validate", "missing.cdx.json", "--profile", "no-such-profile");

        // Assert: the profile is the error, and the known profiles are named
        Assert.Equal(2, exitCode);
        Assert.Equal(string.Empty, output);
        Assert.Contains("Error: --profile: ", error, StringComparison.Ordinal);
        Assert.Contains("no-such-profile", error, StringComparison.Ordinal);
        Assert.Contains("ntia-2021", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a blank profile name is refused as an unknown profile, not ignored.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_BlankProfile_ExitsTwo()
    {
        // Act: name a blank profile
        var (exitCode, _, error) = CheckCommandTests.Run("validate", "missing.cdx.json", "--profile", " ");

        // Assert: usage error
        Assert.Equal(2, exitCode);
        Assert.Contains("Error: --profile: ", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an option that the command does not have is a usage error, and that options of other commands are
    ///     not accepted.
    /// </summary>
    /// <param name="option">The option.</param>
    [Theory]
    [InlineData("--unknown")]
    [InlineData("--fail-on")]
    [InlineData("--policy")]
    [InlineData("--output")]
    public void ValidateCommand_Run_OptionOfAnotherCommand_ExitsTwo(string option)
    {
        // Arrange: a valid file
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("a.cdx.json", CycloneDx());

        // Act: give the option
        var (exitCode, output, error) = CheckCommandTests.Run("validate", file, option, "value");

        // Assert: usage error, and nothing was validated
        Assert.Equal(2, exitCode);
        Assert.Equal(string.Empty, output);
        Assert.Contains($"Error: Unsupported argument '{option}'", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>--silent</c> hides the results but the exit code still tells the outcome.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_Silent_HidesOutputKeepsExitCode()
    {
        // Arrange: an invalid file
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("bad.cdx.json", CycloneDx().Replace("\"library\"", "\"gadget\"", StringComparison.Ordinal));

        // Act: validate it silently
        var (exitCode, output, error) = CheckCommandTests.Run("validate", file, "--silent");

        // Assert: exit code 1 and no output
        Assert.Equal(1, exitCode);
        Assert.Equal(string.Empty, output);
        Assert.Equal(string.Empty, error);
    }

    /// <summary>
    ///     Proves that the results go to the log file as well when one is given.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_Log_WritesTheResults()
    {
        // Arrange: a valid file and a log file
        using var fixtures = new CheckFixtures();
        var file = fixtures.Write("a.cdx.json", CycloneDx());
        var log = Path.Join(fixtures.Directory, "validate.log");

        // Act: validate with a log
        var (exitCode, _, _) = CheckCommandTests.Run("validate", file, "--log", log);

        // Assert: the log has the result
        Assert.Equal(0, exitCode);
        Assert.Contains("valid (CycloneDX 1.6)", File.ReadAllText(log, Encoding.UTF8), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the decision between valid and invalid does not depend on the name of the file: a CycloneDX
    ///     document in a file with an SPDX name and no extension is detected from its content.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_MisnamedFile_DetectedFromContent()
    {
        // Arrange: a CycloneDX document saved under an SPDX name, and an SPDX document without an extension
        using var fixtures = new CheckFixtures();
        var cdx = fixtures.Write("looks-like.spdx.json", CycloneDx("1.5"));
        var spdx = fixtures.Write("no-extension", Spdx("2.2"));

        // Act: validate both
        var (exitCode, output, _) = CheckCommandTests.Run("validate", cdx, spdx);

        // Assert: both are valid, in their own format
        Assert.Equal(0, exitCode);
        Assert.Contains($"{cdx}: valid (CycloneDX 1.5)", output, StringComparison.Ordinal);
        Assert.Contains($"{spdx}: valid (SPDX 2.2)", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the documents that the tool writes validate: the good document of the check tests conforms to
    ///     its schema, so the fixture is a realistic positive case for the profile tests.
    /// </summary>
    [Fact]
    public void ValidateCommand_Run_WrittenGoodDocument_IsValid()
    {
        // Arrange: the good document that the check tests write
        using var fixtures = new CheckFixtures();
        var file = fixtures.WriteGood();

        // Act: validate it
        var (exitCode, output, _) = CheckCommandTests.Run("validate", file);

        // Assert: valid
        Assert.Equal(0, exitCode);
        Assert.Contains("valid (CycloneDX", output, StringComparison.Ordinal);
    }
}
