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
using DemaConsulting.SbomMark.Reporting;
using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.Utilities;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The <c>check</c> command: checks an SBOM against conformance profiles and a license policy.
/// </summary>
/// <remarks>
///     <para>
///         A thin caller of <see cref="SbomDocument.CheckDetailed(SbomCheckOptions)"/>: it loads the SBOM (a file, or the
///         SBOM embedded in a <c>.nupkg</c>), builds the options from the <see cref="Context"/>, prints one line per
///         finding and optionally writes a Markdown report. Without <c>--profile</c> and <c>--policy</c> it checks
///         the <c>bsi-tr-03183-2</c> profile. The component rules examine the components that ship only, and an
///         SBM7307 information reports the skipped ones; <c>--include-excluded</c> evaluates them as well (decision
///         D54). The summary counts warnings and errors, not information; the upstream data-quality warnings (SBM7308,
///         decision D69) are named apart and do not fail the check. <c>--upstream-conformance error</c> makes them
///         SBM7309 errors, and <c>ignore</c> reports one SBM7310 information instead. A check applies only the waivers
///         that its caller supplies (issue 101): <c>--waive</c> and the <c>waivers</c> of <c>--decoration</c> files (with
///         <c>--variable</c> and <c>--variable-file</c>), parsed like those of <c>generate</c>. A finding that such a waiver
///         accepts is listed on a <c>waived</c> line and counted as waived; it does not fail the check, while a stale or
///         expired waiver (SBM7312, SBM7313) is a warning that does. A waiver that the SBOM itself records is named on a
///         <c>recorded waiver, not applied</c> line and counted apart; it changes no finding, because a record in an SBOM is
///         the statement of whoever produced it.
///     </para>
///     <para>
///         The exit code follows decision D18: 0 when no finding reaches the severity of <c>--fail-on</c>
///         (<c>warning</c> by default, so that any finding fails; <c>error</c> fails only on errors such as a denied
///         license), and 1 when one does, or when the input, a profile name or the policy file is invalid. Stateless
///         and thread-safe.
///     </para>
/// </remarks>
internal static class CheckCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    internal const string Name = "check";

    /// <summary>
    ///     The profile that is checked when neither a profile nor a policy is named.
    /// </summary>
    internal const string DefaultProfile = "bsi-tr-03183-2";

    /// <summary>
    ///     The characters that separate several profile names in one <c>--profile</c> value.
    /// </summary>
    private static readonly char[] ProfileSeparators = [';', ','];

    /// <summary>
    ///     The code of the upstream data-quality warning, which the default upstream conformance setting does not count as
    ///     failing (decision D69).
    /// </summary>
    private const string UpstreamWarningCode = "SBM7308";

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context that holds the options and receives the output.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the input is missing or an option has an invalid value.</exception>
    /// <exception cref="IOException">Thrown when the package or the report file cannot be read or written.</exception>
    /// <exception cref="InvalidDataException">Thrown when the package is not a zip archive.</exception>
    public static void Run(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Read and check every option before any work is done
        if (context.Arguments.Count != 1)
        {
            throw new ArgumentException("check requires one input: an SBOM file or a .nupkg package");
        }

        var input = context.Arguments[0];
        var failOn = ParseFailOn(context.GetOption("--fail-on"));
        var policy = context.GetOption("--policy");
        var includeExcluded = context.HasFlag("--include-excluded");
        var upstream = ParseUpstreamConformance(context.GetOption("--upstream-conformance"));
        var profiles = ParseProfiles(context.GetOptions("--profile"));
        if (profiles.Count == 0 && policy == null)
        {
            profiles = [DefaultProfile];
        }

        // The waivers that this check applies are the caller's: --waive and the waivers of --decoration files, nothing that
        // the SBOM records (issue 101)
        var waivers = context.GetOptions("--waive").Select(CommandOptions.ParseWaiver).ToList();

        // Load and check; a bad input, profile name, decoration or policy file is an error with its code
        SbomCheckResult checkResult;
        try
        {
            var decorations = CommandOptions.LoadDecorations(context);
            var document = Load(input);
            if (document == null)
            {
                // SBM6001: the package embeds no SBOM of the family that the check applies to
                context.WriteCodedError("SBM6001", $"The package has no embedded CycloneDX SBOM ({Path.GetFileName(input)})");
                return;
            }

            checkResult = document.CheckDetailed(new SbomCheckOptions
            {
                Profiles = profiles,
                LicensePolicyPath = policy,
                IncludeExcluded = includeExcluded,
                UpstreamConformance = upstream,
                Waivers = waivers,
                Decorations = decorations,
            });
        }
        catch (SbomException ex)
        {
            foreach (var diagnostic in ex.Diagnostics)
            {
                context.WriteDiagnostic(diagnostic);
            }

            return;
        }

        var findings = checkResult.Findings;
        var waived = checkResult.Waived;
        var recorded = checkResult.RecordedWaivers;

        // One line per finding; the findings are the result of the command, so they go to standard output
        foreach (var finding in findings)
        {
            context.WriteLine(Context.FormatDiagnostic(finding));
        }

        // A finding that a waiver of the caller accepts is named, so that an accepted gap is never silent (issue 101)
        foreach (var accepted in waived)
        {
            context.WriteLine(ConformanceReport.WaivedLine(accepted));
        }

        // A waiver that the SBOM records is named too, and is marked as not applied: it changes no finding
        foreach (var record in recorded)
        {
            context.WriteLine(ConformanceReport.RecordedLine(record));
        }

        // SBM7308 is the warning of the upstream data-quality findings, which the default upstream setting reports without
        // failing the check (decision D69); they are counted apart
        var errors = findings.Count(f => f.Severity == SbomSeverity.Error);
        var upstreamWarnings = findings.Count(f => f.Code == UpstreamWarningCode);
        var warnings = findings.Count(f => f.Severity == SbomSeverity.Warning) - upstreamWarnings;

        // The summary counts warnings and errors only; an information such as SBM7307 is not a finding that fails, and a
        // waived finding and a recorded waiver are counted apart
        var summary = ConformanceReport.Counts(errors, warnings, waived.Count, recorded.Count);
        if (upstreamWarnings > 0)
        {
            summary += string.Format(
                CultureInfo.InvariantCulture,
                " {0} upstream data-quality warning(s) ({1}) do not fail the check.",
                upstreamWarnings,
                UpstreamWarningCode);
        }

        context.WriteLine(summary);

        var report = context.GetOption("--report");
        if (report != null)
        {
            PathHelpers.CreateParentDirectory(report);
            File.WriteAllText(
                report,
                BuildReport(input, profiles, policy, findings, context.HeadingDepth, includeExcluded, waived, recorded),
                new UTF8Encoding(false));
            context.WriteLine($"Wrote {report}");
        }

        // The gate: a finding at or above the severity of --fail-on fails the run, except the upstream warnings
        var failing = findings.Count(f => f.Severity >= failOn && f.Code != UpstreamWarningCode);
        if (failing > 0)
        {
            context.WriteError(string.Format(
                CultureInfo.InvariantCulture,
                "Check failed: {0} finding(s) at or above {1}.",
                failing,
                failOn == SbomSeverity.Error ? "error" : "warning"));
        }
    }

    /// <summary>
    ///     Builds the Markdown report of a check.
    /// </summary>
    /// <param name="input">The input that was checked.</param>
    /// <param name="profiles">The profiles that were evaluated.</param>
    /// <param name="policy">The license policy file, or null.</param>
    /// <param name="findings">The findings.</param>
    /// <param name="depth">The heading depth of the title.</param>
    /// <param name="includeExcluded">Whether the components that do not ship were evaluated.</param>
    /// <param name="waived">The findings that the caller's waivers accept, or null for none; they get a second table.</param>
    /// <param name="recorded">The waivers that the SBOM records and that were not applied, or null for none; they get a third table.</param>
    /// <returns>The Markdown text, with LF line endings.</returns>
    internal static string BuildReport(
        string input,
        IReadOnlyList<string> profiles,
        string? policy,
        IReadOnlyList<SbomDiagnostic> findings,
        int depth,
        bool includeExcluded = false,
        IReadOnlyList<SbomWaivedFinding>? waived = null,
        IReadOnlyList<SbomRecordedWaiver>? recorded = null)
    {
        var text = new StringBuilder();
        text.Append('#', depth).Append(" SBOM check report\n\n");
        text.Append("- Input: ").Append(MarkdownText.CodeSpan(Path.GetFileName(input))).Append('\n');
        text.Append("- Profiles: ").Append(profiles.Count == 0 ? "none" : string.Join(", ", profiles.Select(p => MarkdownText.CodeSpan(p)))).Append('\n');
        if (includeExcluded)
        {
            text.Append("- Components that do not ship: evaluated\n");
        }

        text.Append("- License policy: ").Append(policy == null ? "none" : MarkdownText.CodeSpan(Path.GetFileName(policy))).Append("\n\n");

        // Only warnings and errors are findings; an information (SBM7307) is listed but does not count
        if (findings.All(f => f.Severity == SbomSeverity.Info))
        {
            text.Append("No findings.\n");
            if (findings.Count == 0)
            {
                AppendWaived(text, waived, depth);
                AppendRecorded(text, recorded, depth);
                return text.ToString();
            }

            text.Append('\n');
        }

        text.Append("| Severity | Code | Finding | Clause |\n| --- | --- | --- | --- |\n");
        foreach (var finding in findings)
        {
            text.Append("| ").Append(finding.Severity.ToString().ToLowerInvariant())
                .Append(" | ").Append(Cell(finding.Code))
                .Append(" | ").Append(Cell(finding.Message))
                .Append(" | ").Append(Cell(finding.Clause))
                .Append(" |\n");
        }

        AppendWaived(text, waived, depth);
        AppendRecorded(text, recorded, depth);
        return text.ToString();
    }

    /// <summary>
    ///     Appends the table of the recorded waivers that were not applied to a Markdown report.
    /// </summary>
    /// <param name="text">The report.</param>
    /// <param name="recorded">The recorded waivers, or null or empty for none (nothing is appended).</param>
    /// <param name="depth">The heading depth of the title; the table has a heading one level deeper.</param>
    private static void AppendRecorded(StringBuilder text, IReadOnlyList<SbomRecordedWaiver>? recorded, int depth)
    {
        if (recorded == null || recorded.Count == 0)
        {
            return;
        }

        text.Append('\n').Append('#', depth + 1).Append(" Recorded waivers, not applied\n\n");
        text.Append("The SBOM records these waivers. A recorded waiver is the statement of whoever produced the SBOM: it is shown and changes no finding.\n\n");
        text.Append("| Rule | Component | Reason | Reviewed by | Until |\n| --- | --- | --- | --- | --- |\n");
        foreach (var record in recorded)
        {
            text.Append("| ").Append(Cell(record.Rule))
                .Append(" | ").Append(Cell(record.Component))
                .Append(" | ").Append(Cell(record.Reason))
                .Append(" | ").Append(Cell(record.ReviewedBy))
                .Append(" | ").Append(Cell(record.Until))
                .Append(" |\n");
        }
    }

    /// <summary>
    ///     Appends the table of the waived findings to a Markdown report.
    /// </summary>
    /// <param name="text">The report.</param>
    /// <param name="waived">The waived findings, or null or empty for none (nothing is appended).</param>
    /// <param name="depth">The heading depth of the title; the table has a heading one level deeper.</param>
    private static void AppendWaived(StringBuilder text, IReadOnlyList<SbomWaivedFinding>? waived, int depth)
    {
        if (waived == null || waived.Count == 0)
        {
            return;
        }

        text.Append('\n').Append('#', depth + 1).Append(" Waived findings\n\n");
        text.Append("| Code | Finding | Component | Reason | Reviewed by | Until |\n| --- | --- | --- | --- | --- | --- |\n");
        foreach (var accepted in waived)
        {
            text.Append("| ").Append(Cell(accepted.Code))
                .Append(" | ").Append(Cell(accepted.Message))
                .Append(" | ").Append(Cell(accepted.Component))
                .Append(" | ").Append(Cell(accepted.Reason))
                .Append(" | ").Append(Cell(accepted.ReviewedBy))
                .Append(" | ").Append(Cell(accepted.Until))
                .Append(" |\n");
        }
    }

    /// <summary>
    ///     Loads the SBOM of an input: the file itself, or the SBOM embedded in a package.
    /// </summary>
    /// <param name="input">The path of an SBOM file or a <c>.nupkg</c> package.</param>
    /// <returns>The document, or null when the package embeds no CycloneDX SBOM.</returns>
    /// <exception cref="SbomException">Thrown when the SBOM cannot be loaded.</exception>
    /// <exception cref="IOException">Thrown when the package does not exist or cannot be read.</exception>
    /// <exception cref="InvalidDataException">Thrown when the package is not a zip archive.</exception>
    private static SbomDocument? Load(string input)
    {
        if (!input.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase))
        {
            return SbomDocument.Load(input);
        }

        if (!File.Exists(input))
        {
            throw new FileNotFoundException($"Package '{input}' was not found");
        }

        // Package checks apply to the embedded CycloneDX SBOM, which is the one that BSI TR-03183-2 applies to; a
        // package without one is reported as missing input instead of silently checking another document. The library
        // marks the document as the one that the package embeds, so its subject is not asked for the hash of the
        // package that holds it (the sidecar of "extract" carries it)
        var embedded = NupkgSbom.ReadEmbedded(input);
        return embedded is { Format: SbomFormat.CycloneDx } ? embedded : null;
    }

    /// <summary>
    ///     Parses the values of <c>--profile</c>, each of which may hold several names separated by <c>;</c> or <c>,</c>.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>
    ///     The profile names; empty when none was given. A blank value or an empty segment is kept as an empty name, so
    ///     that the check rejects it (SBM7306) instead of silently falling back to the default profile.
    /// </returns>
    private static List<string> ParseProfiles(IReadOnlyList<string> values) =>
        values.SelectMany(value => value.Split(ProfileSeparators))
            .Select(name => name.Trim())
            .ToList();

    /// <summary>
    ///     Parses the value of <c>--fail-on</c>.
    /// </summary>
    /// <param name="value">The value, or null for the default.</param>
    /// <returns>The lowest severity that fails the run.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not <c>error</c> or <c>warning</c>.</exception>
    private static SbomSeverity ParseFailOn(string? value) =>
        value?.ToLowerInvariant() switch
        {
            null or "warning" => SbomSeverity.Warning,
            "error" => SbomSeverity.Error,
            _ => throw new ArgumentException($"--fail-on must be error or warning, not '{value}'")
        };

    /// <summary>
    ///     Parses the value of <c>--upstream-conformance</c>, which <c>generate</c> shares.
    /// </summary>
    /// <param name="value">The value, or null for the default.</param>
    /// <returns>What the findings do that only an upstream SBOM causes.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not <c>warn</c>, <c>error</c> or <c>ignore</c>.</exception>
    internal static SbomUpstreamConformance ParseUpstreamConformance(string? value) =>
        value?.ToLowerInvariant() switch
        {
            null or "warn" => SbomUpstreamConformance.Warn,
            "error" => SbomUpstreamConformance.Error,
            "ignore" => SbomUpstreamConformance.Ignore,
            _ => throw new ArgumentException($"--upstream-conformance must be warn, error or ignore, not '{value}'")
        };

    /// <summary>
    ///     Renders untrusted text for a Markdown table cell.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <returns>The escaped text on one line, or a dash when it is empty.</returns>
    private static string Cell(string? text) => MarkdownText.Inline(text) is { Length: > 0 } cell ? cell : "-";
}
