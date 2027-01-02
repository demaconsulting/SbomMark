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

namespace DemaConsulting.SbomMark;

/// <summary>
///     The catalog of diagnostic codes implemented so far, with their fixed severity and title.
/// </summary>
/// <remarks>
///     The catalog is the single place where a code gets its severity (the Api design's Diagnostic Catalog), so no
///     caller can raise a code with another severity. Stateless and thread-safe.
/// </remarks>
internal static class DiagnosticCatalog
{
    /// <summary>
    ///     SBM9001: An internal error occurred.
    /// </summary>
    internal const string InternalError = "SBM9001";

    /// <summary>
    ///     SBM7305: The license policy file is missing or invalid.
    /// </summary>
    internal const string InvalidLicensePolicy = "SBM7305";

    /// <summary>
    ///     SBM4001: The decoration file was not found or is not valid YAML.
    /// </summary>
    internal const string DecorationFileUnreadable = "SBM4001";

    /// <summary>
    ///     SBM4003: The decoration file has an unknown key or a forbidden YAML construct.
    /// </summary>
    internal const string DecorationUnknownKey = "SBM4003";

    /// <summary>
    ///     SBM4009: A decoration value is invalid.
    /// </summary>
    internal const string InvalidDecorationValue = "SBM4009";

    /// <summary>
    ///     SBM4010: A variable file is missing or not valid.
    /// </summary>
    internal const string InvalidVariableFile = "SBM4010";

    /// <summary>
    ///     SBM4011: A file that a decoration reads the hashes from is missing or cannot be read.
    /// </summary>
    internal const string HashFileUnreadable = "SBM4011";

    /// <summary>
    ///     SBM4012: A file that a decoration takes the license text or the copyright from is not in the package or cannot
    ///     be used.
    /// </summary>
    internal const string TextFileUnusable = "SBM4012";

    /// <summary>
    ///     SBM3001: The assets file is missing or is not a supported version.
    /// </summary>
    internal const string InvalidAssetsFile = "SBM3001";

    /// <summary>
    ///     SBM3024: A detector is not known, or its name is not valid or is used twice.
    /// </summary>
    internal const string InvalidDetectorName = "SBM3024";

    /// <summary>
    ///     SBM3029: An SBOM that a dependency package carries is not valid or too large and was not merged.
    /// </summary>
    internal const string DependencySbomNotMerged = "SBM3029";

    /// <summary>
    ///     SBM3041: An input SBOM or its role is not valid, or the file could not be read.
    /// </summary>
    internal const string InvalidInputSbom = "SBM3041";

    /// <summary>
    ///     SBM3048: A reviewed license conclusion has no package id, no valid license or no reason, or repeats another.
    /// </summary>
    internal const string InvalidLicenseConclusion = "SBM3048";

    /// <summary>
    ///     SBM3036: A packages.config file or the folder of its packages could not be used completely.
    /// </summary>
    internal const string PackagesConfigIncomplete = "SBM3036";

