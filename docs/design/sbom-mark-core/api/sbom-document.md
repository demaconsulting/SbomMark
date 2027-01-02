### SbomDocument

![Api Structure](ApiView.svg)

#### Purpose

`SbomDocument` is the public SBOM document of the core library. Its single responsibility is to load a CycloneDX or
SPDX JSON document into the internal neutral model, expose a read-only view of it, and save it natively in either
format. The document wraps the model, so no model type and no format library type appears in the public API, and both
formats are written from the same content.

A document keeps its origin [D21]: a loaded document reports its source format family and version and keeps its source
identity when it is saved unchanged in the same family, and a revised one when it was modified or upgraded; a generated
document has no source format. `SbomGenerator.Generate` creates generated documents through the internal constructor
(see *SbomGenerator Design*); the library's tests also create them from corpus models.

The unit is in `SbomDocument.cs` (a public sealed class in the root namespace `DemaConsulting.SbomMark`).

#### Data Model

**_model**: `SbomModel` (private, read-only) — the wrapped neutral model; canonicalized when the document is created
and again before each save.

**IsModified** (internal): `bool` — whether a loaded document differs from the document as it was loaded: the model is
canonicalized and its revision digest (`RevisionDigest.Compute`) is compared with `SbomModel.LoadDigest`, which the
constructor takes for a loaded model; no call is tracked [D21]. A generated document is never modified.

**Format**: `SbomFormat?` — `CycloneDx` or `Spdx` from the family of `model.SourceFormat`; null for a generated
document [D21]. Set once by the constructor.

**FormatVersion**: `string?` (derived) — `model.SourceFormat.Version` (for example `1.5` or `2.2`), or null for a
generated document.

**Timestamp**: `DateTimeOffset?` (derived) — `model.Timestamp` (UTC, whole seconds), or null when the document has
none.

**Authors**: `IReadOnlyList<string>` — the names of the creating organizations followed by the creating persons
(`model.Creation.Organizations` then `model.Creation.Persons`), in canonical order. Tools are not authors.

**Subject**: `ComponentInfo?` — the view of `model.Subject`, which is the same object as its entry in `Components`;
null when the document describes no component.

**Components**: `IReadOnlyList<ComponentInfo>` — one view per model component, including the subject, in canonical
(key) order. Files are not components and are not exposed.

**LoadDiagnostics**: `IReadOnlyList<SbomDiagnostic>` — the warnings of the load (dropped dangling references,
renamed duplicates, invalid license expressions); empty for a generated document.

**Model**: `SbomModel` (internal) — the wrapped model, for the library's own subsystems and tests.

Invariants: the view (`Authors`, `Subject`, `Components` and every `DependsOn`) is built by the constructor and rebuilt
only by `Apply`, so it is safe to read from several threads while no decoration is applied. Concurrent saves or
applications on one instance are not supported, because `Save` and `Apply` change the shared model.

#### Key Methods

**SbomDocument (internal constructor)**: Wraps a model and builds the read-only view.

- *Parameters*: `SbomModel model` — the model; `IReadOnlyList<SbomDiagnostic> loadDiagnostics` — the diagnostics of
  the load, or an empty list.
- *Returns*: the new document.
- *Preconditions*: `model` is a valid model whose subject, if any, is one of its components.
- *Postconditions*: The model is in canonical order; `Format`, `Authors`, `Subject` and `Components` are set.

The constructor calls `ModelOrdering.Canonicalize` so that the view is in canonical order, then maps the source format
family to `SbomFormat`. The view is built in two phases, so that dependencies can reference views that are created
later and a cyclic graph needs no special handling:

1. One `ComponentInfo` is created per model component, keyed by the component key (ordinal comparison).
2. For each view, `SetDependsOn` receives the views of the distinct targets of the model's *depends-on* relationships
   from that component (all scopes), skipping targets that are not components. *Contains* relationships are not
   dependencies and are not part of the view.

**Load(string path)**: Loads an SBOM from a file, detecting the format from the content.

