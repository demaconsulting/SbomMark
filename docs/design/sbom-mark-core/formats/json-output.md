### JsonOutput

![Formats Structure](FormatsView.svg)

#### Purpose

`JsonOutput` turns the JSON text of both writers into deterministic bytes. System.Text.Json writes indented JSON with
`Environment.NewLine`, which is CRLF on Windows (experiment E8), so identical models would otherwise give different
bytes on different operating systems. The single responsibility of the unit is the byte normalization: every line ends
in LF, the text ends with exactly one newline, and it is encoded as UTF-8 without a byte order mark. The serializer's
default escaping is kept.

The unit is in `JsonOutput.cs`.

#### Data Model

**Utf8NoBom**: `UTF8Encoding` — the UTF-8 encoding without a byte order mark, created once.

`JsonOutput` is a stateless static class and is thread-safe.

#### Key Methods

**Normalize**: Normalizes JSON text to deterministic bytes.

- *Parameters*: `string json` — the JSON text of a writer.
- *Returns*: `byte[]` — the UTF-8 bytes with LF line endings and one final newline, without a byte order mark.
- *Preconditions*: `json` is not null.
- *Postconditions*: The same text always gives the same bytes.

The text is processed in this order: every CRLF becomes LF, every remaining lone CR becomes LF, all trailing LF
characters are removed, and one LF is appended. The result is encoded with `Utf8NoBom`.

**Write**: Writes normalized JSON text to a stream.

- *Parameters*: `string json` — the JSON text; `Stream stream` — the writable stream.
- *Returns*: `void`.
- *Preconditions*: `json` and `stream` are not null; `stream` is writable.
- *Postconditions*: The bytes of `Normalize` are written at the current position of the stream, the stream is flushed
  and it is left open for the caller.

#### Error Handling

- `Normalize` throws `ArgumentNullException` when `json` is null; `Write` throws it when `stream` or `json` is null.
- Exceptions of the stream (for example `IOException` or `NotSupportedException` for a read-only stream) propagate to
  the caller.

Nothing is handled locally.

#### Dependencies

- **.NET BCL** — `System.Text.UTF8Encoding` and `System.IO.Stream`.

The unit uses no other unit and no third-party library.

#### Callers

- **Api** — `SbomDocument.Save` calls `Write` with the text of `CycloneDxWriter.Write` or `SpdxWriter.Write` (see
  *Api Design*).
