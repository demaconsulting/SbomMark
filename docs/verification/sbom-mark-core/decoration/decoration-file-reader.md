### DecorationFileReader

#### Verification Approach

`DecorationFileReader` is verified with unit tests defined in `DecorationFileReaderTests.cs`. Each test passes
decoration text to `DecorationFileReader.Read` (or to `SbomDecoration.Parse` and `Load`, which forward to it) and checks
the returned `DecorationData` or the diagnostics of the `SbomException`: their codes, messages and locations. The reader
uses the real YamlLoader unit and SharpYaml parser, the real `PackageUrl`, `LicenseValue` and `ContentHashes` of the
Model subsystem, and the real diagnostic catalog; no mocking or test doubles are required. The tests that load a file
write it to a unique name in the temporary folder and delete it afterwards.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Scalars are strings: `1.10` stays `1.10`; only the plain `true` and `false` are booleans, and `NO`, `"true"`, `1`
  and `yes` are rejected with SBM4009.
- A duplicate key, an anchor, an alias, a tag, a merge key, a complex key, a second document and an unknown key are
  each rejected with SBM4003 and a position; JSON is accepted.
- A missing, unsupported or foreign `schema` is SBM4002; invalid YAML, an empty file and a missing file are SBM4001.
- A file nested deeper than 64 levels and a control character outside the YAML character set are SBM4001 at their
  position, while 64 levels are read; an alias bomb gives one SBM4003 per anchor and alias and no alias is expanded;
  JSON indented with tabs and a text with a leading byte order mark are read; a file with a byte that is not UTF-8 is
  read with U+FFFD.
- Variables are substituted in scalar values only, the caller's values win over the file's defaults, `$${` gives `${`,
  an undefined variable is SBM4004, and a variable value is never read as YAML.
- Invalid purls, license expressions, hashes, kinds, addresses, CPEs, globs, parties and a `LicenseRef-` license
  without text are SBM4009; a duplicate component id is SBM4006; an unknown reference is SBM4005; purls are
  canonicalized.
- The embedded JSON Schema resource exists, lists the relationship types contains, depends-on and derived-from and the
  data kind, and says how a relationship comment is written in each format.
- The relationship type derived-from and the data kind are accepted, a scope on contains or derived-from and an unknown
  relationship type are SBM4009 (decisions D59 and D60).
- A hash file (`hashes.sha512-file`) is stored as a full path without being opened, is rejected with SBM4009 next to a
  literal hash or when empty, and is described by the embedded JSON Schema (decision D76).
- The text file keys (`license-text-file`, `copyright-file`, `copyright-pattern`, `copyright-line`) are stored as
  literal paths, identifiers, a compiled pattern or a line number without opening a file, each broken rule is SBM4009
  with its position, and the embedded JSON Schema agrees (decision D77).
- A `waivers` entry is read with its keys, its optional keys, and the three reference forms; every invalid value is
  reported at its position (an unknown key SBM4003, an invalid value SBM4009, a duplicate SBM4006, an anchor, alias or
  tag SBM4003); the embedded JSON Schema and the reader accept and reject the same waivers (decision D82).

#### Test Scenarios

**DecorationFileReader_Read_WaiverAllKeys_ReadAsWritten** and
**DecorationFileReader_Read_WaiverMinimalAndReferenceForms_Accepted**: A waiver with every key is read as written, the
date being the text of the file (strict YAML has no date type); the reviewer and the expiry are optional, and `subject`,
a local id and `purl:` are read as references. These scenarios are tested by the tests of the same names.

**DecorationFileReader_Read_InvalidWaiver_ReportedAtItsPosition** and
**DecorationFileReader_Read_MissingReason_PositionIsTheEntry**: An unknown rule, a rule about the document, a blank
reason, a date that is not a calendar date, an unknown key and a local id that the file does not declare are each
reported with the line and column of the offending value. These scenarios are tested by the tests of the same names.

**DecorationFileReader_Read_DuplicateWaiver_Sbm4006**: A rule waived twice for the same reference is SBM4006; the same
rule for another reference, or another rule for the same reference, is not a duplicate. This scenario is tested by the
test of the same name.