- *Parameters*: `string path` — the path of a CycloneDX 1.4 to 1.7 or SPDX 2.2 or 2.3 JSON file.
- *Returns*: `SbomDocument` — the loaded document.
- *Preconditions*: `path` is not null.
- *Postconditions*: The file is read completely and not changed.

When the file does not exist, the method throws SBM1001 with the path as detail and location. Otherwise it reads the
bytes and calls the private `Read` with the path as location. The file name plays no part in the detection.

**Load(Stream stream)**: Loads an SBOM from a stream, detecting the format from the content.

- *Parameters*: `Stream stream` — a readable stream.
- *Returns*: `SbomDocument` — the loaded document.
- *Preconditions*: `stream` is not null and readable.
- *Postconditions*: The stream is read from its current position to its end and is not closed.

The content is copied into a memory buffer and passed to `Read` without a location.

**Read (private)**: Detects, reads and wraps a document.

- *Parameters*: `byte[] content` — the raw content; `string? location` — the file path, or null for a stream.
- *Returns*: `SbomDocument`.

`FormatDetector.Detect` probes the content and selects the family and version; the reader adapter that
`FormatRegistry.FindReader` returns for that format (`CycloneDxReader.Read` or `SpdxReader.Read`) then maps it into a
new model whose `Origin` is `Loaded` and records the mapping warnings in a
`DiagnosticList`; the document is created with the model and the list's diagnostics as `LoadDiagnostics`.

**Save(Stream stream, SbomFormat format)**: Saves the document to a stream in a format.

- *Parameters*: `Stream stream` — a writable stream; `SbomFormat format` — `CycloneDx` (written as CycloneDX 1.6) or
  `Spdx` (written as SPDX 2.3).
- *Returns*: `IReadOnlyList<SbomDiagnostic>` — one aggregated diagnostic per kind of data the format cannot carry,
  plus the upgrade information; empty when nothing was dropped.
- *Preconditions*: `stream` is not null and writable; `format` is a defined value.
- *Postconditions*: The complete JSON is written at the current position of the stream, which is not closed; the
  model is in canonical order.

The steps are:

1. Validate the arguments and take the writer adapter of the format from `FormatRegistry.GetWriter`; an undefined
   `format` is rejected before anything is written.
2. Canonicalize the model with `ModelOrdering.Canonicalize`.
3. Derive the identity: `SbomIdentity.ForGenerated` for a model whose `Origin` is `Generated`, otherwise
   `SbomIdentity.ForLoaded` for the family and version that the writer writes, with the current revision digest.
4. Write the JSON text with the writer adapter (`CycloneDxWriter.Write` or `SpdxWriter.Write`), which adds the warnings
   of dropped data to a new `DiagnosticList`.
5. Add the upgrade information of a same-family save of an older source version: SBM1103 for an SPDX 2.2 source written
   as SPDX, SBM1105 for a CycloneDX 1.4 or 1.5 source written as CycloneDX, SBM1106 for a CycloneDX 1.7 source. A save
   into the other family, or of a generated document, adds neither.
6. Write the text with `JsonOutput.Write` (UTF-8 without a byte order mark, LF line endings, one final newline), so
   identical documents give byte-identical output on every operating system and target framework.

**Save(string path, SbomFormat format)**: Saves the document to a file, replacing an existing file.

- *Parameters*: `string path` — the file path, whose folder must exist; `SbomFormat format` — the format.
- *Returns*: the diagnostics, as for the stream overload.
- *Preconditions*: `path` is not null.
- *Postconditions*: The file holds the complete output.

The document is first saved to a memory buffer, then the bytes are written to the file with one call, so a failed
save does not leave a truncated file behind.

**WriteDependencyReport**: Writes the Markdown dependency report of the document.

- *Parameters*: `TextWriter writer` — receives the Markdown; `SbomReportOptions options`.
- *Returns*: `void`.
- *Preconditions*: Both arguments are not null; `options.Depth` is 1 to 6.
- *Postconditions*: The report is written with LF line endings; the document and its model are not changed.

