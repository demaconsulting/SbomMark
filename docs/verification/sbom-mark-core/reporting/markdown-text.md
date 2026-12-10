### MarkdownText

#### Verification Approach

`MarkdownText` is verified with unit tests in `Reporting/MarkdownTextTests.cs`. The tests call `Inline`, `CodeSpan`,
`Autolink` and `Heading` directly with hostile and ordinary text and check the returned Markdown. Nothing is mocked. The
use of the unit by the report and the notices is verified with the `MarkdownReporter` tests (see *MarkdownReporter
Verification*), which render a foreign SBOM whose texts carry Markdown and HTML.

#### Test Environment

N/A - standard test environment. The tests use no file system and no fixture.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Pipes, backticks, brackets, angle brackets, emphasis characters, ampersands and backslashes are escaped.
- Line breaks and control characters become spaces, so every text stays on one line.
- A word that starts a block (`#`, `-`, `---`, `1.`) is neutralized, and an ordinary version, license expression or name
  is unchanged.
- A bare address is not auto-linked, a code span cannot be terminated by backticks in the text, and only an absolute
  `http` or `https` address becomes a link.
- A heading is one line whatever the title holds.

#### Test Scenarios

**MarkdownText_Inline_Metacharacters_AreEscaped**: Text with `|`, backticks, brackets, angle brackets, emphasis
characters, ampersands and backslashes comes back with each one escaped. This scenario is tested by
`MarkdownText_Inline_Metacharacters_AreEscaped`.

**MarkdownText_Inline_Newlines_CollapseToOneLine**, **MarkdownText_Inline_NullOrBlank_Empty**,
**MarkdownText_Inline_BlockStartWords_AreNeutralized** and **MarkdownText_Inline_OrdinaryMetadata_Unchanged**: Line
breaks and control characters become one space, a null or blank value gives empty text, the words that start a block are
neutralized, and ordinary versions, license expressions and names are not changed. These scenarios are tested by the
four tests of the same names.

**MarkdownText_Inline_BareUrl_NotAutolinked**: A bare address is broken so that a renderer does not link it. This
scenario is tested by `MarkdownText_Inline_BareUrl_NotAutolinked`.

**MarkdownText_CodeSpan_Backticks_CannotTerminate** and **MarkdownText_CodeSpan_TableCellAndMissing**: The delimiter of
a code span is longer than any run of backticks in the text, a table cell escapes the pipe, and a missing value is a
dash. These scenarios are tested by the two tests of the same names.

**MarkdownText_Autolink_OnlyWebAddressesBecomeLinks** and **MarkdownText_Heading_UntrustedTitle_StaysOneHeading**: Only
an absolute `http` or `https` address becomes a link, and a title with line breaks and headings stays one heading line.
These scenarios are tested by the two tests of the same names.
