### FormatRegistry

![Formats Structure](FormatsView.svg)

#### Purpose

`FormatRegistry` is the single place that lists the serializations SbomMark reads and writes, and the extension point
for new ones [D29]. It maps a detected format family and version to the adapter that reads it, and a public
`SbomFormat` value to the adapter that writes it, so that `FormatDetector` and `SbomDocument` dispatch through it
instead of naming the readers and writers. A new serialization (for example CycloneDX XML or SPDX 3.0.1 JSON-LD) is
one new adapter over the same neutral model plus one registry entry; reading it needs no public API change, and writing
it needs one additive `SbomFormat` member.

The unit is in `FormatRegistry.cs`, which holds the two adapter interfaces, the registry and the two adapters.

#### Data Model

**IFormatReader** (internal interface): `Family` (`FormatFamily`), `Versions` (`IReadOnlyList<string>`, the versions
as documents declare them) and `Read(DetectedFormat, DiagnosticList)`, which returns the loaded model.

**IFormatWriter** (internal interface): `Format` (`SbomFormat`, the public value that selects it), `Output`
(`FormatId`, the family and version it writes) and `Write(SbomModel, SbomIdentity, DiagnosticList)`, which returns the
JSON text.

**CycloneDxJsonFormat** (sealed, single `Instance`): reads CycloneDX `1.4`, `1.5`, `1.6` and `1.7` with
`CycloneDxReader` and writes CycloneDX `1.6` with `CycloneDxWriter` for `SbomFormat.CycloneDx`.

**SpdxJsonFormat** (sealed, single `Instance`): reads SPDX `2.2` and `2.3` with `SpdxReader` and writes SPDX `2.3` with
`SpdxWriter` for `SbomFormat.Spdx`.

**FormatRegistry** (static): `Readers` and `Writers`, arrays of the adapter instances fixed at type initialization.

The adapters are stateless, and the arrays never change, so the unit is thread-safe.

#### Key Methods

**FindReader**: Finds the reader of a detected format.

- *Parameters*: `FormatId format` — the detected family and version.
- *Returns*: `IFormatReader?` — the adapter whose family is the format's family and whose versions contain the
  version (ordinal comparison), or null when the format is not supported.
- *Preconditions*: `format` is not null.
- *Postconditions*: No state changes.

**GetWriter**: Gets the writer of a public format value.

- *Parameters*: `SbomFormat format` — the format to write.
- *Returns*: `IFormatWriter` — the adapter whose `Format` is the value.
- *Preconditions*: none.
- *Postconditions*: No state changes.

The adapters' `Read` and `Write` delegate to the reader and writer units unchanged.

#### Error Handling

- `FindReader` throws `ArgumentNullException` when `format` is null, and returns null (not an exception) for an
  unsupported format, so that the detector reports SBM1004 with the detected format and version.
- `GetWriter` throws `ArgumentOutOfRangeException` for a value that is not a defined `SbomFormat`; `SbomDocument.Save`
  lets it propagate, as its contract documents.
- Exceptions of the reader and writer units propagate unchanged through the adapters.

#### Dependencies

- **Formats** — `CycloneDxReader`, `CycloneDxWriter`, `SpdxReader` and `SpdxWriter`, and the `DetectedFormat` record of
  `FormatDetector` (see their designs).
- **Model** — `SbomModel`, `SbomIdentity`, `FormatId` and `FormatFamily` (see *Model Design*).
- **Api** — `SbomFormat` and `DiagnosticList` (see *Api Design*).

#### Callers

- **FormatDetector** — calls `FindReader` to decide whether a detected version is supported (see *FormatDetector
  Design*).
- **Api** — `SbomDocument.Load` calls `FindReader` and the adapter's `Read`; `SbomDocument.Save` calls `GetWriter` and
  the adapter's `Write` (see *SbomDocument Design*).
