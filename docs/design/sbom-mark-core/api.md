## Api

![Api Structure](ApiView.svg)

### Overview

The `Api` subsystem is the public surface of SbomMarkCore. It is the only part of the library that SbomMarkMsbuild,
SbomMarkTool and other callers see. It exposes capabilities (load, save, generate, decorate, check, report, embed,
verify, extract) and hides the internal structure: the neutral model, the format adapters and the engines stay
internal, so files, hashes and format library types never become public.

The subsystem owns the public types, the rules for evolving them, and the diagnostic catalog. It does no format
work itself: each public member forwards to the Model, Formats, Generation, Decoration, Packaging, Conformance or
Reporting subsystem. The subsystem contains these units, each with its own unit design document:

- `SbomDocument` (implemented; see *SbomDocument Design*)
- `ComponentInfo` (implemented; see *ComponentInfo Design*)
- `SbomGenerator` (implemented in PR 5, with `SbomGenerationResult`, `SbomGenerationOptions`, `SbomAssetsBinding`,
  `SbomInstallerEvidence`, `SbomReportOptions` with its enumerations, and `SbomNoticesOptions`; see *SbomGenerator
  Design*)
- `SbomDecoration` (implemented in PR 7; see *DecorationFileReader Design*)
- `NupkgSbom` (the public facade of the Packaging subsystem: `Embed`, with `SbomEmbedOptions`, `ReadEmbedded`, `Verify`
  and `Extract`, with `SbomExtractOptions`; implemented; see *NupkgSbom Design*, and *NupkgEmbedder Design*,
  *NupkgVerifier Design* and *NupkgExtractor Design* in the Packaging subsystem for the units behind it)
- `SbomDiagnostic` and `SbomException` (with the enumerations `SbomSeverity` and `SbomFormat`, the internal
  `DiagnosticCatalog` and `DiagnosticList`; implemented, see *SbomDiagnostic Design*)

### Interfaces

The public API sketch follows. The PR comments name the SbomMark PR that adds the member; the other members arrive in
the core library PR (PR 3 and PR 4 for documents and formats, PR 5 for generation and reporting).

PR 3 implements the public types `SbomFormat`, `SbomSeverity`, `SbomDiagnostic`, `SbomException`, `SbomDocument` and
`ComponentInfo` with the members shown, except the `SbomDocument` members marked with a later PR. `SbomException` also
has the three standard exception constructors (`SbomException()`, `SbomException(string)` and
`SbomException(string, Exception)`), which create an exception without diagnostics; the library itself always throws it
with diagnostics. PR 5 adds `SbomGenerator`, `SbomGenerationOptions`, `SbomAssetsBinding`, `SbomGenerationResult`,
`SbomReportOptions` (with `SbomReportGrouping` and `SbomReportDependencies`) and `SbomNoticesOptions`, and the two
`SbomDocument` methods `WriteDependencyReport` and `WriteThirdPartyNotices`. The options of PR 5 are plain data: the
subject kind is a string (`library` by default) because the neutral component kind stays internal, so the enumeration
`SbomComponentKind` of the sketch is not added; the timestamps, the namespace base and the author and manufacturer URLs
are strings; and the generator options hold no folder, MSI, decoration or conformance member yet (the sketch marks them
with the PR that adds them). PR 6 adds `NupkgSbom.Embed` with `SbomEmbedOptions` (the formats, the optional notices and
the cancellation token, which is a member of the options so that the method has no optional parameter), and the two
cross-check members `ExpectedName` and `ExpectedVersion` of `SbomGenerationOptions`. PR 9 adds `NupkgSbom.ReadEmbedded`,
`Verify` (with an overload that takes the `SbomDocument` to check against) and `Extract`, and the options
`PayloadDirectory`, `SubjectName` and `SubjectVersion` of `SbomGenerationOptions` for the SBOM of a folder.
`SbomExtractOptions` (the namespace base of the SPDX file, D72) is the options type of `Extract`, as `SbomEmbedOptions`
is of `Embed`. The class `SbomMarkLibrary` (its `Version` property) is public: SbomMarkTool and SbomMarkMsbuild print
its version (see *SbomMarkLibrary Design*). Every other type of the sketch is planned. `PublicAPI.Unshipped.txt` lists
the implemented public API, so every public change shows in the diff [D15].

