### SpdxLicenseList

![Model Structure](ModelView.svg)

#### Purpose

`SpdxLicenseList` provides the SPDX License List identifiers that SbomMark accepts in license expressions. Its single
responsibility is to load the embedded list of license and license exception identifiers once and to answer
case-insensitive lookups with the canonical spelling and the deprecated flag, because SPDX matches identifiers
case-insensitively.

The list is generated from a release of the SPDX License List data (the `spdx/license-list-data` repository; the
release is recorded in the data file header). Every identifier on it is also in the license enumeration of the official
CycloneDX `spdx.schema.json` that the schema checks apply, so every identifier that SbomMark accepts passes the
CycloneDX schema validation. The unit consists of `SpdxLicenseList.cs` and the embedded data file
`spdx-license-list.tsv`.

#### Data Model

**Data file** `src/DemaConsulting.SbomMark/Model/spdx-license-list.tsv`, embedded with the fixed logical name
`DemaConsulting.SbomMark.Model.spdx-license-list.tsv`:

- Lines that start with `#` are comments. The header comments name the source (the `spdx/license-list-data`
  repository, its release tag and the files `json/licenses.json` and `json/exceptions.json`), the update procedure, the
  attribution of the list and the column layout.
- One `list-version` line with two tab-separated fields gives the version of the list. The version is recorded only in
  this file; the documents refer to it as the SPDX License List version recorded in the data file header.
- Every other line has three tab-separated fields: the kind (`license` or `exception`), the identifier, and the
  deprecated flag (`true` or `false`). Only identifiers are stored, no names or license texts.
- Blank lines are ignored. The `.tsv` extension keeps the file out of the spelling check.

**ResourceName**: `const string` — the logical name of the embedded resource.

**Data**: `Lazy<ListData>` — the list, loaded on first use and read-only afterwards.

**ListData** (private):

- `ListVersion`: `string` — the value of the `list-version` line.
- `Licenses`: `Dictionary<string, (string Id, bool Deprecated)>` — the license identifiers, keyed with
  `StringComparer.OrdinalIgnoreCase`.
- `Exceptions`: `Dictionary<string, (string Id, bool Deprecated)>` — the exception identifiers, keyed the same way.

**Version**: `string` (derived) — the list version.

**LicenseCount**, **ExceptionCount**: `int` (derived) — the number of license and exception identifiers.

All members are thread-safe: `Lazy<T>` loads the list once, and the tables are never changed after loading.

#### Key Methods

**TryGetLicense**: Looks up a license identifier.

- *Parameters*: `string id` — the identifier in any letter case; `out string? canonical`; `out bool deprecated`.
- *Returns*: `bool` — true when the identifier is on the list.
- *Preconditions*: `id` is not null.
- *Postconditions*: When found, `canonical` is the spelling of the list and `deprecated` is its flag; otherwise
  `canonical` is null and `deprecated` is false.

**TryGetException**: Looks up a license exception identifier, with the same parameters and results as
`TryGetLicense`. The two tables are separate, so a license identifier is not found as an exception and the reverse.

**Load** (private): Reads the embedded resource line by line on first use. Comment and blank lines are skipped, the
`list-version` line sets the version, and every three-field line is added to the exception table when the kind is
`exception` and to the license table otherwise.

#### Release Record

- **Source**: `spdx/license-list-data`, tag `v3.29.0`.
- **`licenseListVersion`**: `3.29.0`; **`releaseDate`**: `2026-09-16`.
- **Entries**: 740 licenses (`licenses.json`) and 86 exceptions (`exceptions.json`), 826 identifiers.
- **Adopted on**: 2026-12-17 (SbomMark 0.1.6); the previous snapshot was `v3.27.0` (699 licenses, 79 exceptions).
- **Schema check**: the 826 identifiers equal the enumeration of the vendored CycloneDX `spdx.schema.json` (`$comment`
  `v1.1-3.29.0`).
- **Exception texts**: the 86 files `text/{licenseExceptionId}.txt` of the same tag (87,349 bytes), embedded by the
  Reporting subsystem for the third-party notices (see *Exception texts* below). The files are the text of the SPDX data
  byte for byte; the script below reproduces them.

The adopted release is a tagged release, not the default branch of the data repository: the default branch carries
unreleased identifiers that the CycloneDX schema does not have yet, and accepting them would write invalid CycloneDX.

#### Update Procedure

The list is updated by hand when a newer SPDX License List release is adopted, and it must be refreshed whenever a
valid listed identifier is rejected (SBM3048 for a reviewed conclusion, SBM4009 for a decoration license):

1. Choose a release tag of the SPDX License List whose identifiers equal the license enumeration of the official
   CycloneDX `spdx.schema.json` that the schema checks apply (`test/DemaConsulting.SbomMark.Tests/Fixtures/Schemas`, see
   the `README.md` there). Adopt only a release that the schema already has; when the schema lags behind, update the
   vendored schema first.
2. Download `json/licenses.json` and `json/exceptions.json` from the `spdx/license-list-data` repository at that tag.
3. Regenerate `spdx-license-list.tsv` with the script below, which keeps the header comments (the source tag and the
   release date are taken from the tag and the files), sets the `list-version` line from `licenseListVersion`, and
   writes the exceptions and then the licenses in the order of the SPDX files, one tab-separated line per entry with
   the kind, the identifier (`licenseExceptionId` or `licenseId`) and the deprecated flag (`isDeprecatedLicenseId`).
   The file uses LF line endings and UTF-8 without a byte order mark.