    /// <summary>
    ///     The entries: code to severity and title.
    /// </summary>
    private static readonly SortedDictionary<string, (SbomSeverity Severity, string Title)> Entries =
        new(StringComparer.Ordinal)
        {
            // Input and loading (1xxx)
            ["SBM1001"] = (SbomSeverity.Error, "The SBOM file was not found"),
            ["SBM1002"] = (SbomSeverity.Error, "The input is not valid JSON"),
            ["SBM1003"] = (SbomSeverity.Error, "The input is not an SBOM"),
            ["SBM1004"] = (SbomSeverity.Error, "The SBOM format or version is not supported"),
            ["SBM1101"] = (SbomSeverity.Warning, "Dangling references were dropped"),
            ["SBM1102"] = (SbomSeverity.Warning, "Duplicate element references were renamed"),
            ["SBM1103"] = (SbomSeverity.Info, "An SPDX 2.2 source was written as SPDX 2.3"),
            ["SBM1104"] = (SbomSeverity.Warning, "Invalid license expressions were replaced by NOASSERTION"),
            ["SBM1105"] = (SbomSeverity.Info, "A CycloneDX 1.4 or 1.5 source was written as CycloneDX 1.6"),
            ["SBM1106"] = (SbomSeverity.Info, "A CycloneDX 1.7 source was written as CycloneDX 1.6"),
            ["SBM1107"] = (SbomSeverity.Warning,
                "CycloneDX licenses were not in a valid form (objects mixed with an expression, several expressions, or both in one entry); a component keeps every license and a file keeps its first"),
            ["SBM1108"] = (SbomSeverity.Warning,
                "Recorded conformance waivers of one rule and component conflict; the first is read and the others are kept as unmapped data"),

            // Conversion and writing (2xxx)
            ["SBM2001"] = (SbomSeverity.Warning, "Relationship types that the model cannot represent were dropped"),
            ["SBM2002"] = (SbomSeverity.Warning, "Relationship comments were dropped; CycloneDX has no field for them"),
            ["SBM2003"] = (SbomSeverity.Warning,
                "Declared licenses were dropped under the CycloneDX one-expression rule; the concluded license is kept"),
            ["SBM2004"] = (SbomSeverity.Warning, "LicenseRef texts inside compound expressions were dropped"),
            ["SBM2005"] = (SbomSeverity.Warning, "Extra described elements are not marked as described in CycloneDX"),
            ["SBM2006"] = (SbomSeverity.Warning, "Source data that the model does not carry was dropped"),
            ["SBM2007"] = (SbomSeverity.Warning, "Files with more than one container were nested under the first one"),
            ["SBM2008"] = (SbomSeverity.Warning, "Mixed dependency scopes were collapsed to one scope per component"),
            ["SBM2009"] = (SbomSeverity.Warning, "Hash algorithms that the target format does not support were dropped"),
            ["SBM2010"] = (SbomSeverity.Warning, "Extra originators were dropped; SPDX holds one originator"),
            ["SBM2011"] = (SbomSeverity.Warning, "Files without a SHA-1 hash were dropped; SPDX requires one"),
            ["SBM2012"] = (SbomSeverity.Warning,
                "Packages were written with filesAnalyzed false; their file containment is not written"),
            ["SBM2013"] = (SbomSeverity.Warning, "Extra creating organizations were dropped; CycloneDX holds one"),
            ["SBM2014"] = (SbomSeverity.Warning, "The creation comment was dropped; CycloneDX has no field for it"),
            ["SBM2015"] = (SbomSeverity.Warning, "File types were dropped; CycloneDX has no field for them"),
            ["SBM2016"] = (SbomSeverity.Warning,
                "Restored source data was dropped because the element it refers to is gone"),
            ["SBM2017"] = (SbomSeverity.Warning, "A signature was removed because the document was modified"),
            ["SBM2018"] = (SbomSeverity.Warning,
                "Component kinds that SPDX cannot represent were written as primaryPackagePurpose OTHER"),
            ["SBM2019"] = (SbomSeverity.Info,
                "Data components were written as primaryPackagePurpose OTHER; SPDX has no data purpose and the kind is kept in the package comment"),

            // Generation (3xxx)
            ["SBM3001"] = (SbomSeverity.Error, "The assets file is missing or is not a supported version"),
            ["SBM3002"] = (SbomSeverity.Error,
                "An assets file is not bound to a target framework, or the bound target is not in the file"),
            ["SBM3003"] = (SbomSeverity.Warning, "Packages were not found in the local package folders"),
            ["SBM3004"] = (SbomSeverity.Warning, "Licenses could not be resolved"),
            ["SBM3005"] = (SbomSeverity.Info, "Licenses were mapped from known URLs"),
            ["SBM3006"] = (SbomSeverity.Warning, "The supplier is missing or repeats the package id or the project name of the assets file"),
            ["SBM3007"] = (SbomSeverity.Error, "The payload source is missing or is not a readable archive"),
            ["SBM3008"] = (SbomSeverity.Warning, "The payload is empty"),
            ["SBM3009"] = (SbomSeverity.Error, "The timestamp is invalid"),
            ["SBM3010"] = (SbomSeverity.Warning, "The license of the package is not declared"),
            ["SBM3011"] = (SbomSeverity.Error, "The namespace base is invalid"),
            ["SBM3012"] = (SbomSeverity.Error, "A payload path is unsafe or differs from another only by case"),
            ["SBM3013"] = (SbomSeverity.Info, "Build-only packages were left out of the SBOM"),
            ["SBM3014"] = (SbomSeverity.Warning,
                "The assets graph does not match the packed nuspec: restore is stale or the nuspec is hand-written"),
            ["SBM3015"] = (SbomSeverity.Warning, "License file texts were not found"),
            ["SBM3016"] = (SbomSeverity.Warning, "Shipped binaries and static libraries cannot be attributed to a component"),
            ["SBM3017"] = (SbomSeverity.Warning, "Components have no resolvable version"),
            ["SBM3018"] = (SbomSeverity.Info, "Reduced file-access guarantees were used for package folders on a file system that is not classified as local"),
            ["SBM3019"] = (SbomSeverity.Warning, "A *.deps.json file of the folder could not be read; its components are missing"),
            ["SBM3020"] = (SbomSeverity.Warning, "Links in the folder were not followed and are not part of the payload"),
            ["SBM3021"] = (SbomSeverity.Warning, "A package folder named only by the assets file is not trusted and was skipped"),
            ["SBM3022"] = (SbomSeverity.Warning, "The installer SBOM hashes the payload files, which are not verified against the installed bytes (fallback evidence)"),
            ["SBM3023"] = (SbomSeverity.Info, "The installer SBOM describes the payload folder that is bound into the installer"),
            ["SBM3024"] = (SbomSeverity.Error, "A detector is not known, or its name is not valid or is used twice"),
            ["SBM3025"] = (SbomSeverity.Warning, "A detector reported a problem, or returned data that was skipped"),
            ["SBM3026"] = (SbomSeverity.Error, "A detector failed"),
            ["SBM3027"] = (SbomSeverity.Info, "A detector reported a value that differs from the one that the SBOM keeps"),
            ["SBM3028"] = (SbomSeverity.Warning, "A detector that the selection names cannot apply to the subject or has no evidence, and was ignored"),
            ["SBM3029"] = (SbomSeverity.Warning, "An SBOM that a dependency package carries is not valid or too large and was not merged"),
            ["SBM3030"] = (SbomSeverity.Warning, "An SBOM that a dependency package carries does not describe that package and was not merged"),
            ["SBM3031"] = (SbomSeverity.Info, "Components of the SBOMs that dependency packages carry were left out: build-only ones, and ones that the root of the SBOM does not reach"),
            ["SBM3032"] = (SbomSeverity.Warning, "Reading an SBOM that a dependency package carries, or an input SBOM, reported a problem with its data"),
            ["SBM3033"] = (SbomSeverity.Info, "Reading an SBOM that a dependency package carries, or an input SBOM, reported information, or data that the model has no place for was not merged"),
            ["SBM3034"] = (SbomSeverity.Info, "A standard detector was skipped because the evidence that it reads was not supplied"),
            ["SBM3035"] = (SbomSeverity.Info, "The dependencies of the package come from its nuspec alone, so their completeness is unknown"),
            ["SBM3036"] = (SbomSeverity.Warning, "A packages.config file or the folder of its packages could not be used completely"),
            ["SBM3037"] = (SbomSeverity.Warning, "The folder of a package of packages.config holds another version than the file lists"),
            ["SBM3038"] = (SbomSeverity.Info, "No dependency group of a nuspec matches the target framework of its packages.config entry; the groups were combined"),
            ["SBM3039"] = (SbomSeverity.Info, "How packages are linked was inferred from their content or payload, not declared"),
            ["SBM3040"] = (SbomSeverity.Info, "The folder of the packages of a packages.config file that was read"),
            ["SBM3041"] = (SbomSeverity.Error, "An input SBOM or its role is not valid, or the file could not be read"),
            ["SBM3042"] = (SbomSeverity.Info, "An input SBOM was merged: its root, its role and the components that it added"),
            ["SBM3043"] = (SbomSeverity.Info, "A single-file bundle holds its dependency manifest inside the executable, which is not read; name the project.assets.json of the project to list its dependencies"),
            ["SBM3044"] = (SbomSeverity.Error, "An entry of the published projects has no id, or names a version that is not a package version"),
            ["SBM3045"] = (SbomSeverity.Info, "Licenses of build-only or development components could not be resolved"),
            ["SBM3046"] = (SbomSeverity.Warning, "A reviewed license conclusion names a version or version range that the dependency graph does not resolve, and was not applied"),
            ["SBM3047"] = (SbomSeverity.Warning, "A reviewed license conclusion names a package that is not in the dependency graph"),
            ["SBM3048"] = (SbomSeverity.Error, "A reviewed license conclusion is not valid"),
            ["SBM3049"] = (SbomSeverity.Warning, "A reviewed license conclusion was not applied"),
            ["SBM3050"] = (SbomSeverity.Info, "Components that only the SBOM of a dependency package lists were kept and labeled upstream-asserted"),
            ["SBM3051"] = (SbomSeverity.Error, "The subject license, package URL or home page is not valid"),
            ["SBM3052"] = (SbomSeverity.Warning, "A package that the exclusion list names ships with the package and was kept"),

            // Decoration (4xxx)
            ["SBM4001"] = (SbomSeverity.Error, "The decoration file was not found or is not valid YAML"),
            ["SBM4002"] = (SbomSeverity.Error, "The decoration schema version is not supported"),
            ["SBM4003"] = (SbomSeverity.Error, "The decoration file has an unknown key or a forbidden YAML construct"),
            ["SBM4004"] = (SbomSeverity.Error, "A decoration variable is not defined"),
            ["SBM4005"] = (SbomSeverity.Error, "A decoration reference matches nothing"),
            ["SBM4006"] = (SbomSeverity.Error, "A decoration entry is a duplicate or collides with an existing element"),
            ["SBM4007"] = (SbomSeverity.Info, "A decoration override matched no component"),
            ["SBM4008"] = (SbomSeverity.Warning, "A decoration file pattern matched no file"),
            ["SBM4009"] = (SbomSeverity.Error, "A decoration value is invalid"),
            ["SBM4010"] = (SbomSeverity.Error, "A variable file is missing or not valid"),
            ["SBM4011"] = (SbomSeverity.Error, "A file that a decoration reads the hashes from is missing or cannot be read"),
            ["SBM4012"] = (SbomSeverity.Error, "A file that a decoration takes the license text or the copyright from is not in the package or cannot be used"),
            // Conformance: NTIA 2021 (70xx), CISA 2025 draft (71xx), BSI TR-03183-2 v2.1.0 (72xx), license policy, conformance scope and waivers (73xx).
            // Every rule finding is a warning; the license policy findings that a policy forbids are errors. The findings that
            // only an upstream SBOM causes (SBM7308 to SBM7310) replace the rule code and follow the upstream conformance setting.
            // SBM7312 and SBM7313 report a conformance waiver that is stale or has expired.
            ["SBM7001"] = (SbomSeverity.Warning, "Components have no supplier"),
            ["SBM7002"] = (SbomSeverity.Warning, "Components have no name"),
            ["SBM7003"] = (SbomSeverity.Warning, "Components have no version"),
            ["SBM7004"] = (SbomSeverity.Warning, "Components have no unique identifier (package URL or CPE)"),
            ["SBM7005"] = (SbomSeverity.Warning, "Components are not included by any dependency relationship"),
            ["SBM7006"] = (SbomSeverity.Warning, "The SBOM names no author"),
            ["SBM7007"] = (SbomSeverity.Warning, "The SBOM has no timestamp"),
            ["SBM7008"] = (SbomSeverity.Warning,
                "Components have no dependencies and no statement of whether that is complete (known unknowns)"),
            ["SBM7101"] = (SbomSeverity.Warning, "Components have no hash"),
            ["SBM7102"] = (SbomSeverity.Warning, "Components have no license"),
            ["SBM7103"] = (SbomSeverity.Warning, "The SBOM names no generation tool"),
            ["SBM7104"] = (SbomSeverity.Warning, "The SBOM records no generation context"),
            ["SBM7201"] = (SbomSeverity.Warning, "The SBOM creator has neither an email address nor a URL"),
            ["SBM7202"] = (SbomSeverity.Warning, "The SBOM has no timestamp"),
            ["SBM7203"] = (SbomSeverity.Warning, "Components have no creator with an email address or a URL"),
            ["SBM7204"] = (SbomSeverity.Warning, "Components have no name or no version"),
            ["SBM7205"] = (SbomSeverity.Warning, "Components have no file name"),
            ["SBM7206"] = (SbomSeverity.Warning,
                "Components do not state whether their dependencies or their contents are complete"),
            ["SBM7207"] = (SbomSeverity.Warning, "Components have no distribution (concluded) license"),
            ["SBM7208"] = (SbomSeverity.Warning, "Components have no SHA-512 hash of the deployable form"),
            ["SBM7209"] = (SbomSeverity.Warning,
                "Components lack the executable, archive or structured property"),
            ["SBM7210"] = (SbomSeverity.Warning, "The SBOM format or version is not accepted"),
            ["SBM7211"] = (SbomSeverity.Warning, "The SBOM contains vulnerability data"),
            ["SBM7212"] = (SbomSeverity.Warning, "Components point to a source repository that is not recorded as the source URI"),
            ["SBM7213"] = (SbomSeverity.Warning, "Components have a deployable form without a distribution URI"),
            ["SBM7214"] = (SbomSeverity.Warning, "Components have no original (declared) license expression"),
            ["SBM7215"] = (SbomSeverity.Warning, "Components have no other unique identifier (package URL or CPE)"),
            ["SBM7216"] = (SbomSeverity.Warning, "The SBOM has no SBOM URI (serial number)"),
            ["SBM7301"] = (SbomSeverity.Error, "Components use a denied license"),
            ["SBM7302"] = (SbomSeverity.Error, "Components use a license that the allow list does not permit"),
            ["SBM7303"] = (SbomSeverity.Error, "Components have no license assertion, which the license policy forbids"),
            ["SBM7304"] = (SbomSeverity.Warning, "Components have no license assertion"),
            ["SBM7305"] = (SbomSeverity.Error, "The license policy file is missing or invalid"),
            ["SBM7306"] = (SbomSeverity.Error, "The conformance profile is not known"),
            ["SBM7307"] = (SbomSeverity.Info, "Conformance rules did not evaluate components that do not ship"),
            ["SBM7308"] = (SbomSeverity.Warning,
                "Components that only the SBOM of a dependency package describes fail a conformance rule (upstream data-quality finding)"),
            ["SBM7309"] = (SbomSeverity.Error,
                "Components that only the SBOM of a dependency package describes fail a conformance rule, which the upstream conformance setting forbids"),
            ["SBM7310"] = (SbomSeverity.Info,
                "Upstream data-quality findings were not reported because the upstream conformance setting is ignore"),
            ["SBM7311"] = (SbomSeverity.Error,
                "The conformance gate failed: findings at or above the severity of the conformance fail-on setting"),
            ["SBM7312"] = (SbomSeverity.Warning, "A conformance waiver matches no finding and is stale"),
            ["SBM7313"] = (SbomSeverity.Warning, "A conformance waiver has expired and its finding is reported again"),

            // MSBuild and packaging (5xxx)
            ["SBM5001"] = (SbomSeverity.Error, "The pack produced no .nupkg package"),
            ["SBM5002"] = (SbomSeverity.Warning, "Microsoft.Sbom.Targets is also active in the project"),
            ["SBM5003"] = (SbomSeverity.Warning,
                "A legacy or project identity property conflicts with the package nuspec; the nuspec wins"),
            ["SBM5004"] = (SbomSeverity.Error, "The dotnet host that runs the SbomMark tool was not found"),
            ["SBM5005"] = (SbomSeverity.Error, "The SbomMark tool failed"),
            ["SBM5006"] = (SbomSeverity.Warning, "Foreign _manifest/ entries were kept"),
            ["SBM5007"] = (SbomSeverity.Error, "The package is signed; embed the SBOMs before signing"),
            ["SBM5009"] = (SbomSeverity.Error, "The package is in use by another process"),
            ["SBM5010"] = (SbomSeverity.Info, "A stale temporary file of an earlier run was removed"),
            ["SBM5011"] = (SbomSeverity.Warning,
                "A dead SBOMPackage* property is set; Microsoft.Sbom.Targets ignores it"),
            ["SBM5012"] = (SbomSeverity.Warning,
                "No SBOM was written for the installer: an administrative image needs Windows, and no payload folder was given"),
            ["SBM5013"] = (SbomSeverity.Error, "The SBOM of an installer or of a project output has no subject version, or no payload folder"),
            ["SBM5014"] = (SbomSeverity.Error, "The SBOMs of a project output would be written inside the folder that they describe"),

            // Verification (6xxx)
            ["SBM6001"] = (SbomSeverity.Error, "The package has no embedded SBOM"),
            ["SBM6002"] = (SbomSeverity.Error, "The hash of a file does not match the SBOM"),
            ["SBM6003"] = (SbomSeverity.Error, "The package contains files that the SBOM does not list"),
            ["SBM6004"] = (SbomSeverity.Error, "The SBOM lists files that the package does not contain"),
            ["SBM6005"] = (SbomSeverity.Error, "The embedded CycloneDX and SPDX SBOMs disagree"),

            // Schema validation (8xxx)
            ["SBM8001"] = (SbomSeverity.Error, "The document violates its JSON schema"),
            ["SBM8002"] = (SbomSeverity.Error, "The document is too large or cannot be read for validation"),
            ["SBM8003"] = (SbomSeverity.Error, "No JSON schema is embedded for the format or version"),
            ["SBM8004"] = (SbomSeverity.Error, "An embedded JSON schema resource is missing"),

            // Internal (9xxx)
            ["SBM9001"] = (SbomSeverity.Error, "An internal error occurred"),
        };