```csharp
namespace DemaConsulting.SbomMark;

public enum SbomFormat { CycloneDx = 1, Spdx = 2 }
public enum SbomInstallerEvidence { None = 0, InstalledBytes = 1, PayloadFolder = 2, FallbackFolder = 3 }   // PR 10
public enum SbomSeverity { Info = 0, Warning = 1, Error = 2 }

public sealed class SbomDiagnostic
{
    public string Code { get; }
    public SbomSeverity Severity { get; }
    public string Message { get; }
    public string? Location { get; }
}

public sealed class SbomException : Exception
{
    public SbomException();                                   // standard constructors: no diagnostics
    public SbomException(string message);
    public SbomException(string message, Exception innerException);
    public IReadOnlyList<SbomDiagnostic> Diagnostics { get; }
}

public sealed class SbomDocument
{
    public static SbomDocument Load(string path);
    public static SbomDocument Load(Stream stream);
    public SbomFormat? Format { get; }                       // null for generated documents [D21]
    public string? FormatVersion { get; }
    public DateTimeOffset? Timestamp { get; }
    public IReadOnlyList<string> Authors { get; }
    public ComponentInfo? Subject { get; }
    public IReadOnlyList<ComponentInfo> Components { get; }
    public IReadOnlyList<SbomDiagnostic> LoadDiagnostics { get; }
    public IReadOnlyList<SbomDiagnostic> Save(Stream stream, SbomFormat format);
    public IReadOnlyList<SbomDiagnostic> Save(string path, SbomFormat format);
    public IReadOnlyList<SbomDiagnostic> Apply(SbomDecoration decoration);          // PR 7
    public IReadOnlyList<SbomDiagnostic> Check(SbomCheckOptions options);           // PR 8
    public SbomCheckResult CheckDetailed(SbomCheckOptions options);                 // D82: the findings and the waived findings
    public void WriteDependencyReport(TextWriter writer, SbomReportOptions options);   // PR 5 [D25]
    public void WriteThirdPartyNotices(TextWriter writer, SbomNoticesOptions options);  // PR 5 [D25]
}

public sealed class ComponentInfo
{
    public string Name { get; }
    public string? Version { get; }
    public string? Supplier { get; }
    public string? Purl { get; }
    public string? Cpe { get; }
    public string? License { get; }
    public IReadOnlyList<ComponentInfo> DependsOn { get; }
}

public sealed class SbomGenerationOptions                                           // PR 5
{
    public string? PackagePath { get; init; }             // .nupkg: identity from its nuspec [D10]
    public string? PayloadDirectory { get; init; }        // PR 9: a folder instead of a package (deps.json components)
    public string? SubjectName { get; init; }             // PR 9: required with PayloadDirectory
    public string? SubjectVersion { get; init; }          // PR 9: required with PayloadDirectory
    public string? SubjectLicense { get; init; }          // folder or MSI: SPDX expression; a decoration outranks it [D74]
    public string? SubjectPurl { get; init; }             // folder or MSI: replaces pkg:generic [D74]
    public string? SubjectUrl { get; init; }              // folder or MSI: home page, absolute http or https [D74]
    public SbomInstallerEvidence InstallerEvidence { get; init; } // PR 10: the folder stands for an MSI [D8, D30]
    public string? SubjectKind { get; init; }             // "library" (default; "application" for a DotnetTool package), "application", "framework", ...
    public string? ExpectedName { get; init; }            // cross-checked against the nuspec only, SBM5003 [D10]
    public string? ExpectedVersion { get; init; }         // cross-checked against the nuspec only, SBM5003 [D10]
    public string? Supplier { get; init; }
    public string? Author { get; init; }
    public string? AuthorUrl { get; init; }
    public string? AuthorEmail { get; init; }
    public string? ManufacturerUrl { get; init; }
    public IReadOnlyList<SbomAssetsBinding> Assets { get; init; } = [];
    public IReadOnlyList<string> PublishedProjects { get; init; } = [];   // projects published in one release [D28]
    public bool IncludeBuildDependencies { get; init; } = true;   // build/dev components in the SBOM [D6]
    public IReadOnlyList<string> ExcludedPackages { get; init; } = [];   // package ids left out when they do not ship [D75]
    public bool ExcludeImplicitPackages { get; init; }    // the packages that the SDK adds, left out when they do not ship [D75]
    public bool ConcludeFromDeclared { get; init; }       // [D23]
    public string? Timestamp { get; init; }               // ISO 8601 or epoch seconds; else DeterministicTimestamp,
                                                          // SOURCE_DATE_EPOCH, now [D7]
    public string? DeterministicTimestamp { get; init; }  // NuGet's property value, passed by MSBuild [D7]
    public string? NamespaceBase { get; init; }
    public bool RandomIdentity { get; init; }             // [D8]
    // public IReadOnlyList<string> ConformanceProfiles { get; init; } = ["bsi-tr-03183-2"];   // PR 8 [D22]
    // public bool ConformanceIncludeExcluded { get; init; }                                   // D54, default false
    public SbomUpstreamConformance UpstreamConformance { get; init; }                           // D69, default Warn
    public SbomDecoration? Decoration { get; init; }      // PR 7: applied as step 11 of the pipeline
    public IReadOnlyList<SbomDecoration> Decorations { get; init; } = [];   // PR 14c: applied in order after Decoration [D37, D43]
    public IReadOnlyList<SbomInputSbom> InputSboms { get; init; } = [];     // PR 14c: SBOMs of other tools, with a role [D38, D43]
    public IReadOnlyList<SbomLicenseConclusion> LicenseConclusions { get; init; } = [];   // D54: reviewed conclusions, applied before the decoration
    public IReadOnlyList<SbomWaiver> Waivers { get; init; } = [];                          // D82: conformance waivers, recorded after the decorations
}

public sealed class SbomWaiver                                                      // D82
{
    public string Rule { get; init; } = string.Empty;        // a component-level rule code, for example SBM7001
    public string Component { get; init; } = string.Empty;   // subject, a decoration id, purl:<purl>, or a unique package id
    public string Reason { get; init; } = string.Empty;      // required; becomes one line
    public string? ReviewedBy { get; init; }
    public string? Until { get; init; }                      // yyyy-MM-dd, the last day (UTC, inclusive)
}

public sealed class SbomWaivedFinding                                               // D82
{
    public string Code { get; }
    public SbomSeverity Severity { get; }                    // the severity the finding would have had
    public string Message { get; }                           // the title of the code
    public string? Clause { get; }
    public string Component { get; }                         // the component name
    public string Reason { get; }
    public string? ReviewedBy { get; }
    public string? Until { get; }
}

public sealed class SbomCheckResult                                                 // D82
{
    public IReadOnlyList<SbomDiagnostic> Findings { get; }   // exactly what Check returns
    public IReadOnlyList<SbomWaivedFinding> Waived { get; }  // accepted by the waivers of the caller
    public IReadOnlyList<SbomRecordedWaiver> RecordedWaivers { get; }   // recorded in the SBOM, not applied
}

public sealed class SbomRecordedWaiver                                              // D82: shown, never applied
{
    public string Rule { get; }
    public string Component { get; }                         // the component name
    public string Reason { get; }
    public string? ReviewedBy { get; }
    public string? Until { get; }                            // as recorded
}

public sealed class SbomCheckOptions                                                // the members of D82
{
    public IReadOnlyList<SbomWaiver> Waivers { get; init; } = [];              // the waivers the caller applies to the check
    public IReadOnlyList<SbomDecoration> Decorations { get; init; } = [];     // only their waivers are applied
}

public sealed class SbomLicenseConclusion                                           // D54
{
    public string PackageId { get; init; } = string.Empty;   // compared ignoring letter case
    public string? Version { get; init; }                    // null or empty: every version; a NuGet version otherwise
    public string License { get; init; } = string.Empty;     // an SPDX expression; no NOASSERTION, NONE or LicenseRef-
    public string Reason { get; init; } = string.Empty;      // required; becomes one line
}

public sealed class SbomInputSbom                                                   // PR 14c
{
    public string Path { get; init; } = string.Empty;
    public string? Role { get; init; }     // contained (default), subject, depends-on, static-link, dynamic-link, build-tool
    public string? Scope { get; init; }    // runtime, development or build, for a dependency role
}

public sealed class SbomAssetsBinding                                               // PR 5
{
    public string Path { get; init; } = string.Empty;
    public IReadOnlyList<string> TargetFrameworks { get; init; } = [];
    public string? RuntimeIdentifier { get; init; }
    public bool Bundled { get; init; }                                              // D47
}

public sealed class SbomGenerationResult                                            // PR 5
{
    public SbomDocument Document { get; }
    public IReadOnlyList<SbomDiagnostic> Diagnostics { get; }
    public SbomConformanceSummary Conformance { get; }                              // D80: the conformance diagnostics by profile
}

public sealed class SbomConformanceSummary                                          // D80
{
    public IReadOnlyList<SbomProfileResult> Profiles { get; }
    public IReadOnlyList<SbomDiagnostic> Notes { get; }                             // SBM7307, SBM7310
    public IReadOnlyList<SbomRecordedWaiver> RecordedWaivers { get; }               // D82: recorded and not applied; empty for a generation
}

public sealed class SbomProfileResult                                               // D80
{
    public string Profile { get; }
    public IReadOnlyList<SbomDiagnostic> Findings { get; }
    public int Errors { get; }
    public int Warnings { get; }
    public IReadOnlyList<SbomWaivedFinding> Waived { get; }                         // D82: accepted by waivers of the run; not counted above
}

public static class SbomGenerator                                                   // PR 5
{
    public static SbomGenerationResult Generate(SbomGenerationOptions options);
}

public sealed class SbomDecoration                                                  // PR 7
{
    public static SbomDecoration Load(string path);
    public static SbomDecoration Load(string path, IReadOnlyDictionary<string, string> variables);
    public static SbomDecoration Parse(string content, string sourceName,
        IReadOnlyDictionary<string, string> variables);
    public int SchemaVersion { get; }
}

public static class NupkgSbom
{
    // PR 6; atomic [D19]; the options choose the formats and the optional notices entry [D25]
    public static IReadOnlyList<SbomDiagnostic> Embed(string packagePath, SbomDocument document,
        SbomEmbedOptions options);
    // PR 9 (read-only; the report command reads the package itself)
    public static SbomDocument? ReadEmbedded(string packagePath);
    // PR 9: SBM6001 to SBM6005; the overload checks against a document that the caller supplies
    public static IReadOnlyList<SbomDiagnostic> Verify(string packagePath);
    public static IReadOnlyList<SbomDiagnostic> Verify(string packagePath, SbomDocument document);
    // PR 9; adds the artifact SHA-512 (a revision) [D19]; the SPDX file keeps the embedded namespace base [D72]
    public static IReadOnlyList<SbomDiagnostic> Extract(string packagePath, string outputDirectory,
        IReadOnlyList<SbomFormat> formats);
    // the options choose the namespace base of the SPDX file, as SbomEmbedOptions does for Embed [D72]
    public static IReadOnlyList<SbomDiagnostic> Extract(string packagePath, string outputDirectory,
        IReadOnlyList<SbomFormat> formats, SbomExtractOptions options);
}

public sealed class SbomEmbedOptions                                                // PR 6
{
    public IReadOnlyList<SbomFormat> Formats { get; init; } = [SbomFormat.CycloneDx, SbomFormat.Spdx];
    public SbomNoticesOptions? Notices { get; init; }     // not null: also embed the third-party notices [D25]
    public CancellationToken CancellationToken { get; init; }   // cancels before the package is replaced [D19]
}

public sealed class SbomExtractOptions                                              // D72
{
    public string? NamespaceBase { get; init; }   // SPDX only; null or blank: the embedded base; invalid: SBM3011
}

public sealed class SbomCheckOptions                                                // PR 8
{
    public IReadOnlyList<string> Profiles { get; init; } = [];
    public string? LicensePolicyPath { get; init; }
    public bool IncludeExcluded { get; init; }                                      // D54: also evaluate components that do not ship
    public SbomUpstreamConformance UpstreamConformance { get; init; }               // D69: SBM7308 (default), SBM7309 or SBM7310
}

public enum SbomUpstreamConformance { Warn = 0, Error = 1, Ignore = 2 }             // D69

public enum SbomReportGrouping { None = 0, License = 1, Supplier = 2 }

public enum SbomReportDependencies { Direct = 0, All = 1 }

public sealed class SbomReportOptions                                               // PR 5 [D25]
{
    public int Depth { get; init; } = 1;                  // heading depth of the report
    public string? Title { get; init; }
    public SbomReportGrouping GroupBy { get; init; }
    public bool ThirdPartyOnly { get; init; }             // excludes the subject and first-party components
    // direct dependencies only (default) or direct and transitive
    public SbomReportDependencies Dependencies { get; init; } = SbomReportDependencies.Direct;
    // lists build and development components in a separate section (default false)
    public bool IncludeBuildDependencies { get; init; }
    // adds a Purl column to the tables (default false) [D64]
    public bool IncludePurl { get; init; }
}

public sealed class SbomNoticesOptions                                              // PR 5 [D25]
{
    public int Depth { get; init; } = 1;
    public string? Title { get; init; }
}
```

