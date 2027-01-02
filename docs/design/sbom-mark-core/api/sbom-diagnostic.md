### SbomDiagnostic

![Api Structure](ApiView.svg)

#### Purpose

`SbomDiagnostic` is the coded finding of an SbomMark operation. The unit's single responsibility is to define, create
and carry the findings: operations that find non-fatal problems return a list of diagnostics, and an `SbomException`
carries them when an operation cannot produce a result, so callers report the same codes either way. Each code has one
fixed severity, so callers can filter and escalate by code.

The unit is made of tightly coupled types in four files:

- `SbomDiagnostic.cs` — the public sealed class `SbomDiagnostic`.
- `SbomException.cs` — the public sealed exception `SbomException`.
- `SbomFormat.cs` — the public enumerations `SbomFormat` and `SbomSeverity`.
- `DiagnosticCatalog.cs` — the internal static class `DiagnosticCatalog` (the codes with their severity and title)
  and the internal sealed class `DiagnosticList` (the collector that aggregates findings).

#### Data Model

**SbomFormat** (public enumeration): `CycloneDx = 1` (written as CycloneDX 1.6) and `Spdx = 2` (written as SPDX 2.3).
The version written is fixed per family, so the enumeration names only the family.

**SbomSeverity** (public enumeration): `Info = 0` (nothing was lost; an MSBuild message), `Warning = 1` (the
operation completed, but data was dropped or changed) and `Error = 2` (the operation could not produce a result).

**SbomDiagnostic** (public, immutable, thread-safe; internal constructor, so callers receive diagnostics but cannot
create them):

- `Code`: `string` — `SBM` followed by four digits [D13].
- `Severity`: `SbomSeverity` — the fixed severity of the code.
- `Message`: `string` — the human-readable message, which names counts and examples where data was dropped.
- `Location`: `string?` — the file, element or other location the finding refers to, or null.
- `Clause`: `string?` — the clause of the specification behind a conformance finding (for example `BSI TR-03183-2
  v2.1.0, 5.2.2 (Distribution licenses)`), or null for any other diagnostic. `DiagnosticCatalog.Create` has an overload
  that takes the clause.

**SbomException** (public, derived from `Exception`):

- `Diagnostics`: `IReadOnlyList<SbomDiagnostic>` — the diagnostics that explain the failure; at least one when the
  library throws it, empty only when a caller created the exception with a standard constructor.

**DiagnosticCatalog** (internal, static, stateless and thread-safe):

- `Entries`: `SortedDictionary<string, (SbomSeverity Severity, string Title)>` (private, ordinal) — the single place
  where a code gets its severity and title, so no caller can raise a code with another severity.

**DiagnosticList** (internal; not thread-safe, each operation uses its own list):

- `_entries`: `List<Entry>` (private) — the aggregated findings in order of first occurrence. An `Entry` holds the
  `Code`, the `Subject` (what was affected, for example a data category, or null), the `Count` of occurrences and up
  to `MaxExamples` (5) distinct example element names.
- `IsEmpty`: `bool` (derived) — true when no finding was added.

**Catalog entries**: the codes implemented in `DiagnosticCatalog`, with their fixed severities and titles, are:

- **SBM1001** (error): The SBOM file was not found.
- **SBM1002** (error): The input is not valid JSON.
- **SBM1003** (error): The input is not an SBOM.
- **SBM1004** (error): The SBOM format or version is not supported.
- **SBM1101** (warning): Dangling references were dropped.
- **SBM1102** (warning): Duplicate element references were renamed.
- **SBM1103** (info): An SPDX 2.2 source was written as SPDX 2.3.
- **SBM1104** (warning): Invalid license expressions were replaced by NOASSERTION.
- **SBM1105** (info): A CycloneDX 1.4 or 1.5 source was written as CycloneDX 1.6.
- **SBM1106** (info): A CycloneDX 1.7 source was written as CycloneDX 1.6.
- **SBM1107** (warning): CycloneDX licenses were not in a valid form (objects mixed with an expression, several
  expressions, or both in one entry); a component keeps every license and a file keeps its first (D57).
- **SBM1108** (warning): Recorded conformance waivers of one rule and component conflict; the first is read and the
  others are kept as unmapped data (D82).