4. Update the expected version and counts in `SpdxLicenseList_Version_EmbeddedList_Reported`, the expected
   `licenseListVersion` (major and minor part) in `SpdxWriterTests` and in the SPDX golden files under
   `test/DemaConsulting.SbomMark.Tests/Fixtures/Golden` and `Fixtures/Reports`, and the release record above.
5. Refresh the exception texts of the notices from the same tag (see *Exception texts* below): an exception that the
   list gains needs its text, and one that it drops loses its file.
6. Run the `SpdxLicenseList` tests. `SpdxLicenseList_EmbeddedList_EqualsCycloneDxSchemaEnumeration` fails when the list
   and the vendored schema enumeration differ, so a release that is ahead of or behind the schema is not accepted, and
   `StandardLicenseTexts_FindException_EveryListedException_HasTheText` fails when the exception texts and the
   exceptions of the list differ.

```powershell
$tag = 'v3.29.0'
$out = 'src/DemaConsulting.SbomMark/Model/spdx-license-list.tsv'
$base = "https://raw.githubusercontent.com/spdx/license-list-data/$tag/json"
$licensesText = (Invoke-WebRequest "$base/licenses.json").Content
$exceptionsText = (Invoke-WebRequest "$base/exceptions.json").Content
$licenses = $licensesText | ConvertFrom-Json
$exceptions = $exceptionsText | ConvertFrom-Json
$releaseDate = [regex]::Match($licensesText, '"releaseDate":\s*"(\d{4}-\d\d-\d\d)').Groups[1].Value
$lines = @(
    '# SPDX License List identifiers that SbomMark accepts in license expressions.'
    "# Source: https://github.com/spdx/license-list-data, tag $tag, files json/licenses.json and json/exceptions.json."
    "# Release: $tag, releaseDate $releaseDate (from the files)."
    '# Update: download both files at a new tag and regenerate this file (see the SpdxLicenseList unit design).'
    '# The SPDX License List is published by the SPDX project under CC-BY-3.0; only the identifiers are used here.'
    '# Columns (tab-separated): kind (license or exception), identifier, deprecated (true or false).'
    "list-version`t$($licenses.licenseListVersion)"
)
$lines += $exceptions.exceptions | ForEach-Object {
    "exception`t$($_.licenseExceptionId)`t$("$($_.isDeprecatedLicenseId)".ToLowerInvariant())" }
$lines += $licenses.licenses | ForEach-Object {
    "license`t$($_.licenseId)`t$("$($_.isDeprecatedLicenseId)".ToLowerInvariant())" }
[IO.File]::WriteAllText((Join-Path $PWD $out), ($lines -join "`n") + "`n", [Text.UTF8Encoding]::new($false))
```

The script is run from the repository root, needs network access only for the download (the library and the tests never
use the network), and reproduces the committed file byte for byte when run at the adopted tag.

#### Exception texts

The third-party notices print the text of the license exception of a `WITH` expression (GitHub issue #98), so the
library embeds the text of every exception on the list, from the same release as the identifiers: the files
`text/{licenseExceptionId}.txt` of the `spdx/license-list-data` tag named in the data file header, one file per
exception of the list (deprecated ones included, because the list accepts them), in
`src/DemaConsulting.SbomMark/Reporting/exception-texts/` with the logical resource names
`DemaConsulting.SbomMark.Reporting.exception-texts.{id}.txt`. The texts are data of the SPDX License List, published
under CC-BY-3.0 (the same license as the identifiers), so the redistribution carries the attribution in
`THIRD-PARTY-NOTICES.md` (the hand-maintained notice of the packages), which names the identifiers, the five license
texts and the exception texts; the texts are used without change, and the notices remove a copyright placeholder line,
as they do for a license
text (see *MarkdownReporter Design*). The unit `StandardLicenseTexts` reads them; this unit only provides the
identifiers, so an expression with an exception that is not on the list is invalid (SBM1104) before it reaches the
notices. The library never downloads a text: the texts are embedded resources, so the notices need no network access.
The exception texts are refreshed with the same tag as the list, with this script (run from the repository root):

```powershell
$tag = 'v3.29.0'
$folder = 'src/DemaConsulting.SbomMark/Reporting/exception-texts'
$base = "https://raw.githubusercontent.com/spdx/license-list-data/$tag"
$exceptions = (Invoke-WebRequest "$base/json/exceptions.json").Content | ConvertFrom-Json
Remove-Item "$folder/*.txt"
foreach ($e in $exceptions.exceptions) {
    Invoke-WebRequest "$base/text/$($e.licenseExceptionId).txt" -OutFile "$folder/$($e.licenseExceptionId).txt"
}
```

#### Error Handling

`Load` throws `InvalidOperationException` when the embedded resource is missing ("The embedded resource {name} is
missing.") or has a line that is neither a comment, blank, the version line nor a three-field entry ("The embedded
resource {name} has a malformed line."). Both indicate a broken build, not a user error; `Lazy<T>` caches the exception
and rethrows it on every later access. The lookup methods do not throw for identifiers that are not on the list; they
return false.

#### Dependencies

- **.NET BCL** — `Assembly.GetManifestResourceStream`, `StreamReader`, `Lazy<T>` and `Dictionary<TKey, TValue>`.

The unit uses no other unit and no third-party library.

#### Callers

- **LicenseExpression** — validates license and exception identifiers and takes their canonical spelling.
- **Formats** — `SpdxWriter` writes the major and minor part of `Version` as the SPDX `licenseListVersion` (see
  *Formats Design*).