The rules for the public API:

- There are no optional parameters; options objects carry growth (analyzer rules RS0026 and RS0027).
- `required` and `init` come from the framework.
- The PublicApiAnalyzers rules RS0016, RS0017, RS0026, RS0027, RS0036 and RS0037 are errors. Everything stays in the
  Unshipped API file until 1.0 [D15].
- Verify, report, check and extract are Core capabilities, so files and hashes never become public.
- ApiMark documents the API.
- A document is created by `Load` or by `SbomGenerator.Generate`. Operations that find non-fatal problems return
  their diagnostics; `SbomException` carries diagnostics when an operation cannot produce a result. Every code has a
  fixed severity.
- Dependencies are exposed as references to `ComponentInfo` objects, so cyclic graphs are safe to traverse.
- Generator inputs are data: no MSBuild type appears in the API.
- The format of a loaded SBOM is detected from the JSON content, not from the file name.

### Design

#### Units

- **SbomDocument** (implemented in PR 3; see *SbomDocument Design*): the loaded or generated SBOM. It wraps the internal
  model and keeps the origin state: a generated document has no source format (`Format` is null) until it is saved, and
  a loaded document keeps its source family, version and identity [D21]. `Save` canonicalizes the model, derives the
  identity, and calls the Formats writers; the returned diagnostics report the data dropped for the target format.
  `Apply` (implemented in PR 7) applies a decoration through the Decoration engine and refreshes the read-only view.
  `Check` forwards to Conformance, and so does `CheckDetailed`, which also returns the findings that the waivers of the
  caller accept and lists the waivers that the document records without applying them (decision D82).
  `WriteDependencyReport` and `WriteThirdPartyNotices` (implemented in PR 5) check their arguments and forward to the
  Reporting subsystem, which reads the model and does not change it; they are verified with the Reporting subsystem.
