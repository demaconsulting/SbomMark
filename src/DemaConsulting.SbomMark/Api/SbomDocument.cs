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


using System.Text.Json;
using DemaConsulting.SbomMark.Conformance;
using DemaConsulting.SbomMark.Decoration;
using DemaConsulting.SbomMark.Formats;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Reporting;

namespace DemaConsulting.SbomMark;

/// <summary>
///     An SBOM document: loaded from CycloneDX or SPDX JSON, viewed read-only, and saved in either format.
/// </summary>
/// <remarks>
///     <para>
///         The document wraps the internal neutral model, so both formats are written natively from the same content
///         and no format library type appears in the API. <see cref="Load(string)"/> detects the format from the
///         content, never from the file name. <see cref="Save(Stream, SbomFormat)"/> puts the model in canonical
///         order, derives the identity and writes deterministic bytes (UTF-8 without a byte order mark, LF line
///         endings, one final newline), returning one coded warning per kind of data the target format cannot carry.
///     </para>
///     <para>
///         A document keeps its origin: a loaded document reports its source format and version and keeps its source
///         identity when it is saved in the same family. Instances are not thread-safe for concurrent
///         saves; the read-only view is safe to read from several threads once created.
///     </para>
///     <para>
///         The read-only view is <see cref="Subject"/> (the component the document describes),
///         <see cref="Components"/> (every component, each a <see cref="ComponentInfo"/>), <see cref="Authors"/>,
///         <see cref="Timestamp"/>, <see cref="Format"/> and <see cref="FormatVersion"/>. The view is deliberately
///         small: it does not expose hashes, scopes, files, relationship types or the manufacturer; read the saved
///         JSON for those. For the error model (which operations throw and which return diagnostics) see
///         <see cref="SbomDiagnostic"/>.
///     </para>
///     <para>
///         Where documents come from. A document cannot be constructed or edited directly: there is no public
///         constructor and the view is read-only. You get one from <see cref="Load(string)"/> (any CycloneDX 1.4 to
///         1.7 or SPDX 2.2 or 2.3 JSON file), from <see cref="SbomGenerationResult.Document"/> after
///         <see cref="SbomGenerator.Generate"/>, or from <see cref="NupkgSbom.ReadEmbedded"/>. The only supported ways
///         to change one are <see cref="Apply"/> with an <see cref="SbomDecoration"/> and passing the decoration to
///         the generator in <see cref="SbomGenerationOptions.Decoration"/>. To create an SBOM for something that no
///         package describes, generate a folder SBOM
///         (<see cref="SbomGenerationOptions.PayloadDirectory"/> with <see cref="SbomGenerationOptions.SubjectName"/>
///         and <see cref="SbomGenerationOptions.SubjectVersion"/>; a folder without <c>*.deps.json</c> files or files
///         gives the warning SBM3008) and let the decoration add the components, files and relationships. SbomMark
///         offers no builder API beyond that.
///     </para>
/// </remarks>
/// <example>
///     Load an SBOM written by any tool, check it, list its components and write it as SPDX.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var document = SbomDocument.Load("bom.cdx.json");
/// Console.WriteLine(document.Format + " " + document.FormatVersion); // CycloneDx 1.5
///
/// var findings = document.Check(new SbomCheckOptions { Profiles = ["ntia-2021", "bsi-tr-03183-2"] });
/// foreach (var finding in findings)
/// {
///     Console.WriteLine(finding.Severity + " " + finding);
/// }
///
/// foreach (var component in document.Components)
/// {
///     Console.WriteLine(component.Name + " " + component.License);
/// }
///
/// var dropped = document.Save("bom.spdx.json", SbomFormat.Spdx); // what SPDX cannot carry is reported
/// </code>
///     Create an SBOM from scratch: describe a folder and add the components with a decoration (see
///     <see cref="SbomDecoration"/> for the file format).
///     <code language="csharp">
/// var result = SbomGenerator.Generate(new SbomGenerationOptions
/// {
///     PayloadDirectory = "publish",
///     SubjectName = "MyApp",
///     SubjectVersion = "1.0.0",
///     Supplier = "My Company",
///     Timestamp = "2026-01-02T03:04:05Z",
///     Decoration = SbomDecoration.Load("extras.decoration.yaml"),
/// });
/// result.Document.Save("MyApp.cdx.json", SbomFormat.CycloneDx);
/// </code>
/// </example>
public sealed class SbomDocument
{
    /// <summary>
    ///     The wrapped model.
    /// </summary>
    private readonly SbomModel _model;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomDocument"/> class around a model.
    /// </summary>
    /// <param name="model">The model; it is canonicalized here so that the view is in canonical order.</param>
    /// <param name="loadDiagnostics">The diagnostics of the load, or an empty list.</param>
    internal SbomDocument(SbomModel model, IReadOnlyList<SbomDiagnostic> loadDiagnostics)
    {
        ModelOrdering.Canonicalize(model);
        _model = model;

        // A loaded model remembers its digest, so that a later save can tell whether it was modified
        if (model.Origin == ModelOrigin.Loaded)
        {
            model.LoadDigest ??= RevisionDigest.Compute(model);
        }

        LoadDiagnostics = loadDiagnostics;
        Format = model.SourceFormat?.Family switch
        {
            FormatFamily.CycloneDx => SbomFormat.CycloneDx,
            FormatFamily.Spdx => SbomFormat.Spdx,
            _ => null,
        };

        // Build the read-only view once; dependencies reference the shared component objects
        (Components, Subject, Authors) = BuildView(model);
    }

