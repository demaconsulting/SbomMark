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


using DemaConsulting.SbomMark.Decoration;

namespace DemaConsulting.SbomMark;

/// <summary>
///     A parsed and validated decoration file: the data that cannot be derived from the build inputs, such as bundled
///     third-party tools, corrected suppliers and licenses, and extra relationships.
/// </summary>
/// <remarks>
///     <para>
///         The file is YAML 1.2 (JSON is accepted) under a strict profile: every scalar is a string,
///         and duplicate keys, anchors and aliases, tags, merge keys, complex keys and several documents are rejected.
///         It declares <c>schema: sbommark-decoration/1</c>. Variables written as <c>${name}</c> are substituted
///         inside the parsed scalar values only, so a variable can never change the structure of the file. The file
///         is nested at most 64 levels deep, an alias is rejected without being expanded, and text that is not valid
///         YAML 1.2 (for example a NUL or another control character) is SBM4001 with its line and column.
///     </para>
///     <para>
///         A decoration is applied with <see cref="SbomDocument.Apply(SbomDecoration)"/>, or passed to the generator
///         in <see cref="SbomGenerationOptions.Decoration"/>. Instances are immutable and
///         thread-safe; the same decoration can be applied to several documents.
///     </para>
///     <para>
///         File reference. The top level is a mapping with these keys; any other key is rejected with SBM4003.
///         <c>schema</c> is required and must be <c>sbommark-decoration/1</c> (SBM4002 otherwise).
///         <c>variables</c> is an optional mapping from a name (letters, digits, <c>.</c>, <c>_</c>, <c>-</c>) to a
///         string; <c>${name}</c> in any scalar value outside <c>variables</c> is replaced by the value, the values
///         that the caller passes to <see cref="Load(string, IReadOnlyDictionary{string, string})"/> win over the
///         defaults in the file, an undefined name is SBM4004, and <c>$${</c> writes a literal <c>${</c>.
///         <c>components</c>, <c>overrides</c>, <c>relationships</c> and <c>waivers</c> are optional lists. Every value is a string
///         (write numbers such as versions as plain or quoted text), except <c>dependencies-complete</c>, which is
///         the unquoted word <c>true</c> or <c>false</c>. The operations run in a fixed order (components,
///         <c>files</c> globs, overrides, relationships, waivers), and a failed check changes nothing.
///     </para>
///     <para>
///         <c>components</c> ADD components that the build cannot see (a bundled tool, an SDK, vendored code). The
///         keys of an entry:
///     </para>
///     <list type="bullet">
///         <item><description><c>id</c> (required): a local name of lowercase letters, digits and <c>-</c>, unique in
///         the file, not <c>subject</c>; relationships refer to the component by it.</description></item>
///         <item><description><c>name</c> (required), <c>version</c>, <c>description</c>, <c>copyright</c>,
///         <c>filename</c>.</description></item>
///         <item><description><c>kind</c>: application, library, framework, container, operating-system, device,
///         device-driver, firmware, platform, archive, data or other. <c>data</c> is CycloneDX type <c>data</c>; SPDX
///         2.3 has no data purpose, so SPDX writes OTHER with the kind in the package comment (information
///         SBM2019).</description></item>
///         <item><description><c>supplier</c>, <c>manufacturer</c>, <c>originator</c>: a party (a mapping with exactly
///         one of <c>organization</c> or <c>person</c>, and optionally <c>email</c> and <c>url</c>); <c>supplier</c>
///         may also be the word <c>unknown</c>.</description></item>
///         <item><description><c>license</c>: the DECLARED license, an SPDX expression.
///         <c>concluded-license</c>: the CONCLUDED license, an SPDX expression. <c>license-text</c>: the full text,
///         required when either names a <c>LicenseRef-</c> identifier (and then exactly one such identifier is
///         allowed).</description></item>
///         <item><description><c>license-text-file</c>, <c>copyright-file</c>, <c>copyright-pattern</c>,
///         <c>copyright-line</c>: take the license text and the copyright from files that ship in the package (or in the
///         payload folder), so that the notices carry the real text and the copyright cannot drift from the shipped
///         file. A path is a literal package-relative path with <c>/</c> separators (no wildcard, no <c>..</c>) of a
///         payload file; the file is read when the SBOM is generated, after the package is read, and only when its
///         SHA-256 is the one that the document records for it. <c>license-text-file</c> replaces <c>license-text</c>
///         and gives the text of the one <c>LicenseRef-</c> license, or of the one listed SPDX identifier (for example
///         <c>GPL-2.0-or-later</c>) of the component: the text then goes into the <c>license.text</c> of CycloneDX and
///         the <c>LicenseRef-sbommark-text-</c> entry of SPDX, and into the notices. A text belongs to the component
///         that names the file, not to the other components that have the same identifier: in CycloneDX only the
///         license of that component carries it, and in SPDX each distinct text is one entry, named by the identifier
///         and the first 12 hexadecimal digits of the SHA-256 of the text, that the package of the component names in
///         its comment (<c>sbommark:licenseText</c>); the identifier, for example <c>MIT</c>, stays as written.
///         <c>copyright-file</c> replaces
///         <c>copyright</c>: the copyright is the first line that matches <c>copyright-pattern</c> (a non-backtracking
///         regular expression of at most 256 characters, matched against each line without its surrounding blanks), or
///         the line <c>copyright-line</c> (from 1), or, with neither, the whole file. A file that starts with
///         <c>{\rtf</c> (Pandoc ships <c>COPYING.rtf</c>) is stripped to its text; any other file is UTF-8 text of at
///         most 4 MiB. A file that is not in the package, differs from its hash, is not text, is empty or has no
///         such line is SBM4012; two components that give one <c>LicenseRef-</c> license different texts are SBM4006,
///         while components that give one listed identifier different texts each keep their own.
///         <see cref="SbomDocument.Apply(SbomDecoration)"/> has no package, so these keys are SBM4012 there.</description></item>
///         <item><description><c>homepage</c>, <c>download</c>, <c>source</c>: absolute URLs. <c>purl</c>: a package
///         URL starting with <c>pkg:</c>. <c>cpe</c>: a CPE 2.3 formatted string.</description></item>
///         <item><description><c>hashes</c>: a mapping with <c>sha256</c> (64 hexadecimal characters) and/or
///         <c>sha512</c> (128), or with <c>sha512-file</c> instead of both: the path of a file whose SHA-256 and
///         SHA-512 are computed when the decoration is applied (not when it is loaded), so CI does not have to hash a
///         downloaded archive and pass the digest in. <c>${name}</c> variables work in the path; a relative path is
///         relative to the folder of the decoration file (<see cref="Load(string, IReadOnlyDictionary{string, string})"/>)
///         or to the current folder (<see cref="Parse"/>), and the file may lie outside the package: it is only read and
///         never embedded. A missing or unreadable file is SBM4011 when the decoration is applied; combining
///         <c>sha512-file</c> with <c>sha256</c> or <c>sha512</c> is SBM4009. Hashes can only be given here, not in an
///         override.</description></item>
///         <item><description><c>dependencies-complete</c>: <c>true</c> when the component's own dependencies are all
///         listed, <c>false</c> when they are not.</description></item>
///         <item><description><c>linkage</c>: how the component is linked into the subject: <c>static</c>,
///         <c>dynamic</c> or <c>embedded-source</c>, recorded with the basis <c>declared</c> (decision D36), or
///         <c>none</c>, which records no linkage.</description></item>
///         <item><description><c>files</c>: a list of globs that select payload files of the document by their
///         relative path with <c>/</c> separators (<c>*</c> and <c>?</c> stay inside a folder, <c>**</c> crosses
///         folders, matching is case-sensitive). The selected files move from the subject to this component; a glob
///         that selects nothing is the warning SBM4008.</description></item>
///     </list>
///     <para>
///         The identity of an added component is its purl, or its name and version when it has none; a clash with an
///         existing component is SBM4006. Applying the same decoration again replaces the added components in place.
///     </para>
///     <para>
///         <c>overrides</c> CHANGE components that the document already has (including the subject). Each entry has
///         <c>match</c> (required) and at least one value to set:
///     </para>
///     <list type="bullet">
///         <item><description><c>match</c>: either <c>{ purl: ... }</c> (the same package, ignoring qualifiers) or
///         <c>{ name: ..., version: ... }</c> where <c>name</c> is a case-sensitive glob (<c>*</c>, <c>?</c>,
///         <c>**</c>) and <c>version</c> is optional and exact. An override that matches no component is the warning
///         SBM4007.</description></item>
///         <item><description><c>supplier</c> (a party or <c>unknown</c>) and <c>manufacturer</c> (a
///         party).</description></item>
///         <item><description><c>license</c> sets the DECLARED license; <c>concluded-license</c> sets the CONCLUDED
///         license and records the provenance <c>decoration</c>. A <c>LicenseRef-</c> identifier needs a text that the
///         document or a component of this file already supplies (SBM4009 otherwise).</description></item>
///         <item><description><c>dependencies-complete</c>: <c>true</c> or <c>false</c>.</description></item>
///         <item><description><c>linkage</c>: <c>static</c>, <c>dynamic</c> or <c>embedded-source</c> sets how the
///         component is linked, with the basis <c>declared</c>, and wins over what generation inferred; <c>none</c>
///         removes the linkage that was inferred (a static library that the project does not link, for
///         example).</description></item>
///         <item><description><c>scope</c>: <c>runtime</c>, <c>development</c> or <c>build</c>; reclassifies every
///         dependency edge that points at the component, or adds an edge from the subject when there is
///         none.</description></item>
///         <item><description><c>source</c>: the absolute http, https or git address of the source repository
///         (SBM4009 otherwise); <c>description</c>: a non-empty text. Each replaces the value that generation
///         detected, for example from the package metadata.</description></item>
///     </list>
///     <para>
///         Overrides cannot add hashes, external references or any other value that is not listed; the decoration has
///         no external-reference support at all.
///     </para>
///     <para>
///         <c>relationships</c> ADD edges. The keys of an entry:
///     </para>
///     <list type="bullet">
///         <item><description><c>from</c>, <c>to</c> (required): <c>subject</c> (the component the document
///         describes), the <c>id</c> of a component of this file, or <c>purl:</c> followed by the purl of a component
///         that the document already has. A reference that matches nothing is SBM4005, and relating an element to
///         itself is SBM4009.</description></item>
///         <item><description><c>type</c> (required): <c>contains</c> (the source physically includes the target, for
///         example an embedded resource), <c>depends-on</c> or <c>derived-from</c> (the source was adapted or compiled
///         from the target, which ships as its origin and keeps its own attribution; decision D59). SPDX writes
///         derived-from as <c>DESCENDANT_OF</c>; CycloneDX writes a dependency entry plus the
///         <c>sbommark:derivedFrom</c> property.</description></item>
///         <item><description><c>scope</c>: <c>runtime</c>, <c>development</c> or <c>build</c>, only with
///         <c>depends-on</c>. <c>comment</c>: free text; SPDX writes it as the relationship comment and CycloneDX,
///         which has no comment on a dependency, keeps it in the <c>sbommark:relationshipComments</c> property of the
///         source component (decision D59).</description></item>
///     </list>
///     <para>
///         Edges that already exist are not repeated.
///     </para>
///     <para>
///         <c>waivers</c> ACCEPT conformance findings that cannot be avoided, one rule for one component, and record the
///         acceptance in the SBOM (decision D82, issue 101). The keys of an entry:
///     </para>
///     <list type="bullet">
///         <item><description><c>rule</c> (required): the code of a component-level rule of a conformance profile, for
///         example <c>SBM7001</c>. A rule about the document as a whole, a license policy finding or an unknown code is
///         SBM4009. There are no wildcards.</description></item>
///         <item><description><c>component</c> (required): <c>subject</c>, the <c>id</c> of a component of this file,
///         or <c>purl:</c> followed by the purl of a component that the document has, as in a relationship. A reference
///         that matches nothing is SBM4005.</description></item>
///         <item><description><c>reason</c> (required): why the finding is accepted. A missing or blank reason is
///         SBM4009.</description></item>
///         <item><description><c>reviewed-by</c>: the person or team that reviewed the waiver.
///         <c>until</c>: the last day on which the waiver holds, as <c>yyyy-MM-dd</c> (UTC, inclusive); it is compared
///         with the creation date of the SBOM, never with the wall clock. A waiver that matches no finding is the
///         warning SBM7312, and one that has expired the warning SBM7313; the finding is reported again.
///         </description></item>
///     </list>
///     <para>
///         A waived finding is listed in <see cref="SbomProfileResult.Waived"/> and does not count toward a gate. Two
///         waivers of one rule for one component are SBM4006; an unknown key in an entry is SBM4003.
///     </para>
///     <para>
///         Which license a consumer sees: <see cref="ComponentInfo.License"/> reports the concluded license when
///         there is one and the declared license otherwise. An override that sets only <c>license</c> therefore
///         changes <see cref="ComponentInfo.License"/> only for a component that has no concluded license; set
///         <c>concluded-license</c> as well (or instead) to change what the view reports.
///     </para>
/// </remarks>
/// <example>
///     A complete decoration file with every key. It adds a bundled tool and a proprietary SDK, corrects the supplier
///     and license of a package and of a family of packages, and relates the new components.
///     <code language="yaml">
/// schema: sbommark-decoration/1
/// variables:
///   pandoc-version: "3.9"
/// components:
///   - id: pandoc
///     name: Pandoc
///     version: ${pandoc-version}
///     kind: application
///     supplier: { organization: John MacFarlane, url: "https://pandoc.org" }
///     manufacturer: { organization: John MacFarlane }
///     originator: { person: John MacFarlane, email: jgm@berkeley.edu }
///     license: GPL-2.0-or-later
///     concluded-license: GPL-2.0-or-later
///     copyright: Copyright John MacFarlane
///     description: Universal document converter
///     homepage: "https://pandoc.org"
///     download: "https://github.com/jgm/pandoc/releases"
///     source: "https://github.com/jgm/pandoc"
///     purl: pkg:github/jgm/pandoc@${pandoc-version}
///     cpe: "cpe:2.3:a:pandoc:pandoc:3.9:*:*:*:*:*:*:*"
///     hashes:
///       sha256: "0000000000000000000000000000000000000000000000000000000000000000"
///     filename: pandoc.exe
///     dependencies-complete: false
///     files: [ "tools/pandoc/**" ]
///   - id: acme-sdk
///     name: Acme SDK
///     version: "2.0"
///     license: LicenseRef-acme
///     license-text: The Acme SDK may only be used with Acme products.
/// overrides:
///   - match: { purl: "pkg:nuget/Newtonsoft.Json@13.0.3" }
///     supplier: { organization: Newtonsoft }
///     license: MIT
///     concluded-license: MIT
///     scope: runtime
///   - match: { name: "Microsoft.*" }
///     supplier: { organization: Microsoft Corporation, url: "https://www.microsoft.com" }
///     dependencies-complete: true
/// relationships:
///   - { from: subject, type: depends-on, to: pandoc, scope: build }
///   - { from: subject, type: depends-on, to: acme-sdk }
///   - { from: acme-sdk, type: depends-on, to: "purl:pkg:github/jgm/pandoc@${pandoc-version}", comment: Runs it }
/// waivers:
///   - rule: SBM7001
///     component: acme-sdk
///     reason: The supplier of the SDK cannot be identified.
///     reviewed-by: build-team
///     until: 2027-06-30
/// </code>
///     Load a decoration with a variable value and apply it to a loaded document.
///     <code language="csharp">
/// using DemaConsulting.SbomMark;
///
/// var decoration = SbomDecoration.Load(
///     "sbommark.decoration.yaml",
///     new Dictionary&lt;string, string&gt; { ["pandoc-version"] = "3.9.1" });
///
/// var document = SbomDocument.Load("bom.cdx.json");
/// var warnings = document.Apply(decoration); // SBM4007 and SBM4008 are warnings
/// document.Save("bom.decorated.cdx.json", SbomFormat.CycloneDx);
/// </code>
/// </example>
public sealed class SbomDecoration
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SbomDecoration"/> class.
    /// </summary>
    /// <param name="data">The validated content.</param>
    /// <param name="sourceName">The file name or other name of the source, for diagnostics.</param>
    internal SbomDecoration(DecorationData data, string sourceName)
    {
        Data = data;
        SourceName = sourceName;
    }

    /// <summary>
    ///     Gets the schema version that the file declared (currently always 1).
    /// </summary>
    public int SchemaVersion => Data.SchemaVersion;

    /// <summary>
    ///     Gets the validated content, for the decoration engine.
    /// </summary>
    internal DecorationData Data { get; }

    /// <summary>
    ///     Gets the name of the source, for diagnostics.
    /// </summary>
    internal string SourceName { get; }

    /// <summary>
    ///     Loads a decoration file.
    /// </summary>
    /// <param name="path">The path of the decoration file.</param>
    /// <returns>The decoration.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4001 when the file does not exist or is not valid YAML, SBM4002 for an unsupported schema
    ///     version, SBM4003 for an unknown key or a forbidden YAML construct, SBM4004 for an undefined variable, SBM4005
    ///     for an unknown reference, SBM4006 for a duplicate, and SBM4009 for an invalid value (all with the file, line
    ///     and column where known).
    /// </exception>
    public static SbomDecoration Load(string path) => Load(path, null);

    /// <summary>
    ///     Loads a decoration file with values for its variables.
    /// </summary>
    /// <param name="path">The path of the decoration file.</param>
    /// <param name="variables">
    ///     The values of the <c>${name}</c> variables, which take precedence over the defaults in the file's own
    ///     <c>variables</c> section; or null.
    /// </param>
    /// <returns>The decoration.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="SbomException">Thrown as for <see cref="Load(string)"/>.</exception>
    public static SbomDecoration Load(string path, IReadOnlyDictionary<string, string>? variables)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!File.Exists(path))
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.DecorationFileUnreadable, "the file was not found", path, null);
        }

        return ParseFrom(File.ReadAllText(path), path, variables, Path.GetDirectoryName(Path.GetFullPath(path)));
    }

    /// <summary>
    ///     Reads the values of decoration variables from a JSON file: a flat object of names to strings, or a VersionMark
    ///     capture.
    /// </summary>
    /// <remarks>
    ///     A capture is the file that <c>versionmark --capture</c> writes, <c>{"JobId": "...", "Versions": {"iar":
    ///     "9.60.2", "nuget": "7.3.1"}}</c>: the members of <c>Versions</c> are the variables, so that a version is
    ///     captured from the build and never typed. Any other object is a flat map of names to strings. A name has letters,
    ///     digits, <c>.</c>, <c>_</c> and <c>-</c>; every value is a string. Pass the result to
    ///     <see cref="Load(string, IReadOnlyDictionary{string, string})"/>; merge several files by hand (a later file
    ///     wins) and let a value that the caller gives explicitly win over all of them.
    /// </remarks>
    /// <param name="path">The path of the JSON file.</param>
    /// <returns>The variables by name.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="SbomException">
    ///     Thrown with SBM4010 when the file is missing, larger than 1 MiB, not valid JSON, not one of the two shapes, or
    ///     has an invalid name or a value that is not a string.
    /// </exception>
    public static IReadOnlyDictionary<string, string> LoadVariables(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return VariableFileReader.Read(path);
    }

    /// <summary>
    ///     Parses decoration text.
    /// </summary>
    /// <remarks>
    ///     The format is described on <see cref="SbomDecoration"/>. For example, the text
    ///     <c>"schema: sbommark-decoration/1\noverrides:\n  - { match: { name: 'Acme.*' }, supplier: { organization: Acme } }\n"</c>
    ///     sets the supplier of every component whose name starts with <c>Acme.</c>.
    /// </remarks>
    /// <param name="content">The YAML or JSON text.</param>
    /// <param name="sourceName">The name of the source for diagnostics, for example the file name.</param>
    /// <param name="variables">
    ///     The values of the <c>${name}</c> variables, which take precedence over the defaults in the file's own
    ///     <c>variables</c> section; or null.
    /// </param>
    /// <returns>The decoration.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="content"/> or <paramref name="sourceName"/> is null.
    /// </exception>
    /// <exception cref="SbomException">Thrown as for <see cref="Load(string)"/>, except that SBM4001 reports invalid YAML only.</exception>
    public static SbomDecoration Parse(string content, string sourceName, IReadOnlyDictionary<string, string>? variables) =>
        ParseFrom(content, sourceName, variables, null);

    /// <summary>
    ///     Parses decoration text whose relative <c>sha512-file</c> paths are relative to a folder.
    /// </summary>
    /// <param name="content">The YAML or JSON text.</param>
    /// <param name="sourceName">The name of the source for diagnostics.</param>
    /// <param name="variables">The variable values, or null.</param>
    /// <param name="baseDirectory">The folder of the decoration file, or null for the current folder.</param>
    /// <returns>The decoration.</returns>
    private static SbomDecoration ParseFrom(
        string content,
        string sourceName,
        IReadOnlyDictionary<string, string>? variables,
        string? baseDirectory)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(sourceName);
        try
        {
            return new SbomDecoration(DecorationFileReader.Read(content, sourceName, variables, baseDirectory), sourceName);
        }
        catch (Exception ex) when (ex is not SbomException)
        {
            throw DiagnosticCatalog.Exception(DiagnosticCatalog.InternalError, ex.Message, sourceName, ex);
        }
    }
}
