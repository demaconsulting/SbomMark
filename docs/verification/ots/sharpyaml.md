## SharpYaml Verification

This document provides the verification evidence for the SharpYaml OTS software item.
Requirements for this OTS item are defined in the SharpYaml OTS Software Requirements document.

### Required Functionality

- **Events** (`SbomMark-OTS-SharpYaml-Events`): SharpYaml shall parse YAML 1.2 and JSON to parsing events with
  zero-based marks, scalar text and style, anchors, tags, aliases and every document; keep `yes`, `no`, `on`, `off`,
  `010` and `1.10` as plain text; and report malformed text or a character outside the YAML character set as a
  `YamlException` with a reason and a position.
- **Node model** (`SbomMark-OTS-SharpYaml-NodeModel`): SharpYaml shall deserialize the first document into a node tree
  with text, style, tag and zero-based position, read a key with no value as an empty plain scalar and a merge key as an
  ordinary key, load a mapping that repeats a key, and ignore the documents after the first.
- **Limits** (`SbomMark-OTS-SharpYaml-Limits`): SharpYaml shall refuse a text nested beyond the configured depth, in
  the event parser and in the deserializer, and a document whose aliases expand beyond the configured limit, without
  exhausting the stack or memory.
- **Text input** (`SbomMark-OTS-SharpYaml-TextInput`): SharpYaml shall read YAML given as a string, including U+FFFD,
  while its stream overloads refuse a byte that is not UTF-8.

### Verification Approach

SharpYaml ships as a package dependency of the core library and inside the tool and MSBuild extension packages, so it
is verified by integration tests that call the library the way the `YamlLoader` unit does: the event parser created
with the nesting limit of 64, and `YamlSerializer.Deserialize<YamlElement>` with explicit options (a nesting limit of
64, an alias expansion limit of 100,000 and the Core schema), never the model loader. The tests in
`test/OtsSoftwareTests/SharpYamlTests.cs` run on `net10.0` and `net11.0` only, the frameworks of the core library (the
class compiles to nothing on the `net481` leg of the project), with the same version as the core library. They
pin the behaviors that SbomMark relies on or guards against, so that an upgrade that changes one of them fails here
first. The tests of the YamlLoader unit, the decoration reader and the license policy add usage evidence: they run the
real library on the same inputs through SbomMark's code.

### Test Scenarios

**Expected Package**: The assembly is named `SharpYaml` and reports a version, whichever version the project
resolves; the behavior is proved by the scenarios below. This scenario is tested by
`SharpYaml_Assembly_IsTheExpectedPackage`.

**Scalars, Styles and Zero-Based Marks**: A plain, a double-quoted and a literal scalar are parsed; the values are text
(`1.10` stays `1.10`), the styles are plain, double-quoted and literal, and the marks count from zero. This scenario is
tested by `SharpYaml_Parser_Scalars_ExposeTextStyleAndZeroBasedMarks`.

**Anchors, Aliases, Tags and Repeated Keys**: A text with an anchor, an alias, a tag, a merge key and a repeated key is
parsed; the anchor and alias names, the resolved tag, the plain `<<` key and both occurrences of the repeated key are
visible in the events. This scenario is tested by `SharpYaml_Parser_AnchorsAliasesTagsAndDuplicateKeys_Exposed`.

**Documents, JSON and Errors**: Two documents give two document events at their marks, JSON with tabs between its
tokens parses as flow style with quoted and plain scalars, and a flow sequence that is not closed throws a
`YamlException` with a reason at the start of the next line. This scenario is tested by
`SharpYaml_Parser_DocumentsJsonAndErrors_Reported`.

**YAML 1.1 Words Stay Text**: `yes`, `no`, `on`, `off`, `010` and `1.10` are plain scalars with the text as written.
This scenario is tested by `SharpYaml_Parser_YesNoOnOffAndVersion_StayPlainText`.

**Control Characters**: A NUL, a control character in a plain scalar and one in a quoted scalar each throw a
`YamlException` at the character, while the replacement character U+FFFD is text. This scenario is tested by
`SharpYaml_Parser_ControlCharacter_ThrowsYamlException`.

**Node Tree and Marks**: A mapping that holds a mapping that holds a sequence is deserialized into the node types with
zero-based marks. This scenario is tested by `SharpYaml_Deserialize_NodeTree_HasScalarSequenceMappingAndZeroBasedMarks`.

**Key With No Value**: A bare key is an empty plain scalar, a quoted empty string an empty scalar of another style, and
`~` its text. This scenario is tested by `SharpYaml_Deserialize_KeyWithNoValue_IsEmptyPlainScalar`.

**Tags Are Exposed**: The seven Core schema tags, the non-specific tag, a custom tag and a verbatim tag are accepted
and exposed on the nodes with their resolved spelling; an untagged node has no tag. This scenario is tested by
`SharpYaml_Deserialize_CustomTag_IsAcceptedAndExposedOnTheNode`.

**Merge Key Is Ordinary**: A `<<` key whose value is an alias is one ordinary key, not a merge. This scenario is tested
by `SharpYaml_Deserialize_MergeKey_IsAnOrdinaryKey`.

**Repeated Key Loads but Lookup Throws**: A mapping with a repeated key has all its entries, and a keyed lookup of any
key throws `ArgumentException`. This scenario is tested by
`SharpYaml_YamlMapping_DuplicateKey_LoadsButLookupThrowsArgumentException`.

**Later Documents Ignored**: A malformed second document does not fail the deserializer, which returns the first. This
scenario is tested by `SharpYaml_Deserialize_MalformedSecondDocument_IsIgnored`.

**Alias Expansion Bound**: Aliases that fan out to more than half a million nodes fail with a reason that names the
limit of 100,000. This scenario is tested by `SharpYaml_Deserialize_AliasFanOut_IsBoundedByMaxAliasExpansion`.

**Deserializer Nesting Limit**: 64 nested sequences load, and 65 fail at the 65th bracket with a reason that names the
limit. This scenario is tested by `SharpYaml_Deserialize_NestingBeyondSixtyFour_ThrowsYamlException`.

**Deserializer Deep Nesting**: Flow and block nesting of 100,000 levels fail with a `YamlException` and the test process
survives. This scenario is tested by `SharpYaml_Deserialize_NestingOneHundredThousand_FailsWithoutStackOverflow`.

**Parser Nesting Limit**: The event parser created with a limit of 64 reads 64 nested sequences and refuses the 65th
level, in flow style at its bracket and in block style on its line. This scenario is tested by
`SharpYaml_Parser_NestingBeyondSixtyFour_ThrowsYamlException`.

**Parser Deep Nesting**: Flow and block nesting of 100,000 levels fail in the event parser and the test process
survives. This scenario is tested by `SharpYaml_Parser_NestingOneHundredThousand_FailsWithoutStackOverflow`.

**Strict Stream Decoding**: The stream overload throws `DecoderFallbackException` for the byte 0xFF, and the same bytes
decoded as UTF-8 text load with U+FFFD. This scenario is tested by
`SharpYaml_DeserializeStream_InvalidUtf8_ThrowsDecoderFallbackException`.