- **SBM2001** (warning): Relationship types that the model cannot represent were dropped.
- **SBM2002** (warning): Relationship comments were dropped; CycloneDX has no field for them. **Reserved, not
  raised**: the CycloneDX writer keeps the comments in the component property `sbommark:relationshipComments` and the
  reader restores them (D59). The entry stays in the catalog so that the code is never reused for another finding.
- **SBM2003** (warning): Declared licenses were dropped under the CycloneDX one-expression rule; the concluded license
  is kept. A conjunction of identifiers is not affected: it is written as license objects (D56).
- **SBM2004** (warning): LicenseRef texts inside compound expressions were dropped.
- **SBM2005** (warning): Extra described elements are not marked as described in CycloneDX.
- **SBM2006** (warning): Source data that the model does not carry was dropped.
- **SBM2007** (warning): Files with more than one container were nested under the first one.
- **SBM2008** (warning): Mixed dependency scopes were collapsed to one scope per component.
- **SBM2009** (warning): Hash algorithms that the target format does not support were dropped.
- **SBM2010** (warning): Extra originators were dropped; SPDX holds one originator.
- **SBM2011** (warning): Files without a SHA-1 hash were dropped; SPDX requires one.
- **SBM2012** (warning): Packages were written with `filesAnalyzed` false; their file containment is not written.
- **SBM2013** (warning): Extra creating organizations were dropped; CycloneDX holds one.
- **SBM2014** (warning): The creation comment was dropped; CycloneDX has no field for it.
- **SBM2015** (warning): File types were dropped; CycloneDX has no field for them.
- **SBM2016** (warning): Restored source data was dropped because the element it refers to is gone.
- **SBM2017** (warning): A signature was removed because the document was modified.
- **SBM2018** (warning): Component kinds that SPDX cannot represent were written as `primaryPackagePurpose` OTHER.
- **SBM2019** (info): Data components were written as `primaryPackagePurpose` OTHER; SPDX has no data purpose and the
  kind is kept in the package comment (D59).
- **SBM3001** (error): The assets file is missing or is not a supported version.
- **SBM3002** (error): An assets file is not bound to a target framework, or the bound target is not in the file.
- **SBM3003** (warning): Packages were not found in the local package folders.
- **SBM3004** (warning): Licenses could not be resolved (SBM3045, information, for components that do not ship).
- **SBM3005** (info): Licenses were mapped from known URLs.
- **SBM3006** (warning): The supplier is missing or repeats the package id or the project name of the assets file.
- **SBM3007** (error): The payload source is missing or is not a readable archive.
- **SBM3008** (warning): The payload is empty.
- **SBM3009** (error): The timestamp is invalid.
- **SBM3010** (warning): The license of the package is not declared.
- **SBM3011** (error): The namespace base is invalid.
- **SBM3012** (error): A payload path is unsafe or differs from another only by case.
- **SBM3013** (info): Build-only packages were left out of the SBOM (build dependencies are off, or the exclusion list
  or the implicit-package option names them).
- **SBM3014** (warning): The assets graph does not match the packed nuspec: restore is stale or the nuspec is
  hand-written.
- **SBM3015** (warning): License file texts were not found.
- **SBM3016** (warning): Shipped binaries and static libraries cannot be attributed to a component.
- **SBM3017** (warning): Components have no resolvable version.
- **SBM3018** (info): Reduced file-access guarantees were used for package folders on a file system that is not
  classified as local.
- **SBM3019** (warning): A `*.deps.json` file of the folder could not be read; its components are missing.
- **SBM3020** (warning): Links in the folder were not followed and are not part of the payload.
- **SBM3021** (warning): A package folder named only by the assets file is not trusted and was skipped.
- **SBM3022** (warning): The installer SBOM hashes the payload files, which are not verified against the installed
  bytes (fallback evidence).
- **SBM3023** (info): The installer SBOM describes the payload folder that is bound into the installer.
- **SBM3024** (error): A detector is not known, or its name is not valid or is used twice.
- **SBM3025** (warning): A detector reported a problem, or returned data that was skipped.
- **SBM3026** (error): A detector failed.
- **SBM3027** (info): A detector reported a value that differs from the one that the SBOM keeps.
- **SBM3028** (warning): A detector that the selection names cannot apply to the subject or has no evidence, and was
  ignored.
