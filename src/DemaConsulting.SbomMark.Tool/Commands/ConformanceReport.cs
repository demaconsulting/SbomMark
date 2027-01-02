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
using System.Text.Encodings.Web;
using System.Text.Json;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The severity at which the conformance gate of <c>generate --conformance-fail-on</c> fails the run.
/// </summary>
internal enum ConformanceFailOn
{
    /// <summary>
    ///     The gate is off (the default): the findings never fail the run by themselves.
    /// </summary>
    None,

    /// <summary>
    ///     A finding of warning or error severity fails the run.
    /// </summary>
    Warning,

    /// <summary>
    ///     A finding of error severity fails the run.
    /// </summary>
    Error,
}

/// <summary>
///     The conformance output of <c>generate</c>: the summary line of each profile, the opt-in gate, and the JSON report
///     <c>sbommark-conformance-report/1</c> (decision D80).
/// </summary>
/// <remarks>
///     <para>
///         The counts follow the <c>check</c> command (decision D69): only warnings and errors are findings that count,
///         information is not counted, and the upstream data-quality warning SBM7308 is named apart and counts neither
///         in a summary nor in the gate.
///     </para>
///     <para>
///         The report is deterministic: no time stamp, the members in a fixed order, the arrays in the order of the
///         library, two-space indentation, LF line ends and UTF-8 without a byte order mark. The findings that waivers
///         accept are listed apart (<c>waivedFindings</c>, <c>waived</c>) and never count in a gate (issue 101); the
///         waivers that the SBOM records without the run applying them are listed apart as well
///         (<c>recordedWaivers</c>) and change nothing.
///         It is written with
///         <see cref="Utf8JsonWriter"/>, so no reflection is involved. Its JSON Schema is the embedded resource
///         <c>sbommark-conformance-report-1.schema.json</c>.
///     </para>
///     Stateless and thread-safe.
/// </remarks>
internal static class ConformanceReport
{
    /// <summary>
    ///     The value of the <c>schema</c> member of the report.
    /// </summary>
    internal const string Schema = "sbommark-conformance-report/1";

    /// <summary>
    ///     The code of the upstream data-quality warning, which no summary or gate counts (decision D69).
    /// </summary>
    internal const string UpstreamWarningCode = "SBM7308";

    /// <summary>
    ///     Counts the findings of a profile the way the summary and the gate do.
    /// </summary>
    /// <param name="profile">The result of the profile.</param>
    /// <returns>
    ///     The errors, the warnings without the upstream warnings, and the upstream warnings. The waived findings
    ///     (<see cref="SbomProfileResult.Waived"/>) are not findings and are counted by the caller where it names them.
    /// </returns>
    internal static (int Errors, int Warnings, int UpstreamWarnings) Count(SbomProfileResult profile)
    {
        var upstream = profile.Findings.Count(f => f.Code == UpstreamWarningCode && f.Severity == SbomSeverity.Warning);
        return (profile.Errors, profile.Warnings - upstream, upstream);
    }

    /// <summary>
    ///     Counts the findings that fail the gate.
    /// </summary>
    /// <param name="summary">The conformance findings of the run.</param>
    /// <param name="failOn">The severity of the gate.</param>
    /// <returns>
    ///     The number of findings at or above the severity, the upstream warnings excluded; 0 when the gate is off. A
    ///     waived finding is not a finding, so it never fails the gate; a stale or expired waiver (SBM7312, SBM7313) is a
    ///     warning and does.
    /// </returns>
    internal static int Failing(SbomConformanceSummary summary, ConformanceFailOn failOn)
    {
        if (failOn == ConformanceFailOn.None)
        {
            return 0;
        }

        return summary.Profiles.Sum(profile =>
        {
            var (errors, warnings, _) = Count(profile);
            return errors + (failOn == ConformanceFailOn.Warning ? warnings : 0);
        });
    }