    /// <summary>
    ///     Gets the codes in the catalog, in ordinal order.
    /// </summary>
    public static IEnumerable<string> Codes => Entries.Keys;

    /// <summary>
    ///     Gets the fixed severity of a code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The severity.</returns>
    /// <exception cref="ArgumentException">Thrown when the code is not in the catalog.</exception>
    public static SbomSeverity SeverityOf(string code) => Lookup(code).Severity;

    /// <summary>
    ///     Gets the title of a code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The title.</returns>
    /// <exception cref="ArgumentException">Thrown when the code is not in the catalog.</exception>
    public static string TitleOf(string code) => Lookup(code).Title;

    /// <summary>
    ///     Creates a diagnostic for a single finding.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="detail">A detail appended to the title, or null.</param>
    /// <param name="location">The location, or null.</param>
    /// <returns>The diagnostic.</returns>
    /// <exception cref="ArgumentException">Thrown when the code is not in the catalog.</exception>
    public static SbomDiagnostic Create(string code, string? detail, string? location) =>
        Create(code, detail, location, null);

    /// <summary>
    ///     Creates a diagnostic for a single finding that cites a clause of a specification.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="detail">A detail appended to the title, or null.</param>
    /// <param name="location">The location, or null.</param>
    /// <param name="clause">The clause of the specification behind the finding, or null.</param>
    /// <returns>The diagnostic.</returns>
    /// <exception cref="ArgumentException">Thrown when the code is not in the catalog.</exception>
    public static SbomDiagnostic Create(string code, string? detail, string? location, string? clause)
    {
        var (severity, title) = Lookup(code);
        var message = detail == null ? title + "." : string.Format(CultureInfo.InvariantCulture, "{0}: {1}", title, detail);
        return new SbomDiagnostic(code, severity, message, location, clause);
    }

