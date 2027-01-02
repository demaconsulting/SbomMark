### LicenseResolver

![Generation Structure](GenerationView.svg)

#### Purpose

`LicenseResolver` resolves the license of a package from its nuspec (decisions D5 and D23), resolves the license of a
project of the same build from the entry that the caller gave it (decision D68), and applies the reviewed
license conclusions of the caller to the finished model (decision D54). Its single responsibility is
to decide whether a license is declared, concluded or unresolved, and to give it the right identifier, without network
access.

The unit is in `LicenseResolver.cs`, which also holds the records `LicenseResolution` and `UnresolvedLicense`. The
version or version range of a reviewed conclusion is parsed and matched by the helper class `ReviewedVersionRange` in
`ReviewedVersionRange.cs` (decision D55), which belongs to this unit and uses `NuGetVersion` for the comparison.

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

**ResolveProject**: Resolves the license of a project of the same build from the entry that the caller gave it (decision
D68).

- *Parameters*: `string projectName` (for the license reference and the messages); `SbomProjectLicense? entry`; and,
  since 0.1.6, the optional `string? version` and `string? purl` of the component, which the overrides of the entry's
  decorations match.
- *Returns*: `LicenseResolution`: a license expression is declared and concluded with the provenance `first-party` (as
  the subject, decision D23); a license file is read (at most four megabytes, UTF-8, LF line endings) and becomes an
  extracted license and the declared `LicenseRef` as in rule 2 of **Resolve**, and is not concluded; no entry, an
  expression that does not parse or that names a `LicenseRef-` (which needs a text) is reported as SBM1104, and a file
  that is missing, empty, too large or unreadable as SBM3015, and each of them is `NOASSERTION` with `Unresolved` true,
  so that the generator reports SBM3004 or SBM3045 after the decoration (decision D50).
- *Carried conclusion* (0.1.6, `CarryConclusion`; only for a declared license that resolved, and only when the entry has
  `Decorations`): the conclusion is the one that the SBOM of the project itself would hold, found by
  `DecorationEngine.FindConcluded` (the decorations in order, the overrides of each in order, the last one that matches
  by purl or by name pattern with the optional exact version and sets `concluded-license` wins). `NOASSERTION` clears
  the conclusion (nothing is carried, no marker). Any other value (an expression of any shape, or `NONE`) replaces the
  concluded license with the provenance `decoration` and sets `LicenseResolution.CarriedConclusion`, which the stage
  turns into `sbommark:concludedSource=sibling-decoration`. Every `LicenseRef-` of the conclusion needs a text: the
  model's extracted license (the license file of the project is there already) or the text of a component of the same
  decoration (`DecorationEngine.FindLicenseText`, added to the model once); a reference with no text, or whose supplied
  text differs from the model's, leaves the result as the declared license gave it, silently. Only `concluded-license`
  is read: the declared license of the project always comes from the project properties, and the `SbomMarkConclude`
  items cannot conclude the project itself.

**FindProjectLicense** (static): Finds the entry of a project: the first entry whose name or alias equals one of the
given names of the project, trying the names in the order given, ignoring letter case.

**ValidateProjectLicenses** (static): Checks the project licenses before anything is generated.

- *Throws*: an `ArgumentException` for an entry that is null, has no name, has neither or both of `License` and
  `LicenseFile`, or has a null element in `Decorations` (the diagnostic catalog is unchanged).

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
(decisions D54 and D55).