- **ComponentInfo** (implemented in PR 3; see *ComponentInfo Design*): a read-only projection of one component (name,
  version, supplier, purl, cpe, license, and the dependency references). It exposes no internal model type.
- **SbomGenerator** (implemented in PR 5; see *SbomGenerator Design*): the entry point of generation. `Generate`
  validates the options, runs the Generation engine on the inputs, applies the decoration of the options when there is
  one, and returns the document and the diagnostics.
- **SbomGenerationOptions** (implemented in PR 5; documented with `SbomGenerator`): the options data object (with
  `SbomAssetsBinding`). It holds the package, subject, creator, dependency, timestamp, identity and decoration
  settings; the conformance settings are added with that subsystem.
- **SbomDecoration** (implemented in PR 7; see *DecorationFileReader Design*): the parsed decoration file. `Load` and
  `Parse` call the Decoration reader, substitute the variables, and fail with the SBM4001 to SBM4006 and SBM4009
  diagnostics; `Load` resolves a relative `hashes.sha512-file` path against the folder of the file, and the file is read
  when the decoration is applied (SBM4011, D76). `SchemaVersion` reports the schema version.
- **NupkgSbom**: the static package operations. `Embed` writes both SBOMs, and optionally the notices, atomically;
  `ReadEmbedded`, `Verify` and `Extract` read, check and extract the embedded SBOMs. All forward to Packaging.
