### SbomValidator

![Commands Structure](CommandsView.svg)

#### Purpose

`SbomValidator` validates a CycloneDX or SPDX JSON document against the official JSON schema of its format and version
for the `validate` command [D81]. Its single responsibility is to read a file or stream within a fixed size, detect the
format and version from the content, hand the text to `SchemaValidator`, which applies the schema, and return what it
found as a result with coded findings. It holds no schema logic: the schemas, the engine and the reference handling are
in the `SchemaValidator` unit (see *SchemaValidator Design*). The validation is not a conformance check: whether a
document has the data that a standard asks for is `SbomDocument.Check`, which `ValidateCommand` calls for `--profile`.

The unit is a unit of the tool, not of the core library: the core library and the MSBuild extension neither contain nor
depend on the schemas or the schema engine [D81]. The unit is in `Commands/SbomValidator.cs`, in the namespace
`DemaConsulting.SbomMark.Tool.Commands`, with the result types in `SbomValidationResult.cs`. It is `internal`: the tool
has no public API, and the tests and the fuzz harness see it through `InternalsVisibleTo`.

#### Data Model

**SbomValidator**: `internal static class`; stateless and thread-safe. `MaxReportedViolations` (100) is a constant and
`SchemaVersions` the list of the six validated formats and versions (`CycloneDX 1.4` to `CycloneDX 1.7`, `SPDX 2.2` and
`SPDX 2.3`), which is the list of `SchemaValidator`.

**ValidationFinding** (immutable record): `Code` (`string`, such as `SBM8001`), `Message` (`string`) and `Location`
(`string?`, the file, for the findings that name it). The public API of the core library has no constructor for
`SbomDiagnostic`, so the tool carries its own finding, which `ValidateCommand` prints as `error {code}: {message}`, with
the location in parentheses when there is one. All findings are errors.

**SbomValidationResult**: `internal sealed class`, immutable and thread-safe:

- `Format`: `SbomFormat?` — the detected family, or null when the content is not a supported SBOM.
- `FormatVersion`: `string?` — the detected version as the document declares it, or null with `Format`.
- `IsValid`: `bool` — true exactly when `Findings` is empty.
- `Findings`: `IReadOnlyList<ValidationFinding>` — SBM1002 to SBM1004, SBM8001 (at most 100), SBM8002 and SBM8003.
- `ViolationCount`: `int` — the total number of schema violations, which can exceed the number of SBM8001 findings.

The codes SBM8001 to SBM8004 are in the diagnostic catalog of the core library, as SBM7311 is: codes that the tool
writes and the library never returns. The tool repeats the titles of the codes that it uses, because it cannot reach the
internal catalog (a test checks the messages that the unit builds).

#### Key Methods

**ReadFile(string path)** and **ValidateContent(byte[]? content, string? location)**: The two halves of
`Validate(string path)`, exposed so that a caller can read every file first and validate later from the same bytes.
`ReadFile` opens the file and reads at most 16 MiB as in step 2 below, and returns the bytes, or null when the file
holds more than the limit; `IOException` (`FileNotFoundException` included) and `UnauthorizedAccessException`
propagate. `ValidateContent` runs steps 3 to 5 on the bytes; null content is the invalid result with SBM8002 of step 2.
`Validate(string)` and `Validate(Stream)` are `ReadFile` or the bounded stream read followed by `ValidateContent`.

**Validate(string path)** and **Validate(Stream stream)**: Validate an SBOM file or stream.

- *Parameters*: the path of the file, or a readable stream that is read from its position to its end and not closed.
- *Returns*: `SbomValidationResult`.
- *Preconditions*: the argument is not null; the file exists.
- *Postconditions*: nothing is written or changed; a document that does not conform is a result, never an exception.

The algorithm is:

1. A path that is not a file (missing, empty or a folder) is a `FileNotFoundException`, a usage error of the command.
2. Read at most 16 MiB, counting the bytes that the opened stream delivers and never a size that was looked at earlier.
   More than the limit is an invalid result with SBM8002 that names the limit, without a parse.
3. Detect the format from the content, never from a file name. The core library's detector is internal and the tool uses
   only the public API, so the few rules of the detector are repeated here (decision D24): the text, without a leading
   byte order mark, must parse as JSON, and a string that escapes a surrogate without its pair is refused as well
   (SBM1002); the root must be an object (SBM1003); a CycloneDX document has `bomFormat` `CycloneDX` with a
   `specVersion`, an SPDX 2.x document has `spdxVersion`, and an SPDX 3 document is JSON-LD (`@context` or `@graph`),
   which has no schema (SBM1004); anything else is not an SBOM (SBM1003). A version that is not in `SchemaVersions` is
   SBM1004 whose message names the detected version and every version that is validated, so that the reader knows what
   to convert to. The finding of SBM1004 carries the file as its location. A test proves that the versions of the
   schemas are exactly the versions that the public `SbomDocument.Load` does not refuse with SBM1004.
4. Validate the text with `SchemaValidator.Validate`. Each violation becomes an SBM8001 finding whose message is the
   location, the kind and the line; only the first 100 are listed and the result keeps the total. SBM8002 (the engine
   cannot parse the text or convert a number) and SBM8003 (no schema) become findings of an invalid result.
5. No finding means a valid result with the format and the version.

#### Error Handling

Only a call that names nothing to validate fails: a `FileNotFoundException` for a file that does not exist, and
`ArgumentNullException` for a null argument. An embedded schema that is missing (SBM8004) propagates as
`SchemaValidationException`, and any other exception of the validation is turned into SBM9001 (a
`SchemaValidationException` with the exception as its inner exception and the message of its base exception, which
names for example the assembly of the schema engine that a bundled copy of the tool does not have). `IOException` and
`UnauthorizedAccessException` from reading the file propagate.

#### Dependencies

- **SchemaValidator** — the schemas and the schema engine.
- **SbomMarkCore public API** — `SbomFormat`.
- **.NET BCL** — `System.Text.Json` for the detection.

#### Callers

- **ValidateCommand** — see *ValidateCommand Design*.
- **Fuzz harness** — the `schema` target drives `Validate(Stream)` with arbitrary bytes (decision D73); the target is
  compiled into and replayed by the tool tests.
