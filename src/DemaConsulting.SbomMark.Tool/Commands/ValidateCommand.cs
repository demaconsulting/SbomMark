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

using System.Globalization;
using System.Text;
using DemaConsulting.SbomMark.Tool.Cli;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The <c>validate</c> command: validates SBOM files against the official JSON schemas of their formats, and
///     optionally against conformance profiles.
/// </summary>
/// <remarks>
///     <para>
///         A thin caller of <see cref="SbomValidator"/>: for each file it prints <c>path: valid (CycloneDX 1.6)</c>, or
///         <c>path: invalid (...)</c> followed by one indented line per finding (the schema violations, at most
///         <see cref="SbomValidator.MaxReportedViolations"/>, then a line that counts the rest). The format and the
///         version are detected from the content, and the schemas are embedded, so the command works without network
///         access. CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3 are validated; another version is invalid (SBM1004).
///     </para>
///     <para>
///         <c>--profile</c> also checks a schema-valid document against conformance profiles with
///         <see cref="SbomDocument.Check(SbomCheckOptions)"/>: a finding of warning severity or higher makes the document
///         invalid, except the upstream data-quality warnings (SBM7308, decision D69), as in <c>check</c>. A document that
///         does not conform to its schema is not checked against profiles, and the output says so.
///     </para>
///     <para>
///         The exit codes are decision D81: 0 when every file is valid (and clean for every profile), 1 when at least one
///         is invalid, and 2 for a usage error: no file, an unknown option or profile name, a file that does not exist or
///         cannot be read. Every file is read once, bounded at 16 MiB, before any result is printed, so that a file that
///         cannot be read is found first; the validation and the profile check use those bytes.
///         <see cref="Program"/> maps every expected error of this command to 2; the other commands keep
///         exit code 1. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class ValidateCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    internal const string Name = "validate";

    /// <summary>
    ///     The exit code of a usage error: no file, an unknown option or profile name, or a file that cannot be read.
    /// </summary>
    internal const int UsageExitCode = 2;

    /// <summary>
    ///     The characters that separate several profile names in one <c>--profile</c> value.
    /// </summary>
    private static readonly char[] ProfileSeparators = [';', ','];

    /// <summary>
    ///     The code of the upstream data-quality warning, which does not make a document invalid (decision D69).
    /// </summary>
    private const string UpstreamWarningCode = "SBM7308";

    /// <summary>
    ///     A minimal CycloneDX document that the profile names are tried on, so that an unknown name is a usage error
    ///     before any file is validated. The library is the only place that knows the profile names.
    /// </summary>
    private const string ProbeDocument = "{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.6\",\"version\":1}";

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context that holds the options and receives the output.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when no file is given, a profile name is not known, or a file does not exist.</exception>
    /// <exception cref="IOException">Thrown when a file cannot be read.</exception>
    public static void Run(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Read and check every option and every file before any work is done
        var files = context.Arguments;
        if (files.Count == 0)
        {
            throw new ArgumentException("validate requires at least one SBOM file (CycloneDX or SPDX JSON)");
        }

        var profiles = ParseProfiles(context.GetOptions("--profile"));
        CheckProfileNames(profiles);
        var missing = files.FirstOrDefault(file => !File.Exists(file));
        if (missing != null)
        {
            throw new ArgumentException($"SBOM file '{missing}' was not found");
        }

        // Read every file once, bounded, before any result is printed: a file that cannot be read is a usage error (an
        // IOException or UnauthorizedAccessException that Program maps to exit code 2) and is never found halfway through
        // the output. The validation and the profile check then work on these bytes, so a file that grows or changes
        // afterwards cannot be read again without the limit. A file of more than 16 MiB is null here, and is SBM8002.
        var contents = files.Select(SbomValidator.ReadFile).ToList();

        var invalid = files.Where((file, index) => !ValidateFile(context, file, contents[index], profiles)).Count();
        if (invalid > 0)
        {
            context.WriteError(string.Format(
                CultureInfo.InvariantCulture,
                "Validation failed: {0} of {1} file(s) invalid.",
                invalid,
                files.Count));
        }
    }

    /// <summary>
    ///     Validates one file, prints its result and tells whether it is valid.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="file">The file.</param>
    /// <param name="content">The content that the preflight read, or null when the file is larger than the limit.</param>
    /// <param name="profiles">The profiles to check a schema-valid document against; empty for none.</param>
    /// <returns>True when the document is valid and clean for every profile.</returns>
    private static bool ValidateFile(Context context, string file, byte[]? content, IReadOnlyList<string> profiles)
    {
        SbomValidationResult result;
        try
        {
            result = SbomValidator.ValidateContent(content, file);
        }
        catch (SchemaValidationException ex)
        {
            // An embedded schema that is missing, or an internal error: the file is not valid, and the tool is at fault
            context.WriteLine($"{file}: invalid");
            context.WriteCodedError(ex.Code, ex.Message);
            return false;
        }

        var kind = Describe(result);
        if (!result.IsValid)
        {
            WriteInvalid(context, file, kind, result, profiles.Count > 0);
            return false;
        }

        return profiles.Count == 0
            ? WriteValid(context, file, kind)
            : CheckProfiles(context, file, content!, kind, profiles);
    }

    /// <summary>
    ///     Prints the result of a document that is valid and was not checked against profiles.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="file">The file.</param>
    /// <param name="kind">The format and version, for example <c>CycloneDX 1.6</c>.</param>
    /// <returns>Always true.</returns>
    private static bool WriteValid(Context context, string file, string kind)
    {
        context.WriteLine($"{file}: valid ({kind})");
        return true;
    }

    /// <summary>
    ///     Prints the result of a document that does not conform to its schema, or that cannot be validated.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="file">The file.</param>
    /// <param name="kind">The format and version, or an empty text when the content is not a supported SBOM.</param>
    /// <param name="result">The result.</param>
    /// <param name="profilesSkipped">Whether profiles were asked for and are skipped.</param>
    private static void WriteInvalid(Context context, string file, string kind, SbomValidationResult result, bool profilesSkipped)
    {
        var header = new StringBuilder(file).Append(": invalid");
        if (kind.Length > 0)
        {
            header.Append(" (").Append(kind).Append(')');
        }

        if (result.ViolationCount > 0)
        {
            header.Append(string.Format(CultureInfo.InvariantCulture, ": {0} violation(s)", result.ViolationCount));
        }

        context.WriteLine(header.ToString());
        foreach (var finding in result.Findings)
        {
            context.WriteLine("  " + FormatFinding(finding));
        }

        var listed = result.Findings.Count(f => f.Code == "SBM8001");
        if (result.ViolationCount > listed)
        {
            context.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "  ... and {0} more violation(s) not shown",
                result.ViolationCount - listed));
        }

        if (profilesSkipped)
        {
            context.WriteLine("  The profiles were not checked: the document does not conform to its schema.");
        }
    }

    /// <summary>
    ///     Formats a finding of the validation as <c>error CODE: message</c>, then <c> (location)</c> when it has one, the
    ///     line that <see cref="Context.FormatDiagnostic"/> gives a diagnostic of the core library.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <returns>The line.</returns>
    private static string FormatFinding(ValidationFinding finding) =>
        finding.Location == null
            ? $"error {finding.Code}: {finding.Message}"
            : $"error {finding.Code}: {finding.Message} ({finding.Location})";

    /// <summary>
    ///     Checks a schema-valid document against the profiles, prints the result and tells whether it is clean.
    /// </summary>
    /// <param name="context">The context that receives the output.</param>
    /// <param name="file">The file.</param>
    /// <param name="content">The content of the file that the schema validation used (never null for a valid document).</param>
    /// <param name="kind">The format and version, for example <c>CycloneDX 1.6</c>.</param>
    /// <param name="profiles">The profiles.</param>
    /// <returns>True when no finding of warning severity or higher remains (the upstream warnings do not count).</returns>
    private static bool CheckProfiles(Context context, string file, byte[] content, string kind, IReadOnlyList<string> profiles)
    {
        IReadOnlyList<SbomDiagnostic> findings;
        try
        {
            // Load from the bytes that the schema pass validated, not from the file, which is not read again
            using var stream = new MemoryStream(content, false);
            findings = SbomDocument.Load(stream).Check(new SbomCheckOptions { Profiles = profiles });
        }
        catch (SbomException ex)
        {
            // The schema accepts the document but the readers refuse it (the parsers differ in corner cases)
            context.WriteLine($"{file}: invalid ({kind}): the profiles could not be checked");
            foreach (var diagnostic in ex.Diagnostics)
            {
                context.WriteLine("  " + Context.FormatDiagnostic(diagnostic));
            }

            return false;
        }

        var failing = findings.Count(f => f.Severity >= SbomSeverity.Warning && f.Code != UpstreamWarningCode);
        var names = string.Join(", ", profiles);
        if (failing == 0 && findings.Count == 0)
        {
            context.WriteLine($"{file}: valid ({kind}), no findings for {names}");
            return true;
        }

        context.WriteLine(failing == 0
            ? $"{file}: valid ({kind}), no findings that fail for {names}"
            : string.Format(CultureInfo.InvariantCulture, "{0}: invalid ({1}): {2} finding(s) for {3}", file, kind, failing, names));
        foreach (var finding in findings)
        {
            context.WriteLine("  " + Context.FormatDiagnostic(finding));
        }

        return failing == 0;
    }

    /// <summary>
    ///     Describes the detected format and version of a result.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>For example <c>CycloneDX 1.6</c>, or an empty text when the content was not recognized.</returns>
    private static string Describe(SbomValidationResult result)
    {
        if (result.Format == null)
        {
            return string.Empty;
        }

        var family = result.Format == SbomFormat.CycloneDx ? "CycloneDX" : "SPDX";
        return family + " " + result.FormatVersion;
    }

    /// <summary>
    ///     Parses the values of <c>--profile</c>, each of which may hold several names separated by <c>;</c> or <c>,</c>.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>
    ///     The profile names; empty when none was given. A blank value or an empty segment is kept as an empty name, so
    ///     that the check of the names rejects it instead of silently ignoring it.
    /// </returns>
    private static List<string> ParseProfiles(IReadOnlyList<string> values) =>
        values.SelectMany(value => value.Split(ProfileSeparators))
            .Select(name => name.Trim())
            .ToList();

    /// <summary>
    ///     Checks that every profile name is known, before any file is validated.
    /// </summary>
    /// <param name="profiles">The profile names.</param>
    /// <exception cref="ArgumentException">Thrown when a name is not a known profile.</exception>
    private static void CheckProfileNames(IReadOnlyList<string> profiles)
    {
        if (profiles.Count == 0)
        {
            return;
        }

        try
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(ProbeDocument), false);
            _ = SbomDocument.Load(stream).Check(new SbomCheckOptions { Profiles = profiles });
        }
        catch (SbomException ex) when (ex.Diagnostics.Any(d => d.Code == "SBM7306"))
        {
            throw new ArgumentException("--profile: " + ex.Diagnostics[0].Message, ex);
        }
    }
}