    /// <summary>
    ///     Creates the exception that carries one error diagnostic.
    /// </summary>
    /// <param name="code">The code (an error code).</param>
    /// <param name="detail">A detail appended to the title, or null.</param>
    /// <param name="location">The location, or null.</param>
    /// <param name="innerException">The cause, or null.</param>
    /// <returns>The exception to throw.</returns>
    public static SbomException Exception(string code, string? detail, string? location, Exception? innerException) =>
        new([Create(code, detail, location)], innerException);

    /// <summary>
    ///     Looks up a catalog entry.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The entry.</returns>
    /// <exception cref="ArgumentException">Thrown when the code is not in the catalog.</exception>
    private static (SbomSeverity Severity, string Title) Lookup(string code) =>
        Entries.TryGetValue(code, out var entry)
            ? entry
            : throw new ArgumentException($"The diagnostic code '{code}' is not in the catalog.", nameof(code));
}

/// <summary>
///     Collects the findings of one operation and aggregates them into one diagnostic per code and subject.
/// </summary>
/// <remarks>
///     A save can drop the same kind of data from hundreds of elements; reporting each would flood the build output.
///     The list therefore counts the occurrences per (code, subject) and names up to five examples. Not thread-safe:
///     each operation uses its own list.
/// </remarks>
internal sealed class DiagnosticList
{
    /// <summary>
    ///     The maximum number of example element names in one message.
    /// </summary>
    private const int MaxExamples = 5;

