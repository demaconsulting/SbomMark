### MarkdownReporter

![Reporting Structure](ReportingView.svg)

#### Purpose

`MarkdownReporter` renders the neutral model as the Markdown dependency report and as the version-free third-party
notices (decision D25). Its single responsibility is to turn the components, the dependency graph and the license
data of a model into deterministic Markdown that can be included in a larger document.

The unit is in `MarkdownReporter.cs`. Three helpers belong to it: `ReportGraph` (in `ReportGraph.cs`) answers the
questions that the reports ask of the graph, `StandardLicenseTexts` (in `StandardLicenseTexts.cs`, with the
embedded resources `license-texts/*.txt`) supplies the standard license texts, and `MarkdownText` (in `MarkdownText.cs`)
turns untrusted text into inert Markdown (see *Untrusted Text*).

#### Data Model

**MarkdownReporter**: `static class`, stateless and thread-safe; the model is only read. Constants: the default titles
`Dependency Report` and `Third-Party Notices`, and 10, the maximum number of component names that the summary lists.

**ReportGraph**: `sealed class`, immutable after construction, derived from the relationships of the model (so it also
works for SBOMs from other tools):

- `Components`: the components other than the subject.
- `IsDirect`: the component is a target of an edge of the subject, looking through first-party components (their own
  dependencies were chosen by the same people, so they count as direct). Without a subject every component is direct.
- `IsBuildOnly`: every edge that reaches the component has the scope build or development (a *contains* edge counts
  as runtime). Whether a component ships comes from the scopes of the edges that reach it.
- `IsFirstParty`: the component carries the property `sbommark:provenance=built-from-source`, has the concluded-license
  provenance `first-party`, or has the SBOM author organization as supplier.
- `IsRedistributed`: the component is contained by another component, or contains payload files, or is compiled in as
  embedded source (the subject itself is never redistributed).

**StandardLicenseTexts**: `static class` with `Find(string licenseId)` returning the text of an embedded resource or
null. The resources are the standard texts of MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause and ISC from the SPDX License
List data (published under CC0-1.0), without their copyright placeholder line, because the copyright statements of the
components are listed with the components.

#### Key Methods

**WriteDependencyReport**: Renders the dependency report.

- *Parameters*: `SbomModel model`; `TextWriter writer`; `SbomReportOptions options`.
- *Returns*: `void`; the Markdown is written to the writer.
- *Preconditions*: The arguments are not null (the public method checks them).
- *Postconditions*: The document ends with exactly one line feed; the model is unchanged.

The report has the title at the given depth and a summary that counts the shipped components (and the build-time or
development-only components when they are listed) and names the components with unknown dependencies. Then comes a
section *Shipped Components* and, only when `IncludeBuildDependencies` is set, a section *Build-Time and Development
Dependencies*, each one level below the title. A component is listed when it is direct (or when `Dependencies` is `All`)
and, with `ThirdPartyOnly`, when it is not first-party. Each section is a table with the columns Name, Version,
License, Supplier and Purl, or one table per group when `GroupBy` is license or supplier (a group heading is one level
below the section heading). Rows are ordered by name, then version, then key, and groups by their key, in ordinal order.
The license shown is the concluded license when there is one, else the declared license. A missing value is a dash, and
every text of the model is rendered by `MarkdownText` (see *Untrusted Text*).

**WriteThirdPartyNotices**: Renders the notices.

- *Parameters*: `SbomModel model`; `TextWriter writer`; `SbomNoticesOptions options`.
- *Returns*: `void`.
- *Preconditions* and *Postconditions*: as for the report.

The notices cover every redistributed component that is not first-party, whatever the report options say; a model with
none gets one sentence that says so. Otherwise the document names the embedded SBOMs for the exact versions and
holds: the section *Components* with one entry per component (name, license and copyright statement, **no version**);
the section *License Texts* with one subsection per license identifier of the licenses (identifiers of compound
expressions are split, operators and exceptions dropped), whose body is the text of the extracted `LicenseRef` license
when the SBOM has one, else the standard text for the five embedded licenses, else a link to the SPDX License List
page, followed by the components that use it; and the section *Upstream Notices* with the `NOTICE` text of each
component that has one, in a code block.

**CheckDepth**: Rejects a heading depth outside 1 to 6 with `ArgumentOutOfRangeException`. Headings that would go
below 6 are rendered at 6.

**Finish**: Ends a document with exactly one line feed. All output uses LF line endings and no clock or culture
dependent text, so identical input gives identical output.

#### Untrusted Text

The report and the notices are built from an SBOM or a package that a third party wrote, so every text that comes from
the model (the titles that a caller passes, component names, versions, suppliers, licenses, copyright texts, license
identifiers and purls) is untrusted, and no such text is written as Markdown. `MarkdownText` is the single routine that
does it, and it is also compiled into the command-line tool (as a linked source file, because the tool uses only the
public API of the core library) for the check report:

- **`Inline`** renders text for a table cell, a heading or running text. Every run of whitespace and control characters,
  line breaks included, becomes one space, so the text can never start a new line. The characters `\`, `` ` ``, `*`,
  `_`, `[`, `]`, `<`, `>`, `|`, `&`, `~` and `@` are backslash-escaped, so no emphasis, code, link, image, raw HTML,
  entity or table break can start. A word that would start a block at the beginning of a line (the line wrapper can put
  any word there) is neutralized: a word that starts with `#`, a word made only of `-`, `+` or `=`, and an ordered-list
  marker such as `1.`. `://` and `www.` are broken so that renderers do not auto-link bare addresses.
- **`CodeSpan`** renders text in a code span whose delimiter is longer than any run of backticks in the text (the
  CommonMark rule, as for `Fenced`), padded when the text starts or ends with a backtick, and with `|` escaped inside a
  table cell. A missing value is a dash.
- **`Autolink`** renders a URL as `<url>` only for an absolute `http` or `https` URL without whitespace or control
  characters, in its normalized form; any other URL (`javascript:`, `data:`, `file:`, a relative address) is rendered
  as `Inline` text. The report writes no other link.
- **`Heading`** renders a heading line with the title as `Inline` text and the depth limited to 1 to 6.

Text blocks (a license text or a `NOTICE`) stay in a fenced code block with the longest-fence rule of `Fenced`.

#### Error Handling

- A heading depth outside 1 to 6 throws `ArgumentOutOfRangeException` before anything is written.
- A component without license text, copyright or notice is handled by dashes, links or by leaving the part out; no
  data problem throws.
- Exceptions of the writer propagate to the caller.

#### Dependencies

- **SbomModel** — the model, components, relationships and extracted licenses (see *SbomModel Design*).
- **GenerationProperties** — the names of the `sbommark:*` properties (see *GenerationEngine Design*).
- **SbomDocument** — the options types `SbomReportOptions` and `SbomNoticesOptions` (see *SbomGenerator Design*).
- **.NET BCL** — `StringBuilder`, `TextWriter` and the embedded resource API.

#### Callers

- **SbomDocument** — `WriteDependencyReport` and `WriteThirdPartyNotices` forward to the reporter (see *SbomDocument
  Design*); the `report` command of the tool reaches the reporter through them.
