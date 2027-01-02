### MarkdownReporter

![Reporting Structure](ReportingView.svg)

#### Purpose

`MarkdownReporter` renders the neutral model as the Markdown dependency report and as the version-free third-party
notices (decision D25). Its single responsibility is to turn the components, the dependency graph and the license
data of a model into deterministic Markdown that can be included in a larger document.

The unit is in `MarkdownReporter.cs`. Two helpers belong to it: `ReportGraph` (in `ReportGraph.cs`) answers the
questions that the reports ask of the graph, and `StandardLicenseTexts` (in `StandardLicenseTexts.cs`, with the embedded
resources `license-texts/*.txt`) supplies the standard license texts. The routine that turns untrusted text into inert
Markdown is the unit `MarkdownText` (see *MarkdownText Design*), which the reporter uses.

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
- `IsRedistributed`: the component is contained by another component, is the origin of a derived-from edge (the adapted
  data keeps its own attribution, decision D60), or contains payload files, or is compiled in as
  embedded source (the subject itself is never redistributed).

**StandardLicenseTexts**: `static class` with `Find(string licenseId)` and `FindException(string exceptionId)`, each
returning the text of an embedded resource or null. The resources are the standard texts of MIT, Apache-2.0,
BSD-2-Clause, BSD-3-Clause and ISC (`license-texts/*.txt`), and of every license exception of the embedded SPDX License
List (`exception-texts/*.txt`), from the SPDX License List data (published under CC-BY-3.0, attributed in
`THIRD-PARTY-NOTICES.md`), without their copyright
placeholder line, because the copyright statements of the components are listed with the components. The exception
texts are from the same release as the identifiers and are refreshed with them (see *SpdxLicenseList Design*).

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
License and Supplier, and, only when `IncludePurl` is set, Purl (the purl as a code span; decision D64), or one table
per group when `GroupBy` is license or supplier (a group heading is one level
below the section heading), where the table leaves out the column of the grouped-by field (License when grouped by
license, Supplier when grouped by supplier; decision D66) and Purl stays the last column. One column list drives the
header, the separator and the cells of `WriteTable`, so they cannot disagree. Rows are ordered by name, then version,
then key, and groups by their key, in ordinal order.
The license shown is the concluded license when there is one, else the declared license. A missing value is a dash, and
every text of the model is rendered through `MarkdownText` (see *Untrusted Text*).

**WriteThirdPartyNotices**: Renders the notices.

- *Parameters*: `SbomModel model`; `TextWriter writer`; `SbomNoticesOptions options`.
- *Returns*: `void`.
- *Preconditions* and *Postconditions*: as for the report.

The notices cover every redistributed component that is not first-party, whatever the report options say; a model with
none gets one sentence that says so. Otherwise the document names the embedded SBOMs for the exact versions and holds:
the section *Components* with one entry per component (name, license and copyright statement, **no version**); the
section *License Texts* with one subsection per distinct text of each license identifier of the licenses (identifiers of
compound expressions are split, operators dropped). The components of an identifier are grouped by the text that they
use, and the body of a group is the text that the SBOM holds for its components: the extracted `LicenseRef` license, or
the text that a component has of its own for a listed license (a decoration took it from a license file of the package
[D77, D84]; it applies only while its hash is the hash of its text and the declared or concluded license of the
component is that identifier, see `SbomModel.GetLicenseText`), else the standard text for the five embedded licenses,
else a link to the SPDX License List page. Each distinct text is written once, followed by the components that use it,
so a text that a component names belongs to that component only. The heading is the identifier when it has one group and
`{identifier} ({components})` when it has several; a text of the old shape (an entry under the bare identifier, of
SbomMark 0.4.0) belongs to no component, so it is written last as `{identifier} (text not attributed to a component)`
without a list of components, and the components of the identifier keep the standard text. Groups are ordered by their
first component name in ordinal order. Then follows one subsection per license exception of a `WITH` expression, in the
same way, whose body is the embedded standard text of the exception (else the link to its page), followed by the
components whose expression uses that exception (GitHub issue #98); and the section *Upstream Notices* with the `NOTICE`
text of each component that has one, in a code block.

**CheckDepth**: Rejects a heading depth outside 1 to 6 with `ArgumentOutOfRangeException`. Headings that would go
below 6 are rendered at 6.

**Finish**: Ends a document with exactly one line feed. All output uses LF line endings and no clock or culture
dependent text, so identical input gives identical output.

#### Untrusted Text

The report and the notices are built from an SBOM or a package that a third party wrote, so every text that comes from
the model (the titles that a caller passes, component names, versions, suppliers, licenses, copyright texts, license
identifiers and purls) is untrusted, and no such text is written as Markdown. The reporter writes every such text
through `MarkdownText` (see *MarkdownText Design*): `Inline` for a table cell, a heading or running text, `CodeSpan` for
a purl or an identifier, `Autolink` for a URL and `Heading` for a heading line. Text blocks (a license text or a
`NOTICE`) stay in a fenced code block with the longest-fence rule of `Fenced`, which the reporter keeps.

#### Error Handling

- A heading depth outside 1 to 6 throws `ArgumentOutOfRangeException` before anything is written.
- A component without license text, copyright or notice is handled by dashes, links or by leaving the part out; no
  data problem throws.
- Exceptions of the writer propagate to the caller.

#### Dependencies

- **SbomModel** — the model, components, relationships and extracted licenses (see *SbomModel Design*).
- **MarkdownText** — the escaping of every untrusted text (see *MarkdownText Design*).
- **GenerationProperties** — the names of the `sbommark:*` properties (see *GenerationEngine Design*).
- **SbomDocument** — the options types `SbomReportOptions` and `SbomNoticesOptions` (see *SbomGenerator Design*).
- **.NET BCL** — `StringBuilder`, `TextWriter` and the embedded resource API.

#### Callers

- **SbomDocument** — `WriteDependencyReport` and `WriteThirdPartyNotices` forward to the reporter (see *SbomDocument
  Design*); the `report` command of the tool reaches the reporter through them.