**DecorationFileReader_Read_WaiversNotAList_Sbm4009**: A `waivers` value that is not a list, and an entry that is not a
mapping, are SBM4009. This scenario is tested by the test of the same name.

**DecorationFileReader_Read_WaiverWithAnchorAliasOrTag_Sbm4003**: An anchor, an alias or a tag inside a waiver is
SBM4003. This scenario is tested by the test of the same name.

**DecorationFileReader_Read_VersionScalar110_StaysString**: A component with the unquoted version `1.10` is read; the
version is `"1.10"`. This scenario is tested by `DecorationFileReader_Read_VersionScalar110_StaysString`.

**DecorationFileReader_Read_BooleanKey_OnlyPlainTrueAndFalse**: `true` and `false` are read as booleans; `NO`,
`"true"`, `1` and `yes` give one SBM4009 each. This scenario is tested by
`DecorationFileReader_Read_BooleanKey_OnlyPlainTrueAndFalse`.

**DecorationFileReader_Read_DuplicateKey_RejectedWithPosition**: A component with `name` twice gives one SBM4003 that
says duplicate and is located at line 5, column 5 of `test.yaml`. This scenario is tested by
`DecorationFileReader_Read_DuplicateKey_RejectedWithPosition`.

**DecorationFileReader_Read_ForbiddenConstruct_RejectedSbm4003**: An anchor, an alias, a tag, a merge key, a complex
key and a second document each give SBM4003 findings only, one of which names the construct. This scenario is tested
by `DecorationFileReader_Read_ForbiddenConstruct_RejectedSbm4003`.

**DecorationFileReader_Read_UnknownKeys_RejectedSbm4003**: An unknown key at the top level, in a component and in a
party gives three SBM4003 findings. This scenario is tested by `DecorationFileReader_Read_UnknownKeys_RejectedSbm4003`.

**DecorationFileReader_Read_Json_Accepted**: A JSON decoration with a boolean is read like the YAML form. This
scenario is tested by `DecorationFileReader_Read_Json_Accepted`.

**DecorationFileReader_Read_NestingBeyondLimit_RejectedSbm4001WithPosition**: A top-level value of 64 nested flow
sequences (65 levels) is one SBM4001 at line 2, column 67 (the 64th bracket) that names the limit of 64. This scenario
is tested by `DecorationFileReader_Read_NestingBeyondLimit_RejectedSbm4001WithPosition`.

**DecorationFileReader_Read_NestingAtLimit_ReachesValidation**: A top-level value of 63 nested flow sequences (64
levels) is read, and the only finding is the unknown key `x` (SBM4003). This scenario is tested by
`DecorationFileReader_Read_NestingAtLimit_ReachesValidation`.

**DecorationFileReader_Read_ControlCharacter_RejectedSbm4001WithPosition**: A quoted component name with U+0001 is one
SBM4001 at line 4, column 13, the character. This scenario is tested by
`DecorationFileReader_Read_ControlCharacter_RejectedSbm4001WithPosition`.

**DecorationFileReader_Read_AliasBomb_RejectedSbm4003WithoutExpansion**: An alias bomb (seven anchored levels, nine
aliases each) gives 61 SBM4003 findings, 54 of them for aliases, the last at line 8, column 50; nothing is expanded.
This scenario is tested by `DecorationFileReader_Read_AliasBomb_RejectedSbm4003WithoutExpansion`.

**DecorationFileReader_Read_JsonWithTabs_Accepted**: A JSON decoration indented with tabs is read with its component.
This scenario is tested by `DecorationFileReader_Read_JsonWithTabs_Accepted`.

**DecorationFileReader_Read_LeadingByteOrderMark_Accepted**: A decoration text that starts with U+FEFF is read with its
component. This scenario is tested by `DecorationFileReader_Read_LeadingByteOrderMark_Accepted`.

**SbomDecoration_Load_InvalidUtf8_ReadWithReplacementCharacters**: A file whose description holds the byte 0xFF is
loaded, and the description holds U+FFFD in its place. This scenario is tested by
`SbomDecoration_Load_InvalidUtf8_ReadWithReplacementCharacters`.

