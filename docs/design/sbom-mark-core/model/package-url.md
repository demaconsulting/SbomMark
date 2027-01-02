### PackageUrl

![Model Structure](ModelView.svg)

#### Purpose

`PackageUrl` parses package URLs (purls) and renders them in a canonical form with per-type rules [D27]. Its single
responsibility is to turn the purl text of a source into one spelling, so that the same package gets the same purl in
every SBOM, and to provide the identity key under which case variants of one NuGet package collapse into one
component.

#### Data Model

Instances are immutable and thread-safe; they are created only by `TryParse` and `Parse`.

**Type**: `string` — the package type in lowercase, for example `nuget`.

**Namespace**: `IReadOnlyList<string>` — the decoded namespace segments; empty when there is no namespace.

**Name**: `string` — the decoded package name.

**Version**: `string?` — the decoded version, or null.

**Qualifiers**: `IReadOnlyDictionary<string, string>` — the decoded qualifiers, keyed by lowercase name in ordinal
order; qualifiers with an empty value are dropped.

**Subpath**: `IReadOnlyList<string>` — the decoded subpath segments; empty when there is no subpath.

**Key**: `string` (derived) — the identity key: for `nuget` purls the canonical purl with the name and the version in
lowercase, because NuGet ids and release labels compare case-insensitively; for every other type the canonical purl.

Per-type canonicalization applied while parsing:

- `github` and `bitbucket`: the namespace and the name are lowercased (repository hosts are case-insensitive).
- `pypi`: the name is lowercased and `_` becomes `-`.
- `nuget`: the name keeps its case in the purl, because NuGet displays it; only `Key` lowercases it.
- Every other type keeps the namespace, name and version as written.

#### Key Methods

**TryParse**: Parses and canonicalizes a purl.

- *Parameters*: `string? text` — the purl text; `out PackageUrl? purl`.
- *Returns*: `bool` — true when the text is a valid purl.
- *Preconditions*: None.
- *Postconditions*: On true, `purl` holds the canonical parts; on false, `purl` is null.

The parser follows the purl specification `pkg:type/namespace/name@version?qualifiers#subpath`:

1. The text is trimmed, and the subpath (after the last `#`) and the qualifiers (after the last `?`) are split off
   from the right. Subpath segments that are empty, `.` or `..` are dropped, before and after percent-decoding: the
   canonical text writes `.` unencoded, so a segment `%2E` that was kept would be dropped when the canonical text is
   parsed again, and the canonical text would not be stable (decision D73).
2. The scheme must be `pkg` in any letter case; slashes after the scheme are ignored.
3. The type runs to the next slash, is lowercased, and must consist of ASCII letters, digits, `.`, `+` and `-` and not
   start with a digit.
4. The version follows the last `@`, the name is the last remaining segment and the other segments are the namespace.
   A name is required, and a `@` without a version is invalid.
5. Each qualifier is `key=value`; the key is lowercased and must consist of letters, digits, `.`, `-` and `_`, and a
   repeated key is invalid.
6. Every part is percent-decoded (malformed escapes are kept literally), and the per-type rules are applied.

**Parse**: Calls `TryParse` and returns the purl.

- *Parameters*: `string text`.
- *Returns*: `PackageUrl`.
- *Preconditions*: None.
- *Postconditions*: The returned purl is canonical.

**ToString**: Renders the canonical purl: `pkg:`, the type, the namespace segments, the name, `@` and the version when
present, `?` and the qualifiers joined with `&` in key order when present, and `#` and the subpath segments when
present. Each part is percent-encoded from its UTF-8 bytes, keeping ASCII letters, digits, `.`, `-`, `_`, `~` and `:`
and writing every other byte as `%` with two uppercase hexadecimal digits, so equal parts always render the same way.

**SameIdentity**: Checks whether two purl texts name the same package (decision D82).

- *Parameters*: `string? left`, `string? right`.
- *Returns*: `bool` — true when both parse and their identity keys are equal after the qualifiers (`?`) and the subpath
  (`#`) are cut off, so that a purl written without the `repository_url` qualifier that generation adds still names
  the package. `DecorationEngine` (relationship ends and overrides) uses it, and `WaiverEngine` uses it for the `purl:`
  reference of a waiver that leaves out the qualifiers and the subpath, and only to find the candidates: a waiver
  reference names a component by its full canonical `Key`, and the base identity names one only when exactly one
  component has it (see *WaiverEngine Design*, `FindByPurl`). It replaces a private copy in the decoration engine.
- *Postconditions*: No state is changed; null or invalid text gives false.

#### Error Handling

`TryParse` does not throw; it returns false for null text, a missing or wrong scheme, an invalid type, a missing name,
an empty version, or an invalid or repeated qualifier key. `Parse` throws `FormatException` ("'{text}' is not a valid
package URL.") in those cases. `ModelOrdering` keeps a purl that does not parse as written by its source.

#### Dependencies

- **.NET BCL** — `Uri.UnescapeDataString`, `Encoding.UTF8`, `StringBuilder` and `SortedDictionary<TKey, TValue>`.

The unit uses no other unit and no third-party library.

#### Callers

- **ModelOrdering** — canonicalizes the purl of every component and groups NuGet components by `Key` to merge their
  case variants.
- **DecorationEngine** and **WaiverEngine** — `SameIdentity` for a purl reference; `WaiverEngine` also uses `Parse`,
  `TryParse` and `Key` to compare a waiver reference with the full canonical package URL.
