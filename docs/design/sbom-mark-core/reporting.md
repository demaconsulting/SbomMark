## Reporting

![Reporting Structure](ReportingView.svg)

### Overview

The `Reporting` subsystem renders an SBOM as Markdown for inclusion in documentation (decision D25, an owner
decision). DEMA never hand-maintains dependency lists, versions or third-party notices: they are generated from the
SBOM, so they cannot go stale when a dependency is updated. The subsystem produces two documents:

- the **dependency report**, a table of components with name, version, license and supplier (and, on request, purl),
  for OTS design documents, user guides and release notes;
- the **third-party notices**, the names, licenses and required notice or license texts of the redistributed
  components, **without versions**, which refer to the embedded SBOMs for the exact versions.

Both are available from the public API of the core library, from the `report` command of the tool, and from the MSBuild
extension, which generates them during the build so that the documentation build and the package can include them. In
the PandocTool pilot, `report` replaces the `sbom_summary.md` step.

The subsystem holds one unit, `MarkdownReporter`, with its own design document (see *MarkdownReporter Design*); its
helpers `ReportGraph` and `StandardLicenseTexts` are documented there. The subsystem is delivered in PR 5 with
generation, because the fleet documentation needs it early; the MSBuild generation and the embedded notices follow in
PR 6.

### Interfaces

**SbomDocument.WriteDependencyReport**: Writes the dependency report.

- *Type*: In-process .NET instance method of the public API (PR 5).
- *Role*: Provider.
- *Contract*: Accepts a `TextWriter` and an `SbomReportOptions`, and writes the Markdown report to the writer. The
  options are explicit and documented (decision D25):
  - `Depth`: an integer from 1 to 6, default 1; the heading depth;
  - `Title`: an optional string;
  - `GroupBy`: none (default), license or supplier; a grouped table leaves out the grouped-by column (decision D66);
  - `ThirdPartyOnly`: default false; excludes the subject and first-party components;
  - `Dependencies`: `Direct` (the default) lists direct dependencies only, `All` lists direct and transitive
    dependencies;
  - `IncludeBuildDependencies`: default false; when true, build-time and development-only components are listed in a
    separate section after the shipped components;
  - `IncludePurl`: default false; when true, every table has a last column Purl (decision D64).

  Backs `sbommark report <sbom|nupkg> [--output <md>] [--depth n] [--title t] [--group none|license|supplier]
  [--third-party-only] [--dependencies direct|all] [--build-dependencies] [--purl]`, where an input `.nupkg` is read
  through `NupkgSbom.ReadEmbedded` (see *Packaging Design*).
- *Constraints*: Does not modify the document. A `Depth` outside 1 to 6 throws `ArgumentOutOfRangeException`, and a null
  argument throws `ArgumentNullException`.

**SbomDocument.WriteThirdPartyNotices**: Writes the third-party notices.

- *Type*: In-process .NET instance method of the public API (PR 5).
- *Role*: Provider.
- *Contract*: Accepts a `TextWriter` and an `SbomNoticesOptions` (`Depth`, `Title`), and writes the notices. Backs
  `sbommark report <sbom|nupkg> --notices [--output <md>] [--depth n] [--title t]`. The package embedding
  (`NupkgSbom.Embed` with notices, PR 6) uses the same generator.
- *Constraints*: Does not modify the document. The output contains no component versions. The depth and argument
  rules are those of the dependency report.

### Design

#### Dependency report

The report has a title and a summary, then a section of the shipped components, and, when asked, a second section of
the build and development components. Each section is one table (or one table per group). Each row is a component,
with the columns name, version, license and supplier (and purl, when `IncludePurl` is set), and the table shows the SPDX
license expression as given by the document. The rows are sorted by name and then by version (ordinal order), and the
groups by their key, so the report is deterministic and its golden files are stable.

- *Dependencies*: `Direct` (the default) lists the components that the subject depends on or contains directly, which
  is what a design document or user guide should name; the dependencies of a first-party component (a project built
  from source in the same build) count as direct, because the same people chose them. `All` also lists the transitive
  components. Direct or transitive is derived from the dependency graph (decision D6), so it also works for SBOMs from
  other tools.
