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
- **SBM2001** (warning): Relationship types that the model cannot represent were dropped.
- **SBM2002** (warning): Relationship comments were dropped; CycloneDX has no field for them. No longer raised: the
  CycloneDX writer keeps them in a component property (D59).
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
- **SBM3006** (warning): The supplier is missing or repeats the assembly name or package id.
- **SBM3007** (error): The payload source is missing or is not a readable archive.
- **SBM3008** (warning): The payload is empty.
- **SBM3009** (error): The timestamp is invalid.
- **SBM3010** (warning): The license of the package is not declared.
- **SBM3011** (error): The namespace base is invalid.
- **SBM3012** (error): A payload path is unsafe or differs from another only by case.
- **SBM3013** (info): Build-only packages were left out of the SBOM.
- **SBM3014** (warning): The assets graph does not match the packed nuspec: restore is stale or the nuspec is
  hand-written.
- **SBM3015** (warning): License file texts were not found.
- **SBM3016** (warning): Shipped binaries cannot be attributed to a component.
- **SBM3017** (warning): Components have no resolvable version.
- **SBM3018** (information): Reduced file-access guarantees were used for package folders on a file system that is not
  classified as local.
- **SBM3019** (warning): A `*.deps.json` file of the folder could not be read; its components are missing.
- **SBM3020** (warning): Links in the folder were not followed and are not part of the payload.
- **SBM3021** (warning): A package folder named only by the assets file is not trusted and was skipped.
- **SBM4001** (error): The decoration file was not found or is not valid YAML.
- **SBM4002** (error): The decoration schema version is not supported.
- **SBM4003** (error): The decoration file has an unknown key or a forbidden YAML construct.
- **SBM4004** (error): A decoration variable is not defined.
- **SBM4005** (error): A decoration reference matches nothing.
- **SBM4006** (error): A decoration entry is a duplicate or collides with an existing element.
- **SBM4007** (info): A decoration override matched no component.
- **SBM4008** (warning): A decoration file pattern matched no file.
- **SBM4009** (error): A decoration value is invalid.
- **SBM9001** (error): An internal error occurred.

The remaining codes of the designed catalog (see *Api Design*) are added with the PRs that raise them. The generation
codes (SBM3001 to SBM3021) are raised by the Generation subsystem, each with a detail that names what was affected (a
path, a package id, a binary or a value).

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
