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
///         Code areas (the catalog of every code, with its severity and what to do, is on
///         <see cref="Code"/>):
///     </para>
///     <list type="bullet">
///         <item><description>1xxx, loading an SBOM. SBM1001 to SBM1004 are thrown (file not found, not JSON, not an
///         SBOM, unsupported format or version). SBM1101, SBM1102, SBM1104, SBM1107 and SBM1108 are warnings in
///         <see cref="SbomDocument.LoadDiagnostics"/> (dangling references dropped, duplicate references renamed,
///         invalid license expressions replaced by NOASSERTION, a mixed CycloneDX licenses array read whole, conflicting
///         recorded waivers). SBM1103, SBM1105 and SBM1106 are information
///         returned by <c>Save</c> when a document that was loaded in an older version of the same family is saved
///         (SPDX 2.2 as 2.3, CycloneDX 1.4 and 1.5 or 1.7 as 1.6).</description></item>
///         <item><description>2xxx, returned by <c>Save</c>: data that the target format cannot carry was dropped or
///         changed, one warning per kind with a count (SBM2001 to SBM2018: relationship types, extra
///         originators or creating organizations, hash algorithms, file types, mixed dependency scopes and so on, and
///         the information SBM2019 for data components in SPDX; the
///         list is on <see cref="SbomDocument.Save(Stream, SbomFormat)"/>).</description></item>
///         <item><description>3xxx, generation inputs. Thrown: SBM3001 (no assets file bound), SBM3002 (an assets
///         file without target frameworks, or a bound target that the file lacks), SBM3007 (the package or folder is
///         missing, is not a zip archive, or the subject name and version of a folder are missing), SBM3009 (invalid
///         timestamp), SBM3011, SBM3012 and SBM3051 (an invalid subject license, package URL or home page of a folder). Warnings: SBM3003 (a package was not found in the package folders, so its
///         license and supplier are unknown), SBM3004 and SBM3010 (no license), SBM3006 (no supplier), SBM3008 (empty
///         folder), SBM3052 (an excluded package ships and was kept), SBM3014 (the assets graph does not match the nuspec), SBM3016 and SBM3017 (unattributed binaries,
///         unresolved versions), SBM3021 (an untrusted package folder was skipped).</description></item>
///         <item><description>4xxx, decoration files and their application (see <see cref="SbomDecoration"/>).
///         Thrown: SBM4001 (file missing or not YAML), SBM4002 (schema), SBM4003 (unknown key or forbidden YAML),
///         SBM4004 (undefined variable), SBM4005 (a reference matches nothing), SBM4006 (duplicate or collision),
///         SBM4009 (invalid value). Returned: SBM4007 (information: an override matched nothing, as one does in a decoration file that
///         several projects share) and SBM4008 (warning: a glob matched no file).</description></item>
///         <item><description>5xxx, packaging. Thrown: SBM5007 (signed package) and SBM5009 (package in use).
///         Returned: SBM5003 (the expected name or version differs from the nuspec), SBM5006 (foreign
///         <c>_manifest/</c> entries kept), SBM5010 (a stale temporary file was removed).</description></item>
///         <item><description>6xxx, the findings of <see cref="NupkgSbom.Verify(string)"/>: SBM6001 (no embedded
///         SBOM), SBM6002 (a file hash differs), SBM6003 (a file the SBOM does not list), SBM6004 (a listed file is
///         missing), SBM6005 (the CycloneDX and SPDX SBOMs disagree).</description></item>
///         <item><description>7xxx, conformance findings of <see cref="SbomDocument.Check"/> and of the profiles in
///         <see cref="SbomGenerationOptions.ConformanceProfiles"/>: SBM70xx NTIA 2021, SBM71xx CISA 2025 draft,
///         SBM72xx BSI TR-03183-2, SBM73xx license policy. SBM7305 (invalid license policy file) and SBM7306
///         (unknown profile name) are thrown; SBM7307 is information. Each message names the number of affected components and examples; the
///         BSI findings carry the clause in <see cref="Clause"/>.</description></item>
///         <item><description>8xxx, the findings of the <c>validate</c> command of the tool, which the library never
///         returns: SBM8001 (a schema violation), SBM8002 (too large or not readable for validation), SBM8003 (no
///         schema for the version) and SBM8004 (an embedded schema is missing).</description></item>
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
    /// <remarks>
    ///     <para>
    ///         The catalog of every code, with its fixed severity and what to do. "Thrown" means that the code is
    ///         carried by an <see cref="SbomException"/>; the others are returned in diagnostic lists (see the remarks of
    ///         <see cref="SbomDiagnostic"/> for which operations return which severities). A conformance rule
    ///         finding names the number of affected components and examples, and cites its specification clause in
    ///         <see cref="Clause"/>.
    ///     </para>
    ///     <para>
    ///         1xxx, loading and reading an SBOM:
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM1001</c> (error): the SBOM file was not found. Thrown by <c>Load</c>. Check the
    ///         path (an empty path or a folder counts as missing).</description></item>
    ///         <item><description><c>SBM1002</c> (error): the input is not valid JSON. Thrown by <c>Load</c>.
    ///         The message carries the parser position.</description></item>
    ///         <item><description><c>SBM1003</c> (error): the input is JSON but not an SBOM. Thrown by <c>Load</c>.
    ///         </description></item>
    ///         <item><description><c>SBM1004</c> (error): the format or version is not supported (naming both).
    ///         Thrown by <c>Load</c>. Convert the file to CycloneDX 1.4 to 1.7 or SPDX 2.2 or 2.3.</description></item>
    ///         <item><description><c>SBM1101</c> (warning): dangling references were dropped on load. In
    ///         <see cref="SbomDocument.LoadDiagnostics"/>. Fix the producer of the file.</description></item>
    ///         <item><description><c>SBM1102</c> (warning): duplicate element references were renamed on load.
    ///         In <see cref="SbomDocument.LoadDiagnostics"/>.</description></item>
    ///         <item><description><c>SBM1103</c> (info): an SPDX 2.2 source was written as SPDX 2.3. Returned by
    ///         <c>Save</c>. Nothing to do.</description></item>
    ///         <item><description><c>SBM1104</c> (warning): an invalid license expression was replaced by NOASSERTION.
    ///         In <see cref="SbomDocument.LoadDiagnostics"/> or at generation. Fix the license in the source.
    ///         </description></item>
    ///         <item><description><c>SBM1105</c> (info): a CycloneDX 1.4 or 1.5 source was written as 1.6. Returned by
    ///         <c>Save</c>. Nothing to do.</description></item>
    ///         <item><description><c>SBM1106</c> (info): a CycloneDX 1.7 source was written as 1.6. Returned by
    ///         <c>Save</c>. Nothing to do.</description></item>
    ///         <item><description><c>SBM1107</c> (warning): the <c>licenses</c> of a CycloneDX component or file are
    ///         not in a form that CycloneDX 1.6 allows (license objects mixed with an expression, several expressions,
    ///         or a license object and an expression in one entry; it is either license objects or exactly one
    ///         expression). In <see cref="SbomDocument.LoadDiagnostics"/>. A component keeps every license (the
    ///         license objects and the expressions are joined with AND per acknowledgement), so the license
    ///         information is kept; a file has one license, so it keeps its first and the others are counted in the
    ///         SBM2006 data of a save. A later save writes a valid form and reports SBM2003 when the declared and the
    ///         concluded licenses cannot both be written. Fix the producer of the file.
    ///         </description></item>
    ///         <item><description><c>SBM1108</c> (warning): a loaded SBOM records conflicting conformance waivers for one
    ///         rule and component: two CycloneDX properties of one name with different values, or two SPDX
    ///         <c>REVIEW</c> annotations of the waiver form that say different things. In
    ///         <see cref="SbomDocument.LoadDiagnostics"/>. The first record is read (and shown in
    ///         <see cref="SbomCheckResult.RecordedWaivers"/>); the others are kept as unmapped data, so nothing is lost. A
    ///         recorded waiver is never applied by a check, so the conflict changes no finding. Fix the producer of the
    ///         file. An SPDX annotation of another type than <c>REVIEW</c>, with no valid annotator or with no valid date is
    ///         not a recorded waiver and is not reported.
    ///         </description></item>
    ///     </list>
    ///     <para>
    ///         2xxx, data that the target format of <c>Save</c> cannot carry (all warnings, returned by <c>Save</c>;
    ///         one diagnostic per kind with a count; save in the other format if the data matters):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM2001</c> (warning): relationship types that the model cannot represent were
    ///         dropped.</description></item>
    ///         <item><description><c>SBM2002</c> (warning): relationship comments were dropped. No longer returned:
    ///         CycloneDX has no field for a dependency comment, so the writer keeps the comments in the
    ///         <c>sbommark:relationshipComments</c> property of the source component and the reader restores them
    ///         (decision D59); the code is reserved.</description></item>
    ///         <item><description><c>SBM2003</c> (warning): declared licenses were dropped under the CycloneDX
    ///         one-expression rule; the concluded license is kept.</description></item>
    ///         <item><description><c>SBM2004</c> (warning): LicenseRef texts inside compound expressions were dropped.
    ///         </description></item>
    ///         <item><description><c>SBM2005</c> (warning): extra described elements are not marked as described in
    ///         CycloneDX.</description></item>
    ///         <item><description><c>SBM2006</c> (warning): source data that the model does not carry was dropped.
    ///         </description></item>
    ///         <item><description><c>SBM2007</c> (warning): files with more than one container were nested under the
    ///         first one.</description></item>
    ///         <item><description><c>SBM2008</c> (warning): mixed dependency scopes were collapsed to one scope per
    ///         component.</description></item>
    ///         <item><description><c>SBM2009</c> (warning): hash algorithms that the target format does not support
    ///         were dropped.</description></item>
    ///         <item><description><c>SBM2010</c> (warning): extra originators were dropped (SPDX holds one).
    ///         </description></item>
    ///         <item><description><c>SBM2011</c> (warning): files without a SHA-1 hash were dropped (SPDX requires
    ///         one).</description></item>
    ///         <item><description><c>SBM2012</c> (warning): packages were written with filesAnalyzed false; their file
    ///         containment is not written.</description></item>
    ///         <item><description><c>SBM2013</c> (warning): extra creating organizations were dropped (CycloneDX holds
    ///         one).</description></item>
    ///         <item><description><c>SBM2014</c> (warning): the creation comment was dropped (CycloneDX has no field
    ///         for it).</description></item>
    ///         <item><description><c>SBM2015</c> (warning): file types were dropped (CycloneDX has no field for them).
    ///         </description></item>
    ///         <item><description><c>SBM2016</c> (warning): restored source data was dropped because the element it
    ///         refers to is gone.</description></item>
    ///         <item><description><c>SBM2017</c> (warning): a signature was removed because the document was modified.
    ///         </description></item>
    ///         <item><description><c>SBM2018</c> (warning): component kinds that SPDX cannot represent were written as
    ///         primaryPackagePurpose OTHER.</description></item>
    ///         <item><description><c>SBM2019</c> (info): data components were written as primaryPackagePurpose OTHER
    ///         because SPDX has no data purpose; the kind is kept in the package comment and read back, so nothing is
    ///         lost.</description></item>
    ///     </list>
    ///     <para>
    ///         3xxx, generation (<see cref="SbomGenerator.Generate"/>):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM3001</c> (error, thrown): the restore graph runs (it is named in
    ///         <see cref="SbomGenerationOptions.Detectors"/>) and no assets file is bound, or the file is missing or an
    ///         unsupported version. Bind a <c>project.assets.json</c> with <see cref="SbomGenerationOptions.Assets"/>.
    ///         </description></item>
    ///         <item><description><c>SBM3002</c> (error, thrown): an assets binding has no target frameworks, or the
    ///         bound target is not in the file. Name a target framework that the file has.</description></item>
    ///         <item><description><c>SBM3003</c> (warning): packages were not found in the local package folders, so
    ///         their license and supplier are unknown. Restore first, or add the folder to
    ///         <see cref="SbomGenerationOptions.PackageFolders"/>.</description></item>
    ///         <item><description><c>SBM3004</c> (warning): licenses could not be resolved for a component that ships.
    ///         Set them with a decoration override. For a build-only or development component the same finding is the
    ///         information <c>SBM3045</c>.</description></item>
    ///         <item><description><c>SBM3005</c> (info): licenses were mapped from known license URLs.
    ///         </description></item>
    ///         <item><description><c>SBM3006</c> (warning): the supplier is missing or repeats the package id or the project
    ///         name of the assets file (the SDK defaults the authors to the assembly name, which is usually one of them).
    ///         Set <see cref="SbomGenerationOptions.Supplier"/>.</description></item>
    ///         <item><description><c>SBM3007</c> (error, thrown): the package or folder is missing, the package is not a
    ///         readable zip archive (the message names the cause), the package has no nuspec with an id and version, or a
    ///         folder lacks its subject name and version.</description></item>
    ///         <item><description><c>SBM3008</c> (warning): the payload is empty. Expected when a decoration supplies
    ///         all the content.</description></item>
    ///         <item><description><c>SBM3009</c> (error, thrown): the timestamp is invalid. Use ISO 8601 or epoch
    ///         seconds.</description></item>
    ///         <item><description><c>SBM3010</c> (warning): the license of the package is not declared. Set it with a
    ///         decoration override on the subject, or for a folder or an MSI with
    ///         <see cref="SbomGenerationOptions.SubjectLicense"/>; the warning is evaluated before the decoration.</description></item>
    ///         <item><description><c>SBM3011</c> (error, thrown): the namespace base is invalid (an absolute http or
    ///         https URI without query or fragment).</description></item>
    ///         <item><description><c>SBM3012</c> (error, thrown): a payload path is unsafe or differs from another only
    ///         by case.</description></item>
    ///         <item><description><c>SBM3013</c> (info): build-only packages were left out of the SBOM
    ///         (<see cref="SbomGenerationOptions.IncludeBuildDependencies"/>, <see cref="SbomGenerationOptions.ExcludedPackages"/>
    ///         or <see cref="SbomGenerationOptions.ExcludeImplicitPackages"/>).</description></item>
    ///         <item><description><c>SBM3014</c> (warning): the assets graph does not match the packed nuspec: the
    ///         restore is stale, the assets file belongs to another project, or the nuspec is hand-written. Restore
    ///         again and bind the right file.</description></item>
    ///         <item><description><c>SBM3015</c> (warning): license file texts were not found.</description></item>
    ///         <item><description><c>SBM3016</c> (warning): shipped binaries, and static libraries outside the
    ///         <c>lib/</c> folder of the package, cannot be attributed to a component. Name the output assemblies in
    ///         <see cref="SbomGenerationOptions.AssemblyNames"/> or add the component with a decoration; a
    ///         <c>files</c> glob of a decoration component or override that matches the binary attributes it.
    ///         </description></item>
    ///         <item><description><c>SBM3017</c> (warning): components have no resolvable version.</description></item>
    ///         <item><description><c>SBM3018</c> (info): reduced file-access guarantees were used for package folders
    ///         on a file system that is not classified as local.</description></item>
    ///         <item><description><c>SBM3019</c> (warning): a <c>*.deps.json</c> file of the folder could not be read;
    ///         its components are missing.</description></item>
    ///         <item><description><c>SBM3020</c> (warning): links in the folder were not followed and are not part of
    ///         the payload.</description></item>
    ///         <item><description><c>SBM3021</c> (warning): a package folder that only the assets file names is not
    ///         trusted and was skipped. Add it to <see cref="SbomGenerationOptions.PackageFolders"/>, or set
    ///         <see cref="SbomGenerationOptions.TrustAssetsPackageFolders"/> for a file you control.</description></item>
    ///         <item><description><c>SBM3022</c> (warning): an installer SBOM hashes the payload files, which are not
    ///         verified against the installed bytes (fallback evidence).</description></item>
    ///         <item><description><c>SBM3023</c> (info): an installer SBOM describes the payload folder that is bound
    ///         into the installer.</description></item>
    ///         <item><description><c>SBM3024</c> (error, thrown): a detector name in
    ///         <see cref="SbomGenerationOptions.Detectors"/> is not known, or the name of a plugin in
    ///         <see cref="SbomGenerationOptions.DetectorPlugins"/> is not valid, is used twice or is the name of a
    ///         standard detector.</description></item>
    ///         <item><description><c>SBM3025</c> (warning): a detector reported a problem (a warning of its result), or
    ///         returned a component without a valid package URL, or a dependency that is not a component of the SBOM;
    ///         that data was skipped.</description></item>
    ///         <item><description><c>SBM3026</c> (error, thrown): a detector plugin threw an exception; the message
    ///         names the detector.</description></item>
    ///         <item><description><c>SBM3027</c> (info): a detector reported a value (a license, description
    ///         or home page; never a supplier) that differs from the one that the SBOM keeps for the same component. The kept value comes
    ///         from the standard detector or from the earlier detector; the message names both values.
    ///         </description></item>
    ///         <item><description><c>SBM3028</c> (warning): a detector that the selection names cannot apply and was
    ///         ignored: <c>nuspec</c> needs a package, <c>project-assets</c> needs a package or an assets file that the
    ///         options name (a folder or an installer without one), and <c>packages-config</c> needs a
    ///         <c>packages.config</c> file that the options name.</description></item>
    ///         <item><description><c>SBM3029</c> (warning): an SBOM in the <c>_manifest/</c> folder of a dependency
    ///         package could not be read (it is not valid JSON, not a supported SBOM, not of the format that its path
    ///         says, or larger than the limit) and was not merged; generation falls back to the other evidence.
    ///         </description></item>
    ///         <item><description><c>SBM3030</c> (warning): an SBOM that a dependency package carries does not describe
    ///         that package (no root, several roots, a root that is another package, or a package or file hash that
    ///         differs from the restored package) and was not merged.</description></item>
    ///         <item><description><c>SBM3031</c> (info): components of the SBOMs that dependency packages carry were left
    ///         out, counted in two messages: the build-only ones (an SBOM scope or a nuspec dependency whose assets do not
    ///         flow to a consumer as run-time assets), and the ones that the root of the SBOM does not reach at all.
    ///         </description></item>
    ///         <item><description><c>SBM3032</c> (warning): reading an SBOM that a dependency package carries reported a
    ///         warning of the format reader (an invalid license expression replaced by <c>NOASSERTION</c>, dangling or
    ///         duplicate references); the message names the package, the document and the reader code.</description></item>
    ///         <item><description><c>SBM3033</c> (info): reading such an SBOM reported information, or data that the model
    ///         has no place for (counted by kind) was not merged.</description></item>
    ///         <item><description><c>SBM3034</c> (info): a standard detector was skipped because the evidence that it
    ///         reads was not supplied: the restore graph without an assets file (the <c>nuspec</c> detector runs in its
    ///         place).</description></item>
    ///         <item><description><c>SBM3035</c> (info): the dependencies of the package come from its nuspec alone, so
    ///         the completeness of its dependencies is unknown (no SPDX completeness statement, and an <c>unknown</c>
    ///         CycloneDX composition) unless a
    ///         decoration asserts <c>dependencies-complete</c>.</description></item>
    ///         <item><description><c>SBM3036</c> (warning): a <c>packages.config</c> file or the folder of its packages
    ///         could not be used completely: the file is missing, too large or not well-formed, an entry has no valid id
    ///         or version or repeats an id with another version, a named packages folder does not exist, or the list of
    ///         files of a package was cut off.</description></item>
    ///         <item><description><c>SBM3037</c> (warning): the folder of a package of a <c>packages.config</c> file
    ///         (<c>nuget install -x</c> leaves one without the version in its name) holds another version than the file
    ///         lists, so it was not used for that entry.</description></item>
    ///         <item><description><c>SBM3038</c> (info): no dependency group of the nuspec of a package matches the target
    ///         framework of its <c>packages.config</c> entry and the nuspec has no dependencies outside a group, so the
    ///         dependencies of all groups were used and the completeness of the package is unknown.</description></item>
    ///         <item><description><c>SBM3039</c> (info): how a package is linked was inferred, from what the package holds
    ///         or from a payload file that matches one of its files, and not declared; the packages are counted and each
    ///         component says the basis in <c>sbommark:linkageBasis</c>.</description></item>
    ///         <item><description><c>SBM3040</c> (info): the folder of the packages of a <c>packages.config</c> file that
    ///         the run read, and how it was found.</description></item>
    ///         <item><description><c>SBM3041</c> (error, thrown): an input SBOM that the caller named cannot be used: the
    ///         role or scope is not valid, the file is missing, larger than 16 MiB or not a supported SBOM, it describes no
    ///         component or several, or its root is the subject under a role other than <c>subject</c>. A named file is
    ///         evidence, so it never falls back silently.</description></item>
    ///         <item><description><c>SBM3042</c> (info): an input SBOM was merged; the message names the file, its root,
    ///         its role, the number of components that it added and the numbers of build-only and unreached components
    ///         that it left out.</description></item>
    ///         <item><description><c>SBM3043</c> (info): a folder or an installer holds a single-file bundle (a
    ///         <c>dotnet publish -p:PublishSingleFile=true</c> executable) and no assets file was named. The bundle keeps
    ///         its <c>*.deps.json</c> inside the executable, so the folder has no dependency manifest that is read; the
    ///         message names the executables, and the remedy is the <c>project.assets.json</c> of the project
    ///         (<see cref="SbomGenerationOptions.Assets"/>).</description></item>
    ///         <item><description><c>SBM3044</c> (error, thrown): an entry of
    ///         <see cref="SbomGenerationOptions.PublishedProjects"/> has no id or names a version that is not a package
    ///         version (<c>id=version</c>); nothing is guessed.</description></item>
    ///         <item><description><c>SBM3045</c> (info): the license of a build-only or development component could not
    ///         be resolved; nothing of it ships. The same finding for a component that ships is <c>SBM3004</c>.
    ///         </description></item>
    ///         <item><description><c>SBM3046</c> (warning): a reviewed license conclusion
    ///         (<see cref="SbomGenerationOptions.LicenseConclusions"/>) names a version, or a version range, that the
    ///         dependency graph does not resolve. The conclusion is stale (the package changed since the review) and was not
    ///         applied.
    ///         </description></item>
    ///         <item><description><c>SBM3047</c> (warning): a reviewed license conclusion names a package that is not in the
    ///         dependency graph, so the conclusion is unused.</description></item>
    ///         <item><description><c>SBM3048</c> (error, thrown): a reviewed license conclusion has no package id, no
    ///         license, a license that is not an SPDX expression or is a <c>LicenseRef-</c>, a declared license that is not
    ///         an SPDX expression, a version that is neither a version nor a version range, no reason, repeats another
    ///         conclusion of the same package id and version, or has a version range that overlaps another one of the
    ///         package; the message names it. Nothing is generated.
    ///         </description></item>
    ///         <item><description><c>SBM3049</c> (warning): a reviewed license conclusion names a declared license
    ///         (<see cref="SbomLicenseConclusion.Declared"/>) that the package no longer declares, so the review is stale
    ///         ("declared license changed since review: was X, now Y") and the conclusion was not applied to that
    ///         component.</description></item>
    ///         <item><description><c>SBM3050</c> (info): components that only the SBOM of a dependency package lists
    ///         (neither the nuspec of the dependency nor the restore graph does) were kept and labeled
    ///         <c>sbommark:delivery=upstream-asserted</c>, counted.</description></item>
    ///         <item><description><c>SBM3051</c> (error, thrown): the subject license, package URL or home page of a folder
    ///         is not valid: <see cref="SbomGenerationOptions.SubjectLicense"/> is not an SPDX license expression,
    ///         <see cref="SbomGenerationOptions.SubjectPurl"/> is not a package URL, or
    ///         <see cref="SbomGenerationOptions.SubjectUrl"/> is not an absolute http or https URL. The message names
    ///         the option and the value.</description></item>
    ///         <item><description><c>SBM3052</c> (warning): a package that <see cref="SbomGenerationOptions.ExcludedPackages"/>
    ///         names ships with the package (the nuspec declares it or the payload holds its files), so it was kept in
    ///         the SBOM; the message names the package. Shipped content never vanishes from the SBOM.</description></item>
    ///     </list>
    ///     <para>
    ///         4xxx, decoration (see <see cref="SbomDecoration"/>):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM4001</c> (error, thrown): the decoration file was not found or is not valid
    ///         YAML.</description></item>
    ///         <item><description><c>SBM4002</c> (error, thrown): the schema is missing or not
    ///         <c>sbommark-decoration/1</c>.</description></item>
    ///         <item><description><c>SBM4003</c> (error, thrown): an unknown key or a forbidden YAML construct (anchor,
    ///         alias, tag, merge key, duplicate key, second document).</description></item>
    ///         <item><description><c>SBM4004</c> (error, thrown): a <c>${name}</c> variable is not defined.
    ///         </description></item>
    ///         <item><description><c>SBM4005</c> (error, thrown): a relationship reference matches nothing, or
    ///         <c>subject</c> is used in a document without a subject; the component of a waiver matches nothing.
    ///         </description></item>
    ///         <item><description><c>SBM4006</c> (error, thrown): a duplicate component id, or a component that collides
    ///         with an element of the document; a rule that is waived twice for one component.</description></item>
    ///         <item><description><c>SBM4007</c> (info): an override matched no component; a decoration file that several projects share matches in some only.</description></item>
    ///         <item><description><c>SBM4008</c> (warning): a <c>files</c> pattern matched no file.</description></item>
    ///         <item><description><c>SBM4009</c> (error, thrown): an invalid value (the message names the key); a waiver
    ///         with an unknown rule, a rule about the document as a whole or a license policy finding, a missing reason,
    ///         a blank reviewer, an expiry that is not a date, or a name that several components share.
    ///         </description></item>
    ///         <item><description><c>SBM4010</c> (error, thrown): a variable file (<see cref="SbomDecoration.LoadVariables"/>)
    ///         is missing, too large, not valid JSON or not of one of its two shapes, or has an invalid name or a value that
    ///         is not a string.</description></item>
    ///         <item><description><c>SBM4011</c> (error, thrown): a file that a component reads its hashes from
    ///         (<c>hashes.sha512-file</c>) is missing, is a folder or cannot be read when the decoration is applied.
    ///         </description></item>
    ///         <item><description><c>SBM4012</c> (error, thrown): a file that a component takes its license text or
    ///         copyright from (<c>license-text-file</c>, <c>copyright-file</c>) is not a file of the package, differs from
    ///         the hash that the document records for it, is too large, is not text or is RTF that cannot be read, has no
    ///         text, has no line that matches <c>copyright-pattern</c> or has no line <c>copyright-line</c>; or the
    ///         decoration is applied with <see cref="SbomDocument.Apply(SbomDecoration)"/>, which has no package to read
    ///         from. Two components that give one <c>LicenseRef-</c> license two different texts are SBM4006; a listed
    ///         identifier may have a different text for each component.</description></item>
    ///     </list>
    ///     <para>
    ///         5xxx, packaging. The library raises SBM5003, SBM5006, SBM5007, SBM5009 and SBM5010; the others come
    ///         from the MSBuild extension and the tool:
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM5001</c> (error): the pack produced no <c>.nupkg</c> package (MSBuild extension).
    ///         </description></item>
    ///         <item><description><c>SBM5002</c> (warning): Microsoft.Sbom.Targets is also active in the project
    ///         (MSBuild extension).</description></item>
    ///         <item><description><c>SBM5003</c> (warning): the expected name or version differs from the nuspec; the
    ///         nuspec wins.</description></item>
    ///         <item><description><c>SBM5004</c> (error): the dotnet host that runs the SbomMark tool was not found
    ///         (MSBuild extension).</description></item>
    ///         <item><description><c>SBM5005</c> (error): the SbomMark tool failed (MSBuild extension).
    ///         </description></item>
    ///         <item><description><c>SBM5006</c> (warning): foreign <c>_manifest/</c> entries of the package were kept
    ///         by <c>Embed</c>.</description></item>
    ///         <item><description><c>SBM5007</c> (error, thrown): the package is signed; embed the SBOMs before
    ///         signing.</description></item>
    ///         <item><description><c>SBM5009</c> (error, thrown): the package is in use by another process; retry.
    ///         </description></item>
    ///         <item><description><c>SBM5010</c> (info): a stale temporary file of an earlier run was removed.
    ///         </description></item>
    ///         <item><description><c>SBM5011</c> (warning): a dead SBOMPackage* property is set; Microsoft.Sbom.Targets
    ///         ignores it (MSBuild extension).</description></item>
    ///         <item><description><c>SBM5012</c> (warning): no SBOM was written for the installer: an administrative
    ///         image needs Windows, and no payload folder was given (MSBuild extension).</description></item>
    ///         <item><description><c>SBM5013</c> (error): the SBOM of an installer or of the output of a project has no
    ///         subject version, or no payload folder (MSBuild extension).</description></item>
    ///         <item><description><c>SBM5014</c> (error): the SBOMs of the output of a project would be written inside
    ///         the folder that they describe (MSBuild extension).</description></item>
    ///     </list>
    ///     <para>
    ///         6xxx, <see cref="NupkgSbom.Verify(string)"/> (all errors, returned):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM6001</c> (error): the package has no embedded SBOM. Embed one, or verify
    ///         against a document you supply. <c>Extract</c> throws it.</description></item>
    ///         <item><description><c>SBM6002</c> (error): the hash of a file does not match the SBOM; the package was
    ///         changed after the SBOM was made.</description></item>
    ///         <item><description><c>SBM6003</c> (error): the package contains files that the SBOM does not list.
    ///         </description></item>
    ///         <item><description><c>SBM6004</c> (error): the SBOM lists files that the package does not contain.
    ///         </description></item>
    ///         <item><description><c>SBM6005</c> (error): the embedded CycloneDX and SPDX SBOMs disagree.
    ///         </description></item>
    ///     </list>
    ///     <para>
    ///         70xx, NTIA 2021 minimum elements (<c>ntia-2021</c>; all warnings, returned by <c>Check</c> and by
    ///         generation):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM7001</c> (warning): components have no supplier. Set
    ///         <see cref="SbomGenerationOptions.Supplier"/> or a decoration <c>supplier</c>.</description></item>
    ///         <item><description><c>SBM7002</c> (warning): components have no name. Fix the source SBOM.
    ///         </description></item>
    ///         <item><description><c>SBM7003</c> (warning): components have no version. Give added components a
    ///         <c>version</c>.</description></item>
    ///         <item><description><c>SBM7004</c> (warning): components have no unique identifier. Give added components
    ///         a <c>purl</c> or <c>cpe</c>.</description></item>
    ///         <item><description><c>SBM7005</c> (warning): components are not included by any dependency
    ///         relationship. Add a <c>depends-on</c> relationship from the subject.</description></item>
    ///         <item><description><c>SBM7006</c> (warning): the SBOM names no author. Set
    ///         <see cref="SbomGenerationOptions.Author"/>.</description></item>
    ///         <item><description><c>SBM7007</c> (warning): the SBOM has no timestamp. Set
    ///         <see cref="SbomGenerationOptions.Timestamp"/>.</description></item>
    ///         <item><description><c>SBM7008</c> (warning): components have no dependencies and no statement of whether
    ///         that is complete ("known unknowns"). Add <c>dependencies-complete: true</c> (or <c>false</c>) to the
    ///         component in a decoration.</description></item>
    ///     </list>
    ///     <para>
    ///         71xx, CISA 2025 draft additions (<c>cisa-2025</c>; all warnings):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM7101</c> (warning): components have no hash. Give added components
    ///         <c>hashes</c>; for the package itself, <c>NupkgSbom.Extract</c> writes sidecar SBOMs that carry the hash
    ///         of the final package.</description></item>
    ///         <item><description><c>SBM7102</c> (warning): components have no license. Set <c>license</c> in a
    ///         decoration.</description></item>
    ///         <item><description><c>SBM7103</c> (warning): the SBOM names no generation tool. SBOMs that SbomMark
    ///         generates name it; one loaded from another tool may not.</description></item>
    ///         <item><description><c>SBM7104</c> (warning): the SBOM records no generation context (the lifecycle
    ///         phase). SBOMs that SbomMark generates record it.</description></item>
    ///     </list>
    ///     <para>
    ///         72xx, BSI TR-03183-2 v2.1.0 (<c>bsi-tr-03183-2</c>, CycloneDX only; all warnings; the default profile of
    ///         generation):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM7201</c> (warning): the SBOM creator has neither an email address nor a URL. Set
    ///         <see cref="SbomGenerationOptions.AuthorEmail"/> or <see cref="SbomGenerationOptions.AuthorUrl"/>.
    ///         </description></item>
    ///         <item><description><c>SBM7202</c> (warning): the SBOM has no timestamp. Set
    ///         <see cref="SbomGenerationOptions.Timestamp"/>.</description></item>
    ///         <item><description><c>SBM7203</c> (warning): components have no creator with an email address or a URL.
    ///         Set <see cref="SbomGenerationOptions.ManufacturerUrl"/> for the subject, or a decoration
    ///         <c>manufacturer</c> with <c>url</c> or <c>email</c>.</description></item>
    ///         <item><description><c>SBM7204</c> (warning): components have no name or no version.</description></item>
    ///         <item><description><c>SBM7205</c> (warning): components have no file name. Set <c>filename</c> in a
    ///         decoration.</description></item>
    ///         <item><description><c>SBM7206</c> (warning): components do not state whether their dependencies or their
    ///         contents are complete. Set <c>dependencies-complete</c>.</description></item>
    ///         <item><description><c>SBM7207</c> (warning): components have no distribution (concluded) license. Set
    ///         <c>concluded-license</c>, or <see cref="SbomGenerationOptions.ConcludeFromDeclared"/>.</description></item>
    ///         <item><description><c>SBM7208</c> (warning): components have no SHA-512 hash of the deployable form. Set
    ///         <c>hashes.sha512</c>, or use <c>NupkgSbom.Extract</c> for the package. The subject of a generated
    ///         document and of an SBOM that is read from the package that embeds it is exempt, because the package
    ///         cannot hold its own hash.</description></item>
    ///         <item><description><c>SBM7209</c> (warning): components lack the executable, archive or structured
    ///         property that the guideline requires. No decoration key sets it; leave the BSI profile out of
    ///         <see cref="SbomGenerationOptions.ConformanceProfiles"/> when it does not apply.</description></item>
    ///         <item><description><c>SBM7210</c> (warning): the SBOM format or version is not accepted. The guideline
    ///         requires CycloneDX 1.6 or later, so an SPDX 2.x document always gets this; write CycloneDX.
    ///         </description></item>
    ///         <item><description><c>SBM7211</c> (warning): the SBOM contains vulnerability data, which the guideline
    ///         excludes.</description></item>
    ///         <item><description><c>SBM7212</c> (warning): components point to a source repository that is not recorded
    ///         as the source URI. Set <c>source</c> in a decoration.</description></item>
    ///         <item><description><c>SBM7213</c> (warning): components have a deployable form without a distribution
    ///         URI. Set <c>download</c> in a decoration.</description></item>
    ///         <item><description><c>SBM7214</c> (warning): components have no original (declared) license expression.
    ///         Set <c>license</c>.</description></item>
    ///         <item><description><c>SBM7215</c> (warning): components have no other unique identifier (package URL or
    ///         CPE). Set <c>purl</c> or <c>cpe</c>.</description></item>
    ///         <item><description><c>SBM7216</c> (warning): the SBOM has no SBOM URI (serial number). <c>Save</c> writes
    ///         one, so it appears for a loaded document that lacks one.</description></item>
    ///     </list>
    ///     <para>
    ///         73xx, license policy (<see cref="SbomCheckOptions.LicensePolicyPath"/>):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM7301</c> (error, returned): components use a denied license. Replace the
    ///         component, or add an <c>exceptions</c> entry with a reason.</description></item>
    ///         <item><description><c>SBM7302</c> (error, returned): components use a license that the allow list does not
    ///         permit.</description></item>
    ///         <item><description><c>SBM7303</c> (error, returned): components have no license assertion, which the
    ///         policy forbids (<c>noassertion: error</c>). Set the license in a decoration.</description></item>
    ///         <item><description><c>SBM7304</c> (warning): components have no license assertion (the default of
    ///         <c>noassertion</c>).</description></item>
    ///         <item><description><c>SBM7305</c> (error, thrown): the license policy file is missing or invalid.
    ///         </description></item>
    ///         <item><description><c>SBM7306</c> (error, thrown): the conformance profile name is not known (the message
    ///         lists the known names).</description></item>
    ///         <item><description><c>SBM7307</c> (info): the component rules did not evaluate components that
    ///         do not ship (build and development dependencies, CycloneDX <c>scope: excluded</c>); the message gives the
    ///         count and up to five names. Set <see cref="SbomCheckOptions.IncludeExcluded"/> or
    ///         <see cref="SbomGenerationOptions.ConformanceIncludeExcluded"/> to evaluate them.</description></item>
    ///         <item><description><c>SBM7308</c> (warning, returned): the upstream data-quality finding. A component rule
    ///         fails for components that only the SBOM of a dependency package describes (their detector is
    ///         <c>embedded-sbom</c> alone), so the data is missing upstream and SbomMark cannot fill it in. One finding
    ///         per failed rule replaces the rule code (SBM7001 and the like): the message names the rule, the number of
    ///         components and examples, and the SBOMs (<c>upstream: purl path</c>). It is the default of
    ///         <see cref="SbomUpstreamConformance.Warn"/>, and the tool's check does not count it as failing. A
    ///         decoration or another detector that fills the gap resolves it.</description></item>
    ///         <item><description><c>SBM7309</c> (error, returned): the same finding when
    ///         <see cref="SbomUpstreamConformance.Error"/> is set; it fails the check, the generation and the pack.
    ///         </description></item>
    ///         <item><description><c>SBM7310</c> (info): with <see cref="SbomUpstreamConformance.Ignore"/> the upstream
    ///         findings are not reported, and this one information gives their number and the codes of the rules.
    ///         </description></item>
    ///         <item><description><c>SBM7311</c> (error, written by the tool): the conformance gate failed. The tool's
    ///         <c>generate</c> command and the MSBuild property <c>SbomMarkConformanceFailOn</c> ask for it with
    ///         <c>--conformance-fail-on</c>: a finding at or above the severity fails the run after the report file is
    ///         written. The message gives the number of findings. The library does not return it.</description></item>
    ///         <item><description><c>SBM7312</c> (warning, returned): a conformance waiver that the caller supplied
    ///         matches no finding and is stale, for a rule of an evaluated profile. The waiver names a component that
    ///         passes the rule, or that is not evaluated because it does not ship (the message says so). Remove the
    ///         waiver; it is the pressure that keeps waivers from piling up. A waiver that the SBOM only records is
    ///         never stale (it is not evaluated).</description></item>
    ///         <item><description><c>SBM7313</c> (warning, returned): a conformance waiver that the caller supplied has
    ///         expired: the UTC date of the
    ///         creation time of the SBOM is after the <c>until</c> date (or the SBOM has no timestamp to compare). The
    ///         finding it excused is reported again, so the same gap counts twice until the waiver is renewed or removed.
    ///         </description></item>
    ///     </list>
    ///     <para>
    ///         8xxx, schema validation by the <c>validate</c> command of the tool (the command embeds the official JSON
    ///         schemas and applies them with NJsonSchema; the library neither embeds them nor depends on NJsonSchema,
    ///         and never returns these codes):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM8001</c> (error, written by the tool): the document violates the official JSON
    ///         schema of its format and version. One error per violation (at most 100 are listed, and the command
    ///         counts the rest). The message gives the location in the document, for example
    ///         <c>#/components[0].type</c>, the kind of violation and the line. Fix the producer of the
    ///         document.</description></item>
    ///         <item><description><c>SBM8002</c> (error, written by the tool): the document is larger than 16 MiB, or the
    ///         schema engine cannot parse it (for example it is nested too deeply).</description></item>
    ///         <item><description><c>SBM8003</c> (error, written by the tool): no schema is embedded for the format or
    ///         version. It is a guard: every version that SbomMark reads has one.</description></item>
    ///         <item><description><c>SBM8004</c> (error, written by the tool): an embedded schema resource is missing,
    ///         which means the package is damaged; please report it.</description></item>
    ///     </list>
    ///     <para>
    ///         9xxx:
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description><c>SBM9001</c> (error, thrown): an internal error occurred. The inner exception has
    ///         the cause; please report it.</description></item>
    ///     </list>
    /// </remarks>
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
