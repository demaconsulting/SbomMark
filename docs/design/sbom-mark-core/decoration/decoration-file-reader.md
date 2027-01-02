### DecorationFileReader

![Decoration Structure](DecorationView.svg)

#### Purpose

`DecorationFileReader` reads a decoration file under the strict YAML profile of decision D3 and produces the validated
data that `DecorationEngine` applies. Its single responsibility is to make the file unambiguous: every scalar is a
string, the YAML constructs that hide meaning are rejected, variables never change structure, and every error names the
file, line and column. The public entry points `SbomDecoration.Load` and `SbomDecoration.Parse` (Api subsystem) forward
to it and wrap the result in an `SbomDecoration`.

The unit is the static class `DecorationFileReader` (reading and variable substitution) with its helper
`DecorationValidator` (schema v1 validation) in the same folder; `VariableFileReader` (the JSON file of variables,
decisions D37 and D43) is a further helper. It is stateless and thread-safe. It does not reference the YAML library:
it reads the tree of `YamlNodes.cs` that the `YamlLoader` unit builds (see *YamlLoader Design*).

#### Data Model

**DecorationData**: the result — the schema version (1) and the lists of `DecoratedComponent`, `DecorationOverride`,
`DecorationRelationship` and `DecorationWaiver` entries, all in file order with variables substituted and values
validated (licenses parsed,
purls canonical, hashes valid hexadecimal, the full path of a hash file (`HashFile`, not yet read), the package-relative
paths and the license identifier of `license-text-file` and `copyright-file` (not yet read), the copyright pattern
(a compiled non-backtracking expression) and line, kinds and scopes
resolved, and the key `linkage` checked: `static`, `dynamic`, `embedded-source` or `none`, on a component or an
override, else SBM4009; and, on an override, `source` an absolute http, https or git address and `description` a
non-empty text, else SBM4009).

**YamlNode**: the tree that `YamlLoader.ReadStrict` returns (owned by the YamlLoader unit) — `YamlScalarNode` (text and
whether it was plain), `YamlMappingNode` (unique-key entries in file order) and `YamlSequenceNode` — each with its
1-based line and column. The reader substitutes variables in the scalar values of its own copy.

**DecorationErrors**: collects the diagnostics with their positions (`file(line,column)`) and throws them together in
one `SbomException`.

#### Key Methods

**VariableFileReader.Read**: Reads the variables of a JSON file for `SbomDecoration.LoadVariables`.

- *Parameters*: `string path`.
- *Returns*: the variables by name, in ordinal order.
- *Postconditions*: A flat object of names to strings is read as it is; an object with a member `Versions` whose value
  is an object (the capture that `versionmark --capture` writes, `{"JobId": "...", "Versions": {...}}`) contributes the
  members of `Versions`, and every other member (the `JobId`) is ignored. A UTF-8 byte order mark at the start of the
  file, which VersionMark 2.1.1 writes, is skipped before the text is parsed (`Utf8Text.Decode`; one mark only, so a
  file with nothing after it, or with a second mark, is invalid JSON). Every name has letters, digits, `.`, `_` and
  `-` and every value is a string; anything else, a repeated name, a file that is missing or larger than 1 MiB and
  invalid JSON are SBM4010 with the file and the reason. Nothing is resolved from the network and no value is
  interpreted.

**Read**: Reads and validates decoration text.

- *Parameters*: `string content`, `string sourceName` (for the location of diagnostics),
  `IReadOnlyDictionary<string, string>? suppliedVariables`, and optionally `string? baseDirectory` (the folder of the
  decoration file, which a relative `hashes.sha512-file` path is resolved against; the current folder when null).
- *Returns*: `DecorationData`.
- *Preconditions*: None.
- *Postconditions*: On return the data is valid under schema v1; otherwise an `SbomException` carries every error found.

The steps:

1. **Parse**: `YamlLoader.ReadStrict` reads the text (see *YamlLoader Design*). Text that is not valid YAML 1.2 is
   SBM4001 at its position with the reason of the parser; this includes a text nested deeper than 64 levels and a
   character outside the YAML character set (a NUL or another control character). An empty or comment-only file is
   SBM4001 "the file is empty", and a document that holds only a marker (`---`) is SBM4001 "the document is empty".
2. **Build the tree**: the loader returns the tree of the first document and the constructs outside the profile.
   Anchors, aliases, tags, merge keys (`<<`), complex keys, duplicate keys and a second document are each SBM4003 at
   their position; an alias is never expanded. Only strings, mappings and sequences enter the tree, so no YAML
   core-schema typing happens: `1.10` stays `"1.10"` and `NO` is text. JSON is YAML flow style and passes the same way.
3. **Check the schema**: the top level must be a mapping with `schema: sbommark-decoration/1`. A missing key, another
   version (`sbommark-decoration/2`) or another identifier is SBM4002, and nothing else is read.
4. **Collect the variables**: the `variables` section gives defaults (valid names are letters, digits, `.`, `_`, `-`),
   and the caller's values override them.
5. **Substitute** `${name}` inside the scalar values of everything except the `variables` section and the keys. The
   values are inserted as text, never read again, so a variable cannot add a key, a list entry or an anchor. `$${` is
   the escape for a literal `${`. An undefined name is SBM4004; an unclosed reference is SBM4009.
