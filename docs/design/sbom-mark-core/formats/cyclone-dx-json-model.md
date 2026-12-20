### CycloneDxJsonModel

![Formats Structure](FormatsView.svg)

#### Purpose

`CycloneDxJsonModel` is SbomMark's own data model of CycloneDX JSON (decision D29). It gives the CycloneDX reader and
writer typed access to the members they read and write, fixes the name, order, omission and escaping of every written
member, keeps every other member with its raw JSON for the round trip of decision D21, and contains no SbomMark logic:
mapping between CycloneDX and the neutral model stays in the reader and the writer.

The types are authored from the official CycloneDX 1.6 JSON schema `bom-1.6.schema.json` of the CycloneDX
specification repository (commit `55343ba19dee1785acf1ce9191540d5fd7b590db`); CycloneDX 1.4 and 1.5 documents read
through the same types. The unit is in `CycloneDxJsonModel.cs` (the data types), `CycloneDxJsonContext.cs` (the
serialization context and the value converters) and the shared converter bases `EnumeratedStringConverter` and
`EnumeratedStringListConverter` of the FormatShared unit (see *FormatShared Design*), which it shares with the
SpdxJsonModel unit.

#### Data Model

All types are internal, sealed, have no base class, and hold settable properties; the declaration order of the
properties is the JSON output order. Every type has `Extensions` (`Dictionary<string, JsonElement>?`, JSON extension
data), which receives the members that the type does not declare; the writers never set it.

The JSON members of each type, in output order:

- `CdxBom`: `bomFormat` (always `CycloneDX`), `specVersion`, `serialNumber`, `version` (integer), `metadata`,
  `components`, `services` (counted), `externalReferences`, `dependencies`, `compositions`, `vulnerabilities` (counted),
  `annotations` (counted), `properties`, `formulation` (counted), `declarations` (counted), `definitions` (counted),
  `citations` (counted), `signature` (counted)
- `CdxMetadata`: `timestamp`, `lifecycles`, `tools`, `authors`, `component`, `manufacturer`, `manufacture` (deprecated),
  `supplier`, `licenses`, `properties`
- `CdxTools`: `components`, `services` (counted); the legacy 1.4 array is read into `LegacyTools` (`CdxLegacyTool`:
  `vendor`, `name`, `version`, `hashes`, `externalReferences`) and never written
- `CdxLifecycle`: `phase`, `name`, `description`
- `CdxComponent`: `type`, `bom-ref`, `supplier`, `manufacturer`, `authors`, `author` (deprecated), `publisher`, `group`,
  `name`, `version`, `description`, `scope`, `hashes`, `licenses`, `copyright`, `cpe`, `purl`, `swid` (counted),
  `pedigree` (counted), `externalReferences`, `properties`, `components`, `evidence` (counted), `releaseNotes`
  (counted), `modelCard` (counted), `data` (counted), `cryptoProperties` (counted), `signature` (counted)
- `CdxOrganizationalEntity`: `name`, `url` (array), `contact`
- `CdxOrganizationalContact`: `name`, `email`
- `CdxHash`: `alg`, `content`
- `CdxLicenseChoice`: `license`, `expression`, `acknowledgement`
- `CdxLicense`: `id`, `name`, `text`, `properties`, `acknowledgement`
- `CdxAttachedText`: `contentType` (default `text/plain`), `encoding`, `content`
- `CdxExternalReference`: `url`, `type`, `comment`, `hashes`
- `CdxProperty`: `name`, `value`
- `CdxDependency`: `ref`, `dependsOn`, `provides`
- `CdxComposition`: `aggregate`, `assemblies`, `dependencies`, `vulnerabilities`

Members marked (counted) are sections that SbomMark only counts: they are typed as `JsonElement` (or a list of them), so
their content is kept as raw JSON and not validated. Enumerated values (component `type` and `scope`, hash `alg`,
external reference `type`, composition `aggregate`, lifecycle `phase`, license `acknowledgement`) are strings in their
canonical specification spelling.

