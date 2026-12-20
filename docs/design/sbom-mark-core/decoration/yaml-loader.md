### YamlLoader

![Decoration Structure](DecorationView.svg)

#### Purpose

`YamlLoader` reads YAML text, which may come from an author that the caller does not control, into SbomMark's own tree
of scalars, mappings and sequences within fixed bounds. Its single responsibility is to be the one place where YAML is
parsed: it is the only code of the library that references SharpYaml (an architecture rule checked by
`DecorationSubsystem_SharpYaml_ReferencedOnlyByYamlLoader`), so every YAML file that SbomMark reads, the decoration
file and the license policy file, is read under the same limits, and no SharpYaml type reaches another unit
(decision D71).

The unit is the static class `YamlLoader` with its result types in `YamlLoader.cs`, and the tree node types in
`YamlNodes.cs`, which the decoration reader and the license policy read. It is stateless and thread-safe.

#### Data Model

**Limits** (fixed constants, never the defaults of the library): `MaxNestingDepth` is 64 levels of mappings and
sequences, `MaxAliasExpansion` is 100,000 nodes, and `MaxEchoLength` is 64, the longest key, alias or tag text that a
new message echoes.

**YamlNode**: the tree — `YamlScalarNode` (the text, whatever its YAML style, and whether it was written plain),
`YamlMappingNode` (entries in file order with unique scalar keys, searched with `Find` by enumeration) and
`YamlSequenceNode` (items in file order) — each with its 1-based line and column. Invariant: no node holds a type of
the YAML library, and every scalar is a string.

**YamlStrictDocument**: the result of the strict read — `Root` (the first document, or null for an empty or
comment-only text or a failure), `Problems` (the constructs outside the strict profile in document order) and
`Failure`.

**YamlLoadedDocument**: the result of the bounded load — `Root` (the first document, or null when there is none or for
a failure), `DocumentCount` and `Failure`.

**YamlProblem**: a construct outside the strict profile — `Line`, `Column` (1-based) and `Detail`, the text of the
diagnostic.

**YamlFailure**: why a text could not be read — `Line`, `Column` (1-based) and `Reason`; `Message` is
`{Reason} (line L, column C)` for a message that has no separate location. A failure is returned as data, never thrown,
so callers turn it into their own diagnostic and never handle a SharpYaml exception.

#### Key Methods

**ReadStrict**: Reads a decoration file under the strict profile of decision D3.

- *Parameters*: `string text`.
- *Returns*: `YamlStrictDocument`.
- *Preconditions*: `text` is not null (`ArgumentNullException` otherwise).
- *Postconditions*: Either `Failure` is set (no root, no problems), or `Root` is the tree of the first document and
  `Problems` lists every construct outside the profile.

The algorithm reads the event parser created with the nesting limit, one event at a time, and keeps no event after it
is used:

1. The stream start, then the first document start; when there is none, the result has no root.
2. The first document becomes the tree. A document that holds only a marker (`---`) is an empty plain scalar. For each
   node an anchor is "an anchor is not allowed" and a tag "a tag is not allowed". An alias is "an alias is not
   allowed" and becomes an empty placeholder scalar; it is never expanded, so an alias bomb is only a list of
   problems. In a mapping, a key that is not a scalar is "a complex mapping key is not allowed", a plain `<<` is "a
   merge key (<<) is not allowed", and a key seen before (ordinal comparison) is "the key '{k}' is a duplicate"; these
   keys are left out of the mapping.
3. A second document start is "a second YAML document is not allowed" at its marker.
4. The rest of the stream is read without building anything, so a syntax error, the nesting limit or a character
   outside the YAML character set anywhere in the text is the failure. The recursion of step 2 is bounded by the
   nesting limit of the parser.

**Load**: Reads the first document of a license policy file with bounded alias expansion.

- *Parameters*: `string text`.
- *Returns*: `YamlLoadedDocument`.
- *Preconditions*: `text` is not null (`ArgumentNullException` otherwise).
- *Postconditions*: Either `Failure` is set, or `Root` is the tree of the first document (null when the text holds no
  document) and `DocumentCount` is the number of documents.

The algorithm:

1. An events pass over the whole text with the nesting limit counts the documents and checks that each alias names an
   anchor defined earlier in its document (anchors are reset per document); an alias that does not is
   "the alias '*{a}' has no anchor before it". A syntax error, the nesting limit or a character outside the YAML
   character set in any document is the failure.
2. `YamlSerializer.Deserialize<YamlElement>` reads the first document with the options `MaxDepth` 64,
   `MaxAliasExpansion` 100,000 and the Core schema. An alias expands into a copy that keeps the position of its anchor;
   the deserializer counts its depth too.
3. The tree is converted to `YamlNode`: a value becomes a scalar with its text (a key with no value is an empty plain
   scalar), and a tag outside the seven tags of the YAML 1.2 Core schema and the non-specific `!` is
   "the tag '{t}' is not allowed"; in a mapping, a key that is not a scalar is "a complex mapping key is not allowed"
   and a repeated key (ordinal comparison of the text, whatever its style) is "the key '{k}' is a duplicate". The
   mapping of the library is read by enumeration only, because it throws for a keyed lookup when a key is repeated.
   The recursion is bounded by the depth limit of the deserializer.

**ToPosition** (private): converts a zero-based SharpYaml mark to the 1-based line and column. It is the only place
where a position is converted.

**CreateParser** and **CreateOptions** (private): the only places where the limits are applied to the library, so that
every read uses the same limits.

#### Error Handling

A `YamlException` of the library, or one that the loader raises for its own checks, is caught at the entry point and
returned as a `YamlFailure` with the reason (its message when it has no reason) and the 1-based position of its start.
The constructs outside the strict profile are not failures: they are returned as problems, so that the decoration
reader reports all of them together. Null text throws `ArgumentNullException`. Any other exception propagates to the
caller (the decoration entry point wraps it as SBM9001).

#### Dependencies

- **SharpYaml** (OTS) — `Parser.CreateParser` and the parsing events with their marks, anchors, tags and scalar
  styles; `YamlSerializer.Deserialize<YamlElement>`, `YamlSerializerOptions` and the node types; `YamlException`. See
  *SharpYaml Design*.

#### Callers

- **DecorationFileReader** (Decoration subsystem) — `ReadStrict` for decoration files; it turns the failure into
  SBM4001 and each problem into SBM4003.
- **LicensePolicy** (Conformance subsystem) — `Load` for license policy files; it turns the failure into SBM7305 with
  the message and refuses a document count other than one.
