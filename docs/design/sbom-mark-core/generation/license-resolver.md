### LicenseResolver

![Generation Structure](GenerationView.svg)

#### Purpose

`LicenseResolver` resolves the license of a package from its nuspec (decisions D5 and D23). Its single responsibility is
to decide whether a license is declared, concluded or unresolved, and to give it the right identifier, without network
access.

The unit is in `LicenseResolver.cs`, which also holds the record `LicenseResolution`.

#### Data Model

**LicenseResolution**: `sealed record` — `Declared` (the declared license), `Concluded` (the concluded license, or
`NOASSERTION` when no conclusion has a basis) and `Provenance` (the basis of the concluded license, or null).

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
  package-relative file; `bool concludeFromDeclared`; `bool ships` (default true; false for a build-only or development
  component, decision D50).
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
   provenance `url-table`, reported as SBM3005 (information); any other URL is `NOASSERTION`, reported as SBM3004
   (SBM3045, information, when the component does not ship).
4. A nuspec without any license information is `NOASSERTION`, reported as SBM3004 (SBM3045 when the component does
   not ship).
5. When `concludeFromDeclared` is true and nothing is concluded yet, the declared license is copied to the concluded
   license with the provenance `declared-copy` (decision D23).

**LicenseRefId**: Creates the identifier `LicenseRef-sbommark-{sanitized id}-{hash12}` from the package id (characters
other than ASCII letters, digits and `.` become `-`) and the first 12 hexadecimal digits of the SHA-256 of the UTF-8
text. The same text always gives the same identifier, and different texts never share one.

#### Error Handling

- Nothing throws for bad license data: an unresolved license is the warning SBM3004, a missing license file is the
  warning SBM3015, an invalid expression is the warning SBM1104, and the license value is `NOASSERTION`.
- The severity is fixed by the catalog: unresolved is a warning for a component that ships and information for one that
  does not, and mapped from a URL is always information.
- A `readLicenseFile` that throws propagates to the caller.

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