- **SbomDiagnostic and SbomException** (implemented in PR 3; see *SbomDiagnostic Design*): the coded finding (`Code`,
  `Severity`, `Message`, `Location`, and the `Clause` of a conformance finding) and the exception that carries a list of
  findings. The catalog below defines the codes. The internal `DiagnosticCatalog` creates the findings with their fixed
  severity, and the internal `DiagnosticList` aggregates repeated findings (one finding per code and subject, with a
  count and up to five names); conformance findings will be aggregated the same way.

#### Collaboration

`SbomDocument` calls Formats (load and save), Decoration, Conformance and Reporting (the report and notices methods).
`SbomGenerator` calls Generation. `SbomDecoration` calls Decoration. `NupkgSbom` calls Packaging. All units return
`SbomDiagnostic` lists.

#### Diagnostic Catalog

The format is `SBM` plus four digits [D13], with a fixed severity per code. An information finding is an MSBuild
message. The codes marked *(PR 3)* or *(PR 5)* are implemented in `DiagnosticCatalog` (see *SbomDiagnostic Design*);
SBM1106, SBM2016 and SBM2017 are implemented with the round trip (PR 4), and the other codes with the PRs that raise
them. The numbering is grouped: 1xxx input, 2xxx conversion, 3xxx generation, 4xxx decoration, 5xxx MSBuild and
packaging, 6xxx verification, 7xxx conformance, 8xxx schema validation (written by the tool), 9xxx internal.

The input and loading codes (1xxx):

- **SBM1001 to SBM1004** (error) *(PR 3)*: not found; invalid JSON; not an SBOM; unsupported format or version.
- **SBM1101** (warning) *(PR 3)*: dangling reference dropped.
- **SBM1102** (warning) *(PR 3)*: duplicate `bom-ref` or SPDXID in the input; the later one is renamed [D27].
- **SBM1103** (info) *(PR 3)*: SPDX 2.2 source written as 2.3 (revision).
- **SBM1104** (warning) *(PR 3)*: invalid license expression; the license becomes NOASSERTION.
- **SBM1105** (info) *(PR 3)*: CycloneDX 1.4 or 1.5 source written as 1.6 (revision).
- **SBM1106** (info) *(PR 4)*: CycloneDX 1.7 source written as 1.6 (revision) [D24].
- **SBM1107** (warning): the `licenses` of a CycloneDX component or file mix license objects with an expression, hold
  several expressions, or hold both in one entry, which CycloneDX 1.6 does not allow; a component keeps every license,
  a file keeps its first, and the warning is returned in the load diagnostics [D57].
- **SBM1108** (warning): a loaded SBOM records conflicting conformance waivers for one rule and component (two CycloneDX
  properties of one name with different values, or two SPDX `REVIEW` annotations of the waiver form that say different
  things); the first is read and the other is kept as unmapped data, and the warning is returned in the load
  diagnostics [D82].

The conversion and writing codes (2xxx):

- **SBM2001** (warning) *(PR 3)*: relationship types not representable.
- **SBM2002** (warning) *(PR 3)*: relationship comments dropped (CycloneDX). No longer raised (D59): the CycloneDX
  writer keeps them in a component property.
- **SBM2003** (warning) *(PR 3)*: a license expression dropped under the CycloneDX one-expression rule (the concluded
  expression is kept); not for a conjunction of identifiers, which is written as license objects (D56).
- **SBM2004** (warning) *(PR 3)*: LicenseRef text inside a compound expression dropped (CycloneDX).
- **SBM2005** (warning) *(PR 3)*: extra described elements (CycloneDX).
- **SBM2006** (warning) *(PR 3)*: source-family data dropped (category and count).
- **SBM2007** (warning) *(PR 3)*: element with more than one container.
- **SBM2008** (warning) *(PR 3)*: mixed dependency scopes collapsed (CycloneDX).
- **SBM2009** (warning) *(PR 3)*: hash algorithm not supported by the target format.
- **SBM2010** (warning) *(PR 3)*: extra originators dropped (SPDX).
- **SBM2011** (warning) *(PR 3)*: file without SHA-1 dropped (SPDX).
- **SBM2012** (warning) *(PR 3)*: `filesAnalyzed` false (SPDX).
- **SBM2013** (warning) *(PR 3)*: extra creating organizations (CycloneDX).
- **SBM2014** (warning) *(PR 3)*: creation comment dropped (CycloneDX).
- **SBM2015** (warning) *(PR 3)*: file types dropped (CycloneDX).
- **SBM2016** (warning) *(PR 4)*: restored relationship to a removed element dropped.
- **SBM2017** (warning) *(PR 4)*: signature removed because the document was revised [D21].
- **SBM2018** (warning) *(PR 3)*: component kind not representable in SPDX `primaryPackagePurpose`; written as OTHER.
- **SBM2019** (info): data components written as SPDX OTHER with the kind in the package comment, which the reader
  restores; nothing is lost [D59].

The generation codes (3xxx):

- **SBM3001** (error) *(PR 5)*: the assets file is missing or is not a supported version (3 or 4), or none is bound
  while the restore graph runs, that is, when it is named without an assets file [D34].
- **SBM3002** (error) *(PR 5)*: an assets file is not bound to a target framework, or the bound target (TFM or RID) is
  not in the file [D20].