The method checks its arguments and calls `MarkdownReporter.WriteDependencyReport` with the wrapped model (see
*MarkdownReporter Design*). It does not canonicalize the model again, so it can run on a loaded or generated document.

**WriteThirdPartyNotices**: Writes the version-free Markdown third-party notices of the document, in the same way, with
an `SbomNoticesOptions` and `MarkdownReporter.WriteThirdPartyNotices`.

**Apply(SbomDecoration decoration)**: Applies a decoration to the document.

- *Parameters*: `SbomDecoration decoration` — the parsed decoration.
- *Returns*: the findings of the decoration (the information SBM4007 for an override that matched nothing, the warning
  SBM4008 for a glob that matched no file); empty when there are none.
- *Preconditions*: `decoration` is not null.
- *Postconditions*: The model holds the decoration in canonical order, and `Authors`, `Subject` and `Components` are
  rebuilt from it. A loaded document whose model changed is a revision at the next save (decision D21); applying a
  decoration that changes nothing is not.

The method calls `DecorationEngine.Apply` on the model, canonicalizes the model and rebuilds the read-only view with
the same two-phase construction as the constructor. The engine checks the decoration before it changes anything, so
when it throws the document is unchanged.

**Check(SbomCheckOptions options)**: Checks the document against conformance profiles and a license policy.

- *Parameters*: `SbomCheckOptions options` — the profile names, the optional license policy path, `IncludeExcluded` and
  `UpstreamConformance` (decision D69), and the waivers of the caller: `Waivers` and the `Decorations` whose `waivers`
  are applied (decision D82).
- *Returns*: the findings, one diagnostic per failed rule, ordered by code, each with the clause of its rule in
  `Clause`, and one SBM7307 information when components that do not ship were skipped; empty when everything passes and
  nothing was skipped. The findings that waivers of the caller accept are not returned (they are in the
  result of `CheckDetailed`); a stale or expired waiver of the caller is the warning SBM7312 or SBM7313. A waiver that
  the document records accepts nothing.
- *Preconditions*: `options` is not null.
- *Postconditions*: The document is not modified.

The method is `CheckDetailed(options).Findings`.

**CheckDetailed(SbomCheckOptions options)**: Checks like `Check` and also returns the findings that the caller's waivers
accept and the waivers that the document records (decision D82).

- *Parameters*: as `Check`.
- *Returns*: an `SbomCheckResult` (public sealed class, read-only): `Findings`, exactly what `Check` returns,
  `Waived`, the `SbomWaivedFinding` list ordered by code and then by component name, each with the code, the severity
  that the finding would have had, the title, the clause, the component name, the reason, and the reviewer and the
  expiry when the waiver has them, and `RecordedWaivers`, the `SbomRecordedWaiver` list (rule, component name, reason,
  reviewer, expiry, as recorded) of the waivers that the document records and that the caller did not supply, ordered
  by rule code and then by component name.
- *Preconditions*: `options` is not null.
- *Postconditions*: The document is not modified.

The method validates the profile names (`RuleEngine.NormalizeProfiles`) and reads the license policy
(`LicensePolicy.Load`) before any rule runs, so that a bad option fails the whole call. It validates the waivers of the
options with `WaiverEngine.ValidateOptions` (location `SbomCheckOptions.Waivers[i]`) and resolves them, with the
`waivers` of the decorations, against the model with `WaiverEngine.Supplied` (SBM4005, SBM4006, SBM4009; a decoration id
is found in the property `sbommark:decorationId`). It then evaluates the profiles
over the model with `RuleEngine.EvaluateDetailed`, passing `IncludeExcluded`, `UpstreamConformance` and the resolved
waivers, and listing every
failing component (the component
rules skip the components that do not ship by default, decision D54; the findings that only an upstream SBOM causes are
reported apart, decision D69; a finding for a component for which the caller supplied a valid waiver leaves the finding
and is listed as waived, decision D82), and the policy with
`LicensePolicy.Evaluate`, and merges the findings in code order. The waivers that the components record are never
applied, so an SBOM that was produced by anyone cannot excuse its own findings; they are listed in `RecordedWaivers`,
and a check that is given the waivers of a run agrees with that run. The date that expiries are compared with is
the creation time of the document (`Timestamp`), never the wall clock. See *Conformance Design*.