**DecorationFileReader_Read_SchemaVersion_UnsupportedSbm4002**: A file without `schema`, with
`sbommark-decoration/2` and with `other/1` each give one SBM4002. This scenario is tested by
`DecorationFileReader_Read_SchemaVersion_UnsupportedSbm4002`.

**SbomDecoration_Load_File_ReportsSchemaVersion**: A file with a variable default is loaded with and without the
caller's value; `SchemaVersion` is 1, and the caller's value wins. This scenario is tested by
`SbomDecoration_Load_File_ReportsSchemaVersion`.

**DecorationFileReader_Schema_EmbeddedResource_IsVersion1**: The embedded JSON Schema resource is found and names
`sbommark-decoration/1`. This scenario is tested by `DecorationFileReader_Schema_EmbeddedResource_IsVersion1`.

**DecorationFileReader_Read_VariableWithYamlSyntax_NotInterpretedAsStructure**: A value with a newline, a mapping and
an anchor is used as a version; one component exists and its version is the literal text. This scenario is tested by
`DecorationFileReader_Read_VariableWithYamlSyntax_NotInterpretedAsStructure`.

**DecorationFileReader_Read_Variables_UndefinedEscapedAndOpen**: An undefined variable is SBM4004 naming it at line
5, column 14; `$${x}` is read as `${x}`; an unclosed `${x` is SBM4009. This scenario is tested by
`DecorationFileReader_Read_Variables_UndefinedEscapedAndOpen`.

**DecorationFileReader_Read_VariablesSection_ValuesAreLiteral**: A default that mentions another variable is not
expanded again. This scenario is tested by `DecorationFileReader_Read_VariablesSection_ValuesAreLiteral`.

**DecorationFileReader_Read_VariableName_AsciiOnly**: A variable named `a.b_c-1` is used; a variable named with a
non-ASCII letter is SBM4009, as the JSON Schema says. This scenario is tested by
`DecorationFileReader_Read_VariableName_AsciiOnly`.

**DecorationFileReader_Read_InvalidValue_RejectedSbm4009**: Eleven invalid component lines (a purl, a license
expression, a hash, a kind, an address, a CPE, two globs, a supplier, a party with two names and a `LicenseRef-` license
without text) each give only SBM4009 findings. This scenario is tested by
`DecorationFileReader_Read_InvalidValue_RejectedSbm4009`.

**DecorationFileReader_Read_ComponentIds_SyntaxAndDuplicates**: An id with capitals and underscore and the reserved id
`subject` give SBM4009; a repeated id gives SBM4006. This scenario is tested by
`DecorationFileReader_Read_ComponentIds_SyntaxAndDuplicates`.

**DecorationFileReader_Read_PurlsAndReferences_CanonicalAndChecked**: A GitHub purl in mixed case is lowercased;
relationships by id and by `purl:` are read with the default scope runtime for depends-on and none for contains; a
relationship to an undefined id is SBM4005. This scenario is tested by
`DecorationFileReader_Read_PurlsAndReferences_CanonicalAndChecked`.

**DecorationFileReader_Read_DerivedFromCommentAndDataKind_AcceptedAndChecked**: Two data components and one
relationship of each type, with comments, are read with the scope runtime only for depends-on; a scope on a
derived-from relationship is SBM4009 with the message "scope applies only to depends-on", and an unknown type is
SBM4009 naming contains, depends-on and derived-from. This scenario is tested by
`DecorationFileReader_Read_DerivedFromCommentAndDataKind_AcceptedAndChecked` (decisions D59 and D60).

**DecorationFileReader_Schema_RelationshipTypesCommentAndDataKind_Documented**: The embedded schema is parsed; the
relationship type enumeration is contains, depends-on and derived-from, the comment description names the property
`sbommark:relationshipComments`, the kind enumeration has `data`, and its description names SBM2019. This scenario is
tested by `DecorationFileReader_Schema_RelationshipTypesCommentAndDataKind_Documented`.

**DecorationFileReader_Read_LicenseRef_NeedsText**: A `LicenseRef-` license without text, and a text without a
`LicenseRef-`, are SBM4009; both together are read. This scenario is tested by
`DecorationFileReader_Read_LicenseRef_NeedsText`.

