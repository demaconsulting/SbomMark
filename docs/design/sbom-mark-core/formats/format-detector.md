### FormatDetector

![Formats Structure](FormatsView.svg)

#### Purpose

`FormatDetector` decides the format family and version of an SBOM from its JSON content, never from the file name,
because SBOM files are routinely misnamed [D24]. Its single responsibility is to accept the formats that the format
registry has a reader for (CycloneDX 1.4 to 1.7 and SPDX 2.2 and 2.3) and to reject everything else with an error
diagnostic that names what was found [D24].

The unit is in `FormatDetector.cs`, which also holds the `DetectedFormat` record that carries the result to the
readers.

#### Data Model

**DetectedFormat** (immutable record):

- `Format`: `FormatId` — the format family (`CycloneDx` or `Spdx`) and the version text (`1.4`, `1.5`, `1.6`, `2.2`
  or `2.3`), see *SbomModel Design*.
- `Json`: `string` — the decoded JSON text without a byte order mark, which the reader deserializes.

`FormatDetector` is a stateless static class and is thread-safe.

#### Key Methods

**Detect**: Detects the format of a document.

- *Parameters*: `byte[] content` — the raw bytes of the document, UTF-8 with or without a byte order mark.
- *Returns*: `DetectedFormat` — the format and the decoded JSON text.
- *Preconditions*: `content` is not null.
- *Postconditions*: The content is unchanged; the result depends only on the content.

The algorithm is:

1. Skip a leading UTF-8 byte order mark (`EF BB BF`) and decode the rest as UTF-8 (`Utf8Text.Decode` of the Generation
   subsystem, shared with the other readers of text inputs); invalid byte sequences are
   replaced, not rejected, so that the JSON parser decides.
2. Parse the text with `System.Text.Json.JsonDocument` (trailing commas and comments are not allowed). A parse failure,
   including empty content, is SBM1002 with the parser message.
3. A root that is not a JSON object is SBM1003 ("the JSON root is not an object").
4. **CycloneDX**: when the root has `bomFormat` equal to `CycloneDX` (ordinal comparison), the version is the string
   `specVersion` (`unknown` when absent). A version that `FormatRegistry.FindReader` has a reader for gives the
   CycloneDX format; any other version is SBM1004 naming `CycloneDX {version}`.
5. **SPDX 2.x**: otherwise, when the root has a string `spdxVersion`, the version is that text without the `SPDX-`
   prefix. The version is read from the raw JSON, so that one set of data types serves SPDX 2.2 and 2.3. A version
   that `FormatRegistry.FindReader` has a reader for gives the SPDX format; any other version is SBM1004
   naming `SPDX {version}`.
6. **SPDX 3**: otherwise, a root with `@context` or `@graph` is a JSON-LD document and is SBM1004 naming `SPDX` and the
   version found in the context address (the path segment after `/rdf/`, as in
   `https://spdx.org/rdf/{version}/spdx-context.jsonld`), or `SPDX 3` when no version can be found.
7. Any other object is SBM1003 ("it has neither bomFormat nor spdxVersion").

#### Error Handling

All rejections are thrown as `SbomException` carrying one error diagnostic created by `DiagnosticCatalog.Exception`:

- SBM1002 when the content is not JSON; the `JsonException` is the inner exception. It is also SBM1002 when a string
  or a member name escapes a surrogate without its pair (`"\uD800"`), which JSON admits but which is not text; the
  `InvalidOperationException` of the JSON reader is the inner exception (decision D73).
- SBM1003 when the content is JSON but not an SBOM.
- SBM1004 when the content is an SBOM of an unsupported family or version; the message names the detected format and
  version.

The surrogate check of decision D73 runs in one forward pass of a `Utf8JsonReader` over the parsed text, without
recursion, before the family is detected, so that no reader (and not the detection itself) ever reads such a string.
Null values are left to the readers: a null member value is accepted, and a null element of an array is refused by the
readers only in the arrays that the format types define, so that a member that the types do not define keeps it (see
*CycloneDxReader Design* and *SpdxReader Design*).

`Detect` throws `ArgumentNullException` when `content` is null. Nothing is handled locally; `SbomDocument` lets the
`SbomException` propagate to the caller of `Load` (see *Api Design*). SBM1001 (file not found) is raised by the Api
subsystem before detection.

#### Dependencies

- **Model** — `FormatId` and `FormatFamily` (see *SbomModel Design*).
- **Api** — `DiagnosticCatalog` and `SbomException` for the error diagnostics (see *Api Design*).
- **Formats** — `FormatRegistry.FindReader`, which decides whether a detected version is supported (see *FormatRegistry
  Design*).
- **Generation** — `Utf8Text`, the decoding that skips a byte order mark (see *ConfinedFiles Design*).
- **.NET BCL** — `System.Text.Json.JsonDocument` and `System.Text.UTF8Encoding`.

#### Callers

- **Api** — `SbomDocument.Load` calls `Detect` and passes the result to the reader adapter that `FormatRegistry`
  finds for the detected format (see *Api Design*).
- **Formats** — `CycloneDxReader` and `SpdxReader` consume the `DetectedFormat` record.