- **SBM3003** (warning) *(PR 5)*: packages were not found in the local package folders; NOASSERTION metadata.
- **SBM3004** (warning) *(PR 5)*: licenses could not be resolved (unknown URL, or no license information), for a
  component that ships [D50].
- **SBM3005** (info) *(PR 5)*: licenses were mapped from known URLs (concluded, per [D5]).
- **SBM3006** (warning) *(PR 5)*: the supplier is missing or repeats the assembly name or package id [D10].
- **SBM3007** (error) *(PR 5)*: the payload source is missing (no package file, not a zip archive, or no nuspec with an
  id and version).
- **SBM3008** (warning) *(PR 5)*: the payload is empty (no file besides the nuspec).
- **SBM3009** (error) *(PR 5)*: the timestamp is invalid.
- **SBM3010** (warning) *(PR 5)*: the license of the package is not declared.
- **SBM3011** (error) *(PR 5)*: the namespace base is invalid (not an absolute http or https URI, or with a query or
  fragment). Also raised by extract for an invalid namespace base of the SPDX file (`extract --namespace-base`,
  `SbomExtractOptions.NamespaceBase`), before the package is read [D72].
- **SBM3012** (error) *(PR 5)*: a payload path is unsafe or differs from another only by case [D12].
- **SBM3013** (info) *(PR 5)*: build-only packages were left out of the SBOM because `IncludeBuildDependencies` is off,
  or because `ExcludedPackages` or `ExcludeImplicitPackages` names them (names listed) [D6, D75].
- **SBM3014** (warning) *(PR 5)*: the assets graph does not match the packed nuspec: restore is stale or the nuspec is
  hand-written [D20].
- **SBM3015** (warning) *(PR 5)*: license file texts were not found.
- **SBM3016** (warning) *(PR 5)*: shipped binaries, and static libraries outside the `lib/` folder of the package,
  cannot be attributed to a component (they are recorded under the subject) [D6, D39].
- **SBM3017** (warning) *(PR 5)*: components have no resolvable version and are not written with `0.0.0` [D28].
- **SBM3018** (information): reduced file-access guarantees were used for package folders on a file system that is not
  classified as local (a network share, FUSE, the overlay file system of a container); one diagnostic per generation
  names the folders [D12].
- **SBM3019** (warning) *(PR 9)*: a `*.deps.json` file of a folder could not be read; its components are missing.
- **SBM3020** (warning) *(PR 9)*: links in a folder were not followed and are not part of the payload.
- **SBM3021** (warning): a package folder named only by the assets file is not one of the package folders of the NuGet
  configuration of the build, so it was skipped and its packages were not read [D12].
- **SBM3022** (warning) *(PR 10)*: an installer SBOM hashes the payload files, which are not verified against the
  installed bytes (fallback evidence).
- **SBM3023** (info) *(PR 10)*: an installer SBOM describes the payload folder that is bound into the installer.
- **SBM3024** (error) *(PR 12)*: a detector name is not known, or the name of a plugin is not valid, is used twice or is
  the name of a standard detector [D31].
- **SBM3025** (warning) *(PR 12)*: a detector reported a problem (a warning of its result), or returned a component
  without a valid package URL or a dependency that is not a component of the SBOM; that data was skipped [D31].
- **SBM3026** (error) *(PR 12)*: a detector plugin threw an exception [D31].
- **SBM3027** (info) *(PR 12)*: a detector reported a value that differs from the one that the SBOM keeps for the same
  component [D31].
- **SBM3028** (warning) *(PR 12, narrowed in PR 14b and PR 15)*: a detector that the selection names cannot apply (the
  `nuspec` detector for a folder, `project-assets` for a folder without an assets file, `packages-config` without a
  file) and was ignored [D31, D41, D45].
- **SBM3029** (warning) *(PR 13)*: an SBOM in the `_manifest/` folder of a dependency package is not valid JSON or not a
  supported SBOM, is not of the format that its path says, or is larger than the limit, and was not merged [D32].
- **SBM3030** (warning) *(PR 13)*: an SBOM of a dependency package does not describe that package (no root, several
  roots, another root, a package hash or a file hash that differs) and was not merged [D32].
- **SBM3031** (info) *(PR 13)*: components of the SBOMs that dependency packages carry were left out, counted in two
  messages for each package: the build-only ones (an upstream scope, or a nuspec dependency whose assets do not flow to
  a consumer as run-time assets), and the ones that the root of the SBOM does not reach at all [D32, D69]. SBM3027 also
  reports a value of such an SBOM that differs from the one that the SBOM keeps, and SBM3025 a component of it that was
  skipped.
- **SBM3032** (warning) *(PR 13 review)*: reading an SBOM that a dependency package carries reported a warning of the
  format reader (for example an invalid license expression replaced by `NOASSERTION`, SBM1104) [D32].
- **SBM3033** (info) *(PR 13 review)*: reading such an SBOM reported information, or data that the model has no place
  for (counted by kind) was not merged [D32].
- **SBM3034** (info) *(PR 14a)*: a standard detector was skipped because the evidence that it reads was not supplied;
  the restore graph without an assets file, where the `nuspec` detector runs in its place [D34].