**DecorationFileReader_Read_Overrides_MatchAndActions**: An override by name glob, version and scope, and an override
by purl with `supplier: unknown`, are read; an override without a match, with both a purl and a name, and with nothing
to set are rejected. This scenario is tested by `DecorationFileReader_Read_Overrides_MatchAndActions`.

**DecorationFileReader_Read_InvalidYaml_Sbm4001WithPosition**: An unclosed flow sequence is SBM4001 located in
`test.yaml`, and an empty text and an explicit empty document (`---`) are SBM4001. This scenario is tested by
`DecorationFileReader_Read_InvalidYaml_Sbm4001WithPosition`.

**SbomDecoration_Load_MissingFile_ThrowsSbm4001**: A path that does not exist gives one SBM4001 located at the path.
This scenario is tested by `SbomDecoration_Load_MissingFile_ThrowsSbm4001`.

**SbomDecoration_Parse_NullArguments_Throw**: Null content, source name and path throw `ArgumentNullException`. This
scenario is tested by `SbomDecoration_Parse_NullArguments_Throw`.

**VariableFileReader_FlatObject_ReadsStrings**, **VariableFileReader_VersionMarkCapture_ReadsVersionsMap** and
**VariableFileReader_VersionsAsString_IsAFlatVariable**: A flat object gives its members (names with `.`, `_` and `-`),
a capture with a `JobId` and a `Versions` object gives the members of `Versions` only, and a flat object whose member
`Versions` is a string is flat. These scenarios are tested by the tests of the same names.

**VariableFileReader_Invalid_IsSbm4010**, **VariableFileReader_MissingOrTooLarge_IsSbm4010** and
**VariableFileReader_Variables_SubstituteIntoDecoration**: An array, truncated JSON, a name with a blank, a number, a
repeated name, a missing file and a file larger than 1 MiB are SBM4010 with the reason; the variables of a file replace
`${name}` in a decoration. These scenarios are tested by the tests of the same names.

**VariableFileReader_FileAtTheLimit_ReadAndOneByteMoreRefused**: A variable file of exactly 1 MiB is read and one byte
more is SBM4010; the limit is on the bytes that are read. This scenario is tested by the test of the same name.

**VariableFileReader_CaptureWithByteOrderMark_ReadsVersionsMap** and
**VariableFileReader_FlatObjectWithByteOrderMark_ReadsStringsAndSkipsOneMark**: A VersionMark capture as version 2.1.1
writes it (indented, starting with the bytes `EF BB BF`) gives the same variables as the capture without the mark; a
flat object with the mark is read; a file with two marks, and a file that holds only the mark, are SBM4010, because
exactly one mark is skipped (issue 96). These scenarios are tested by the tests of the same names.

**DecorationFileReader_Read_OverrideFiles_AcceptedAndValidated**: An override with a files list is read with its globs,
counts as something to set, and an absolute glob is SBM4009. This scenario is tested by the test of the same name
(decision D48).

**DecorationFileReader_Read_OverrideSourceAndDescription_AcceptedAndKept**: A Polyfill-style override with a supplier,
an https `source` and a folded `description` is read with both values (the folded text is one line); a `git://` source
and a source whose scheme is written in upper case are accepted, and an override with only a `source` or only a
`description` counts as something to set. This scenario is tested by the test of the same name (decision D65).

**DecorationFileReader_Read_OverrideSource_NotAbsoluteHttpHttpsOrGit_RejectedSbm4009WithPosition**: A `source` that is a
bare word, a path without a scheme, a relative path, an `ftp`, `file` or `mailto` address, an scp-style
`git@host:path` address or an address with a blank is the only diagnostic SBM4009, located at the value, and says that
`overrides[0].source` must be an absolute http, https or git address. This scenario is tested by the test of the same
name (decision D65).

**DecorationFileReader_Read_OverrideDescription_EmptyOrBlank_RejectedSbm4009**: A `description` that is empty, blank or
has no value is SBM4009 that says that `overrides[0].description` must be a non-empty string, and not the unknown-key
error SBM4003. This scenario is tested by the test of the same name (decision D65).

