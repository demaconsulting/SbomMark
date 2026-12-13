### LicenseResolver

![Generation Structure](GenerationView.svg)

#### Purpose

`LicenseResolver` resolves the license of a package from its nuspec (decisions D5 and D23), and applies the reviewed
license conclusions of the caller to the finished model (decision D54). Its single responsibility is
to decide whether a license is declared, concluded or unresolved, and to give it the right identifier, without network
access.

The unit is in `LicenseResolver.cs`, which also holds the records `LicenseResolution` and `UnresolvedLicense`.

#### Data Model

**LicenseResolution**: `sealed record` — `Declared` (the declared license), `Concluded` (the concluded license, or
`NOASSERTION` when no conclusion has a basis), `Provenance` (the basis of the concluded license, or null) and
`Unresolved` (true when the nuspec names no license and no usable license URL).

**UnresolvedLicense**: `sealed record` — `ComponentKey` and `PackageId` of a license that was left unresolved, which the
caller reports after the decoration (decision D50).

**LicenseResolver**: `sealed class` with a primary constructor `(SbomModel model, DiagnosticList diagnostics)`. One
resolver serves one run: it adds the extracted license texts to `model.ExtractedLicenses` and the findings to the
diagnostics. It is not thread-safe.

**UrlTable**: the curated table of license URLs by normalized URL (scheme, `www.`, a trailing slash, `.html` and `.txt`
removed): opensource.org for MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause, ISC and MPL-2.0, apache.org for Apache-2.0,
creativecommons.org for CC0-1.0 and unlicense.org for Unlicense, and the `LICENSE` files of the .NET Foundation
repositories `dotnet/standard` and `dotnet/runtime` for MIT (the package NETStandard.Library, which declares a license
URL and nothing else; the shared Microsoft license link of the older packages is not mapped, because it is not an open
source license).

#### Key Methods

**Resolve**: Resolves the license of a package.

- *Parameters*: `NuspecInfo? nuspec`; `string packageId`; `Func<string, string?> readLicenseFile` — reads the text of a
  package-relative file; `bool concludeFromDeclared`; `bool reportUnresolved` (default true; false when the caller
  reports an unresolved license itself after the decoration, decision D50; the subject is reported that way too,
  decision D51).
- *Returns*: `LicenseResolution`.
- *Preconditions*: None.
- *Postconditions*: A license text that was read is in the model.

The rules are applied in this order:

1. A `type="expression"` license is the declared license; an expression that does not parse is reported as SBM1104 and
   the declared license stays `NOASSERTION`.
2. A `type="file"` license is read through `readLicenseFile`; the text becomes an extracted license with the
   identifier of `LicenseRefId`, and that identifier is the declared license. A missing or empty file is reported as
   SBM3015.