    /// <summary>
    ///     The aggregated findings in order of first occurrence.
    /// </summary>
    private readonly List<Entry> _entries = [];

    /// <summary>
    ///     Gets whether any finding was added.
    /// </summary>
    public bool IsEmpty => _entries.Count == 0;

    /// <summary>
    ///     Adds occurrences of a finding.
    /// </summary>
    /// <param name="code">The catalog code.</param>
    /// <param name="subject">What was affected (for example a data category), or null.</param>
    /// <param name="count">The number of occurrences; values of zero or less are ignored.</param>
    /// <param name="example">An affected element to name in the message, or null.</param>
    /// <exception cref="ArgumentException">Thrown when the code is not in the catalog.</exception>
    public void Add(string code, string? subject, int count, string? example)
    {
        if (count <= 0)
        {
            return;
        }

        // Validate the code now, so that a typo fails where it is made
        _ = DiagnosticCatalog.SeverityOf(code);

        var entry = _entries.Find(e => e.Code == code && e.Subject == subject);
        if (entry == null)
        {
            entry = new Entry(code, subject);
            _entries.Add(entry);
        }

        entry.Count += count;
        if (example != null && entry.Examples.Count < MaxExamples && !entry.Examples.Contains(example))
        {
            entry.Examples.Add(example);
        }
    }