    /// <summary>
    ///     Gets the format family of the source, or null for a generated document.
    /// </summary>
    public SbomFormat? Format { get; }

    /// <summary>
    ///     Gets the format version of the source (for example <c>1.5</c> or <c>2.2</c>), or null for a generated
    ///     document.
    /// </summary>
    public string? FormatVersion => _model.SourceFormat?.Version;

    /// <summary>
    ///     Gets the creation timestamp (UTC, whole seconds), or null when the document has none. For a generated
    ///     document it is the <see cref="SbomGenerationOptions.Timestamp"/> that was resolved at generation (the
    ///     current time when none was given); for a loaded document it is the timestamp of the file.
    /// </summary>
    public DateTimeOffset? Timestamp => _model.Timestamp;

    /// <summary>
    ///     Gets the names of the organizations and persons that created the document (the NTIA author), in canonical
    ///     order: organizations first.
    /// </summary>
    public IReadOnlyList<string> Authors { get; private set; }

    /// <summary>
    ///     Gets the component that the document describes, or null when it describes no component.
    /// </summary>
    public ComponentInfo? Subject { get; private set; }

    /// <summary>
    ///     Gets every component of the document, including the subject, in canonical (key) order. Files are not
    ///     components.
    /// </summary>
    public IReadOnlyList<ComponentInfo> Components { get; private set; }

    /// <summary>
    ///     Gets the diagnostics of the load: dropped dangling references, renamed duplicates and invalid licenses.
    ///     Empty for a generated document.
    /// </summary>
    public IReadOnlyList<SbomDiagnostic> LoadDiagnostics { get; }

    /// <summary>
    ///     Gets the wrapped model, for the library's own subsystems and tests.
    /// </summary>
    internal SbomModel Model => _model;