#### Error Handling

- `Load` and `Save` throw `ArgumentNullException` for a null path or stream, `Check` for null options;
  `WriteDependencyReport` and `WriteThirdPartyNotices` throw it for a null writer or options, and
  `ArgumentOutOfRangeException` for a heading depth outside 1 to 6 (nothing is written). `Apply` throws it for a null
  decoration.
- `Apply` throws `SbomException` with SBM4005, SBM4006, SBM4009, SBM4011 or SBM4012 when the decoration cannot be
  applied to the document (the document is unchanged; SBM4012 is also the answer for a component that names a license
  text file or a copyright file, because a document has no package), and wraps any other exception as SBM9001.
- `Check` throws `SbomException` with SBM7306 for an unknown profile name and SBM7305 for a policy file that is
  missing or invalid; any other exception is wrapped as SBM9001. So does `CheckDetailed`, which also throws
  `ArgumentNullException` for null options.
- `Save` throws `ArgumentOutOfRangeException` (parameter `format`) for a value that is not `CycloneDx` or `Spdx`, as
  `FormatRegistry.GetWriter` reports it; nothing is written.
- `Load(string)` throws `SbomException` with SBM1001 when the file does not exist.
- `FormatDetector` throws `SbomException` with SBM1002 (not JSON), SBM1003 (JSON that is not an SBOM) or SBM1004
  (unsupported format or version, naming both); these propagate unchanged.
- A `JsonException` raised by a reader means valid JSON that does not match the format's data types (for example a
  `components` value that is not an array, or an enumerated value outside the specification); it is wrapped as SBM1003,
  with the path as location for a file load.
- Any other exception raised while reading, except `SbomException`, is wrapped as SBM9001 (internal error) with the
  original exception as inner exception.
- Any exception raised while canonicalizing, deriving the identity or writing, except `SbomException`, is wrapped as
  SBM9001.
- I/O errors of `Save(string)` (`IOException`, `UnauthorizedAccessException`) and of the caller's stream propagate
  unchanged.

Non-fatal findings are not exceptions: they are returned as `LoadDiagnostics` or as the result of `Save`. Every
`SbomException` that the unit throws carries diagnostics created by the diagnostic catalog (see *SbomDiagnostic
Design*).

#### Dependencies

- **ComponentInfo** — the read-only component views.
- **SbomDiagnostic** — `SbomDiagnostic`, `SbomException`, `SbomFormat`, `DiagnosticCatalog` and `DiagnosticList`.
- **Model** — `SbomModel`, `ModelOrdering.Canonicalize` and `SbomIdentity` (see *Model Design*).
- **Decoration** — `DecorationEngine` (see *DecorationEngine Design*).
- **Formats** — `FormatDetector`, `FormatRegistry` (and through it the readers and writers) and `JsonOutput` (see
  *Formats Design*).
- **Reporting** — `MarkdownReporter` for the report and the notices (see *Reporting Design*).
- **Conformance** — `RuleEngine`, `LicensePolicy` and `SbomCheckOptions` for `Check` and `CheckDetailed` (see
  *Conformance Design*); `SbomCheckResult` and `SbomWaivedFinding` are the public result types (see *SbomGenerator
  Design* for `SbomWaivedFinding`).
- **.NET BCL** — `File`, `MemoryStream`, `TextWriter` and `System.Text.Json.JsonException`.

#### Callers

- **External callers** — users of the public API load, inspect, check, save and report on documents. SbomMarkTool calls
  `Load`, `Save`, `Check` (the `check` command calls `CheckDetailed`) and the two report methods through its `generate`,
  `check` and `report` commands.
- **SbomGenerator** — wraps each generated model in a document.
- **Tests** — the core library tests create generated documents through the internal constructor and read the
  internal `Model` property.