- *Parameters*: `IReadOnlyList<SbomLicenseConclusion>? conclusions` (null means none).
- *Throws*: an `SbomException` with one SBM3048 error per invalid conclusion, naming the package id and the problem: an
  entry that is null, without a package id, with a version that is neither a NuGet version nor a NuGet version range
  (`ReviewedVersionRange.TryParse`), without a license, with a license that is not an SPDX expression
  (`LicenseValue.TryParse`; `NOASSERTION` and `NONE` are not expressions) or that names a `LicenseRef-` (which needs
  license text; a decoration supplies it), with a `Declared` license that is not an SPDX expression (`NOASSERTION` and
  `NONE` included; a `LicenseRef-` is allowed, because a package with a license file declares one), without a reason
  (empty once every run of white space and control characters is removed; a reason with line breaks is valid, see
  **ApplyConclusions**), whose lower-case package id and canonical version range repeat those of another entry (`2.1.0`,
  `2.1.0.0` and `[2.1.0]` are one version), or whose version range shares a version with the range of another entry for
  the same package id. The same id at different versions, with and without a version, or with a range and an exact
  version inside it, is allowed.

**ReviewedVersionRange** (internal class, decision D55): the version, or version range, that a conclusion covers.

- `TryParse(text, out range, out error)`: a **bare** version is exactly that version (unlike NuGet, where it means "or
  higher"); otherwise NuGet's notation: `[1.0.0, 2.0.0)`, `[1.0,)`, `(,2.0]`, `[1.2.3]` and the other bracket forms,
  with white space allowed around the bounds. It is stricter than NuGet: a floating `*`, a range without a bound, a
  square bracket next to a missing bound, a lower bound above the upper bound, a range that holds no version, a single
  version in round brackets, more than two bounds, text outside the brackets, white space or punctuation inside a
  version, and a version whose build metadata or release labels are not valid (more than one `+`, an empty or non-ASCII
  identifier or one with another character than letters, digits and hyphens, a leading zero in a numeric release label;
  the shared `NuGetVersion` parser is lenient there, so `ReviewedVersionRange` checks them itself) are errors, each with
  its own reason (the message of SBM3048).
- `Contains(version)`: compares with `NuGetVersion`, so `1.0` equals `1.0.0`, build metadata is ignored and a
  pre-release sorts before its release (`2.0.0-beta` is inside `[1.0.0, 2.0.0)`; `2.0.0-0` as the exclusive upper bound
  leaves the pre-releases out). A version of a component that is not a NuGet version is never inside.
- `Overlaps(other)`: whether the intersection is not empty; used by `ValidateConclusions`.
- `ToString()`: the canonical text (`[1.0.0, 2.0.0)`, `[1.2.3]`) with the labels as written; `ToIdentityString()`: the
  same layout with the labels in lower case and numeric labels without leading zeros, so that ranges that compare as
  the same have one text, which the duplicate check uses as its key (`NuGetVersion.ToIdentityString` does this per
  version: `1.0.0-Beta.01` and `1.0.0.0-beta.1` are `1.0.0-beta.1`).
- `IsExact` (a bare version, `[v]` or two equal inclusive bounds) and `IsBare` (no brackets: the SBM3046 message says
  "version" and not "range").
- No NuGet.Versioning dependency: the core library does not reference it, and the in-house `NuGetVersion` already
  implements the comparison (decision D55).

**ApplyConclusions** (static): Applies the reviewed conclusions to a finished model (decisions D54 and D55).

- *Parameters*: `SbomModel model`; `IReadOnlyList<SbomLicenseConclusion> conclusions`, already validated.
- *Returns*: the warnings SBM3046, SBM3047 and SBM3049 (not aggregated, because each names its package).
- *Rules*: a conclusion applies to every component whose purl type is `nuget` and whose name equals the package id
  ignoring letter case, except the subject. With a version or range it applies to the components inside it
  (`ReviewedVersionRange.Contains`). For each component the single winning conclusion is selected first: the last
  matching one in the order by specificity (no version, then a range, then an exact version; the stable order of the
  list otherwise). A more specific conclusion whose version does not match is not a candidate, so the less specific one
  that matches applies. With a `Declared` license it applies to a component only when `component.DeclaredLicense` (the
  declared license of the package metadata, before the decoration) equals the parsed `Declared` expression; when the
  winner fails this guard the component gets nothing (SBM3049) and never falls back to a less specific conclusion:
  `LicenseValue.Equals` compares the canonical text, which writes the operators in upper case, canonicalizes the letter
  case of the identifiers, drops redundant parentheses and keeps the order of the operands, so a different order, an
  exception or an or-later form is different (when in doubt, different). Applying sets `ConcludedLicense`,
  `ConcludedProvenance = Reviewed` and the property `sbommark:licenseReason` (the reason on one line: every run of white
  space, line break and other control character becomes one space, by `GenerationProperties.NormalizeLicenseReason`,
  which the readers also apply to the property of a loaded document), and the property
  `sbommark:licenseReviewedDeclared` (`GenerationProperties.LicenseReviewedDeclared`, the canonical `Declared`
  expression) when the conclusion has one, or removes it when a less specific conclusion had set it, whatever the engine
  concluded before (the license URL table, a declared copy, a merged document) and also when the license differs from
  the declared one. No component of the package id is SBM3047 (unused); components of the id but none inside the version
  or range is SBM3046 (stale; the message names the resolved versions and, for a range, says "outside the reviewed
  version range"), and nothing is changed. A component inside the range whose declared license is not the reviewed one
  (also a package that declares no expression) is one SBM3049 per component, "declared license changed since review: was
  X, now Y", and is not changed; the other components of the range are. A conclusion that is applied also removes the
  property `sbommark:concludedSource` (decision D68, 0.1.6): the conclusion of the consumer replaces one that a sibling
  or a package of the same release carried.
- *Placement*: `SbomGenerator.Generate` calls it after the engine and before the decoration, so the precedence of the
  concluded license is a decoration, then a reviewed conclusion, then the license URL table, then
  `ConcludeFromDeclared`, then none. A reviewed conclusion resolves the license of a package that declares none, so
  `ReportUnresolved` does not report it (it skips a component whose concluded license is an expression).

**LicenseRefId**: Creates the identifier `LicenseRef-sbommark-{sanitized id}-{hash12}` from the package id (characters
other than ASCII letters, digits and `.` become `-`) and `ContentHashes.TextDigest` of the text (the first 12
hexadecimal digits of the SHA-256 of the UTF-8 text, the one convention that the text of a component also uses, D84).
The same text always gives the same identifier, and different texts never share one.

#### Error Handling

- Nothing throws for bad license data: an unresolved license is the warning SBM3004 (or the information SBM3045 for a
  component that does not ship), a missing license file is the
  warning SBM3015, an invalid expression is the warning SBM1104, and the license value is `NOASSERTION`.
- The severity is fixed by the catalog: unresolved is a warning for a component that ships and information for one that
  does not, and mapped from a URL is always information.
- A `readLicenseFile` that throws propagates to the caller.
- `ValidateConclusions` throws the error SBM3048 (all invalid conclusions in one exception); `ApplyConclusions` never
  throws for data, it reports SBM3046, SBM3047 and SBM3049 as warnings.

#### Dependencies

- **LicenseExpression** — `LicenseValue` parsing and the SPDX License List (see *LicenseExpression Design*).
- **SbomModel** — `ExtractedLicense`, `LicenseProvenance` and the model that receives the texts.
- **ContentHashes** — `TextDigest` (the 12-digit SHA-256 of a license text).
- **NuGetVersion** — parsing, normalization and ordering of versions for `ReviewedVersionRange` (a helper of the
  AssetsFile unit, see *AssetsFile Design*).
- **PackageMetadataResolver** — `NuspecInfo`.
- **SbomDiagnostic** — `DiagnosticList`.
- **.NET BCL** — `SHA256`.

#### Callers

- **GenerationEngine** — resolves the license of the subject and of every package; for the subject it then sets the
  concluded license to the declared license with the provenance `first-party` (decision D23), and reports SBM3010 when
  there is no declared license.
- **SbomGenerator** — validates the reviewed conclusions and the project licenses before the engine runs and applies the
  conclusions after it (decision D54).
- **DependencyGraphStage** — resolves the license of each project component with `FindProjectLicense` and
  `ResolveProject` (decision D68).