- **SBM3029** (warning): An SBOM that a dependency package carries is not valid or too large and was not merged.
- **SBM3030** (warning): An SBOM that a dependency package carries does not describe that package and was not merged.
- **SBM3031** (info): Components of the SBOMs that dependency packages carry were left out: build-only ones, and ones
  that the root of the SBOM does not reach.
- **SBM3032** (warning): Reading an SBOM that a dependency package carries, or an input SBOM, reported a problem with
  its data.
- **SBM3033** (info): Reading an SBOM that a dependency package carries, or an input SBOM, reported information, or
  data that the model has no place for was not merged.
- **SBM3034** (info): A standard detector was skipped because the evidence that it reads was not supplied.
- **SBM3035** (info): The dependencies of the package come from its nuspec alone, so their completeness is unknown.
- **SBM3036** (warning): A `packages.config` file or the folder of its packages could not be used completely.
- **SBM3037** (warning): The folder of a package of `packages.config` holds another version than the file lists.
- **SBM3038** (info): No dependency group of a nuspec matches the target framework of its `packages.config` entry; the
  groups were combined.
- **SBM3039** (info): How packages are linked was inferred from their content or payload, not declared.
- **SBM3040** (info): The folder of the packages of a `packages.config` file that was read.
- **SBM3041** (error): An input SBOM or its role is not valid, or the file could not be read.
- **SBM3042** (info): An input SBOM was merged: its root, its role and the components that it added.
- **SBM3043** (info): A single-file bundle holds its dependency manifest inside the executable, which is not read; name
  the `project.assets.json` of the project to list its dependencies.
- **SBM3044** (error): An entry of the published projects has no id, or names a version that is not a package version.
- **SBM3045** (info): Licenses of build-only or development components could not be resolved.
- **SBM3046** (warning): A reviewed license conclusion names a version or version range that the dependency graph does
  not resolve, and was not applied.
- **SBM3047** (warning): A reviewed license conclusion names a package that is not in the dependency graph.
- **SBM3048** (error): A reviewed license conclusion is not valid.
- **SBM3049** (warning): A reviewed license conclusion was not applied (its declared license changed).
- **SBM3050** (info): Components that only the SBOM of a dependency package lists were kept and labeled
  upstream-asserted.
- **SBM3051** (error): The subject license, package URL or home page is not valid.
- **SBM3052** (warning): A package that the exclusion list names ships with the package and was kept.
- **SBM4001** (error): The decoration file was not found or is not valid YAML.
- **SBM4002** (error): The decoration schema version is not supported.
- **SBM4003** (error): The decoration file has an unknown key or a forbidden YAML construct.
- **SBM4004** (error): A decoration variable is not defined.
- **SBM4005** (error): A decoration reference, or the component of a conformance waiver, matches nothing.
- **SBM4006** (error): A decoration entry is a duplicate or collides with an existing element; so is a conformance
  waiver for a rule and component that is already waived.
- **SBM4007** (info): A decoration override matched no component.
- **SBM4008** (warning): A decoration file pattern matched no file.
- **SBM4009** (error): A decoration value is invalid; also an invalid conformance waiver (an unknown rule, a rule about
  the document as a whole, a license policy finding, no reason, a bad expiry date, or a name that several components
  share).
- **SBM4010** (error): A variable file is missing or not valid.
- **SBM4011** (error): A file that a decoration reads the hashes from is missing or cannot be read.
- **SBM4012** (error): A file that a decoration takes the license text or the copyright from is not in the package or
  cannot be used.
- **SBM5001** (error): The pack produced no `.nupkg` package.
- **SBM5002** (warning): Microsoft.Sbom.Targets is also active in the project.
- **SBM5003** (warning): A legacy or project identity property conflicts with the package nuspec; the nuspec wins.
- **SBM5004** (error): The dotnet host that runs the SbomMark tool was not found (the MSBuild task also raises it when
  the host has no .NET 10 or later runtime, D62).