3. Otherwise the deprecated license URL is resolved: a `licenses.nuget.org/{expression}` URL is the declared license
   (NuGet's own encoding of an author-declared expression); a URL in the curated table is the concluded license with the
   provenance `url-table`, reported as SBM3005 (information); any other URL is `NOASSERTION` and unresolved.
4. A nuspec without any license information is `NOASSERTION` and unresolved.
5. An unresolved license sets `LicenseResolution.Unresolved` and, when `reportUnresolved` is true, is reported as
   SBM3004.
6. When `concludeFromDeclared` is true and nothing is concluded yet, the declared license is copied to the concluded
   license with the provenance `declared-copy` (decision D23).

**ReportUnresolved** (static): Reports the unresolved licenses of the components of a decorated model, except those of a
component that now has a declared or a concluded license expression or that the decoration removed (decision D51).

- *Parameters*: `SbomModel model` — whose relationships carry the final scopes; `IEnumerable<UnresolvedLicense>
  unresolved`.
- *Returns*: The diagnostics: SBM3004 (warning) for a component that ships and SBM3045 (information) for one that does
  not, aggregated by code. A package id that the graph reaches more than once (several versions, or a repeated entry)
  is one finding per code (decision D53).

A component ships when a contains relationship or a depends-on relationship with the runtime scope (or no scope) points
at it, or nothing points at it; it does not ship when every relationship that points at it has the build or development
scope. A decoration that moves a component to the runtime scope therefore makes its finding a warning again.

**ValidateConclusions** (static): Checks the reviewed license conclusions of the caller before anything is generated
(decision D54).

- *Parameters*: `IReadOnlyList<SbomLicenseConclusion>? conclusions` (null means none).
- *Throws*: an `SbomException` with one SBM3048 error per invalid conclusion, naming the package id and the problem: an
  entry that is null, without a package id, with a version that is not a NuGet version, without a license, with a
  license that is not an SPDX expression (`LicenseValue.TryParse`; `NOASSERTION` and `NONE` are not expressions) or that
  names a `LicenseRef-` (which needs license text; a decoration supplies it), without a reason (empty once every run of
  white space and control characters is removed; a reason with line breaks is valid, see **ApplyConclusions**), or whose
  lower-case package id and normalized version repeat those of another entry. The same id at
  different versions, or with and without a version, is allowed.

**ApplyConclusions** (static): Applies the reviewed conclusions to a finished model (decision D54).

- *Parameters*: `SbomModel model`; `IReadOnlyList<SbomLicenseConclusion> conclusions`, already validated.
- *Returns*: the warnings SBM3046 and SBM3047, one per conclusion (not aggregated, because each names its package).
- *Rules*: a conclusion applies to every component whose purl type is `nuget` and whose name equals the package id
  ignoring letter case, except the subject. With a version it applies to the components whose version equals it as a
  NuGet version (`16.3.0` equals `16.3.0.0`); a conclusion with a version is applied after one without, so the specific
  one wins. Applying sets `ConcludedLicense`, `ConcludedProvenance = Reviewed` and the property
  `sbommark:licenseReason` (the reason on one line: every run of white space, line break and other control character
  becomes one space, by `GenerationProperties.NormalizeLicenseReason`, which the readers also apply to the property of a
  loaded document),
  whatever the engine concluded before (the license URL table, a declared copy, a merged document) and also when the
  license differs from the declared one. No component of the package id is SBM3047 (unused); components of the id but
  none of the version is SBM3046 (stale; the message names the resolved versions), and nothing is changed.
- *Placement*: `SbomGenerator.Generate` calls it after the engine and before the decoration, so the precedence of the
  concluded license is a decoration, then a reviewed conclusion, then the license URL table, then
  `ConcludeFromDeclared`, then none. A reviewed conclusion resolves the license of a package that declares none, so
  `ReportUnresolved` does not report it (it skips a component whose concluded license is an expression).

**LicenseRefId**: Creates the identifier `LicenseRef-sbommark-{sanitized id}-{hash12}` from the package id (characters
other than ASCII letters, digits and `.` become `-`) and the first 12 hexadecimal digits of the SHA-256 of the UTF-8
text. The same text always gives the same identifier, and different texts never share one.

#### Error Handling

- Nothing throws for bad license data: an unresolved license is the warning SBM3004 (or the information SBM3045 for a
  component that does not ship), a missing license file is the
  warning SBM3015, an invalid expression is the warning SBM1104, and the license value is `NOASSERTION`.
- The severity is fixed by the catalog: unresolved is a warning for a component that ships and information for one that
  does not, and mapped from a URL is always information.
- A `readLicenseFile` that throws propagates to the caller.
- `ValidateConclusions` throws the error SBM3048 (all invalid conclusions in one exception); `ApplyConclusions` never
  throws for data, it reports SBM3046 and SBM3047 as warnings.

#### Dependencies

- **LicenseExpression** — `LicenseValue` parsing and the SPDX License List (see *LicenseExpression Design*).
- **SbomModel** — `ExtractedLicense`, `LicenseProvenance` and the model that receives the texts.
- **ContentHashes** — `ToHex`.
- **PackageMetadataResolver** — `NuspecInfo`.
- **SbomDiagnostic** — `DiagnosticList`.
- **.NET BCL** — `SHA256`.

#### Callers

- **GenerationEngine** — resolves the license of the subject and of every package; for the subject it then sets the
  concluded license to the declared license with the provenance `first-party` (decision D23), and reports SBM3010 when
  there is no declared license.
- **SbomGenerator** — validates the reviewed conclusions before the engine runs and applies them after it (decision
  D54).
