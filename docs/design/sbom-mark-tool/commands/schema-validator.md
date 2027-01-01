### SchemaValidator

![Commands Structure](CommandsView.svg)

#### Purpose

`SchemaValidator` validates the JSON text of an SBOM against the official JSON schema of its format and version, which
the tool assembly embeds, without network access [D81]. Its single responsibility is to select and load the right
schema and to turn the violations that the schema engine reports into SbomMark's own `SchemaViolation` records. It is
the only code of the tool that references NJsonSchema and the libraries that NJsonSchema brings (architecture test
`CommandsSubsystem_NJsonSchema_ReferencedOnlyBySchemaValidator`); no NJsonSchema type leaves the unit. The core library
and the MSBuild extension neither contain nor depend on the unit, the schemas or the engine (architecture test
`FormatsSubsystem_NJsonSchema_NotReferencedByTheCoreLibrary`).

The unit is in `Commands/SchemaValidator.cs`, which also holds the `SchemaViolation` record, and
`Commands/SchemaValidationException.cs`, the exception that carries a code of the validation. The schemas are embedded
from `Commands/Schemas/`, whose `README.md` records the source, the commit or tag, the SHA-256 and the license of each
file.

#### Data Model

**SchemaViolation** (immutable record):

- `Path`: `string` — the location in the document as NJsonSchema writes it, for example `#/components[0].type`.
- `Kind`: `string` — the kind of violation, for example `NotInEnumeration` or `PropertyRequired`.
- `Line`: `int` — the line in the document text, or 0 when it is not known.

**SchemaValidationException** (`public sealed class`, only because an exception type is, rule S3871; the tool has no
public API): a failure of the validation that has a code (`Code`) and a message that is the title of the code, a colon
and the detail. It is thrown for SBM8002, SBM8003 and SBM8004, and by `SbomValidator` for SBM9001. The tool cannot
create a `SbomDiagnostic`, so the exception carries the code and the message itself.

**Schemas** (private table): the six versions with their family, version, resource folder and root file name:
CycloneDX 1.4, 1.5, 1.6 and 1.7 (`cyclonedx/bom-1.N.schema.json`), SPDX 2.2 (`spdx-2.2/spdx-schema.json`) and SPDX 2.3
(`spdx-2.3/spdx-schema.json`). A test proves that the versions equal the versions that the core library reads (through
its public load).

**Loaded** (private, static): a concurrent dictionary of the loaded schemas by resource, each in a `Lazy`, so a schema
is parsed once per process on first use and shared. `SchemaValidator` is a static class; its only state is this cache of
immutable loaded schemas, and it is thread-safe.

**EmbeddedReferenceResolver** (internal nested class): the `JsonReferenceResolver` that loads a schema with its
references.

#### Key Methods

**Validate**: Validates JSON text against the schema of a format and version.

- *Parameters*: `SbomFormat family` and `string version` — the detected format and the version as the document declares
  it; `string json` — the JSON text of the document.
- *Returns*: `IReadOnlyList<SchemaViolation>` — the violations in the order of the schema engine; empty when the
  document conforms.
- *Preconditions*: the version and the text are not null.
- *Postconditions*: nothing is read except the embedded resources; the document is not changed.

The algorithm is:

1. Find the row of the table for the family and the version; none is SBM8003 naming the format and version.
2. Get the schema from the cache, loading it on the first call: the text of the root schema is read from the embedded
   resource `DemaConsulting.SbomMark.Tool.Commands.Schemas.{folder}.{file}` (a missing resource is SBM8004) and given to
   `JsonSchema.FromJsonAsync` with a resolver. The asynchronous load runs on the thread pool and is awaited, because
   every read is in memory.
3. Validate the text with `JsonSchema.Validate`; the text is parsed by Newtonsoft.Json with its nesting limit of 64. A
   `JsonReaderException` (text that is not JSON for that parser, or nested too deeply) is SBM8002 with its message, and
   so is an `InvalidCastException` (an integer beyond 64 bits, which the engine cannot convert; the fuzz target found
   it).
4. Replace each violation that wraps a single child schema (the error of an array item) by the violations it holds, so
   that the location names the member that is wrong, and describe each as a `SchemaViolation`. A choice between several
   schemas (`anyOf`, `oneOf`) stays one violation at the place of the choice.

**Resolver**: the schemas refer to each other by relative file names (`spdx.schema.json`, `jsf-0.82.schema.json` and,
for CycloneDX 1.7, `cryptography-defs.schema.json`), and a schema that is loaded from text has no folder. The
NJsonSchema resolver would combine the name with the current folder and read the file system, so the unit overrides
`ResolveFileReferenceAsync`: it takes the file name after the last `/` or `\` of the path that the engine built, and
loads that file from the resources of the same folder with the same resolver. The references come from the embedded
schemas, never from a document that is validated, and a name that is not an embedded resource is SBM8004.
`ResolveUrlReferenceAsync` is overridden to throw `InvalidOperationException` naming the URL, so that a schema is never
fetched from the network.

**Versions** and **ResourceNames**: the display names of the six versions (`CycloneDX 1.4` and so on), which
`SbomValidator.SchemaVersions` returns, and the names of the embedded resources, which a test compares with the
resources of the assembly.

#### Error Handling

All failures are thrown as `SchemaValidationException`: SBM8002 (the engine cannot parse the text or convert a number),
SBM8003 (no schema for the format or version) and SBM8004 (an embedded schema resource is missing, which means that the
package is damaged). `SbomValidator` turns SBM8002 and SBM8003 into findings of the result and lets SBM8004 propagate.
Any other exception of the engine (for example the refusal of a URL, or the assembly of the engine that the copy of the
tool in the MSBuild extension does not have) is a defect and is turned into SBM9001 by `SbomValidator`. `Validate`
throws `ArgumentNullException` for a null argument.

**IsEngineAvailable**: whether the schema engine can be loaded by this copy of the tool. It is probed once per process
with `Assembly.Load` of the simple name `NJsonSchema`, in a method that names no type of the engine, and is false only
when that load throws `FileNotFoundException` (the bundled tool of the MSBuild package leaves the four assemblies out,
decision D81). The self-test uses it to skip the test of the `validate` command in such a copy. It never looks at a
path.

#### Dependencies

- **SbomMarkCore public API** — `SbomFormat`.
- **NJsonSchema** (OTS) — the schema engine; see *NJsonSchema*. The unit also uses `JsonReaderException` of
  Newtonsoft.Json, which NJsonSchema brings.
- **.NET BCL** — the manifest resources of the assembly.

#### Callers

- **SbomValidator** — `SbomValidator.Validate` calls `Validate` after it detected the format (see *SbomValidator
  Design*).