- **SBM5005** (error): The SbomMark tool failed.
- **SBM5006** (warning): Foreign `_manifest/` entries were kept.
- **SBM5007** (error): The package is signed; embed the SBOMs before signing.
- **SBM5009** (error): The package is in use by another process.
- **SBM5010** (info): A stale temporary file of an earlier run was removed.
- **SBM5011** (warning): A dead `SBOMPackage*` property is set; Microsoft.Sbom.Targets ignores it.
- **SBM5012** (warning): No SBOM was written for the installer: an administrative image needs Windows, and no payload
  folder was given.
- **SBM5013** (error): The SBOM of an installer or of a project output has no subject version, or no payload folder.
- **SBM5014** (error): The SBOMs of a project output would be written inside the folder that they describe.
- **SBM6001** (error): The package has no embedded SBOM (`verify`, `check`, `report` and `extract` report it; `report`
  and the other package readers report a missing or broken package as SBM3007, D61).
- **SBM6002** (error): The hash of a file does not match the SBOM.
- **SBM6003** (error): The package contains files that the SBOM does not list.
- **SBM6004** (error): The SBOM lists files that the package does not contain.
- **SBM6005** (error): The embedded CycloneDX and SPDX SBOMs disagree.
- **SBM7001** to **SBM7008** (warning): The NTIA 2021 rules: components have no supplier (7001), name (7002), version
  (7003), unique identifier (7004) or including dependency relationship (7005); the SBOM names no author (7006) or has
  no timestamp (7007); components have no dependencies and no statement of completeness (7008).
- **SBM7101** to **SBM7104** (warning): The CISA 2025 draft rules: components have no hash (7101) or license (7102);
  the SBOM names no generation tool (7103) or records no generation context (7104).
- **SBM7201** to **SBM7216** (warning): The BSI TR-03183-2 v2.1.0 rules: the creator has neither an email address nor a
  URL (7201); no timestamp (7202); components have no creator with an email address or a URL (7203), no name or
  version (7204), no file name (7205), no statement of completeness (7206), no distribution license (7207), no SHA-512
  of the deployable form (7208) or lack the executable, archive or structured property (7209); the format or version
  is not accepted (7210); the SBOM contains vulnerability data (7211); components point to a repository that is not
  recorded as the source URI (7212), have a deployable form without a distribution URI (7213), no original license
  expression (7214) or no other unique identifier (7215); the SBOM has no SBOM URI (7216).
- **SBM7301** (error): Components use a denied license.
- **SBM7302** (error): Components use a license that the allow list does not permit.
- **SBM7303** (error): Components have no license assertion, which the license policy forbids.
- **SBM7304** (warning): Components have no license assertion.
- **SBM7305** (error): The license policy file is missing or invalid.
- **SBM7306** (error): The conformance profile is not known.
- **SBM7307** (info): Conformance rules did not evaluate components that do not ship.
- **SBM7308** (warning): Components that only the SBOM of a dependency package describes fail a conformance rule
  (upstream data-quality finding).
- **SBM7309** (error): The same finding, which the upstream conformance setting makes an error.
- **SBM7310** (info): Upstream data-quality findings were not reported because the upstream conformance setting is
  ignore.
- **SBM7311** (error): The conformance gate failed: findings at or above the severity of the conformance fail-on setting
  (written by the tool and the MSBuild extension, not returned by the library).
- **SBM7312** (warning): A conformance waiver matches no finding and is stale (decision D82).
- **SBM7313** (warning): A conformance waiver has expired, and its finding is reported again (decision D82).
- **SBM8001** (error, written by the tool): The document violates its JSON schema (the `validate` command; one error
  per violation, with the location, the kind and the line).
- **SBM8002** (error, written by the tool): The document is too large (over 16 MiB) or cannot be read for validation.
- **SBM8003** (error, written by the tool): No JSON schema is embedded for the format or version.
- **SBM8004** (error, written by the tool): An embedded JSON schema resource is missing.
- **SBM9001** (error): An internal error occurred.

The codes are in ordinal order and have no gaps except SBM5008, which was never assigned. SBM2002 is reserved. The
catalog is the single source: when a PR adds, changes or retires a code, it updates this list and the *Diagnostics
Reference* chapter of the user guide, which gives every code its meaning, severity and remedy. The generation codes
(SBM3001 to SBM3052) are raised by the Generation subsystem, each with a detail that names what was affected (a path, a
package id, a binary or a value); the SBM5xxx codes come from the MSBuild extension and the tool, except SBM5003,
SBM5006, SBM5007, SBM5009 and SBM5010, which the library raises.

