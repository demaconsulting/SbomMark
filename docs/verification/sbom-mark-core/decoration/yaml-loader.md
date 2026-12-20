### YamlLoader

#### Verification Approach

`YamlLoader` is verified with unit tests defined in `YamlLoaderTests.cs`. Each test passes YAML or JSON text to
`YamlLoader.ReadStrict` or `YamlLoader.Load` and checks the returned tree (node types, text, plain style and 1-based
positions), the problems of the strict read, the document count, or the failure (reason and position). The loader runs
on the real SharpYaml library, its only dependency, so the tests also show the integration with it; no mocking or test
doubles are required. The hostile inputs (an alias bomb, nesting of 65 and of 100,000 levels, control characters) are
built in the test code, never read from files.

#### Test Environment

N/A - standard test environment of the core test project, on `net10.0` and `net11.0`. A stack overflow ends the test
process instead of failing a test, so the tests of 100,000 levels pass only when the limit protects the process.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The strict read keeps every scalar as the text written with its plain style, and gives each node its 1-based position.
- The strict read reports an anchor, an alias, a tag, a merge key, a complex key, a repeated key and a second document
  with their positions in document order, leaves the rejected keys out, and never expands an alias.
- An empty or comment-only text has no root, and a document with only a marker is an empty plain scalar; JSON with tabs
  is read as flow style.
- The bounded load reads one document into the same tree, expands aliases within the bound, and fails on an alias
  bomb, a repeated key, a complex key, a tag outside the YAML 1.2 Core schema, an alias without an earlier anchor in its
  document and a malformed later document; it counts the documents.
- 64 levels are read, and the 65th level fails both reads at its position with the limit named; 100,000 levels fail
  both reads without a stack overflow.
- A syntax error and a control character outside the YAML character set fail with the reason and the 1-based position;
  U+FFFD is text; the failure message is the reason followed by `(line L, column C)`.
- Null text throws `ArgumentNullException`.

#### Test Scenarios

**YamlLoader_ReadStrict_Scalars_TextStyleAndOneBasedPositions**: A plain `1.10`, a quoted `"1.10"`, the word `yes`, a
literal block and a nested sequence are read; the texts are as written, only the plain ones are plain, the root is at
(1,1), the second key at (2,1), the quoted value at (2,4) and the sequence item at (7,5). This scenario is tested by
`YamlLoader_ReadStrict_Scalars_TextStyleAndOneBasedPositions`.

**YamlLoader_ReadStrict_ForbiddenConstructs_ReportedWithPositions**: One anchor, alias, tag, merge key, complex key and
repeated key on their own lines give exactly six problems with their positions and details in document order; the
mapping holds `a`, `b` and `c` only, the alias is an empty placeholder and the first `c` keeps its value. This scenario
is tested by `YamlLoader_ReadStrict_ForbiddenConstructs_ReportedWithPositions`.

**YamlLoader_ReadStrict_AliasBomb_ReportedWithoutExpansion**: An alias bomb gives seven anchor and 54 alias problems,
and its last level is a sequence of nine empty placeholders. This scenario is tested by
`YamlLoader_ReadStrict_AliasBomb_ReportedWithoutExpansion`.

**YamlLoader_ReadStrict_SecondDocument_Reported**: Two valid documents give one problem at the marker (2,1) and the tree
of the first document; a malformed second document is a failure on line 4. This scenario is tested by
`YamlLoader_ReadStrict_SecondDocument_Reported`.

**YamlLoader_ReadStrict_EmptyCommentOnlyAndMarkerOnly_NoRootOrEmptyScalar**: An empty text and a comment have no root,
and `---` is an empty plain scalar. This scenario is tested by
`YamlLoader_ReadStrict_EmptyCommentOnlyAndMarkerOnly_NoRootOrEmptyScalar`.

**YamlLoader_ReadStrict_Json_ReadAsFlowStyle**: A JSON object with tabs between its members is read; the quoted value is
not plain, and `true` and `1.0` are plain text. This scenario is tested by `YamlLoader_ReadStrict_Json_ReadAsFlowStyle`.

**YamlLoader_Load_OrdinaryDocument_ReturnsTree**: A policy-shaped document is one document whose quoted list entry is
not plain and is at (2,14), and whose key with no value is an empty plain scalar. This scenario is tested by
`YamlLoader_Load_OrdinaryDocument_ReturnsTree`.

**YamlLoader_Load_AliasesWithinBound_Expanded**: An anchored list used through two aliases is expanded into copies with
the same entries. This scenario is tested by `YamlLoader_Load_AliasesWithinBound_Expanded`.

