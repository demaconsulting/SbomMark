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

#### Update Procedure

The list is updated by hand when a newer SPDX License List release is adopted:

1. Choose a release of the SPDX License List whose identifiers are all in the license enumeration of the official
   CycloneDX `spdx.schema.json` that the schema checks apply (`build.ps1` and the vendored test schemas), so that
   every identifier SbomMark accepts validates against the schema. Move the schema first when it lags behind.
2. Download `json/licenses.json` and `json/exceptions.json` from the `spdx/license-list-data` repository at the tag of
   that version.
3. Regenerate `spdx-license-list.tsv`: keep the header comments and update the tag they name, set the `list-version`
   line, and write one tab-separated line per entry with the kind (`license` for `licenses.json`, `exception` for
   `exceptions.json`), the identifier (`licenseId` or `licenseExceptionId`) and the deprecated flag
   (`isDeprecatedLicenseId`) as `true` or `false`.
4. Update the expected version and counts of the `SpdxLicenseList` unit tests and run the tests.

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