#### Key Methods

**DiagnosticCatalog.Create**: Creates a diagnostic for a single finding.

- *Parameters*: `string code` — a catalog code; `string? detail` — a detail appended to the title, or null;
  `string? location` — the location, or null.
- *Returns*: `SbomDiagnostic` with the code's fixed severity.
- *Preconditions*: `code` is in the catalog.
- *Postconditions*: The message is `Title: detail`, or `Title.` when the detail is null.

**DiagnosticCatalog.Exception**: Creates the `SbomException` that carries one diagnostic of an error code, created as
by `Create`, with an optional inner exception.

**DiagnosticCatalog.SeverityOf** and **TitleOf**: Return the fixed severity and the title of a code. **Codes** lists
the codes in ordinal order.

**DiagnosticList.Add(code, subject, count, example)**: Adds occurrences of a finding.

- *Parameters*: `string code` — a catalog code; `string? subject` — what was affected, or null; `int count` — the
  number of occurrences; `string? example` — an affected element to name, or null.
- *Returns*: `void`.
- *Preconditions*: `code` is in the catalog.
- *Postconditions*: The entry of (`code`, `subject`) is created on first use; its count is increased by `count`; the
  example is recorded when it is not null, not yet recorded, and fewer than five examples are recorded.

A count of zero or less is ignored. The code is validated against the catalog on every effective call, so that a
wrong code fails where it is raised rather than when the diagnostics are created.

**DiagnosticList.Add(code, example)**: Adds one occurrence without a subject; same as `Add(code, null, 1, example)`.

**DiagnosticList.ToList**: Creates the diagnostics.

- *Returns*: `IReadOnlyList<SbomDiagnostic>` — one diagnostic per (code, subject), ordered by code and then subject
  (ordinal), without a location.

Each message is `Title: detail`, where the detail is `{count} occurrence(s)` without a subject or
`{subject} ({count} occurrence(s))` with one, followed by `, for example {examples}` (comma-separated) when examples
were recorded. For example: `Source data that the model does not carry was dropped: services (3 occurrence(s))`.

**SbomDiagnostic.ToString**: Formats the diagnostic as `CODE: message`, followed by ` (location)` when there is a
location, for example `SBM1101: Dangling references were dropped: ref (file.json)`.

**SbomException constructors**:

- `SbomException()` — the message `An SbomMark operation failed.` and no diagnostics.
- `SbomException(string message)` and `SbomException(string message, Exception innerException)` — the standard
  exception constructors, with no diagnostics.
- `SbomException(IReadOnlyList<SbomDiagnostic> diagnostics, Exception? innerException)` (internal) — the constructor
  that the library uses; the message is the formatted first diagnostic (`diagnostics[0].ToString()`), or the default
  message when the list is empty.

#### Error Handling

- `DiagnosticCatalog.Create`, `Exception`, `SeverityOf`, `TitleOf` and `DiagnosticList.Add` throw `ArgumentException`
  ("The diagnostic code '{code}' is not in the catalog.") for a code that is not in the catalog. This is a programming
  error of the library and propagates; callers that wrap exceptions turn it into SBM9001.
- The other members perform no operation that can fail.

#### Dependencies

- **.NET BCL** — `Exception`, `SortedDictionary`, `List`, `StringComparer.Ordinal` and `CultureInfo.InvariantCulture`
  (the messages are culture-invariant).

#### Callers

- **SbomDocument** — creates the load and save lists, throws the catalog exceptions, and returns the diagnostics.
- **Generation** — `GenerationEngine` and its units create the SBM3xxx diagnostics and SBM1104 through a
  `DiagnosticList` and throw the error diagnostics as one `SbomException`; `SbomGenerator` creates SBM9001 for an
  unexpected failure (see *Generation Design*).
- **Formats** — `FormatDetector` throws SBM1002 to SBM1004; the readers and writers add their findings to the
  `DiagnosticList` of the operation (see *Formats Design*).
- **External callers** — receive `SbomDiagnostic` lists and catch `SbomException`.