    /// <summary>
    ///     Builds the summary line of one profile.
    /// </summary>
    /// <param name="profile">The result of the profile.</param>
    /// <param name="hint">
    ///     The sentence that says where the findings are, or empty; it is added only when there are findings or waived
    ///     findings.
    /// </param>
    /// <returns>
    ///     The line, for example <c>Conformance bsi-tr-03183-2: 6 finding(s): 0 error(s), 6 warning(s).</c>, or with a
    ///     waived finding <c>Conformance bsi-tr-03183-2: 6 finding(s): 0 error(s), 6 warning(s), 1 waived.</c>.
    /// </returns>
    internal static string Line(SbomProfileResult profile, string hint)
    {
        var (errors, warnings, upstream) = Count(profile);
        var waived = profile.Waived.Count;
        var text = new StringBuilder("Conformance ").Append(profile.Profile).Append(": ");
        text.Append(Counts(errors, warnings, waived));

        if (upstream > 0)
        {
            text.Append(string.Format(
                CultureInfo.InvariantCulture,
                " {0} upstream data-quality warning(s) ({1}) do not count.",
                upstream,
                UpstreamWarningCode));
        }

        if (errors + warnings + upstream + waived > 0)
        {
            text.Append(hint);
        }

        return text.ToString();
    }

    /// <summary>
    ///     Builds the counts of a summary line, which the <c>check</c> command shares.
    /// </summary>
    /// <param name="errors">The number of errors.</param>
    /// <param name="warnings">The number of warnings that count.</param>
    /// <param name="waived">The number of findings that the caller's waivers accept.</param>
    /// <param name="recorded">The number of waivers that the SBOM records and that were not applied.</param>
    /// <returns>
    ///     For example <c>No findings.</c>, <c>3 finding(s): 0 error(s), 3 warning(s).</c>, <c>No findings, 2 waived.</c>,
    ///     <c>3 finding(s): 0 error(s), 3 warning(s), 1 waived.</c> or <c>3 finding(s): 0 error(s), 3 warning(s), 1 waived,
    ///     2 recorded waiver(s) not applied.</c>; a part is present only when its count is not zero, so the text of a run
    ///     without waivers is the text that it always had.
    /// </returns>
    internal static string Counts(int errors, int warnings, int waived, int recorded = 0)
    {
        var text = new StringBuilder(errors + warnings == 0
            ? "No findings"
            : string.Format(CultureInfo.InvariantCulture, "{0} finding(s): {1} error(s), {2} warning(s)", errors + warnings, errors, warnings));
        if (waived > 0)
        {
            text.Append(string.Format(CultureInfo.InvariantCulture, ", {0} waived", waived));
        }

        if (recorded > 0)
        {
            text.Append(string.Format(CultureInfo.InvariantCulture, ", {0} recorded waiver(s) not applied", recorded));
        }

        return text.Append('.').ToString();
    }

    /// <summary>
    ///     Builds the line that names a waived finding.
    /// </summary>
    /// <param name="waived">The waived finding.</param>
    /// <returns>
    ///     For example <c>waived SBM7001: Components have no supplier: native; reason: System library; reviewed by
    ///     build-team; until 2027-06-30</c>; the reviewer and the expiry are left out when the waiver has none.
    /// </returns>
    internal static string WaivedLine(SbomWaivedFinding waived)
    {
        var text = new StringBuilder("waived ")
            .Append(waived.Code).Append(": ").Append(waived.Message).Append(": ").Append(waived.Component)
            .Append("; reason: ").Append(waived.Reason);
        if (waived.ReviewedBy != null)
        {
            text.Append("; reviewed by ").Append(waived.ReviewedBy);
        }

        if (waived.Until != null)
        {
            text.Append("; until ").Append(waived.Until);
        }

        return text.ToString();
    }