6. **Validate** with `DecorationValidator`: keys are checked against the schema (an unknown key is SBM4003), values are
   typed (the boolean key `dependencies-complete` accepts only the plain scalars `true` and `false`), licenses are
   parsed as SPDX expressions, purls are parsed and canonicalized per type [D27], hashes must be valid hexadecimal of
   the right length, a hash file (`hashes.sha512-file`) must be a non-empty path that is not combined with `sha256` or
   `sha512` and is stored as a full path (resolved against the base directory; the file is not opened here, decision
   D76), web addresses must be absolute, `files` globs must be relative with `/` separators, a text file key
   (`license-text-file`, `copyright-file`) must be a literal path inside the package (a leading `./` is dropped; a
   wildcard, a `..` or empty segment, a backslash, a rooted path and a drive are SBM4009), `license-text-file` excludes
   `license-text` and needs exactly one license identifier (one `LicenseRef-`, or one listed identifier that `license`
   and `concluded-license` share and that has no operator, exception or `+`), `copyright-file` excludes `copyright`,
   `copyright-pattern` (at most 256 characters, accepted by the non-backtracking engine) and `copyright-line` (a whole
   number from 1) need `copyright-file` and exclude each other, component ids must match `[a-z0-9-]+` and not be
   `subject`, a `LicenseRef-` license needs its `license-text` or its `license-text-file` (and a `license-text` needs
   exactly one `LicenseRef-`), an override needs a `match` (a purl, or a name with an optional exact version) and
   something to set (its `files`, a list of relative globs like those of a component, count; an override `source` must
   be an absolute http, https or git address with a host, and an override `description` a non-empty text, else SBM4009
   [D65]), and a relationship needs `from`, `type` (`contains`, `depends-on` or `derived-from`) and `to` (`scope`
   applies to `depends-on` only and defaults to `runtime`; `comment` is free text on every type and is carried by the
   SPDX relationship comment or a CycloneDX property [D59, D60]). Invalid values are SBM4009, a duplicated component id
   is SBM4006, and a relationship end that is neither `subject`, a `purl:` reference nor the id of a component of the
   file is SBM4005. Validation continues after an error, so one run reports all problems.

   The `waivers` list (decision D82) is read by `ReadWaiver`: the keys of an entry are `rule`, `component`, `reason`,
   `reviewed-by` and `until` (any other key is SBM4003), and the values are strings. The `rule` is required and is
   checked by `WaiverEngine.CheckRule`: a code that is not a component-level rule is SBM4009, whose message says whether
   the code is not a rule code, a document-level rule, a license policy finding or another code. The `component` is
   required and read like a relationship end (`subject`, a local id of the file that must exist, else SBM4005, or
   `purl:` and a purl that is parsed). The `reason` is required and the `reviewed-by` optional; each is put on one line
   (`WaiverProperties.OneLine`: every run of white space, line break and control character becomes one space) and must
   not be blank afterwards (SBM4009). The `until` is optional and must be a real calendar date of the exact form
   `yyyy-MM-dd` (`WaiverProperties.TryParseDate`), else SBM4009; being a string, it needs no YAML date type. The same
   rule for the same reference twice in a file is SBM4006, reported at the second entry. An entry that is not a mapping,
   or a `waivers` value that is not a list, is SBM4009. `check --decoration` reads the same file and uses only its
   `waivers`; the component references of a waiver that name a local id of the file need the component that the file
   adds, which the SBOM records as `sbommark:decorationId` (see *WaiverEngine Design*).

The embedded JSON Schema `sbommark-decoration-1.schema.json` states the same structural rules for the JSON view of
the file, for editors and other tools.

#### Error Handling

Every problem of the file is an error diagnostic (SBM4001 to SBM4006, SBM4009) collected with its position and thrown
in one `SbomException`. A YAML syntax error stops the read, as does a wrong schema identifier; the other errors are
collected. Unexpected exceptions are wrapped as SBM9001 by `SbomDecoration`.

The variable file reader (`VariableFileReader`) reports every problem of a variable file as SBM4010, including a name
or a value whose escapes hold a surrogate without its pair: the JSON reader throws `InvalidOperationException` when it
decodes such a name or value, which is the only source of that exception while the members are read, so it is caught
around the member walk and reported as text that is not valid (decision D73).

A files glob of a component or an override, and the name pattern of an override match, that `DecorationGlob.IsSupported`
cannot compile (a pattern with so many wildcards that the automaton of the linear-time matcher would be too large) are
invalid values (SBM4009) at their positions, so the application of a checked decoration never fails on a pattern
(decision D73).

#### Dependencies

- **YamlLoader** (Decoration subsystem) — `ReadStrict`, the tree of `YamlNodes.cs`, the problems and the failure.
- **PackageUrl**, **LicenseValue** and **ContentHashes** (Model subsystem) — canonical purls, license expression
  parsing and hash validation; **WaiverProperties** (Model subsystem) — `OneLine` and `TryParseDate` for a waiver.
- **WaiverEngine** (Conformance subsystem) — `CheckRule`, the table of the waivable rules.
- **DiagnosticCatalog** (Api subsystem) — creates the diagnostics with their fixed severity.
- **Utf8Text** (Generation subsystem) — the decoder of the bytes of a variable file, which skips a byte order mark.

#### Callers

- **SbomDecoration** (Api subsystem) — `Load` and `Parse`.