    /// <summary>
    ///     Gets whether a loaded document differs from the document as it was loaded: its revision digest is compared
    ///     with the digest at load time, so no call is tracked. A generated document is never modified.
    /// </summary>
    internal bool IsModified
    {
        get
        {
            ModelOrdering.Canonicalize(_model);
            return _model.LoadDigest != null &&
                   !string.Equals(_model.LoadDigest, RevisionDigest.Compute(_model), StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Loads an SBOM from a file, detecting the format from the content.
    /// </summary>
    /// <param name="path">The path of a CycloneDX 1.4 to 1.7 or SPDX 2.2 or 2.3 JSON file (1.7 is read, and written as 1.6).</param>
    /// <returns>The loaded document; <see cref="LoadDiagnostics"/> lists what the load repaired.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM1001 when the file does not exist (an empty path or a folder counts as not existing), SBM1002
    ///     when it is not JSON, SBM1003 when it is not an SBOM, SBM1004 when its format or version is unsupported
    ///     (naming both), and SBM9001 on an internal error.
    /// </exception>
    public static SbomDocument Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!File.Exists(path))
        {
            throw DiagnosticCatalog.Exception("SBM1001", path, path, null);
        }

        return Read(File.ReadAllBytes(path), path);
    }

    /// <summary>
    ///     Loads an SBOM from a stream, detecting the format from the content.
    /// </summary>
    /// <remarks>
    ///     The stream is read from its current position to its end and is not closed.
    /// </remarks>
    /// <param name="stream">The readable stream.</param>
    /// <returns>The loaded document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM1002 when the content is not JSON, SBM1003 when it is not an SBOM, SBM1004 when its format or
    ///     version is unsupported (naming both), and SBM9001 on an internal error.
    /// </exception>
    public static SbomDocument Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Read(buffer.ToArray(), null);
    }

    /// <summary>
    ///     Saves the document to a stream in a format.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         CycloneDX is written as 1.6 and SPDX as 2.3. Identical documents give byte-identical output on every
    ///         operating system. The stream is written at its current position and is not closed.
    ///     </para>
    ///     <para>
    ///         The returned warnings say what the target format cannot carry, one diagnostic per kind with a count:
    ///         SBM2001 relationship types, SBM2002 relationship comments (no longer returned, decision D59),
    ///         SBM2003 declared licenses beyond the one
    ///         CycloneDX expression, SBM2004 LicenseRef texts inside compound expressions, SBM2005 extra described
    ///         elements, SBM2006 source data the model does not carry, SBM2007 files with several containers,
    ///         SBM2008 mixed dependency scopes, SBM2009 hash algorithms, SBM2010 extra originators, SBM2011 files
    ///         without a SHA-1, SBM2012 file containment of packages written with filesAnalyzed false, SBM2013 extra
    ///         creating organizations, SBM2014 the creation comment, SBM2015 file types, SBM2016 restored source data
    ///         whose element is gone, SBM2017 a signature removed because the document was modified, and SBM2018
    ///         component kinds that SPDX writes as primaryPackagePurpose OTHER. SBM2019 (information) reports data
    ///         components that SPDX writes as OTHER with the kind in the package comment. The information diagnostics
    ///         SBM1103 (SPDX 2.2 to 2.3), SBM1105 (CycloneDX 1.4 or 1.5 to 1.6) and SBM1106 (CycloneDX 1.7 to 1.6) appear only
    ///         when a loaded document is saved in the same format family as it was loaded in; saving it in the other
    ///         family, or saving a generated document, never returns them.
    ///     </para>
    /// </remarks>
    /// <param name="stream">The writable stream.</param>
    /// <param name="format">The format to write.</param>
    /// <returns>
    ///     One diagnostic per kind of data that the format cannot carry (with a count), and information diagnostics
    ///     for version upgrades (SBM1103, SBM1105). Empty when nothing was dropped.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="format"/> is not defined.</exception>
    /// <exception cref="SbomException">Thrown with SBM9001 on an internal error.</exception>
    public IReadOnlyList<SbomDiagnostic> Save(Stream stream, SbomFormat format)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var writer = FormatRegistry.GetWriter(format);