    /// <summary>
    ///     Adds one occurrence of a finding.
    /// </summary>
    /// <param name="code">The catalog code.</param>
    /// <param name="example">An affected element to name in the message, or null.</param>
    public void Add(string code, string? example) => Add(code, null, 1, example);

    /// <summary>
    ///     Creates the diagnostics, ordered by code and subject.
    /// </summary>
    /// <returns>One diagnostic per (code, subject).</returns>
    public IReadOnlyList<SbomDiagnostic> ToList() =>
        _entries
            .OrderBy(e => e.Code, StringComparer.Ordinal)
            .ThenBy(e => e.Subject, StringComparer.Ordinal)
            .Select(e => DiagnosticCatalog.Create(e.Code, e.Describe(), null))
            .ToList();

    /// <summary>
    ///     One aggregated finding.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="subject">The subject, or null.</param>
    private sealed class Entry(string code, string? subject)
    {
        /// <summary>
        ///     Gets the code.
        /// </summary>
        public string Code { get; } = code;

        /// <summary>
        ///     Gets the subject, or null.
        /// </summary>
        public string? Subject { get; } = subject;

        /// <summary>
        ///     Gets or sets the number of occurrences.
        /// </summary>
        public int Count { get; set; }

        /// <summary>
        ///     Gets the example element names.
        /// </summary>
        public List<string> Examples { get; } = [];

        /// <summary>
        ///     Describes the subject, the count and the examples.
        /// </summary>
        /// <returns>The detail text of the message.</returns>
        public string Describe()
        {
            var text = Subject == null
                ? string.Format(CultureInfo.InvariantCulture, "{0} occurrence(s)", Count)
                : string.Format(CultureInfo.InvariantCulture, "{0} ({1} occurrence(s))", Subject, Count);
            return Examples.Count == 0 ? text : text + ", for example " + string.Join(", ", Examples);
        }
    }
}