**CycloneDxJsonContext**: the System.Text.Json source-generated context for `CdxBom`, `CdxTools`, the legacy tools and
the lists and entities that the extension bags store and restore (properties, external references, license choices,
lifecycles, compositions, dependencies, components and organizational entities) list, with the options two-space
indentation, camel-case names (explicit `bom-ref`), null members omitted, and the default JavaScript encoder (non-ASCII
and `+ < > & ' "` escaped as upper-case `\uXXXX`). Reading is strict JSON and case-sensitive.
`CycloneDxJsonContext.Default` is immutable and thread-safe.

**Converters**:

- `CdxTimestampConverter` (on `metadata.timestamp`): reads any date and time text with the invariant culture, applies
  an offset, and stores UTC (a time without an offset is taken as UTC); writes `yyyy-MM-ddTHH:mm:ssZ`.
- `CdxToolsConverter` (on `metadata.tools`): reads an array into `LegacyTools` and an object into `CdxTools` with the
  caller's options, so that the read type descriptions of the reader apply inside the tools, and refuses a null legacy
  tool with a `JsonException` (decision D73); writes the object.
- One `EnumeratedStringConverter` subclass per enumeration (`CdxComponentTypeConverter`, `CdxScopeConverter`,
  `CdxHashAlgorithmConverter`, `CdxExternalReferenceTypeConverter`, `CdxAggregateConverter`,
  `CdxLifecyclePhaseConverter`, `CdxAcknowledgementConverter`), each with its value list from the 1.6 schema. The hash
  algorithms also list the Streebog algorithms, and the external reference types the patent and citation types, of
  CycloneDX 1.7, so that documents the previous implementation read still read; the readers count them as unsupported
  or unmapped.

The data types are not thread-safe for concurrent mutation; one instance serves one read or write.

#### Key Methods

The unit has no methods of its own beyond the converters; callers use
`JsonSerializer.Serialize(bom, CycloneDxJsonContext.Default.CdxBom)` and
`JsonSerializer.Deserialize(json, CycloneDxJsonContext.Default.CdxBom)`.

**EnumeratedStringConverter.Read**: Reads an enumerated value.

- *Parameters*: the JSON reader at a token.
- *Returns*: `string` — the canonical specification spelling.
- *Algorithm*: the value matches a specification value ignoring the letter case, and, when the enumeration allows both
  spellings, with a hyphen and an underscore treated as equal. Composition aggregates and the SPDX enumerations other
  than checksum algorithms and reference categories do not treat them as equal, because their specifications use one
  spelling only.
- *Postconditions*: the result is one of the listed values.

**EnumeratedStringConverter.Write**: writes the value unchanged.

**EnumeratedStringListConverter.Read**: reads a JSON array whose elements are enumerated values with the element
converter; **Write** writes the array.

#### Error Handling

- A JSON token of the wrong kind (a tools value that is neither an array nor an object, an enumerated value that is not
  a string, a version that is not an integer), or an enumerated value outside the list, throws a `JsonException`
  without a message, so that System.Text.Json adds the JSON path, line and position; the document API reports it as
  SBM1003.
- A timestamp text that is not a date throws the `FormatException` of `DateTime.Parse`, which the document API reports
  as SBM9001, as the previous implementation did.
- A JSON null for an enumerated value or the tools reads as an absent value.

Nothing is handled locally.

#### Dependencies

- **System.Text.Json** — the serializer, its source generator and `JsonElement` (part of the framework).

The unit uses no other unit and no third-party SBOM format library (decision D29).

#### Callers

- **CycloneDxReader** — deserializes the detected text into `CdxBom` (see *CycloneDxReader Design*).
- **CycloneDxWriter** — builds a `CdxBom` from the model and serializes it (see *CycloneDxWriter Design*).