        var diagnostics = new DiagnosticList();
        string json;
        try
        {
            // Canonicalize, derive the identity and write natively from the model with the format's writer adapter
            ModelOrdering.Canonicalize(_model);
            var family = writer.Output.Family;
            var identity = _model.Origin == ModelOrigin.Generated
                ? SbomIdentity.ForGenerated(_model)
                : SbomIdentity.ForLoaded(_model, writer.Output, RevisionDigest.Compute(_model));
            json = writer.Write(_model, identity, diagnostics);
            AddUpgradeDiagnostic(family, diagnostics);
        }
        catch (Exception ex) when (ex is not SbomException)
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InternalError, ex.Message, null, ex);
        }

        JsonOutput.Write(json, stream);
        return diagnostics.ToList();
    }

    /// <summary>
    ///     Saves the document to a file in a format, replacing an existing file.
    /// </summary>
    /// <param name="path">The file path; the folder must exist.</param>
    /// <param name="format">The format to write.</param>
    /// <returns>The diagnostics, as for <see cref="Save(Stream, SbomFormat)"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="format"/> is not defined.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when access to the file is denied.</exception>
    /// <exception cref="SbomException">Thrown with SBM9001 on an internal error.</exception>
    public IReadOnlyList<SbomDiagnostic> Save(string path, SbomFormat format)
    {
        ArgumentNullException.ThrowIfNull(path);

        // Write to memory first, so that a failed save does not leave a truncated file behind
        using var buffer = new MemoryStream();
        var diagnostics = Save(buffer, format);
        File.WriteAllBytes(path, buffer.ToArray());
        return diagnostics;
    }

    /// <summary>
    ///     Writes the Markdown dependency report of the document.
    /// </summary>
    /// <remarks>
    ///     The report lists the direct, shipped dependencies by default, as a table with name, version, license,
    ///     supplier and purl in a deterministic order. A grouped report leaves out the column of the grouped-by field.
    ///     The document is not modified.
    /// </remarks>
    /// <example>
    ///     Write the report of all direct and transitive dependencies, grouped by license.
    ///     <code language="csharp">
    /// using var writer = new StreamWriter("DEPENDENCIES.md");
    /// document.WriteDependencyReport(writer, new SbomReportOptions
    /// {
    ///     GroupBy = SbomReportGrouping.License,
    ///     Dependencies = SbomReportDependencies.All,
    /// });
    /// </code>
    /// </example>
    /// <param name="writer">The writer that receives the Markdown (LF line endings).</param>
    /// <param name="options">The report options.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the heading depth is not 1 to 6.</exception>
    public void WriteDependencyReport(TextWriter writer, SbomReportOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);
        MarkdownReporter.WriteDependencyReport(_model, writer, options);
    }

    /// <summary>
    ///     Writes the Markdown third-party notices of the document.
    /// </summary>
    /// <remarks>
    ///     The notices cover every component that the package redistributes, direct and transitive, with its license
    ///     and copyright statement and each distinct license text once, followed by the components that use it, and
    ///     contain no component version. A license text that a component has of its own (from <c>license-text-file</c>)
    ///     is listed for that component only, apart from the text of the other components with the same identifier; a
    ///     text of a document of SbomMark 0.4.0 that belongs to no component is printed once under its identifier,
    ///     marked as not attributed to a component. There is no
    ///     direct-or-transitive selector (<see cref="SbomNoticesOptions"/> only sets the title and heading depth); the
    ///     <see cref="SbomReportOptions"/> of <see cref="WriteDependencyReport"/> do not apply. The document is not
    ///     modified.
    /// </remarks>
    /// <example>
    ///     Write the third-party notices with a custom title.
    ///     <code language="csharp">
    /// using var writer = new StreamWriter("THIRD-PARTY-NOTICES.md");
    /// document.WriteThirdPartyNotices(writer, new SbomNoticesOptions { Title = "Third-party notices", Depth = 1 });
    /// </code>
    /// </example>
    /// <param name="writer">The writer that receives the Markdown (LF line endings).</param>
    /// <param name="options">The notices options.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the heading depth is not 1 to 6.</exception>
    public void WriteThirdPartyNotices(TextWriter writer, SbomNoticesOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);
        MarkdownReporter.WriteThirdPartyNotices(_model, writer, options);
    }

    /// <summary>
    ///     Applies a decoration file to the document: adds components (with their files and completeness), sets
    ///     suppliers, manufacturers and licenses, reclassifies dependencies, and adds relationships.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The file format is described on <see cref="SbomDecoration"/>. The operations run in a fixed order:
    ///         components, <c>files</c> globs, overrides, relationships. Applying the same decoration twice gives the
    ///         same document as applying it once.
    ///     </para>
    ///     <para>
    ///         An override <c>license</c> sets the declared license and an override <c>concluded-license</c> sets the
    ///         concluded license (with the provenance <c>decoration</c>); the two are independent. Because
    ///         <see cref="ComponentInfo.License"/> reports the concluded license when there is one, an override that
    ///         sets only <c>license</c> does not change it for a component that already has a concluded license, for
    ///         example a package whose license a generator concluded; set <c>concluded-license</c> to change it.
    ///     </para>
    ///     <para>
    ///         An override <c>source</c> and an override <c>description</c> replace the source repository and the
    ///         description of the component, whether they were detected or came from an earlier decoration.
    ///     </para>
    ///     <para>
    ///         Applying a decoration to a loaded document is a revision: the document is identified
    ///         as modified when the decoration changed something, and as unchanged when it did not. The read-only
    ///         view is rebuilt, so <see cref="Components"/> and <see cref="Subject"/> reflect the result; objects of
    ///         <see cref="ComponentInfo"/> that you obtained earlier are not updated, so read them again.
    ///     </para>
    /// </remarks>
    /// <param name="decoration">The decoration, from <see cref="SbomDecoration.Load(string)"/>.</param>
    /// <returns>
    ///     The warnings: SBM4007 for an override that matched nothing and SBM4008 for a glob pattern that matched no
    ///     file. Empty when there are none.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="decoration"/> is null.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4005 for a relationship reference that matches nothing in the document, SBM4006 for a
    ///     component that collides with an existing one, SBM4009 for an override license without text, SBM4011 for a
    ///     hash file that cannot be read, and SBM4012 for a component that takes its license text or copyright from a
    ///     file of the package (<c>license-text-file</c>, <c>copyright-file</c>): a document has no package to read it
    ///     from, so those keys work only while an SBOM is generated. The document is unchanged then.
    /// </exception>
    public IReadOnlyList<SbomDiagnostic> Apply(SbomDecoration decoration)
    {
        ArgumentNullException.ThrowIfNull(decoration);
        try
        {
            var diagnostics = DecorationEngine.Apply(_model, decoration.Data, decoration.SourceName);
            ModelOrdering.Canonicalize(_model);
            (Components, Subject, Authors) = BuildView(_model);
            return diagnostics;
        }
        catch (Exception ex) when (ex is not SbomException)
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InternalError, ex.Message, decoration.SourceName, ex);
        }
    }

    /// <summary>
    ///     Checks the document against conformance profiles and a license policy.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each profile is a set of rules from a published minimum-elements specification, and each failed rule
    ///         gives one finding with the rule's code (SBM70xx NTIA 2021, SBM71xx CISA 2025 draft, SBM72xx BSI
    ///         TR-03183-2), a message with the number of affected components and their names, and the clause of the
    ///         specification in <see cref="SbomDiagnostic.Clause"/>. The BSI profile applies to CycloneDX only: an
    ///         SPDX 2.x document gets SBM7210, because the guideline requires SPDX 3.0.1 or later. The license
    ///         policy gives SBM73xx findings (see <see cref="SbomCheckOptions.LicensePolicyPath"/>). The rule findings
    ///         are warnings; the license policy findings SBM7301 to SBM7303 have error severity but are returned, not
    ///         thrown, so test <see cref="SbomDiagnostic.Severity"/>. By default the component rules examine the
    ///         components that ship only, and one SBM7307 information reports how many components that do not ship
    ///         were skipped (see <see cref="SbomCheckOptions.IncludeExcluded"/>). The findings of a component rule that
    ///         fail only for components that an upstream SBOM describes are reported as SBM7308, SBM7309 or SBM7310 by
    ///         <see cref="SbomCheckOptions.UpstreamConformance"/>. A document that passes everything
    ///         and has no skipped component returns an empty list. A finding that a waiver of the caller
    ///         (<see cref="SbomCheckOptions.Waivers"/>, <see cref="SbomCheckOptions.Decorations"/>) accepts is not returned
    ///         (see <see cref="CheckDetailed"/>, which lists it); a stale or expired waiver of the caller is the warning
    ///         SBM7312 or SBM7313. A waiver that the SBOM itself records accepts nothing. The document is not modified.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Check an SBOM against the NTIA profile and a license policy and fail on errors.
    ///     <code language="csharp">
    /// var findings = document.Check(new SbomCheckOptions
    /// {
    ///     Profiles = ["ntia-2021"],
    ///     LicensePolicyPath = "license-policy.yaml",
    /// });
    /// var failed = findings.Any(f => f.Severity == SbomSeverity.Error);
    /// </code>
    /// </example>
    /// <param name="options">The profiles and the license policy file.</param>
    /// <returns>The findings, ordered by code.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is null.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM7306 when a profile name is not known, SBM7305 when the license policy file is missing or
    ///     invalid, and SBM9001 on an internal error.
    /// </exception>
    public IReadOnlyList<SbomDiagnostic> Check(SbomCheckOptions options) => CheckDetailed(options).Findings;

    /// <summary>
    ///     Checks the document like <see cref="Check"/> and also returns the findings that the caller's waivers accept and
    ///     the waivers that the SBOM records (issue 101).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A check applies only the waivers that its caller supplies: <see cref="SbomCheckOptions.Waivers"/> and the
    ///         <c>waivers</c> of <see cref="SbomCheckOptions.Decorations"/>. A component-level finding for a component for
    ///         which a valid waiver of the rule was supplied is not in <see cref="SbomCheckResult.Findings"/>; it is in
    ///         <see cref="SbomCheckResult.Waived"/>, with the reason, the reviewer and the expiry date. A supplied waiver
    ///         whose <c>until</c> date is before the UTC date of the creation time of the document has expired: the finding
    ///         is in <see cref="SbomCheckResult.Findings"/> again, with a warning SBM7313. A supplied waiver that matches no
    ///         finding of an evaluated rule is the warning SBM7312. The wall clock is never read.
    ///     </para>
    ///     <para>
    ///         A component can also <em>record</em> waivers (CycloneDX component properties
    ///         <c>sbommark:waiver:SBMnnnn</c>, an SPDX package annotation of the same content), which a generation run or
    ///         <see cref="Apply"/> wrote. They are read and listed in <see cref="SbomCheckResult.RecordedWaivers"/> and
    ///         change nothing: a record in an SBOM is the statement of whoever produced it, so a foreign or hand-edited
    ///         SBOM cannot excuse its own findings. The finding stays active, counts for a gate, and the record is never
    ///         stale or expired. To obtain the result of the generation that wrote the SBOM, pass the same decoration and
    ///         waivers in the options.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Check an SBOM with the decoration that generated it, and list what was waived and what is only recorded.
    ///     <code language="csharp">
    /// var result = document.CheckDetailed(new SbomCheckOptions
    /// {
    ///     Profiles = ["bsi-tr-03183-2"],
    ///     Decorations = [SbomDecoration.Load("extras.decoration.yaml")],
    /// });
    /// foreach (var waived in result.Waived)
    /// {
    ///     Console.WriteLine($"{waived.Code} for {waived.Component}: {waived.Reason}");
    /// }
    /// foreach (var recorded in result.RecordedWaivers)
    /// {
    ///     Console.WriteLine($"recorded, not applied: {recorded.Rule} for {recorded.Component}: {recorded.Reason}");
    /// }
    /// var failed = result.Findings.Any(f => f.Severity == SbomSeverity.Error);
    /// </code>
    /// </example>
    /// <param name="options">The profiles, the license policy file and the waivers of the caller.</param>
    /// <returns>The active findings, exactly what <see cref="Check"/> returns, the waived findings and the recorded waivers.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is null.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM7306 when a profile name is not known, SBM7305 when the license policy file is missing or
    ///     invalid, SBM4005, SBM4006 or SBM4009 when a waiver of the caller cannot be applied, and SBM9001 on an internal
    ///     error.
    /// </exception>
    public SbomCheckResult CheckDetailed(SbomCheckOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        try
        {
            // Validate the names and read the policy before any rule runs, so that a bad option fails the whole call
            var profiles = RuleEngine.NormalizeProfiles(options.Profiles);
            var policy = options.LicensePolicyPath == null ? null : LicensePolicy.Load(options.LicensePolicyPath);

            // The waivers of the caller are resolved against this document; the ones that the document records are not
            WaiverEngine.ValidateOptions(options.Waivers, nameof(SbomCheckOptions));
            var supplied = WaiverEngine.Supplied(
                _model,
                options.Waivers,
                [.. options.Decorations.Select(d => (d.Data, d.SourceName))]);

            var evaluation = RuleEngine.EvaluateDetailed(
                _model,
                profiles,
                int.MaxValue,
                options.IncludeExcluded,
                options.UpstreamConformance,
                supplied);
            var findings = new List<SbomDiagnostic>(evaluation.All);
            if (policy != null)
            {
                findings.AddRange(policy.Evaluate(_model, int.MaxValue));
            }

            return new SbomCheckResult(
                [.. findings.OrderBy(d => d.Code, StringComparer.Ordinal)],
                evaluation.AllWaived(),
                evaluation.RecordedWaivers);
        }
        catch (Exception ex) when (ex is not SbomException)
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InternalError, ex.Message, null, ex);
        }
    }

    /// <summary>
    ///     Builds the read-only view of a model.
    /// </summary>
    /// <param name="model">The canonical model.</param>
    /// <returns>The components, the subject and the authors.</returns>
    private static (IReadOnlyList<ComponentInfo> Components, ComponentInfo? Subject, IReadOnlyList<string> Authors) BuildView(
        SbomModel model)
    {
        var infos = model.Components.Values.ToDictionary(c => c.Key, c => new ComponentInfo(c), StringComparer.Ordinal);
        foreach (var info in infos.Values)
        {
            info.SetDependsOn(model.Relationships
                .Where(r => r.Kind == RelationshipKind.DependsOn && r.From == info.Key && infos.ContainsKey(r.To))
                .Select(r => r.To)
                .Distinct(StringComparer.Ordinal)
                .Select(k => infos[k])
                .ToList());
        }

        var subject = model.Subject is { } described ? infos[described.Key] : null;
        var authors = model.Creation.Organizations.Concat(model.Creation.Persons).Select(p => p.Name).ToList();
        return (infos.Values.ToList(), subject, authors);
    }

    /// <summary>
    ///     Detects, reads and wraps a document.
    /// </summary>
    /// <param name="content">The raw content.</param>
    /// <param name="location">The file path for diagnostics, or null for a stream.</param>
    /// <returns>The document.</returns>
    /// <exception cref="SbomException">Thrown with SBM1002 to SBM1004 or SBM9001.</exception>
    private static SbomDocument Read(byte[] content, string? location)
    {
        var detected = FormatDetector.Detect(content);
        var diagnostics = new DiagnosticList();
        try
        {
            // The detector accepts only formats that the registry has a reader for
            var reader = FormatRegistry.FindReader(detected.Format) ??
                         throw new InvalidOperationException("No reader is registered for " + detected.Format + ".");
            var model = reader.Read(detected, diagnostics);
            return new SbomDocument(model, diagnostics.ToList());
        }
        catch (JsonException ex)
        {
            // Valid JSON that does not match the format's data types is not a usable SBOM
            throw DiagnosticCatalog.Exception("SBM1003", ex.Message, location, ex);
        }
        catch (Exception ex) when (ex is not SbomException)
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InternalError, ex.Message, location, ex);
        }
    }

    /// <summary>
    ///     Adds the information diagnostic of a same-family save of an older source version.
    /// </summary>
    /// <param name="family">The family being written.</param>
    /// <param name="diagnostics">The diagnostics.</param>
    private void AddUpgradeDiagnostic(FormatFamily family, DiagnosticList diagnostics)
    {
        if (_model.SourceFormat is not { } source || source.Family != family)
        {
            return;
        }

        if (family == FormatFamily.Spdx && source.Version == "2.2")
        {
            diagnostics.Add("SBM1103", null);
        }
        else if (family == FormatFamily.CycloneDx && source.Version is "1.4" or "1.5")
        {
            diagnostics.Add("SBM1105", null);
        }
        else if (family == FormatFamily.CycloneDx && source.Version == "1.7")
        {
            diagnostics.Add("SBM1106", null);
        }
    }
}