- **SBM3035** (info) *(PR 14a)*: the dependencies of the package come from its nuspec alone, so the completeness of its
  dependencies is unknown unless a decoration asserts it [D34].
- **SBM3036** (warning) *(PR 14b)*: a `packages.config` file or the folder of its packages could not be used completely:
  a missing, too large or malformed file, an entry without a valid id or version or that repeats an id with another
  version, a named folder that does not exist, or a package whose list of files was cut off [D35].
- **SBM3037** (warning) *(PR 14b)*: the folder of a package of a `packages.config` file (`nuget install -x` leaves one
  without the version in its name) holds another version than the file lists, so it was not used [D35].
- **SBM3038** (info) *(PR 14b)*: no dependency group of a nuspec matches the target framework of its `packages.config`
  entry and the nuspec has no dependencies outside a group, so the groups were combined and the package is Unknown
  [D35].
- **SBM3039** (info) *(PR 14b)*: the linkage of packages was inferred from their content or payload and not declared;
  each component names the basis in `sbommark:linkageBasis` [D36, D42].
- **SBM3040** (info) *(PR 14b)*: the folder of the packages of a `packages.config` file that was read, and how it was
  found [D35].
- **SBM3041** (error) *(PR 14c)*: an input SBOM or its role is not valid, or the file could not be read: a role or scope
  that is not allowed, a file that is missing, larger than 16 MiB or not a supported SBOM, an SBOM without exactly one
  root, or a root that is the subject under another role [D38, D43]. SBM3032 and SBM3033 also report what the reader
  found in an input SBOM, and SBM3027 a value that differs from the one that the SBOM keeps.
- **SBM3042** (info) *(PR 14c)*: an input SBOM was merged: its file, root and role, the components that it added and the
  build-only and unreached components that it left out [D38, D43].
- **SBM3043** (info) *(PR 15)*: a folder or an installer holds a single-file bundle (an executable with the marker of
  a .NET single-file host and a non-zero offset of the bundle header) and no assets file was named. The bundle keeps its
  deps file inside the executable, so no dependency manifest is read; the message names the executables, and the remedy
  is the `project.assets.json` of the project [D45].
- **SBM3044** (error): an entry of `PublishedProjects` has no id or names a version that is not a package version
  (`id=version`) [D47].
- **SBM3045** (info): the license of a build-only or development component could not be resolved (unknown URL, or no
  license information). The same finding for a component that ships is SBM3004 [D50].
- **SBM3046** (warning): a reviewed license conclusion (`SbomGenerationOptions.LicenseConclusions`) names a version or
  version range that the dependency graph does not resolve; it is stale and was not applied. The message names the
  resolved versions and, for a range, says "outside the reviewed version range" [D54, D55].
- **SBM3047** (warning): a reviewed license conclusion names a package that is not in the dependency graph [D54].
- **SBM3048** (error, thrown before anything is generated): a reviewed license conclusion has no package id, a version
  that is neither a package version nor a valid NuGet version range, no license, a license that is not an SPDX
  expression or names a `LicenseRef-`, a `Declared` license that is not an SPDX expression, no reason, repeats the
  package id and version (range) of another, or has a version range that overlaps another of the package; the exception
  holds one error per conclusion [D54, D55].
- **SBM3049** (warning): a reviewed license conclusion with a `Declared` license was not applied to a component whose
  declared license is not that expression (or that declares no license expression); the message says "declared license
  changed since review: was X, now Y" [D55].
- **SBM3050** (info): components that only the SBOM of a dependency package lists (neither its nuspec nor the restore
  graph does) were kept and labeled `sbommark:delivery=upstream-asserted`, counted on the final model [D69].
- **SBM3051** (error): the subject license of a folder or an MSI is not an SPDX license expression, its package URL is
  not a package URL, or its home page is not an absolute http or https URL [D74].
- **SBM3052** (warning): a package that `ExcludedPackages` names ships with the package (the nuspec declares it or
  reaches it through a dependency, or a payload file belongs to it), so it was kept in the SBOM; the names are listed
  [D75].

The decoration codes (4xxx, errors unless noted), implemented in PR 7:

- **SBM4001**: decoration file not found or invalid YAML.
- **SBM4002**: schema version.
- **SBM4003**: unknown key or forbidden YAML construct.
- **SBM4004**: undefined variable.
- **SBM4005**: unknown reference, or the component of a conformance waiver matches nothing.
- **SBM4006**: duplicate, or a component that collides with an existing element, or a conformance waiver of a rule that
  the component already waives.
- **SBM4007** (info): unmatched override; a decoration file that several projects share matches in some only [D51].
- **SBM4008** (warning): unmatched glob.
- **SBM4009**: invalid value, including an invalid purl, or a `linkage` that is not `static`, `dynamic`,
  `embedded-source` or `none` *(PR 14c)*; or an invalid conformance waiver (an unknown rule or one that cannot be
  waived, no reason, a bad expiry date, a name or a package URL that several components match) [D82].
- **SBM4010** *(PR 14c)*: a variable file is missing, too large, not valid JSON or not of one of its two shapes, or has
  an invalid name or a value that is not a string [D37, D43].
- **SBM4011**: a file that a decoration component reads its hashes from (`hashes.sha512-file`) is missing, is a folder
  or cannot be read when the decoration is applied [D76].