    /// <summary>
    ///     Builds the line that names a waiver that the SBOM records and that was not applied.
    /// </summary>
    /// <param name="recorded">The recorded waiver.</param>
    /// <returns>
    ///     For example <c>recorded waiver, not applied, SBM7001: native; reason: System library; reviewed by build-team;
    ///     until 2027-06-30</c>; the reviewer and the expiry are left out when the record has none.
    /// </returns>
    internal static string RecordedLine(SbomRecordedWaiver recorded)
    {
        var text = new StringBuilder("recorded waiver, not applied, ")
            .Append(recorded.Rule).Append(": ").Append(recorded.Component)
            .Append("; reason: ").Append(recorded.Reason);
        if (recorded.ReviewedBy != null)
        {
            text.Append("; reviewed by ").Append(recorded.ReviewedBy);
        }

        if (recorded.Until != null)
        {
            text.Append("; until ").Append(recorded.Until);
        }

        return text.ToString();
    }

    /// <summary>
    ///     Gets the text of a gate value as the user types it.
    /// </summary>
    /// <param name="failOn">The gate.</param>
    /// <returns><c>none</c>, <c>warning</c> or <c>error</c>.</returns>
    internal static string Name(ConformanceFailOn failOn) => failOn switch
    {
        ConformanceFailOn.Warning => "warning",
        ConformanceFailOn.Error => "error",
        _ => "none",
    };

    /// <summary>
    ///     Builds the JSON report of a run.
    /// </summary>
    /// <param name="result">The result of the generation.</param>
    /// <param name="includeExcluded">Whether the components that do not ship were evaluated.</param>
    /// <param name="upstream">What the findings do that only an upstream SBOM causes.</param>
    /// <param name="failOn">The severity of the gate.</param>
    /// <returns>The report as UTF-8 bytes without a byte order mark, ending with a line feed.</returns>
    internal static byte[] Build(
        SbomGenerationResult result,
        bool includeExcluded,
        SbomUpstreamConformance upstream,
        ConformanceFailOn failOn)
    {
        var summary = result.Conformance;
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            json.WriteStartObject();
            json.WriteString("schema", Schema);
            json.WriteStartObject("tool");
            json.WriteString("name", "SbomMark");
            json.WriteString("version", Program.Version);
            json.WriteEndObject();
            WriteSubject(json, result.Document.Subject);
            json.WriteStartObject("options");
            json.WriteBoolean("includeExcluded", includeExcluded);
            json.WriteString("upstreamConformance", upstream.ToString().ToLowerInvariant());
            json.WriteString("failOn", Name(failOn));
            json.WriteEndObject();

            json.WriteStartArray("profiles");
            foreach (var profile in summary.Profiles)
            {
                WriteProfile(json, profile);
            }

            json.WriteEndArray();
            json.WriteStartArray("notes");
            foreach (var note in summary.Notes)
            {
                WriteFinding(json, note);
            }

            json.WriteEndArray();
            json.WriteStartArray("recordedWaivers");
            foreach (var recorded in summary.RecordedWaivers)
            {
                WriteRecordedWaiver(json, recorded);
            }

            json.WriteEndArray();
            WriteSummary(json, summary, failOn);
            json.WriteEndObject();
        }