**YamlLoader_Load_AliasExpansionBomb_Fails**: An alias bomb is a failure that names the limit of 100,000. This scenario
is tested by `YamlLoader_Load_AliasExpansionBomb_Fails`.

**YamlLoader_Load_DuplicateKey_FailsAtSecondKey**: `allow` twice at the top level fails at (3,1), and `match` repeated
once quoted in a nested mapping fails at (3,5), each with "the key '...' is a duplicate". This scenario is tested by
`YamlLoader_Load_DuplicateKey_FailsAtSecondKey`.

**YamlLoader_Load_ComplexKey_Fails**: A sequence used as a key fails at (1,3) with "a complex mapping key is not
allowed". This scenario is tested by `YamlLoader_Load_ComplexKey_Fails`.

**YamlLoader_Load_UnknownTag_FailsAndCoreTagsAccepted**: A document with the seven Core schema tags and the
non-specific tag loads; a `!custom` tag fails at (1,8), a verbatim tag at (1,4) and `!!binary` with its resolved name.
This scenario is tested by `YamlLoader_Load_UnknownTag_FailsAndCoreTagsAccepted`.

**YamlLoader_Load_UnknownOrForwardAlias_Fails**: An alias without an anchor fails at (1,4) with "the alias '*nope' has
no anchor before it", an alias before its anchor at (1,4), and an alias in a second document to an anchor of the first
at (3,4). This scenario is tested by `YamlLoader_Load_UnknownOrForwardAlias_Fails`.

**YamlLoader_Load_MultipleDocuments_CountedAndFirstReturned**: Three documents are counted and the first is the tree; a
comment-only text has no document, no root and no failure. This scenario is tested by
`YamlLoader_Load_MultipleDocuments_CountedAndFirstReturned`.

**YamlLoader_Load_MalformedLaterDocument_Fails**: A valid first document and a malformed second one fail on line 4. This
scenario is tested by `YamlLoader_Load_MalformedLaterDocument_Fails`.

**YamlLoader_Limits_AreSixtyFourAndOneHundredThousand**: The documented limits are 64 levels and 100,000 nodes. This
scenario is tested by `YamlLoader_Limits_AreSixtyFourAndOneHundredThousand`.

**YamlLoader_ReadStrict_NestingAtLimit_Loads**: 64 nested flow sequences and 64 levels of block mappings are read. This
scenario is tested by `YamlLoader_ReadStrict_NestingAtLimit_Loads`.

**YamlLoader_ReadStrict_NestingBeyondLimit_FailsWithPosition**: 65 nested flow sequences fail at (1,65) with "maximum
nesting depth of 64". This scenario is tested by `YamlLoader_ReadStrict_NestingBeyondLimit_FailsWithPosition`.

**YamlLoader_Load_NestingBeyondLimit_FailsWithPosition**: A key whose value is 64 nested flow sequences fails the
bounded load at (1,71) with the limit named. This scenario is tested by
`YamlLoader_Load_NestingBeyondLimit_FailsWithPosition`.

**YamlLoader_ReadStrict_NestingOneHundredThousand_FailsWithoutStackOverflow**: Flow and block nesting of 100,000 levels
fail the strict read and the bounded load, naming the limit, and the process survives. This scenario is tested by
`YamlLoader_ReadStrict_NestingOneHundredThousand_FailsWithoutStackOverflow`.

**YamlLoader_ReadStrict_SyntaxError_ReasonAndOneBasedPosition**: An unclosed flow sequence fails at (2,1) with the
reason of the parser. This scenario is tested by `YamlLoader_ReadStrict_SyntaxError_ReasonAndOneBasedPosition`.

**YamlLoader_ReadStrict_ControlCharacter_Fails**: A NUL, U+0001, U+0007 in a quoted scalar and U+007F each fail both
reads at the column of the character. This scenario is tested by `YamlLoader_ReadStrict_ControlCharacter_Fails`.

**YamlLoader_ReadStrict_ReplacementCharacter_Loads**: A value with U+FFFD is read as text by both reads. This scenario
is tested by `YamlLoader_ReadStrict_ReplacementCharacter_Loads`.

**YamlLoader_Failure_Message_HasReasonLineAndColumn**: A repeated key on the third line gives the message "the key 'a'
is a duplicate (line 3, column 1)". This scenario is tested by `YamlLoader_Failure_Message_HasReasonLineAndColumn`.

**YamlLoader_NullText_ThrowsArgumentNullException**: Null text throws `ArgumentNullException` for both entry points.
This scenario is tested by `YamlLoader_NullText_ThrowsArgumentNullException`.