- **SBM4012**: a file that a decoration component takes its license text or copyright from (`license-text-file`,
  `copyright-file`) is not a file of the package, differs from its recorded hash, is too large, is not text, is RTF that
  cannot be read, has no text, or has no line that the pattern or the line number selects; or the decoration is applied
  to a document, which has no package to read the file from [D77].

The MSBuild and packaging codes (5xxx), all implemented in PR 6. SBM5003, SBM5006, SBM5007, SBM5009 and SBM5010 come
from the core library; SBM5001, SBM5002, SBM5004, SBM5005, SBM5011, SBM5012, SBM5013 and SBM5014 come from the MSBuild
extension, which logs them with the same codes (the catalog holds all of them, so there is one place for a severity):

- **SBM5001** (error): no `.nupkg` in the pack output items, or in the package that the nuspec of a `NuspecFile`
  project names (no other guessed path).
- **SBM5002** (warning): `Microsoft.Sbom.Targets` is also active.
- **SBM5003** (warning): legacy or project identity property conflicts with the nuspec; the nuspec wins.
- **SBM5004** (error): no `dotnet` host was found, or the host has no .NET 10 or later runtime.
- **SBM5005** (error): tool failed.
- **SBM5006** (warning): foreign `_manifest/` entries kept.
- **SBM5007** (error): signed package; embed before signing.
- **SBM5009** (error): package in use (lock not acquired) [D19].
- **SBM5010** (info): stale temporary file removed.
- **SBM5011** (warning): a dead `SBOMPackage*` property is set; it does not set the identity, or Microsoft.Sbom.Targets
  does not read it [D10].
- **SBM5012** (warning) *(PR 10)*: no SBOM was written for an installer: an administrative image needs Windows and no
  payload folder was given.
- **SBM5013** (error) *(PR 10, widened in PR 14d)*: an installer or the output of a project has no subject version,
  or `SbomMarkMsiInstallSboms` or the output SBOM has no payload folder.
- **SBM5014** (error) *(PR 14d)*: the SBOMs of the output of a project would be written inside the folder that they
  describe [D44].

The verification codes (6xxx):

- **SBM6001 to SBM6005** (error) *(PR 9)*: verify findings: no SBOM (also raised by extract for a requested format that
  is not embedded); hash mismatch; extra file; missing file; the CycloneDX and SPDX files disagree.

The conformance codes (7xxx, severity per rule):

- **SBM70xx**, NTIA 2021: 7001 supplier; 7002 name; 7003 version; 7004 unique identifier; 7005 dependency
  relationship; 7006 author; 7007 timestamp; 7008 known unknowns.
- **SBM71xx**, CISA 2025 (draft): 7101 hash; 7102 license; 7103 tool name; 7104 generation context.
- **SBM72xx**, BSI TR-03183-2 v2.1.0 (CycloneDX only): 7201 SBOM creator email or URL; 7202 timestamp; 7203 component
  creator email or URL; 7204 name and version; 7205 filename; 7206 dependency and containment completeness; 7207
  distribution (concluded) license; 7208 SHA-512 of the deployable component; 7209 executable, archive and structured;
  7210 format or version not accepted (SPDX 2.x, CycloneDX before 1.6); 7211 vulnerability data present (MUST NOT);
  7212 source URI (if it exists); 7213 deployable URI (if it exists); 7214 original (declared) license (if it exists);
  7215 other unique identifier (if it exists); 7216 SBOM URI (if it exists). The diagnostics cite the clause of the
  guideline (PR 8).
- **SBM73xx** (PR 8), license policy: 7301 (error) denied license; 7302 (error) license not on the allow list; 7303
  (error) and 7304 (warning) no license assertion, as the policy's `noassertion` setting says; 7305 (error) the policy
  file is missing or invalid; 7306 (error) the profile name is not known; 7307 (info) the component rules skipped
  components that do not ship (D54); 7308 (warning), 7309 (error) and 7310 (info) the finding of a rule that only the
  SBOM of a dependency package causes, as the upstream conformance setting says (D69); 7311 (error) the conformance
  gate failed (written by the tool); 7312 (warning) a conformance waiver matches no finding and is stale, and 7313
  (warning) a waiver has expired and its finding is reported again (D82). Every rule finding of the SBM70xx
  to SBM72xx ranges is a warning.

The schema validation codes (8xxx), written by the `validate` command of the tool and never returned by the library
[D81]:

- **SBM8001** (error): the document violates the official JSON schema of its format and version; one error per violation
  (at most 100 are listed) with the location, the kind and the line.
- **SBM8002** (error): the document is larger than 16 MiB, or the schema engine cannot parse it (for example it is
  nested too deeply) or convert a number.
- **SBM8003** (error): no schema is embedded for the format or version (a guard: the command refuses such a version with
  SBM1004 first).
- **SBM8004** (error): an embedded schema resource is missing, which means that the package is damaged.

The internal code (9xxx):

- **SBM9001** (error) *(PR 3)*: internal error.

**Aggregation at generation** [D22]: conformance produces one diagnostic per failed rule, aggregated, with the count and
up to five component names. For example: "SBM7207: 14 components have no distribution (concluded) license: YamlDotNet,
... - set SbomMarkConcludeFromDeclared or decorate".