- *Build and development components*: by default the report lists what ships (the runtime and embedded components).
  With `IncludeBuildDependencies` the components of Build or Development scope are listed in a separate section,
  titled for build-time and development-only dependencies, after the shipped section. The option is independent of
  `Dependencies`, and of the generation option that decides whether the SBOM contains such components at all (a
  report cannot list what the SBOM does not hold).
- *Grouping*: `GroupBy` splits each section into tables by license expression or by supplier. Each group heading is
  one level below the section heading. No grouping gives one table per section. The tables of a group leave out the
  column of the grouped-by field, because the heading shows it (decision D66); the ungrouped tables keep all columns,
  and the Purl column stays last in both.
- *Filtering*: `ThirdPartyOnly` excludes the subject and the first-party components: the components built from source in
  this build (property `sbommark:provenance=built-from-source`), those with a first-party concluded license, and those
  whose supplier is the SBOM author organization (decision D23).
- *Completeness*: the summary states the component count and notes the components whose dependencies are unknown, as
  the completeness data of the document gives them.

#### Third-party notices

The notices are generated for the components that the package redistributes: the components that it contains (bundled
packages and embedded source) or that contain payload files of the package, or that data in the package was derived
from (their attribution applies, decision D60), direct and transitive, whatever the report
options say. Components that the package only declares as NuGet dependencies, build-time and development components,
and first-party components are not listed. A package that redistributes nothing gets a notices document that says so.

- one entry per component, by name, with its license expression and its copyright statement when the SBOM has one,
  and **no version** (a Dependabot update does not change the document);
- one section per license identifier, with the license identifiers of compound expressions split. A license text is the
  extracted text of a `LicenseRef-` license (a license file that the package carried), the text that a component has
  of its own for a listed license (a decoration took it from a license file of the package, and it belongs to that
  component alone [D84]), or the standard text of an
  SPDX-listed license when the SBOM holds no package text: the library embeds the standard texts of MIT, Apache-2.0,
  BSD-2-Clause, BSD-3-Clause and ISC (SPDX License List data, published under CC-BY-3.0 and attributed in
  `THIRD-PARTY-NOTICES.md`, without the copyright line), and any
  other license is a link to its SPDX License List page. Each distinct text is written once, followed by the list of
  components that use it;
- one subsection per license exception of a `WITH` expression (for example `LLVM-exception` of
  `Apache-2.0 WITH LLVM-exception`), after the licenses, because the exception is part of the terms under which the
  component is redistributed: the standard text of the exception, which the library embeds for every exception of
  the SPDX License List of the release that the identifiers come from (same source as the license data, without the
  copyright line), written once, followed by its own list of the components that use it. An exception that is not on
  the list is not a valid expression (SBM1104 on load, and the license of the component is `NOASSERTION`), as an unknown
  license is, so no text is ever made up for it; a listed exception without an embedded text would be a link to its
  page, as for a license, and a test keeps the texts and the list in step;
- the upstream `NOTICE` text of a component when the SBOM has one (Apache-2.0 section 4(d)).

The document states, near its top, that the exact versions are in the SBOMs embedded in the package
(`_manifest/`). Generation records the license file text and the `NOTICE` text of each package offline from the
package folder (see *Generation Design*), so the notices need no network access.

#### Heading depth

`Depth` is the heading depth of the document title (1 to 6), and all other headings are relative to it, so the generated
Markdown can be nested in a larger document. The `--depth` option of the command is the same value.

#### Output format

Both documents are Markdown with LF line endings, blank lines around headings and tables, no trailing whitespace and
exactly one final line feed, and nothing in them depends on the clock or the culture. Their golden files are committed
under `test/DemaConsulting.SbomMark.Tests/Fixtures/Reports/` and compared byte for byte in the tests.

#### Units

The subsystem has one unit, **MarkdownReporter** (see *MarkdownReporter Design*): it renders the model of a document as
the dependency report and as the third-party notices, with the heading depth, grouping, dependency scope and filters
above. Its helper `ReportGraph` answers which components are direct, build-only, first-party and redistributed, and
`StandardLicenseTexts` supplies the embedded standard license texts.
