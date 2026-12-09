## Reporting

![Reporting Structure](ReportingView.svg)

### Overview

The `Reporting` subsystem renders an SBOM as a Markdown evidence report. The heading depth of the report is
configurable, so that the report can be included in a larger document. In the PandocTool pilot, `report` replaces the
`sbom_summary.md` step.

The subsystem is planned to hold one unit, `MarkdownReporter`, documented under *Units* below until the implementing
pull request (PR 9) adds a design file. The subsystem is delivered in PR 9 together with `verify` and `extract`. This
document records only what the plan fixes; the rest of the layout is designed in PR 9.

### Interfaces

**SbomDocument.WriteMarkdownReport**: Writes the report.

- *Type*: In-process .NET instance method of the public API (PR 9).
- *Role*: Provider.
- *Contract*: Accepts a `TextWriter` and an `SbomReportOptions`, and writes the Markdown report to the writer. The
  options are `Depth` (an integer, default 1; the heading depth offset) and `Title` (an optional string). Backs
  `sbommark report <sbom|nupkg> [--output <md>] [--depth n] [--title t]`, where an input `.nupkg` is read through
  `NupkgSbom.ReadEmbedded` (see *Packaging Design*).
- *Constraints*: Does not modify the document.

### Design

#### Sections

The report has these sections:

- *Summary*
- *Subject*
- *Components*
- *Licenses*
- *Completeness*
- *Tools*

The plan also calls for a BSI summary within the completeness part of the report. The content of each section, the
section order within the document, and the form of the BSI summary are designed in PR 9.

#### Heading depth

`Depth` is an offset that applies to all headings of the report, so that the report can be nested in a larger
document. The `--depth` option of the command is the same offset.

#### Format checks

The report is a Markdown document, and its golden files are linted in the tests with the repository's LintMark
configuration (PR 9).

#### Units

The unit is planned and gets its own design file in PR 9.

- **MarkdownReporter**: renders the model of a document as the Markdown sections above, with the heading depth offset
  and the optional title.
