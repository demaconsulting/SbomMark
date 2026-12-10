### MarkdownText

![Reporting Structure](ReportingView.svg)

#### Purpose

`MarkdownText` turns text that comes from an SBOM or a package into inert Markdown. Its single responsibility is to make
sure that a text written by a third party can never change the structure of a document that SbomMark writes: no
heading, list item, link, image, raw HTML, entity or table cell can start from it (decision D25).

The unit is in `MarkdownText.cs`. It is a security boundary of its own: the report and the notices are committed,
published and rendered, and the check report of the tool renders findings that name components of an SBOM, so every one
of those documents passes untrusted text through this one routine. The file is also compiled into the command-line tool
as a linked source file (`Utilities/MarkdownText.cs`), because the tool uses only the public API of the core library and
the type is internal.

#### Data Model

`MarkdownText` is a `static class`; it is stateless and thread-safe and has no data of its own.

#### Key Methods

**Inline**: Renders text for a table cell, a heading or running text.

- *Parameters*: `string? value`.
- *Returns*: `string` — the text on one line with its metacharacters escaped; empty for null or blank text.

Every run of whitespace and control characters, line breaks included, becomes one space, so the text can never start a
new line. The characters `\`, `` ` ``, `*`, `_`, `[`, `]`, `<`, `>`, `|`, `&`, `~` and `@` are backslash-escaped, so no
emphasis, code, link, image, raw HTML, entity or table break can start. A word that would start a block at the beginning
of a line (the line wrapper can put any word there) is neutralized: a word that starts with `#`, a word made only of
`-`, `+` or `=`, and an ordered-list marker such as `1.`. `://` and `www.` are broken so that renderers do not
auto-link bare addresses.

**CodeSpan**: Renders text in a code span.

- *Parameters*: `string? value`; `bool inTableCell` (default false).
- *Returns*: `string` — the code span; a dash for a missing value.

The delimiter is longer than any run of backticks in the text (the CommonMark rule, as for the fenced blocks of
`MarkdownReporter`), padded when the text starts or ends with a backtick, and `|` is escaped inside a table cell.

**Autolink**: Renders a URL.

- *Parameters*: `string? url`.
- *Returns*: `string` — `<url>` only for an absolute `http` or `https` URL without whitespace or control characters,
  in its normalized form; any other URL (`javascript:`, `data:`, `file:`, a relative address) is rendered as `Inline`
  text.

The report writes no other link.

**Heading**: Renders a heading line.

- *Parameters*: `int depth`; `string? title`.
- *Returns*: `string` — the heading with the title as `Inline` text and the depth limited to 1 to 6.

#### Error Handling

No input throws: a null, blank, hostile or very long text is rendered as inert text, and a depth outside 1 to 6 is
limited. A text block (a license text or a `NOTICE`) is not rendered by this unit; `MarkdownReporter` keeps it in a
fenced code block with the longest-fence rule.

#### Dependencies

- **.NET BCL** — `StringBuilder`, `Uri` and `char` classification.

#### Callers

- **MarkdownReporter** — renders every text of the model through `Inline`, `CodeSpan`, `Autolink` and `Heading` (see
  *MarkdownReporter Design*).
- **CheckCommand** (command-line tool) — renders the file names, profile names, and the finding table cells of the check
  report; the tool compiles `MarkdownText.cs` as a linked source file.