        stream.WriteByte((byte)'\n');
        return stream.ToArray();
    }

    /// <summary>
    ///     Writes the <c>subject</c> member: the name and version of the subject, or null when the document has none.
    /// </summary>
    /// <param name="json">The writer.</param>
    /// <param name="subject">The subject, or null.</param>
    private static void WriteSubject(Utf8JsonWriter json, ComponentInfo? subject)
    {
        if (subject == null)
        {
            json.WriteNull("subject");
            return;
        }

        json.WriteStartObject("subject");
        json.WriteString("name", subject.Name);
        json.WriteString("version", subject.Version);
        json.WriteEndObject();
    }

    /// <summary>
    ///     Writes one entry of the <c>profiles</c> array.
    /// </summary>
    /// <param name="json">The writer.</param>
    /// <param name="profile">The result of the profile.</param>
    private static void WriteProfile(Utf8JsonWriter json, SbomProfileResult profile)
    {
        var (errors, warnings, upstream) = Count(profile);
        json.WriteStartObject();
        json.WriteString("name", profile.Profile);
        json.WriteString("result", errors + warnings == 0 ? "pass" : "fail");
        json.WriteNumber("errors", errors);
        json.WriteNumber("warnings", warnings);
        json.WriteNumber("upstreamWarnings", upstream);
        json.WriteStartArray("findings");
        foreach (var finding in profile.Findings)
        {
            WriteFinding(json, finding);
        }

        json.WriteEndArray();
        json.WriteNumber("waived", profile.Waived.Count);
        json.WriteStartArray("waivedFindings");
        foreach (var waived in profile.Waived)
        {
            WriteWaivedFinding(json, waived);
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    /// <summary>
    ///     Writes one waived finding: the code, the severity it would have had, the title of the rule, the clause (null
    ///     when it has none), the component, the reason, and the reviewer and expiry date (null when the waiver has none).
    /// </summary>
    /// <param name="json">The writer.</param>
    /// <param name="waived">The waived finding.</param>
    private static void WriteWaivedFinding(Utf8JsonWriter json, SbomWaivedFinding waived)
    {
        json.WriteStartObject();
        json.WriteString("code", waived.Code);
        json.WriteString("severity", SeverityName(waived.Severity));
        json.WriteString("message", waived.Message);
        json.WriteString("clause", waived.Clause);
        json.WriteString("component", waived.Component);
        json.WriteString("reason", waived.Reason);
        json.WriteString("reviewedBy", waived.ReviewedBy);
        json.WriteString("until", waived.Until);
        json.WriteEndObject();
    }

    /// <summary>
    ///     Writes one recorded waiver that was not applied: the rule, the component, the reason, and the reviewer and
    ///     expiry date (null when the record has none).
    /// </summary>
    /// <param name="json">The writer.</param>
    /// <param name="recorded">The recorded waiver.</param>
    private static void WriteRecordedWaiver(Utf8JsonWriter json, SbomRecordedWaiver recorded)
    {
        json.WriteStartObject();
        json.WriteString("rule", recorded.Rule);
        json.WriteString("component", recorded.Component);
        json.WriteString("reason", recorded.Reason);
        json.WriteString("reviewedBy", recorded.ReviewedBy);
        json.WriteString("until", recorded.Until);
        json.WriteEndObject();
    }

    /// <summary>
    ///     Gets the name of a severity as the report writes it.
    /// </summary>
    /// <param name="severity">The severity.</param>
    /// <returns><c>error</c>, <c>warning</c> or <c>info</c>.</returns>
    private static string SeverityName(SbomSeverity severity) => severity switch
    {
        SbomSeverity.Error => "error",
        SbomSeverity.Warning => "warning",
        _ => "info",
    };

    /// <summary>
    ///     Writes one finding: the code, the severity, the message and the clause (null when it has none).
    /// </summary>
    /// <param name="json">The writer.</param>
    /// <param name="finding">The diagnostic.</param>
    private static void WriteFinding(Utf8JsonWriter json, SbomDiagnostic finding)
    {
        json.WriteStartObject();
        json.WriteString("code", finding.Code);
        json.WriteString("severity", SeverityName(finding.Severity));
        json.WriteString("message", finding.Message);
        json.WriteString("clause", finding.Clause);
        json.WriteEndObject();
    }

    /// <summary>
    ///     Writes the <c>summary</c> member: the totals over all profiles and whether the gate failed.
    /// </summary>
    /// <param name="json">The writer.</param>
    /// <param name="summary">The conformance findings of the run.</param>
    /// <param name="failOn">The severity of the gate.</param>
    private static void WriteSummary(Utf8JsonWriter json, SbomConformanceSummary summary, ConformanceFailOn failOn)
    {
        var counts = summary.Profiles.Select(Count).ToList();
        json.WriteStartObject("summary");
        json.WriteNumber("errors", counts.Sum(c => c.Errors));
        json.WriteNumber("warnings", counts.Sum(c => c.Warnings));
        json.WriteNumber("upstreamWarnings", counts.Sum(c => c.UpstreamWarnings));
        json.WriteNumber("waived", summary.Profiles.Sum(p => p.Waived.Count));
        json.WriteNumber("recordedWaivers", summary.RecordedWaivers.Count);
        json.WriteBoolean("failed", Failing(summary, failOn) > 0);
        json.WriteEndObject();
    }
}