**VariableFileReader_UnpairedSurrogate_IsSbm4010**: Variable files whose member name, value, version of a capture, or
member name next to a capture escape a surrogate without its pair are each rejected with one SBM4010 whose message says
that a name or a value is not valid text. This scenario is tested by `VariableFileReader_UnpairedSurrogate_IsSbm4010`.

**DecorationFileReader_Read_PatternWithTooManyWildcards_IsSbm4009**: A decoration whose component has a files glob of a
thousand wildcards and whose override matches a name pattern of a thousand wildcards is refused with two SBM4009 that
say the pattern has too many wildcards; an override whose name pattern has five hundred wildcards is read. This scenario
is tested by `DecorationFileReader_Read_PatternWithTooManyWildcards_IsSbm4009`.

**DecorationFileReader_Read_HashFile_StoredAsFullPathWithoutReadingIt**: Two components declare
`hashes.sha512-file`, one with a relative path that has a variable and one with an absolute path, and the file is read
with a base folder that does not exist. The data holds the full path (the relative one resolved against the base folder
with the variable substituted), no hash is set, and nothing is opened. This scenario is tested by the test of the same
name (decision D76).

**SbomDecoration_ParseAndLoad_HashFile_RelativeToCurrentFolderAndToDecorationFolder**: The same decoration text with the
relative path `payload.zip` is parsed and loaded from a file in a folder of its own: `Parse` resolves the path against
the current folder and `Load` against the folder of the file. This scenario is tested by the test of the same name.

**DecorationFileReader_Read_HashFileCombinedOrEmpty_RejectedSbm4009**: `sha512-file` next to a literal `sha256`, next to
a literal `sha512`, and with an empty path are each one SBM4009 that names the key. This scenario is tested by the test
of the same name (a theory).

**DecorationFileReader_Schema_HashFile_DescribedAndNotCombinable**: The embedded JSON Schema describes `sha512-file` as
a non-empty string, keeps `additionalProperties` false for the hashes, and refuses the combination with `sha256` or
`sha512`. This scenario is tested by the test of the same name.

**DecorationFileReader_Read_TextFiles_StoredWithoutReadingThem**: Three components, with a listed license, a
`LicenseRef-` license without a text and no license text file, name `license-text-file`, `copyright-file` and
`copyright-pattern` or `copyright-line` with a variable and a leading `./` in the paths. The data holds the literal
paths, the license identifier of each text, a working pattern or the line number, and no text; nothing is opened. This
scenario is tested by the test of the same name (decision D77).

**DecorationFileReader_Read_TextFileRulesBroken_RejectedSbm4009**: Each broken rule is one SBM4009 that names the key
and has a position: a text and a file for one value, a pattern or a line without a copyright file, a pattern with a
line, a line of 0, `two` or `-1`, a pattern that is not a valid regular expression, uses a look-around or a
back-reference, a path with a wildcard, a parent segment, a leading `/`, a backslash, a drive, a trailing `/` or an
empty or `.` segment, and a license text file with no license, an expression, two different identifiers (also one listed
and one `LicenseRef-` across `license` and `concluded-license`), an exception or NOASSERTION. This scenario is tested by
the test of the same name (a theory; decision D77).

**DecorationFileReader_Read_LicenseTextFileOneIdentifier_Accepted**: A license text file is accepted for exactly one
distinct identifier across `license` and `concluded-license`, however often it is repeated: one listed identifier or one
`LicenseRef-` license, and the data names it as the license of the text. This scenario is tested by the test of the same
name (a theory; decision D77).

**DecorationFileReader_Read_CopyrightPatternLength_LimitedTo256**: A pattern of 256 characters is accepted and one of
257 is SBM4009. This scenario is tested by the test of the same name.

**DecorationFileReader_Schema_TextFiles_DescribedAndExclusive**: The embedded JSON Schema accepts the keys (the line as
a number and as a string) and refuses the same combinations as the reader: a text with a file, a pattern or a line
without a file, a pattern with a line, a line of 0 or `two`, and paths that are not literal or empty. This scenario is
tested by the test of the same name.
