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


namespace DemaConsulting.SbomMark;

/// <summary>
///     A coded finding of an SbomMark operation.
/// </summary>
/// <remarks>
///     <para>
///         The code is <c>SBM</c> plus four digits, and each code has one fixed severity, so callers can filter and
///         escalate by code. The error model has two parts. An operation that cannot produce a result throws an
///         <see cref="SbomException"/> whose <see cref="SbomException.Diagnostics"/> carry the error codes. An
///         operation that produces a result returns its findings as a list of diagnostics, and for most operations
///         that list holds only <see cref="SbomSeverity.Warning"/> and <see cref="SbomSeverity.Info"/> diagnostics:
///         <see cref="SbomGenerator.Generate"/> (see <see cref="SbomGenerationResult.Diagnostics"/>),
///         <see cref="SbomDocument.Save(Stream, SbomFormat)"/>, <see cref="SbomDocument.Apply"/> and
///         <see cref="NupkgSbom.Embed"/>. Two operations are the exception because reporting problems is their
///         purpose, so their lists can hold <see cref="SbomSeverity.Error"/> diagnostics that are returned, not thrown:
///         <see cref="SbomDocument.Check"/> (the license policy findings SBM7301 to SBM7303) and
///         <see cref="NupkgSbom.Verify(string)"/> (SBM6001 to SBM6005). Always test <see cref="Severity"/> on the
///         diagnostics of a returned list.
///     </para>
///     <para>
///         Code areas:
///     </para>
///     <list type="bullet">
///         <item><description>1xxx, loading an SBOM. SBM1001 to SBM1004 are thrown (file not found, not JSON, not an
///         SBOM, unsupported format or version). SBM1101, SBM1102 and SBM1104 are warnings in
///         <see cref="SbomDocument.LoadDiagnostics"/> (dangling references dropped, duplicate references renamed,
///         invalid license expressions replaced by NOASSERTION). SBM1103, SBM1105 and SBM1106 are information
///         returned by <c>Save</c> when a document that was loaded in an older version of the same family is saved
///         (SPDX 2.2 as 2.3, CycloneDX 1.4 and 1.5 or 1.7 as 1.6).</description></item>
///         <item><description>2xxx, returned by <c>Save</c>: data that the target format cannot carry was dropped or
///         changed, one warning per kind with a count (SBM2001 to SBM2018: relationship types and comments, extra
///         originators or creating organizations, hash algorithms, file types, mixed dependency scopes and so on; the
///         list is on <see cref="SbomDocument.Save(Stream, SbomFormat)"/>).</description></item>
///         <item><description>3xxx, generation inputs. Thrown: SBM3001 (no assets file bound), SBM3002 (an assets
///         file without target frameworks, or a bound target that the file lacks), SBM3007 (the package or folder is
///         missing, is not a zip archive, or the subject name and version of a folder are missing), SBM3009 (invalid
///         timestamp), SBM3011 and SBM3012. Warnings: SBM3003 (a package was not found in the package folders, so its
///         license and supplier are unknown), SBM3004 and SBM3010 (no license), SBM3006 (no supplier), SBM3008 (empty
///         folder), SBM3014 (the assets graph does not match the nuspec), SBM3016 and SBM3017 (unattributed binaries,
///         unresolved versions), SBM3021 (an untrusted package folder was skipped).</description></item>
///         <item><description>4xxx, decoration files and their application (see <see cref="SbomDecoration"/>).
///         Thrown: SBM4001 (file missing or not YAML), SBM4002 (schema), SBM4003 (unknown key or forbidden YAML),
///         SBM4004 (undefined variable), SBM4005 (a reference matches nothing), SBM4006 (duplicate or collision),
///         SBM4009 (invalid value). Returned warnings: SBM4007 (an override matched nothing) and SBM4008 (a glob
///         matched no file).</description></item>
///         <item><description>5xxx, packaging. Thrown: SBM5007 (signed package) and SBM5009 (package in use).
///         Returned: SBM5003 (the expected name or version differs from the nuspec), SBM5006 (foreign
///         <c>_manifest/</c> entries kept), SBM5010 (a stale temporary file was removed).</description></item>
///         <item><description>6xxx, the findings of <see cref="NupkgSbom.Verify(string)"/>: SBM6001 (no embedded
///         SBOM), SBM6002 (a file hash differs), SBM6003 (a file the SBOM does not list), SBM6004 (a listed file is
///         missing), SBM6005 (the CycloneDX and SPDX SBOMs disagree).</description></item>
///         <item><description>7xxx, conformance findings of <see cref="SbomDocument.Check"/> and of the profiles in
///         <see cref="SbomGenerationOptions.ConformanceProfiles"/>: SBM70xx NTIA 2021, SBM71xx CISA 2025 draft,
///         SBM72xx BSI TR-03183-2, SBM73xx license policy. SBM7305 (invalid license policy file) and SBM7306
///         (unknown profile name) are thrown. Each message names the number of affected components and examples; the
///         BSI findings carry the clause in <see cref="Clause"/>.</description></item>
///         <item><description>9xxx: SBM9001, an internal error, thrown.</description></item>
///     </list>
///     <para>
///         Instances are immutable and thread-safe. Callers cannot create diagnostics; they receive them.
///     </para>
/// </remarks>
/// <example>
///     Print the findings of a conformance check, and react to one code.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var document = SbomDocument.Load("bom.spdx.json");
/// var findings = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021"] });
///
/// foreach (var finding in findings)
/// {
///     if (finding.Severity >= SbomSeverity.Warning)
///     {
///         Console.WriteLine(finding.Code + " " + finding.Message);
///     }
/// }
///
/// var failed = findings.Any(f => f.Code == "SBM7001"); // react to one code
/// </code>
/// </example>
public sealed class SbomDiagnostic
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomDiagnostic"/> class.
    /// </summary>
    /// <param name="code">The code, for example <c>SBM2006</c>.</param>
    /// <param name="severity">The fixed severity of the code.</param>
    /// <param name="message">The human-readable message.</param>
    /// <param name="location">The file, element or other location, or null.</param>
    /// <param name="clause">The clause of the specification behind a conformance finding, or null.</param>
    internal SbomDiagnostic(string code, SbomSeverity severity, string message, string? location, string? clause = null)
    {
        Code = code;
        Severity = severity;
        Message = message;
        Location = location;
        Clause = clause;
    }

    /// <summary>
    ///     Gets the code: <c>SBM</c> followed by four digits.
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Gets the severity, which is fixed for each code.
    /// </summary>
    public SbomSeverity Severity { get; }

    /// <summary>
    ///     Gets the human-readable message, which names counts and examples where data was dropped.
    /// </summary>
    public string Message { get; }

    /// <summary>
    ///     Gets the file, element or other location the finding refers to, or null when it has none.
    /// </summary>
    public string? Location { get; }

    /// <summary>
    ///     Gets the clause of the specification behind a conformance finding (for example
    ///     <c>BSI TR-03183-2 v2.1.0, 5.2.2</c>), or null for any other diagnostic.
    /// </summary>
    public string? Clause { get; }

    /// <summary>
    ///     Formats the diagnostic as <c>CODE: message</c>, followed by the location when there is one.
    /// </summary>
    /// <returns>The formatted diagnostic.</returns>
    public override string ToString() =>
        Location == null ? $"{Code}: {Message}" : $"{Code}: {Message} ({Location})";
}
