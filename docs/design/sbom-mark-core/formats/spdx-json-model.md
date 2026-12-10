### SpdxJsonModel

![Formats Structure](FormatsView.svg)

#### Purpose

`SpdxJsonModel` is SbomMark's own data model of SPDX JSON (decision D29). It gives the SPDX reader and writer typed
access to the members they read and write, fixes the name, order, omission and escaping of every written member, keeps
every other member with its raw JSON for the round trip of decision D21, and contains no SbomMark logic: mapping
between SPDX and the neutral model stays in the reader and the writer.

The types are authored from the official SPDX 2.3 JSON schema `schemas/spdx-schema.json` of the SPDX specification
repository (tag `v2.3`); SPDX 2.2 documents read through the same types. The unit is in `SpdxJsonModel.cs` (the data
types) and `SpdxJsonContext.cs` (the serialization context and the value converters), and uses the shared converter
bases of the FormatShared unit (see *FormatShared Design* and *CycloneDxJsonModel Design*).

#### Data Model

All types are internal, sealed, have no base class, and hold settable properties; the declaration order of the
properties is the JSON output order. Every type has `Extensions` (`Dictionary<string, JsonElement>?`, JSON extension
data), which receives the members that the type does not declare, including the deprecated `artifactOfs` and
`fileDependencies` of SPDX 2.2 files and the excluded files of a verification code; the writers never set it.

The JSON members of each type, in output order:

- `SpdxJsonDocument`: `SPDXID`, `spdxVersion`, `creationInfo`, `name`, `dataLicense`, `comment`, `externalDocumentRefs`
  (counted), `hasExtractedLicensingInfos`, `annotations` (counted), `revieweds` (counted) (deprecated),
  `documentDescribes` (deprecated; read only), `documentNamespace`, `packages`, `files`, `snippets` (counted),
  `relationships`
- `SpdxJsonCreationInfo`: `comment`, `created` (`DateTime`), `creators`, `licenseListVersion`
- `SpdxJsonPackage`: `SPDXID`, `annotations` (counted), `attributionTexts`, `builtDate` (counted), `checksums`,
  `comment`, `copyrightText`, `description`, `downloadLocation`, `externalRefs`, `filesAnalyzed`, `homepage`,
  `licenseComments`, `licenseConcluded`, `licenseDeclared`, `licenseInfoFromFiles`, `name`, `originator`,
  `packageFileName`, `packageVerificationCode`, `primaryPackagePurpose`, `hasFiles`, `releaseDate` (counted),
  `sourceInfo`, `summary`, `supplier`, `validUntilDate` (counted), `versionInfo`
- `SpdxJsonFile`: `SPDXID`, `annotations` (counted), `checksums`, `comment`, `copyrightText`, `fileContributors`,
  `fileName`, `fileTypes`, `attributionTexts`, `licenseComments`, `licenseConcluded`, `licenseInfoInFiles`, `noticeText`
- `SpdxJsonRelationship`: `spdxElementId`, `comment`, `relationshipType`, `relatedSpdxElement`
- `SpdxJsonChecksum`: `algorithm`, `checksumValue`
- `SpdxJsonExternalRef`: `comment`, `referenceCategory`, `referenceLocator`, `referenceType`
- `SpdxJsonVerificationCode`: `packageVerificationCodeValue`
- `SpdxJsonExtractedLicense`: `licenseId`, `extractedText`, `name`, `seeAlsos`

Members marked (counted) are sections that SbomMark only counts: they are typed as `JsonElement` (or a list of them), so
their content is kept as raw JSON and not validated. The writer sets `spdxVersion` to `SPDX-2.3` and `dataLicense` to
`CC0-1.0`. Enumerated values (`relationshipType`, `primaryPackagePurpose`, `fileTypes`, checksum `algorithm`,
`referenceCategory`) are strings in their canonical specification spelling.

**SpdxJsonContext**: the System.Text.Json source-generated context for `SpdxJsonDocument`, with the options two-space
indentation, camel-case names (explicit `SPDXID`), null members omitted, and the default JavaScript encoder. The
creation time uses the ISO 8601 format of System.Text.Json: a time with `Z` reads as UTC, a time with an offset as local
time, and a UTC time in whole seconds writes as `yyyy-MM-ddTHH:mm:ssZ`. `SpdxJsonContext.Default` is immutable and
thread-safe.

**Converters**: one `EnumeratedStringConverter` subclass per enumeration with its value list from the 2.3 schema
(`SpdxRelationshipTypeConverter`, `SpdxPurposeConverter`, `SpdxFileTypeConverter`, `SpdxChecksumAlgorithmConverter`,
`SpdxReferenceCategoryConverter`), and `SpdxFileTypeListConverter` for the file type list. Checksum algorithms and
reference categories treat a hyphen and an underscore as equal, because SPDX 2.2 documents write `PACKAGE_MANAGER` and
SPDX 2.3 writes `PACKAGE-MANAGER`; they are written in the 2.3 spelling.

The data types are not thread-safe for concurrent mutation; one instance serves one read or write.

#### Key Methods

The unit has no methods of its own beyond the converters (see *CycloneDxJsonModel Design* for
`EnumeratedStringConverter` and `EnumeratedStringListConverter`); callers use
`JsonSerializer.Serialize(document, SpdxJsonContext.Default.SpdxJsonDocument)` and
`JsonSerializer.Deserialize(json, SpdxJsonContext.Default.SpdxJsonDocument)`.

#### Error Handling

- A JSON token of the wrong kind (an enumerated value that is not a string, a file type list that is not an array, a
  creation time that is null or not a date), or an enumerated value outside the list, throws a `JsonException`; the
  document API reports it as SBM1003.

Nothing is handled locally.

#### Dependencies

- **System.Text.Json** — the serializer, its source generator and `JsonElement` (part of the framework on `net10.0` and
  `net11.0`; the System.Text.Json package on `netstandard2.0`).
- **Polyfill** — language support for the `netstandard2.0` build.

The unit uses no other unit and no third-party SBOM format library (decision D29).

#### Callers

- **SpdxReader** — deserializes the detected text into `SpdxJsonDocument` (see *SpdxReader Design*).
- **SpdxWriter** — builds an `SpdxJsonDocument` from the model and serializes it (see *SpdxWriter Design*).
